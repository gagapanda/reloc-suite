package com.relocsuite.android;

import android.annotation.SuppressLint;
import android.app.Activity;
import android.content.Intent;
import android.os.Build;
import android.os.Bundle;
import android.view.View;
import android.webkit.JavascriptInterface;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;

/** Full-screen AMap (GCJ-02) tile picker powered by a bundled Leaflet page. */
public final class MapActivity extends Activity {
    public static final String EXTRA_LAT = "lat";
    public static final String EXTRA_LNG = "lng";
    public static final String EXTRA_NAME = "name";
    public static final String RESULT_LAT = "result_lat";
    public static final String RESULT_LNG = "result_lng";
    public static final String RESULT_NAME = "result_name";

    private WebView webView;

    @SuppressLint("SetJavaScriptEnabled")
    @Override protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        webView = new WebView(this);
        webView.setBackgroundColor(0xFF0B1220);
        WebSettings s = webView.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setAllowFileAccess(true);
        s.setAllowContentAccess(true);
        s.setCacheMode(WebSettings.LOAD_DEFAULT);
        webView.setWebViewClient(new WebViewClient());
        webView.addJavascriptInterface(new Bridge(), "AndroidMap");
        setContentView(webView);
        if (Build.VERSION.SDK_INT >= 23) {
            getWindow().setStatusBarColor(0xFFF8FAFC);
            getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR);
        }
        webView.loadUrl("file:///android_asset/map.html");

        String lat = getIntent().getStringExtra(EXTRA_LAT);
        String lng = getIntent().getStringExtra(EXTRA_LNG);
        String name = getIntent().getStringExtra(EXTRA_NAME);
        if (lat != null && lng != null && !lat.isEmpty() && !lng.isEmpty()) {
            final String js = "javascript:window.setInitial && window.setInitial('" + lat + "','" + lng + "','" +
                    (name == null ? "" : name.replace("'", "")) + "')";
            webView.postDelayed(() -> webView.loadUrl(js), 900L);
        }
    }

    @Override public void onBackPressed() {
        finish();
    }

    private final class Bridge {
        @JavascriptInterface
        public void confirm(final String lat, final String lng, final String name) {
            usePoint(lat, lng, name);
        }

        @JavascriptInterface
        public void usePoint(final String lat, final String lng, final String name) {
            runOnUiThread(() -> {
                Intent data = new Intent();
                data.putExtra(RESULT_LAT, lat);
                data.putExtra(RESULT_LNG, lng);
                data.putExtra(RESULT_NAME, name);
                setResult(RESULT_OK, data);
                finish();
            });
        }
    }

    public static Intent createIntent(Activity activity, String lat, String lng, String name) {
        Intent i = new Intent(activity, MapActivity.class);
        if (lat != null) i.putExtra(EXTRA_LAT, lat);
        if (lng != null) i.putExtra(EXTRA_LNG, lng);
        if (name != null) i.putExtra(EXTRA_NAME, name);
        return i;
    }
}
