using System;
using System.Collections.Generic;
using Godot;
using SmashCity.Render;
using SmashCity.Ui;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 한 스테이지를 띄우는 장면. 판이 도는 동안에는 플레이 화면이고, 그 밖에는 도시를 배경으로 다른 공간이 얹힌다.
///
/// 판정은 Sim 이 하고, 이 클래스는 입력을 넘기고 결과를 화면에 옮긴다.
/// 스테이지를 바꿀 때는 장면을 다시 부른다. 다시 부른 뒤에 보여 줄 공간은 Session 에 적어 둔다.
///
/// 파일을 셋으로 나눴다. 이 파일은 판의 진행을 담는다.
///   Main.Screens.cs  공간 사이를 오가는 일 (docs/16_game_structure.md)
///   Main.Scene.cs    빛, 카메라, 패들의 탈것, 공의 모습
public partial class Main : Node3D
{
    private const string StagesPath = "res://assets/stages/stages.json";
    /// 한 프레임에 따라잡을 판정 횟수의 한도. 프레임이 끊겨도 한꺼번에 몰아서 돌지 않게 한다.
    private const int MaxStepsPerFrame = 8;
    /// 판이 끝난 뒤 스테이지 지도로 넘어가기까지의 시간 (초)
    /// 클리어하면 축하를 충분히 보여 준 뒤에 넘어간다. 게임 오버는 그보다 짧다.
    private const double ClearPause = 4.2;
    private const double OverPause = 2.6;
    private static readonly Color Ink = new("14213D");
    private static readonly Color Fire = new("FF7A3C");
    private static readonly Color Wreck = new("5B6577");
    private static readonly Color Hot = new("FFE27A");

    /// 순간의 효과를 알리는 말은 영어로 쓴다.
    private static readonly Dictionary<string, string> ItemNames = new()
    {
        ["shield"] = "SHIELD!", ["wreck"] = "WRECKING BALL!", ["multi"] = "MULTI BALL!", ["wide"] = "WIDE PADDLE!",
        ["storm"] = "BALL STORM!", ["life"] = "1 UP!", ["bolt"] = "LIGHTNING!", ["narrow"] = "OOPS! NARROW",
    };

    /// 방금 끝난 판의 결과. 장면을 다시 불러도 남아 있어 스테이지 지도에 보여 준다.
    private static GDict _lastResult = new();

    private StageData _stage;
    private GDict _cfg;
    private Sim _sim;
    private BoardView _board;
    private SaveData _save;
    private SettingsData _settings;
    private Progression _prog;
    private Hud _hud;
    private Sfx _sfx;
    private GoogleAuth _google;
    /// 이 판에 가져온 출발 아이템
    private string _gearUsed = "";
    private double _acc;
    private double _paddleTarget;
    private double _fpsTimer;
    /// 끌기를 시작한 화면 x와 그때의 패들 위치. 끌지 않는 동안은 NaN.
    private float _dragFrom = float.NaN;
    private double _dragPaddle;
    private float _shake;
    /// 연달아 부술 때 올라가는 음의 계단과, 마지막으로 부순 뒤 지난 시간
    private int _popStep;
    private double _sincePop = 99.0;
    /// 클리어 뒤에 판 위에서 터뜨릴 불꽃의 남은 수와 다음 불꽃까지의 시간
    private int _fireworks;
    private double _fireworkIn = 0.3;
    private bool _playing;
    private double _ending = -1.0;
    private string _stageId = "";
    private string _stageName = "";
    private string _cityName = "";
    private GArray _cities = new();
    private GArray _stageList = new();
    private int _regionIndex;
    private int _stageIndex;
    private int _landmark = -1;
    /// 패들이 다니는 자리: 강(river)이나 큰 도로(road)
    private string _base = "river";
    private bool _autoplay;

    private float Cfg(string key) => (float)_cfg[key].AsDouble();

    private static bool Env(string name) => OS.HasEnvironment(name);

