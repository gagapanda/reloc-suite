package com.relocsuite.space;

import android.app.Activity;
import android.app.AlertDialog;
import android.app.ProgressDialog;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageInfo;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.provider.Settings;
import android.view.View;
import android.view.ViewGroup;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;

import com.fvbox.lib.FCore;
import com.fvbox.lib.common.location.FLocation;
import com.fvbox.lib.common.pm.InstallResult;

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
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/**
 * One-APK prototype: run WeChat inside the SpaceCore container and apply the selected
 * coordinates at the container level (no LSPosed/root required).
 */
public final class MainActivity extends Activity {
    private static final int REQ_MAP = 100;
    private static final int REQ_APK = 101;
    private static final String WECHAT_PKG = "com.tencent.mm";

    private static final int C_BG = Color.rgb(245, 247, 251);
    private static final int C_WHITE = Color.WHITE;
    private static final int C_PRIMARY = Color.rgb(47, 124, 246);
    private static final int C_TEXT = Color.rgb(15, 23, 42);
    private static final int C_MUTED = Color.rgb(100, 116, 139);
    private static final int C_GREEN = Color.rgb(22, 163, 74);
    private static final int C_RED = Color.rgb(220, 38, 38);
    private static final int C_LINE = Color.rgb(226, 232, 240);

    private SharedPreferences prefs;
    private TextView installStatus, locationStatus, hintStatus;
    private double lat = 30.568071;
    private double lng = 104.199646;
    private String placeName = "四川师范大学成龙校区";
    private String pendingApkPath = null;
    private final Handler uiHandler = new Handler(Looper.getMainLooper());

    @Override protected void onResume() {
        super.onResume();
        if (pendingApkPath != null && Build.VERSION.SDK_INT >= 26
                && getPackageManager().canRequestPackageInstalls()) {
            uiHandler.postDelayed(this::installDownloadedApk, 600L);
        }
    }

