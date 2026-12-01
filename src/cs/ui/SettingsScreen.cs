using System;
using Godot;

namespace SmashCity.Ui;

/// OPTIONS. 게임의 기본 설정이다.
///
/// 위쪽 띠에는 단추를 두지 않는다. 그 자리를 왼쪽에서 오른쪽으로 끌고 오른쪽 위를 빠르게 열 번 두드리면
/// 개발자 창(DEV ROOM)이 열린다(SecretGesture).
public partial class SettingsScreen : BaseScreen
{
    /// 값이 바뀌었다. 받는 쪽이 소리 크기 같은 것을 바로 적용한다.
    [Signal]
    public delegate void ChangedEventHandler();

    private SettingsData _settings;
    private readonly SecretGesture _gesture = new();

    public void Setup(SettingsData settings, string account, string version)
    {
        _settings = settings;
        Fill(new Color(0.96f, 0.97f, 0.99f, 0.98f));
        VBoxContainer v = Column(50, 110, 60, 20);
        v.AddChild(Centered("OPTIONS", 72, UiKit.Ink));
        v.AddChild(new Control { CustomMinimumSize = new Vector2(0, 110), MouseFilter = MouseFilterEnum.Ignore });

        Color dim = UiKit.Grey.Darkened(0.3f);
        v.AddChild(UiKit.Label("SOUND", 26, dim));
        v.AddChild(Slider("sound", 0.0, 1.0, 0.05));
        v.AddChild(Toggle("VIBRATION", "vibrate"));
        v.AddChild(Toggle("SCREEN SHAKE", "shake"));
        v.AddChild(UiKit.Label("DRAG SPEED", 26, dim));
        v.AddChild(Slider("drag_gain", SettingsData.DragGainMin, SettingsData.DragGainMax, 0.05));
        v.AddChild(ThumbZone());
        v.AddChild(UiKit.Label("패들 아래에 엄지를 올려 둘 자리를 비웁니다. 손이 패들을 가리지 않습니다.", 22, UiKit.Grey.Darkened(0.2f)));

        v.AddChild(UiKit.Label("ACCOUNT", 26, dim));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        Label who = UiKit.Label(account == "guest" ? "GUEST" : account.ToUpperInvariant(), 34);
        who.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(who);
        row.AddChild(Link(UiKit.Button("LOG OUT", UiKit.Grey.Darkened(0.25f), 26), "logout"));
        v.AddChild(row);
        v.AddChild(UiKit.Label(account == "google" ? "구글 계정으로 들어와 있어요" : "로그아웃하면 구글 계정으로 다시 들어올 수 있어요", 22, UiKit.Grey.Darkened(0.2f)));

        v.AddChild(Spacer());
        v.AddChild(Centered($"SmashCity {version}\n지도 데이터 © OpenStreetMap contributors", 22, dim));
        v.AddChild(Link(UiKit.Button("BACK", UiKit.Ink, 32), "menu"));
    }

    private HSlider Slider(string key, double low, double high, double step)
    {
        var s = new HSlider
        {
            MinValue = low,
            MaxValue = high,
            Step = step,
            Value = _settings.Values[key].AsDouble(),
            CustomMinimumSize = new Vector2(0, 64),
            FocusMode = FocusModeEnum.None,
        };
        StyleBoxFlat track = UiKit.Box(UiKit.Grey, 10);
        track.ContentMarginTop = 9;
        track.ContentMarginBottom = 9;
        s.AddThemeStyleboxOverride("slider", track);
        StyleBoxFlat filled = UiKit.Box(UiKit.Coral, 10);
        filled.ContentMarginTop = 9;
        filled.ContentMarginBottom = 9;
        s.AddThemeStyleboxOverride("grabber_area", filled);
        s.AddThemeStyleboxOverride("grabber_area_highlight", filled);
        s.ValueChanged += value =>
        {
            _settings.Put(key, value);
            EmitSignal(SignalName.Changed);
        };
        return s;
    }

    private Button Toggle(string text, string key)
    {
        Button b = UiKit.Button("", UiKit.Mint, 32);
        b.Alignment = HorizontalAlignment.Left;
        void Show()
        {
            bool on = _settings.Values[key].AsBool();
            b.Text = $"{text}      {(on ? "ON" : "OFF")}";
            b.Modulate = on ? Colors.White : new Color(0.72f, 0.74f, 0.78f);
        }
        b.Pressed += () =>
        {
            _settings.Put(key, !_settings.Values[key].AsBool());
            Show();
            EmitSignal(SignalName.Changed);
        };
        Show();
        return b;
    }

    /// 조작 띠의 높이를 고르는 단추. 누를 때마다 OFF, LOW, MID, HIGH 로 돈다.
    private Button ThumbZone()
    {
        Button b = UiKit.Button("", UiKit.Sky, 32);
        b.Alignment = HorizontalAlignment.Left;
        int Step()
        {
            double now = _settings.Values["thumb_zone"].AsDouble();
            int best = 0;
            for (int i = 1; i < SettingsData.ThumbZoneSteps.Length; i++)
                if (Math.Abs(SettingsData.ThumbZoneSteps[i] - now) < Math.Abs(SettingsData.ThumbZoneSteps[best] - now)) best = i;
            return best;
        }
        void Show() => b.Text = $"THUMB ZONE      {SettingsData.ThumbZoneNames[Step()]}";
        b.Pressed += () =>
        {
            _settings.Put("thumb_zone", SettingsData.ThumbZoneSteps[(Step() + 1) % SettingsData.ThumbZoneSteps.Length]);
            Show();
            EmitSignal(SignalName.Changed);
        };
        Show();
        return b;
    }

    /// 숨긴 동작을 본다. 다른 부품보다 먼저 보고, 삼키지 않는다.
    public override void _Input(InputEvent e)
    {
        bool pressed;
        Vector2 at;
        if (e is InputEventScreenTouch touch)
        {
            pressed = touch.Pressed;
            at = touch.Position;
        }
        // 터치 화면에서는 터치가 마우스로도 한 번 더 들어온다. 두 번 세지 않게 터치만 본다.
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse && !DisplayServer.IsTouchscreenAvailable())
        {
            pressed = mouse.Pressed;
            at = mouse.Position;
        }
        else
        {
            return;
        }
        if (pressed) _gesture.Press(at);
        else if (_gesture.Release(at, Size, Time.GetTicksMsec() / 1000.0)) Emit("dev");
    }
}
