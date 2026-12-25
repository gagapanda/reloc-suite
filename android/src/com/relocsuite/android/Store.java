package com.relocsuite.android;

import android.content.Context;
import android.content.SharedPreferences;

/** Tiny local store: last target, favorites, route points. Uses app-private SharedPreferences. */
public final class Store {
    private final SharedPreferences sp;

    public Store(Context ctx) {
        this.sp = ctx.getApplicationContext().getSharedPreferences("reloc_store", Context.MODE_PRIVATE);
    }

    public double lat() { return Double.parseDouble(sp.getString("lat", "30.568071")); }
    public double lng() { return Double.parseDouble(sp.getString("lng", "104.199646")); }
    public void setTarget(double lat, double lng) {
        sp.edit().putString("lat", String.format(java.util.Locale.US, "%.6f", lat))
                .putString("lng", String.format(java.util.Locale.US, "%.6f", lng)).apply();
    }
    public String favorites() { return sp.getString("favorites", "[]"); }
    public void setFavorites(String json) { sp.edit().putString("favorites", json).apply(); }
    public String route() { return sp.getString("route", "[]"); }
    public void setRoute(String json) { sp.edit().putString("route", json).apply(); }
    public boolean running() { return sp.getBoolean("running", false); }
    public void setRunning(boolean v) { sp.edit().putBoolean("running", v).apply(); }
    /** Separate from running(): the Xposed module should stay enabled even when host mock provider is unavailable inside a VM. */
    public boolean moduleEnabled() { return sp.getBoolean("module_enabled", false); }
    public void setModuleEnabled(boolean v) { sp.edit().putBoolean("module_enabled", v).apply(); }

    /** Heartbeat written by the Xposed module inside a target app process. */
    public String lastHeartbeatPackage() { return sp.getString("module_hb_pkg", ""); }
    public long lastHeartbeatTime() { return sp.getLong("module_hb_time", 0L); }
    public void setModuleHeartbeat(String packageName, long time) {
        sp.edit().putString("module_hb_pkg", packageName == null ? "" : packageName)
                .putLong("module_hb_time", time).apply();
    }
}
