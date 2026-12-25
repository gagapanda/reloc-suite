package com.relocsuite.android;

import android.content.Context;
import android.location.LocationManager;
import android.os.Build;
import android.provider.Settings;

/** Checks whether this app is the selected mock-location provider. */
public final class MockStatus {
    public static String describe(Context ctx) {
        boolean enabledDev = false;
        try {
            enabledDev = Settings.Global.getInt(ctx.getContentResolver(), Settings.Global.DEVELOPMENT_SETTINGS_ENABLED, 0) != 0;
        } catch (Exception ignored) {}
        String appOps = "未知";
        try {
            appOps = Settings.Secure.getString(ctx.getContentResolver(), "mock_location");
        } catch (Exception ignored) {}
        return "开发者选项：" + (enabledDev ? "已开启" : "未开启") + " · mock_location=" + appOps;
    }

    public static boolean isMockApp(Context ctx, String packageName) {
        if (Build.VERSION.SDK_INT >= 30) {
            try {
                String s = Settings.Secure.getString(ctx.getContentResolver(), "mock_location");
                return packageName.equals(s);
            } catch (Exception ignored) { return false; }
        }
        return isMockLocationEnabled(ctx);
    }

    private static boolean isMockLocationEnabled(Context ctx) {
        // A call to addTestProvider fails with SecurityException unless the caller is the mock app.
        Object lm = ctx.getSystemService(Context.LOCATION_SERVICE);
        return lm != null && Settings.Secure.getString(ctx.getContentResolver(), "mock_location") != null;
    }

    public static String locationProviderHint() {
        return Build.VERSION.SDK_INT >= 31 ? "Android 12+ 需在系统「开发者选项 → 选择模拟位置信息应用」中手动选择 Reloc Suite" : "Android 11- 可通过 adb 授予模拟位置权限";
    }
}
