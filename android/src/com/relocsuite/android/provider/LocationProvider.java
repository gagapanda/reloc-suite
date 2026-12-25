package com.relocsuite.android.provider;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.os.Bundle;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;

import com.relocsuite.android.Store;

/**
 * Read-only location state shared with the Xposed module running inside target app processes
 * (for example WeChat inside a virtual machine). Authority: com.relocsuite.android.location
 */
public final class LocationProvider extends ContentProvider {
    public static final String AUTHORITY = "com.relocsuite.android.location";
    public static final Uri CURRENT = Uri.parse("content://" + AUTHORITY + "/current");

    @Override public boolean onCreate() { return true; }

    @Override public Cursor query(Uri uri, String[] projection, String selection, String[] selectionArgs, String sortOrder) {
        if (getContext() == null) return null;
        Store store = new Store(getContext());
        MatrixCursor cursor = new MatrixCursor(new String[] { "lat", "lng", "enabled", "name", "updated" });
        cursor.addRow(new Object[] {
                store.lat(),
                store.lng(),
                store.moduleEnabled() ? 1 : 0,
                "定位工作台目标位置",
                System.currentTimeMillis()
        });
        return cursor;
    }

    @Override public String getType(Uri uri) { return "application/json"; }

    /**
     * The Xposed module calls "heartbeat" after each poll so the controller UI can show
     * which target process has actually loaded the module (e.g. com.tencent.mm).
     */
    @Override public Bundle call(String method, String arg, Bundle extras) {
        if ("heartbeat".equals(method) && getContext() != null) {
            new Store(getContext()).setModuleHeartbeat(arg, System.currentTimeMillis());
        }
        return null;
    }

    @Override public Uri insert(Uri uri, ContentValues values) { return null; }

    @Override public int delete(Uri uri, String selection, String[] selectionArgs) { return 0; }

    @Override public int update(Uri uri, ContentValues values, String selection, String[] selectionArgs) { return 0; }
}
