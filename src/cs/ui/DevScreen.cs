using System;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Ui;

/// DEV ROOM. 개발과 테스트에 쓰는 창이다. 설정 화면의 숨긴 동작으로 연다.
///
/// 예쁘게 만들지 않는다. 한눈에 읽히면 된다. 기능이 늘어도 한 화면이 넘치지 않게 단계로 나눈다.
///   DEV ROOM → STAGE JUMP → 지역 → 스테이지
/// 여기서 들어간 판은 기록에 남지 않고 진행도 열지 않는다.
public partial class DevScreen : BaseScreen
{
    private static readonly Color RowColor = new(0.2f, 0.24f, 0.32f);

    private GArray _cities = new();
    private Godot.Collections.Array<string> _cleared = new();
    private GDict _info = new();
    /// 지금 보고 있는 단계. -2 는 처음, -1 은 지역 목록, 0 이상은 그 지역의 스테이지 목록
    private int _at = -2;
    private Label _title;
    private Label _hint;
    private VBoxContainer _list;

    /// cities: stages.json 의 cities, cleared: 클리어한 스테이지 ID들, info: 스테이지 ID → {grade, base}
    public void Setup(GArray cities, Godot.Collections.Array<string> cleared, GDict info)
    {
        _cities = cities;
        _cleared = cleared;
        _info = info;
        Fill(new Color(0.1f, 0.12f, 0.16f, 1.0f));
        VBoxContainer v = Column(24, 60, 40, 10);
        _title = UiKit.Label("", 44, Colors.White);
        v.AddChild(_title);
        _hint = UiKit.Label("", 22, UiKit.Grey);
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        v.AddChild(_hint);
        v.AddChild(Scroll(out _list, 10));
        Button back = UiKit.Button("BACK", UiKit.Grey.Darkened(0.3f), 30);
        back.Pressed += () => Back();
        v.AddChild(back);
        Open(-2);
    }

    private void Row(string text, Action action, bool enabled = true)
    {
        Button b = UiKit.Button(text, RowColor, 30);
        b.Alignment = HorizontalAlignment.Left;
        b.CustomMinimumSize = new Vector2(0, 84);
        b.Disabled = !enabled;
        b.Pressed += action;
        _list.AddChild(b);
    }

    private void Open(int at)
    {
        _at = at;
        Clear(_list);
        if (at == -2)
        {
            _title.Text = "DEV ROOM";
            _hint.Text = "개발과 테스트용 창입니다.";
            Row("STAGE JUMP      스테이지 바로가기  ▶", () => Open(-1));
            return;
        }
        if (at == -1)
        {
            _title.Text = "STAGE JUMP";
            _hint.Text = "지역을 고르세요.";
            for (int r = 0; r < _cities.Count; r++)
            {
                GDict c = _cities[r].AsGodotDictionary();
                GArray list = c["stages"].AsGodotArray();
                int done = 0;
                foreach (Variant s in list)
                    if (_cleared.Contains(s.AsGodotDictionary()["id"].AsString())) done++;
                int region = r;
                Row($"{r + 1}. {c["name"].AsString()} ({c["id"].AsString()})      깬 판 {done}/{list.Count}  ▶", () => Open(region));
            }
            return;
        }
        GDict city = _cities[at].AsGodotDictionary();
        _title.Text = $"{at + 1}. {city["name"].AsString()}";
        _hint.Text = "스테이지를 누르면 바로 시작합니다. 기록은 남지 않습니다.";
        GArray stages = city["stages"].AsGodotArray();
        for (int i = 0; i < stages.Count; i++)
        {
            GDict s = stages[i].AsGodotDictionary();
            string id = s["id"].AsString();
            GDict about = _info.ContainsKey(id) ? _info[id].AsGodotDictionary() : new GDict();
            string grade = about.ContainsKey("grade") ? about["grade"].ToString() : "?";
            bool road = about.ContainsKey("base") && about["base"].AsString() == "road";
            bool ready = s["ready"].AsBool();
            string text = $"{at + 1}-{i + 1}  {s["name"].AsString()}      등급 {grade}  {(road ? "도로" : "강")}{(_cleared.Contains(id) ? "  ✔" : "")}";
            Row(ready ? text : text + "  (지도 없음)", () => Emit("dev_stage", id), ready);
        }
    }

    /// 한 단계 위로 간다. 처음 단계에서는 설정으로 나간다.
    public override bool Back()
    {
        if (_at == -2) Emit("settings");
        else Open(_at >= 0 ? -1 : -2);
        return true;
    }
}
