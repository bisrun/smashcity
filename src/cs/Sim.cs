using System;
using System.Collections.Generic;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 판 위의 공 하나.
///
/// 이름이 소문자인 것은 아직 GDScript 로 남은 화면과 테스트가 이 이름으로 읽기 때문이다. 그쪽을 옮긴 뒤 C# 식 이름으로 바꾼다.
public partial class SimBall : RefCounted
{
    public int id;
    public Vector2 pos;
    public Vector2 vel;
    public int state = Sim.Waiting;
    public double wait;
    /// 물에서 막 튀어 오른 공인지. 그 물을 벗어날 때까지는 다시 빠지지 않는다.
    public bool skipping;
    /// 패들에 닿지 않고 연속으로 부순 셀의 수
    public int combo;
    /// 마지막으로 셀을 맞힌 뒤 지난 시간 (초)
    public double idle;
    /// 끌려가고 있는 셀. 없으면 -1
    public int target = -1;
    public double retarget_in;
    /// 호수에서 갈라져 나온 덤 공인지. 덤 공은 정해진 횟수만큼 튕기면 사라진다.
    public bool temporary;
    public int bounces_left;
    /// 사라질 차례가 된 공
    public bool gone;
    /// 빠져 있는 호수의 번호와, 물에서 나온 뒤 다시 빠지지 않는 남은 시간
    public int lake = -1;
    public double grace;
}

