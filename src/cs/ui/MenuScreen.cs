using Godot;

namespace SmashCity.Ui;

/// 메인 메뉴. 모든 공간으로 가는 중심이다. 뒤에는 이어 할 스테이지의 도시가 비친다.
public partial class MenuScreen : BaseScreen
{
    /// next: 이어 할 곳("서울 3/10 · 강남"), who: 위쪽에 쓸 이름과 레벨, coins: 가진 코인
    public void Setup(string next, string who, int coins)
    {
        Fill(new Color(1, 1, 1, 0.18f));
        VBoxContainer v = Column(40, 70, 90, 18);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 10);
        top.AddChild(Link(UiKit.Button(who, UiKit.Ink, 26), "crew"));
        top.AddChild(UiKit.Chip($"COIN {UiKit.Number(coins)}", UiKit.Gold, Colors.White, 24));
        top.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        top.AddChild(Link(UiKit.Button("OPTIONS", UiKit.Grey.Darkened(0.25f), 26), "settings"));
        v.AddChild(top);
        PanelContainer title = UiKit.Panel(new Color(1, 1, 1, 0.86f), 44, 22);
        var words = new VBoxContainer();
        words.AddThemeConstantOverride("separation", -26);
        words.AddChild(Centered("SMASH", 124, UiKit.Coral));
        words.AddChild(Centered("CITY", 124, UiKit.Ink));
        title.AddChild(words);
        v.AddChild(title);
        v.AddChild(Spacer());
        PanelContainer where = UiKit.Chip(next, new Color(1, 1, 1, 0.9f), UiKit.Ink, 28);
        where.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        v.AddChild(where);
        Button play = UiKit.Button("PLAY", UiKit.Coral, 76);
        play.CustomMinimumSize = new Vector2(0, 170);
        v.AddChild(Link(play, "play_next"));
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 16);
        foreach (var (text, to, color) in new[] { ("WORLD TOUR", "regions", UiKit.Mint), ("CREW", "crew", UiKit.Sky), ("TROPHIES", "trophies", UiKit.Gold), ("RANKING", "ranking", UiKit.Gold) })
        {
            Button b = UiKit.Button(text, color, 32);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            b.CustomMinimumSize = new Vector2(0, 96);
            grid.AddChild(Link(b, to));
        }
        v.AddChild(grid);
    }
}
