package com.starloft.magic;

import android.app.Activity;
import android.media.AudioAttributes;
import android.os.Build;
import android.os.VibrationAttributes;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.os.VibratorManager;
import android.util.Log;

/** One game event, with the same effect for the settings preview and a live turn. */
public final class TurnHaptics {
    private static final String TAG = "TurnFeedback";
    private static final int STRONG_AMPLITUDE = 255;

    private TurnHaptics() {}

    @SuppressWarnings("deprecation")
    public static void pulse(Activity activity, long durationMs, long gapMs, String source) {
        Vibrator vibrator = null;
        if (Build.VERSION.SDK_INT >= 31) {
            VibratorManager manager = activity.getSystemService(VibratorManager.class);
            if (manager != null) vibrator = manager.getDefaultVibrator();
        }
        if (vibrator == null) vibrator = activity.getSystemService(Vibrator.class);
        if (vibrator == null || !vibrator.hasVibrator()) {
            Log.w(TAG, source + " skipped: " + (vibrator == null ? "no vibrator service" : "no vibration motor"));
            return;
        }

        int amplitude = vibrator.hasAmplitudeControl() ? STRONG_AMPLITUDE : VibrationEffect.DEFAULT_AMPLITUDE;
        // Two distinct pulses stay noticeable even on motors with fixed amplitude.
        VibrationEffect effect = VibrationEffect.createWaveform(
                new long[] { 0, durationMs, gapMs, durationMs },
                new int[] { 0, amplitude, 0, amplitude }, -1);
        if (Build.VERSION.SDK_INT >= 33) {
            vibrator.vibrate(effect, VibrationAttributes.createForUsage(VibrationAttributes.USAGE_MEDIA));
        } else {
            AudioAttributes game = new AudioAttributes.Builder()
                    .setUsage(AudioAttributes.USAGE_GAME)
                    .setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION)
                    .build();
            vibrator.vibrate(effect, game);
        }
        Log.i(TAG, source + " requested: sdk=" + Build.VERSION.SDK_INT + " pulses=2 durationMs=" + durationMs + " gapMs=" + gapMs
                + " amplitude=" + (amplitude == VibrationEffect.DEFAULT_AMPLITUDE ? "default" : amplitude));
    }
}
