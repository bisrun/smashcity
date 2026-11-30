using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Ui;

/// RANKING. 스테이지별 점수 순위를 지역을 넘겨 가며 본다. 이 기기 안의 순위다.
public partial class RankingScreen : BaseScreen
{
    private GArray _cities = new();
    private SaveData _save;
    private Label _title;
    private VBoxContainer _list;

    /// 지금 보고 있는 지역의 번호 (0부터)
    public int Region { get; private set; }

    public void Setup(GArray cities, SaveData save, int region)
    {
        _cities = cities;
        _save = save;
        Fill(new Color(0.96f, 0.97f, 0.99f, 0.98f));
        VBoxContainer v = Column(36, 70, 50, 14);
        v.AddChild(Centered("RANKING", 64, UiKit.Ink));
        v.AddChild(Centered("이 기기의 기록입니다", 22, UiKit.Grey.Darkened(0.3f)));
        var nav = new HBoxContainer();
        nav.AddThemeConstantOverride("separation", 12);
        Button prev = UiKit.Button("◀", UiKit.Sky, 34);
        prev.Pressed += () => Open(Region - 1);
        nav.AddChild(prev);
        _title = Centered("", 40, UiKit.Ink);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        nav.AddChild(_title);
        Button next = UiKit.Button("▶", UiKit.Sky, 34);
        next.Pressed += () => Open(Region + 1);
        nav.AddChild(next);
        v.AddChild(nav);
        v.AddChild(Scroll(out _list, 12));
        v.AddChild(Link(UiKit.Button("BACK", UiKit.Ink, 32), "menu"));
        Open(region);
    }

    /// 지역을 연다. 끝을 넘으면 처음으로 돈다.
    public void Open(int region)
    {
        Region = Mathf.PosMod(region, _cities.Count);
        GDict city = _cities[Region].AsGodotDictionary();
        int sum = 0;
        Clear(_list);
        GArray stages = city["stages"].AsGodotArray();
        for (int i = 0; i < stages.Count; i++)
        {
            GDict s = stages[i].AsGodotDictionary();
            string id = s["id"].AsString();
            sum += _save.best(id);
            PanelContainer card = UiKit.Panel(Colors.White, 24, 16);
            var rows = new VBoxContainer();
            rows.AddThemeConstantOverride("separation", 6);
            card.AddChild(rows);
            rows.AddChild(UiKit.Label($"{i + 1}  {s["name"].AsString()}", 30));
            rows.AddChild(UiKit.Ranking(_save.top(id, 3), 0));
            _list.AddChild(card);
        }
        _title.Text = $"{Region + 1}. {city["name"].AsString()}   {UiKit.Number(sum)}";
    }
}
