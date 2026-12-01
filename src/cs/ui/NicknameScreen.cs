using Godot;

namespace SmashCity.Ui;

/// 닉네임 정하기. 처음 로그인한 사람에게 한 번 뜬다.
///
/// 지어낸 이름이 미리 들어 있어서 START 만 누르면 바로 시작한다. 고쳐 써도 되고, 다른 이름을 다시 뽑아도 된다.
/// 나중에는 CREW 에서 바꾼다.
public partial class NicknameScreen : BaseScreen
{
    private readonly RandomNumberGenerator _rng = new();
    private LineEdit _edit;
    private string _suggested = "";

    /// seed 를 주면 그 씨앗으로 이름을 짓는다(테스트용). 0 이면 켤 때마다 다르다.
    public void Setup(ulong seed = 0)
    {
        if (seed != 0) _rng.Seed = seed;
        else _rng.Randomize();
        _suggested = Nickname.Make(_rng);
        Fill(new Color(0.87f, 0.96f, 0.98f, 0.94f));
        VBoxContainer v = Column(70, 300, 150, 22);
        v.AddChild(Centered("NICKNAME", 96, UiKit.Ink));
        v.AddChild(Centered("이 이름으로 시작해요. 바꾸고 싶으면 눌러서 고치세요.", 26, UiKit.Ink));
        _edit = new LineEdit
        {
            Text = _suggested,
            PlaceholderText = _suggested,
            MaxLength = SaveData.NameMax,
            Alignment = HorizontalAlignment.Center,
            CustomMinimumSize = new Vector2(0, 110),
        };
        _edit.AddThemeFontSizeOverride("font_size", 52);
        _edit.AddThemeColorOverride("font_color", UiKit.Ink);
        _edit.AddThemeColorOverride("font_placeholder_color", UiKit.Grey);
        _edit.AddThemeColorOverride("caret_color", UiKit.Ink);
        StyleBoxFlat field = UiKit.Box(Colors.White, 24, 14);
        field.BorderColor = UiKit.Grey;
        field.SetBorderWidthAll(3);
        _edit.AddThemeStyleboxOverride("normal", field);
        _edit.AddThemeStyleboxOverride("focus", field);
        _edit.TextSubmitted += _ => Done();
        v.AddChild(_edit);
        Button again = UiKit.Button("다른 이름", UiKit.Sky, 30);
        again.Pressed += Reroll;
        v.AddChild(again);
        v.AddChild(Centered($"{SaveData.NameMax}자까지. 나중에 CREW 에서 바꿀 수 있어요.", 22, UiKit.Grey.Darkened(0.3f)));
        v.AddChild(Spacer());
        Button start = UiKit.Button("START", UiKit.Coral, 48);
        start.Pressed += Done;
        v.AddChild(start);
    }

    /// 테스트용: 사람이 칸에 써 넣은 것처럼 이름을 바꾼다.
    internal void SetNameForTest(string text) => _edit.Text = text;

    /// 지금 칸에 든 이름
    public string Current => _edit.Text;

    private void Reroll()
    {
        string before = _suggested;
        for (int i = 0; i < 8 && _suggested == before; i++) _suggested = Nickname.Make(_rng);
        _edit.Text = _suggested;
        _edit.PlaceholderText = _suggested;
    }

    /// 칸을 비워 두었으면 지어낸 이름을 쓴다.
    private void Done() => Emit("nick_done", _edit.Text.Trim() != "" ? _edit.Text.Trim() : _suggested);
}
