using System;
using System.Collections.Generic;
using Godot;
using SmashCity.Ui;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Tests;

/// 저장, 설정, 성장 규칙, 출발 아이템, 화면의 테스트.
public partial class RunTests
{
    private static SaveData OpenSave(string path)
    {
        var save = new SaveData();
        save.open(path);
        return save;
    }

    private static SettingsData OpenSettings(string path)
    {
        var settings = new SettingsData();
        settings.open(path);
        return settings;
    }

    private void SaveDataRanksScores()
    {
        var list = new GArray();
        var scratch = new SaveData();
        int Insert(int score) => scratch.insert(list, new GDict { { "score", score } }, 3);
        Check(Insert(500) == 1, "첫 기록은 1위다");
        Check(Insert(900) == 1, "더 높은 점수는 위로 간다");
        Check(Insert(700) == 2, "가운데 점수는 가운데로 들어간다");
        Check(Insert(700) == 3, "같은 점수면 먼저 낸 기록이 위다");
        Check(list.Count == 3 && list[2].AsGodotDictionary()["score"].AsInt32() == 700, "정해진 수만큼만 남긴다");
        Check(Insert(100) == 0, "밀려난 기록은 순위가 없다");

        const string path = "user://test_save.json";
        Remove(path);
        SaveData save = OpenSave(path);
        Check(save.best("seoul/jamsil") == 0 && save.cleared.Count == 0, "처음에는 기록이 없다");
        Check(save.add_result("seoul/jamsil", 1200, false, 80, "11.24 10:00") == 1, "기록을 남기면 순위를 돌려준다");
        Check(save.add_result("seoul/jamsil", 3400, true, 150, "11.24 10:05") == 1, "더 높은 기록이 1위가 된다");
        SaveData again = OpenSave(path);
        Check(again.best("seoul/jamsil") == 3400 && again.top("seoul/jamsil", 5).Count == 2, "기록은 파일에 남아 다시 읽힌다");
        Check(again.cleared.Contains("seoul/jamsil"), "클리어한 스테이지가 남는다");
        Check(again.top("seoul/hongdae", 5).Count == 0, "기록이 없는 스테이지의 순위는 비어 있다");
        Remove(path);
    }

    /// 설정 화면에 숨긴 동작: 위쪽 띠를 왼쪽에서 오른쪽으로 끌고 오른쪽 위를 빠르게 열 번 두드린다.
    private static bool GestureRun(bool drag, int taps, double gap, Vector2 tapAt)
    {
        var g = new SecretGesture();
        var size = new Vector2(720, 1600);
        double now = 10.0;
        if (drag)
        {
            g.Press(new Vector2(60, 120));
            g.Release(new Vector2(640, 140), size, now);
        }
        bool opened = false;
        for (int i = 0; i < taps; i++)
        {
            now += gap;
            g.Press(tapAt);
            opened = g.Release(tapAt, size, now) || opened;
        }
        return opened;
    }

    private void SecretGestureOpensDevRoom()
    {
        var corner = new Vector2(650, 100);
        Check(GestureRun(true, 10, 0.15, corner), "끌고 나서 오른쪽 위를 열 번 두드리면 열린다");
        Check(!GestureRun(true, 9, 0.15, corner), "아홉 번으로는 열리지 않는다");
        Check(!GestureRun(false, 10, 0.15, corner), "끌지 않고 두드리기만 하면 열리지 않는다");
        Check(!GestureRun(true, 10, 0.9, corner), "천천히 두드리면 열리지 않는다");
        Check(!GestureRun(true, 10, 0.15, new Vector2(100, 100)), "왼쪽 위를 두드리면 열리지 않는다");
        Check(!GestureRun(true, 10, 0.15, new Vector2(650, 900)), "화면 가운데를 두드리면 열리지 않는다");
        // 오른쪽에서 왼쪽으로 끈 것은 치지 않는다
        var g = new SecretGesture();
        var size = new Vector2(720, 1600);
        g.Press(new Vector2(640, 120));
        g.Release(new Vector2(60, 120), size, 1.0);
        bool opened = false;
        for (int i = 0; i < 10; i++)
        {
            g.Press(corner);
            opened = g.Release(corner, size, 1.2 + i * 0.1) || opened;
        }
        Check(!opened, "반대로 끌면 열리지 않는다");
    }