    public override void _Ready()
    {
        _autoplay = Env("SMASHCITY_AUTOPLAY");
        _cfg = Balance.Load();
        _save = new SaveData();
        _save.Open(SaveData.DefaultPath);
        PickStage();
        string dir = $"res://assets/stages/{_stageId}/";
        _stage = StageData.LoadFile(dir + "map.json");
        if (_stage == null || _cfg.Count == 0)
        {
            _sim = null;
            return;
        }
        GDict design = Balance.Load(dir + "design.json");
        _base = design.ContainsKey("base") ? design["base"].AsString() : "river";
        // 스테이지마다 난이도 값이 다르다
        _cfg = Balance.Merged(_cfg, design);
        _prog = new Progression();
        _prog.Open(Progression.DefaultPath);
        // 출발 준비에서 고른 출발 아이템. 판정에는 시작 설정의 한 항목으로만 들어간다.
        if (Session.Gear != "")
        {
            _gearUsed = Session.Gear;
            _cfg["loadout"] = Session.Gear;
            Session.Gear = "";
        }
        _settings = new SettingsData();
        _settings.Open(SettingsData.DefaultPath);
        ApplySettings();
        _river = Cfg("river_width");
        _sim = new Sim(_stage, _cfg, design);
        _paddleTarget = _sim.PaddleX;
        for (int i = 0; i < _stage.Cells.Length; i++)
            if (_stage.Cells[i].Landmark) _landmark = i;
        SetupLight();
        if (Env("SMASHCITY_SIGHT"))
        {
            // 화면 확인용: 명소의 모양을 바꿔 띄운다
            string kind = OS.GetEnvironment("SMASHCITY_SIGHT");
            design["sight"] = new GDict { { "name", kind }, { "kind", kind }, { "color", "E8E2D4" } };
        }
        _board = new BoardView();
        if (Env("SMASHCITY_BADGE")) _board.BadgeStyle = OS.GetEnvironment("SMASHCITY_BADGE"); // 비교용: rim, plain, none
        AddChild(_board);
        // 강(큰 도로)은 공을 잃는 선에서 끝나지 않고 화면 맨 아래까지 이어진다. 패들 아래는 엄지를 올려 두는 자리이고,
        // 따로 꾸민 칸이 아니라 같은 물로 보이게 한다. 아래쪽 강가는 화면 밖에 둔다. 판정과는 무관하다.
        _board.Build(_stage, _river, Cfg("paddle_y") - Cfg("fall_margin") - WaterBelow, design, _sim.CellMaxHp);
        _board.AddWalls(_sim.Walls, _sim.Gates);
        SetupCamera();
        SetupPaddleAndBall();
        SetupUi();
        _sfx = new Sfx();
        _google = new GoogleAuth();
        AddChild(_google);
        _google.SignedIn += OnGoogleSignedIn;
        _google.Failed += OnGoogleFailed;
        AddChild(_sfx);
        GetViewport().SizeChanged += FrameCamera;
        if (_autoplay) Start();
        if (Env("SMASHCITY_SHOT")) SaveScreenshot(OS.GetEnvironment("SMASHCITY_SHOT"));
        // 화면 확인용: 잠깐 뒤 클리어 축하를 띄운다
        if (Env("SMASHCITY_ITEM")) GetTree().CreateTimer(2.5).Timeout += () => _sim.ApplyItem(OS.GetEnvironment("SMASHCITY_ITEM")); // 화면 확인용: 아이템 하나를 바로 낸다
        if (Env("SMASHCITY_DEMO_CLEAR")) GetTree().CreateTimer(1.5).Timeout += () => Finish(true);
    }

    /// 이번에 할 스테이지를 고른다. 만들어진 스테이지 가운데 아직 못 깬 첫 번째이고, 다 깼으면 첫 번째다.
    private void PickStage()
    {
        _cities = Balance.Load(StagesPath)["cities"].AsGodotArray();
        // 고른 스테이지가 있으면 그것을 띄운다. 환경 변수는 화면 확인용이다.
        string want = Session.Stage != "" ? Session.Stage : OS.GetEnvironment("SMASHCITY_STAGE");
        _stageIndex = -1;
        // 지역을 차례로 돌며 아직 못 깬 첫 스테이지를 찾는다. 다 깼으면 맨 처음으로 돌아간다.
        for (int pass = 0; pass < 2 && _stageIndex < 0; pass++)
        {
            for (int r = 0; r < _cities.Count && _stageIndex < 0; r++)
            {
                GDict city = _cities[r].AsGodotDictionary();
                GArray list = city["stages"].AsGodotArray();
                for (int i = 0; i < list.Count; i++)
                {
                    GDict s = list[i].AsGodotDictionary();
                    if (!s["ready"].AsBool()) continue;
                    string id = s["id"].AsString();
                    bool match = want != "" ? id == want : (pass == 1 || !_save.Cleared.Contains(id));
                    if (!match) continue;
                    _cityName = city["name"].AsString();
                    _stageList = list;
                    _regionIndex = r;
                    _stageIndex = i;
                    break;
                }
            }
            want = "";
        }
        GDict picked = _stageList[_stageIndex].AsGodotDictionary();
        _stageId = picked["id"].AsString();
        _stageName = picked["name"].AsString();
    }

