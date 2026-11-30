using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Ui;

/// 화면 UI가 함께 쓰는 색, 글꼴, 작은 부품.
///
/// 글꼴은 Jua 다(SIL Open Font License, assets/fonts/OFL.txt). 둥글둥글한 한글 글꼴이다.
public partial class UiKit : RefCounted
{
    public static readonly Color Ink = new("14213D");
    public static readonly Color Paper = new(1, 1, 1, 0.9f);
    public static readonly Color Coral = new("F0645A");
    public static readonly Color Gold = new("F5A623");
    public static readonly Color Mint = new("3DBE8B");
    public static readonly Color Sky = new("6FB8FF");
    public static readonly Color Grey = new("B9C1CE");

    private static Theme _theme;

    /// 모든 UI에 거는 테마. 글꼴만 바꾼다.
    public static Theme Theme()
    {
        if (_theme != null) return _theme;
        _theme = new Theme();
        var font = GD.Load<Font>("res://assets/fonts/Jua-Regular.ttf");
        if (font != null) _theme.DefaultFont = font;
        _theme.DefaultFontSize = 30;
        return _theme;
    }

    public static Font Font() => Theme().DefaultFont;

    /// 모서리가 둥근 판.
    public static StyleBoxFlat Box(Color color, int radius, int pad = 0)
    {
        var sb = new StyleBoxFlat { BgColor = color };
        sb.SetCornerRadiusAll(radius);
        sb.SetContentMarginAll(pad);
        return sb;
    }

    public static Label Label(string text, int size) => Label(text, size, Ink);

    public static Label Label(string text, int size, Color color)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }

    /// 색 바탕 위에 글자가 놓인 알약 모양 표지.
    public static PanelContainer Chip(string text, Color bg, Color fg, int size = 24)
    {
        var p = new PanelContainer();
        StyleBoxFlat sb = Box(bg, 40);
        sb.ContentMarginLeft = 18;
        sb.ContentMarginRight = 18;
        sb.ContentMarginTop = 4;
        sb.ContentMarginBottom = 4;
        p.AddThemeStyleboxOverride("panel", sb);
        Label l = Label(text, size, fg);
        l.Name = "Text";
        p.AddChild(l);
        return p;
    }

    public static PanelContainer Panel(Color color, int radius, int pad)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Box(color, radius, pad));
        return p;
    }

    public static Button Button(string text, Color color) => Button(text, color, 34, Colors.White);

    public static Button Button(string text, Color color, int size) => Button(text, color, size, Colors.White);

    /// GDScript 에서 부르는 단추. GDScript 는 같은 이름의 정적 메서드가 여럿이면 찾지 못한다. 본체를 옮기면 없앤다.
    public static Button MakeButton(string text, Color color, int size) => Button(text, color, size, Colors.White);

    /// 도톰한 단추.
    public static Button Button(string text, Color color, int size, Color fg)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", size);
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
            b.AddThemeColorOverride(state, fg);
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
        {
            StyleBoxFlat sb = Box(state == "pressed" ? color.Darkened(0.12f) : color, 28);
            sb.ContentMarginLeft = 26;
            sb.ContentMarginRight = 26;
            sb.ContentMarginTop = 14;
            sb.ContentMarginBottom = 14;
            sb.BorderWidthBottom = state == "pressed" ? 0 : 6;
            sb.BorderColor = color.Darkened(0.25f);
            b.AddThemeStyleboxOverride(state, sb);
        }
        return b;
    }

    /// 점수를 천 단위로 끊어 쓴다.
    public static string Number(int n)
    {
        string s = System.Math.Abs((long)n).ToString();
        string tail = "";
        while (s.Length > 3)
        {
            tail = "," + s[^3..] + tail;
            s = s[..^3];
        }
        return (n < 0 ? "-" : "") + s + tail;
    }

    /// 순위 목록 한 줄씩을 담은 상자. mark 번째 줄(1부터)을 강조한다.
    public static VBoxContainer Ranking(GArray entries, int mark)
    {
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 6);
        if (entries.Count == 0)
        {
            v.AddChild(Label("아직 기록이 없어요", 26, Grey));
            return v;
        }
        for (int i = 0; i < entries.Count; i++)
        {
            GDict e = entries[i].AsGodotDictionary();
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 14);
            bool mine = i + 1 == mark;
            Color color = mine ? Coral : Ink;
            PanelContainer place = Chip((i + 1).ToString(), i == 0 ? Gold : (mine ? Coral : Grey), Colors.White, 22);
            place.CustomMinimumSize = new Vector2(54, 0);
            row.AddChild(place);
            Label score = Label(Number(e["score"].AsInt32()), 30, color);
            score.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(score);
            if (e.ContainsKey("gear") && e["gear"].AsString() != "") row.AddChild(Chip("GEAR", Sky, Colors.White, 16));
            bool cleared = e.ContainsKey("cleared") && e["cleared"].AsBool();
            row.AddChild(Label(cleared ? "CLEAR" : "", 22, Mint));
            row.AddChild(Label(e.ContainsKey("at") ? e["at"].AsString() : "", 20, Grey));
            v.AddChild(row);
        }
        return v;
    }
}
