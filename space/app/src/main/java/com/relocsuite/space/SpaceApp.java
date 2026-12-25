package com.relocsuite.space;

import android.app.Application;
import android.content.Context;

import com.fvbox.lib.FCore;

/** Initializes the SpaceCore container engine. See SpaceCore SDK integration guide. */
public final class SpaceApp extends Application {
    @Override protected void attachBaseContext(Context base) {
        super.attachBaseContext(base);
        FCore.get().init(this, true);
        FCore.get().setAllowSystemInteraction(true);
        FCore.get().setAutoPreloadApplication(true);
    }
}
