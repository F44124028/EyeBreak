package com.vicky.eyebreak;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.view.View;

/** Countdown ring with the remaining seconds in the middle. */
final class RingView extends View {
    private final Paint track = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint arc = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Paint txt = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final RectF box = new RectF();
    private float fraction = 1f;
    private int seconds = 30;

    RingView(Context c, Typeface tf) {
        super(c);
        float d = c.getResources().getDisplayMetrics().density;
        track.setStyle(Paint.Style.STROKE);
        track.setStrokeWidth(8 * d);
        track.setColor(0x24FFFFFF);
        arc.setStyle(Paint.Style.STROKE);
        arc.setStrokeWidth(8 * d);
        arc.setStrokeCap(Paint.Cap.ROUND);
        arc.setColor(0xFFE8914A);
        txt.setColor(Color.WHITE);
        txt.setTextAlign(Paint.Align.CENTER);
        txt.setTypeface(tf);
        txt.setTextSize(66 * d);
    }

    void set(float fraction, int seconds) {
        this.fraction = fraction;
        this.seconds = seconds;
        invalidate();
    }

    @Override
    protected void onDraw(Canvas c) {
        float w = getWidth();
        float h = getHeight();
        float s = arc.getStrokeWidth();
        box.set(s, s, w - s, h - s);
        c.drawOval(box, track);
        c.drawArc(box, -90f, 360f * fraction, false, arc);
        Paint.FontMetrics fm = txt.getFontMetrics();
        c.drawText(String.valueOf(seconds), w / 2f, h / 2f - (fm.ascent + fm.descent) / 2f, txt);
    }
}
