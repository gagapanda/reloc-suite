package com.relocsuite.android.service;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.location.Location;
import android.location.LocationManager;
import android.os.Build;
import android.os.IBinder;
import android.os.SystemClock;
import android.util.Log;

import com.relocsuite.android.Store;

/**
 * Foreground service that injects a mock location into the platform LocationManager.
 * It is intentionally simple: one fixed provider "gps" + "network" and updates every second.
 */
public final class MockLocationService extends Service {
    public static final String ACTION_START = "com.relocsuite.android.action.START";
    public static final String ACTION_STOP = "com.relocsuite.android.action.STOP";
    public static final String EXTRA_LAT = "lat";
    public static final String EXTRA_LNG = "lng";
    public static final String EXTRA_ALT = "alt";
    private static final String TAG = "RelocSuite";
    private static final String CHANNEL = "reloc_location";
    private static final int NOTIFICATION_ID = 4101;

    private LocationManager lm;
    private Thread thread;
    private volatile boolean running;
    private volatile double lat, lng, alt;
    private Store store;

    @Override public void onCreate() {
        super.onCreate();
        lm = (LocationManager) getSystemService(Context.LOCATION_SERVICE);
        store = new Store(this);
        createChannel();
    }

    @Override public int onStartCommand(Intent intent, int flags, int startId) {
        String action = intent != null ? intent.getAction() : null;
        if (ACTION_STOP.equals(action)) {
            stopEverything();
            return START_NOT_STICKY;
        }
        if (intent != null) {
            lat = parseInt(intent.getStringExtra(EXTRA_LAT), store.lat());
            lng = parseInt(intent.getStringExtra(EXTRA_LNG), store.lng());
            String altText = intent.getStringExtra(EXTRA_ALT);
            if (altText != null && !altText.trim().isEmpty()) {
                try { alt = Double.parseDouble(altText.trim()); } catch (Exception ignored) {}
            }
        } else {
            lat = store.lat();
            lng = store.lng();
        }
        store.setTarget(lat, lng);
        store.setRunning(true);
        startForeground(NOTIFICATION_ID, buildNotification());
        startLoop();
        return START_STICKY;
    }

    private static double parseInt(String value, double fallback) {
        try { return value == null ? fallback : Double.parseDouble(value.trim()); }
        catch (Exception e) { return fallback; }
    }

    private void startLoop() {
        if (running) return;
        running = true;
        try {
            setupProvider("gps");
            setupProvider("network");
        } catch (SecurityException se) {
            Log.e(TAG, "mock location permission missing: " + se.getMessage());
            running = false;
            store.setRunning(false);
            stopSelf();
            return;
        } catch (Exception e) {
            Log.e(TAG, "setup provider failed", e);
        }
        thread = new Thread(() -> {
            while (running) {
                try {
                    push("gps");
                    push("network");
                    Thread.sleep(1000L);
                } catch (InterruptedException ie) {
                    Thread.currentThread().interrupt();
                    break;
                } catch (Exception e) {
                    Log.e(TAG, "push location failed", e);
                }
            }
        }, "reloc-injector");
        thread.start();
    }

    private void setupProvider(String name) {
        try {
            lm.addTestProvider(name, false, false, false, false, true, true, true, 1, 1);
        } catch (IllegalArgumentException ignored) {
            // provider already exists; fine
        } catch (SecurityException se) {
            throw se;
        }
    }

    private void push(String provider) throws Exception {
        Location loc = new Location(provider);
        loc.setLatitude(lat);
        loc.setLongitude(lng);
        loc.setAltitude(alt == 0 ? 55.0 : alt);
        loc.setAccuracy(3.0f);
        loc.setTime(System.currentTimeMillis());
        loc.setElapsedRealtimeNanos(SystemClock.elapsedRealtimeNanos());
        if (Build.VERSION.SDK_INT >= 17) loc.setMock(true);
        if (Build.VERSION.SDK_INT >= 31) {
            lm.setTestProviderEnabled(provider, true);
        }
        lm.setTestProviderLocation(provider, loc);
    }

    private void stopEverything() {
        running = false;
        if (thread != null) {
            thread.interrupt();
            thread = null;
        }
        try { lm.removeTestProvider("gps"); } catch (Exception ignored) {}
        try { lm.removeTestProvider("network"); } catch (Exception ignored) {}
        store.setRunning(false);
        stopForeground(true);
        stopSelf();
    }

    @Override public void onDestroy() {
        stopEverything();
        super.onDestroy();
    }

    @Override public IBinder onBind(Intent intent) { return null; }

    private void createChannel() {
        if (Build.VERSION.SDK_INT >= 26) {
            NotificationChannel ch = new NotificationChannel(CHANNEL, "定位模拟", NotificationManager.IMPORTANCE_LOW);
            ch.setDescription("Reloc Suite 模拟定位前台服务");
            getSystemService(NotificationManager.class).createNotificationChannel(ch);
        }
    }

    private Notification buildNotification() {
        Notification.Builder b = Build.VERSION.SDK_INT >= 26
                ? new Notification.Builder(this, CHANNEL)
                : new Notification.Builder(this);
        return b.setContentTitle("Reloc Suite 正在模拟定位")
                .setContentText(String.format(java.util.Locale.US, "%.6f, %.6f", lat, lng))
                .setSmallIcon(android.R.drawable.ic_menu_mylocation)
                .setOngoing(true)
                .build();
    }

    public static Intent startIntent(Context ctx, double lat, double lng, String alt) {
        Intent i = new Intent(ctx, MockLocationService.class);
        i.setAction(ACTION_START);
        i.putExtra(EXTRA_LAT, String.format(java.util.Locale.US, "%.6f", lat));
        i.putExtra(EXTRA_LNG, String.format(java.util.Locale.US, "%.6f", lng));
        if (alt != null) i.putExtra(EXTRA_ALT, alt);
        return i;
    }

    public static Intent stopIntent(Context ctx) {
        Intent i = new Intent(ctx, MockLocationService.class);
        i.setAction(ACTION_STOP);
        return i;
    }
}
