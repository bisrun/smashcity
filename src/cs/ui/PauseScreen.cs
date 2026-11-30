using Godot;

namespace SmashCity.Ui;

/// 일시정지. 플레이 중 멈춤 단추나 안드로이드의 뒤로 단추로 연다.
public partial class PauseScreen : BaseScreen
{
    public void Setup(string stage)
    {
        Fill(new Color(0.05f, 0.08f, 0.16f, 0.6f));
        PanelContainer card = UiKit.Panel(new Color(1, 1, 1, 0.98f), 44, 34);
        card.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        card.CustomMinimumSize = new Vector2(520, 0);
        card.GrowHorizontal = GrowDirection.Both;
        card.GrowVertical = GrowDirection.Both;
        AddChild(card);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 18);
        card.AddChild(v);
        v.AddChild(Centered("PAUSED", 72, UiKit.Ink));
        v.AddChild(Centered(stage, 28, UiKit.Grey.Darkened(0.3f)));
        Button resume = UiKit.Button("RESUME", UiKit.Coral, 52);
        resume.CustomMinimumSize = new Vector2(0, 120);
        v.AddChild(Link(resume, "resume"));
        v.AddChild(Link(UiKit.Button("RETRY", UiKit.Mint, 36), "retry"));
        v.AddChild(Link(UiKit.Button("HOME", UiKit.Ink, 36), "home"));
    }

    public override bool Back()
    {
        Emit("resume");
        return true;
    }
}
