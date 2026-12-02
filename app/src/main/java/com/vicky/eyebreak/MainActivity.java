package com.vicky.eyebreak;

import android.Manifest;
import android.app.Activity;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.PowerManager;
import android.provider.Settings;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.SeekBar;
import android.widget.Switch;
import android.widget.TextView;

/** Settings screen, built in code (warm orange / brown palette). */
public class MainActivity extends Activity {
    private static final int BG = 0xFFFBF5EE;
    private static final int DARK = 0xFF3A2618;
    private static final int ORANGE = 0xFFE8914A;
    private static final int BURNT = 0xFFB5541F;
    private static final int DEEP = 0xFF8A3E15;
    private static final int PALE = 0xFFFBE7D6;
    private static final int BORDER = 0xFFE3CDB8;
    private static final int DIVIDER = 0xFFF3E8DC;
    private static final int TEXT = 0xFF2B1D14;
    private static final int MUTED = 0xFF7A5E4A;
    private static final int ON_ORANGE = 0xFF2B1A0E;

    private final Handler handler = new Handler(Looper.getMainLooper());
    private TextView countdown;
    private TextView usedLine;
    private boolean en;

    private final Runnable refresh = new Runnable() {
        @Override
        public void run() {
            updateCountdown();
            handler.postDelayed(this, 1000);
        }
    };

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        if (Build.VERSION.SDK_INT >= 33
                && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) {
            requestPermissions(new String[]{Manifest.permission.POST_NOTIFICATIONS}, 1);
        }
    }

    @Override
    protected void onResume() {
        super.onResume();
        build();
        EyeService.start(this);
        handler.removeCallbacks(refresh);
        handler.post(refresh);
    }

    @Override
    protected void onPause() {
        handler.removeCallbacks(refresh);
        super.onPause();
    }

    // ---------- helpers ----------

    private int dp(float v) {
        return Math.round(v * getResources().getDisplayMetrics().density);
    }

    private GradientDrawable box(int fill, float radiusDp, int stroke) {
        GradientDrawable g = new GradientDrawable();
        g.setColor(fill);
        g.setCornerRadius(dp(radiusDp));
        if (stroke != 0) g.setStroke(dp(1), stroke);
        return g;
    }

    private TextView text(String s, float sp, int color, boolean bold) {
        TextView t = new TextView(this);
        t.setText(s);
        t.setTextSize(TypedValue.COMPLEX_UNIT_SP, sp);
        t.setTextColor(color);
        if (bold) t.setTypeface(Typeface.DEFAULT_BOLD);
        return t;
    }

    private String tr(String zh, String english) {
        return en ? english : zh;
    }

    private LinearLayout card() {
        LinearLayout c = new LinearLayout(this);
        c.setOrientation(LinearLayout.VERTICAL);
        c.setBackground(box(Color.WHITE, 20, 0));
        c.setPadding(dp(18), dp(6), dp(18), dp(6));
        return c;
    }

    private LinearLayout.LayoutParams fullWidth(int topMarginDp) {
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT, LinearLayout.LayoutParams.WRAP_CONTENT);
        lp.topMargin = dp(topMarginDp);
        return lp;
    }

    private View divider() {
        View v = new View(this);
        v.setBackgroundColor(DIVIDER);
        return v;
    }

    private TextView option(String main, String sub, boolean selected) {
        TextView t = new TextView(this);
        t.setText(sub == null ? main : main + "\n" + sub);
        t.setGravity(Gravity.CENTER);
        t.setTextSize(TypedValue.COMPLEX_UNIT_SP, 15);
        t.setTextColor(selected ? DEEP : TEXT);
        if (selected) t.setTypeface(Typeface.DEFAULT_BOLD);
        t.setBackground(box(selected ? PALE : Color.WHITE, 12, selected ? BURNT : BORDER));
        t.setMinHeight(dp(48));
        t.setPadding(dp(12), dp(8), dp(12), dp(8));
        t.setClickable(true);
        t.setFocusable(true);
        return t;
    }

    // ---------- screen ----------

    private void build() {
        en = Prefs.english(this);

        ScrollView scroll = new ScrollView(this);
        scroll.setBackgroundColor(BG);
        scroll.setFitsSystemWindows(true);

        LinearLayout col = new LinearLayout(this);
        col.setOrientation(LinearLayout.VERTICAL);
        col.setPadding(dp(18), dp(24), dp(18), dp(28));
        scroll.addView(col);

        // Title
        TextView title = text(tr("護眼提醒", "Eye Break"), 24, TEXT, true);
        title.setPadding(dp(4), 0, 0, 0);
        col.addView(title);

        // Dark status card
        LinearLayout status = new LinearLayout(this);
        status.setOrientation(LinearLayout.VERTICAL);
        status.setBackground(box(DARK, 20, 0));
        status.setPadding(dp(20), dp(20), dp(20), dp(20));

        LinearLayout top = new LinearLayout(this);
        top.setOrientation(LinearLayout.HORIZONTAL);
        top.setGravity(Gravity.CENTER_VERTICAL);
        LinearLayout left = new LinearLayout(this);
        left.setOrientation(LinearLayout.VERTICAL);
        left.addView(text(tr("距離下次休息", "Next break in"), 13, 0xB3FFFFFF, false));
        countdown = text("--:--", 40, Color.WHITE, true);
        left.addView(countdown);
        usedLine = text("", 12, 0xA6FFFFFF, false);
        left.addView(usedLine);
        top.addView(left, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f));

        Switch enable = new Switch(this);
        enable.setChecked(Prefs.enabled(this));
        enable.setContentDescription(tr("啟用提醒", "Reminders on"));
        enable.setThumbTintList(ColorStateList.valueOf(Color.WHITE));
        enable.setTrackTintList(ColorStateList.valueOf(ORANGE));
        enable.setOnCheckedChangeListener((b, on) -> {
            Prefs.setEnabled(this, on);
            if (on) {
                EyeService.start(this);
            } else {
                stopService(new Intent(this, EyeService.class));
            }
        });
        top.addView(enable);
        status.addView(top);

        TextView previewBtn = text(tr("預覽遮罩", "Preview overlay"), 15, ON_ORANGE, true);
        previewBtn.setGravity(Gravity.CENTER);
        previewBtn.setBackground(box(ORANGE, 22, 0));
        previewBtn.setMinHeight(dp(44));
        previewBtn.setClickable(true);
        previewBtn.setFocusable(true);
        previewBtn.setOnClickListener(v -> {
            if (!Settings.canDrawOverlays(this)) {
                openOverlaySettings();
            } else {
                EyeService.preview(this);
            }
        });
        status.addView(previewBtn, fullWidth(14));
        col.addView(status, fullWidth(14));

        // Settings card
        LinearLayout settings = card();

        TextView intervalLabel = text(tr("使用多久後提醒", "Remind me after"), 15, TEXT, true);
        intervalLabel.setPadding(0, dp(12), 0, dp(10));
        settings.addView(intervalLabel);
        LinearLayout opts = new LinearLayout(this);
        opts.setOrientation(LinearLayout.HORIZONTAL);
        int interval = Prefs.interval(this);
        TextView o30 = option(tr("30 分鐘", "30 min"), tr("連續使用", "of screen use"), interval == 30);
        TextView o60 = option(tr("60 分鐘", "60 min"), tr("連續使用", "of screen use"), interval == 60);
        o30.setOnClickListener(v -> { Prefs.setInterval(this, 30); build(); });
        o60.setOnClickListener(v -> { Prefs.setInterval(this, 60); build(); });
        LinearLayout.LayoutParams half = new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f);
        LinearLayout.LayoutParams half2 = new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f);
        half2.leftMargin = dp(8);
        opts.addView(o30, half);
        opts.addView(o60, half2);
        settings.addView(opts);

        LinearLayout.LayoutParams divLp = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, dp(1));
        divLp.topMargin = dp(14);
        settings.addView(divider(), divLp);

        LinearLayout opRow = new LinearLayout(this);
        opRow.setOrientation(LinearLayout.HORIZONTAL);
        opRow.setPadding(0, dp(12), 0, dp(4));
        opRow.addView(text(tr("遮罩不透明度", "Overlay opacity"), 15, TEXT, true),
                new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f));
        final TextView opValue = text(Prefs.opacity(this) + "%", 14, MUTED, false);
        opRow.addView(opValue);
        settings.addView(opRow);
        SeekBar seek = new SeekBar(this);
        seek.setMax(55);
        seek.setProgress(Prefs.opacity(this) - 40);
        seek.setProgressTintList(ColorStateList.valueOf(BURNT));
        seek.setThumbTintList(ColorStateList.valueOf(BURNT));
        seek.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener() {
            @Override
            public void onProgressChanged(SeekBar s, int p, boolean fromUser) {
                Prefs.setOpacity(MainActivity.this, p + 40);
                opValue.setText((p + 40) + "%");
            }
            @Override public void onStartTrackingTouch(SeekBar s) {}
            @Override public void onStopTrackingTouch(SeekBar s) {}
        });
        settings.addView(seek, fullWidth(4));

        LinearLayout.LayoutParams divLp2 = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, dp(1));
        divLp2.topMargin = dp(12);
        settings.addView(divider(), divLp2);

        LinearLayout langRow = new LinearLayout(this);
        langRow.setOrientation(LinearLayout.HORIZONTAL);
        langRow.setGravity(Gravity.CENTER_VERTICAL);
        langRow.setPadding(0, dp(10), 0, dp(10));
        langRow.addView(text(tr("語言", "Language"), 15, TEXT, true),
                new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f));
        TextView zhBtn = option("中文", null, !en);
        TextView enBtn = option("English", null, en);
        zhBtn.setOnClickListener(v -> { Prefs.setEnglish(this, false); build(); });
        enBtn.setOnClickListener(v -> { Prefs.setEnglish(this, true); build(); });
        langRow.addView(zhBtn);
        LinearLayout.LayoutParams gap = new LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.WRAP_CONTENT, LinearLayout.LayoutParams.WRAP_CONTENT);
        gap.leftMargin = dp(6);
        langRow.addView(enBtn, gap);
        settings.addView(langRow);

        col.addView(settings, fullWidth(14));

        // Permissions card
        LinearLayout perms = card();
        boolean overlayOk = Settings.canDrawOverlays(this);
        perms.addView(permRow(
                tr("顯示在其他應用程式上層", "Display over other apps"),
                tr("遮罩需要此權限才能蓋住全螢幕", "Needed to cover the full screen"),
                overlayOk, v -> openOverlaySettings()));
        LinearLayout.LayoutParams divLp3 = new LinearLayout.LayoutParams(LinearLayout.LayoutParams.MATCH_PARENT, dp(1));
        perms.addView(divider(), divLp3);
        PowerManager pm = (PowerManager) getSystemService(POWER_SERVICE);
        boolean batteryOk = pm.isIgnoringBatteryOptimizations(getPackageName());
        perms.addView(permRow(
                tr("忽略電池最佳化", "Ignore battery optimization"),
                tr("讓背景持續計算使用時間", "Keeps counting screen time in the background"),
                batteryOk, v -> openBatterySettings()));
        col.addView(perms, fullWidth(14));

        TextView foot = text(tr("螢幕關閉超過 3 分鐘，計時自動歸零", "Screen off for 3+ min resets the timer"), 12, MUTED, false);
        foot.setGravity(Gravity.CENTER);
        col.addView(foot, fullWidth(14));

        setContentView(scroll);
        updateCountdown();
    }

    private LinearLayout permRow(String title, String sub, boolean ok, View.OnClickListener action) {
        LinearLayout row = new LinearLayout(this);
        row.setOrientation(LinearLayout.HORIZONTAL);
        row.setGravity(Gravity.CENTER_VERTICAL);
        row.setPadding(0, dp(12), 0, dp(12));
        LinearLayout texts = new LinearLayout(this);
        texts.setOrientation(LinearLayout.VERTICAL);
        texts.addView(text(title, 15, TEXT, true));
        texts.addView(text(sub, 12, MUTED, false));
        row.addView(texts, new LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f));
        TextView state;
        if (ok) {
            state = text(tr("已授權", "Allowed"), 13, DEEP, true);
        } else {
            state = text(tr("前往開啟", "Turn on"), 13, ON_ORANGE, true);
            state.setBackground(box(ORANGE, 18, 0));
            state.setPadding(dp(14), dp(10), dp(14), dp(10));
            state.setMinHeight(dp(44));
            state.setGravity(Gravity.CENTER);
            state.setClickable(true);
            state.setFocusable(true);
            state.setOnClickListener(action);
        }
        row.addView(state);
        return row;
    }

    private void openOverlaySettings() {
        try {
            startActivity(new Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
                    Uri.parse("package:" + getPackageName())));
        } catch (Exception e) {
            startActivity(new Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION));
        }
    }

    private void openBatterySettings() {
        try {
            startActivity(new Intent(Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS,
                    Uri.parse("package:" + getPackageName())));
        } catch (Exception e) {
            startActivity(new Intent(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS));
        }
    }

    private void updateCountdown() {
        if (countdown == null) return;
        if (!EyeService.running || !Prefs.enabled(this)) {
            countdown.setText("--:--");
            usedLine.setText(Prefs.enabled(this)
                    ? tr("請先開啟下方權限", "Turn on the permission below")
                    : tr("提醒已關閉", "Reminders are off"));
            return;
        }
        long used = EyeService.usedMs;
        long left = Math.max(0, Prefs.interval(this) * 60_000L - used);
        long sec = (left + 999) / 1000;
        countdown.setText(String.format("%02d:%02d", sec / 60, sec % 60));
        long usedMin = used / 60_000L;
        usedLine.setText(tr("已連續使用螢幕 " + usedMin + " 分鐘", "Screen time so far: " + usedMin + " min"));
    }
}
