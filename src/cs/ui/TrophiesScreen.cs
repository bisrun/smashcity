using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Ui;

/// TROPHIES. 부순 목표 건물을 모아 보여 준다. 스테이지 하나에 트로피 하나다.
///
/// 지금은 이름표뿐이다. 건물 모형과 실제 정보(높이, 준공 연도)는 아직 없다.
public partial class TrophiesScreen : BaseScreen
{
    public void Setup(GArray cities, Godot.Collections.Array<string> cleared)
    {
        Fill(new Color(0.99f, 0.97f, 0.92f, 0.98f));
        VBoxContainer v = Column(36, 70, 50, 14);
        v.AddChild(Centered("TROPHIES", 64, UiKit.Ink));
        int total = 0;
        foreach (Variant c in cities) total += c.AsGodotDictionary()["stages"].AsGodotArray().Count;
        v.AddChild(Centered($"{cleared.Count} / {total}", 34, UiKit.Gold.Darkened(0.1f)));
        v.AddChild(Scroll(out VBoxContainer list, 10));
        foreach (Variant c in cities)
        {
            GDict city = c.AsGodotDictionary();
            GArray stages = city["stages"].AsGodotArray();
            int done = 0;
            foreach (Variant s in stages)
                if (cleared.Contains(s.AsGodotDictionary()["id"].AsString())) done++;
            list.AddChild(UiKit.Label($"{city["name"].AsString()}   {done} / {stages.Count}", 32));
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 10);
            grid.AddThemeConstantOverride("v_separation", 10);
            foreach (Variant sv in stages)
            {
                GDict s = sv.AsGodotDictionary();
                bool got = cleared.Contains(s["id"].AsString());
                PanelContainer chip = UiKit.Chip(got ? $"★ {s["name"].AsString()}" : "?", got ? UiKit.Gold : UiKit.Grey.Lightened(0.2f), Colors.White, 24);
                chip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                grid.AddChild(chip);
            }
            list.AddChild(grid);
        }
        v.AddChild(Link(UiKit.Button("BACK", UiKit.Ink, 32), "menu"));
    }
}
