package com.relocsuite.android.receiver;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.os.Build;
import android.util.Log;

import com.relocsuite.android.service.MockLocationService;

/** Receives adb broadcasts from the Windows console: SET_LOCATION / STOP_LOCATION. */
public final class LocationCommandReceiver extends BroadcastReceiver {
    public static final String ACTION_SET = "com.relocsuite.android.SET_LOCATION";
    public static final String ACTION_STOP = "com.relocsuite.android.STOP_LOCATION";

    @Override public void onReceive(Context context, Intent intent) {
        if (intent == null || intent.getAction() == null) return;
        String action = intent.getAction();
        Log.d("RelocSuite", "broadcast " + action);
        if (ACTION_SET.equals(action)) {
            String lat = intent.getStringExtra("lat");
            String lng = intent.getStringExtra("lng");
            String alt = intent.getStringExtra("alt");
            if (lat == null || lng == null) return;
            try {
                double dLat = Double.parseDouble(lat);
                double dLng = Double.parseDouble(lng);
                Intent svc = MockLocationService.startIntent(context, dLat, dLng, alt);
                if (Build.VERSION.SDK_INT >= 26) context.startForegroundService(svc); else context.startService(svc);
            } catch (Exception e) {
                Log.e("RelocSuite", "invalid coordinates from broadcast", e);
            }
        } else if (ACTION_STOP.equals(action)) {
            Intent svc = MockLocationService.stopIntent(context);
            try { context.startService(svc); } catch (Exception ignored) {}
        }
    }
}
