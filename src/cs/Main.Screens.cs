using System.Collections.Generic;
using Godot;
using SmashCity.Ui;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 공간 사이를 오가는 일. 화면은 가려는 곳만 알리고, 여기서 실제로 바꾼다(docs/16_game_structure.md).
public partial class Main
{
    /// 안드로이드의 뒤로 단추가 데려가는 곳. 없는 공간에서는 아무 일도 없다.
    private static readonly Dictionary<string, string> BackTo = new()
    {
        ["settings"] = "menu", ["regions"] = "menu", ["map"] = "menu", ["dev"] = "settings", ["crew"] = "menu", ["trophies"] = "menu", ["ranking"] = "menu",
    };

    private StageMapScreen _map;
    /// 스테이지 지도가 아닌 공간의 화면 (로그인, 메인 메뉴, 설정 등)
    private BaseScreen _screen;
    /// 출발 준비나 일시정지처럼 얹힌 판
    private BaseScreen _sheet;
    private CanvasLayer _layer;
    private Button _pauseButton;

    private string StageTitle => $"{_cityName} {_stageIndex + 1} · {_stageName}";

    private void SetupUi()
    {
        _layer = new CanvasLayer();
        AddChild(_layer);
        _hud = new Hud();
        _layer.AddChild(_hud);
        _hud.SetStage(_cityName, _stageIndex + 1, _stageList.Count, _stageName);
        // 멈춤 단추. 위쪽 표시 바로 아래 오른쪽 구석에 둔다. 패들을 끄는 엄지가 닿지 않는 자리다.
        _pauseButton = UiKit.Button("II", new Color(0.08f, 0.13f, 0.24f, 0.55f), 30);
        _pauseButton.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _pauseButton.OffsetLeft = -96;
        _pauseButton.OffsetRight = -16;
        _pauseButton.OffsetTop = 236;
        _pauseButton.OffsetBottom = 312;
        _pauseButton.Visible = false;
        _pauseButton.Pressed += Pause;
        _layer.AddChild(_pauseButton);
        if (!_autoplay) Show(FirstScreen());
    }

    /// 장면이 뜨면 보여 줄 공간.
    private static string FirstScreen()
    {
        if (Session.Screen != "") return Session.Screen;
        string want = OS.GetEnvironment("SMASHCITY_SCREEN"); // 화면 확인용
        if (want != "") return want;
        foreach (string hook in new[] { "SMASHCITY_SHOT", "SMASHCITY_STAGE", "SMASHCITY_DEMO_CLEAR", "SMASHCITY_DEMO_RESULT" })
            if (Env(hook)) return "map";
        return "title";
    }

    private void ClearScreens()
    {
        _map?.QueueFree();
        _map = null;
        _screen?.QueueFree();
        _screen = null;
        CloseSheet();
    }

