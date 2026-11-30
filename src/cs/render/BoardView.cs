using System;
using System.Collections.Generic;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Render;

/// 스테이지 데이터를 2.5D 판으로 그린다. 판정에는 관여하지 않는다.
///
/// 지도 좌표 (x, y)는 장면 좌표 (x - W/2, 높이, H/2 - y)로 옮긴다.
///
/// 벽돌(셀) 하나는 건물 한 채다. 블록의 윤곽이 그대로 건물의 벽이 되고, 이웃과는 틈을 두고 떨어져 있다.
/// 남은 HP만큼 층이 쌓이고, 맞을 때마다 한 단 낮아진다. 그 위에 종류에 맞는 지붕을 얹는다(docs/11_art_audio.md).
/// 건물이 없던 낮은 구획은 큰 나무를 심은 공원이 된다. 목표 건물은 명소의 모양으로 세운다.
///
/// 파일이 길어 여러 개로 나눴다. 이 파일은 상수와 상태, 판을 짓는 순서, 셀이 맞았을 때의 반응을 담는다.
///   BoardView.Cells.cs    셀 하나를 꾸미는 일 (몸통, 지붕, 숲, 숫자 표지)
///   BoardView.Sight.cs    명소의 모양
///   BoardView.Scenery.cs  길, 차, 길가와 호수의 꾸밈, 판을 둘러싼 풍경
///   BoardView.Effects.cs  터짐, 번개, 물보라 같은 연출
///   BoardView.Mesh.cs     삼각형을 쌓는 기본 도구
public partial class BoardView : Node3D
{
    /// 강가 나무가 서는 높이
    private const float SlabHeight = 1.0f;
    private const float FloorHeight = 3.2f;
    private const float LandmarkHeight = 555.0f;
    /// 명소 모형의 기준 높이. 모양마다 이 값의 몇 할로 선다.
    private const float SightHeight = 300.0f;
    /// 그릴 줄 아는 명소의 모양
    public static readonly string[] SightKinds =
    {
        "tower", "taper", "egg", "blob", "wedge", "needle", "lattice", "arch", "frame", "dome", "palace", "pagoda", "rotunda",
        "stadium", "fort", "clock", "leaning", "bridge", "pyramid", "spires", "temple", "obelisk", "fountain", "wheel",
    };
    /// 이 높이를 넘는 부분은 눌러 그린다. 높은 건물이 통로를 가리지 않게 하려는 것.
    private const float SoftLimit = 60.0f;
    private const float SoftRatio = 0.45f;
    /// 이웃 블록과의 틈을 만들려고 셀 윤곽을 안으로 들이는 거리 (m)
    private const float Gap = 5.0f;
    /// 블록 윗면 테두리의 폭 (m)
    private const float Rim = 6.0f;
    /// 건물 몸통의 높이: 바닥 + 남은 단계 x 한 단의 높이
    private const float BodyBase = 8.0f;
    private const float BodyFloor = 26.0f;
    /// 남은 숫자(1~4)에 따른 건물의 높이. 차이가 눈에 띄도록 고르게 올리지 않고 위로 갈수록 크게 벌린다.
    private static readonly float[] TierHeights = { 26.0f, 58.0f, 100.0f, 150.0f };
    private const float ParkHeight = 12.0f;
    /// 깨지지 않는 셀의 몸통 높이
    private const float HeritageHeight = 30.0f;
    /// 숲을 두른 짙은 수풀 띠의 폭, 올록볼록한 혹 하나의 길이와 깊이
    private const float Hedge = 5.0f;
    private const float Lobe = 26.0f;
    private const float LobeDepth = 6.0f;
    private const string KindPark = "park";
    /// 깨지지 않는 셀. 지금의 스테이지에는 없다.
    private const string KindHeritage = "heritage";
    private const string ThemesPath = "res://assets/themes.json";
    private const string KindHouse = "house";
    private const string KindTiered = "tiered";
    private const string KindFlat = "flat";
    private const string KindLandmark = "landmark";
    /// 가져온 건물 모델을 통째로 올리는 구획. 네모에 가까운 구획만 해당한다.
    private const string KindModel = "model";
    /// 이것을 켜면 네모에 가까운 구획에 가져온 건물 모델을 올린다.
    /// 잠실에서 해 보니 277개 중 20개만 해당해, 나머지와 섞여 따로 놀아 보였다. 그래서 꺼 두었다.
    private const bool UseModelBuildings = false;
    /// 모델 건물을 올릴 만큼 네모에 가까운지의 기준: 감싸는 네모를 채우는 비율, 가로세로 비, 넓이
    private const float FitFill = 0.84f;
    private const float FitAspect = 2.6f;
    private const float FitArea = 2400.0f;
    private const float Plinth = 3.0f;
    private static readonly float[] ModelHeights = { 40.0f, 64.0f, 90.0f, 118.0f };
    /// 창문 하나의 폭 (m), 밑동 그늘이 건물 밖으로 나오는 폭 (m)
    private const float WindowPitch = 12.0f;
    private const float Skirt = 5.0f;
    private const float BadgeRadius = 15.0f;
    /// 실제 윤곽을 그대로 쓰는 건물의 최소 넓이 (㎡)
    private const float KeepRealArea = 1200.0f;
    /// 블록 위 건물의 바닥 배율 범위. 블록에 들어가는 만큼 키운다.
    private const float MaxBuildingScale = 2.6f;
    private const float MinBuildingScale = 0.45f;
    /// 높이는 이 배율까지만 키운다. 넓은 블록의 건물이 통로를 가리지 않게 하려는 것.
    private const float MaxHeightScale = 1.35f;
    private const float TreeSpacing = 34.0f;
    private const float ShoreSpacing = 40.0f;

