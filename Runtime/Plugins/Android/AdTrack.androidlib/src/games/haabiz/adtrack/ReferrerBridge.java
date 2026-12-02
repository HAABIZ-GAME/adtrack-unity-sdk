package games.haabiz.adtrack;

import android.content.Context;

import com.android.installreferrer.api.InstallReferrerClient;
import com.android.installreferrer.api.InstallReferrerStateListener;
import com.android.installreferrer.api.ReferrerDetails;

public final class ReferrerBridge {
    private static volatile boolean started;
    private static volatile boolean finished;
    private static volatile String referrer = "";
    private static volatile String failure = "";

    private ReferrerBridge() {
    }

    public static void start(Context context) {
        if (started || context == null) {
            return;
        }
        started = true;
        final InstallReferrerClient client = InstallReferrerClient.newBuilder(context.getApplicationContext()).build();
        client.startConnection(new InstallReferrerStateListener() {
            @Override
            public void onInstallReferrerSetupFinished(int code) {
                try {
                    if (code == InstallReferrerClient.InstallReferrerResponse.OK) {
                        ReferrerDetails details = client.getInstallReferrer();
                        String value = details.getInstallReferrer();
                        referrer = value == null ? "" : value;
                    } else {
                        failure = "referrer response " + code;
                    }
                } catch (Exception ex) {
                    String message = ex.getMessage();
                    failure = message == null ? "referrer failed" : message;
                } finally {
                    finished = true;
                    try {
                        client.endConnection();
                    } catch (Exception ignored) {
                    }
                }
            }

            @Override
            public void onInstallReferrerServiceDisconnected() {
                if (!finished) {
                    failure = "referrer disconnected";
                    finished = true;
                }
            }
        });
    }

    public static boolean isFinished() {
        return finished;
    }

    public static String referrer() {
        return referrer == null ? "" : referrer;
    }

    public static String failure() {
        return failure == null ? "" : failure;
    }
}
