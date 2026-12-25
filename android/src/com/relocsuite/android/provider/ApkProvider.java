package com.relocsuite.android.provider;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;

import java.io.File;
import java.io.FileNotFoundException;

/** Serves the downloaded update APK to the system package installer via a content URI. */
public final class ApkProvider extends ContentProvider {
    public static final String AUTHORITY = "com.relocsuite.android.apkprovider";
    public static final Uri CONTENT_URI = Uri.parse("content://" + AUTHORITY + "/update.apk");

    @Override public boolean onCreate() { return true; }

    private File apkFile() {
        File dir = new File(getContext().getCacheDir(), "update");
        return new File(dir, "RelocSuite-update.apk");
    }

    @Override public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
        File f = apkFile();
        if (!f.exists()) throw new FileNotFoundException("update apk missing");
        return ParcelFileDescriptor.open(f, ParcelFileDescriptor.MODE_READ_ONLY);
    }

    @Override public Cursor query(Uri uri, String[] projection, String selection, String[] selectionArgs, String sortOrder) {
        MatrixCursor c = new MatrixCursor(new String[] { "_display_name", "_size" });
        File f = apkFile();
        c.addRow(new Object[] { "RelocSuite.apk", f.exists() ? f.length() : 0L });
        return c;
    }

    @Override public String getType(Uri uri) { return "application/vnd.android.package-archive"; }

    @Override public Uri insert(Uri uri, ContentValues values) { return null; }

    @Override public int delete(Uri uri, String selection, String[] selectionArgs) { return 0; }

    @Override public int update(Uri uri, ContentValues values, String selection, String[] selectionArgs) { return 0; }
}