    public override void _Process(double delta)
    {
        if (_sim == null) return;
        if (_playing)
        {
            _acc = Math.Min(_acc + delta, Sim.Step * MaxStepsPerFrame);
            while (_acc >= Sim.Step)
            {
                _acc -= Sim.Step;
                if (_autoplay) _paddleTarget = LowestBallX();
                _sim.SetPaddle(_paddleTarget);
                _sim.Tick();
            }
        }
        foreach (Variant ev in _sim.TakeEvents()) React(ev.AsGodotDictionary());
        _sincePop += delta;
        // 클리어 축하: 판 곳곳에서 불꽃이 터진다
        if (_fireworks > 0)
        {
            _fireworkIn -= delta;
            if (_fireworkIn <= 0.0)
            {
                _fireworkIn = 0.45;
                _fireworks--;
                var spot = new Vector2((float)(GD.RandRange(0.15, 0.85) * _stage.Width), (float)(GD.RandRange(0.2, 0.8) * _stage.Height));
                Color[] sparks = { UiKit.Coral, UiKit.Gold, UiKit.Mint, UiKit.Sky };
                _board.ShowDebris(spot, sparks[_fireworks % 4], true, 40);
                _board.ShowShockwave(spot, 200.0f, Colors.White);
                _sfx.Play("pop", 4 + _fireworks % 5);
            }
        }
        // 화면 흔들림
        _shake = Math.Max(0.0f, _shake - (float)delta * 60.0f);
        float amount = _settings.Values["shake"].AsBool() ? _shake : 0.0f;
        _camera.Position = _cameraHome + new Vector3((float)GD.RandRange(-1.0, 1.0), (float)GD.RandRange(-1.0, 1.0), 0.0f) * amount;
        SyncPaddle();
        SyncBalls();
        SyncItems();
        SyncHud(delta);
        if (_ending <= 0.0) return;
        _ending -= delta;
        if (_ending <= 0.0) GetTree().ReloadCurrentScene();
    }

