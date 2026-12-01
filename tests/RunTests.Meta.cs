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
        save.Open(path);
        return save;
    }

    private static SettingsData OpenSettings(string path)
    {
        var settings = new SettingsData();
        settings.Open(path);
        return settings;
    }

    private void SaveDataRanksScores()
    {
        var list = new GArray();
        var scratch = new SaveData();
        int Insert(int score) => scratch.Insert(list, new GDict { { "score", score } }, 3);
        Check(Insert(500) == 1, "첫 기록은 1위다");
        Check(Insert(900) == 1, "더 높은 점수는 위로 간다");
        Check(Insert(700) == 2, "가운데 점수는 가운데로 들어간다");
        Check(Insert(700) == 3, "같은 점수면 먼저 낸 기록이 위다");
        Check(list.Count == 3 && list[2].AsGodotDictionary()["score"].AsInt32() == 700, "정해진 수만큼만 남긴다");
        Check(Insert(100) == 0, "밀려난 기록은 순위가 없다");

        const string path = "user://test_save.json";
        Remove(path);
        SaveData save = OpenSave(path);
        Check(save.Best("seoul/jamsil") == 0 && save.Cleared.Count == 0, "처음에는 기록이 없다");
        Check(save.AddResult("seoul/jamsil", 1200, false, 80, "11.24 10:00") == 1, "기록을 남기면 순위를 돌려준다");
        Check(save.AddResult("seoul/jamsil", 3400, true, 150, "11.24 10:05") == 1, "더 높은 기록이 1위가 된다");
        SaveData again = OpenSave(path);
        Check(again.Best("seoul/jamsil") == 3400 && again.Top("seoul/jamsil", 5).Count == 2, "기록은 파일에 남아 다시 읽힌다");
        Check(again.Cleared.Contains("seoul/jamsil"), "클리어한 스테이지가 남는다");
        Check(again.Top("seoul/hongdae", 5).Count == 0, "기록이 없는 스테이지의 순위는 비어 있다");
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
        Check(Mathf.IsEqualApprox(s.Values["drag_gain"].AsDouble(), 1.25) && s.Values["shake"].AsBool(), "처음에는 기본값이다");
        s.Put("shake", false);
        s.Put("drag_gain", 1.6);
        SettingsData again = OpenSettings(path);
        Check(!again.Values["shake"].AsBool() && Mathf.IsEqualApprox(again.Values["drag_gain"].AsDouble(), 1.6), "바꾼 설정은 파일에 남는다");
        using (FileAccess f = FileAccess.Open(path, FileAccess.ModeFlags.Write))
            f.StoreString("{\"drag_gain\": 99, \"sound\": \"크게\", \"모르는것\": 1}");
        SettingsData odd = OpenSettings(path);
        Check(Mathf.IsEqualApprox(odd.Values["drag_gain"].AsDouble(), SettingsData.DragGainMax), "범위를 벗어난 값은 범위 안으로 당긴다");
        Check(Mathf.IsEqualApprox(odd.Values["sound"].AsDouble(), 0.8) && !odd.Values.ContainsKey("모르는것"), "형이 다른 값과 모르는 항목은 버린다");
        Remove(path);
    }

    private void AccountIsKept()
    {
        const string path = "user://test_account.json";
        Remove(path);
        SaveData save = OpenSave(path);
        Check(save.Account == "", "처음에는 로그인 화면을 지나지 않은 상태다");
        save.SetAccount("guest");
        save.AddResult("seoul/jamsil", 100, false, 10, "11.25 10:00");
        SaveData again = OpenSave(path);
        Check(again.Account == "guest" && again.Best("seoul/jamsil") == 100, "게스트로 시작한 것과 기록이 함께 남는다");
        again.SetAccount("google", "1234567890");
        SaveData third = OpenSave(path);
        Check(third.Account == "google" && third.AccountId == "1234567890" && third.Best("seoul/jamsil") == 100, "구글 계정으로 바꿔도 계정 번호와 기록이 남는다");
        third.SetAccount("");
        Check(OpenSave(path).AccountId == "", "로그아웃하면 계정 번호를 지운다");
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
        Check(went.Count == 2 && went[0] == "google:" && went[1] == "login_done:guest", "구글 단추는 구글 로그인을, 게스트 단추는 게스트 시작을 알린다");
        login.Wait();
        Check(found[0].Disabled, "구글 계정을 확인하는 동안에는 단추를 다시 누를 수 없다");
        login.Say(GoogleAuth.Explain("cancelled"));
        Check(!found[0].Disabled && login.Note.Contains("취소"), "로그인을 취소하면 까닭을 알리고 다시 누를 수 있다");
        var auth = new GoogleAuth();
        auth._Ready();
        string why = "";
        auth.Failed += r => why = r;
        auth.SignIn();
        Check(!auth.Available && why == "unavailable", "플러그인이 없는 곳(PC)에서는 구글 로그인을 쓸 수 없다고 알린다");
        auth.Free();
        login.Free();

        // 닉네임: 지어낸 이름이 미리 들어 있어 바로 시작할 수 있고, 고치면 고친 이름으로 시작한다
        var rng = new RandomNumberGenerator { Seed = 11 };
        var seen = new HashSet<string>();
        bool shaped = true;
        for (int i = 0; i < 300; i++)
        {
            string name = Nickname.Make(rng);
            seen.Add(name);
            int digits = 0;
            while (digits < name.Length && char.IsDigit(name[^(digits + 1)])) digits++;
            int number = digits > 0 ? int.Parse(name[^digits..]) : 0;
            if (digits == 0 || digits == name.Length || number < 1 || number > 99 || name.Length > SaveData.NameMax) shaped = false;
        }
        Check(shaped && seen.Count > 200, $"닉네임은 낱말에 1~99 의 수를 붙인 꼴이고 길이를 넘지 않는다 (300번에 {seen.Count}가지)");
        went.Clear();
        var nick = new NicknameScreen();
        nick.Setup(5);
        nick.Go += Note;
        string first = nick.Current;
        List<Button> nb = Buttons(nick);
        Tap(nb[^1]);
        Check(first != "" && went.Count == 1 && went[0] == "nick_done:" + first, $"고치지 않고 START 를 누르면 지어낸 이름으로 시작한다 ({first})");
        Tap(nb[0]);
        Check(nick.Current != first && nick.Current != "", "다른 이름을 누르면 새 이름이 들어온다");
        went.Clear();
        nick.SetNameForTest("고래선장");
        Tap(nb[^1]);
        Check(went.Count == 1 && went[0] == "nick_done:고래선장", "이름을 고치면 고친 이름으로 시작한다");
        nick.Free();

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
        bool before = settings.Values["vibrate"].AsBool();
        foreach (Button b in Buttons(options))
            if (b.Text.StartsWith("VIBRATION")) Tap(b);
        Check(settings.Values["vibrate"].AsBool() != before, "설정 화면의 단추가 설정을 바꾼다");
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
        Check(With("spare_ball").Lives == plain.Lives + 1, "예비 공은 공 하나를 더 가지고 시작한다");
        Check(With("shield").Shield == 1 && plain.Shield == 0, "방패는 방어막이 켜진 채로 시작한다");
        Sim wide = With("wide_start");
        Check(wide.PaddleWidth() > plain.PaddleWidth() && Mathf.IsEqualApprox(wide.WideLeft, Cfg(wide, "gear_wide_seconds")), "넓은 출발은 넓은 패들로 시작한다");
        Sim multi = With("multi_start");
        Run(multi, Cfg(multi, "launch_delay") + 0.1);
        Run(plain, Cfg(plain, "launch_delay") + 0.1);
        Check(multi.BallList.Count == 3 && plain.BallList.Count == 1, $"멀티 출발은 첫 발사가 세 갈래로 나간다 (공 {multi.BallList.Count}개)");
        Sim odd = With("모르는것");
        Check(odd.Lives == (int)Cfg(odd, "lives") && odd.Shield == 0, "모르는 출발 아이템은 아무 일도 하지 않는다");
    }

    private void ProgressionAndProfile()
    {
        var prog = new Progression();
        prog.Open(Progression.DefaultPath);
        Check(prog.Data.Count > 0, "성장 파일을 읽는다");
        int step = prog.Data["level_step"].AsInt32();
        Check(prog.LevelOf(0) == 1 && prog.LevelOf(step - 1) == 1 && prog.LevelOf(step) == 2, "경험치가 차면 레벨이 오른다");
        Check(prog.LevelOf(step + step * 2) == 3 && prog.IntoLevel(step + 10) == 10, "레벨이 오를수록 다음 레벨이 멀어진다");
        GDict lost = prog.Reward(false, false, 10);
        GDict won = prog.Reward(true, true, 10);
        Check(won["xp"].AsInt32() > lost["xp"].AsInt32() && won["coins"].AsInt32() > lost["coins"].AsInt32(), "깨면 더 많이 얻는다");
        Check(prog.Cosmetic("bus", "없는것")["id"].AsString() == prog.Data["bus"].AsGodotArray()[0].AsGodotDictionary()["id"].AsString(), "모르는 꾸밈은 기본으로 돌아간다");
        string[] known = { Sim.GearSpareBall, Sim.GearShield, Sim.GearWideStart, Sim.GearMultiStart };
        foreach (Variant g in prog.Data["gear"].AsGodotArray())
        {
            string id = g.AsGodotDictionary()["id"].AsString();
            Check(Array.IndexOf(known, id) >= 0, $"출발 아이템은 판정이 아는 것이다 ({id})");
        }

        const string path = "user://test_profile.json";
        Remove(path);
        SaveData save = OpenSave(path);
        Check(save.DisplayName() == "CAPTAIN" && save.Profile["coins"].AsInt32() == 0, "처음에는 이름이 없고 코인이 없다");
        Check(!save.BuyGear("shield", 120), "코인이 모자라면 살 수 없다");
        save.AddProgress(300, 200, true, 40, 7, 90);
        save.AddProgress(100, 0, false, 10, 3, 30);
        Check(save.BuyGear("shield", 120) && save.Profile["coins"].AsInt32() == 80 && save.GearCount("shield") == 1, "코인으로 출발 아이템을 산다");
        save.SetName("  아주아주아주긴이름입니다정말로  ");
        SaveData again = OpenSave(path);
        Check(again.Profile["name"].AsString().Length == SaveData.NameMax, "이름은 정해진 길이로 자른다");
        Check(again.Profile["xp"].AsInt32() == 400 && again.Profile["coins"].AsInt32() == 80 && again.GearCount("shield") == 1, "경험치와 코인과 소지품이 파일에 남는다");
        GDict stats = again.Profile["stats"].AsGodotDictionary();
        Check(stats["games"].AsInt32() == 2 && stats["clears"].AsInt32() == 1 && stats["cells"].AsInt32() == 50 && stats["best_combo"].AsInt32() == 7, "누적 기록이 쌓인다");
        Check(again.UseGear("shield") && !again.UseGear("shield"), "출발 아이템은 쓰면 줄고, 없으면 쓸 수 없다");
        again.AddResult("seoul/jamsil", 500, true, 60, "11.25 12:00", "shield");
        GDict top = again.Top("seoul/jamsil", 1)[0].AsGodotDictionary();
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
        prog.Open(Progression.DefaultPath);
        save.AddProgress(0, 500, true, 10, 2, 30);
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
        foreach (Variant g in prog.Data["gear"].AsGodotArray()) owned += save.GearCount(g.AsGodotDictionary()["id"].AsString());
        Check(owned == 1 && save.Profile["coins"].AsInt32() < 500, "CREW 의 GEAR 에서 코인으로 출발 아이템을 산다");
        crew.Open(1);
        int choices = prog.Data["bus"].AsGodotArray().Count + prog.Data["trail"].AsGodotArray().Count;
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

    /// 지역과 스테이지를 오가는 규칙: 깬 곳은 다시 할 수 있고, 못 깬 곳은 차례대로만 열린다.
    private void TourRules()
    {
        GArray cities = Cities();
        GArray seoul = StagesOf(cities, 0);
        GArray tokyo = StagesOf(cities, 1);
        var none = new Godot.Collections.Array<string>();
        Check(Tour.IsOpen(cities, none, 0) && !Tour.IsOpen(cities, none, 1), "처음에는 첫 지역만 열려 있다");
        Check(Tour.EntryStage(cities, none, 0) == IdOf(seoul[0]), "지역에 들어가면 아직 못 깬 첫 스테이지에 선다");
        Check(Tour.CanPlay(cities, none, IdOf(seoul[0])) && !Tour.CanPlay(cities, none, IdOf(seoul[1])), "아직 못 깬 스테이지는 차례대로만 할 수 있다");
        Check(Tour.StageAfter(cities, none, IdOf(seoul[0]), true) == "", "처음 하는 스테이지를 마치면 진행에 따라 다음으로 간다");

        var some = new Godot.Collections.Array<string> { IdOf(seoul[0]), IdOf(seoul[1]), IdOf(seoul[2]) };
        Check(Tour.CanPlay(cities, some, IdOf(seoul[1])) && Tour.CanPlay(cities, some, IdOf(seoul[3])) && !Tour.CanPlay(cities, some, IdOf(seoul[4])), "깬 스테이지와 그다음 하나까지 할 수 있다");
        Check(Tour.StageAfter(cities, some, IdOf(seoul[0]), true) == IdOf(seoul[1]), "깬 스테이지를 다시 해서 깨면 같은 지역의 다음 스테이지에 선다");
        Check(Tour.StageAfter(cities, some, IdOf(seoul[0]), false) == IdOf(seoul[0]), "다시 하다 실패하면 그 스테이지에 머문다");
        Check(Tour.StageAfter(cities, some, IdOf(seoul[2]), true) == IdOf(seoul[3]), "마지막으로 깬 스테이지를 다시 깨면 아직 못 깬 다음 스테이지로 간다");

        var done = new Godot.Collections.Array<string>();
        foreach (Variant s in seoul) done.Add(IdOf(s));
        Check(Tour.IsComplete(cities, done, 0) && Tour.IsOpen(cities, done, 1) && !Tour.IsOpen(cities, done, 2), "지역을 다 깨면 다음 지역이 열린다");
        Check(Tour.EntryStage(cities, done, 0) == IdOf(seoul[0]), "다 깬 지역에 들어가면 첫 스테이지에 선다");
        Check(Tour.StageAfter(cities, done, IdOf(seoul[seoul.Count - 1]), true) == IdOf(seoul[seoul.Count - 1]), "지역의 마지막 스테이지를 다시 깨면 그 자리에 머문다");
        Check(Tour.CanPlay(cities, done, IdOf(tokyo[0])) && !Tour.CanPlay(cities, done, IdOf(tokyo[1])), "다음 지역은 첫 스테이지부터 한다");

        // 스테이지 지도: 깬 스테이지를 다시 하러 와 있어도 아직 못 깬 첫 스테이지는 열려 있다
        var map = new StageMapScreen();
        map.Setup("서울", seoul, some, 0, new GDict(), new GArray(), new GDict());
        Check(map.State(0) == 2 && map.State(3) == 1 && map.State(4) == 0, "지도에서 깬 곳, 이제 할 곳, 잠긴 곳이 구분된다");
        // 지난 스테이지는 단추와 이름표 어느 쪽을 눌러도 그 스테이지가 골라진다. 빈 곳을 눌러서는 다음 스테이지가 시작되지 않는다.
        map.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        map.Size = new Vector2(540, 1200);
        map.Layout();
        var tag = new Rect2(map.PointOf(1) + new Vector2(80, -30), new Vector2(160, 60));
        map.SetTag(1, tag);
        Check(map.HitAt(map.PointOf(1)) == 1 && map.HitAt(tag.GetCenter()) == 1, "깬 스테이지의 단추나 이름표를 누르면 그 스테이지가 골라진다");
        Check(map.HitAt(map.PointOf(4)) == StageMapScreen.HitNothing, "잠긴 스테이지는 눌러도 아무 일이 없다");
        Check(map.HitAt(new Vector2(270, 4)) == StageMapScreen.HitNothing, "빈 곳을 눌러서는 아무 스테이지도 시작되지 않는다");
        Check(map.HitAt(map.PlayRect.GetCenter()) == StageMapScreen.HitPlay, "PLAY 단추는 이번 스테이지를 시작한다");
        map.Free();

        // 지역 선택: 다 깬 지역도 눌러서 다시 들어갈 수 있다
        var regions = new RegionsScreen();
        regions.Setup(cities, done);
        var went = new List<string>();
        regions.Go += (to, arg) => went.Add(to + ":" + arg);
        List<Button> found = Buttons(regions);
        Tap(found[0]);
        Check(found[0].Text.Contains("REPLAY") && went.Count == 1 && went[0] == "stage:" + IdOf(seoul[0]), "다 깬 지역을 고르면 그 지역의 첫 스테이지로 들어간다");
        regions.Free();
    }

    /// 카메라는 패들 아래에 엄지를 올려 둘 조작 띠를 남긴다. 판은 HUD 와 조작 띠 사이에 다 들어온다.
    private void CameraLeavesThumbZone()
    {
        const float width = 1478.0f, height = 2628.0f, river = 760.0f, aspect = 2400.0f / 1080.0f, hud = 0.13f;
        float e = Mathf.DegToRad(58.0f);
        float sin = Mathf.Sin(e);
        foreach (float thumb in new[] { 0.0f, 0.12f, 0.18f })
        {
            CameraFrame.Result f = CameraFrame.Compute(width, height, river, aspect, hud, thumb, e);
            float visibleV = f.Size * aspect;
            // 화면 아래에서 잰 자리(화면 높이에 대한 몫). 바닥의 z 가 클수록 화면 아래다.
            float FromBottom(float z) => 0.5f - (z - f.TargetZ) * sin / visibleV;
            float riverBottom = FromBottom(height / 2.0f + river);
            float boardTop = FromBottom(-height / 2.0f);
            Check(Mathf.IsEqualApprox(riverBottom, thumb, 0.001f), $"강의 아래 끝이 조작 띠 바로 위에 온다 (띠 {thumb}, 실제 {riverBottom:0.000})");
            Check(boardTop <= 1.0f - hud + 0.001f, $"판의 위 끝이 HUD 아래에 들어온다 (띠 {thumb}, 위 끝 {boardTop:0.000})");
            Check(f.Size >= width, "판의 가로가 다 보인다");
        }
        float plain = CameraFrame.Compute(width, height, river, aspect, hud, 0.0f, e).Size;
        float lifted = CameraFrame.Compute(width, height, river, aspect, hud, 0.12f, e).Size;
        Check(lifted > plain, "각도를 그대로 두면 조작 띠만큼 판이 작게 보인다");
        // 각도를 맞추면 조작 띠가 있어도 판이 화면 가로를 꽉 채운다
        float lo = Mathf.DegToRad(45.0f);
        foreach (float thumb in new[] { 0.0f, 0.06f, 0.09f, 0.13f })
        {
            float fit = CameraFrame.FitElevation(width, height, river, aspect, hud, thumb, lo, e);
            CameraFrame.Result f = CameraFrame.Compute(width, height, river, aspect, hud, thumb, fit);
            Check(fit >= lo - 0.0001f && fit <= e + 0.0001f, $"각도는 한도 안이다 (띠 {thumb}, {Mathf.RadToDeg(fit):0.0}도)");
            Check(f.Size <= width + 24.5f, $"판이 화면 가로를 꽉 채운다 (띠 {thumb}, 보이는 폭 {f.Size:0})");
        }

        const string path = "user://test_thumb.json";
        Remove(path);
        SettingsData s = OpenSettings(path);
        Check(Mathf.IsEqualApprox(s.Values["thumb_zone"].AsDouble(), 0.09), "조작 띠는 처음부터 켜져 있다");
        s.Put("thumb_zone", 0.9);
        Check(OpenSettings(path).Values["thumb_zone"].AsDouble() <= SettingsData.ThumbZoneMax, "조작 띠는 한도를 넘지 않는다");
        Remove(path);
    }

    /// 판 둘레의 풍경은 판 밖에만 있고, 굽지 않은 스테이지에서는 비어 있다.
    private void RimIsSceneryOnly()
    {
        StageData jamsil = StageData.LoadFile("res://assets/stages/seoul/jamsil/map.json");
        Check(jamsil.Rim != null && jamsil.Rim.Buildings.Length > 100, "잠실에는 둘레의 풍경이 있다");
        int inside = 0;
        foreach (StageBuilding b in jamsil.Rim.Buildings)
        {
            Vector2 c = Vector2.Zero;
            foreach (Vector2 p in b.Points) c += p;
            c /= b.Points.Length;
            if (c.X > 3.0f && c.X < jamsil.Width - 3.0f && c.Y < jamsil.Height - 3.0f) inside++;
        }
        Check(inside == 0, $"둘레의 건물은 판 안에 들어오지 않는다 (들어온 것 {inside})");
        var plain = new StageData { Width = 100, Height = 100 };
        Check(plain.Rim == null, "굽지 않은 스테이지에는 둘레의 풍경이 없다");
        var view = new SmashCity.Render.BoardView();
        view.Build(jamsil, 760.0f, -690.0f);
        Check(view.HasRim, "둘레의 풍경을 그린다");
        view.Free();
    }

    /// 강을 화면 끝까지 이어 그려도 판은 차려지고, 손끝 물결은 잠깐 떴다가 사라진다.
    private void RiverReachesScreenEdge()
    {
        StageData jamsil = StageData.LoadFile("res://assets/stages/seoul/jamsil/map.json");
        var view = new SmashCity.Render.BoardView();
        Root.AddChild(view);
        view.Build(jamsil, 760.0f, -690.0f - 700.0f);
        int before = view.GetChildCount();
        view.ShowRipple(new Vector2(400, -900), true);
        view.ShowRipple(new Vector2(500, -900), false);
        Check(view.GetChildCount() == before + 2, "손끝 물결이 생긴다");
        view.QueueFree();
    }
}
