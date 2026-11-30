using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Ui;

/// WORLD TOUR. 지역을 고른다. 고르면 그 지역에서 아직 못 깬 첫 스테이지의 지도로 간다. 다 깬 지역이면 첫 스테이지다.
///
/// 앞 지역을 다 깨야 다음 지역이 열린다(Tour). 다 깬 지역은 언제든 다시 들어가 할 수 있다.
/// 별로 여는 규칙(docs/09)은 별이 생긴 뒤에 바꾼다.
public partial class RegionsScreen : BaseScreen
{
    /// cities: stages.json 의 cities, cleared: 클리어한 스테이지 ID들
    public void Setup(GArray cities, Godot.Collections.Array<string> cleared)
    {
        Fill(new Color(0.87f, 0.96f, 0.98f, 0.96f));
        VBoxContainer v = Column(40, 70, 60, 14);
        v.AddChild(Centered("WORLD TOUR", 64, UiKit.Ink));
        v.AddChild(Centered("지역을 고르세요", 26, UiKit.Grey.Darkened(0.3f)));
        v.AddChild(Scroll(out VBoxContainer list, 12));
        for (int i = 0; i < cities.Count; i++)
        {
            GDict city = cities[i].AsGodotDictionary();
            int total = 0;
            int done = 0;
            foreach (Variant sv in city["stages"].AsGodotArray())
            {
                GDict s = sv.AsGodotDictionary();
                if (!s["ready"].AsBool()) continue;
                total++;
                if (cleared.Contains(s["id"].AsString())) done++;
            }
            string name = city["name"].AsString();
            bool open = Tour.IsOpen(cities, cleared, i);
            bool complete = Tour.IsComplete(cities, cleared, i);
            string entry = Tour.EntryStage(cities, cleared, i);
            // 다 깬 지역은 다시 할 수 있다
            string text = !open ? $"{i + 1}  {name}      LOCKED" : (complete ? $"{i + 1}  {name}      {done} / {total}  ★ REPLAY" : $"{i + 1}  {name}      {done} / {total}");
            Color color = open ? (complete ? UiKit.Mint : UiKit.Coral) : UiKit.Grey;
            Button b = UiKit.Button(text, color, 36);
            b.Alignment = HorizontalAlignment.Left;
            b.CustomMinimumSize = new Vector2(0, 104);
            if (open && entry != "") Link(b, "stage", entry);
            else b.Disabled = true;
            list.AddChild(b);
        }
        v.AddChild(Link(UiKit.Button("BACK", UiKit.Ink, 32), "menu"));
    }
}