    // 땅과 건물의 색. 아래 넷은 지역 테마(assets/themes.json)가 바꿀 수 있어서 상수가 아니다.
    private Color _road = new("F7ECD8");
    private Color[] _wallTints =
    {
        new("FFF4E3"), new("FFE3E0"), new("E3F4EA"), new("E2EEFB"), new("FFF3C9"), new("EEE4F8"),
        new("F3C9AE"), new("EDB8A0"), new("CFE6D8"), new("C9DDF2"), new("FFFFFF"), new("F6DDB6"),
    };
    private Color[] _roofTints = { new("E8785A"), new("F2A65A"), new("4FB0A5"), new("E56B8C"), new("5E8FD6"), new("8A78D6") };
    private Color[] _grass = { new("BFE3A8"), new("B4DC9E"), new("C9E9B3") };

    private static readonly Color Water = new("63CFE0");
    private static readonly Color Window = new("8CCBF2");
    /// 건물마다 고르는 창의 색, 불이 켜진 창의 색
    private static readonly Color[] Windows = { new("8CCBF2"), new("7FD6D8"), new("9DB8F2"), new("6FB3E8"), new("A9D9F5") };
    private static readonly Color Lit = new("FFE9A8");
    private static readonly Color Stone = new("D8D2C4");
    private static readonly Color CoralTip = new("F0645A");
    private static readonly Color GrassPitch = new("7CC46A");
    /// 숲을 두른 돌 테두리의 색, 많이 맞은 숲의 풀빛, 많이 맞은 숲의 나무에 입히는 색
    private static readonly Color Curb = new("F5EFE2");
    private static readonly Color Autumn = new("E0B45C");
    private static readonly Color AutumnTint = new(1.0f, 0.72f, 0.42f);
    /// 부서진 자리에 남는 터의 색. 길보다 조금 어둡다.
    private static readonly Color TraceEdge = new("E6D4B4");
    /// 건물 밑동에 깔리는 그늘의 색
    private static readonly Color Shade = new("D9C7A6");
    /// 찻길과 차선의 색, 찻길을 바닥에서 띄우는 높이(호수 위 다리에서도 보이게)
    private static readonly Color Asphalt = new("D9D4DE");
    private static readonly Color Lane = new("FFFFFF");
    private const float RoadLift = 0.75f;
    private const int CarCount = 46;
    private static readonly Color Deck = new("F1ECE1");
    private static readonly Color WallTop = new("B9C1CE");
    private static readonly Color WallSide = new("8792A3");
    /// 숫자 표지의 색. 2, 3, 4, 5 이상 순서.
    private static readonly Color[] BadgeColors = { new("3DBE8B"), new("F5A623"), new("F0645A"), new("8A78D6") };
    private static readonly Color[] Walls = { new("FFF7EC"), new("FDEFDC"), new("F7EEF6"), new("EEF6F3") };
    private static readonly Color[] Pitched = { new("E8785A"), new("F2A65A"), new("5BB5A6"), new("E56B8C"), new("6F9BD8"), new("F0C24B") };
    private static readonly Color[] FlatLow = { new("8FD3C8"), new("9CC9F0"), new("F6D06A") };
    private static readonly Color[] FlatMid = { new("C9A8EE"), new("F5A9B8"), new("9FB7F5") };
    private static readonly Color[] FlatHigh = { new("F08BA8"), new("B58CF0"), new("F7A072") };
    private static readonly Color Gold = new("F6C53B");
    private static readonly Color WhiteWall = new("F6F9FC");
    private static readonly Color RoofWhite = new("FFFFFF");
    private static readonly Color[] Glass = { new("6FB3E8"), new("58A6E0"), new("7CC4EE"), new("6FD0D8") };
    private static readonly Color GlassDeep = new("3F8FD6");
    private static readonly Color GlassFrame = new("DCEEFB");
    private static readonly Color Dome = new("5FC3CE");
    private static readonly Color Warm = new("D98F78");
    private static readonly Color WarmWindow = new("FBE9D7");
    private static readonly Color Trunk = new("9A6B4A");
    /// 위에서 내려다보면 지붕이 가장 많이 보인다. 흰색만 쓰면 판이 허옇게 뜨므로 옅은 색을 섞는다.
    private static readonly Color[] Roofs = { new("BFE0F2"), new("CFE9E2"), new("F6D9C8"), new("E3D8F3"), new("F7E7B9"), new("D6ECFA") };
    private static readonly Color GoldWall = new("FFE08A");
    private static readonly Color LandmarkLot = new("FBE7A1");
    private static readonly Color[] Pine = { new("4FA873"), new("5DB57E"), new("3F9A6B") };
    private static readonly Color[] Leaf = { new("7CCB7A"), new("8FD489"), new("6BBF73") };
    private static readonly Color[] BlossomColors = { new("F7B7CF"), new("F9C9DA"), new("F4A3C0") };
    private static readonly Color Bank = new("A9DB93");
    private static readonly Color Sand = new("F3E2B8");
    private static readonly Color Foam = new("FFFFFF");
    private static readonly Color WaterNear = new("9BE6E8");
    private static readonly Color WaterMid = new("5FC8DC");
    private static readonly Color WaterFar = new("3FA9CE");
    private static readonly Color Ripple = new("C9F4F6");
    private static readonly Color[] Hills = { new("A9D8A0"), new("9CCFA6"), new("8FC6AE") };
    /// 판 바깥으로 배경을 더 그리는 폭 (m). 화면 비율이 달라도 가장자리가 비지 않게 한다.
    private const float Outside = 500.0f;

