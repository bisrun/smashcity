# 구글 로그인 플러그인

구글 계정 로그인을 Godot에 잇는 안드로이드 플러그인이다. 구글의 Credential Manager만 쓰고 다른 사람이 만든 플러그인은 쓰지 않는다.

빌드한 결과(`addons/google_signin/bin/google-signin-release.aar`)를 저장소에 넣어 두었으므로, 코틀린 코드를 고칠 때만 다시 빌드한다.

```
cd tools/android_plugin/google_signin
../../../android/build/gradlew -p . assembleRelease
cp build/outputs/aar/google-signin-release.aar ../../../addons/google_signin/bin/
```

`android/build/`(Godot의 안드로이드 빌드 템플릿)가 있어야 한다. 거기의 Gradle과 Godot 라이브러리를 빌려 쓴다.

라이브러리 버전을 바꾸면 `build.gradle`과 `addons/google_signin/GoogleSignInExport.cs`의 목록을 함께 고친다.