    private void SettingsAreKept()
    {
        const string path = "user://test_settings.json";
        Remove(path);
        SettingsData s = OpenSettings(path);
        Check(Mathf.IsEqualApprox(s.values["drag_gain"].AsDouble(), 1.25) && s.values["shake"].AsBool(), "처음에는 기본값이다");
        s.put("shake", false);
        s.put("drag_gain", 1.6);
        SettingsData again = OpenSettings(path);
        Check(!again.values["shake"].AsBool() && Mathf.IsEqualApprox(again.values["drag_gain"].AsDouble(), 1.6), "바꾼 설정은 파일에 남는다");
        using (FileAccess f = FileAccess.Open(path, FileAccess.ModeFlags.Write))
            f.StoreString("{\"drag_gain\": 99, \"sound\": \"크게\", \"모르는것\": 1}");
        SettingsData odd = OpenSettings(path);
        Check(Mathf.IsEqualApprox(odd.values["drag_gain"].AsDouble(), SettingsData.DragGainMax), "범위를 벗어난 값은 범위 안으로 당긴다");
        Check(Mathf.IsEqualApprox(odd.values["sound"].AsDouble(), 0.8) && !odd.values.ContainsKey("모르는것"), "형이 다른 값과 모르는 항목은 버린다");
        Remove(path);
    }

    private void AccountIsKept()
    {
        const string path = "user://test_account.json";
        Remove(path);
        SaveData save = OpenSave(path);
        Check(save.account == "", "처음에는 로그인 화면을 지나지 않은 상태다");
        save.set_account("guest");
        save.add_result("seoul/jamsil", 100, false, 10, "11.25 10:00");
        SaveData again = OpenSave(path);
        Check(again.account == "guest" && again.best("seoul/jamsil") == 100, "게스트로 시작한 것과 기록이 함께 남는다");
        Remove(path);
    }

    /// 누를 수 있는 단추를 모은다.
    private static List<Button> Buttons(Node node)
    {
        var found = new List<Button>();
        void Walk(Node n)
        {
            if (n is Button { Disabled: false } b) found.Add(b);
            foreach (Node c in n.GetChildren()) Walk(c);
        }
        Walk(node);
        return found;
    }

    /// 누름을 삼키는 자식 부품의 수.
    private static int Stoppers(Node node)
    {
        int n = 0;
        foreach (Node c in node.GetChildren())
        {
            if (c is Control { MouseFilter: Control.MouseFilterEnum.Stop }) n++;
            n += Stoppers(c);
        }
        return n;
    }

    private static void Tap(Button b) => b.EmitSignal(BaseButton.SignalName.Pressed);

    private static GArray Cities() => Balance.Load("res://assets/stages/stages.json")["cities"].AsGodotArray();

    private static GArray StagesOf(GArray cities, int region) => cities[region].AsGodotDictionary()["stages"].AsGodotArray();

    private static string IdOf(Variant stage) => stage.AsGodotDictionary()["id"].AsString();