    /// 판정이 알려 온 일 하나를 화면과 소리로 옮긴다.
    private void React(GDict e)
    {
        switch (e["type"].AsString())
        {
            case "hit":
            {
                int cell = e["cell"].AsInt32();
                int hp = e["hp"].AsInt32();
                int maxHp = e["max_hp"].AsInt32();
                _board.ShowHit(cell, hp, maxHp);
                if (hp > 0)
                {
                    _board.ShowDebris(_board.CellCenter(cell), _board.CellColor(cell), false, 6);
                    _sfx.Play("hit", Math.Clamp(maxHp - hp, 0, 4), -4.0f);
                }
                break;
            }
            case "destroyed":
            {
                int cell = e["cell"].AsInt32();
                bool landmark = e["landmark"].AsBool();
                bool chained = e["chained"].AsBool();
                Vector2 at = _board.CellCenter(cell);
                _board.ShowDebris(at, _board.CellColor(cell), landmark || chained);
                _board.ShowPopup(at, $"+{e["points"].AsInt32()}", chained ? Hot : Colors.White);
                _board.ShowDestroyed(cell);
                _shake = Math.Max(_shake, chained ? 16.0f : 9.0f);
                if (landmark)
                {
                    // 목표 건물이 무너질 때는 크게 터뜨린다
                    _board.ShowShockwave(at, 420.0f, Colors.White);
                    Color[] burst = { new("F6C53B"), new("6FB3E8"), Colors.White, new("F0645A") };
                    for (int k = 0; k < 4; k++)
                        _board.ShowDebris(at + new Vector2(Mathf.Cos(k * 1.6f), Mathf.Sin(k * 1.6f)) * 40.0f, burst[k], true, 34);
                    _shake = Math.Max(_shake, 34.0f);
                    Buzz(260);
                }
                Buzz(18);
                // 연달아 부술수록 음이 올라간다
                _popStep = _sincePop < 1.2 ? _popStep + 1 : 0;
                _sincePop = 0.0;
                _sfx.Play("pop", _popStep);
                break;
            }
            case "shield_used":
                _hud.Say("SAVED!");
                _sfx.Play("emerge");
                _board.ShowShockwave(e["pos"].AsVector2(), 160.0f, new Color("5AC8E0"));
                break;
            case "thud":
                _board.ShowThud(e["cell"].AsInt32(), e["pos"].AsVector2());
                _sfx.Play("wall", 0, -3.0f);
                break;
            case "paddle":
                _sfx.Play("paddle");
                break;
            case "wall":
                _sfx.Play("wall", 0, -6.0f);
                break;
            case "launch":
                _sfx.Play("emerge", 0, -4.0f);
                break;
            case "splash":
                _board.ShowSplash(e["pos"].AsVector2(), false);
                _sfx.Play("splash");
                break;
            case "emerge":
                _board.ShowSplash(e["pos"].AsVector2(), true);
                _sfx.Play("emerge");
                break;
            case "ball_faded":
                _sfx.Play("fade");
                break;
            case "item_caught":
            {
                string type = e["type_of"].AsString();
                _hud.Say(ItemNames.TryGetValue(type, out string name) ? name : "");
                _sfx.Play(type == "narrow" ? "bad" : "item");
                Buzz(30);
                if (type == "bolt")
                {
                    // 번개: 화면 전체가 번쩍이고 어두워진 하늘 아래 건물이 차례로 무너진다
                    _hud.Flash(new Color("FFF7B0"), 0.6);
                    _hud.Darken(Cfg("bolt_interval") * 14.0);
                    _shake = Math.Max(_shake, 30.0f);
                    Buzz(200);
                }
                break;
            }
            case "speed_up":
                _hud.Say("SPEED UP!");
                _sfx.Play("speed");
                break;
            case "rush":
                _hud.Say("RUSH!");
                _sfx.Play("fever");
                _shake = Math.Max(_shake, 18.0f);
                break;
            case "fever":
                _hud.Say("FEVER!");
                _sfx.Play("fever");
                break;
            case "finale":
                _hud.Say("FINALE!");
                _sfx.Play("fever");
                break;
            case "bolt":
            {
                Vector2 pos = e["pos"].AsVector2();
                _board.ShowBolt(pos);
                _board.ShowShockwave(pos, 150.0f, new Color("FFF7B0"));
                _board.ShowDebris(pos, Hot, true, 30);
                _hud.Flash(new Color("FFFBE0"), 0.12);
                _sfx.Play("bolt");
                _shake = Math.Max(_shake, 22.0f);
                break;
            }
            case "lost":
                _hud.Say("MISS!");
                _sfx.Play("miss");
                _shake = Math.Max(_shake, 26.0f);
                Buzz(120);
                break;
            case "cleared":
                _sfx.Play("clear");
                Finish(true);
                break;
            case "over":
                _sfx.Play("over");
                Finish(false);
                break;
        }
    }

