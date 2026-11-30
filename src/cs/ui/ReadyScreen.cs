using System.Collections.Generic;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Ui;

/// 출발 준비. 스테이지를 누르면 아래에서 올라오는 판이다. 판을 시작하기 전에 알 것과 고를 것을 모은다.
public partial class ReadyScreen : BaseScreen
{
    private string _gear = "";
    private readonly Dictionary<string, Button> _gearButtons = new();

    /// info: {title, grade, best, ride, top: Array(순위 기록), gear: Array({id, name, about, count})}
    public void Setup(GDict info)
    {
        Fill(new Color(0.05f, 0.08f, 0.16f, 0.55f));
        PanelContainer card = UiKit.Panel(new Color(1, 1, 1, 0.98f), 44, 30);
        card.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        card.OffsetLeft = 24;
        card.OffsetRight = -24;
        card.OffsetBottom = -60;
        card.GrowVertical = GrowDirection.Begin;
        AddChild(card);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 16);
        card.AddChild(v);
        v.AddChild(Centered(info["title"].AsString(), 54, UiKit.Ink));
        var chips = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        chips.AddThemeConstantOverride("separation", 10);
        chips.AddChild(UiKit.Chip($"GRADE {info["grade"]}", UiKit.Coral, Colors.White, 26));
        chips.AddChild(UiKit.Chip($"BEST {UiKit.Number(info["best"].AsInt32())}", UiKit.Gold, Colors.White, 26));
        chips.AddChild(UiKit.Chip(info["ride"].AsString(), UiKit.Sky, Colors.White, 26));
        v.AddChild(chips);
        v.AddChild(UiKit.Label("RANKING", 26, UiKit.Grey.Darkened(0.3f)));
        v.AddChild(UiKit.Ranking(info["top"].AsGodotArray(), 0));

        v.AddChild(UiKit.Label("GEAR  (한 판에 하나)", 26, UiKit.Grey.Darkened(0.3f)));
        GArray owned = info["gear"].AsGodotArray();
        if (owned.Count == 0)
        {
            v.AddChild(UiKit.Label("가진 출발 아이템이 없어요. CREW 의 GEAR 에서 살 수 있어요.", 22, UiKit.Grey.Darkened(0.2f)));
        }
        else
        {
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 10);
            grid.AddThemeConstantOverride("v_separation", 10);
            v.AddChild(grid);
            AddGear(grid, "", "NONE");
            foreach (Variant gv in owned)
            {
                GDict g = gv.AsGodotDictionary();
                AddGear(grid, g["id"].AsString(), $"{g["name"].AsString()}  ×{g["count"].AsInt32()}");
            }
            Mark();
        }

        Button start = UiKit.Button("START", UiKit.Coral, 64);
        start.CustomMinimumSize = new Vector2(0, 130);
        start.Pressed += () => Emit("start", _gear);
        v.AddChild(start);
        v.AddChild(Link(UiKit.Button("CLOSE", UiKit.Grey.Darkened(0.25f), 26), "close"));
    }

    private void AddGear(GridContainer grid, string id, string text)
    {
        Button b = UiKit.Button(text, UiKit.Mint, 26);
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        b.Pressed += () =>
        {
            _gear = id;
            Mark();
        };
        _gearButtons[id] = b;
        grid.AddChild(b);
    }

    private void Mark()
    {
        foreach (var (id, b) in _gearButtons)
            b.Modulate = id == _gear ? Colors.White : new Color(0.62f, 0.66f, 0.72f);
    }

    public override bool Back()
    {
        Emit("close");
        return true;
    }
}