    private void ScreensBuild()
    {
        GArray cities = Cities();
        var cleared = new Godot.Collections.Array<string>();
        var went = new List<string>();
        void Note(string to, string arg) => went.Add(to + ":" + arg);

        var login = new LoginScreen();
        login.Setup();
        login.Go += Note;
        List<Button> found = Buttons(login);
        Check(found.Count == 2, "로그인 화면에 단추가 둘 있다");
        foreach (Button b in found) Tap(b);
        Check(went.Count == 2 && went[0] == "login_done:guest" && went[1] == "login_done:guest", "지금은 어느 단추를 눌러도 게스트로 지나간다");
        login.Free();

        var menu = new MenuScreen();
        menu.Setup("서울 1/10 · 잠실", "CAPTAIN  LV 1", 120);
        went.Clear();
        menu.Go += Note;
        foreach (Button b in Buttons(menu)) Tap(b);
        foreach (string to in new[] { "play_next:", "regions:", "settings:", "crew:", "trophies:", "ranking:" })
            Check(went.Contains(to), $"메인 메뉴에서 {to} 로 갈 수 있다");
        menu.Free();

        var regions = new RegionsScreen();
        regions.Setup(cities, cleared);
        went.Clear();
        regions.Go += Note;
        found = Buttons(regions);
        Check(found.Count == 2, "처음에는 첫 지역만 열려 있다 (첫 지역과 BACK)");
        Tap(found[0]);
        Check(went.Count == 1 && went[0] == "stage:" + IdOf(StagesOf(cities, 0)[0]), "지역을 고르면 그 지역의 첫 스테이지로 간다");
        regions.Free();
        foreach (Variant s in StagesOf(cities, 0)) cleared.Add(IdOf(s));
        regions = new RegionsScreen();
        regions.Setup(cities, cleared);
        Check(Buttons(regions).Count == 3, "첫 지역을 다 깨면 둘째 지역이 열린다");
        regions.Free();

        const string path = "user://test_settings_screen.json";
        Remove(path);
        SettingsData settings = OpenSettings(path);
        var options = new SettingsScreen();
        options.Setup(settings, "guest", "0.0.0");
        bool before = settings.values["vibrate"].AsBool();
        foreach (Button b in Buttons(options))
            if (b.Text.StartsWith("VIBRATION")) Tap(b);
        Check(settings.values["vibrate"].AsBool() != before, "설정 화면의 단추가 설정을 바꾼다");
        options.Free();
        Remove(path);

        // 개발자 창은 단계로 나뉜다: 처음 → 지역 → 스테이지
        var dev = new DevScreen();
        dev.Setup(cities, cleared, new GDict());
        went.Clear();
        dev.Go += Note;
        found = Buttons(dev);
        Check(found.Count == 2 && found[0].Text.StartsWith("STAGE JUMP"), "개발자 창의 처음에는 스테이지 바로가기가 있다");
        Tap(found[0]);
        found = Buttons(dev);
        Check(found.Count == cities.Count + 1, $"바로가기를 누르면 지역이 나온다 ({cities.Count}곳)");
        Tap(found[cities.Count - 1]);
        found = Buttons(dev);
        GArray last = StagesOf(cities, cities.Count - 1);
        Check(found.Count == last.Count + 1, "지역을 누르면 그 지역의 스테이지가 나온다");
        Tap(found[last.Count - 1]);
        Check(went.Count == 1 && went[0] == "dev_stage:" + IdOf(last[last.Count - 1]), "스테이지를 누르면 그 스테이지로 들어간다");
        dev.Back();
        dev.Back();
        Check(went.Count == 1, "뒤로 가면 한 단계씩 물러난다");
        dev.Back();
        Check(went[^1] == "settings:", "처음 단계에서 뒤로 가면 설정으로 나간다");
        dev.Free();
    }

    private void StartGear()
    {
        StageData Two() => StageOf(Square(400, 1000, 200, 3), Square(100, 1700, 100, 2));
        Sim With(string gear)
        {
            GDict cfg = NoGravity();
            cfg["loadout"] = gear;
            return new Sim(Two(), cfg);
        }
        var plain = new Sim(Two(), NoGravity());
        Check(With("spare_ball").lives == plain.lives + 1, "예비 공은 공 하나를 더 가지고 시작한다");
        Check(With("shield").shield == 1 && plain.shield == 0, "방패는 방어막이 켜진 채로 시작한다");
        Sim wide = With("wide_start");
        Check(wide.paddle_width() > plain.paddle_width() && Mathf.IsEqualApprox(wide.wide_left, Cfg(wide, "gear_wide_seconds")), "넓은 출발은 넓은 패들로 시작한다");
        Sim multi = With("multi_start");
        Run(multi, Cfg(multi, "launch_delay") + 0.1);
        Run(plain, Cfg(plain, "launch_delay") + 0.1);
        Check(multi.BallList.Count == 3 && plain.BallList.Count == 1, $"멀티 출발은 첫 발사가 세 갈래로 나간다 (공 {multi.BallList.Count}개)");
        Sim odd = With("모르는것");
        Check(odd.lives == (int)Cfg(odd, "lives") && odd.shield == 0, "모르는 출발 아이템은 아무 일도 하지 않는다");
    }

