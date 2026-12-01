using System;
using Godot;

namespace SmashCity;

/// 구글 계정 로그인. 안드로이드 플러그인(tools/android_plugin/google_signin)을 부른다.
///
/// 플러그인은 안드로이드 빌드에만 있다. PC 에서 돌릴 때와 웹 클라이언트 ID 가 들어 있지 않은 빌드에서는 Available 이 거짓이다.
/// 받는 것은 계정의 고유 번호와 구글에 적힌 이름뿐이다. 이메일은 받지 않는다(docs/17_account_save.md).
public partial class GoogleAuth : Node
{
    private const string Plugin = "GoogleSignIn";

    /// 로그인됐다. id: 계정의 고유 번호, name: 구글에 적힌 이름
    public event Action<string, string> SignedIn;
    /// 로그인하지 못했다. reason: cancelled, not_configured, unavailable, 그 밖에는 구글이 준 오류
    public event Action<string> Failed;

    private GodotObject _plugin;

    public override void _Ready()
    {
        if (!Engine.HasSingleton(Plugin)) return;
        _plugin = Engine.GetSingleton(Plugin);
        // 플러그인의 신호는 다른 스레드에서 올 수 있어서 다음 프레임에 받는다
        _plugin.Connect("signed_in", Callable.From<string, string>((id, name) => SignedIn?.Invoke(id, name)), (uint)ConnectFlags.Deferred);
        _plugin.Connect("failed", Callable.From<string>(reason => Failed?.Invoke(reason)), (uint)ConnectFlags.Deferred);
    }

    /// 이 빌드에서 구글 로그인을 쓸 수 있는지
    public bool Available => _plugin != null && _plugin.Call("isConfigured").AsBool();

    public void SignIn()
    {
        if (!Available)
        {
            Failed?.Invoke(_plugin == null ? "unavailable" : "not_configured");
            return;
        }
        _plugin.Call("signIn");
    }

    public void SignOut() => _plugin?.Call("signOut");

    /// 사람에게 보여 줄 말
    public static string Explain(string reason) => reason switch
    {
        "cancelled" => "로그인을 취소했어요.",
        "unavailable" => "이 기기에서는 구글 로그인을 쓸 수 없어요.",
        "not_configured" => "구글 로그인이 아직 준비되지 않았어요.",
        _ => "구글 로그인에 실패했어요. 잠시 뒤 다시 해 보세요.",
    };
}
