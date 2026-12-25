package com.relocsuite.android;

import android.Manifest;
import android.app.Activity;
import android.app.AlertDialog;
import android.app.ProgressDialog;
import android.content.Intent;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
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
import com.relocsuite.android.provider.ApkProvider;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.BufferedReader;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.net.HttpURLConnection;
import java.net.URL;
import java.util.Locale;

/** Map-first, light-themed control screen. All views are built with framework widgets (no deps). */
public final class MainActivity extends Activity {
    private static final int REQ_MAP = 100;
    private static final int C_BG = Color.rgb(245, 247, 251);
    private static final int C_WHITE = Color.rgb(255, 255, 255);
    private static final int C_PRIMARY = Color.rgb(47, 124, 246);
    private static final int C_TEXT = Color.rgb(15, 23, 42);
    private static final int C_MUTED = Color.rgb(100, 116, 139);
    private static final int C_LINE = Color.rgb(226, 232, 240);
    private static final int C_GREEN = Color.rgb(22, 163, 74);
    private static final int C_RED = Color.rgb(220, 38, 38);

    private EditText latInput, lngInput, altInput;
    private TextView statusText, moduleStatus;
    private Store store;
    private String pendingApkPath = null;
    private final Handler uiHandler = new Handler(Looper.getMainLooper());
    private final Runnable statusTicker = new Runnable() {
        @Override public void run() {
            refreshStatus();
            uiHandler.postDelayed(this, 2000L);
        }
    };