    private void ProgressionAndProfile()
    {
        var prog = new Progression();
        prog.open(Progression.DefaultPath);
        Check(prog.data.Count > 0, "성장 파일을 읽는다");
        int step = prog.data["level_step"].AsInt32();
        Check(prog.level_of(0) == 1 && prog.level_of(step - 1) == 1 && prog.level_of(step) == 2, "경험치가 차면 레벨이 오른다");
        Check(prog.level_of(step + step * 2) == 3 && prog.into_level(step + 10) == 10, "레벨이 오를수록 다음 레벨이 멀어진다");
        GDict lost = prog.reward(false, false, 10);
        GDict won = prog.reward(true, true, 10);
        Check(won["xp"].AsInt32() > lost["xp"].AsInt32() && won["coins"].AsInt32() > lost["coins"].AsInt32(), "깨면 더 많이 얻는다");
        Check(prog.cosmetic("bus", "없는것")["id"].AsString() == prog.data["bus"].AsGodotArray()[0].AsGodotDictionary()["id"].AsString(), "모르는 꾸밈은 기본으로 돌아간다");
        string[] known = { Sim.GearSpareBall, Sim.GearShield, Sim.GearWideStart, Sim.GearMultiStart };
        foreach (Variant g in prog.data["gear"].AsGodotArray())
        {
            string id = g.AsGodotDictionary()["id"].AsString();
            Check(Array.IndexOf(known, id) >= 0, $"출발 아이템은 판정이 아는 것이다 ({id})");
        }

        const string path = "user://test_profile.json";
        Remove(path);
        SaveData save = OpenSave(path);
        Check(save.display_name() == "CAPTAIN" && save.profile["coins"].AsInt32() == 0, "처음에는 이름이 없고 코인이 없다");
        Check(!save.buy_gear("shield", 120), "코인이 모자라면 살 수 없다");
        save.add_progress(300, 200, true, 40, 7, 90);
        save.add_progress(100, 0, false, 10, 3, 30);
        Check(save.buy_gear("shield", 120) && save.profile["coins"].AsInt32() == 80 && save.gear_count("shield") == 1, "코인으로 출발 아이템을 산다");
        save.set_name("  아주아주아주긴이름입니다정말로  ");
        SaveData again = OpenSave(path);
        Check(again.profile["name"].AsString().Length == SaveData.NameMax, "이름은 정해진 길이로 자른다");
        Check(again.profile["xp"].AsInt32() == 400 && again.profile["coins"].AsInt32() == 80 && again.gear_count("shield") == 1, "경험치와 코인과 소지품이 파일에 남는다");
        GDict stats = again.profile["stats"].AsGodotDictionary();
        Check(stats["games"].AsInt32() == 2 && stats["clears"].AsInt32() == 1 && stats["cells"].AsInt32() == 50 && stats["best_combo"].AsInt32() == 7, "누적 기록이 쌓인다");
        Check(again.use_gear("shield") && !again.use_gear("shield"), "출발 아이템은 쓰면 줄고, 없으면 쓸 수 없다");
        again.add_result("seoul/jamsil", 500, true, 60, "11.25 12:00", "shield");
        GDict top = again.top("seoul/jamsil", 1)[0].AsGodotDictionary();
        Check(top.ContainsKey("gear") && top["gear"].AsString() == "shield", "출발 아이템을 쓴 판의 기록에는 표시가 남는다");
        Remove(path);
    }