/// 한 판의 판정. 공, 패들, 셀, 아이템의 상태를 고정 간격으로 진행시킨다.
///
/// 장면에 의존하지 않는다. 같은 스테이지와 밸런스 값에 같은 패들 입력을 주면 늘 같은 결과가 나온다.
/// 좌표는 지도 좌표다. x는 0에서 판 가로까지, y는 기준선 쪽이 0이고 화면 위쪽으로 커진다.
/// 패들은 y가 음수인 강 쪽에 있다.
///
/// 쓰는 법: step()을 Step 초마다 한 번 부르고, 그 전에 set_paddle()로 패들 위치를 준다.
/// 일어난 일은 take_events()로 가져간다.
///
/// 계산의 자릿수는 GDScript 판을 따른다: 낱수는 double, 벡터의 성분은 float 다.
/// 이름이 소문자인 것은 아직 GDScript 로 남은 화면과 테스트가 이 이름으로 부르기 때문이다. 그쪽을 옮긴 뒤 C# 식 이름으로 바꾼다.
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
    public const string ItemFire = "fire";
    public const string ItemLife = "life";
    /// 마무리 단계에 하늘에서 내려오는 번개. 받으면 남은 셀을 차례로 내리친다.
    public const string ItemBolt = "bolt";
    /// 받으면 손해인 아이템. 패들이 잠깐 좁아진다. 피해야 한다.
    public const string ItemNarrow = "narrow";
    /// 방어막: 놓친 공을 한 번 받아 준다. 레킹볼: 잠깐 동안 한 번에 두 칸씩 깎는다.
    public const string ItemShield = "shield";
    public const string ItemWreck = "wreck";
    // 출발 아이템. cfg["loadout"] 에 하나를 적어 넘긴다.
    public const string GearSpareBall = "spare_ball";
    public const string GearShield = "shield";
    public const string GearWideStart = "wide_start";
    public const string GearMultiStart = "multi_start";

    /// 하늘에서 떨어지는 아이템의 기본 비율. 스테이지가 값(sky_items)으로 바꿀 수 있다.
    private static readonly (string, double)[] SkyItems = { ("multi", 3.0), ("wide", 2.0), ("fire", 2.0), ("narrow", 3.0), ("life", 0.5) };

    public GodotObject stage;
    public GDict cfg;
    /// 일어난 일을 적어 둘지. 화면 없이 봇만 돌릴 때는 꺼서 쓸데없는 일을 줄인다. 판정 결과는 달라지지 않는다.
    public bool record_events = true;

    /// C# 쪽에서 공과 판의 크기를 변환 없이 읽는 길
    public IReadOnlyList<SimBall> BallList => _balls;
    public double Width => _width;

    private int[] _hp = Array.Empty<int>();
    private int[] _maxHp = Array.Empty<int>();
    /// 부서지지 않는 셀인지. 공은 튕겨 나오기만 한다. 지금의 스테이지에는 없다(docs/03_map_conversion.md).
    private byte[] _solid = Array.Empty<byte>();
    private readonly List<SimBall> _balls = new();
    /// 떨어지고 있는 아이템. 각 원소: {id: int, type: String, pos: Vector2}
    public GArray items = new();
    public double ball_radius;
    public double paddle_x;
    public int score;
    /// 호수에 빠진 횟수
    public int falls;
    public int lives;
    /// 공을 다 잃어 판이 끝났는지
    public bool over;
    public int destroyed;
    public double elapsed;
    public bool cleared;
    /// 넓은 패들, 불공, 좁은 패들의 남은 시간 (초)
    public double wide_left;
    public double fire_left;
    /// 레킹볼이 남은 시간, 남은 방어막의 수
    public double wreck_left;
    private bool _multiStart;
    /// 한 공이 패들에 닿지 않고 연달아 부순 수의 최고 기록
    public int best_combo;
    public int shield;
    public double narrow_left;
    /// 시간이 흘러 빨라진 단계. 0부터.
    public int speed_tier;
    /// 판이 길어져 몰아치는 단계에 들어갔는지. 아이템이 쏟아진다.
    public bool rush;
    /// 남은 셀이 얼마 없어 마무리 단계에 들어갔는지
    public bool finale;

    public int[] cell_hp => _hp;
    public int[] cell_max_hp => _maxHp;
    public byte[] cell_solid => _solid;

    /// 판 위의 공들. 부를 때마다 새 목록을 만들어 주지만 안의 공은 같은 것이다.
    public GArray balls
    {
        get
        {
            var a = new GArray();
            foreach (var b in _balls) a.Add(b);
            return a;
        }
    }

    // 첫 번째 공을 가리키는 지름길. 공이 하나뿐인 상황과 테스트에서 쓴다.
    public Vector2 ball_pos
    {
        get => _balls.Count > 0 ? _balls[0].pos : Vector2.Zero;
        set { if (_balls.Count > 0) _balls[0].pos = value; }
    }
    public Vector2 ball_vel
    {
        get => _balls.Count > 0 ? _balls[0].vel : Vector2.Zero;
        set { if (_balls.Count > 0) _balls[0].vel = value; }
    }
    public int ball_state => _balls.Count > 0 ? _balls[0].state : Waiting;
    public int combo
    {
        get => _balls.Count > 0 ? _balls[0].combo : 0;
        set { if (_balls.Count > 0) _balls[0].combo = value; }
    }

    /// 깨지지 않는 벽의 조각들. 공은 튕기기만 한다. 각 원소는 얇은 사각형이다.
    public GArray walls
    {
        get
        {
            var a = new GArray();
            foreach (var w in _walls) a.Add(w);
            return a;
        }
    }
    /// 벽에 난 구멍의 양 끝. 각 원소: [Vector2, Vector2]
    public GArray gates = new();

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

    public Sim(GodotObject pStage, GDict pCfg, GDict design = null)
    {
        setup(pStage, pCfg, design ?? new GDict());
    }

    /// 판을 차린다. GDScript 는 인자를 받는 생성자를 부르지 못해서 new() 뒤에 이것을 부른다.
    /// design 은 스테이지의 수작업 기획(design.json)이다. 비어 있으면 아이템 없이 돈다.
    public void setup(GodotObject pStage, GDict pCfg, GDict design)
    {
        stage = pStage;
        cfg = pCfg;
        foreach (var key in cfg.Keys)
        {
            Variant v = cfg[key];
            if (v.VariantType == Variant.Type.Float || v.VariantType == Variant.Type.Int)
                _c[key.AsString()] = v.AsDouble();
        }
        if (cfg.ContainsKey("sky_items"))
        {
            var table = cfg["sky_items"].AsGodotDictionary();
            var list = new List<(string, double)>();
            foreach (var key in table.Keys) list.Add((key.AsString(), table[key].AsDouble()));
            _skyTable = list.ToArray();
        }
        if (cfg.ContainsKey("forest_area_steps"))
        {
            var steps = cfg["forest_area_steps"].AsGodotArray();
            _forestSteps = new double[steps.Count];
            for (int i = 0; i < steps.Count; i++) _forestSteps[i] = steps[i].AsDouble();
        }

        _width = stage.Get("width").AsDouble();
        _height = stage.Get("height").AsDouble();
        ball_radius = stage.Get("ball_diameter").AsDouble() / 2.0;
        var cells = stage.Get("cells").AsGodotArray();
        int n = cells.Count;
        _cells = new Vector2[n][];
        _landmark = new bool[n];
        _park = new bool[n];
        _hp = new int[n];
        _maxHp = new int[n];
        _solid = new byte[n];
        int bonus = (int)C("cell_hp_bonus", 0.0);
        for (int i = 0; i < n; i++)
        {
            var c = cells[i].AsGodotDictionary();
            _cells[i] = c["points"].AsVector2Array();
            _landmark[i] = c["landmark"].AsBool();
            _park[i] = IsPark(c);
            bool solid = c.ContainsKey("solid") && c["solid"].AsBool();
            _solid[i] = (byte)(solid && !_landmark[i] ? 1 : 0);
            int hp = _landmark[i] ? (int)C("landmark_hp") : c["hp"].AsInt32() + bonus;
            if (_park[i]) hp = forest_hp(_cells[i]);
            _hp[i] = hp;
            _maxHp[i] = hp;
            if (_landmark[i]) _landmarksLeft++;
            if (_solid[i] == 0) _breakable++;
        }
        var lakes = stage.Get("lakes").AsGodotArray();
        _lakes = new Vector2[lakes.Count][];
        _lakeBoxes = new Rect2[lakes.Count];
        _lakeCenters = new Vector2[lakes.Count];
        for (int i = 0; i < lakes.Count; i++)
        {
            _lakes[i] = lakes[i].AsGodotDictionary()["points"].AsVector2Array();
            _lakeBoxes[i] = Bounds(_lakes[i]);
            _lakeCenters[i] = Center(_lakes[i]);
        }
        var corridors = stage.Get("corridors").AsGodotArray();
        _corridors = new Vector2[corridors.Count][];
        for (int i = 0; i < corridors.Count; i++) _corridors[i] = corridors[i].AsVector2Array();

        BuildGrid();
        BuildNeighbors();
        if (design.ContainsKey("items"))
        {
            foreach (Variant item in design["items"].AsGodotArray())
            {
                var it = item.AsGodotDictionary();
                var at = it["at"].AsGodotArray();
                int cell = cell_at(new Vector2((float)at[0].AsDouble(), (float)at[1].AsDouble()));
                if (cell >= 0 && !_landmark[cell]) _itemInCell[cell] = it["type"].AsString();
            }
        }
        if (design.ContainsKey("walls"))
        {
            foreach (Variant w in design["walls"].AsGodotArray()) BuildWall(w.AsGodotDictionary());
        }
        lives = (int)C("lives");
        ApplyLoadout(cfg.ContainsKey("loadout") ? cfg["loadout"].AsString() : "");
        _rng.Seed = (ulong)(long)C("seed");
        paddle_x = _width / 2.0;
        _dropIn = C("drop_interval_start");
        AddWaitingBall(C("launch_delay"));
    }

    private double C(string key) => _c[key];

    private double C(string key, double fallback) => _c.TryGetValue(key, out double v) ? v : fallback;

    /// 패들의 가운데 x를 정한다. 판 밖으로 나가지 않게 잘린다.
    public void set_paddle(double x)
    {
        double half = paddle_width() / 2.0;
        paddle_x = Math.Clamp(x, half, _width - half);
    }

    /// 지금의 패들 폭. 넓은 패들 아이템이 켜져 있으면 넓다.
    public double paddle_width()
    {
        double factor = 1.0;
        if (wide_left > 0.0) factor = C("wide_factor");
        else if (narrow_left > 0.0) factor = C("narrow_factor");
        return C("paddle_width") * factor;
    }

    /// 지난 take_events() 뒤에 일어난 일을 돌려주고 비운다.
    /// 종류: hit{cell,hp,max_hp}, destroyed{cell,landmark}, paddle, launch, splash{pos}, emerge{pos},
    ///       ball_lost{ball}, lost, over, cleared, item_spawn{id,type_of,pos}, item_caught{id,type_of}, item_gone{id},
    ///       fever, finale, wall{pos}, bolt{cell,pos}, speed_up{tier}, rush, ball_split{ball,pos}, ball_faded{ball,pos},
    ///       thud{cell,pos}, shield_used{pos}
    /// destroyed 에는 points(얻은 점수)와 chained(연쇄로 부서졌는지)가 함께 온다.
    public GArray take_events()
    {
        var o = _events;
        _events = new GArray();
        return o;
    }

    private void Emit(string type)
    {
        if (record_events) _events.Add(new GDict { { "type", type } });
    }

    /// 화면에 보여 줄 콤보 배율. 공이 여럿이면 가장 높은 것.
    public double combo_multiplier()
    {
        int best = 0;
        foreach (var b in _balls) best = Math.Max(best, b.combo);
        return Multiplier(best);
    }

    /// 부술 수 있는 셀의 수.
    public int breakable_count() => _breakable;

    /// 숲이 버티는 횟수. 넓은 숲일수록 오래 버틴다: 작은 쉼터 1, 보통 숲 2, 큰 숲 3.
    /// 넓이의 경계는 forest_area_steps 에 있고, forest_hp 를 넘지 않는다.
    public int forest_hp(Vector2[] points)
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
        foreach (double step in _forestSteps)
            if (area >= step) hp++;
        return Math.Min(hp, (int)C("forest_hp"));
    }

    /// 숲이나 공원인 셀인지. 실제로 건물이 없던 낮은 구획이 그렇다. 화면도 같은 기준으로 그린다.
    public static bool IsPark(GDict cell)
    {
        bool empty = cell.ContainsKey("empty") && cell["empty"].AsBool();
        int hp = cell.ContainsKey("hp") ? cell["hp"].AsInt32() : 1;
        bool landmark = cell.ContainsKey("landmark") && cell["landmark"].AsBool();
        return empty && hp <= 1 && !landmark;
    }

    /// 지금의 공 속도. 셀을 부술수록, 그리고 시간이 흐를수록 빨라진다.
    public double ball_speed()
    {
        double progress = destroyed / Math.Max(1.0, _breakable);
        return C("ball_speed") * (1.0 + C("speed_gain") * progress) * (1.0 + C("time_speed_gain") * speed_tier);
    }

    /// 그 공이 달아올랐는지. 달아오른 공이 부순 셀은 맞닿은 셀까지 깎는다.
    public bool is_fever(SimBall b) => b.combo >= (int)C("fever_combo");

    /// 판 위에 달아오른 공이 하나라도 있는지.
    public bool any_fever()
    {
        foreach (var b in _balls)
            if (is_fever(b)) return true;
        return false;
    }

    /// 셀에 든 아이템의 종류. 없으면 빈 문자열.
    public string item_in_cell(int cell) => _itemInCell.TryGetValue(cell, out string t) ? t : "";

    /// 그 자리의 셀 번호. 어느 셀 안도 아니면 가장 가까운 셀.
    public int cell_at(Vector2 p)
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

    public void step()
    {
        if (cleared || over) return;
        elapsed += Step;
        wide_left = Math.Max(0.0, wide_left - Step);
        fire_left = Math.Max(0.0, fire_left - Step);
        wreck_left = Math.Max(0.0, wreck_left - Step);
        narrow_left = Math.Max(0.0, narrow_left - Step);
        StepPressure();
        foreach (var b in _balls.ToArray())
        {
            StepBall(b);
            if (cleared) return;
        }
        StepItems();
        if (cleared) return;
        if (_boltRetry > 0.0)
        {
            _boltRetry -= Step;
            if (_boltRetry <= 0.0) DropBolt();
        }
        if (_strikes.Count > 0)
        {
            _strikeWait -= Step;
            while (_strikeWait <= 0.0 && _strikes.Count > 0 && !cleared)
            {
                int cell = _strikes[0];
                _strikes.RemoveAt(0);
                if (_hp[cell] > 0)
                {
                    if (record_events) _events.Add(new GDict { { "type", "bolt" }, { "cell", cell }, { "pos", _centers[cell] } });
                    Strike(_sky, cell, _hp[cell], true);
                    _strikeWait += C("bolt_interval");
                }
            }
            if (cleared) return;
        }
        if (_balls.Count == 0) LoseLife();
    }

    /// 판이 길어질수록 조여 온다. 일정 시간마다 공이 빨라지고, 하늘에서 아이템이 점점 자주 떨어진다.
    /// 한참 지나면 몰아치는 단계에 들어가 아이템이 쏟아진다.
    private void StepPressure()
    {
        int tier = Math.Min((int)(elapsed / C("time_speed_every")), (int)C("time_speed_max_tiers"));
        if (tier > speed_tier)
        {
            speed_tier = tier;
            if (record_events) _events.Add(new GDict { { "type", "speed_up" }, { "tier", tier } });
        }
        if (!rush && elapsed >= C("rush_after"))
        {
            rush = true;
            _dropIn = Math.Min(_dropIn, 0.5);
            Emit("rush");
        }
        _dropIn -= Step;
        if (_dropIn > 0.0) return;
        _dropIn = rush
            ? C("rush_drop_interval")
            : Lerp(C("drop_interval_start"), C("drop_interval_end"), Math.Clamp(elapsed / C("drop_ramp_seconds"), 0.0, 1.0));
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
        items.Add(new GDict { { "id", id }, { "type", type }, { "pos", pos } });
        if (record_events) _events.Add(new GDict { { "type", "item_spawn" }, { "id", id }, { "type_of", type }, { "pos", pos } });
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static double DegToRad(double deg) => deg * (Math.PI / 180.0);

    private void StepBall(SimBall b)
    {
        double paddleY = C("paddle_y");
        if (b.state == Waiting)
        {
            b.pos = HoldPosition();
            b.wait -= Step;
            if (b.wait <= 0.0)
            {
                double a = DegToRad(C("launch_angle_deg")) * (lives % 2 == 1 ? 1.0 : -1.0);
                b.vel = new Vector2((float)Math.Sin(a), (float)Math.Cos(a)) * (float)ball_speed();
                b.state = Flying;
                Emit("launch");
                if (_multiStart)
                {
                    // 출발 아이템: 첫 발사가 세 갈래로 나간다
                    _multiStart = false;
                    _apply_item(ItemMulti);
                }
            }
            return;
        }
        if (b.state == Sunk)
        {
            b.wait -= Step;
            if (b.wait <= 0.0) Emerge(b);
            return;
        }

        double speed = ball_speed();
        b.idle += Step;
        b.vel.Y = (float)(b.vel.Y - C("gravity") * Step);
        Steer(b);
        b.vel = b.vel.Normalized() * (float)speed;
        int subs = Math.Max(1, (int)Math.Ceiling(speed * Step / (ball_radius * 0.5)));
        float dt = (float)(Step / subs);
        for (int i = 0; i < subs; i++)
        {
            b.pos += b.vel * dt;
            CollideWalls(b);
            CollidePaddle(b);
            CollideBarriers(b);
            CollideCells(b);
            if (cleared) return;
        }
        if (b.gone)
        {
            // 덤 공이 정해진 횟수만큼 튕겼다
            _balls.Remove(b);
            if (record_events) _events.Add(new GDict { { "type", "ball_faded" }, { "ball", b.id }, { "pos", b.pos } });
            return;
        }
        double floor = paddleY - C("fall_margin");
        if (b.pos.Y < floor && shield > 0 && !b.temporary)
        {
            // 방어막이 한 번 받아 준다
            shield--;
            b.pos.Y = (float)(floor + 1.0);
            b.vel.Y = Math.Abs(b.vel.Y);
            KeepMinAngle(b);
            if (record_events) _events.Add(new GDict { { "type", "shield_used" }, { "pos", b.pos } });
            return;
        }
        if (b.pos.Y < floor)
        {
            // 패들을 지나쳐 뒤로 넘어갔다
            _balls.Remove(b);
            if (record_events) _events.Add(new GDict { { "type", "ball_lost" }, { "ball", b.id } });
            return;
        }
        int lake = LakeAt(b.pos);
        if (lake < 0)
        {
            b.skipping = false;
            b.grace = Math.Max(0.0, b.grace - Step);
        }
        else if (!b.skipping && b.grace <= 0.0)
        {
            b.lake = lake;
            falls++;
            b.combo = 0;
            b.state = Sunk;
            b.vel = Vector2.Zero;
            b.wait = C("splash_delay");
            if (record_events) _events.Add(new GDict { { "type", "splash" }, { "pos", b.pos } });
        }
    }

    /// 오래 아무것도 못 맞힌 공, 또는 마무리 단계의 공을 가장 가까운 셀 쪽으로 조금씩 꺾는다.
    /// 위로 가는 공에만 건다. 내려오는 공은 건드리지 않아 패들로 받는 일은 그대로 남는다.
    private void Steer(SimBall b)
    {
        if (b.vel.Y <= 0.0f || b.pos.Y < 0.0f) return;
        if (!finale && b.idle < C("homing_after"))
        {
            b.target = -1;
            return;
        }
        b.retarget_in -= Step;
        if (b.retarget_in <= 0.0 || b.target < 0 || _hp[b.target] <= 0)
        {
            b.retarget_in = 0.25;
            b.target = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < _hp.Length; i++)
            {
                if (_hp[i] <= 0 || _solid[i] == 1) continue;
                float d = _centers[i].DistanceSquaredTo(b.pos);
                if (d < best)
                {
                    best = d;
                    b.target = i;
                }
            }
        }
        if (b.target < 0) return;
        double want = (_centers[b.target] - b.pos).Angle();
        double turn = DegToRad(finale ? C("finale_turn_deg") : C("homing_turn_deg")) * Step;
        double diff = AngleDifference(b.vel.Angle(), want);
        b.vel = b.vel.Rotated((float)Math.Clamp(diff, -turn, turn));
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
        Vector2 away = b.lake >= 0 ? b.pos - _lakeCenters[b.lake] : Vector2.Zero;
        double baseAngle = away.Length() > 1.0f ? away.Angle() : _rng.Randf() * Math.Tau;
        double spread = 0.25 + _rng.Randf() * 0.6;
        b.vel = Vector2.FromAngle((float)(baseAngle + spread)) * (float)ball_speed();
        KeepMinAngle(b);
        b.state = Flying;
        b.skipping = true;
        b.grace = C("water_grace");
        if (record_events) _events.Add(new GDict { { "type", "emerge" }, { "pos", b.pos } });
        if (_balls.Count >= (int)C("max_balls")) return;
        var extra = new SimBall
        {
            id = _nextId++,
            state = Flying,
            pos = b.pos,
            vel = Vector2.FromAngle((float)(baseAngle - spread)) * (float)ball_speed(),
        };
        KeepMinAngle(extra);
        extra.skipping = true;
        extra.grace = b.grace;
        extra.temporary = true;
        extra.bounces_left = (int)C("lake_extra_bounces");
        _balls.Add(extra);
        if (record_events) _events.Add(new GDict { { "type", "ball_split" }, { "ball", extra.id }, { "pos", b.pos } });
    }

    /// 공이 무언가에 튕겼다. 덤 공은 튕길 때마다 수명이 준다.
    private static void Bounced(SimBall b)
    {
        if (!b.temporary) return;
        b.bounces_left--;
        if (b.bounces_left <= 0) b.gone = true;
    }

    private Vector2 HoldPosition() =>
        new((float)paddle_x, (float)(C("paddle_y") + C("paddle_thickness") / 2.0 + ball_radius + 2.0));

    private SimBall AddWaitingBall(double seconds)
    {
        var b = new SimBall { id = _nextId++, state = Waiting, wait = seconds, pos = HoldPosition() };
        _balls.Add(b);
        return b;
    }

    /// 판 위의 공이 하나도 남지 않았다. 목숨 하나를 잃는다.
    private void LoseLife()
    {
        lives--;
        wide_left = 0.0;
        fire_left = 0.0;
        wreck_left = 0.0;
        narrow_left = 0.0;
        Emit("lost");
        if (lives <= 0)
        {
            over = true;
            Emit("over");
            return;
        }
        AddWaitingBall(C("respawn_delay"));
    }

    private void CollideWalls(SimBall b)
    {
        bool hit = false;
        if (b.pos.X < ball_radius)
        {
            b.pos.X = (float)ball_radius;
            b.vel.X = Math.Abs(b.vel.X);
            hit = true;
        }
        else if (b.pos.X > _width - ball_radius)
        {
            b.pos.X = (float)(_width - ball_radius);
            b.vel.X = -Math.Abs(b.vel.X);
            hit = true;
        }
        if (b.pos.Y > _height - ball_radius)
        {
            b.pos.Y = (float)(_height - ball_radius);
            b.vel.Y = -Math.Abs(b.vel.Y);
            hit = true;
        }
        if (!hit) return;
        KeepMinAngle(b);
        Bounced(b);
    }

    private void CollidePaddle(SimBall b)
    {
        if (b.vel.Y >= 0.0f) return;
        double half = paddle_width() / 2.0;
        double thick = C("paddle_thickness");
        double top = C("paddle_y") + thick / 2.0;
        if (b.pos.Y - ball_radius > top || b.pos.Y < top - thick) return;
        double off = b.pos.X - paddle_x;
        if (Math.Abs(off) > half + ball_radius * 0.6) return;
        // 맞은 자리가 가운데에서 멀수록 옆으로 눕는다
        double a = Math.Clamp(off / half, -1.0, 1.0) * DegToRad(C("paddle_max_angle_deg"));
        b.vel = new Vector2((float)Math.Sin(a), (float)Math.Cos(a)) * (float)ball_speed();
        b.pos.Y = (float)(top + ball_radius);
        b.combo = 0;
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
            return ball_radius + d;
        }
        if (d < ball_radius)
        {
            n = (p - q) / (float)d;
            return ball_radius - d;
        }
        return 0.0;
    }

    /// 깨지지 않는 벽에 튕긴다. 벽은 깎이지 않는다.
    private void CollideBarriers(SimBall b)
    {
        if (!_wallGrid.TryGetValue(Key(b.pos), out var bucket)) return;
        double bestDepth = 0.0;
        Vector2 bestN = Vector2.Zero;
        foreach (int idx in bucket)
        {
            double depth = Penetration(_walls[idx], b.pos, out Vector2 n);
            if (depth > bestDepth)
            {
                bestDepth = depth;
                bestN = n;
            }
        }
        if (bestDepth <= 0.0) return;
        b.pos += bestN * (float)bestDepth;
        if (b.vel.Dot(bestN) < 0.0f)
        {
            b.vel = b.vel.Bounce(bestN);
            KeepMinAngle(b);
            Bounced(b);
        }
        if (record_events) _events.Add(new GDict { { "type", "wall" }, { "pos", b.pos } });
    }

    /// 벽 하나를 세운다. around 가 가리키는 셀에서 작은 길로 이어진 셀들을 둘러싸고, gap_toward 쪽에 구멍을 낸다.
    /// 둘레는 그 셀들을 감싸는 볼록한 윤곽이다. 구획이 큰 도로로 둘러싸여 있으면 벽은 큰 도로의 한쪽 면을 따라 서게 된다.
    private void BuildWall(GDict w)
    {
        var around = w["around"].AsGodotArray();
        int start = cell_at(new Vector2((float)around[0].AsDouble(), (float)around[1].AsDouble()));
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
        if (ends.Count >= 2) gates.Add(new GArray { ends[0], ends[1] });
        _wallGrid.Clear();
        for (int i = 0; i < _walls.Count; i++) AddToGrid(_wallGrid, _walls[i], i);
    }

    private void AddToGrid(Dictionary<int, List<int>> grid, Vector2[] pts, int index)
    {
        Rect2 box = Bounds(pts).Grow((float)(ball_radius + 8.0));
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
        if (b.pos.Y < -ball_radius || b.pos.Y > _height + ball_radius) return;
        if (!_grid.TryGetValue(Key(b.pos), out var bucket)) return;
        int best = -1;
        double bestDepth = 0.0;
        Vector2 bestN = Vector2.Zero;
        foreach (int idx in bucket)
        {
            if (_hp[idx] <= 0) continue;
            double depth = Penetration(_cells[idx], b.pos, out Vector2 n);
            if (depth > bestDepth)
            {
                bestDepth = depth;
                bestN = n;
                best = idx;
            }
        }
        if (best < 0) return;
        // 불공은 보통 셀과 숲을 한 번에 부수고 그대로 지나간다. 랜드마크와 깨지지 않는 셀에서는 보통 공처럼 튕긴다.
        if (fire_left > 0.0 && !_landmark[best] && _solid[best] == 0)
        {
            Damage(b, best, _hp[best]);
            return;
        }
        b.pos += bestN * (float)bestDepth;
        if (b.vel.Dot(bestN) < 0.0f)
        {
            b.vel = b.vel.Bounce(bestN);
            KeepMinAngle(b);
            Bounced(b);
        }
        Damage(b, best, hit_power(b, best));
    }

    /// 공이 셀을 한 번 때릴 때 깎는 양. 공과 벽돌의 관계는 docs/02_core_gameplay.md 의 표에 있다.
    public int hit_power(SimBall b, int idx)
    {
        // 달아오른 공은 숲을 한 번에 태운다
        if (is_fever(b) && _park[idx] && !_landmark[idx]) return _hp[idx];
        return wreck_left > 0.0 ? 2 : 1;
    }

    private void Damage(SimBall b, int idx, int amount)
    {
        if (_solid[idx] == 1)
        {
            // 깨지지 않는 셀이다. 공이 튕겨 나올 뿐이다.
            if (record_events) _events.Add(new GDict { { "type", "thud" }, { "cell", idx }, { "pos", b.pos } });
            return;
        }
        b.idle = 0.0;
        // 달아오른 공이 부순 셀은 맞닿은 셀을 한 번씩 깎고, 그렇게 부서진 셀도 다시 이웃을 깎는다
        var queue = new Queue<int>();
        queue.Enqueue(idx);
        var amounts = new Dictionary<int, int> { { idx, amount } };
        bool first = true;
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            if (_hp[cell] <= 0) continue;
            bool wasFever = is_fever(b);
            bool broke = Strike(b, cell, amounts[cell], !first);
            first = false;
            if (!broke) continue;
            if (cleared) return;
            if (!wasFever && is_fever(b)) Emit("fever");
            if (!is_fever(b)) continue;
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
        score += (int)C("score_hit");
        if (record_events) _events.Add(new GDict { { "type", "hit" }, { "cell", idx }, { "hp", _hp[idx] }, { "max_hp", _maxHp[idx] } });
        if (_hp[idx] > 0) return false;
        destroyed++;
        int points = (int)Math.Round(C("score_destroy_per_hp") * _maxHp[idx] * Multiplier(b.combo), MidpointRounding.AwayFromZero);
        score += points;
        b.combo++;
        best_combo = Math.Max(best_combo, b.combo);
        bool landmark = _landmark[idx];
        if (record_events) _events.Add(new GDict { { "type", "destroyed" }, { "cell", idx }, { "landmark", landmark }, { "points", points }, { "chained", chained } });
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
                cleared = true;
                Emit("cleared");
            }
        }
        if (!finale && !cleared && _breakable - destroyed <= (int)C("finale_cells"))
        {
            finale = true;
            Emit("finale");
            DropBolt();
        }
        return true;
    }

    /// 아이템은 곧게 패들 쪽으로 내려온다. 패들로 받으면 발동하고, 놓치면 사라진다.
    private void StepItems()
    {
        if (items.Count == 0) return;
        double half = paddle_width() / 2.0;
        double top = C("paddle_y") + C("paddle_thickness") / 2.0;
        var snapshot = new List<GDict>(items.Count);
        foreach (Variant v in items) snapshot.Add(v.AsGodotDictionary());
        foreach (GDict it in snapshot)
        {
            Vector2 pos = it["pos"].AsVector2();
            pos.Y = (float)(pos.Y - C("item_speed") * Step);
            it["pos"] = pos;
            string type = it["type"].AsString();
            if (pos.Y <= top + 20.0 && pos.Y >= top - C("paddle_thickness") - 20.0 && Math.Abs(pos.X - paddle_x) <= half + 24.0)
            {
                items.Remove(it);
                if (type != ItemNarrow) score += (int)C("score_item");
                if (record_events) _events.Add(new GDict { { "type", "item_caught" }, { "id", it["id"] }, { "type_of", type } });
                _apply_item(type);
            }
            else if (pos.Y < C("paddle_y") - C("fall_margin"))
            {
                items.Remove(it);
                if (record_events) _events.Add(new GDict { { "type", "item_gone" }, { "id", it["id"] } });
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
                lives++;
                break;
            case GearShield:
                shield = 1;
                break;
            case GearWideStart:
                wide_left = C("gear_wide_seconds");
                break;
            case GearMultiStart:
                _multiStart = true;
                break;
        }
    }

    /// 아이템의 효과를 낸다. 테스트가 직접 부르기도 해서 열어 두었다.
    public void _apply_item(string type)
    {
        switch (type)
        {
            case ItemMulti:
                // 날고 있는 공마다 양옆으로 하나씩 더 나온다
                float spread = (float)DegToRad(C("multiball_spread_deg"));
                foreach (var b in _balls.ToArray())
                {
                    if (b.state != Flying) continue;
                    foreach (float sign in new[] { -1.0f, 1.0f })
                    {
                        if (_balls.Count >= (int)C("max_balls")) return;
                        var extra = new SimBall
                        {
                            id = _nextId++,
                            state = Flying,
                            pos = b.pos,
                            vel = b.vel.Rotated(spread * sign),
                            skipping = b.skipping,
                        };
                        KeepMinAngle(extra);
                        _balls.Add(extra);
                    }
                }
                break;
            case ItemWide:
                wide_left = C("wide_seconds");
                narrow_left = 0.0;
                break;
            case ItemNarrow:
                narrow_left = C("narrow_seconds");
                wide_left = 0.0;
                break;
            case ItemFire:
                fire_left = C("fire_seconds");
                break;
            case ItemLife:
                lives++;
                break;
            case ItemShield:
                shield = Math.Min(shield + 1, (int)C("shield_max", 1.0));
                break;
            case ItemWreck:
                wreck_left = C("wreck_seconds", 10.0);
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
        double speed = b.vel.Length();
        if (speed <= 0.0) return;
        double minVy = speed * Math.Sin(DegToRad(C("min_angle_deg")));
        if (Math.Abs(b.vel.Y) >= minVy) return;
        double sy = b.vel.Y < 0.0f ? -1.0 : 1.0;
        double sx = b.vel.X < 0.0f ? -1.0 : 1.0;
        b.vel = new Vector2((float)(sx * Math.Sqrt(speed * speed - minVy * minVy)), (float)(sy * minVy));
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
