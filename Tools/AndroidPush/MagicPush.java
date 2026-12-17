package com.starloft.magic;

import android.app.*;
import android.content.*;
import android.os.Bundle;
import androidx.annotation.Keep;
import com.google.firebase.messaging.FirebaseMessaging;
import com.google.firebase.messaging.FirebaseMessagingService;
import com.google.firebase.messaging.RemoteMessage;
import java.util.Map;
import java.util.UUID;

@Keep
public final class MagicPush extends FirebaseMessagingService {
    private static final String CHANNEL = "magic_mail";
    private static volatile String token = "";
    private static SharedPreferences prefs(Context ctx) {
        return ctx.getSharedPreferences("magic_push", Context.MODE_PRIVATE);
    }
    private static String binding(Context ctx) { return prefs(ctx).getString("binding", ""); }
    public static String project(Context ctx) {
        return com.google.firebase.FirebaseApp.getInstance().getOptions().getProjectId();
    }
    public static String installation(Context ctx) {
        SharedPreferences p = prefs(ctx);
        if (!p.contains("install")) p.edit().putString("install", UUID.randomUUID().toString()).apply();
        return p.getString("install", "");
    }
    public static boolean permitted(Context ctx) {
        NotificationManager manager = ctx.getSystemService(NotificationManager.class);
        NotificationChannel channel = manager.getNotificationChannel(CHANNEL);
        return manager.areNotificationsEnabled() && (channel == null || channel.getImportance() != NotificationManager.IMPORTANCE_NONE);
    }
    public static synchronized void enable(Context ctx, String key) {
        if (!permitted(ctx)) return;
        if (!key.equals(binding(ctx))) {
            disable(ctx);
            prefs(ctx).edit().putString("binding",key).apply();
        }
        ctx.getSystemService(NotificationManager.class).createNotificationChannel(
            new NotificationChannel(CHANNEL, "우편함과 문의 답변", NotificationManager.IMPORTANCE_DEFAULT));
        FirebaseMessaging.getInstance().setAutoInitEnabled(true);
        FirebaseMessaging.getInstance().getToken().addOnCompleteListener(task -> {
            synchronized(MagicPush.class) {
                if (task.isSuccessful() && key.equals(binding(ctx))) token = task.getResult();
            }
        });
    }
    public static synchronized void disable(Context ctx) {
        token = "";
        if (binding(ctx).isEmpty()) return;
        prefs(ctx).edit().remove("binding").remove("pending").remove("seen").commit();
        ctx.getSystemService(NotificationManager.class).cancel(CHANNEL,1);
        FirebaseMessaging.getInstance().setAutoInitEnabled(false);
    }
    public static String currentToken() { return token; }
    @Override public void onNewToken(String value) {
        synchronized(MagicPush.class) { if (!binding(this).isEmpty()) token=value; }
    }
    public static synchronized String consume(Context ctx, String key) {
        if (key.isEmpty() || !key.equals(binding(ctx))) return "";
        String pending = prefs(ctx).getString("pending","");
        if (!pending.isEmpty()) prefs(ctx).edit().remove("pending").apply();
        return pending;
    }
    @Override public void onMessageReceived(RemoteMessage message) {
        synchronized(MagicPush.class) {
            Map<String,String> data = message.getData();
            String key = binding(this), id = data.get("message"), delivery = data.get("delivery");
            if (key.isEmpty() || !key.equals(data.get("binding")) || !permitted(this)
                || id == null || !id.matches("[0-9]{1,19}") || delivery == null || !delivery.matches("[0-9]{1,19}")) return;
            String seen = prefs(this).getString("seen",",");
            if (seen.contains(","+delivery+",")) return;
            Intent open = new Intent(this, Open.class).putExtra("key",key).putExtra("id",id);
            PendingIntent tap = PendingIntent.getActivity(this,0,open,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
            Notification n = new Notification.Builder(this,CHANNEL)
                .setSmallIcon(android.R.drawable.ic_dialog_email)
                .setContentTitle("매직쿠션").setContentText("새 알림이 도착했습니다. 앱에서 확인해 주세요.")
                .setVisibility(Notification.VISIBILITY_PRIVATE).setAutoCancel(true)
                .setContentIntent(tap).build();
            getSystemService(NotificationManager.class).notify(CHANNEL,1,n);
            seen = ","+delivery+seen;
            prefs(this).edit().putString("seen",seen.length()>2048?seen.substring(0,seen.lastIndexOf(',',2048)+1):seen).apply();
        }
    }

    // Non-exported entry point for our immutable PendingIntent, including a cold launch.
    @Keep
    public static final class Open extends Activity {
        @Override protected void onCreate(Bundle state) {
            super.onCreate(state);
            synchronized(MagicPush.class) {
                String key = binding(this);
                if (!key.isEmpty() && key.equals(getIntent().getStringExtra("key")))
                    prefs(this).edit().putString("pending",getIntent().getStringExtra("id")).commit();
            }
            Intent launch = getPackageManager().getLaunchIntentForPackage(getPackageName());
            if (launch != null) startActivity(launch.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK|Intent.FLAG_ACTIVITY_CLEAR_TOP|Intent.FLAG_ACTIVITY_SINGLE_TOP));
            finish();
        }
    }
}
