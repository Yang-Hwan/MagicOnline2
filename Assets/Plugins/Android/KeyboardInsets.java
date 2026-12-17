package com.starloft.magic;

import android.app.Activity;
import android.graphics.Rect;
import android.os.Build;
import android.view.View;
import android.view.WindowInsets;

/** Read Android views on the UI thread, only while a Unity input has focus. */
public final class KeyboardInsets implements Runnable {
    private final Activity activity;
    private final int[] location = new int[2];
    private final Rect visible = new Rect();
    private volatile boolean stopped;
    // Fraction of the Unity content covered from the bottom. Negative means unknown.
    public volatile float fraction = -1f;

    public KeyboardInsets(Activity activity) {
        this.activity = activity;
        activity.runOnUiThread(this);
    }

    public void stop() {
        stopped = true;
    }

    @Override public void run() {
        if (stopped || activity.isDestroyed()) return;
        View decor = activity.getWindow().getDecorView();
        View content = decor.findViewById(android.R.id.content);
        if (content != null && content.getHeight() > 0) {
            fraction = measure(decor, content);
        }
        decor.postOnAnimation(this);
    }

    private float measure(View decor, View content) {
        // Account for window offsets, rendering resolution and an already resized view.
        content.getLocationOnScreen(location);
        int bottom = location[1] + content.getHeight();
        decor.getLocationOnScreen(location);
        int windowBottom = location[1] + decor.getHeight();
        WindowInsets insets = decor.getRootWindowInsets();
        if (Build.VERSION.SDK_INT >= 30 && insets != null) {
            int ime = WindowInsets.Type.ime();
            int height = insets.getInsets(ime).bottom;
            if (height > 0 || insets.isVisible(ime)) {
                // An undocked IME has no bottom inset.
                return Math.max(0, bottom - (windowBottom - height)) / (float)content.getHeight();
            }
        }
        // Older devices and keyboards hosted by a separate dialog.
        decor.getWindowVisibleDisplayFrame(visible);
        if (visible.isEmpty() || windowBottom - visible.bottom < decor.getHeight() * .15f)
            return -1f;
        return Math.max(0, bottom - visible.bottom) / (float)content.getHeight();
    }
}