    /// 공간을 연다. 뒤의 도시는 그대로 두고 화면만 바꾼다.
    private void Show(string which)
    {
        ClearScreens();
        Session.Screen = which;
        _hud.Visible = which == "map" || which == "play";
        switch (which)
        {
            case "play":
                Start();
                return;
            case "map":
                ShowMap();
                return;
            case "ready":
                // 화면 확인용: 지도 위에 출발 준비를 얹어 띄운다
                ShowMap();
                ShowReady();
                return;
            case "pause":
                Start();
                Pause();
                return;
        }
        var cleared = _save.Cleared;
        switch (which)
        {
            case "login":
            {
                var s = new LoginScreen();
                Mount(s);
                s.Setup();
                break;
            }
            case "nickname":
            {
                var s = new NicknameScreen();
                Mount(s);
                s.Setup();
                break;
            }
            case "title":
            {
                var s = new TitleScreen();
                Mount(s);
                s.Setup();
                break;
            }
            case "menu":
            {
                var s = new MenuScreen();
                Mount(s);
                s.Setup($"{_cityName} {_stageIndex + 1}/{_stageList.Count} · {_stageName}",
                    $"{_save.DisplayName()}  LV {_prog.LevelOf(_save.Profile["xp"].AsInt32())}", _save.Profile["coins"].AsInt32());
                break;
            }
            case "crew":
            {
                var s = new CrewScreen();
                Mount(s);
                s.Setup(_save, _prog, _cities);
                break;
            }
            case "trophies":
            {
                var s = new TrophiesScreen();
                Mount(s);
                s.Setup(_cities, cleared);
                break;
            }
            case "ranking":
            {
                var s = new RankingScreen();
                Mount(s);
                s.Setup(_cities, _save, _regionIndex);
                break;
            }
            case "regions":
            {
                var s = new RegionsScreen();
                Mount(s);
                s.Setup(_cities, cleared);
                break;
            }
            case "settings":
            {
                var s = new SettingsScreen();
                Mount(s);
                s.Setup(_settings, _save.Account, ProjectSettings.GetSetting("application/config/version", "").AsString());
                s.Changed += ApplySettings;
                break;
            }
            case "dev":
            {
                var s = new DevScreen();
                Mount(s);
                s.Setup(_cities, cleared, StageInfo());
                break;
            }
            default:
                GD.PushError($"모르는 공간: {which}");
                return;
        }
    }

    private void Mount(BaseScreen screen)
    {
        _screen = screen;
        _layer.AddChild(screen);
        screen.Go += OnGo;
    }

    /// 화면이 알려 온 일을 처리한다.
    private void OnGo(string to, string arg)
    {
        _sfx?.Play("tap");
        switch (to)
        {
            case "title_done":
                // 처음 켠 사람에게만 로그인이 뜬다
                Show(_save.Account == "" ? "login" : "menu");
                break;
            case "close":
                CloseSheet();
                break;
            case "start":
                CloseSheet();
                if (arg != "" && _save.UseGear(arg))
                {
                    // 출발 아이템은 판정을 만들 때 들어가야 하므로 장면을 다시 부른다
                    Session.Gear = arg;
                    Session.Stage = _stageId;
                    Session.Screen = "play";
                    GetTree().ReloadCurrentScene();
                }
                else
                {
                    Start();
                }
                break;
            case "resume":
                CloseSheet();
                _playing = true;
                _pauseButton.Visible = true;
                break;
            case "retry":
                Session.Stage = _stageId;
                Session.Screen = "play";
                GetTree().ReloadCurrentScene();
                break;
            case "home":
                Session.Stage = "";
                Session.Dev = false;
                Session.Screen = "menu";
                GetTree().ReloadCurrentScene();
                break;
            case "login_done":
                _save.SetAccount(arg);
                // 처음 들어온 사람은 닉네임부터 정한다
                Show(_save.Profile["name"].AsString() == "" ? "nickname" : "menu");
                break;
            case "nick_done":
                _save.SetName(arg);
                Show("menu");
                break;
            case "google":
                // 구글 계정 고르는 창을 띄운다. 결과는 OnGoogleSignedIn / OnGoogleFailed 로 온다.
                (_screen as LoginScreen)?.Wait();
                _google.SignIn();
                break;
            case "logout":
                if (_save.Account == "google") _google.SignOut();
                _save.SetAccount("");
                Show("login");
                break;
            case "play_next":
                // 고른 스테이지나 개발자 판이 떠 있으면 진행에 맞는 스테이지로 다시 부른다
                if (Session.Stage != "" || Session.Dev) Enter("", "map", false);
                else Show("map");
                break;
            case "stage":
                Enter(arg, "map", false);
                break;
            case "dev_stage":
                Enter(arg, "play", true);
                break;
            default:
                Show(to);
                break;
        }
    }

    private void CloseSheet()
    {
        _sheet?.QueueFree();
        _sheet = null;
    }

    private void OpenSheet(BaseScreen sheet)
    {
        CloseSheet();
        _sheet = sheet;
        _layer.AddChild(sheet);
        sheet.Go += OnGo;
    }

