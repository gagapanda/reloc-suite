package com.relocsuite.android.xposed;

import android.app.Application;
import android.content.ContentResolver;
import android.content.Context;
import android.database.Cursor;
import android.location.Location;
import android.location.LocationListener;
import android.location.LocationManager;
import android.net.Uri;
import android.net.wifi.ScanResult;
import android.net.wifi.WifiInfo;
import android.net.wifi.WifiManager;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.provider.Settings;
import android.telephony.TelephonyManager;

import java.lang.ref.WeakReference;
import java.lang.reflect.Method;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.concurrent.CopyOnWriteArrayList;

import de.robv.android.xposed.IXposedHookLoadPackage;
import de.robv.android.xposed.XC_MethodHook;
import de.robv.android.xposed.XC_MethodReplacement;
import de.robv.android.xposed.XposedBridge;
import de.robv.android.xposed.XposedHelpers;
import de.robv.android.xposed.callbacks.XC_LoadPackage;

/**
 * LSPosed/LSPatch entry: hooks location providers and Tencent Location inside the target app
 * process, replacing coordinates with values read from the Reloc Suite controller app.
 */
public final class XposedEntry implements IXposedHookLoadPackage {
    private static final String TAG = "RelocSuiteXposed";
    private static final Uri STATE_URI = Uri.parse("content://com.relocsuite.android.location/current");

    private static volatile double sLat = 30.568071;
    private static volatile double sLng = 104.199646;
    private static volatile boolean sActive = false;
    private static boolean sPollingStarted = false;
    private static boolean sHooksInstalled = false;
    private static boolean sTickerStarted = false;
    private static Handler sMain;

    private static final CopyOnWriteArrayList<ListenerRef> sListeners = new CopyOnWriteArrayList<>();

    private static final class ListenerRef {
        final WeakReference<LocationListener> ref;
        ListenerRef(LocationListener listener) { this.ref = new WeakReference<>(listener); }
    }

    @Override
    public void handleLoadPackage(XC_LoadPackage.LoadPackageParam lpparam) throws Throwable {
        if (lpparam == null) return;
        if ("android".equals(lpparam.packageName)) return;
        if ("com.relocsuite.android".equals(lpparam.packageName)) return;
        try {
            XposedHelpers.findAndHookMethod(Application.class, "attach", Context.class, new XC_MethodHook() {
                @Override protected void afterHookedMethod(MethodHookParam param) throws Throwable {
                    try {
                        Context ctx = (Context) param.args[0];
                        if (ctx == null) return;
                        Context app = ctx.getApplicationContext();
                        startPolling(app != null ? app : ctx);
                        installHooks(ctx.getClassLoader());
                    } catch (Throwable t) {
                        log("attach hook failed: " + t);
                    }
                }
            });
        } catch (Throwable t) {
            log("Application.attach hook failed: " + t);
        }
    }

    private static void log(String message) {
        try { XposedBridge.log(TAG + ": " + message); } catch (Throwable ignored) {}
    }

    // ---------------------------------------------------------------- data polling

    private static void startPolling(final Context context) {
        if (sPollingStarted) return;
        sPollingStarted = true;
        final String packageName = context.getPackageName();
        Thread worker = new Thread(() -> {
            while (true) {
                try {
                    ContentResolver cr = context.getContentResolver();
                    try (Cursor c = cr.query(STATE_URI, null, null, null, null)) {
                        if (c != null && c.moveToFirst()) {
                            int il = c.getColumnIndex("lat");
                            int in = c.getColumnIndex("lng");
                            int ie = c.getColumnIndex("enabled");
                            if (il >= 0 && in >= 0) {
                                double lat = c.getDouble(il);
                                double lng = c.getDouble(in);
                                if (lat >= -90 && lat <= 90 && lng >= -180 && lng <= 180) {
                                    sLat = lat;
                                    sLng = lng;
                                }
                            }
                            if (ie >= 0) sActive = c.getInt(ie) != 0;
                        } else {
                            sActive = false;
                        }
                    }
                    try {
                        cr.call(STATE_URI, "heartbeat", packageName, null);
                    } catch (Throwable ignored) {}
                } catch (Throwable t) {
                    // Controller app not installed/running; keep the module passive.
                    sActive = false;
                }
                try { Thread.sleep(1000L); } catch (InterruptedException e) { return; }
            }
        }, "reloc-location-poll");
        worker.setDaemon(true);
        worker.start();
    }

