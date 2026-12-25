package com.relocsuite.android;

import android.Manifest;
import android.app.Activity;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;

import com.relocsuite.android.service.MockLocationService;

import java.util.Locale;

/** A deliberately dependency-free UI: everything is built with framework views. */
public final class MainActivity extends Activity {
    private EditText latInput, lngInput, altInput;
    private TextView statusText, routeInfo;
    private Store store;
    private static final int REQ_MAP = 100;
    private final java.util.ArrayList<double[]> route = new java.util.ArrayList<>();

    @Override protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        store = new Store(this);
        requestLocationPermission();
        setContentView(buildUi());
        loadTarget();
        loadRoute();
        refreshStatus();
        handleIntent(getIntent());
    }

    @Override protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        handleIntent(intent);
    }

    private void handleIntent(Intent intent) {
        if (intent == null) return;
        // Windows console (adb) path: bring the activity up and optionally start/stop right away.
        String extraLat = intent.getStringExtra("lat");
        String extraLng = intent.getStringExtra("lng");
        if (extraLat != null && extraLng != null) {
            latInput.setText(extraLat);
            lngInput.setText(extraLng);
            String extraAlt = intent.getStringExtra("alt");
            if (extraAlt != null) altInput.setText(extraAlt);
            if (intent.getBooleanExtra("autostart", false)) startSimulation();
        }
        if (intent.getBooleanExtra("stop", false)) stopSimulation();
        Uri data = intent.getData();
        if (data != null && "reloc".equals(data.getScheme())) {
            String host = data.getHost();
            String lat = data.getQueryParameter("lat");
            String lng = data.getQueryParameter("lng");
            if (lat != null && lng != null && ("set".equals(host) || host == null)) {
                latInput.setText(lat);
                lngInput.setText(lng);
                toast("已从链接载入坐标");
            }
        }
    }

    private void requestLocationPermission() {
        if (Build.VERSION.SDK_INT >= 23 && checkSelfPermission(Manifest.permission.ACCESS_FINE_LOCATION) != PackageManager.PERMISSION_GRANTED) {
            requestPermissions(new String[] { Manifest.permission.ACCESS_FINE_LOCATION, Manifest.permission.ACCESS_COARSE_LOCATION }, 10);
        }
    }

    private int dp(int v) { return Math.round(v * getResources().getDisplayMetrics().density); }

    private View buildUi() {
        ScrollView scroll = new ScrollView(this);
        scroll.setBackgroundColor(Color.rgb(11, 18, 32));
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        int pad = dp(16);
        root.setPadding(pad, pad, pad, pad);
        scroll.addView(root);

        root.addView(title("Reloc Suite", 24, Color.rgb(229, 231, 235)));
        root.addView(body("位置模拟工作台 · 手动设置或通过 USB 控制台发送", Color.rgb(148, 163, 184)));

        root.addView(section("目标坐标"));
        latInput = input("纬度 WGS-84 (-90~90)", "30.568071");
        lngInput = input("经度 WGS-84 (-180~180)", "104.199646");
        altInput = input("海拔（可选）", "");
        root.addView(latInput);
        root.addView(lngInput);
        root.addView(altInput);

        LinearLayout mapRow = row();
        mapRow.addView(primary("地图选点", v -> openMapPicker()));
        mapRow.addView(secondary("成龙校区", v -> setPreset("四川师范大学成龙校区", 30.568071, 104.199646)));
        mapRow.addView(secondary("狮子山校区", v -> setPreset("四川师范大学狮子山校区", 30.612683, 104.120209)));
        root.addView(mapRow);

        LinearLayout buttons = row();
        buttons.addView(primary("开始模拟", v -> startSimulation()));
        buttons.addView(danger("停止模拟", v -> stopSimulation()));
        root.addView(buttons);

        statusText = body("", Color.rgb(203, 213, 225));
        statusText.setPadding(dp(10), dp(10), dp(10), dp(10));
        GradientDrawable bg = new GradientDrawable();
        bg.setColor(Color.rgb(23, 32, 51));
        bg.setCornerRadius(dp(10));
        bg.setStroke(dp(1), Color.rgb(36, 48, 71));
        statusText.setBackground(bg);
        root.addView(statusText);

        root.addView(section("常用"));
        LinearLayout b2 = row();
        b2.addView(secondary("保存为收藏", v -> saveFavorite()));
        b2.addView(secondary("设为模拟位置应用", v -> openDeveloperOptions(this, "模拟位置")));
        b2.addView(secondary("应用信息", v -> openAppDetail(this)));
        root.addView(b2);

        root.addView(section("路线模拟"));
        routeInfo = body("", Color.rgb(148, 163, 184));
        root.addView(routeInfo);
        LinearLayout b3 = row();
        b3.addView(secondary("添加当前点", v -> addRoutePoint()));
        b3.addView(secondary("清空路线", v -> { route.clear(); saveRoute(); }));
        b3.addView(primary("开始路线", v -> startRoute()));
        root.addView(b3);

        root.addView(section("提示"));
        root.addView(body("1. 安卓 12+ 需到系统「开发者选项 → 选择模拟位置信息应用」选中 Reloc Suite；\n2. 地图使用高德瓦片（GCJ-02），点选后自动换算为 WGS-84 再模拟；\n3. 部分应用（微信、小程序、打卡类）会检测模拟标记或读取传感器，本应用不保证绕过；\n4. 仅用于自有设备的功能测试与学习。", Color.rgb(148, 163, 184)));
        return scroll;
    }

    private void setPreset(String name, double lat, double lng) {
        latInput.setText(String.format(Locale.US, "%.6f", lat));
        lngInput.setText(String.format(Locale.US, "%.6f", lng));
        toast("已选择：" + name);
    }

    private void openMapPicker() {
        startActivityForResult(MapActivity.createIntent(this, latInput.getText().toString(), lngInput.getText().toString(), "当前"), REQ_MAP);
    }

    @Override protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode == REQ_MAP && resultCode == RESULT_OK && data != null) {
            String lat = data.getStringExtra(MapActivity.RESULT_LAT);
            String lng = data.getStringExtra(MapActivity.RESULT_LNG);
            String name = data.getStringExtra(MapActivity.RESULT_NAME);
            if (lat != null && lng != null) {
                latInput.setText(lat);
                lngInput.setText(lng);
                toast("已从地图选点" + (name == null || name.isEmpty() ? "" : "：" + name));
            }
        }
    }

    private TextView title(String text, int size, int color) {
        TextView tv = new TextView(this);
        tv.setText(text); tv.setTextSize(size); tv.setTextColor(color); tv.setTypeface(Typeface.DEFAULT_BOLD);
        return tv;
    }

    private TextView body(String text, int color) {
        TextView tv = new TextView(this);
        tv.setText(text); tv.setTextSize(14); tv.setTextColor(color);
        tv.setLineSpacing(dp(3), 1f);
        return tv;
    }

    private TextView section(String text) {
        TextView tv = title(text, 16, Color.rgb(56, 189, 248));
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        lp.topMargin = dp(18); lp.bottomMargin = dp(6);
        tv.setLayoutParams(lp);
        return tv;
    }

    private EditText input(String hint, String def) {
        EditText e = new EditText(this);
        e.setHint(hint); e.setText(def);
        e.setTextColor(Color.rgb(229, 231, 235)); e.setHintTextColor(Color.rgb(100, 116, 139));
        e.setInputType(InputType.TYPE_CLASS_NUMBER | InputType.TYPE_NUMBER_FLAG_DECIMAL | InputType.TYPE_NUMBER_FLAG_SIGNED);
        e.setTextSize(14);
        GradientDrawable bg = new GradientDrawable();
        bg.setColor(Color.rgb(15, 23, 42)); bg.setCornerRadius(dp(8)); bg.setStroke(dp(1), Color.rgb(51, 65, 85));
        e.setBackground(bg);
        e.setPadding(dp(12), dp(10), dp(12), dp(10));
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        lp.bottomMargin = dp(8);
        e.setLayoutParams(lp);
        return e;
    }

    private LinearLayout row() {
        LinearLayout r = new LinearLayout(this);
        r.setOrientation(LinearLayout.HORIZONTAL);
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        lp.topMargin = dp(6); lp.bottomMargin = dp(6);
        r.setLayoutParams(lp);
        return r;
    }

    private Button baseButton(String text, View.OnClickListener l) {
        Button b = new Button(this);
        b.setText(text); b.setAllCaps(false); b.setTextSize(13); b.setOnClickListener(l);
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(0, dp(44), 1f);
        lp.setMargins(dp(4), 0, dp(4), 0);
        b.setLayoutParams(lp);
        return b;
    }

    private Button primary(String text, View.OnClickListener l) {
        Button b = baseButton(text, l);
        b.setBackgroundTintList(android.content.res.ColorStateList.valueOf(Color.rgb(56, 189, 248)));
        b.setTextColor(Color.rgb(8, 15, 30));
        return b;
    }

    private Button secondary(String text, View.OnClickListener l) {
        Button b = baseButton(text, l);
        b.setBackgroundTintList(android.content.res.ColorStateList.valueOf(Color.rgb(30, 41, 59)));
        b.setTextColor(Color.rgb(229, 231, 235));
        return b;
    }

    private Button danger(String text, View.OnClickListener l) {
        Button b = baseButton(text, l);
        b.setBackgroundTintList(android.content.res.ColorStateList.valueOf(Color.rgb(127, 29, 29)));
        b.setTextColor(Color.rgb(254, 226, 226));
        return b;
    }

    private double lat() {
        try { return Double.parseDouble(latInput.getText().toString().trim()); } catch (Exception e) { return Double.NaN; }
    }
    private double lng() {
        try { return Double.parseDouble(lngInput.getText().toString().trim()); } catch (Exception e) { return Double.NaN; }
    }

    private void loadTarget() {
        latInput.setText(String.format(Locale.US, "%.6f", store.lat()));
        lngInput.setText(String.format(Locale.US, "%.6f", store.lng()));
    }

    private void loadRoute() {
        route.clear();
        String json = store.route();
        try {
            org.json.JSONArray arr = new org.json.JSONArray(json);
            for (int i = 0; i < arr.length(); i++) {
                org.json.JSONObject o = arr.getJSONObject(i);
                route.add(new double[] { o.getDouble("lat"), o.getDouble("lng") });
            }
        } catch (Exception ignored) {}
        updateRouteInfo();
    }

    private void saveRoute() {
        org.json.JSONArray arr = new org.json.JSONArray();
        try {
            for (double[] p : route) {
                org.json.JSONObject o = new org.json.JSONObject();
                o.put("lat", p[0]); o.put("lng", p[1]);
                arr.put(o);
            }
        } catch (Exception ignored) {}
        store.setRoute(arr.toString());
        updateRouteInfo();
    }

    private void updateRouteInfo() {
        routeInfo.setText(route.size() + " 个路线点" + (route.size() > 0 ? " · 第 1 点 " + String.format(Locale.US, "%.5f, %.5f", route.get(0)[0], route.get(0)[1]) : ""));
    }

    private void addRoutePoint() {
        double la = lat(), ln = lng();
        if (!valid(la, ln)) { toast("坐标无效"); return; }
        route.add(new double[] { la, ln });
        saveRoute();
        toast("已添加路线点 #" + route.size());
    }

    private static boolean valid(double la, double ln) {
        return !Double.isNaN(la) && !Double.isNaN(ln) && la >= -90 && la <= 90 && ln >= -180 && ln <= 180;
    }

    private void startSimulation() {
        double la = lat(), ln = lng();
        if (!valid(la, ln)) { toast("请输入合法经纬度"); return; }
        if (!MockStatus.isMockApp(this, getPackageName())) {
            statusText.setText("尚未设为模拟位置信息应用。\n当前：" + MockStatus.describe(this) + "\n" + MockStatus.locationProviderHint());
        }
        Intent svc = MockLocationService.startIntent(this, la, ln, altInput.getText().toString());
        if (Build.VERSION.SDK_INT >= 26) startForegroundService(svc); else startService(svc);
        store.setTarget(la, ln);
        refreshStatus();
        toast("已发送模拟位置");
    }

    private void stopSimulation() {
        startService(MockLocationService.stopIntent(this));
        store.setRunning(false);
        refreshStatus();
        toast("已停止模拟");
    }

    private void saveFavorite() {
        double la = lat(), ln = lng();
        if (!valid(la, ln)) { toast("坐标无效"); return; }
        try {
            org.json.JSONArray arr = new org.json.JSONArray(store.favorites());
            org.json.JSONObject o = new org.json.JSONObject();
            o.put("lat", la); o.put("lng", ln);
            arr.put(o);
            store.setFavorites(arr.toString());
            toast("已保存收藏（共 " + arr.length() + " 个）");
        } catch (Exception e) { toast("保存失败"); }
    }

    private void startRoute() {
        if (route.size() < 2) { toast("至少需要 2 个路线点"); return; }
        new Thread(() -> {
            for (int i = 0; i < route.size(); i++) {
                double[] p = route.get(i);
                Intent svc = MockLocationService.startIntent(this, p[0], p[1], null);
                if (Build.VERSION.SDK_INT >= 26) startForegroundService(svc); else startService(svc);
                try { Thread.sleep(2000L); } catch (InterruptedException e) { break; }
            }
        }).start();
        toast("路线回放中（每点 2 秒）");
    }

    private void refreshStatus() {
        String running = store.running() ? "模拟运行中" : "未运行";
        statusText.setText(running + "\n" + MockStatus.describe(this) + "\n" + MockStatus.locationProviderHint());
    }

    private void toast(String s) { Toast.makeText(this, s, Toast.LENGTH_SHORT).show(); }

    static void openDeveloperOptions(Activity activity, String ignored) {
        try {
            activity.startActivity(new Intent(Settings.ACTION_APPLICATION_DEVELOPMENT_SETTINGS));
        } catch (Exception e) {
            try { activity.startActivity(new Intent(Settings.ACTION_DEVICE_INFO_SETTINGS)); } catch (Exception ignored2) {}
        }
    }

    static void openAppDetail(Activity activity) {
        try {
            Intent i = new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:" + activity.getPackageName()));
            activity.startActivity(i);
        } catch (Exception ignored) {}
    }
}