    /// 출발 준비. 스테이지 지도에서 PLAY 를 누르면 뜬다.
    private void ShowReady()
    {
        _sfx?.Play("tap");
        var sheet = new ReadyScreen();
        OpenSheet(sheet);
        GDict design = Balance.Load($"res://assets/stages/{_stageId}/design.json");
        var owned = new GArray();
        foreach (Variant gv in _prog.Data["gear"].AsGodotArray())
        {
            GDict g = gv.AsGodotDictionary();
            int count = _save.GearCount(g["id"].AsString());
            if (count > 0) owned.Add(new GDict { { "id", g["id"] }, { "name", g["name"] }, { "about", g["about"] }, { "count", count } });
        }
        sheet.Setup(new GDict
        {
            { "title", StageTitle }, { "grade", design.ContainsKey("grade_target") ? design["grade_target"] : "?" },
            { "best", _save.Best(_stageId) }, { "ride", _base == "road" ? "BUS" : "SHIP" }, { "top", _save.Top(_stageId, 3) }, { "gear", owned },
        });
    }

    /// 판을 멈춘다. 멈춤 단추, 안드로이드의 뒤로 단추, 앱이 뒤로 갈 때 불린다.
    private void Pause()
    {
        if (!_playing || _ending > 0.0 || _sheet != null) return;
        _playing = false;
        _dragFrom = float.NaN;
        _pauseButton.Visible = false;
        var sheet = new PauseScreen();
        OpenSheet(sheet);
        sheet.Setup(StageTitle);
    }

    private void OnGoogleSignedIn(string id, string name)
    {
        _save.SetAccount("google", id);
        Show(_save.Profile["name"].AsString() == "" ? "nickname" : "menu");
    }

    private void OnGoogleFailed(string reason) => (_screen as LoginScreen)?.Say(GoogleAuth.Explain(reason));

    /// 스테이지를 골라 들어간다. 지금 떠 있는 스테이지면 화면만 바꾸고, 아니면 장면을 다시 부른다.
    private void Enter(string stageId, string which, bool dev)
    {
        Session.Dev = dev;
        Session.Stage = stageId;
        if (stageId == _stageId)
        {
            Show(which);
            return;
        }
        Session.Screen = which;
        GetTree().ReloadCurrentScene();
    }

    /// 개발자 창에 보여 줄 스테이지별 정보.
    private GDict StageInfo()
    {
        var info = new GDict();
        foreach (Variant cv in _cities)
        {
            foreach (Variant sv in cv.AsGodotDictionary()["stages"].AsGodotArray())
            {
                GDict s = sv.AsGodotDictionary();
                if (!s["ready"].AsBool()) continue;
                string id = s["id"].AsString();
                GDict design = Balance.Load($"res://assets/stages/{id}/design.json");
                info[id] = new GDict
                {
                    { "grade", design.ContainsKey("grade_target") ? design["grade_target"] : "?" },
                    { "base", design.ContainsKey("base") ? design["base"] : "river" },
                };
            }
        }
        return info;
    }

    /// 앱이 뒤로 가면 판을 멈추고, 안드로이드의 뒤로 단추는 한 단계 위 공간으로 보낸다.
    /// 메인 메뉴와 로그인, 시작 화면에서는 게임을 끝낸다.
    public override void _Notification(int what)
    {
        if (_layer == null) return;
        if (what == NotificationApplicationPaused || what == NotificationApplicationFocusOut)
        {
            // 자동 플레이는 창이 뒤에 있어도 돈다
            if (!_autoplay) Pause();
            return;
        }
        if (what != NotificationWMGoBackRequest) return;
        // 얹힌 판과 단계가 있는 화면은 스스로 한 단계 물러난다
        if (_sheet != null && _sheet.Back()) return;
        if (_screen != null && _screen.Back()) return;
        if (_playing) Pause();
        else if (BackTo.TryGetValue(Session.Screen, out string up)) Show(up);
        else if (Session.Screen is "menu" or "login" or "title") GetTree().Quit();
    }