    // ---------------------------------------------------------------- hooks

    private static void installHooks(ClassLoader classLoader) {
        synchronized (XposedEntry.class) {
            if (sHooksInstalled) return;
            sHooksInstalled = true;
            if (Looper.getMainLooper() != null) sMain = new Handler(Looper.getMainLooper());
        }
        try { hookLocationManager(); } catch (Throwable t) { log("LocationManager hooks failed: " + t); }
        try { hookLocationObject(); } catch (Throwable t) { log("Location hooks failed: " + t); }
        try { hookWifiAndCell(); } catch (Throwable t) { log("Wifi/Cell hooks failed: " + t); }
        try { hookSettings(); } catch (Throwable t) { log("Settings hooks failed: " + t); }
        try { hookTencent(classLoader); } catch (Throwable t) { log("Tencent hooks failed: " + t); }
        try { hookSystemProperties(classLoader); } catch (Throwable t) { log("SystemProperties hooks failed: " + t); }
        startTicker();
    }

    private static void startTicker() {
        if (sTickerStarted || sMain == null) return;
        sTickerStarted = true;
        sMain.postDelayed(new Runnable() {
            @Override public void run() {
                if (sActive) deliverToListeners();
                sMain.postDelayed(this, 1000L);
            }
        }, 1000L);
    }

    private static Location fakeLocation(String provider) {
        Location loc = new Location(provider == null || provider.isEmpty() ? "gps" : provider);
        loc.setLatitude(sLat);
        loc.setLongitude(sLng);
        loc.setAltitude(55.0);
        loc.setAccuracy(5.0f);
        loc.setBearing(0f);
        loc.setSpeed(0f);
        loc.setTime(System.currentTimeMillis());
        loc.setElapsedRealtimeNanos(SystemClock.elapsedRealtimeNanos());
        return loc;
    }

