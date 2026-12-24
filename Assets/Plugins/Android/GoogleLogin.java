package com.runetrap.login;

import android.app.Activity;
import android.os.CancellationSignal;

import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;

import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

/** Asks Android for a Google ID token. The token goes to our server, which checks it with Google. */
public final class GoogleLogin {
    public interface Answer {
        void onToken(String token);

        void onError(String text);
    }

    private GoogleLogin() {}

    public static void ask(final Activity activity, final String webClientId, final Answer answer) {
        activity.runOnUiThread(() -> {
            GetSignInWithGoogleOption option = new GetSignInWithGoogleOption.Builder(webClientId).build();
            GetCredentialRequest request = new GetCredentialRequest.Builder().addCredentialOption(option).build();
            CredentialManager.create(activity).getCredentialAsync(activity, request, new CancellationSignal(), activity.getMainExecutor(),
                new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                    @Override
                    public void onResult(GetCredentialResponse response) {
                        Credential c = response.getCredential();
                        if (c instanceof CustomCredential && GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(c.getType())) {
                            answer.onToken(GoogleIdTokenCredential.createFrom(c.getData()).getIdToken());
                        } else {
                            answer.onError("Google sent an unknown answer.");
                        }
                    }

                    @Override
                    public void onError(GetCredentialException e) {
                        answer.onError(e instanceof GetCredentialCancellationException ? "Sign-in was cancelled." : "Google sign-in failed: " + e.getMessage());
                    }
                });
        });
    }
}
