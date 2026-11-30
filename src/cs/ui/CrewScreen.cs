using System.Collections.Generic;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Ui;

/// CREW. 내 정보(CAPTAIN), 탈것과 꾸밈(RIDES), 출발 아이템(GEAR), 기록(RECORDS)을 보고 고친다.
///
/// 여기서 바뀌는 것 가운데 판정에 들어가는 것은 없다. 출발 아이템은 출발 준비에서 골라야 판에 들어간다.
public partial class CrewScreen : BaseScreen
{
    private static readonly string[] Tabs = { "CAPTAIN", "RIDES", "GEAR", "RECORDS" };

    private SaveData _save;
    private Progression _prog;
    private GArray _cities = new();
    private readonly List<Button> _tabButtons = new();
    private VBoxContainer _body;

    public void Setup(SaveData save, Progression prog, GArray cities)
    {
        _save = save;
        _prog = prog;
        _cities = cities;
        Fill(new Color(0.96f, 0.97f, 0.99f, 0.98f));
        VBoxContainer v = Column(36, 70, 50, 16);
        v.AddChild(Centered("CREW", 64, UiKit.Ink));
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 8);
        for (int i = 0; i < Tabs.Length; i++)
        {
            Button b = UiKit.Button(Tabs[i], UiKit.Sky, 24);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            int tab = i;
            b.Pressed += () => Open(tab);
            _tabButtons.Add(b);
            tabs.AddChild(b);
        }
        v.AddChild(tabs);
        v.AddChild(Scroll(out _body, 14));
        v.AddChild(Link(UiKit.Button("BACK", UiKit.Ink, 32), "menu"));
        Open(0);
    }

    /// 탭을 연다. 0 CAPTAIN, 1 RIDES, 2 GEAR, 3 RECORDS
    public void Open(int tab)
    {
        for (int i = 0; i < _tabButtons.Count; i++)
            _tabButtons[i].Modulate = i == tab ? Colors.White : new Color(0.66f, 0.7f, 0.76f);
        Clear(_body);
        switch (tab)
        {
            case 0: Captain(); break;
            case 1: Rides(); break;
            case 2: Gear(); break;
            case 3: Records(); break;
        }
    }

    private void Head(string text) => _body.AddChild(UiKit.Label(text, 26, UiKit.Grey.Darkened(0.3f)));

    private int Xp => _save.profile["xp"].AsInt32();
    private int Coins => _save.profile["coins"].AsInt32();
    private int Level => _prog.level_of(Xp);

    private void Captain()
    {
        GArray faces = _prog.data["faces"].AsGodotArray();
        int picked = _save.profile["face"].AsInt32();
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 18);
        PanelContainer face = UiKit.Panel(new Color(faces[picked % faces.Count].AsString()), 60, 0);
        face.CustomMinimumSize = new Vector2(120, 120);
        Label initial = Centered(_save.display_name()[..1].ToUpperInvariant(), 64, Colors.White);
        initial.VerticalAlignment = VerticalAlignment.Center;
        face.AddChild(initial);
        row.AddChild(face);
        var side = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        side.AddChild(UiKit.Label(_save.display_name(), 44));
        side.AddChild(UiKit.Label($"LV {Level}    {_prog.into_level(Xp)} / {_prog.need(Level)} XP", 26, UiKit.Coral));
        side.AddChild(UiKit.Label($"COIN {UiKit.Number(Coins)}", 26, UiKit.Gold.Darkened(0.15f)));
        row.AddChild(side);
        _body.AddChild(row);

        Head("NAME  (10자까지)");
        var edit = new LineEdit
        {
            Text = _save.profile["name"].AsString(),
            PlaceholderText = "CAPTAIN",
            MaxLength = SaveData.NameMax,
            CustomMinimumSize = new Vector2(0, 76),
        };
        edit.AddThemeFontSizeOverride("font_size", 34);
        edit.AddThemeColorOverride("font_color", UiKit.Ink);
        edit.AddThemeColorOverride("font_placeholder_color", UiKit.Grey);
        edit.AddThemeColorOverride("caret_color", UiKit.Ink);
        StyleBoxFlat field = UiKit.Box(Colors.White, 18, 14);
        field.BorderColor = UiKit.Grey;
        field.SetBorderWidthAll(3);
        edit.AddThemeStyleboxOverride("normal", field);
        edit.AddThemeStyleboxOverride("focus", field);
        edit.TextSubmitted += text =>
        {
            _save.set_name(text);
            Open(0);
        };
        _body.AddChild(edit);
        Button ok = UiKit.Button("SAVE NAME", UiKit.Mint, 28);
        ok.Pressed += () =>
        {
            _save.set_name(edit.Text);
            Open(0);
        };
        _body.AddChild(ok);

        Head("FACE");
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        for (int i = 0; i < faces.Count; i++)
        {
            Button b = UiKit.Button(i == picked ? "✔" : " ", new Color(faces[i].AsString()), 34);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            b.CustomMinimumSize = new Vector2(0, 90);
            int index = i;
            b.Pressed += () =>
            {
                _save.pick("face", index);
                Open(0);
            };
            grid.AddChild(b);
        }
        _body.AddChild(grid);
        Head("ACCOUNT");
        _body.AddChild(UiKit.Label("GUEST  ·  구글 계정 연결은 준비 중이에요", 24));
    }

    /// 고르는 꾸밈 한 종류. 레벨이 모자라면 잠겨 있다.
    private void Choices(string kind)
    {
        foreach (Variant cv in _prog.data[kind].AsGodotArray())
        {
            GDict c = cv.AsGodotDictionary();
            string id = c["id"].AsString();
            string name = c["name"].AsString();
            int level = c["level"].AsInt32();
            bool open = Level >= level;
            bool picked = _save.profile[kind].AsString() == id;
            string hex = c["color"].AsString();
            Color color = hex != "" ? new Color(hex) : UiKit.Grey.Darkened(0.2f);
            string text = open ? $"{(picked ? "✔  " : "")}{name}" : $"{name}      LV {level}";
            Button b = UiKit.Button(text, open ? color : UiKit.Grey, 30);
            b.Alignment = HorizontalAlignment.Left;
            b.Disabled = !open;
            b.Pressed += () =>
            {
                _save.pick(kind, id);
                Open(1);
            };
            _body.AddChild(b);
        }
    }

    private void Rides()
    {
        Head("SHIP  (강에서 타는 것)");
        _body.AddChild(UiKit.Label("OCEAN LINER  ·  다른 배는 준비 중이에요", 26));
        Head("BUS  (도로에서 타는 것)");
        Choices("bus");
        Head("BALL TRAIL  (공의 자취)");
        Choices("trail");
        _body.AddChild(UiKit.Label("꾸밈은 모양만 바꿉니다. 레벨이 오르면 열립니다.", 22, UiKit.Grey.Darkened(0.2f)));
    }

    private void Gear()
    {
        _body.AddChild(UiKit.Label($"COIN {UiKit.Number(Coins)}", 40, UiKit.Gold.Darkened(0.15f)));
        Label note = UiKit.Label("출발 준비에서 한 판에 하나를 골라 가져갑니다. 쓴 판의 기록에는 GEAR 표시가 남습니다.", 22, UiKit.Grey.Darkened(0.2f));
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _body.AddChild(note);
        foreach (Variant gv in _prog.data["gear"].AsGodotArray())
        {
            GDict g = gv.AsGodotDictionary();
            string id = g["id"].AsString();
            int price = g["price"].AsInt32();
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            words.AddChild(UiKit.Label($"{g["name"].AsString()}  ×{_save.gear_count(id)}", 32));
            words.AddChild(UiKit.Label(g["about"].AsString(), 22, UiKit.Grey.Darkened(0.3f)));
            row.AddChild(words);
            bool can = Coins >= price;
            Button buy = UiKit.Button($"BUY {price}", can ? UiKit.Gold : UiKit.Grey, 26);
            buy.Disabled = !can;
            buy.Pressed += () =>
            {
                _save.buy_gear(id, price);
                Open(2);
            };
            row.AddChild(buy);
            _body.AddChild(row);
        }
    }

    private static int Stat(GDict stats, string key) => stats.ContainsKey(key) ? stats[key].AsInt32() : 0;

    private void Records()
    {
        GDict s = _save.profile["stats"].AsGodotDictionary();
        int seconds = Stat(s, "seconds");
        foreach (var (name, value) in new[]
                 {
                     ("PLAYED", $"{Stat(s, "games")}판"), ("CLEARED", $"{Stat(s, "clears")}판"), ("SMASHED", $"{UiKit.Number(Stat(s, "cells"))}칸"),
                     ("BEST COMBO", Stat(s, "best_combo").ToString()), ("PLAY TIME", $"{seconds / 60}분 {seconds % 60}초"),
                 })
        {
            var row = new HBoxContainer();
            Label label = UiKit.Label(name, 28, UiKit.Grey.Darkened(0.3f));
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(label);
            row.AddChild(UiKit.Label(value, 34));
            _body.AddChild(row);
        }
        Head("WORLD TOUR");
        foreach (Variant cv in _cities)
        {
            GDict city = cv.AsGodotDictionary();
            GArray stages = city["stages"].AsGodotArray();
            int done = 0;
            foreach (Variant st in stages)
                if (_save.cleared.Contains(st.AsGodotDictionary()["id"].AsString())) done++;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 14);
            Label name = UiKit.Label(city["name"].AsString(), 28);
            name.CustomMinimumSize = new Vector2(190, 0);
            row.AddChild(name);
            var bar = new ProgressBar
            {
                MaxValue = stages.Count,
                Value = done,
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(0, 26),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            };
            bar.AddThemeStyleboxOverride("background", UiKit.Box(UiKit.Grey.Lightened(0.4f), 13));
            bar.AddThemeStyleboxOverride("fill", UiKit.Box(UiKit.Mint, 13));
            row.AddChild(bar);
            row.AddChild(UiKit.Label($"{done}/{stages.Count}", 26, UiKit.Grey.Darkened(0.3f)));
            _body.AddChild(row);
        }
    }
}
