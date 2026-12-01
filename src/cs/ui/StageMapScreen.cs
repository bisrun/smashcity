using System;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Ui;

/// 스테이지와 스테이지 사이에 뜨는 화면. 굽이진 길 위에 스테이지를 늘어놓아 얼마나 왔고 얼마나 남았는지를 보여 준다.
///
/// 캐주얼 게임에서 흔히 쓰는 "레벨 길" 화면의 짜임을 따랐다. 하늘과 언덕과 풀밭을 배경으로 길이 아래에서 위로 올라가고,
/// 스테이지는 도톰한 단추로 놓인다. 깬 곳은 초록 단추에 별, 이번에 할 곳은 빨간 단추에 통통 튀는 표지, 못 가는 곳은 자물쇠다.
/// 한 판이 끝난 뒤에는 그 판의 결과와 순위를 함께 보여 준다.
/// PLAY 단추를 누르면 Started 가, 스테이지의 단추나 이름표를 누르면 Picked 가 난다. 빈 곳을 눌러서는 아무 일도 없다.
public partial class StageMapScreen : Control
{
    [Signal]
    public delegate void StartedEventHandler();

    /// 깼거나 이번에 할 스테이지의 단추를 눌렀다. index 는 스테이지 번호(0부터)
    [Signal]
    public delegate void PickedEventHandler(int index);

    private static readonly Color SkyTop = new("9ED8F0");
    private static readonly Color SkyLow = new("DFF4FA");
    private static readonly Color GrassTop = new("C4E9A9");
    private static readonly Color GrassLow = new("9FD88A");
    private static readonly Color Road = new("FFF1D6");
    private static readonly Color RoadEdge = new("E3C99B");
    private static readonly Color Locked = new("AEB8C6");
    private static readonly Color Silver = new("B8C4D2");
    private static readonly Color Bronze = new("D99A6C");

    private GArray _stages = new();
    private Godot.Collections.Array<string> _cleared = new();
    private GDict _best = new();
    private int _current;
    private string _city = "";
    private double _time;
    private Vector2[] _points = Array.Empty<Vector2>();
    private Vector2[] _road = Array.Empty<Vector2>();
    private float _radius = 50.0f;
    private bool _readyToStart;
    private PanelContainer _card;
    private Rect2 _playRect;
    /// 스테이지마다의 이름표 자리. 그릴 때 채운다. 이름표를 눌러도 그 스테이지를 고른 것으로 친다.
    private Rect2[] _tags = System.Array.Empty<Rect2>();

