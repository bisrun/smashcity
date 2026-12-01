#if TOOLS
using Godot;

namespace SmashCity.Addons;

/// 안드로이드로 내보낼 때 구글 로그인 플러그인(AAR)과 그것이 쓰는 라이브러리를 넣는다.
///
/// 웹 클라이언트 ID 는 저장소에 두지 않는다. 내보낼 때 android/build/google-services.json 에서 꺼내 매니페스트에 적는다.
/// 그 파일에 로그인 정보가 없으면 빈 값이 들어가고, 게임은 구글 로그인을 쓸 수 없다고 알린다.
[Tool]
public partial class GoogleSignInExport : EditorPlugin
{
    private Exporter _exporter;

    public override void _EnterTree()
    {
        _exporter = new Exporter();
        AddExportPlugin(_exporter);
    }

    public override void _ExitTree()
    {
        RemoveExportPlugin(_exporter);
        _exporter = null;
    }

    private partial class Exporter : EditorExportPlugin
    {
        private const string Services = "res://android/build/google-services.json";
        private const string Meta = "com.whaleinzoo.smashcity.google_web_client_id";

        public override string _GetName() => "GoogleSignIn";

        public override bool _SupportsPlatform(EditorExportPlatform platform) => platform is EditorExportPlatformAndroid;

        public override string[] _GetAndroidLibraries(EditorExportPlatform platform, bool debug) => new[] { "google_signin/bin/google-signin-release.aar" };

        // tools/android_plugin/google_signin/build.gradle 의 목록과 같아야 한다
        public override string[] _GetAndroidDependencies(EditorExportPlatform platform, bool debug) => new[]
        {
            "androidx.credentials:credentials:1.3.0",
            "androidx.credentials:credentials-play-services-auth:1.3.0",
            "com.google.android.libraries.identity.googleid:googleid:1.1.1",
        };

        public override string _GetAndroidManifestApplicationElementContents(EditorExportPlatform platform, bool debug)
        {
            string id = WebClientId();
            if (id == "") GD.Print("구글 로그인: google-services.json 에 웹 클라이언트 ID 가 없다. 로그인 단추는 쓸 수 없다고 알린다.");
            return $"<meta-data android:name=\"{Meta}\" android:value=\"{id.XMLEscape()}\" />\n";
        }

        /// google-services.json 에서 우리 앱의 웹 클라이언트(client_type 3) ID 를 찾는다. 없으면 "".
        private string WebClientId()
        {
            if (!FileAccess.FileExists(Services)) return "";
            Variant parsed = Json.ParseString(FileAccess.GetFileAsString(Services));
            if (parsed.VariantType != Variant.Type.Dictionary) return "";
            string package = GetOption("package/unique_name").AsString();
            foreach (Variant cv in parsed.AsGodotDictionary()["client"].AsGodotArray())
            {
                Godot.Collections.Dictionary c = cv.AsGodotDictionary();
                string name = c["client_info"].AsGodotDictionary()["android_client_info"].AsGodotDictionary()["package_name"].AsString();
                if (name != package || !c.ContainsKey("oauth_client")) continue;
                foreach (Variant ov in c["oauth_client"].AsGodotArray())
                {
                    Godot.Collections.Dictionary o = ov.AsGodotDictionary();
                    if (o["client_type"].AsInt32() == 3) return o["client_id"].AsString();
                }
            }
            return "";
        }
    }
}
#endif