    private static readonly Vector2 NoSpot2 = new(float.PositiveInfinity, float.PositiveInfinity);
    private static readonly Vector3 NoSpot3 = new(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);

    /// 셀 번호로 찾는 노드. 부서진 셀은 null.
    public readonly List<Node3D> CellNodes = new();
    /// 블록 위에 올린 큼직한 것(건물, 나무 무리)의 수. Build() 뒤에 읽는다.
    public int ObjectCount;
    /// 숫자 표지의 모양. none 은 숫자만, plain 은 색 원 위의 숫자, rim 은 흰 테가 있는 색 원 위의 숫자.
    public string BadgeStyle = "none";

    private StageData _stage;
    private float _w;
    private float _h;
    private StandardMaterial3D _material;
    private readonly List<Vector2[]> _outline = new();
    private readonly List<Vector2[]> _lawn = new();
    private readonly List<bool> _isLandmark = new();
    /// 이 스테이지의 명소. design.json 의 sight {name, kind, color}
    private GDict _sight = new();
    private int _sightCell = -1;
    private Vector2 _sightAt = NoSpot2;
    /// 명소 모형의 꼭대기 (지도 좌표 x, 높이, 지도 좌표 y). 명소가 없으면 X 가 무한대다.
    private Vector3 _sightTop = NoSpot3;
    private readonly List<MeshInstance3D> _plinths = new();
    private readonly List<string> _kind = new();
    /// 지역 테마. 지붕 모양의 비율, 꽃나무의 비율, 깨지지 않는 셀의 색
    private GDict _style = new();
    private float _blossom;
    /// 패들이 다니는 자리: 강(river)이나 큰 도로(road)
    private string _base = "river";
    private Color _heritageRoof = new("4A5568");
    private Color _heritageWall = new("E9DCC6");
    private Color _heritageTrim = new("C9B48A");
    /// 셀마다 남은 HP의 비율 (1이면 멀쩡). 숲의 색을 정한다.
    private readonly List<float> _health = new();
    private readonly List<Color> _wallTint = new();
    private readonly List<Color> _roofTint = new();
    private readonly List<Badge> _badges = new();
    private Font _font;
    private readonly List<MeshInstance3D> _tops = new();
    /// 셀마다 지붕 숫자를 띄울 자리. (지도 x, 블록 윗면에서의 높이, 지도 y). 없으면 NoSpot3.
    private readonly List<Vector3> _labelAt = new();
    private Rect2[] _boxes = Array.Empty<Rect2>();
    private GDict _design = new();
    /// 네모에 가까운 구획에 올릴 건물 모델의 자리. 셀 번호 → 자리
    private readonly Dictionary<int, Fit> _fit = new();
    /// 모델 건물이 한 번 맞을 때마다 내려앉는 깊이와, 처음의 단계
    private readonly List<float> _sink = new();
    private readonly List<int> _maxTier = new();