    @Override protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        prefs = getSharedPreferences("reloc_space", MODE_PRIVATE);
        lat = Double.parseDouble(prefs.getString("lat", "30.568071"));
        lng = Double.parseDouble(prefs.getString("lng", "104.199646"));
        placeName = prefs.getString("name", "四川师范大学成龙校区");
        buildUi();
        refreshUi();
    }

    private int dp(int v) { return Math.round(v * getResources().getDisplayMetrics().density); }

    private GradientDrawable rounded(int color, int radiusDp, int strokeColor) {
        GradientDrawable bg = new GradientDrawable();
        bg.setColor(color);
        bg.setCornerRadius(dp(radiusDp));
        if (strokeColor != 0) bg.setStroke(dp(1), strokeColor);
        return bg;
    }

    private void buildUi() {
        if (android.os.Build.VERSION.SDK_INT >= 23) {
            getWindow().setStatusBarColor(C_BG);
            getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR);
        }
        ScrollView scroll = new ScrollView(this);
        scroll.setBackgroundColor(C_BG);
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setPadding(dp(16), dp(18), dp(16), dp(24));
        scroll.addView(root);
        setContentView(scroll);

        TextView title = new TextView(this);
        title.setText("Reloc 空间");
        title.setTextSize(25);
        title.setTypeface(Typeface.DEFAULT_BOLD);
        title.setTextColor(C_TEXT);
        root.addView(title);

        TextView sub = new TextView(this);
        sub.setText("内置微信虚拟定位环境 · 不需要 LSPosed / Root");
        sub.setTextSize(14);
        sub.setTextColor(C_MUTED);
        root.addView(sub);
        root.addView(spacer(dp(14)));

        // 1. Import WeChat
        LinearLayout c1 = card();
        c1.addView(cardTitle("1. 导入微信到虚拟空间"));
        installStatus = new TextView(this);
        installStatus.setTextSize(14);
        installStatus.setTextColor(C_MUTED);
        installStatus.setLineSpacing(dp(3), 1f);
        c1.addView(installStatus);
        c1.addView(spacer(dp(8)));
        LinearLayout row1 = row();
        row1.addView(primary("从本机克隆微信", v -> cloneWeChat()));
        row1.addView(secondary("选择微信 APK", v -> pickApk()));
        c1.addView(row1);
        root.addView(c1, margins(dp(12)));

        // 2. Location
        LinearLayout c2 = card();
        c2.addView(cardTitle("2. 选择虚拟位置"));
        locationStatus = new TextView(this);
        locationStatus.setTextSize(15);
        locationStatus.setTextColor(C_PRIMARY);
        locationStatus.setTypeface(Typeface.DEFAULT_BOLD);
        c2.addView(locationStatus);
        c2.addView(spacer(dp(8)));
        LinearLayout row2 = row();
        row2.addView(primary("地图选点", v -> openMapPicker()));
        row2.addView(secondary("成龙校区", v -> setLocation(30.568071, 104.199646, "四川师范大学成龙校区")));
        row2.addView(secondary("狮子山校区", v -> setLocation(30.612683, 104.120209, "四川师范大学狮子山校区")));
        c2.addView(row2);
        root.addView(c2, margins(dp(12)));

        // 3. Launch
        LinearLayout c3 = card();
        c3.addView(cardTitle("3. 设置位置并打开微信"));
        hintStatus = new TextView(this);
        hintStatus.setTextSize(14);
        hintStatus.setTextColor(C_MUTED);
        hintStatus.setLineSpacing(dp(3), 1f);
        c3.addView(hintStatus);
        c3.addView(spacer(dp(8)));
        LinearLayout row3 = row();
        row3.addView(primary("设置位置并打开微信", v -> applyAndLaunch()));
        row3.addView(secondary("仅设置位置", v -> applyLocationOnly()));
        c3.addView(row3);
        root.addView(c3, margins(dp(12)));

        LinearLayout c4 = card();
        c4.addView(cardTitle("应用更新"));
        LinearLayout row4 = row();
        row4.addView(primary("检查更新", v -> checkUpdate()));
        c4.addView(row4);
        root.addView(c4, margins(dp(12)));

        TextView tips = new TextView(this);
        tips.setText("说明：\n" +
                "• 微信运行在本应用内置的容器里，导入后第一次需要像新手机一样登录微信。\n" +
                "• 位置通过 SpaceCore 的虚拟定位接口写入容器，微信进程看到的定位来自容器，不依赖系统模拟位置开关。\n" +
                "• 需先在本机安装微信才能克隆；也可以手动选择微信 APK。\n" +
                "• 微信版本更新或安全策略可能导致容器内无法登录/闪退，需要按实际机型验证。");
        tips.setTextSize(13);
        tips.setTextColor(C_MUTED);
        tips.setLineSpacing(dp(3), 1f);
        root.addView(tips);
    }

    private TextView cardTitle(String text) {
        TextView tv = new TextView(this);
        tv.setText(text);
        tv.setTextSize(16);
        tv.setTypeface(Typeface.DEFAULT_BOLD);
        tv.setTextColor(C_TEXT);
        return tv;
    }

    private LinearLayout card() {
        LinearLayout c = new LinearLayout(this);
        c.setOrientation(LinearLayout.VERTICAL);
        c.setPadding(dp(16), dp(14), dp(16), dp(12));
        c.setBackground(rounded(C_WHITE, 16, C_LINE));
        return c;
    }

    private LinearLayout row() {
        LinearLayout r = new LinearLayout(this);
        r.setOrientation(LinearLayout.HORIZONTAL);
        return r;
    }

    private LinearLayout.LayoutParams margins(int bottom) {
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        lp.setMargins(0, 0, 0, bottom);
        return lp;
    }

    private View spacer(int h) {
        View v = new View(this);
        v.setLayoutParams(new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, h));
        return v;
    }

    private Button base(String text, int bg, int fg, View.OnClickListener l) {
        Button b = new Button(this);
        b.setText(text);
        b.setAllCaps(false);
        b.setTextSize(13);
        b.setTextColor(fg);
        b.setBackground(rounded(bg, 12, 0));
        b.setPadding(dp(6), 0, dp(6), 0);
        b.setIncludeFontPadding(false);
        b.setStateListAnimator(null);
        b.setOnClickListener(l);
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(0, dp(44), 1f);
        lp.setMargins(dp(4), 0, dp(4), 0);
        b.setLayoutParams(lp);
        return b;
    }

    private Button primary(String text, View.OnClickListener l) { return base(text, C_PRIMARY, Color.WHITE, l); }
    private Button secondary(String text, View.OnClickListener l) { return base(text, Color.rgb(241, 245, 249), Color.rgb(51, 65, 85), l); }

    private boolean isWeChatInstalledInBox() {
        try { return FCore.get().isInstalled(WECHAT_PKG, 0); } catch (Throwable t) { return false; }
    }

    private boolean isWeChatInstalledOnHost() {
        try { getPackageManager().getPackageInfo(WECHAT_PKG, 0); return true; } catch (Throwable t) { return false; }
    }

    private void refreshUi() {
        boolean inBox = isWeChatInstalledInBox();
        boolean onHost = isWeChatInstalledOnHost();
        installStatus.setText("虚拟空间里微信：" + (inBox ? "已导入" : "未导入") +
                "\n本机微信：" + (onHost ? "已安装（可克隆）" : "未检测到，可用 APK 导入"));
        installStatus.setTextColor(inBox ? C_GREEN : C_MUTED);
        locationStatus.setText(String.format(Locale.US, "%s\n%.6f, %.6f  (WGS-84)", placeName, lat, lng));
        hintStatus.setText("导入微信并在本页设置位置后，点下面按钮会自动把位置写进容器并启动微信。");
    }

    private void toast(String s) { Toast.makeText(this, s, Toast.LENGTH_SHORT).show(); }

    private void cloneWeChat() {
        if (!isWeChatInstalledOnHost()) { toast("本机没有安装微信，请用「选择微信 APK」"); return; }
        installStatus.setText("正在把本机微信克隆进虚拟空间…");
        new Thread(() -> {
            String msg;
            try {
                InstallResult r = FCore.get().installPackageAsUser(WECHAT_PKG, 0);
                msg = r != null && r.getSuccess() ? "微信已导入虚拟空间" : "导入失败：" + (r == null ? "空结果" : r.getMsg());
            } catch (Throwable t) {
                msg = "导入异常：" + t;
            }
            final String fmsg = msg;
            runOnUiThread(() -> { toast(fmsg); refreshUi(); });
        }, "reloc-clone").start();
    }

    private void pickApk() {
        Intent i = new Intent(Intent.ACTION_OPEN_DOCUMENT);
        i.addCategory(Intent.CATEGORY_OPENABLE);
        i.setType("*/*");
        i.putExtra(Intent.EXTRA_MIME_TYPES, new String[] { "application/vnd.android.package-archive", "application/octet-stream" });
        try { startActivityForResult(i, REQ_APK); } catch (Throwable t) { toast("无法打开文件选择器：" + t); }
    }

    private void installFromApk(Uri uri) {
        installStatus.setText("正在导入微信 APK…");
        new Thread(() -> {
            String msg;
            try {
                File apk = new File(getCacheDir(), "wechat-import.apk");
                try (InputStream in = getContentResolver().openInputStream(uri); FileOutputStream out = new FileOutputStream(apk)) {
                    byte[] buf = new byte[8192]; int n;
                    while ((n = in.read(buf)) > 0) out.write(buf, 0, n);
                }
                InstallResult r = FCore.get().installPackageAsUser(apk, 0);
                msg = r != null && r.getSuccess() ? "微信 APK 已导入虚拟空间" : "导入失败：" + (r == null ? "空结果" : r.getMsg());
            } catch (Throwable t) {
                msg = "导入异常：" + t;
            }
            final String fmsg = msg;
            runOnUiThread(() -> { toast(fmsg); refreshUi(); });
        }, "reloc-apk").start();
    }

    private void openMapPicker() {
        startActivityForResult(MapActivity.createIntent(this,
                String.format(Locale.US, "%.6f", lat), String.format(Locale.US, "%.6f", lng), placeName), REQ_MAP);
    }

    private void setLocation(double la, double ln, String name) {
        lat = la; lng = ln; placeName = name;
        prefs.edit().putString("lat", String.valueOf(la)).putString("lng", String.valueOf(ln)).putString("name", name).apply();
        refreshUi();
    }

    private boolean applyLocation() {
        try {
            FLocation loc = new FLocation(lat, lng);
            FCore.get().setGlobalLocation(loc);
            FCore.get().setLocationEnable(0, WECHAT_PKG, true);
            FCore.get().setLocation(0, WECHAT_PKG, loc);
            return true;
        } catch (Throwable t) {
            runOnUiThread(() -> toast("设置虚拟位置失败：" + t));
            return false;
        }
    }

    private void applyLocationOnly() {
        toast("正在写入虚拟位置…");
        new Thread(() -> {
            if (applyLocation()) runOnUiThread(() -> toast("已写入虚拟位置"));
        }, "reloc-apply-location").start();
    }

    private void applyAndLaunch() {
        if (!isWeChatInstalledInBox()) { toast("先把微信导入虚拟空间"); return; }
        toast("正在设置位置并启动微信…");
        new Thread(() -> {
            if (!applyLocation()) return;
            try {
                FCore.get().launchApk(WECHAT_PKG, 0);
            } catch (Throwable t) {
                runOnUiThread(() -> toast("启动微信失败：" + t));
            }
        }, "reloc-apply-launch").start();
    }

    // ---------------------------------------------------------------- in-app update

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

    /** Reads GitHub releases and picks the newest RelocSpace-<version>-poc.apk asset. */
    private void checkUpdate() {
        toast("正在检查更新…");
        new Thread(() -> {
            try {
                HttpURLConnection c = (HttpURLConnection) new URL(
                        "https://api.github.com/repos/gagapanda/reloc-suite/releases?per_page=30").openConnection();
                c.setConnectTimeout(10000);
                c.setReadTimeout(10000);
                c.setRequestProperty("User-Agent", "RelocSpace-Android");
                if (c.getResponseCode() != 200) throw new RuntimeException("HTTP " + c.getResponseCode());
                StringBuilder sb = new StringBuilder();
                try (BufferedReader br = new BufferedReader(new InputStreamReader(c.getInputStream(), "UTF-8"))) {
                    String line;
                    while ((line = br.readLine()) != null) sb.append(line);
                }
                JSONArray releases = new JSONArray(sb.toString());
                Pattern pattern = Pattern.compile("^RelocSpace-([0-9]+(?:\\.[0-9]+)*)(?:-poc)?\\.apk$");
                String bestVersion = null, bestUrl = null, bestNotes = "", bestTag = "";
                String current = versionName();
                for (int r = 0; r < releases.length(); r++) {
                    JSONObject rel = releases.getJSONObject(r);
                    JSONArray assets = rel.optJSONArray("assets");
                    if (assets == null) continue;
                    for (int i = 0; i < assets.length(); i++) {
                        JSONObject a = assets.getJSONObject(i);
                        Matcher m = pattern.matcher(a.optString("name", ""));
                        if (!m.matches()) continue;
                        String ver = m.group(1);
                        if (compareVersion(ver, current) <= 0) continue;
                        if (bestVersion == null || compareVersion(ver, bestVersion) > 0) {
                            bestVersion = ver;
                            bestUrl = a.optString("browser_download_url", "");
                            bestNotes = rel.optString("body", "");
                            bestTag = rel.optString("tag_name", "");
                        }
                    }
                }
                final String fVer = bestVersion, fUrl = bestUrl, fNotes = bestNotes, fTag = bestTag;
                runOnUiThread(() -> {
                    if (fVer == null || fUrl == null || fUrl.isEmpty()) {
                        toast("当前已是最新版本 v" + versionName());
                    } else {
                        showUpdateDialog(fTag, fVer, fNotes, fUrl);
                    }
                });
            } catch (Exception e) {
                runOnUiThread(() -> toast("检查更新失败：" + e.getMessage()));
            }
        }, "relocspace-update-check").start();
    }

    private void showUpdateDialog(String tag, String version, String notes, String url) {
        String msg = notes == null ? "" : notes.trim();
        if (msg.length() > 700) msg = msg.substring(0, 700) + "…";
        if (msg.isEmpty()) msg = "发现新版本 RelocSpace " + version + "，是否下载并安装？";
        new AlertDialog.Builder(this)
                .setTitle("发现新版本 RelocSpace " + version)
                .setMessage(msg)
                .setNegativeButton("取消", null)
                .setPositiveButton("下载并安装", (d, w) -> downloadAndInstall(url))
                .show();
    }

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
                File out = new File(dir, "RelocSpace-update.apk");
                HttpURLConnection c = (HttpURLConnection) new URL(apkUrl).openConnection();
                c.setInstanceFollowRedirects(true);
                c.setConnectTimeout(15000);
                c.setReadTimeout(30000);
                c.setRequestProperty("User-Agent", "RelocSpace-Android");
                if (c.getResponseCode() != 200) throw new RuntimeException("HTTP " + c.getResponseCode());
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
        }, "relocspace-update-dl").start();
    }

    private void installDownloadedApk() {
        if (pendingApkPath == null || !new File(pendingApkPath).exists()) {
            toast("更新包不存在，请重新检查更新");
            return;
        }
        if (Build.VERSION.SDK_INT >= 26 && !getPackageManager().canRequestPackageInstalls()) {
            toast("请允许「Reloc 空间」安装未知应用，然后返回继续安装");
            try {
                startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                        Uri.parse("package:" + getPackageName())));
            } catch (Exception ignored) {}
            return;
        }
        try {
            Intent i = new Intent(Intent.ACTION_VIEW);
            i.setDataAndType(SpaceApkProvider.CONTENT_URI, "application/vnd.android.package-archive");
            i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK);
            startActivity(i);
            pendingApkPath = null;
        } catch (Exception e) {
            toast("拉起安装失败：" + e.getMessage());
        }
    }

    @Override protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (resultCode != RESULT_OK || data == null) return;
        if (requestCode == REQ_MAP) {
            String a = data.getStringExtra(MapActivity.RESULT_LAT);
            String b = data.getStringExtra(MapActivity.RESULT_LNG);
            String name = data.getStringExtra(MapActivity.RESULT_NAME);
            if (a != null && b != null) {
                setLocation(Double.parseDouble(a), Double.parseDouble(b), name == null ? "地图选点" : name);
                toast("已选择位置：" + placeName);
            }
        } else if (requestCode == REQ_APK) {
            installFromApk(data.getData());
        }
    }
}
