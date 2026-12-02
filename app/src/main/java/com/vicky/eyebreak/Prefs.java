package com.vicky.eyebreak;

import android.content.Context;
import android.content.SharedPreferences;

final class Prefs {
    private Prefs() {}

    static SharedPreferences sp(Context c) {
        return c.getSharedPreferences("eyebreak", Context.MODE_PRIVATE);
    }

    static boolean enabled(Context c) { return sp(c).getBoolean("enabled", true); }

    /** Minutes of continuous screen-on time before a break: 30 or 60. */
    static int interval(Context c) { return sp(c).getInt("interval", 30); }

    /** Overlay opacity in percent, 40..95. */
    static int opacity(Context c) { return sp(c).getInt("opacity", 72); }

    static boolean english(Context c) { return "en".equals(sp(c).getString("lang", "zh")); }

    static void setEnabled(Context c, boolean v) { sp(c).edit().putBoolean("enabled", v).apply(); }
    static void setInterval(Context c, int v) { sp(c).edit().putInt("interval", v).apply(); }
    static void setOpacity(Context c, int v) { sp(c).edit().putInt("opacity", v).apply(); }
    static void setEnglish(Context c, boolean v) { sp(c).edit().putString("lang", v ? "en" : "zh").apply(); }
}