    /// 스테이지 지도의 머리말 아래 양옆에 지역을 넘기는 화살표를 단다. 열려 있는 지역으로만 간다.
    /// 다 깬 지역으로 돌아가 다시 하려는 사람이 메인 메뉴를 거치지 않아도 되게 하려는 것이다.
    private void AddRegionArrows()
    {
        foreach (int dir in new[] { -1, 1 })
        {
            int to = _regionIndex + dir;
            if (to < 0 || to >= _cities.Count || !Tour.IsOpen(_cities, _save.Cleared, to)) continue;
            string entry = Tour.EntryStage(_cities, _save.Cleared, to);
            if (entry == "") continue;
            Button arrow = UiKit.Button(dir < 0 ? "◀" : "▶", Ink, 26);
            arrow.SetAnchorsAndOffsetsPreset(dir < 0 ? Control.LayoutPreset.TopLeft : Control.LayoutPreset.TopRight);
            arrow.OffsetLeft = dir < 0 ? 16 : -86;
            arrow.OffsetRight = dir < 0 ? 86 : -16;
            arrow.OffsetTop = 206;
            arrow.OffsetBottom = 262;
            arrow.Pressed += () => Enter(entry, "map", false);
            _map.AddChild(arrow);
        }
    }

    /// 스테이지 지도. 방금 끝난 판이 있으면 그 결과와 순위를 함께 보여 준다.
    private void ShowMap()
    {
        _map = new StageMapScreen();
        _layer.AddChild(_map);
        GDict result = _lastResult;
        Godot.Collections.Array<string> cleared = _save.Cleared;
        string ranked = result.ContainsKey("stage") ? result["stage"].AsString() : _stageId;
        // 순위는 셋만 보여 준다. 판이 길어지면 아래쪽 스테이지 단추를 가려서 다시 하려는 스테이지를 누를 수 없다.
        GArray ranking = _save.Top(ranked, 3);
        var best = new GDict();
        foreach (Variant sv in _stageList)
        {
            string id = sv.AsGodotDictionary()["id"].AsString();
            best[id] = _save.Best(id);
        }
        if (Env("SMASHCITY_DEMO_RESULT"))
        {
            // 화면 확인용 가짜 결과. 기록에는 남기지 않는다.
            result = new GDict { { "cleared", true }, { "score", 48200 }, { "rank", 2 }, { "stage", _stageId } };
            ranking = new GArray
            {
                new GDict { { "score", 61350 }, { "cleared", true }, { "at", "11.23 21:40" } }, new GDict { { "score", 48200 }, { "cleared", true }, { "at", "11.24 17:12" } },
                new GDict { { "score", 30980 }, { "cleared", false }, { "at", "11.24 16:55" } }, new GDict { { "score", 12400 }, { "cleared", false }, { "at", "11.22 09:03" } },
            };
            cleared = new Godot.Collections.Array<string> { _stageId };
            best[_stageId] = 61350;
        }
        _map.Setup(_cityName, _stageList, cleared, _stageIndex, best, ranking, result);
        _map.Started += ShowReady;
        // 깬 스테이지의 단추를 누르면 그 스테이지의 출발 준비가 뜬다. 다시 해서 점수를 올릴 수 있다.
        _map.Picked += i => Enter(_stageList[i].AsGodotDictionary()["id"].AsString(), "ready", false);
        AddRegionArrows();
        Button home = UiKit.Button("HOME", Ink, 24);
        // 위쪽은 지역 이름표가, 아래 가운데는 PLAY 가 차지하므로 왼쪽 아래 구석에 둔다
        home.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        home.OffsetLeft = 16;
        home.OffsetRight = 128;
        home.OffsetTop = -152;
        home.OffsetBottom = -84;
        home.Pressed += () => OnGo("menu", "");
        _map.AddChild(home);
    }
}
