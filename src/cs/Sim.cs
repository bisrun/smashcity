using System;
using System.Collections.Generic;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 판 위의 공 하나.
public partial class SimBall : RefCounted
{
    public int Id;
    public Vector2 Pos;
    public Vector2 Vel;
    public int State = Sim.Waiting;
    public double Wait;
    /// 물에서 막 튀어 오른 공인지. 그 물을 벗어날 때까지는 다시 빠지지 않는다.
    public bool Skipping;
    /// 패들에 닿지 않고 연속으로 부순 셀의 수
    public int Combo;
    /// 마지막으로 셀을 맞힌 뒤 지난 시간 (초)
    public double Idle;
    /// 끌려가고 있는 셀. 없으면 -1
    public int Target = -1;
    public double RetargetIn;
    /// 호수에서 갈라져 나온 덤 공인지. 덤 공은 정해진 횟수만큼 튕기면 사라진다.
    public bool Temporary;
    public int BouncesLeft;
    /// 사라질 차례가 된 공
    public bool Gone;
    /// 빠져 있는 호수의 번호와, 물에서 나온 뒤 다시 빠지지 않는 남은 시간
    public int Lake = -1;
    public double Grace;
}

/// 한 판의 판정. 공, 패들, 셀, 아이템의 상태를 고정 간격으로 진행시킨다.
///
/// 장면에 의존하지 않는다. 같은 스테이지와 밸런스 값에 같은 패들 입력을 주면 늘 같은 결과가 나온다.
/// 좌표는 지도 좌표다. x는 0에서 판 가로까지, y는 기준선 쪽이 0이고 화면 위쪽으로 커진다.
/// 패들은 y가 음수인 강 쪽에 있다.
///
/// 쓰는 법: Tick()을 Step 초마다 한 번 부르고, 그 전에 SetPaddle()로 패들 위치를 준다.
/// 일어난 일은 TakeEvents()로 가져간다.
///
/// 계산의 자릿수: 낱수는 double, 벡터의 성분은 float 다. 처음 GDScript 로 썼을 때의 자릿수를 그대로 따른 것이라, 바꾸면 난이도 측정값이 달라진다.
public partial class Sim : RefCounted
{
    public const double Step = 1.0 / 120.0;
    private const double Grid = 160.0;

    public const int Waiting = 0;
    public const int Flying = 1;
    public const int Sunk = 2;

    // 아이템의 종류. design.json 의 type 값이다.
    public const string ItemMulti = "multi";
    public const string ItemWide = "wide";
    /// 공 폭풍: 날고 있는 공이 그 자리에서 사방으로 흩어진다.
    public const string ItemStorm = "storm";
    public const string ItemLife = "life";
    /// 마무리 단계에 하늘에서 내려오는 번개. 받으면 남은 셀을 차례로 내리친다.
    public const string ItemBolt = "bolt";
    /// 받으면 손해인 아이템. 패들이 잠깐 좁아진다. 피해야 한다.
    public const string ItemNarrow = "narrow";
    /// 방어막: 놓친 공을 한 번 받아 준다. 레킹볼: 잠깐 동안 한 번에 두 칸씩 깎는다.
    public const string ItemShield = "shield";
    public const string ItemWreck = "wreck";
    // 출발 아이템. Cfg["loadout"] 에 하나를 적어 넘긴다.
    public const string GearSpareBall = "spare_ball";
    public const string GearShield = "shield";
    public const string GearWideStart = "wide_start";
    public const string GearMultiStart = "multi_start";

    /// 하늘에서 떨어지는 아이템의 기본 비율. 스테이지가 값(sky_items)으로 바꿀 수 있다.
    private static readonly (string, double)[] SkyItems = { ("multi", 3.0), ("wide", 2.0), ("storm", 0.6), ("narrow", 3.0), ("life", 0.5) };

    public StageData Stage;
    public GDict Cfg;
    /// 일어난 일을 적어 둘지. 화면 없이 봇만 돌릴 때는 꺼서 쓸데없는 일을 줄인다. 판정 결과는 달라지지 않는다.
    public bool RecordEvents = true;

    /// C# 쪽에서 공과 판의 크기를 변환 없이 읽는 길
    public IReadOnlyList<SimBall> BallList => _balls;
    public double Width => _width;

    private int[] _hp = Array.Empty<int>();
    private int[] _maxHp = Array.Empty<int>();
    /// 부서지지 않는 셀인지. 공은 튕겨 나오기만 한다. 지금의 스테이지에는 없다(docs/03_map_conversion.md).
    private byte[] _solid = Array.Empty<byte>();
    private readonly List<SimBall> _balls = new();
    /// 떨어지고 있는 아이템. 각 원소: {id: int, type: String, pos: Vector2}
    public GArray Items = new();
    public double BallRadius;
    public double PaddleX;
    public int Score;
    /// 호수에 빠진 횟수
    public int Falls;
    public int Lives;
    /// 공을 다 잃어 판이 끝났는지
    public bool Over;
    public int Destroyed;
    public double Elapsed;
    public bool Cleared;
    /// 넓은 패들, 불공, 좁은 패들의 남은 시간 (초)
    public double WideLeft;
    /// 레킹볼이 남은 시간, 남은 방어막의 수
    public double WreckLeft;
    private bool _multiStart;
    /// 한 공이 패들에 닿지 않고 연달아 부순 수의 최고 기록
    public int BestCombo;
    public int Shield;
    public double NarrowLeft;
    /// 시간이 흘러 빨라진 단계. 0부터.
    public int SpeedTier;
    /// 판이 길어져 몰아치는 단계에 들어갔는지. 아이템이 쏟아진다.
    public bool Rush;
    /// 남은 셀이 얼마 없어 마무리 단계에 들어갔는지
    public bool Finale;

    public int[] CellHp => _hp;
    public int[] CellMaxHp => _maxHp;
    public byte[] CellSolid => _solid;

    /// 판 위의 공들. 부를 때마다 새 목록을 만들어 주지만 안의 공은 같은 것이다.
    public GArray Balls
    {
        get
        {
            var a = new GArray();
            foreach (var b in _balls) a.Add(b);
            return a;
        }
    }