    private void MoreScreensBuild()
    {
        GArray cities = Cities();
        const string path = "user://test_screens.json";
        Remove(path);
        SaveData save = OpenSave(path);
        var prog = new Progression();
        prog.open(Progression.DefaultPath);
        save.add_progress(0, 500, true, 10, 2, 30);
        var went = new List<string>();
        void Note(string to, string arg) => went.Add(to + ":" + arg);

        var ready = new ReadyScreen();
        ready.Setup(new GDict
        {
            { "title", "서울 1 · 잠실" }, { "grade", 1.0 }, { "best", 1200 }, { "ride", "SHIP" }, { "top", new GArray() },
            { "gear", new GArray { new GDict { { "id", "shield" }, { "name", "SHIELD" }, { "about", "" }, { "count", 2 } } } },
        });
        ready.Go += Note;
        foreach (Button b in Buttons(ready))
            if (b.Text.StartsWith("SHIELD") || b.Text == "START") Tap(b);
        Check(went.Count == 1 && went[0] == "start:shield", "출발 준비에서 고른 출발 아이템을 가지고 시작한다");
        ready.Free();

        var pause = new PauseScreen();
        pause.Setup("서울 1 · 잠실");
        went.Clear();
        pause.Go += Note;
        foreach (Button b in Buttons(pause)) Tap(b);
        Check(string.Join(",", went) == "resume:,retry:,home:", "일시정지에서 계속, 다시 하기, 나가기를 고른다");
        pause.Free();

        var crew = new CrewScreen();
        crew.Setup(save, prog, cities);
        for (int tab = 0; tab < 4; tab++) crew.Open(tab);
        crew.Open(2);
        foreach (Button b in Buttons(crew))
        {
            if (!b.Text.StartsWith("BUY")) continue;
            Tap(b);
            break;
        }
        int owned = 0;
        foreach (Variant g in prog.data["gear"].AsGodotArray()) owned += save.gear_count(g.AsGodotDictionary()["id"].AsString());
        Check(owned == 1 && save.profile["coins"].AsInt32() < 500, "CREW 의 GEAR 에서 코인으로 출발 아이템을 산다");
        crew.Open(1);
        int choices = prog.data["bus"].AsGodotArray().Count + prog.data["trail"].AsGodotArray().Count;
        Check(Buttons(crew).Count < 4 + choices + 1, "레벨이 모자란 꾸밈은 잠겨 있다");
        crew.Free();

        var cleared = new Godot.Collections.Array<string> { IdOf(StagesOf(cities, 0)[0]) };
        var trophies = new TrophiesScreen();
        trophies.Setup(cities, cleared);
        trophies.Free();
        var ranking = new RankingScreen();
        ranking.Setup(cities, save, 0);
        ranking.Open(-1);
        Check(ranking.Region == cities.Count - 1, "순위는 지역을 넘기면 끝에서 처음으로 돈다");
        ranking.Free();

        // 시작 화면은 어디를 눌러도 넘어가야 한다. 화면 안의 어떤 부품도 누름을 삼키면 안 된다.
        var title = new TitleScreen();
        title.Setup();
        Check(Stoppers(title) == 0, $"시작 화면에 누름을 삼키는 부품이 없다 ({Stoppers(title)}개)");
        went.Clear();
        title.Go += Note;
        title._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
        Check(went.Count == 1 && went[0] == "title_done:", "시작 화면은 누르면 넘어간다");
        title.Free();
        // 다른 화면의 바탕도 누름을 삼키지 않는다. 화면 자신이 받아 뒤의 것을 가린다.
        var any = new LoginScreen();
        any.Setup();
        Check(any.MouseFilter == Control.MouseFilterEnum.Stop && any.GetChild<Control>(0).MouseFilter == Control.MouseFilterEnum.Ignore, "화면은 누름을 직접 받고 바탕은 받지 않는다");
        any.Free();

        // 스테이지 지도는 결과가 있든 없든 차려진다
        var map = new StageMapScreen();
        map.Setup("서울", StagesOf(cities, 0), cleared, 1, new GDict(), new GArray(), new GDict());
        map.Free();
        var hud = new Hud();
        hud._Ready();
        hud.SetStage("서울", 1, 10, "잠실");
        hud.ShowState(1200, 3, 1.5, true, "TOWER", 0.4, new GArray { new GArray { "FIRE", 3.2, new Color("FF7A3C") } });
        hud.Free();
        Remove(path);
    }
}
