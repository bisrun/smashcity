using System;
using Godot;
using GArray = Godot.Collections.Array;

namespace SmashCity.Ui;

/// 플레이 중 화면 위쪽의 표시. 스테이지, 점수, 남은 공, 목표, 콤보, 켜져 있는 아이템을 보여 준다.
///
/// 판정에는 관여하지 않는다. 장면이 매 프레임 ShowState()로 값을 넘겨 준다.
public partial class Hud : Control
{
    private Label _score;
    private Label _stage;
    private HBoxContainer _lives;
    private ProgressBar _goal;
    private Label _goalText;
    private PanelContainer _combo;
    private HBoxContainer _chips;
    private Label _toast;
    private double _toastLeft;
    private double _shownScore;
    private int _targetScore;
    private int _lastLives = -1;
    private Label _fps;
    private ColorRect _flash;
    private ColorRect _dim;
    private Label _cheer;
    private Label _cheerSub;
    private CpuParticles2D _confetti;
    private Label _dragHint;
    private Panel _rail;
    private Panel _fill;
    private StyleBoxFlat _fillBox;
    private Label _railText;
    private double _gauge = -1.0;
    private static readonly Color GaugeCold = new("FFD75E");
    private static readonly Color GaugeHot = new("FF7A3C");
    private static readonly Color GaugeFlash = new("FFF2A8");

