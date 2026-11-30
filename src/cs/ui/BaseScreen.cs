using Godot;

namespace SmashCity.Ui;

/// 공간 하나를 그리는 화면들의 바탕. 화면은 스스로 다른 공간을 열지 않고 Go 로 알리기만 한다.
public partial class BaseScreen : Control
{
    /// to: 가려는 곳이나 일어난 일, arg: 딸린 값(스테이지 ID 등)
    [Signal]
    public delegate void GoEventHandler(string to, string arg);

    protected void Emit(string to, string arg = "") => EmitSignal(SignalName.Go, to, arg);

    /// 안드로이드의 뒤로 단추를 눌렀다. 화면이 스스로 한 단계 물러났으면 true. 아니면 본체가 위 공간으로 보낸다.
    public virtual bool Back() => false;

    /// 화면을 가득 채우고 바탕색을 깐다. 바탕색의 알파가 낮으면 뒤의 도시가 비친다.
    protected void Fill(Color bg)
    {
        Theme = UiKit.Theme();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var back = new ColorRect { Color = bg };
        back.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // 바탕이 누름을 삼키면 화면 자신이 받지 못한다(시작 화면의 TAP TO START). 화면이 직접 받아 뒤의 것을 가린다.
        back.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(back);
    }

    /// 가장자리를 띄운 세로 줄.
    protected VBoxContainer Column(int side, int top, int bottom, int gap)
    {
        var m = new MarginContainer();
        m.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        m.AddThemeConstantOverride("margin_left", side);
        m.AddThemeConstantOverride("margin_right", side);
        m.AddThemeConstantOverride("margin_top", top);
        m.AddThemeConstantOverride("margin_bottom", bottom);
        m.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(m);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", gap);
        v.MouseFilter = MouseFilterEnum.Ignore;
        m.AddChild(v);
        return v;
    }

    protected static Label Centered(string text, int size, Color color)
    {
        Label l = UiKit.Label(text, size, color);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }

    protected static Control Spacer() => new() { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };

    protected Button Link(Button b, string to, string arg = "")
    {
        b.Pressed += () => Emit(to, arg);
        return b;
    }

    protected static ScrollContainer Scroll(out VBoxContainer list, int gap)
    {
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", gap);
        scroll.AddChild(list);
        return scroll;
    }

    protected static void Clear(Node parent)
    {
        foreach (Node c in parent.GetChildren())
        {
            parent.RemoveChild(c);
            c.QueueFree();
        }
    }
}