    // 첫 번째 공을 가리키는 지름길. 공이 하나뿐인 상황과 테스트에서 쓴다.
    public Vector2 BallPos
    {
        get => _balls.Count > 0 ? _balls[0].Pos : Vector2.Zero;
        set { if (_balls.Count > 0) _balls[0].Pos = value; }
    }
    public Vector2 BallVel
    {
        get => _balls.Count > 0 ? _balls[0].Vel : Vector2.Zero;
        set { if (_balls.Count > 0) _balls[0].Vel = value; }
    }
    public int BallState => _balls.Count > 0 ? _balls[0].State : Waiting;
    public int Combo
    {
        get => _balls.Count > 0 ? _balls[0].Combo : 0;
        set { if (_balls.Count > 0) _balls[0].Combo = value; }
    }

    /// 깨지지 않는 벽의 조각들. 공은 튕기기만 한다. 각 원소는 얇은 사각형이다.
    public GArray Walls
    {
        get
        {
            var a = new GArray();
            foreach (var w in _walls) a.Add(w);
            return a;
        }
    }
    /// 벽에 난 구멍의 양 끝. 각 원소: [Vector2, Vector2]
    public GArray Gates = new();

    // 스테이지에서 읽어 둔 것. 판정은 이 배열들만 본다.
    private double _width;
    private double _height;
    private Vector2[][] _cells = Array.Empty<Vector2[]>();
    private bool[] _landmark = Array.Empty<bool>();
    private bool[] _park = Array.Empty<bool>();
    private Vector2[][] _lakes = Array.Empty<Vector2[]>();
    private Vector2[][] _corridors = Array.Empty<Vector2[]>();
    private int _breakable;

    /// 밸런스 값 가운데 숫자인 것. 판을 시작할 때 한 번 읽어 둔다.
    private readonly Dictionary<string, double> _c = new();
    private (string, double)[] _skyTable = SkyItems;
    private double[] _forestSteps = Array.Empty<double>();

    private int _landmarksLeft;
    private GArray _events = new();
    private readonly Dictionary<int, List<int>> _grid = new();
    private Rect2[] _lakeBoxes = Array.Empty<Rect2>();
    private Vector2[] _lakeCenters = Array.Empty<Vector2>();
    private readonly RandomNumberGenerator _rng = new();
    private int _nextId = 1;
    /// 셀 번호 → 그 셀에 든 아이템의 종류
    private readonly Dictionary<int, string> _itemInCell = new();
    /// 번개가 내리칠 셀의 차례와 다음 번개까지 남은 시간
    private readonly List<int> _strikes = new();
    private double _strikeWait;
    /// 놓친 번개가 다시 내려오기까지 남은 시간. 0 이하면 기다리는 번개가 없다.
    private double _boltRetry;
    private readonly SimBall _sky = new();
    /// 다음 아이템이 하늘에서 떨어지기까지 남은 시간
    private double _dropIn;
    private readonly List<Vector2[]> _walls = new();
    private readonly Dictionary<int, List<int>> _wallGrid = new();
    /// 셀 번호 → 맞닿은 셀들. 연쇄에 쓴다.
    private List<int>[] _neighbors = Array.Empty<List<int>>();
    private Vector2[] _centers = Array.Empty<Vector2>();

    public Sim()
    {
    }

    public Sim(StageData pStage, GDict pCfg, GDict design = null)
    {
        Setup(pStage, pCfg, design ?? new GDict());
    }

    /// 판을 차린다. 생성자가 부른다.
    /// design 은 스테이지의 수작업 기획(design.json)이다. 비어 있으면 아이템 없이 돈다.
    public void Setup(StageData pStage, GDict pCfg, GDict design)
    {
        Stage = pStage;
        Cfg = pCfg;
        foreach (var key in Cfg.Keys)
        {
            Variant v = Cfg[key];
            if (v.VariantType == Variant.Type.Float || v.VariantType == Variant.Type.Int)
                _c[key.AsString()] = v.AsDouble();
        }
        if (Cfg.ContainsKey("sky_items"))
        {
            var table = Cfg["sky_items"].AsGodotDictionary();
            var list = new List<(string, double)>();
            foreach (var key in table.Keys) list.Add((key.AsString(), table[key].AsDouble()));
            _skyTable = list.ToArray();
        }
        if (Cfg.ContainsKey("forest_area_steps"))
        {
            var steps = Cfg["forest_area_steps"].AsGodotArray();
            _forestSteps = new double[steps.Count];
            for (int i = 0; i < steps.Count; i++) _forestSteps[i] = steps[i].AsDouble();
        }

        _width = Stage.Width;
        _height = Stage.Height;
        BallRadius = Stage.BallDiameter / 2.0;
        int n = Stage.Cells.Length;
        _cells = new Vector2[n][];
        _landmark = new bool[n];
        _park = new bool[n];
        _hp = new int[n];
        _maxHp = new int[n];
        _solid = new byte[n];
        int bonus = (int)C("cell_hp_bonus", 0.0);
        for (int i = 0; i < n; i++)
        {
            StageCell c = Stage.Cells[i];
            _cells[i] = c.Points;
            _landmark[i] = c.Landmark;
            _park[i] = c.IsPark;
            _solid[i] = (byte)(c.Solid && !c.Landmark ? 1 : 0);
            int hp = c.Landmark ? (int)C("landmark_hp") : c.Hp + bonus;
            if (_park[i]) hp = ForestHp(c.Points);
            _hp[i] = hp;
            _maxHp[i] = hp;
            if (c.Landmark) _landmarksLeft++;
            if (_solid[i] == 0) _breakable++;
        }
        _lakes = Stage.Lakes;
        _lakeBoxes = new Rect2[_lakes.Length];
        _lakeCenters = new Vector2[_lakes.Length];
        for (int i = 0; i < _lakes.Length; i++)
        {
            _lakeBoxes[i] = Bounds(_lakes[i]);
            _lakeCenters[i] = Center(_lakes[i]);
        }
        _corridors = Stage.Corridors;

        BuildGrid();
        BuildNeighbors();
        if (design.ContainsKey("items"))
        {
            foreach (Variant item in design["items"].AsGodotArray())
            {
                var it = item.AsGodotDictionary();
                var at = it["at"].AsGodotArray();
                int cell = CellAt(new Vector2((float)at[0].AsDouble(), (float)at[1].AsDouble()));
                if (cell >= 0 && !_landmark[cell]) _itemInCell[cell] = it["type"].AsString();
            }
        }
        if (design.ContainsKey("walls"))
        {
            foreach (Variant w in design["walls"].AsGodotArray()) BuildWall(w.AsGodotDictionary());
        }
        Lives = (int)C("lives");
        ApplyLoadout(Cfg.ContainsKey("loadout") ? Cfg["loadout"].AsString() : "");
        _rng.Seed = (ulong)(long)C("seed");
        PaddleX = _width / 2.0;
        _dropIn = C("drop_interval_start");
        AddWaitingBall(C("launch_delay"));
    }