    public override void _Ready()
    {
        Theme = UiKit.Theme();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        // 화면 전체를 덮는 어둠과 번쩍임. 평소에는 보이지 않는다.
        _dim = Cover(new Color(0.05f, 0.07f, 0.16f, 0.0f));
        _flash = Cover(new Color(1, 1, 1, 0.0f));

        PanelContainer bar = UiKit.Panel(UiKit.Paper, 34, 18);
        bar.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
        bar.OffsetLeft = 14;
        bar.OffsetRight = -14;
        bar.OffsetTop = 44;
        bar.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(bar);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 8);
        bar.AddChild(rows);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 12);
        rows.AddChild(top);
        PanelContainer stageChip = UiKit.Chip("", UiKit.Ink, Colors.White, 24);
        _stage = stageChip.GetNode<Label>("Text");
        top.AddChild(stageChip);
        _score = UiKit.Label("0", 58);
        _score.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _score.HorizontalAlignment = HorizontalAlignment.Center;
        top.AddChild(_score);
        _lives = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _lives.AddThemeConstantOverride("separation", 6);
        top.AddChild(_lives);

        var mid = new HBoxContainer();
        mid.AddThemeConstantOverride("separation", 12);
        rows.AddChild(mid);
        _goalText = UiKit.Label("", 22);
        mid.AddChild(_goalText);
        _goal = new ProgressBar
        {
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 18),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        _goal.AddThemeStyleboxOverride("background", UiKit.Box(new Color("E3E8EF"), 12));
        _goal.AddThemeStyleboxOverride("fill", UiKit.Box(UiKit.Gold, 12));
        mid.AddChild(_goal);
        _combo = UiKit.Chip("x1.0", UiKit.Grey, Colors.White, 24);
        mid.AddChild(_combo);

        _chips = new HBoxContainer();
        _chips.AddThemeConstantOverride("separation", 8);
        rows.AddChild(_chips);

        _toast = Banner(50, 0.3f, 1.3f, 16);
        // 조작 띠의 피버 게이지. 콤보가 쌓이면 왼쪽부터 차오르고, 다 차면 피버다.
        _rail = new Panel { MouseFilter = MouseFilterEnum.Ignore, Visible = false, ClipContents = true };
        _rail.AddThemeStyleboxOverride("panel", UiKit.Box(new Color(0.08f, 0.13f, 0.24f, 0.22f), 40, 0));
        AddChild(_rail);
        _fill = new Panel { MouseFilter = MouseFilterEnum.Ignore };
        _fillBox = UiKit.Box(GaugeCold, 40, 0);
        _fill.AddThemeStyleboxOverride("panel", _fillBox);
        _rail.AddChild(_fill);
        _railText = UiKit.Label("FEVER", 24, new Color(1, 1, 1, 0.9f));
        _railText.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _railText.HorizontalAlignment = HorizontalAlignment.Center;
        _railText.VerticalAlignment = VerticalAlignment.Center;
        _railText.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.13f, 0.24f, 0.45f));
        _railText.AddThemeConstantOverride("outline_size", 6);
        _railText.MouseFilter = MouseFilterEnum.Ignore;
        _rail.AddChild(_railText);
        // 조작 띠의 안내. 판이 시작될 때 잠깐 떴다 사라진다.
        _dragHint = UiKit.Label("◀   DRAG HERE   ▶", 34, new Color(1, 1, 1, 0.95f));
        _dragHint.HorizontalAlignment = HorizontalAlignment.Center;
        _dragHint.VerticalAlignment = VerticalAlignment.Center;
        _dragHint.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.13f, 0.24f, 0.6f));
        _dragHint.AddThemeConstantOverride("outline_size", 10);
        _dragHint.MouseFilter = MouseFilterEnum.Ignore;
        _dragHint.Visible = false;
        AddChild(_dragHint);

        // 축하: 색종이와 큰 글자
        _confetti = new CpuParticles2D
        {
            Emitting = false,
            Amount = 160,
            Lifetime = 3.2,
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(380, 10),
            Direction = new Vector2(0, 1),
            Spread = 35.0f,
            Gravity = new Vector2(0, 520),
            InitialVelocityMin = 120.0f,
            InitialVelocityMax = 420.0f,
            AngularVelocityMin = -360.0f,
            AngularVelocityMax = 360.0f,
            ScaleAmountMin = 10.0f,
            ScaleAmountMax = 22.0f,
            ColorInitialRamp = new Gradient
            {
                Offsets = new[] { 0.0f, 0.2f, 0.4f, 0.6f, 0.8f, 1.0f },
                Colors = new[] { UiKit.Coral, UiKit.Gold, UiKit.Mint, UiKit.Sky, new Color("B58CF0"), new Color("FF8FB8") },
            },
        };
        AddChild(_confetti);
        _cheer = Banner(150, -0.08f, 0.92f, 34);
        _cheerSub = Banner(54, 0.02f, 1.02f, 20);

        _fps = UiKit.Label("", 18, new Color(0.08f, 0.13f, 0.24f, 0.55f));
        _fps.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        _fps.OffsetLeft = -90;
        _fps.OffsetTop = -34;
        AddChild(_fps);
    }

    private ColorRect Cover(Color color)
    {
        var rect = new ColorRect { Color = color, MouseFilter = MouseFilterEnum.Ignore };
        rect.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(rect);
        return rect;
    }

    /// 화면 가운데에 뜨는 큰 글자. 흰 테두리가 있고 처음에는 보이지 않는다.
    private Label Banner(int size, float anchorTop, float anchorBottom, int outline)
    {
        Label l = UiKit.Label("", size);
        l.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        l.AnchorTop = anchorTop;
        l.AnchorBottom = anchorBottom;
        l.HorizontalAlignment = HorizontalAlignment.Center;
        l.VerticalAlignment = VerticalAlignment.Center;
        l.AddThemeColorOverride("font_outline_color", Colors.White);
        l.AddThemeConstantOverride("outline_size", outline);
        l.Visible = false;
        l.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(l);
        return l;
    }

    /// 어느 도시의 몇 번째 스테이지인지.
    public void SetStage(string city, int index, int total, string stageName) => _stage.Text = $"{city} {index}/{total} · {stageName}";

    public override void _Process(double delta)
    {
        // 점수는 한 번에 바뀌지 않고 빠르게 세어 올라간다
        if (Math.Abs(_shownScore - _targetScore) > 0.5)
        {
            _shownScore += (_targetScore - _shownScore) * Math.Min(1.0, delta * 12.0);
            if (Math.Abs(_shownScore - _targetScore) < 6.0) _shownScore = _targetScore;
            _score.Text = UiKit.Number((int)Math.Round(_shownScore, MidpointRounding.AwayFromZero));
        }
        _toastLeft -= delta;
        if (_toastLeft <= 0.0) _toast.Visible = false;
    }

    /// 판의 지금 상태를 보여 준다.
    /// goal 은 0~1 의 목표 진행도, effects 는 켜져 있는 것들의 [이름, 남은 초, 색] 목록이다.
    public void ShowState(int score, int lives, double combo, bool fever, string goalName, double goal, GArray effects)
    {
        if (score != _targetScore)
        {
            if (score > _targetScore) Pop(_score, 1.18f);
            _targetScore = score;
        }
        if (lives != _lastLives)
        {
            _lastLives = lives;
            foreach (Node c in _lives.GetChildren()) c.QueueFree();
            for (int i = 0; i < Math.Max(lives, 0); i++)
            {
                var dot = new Panel { CustomMinimumSize = new Vector2(26, 26) };
                StyleBoxFlat sb = UiKit.Box(Colors.White, 13);
                sb.SetBorderWidthAll(4);
                sb.BorderColor = UiKit.Ink;
                dot.AddThemeStyleboxOverride("panel", sb);
                _lives.AddChild(dot);
            }
        }
        _goalText.Text = goalName;
        _goal.Value = Math.Clamp(goal, 0.0, 1.0) * 100.0;
        _combo.GetNode<Label>("Text").Text = fever ? $"FEVER x{combo:0.0}" : $"x{combo:0.0}";
        ((StyleBoxFlat)_combo.GetThemeStylebox("panel")).BgColor = fever ? UiKit.Coral : (combo > 1.05 ? UiKit.Gold : UiKit.Grey);

        // 켜져 있는 아이템. 달라졌을 때만 다시 만든다.
        int want = effects.Count;
        while (_chips.GetChildCount() > want)
        {
            Node last = _chips.GetChild(_chips.GetChildCount() - 1);
            _chips.RemoveChild(last);
            last.QueueFree();
        }
        while (_chips.GetChildCount() < want) _chips.AddChild(UiKit.Chip("", UiKit.Sky, Colors.White, 22));
        for (int i = 0; i < want; i++)
        {
            GArray effect = effects[i].AsGodotArray();
            var chip = _chips.GetChild<PanelContainer>(i);
            double left = effect[1].AsDouble();
            chip.GetNode<Label>("Text").Text = left > 0.0 ? $"{effect[0].AsString()} {(int)Math.Ceiling(left)}" : effect[0].AsString();
            ((StyleBoxFlat)chip.GetThemeStylebox("panel")).BgColor = effect[2].AsColor();
        }
        _chips.Visible = want > 0;
    }

    public void SetFps(int fps) => _fps.Text = $"{fps}fps";

    /// 화면 전체가 한 번 번쩍인다.
    public void Flash(Color color, double seconds)
    {
        _flash.Color = new Color(color, 0.85f);
        _flash.CreateTween().TweenProperty(_flash, "color:a", 0.0, seconds).SetEase(Tween.EaseType.Out);
    }

    /// 화면을 어둡게 했다가 seconds 뒤에 되돌린다. 번개가 내리치는 동안 쓴다.
    public void Darken(double seconds)
    {
        Tween tween = _dim.CreateTween();
        tween.TweenProperty(_dim, "color:a", 0.42, 0.15);
        tween.TweenInterval(seconds);
        tween.TweenProperty(_dim, "color:a", 0.0, 0.5);
    }

    /// 판이 끝났음을 크게 알린다. 큰 글자가 튀어나오고, won 이면 색종이가 쏟아진다.
    public void Celebrate(string text, string sub, bool won)
    {
        _toast.Visible = false;
        _toastLeft = 0.0;
        _cheer.Text = text;
        // 긴 말("GAME OVER")은 화면 폭을 넘지 않게 줄인다
        _cheer.AddThemeFontSizeOverride("font_size", text.Length > 6 ? 104 : 150);
        _cheer.AddThemeColorOverride("font_color", won ? UiKit.Mint : UiKit.Coral);
        _cheer.Visible = true;
        _cheer.PivotOffset = _cheer.Size / 2.0f;
        _cheer.Scale = Vector2.One * 0.2f;
        Tween tween = _cheer.CreateTween();
        tween.TweenProperty(_cheer, "scale", Vector2.One * 1.18f, 0.22).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(_cheer, "scale", Vector2.One, 0.14);
        tween.TweenProperty(_cheer, "scale", Vector2.One * 1.05f, 0.5).SetTrans(Tween.TransitionType.Sine);
        tween.TweenProperty(_cheer, "scale", Vector2.One, 0.5).SetTrans(Tween.TransitionType.Sine);
        _cheerSub.Text = sub;
        _cheerSub.Visible = true;
        _cheerSub.Modulate = new Color(1, 1, 1, 0.0f);
        Tween subTween = _cheerSub.CreateTween();
        subTween.TweenInterval(0.4);
        subTween.TweenProperty(_cheerSub, "modulate:a", 1.0, 0.3);
        if (won)
        {
            _confetti.Position = new Vector2(Size.X / 2.0f, -20.0f);
            _confetti.EmissionRectExtents = new Vector2(Size.X / 2.0f, 10.0f);
            _confetti.Emitting = true;
            Flash(Colors.White, 0.5);
        }
        else
        {
            _dim.CreateTween().TweenProperty(_dim, "color:a", 0.35, 0.6);
        }
    }

    /// 조작 띠의 맨 아래에 피버 게이지를 놓는다. share 는 조작 띠가 화면 높이에서 차지하는 몫이다. 띠가 없으면 감춘다.
    /// 게이지 위쪽은 선착장 풍경이 보이게 비워 둔다.
    public void SetThumbZone(float share)
    {
        _rail.Visible = share > 0.01f;
        if (!_rail.Visible) return;
        float h = Size.Y * share;
        float thick = Math.Clamp(h * 0.24f, 30.0f, 56.0f);
        _rail.Position = new Vector2(28.0f, Size.Y - thick - Math.Max(14.0f, h * 0.08f));
        _rail.Size = new Vector2(Size.X - 56.0f, thick);
        _fill.Size = new Vector2(0.0f, thick);
        _gauge = -1.0;
    }

    /// 피버 게이지를 채운다. ratio 는 0~1, fever 면 다 찬 채로 빛난다.
    public void ShowFever(double ratio, bool fever)
    {
        if (!_rail.Visible) return;
        if (fever) ratio = 1.0;
        if (Math.Abs(ratio - _gauge) > 0.001)
        {
            _gauge = ratio;
            float width = (float)(_rail.Size.X * ratio);
            if (IsInsideTree()) _fill.CreateTween().TweenProperty(_fill, "size:x", width, 0.18).SetEase(Tween.EaseType.Out);
            else _fill.Size = new Vector2(width, _fill.Size.Y);
        }
        // 피버 중에는 색이 숨 쉬듯 바뀐다
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 110.0f);
        _fillBox.BgColor = fever ? GaugeHot.Lerp(GaugeFlash, pulse) : GaugeCold.Lerp(GaugeHot, (float)ratio);
        _railText.Text = fever ? "FEVER!" : "FEVER";
        _railText.Modulate = new Color(1, 1, 1, fever ? 1.0f : 0.55f);
    }

    /// 패들 아래의 조작 띠에 "여기를 끄세요"를 잠깐 띄운다. share 는 조작 띠가 화면 높이에서 차지하는 몫이다. 띠가 없으면 띄우지 않는다.
    public void ShowDragHint(float share)
    {
        if (share <= 0.01f) return;
        _dragHint.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _dragHint.AnchorTop = 1.0f - share - 0.02f;
        _dragHint.AnchorBottom = 1.0f - share * 0.35f;
        _dragHint.OffsetTop = 0;
        _dragHint.OffsetBottom = 0;
        _dragHint.Visible = true;
        _dragHint.Modulate = Colors.White;
        Tween tween = _dragHint.CreateTween();
        tween.TweenInterval(2.2);
        tween.TweenProperty(_dragHint, "modulate:a", 0.0, 0.8);
        tween.TweenCallback(Callable.From(() => _dragHint.Visible = false));
    }

    /// 화면 가운데에 잠깐 뜨는 한마디.
    public void Say(string text)
    {
        _toast.Text = text;
        _toast.Visible = true;
        _toastLeft = 1.5;
        Pop(_toast, 1.12f);
    }

    private static void Pop(Control node, float amount)
    {
        node.PivotOffset = node.Size / 2.0f;
        Tween tween = node.CreateTween();
        tween.TweenProperty(node, "scale", Vector2.One * amount, 0.06);
        tween.TweenProperty(node, "scale", Vector2.One, 0.16);
    }
}