    private static void hookLocationManager() {
        final Class<?> lm = LocationManager.class;

        XposedHelpers.findAndHookMethod(lm, "getLastKnownLocation", String.class, new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (!sActive) return;
                String provider = param.args.length > 0 && param.args[0] instanceof String ? (String) param.args[0] : "gps";
                param.setResult(fakeLocation(provider));
            }
        });

        try {
            XposedHelpers.findAndHookMethod(lm, "getLastLocation", new XC_MethodHook() {
                @Override protected void afterHookedMethod(MethodHookParam param) {
                    if (sActive) param.setResult(fakeLocation("gps"));
                }
            });
        } catch (Throwable ignored) {}

        XposedBridge.hookAllMethods(lm, "requestLocationUpdates", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                collectListeners(param.args);
            }
        });
        XposedBridge.hookAllMethods(lm, "requestSingleUpdate", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                collectListeners(param.args);
            }
        });
        XposedBridge.hookAllMethods(lm, "removeUpdates", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                removeListeners(param.args);
            }
        });
        XposedBridge.hookAllMethods(lm, "getProviders", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (sActive) param.setResult(new ArrayList<>(Arrays.asList("gps", "network")));
            }
        });
        XposedBridge.hookAllMethods(lm, "getBestProvider", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (sActive) param.setResult("gps");
            }
        });
        XposedBridge.hookAllMethods(lm, "isProviderEnabled", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (!sActive || param.args.length == 0 || !(param.args[0] instanceof String)) return;
                String p = (String) param.args[0];
                if ("gps".equals(p) || "network".equals(p)) param.setResult(true);
            }
        });
        try {
            XposedBridge.hookAllMethods(lm, "getCurrentLocation", new XC_MethodHook() {
                @Override protected void afterHookedMethod(MethodHookParam param) {
                    if (!sActive) return;
                    for (Object arg : param.args) {
                        if (arg instanceof java.util.function.Consumer) {
                            try {
                                @SuppressWarnings("unchecked")
                                java.util.function.Consumer<Location> consumer = (java.util.function.Consumer<Location>) arg;
                                consumer.accept(fakeLocation("gps"));
                            } catch (Throwable ignored) {}
                        }
                    }
                }
            });
        } catch (Throwable ignored) {}
    }

    private static void collectListeners(Object[] args) {
        if (args == null) return;
        for (Object a : args) {
            if (a instanceof LocationListener) {
                addListener((LocationListener) a);
            }
        }
    }

    private static void addListener(LocationListener listener) {
        for (ListenerRef r : sListeners) {
            if (r.ref.get() == listener) {
                if (sActive) safeDeliver(listener);
                return;
            }
        }
        sListeners.add(new ListenerRef(listener));
        if (sActive) safeDeliver(listener);
    }

    private static void removeListeners(Object[] args) {
        if (args == null) return;
        for (Object a : args) {
            if (!(a instanceof LocationListener)) continue;
            for (ListenerRef r : sListeners) {
                if (r.ref.get() == a) sListeners.remove(r);
            }
        }
    }

    private static void deliverToListeners() {
        for (ListenerRef r : sListeners) {
            LocationListener l = r.ref.get();
            if (l == null) { sListeners.remove(r); continue; }
            safeDeliver(l);
        }
    }

    private static void safeDeliver(final LocationListener listener) {
        if (listener == null || !sActive) return;
        Runnable task = () -> {
            try { listener.onLocationChanged(fakeLocation("gps")); } catch (Throwable ignored) {}
        };
        if (sMain != null) sMain.post(task); else task.run();
    }

    private static void hookLocationObject() {
        hookBoolToFalse(Location.class, "isFromMockProvider");
        hookBoolToFalse(Location.class, "isMock");

        XposedHelpers.findAndHookMethod(Location.class, "getLatitude", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (sActive) param.setResult(sLat);
            }
        });
        XposedHelpers.findAndHookMethod(Location.class, "getLongitude", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (sActive) param.setResult(sLng);
            }
        });
        XposedHelpers.findAndHookMethod(Location.class, "getAccuracy", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (sActive) param.setResult(5.0f);
            }
        });
        try {
            XposedHelpers.findAndHookMethod(Location.class, "getExtras", new XC_MethodHook() {
                @Override protected void afterHookedMethod(MethodHookParam param) {
                    if (!sActive) return;
                    Object result = param.getResult();
                    if (result instanceof Bundle) {
                        Bundle b = (Bundle) result;
                        b.remove("mockLocation");
                        b.remove("mock");
                    }
                }
            });
        } catch (Throwable ignored) {}
    }

    private static void hookBoolToFalse(Class<?> clazz, String method) {
        try {
            Method m = XposedHelpers.findMethodExactIfExists(clazz, method);
            if (m != null) XposedBridge.hookMethod(m, XC_MethodReplacement.returnConstant(false));
        } catch (Throwable ignored) {}
    }

    private static void hookWifiAndCell() {
        XposedBridge.hookAllMethods(WifiManager.class, "getScanResults", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (sActive) param.setResult(new ArrayList<ScanResult>());
            }
        });
        hookStringConstant(WifiInfo.class, "getBSSID", "02:00:00:00:00:00");
        hookStringConstant(WifiInfo.class, "getSSID", "\"RelocWiFi\"");
        hookStringConstant(WifiInfo.class, "getMacAddress", "02:00:00:00:00:00");

        XposedBridge.hookAllMethods(TelephonyManager.class, "getCellLocation", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (sActive) param.setResult(null);
            }
        });
        XposedBridge.hookAllMethods(TelephonyManager.class, "getAllCellInfo", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (sActive) param.setResult(new ArrayList<>());
            }
        });
        XposedBridge.hookAllMethods(TelephonyManager.class, "getNeighboringCellInfo", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (sActive) param.setResult(new ArrayList<>());
            }
        });
    }

    private static void hookStringConstant(Class<?> clazz, String method, final String value) {
        try {
            XposedBridge.hookAllMethods(clazz, method, new XC_MethodHook() {
                @Override protected void afterHookedMethod(MethodHookParam param) {
                    if (sActive) param.setResult(value);
                }
            });
        } catch (Throwable ignored) {}
    }

    private static boolean isSensitiveSetting(String key) {
        return "mock_location".equals(key)
                || "adb_enabled".equals(key)
                || "development_settings_enabled".equals(key)
                || "adb_wifi_enabled".equals(key)
                || "allow_mock_location".equals(key);
    }

    private static void hookSettings() {
        hookSettingsClass(Settings.Secure.class);
        hookSettingsClass(Settings.Global.class);
        hookSettingsClass(Settings.System.class);
    }

    private static void hookSettingsClass(Class<?> clazz) {
        for (final String name : new String[] { "getString", "getInt" }) {
            try {
                XposedBridge.hookAllMethods(clazz, name, new XC_MethodHook() {
                    @Override protected void afterHookedMethod(MethodHookParam param) {
                        if (!sActive || param.args == null || param.args.length < 2) return;
                        if (!(param.args[1] instanceof String)) return;
                        if (!isSensitiveSetting((String) param.args[1])) return;
                        boolean returnsInt = (param.method instanceof Method)
                                && ((Method) param.method).getReturnType() == int.class;
                        param.setResult(returnsInt ? 0 : "0");
                    }
                });
            } catch (Throwable ignored) {}
        }
    }

    private static void hookTencent(ClassLoader classLoader) {
        String[] classes = {
                "com.tencent.map.geolocation.TencentLocation",
                "com.tencent.map.geolocation.sapp.TencentLocation"
        };
        for (String name : classes) {
            Class<?> clazz = XposedHelpers.findClassIfExists(name, classLoader);
            if (clazz == null) continue;
            XposedBridge.hookAllMethods(clazz, "getLatitude", new XC_MethodHook() {
                @Override protected void afterHookedMethod(MethodHookParam param) {
                    if (sActive) param.setResult(sLat);
                }
            });
            XposedBridge.hookAllMethods(clazz, "getLongitude", new XC_MethodHook() {
                @Override protected void afterHookedMethod(MethodHookParam param) {
                    if (sActive) param.setResult(sLng);
                }
            });
        }
    }

    /** Hides common developer/root indicators that mini-program anti-cheat checks read. */
    private static void hookSystemProperties(ClassLoader classLoader) {
        Class<?> clazz = XposedHelpers.findClassIfExists("android.os.SystemProperties", classLoader);
        if (clazz == null) return;
        XposedBridge.hookAllMethods(clazz, "get", new XC_MethodHook() {
            @Override protected void afterHookedMethod(MethodHookParam param) {
                if (!sActive || param.args == null || param.args.length == 0) return;
                if (!(param.args[0] instanceof String)) return;
                if (!(param.method instanceof Method)) return;
                if (((Method) param.method).getReturnType() != String.class) return;
                String key = (String) param.args[0];
                String value = null;
                if ("ro.debuggable".equals(key)) value = "0";
                else if ("ro.secure".equals(key)) value = "1";
                else if ("ro.build.tags".equals(key)) value = "release-keys";
                else if ("service.adb.root".equals(key)) value = "0";
                if (value != null) param.setResult(value);
            }
        });
    }
}