    private double C(string key) => _c[key];

    private double C(string key, double fallback) => _c.TryGetValue(key, out double v) ? v : fallback;

    /// 패들의 가운데 x를 정한다. 판 밖으로 나가지 않게 잘린다.
    public void SetPaddle(double x)
    {
        double half = PaddleWidth() / 2.0;
        PaddleX = Math.Clamp(x, half, _width - half);
    }

    /// 지금의 패들 폭. 넓은 패들 아이템이 켜져 있으면 넓다.
    public double PaddleWidth()
    {
        double factor = 1.0;
        if (WideLeft > 0.0) factor = C("wide_factor");
        else if (NarrowLeft > 0.0) factor = C("narrow_factor");
        return C("paddle_width") * factor;
    }

    /// 지난 TakeEvents() 뒤에 일어난 일을 돌려주고 비운다.
    /// 종류: hit{cell,hp,max_hp}, Destroyed{cell,landmark}, paddle, launch, splash{pos}, emerge{pos},
    ///       ball_lost{ball}, lost, Over, Cleared, item_spawn{id,type_of,pos}, item_caught{id,type_of}, item_gone{id},
    ///       fever, Finale, wall{pos}, bolt{cell,pos}, speed_up{tier}, Rush, ball_split{ball,pos}, ball_faded{ball,pos},
    ///       thud{cell,pos}, shield_used{pos}
    /// Destroyed 에는 points(얻은 점수)와 chained(연쇄로 부서졌는지)가 함께 온다.
    public GArray TakeEvents()
    {
        var o = _events;
        _events = new GArray();
        return o;
    }

    private void Emit(string type)
    {
        if (RecordEvents) _events.Add(new GDict { { "type", type } });
    }

    /// 화면에 보여 줄 콤보 배율. 공이 여럿이면 가장 높은 것.
    public double ComboMultiplier()
    {
        int best = 0;
        foreach (var b in _balls) best = Math.Max(best, b.Combo);
        return Multiplier(best);
    }

    /// 부술 수 있는 셀의 수.
    public int BreakableCount() => _breakable;