    /// stages: [{id, name, ready}], cleared: 클리어한 ID들, current: 이번에 할 스테이지의 번호(0부터),
    /// best: 스테이지 ID → 최고 점수, ranking: 아래에 보여 줄 순위 목록.
    /// result 가 비어 있지 않으면 방금 끝난 판의 결과다: {cleared, score, rank}. xp, coins, level_up 이 함께 올 수 있다.
    public void Setup(string city, GArray stages, Godot.Collections.Array<string> cleared, int current, GDict best, GArray ranking, GDict result)
    {
        Theme = UiKit.Theme();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _city = city;
        _stages = stages;
        _cleared = cleared;
        _current = current;
        _best = best;

        // 아래쪽 판: 결과와 순위
        _card = UiKit.Panel(new Color(1, 1, 1, 0.97f), 36, 24);
        var sb = (StyleBoxFlat)_card.GetThemeStylebox("panel");
        sb.ShadowColor = new Color(0.08f, 0.13f, 0.24f, 0.18f);
        sb.ShadowSize = 18;
        sb.ShadowOffset = new Vector2(0, 8);
        _card.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _card.OffsetLeft = 30;
        _card.OffsetRight = -30;
        _card.OffsetBottom = -196;
        _card.GrowVertical = GrowDirection.Begin;
        _card.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_card);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 10);
        _card.AddChild(rows);
        bool hasResult = result.Count > 0;
        int rank = hasResult && result.ContainsKey("rank") ? result["rank"].AsInt32() : 0;
        if (hasResult)
        {
            bool won = result["cleared"].AsBool();
            rows.AddChild(CenteredLabel(won ? "CLEAR!" : "GAME OVER", 64, won ? UiKit.Mint : UiKit.Coral));
            rows.AddChild(CenteredLabel(UiKit.Number(result["score"].AsInt32()), 56, UiKit.Ink));
            if (result.ContainsKey("xp"))
            {
                bool levelUp = result.ContainsKey("level_up") && result["level_up"].AsBool();
                rows.AddChild(CenteredLabel($"+{result["xp"].AsInt32()} XP    +{result["coins"].AsInt32()} COIN{(levelUp ? "    LEVEL UP!" : "")}", 28, UiKit.Sky.Darkened(0.2f)));
            }
            if (rank > 0) rows.AddChild(CenteredLabel($"RANK #{rank}", 30, UiKit.Gold));
        }
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 10);
        head.AddChild(UiKit.Label("RANKING", 30));
        Label where = UiKit.Label(current < stages.Count ? stages[current].AsGodotDictionary()["name"].AsString() : "", 24, UiKit.Grey);
        where.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        head.AddChild(where);
        rows.AddChild(head);
        // 결과가 함께 뜰 때는 판이 길어지므로 순위를 셋만 보여 준다
        rows.AddChild(RankingList(ranking, hasResult ? 3 : ranking.Count, rank));

        Resized += Layout;
        CallDeferred(MethodName.Layout);
        // 뜨자마자 눌려서 넘어가는 일을 막는다
        if (IsInsideTree()) GetTree().CreateTimer(0.6).Timeout += () => _readyToStart = true;
        else _readyToStart = true;
    }

    private static Label CenteredLabel(string text, int size, Color color)
    {
        Label l = UiKit.Label(text, size, color);
        l.HorizontalAlignment = HorizontalAlignment.Center;
        return l;
    }

    /// 순위 목록. 1, 2, 3위는 금, 은, 동 메달이고 방금 낸 기록은 색 바탕으로 띄운다.
    private static VBoxContainer RankingList(GArray entries, int limit, int mark)
    {
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 6);
        if (entries.Count == 0)
        {
            v.AddChild(UiKit.Label("첫 기록을 남겨 보세요", 26, UiKit.Grey));
            return v;
        }
        Color[] medals = { UiKit.Gold, Silver, Bronze };
        for (int i = 0; i < Math.Min(limit, entries.Count); i++)
        {
            GDict e = entries[i].AsGodotDictionary();
            bool mine = i + 1 == mark;
            PanelContainer line = UiKit.Panel(mine ? new Color("FFF0EE") : new Color(0, 0, 0, 0), 20, 0);
            var lsb = (StyleBoxFlat)line.GetThemeStylebox("panel");
            lsb.ContentMarginLeft = 10;
            lsb.ContentMarginRight = 14;
            lsb.ContentMarginTop = 4;
            lsb.ContentMarginBottom = 4;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 14);
            line.AddChild(row);
            PanelContainer medal = UiKit.Chip((i + 1).ToString(), i < 3 ? medals[i] : new Color("DCE2EA"), i < 3 ? Colors.White : UiKit.Ink, 24);
            medal.CustomMinimumSize = new Vector2(58, 0);
            medal.GetNode<Label>("Text").HorizontalAlignment = HorizontalAlignment.Center;
            row.AddChild(medal);
            Label score = UiKit.Label(UiKit.Number(e["score"].AsInt32()), 34, mine ? UiKit.Coral : UiKit.Ink);
            score.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(score);
            if (e.ContainsKey("gear") && e["gear"].AsString() != "") row.AddChild(UiKit.Chip("GEAR", UiKit.Sky, Colors.White, 16));
            if (e.ContainsKey("cleared") && e["cleared"].AsBool()) row.AddChild(UiKit.Chip("CLEAR", UiKit.Mint, Colors.White, 18));
            Label when = UiKit.Label(e.ContainsKey("at") ? e["at"].AsString() : "", 20, UiKit.Grey);
            when.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(when);
            v.AddChild(line);
        }
        return v;
    }

    internal void Layout()
    {
        int n = _stages.Count;
        if (n == 0 || Size.Y <= 0.0f) return;
        const float top = 300.0f;
        float bottom = Size.Y - 250.0f - _card.Size.Y - 60.0f;
        bottom = Math.Max(bottom, top + 70.0f * n);
        float gap = (bottom - top) / Math.Max(1.0f, n - 1.0f);
        _radius = Math.Clamp(gap * 0.34f, 30.0f, 54.0f);
        _points = new Vector2[n];
        for (int i = 0; i < n; i++)
            _points[i] = new Vector2(Size.X * 0.5f + (i % 2 == 0 ? -1.0f : 1.0f) * Size.X * 0.2f, bottom - gap * i);
        // 단추들을 부드럽게 잇는 길
        var curve = new Curve2D();
        curve.AddPoint(_points[0] + new Vector2(-60, gap * 0.9f), Vector2.Zero, new Vector2(0, -gap * 0.4f));
        for (int i = 0; i < n; i++)
        {
            Vector2 tangent = (_points[Math.Min(i + 1, n - 1)] - _points[Math.Max(i - 1, 0)]) * 0.25f;
            curve.AddPoint(_points[i], -tangent, tangent);
        }
        curve.AddPoint(_points[n - 1] + new Vector2(70, -gap * 0.9f), new Vector2(0, gap * 0.4f), Vector2.Zero);
        curve.BakeInterval = 12.0f;
        _road = curve.GetBakedPoints();
        _playRect = new Rect2(Size.X / 2.0f - 220.0f, Size.Y - 170.0f, 440.0f, 104.0f);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _time += delta;
        QueueRedraw();
    }

    private string StageId(int i) => _stages[i].AsGodotDictionary()["id"].AsString();

    public override void _Draw()
    {
        if (_points.Length == 0) return;
        Font font = UiKit.Font();
        float w = Size.X;
        float h = Size.Y;
        const float horizon = 250.0f;
        float time = (float)_time;
        // 하늘과 풀밭
        DrawPolygon(new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, horizon), new Vector2(0, horizon) }, new[] { SkyTop, SkyTop, SkyLow, SkyLow });
        foreach (var (fx, r, color) in new[] { (0.12f, 150.0f, new Color("A9DCA0")), (0.42f, 190.0f, new Color("9CD3A8")), (0.74f, 160.0f, new Color("A9DCA0")), (0.98f, 200.0f, new Color("93CBA4")) })
            DrawCircle(new Vector2(w * fx, horizon + r * 0.45f), r, color);
        DrawPolygon(new[] { new Vector2(0, horizon), new Vector2(w, horizon), new Vector2(w, h), new Vector2(0, h) }, new[] { GrassTop, GrassTop, GrassLow, GrassLow });
        foreach (var (fx, y, s) in new[] { (0.16f, 70.0f, 1.0f), (0.82f, 120.0f, 0.8f), (0.52f, 40.0f, 0.6f) })
        {
            var c = new Vector2(Mathf.PosMod(w * fx + time * 9.0f * s, w + 240.0f) - 120.0f, y);
            foreach (Vector2 puff in new[] { new Vector2(-34, 6), new Vector2(0, -8), new Vector2(34, 6), new Vector2(0, 12) })
                DrawCircle(c + puff * s, 30.0f * s, new Color(1, 1, 1, 0.92f));
        }

        // 길: 그림자, 가장자리, 바닥, 가운데 점선
        var shadow = new Vector2[_road.Length];
        for (int i = 0; i < _road.Length; i++) shadow[i] = _road[i] + new Vector2(0, 10);
        if (_road.Length >= 2)
        {
            DrawPolyline(shadow, new Color(0.1f, 0.25f, 0.1f, 0.12f), 66.0f, true);
            DrawPolyline(_road, RoadEdge, 64.0f, true);
            DrawPolyline(_road, Road, 52.0f, true);
        }
        for (int i = 0; i < _road.Length - 2; i += 4)
            DrawLine(_road[i], _road[i + 2], new Color(1, 1, 1, 0.9f), 5.0f, true);

        // 길가의 나무와 작은 집
        Color[] roofs = { UiKit.Coral, UiKit.Sky, UiKit.Gold };
        for (int i = 3; i < _road.Length - 3; i += 9)
        {
            Vector2 dir = (_road[i + 1] - _road[i - 1]).Normalized();
            Vector2 side = new Vector2(-dir.Y, dir.X) * (74.0f + i * 37 % 30) * (i / 9 % 2 == 0 ? 1.0f : -1.0f);
            Vector2 at = _road[i] + side;
            if (NearButton(at, 96.0f) || at.Y > _card.Position.Y - 30.0f) continue;
            if (i / 9 % 3 == 0) House(at, 0.9f + i % 5 * 0.06f, roofs[i / 9 % 3]);
            else Tree(at, 0.9f + i % 4 * 0.1f);
        }

        // 스테이지 단추
        for (int i = 0; i < _points.Length; i++)
        {
            Vector2 p = _points[i];
            int st = State(i);
            bool playing = i == _current;
            float r = _radius * (playing ? 1.16f + 0.04f * Mathf.Sin(time * 5.0f) : 1.0f);
            Color face = st == 0 ? Locked : (st == 2 ? UiKit.Mint : UiKit.Coral);
            if (playing && st != 2) face = UiKit.Coral;
            RoundButton(p, r, face);
            if (st == 0) Lock(p, r * 0.5f);
            else if (font != null) Text(font, (i + 1).ToString(), p + new Vector2(0, r * 0.36f), (int)(r * 1.05f), Colors.White, face.Darkened(0.35f), 10);
            if (st == 2) Star(p + new Vector2(0, -r - 16.0f), 20.0f);
            // 이름표
            if (font != null)
            {
                string name = _stages[i].AsGodotDictionary()["name"].AsString();
                const int ts = 30;
                string id = StageId(i);
                int best = _best.ContainsKey(id) ? _best[id].AsInt32() : 0;
                float tw = font.GetStringSize(name, HorizontalAlignment.Left, -1, ts).X;
                if (best > 0) tw = Math.Max(tw, font.GetStringSize("BEST " + UiKit.Number(best), HorizontalAlignment.Left, -1, 20).X);
                // 이름표는 단추의 바깥쪽에 둔다. 길과 다른 단추를 가리지 않는다.
                bool onRight = p.X >= w * 0.5f;
                var tag = new Rect2(p.X + (onRight ? r + 22.0f : -r - 22.0f - tw - 36.0f), p.Y - 28.0f, tw + 36.0f, 56.0f);
                tag.Position = new Vector2(Math.Clamp(tag.Position.X, 12.0f, w - tag.Size.X - 12.0f), tag.Position.Y);
                if (best > 0)
                {
                    tag.Size = new Vector2(tag.Size.X, 84.0f);
                    tag.Position -= new Vector2(0, 14.0f);
                }
                if (_tags.Length != _points.Length) _tags = new Rect2[_points.Length];
                _tags[i] = tag;
                DrawStyleBox(UiKit.Box(new Color(1, 1, 1, st != 0 ? 0.94f : 0.6f), 22), tag);
                DrawString(font, tag.Position + new Vector2(18, 38), name, HorizontalAlignment.Left, -1, ts, st != 0 ? UiKit.Ink : Locked.Darkened(0.2f));
                if (best > 0) DrawString(font, tag.Position + new Vector2(18, 70), "BEST " + UiKit.Number(best), HorizontalAlignment.Left, -1, 20, UiKit.Gold.Darkened(0.1f));
            }
            if (playing) Pin(p + new Vector2(0, -r - 34.0f - Math.Abs(Mathf.Sin(time * 3.2f)) * 18.0f));
        }

        // 머리말: 도시 이름과 진행 막대
        var banner = new Rect2(34.0f, 52.0f, w - 68.0f, 150.0f);
        StyleBoxFlat bsb = UiKit.Box(new Color(1, 1, 1, 0.95f), 40);
        bsb.ShadowColor = new Color(0.08f, 0.13f, 0.24f, 0.16f);
        bsb.ShadowSize = 16;
        bsb.ShadowOffset = new Vector2(0, 8);
        DrawStyleBox(bsb, banner);
        int done = 0;
        for (int i = 0; i < _stages.Count; i++)
            if (_cleared.Contains(StageId(i))) done++;
        if (font != null)
        {
            DrawString(font, banner.Position + new Vector2(34, 74), _city, HorizontalAlignment.Left, -1, 62, UiKit.Ink);
            string count = $"{done} / {_stages.Count}";
            float cw = font.GetStringSize(count, HorizontalAlignment.Left, -1, 40).X;
            DrawString(font, banner.Position + new Vector2(banner.Size.X - cw - 34.0f, 68), count, HorizontalAlignment.Left, -1, 40, UiKit.Coral);
            DrawString(font, banner.Position + new Vector2(banner.Size.X - cw - 34.0f - 96.0f, 64), "STAGE", HorizontalAlignment.Left, -1, 24, UiKit.Grey);
        }
        float segW = (banner.Size.X - 68.0f - 8.0f * (_stages.Count - 1)) / _stages.Count;
        for (int i = 0; i < _stages.Count; i++)
        {
            var seg = new Rect2(banner.Position.X + 34.0f + i * (segW + 8.0f), banner.Position.Y + 102.0f, segW, 20.0f);
            DrawStyleBox(UiKit.Box(State(i) == 2 ? UiKit.Mint : (i == _current ? UiKit.Coral : new Color("E3E8EF")), 10), seg);
        }

        // 시작 단추
        float press = 4.0f + 3.0f * Mathf.Sin(time * 4.0f);
        DrawStyleBox(UiKit.Box(UiKit.Coral.Darkened(0.28f), 52), new Rect2(_playRect.Position + new Vector2(0, 12), _playRect.Size));
        var topRect = new Rect2(_playRect.Position + new Vector2(0, press - 4.0f), _playRect.Size);
        DrawStyleBox(UiKit.Box(UiKit.Coral, 52), topRect);
        DrawStyleBox(UiKit.Box(new Color(1, 1, 1, 0.16f), 40), new Rect2(topRect.Position + new Vector2(14, 8), new Vector2(topRect.Size.X - 28.0f, topRect.Size.Y * 0.42f)));
        if (font != null) Text(font, "PLAY", topRect.GetCenter() + new Vector2(0, 22), 64, Colors.White, UiKit.Coral.Darkened(0.35f), 12);
    }

    /// 0은 아직 못 가는 곳, 1은 이제 할 수 있는 곳(아직 못 깬 첫 스테이지), 2는 클리어한 곳.
    /// 깬 스테이지를 다시 하러 와 있어도, 아직 못 깬 첫 스테이지는 잠기지 않고 열려 있다.
    public int State(int i)
    {
        if (_cleared.Contains(StageId(i))) return 2;
        for (int k = 0; k < i; k++)
            if (!_cleared.Contains(StageId(k))) return 0;
        return 1;
    }

    private bool NearButton(Vector2 at, float within)
    {
        foreach (Vector2 p in _points)
            if (p.DistanceTo(at) < within) return true;
        return false;
    }

    /// 도톰한 둥근 단추. 아래로 그림자와 두께가 있고 위쪽에 밝은 빛이 돈다.
    private void RoundButton(Vector2 at, float r, Color color)
    {
        DrawSetTransform(at + new Vector2(0, r * 0.62f), 0.0f, new Vector2(1.0f, 0.42f));
        DrawCircle(Vector2.Zero, r * 1.12f, new Color(0.1f, 0.2f, 0.1f, 0.2f));
        DrawSetTransform(Vector2.Zero);
        DrawCircle(at + new Vector2(0, r * 0.2f), r + 7.0f, Colors.White);
        DrawCircle(at + new Vector2(0, r * 0.2f), r, color.Darkened(0.3f));
        DrawCircle(at, r + 7.0f, Colors.White);
        DrawCircle(at, r, color);
        DrawCircle(at + new Vector2(-r * 0.28f, -r * 0.34f), r * 0.42f, new Color(1, 1, 1, 0.22f));
    }

    private void Star(Vector2 at, float r)
    {
        var outer = new Vector2[10];
        var inner = new Vector2[10];
        for (int k = 0; k < 10; k++)
        {
            float a = -Mathf.Pi / 2.0f + k * Mathf.Pi / 5.0f;
            float rr = k % 2 == 0 ? 1.0f : 0.46f;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            outer[k] = at + dir * (r + 5.0f) * rr;
            inner[k] = at + dir * r * rr;
        }
        DrawColoredPolygon(outer, Colors.White);
        DrawColoredPolygon(inner, new Color("FFC93C"));
    }

    private void Lock(Vector2 at, float s)
    {
        DrawArc(at + new Vector2(0, -s * 0.35f), s * 0.5f, Mathf.Pi, Mathf.Tau, 16, Colors.White, s * 0.24f, true);
        DrawStyleBox(UiKit.Box(Colors.White, (int)(s * 0.25f)), new Rect2(at + new Vector2(-s * 0.72f, -s * 0.3f), new Vector2(s * 1.44f, s * 1.1f)));
        DrawCircle(at + new Vector2(0, s * 0.2f), s * 0.16f, Locked.Darkened(0.15f));
    }

    /// 이번에 할 스테이지를 가리키는 표지. 공 모양 머리에 뾰족한 꼬리.
    private void Pin(Vector2 at)
    {
        DrawColoredPolygon(new[] { at + new Vector2(-20, -6), at + new Vector2(20, -6), at + new Vector2(0, 30) }, UiKit.Ink);
        DrawCircle(at + new Vector2(0, -22), 30.0f, UiKit.Ink);
        DrawCircle(at + new Vector2(0, -22), 20.0f, Colors.White);
    }

    private void Tree(Vector2 at, float s)
    {
        DrawSetTransform(at + new Vector2(0, 8), 0.0f, new Vector2(1.0f, 0.4f));
        DrawCircle(Vector2.Zero, 22.0f * s, new Color(0.1f, 0.25f, 0.1f, 0.16f));
        DrawSetTransform(Vector2.Zero);
        DrawRect(new Rect2(at + new Vector2(-4, -12) * s, new Vector2(8, 20) * s), new Color("9A6B4A"));
        DrawCircle(at + new Vector2(0, -30) * s, 24.0f * s, new Color("5DB57E"));
        DrawCircle(at + new Vector2(-8, -38) * s, 12.0f * s, new Color("8FD489"));
    }

    private void House(Vector2 at, float s, Color roof)
    {
        DrawSetTransform(at + new Vector2(0, 10), 0.0f, new Vector2(1.0f, 0.4f));
        DrawCircle(Vector2.Zero, 30.0f * s, new Color(0.1f, 0.25f, 0.1f, 0.16f));
        DrawSetTransform(Vector2.Zero);
        DrawRect(new Rect2(at + new Vector2(-22, -26) * s, new Vector2(44, 34) * s), new Color("FFF4E3"));
        DrawColoredPolygon(new[] { at + new Vector2(-30, -24) * s, at + new Vector2(0, -54) * s, at + new Vector2(30, -24) * s }, roof);
        DrawRect(new Rect2(at + new Vector2(-6, -8) * s, new Vector2(12, 16) * s), new Color("8CCBF2"));
    }

    /// 가운데를 맞춘 글자. 테두리가 있다.
    private void Text(Font font, string text, Vector2 baselineCenter, int textSize, Color color, Color outline, int outlineSize)
    {
        float tw = font.GetStringSize(text, HorizontalAlignment.Left, -1, textSize).X;
        Vector2 at = baselineCenter + new Vector2(-tw / 2.0f, 0);
        DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, textSize, outlineSize, outline);
        DrawString(font, at, text, HorizontalAlignment.Left, -1, textSize, color);
    }

    public override void _GuiInput(InputEvent e)
    {
        bool pressed = (e is InputEventScreenTouch touch && touch.Pressed) || (e is InputEventMouseButton mouse && mouse.Pressed);
        if (!pressed || !_readyToStart) return;
        AcceptEvent();
        Vector2 at = e is InputEventScreenTouch t ? t.Position : ((InputEventMouseButton)e).Position;
        int hit = HitAt(at);
        if (hit == HitNothing) return;
        if (hit == HitPlay || hit == _current) EmitSignal(SignalName.Started);
        else EmitSignal(SignalName.Picked, hit);
    }

    public const int HitPlay = -1;
    public const int HitNothing = -2;

    /// 그 자리를 누르면 무엇을 고른 것인지. 스테이지 번호(0부터), PLAY 단추, 아무것도 아님 가운데 하나다.
    /// 스테이지는 단추와 이름표 어느 쪽을 눌러도 된다. 잠긴 스테이지와 빈 곳은 아무것도 아니다.
    /// 전에는 빈 곳을 눌러도 이번 스테이지가 시작되어, 지난 스테이지를 고르려다 빗나가면 다음 스테이지가 떴다.
    public int HitAt(Vector2 at)
    {
        for (int i = 0; i < _points.Length; i++)
        {
            bool onTag = i < _tags.Length && _tags[i].Grow(8.0f).HasPoint(at);
            if (_points[i].DistanceTo(at) >= _radius * 1.4f && !onTag) continue;
            return State(i) == 0 ? HitNothing : i;
        }
        return _playRect.Grow(16.0f).HasPoint(at) ? HitPlay : HitNothing;
    }

    /// 테스트용: 그리지 않고 이름표 자리를 정한다.
    internal void SetTag(int i, Rect2 tag)
    {
        if (_tags.Length != _points.Length) _tags = new Rect2[_points.Length];
        _tags[i] = tag;
    }

    internal Vector2 PointOf(int i) => _points[i];
    internal Rect2 PlayRect => _playRect;
}