    @Override protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        store = new Store(this);
        requestLocationPermission();
        buildUi();
        loadTarget();
        refreshStatus();
        uiHandler.post(statusTicker);
        handleIntent(getIntent());
    }

    @Override protected void onResume() {
        super.onResume();
        if (pendingApkPath != null && Build.VERSION.SDK_INT >= 26
                && getPackageManager().canRequestPackageInstalls()) {
            uiHandler.postDelayed(this::installDownloadedApk, 600L);
        }
    }

    @Override protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        handleIntent(intent);
    }

    private void handleIntent(Intent intent) {
        if (intent == null) return;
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

    private GradientDrawable rounded(int color, int radiusDp, int strokeColor) {
        GradientDrawable bg = new GradientDrawable();
        bg.setColor(color);
        bg.setCornerRadius(dp(radiusDp));
        if (strokeColor != 0) bg.setStroke(dp(1), strokeColor);
        return bg;
    }

    private void setStatusBarLight() {
        if (Build.VERSION.SDK_INT >= 23) {
            getWindow().setStatusBarColor(C_BG);
            getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR);
        }
    }

    private void buildUi() {
        setStatusBarLight();
        ScrollView scroll = new ScrollView(this);
        scroll.setBackgroundColor(C_BG);
        scroll.setFillViewport(true);
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setPadding(dp(16), dp(18), dp(16), dp(24));
        scroll.addView(root);
        setContentView(scroll);

        // Header
        LinearLayout header = new LinearLayout(this);
        header.setOrientation(LinearLayout.HORIZONTAL);
        header.setGravity(Gravity.CENTER_VERTICAL);
        LinearLayout titles = new LinearLayout(this);
        titles.setOrientation(LinearLayout.VERTICAL);
        titles.addView(title("定位工作台", 25, C_TEXT));
        titles.addView(body("Reloc Suite · 位置模拟", C_MUTED));
        LinearLayout.LayoutParams tp = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f);
        titles.setLayoutParams(tp);
        header.addView(titles);
        Button updateBtn = pill("检查更新", C_WHITE, C_PRIMARY, C_LINE);
        updateBtn.setLayoutParams(new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, dp(36)));
        updateBtn.setOnClickListener(v -> checkUpdate());
        header.addView(updateBtn);
        root.addView(header, mm(dp(0), dp(12), 0, 0));

        // Big map entry card
        LinearLayout mapCard = new LinearLayout(this);
        mapCard.setOrientation(LinearLayout.HORIZONTAL);
        mapCard.setGravity(Gravity.CENTER_VERTICAL);
        mapCard.setPadding(dp(18), dp(16), dp(18), dp(16));
        mapCard.setBackground(rounded(C_PRIMARY, 18, 0));
        LinearLayout mapTexts = new LinearLayout(this);
        mapTexts.setOrientation(LinearLayout.VERTICAL);
        TextView mt = title("地图选点", 21, Color.WHITE);
        TextView ms = body("高德地图 · 拖动图钉精确定位", Color.rgb(219, 234, 254));
        mapTexts.addView(mt); mapTexts.addView(ms);
        LinearLayout.LayoutParams mp = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f);
        mapTexts.setLayoutParams(mp);
        mapCard.addView(mapTexts);
        Button openMap = pill("进入地图", Color.WHITE, C_PRIMARY, 0);
        openMap.setLayoutParams(new LinearLayout.LayoutParams(dp(104), dp(42)));
        openMap.setOnClickListener(v -> openMapPicker());
        mapCard.addView(openMap);
        mapCard.setOnClickListener(v -> openMapPicker());
        root.addView(mapCard, mm(0, 0, 0, 12));

        // Campus quick cards
        LinearLayout campusRow = new LinearLayout(this);
        campusRow.setOrientation(LinearLayout.HORIZONTAL);
        Button cheng = campusCard("成龙校区", "四川师范大学", 30.568071, 104.199646);
        Button shi = campusCard("狮子山校区", "四川师范大学", 30.612683, 104.120209);
        LinearLayout.LayoutParams lp1 = new LinearLayout.LayoutParams(0, dp(66), 1f);
        lp1.setMargins(0, 0, dp(6), 0);
        LinearLayout.LayoutParams lp2 = new LinearLayout.LayoutParams(0, dp(66), 1f);
        lp2.setMargins(dp(6), 0, 0, 0);
        campusRow.addView(cheng, lp1); campusRow.addView(shi, lp2);
        root.addView(campusRow, mm(0, 0, 0, 12));

        // Coordinates card
        LinearLayout coordCard = card();
        coordCard.addView(title("目标坐标（WGS-84）", 16, C_TEXT));
        coordCard.addView(spacer(8));
        latInput = input("纬度，如 30.568071", "30.568071");
        lngInput = input("经度，如 104.199646", "104.199646");
        altInput = input("海拔（可选）", "");
        coordCard.addView(latInput);
        coordCard.addView(lngInput);
        coordCard.addView(altInput);
        LinearLayout buttons = row();
        buttons.addView(primary("开始模拟", v -> startSimulation()));
        buttons.addView(danger("停止模拟", v -> stopSimulation()));
        coordCard.addView(buttons);
        LinearLayout b2 = row();
        b2.addView(secondary("保存收藏", v -> saveFavorite()));
        b2.addView(secondary("设为模拟位置应用", v -> openDeveloperOptions(this, "mock")));
        b2.addView(secondary("应用信息", v -> openAppDetail(this)));
        coordCard.addView(b2);
        root.addView(coordCard, mm(0, 0, 0, 12));

        // Status + LSPosed / VM module card
        LinearLayout moduleCard = card();
        moduleCard.addView(title("运行状态 / LSPosed 模块", 16, C_TEXT));
        moduleCard.addView(spacer(6));
        statusText = body("", C_TEXT);
        statusText.setLineSpacing(dp(4), 1f);
        moduleCard.addView(statusText);
        moduleCard.addView(spacer(6));
        moduleStatus = body("", C_MUTED);
        moduleStatus.setLineSpacing(dp(3), 1f);
        moduleCard.addView(moduleStatus);
        LinearLayout bm = row();
        bm.addView(secondary("打开 LSPosed", v -> launchPackage("org.lsposed.manager", "LSPosed")));
        bm.addView(secondary("打开微信", v -> launchPackage("com.tencent.mm", "微信")));
        moduleCard.addView(bm);
        root.addView(moduleCard, mm(0, 0, 0, 12));

        // Tips card
        LinearLayout tipCard = card();
        tipCard.addView(title("使用提示", 15, C_TEXT));
        tipCard.addView(spacer(4));
        tipCard.addView(body("1. 光速虚拟机内使用：先在 LSPosed 中启用「定位工作台」模块，并勾选微信等目标应用，然后重启目标应用。\n2. 地图选点后点「确认」即激活模块；模块会在目标应用进程内替换定位，无需在系统里选模拟位置应用。\n3. 普通手机使用：在「开发者选项 → 选择模拟位置信息应用」选择「定位工作台」后开始模拟。\n4. 仅用于自有设备的功能测试与学习。", C_MUTED));
        root.addView(tipCard, mm(0, 0, 0, 0));
    }

    private LinearLayout.LayoutParams mm(int l, int t, int r, int b) {
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        lp.setMargins(l, t, r, b);
        return lp;
    }

    private View spacer(int h) {
        View v = new View(this);
        v.setLayoutParams(new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, dp(h)));
        return v;
    }

    private LinearLayout card() {
        LinearLayout c = new LinearLayout(this);
        c.setOrientation(LinearLayout.VERTICAL);
        c.setPadding(dp(16), dp(14), dp(16), dp(12));
        c.setBackground(rounded(C_WHITE, 16, C_LINE));
        return c;
    }

    private Button campusCard(String name, String sub, double lat, double lng) {
        Button b = new Button(this);
        b.setText(sub + "\n" + name);
        b.setAllCaps(false);
        b.setTextSize(14);
        b.setTextColor(C_PRIMARY);
        b.setBackground(rounded(C_WHITE, 16, C_LINE));
        b.setPadding(dp(10), dp(6), dp(10), dp(6));
        b.setOnClickListener(v -> {
            latInput.setText(String.format(Locale.US, "%.6f", lat));
            lngInput.setText(String.format(Locale.US, "%.6f", lng));
            toast("已选择：" + sub + name);
        });
        return b;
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

    private EditText input(String hint, String def) {
        EditText e = new EditText(this);
        e.setHint(hint); e.setText(def);
        e.setTextColor(C_TEXT); e.setHintTextColor(Color.rgb(148, 163, 184));
        e.setInputType(InputType.TYPE_CLASS_NUMBER | InputType.TYPE_NUMBER_FLAG_DECIMAL | InputType.TYPE_NUMBER_FLAG_SIGNED);
        e.setTextSize(15);
        e.setBackground(rounded(Color.rgb(248, 250, 252), 10, C_LINE));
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
        lp.topMargin = dp(4); lp.bottomMargin = dp(4);
        r.setLayoutParams(lp);
        return r;
    }

    private Button baseButton(String text, View.OnClickListener l) {
        Button b = new Button(this);
        b.setText(text); b.setAllCaps(false); b.setTextSize(13); b.setOnClickListener(l);
        b.setIncludeFontPadding(false);
        b.setPadding(dp(6), 0, dp(6), 0);
        b.setStateListAnimator(null);
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(0, dp(44), 1f);
        lp.setMargins(dp(4), 0, dp(4), 0);
        b.setLayoutParams(lp);
        return b;
    }

    private Button pill(String text, int bg, int fg, int stroke) {
        Button b = new Button(this);
        b.setText(text); b.setAllCaps(false); b.setTextSize(13);
        b.setTextColor(fg);
        b.setBackground(rounded(bg, 18, stroke));
        b.setPadding(dp(12), 0, dp(12), 0);
        b.setIncludeFontPadding(false);
        b.setStateListAnimator(null);
        return b;
    }

    private Button primary(String text, View.OnClickListener l) {
        Button b = baseButton(text, l);
        b.setBackground(rounded(C_PRIMARY, 12, 0));
        b.setTextColor(Color.WHITE);
        return b;
    }

    private Button secondary(String text, View.OnClickListener l) {
        Button b = baseButton(text, l);
        b.setBackground(rounded(Color.rgb(241, 245, 249), 12, 0));
        b.setTextColor(Color.rgb(51, 65, 85));
        return b;
    }

    private Button danger(String text, View.OnClickListener l) {
        Button b = baseButton(text, l);
        b.setBackground(rounded(Color.rgb(254, 226, 226), 12, 0));
        b.setTextColor(C_RED);
        return b;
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
                toast("已选中" + (name == null || name.isEmpty() ? "" : "：" + name) + "，开始模拟");
                startSimulation();
            }
        }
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
        store.setModuleEnabled(true);
        refreshStatus();
        toast("已发送模拟位置");
    }

    private void stopSimulation() {
        startService(MockLocationService.stopIntent(this));
        store.setRunning(false);
        store.setModuleEnabled(false);
        refreshStatus();
        toast("已停止模拟");
    }

    private void saveFavorite() {
        double la = lat(), ln = lng();
        if (!valid(la, ln)) { toast("坐标无效"); return; }
        try {
            JSONArray arr = new JSONArray(store.favorites());
            JSONObject o = new JSONObject();
            o.put("lat", la); o.put("lng", ln);
            arr.put(o);
            store.setFavorites(arr.toString());
            toast("已保存收藏（共 " + arr.length() + " 个）");
        } catch (Exception e) { toast("保存失败"); }
    }

    private void refreshStatus() {
        String running = store.running() ? "模拟运行中" : "未运行";
        String module = store.moduleEnabled() ? "模块已激活" : "模块未激活";
        statusText.setText(running + " · " + module + "\n" + MockStatus.describe(this) + "\n" + MockStatus.locationProviderHint());
        if (moduleStatus != null) {
            long hb = store.lastHeartbeatTime();
            long ago = System.currentTimeMillis() - hb;
            if (hb > 0 && ago < 5000) {
                moduleStatus.setText("模块已接入：" + store.lastHeartbeatPackage() + "（" + Math.max(0, ago / 1000) + " 秒前）\n目标应用已加载定位 hook，当前坐标会持续生效。");
                moduleStatus.setTextColor(C_GREEN);
            } else if (store.moduleEnabled()) {
                moduleStatus.setText("模块已开启，但目标应用还没有加载模块。\n请确认：LSPosed 已启用「定位工作台」→ 作用域勾选微信 → 强制停止并重新打开微信。");
                moduleStatus.setTextColor(C_MUTED);
            } else {
                moduleStatus.setText("模块未开启。到地图选点后点「确认」即可开启；普通手机模式则需要把本应用设为模拟位置信息应用。");
                moduleStatus.setTextColor(C_MUTED);
            }
        }
    }

    private void launchPackage(String pkg, String label) {
        try {
            Intent i = getPackageManager().getLaunchIntentForPackage(pkg);
            if (i != null) { startActivity(i); return; }
        } catch (Exception ignored) {}
        toast("未找到或无法打开" + label + "（是否装在当前虚拟机里？）");
    }

    private String versionName() {
        try {
            PackageInfo pi = getPackageManager().getPackageInfo(getPackageName(), 0);
            return pi.versionName == null ? "0" : pi.versionName;
        } catch (Exception e) { return "0"; }
    }

    private static int compareVersion(String a, String b) {
        String[] pa = a.replaceFirst("^v", "").split("[.-]");
        String[] pb = b.replaceFirst("^v", "").split("[.-]");
        int n = Math.max(pa.length, pb.length);
        for (int i = 0; i < n; i++) {
            int va = 0, vb = 0;
            try { va = i < pa.length ? Integer.parseInt(pa[i]) : 0; } catch (Exception ignored) {}
            try { vb = i < pb.length ? Integer.parseInt(pb[i]) : 0; } catch (Exception ignored) {}
            if (va != vb) return va > vb ? 1 : -1;
        }
        return 0;
    }

    /** Checks the latest GitHub release and offers the APK download when a newer version exists. */
    private void checkUpdate() {
        toast("正在检查更新…");
        new Thread(() -> {
            try {
                URL u = new URL("https://api.github.com/repos/gagapanda/reloc-suite/releases/latest");
                HttpURLConnection c = (HttpURLConnection) u.openConnection();
                c.setConnectTimeout(10000);
                c.setReadTimeout(10000);
                c.setRequestProperty("User-Agent", "RelocSuite-Android");
                if (c.getResponseCode() != 200) throw new RuntimeException("HTTP " + c.getResponseCode());
                StringBuilder sb = new StringBuilder();
                try (BufferedReader br = new BufferedReader(new InputStreamReader(c.getInputStream(), "UTF-8"))) {
                    String line;
                    while ((line = br.readLine()) != null) sb.append(line);
                }
                JSONObject root = new JSONObject(sb.toString());
                String tag = root.optString("tag_name", "");
                String notes = root.optString("body", "");
                String apkUrl = "";
                JSONArray assets = root.optJSONArray("assets");
                if (assets != null) {
                    for (int i = 0; i < assets.length(); i++) {
                        JSONObject a = assets.getJSONObject(i);
                        String assetName = a.optString("name", "");
                        String lower = assetName.toLowerCase();
                        if (lower.endsWith(".apk") && !lower.contains("relocspace")
                                && (lower.equals("relocsuite.apk") || apkUrl.isEmpty())) {
                            apkUrl = a.optString("browser_download_url", "");
                        }
                    }
                }
                String finalTag = tag, finalNotes = notes, finalUrl = apkUrl;
                runOnUiThread(() -> showUpdateResult(finalTag, finalNotes, finalUrl));
            } catch (Exception e) {
                runOnUiThread(() -> toast("检查更新失败：" + e.getMessage()));
            }
        }).start();
    }

    private void showUpdateResult(String tag, String notes, String apkUrl) {
        String current = versionName();
        if (tag.isEmpty() || compareVersion(tag, current) <= 0) {
            toast("当前已是最新版本 v" + current);
            return;
        }
        String msg = notes.trim();
        if (msg.length() > 700) msg = msg.substring(0, 700) + "…";
        if (msg.isEmpty()) msg = "发现新版本，是否下载并安装？";
        AlertDialog.Builder b = new AlertDialog.Builder(this)
                .setTitle("发现新版本 " + tag)
                .setMessage(msg)
                .setNegativeButton("取消", null);
        if (!apkUrl.isEmpty()) {
            b.setPositiveButton("下载并安装", (d, w) -> downloadAndInstall(apkUrl));
        } else {
            b.setPositiveButton("打开发布页", (d, w) -> startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse("https://github.com/gagapanda/reloc-suite/releases/latest"))));
        }
        b.show();
    }

    /** Downloads RelocSuite.apk into the app cache and hands it to the system package installer. */
    private void downloadAndInstall(String apkUrl) {
        final ProgressDialog pd = new ProgressDialog(this);
        pd.setMessage("正在下载更新…");
        pd.setProgressStyle(ProgressDialog.STYLE_HORIZONTAL);
        pd.setMax(100);
        pd.setCancelable(false);
        pd.show();
        new Thread(() -> {
            try {
                File dir = new File(getCacheDir(), "update");
                if (!dir.exists()) dir.mkdirs();
                File out = new File(dir, "RelocSuite-update.apk");
                HttpURLConnection c = (HttpURLConnection) new URL(apkUrl).openConnection();
                c.setInstanceFollowRedirects(true);
                c.setConnectTimeout(15000);
                c.setReadTimeout(30000);
                c.setRequestProperty("User-Agent", "RelocSuite-Android");
                int code = c.getResponseCode();
                if (code != 200) throw new RuntimeException("HTTP " + code);
                long total = c.getContentLengthLong();
                int lastPct = -1;
                try (InputStream in = c.getInputStream(); FileOutputStream fos = new FileOutputStream(out)) {
                    byte[] buf = new byte[16384];
                    long read = 0;
                    int n;
                    while ((n = in.read(buf)) > 0) {
                        fos.write(buf, 0, n);
                        read += n;
                        if (total > 0) {
                            int pct = (int) (read * 100 / total);
                            if (pct != lastPct) {
                                lastPct = pct;
                                final int fp = pct;
                                uiHandler.post(() -> { try { pd.setProgress(fp); } catch (Throwable ignored) {} });
                            }
                        }
                    }
                }
                if (out.length() < 100000) throw new RuntimeException("下载文件不完整");
                runOnUiThread(() -> {
                    try { pd.dismiss(); } catch (Throwable ignored) {}
                    pendingApkPath = out.getAbsolutePath();
                    installDownloadedApk();
                });
            } catch (Exception e) {
                runOnUiThread(() -> {
                    try { pd.dismiss(); } catch (Throwable ignored) {}
                    toast("下载失败：" + e.getMessage());
                });
            }
        }, "reloc-update").start();
    }

    private void installDownloadedApk() {
        if (pendingApkPath == null || !new File(pendingApkPath).exists()) {
            toast("更新包不存在，请重新检查更新");
            return;
        }
        if (Build.VERSION.SDK_INT >= 26 && !getPackageManager().canRequestPackageInstalls()) {
            toast("请允许「定位工作台」安装未知应用，然后返回继续安装");
            try {
                startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                        Uri.parse("package:" + getPackageName())));
            } catch (Exception ignored) {}
            return;
        }
        try {
            Intent i = new Intent(Intent.ACTION_VIEW);
            i.setDataAndType(ApkProvider.CONTENT_URI, "application/vnd.android.package-archive");
            i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK);
            startActivity(i);
            pendingApkPath = null;
        } catch (Exception e) {
            toast("拉起安装失败：" + e.getMessage());
        }
    }

    private void toast(String s) { Toast.makeText(this, s, Toast.LENGTH_SHORT).show(); }

    @Override protected void onDestroy() {
        uiHandler.removeCallbacks(statusTicker);
        super.onDestroy();
    }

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
