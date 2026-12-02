package com.vicky.eyebreak;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.pm.ServiceInfo;
import android.graphics.Color;
import android.graphics.PixelFormat;
import android.graphics.Typeface;
import android.os.Build;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.PowerManager;
import android.os.SystemClock;
import android.provider.Settings;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.view.WindowManager;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.TextView;

/**
 * Foreground service that counts continuous screen-on time.
 * After the chosen interval it covers the screen for 30 seconds.
 * If the screen stays off for 3 minutes, the count goes back to zero.
 */
public class EyeService extends Service {
    static final String ACTION_PREVIEW = "com.vicky.eyebreak.PREVIEW";
    private static final String CHANNEL = "eyebreak";
    private static final int NOTIF_ID = 1;
    private static final long RESET_AFTER_OFF_MS = 3 * 60 * 1000L;
    private static final int REST_SECONDS = 30;

    /** Continuous screen-on time counted so far (read by the settings screen). */
    static volatile long usedMs = 0;
    static volatile boolean running = false;

    private final Handler handler = new Handler(Looper.getMainLooper());
    private boolean screenOn = true;
    private long lastTick;
    private long screenOffAt = -1;
    private View overlay;
    private int lastNotifKey = -1;

    private final BroadcastReceiver screenReceiver = new BroadcastReceiver() {
        @Override
        public void onReceive(Context c, Intent i) {
            String a = i.getAction();
            if (Intent.ACTION_SCREEN_OFF.equals(a)) {
                accumulate();
                screenOn = false;
                screenOffAt = SystemClock.elapsedRealtime();
            } else if (Intent.ACTION_SCREEN_ON.equals(a)) {
                if (screenOffAt > 0 && SystemClock.elapsedRealtime() - screenOffAt >= RESET_AFTER_OFF_MS) {
                    usedMs = 0;
                }
                screenOn = true;
                screenOffAt = -1;
                lastTick = SystemClock.elapsedRealtime();
            }
        }
    };

    private final Runnable tick = new Runnable() {
        @Override
        public void run() {
            onTick();
            handler.postDelayed(this, 1000);
        }
    };

    static void start(Context c) {
        if (!Prefs.enabled(c) || !Settings.canDrawOverlays(c)) return;
        try {
            c.startForegroundService(new Intent(c, EyeService.class));
        } catch (Exception ignored) {
            // Starting from the background can be refused on some devices; the app retries when opened.
        }
    }

    static void preview(Context c) {
        if (!Settings.canDrawOverlays(c)) return;
        Intent i = new Intent(c, EyeService.class);
        i.setAction(ACTION_PREVIEW);
        try {
            c.startForegroundService(i);
        } catch (Exception ignored) {
        }
    }

    @Override
    public void onCreate() {
        super.onCreate();
        NotificationChannel ch = new NotificationChannel(CHANNEL, "護眼提醒 Eye Break", NotificationManager.IMPORTANCE_LOW);
        ch.setShowBadge(false);
        getSystemService(NotificationManager.class).createNotificationChannel(ch);

        PowerManager pm = (PowerManager) getSystemService(POWER_SERVICE);
        screenOn = pm.isInteractive();

        IntentFilter f = new IntentFilter();
        f.addAction(Intent.ACTION_SCREEN_ON);
        f.addAction(Intent.ACTION_SCREEN_OFF);
        if (Build.VERSION.SDK_INT >= 33) {
            registerReceiver(screenReceiver, f, Context.RECEIVER_NOT_EXPORTED);
        } else {
            registerReceiver(screenReceiver, f);
        }
        lastTick = SystemClock.elapsedRealtime();
        running = true;
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        Notification n = buildNotification();
        if (Build.VERSION.SDK_INT >= 34) {
            startForeground(NOTIF_ID, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE);
        } else {
            startForeground(NOTIF_ID, n);
        }
        handler.removeCallbacks(tick);
        handler.post(tick);
        if (intent != null && ACTION_PREVIEW.equals(intent.getAction())) {
            showOverlay();
        }
        return START_STICKY;
    }

    private void accumulate() {
        long now = SystemClock.elapsedRealtime();
        if (screenOn && overlay == null && Prefs.enabled(this)) {
            usedMs += now - lastTick;
        }
        lastTick = now;
    }

    private void onTick() {
        accumulate();
        long limit = Prefs.interval(this) * 60_000L;
        if (overlay == null && screenOn && Prefs.enabled(this) && usedMs >= limit) {
            showOverlay();
        }
        updateNotification();
    }

    private int dp(float v) {
        return Math.round(v * getResources().getDisplayMetrics().density);
    }