    /// 판이 끝났다. 기록을 남기고 잠시 뒤 스테이지 지도로 넘어간다.
    private void Finish(bool cleared)
    {
        Godot.Collections.Dictionary now = Time.GetDatetimeDictFromSystem();
        string at = $"{now["month"].AsInt32():00}.{now["day"].AsInt32():00} {now["hour"].AsInt32():00}:{now["minute"].AsInt32():00}";
        _lastResult = new GDict { { "cleared", cleared }, { "score", _sim.Score }, { "rank", 0 }, { "stage", _stageId } };
        // 다시 불린 장면이 설 스테이지. 처음 하는 스테이지였으면 진행을 따르고, 이미 깬 스테이지를 다시 한 것이면 그 지역에 머문다.
        string after = Tour.StageAfter(_cities, _save.Cleared, _stageId, cleared);
        // 자동 플레이와 개발자 창에서 들어간 판은 기록에 남기지 않는다
        if (!_autoplay && !Session.Dev)
        {
            bool first = cleared && !_save.Cleared.Contains(_stageId);
            int level = _prog.LevelOf(_save.Profile["xp"].AsInt32());
            int rank = _save.AddResult(_stageId, _sim.Score, cleared, (int)_sim.Elapsed, at, _gearUsed);
            GDict gain = _prog.Reward(cleared, first, _sim.Destroyed);
            _save.AddProgress(gain["xp"].AsInt32(), gain["coins"].AsInt32(), cleared, _sim.Destroyed, _sim.BestCombo, (int)_sim.Elapsed);
            _lastResult["rank"] = rank;
            _lastResult["xp"] = gain["xp"];
            _lastResult["coins"] = gain["coins"];
            _lastResult["level_up"] = _prog.LevelOf(_save.Profile["xp"].AsInt32()) > level;
        }
        _pauseButton.Visible = false;
        _ending = cleared ? ClearPause : OverPause;
        Session.Screen = Session.Dev ? "dev" : "map";
        if (!Session.Dev) Session.Stage = after;
        _hud.Celebrate(cleared ? "CLEAR!" : "GAME OVER", $"{UiKit.Number(_sim.Score)}점", cleared);
        _fireworks = cleared ? 6 : 0;
    }

    private void Start()
    {
        _sfx?.Play("tap");
        ClearScreens();
        Session.Screen = "play";
        _hud.Visible = true;
        _pauseButton.Visible = true;
        _lastResult = new GDict();
        _playing = true;
        if (!_autoplay) _hud.ShowDragHint((float)_settings.Values["thumb_zone"].AsDouble());
    }

