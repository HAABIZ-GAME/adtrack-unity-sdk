package games.haabiz.adtrack;

import android.content.Context;
import android.content.pm.ApplicationInfo;
import android.content.pm.PackageManager;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;

import java.util.ArrayList;
import java.util.List;

/**
 * Reads the Meta Install Referrer from the Facebook, Instagram, and Facebook Lite apps.
 * The values stay encrypted. The adtrack server decrypts them.
 * https://developers.facebook.com/docs/app-ads/meta-install-referrer
 */
public final class MetaReferrerBridge {
    private static final String[] SOURCES = {"facebook", "instagram", "facebook_lite"};
    private static final String[] AUTHORITIES = {
        "com.facebook.katana.provider.InstallReferrerProvider",
        "com.instagram.contentprovider.InstallReferrerProvider",
        "com.facebook.lite.provider.InstallReferrerProvider"
    };
    private static final String[] PROJECTION = {"install_referrer", "is_ct", "actual_timestamp"};

    private static final class Row {
        String source;
        String referrer;
        boolean clickThrough;
        long timestamp;
    }

    private static volatile boolean started;
    private static volatile boolean finished;
    private static volatile List<Row> rows = new ArrayList<Row>();

    private MetaReferrerBridge() {
    }

    /**
     * Query on a worker thread. appId is the Facebook app id. Empty reads
     * com.facebook.sdk.ApplicationId from the manifest.
     */
    public static void start(Context context, String appId) {
        if (started || context == null) {
            return;
        }
        started = true;
        final Context app = context.getApplicationContext();
        final String id = resolveAppId(app, appId);
        if (id.isEmpty()) {
            finished = true;
            return;
        }
        Thread thread = new Thread(new Runnable() {
            @Override
            public void run() {
                List<Row> found = new ArrayList<Row>();
                for (int i = 0; i < AUTHORITIES.length; i++) {
                    Row row = query(app, i, id);
                    if (row != null) {
                        found.add(row);
                    }
                }
                rows = found;
                finished = true;
            }
        }, "adtrack-meta-referrer");
        thread.setDaemon(true);
        thread.start();
    }

    private static Row query(Context context, int index, String appId) {
        Cursor c = null;
        try {
            if (context.getPackageManager().resolveContentProvider(AUTHORITIES[index], 0) == null) {
                return null;
            }
            Uri uri = Uri.parse("content://" + AUTHORITIES[index] + "/" + appId);
            c = context.getContentResolver().query(uri, PROJECTION, null, null, null);
            if (c == null || !c.moveToFirst()) {
                return null;
            }
            int referrerIndex = c.getColumnIndex("install_referrer");
            int ctIndex = c.getColumnIndex("is_ct");
            int tsIndex = c.getColumnIndex("actual_timestamp");
            if (referrerIndex < 0) {
                return null;
            }
            String referrer = c.getString(referrerIndex);
            if (referrer == null || referrer.isEmpty()) {
                return null;
            }
            Row row = new Row();
            row.source = SOURCES[index];
            row.referrer = referrer;
            row.clickThrough = ctIndex >= 0 && c.getInt(ctIndex) == 1;
            row.timestamp = tsIndex >= 0 ? c.getLong(tsIndex) : 0L;
            return row;
        } catch (Exception ignored) {
            return null;
        } finally {
            if (c != null) {
                c.close();
            }
        }
    }

    private static String resolveAppId(Context context, String appId) {
        String id = appId == null ? "" : appId.trim();
        if (id.isEmpty()) {
            try {
                ApplicationInfo info = context.getPackageManager()
                    .getApplicationInfo(context.getPackageName(), PackageManager.GET_META_DATA);
                Bundle meta = info.metaData;
                Object value = meta == null ? null : meta.get("com.facebook.sdk.ApplicationId");
                id = value == null ? "" : String.valueOf(value).trim();
            } catch (Exception ignored) {
                id = "";
            }
        }
        if (id.startsWith("fb")) {
            id = id.substring(2);
        }
        return id;
    }

    public static boolean isFinished() {
        return finished;
    }

    public static int count() {
        return rows.size();
    }

    public static String source(int i) {
        return rows.get(i).source;
    }

    public static String referrer(int i) {
        return rows.get(i).referrer;
    }

    public static boolean isClickThrough(int i) {
        return rows.get(i).clickThrough;
    }

    public static long timestamp(int i) {
        return rows.get(i).timestamp;
    }
}