    private void showOverlay() {
        if (overlay != null) return;
        if (!Settings.canDrawOverlays(this)) {
            usedMs = 0;
            return;
        }
        boolean en = Prefs.english(this);
        Typeface tf;
        if (en) {
            tf = Typeface.create("cursive", Typeface.BOLD);
        } else {
            tf = getResources().getFont(R.font.chenyu);
        }

        FrameLayout root = new FrameLayout(this);
        int alpha = Math.round(Prefs.opacity(this) * 2.55f);
        root.setBackgroundColor(Color.argb(alpha, 34, 20, 10));
        root.setClickable(true); // swallow touches while resting

        LinearLayout col = new LinearLayout(this);
        col.setOrientation(LinearLayout.VERTICAL);
        col.setGravity(Gravity.CENTER_HORIZONTAL);

        final RingView ring = new RingView(this, tf);
        col.addView(ring, new LinearLayout.LayoutParams(dp(180), dp(180)));

        TextView title = new TextView(this);
        title.setText(en ? "Rest your eyes" : "讓眼睛休息一下");
        title.setTextColor(Color.WHITE);
        title.setTypeface(tf);
        title.setTextSize(TypedValue.COMPLEX_UNIT_SP, en ? 44 : 40);
        title.setGravity(Gravity.CENTER);
        LinearLayout.LayoutParams tp = new LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT);
        tp.topMargin = dp(28);
        col.addView(title, tp);

        root.addView(col, new FrameLayout.LayoutParams(
                FrameLayout.LayoutParams.WRAP_CONTENT, FrameLayout.LayoutParams.WRAP_CONTENT, Gravity.CENTER));

        WindowManager.LayoutParams lp = new WindowManager.LayoutParams(
                WindowManager.LayoutParams.MATCH_PARENT,
                WindowManager.LayoutParams.MATCH_PARENT,
                WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
                WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN
                        | WindowManager.LayoutParams.FLAG_LAYOUT_NO_LIMITS
                        | WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE,
                PixelFormat.TRANSLUCENT);
        if (Build.VERSION.SDK_INT >= 28) {
            lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
        }

        WindowManager wm = (WindowManager) getSystemService(WINDOW_SERVICE);
        try {
            wm.addView(root, lp);
        } catch (Exception e) {
            usedMs = 0;
            return;
        }
        overlay = root;

        final long start = SystemClock.elapsedRealtime();
        handler.post(new Runnable() {
            @Override
            public void run() {
                if (overlay == null) return;
                float left = REST_SECONDS - (SystemClock.elapsedRealtime() - start) / 1000f;
                if (left <= 0) {
                    hideOverlay();
                    return;
                }
                ring.set(left / REST_SECONDS, (int) Math.ceil(left));
                handler.postDelayed(this, 50);
            }
        });
    }

    private void hideOverlay() {
        if (overlay != null) {
            try {
                ((WindowManager) getSystemService(WINDOW_SERVICE)).removeView(overlay);
            } catch (Exception ignored) {
            }
            overlay = null;
        }
        usedMs = 0;
        lastTick = SystemClock.elapsedRealtime();
    }

    private Notification buildNotification() {
        boolean en = Prefs.english(this);
        long left = Math.max(0, Prefs.interval(this) * 60_000L - usedMs);
        int min = (int) Math.ceil(left / 60000.0);
        String text = en ? "Next break in about " + min + " min" : "約 " + min + " 分鐘後休息";
        PendingIntent pi = PendingIntent.getActivity(this, 0, new Intent(this, MainActivity.class),
                PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT);
        return new Notification.Builder(this, CHANNEL)
                .setSmallIcon(R.drawable.ic_eye)
                .setContentTitle(en ? "Eye Break is on" : "護眼提醒運作中")
                .setContentText(text)
                .setOngoing(true)
                .setOnlyAlertOnce(true)
                .setContentIntent(pi)
                .build();
    }

    private void updateNotification() {
        long left = Math.max(0, Prefs.interval(this) * 60_000L - usedMs);
        int key = (int) Math.ceil(left / 60000.0) * 2 + (Prefs.english(this) ? 1 : 0);
        if (key != lastNotifKey) {
            lastNotifKey = key;
            getSystemService(NotificationManager.class).notify(NOTIF_ID, buildNotification());
        }
    }

    @Override
    public void onDestroy() {
        handler.removeCallbacksAndMessages(null);
        try {
            unregisterReceiver(screenReceiver);
        } catch (Exception ignored) {
        }
        if (overlay != null) {
            try {
                ((WindowManager) getSystemService(WINDOW_SERVICE)).removeView(overlay);
            } catch (Exception ignored) {
            }
            overlay = null;
        }
        running = false;
        super.onDestroy();
    }

    @Override
    public IBinder onBind(Intent intent) {
        return null;
    }
}
