package com.whaleinzoo.smashcity.signin

import android.content.pm.PackageManager
import android.os.CancellationSignal
import android.util.Base64
import androidx.credentials.ClearCredentialStateRequest
import androidx.credentials.CredentialManager
import androidx.credentials.CredentialManagerCallback
import androidx.credentials.CustomCredential
import androidx.credentials.GetCredentialRequest
import androidx.credentials.GetCredentialResponse
import androidx.credentials.exceptions.ClearCredentialException
import androidx.credentials.exceptions.GetCredentialCancellationException
import androidx.credentials.exceptions.GetCredentialException
import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential
import org.godotengine.godot.Godot
import org.godotengine.godot.plugin.GodotPlugin
import org.godotengine.godot.plugin.SignalInfo
import org.godotengine.godot.plugin.UsedByGodot
import org.json.JSONObject
import java.util.concurrent.Executors

/**
 * 구글 계정 로그인. 게임에서는 Engine.GetSingleton("GoogleSignIn") 으로 부른다.
 *
 * 게임에 넘기는 것은 계정의 고유 번호(ID 토큰의 sub)와 구글에 적힌 이름뿐이다. 이메일은 넘기지 않는다(docs/17_account_save.md).
 * 웹 클라이언트 ID 는 매니페스트의 meta-data 에서 읽는다. 내보낼 때 google-services.json 에서 꺼내 넣는다.
 */
class GoogleSignIn(godot: Godot) : GodotPlugin(godot) {
    private val executor = Executors.newSingleThreadExecutor()

    override fun getPluginName() = "GoogleSignIn"

    override fun getPluginSignals() = setOf(
        SignalInfo("signed_in", String::class.java, String::class.java),
        SignalInfo("failed", String::class.java),
    )

    private fun webClientId(): String {
        val act = activity ?: return ""
        val info = act.packageManager.getApplicationInfo(act.packageName, PackageManager.GET_META_DATA)
        return info.metaData?.getString(META) ?: ""
    }

    /** 로그인에 필요한 설정이 들어 있는지 */
    @UsedByGodot
    fun isConfigured(): Boolean = webClientId().isNotEmpty()

    /** 구글 계정을 고르는 창을 띄운다. 끝나면 signed_in(id, name) 이나 failed(reason) 이 난다. */
    @UsedByGodot
    fun signIn() {
        val act = activity
        val clientId = webClientId()
        if (act == null || clientId.isEmpty()) {
            emitSignal("failed", "not_configured")
            return
        }
        val request = GetCredentialRequest.Builder()
            .addCredentialOption(GetSignInWithGoogleOption.Builder(clientId).build())
            .build()
        act.runOnUiThread {
            CredentialManager.create(act).getCredentialAsync(act, request, CancellationSignal(), executor,
                object : CredentialManagerCallback<GetCredentialResponse, GetCredentialException> {
                    override fun onResult(result: GetCredentialResponse) {
                        val c = result.credential
                        if (c !is CustomCredential || c.type != GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL) {
                            emitSignal("failed", "unexpected_credential")
                            return
                        }
                        try {
                            val google = GoogleIdTokenCredential.createFrom(c.data)
                            val id = subjectOf(google.idToken)
                            if (id.isEmpty()) emitSignal("failed", "no_subject")
                            else emitSignal("signed_in", id, google.displayName ?: "")
                        } catch (e: Exception) {
                            emitSignal("failed", "bad_token")
                        }
                    }

                    override fun onError(e: GetCredentialException) {
                        emitSignal("failed", if (e is GetCredentialCancellationException) "cancelled" else (e.type + ": " + (e.message ?: "")))
                    }
                })
        }
    }

    /** 로그아웃. 다음에 로그인할 때 계정을 다시 고르게 한다. */
    @UsedByGodot
    fun signOut() {
        val act = activity ?: return
        CredentialManager.create(act).clearCredentialStateAsync(ClearCredentialStateRequest(), CancellationSignal(), executor,
            object : CredentialManagerCallback<Void?, ClearCredentialException> {
                override fun onResult(result: Void?) {}
                override fun onError(e: ClearCredentialException) {}
            })
    }

    /** ID 토큰(JWT)의 가운데 토막에서 계정의 고유 번호를 꺼낸다. */
    private fun subjectOf(idToken: String): String {
        val parts = idToken.split(".")
        if (parts.size < 2) return ""
        val payload = String(Base64.decode(parts[1], Base64.URL_SAFE or Base64.NO_PADDING or Base64.NO_WRAP))
        return JSONObject(payload).optString("sub", "")
    }

    companion object {
        const val META = "com.whaleinzoo.smashcity.google_web_client_id"
    }
}