    // 아래 셋은 아직 GDScript 로 남은 본체와 테스트가 부르는 길이다. 그쪽을 옮기면 없앤다.
    public int CellNodeCount() => CellNodes.Count;

    public static string[] SightKindList() => SightKinds;

    /// 판을 꾸미는 데 쓰는 모델의 이름들. 테스트가 모두 읽히는지 본다.
    public static string[] DecorModelNames()
    {
        var names = new List<string>();
        foreach (string[] group in new[] { ModelLibrary.RoundTrees, ModelLibrary.PointedTrees, ModelLibrary.Bushes, ModelLibrary.Flowers, ModelLibrary.Rocks, ModelLibrary.Parasols })
            names.AddRange(group);
        return names.ToArray();
    }

    /// 가져온 모델을 {points, colors, half} 사전으로 돌려준다. 못 읽으면 빈 사전.
    public static GDict ModelDict(string name)
    {
        Model m = ModelLibrary.Get(name);
        return m == null ? new GDict() : new GDict { { "points", m.Points }, { "colors", m.Colors }, { "half", m.Half } };
    }

    /// 명소가 섰는지. 테스트가 읽는다.
    public bool HasSight => !float.IsPositiveInfinity(_sightTop.X);
    /// 명소 모형의 꼭대기 높이. 명소가 없으면 0.
    public float SightTopHeight => HasSight ? _sightTop.Y : 0.0f;

    /// 지역 테마를 입힌다. Build 가 먼저 부른다. 이름이 없거나 모르는 이름이면 기본 모습 그대로다.
    public void ApplyTheme(string themeName)
    {
        if (themeName == "" || !FileAccess.FileExists(ThemesPath)) return;
        Variant parsed = Json.ParseString(FileAccess.GetFileAsString(ThemesPath));
        if (parsed.VariantType != Variant.Type.Dictionary) return;
        GDict all = parsed.AsGodotDictionary();
        if (!all.ContainsKey(themeName) || all[themeName].VariantType != Variant.Type.Dictionary) return;
        GDict theme = all[themeName].AsGodotDictionary();
        if (theme.ContainsKey("walls")) _wallTints = ColorList(theme["walls"].AsGodotArray());
        if (theme.ContainsKey("roofs")) _roofTints = ColorList(theme["roofs"].AsGodotArray());
        if (theme.ContainsKey("grass")) _grass = ColorList(theme["grass"].AsGodotArray());
        if (theme.ContainsKey("ground")) _road = new Color(theme["ground"].AsString());
        _style = theme.ContainsKey("style") ? theme["style"].AsGodotDictionary() : new GDict();
        _blossom = theme.ContainsKey("blossom") ? (float)theme["blossom"].AsDouble() : 0.0f;
        if (!theme.ContainsKey("heritage")) return;
        GDict h = theme["heritage"].AsGodotDictionary();
        if (h.ContainsKey("roof")) _heritageRoof = new Color(h["roof"].AsString());
        if (h.ContainsKey("wall")) _heritageWall = new Color(h["wall"].AsString());
        if (h.ContainsKey("trim")) _heritageTrim = new Color(h["trim"].AsString());
    }

