using Godot;

namespace SmashCity.Ui;

/// 로그인. 처음 켠 사람에게만 뜬다.
///
/// 구글 단추는 "google" 을, 게스트 단추는 "login_done" 을 알린다. 구글 로그인은 본체가 하고 결과를 Say 로 알려 준다.
public partial class LoginScreen : BaseScreen
{
    private Label _note;
    private Button _google;

    /// 구글 단추 아래에 한마디를 띄운다(실패한 까닭 등). 단추를 다시 누를 수 있게 한다.
    public void Say(string text)
    {
        _note.Text = text;
        _google.Disabled = false;
    }

    /// 로그인 창이 떠 있는 동안 단추를 잠근다.
    public void Wait()
    {
        _note.Text = "구글 계정을 확인하는 중이에요...";
        _google.Disabled = true;
    }

    public string Note => _note.Text;

    public void Setup()
    {
        Fill(new Color(0.87f, 0.96f, 0.98f, 0.9f));
        VBoxContainer v = Column(70, 260, 150, 22);
        v.AddChild(Centered("SMASH", 150, UiKit.Coral));
        v.AddChild(Centered("CITY", 150, UiKit.Ink));
        v.AddChild(Centered("도시를 시원하게 부수는 벽돌깨기", 30, UiKit.Ink));
        v.AddChild(Spacer());
        _google = UiKit.Button("SIGN IN WITH GOOGLE", UiKit.Sky, 34);
        v.AddChild(Link(_google, "google"));
        _note = Centered("구글 계정으로 들어오면 기록이 계정에 남아요.", 22, UiKit.Grey.Darkened(0.3f));
        v.AddChild(_note);
        v.AddChild(Link(UiKit.Button("PLAY AS GUEST", UiKit.Coral, 40), "login_done", "guest"));
    }
}