    /// 패들은 손가락이 닿은 자리로 튀지 않는다. 닿은 곳을 기준으로 끈 만큼만 움직인다.
    public override void _UnhandledInput(InputEvent e)
    {
        if (_sim == null || !_playing) return;
        if (e is InputEventScreenTouch or InputEventScreenDrag) Ripple(e is InputEventScreenTouch t ? t.Position : ((InputEventScreenDrag)e).Position, e is InputEventScreenTouch);
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } mb) Ripple(mb.Position, true);
        else if (e is InputEventMouseMotion mm && (mm.ButtonMask & MouseButtonMask.Left) != 0) Ripple(mm.Position, false);
        if (e is InputEventScreenTouch touch)
        {
            Press(touch.Pressed, touch.Position.X);
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            Press(button.Pressed, button.Position.X);
        }
        else if (e is InputEventScreenDrag drag)
        {
            Drag(drag.Position.X);
        }
        else if (e is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Left) != 0)
        {
            Drag(motion.Position.X);
        }
    }

    /// 손끝이 닿은 물(도로)에 물결을 낸다. 끄는 동안에는 일정한 거리마다 하나씩 낸다. 그림일 뿐이다.
    private void Ripple(Vector2 screen, bool tap)
    {
        if (_camera == null) return;
        if (!tap && screen.DistanceTo(_lastRipple) < RippleGap) return;
        _lastRipple = screen;
        Vector3 from = _camera.ProjectRayOrigin(screen);
        Vector3 dir = _camera.ProjectRayNormal(screen);
        if (Math.Abs(dir.Y) < 0.001f) return;
        Vector3 ground = from - dir * (from.Y / dir.Y);
        var map = new Vector2(ground.X + (float)_stage.Width / 2.0f, (float)_stage.Height / 2.0f - ground.Z);
        // 강(도로) 위에서만 낸다. 판 위를 눌렀을 때는 내지 않는다.
        if (map.Y > -30.0f) return;
        _board.ShowRipple(map, tap);
    }

    private const float WaterBelow = 700.0f;
    private const float RippleGap = 46.0f;
    private Vector2 _lastRipple = new(-999, -999);

    private void Press(bool pressed, float x)
    {
        if (!pressed)
        {
            _dragFrom = float.NaN;
            return;
        }
        _dragFrom = x;
        _dragPaddle = _sim.PaddleX;
    }

    private void Drag(float x)
    {
        if (float.IsNaN(_dragFrom))
        {
            _dragFrom = x;
            _dragPaddle = _sim.PaddleX;
        }
        float viewW = GetViewport().GetVisibleRect().Size.X;
        double perPixel = _camera.Size / viewW * _settings.Values["drag_gain"].AsDouble();
        _paddleTarget = _dragPaddle + (x - _dragFrom) * perPixel;
        // 판 끝에 닿은 뒤 더 끌어도 반대로 돌아올 때 바로 반응하도록 기준을 다시 잡는다
        double half = _sim.PaddleWidth() / 2.0;
        double clamped = Math.Clamp(_paddleTarget, half, _stage.Width - half);
        if (clamped == _paddleTarget) return;
        _paddleTarget = clamped;
        _dragFrom = x;
        _dragPaddle = clamped;
    }

    /// 자동 플레이용: 패들에 가장 먼저 닿을 공의 x.
    private double LowestBallX()
    {
        double best = _sim.PaddleX;
        float bestY = float.PositiveInfinity;
        foreach (SimBall b in _sim.BallList)
        {
            if (b.State != Sim.Flying || b.Vel.Y >= 0.0f || b.Pos.Y >= bestY) continue;
            bestY = b.Pos.Y;
            best = b.Pos.X;
        }
        return best;
    }

    private void SyncHud(double delta)
    {
        var effects = new GArray();
        void Add(string name, double left, Color color) => effects.Add(new GArray { name, left, color });
        if (_sim.WreckLeft > 0.0) Add("WRECK", _sim.WreckLeft, new Color("8A78D6"));
        if (_sim.Shield > 0) Add("SHIELD", 0.0, new Color("5AC8E0"));
        if (_sim.WideLeft > 0.0) Add("WIDE", _sim.WideLeft, UiKit.Mint);
        if (_sim.NarrowLeft > 0.0) Add("NARROW", _sim.NarrowLeft, new Color("6B5B95"));
        if (_sim.Rush) Add("RUSH", 0.0, Fire);
        if (_sim.SpeedTier > 0) Add($"SPEED x{_sim.SpeedTier + 1}", 0.0, UiKit.Sky);
        if (_sim.Finale) Add("FINALE", 0.0, UiKit.Coral);
        double goal;
        string goalName = "LEFT";
        if (_landmark >= 0)
        {
            goal = (double)_sim.CellHp[_landmark] / _sim.CellMaxHp[_landmark];
            goalName = "TOWER";
        }
        else
        {
            goal = 1.0 - _sim.Destroyed / Math.Max(1.0, _sim.BreakableCount());
        }
        _hud.ShowState(_sim.Score, _sim.Lives, _sim.ComboMultiplier(), _sim.AnyFever(), goalName, goal, effects);
        _fpsTimer -= delta;
        if (_fpsTimer > 0.0) return;
        _fpsTimer = 0.3;
        _hud.SetFps((int)Engine.GetFramesPerSecond());
    }

    private void ApplySettings()
    {
        double volume = _settings.Values["sound"].AsDouble();
        AudioServer.SetBusMute(0, volume <= 0.01);
        AudioServer.SetBusVolumeDb(0, (float)Mathf.LinearToDb(Math.Max(volume, 0.01)));
        // 조작 띠의 높이가 바뀌었으면 화면을 다시 맞춘다
        FrameCamera();
    }

    private void Buzz(int milliseconds)
    {
        if (_settings.Values["vibrate"].AsBool()) Input.VibrateHandheld(milliseconds);
    }

    /// 화면을 PNG로 저장하고 끝낸다. 환경 변수 SMASHCITY_SHOT 에 경로를 주면 실행된다.
    /// SMASHCITY_SHOT_AFTER 에 초를 주면 그만큼 지난 뒤 찍는다.
    private async void SaveScreenshot(string path)
    {
        double wait = Env("SMASHCITY_SHOT_AFTER") ? OS.GetEnvironment("SMASHCITY_SHOT_AFTER").ToFloat() : 0.6;
        await ToSignal(GetTree().CreateTimer(wait), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GetTree().Quit();
    }
}