    private static Color[] ColorList(GArray list)
    {
        var colors = new Color[list.Count];
        for (int i = 0; i < colors.Length; i++) colors[i] = new Color(list[i].AsString());
        return colors;
    }

    public void Build(StageData stage, float riverWidth, float nearBankY) => Build(stage, riverWidth, nearBankY, new GDict(), Array.Empty<int>());

    public void Build(StageData stage, float riverWidth, float nearBankY, GDict design) => Build(stage, riverWidth, nearBankY, design, Array.Empty<int>());

    /// nearBankY 는 화면 아래쪽 강가가 시작되는 y다. 공을 잃는 선과 맞춘다.
    /// design 은 스테이지의 수작업 기획(design.json)이다. 멀티볼 아이템이 든 자리에 열기구를 띄운다.
    /// hp 는 셀마다의 시작 HP다. 지붕 숫자에 쓴다. 비우면 스테이지 데이터의 HP를 쓴다.
    public void Build(StageData stage, float riverWidth, float nearBankY, GDict design, int[] hp)
    {
        _stage = stage;
        ApplyTheme(design.ContainsKey("theme") ? design["theme"].AsString() : "");
        _base = design.ContainsKey("base") ? design["base"].AsString() : "river";
        _w = (float)stage.Width;
        _h = (float)stage.Height;
        _material = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Roughness = 1.0f,
        };
        AddPlane(new Vector2(_w, _h), Vector3.Zero, _road);
        BuildSurroundings(riverWidth, nearBankY);
        SurfaceTool lakes = Begin();
        foreach (Vector2[] lake in stage.Lakes) AddPrism(lakes, lake, 0.0f, 0.6f, Water, Water, 0.0f);
        AddMesh(lakes, false);

