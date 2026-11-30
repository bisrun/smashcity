using Godot;

namespace SmashCity.Ui;

/// 로그인. 처음 켠 사람에게만 뜬다.
///
/// 지금은 시나리오용 화면이다. 어느 단추를 눌러도 게스트로 지나간다.
/// TODO: 구글 계정(Google Play 게임 서비스) 연결. docs/17_account_save.md
public partial class LoginScreen : BaseScreen
{
    public void Setup()
    {
        Fill(new Color(0.87f, 0.96f, 0.98f, 0.9f));
        VBoxContainer v = Column(70, 260, 150, 22);
        v.AddChild(Centered("SMASH", 150, UiKit.Coral));
        v.AddChild(Centered("CITY", 150, UiKit.Ink));
        v.AddChild(Centered("도시를 시원하게 부수는 벽돌깨기", 30, UiKit.Ink));
        v.AddChild(Spacer());
        v.AddChild(Link(UiKit.Button("SIGN IN WITH GOOGLE", UiKit.Sky, 34), "login_done", "guest"));
        v.AddChild(Centered("구글 계정 연결은 준비 중이에요. 지금은 게스트로 시작합니다.", 22, UiKit.Grey.Darkened(0.3f)));
        v.AddChild(Link(UiKit.Button("PLAY AS GUEST", UiKit.Coral, 40), "login_done", "guest"));
    }
}