    /// 숲이 버티는 횟수. 넓은 숲일수록 오래 버틴다: 작은 쉼터 1, 보통 숲 2, 큰 숲 3.
    /// 넓이의 경계는 forest_area_steps 에 있고, ForestHp 를 넘지 않는다.
    public int ForestHp(Vector2[] points)
    {
        double area = 0.0;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Length];
            area += (double)a.X * b.Y - (double)b.X * a.Y;
        }
        area = Math.Abs(area) / 2.0;
        int hp = 1;
        foreach (double limit in _forestSteps)
            if (area >= limit) hp++;
        return Math.Min(hp, (int)C("forest_hp"));
    }

    /// 지금의 공 속도. 셀을 부술수록, 그리고 시간이 흐를수록 빨라진다.
    public double BallSpeed()
    {
        double progress = Destroyed / Math.Max(1.0, _breakable);
        return C("ball_speed") * (1.0 + C("speed_gain") * progress) * (1.0 + C("time_speed_gain") * SpeedTier);
    }

    /// 그 공이 달아올랐는지. 달아오른 공이 부순 셀은 맞닿은 셀까지 깎는다.
    public bool IsFever(SimBall b) => b.Combo >= (int)C("fever_combo");

    /// 판 위에 달아오른 공이 하나라도 있는지.
    public bool AnyFever()
    {
        foreach (var b in _balls)
            if (IsFever(b)) return true;
        return false;
    }

    /// 셀에 든 아이템의 종류. 없으면 빈 문자열.
    public string ItemInCell(int cell) => _itemInCell.TryGetValue(cell, out string t) ? t : "";

    /// 그 자리의 셀 번호. 어느 셀 안도 아니면 가장 가까운 셀.
    public int CellAt(Vector2 p)
    {
        int nearest = -1;
        float nearestD = float.PositiveInfinity;
        for (int i = 0; i < _cells.Length; i++)
        {
            if (Inside(p, _cells[i])) return i;
            float d = ClosestOnOutline(_cells[i], p).DistanceSquaredTo(p);
            if (d < nearestD)
            {
                nearestD = d;
                nearest = i;
            }
        }
        return nearest;
    }

    public void Tick()
    {
        if (Cleared || Over) return;
        Elapsed += Step;
        WideLeft = Math.Max(0.0, WideLeft - Step);
        WreckLeft = Math.Max(0.0, WreckLeft - Step);
        NarrowLeft = Math.Max(0.0, NarrowLeft - Step);
        StepPressure();
        foreach (var b in _balls.ToArray())
        {
            StepBall(b);
            if (Cleared) return;
        }
        StepItems();
        if (Cleared) return;
        if (_boltRetry > 0.0)
        {
            _boltRetry -= Step;
            if (_boltRetry <= 0.0) DropBolt();
        }
        if (_strikes.Count > 0)
        {
            _strikeWait -= Step;
            while (_strikeWait <= 0.0 && _strikes.Count > 0 && !Cleared)
            {
                int cell = _strikes[0];
                _strikes.RemoveAt(0);
                if (_hp[cell] > 0)
                {
                    if (RecordEvents) _events.Add(new GDict { { "type", "bolt" }, { "cell", cell }, { "pos", _centers[cell] } });
                    Strike(_sky, cell, _hp[cell], true);
                    _strikeWait += C("bolt_interval");
                }
            }
            if (Cleared) return;
        }
        if (_balls.Count == 0) LoseLife();
    }

    /// 판이 길어질수록 조여 온다. 일정 시간마다 공이 빨라지고, 하늘에서 아이템이 점점 자주 떨어진다.
    /// 한참 지나면 몰아치는 단계에 들어가 아이템이 쏟아진다.
    private void StepPressure()
    {
        int tier = Math.Min((int)(Elapsed / C("time_speed_every")), (int)C("time_speed_max_tiers"));
        if (tier > SpeedTier)
        {
            SpeedTier = tier;
            if (RecordEvents) _events.Add(new GDict { { "type", "speed_up" }, { "tier", tier } });
        }
        if (!Rush && Elapsed >= C("rush_after"))
        {
            Rush = true;
            _dropIn = Math.Min(_dropIn, 0.5);
            Emit("rush");
        }
        _dropIn -= Step;
        if (_dropIn > 0.0) return;
        _dropIn = Rush
            ? C("rush_drop_interval")
            : Lerp(C("drop_interval_start"), C("drop_interval_end"), Math.Clamp(Elapsed / C("drop_ramp_seconds"), 0.0, 1.0));
        double total = 0.0;
        foreach (var (_, w) in _skyTable) total += w;
        double roll = _rng.Randf() * total;
        string type = ItemMulti;
        foreach (var (k, w) in _skyTable)
        {
            roll -= w;
            if (roll <= 0.0)
            {
                type = k;
                break;
            }
        }
        const double margin = 90.0;
        var pos = new Vector2((float)(margin + _rng.Randf() * (_width - margin * 2.0)), (float)C("drop_height"));
        SpawnItem(type, pos);
    }

    private void SpawnItem(string type, Vector2 pos)
    {
        int id = _nextId++;
        Items.Add(new GDict { { "id", id }, { "type", type }, { "pos", pos } });
        if (RecordEvents) _events.Add(new GDict { { "type", "item_spawn" }, { "id", id }, { "type_of", type }, { "pos", pos } });
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static double DegToRad(double deg) => deg * (Math.PI / 180.0);

    private void StepBall(SimBall b)
    {
        double paddleY = C("paddle_y");
        if (b.State == Waiting)
        {
            b.Pos = HoldPosition();
            b.Wait -= Step;
            if (b.Wait <= 0.0)
            {
                double a = DegToRad(C("launch_angle_deg")) * (Lives % 2 == 1 ? 1.0 : -1.0);
                b.Vel = new Vector2((float)Math.Sin(a), (float)Math.Cos(a)) * (float)BallSpeed();
                b.State = Flying;
                Emit("launch");
                if (_multiStart)
                {
                    // 출발 아이템: 첫 발사가 세 갈래로 나간다
                    _multiStart = false;
                    ApplyItem(ItemMulti);
                }
            }
            return;
        }
        if (b.State == Sunk)
        {
            b.Wait -= Step;
            if (b.Wait <= 0.0) Emerge(b);
            return;
        }

        double speed = BallSpeed();
        b.Idle += Step;
        b.Vel.Y = (float)(b.Vel.Y - C("gravity") * Step);
        Steer(b);
        b.Vel = b.Vel.Normalized() * (float)speed;
        int subs = Math.Max(1, (int)Math.Ceiling(speed * Step / (BallRadius * 0.5)));
        float dt = (float)(Step / subs);
        for (int i = 0; i < subs; i++)
        {
            b.Pos += b.Vel * dt;
            CollideWalls(b);
            CollidePaddle(b);
            CollideBarriers(b);
            CollideCells(b);
            if (Cleared) return;
        }
        if (b.Gone)
        {
            // 덤 공이 정해진 횟수만큼 튕겼다
            _balls.Remove(b);
            if (RecordEvents) _events.Add(new GDict { { "type", "ball_faded" }, { "ball", b.Id }, { "pos", b.Pos } });
            return;
        }
        double floor = paddleY - C("fall_margin");
        if (b.Pos.Y < floor && Shield > 0 && !b.Temporary)
        {
            // 방어막이 한 번 받아 준다
            Shield--;
            b.Pos.Y = (float)(floor + 1.0);
            b.Vel.Y = Math.Abs(b.Vel.Y);
            KeepMinAngle(b);
            if (RecordEvents) _events.Add(new GDict { { "type", "shield_used" }, { "pos", b.Pos } });
            return;
        }
        if (b.Pos.Y < floor)
        {
            // 패들을 지나쳐 뒤로 넘어갔다
            _balls.Remove(b);
            if (RecordEvents) _events.Add(new GDict { { "type", "ball_lost" }, { "ball", b.Id } });
            return;
        }
        int lake = LakeAt(b.Pos);
        if (lake < 0)
        {
            b.Skipping = false;
            b.Grace = Math.Max(0.0, b.Grace - Step);
        }
        else if (!b.Skipping && b.Grace <= 0.0)
        {
            b.Lake = lake;
            Falls++;
            b.Combo = 0;
            b.State = Sunk;
            b.Vel = Vector2.Zero;
            b.Wait = C("splash_delay");
            if (RecordEvents) _events.Add(new GDict { { "type", "splash" }, { "pos", b.Pos } });
        }
    }

    /// 오래 아무것도 못 맞힌 공, 또는 마무리 단계의 공을 가장 가까운 셀 쪽으로 조금씩 꺾는다.
    /// 위로 가는 공에만 건다. 내려오는 공은 건드리지 않아 패들로 받는 일은 그대로 남는다.
    private void Steer(SimBall b)
    {
        if (b.Vel.Y <= 0.0f || b.Pos.Y < 0.0f) return;
        if (!Finale && b.Idle < C("homing_after"))
        {
            b.Target = -1;
            return;
        }
        b.RetargetIn -= Step;
        if (b.RetargetIn <= 0.0 || b.Target < 0 || _hp[b.Target] <= 0)
        {
            b.RetargetIn = 0.25;
            b.Target = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < _hp.Length; i++)
            {
                if (_hp[i] <= 0 || _solid[i] == 1) continue;
                float d = _centers[i].DistanceSquaredTo(b.Pos);
                if (d < best)
                {
                    best = d;
                    b.Target = i;
                }
            }
        }
        if (b.Target < 0) return;
        double want = (_centers[b.Target] - b.Pos).Angle();
        double turn = DegToRad(Finale ? C("finale_turn_deg") : C("homing_turn_deg")) * Step;
        double diff = AngleDifference(b.Vel.Angle(), want);
        b.Vel = b.Vel.Rotated((float)Math.Clamp(diff, -turn, turn));
    }

    private static double AngleDifference(double from, double to)
    {
        double diff = (to - from) % Math.Tau;
        return (2.0 * diff) % Math.Tau - diff;
    }

    /// 가라앉았던 공이 물 밖으로 튀어 오른다. 공 하나가 빠지면 둘이 나온다.
    /// 둘 다 호수 가운데에서 먼 쪽, 곧 가까운 물가 쪽으로 나가므로 나오자마자 다시 빠지지 않는다.
    /// 덤으로 나온 공은 정해진 횟수만큼 튕기면 사라진다. 덤 공이 빠져도 둘이 나온다.
    private void Emerge(SimBall b)
    {
        Vector2 away = b.Lake >= 0 ? b.Pos - _lakeCenters[b.Lake] : Vector2.Zero;
        double baseAngle = away.Length() > 1.0f ? away.Angle() : _rng.Randf() * Math.Tau;
        double spread = 0.25 + _rng.Randf() * 0.6;
        b.Vel = Vector2.FromAngle((float)(baseAngle + spread)) * (float)BallSpeed();
        KeepMinAngle(b);
        b.State = Flying;
        b.Skipping = true;
        b.Grace = C("water_grace");
        if (RecordEvents) _events.Add(new GDict { { "type", "emerge" }, { "pos", b.Pos } });
        if (_balls.Count >= (int)C("max_balls")) return;
        var extra = new SimBall
        {
            Id = _nextId++,
            State = Flying,
            Pos = b.Pos,
            Vel = Vector2.FromAngle((float)(baseAngle - spread)) * (float)BallSpeed(),
        };
        KeepMinAngle(extra);
        extra.Skipping = true;
        extra.Grace = b.Grace;
        extra.Temporary = true;
        extra.BouncesLeft = (int)C("lake_extra_bounces");
        _balls.Add(extra);
        if (RecordEvents) _events.Add(new GDict { { "type", "ball_split" }, { "ball", extra.Id }, { "pos", b.Pos } });
    }

    /// 공이 무언가에 튕겼다. 덤 공은 튕길 때마다 수명이 준다.
    private static void Bounced(SimBall b)
    {
        if (!b.Temporary) return;
        b.BouncesLeft--;
        if (b.BouncesLeft <= 0) b.Gone = true;
    }

    private Vector2 HoldPosition() =>
        new((float)PaddleX, (float)(C("paddle_y") + C("paddle_thickness") / 2.0 + BallRadius + 2.0));

    private SimBall AddWaitingBall(double seconds)
    {
        var b = new SimBall { Id = _nextId++, State = Waiting, Wait = seconds, Pos = HoldPosition() };
        _balls.Add(b);
        return b;
    }

    /// 판 위의 공이 하나도 남지 않았다. 목숨 하나를 잃는다.
    private void LoseLife()
    {
        Lives--;
        WideLeft = 0.0;
        WreckLeft = 0.0;
        NarrowLeft = 0.0;
        Emit("lost");
        if (Lives <= 0)
        {
            Over = true;
            Emit("over");
            return;
        }
        AddWaitingBall(C("respawn_delay"));
    }

    private void CollideWalls(SimBall b)
    {
        bool hit = false;
        if (b.Pos.X < BallRadius)
        {
            b.Pos.X = (float)BallRadius;
            b.Vel.X = Math.Abs(b.Vel.X);
            hit = true;
        }
        else if (b.Pos.X > _width - BallRadius)
        {
            b.Pos.X = (float)(_width - BallRadius);
            b.Vel.X = -Math.Abs(b.Vel.X);
            hit = true;
        }
        if (b.Pos.Y > _height - BallRadius)
        {
            b.Pos.Y = (float)(_height - BallRadius);
            b.Vel.Y = -Math.Abs(b.Vel.Y);
            hit = true;
        }
        if (!hit) return;
        KeepMinAngle(b);
        Bounced(b);
    }

    private void CollidePaddle(SimBall b)
    {
        if (b.Vel.Y >= 0.0f) return;
        double half = PaddleWidth() / 2.0;
        double thick = C("paddle_thickness");
        double top = C("paddle_y") + thick / 2.0;
        if (b.Pos.Y - BallRadius > top || b.Pos.Y < top - thick) return;
        double off = b.Pos.X - PaddleX;
        if (Math.Abs(off) > half + BallRadius * 0.6) return;
        // 맞은 자리가 가운데에서 멀수록 옆으로 눕는다
        double a = Math.Clamp(off / half, -1.0, 1.0) * DegToRad(C("paddle_max_angle_deg"));
        b.Vel = new Vector2((float)Math.Sin(a), (float)Math.Cos(a)) * (float)BallSpeed();
        b.Pos.Y = (float)(top + BallRadius);
        b.Combo = 0;
        Bounced(b);
        Emit("paddle");
    }

    /// 다각형에 공이 얼마나 파고들었는지. 깊이가 0보다 크면 n 이 밀어낼 방향이다.
    private double Penetration(Vector2[] pts, Vector2 p, out Vector2 n)
    {
        n = Vector2.Zero;
        Vector2 q = ClosestOnOutline(pts, p);
        double d = q.DistanceTo(p);
        if (d < 0.0001) return 0.0;
        if (Inside(p, pts))
        {
            n = (q - p) / (float)d;
            return BallRadius + d;
        }
        if (d < BallRadius)
        {
            n = (p - q) / (float)d;
            return BallRadius - d;
        }
        return 0.0;
    }

    /// 깨지지 않는 벽에 튕긴다. 벽은 깎이지 않는다.
    private void CollideBarriers(SimBall b)
    {
        if (!_wallGrid.TryGetValue(Key(b.Pos), out var bucket)) return;
        double bestDepth = 0.0;
        Vector2 bestN = Vector2.Zero;
        foreach (int idx in bucket)
        {
            double depth = Penetration(_walls[idx], b.Pos, out Vector2 n);
            if (depth > bestDepth)
            {
                bestDepth = depth;
                bestN = n;
            }
        }
        if (bestDepth <= 0.0) return;
        b.Pos += bestN * (float)bestDepth;
        if (b.Vel.Dot(bestN) < 0.0f)
        {
            b.Vel = b.Vel.Bounce(bestN);
            KeepMinAngle(b);
            Bounced(b);
        }
        if (RecordEvents) _events.Add(new GDict { { "type", "wall" }, { "pos", b.Pos } });
    }

    /// 벽 하나를 세운다. around 가 가리키는 셀에서 작은 길로 이어진 셀들을 둘러싸고, gap_toward 쪽에 구멍을 낸다.
    /// 둘레는 그 셀들을 감싸는 볼록한 윤곽이다. 구획이 큰 도로로 둘러싸여 있으면 벽은 큰 도로의 한쪽 면을 따라 서게 된다.
    private void BuildWall(GDict w)
    {
        var around = w["around"].AsGodotArray();
        int start = CellAt(new Vector2((float)around[0].AsDouble(), (float)around[1].AsDouble()));
        if (start < 0) return;
        // radius 를 주면 그 거리 안의 셀까지만 두른다. 구획이 너무 넓을 때 쓴다.
        double reachLimit = w.ContainsKey("radius") ? w["radius"].AsDouble() : double.PositiveInfinity;
        var seen = new HashSet<int> { start };
        var queue = new Queue<int>();
        queue.Enqueue(start);
        var cloud = new List<Vector2>();
        while (queue.Count > 0)
        {
            int c = queue.Dequeue();
            cloud.AddRange(_cells[c]);
            foreach (int nb in _neighbors[c])
            {
                if (!seen.Contains(nb) && _centers[nb].DistanceTo(_centers[start]) <= reachLimit)
                {
                    seen.Add(nb);
                    queue.Enqueue(nb);
                }
            }
        }
        var hull = new List<Vector2>(Geometry2D.ConvexHull(cloud.ToArray()));
        if (hull.Count < 4) return;
        hull.RemoveAt(hull.Count - 1); // convex_hull 은 첫 점을 끝에 한 번 더 넣는다
        if (Geometry2D.IsPolygonClockwise(hull.ToArray())) hull.Reverse();
        double offset = w.ContainsKey("offset") ? w["offset"].AsDouble() : 10.0;
        var grown = Geometry2D.OffsetPolygon(hull.ToArray(), (float)offset, Geometry2D.PolyJoinType.Miter);
        if (grown.Count == 0) return;
        Vector2[] ring = grown[0];
        var gapToward = w["gap_toward"].AsGodotArray();
        Vector2 toward = new Vector2((float)gapToward[0].AsDouble(), (float)gapToward[1].AsDouble()).Normalized();
        Vector2 middle = Center(ring);
        // 구멍의 가운데: 벽의 둘레에서 gap_toward 쪽으로 가장 멀리 나간 변의 가운데
        Vector2 gapAt = ring[0];
        float best = float.NegativeInfinity;
        for (int i = 0; i < ring.Length; i++)
        {
            Vector2 mid = (ring[i] + ring[(i + 1) % ring.Length]) / 2.0f;
            float s = (mid - middle).Dot(toward);
            if (s > best)
            {
                best = s;
                gapAt = mid;
            }
        }
        double halfGap = (w.ContainsKey("gap_width") ? w["gap_width"].AsDouble() : 170.0) / 2.0;
        float thick = (float)(w.ContainsKey("thickness") ? w["thickness"].AsDouble() : 12.0);
        var ends = new List<Vector2>();
        for (int i = 0; i < ring.Length; i++)
        {
            Vector2 a = ring[i];
            Vector2 b = ring[(i + 1) % ring.Length];
            Vector2 along = (b - a).Normalized();
            Vector2 outward = new(along.Y, -along.X);
            if (outward.Dot(a - middle) < 0.0f) outward = -outward;
            // 변을 구멍에 걸리지 않는 조각들로 자른다
            double length = a.DistanceTo(b);
            double t = (gapAt - a).Dot(along);
            bool near = ClosestOnSegment(gapAt, a, b).DistanceTo(gapAt) < halfGap;
            var pieces = new List<Vector2>();
            if (!near)
            {
                pieces.Add(new Vector2(0.0f, (float)length));
            }
            else
            {
                if (t - halfGap > 1.0)
                {
                    pieces.Add(new Vector2(0.0f, (float)(t - halfGap)));
                    ends.Add(a + along * (float)(t - halfGap));
                }
                if (t + halfGap < length - 1.0)
                {
                    pieces.Add(new Vector2((float)(t + halfGap), (float)length));
                    ends.Add(a + along * (float)(t + halfGap));
                }
            }
            foreach (Vector2 piece in pieces)
            {
                Vector2 p0 = a + along * piece.X;
                Vector2 p1 = a + along * piece.Y;
                _walls.Add(new[] { p0, p1, p1 + outward * thick, p0 + outward * thick });
            }
        }
        if (ends.Count >= 2) Gates.Add(new GArray { ends[0], ends[1] });
        _wallGrid.Clear();
        for (int i = 0; i < _walls.Count; i++) AddToGrid(_wallGrid, _walls[i], i);
    }

    private void AddToGrid(Dictionary<int, List<int>> grid, Vector2[] pts, int index)
    {
        Rect2 box = Bounds(pts).Grow((float)(BallRadius + 8.0));
        int x0 = Math.Max(0, (int)Math.Floor(box.Position.X / Grid));
        int x1 = (int)Math.Floor(box.End.X / Grid);
        int y0 = Math.Max(0, (int)Math.Floor(box.Position.Y / Grid));
        int y1 = (int)Math.Floor(box.End.Y / Grid);
        for (int gx = x0; gx <= x1; gx++)
        {
            for (int gy = y0; gy <= y1; gy++)
            {
                int k = gx + gy * 4096;
                if (!grid.TryGetValue(k, out var list))
                {
                    list = new List<int>();
                    grid[k] = list;
                }
                list.Add(index);
            }
        }
    }

    private void CollideCells(SimBall b)
    {
        if (b.Pos.Y < -BallRadius || b.Pos.Y > _height + BallRadius) return;
        if (!_grid.TryGetValue(Key(b.Pos), out var bucket)) return;
        int best = -1;
        double bestDepth = 0.0;
        Vector2 bestN = Vector2.Zero;
        foreach (int idx in bucket)
        {
            if (_hp[idx] <= 0) continue;
            double depth = Penetration(_cells[idx], b.Pos, out Vector2 n);
            if (depth > bestDepth)
            {
                bestDepth = depth;
                bestN = n;
                best = idx;
            }
        }
        if (best < 0) return;
        b.Pos += bestN * (float)bestDepth;
        if (b.Vel.Dot(bestN) < 0.0f)
        {
            b.Vel = b.Vel.Bounce(bestN);
            KeepMinAngle(b);
            Bounced(b);
        }
        Damage(b, best, HitPower(b, best));
    }

    /// 공이 셀을 한 번 때릴 때 깎는 양. 공과 벽돌의 관계는 docs/02_core_gameplay.md 의 표에 있다.
    public int HitPower(SimBall b, int idx)
    {
        // 달아오른 공은 숲을 한 번에 태운다
        if (IsFever(b) && _park[idx] && !_landmark[idx]) return _hp[idx];
        return WreckLeft > 0.0 ? 2 : 1;
    }

    private void Damage(SimBall b, int idx, int amount)
    {
        if (_solid[idx] == 1)
        {
            // 깨지지 않는 셀이다. 공이 튕겨 나올 뿐이다.
            if (RecordEvents) _events.Add(new GDict { { "type", "thud" }, { "cell", idx }, { "pos", b.Pos } });
            return;
        }
        b.Idle = 0.0;
        // 달아오른 공이 부순 셀은 맞닿은 셀을 한 번씩 깎고, 그렇게 부서진 셀도 다시 이웃을 깎는다
        var queue = new Queue<int>();
        queue.Enqueue(idx);
        var amounts = new Dictionary<int, int> { { idx, amount } };
        bool first = true;
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            if (_hp[cell] <= 0) continue;
            bool wasFever = IsFever(b);
            bool broke = Strike(b, cell, amounts[cell], !first);
            first = false;
            if (!broke) continue;
            if (Cleared) return;
            if (!wasFever && IsFever(b)) Emit("fever");
            if (!IsFever(b)) continue;
            foreach (int nb in _neighbors[cell])
            {
                if (_hp[nb] > 0 && _solid[nb] == 0 && !amounts.ContainsKey(nb))
                {
                    amounts[nb] = 1;
                    queue.Enqueue(nb);
                }
            }
        }
    }

    /// 셀 하나를 깎는다. 부서졌으면 true.
    private bool Strike(SimBall b, int idx, int amount, bool chained)
    {
        _hp[idx] = Math.Max(0, _hp[idx] - amount);
        Score += (int)C("score_hit");
        if (RecordEvents) _events.Add(new GDict { { "type", "hit" }, { "cell", idx }, { "hp", _hp[idx] }, { "max_hp", _maxHp[idx] } });
        if (_hp[idx] > 0) return false;
        Destroyed++;
        int points = (int)Math.Round(C("score_destroy_per_hp") * _maxHp[idx] * Multiplier(b.Combo), MidpointRounding.AwayFromZero);
        Score += points;
        b.Combo++;
        BestCombo = Math.Max(BestCombo, b.Combo);
        bool landmark = _landmark[idx];
        if (RecordEvents) _events.Add(new GDict { { "type", "destroyed" }, { "cell", idx }, { "landmark", landmark }, { "points", points }, { "chained", chained } });
        if (_itemInCell.TryGetValue(idx, out string type))
        {
            _itemInCell.Remove(idx);
            SpawnItem(type, _centers[idx]);
        }
        if (landmark)
        {
            _landmarksLeft--;
            if (_landmarksLeft <= 0)
            {
                Cleared = true;
                Emit("cleared");
            }
        }
        if (!Finale && !Cleared && _breakable - Destroyed <= (int)C("finale_cells"))
        {
            Finale = true;
            Emit("finale");
            DropBolt();
        }
        return true;
    }

    /// 아이템은 곧게 패들 쪽으로 내려온다. 패들로 받으면 발동하고, 놓치면 사라진다.
    private void StepItems()
    {
        if (Items.Count == 0) return;
        double half = PaddleWidth() / 2.0;
        double top = C("paddle_y") + C("paddle_thickness") / 2.0;
        var snapshot = new List<GDict>(Items.Count);
        foreach (Variant v in Items) snapshot.Add(v.AsGodotDictionary());
        foreach (GDict it in snapshot)
        {
            Vector2 pos = it["pos"].AsVector2();
            pos.Y = (float)(pos.Y - C("item_speed") * Step);
            it["pos"] = pos;
            string type = it["type"].AsString();
            if (pos.Y <= top + 20.0 && pos.Y >= top - C("paddle_thickness") - 20.0 && Math.Abs(pos.X - PaddleX) <= half + 24.0)
            {
                Items.Remove(it);
                if (type != ItemNarrow) Score += (int)C("score_item");
                if (RecordEvents) _events.Add(new GDict { { "type", "item_caught" }, { "id", it["id"] }, { "type_of", type } });
                ApplyItem(type);
            }
            else if (pos.Y < C("paddle_y") - C("fall_margin"))
            {
                Items.Remove(it);
                if (RecordEvents) _events.Add(new GDict { { "type", "item_gone" }, { "id", it["id"] } });
                if (type == ItemBolt) _boltRetry = C("bolt_retry"); // 놓친 번개는 잠시 뒤 다시 내려온다
            }
        }
    }

    /// 판을 시작하기 전에 골라 온 출발 아이템. 판 밖의 것이 판정에 들어오는 길은 이것 하나다(docs/18_character_items.md).
    private void ApplyLoadout(string gear)
    {
        switch (gear)
        {
            case GearSpareBall:
                Lives++;
                break;
            case GearShield:
                Shield = 1;
                break;
            case GearWideStart:
                WideLeft = C("gear_wide_seconds");
                break;
            case GearMultiStart:
                _multiStart = true;
                break;
        }
    }

    /// 아이템의 효과를 낸다. 테스트가 직접 부르기도 해서 열어 두었다.
    public void ApplyItem(string type)
    {
        switch (type)
        {
            case ItemMulti:
                // 날고 있는 공마다 양옆으로 하나씩 더 나온다
                float spread = (float)DegToRad(C("multiball_spread_deg"));
                foreach (var b in _balls.ToArray())
                {
                    if (b.State != Flying) continue;
                    foreach (float sign in new[] { -1.0f, 1.0f })
                    {
                        if (_balls.Count >= (int)C("max_balls")) return;
                        var extra = new SimBall
                        {
                            Id = _nextId++,
                            State = Flying,
                            Pos = b.Pos,
                            Vel = b.Vel.Rotated(spread * sign),
                            Skipping = b.Skipping,
                        };
                        KeepMinAngle(extra);
                        _balls.Add(extra);
                    }
                }
                break;
            case ItemWide:
                WideLeft = C("wide_seconds");
                NarrowLeft = 0.0;
                break;
            case ItemNarrow:
                NarrowLeft = C("narrow_seconds");
                WideLeft = 0.0;
                break;
            case ItemStorm:
                // 날고 있는 공이 그 자리에서 사방으로 흩어진다. 공이 여럿이면 고루 나눠 낸다. 한도까지만 나온다.
                var flying = _balls.FindAll(x => x.State == Flying);
                if (flying.Count == 0) break;
                int room = Math.Min((int)C("storm_balls"), (int)C("max_balls") - _balls.Count);
                for (int i = 0; i < room; i++)
                {
                    SimBall from = flying[i % flying.Count];
                    int share = (room - i % flying.Count + flying.Count - 1) / flying.Count;
                    var extra = new SimBall
                    {
                        Id = _nextId++,
                        State = Flying,
                        Pos = from.Pos,
                        Vel = from.Vel.Rotated((float)(Math.Tau * (i / flying.Count + 1) / (share + 1))),
                        Skipping = from.Skipping,
                    };
                    KeepMinAngle(extra);
                    _balls.Add(extra);
                }
                break;
            case ItemLife:
                Lives++;
                break;
            case ItemShield:
                Shield = Math.Min(Shield + 1, (int)C("shield_max", 1.0));
                break;
            case ItemWreck:
                WreckLeft = C("wreck_seconds", 10.0);
                break;
            case ItemBolt:
                // 남은 셀을 위에서부터 차례로 내리친다
                _strikes.Clear();
                for (int i = 0; i < _hp.Length; i++)
                    if (_hp[i] > 0 && _solid[i] == 0) _strikes.Add(i);
                _strikes.Sort((a, b) => _centers[a].Y != _centers[b].Y ? _centers[b].Y.CompareTo(_centers[a].Y) : a.CompareTo(b));
                _strikeWait = 0.0;
                break;
        }
    }

    /// 번개 아이템을 판 가운데에서 내려보낸다.
    private void DropBolt() => SpawnItem(ItemBolt, new Vector2((float)(_width / 2.0), (float)C("bolt_drop_height")));

    private double Multiplier(int comboCount) => Math.Min(1.0 + comboCount * C("combo_step"), C("combo_max"));

    /// 공이 거의 옆으로만 가는 상태를 막는다.
    private void KeepMinAngle(SimBall b)
    {
        double speed = b.Vel.Length();
        if (speed <= 0.0) return;
        double minVy = speed * Math.Sin(DegToRad(C("min_angle_deg")));
        if (Math.Abs(b.Vel.Y) >= minVy) return;
        double sy = b.Vel.Y < 0.0f ? -1.0 : 1.0;
        double sx = b.Vel.X < 0.0f ? -1.0 : 1.0;
        b.Vel = new Vector2((float)(sx * Math.Sqrt(speed * speed - minVy * minVy)), (float)(sy * minVy));
    }

    /// 그 자리가 몇 번째 호수의 물 위인지. 물이 아니면 -1. 물 위를 지나는 통로(다리)는 물이 아니다.
    private int LakeAt(Vector2 p)
    {
        for (int i = 0; i < _lakes.Length; i++)
        {
            if (!_lakeBoxes[i].HasPoint(p)) continue;
            if (!Inside(p, _lakes[i])) continue;
            foreach (var c in _corridors)
                if (Inside(p, c)) return -1;
            return i;
        }
        return -1;
    }

    private void BuildGrid()
    {
        for (int i = 0; i < _cells.Length; i++) AddToGrid(_grid, _cells[i], i);
    }

    /// 서로 맞닿은 셀을 찾아 둔다. 작은 길 하나를 사이에 둔 셀끼리가 이웃이다.
    private void BuildNeighbors()
    {
        float reach = (float)C("chain_radius");
        int n = _cells.Length;
        var boxes = new Rect2[n];
        _centers = new Vector2[n];
        _neighbors = new List<int>[n];
        for (int i = 0; i < n; i++)
        {
            boxes[i] = Bounds(_cells[i]).Grow(reach);
            _centers[i] = Center(_cells[i]);
            _neighbors[i] = new List<int>();
        }
        for (int i = 0; i < n; i++)
        {
            Vector2[] a = _cells[i];
            for (int j = i + 1; j < n; j++)
            {
                if (!boxes[i].Intersects(boxes[j])) continue;
                Vector2[] b = _cells[j];
                if (!Near(a, b, reach) && !Near(b, a, reach)) continue;
                _neighbors[i].Add(j);
                _neighbors[j].Add(i);
            }
        }
    }

    /// a 의 꼭짓점 가운데 하나라도 b 의 둘레에서 reach 안에 있는지.
    private static bool Near(Vector2[] a, Vector2[] b, float reach)
    {
        foreach (Vector2 p in a)
            if (ClosestOnOutline(b, p).DistanceTo(p) <= reach) return true;
        return false;
    }

    private static int Key(Vector2 p) =>
        Math.Max(0, (int)Math.Floor(p.X / Grid)) + Math.Max(0, (int)Math.Floor(p.Y / Grid)) * 4096;

    private static Vector2 ClosestOnSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 n = b - a;
        float l2 = n.LengthSquared();
        if (l2 < 1e-20f) return a;
        float d = n.Dot(p - a) / l2;
        if (d <= 0.0f) return a;
        if (d >= 1.0f) return b;
        return a + n * d;
    }

    private static Vector2 ClosestOnOutline(Vector2[] pts, Vector2 p)
    {
        Vector2 best = pts[0];
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 q = ClosestOnSegment(p, pts[i], pts[(i + 1) % pts.Length]);
            float d = q.DistanceSquaredTo(p);
            if (d < bestD)
            {
                bestD = d;
                best = q;
            }
        }
        return best;
    }

    /// 점이 다각형 안에 있는지. 점에서 오른쪽으로 그은 반직선이 변을 홀수 번 지나면 안이다.
    private static bool Inside(Vector2 p, Vector2[] pts)
    {
        bool inside = false;
        for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }

    private static Vector2 Center(Vector2[] pts)
    {
        Vector2 c = Vector2.Zero;
        foreach (Vector2 p in pts) c += p;
        return c / pts.Length;
    }

    private static Rect2 Bounds(Vector2[] pts)
    {
        var r = new Rect2(pts[0], Vector2.Zero);
        foreach (Vector2 p in pts) r = r.Expand(p);
        return r;
    }
}