        _design = design;
        _boxes = new Rect2[stage.Cells.Length];
        for (int i = 0; i < _boxes.Length; i++) _boxes[i] = Bounds(stage.Cells[i].Points);
        // 명소: 지도에 자리가 있으면 그 자리에, 없으면 목표 건물이 명소다
        _sight = design.ContainsKey("sight") ? design["sight"].AsGodotDictionary() : new GDict();
        _sightCell = -1;
        _sightAt = NoSpot2;
        _sightTop = NoSpot3;
        if (_sight.Count > 0)
        {
            if (stage.Sight != null)
            {
                _sightAt = stage.Sight.At;
                _sightCell = CellAt(_sightAt);
            }
            else
            {
                for (int i = 0; i < stage.Cells.Length; i++)
                    if (stage.Cells[i].Landmark) _sightCell = i;
            }
        }
        BuildRoads();
        List<Lot>[] real = AssignBuildings();
        ObjectCount = 0;
        for (int ci = 0; ci < stage.Cells.Length; ci++)
        {
            StageCell cell = stage.Cells[ci];
            Vector2[] outline = Inset(cell.Points, Gap);
            Vector2[] lawn = Inset(outline, Rim);
            _outline.Add(outline);
            _lawn.Add(lawn);
            _isLandmark.Add(cell.Landmark);
            var node = new Node3D();
            AddChild(node);
            CellNodes.Add(node);
            string kind = Styled(Classify(cell, Area(outline)), ci);
            if (kind == KindPark)
            {
                // 숲은 각진 구획 그대로가 아니라 수풀처럼 올록볼록한 윤곽으로 그린다
                outline = Blob(outline, ci);
                lawn = Inset(outline, Hedge);
                _outline[ci] = outline;
                _lawn[ci] = lawn;
            }
#pragma warning disable CS0162 // 꺼 둔 기능이라 닿지 않는 코드다
            if (UseModelBuildings && kind != KindPark && kind != KindLandmark)
            {
                Fit fit = ModelFit(outline);
                if (fit != null)
                {
                    _fit[ci] = fit;
                    kind = KindModel;
                }
            }
#pragma warning restore CS0162
            _kind.Add(kind);
            _health.Add(1.0f);
            int pick = Hash(ci, 5, 23);
            _wallTint.Add(cell.Landmark ? GoldWall : _wallTints[pick % _wallTints.Length]);
            _roofTint.Add(cell.Landmark ? Gold : _roofTints[(pick >> 4) % _roofTints.Length]);
            int startHp = ci < hp.Length ? hp[ci] : cell.Hp;
            int tier = Tier(startHp, startHp);
            _maxTier.Add(tier);
            _sink.Add(ModelHeights[Math.Clamp(cell.Hp - 1, 0, 3)] / tier);
            var plinth = new MeshInstance3D { MaterialOverride = _material };
            node.AddChild(plinth);
            _plinths.Add(plinth);
            plinth.Mesh = BodyMesh(ci, tier);
            SurfaceTool st = Begin();
            _labelAt.Add(NoSpot3);
            Furnish(st, ci, cell, lawn, real[ci]);
            MeshInstance3D tops = MeshChild(node, st, true);
            if (_kind[ci] == KindPark) tops.MaterialOverride = (Material)_material.Duplicate();
            tops.Position = new Vector3(tops.Position.X, BodyHeight(ci, tier), tops.Position.Z);
            _tops.Add(tops);
            _badges.Add(AddBadge(ci, tops, startHp));
        }
        if (_sight.Count > 0)
        {
            if (_sightCell < 0 && !float.IsPositiveInfinity(_sightAt.X))
            {
                // 길이나 물 위에 선 명소(다리 등). 판정과 무관한 구조물이다.
                SurfaceTool deco = Begin();
                _sightTop = new Vector3(_sightAt.X, AddSight(deco, _sightAt, 46.0f), _sightAt.Y);
                AddMesh(deco, true);
            }
            if (HasSight) AddSightLabel(_sightCell >= 0 ? _tops[_sightCell] : this);
        }
        AddProps();
        BuildLakeDecor();
    }

    /// 셀이 맞았을 때. 건물이 한 단 낮아지고 숫자가 준다.
    public void ShowHit(int cell, int hp, int maxHp)
    {
        Node3D node = CellNodes[cell];
        if (node == null) return;
        SetBadge(_badges[cell], hp);
        int tier = Tier(hp, maxHp);
        _health[cell] = (float)hp / maxHp;
        _plinths[cell].Mesh = BodyMesh(cell, tier);
        if (_kind[cell] == KindPark)
        {
            // 숲은 낮아지지 않는다. 출렁이고 잎이 흩날리며, 맞을수록 가을빛으로 물든다.
            ((StandardMaterial3D)_tops[cell].MaterialOverride).AlbedoColor = Colors.White.Lerp(AutumnTint, 1.0f - _health[cell]);
            Tween sway = node.CreateTween();
            sway.TweenProperty(node, "scale", new Vector3(1.03f, 0.88f, 1.03f), 0.06);
            sway.TweenProperty(node, "scale", new Vector3(0.99f, 1.06f, 0.99f), 0.08);
            sway.TweenProperty(node, "scale", Vector3.One, 0.08);
            return;
        }
        Tween tween = node.CreateTween();
        // 쿵 하고 눌렸다가 한 단 낮아진 높이로 튀어 오른다
        tween.TweenProperty(_tops[cell], "position:y", BodyHeight(cell, tier), 0.12).SetEase(Tween.EaseType.In);
        tween.Parallel().TweenProperty(node, "scale:y", 0.72, 0.06);
        tween.TweenProperty(node, "scale:y", 1.06, 0.08);
        tween.TweenProperty(node, "scale:y", 1.0, 0.08);
    }
}
