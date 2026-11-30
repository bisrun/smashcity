using Godot;

namespace SmashCity.Ui;

/// 시작 화면. 로고를 보여 주고, 누르면 로그인(처음)이나 메인 메뉴로 간다.
public partial class TitleScreen : BaseScreen
{
    private Label _tap;
    private double _time;

    public void Setup()
    {
        Fill(new Color(0.87f, 0.96f, 0.98f, 0.55f));
        VBoxContainer v = Column(60, 300, 260, 0);
        PanelContainer title = UiKit.Panel(new Color(1, 1, 1, 0.9f), 56, 36);
        var words = new VBoxContainer();
        words.AddThemeConstantOverride("separation", -30);
        words.AddChild(Centered("SMASH", 150, UiKit.Coral));
        words.AddChild(Centered("CITY", 150, UiKit.Ink));
        title.MouseFilter = MouseFilterEnum.Ignore;
        title.AddChild(words);
        v.AddChild(title);
        v.AddChild(Spacer());
        _tap = Centered("TAP TO START", 54, UiKit.Ink);
        v.AddChild(_tap);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (_tap != null) _tap.Modulate = new Color(1, 1, 1, (float)(0.55 + 0.45 * Mathf.Sin(_time * 4.0)));
    }

    public override void _GuiInput(InputEvent e)
    {
        if ((e is InputEventScreenTouch touch && touch.Pressed) || (e is InputEventMouseButton mouse && mouse.Pressed))
        {
            AcceptEvent();
            Emit("title_done");
        }
    }
}
