// Karantin Azərbaycan - analitika və çökmə hesabatları (Firebase). Yalnız google-services.json olanda layihəyə qatılır.
package com.bakuquarantine.services;

import android.app.Activity;
import android.os.Bundle;
import com.google.firebase.FirebaseApp;
import com.google.firebase.analytics.FirebaseAnalytics;
import com.google.firebase.crashlytics.FirebaseCrashlytics;
import java.util.ArrayList;

public final class BqFirebase {
    private static FirebaseAnalytics analytics;

    private BqFirebase() { }

    public static boolean init(Activity act, boolean collect) {
        if (FirebaseApp.initializeApp(act.getApplicationContext()) == null && FirebaseApp.getApps(act).isEmpty()) return false;
        analytics = FirebaseAnalytics.getInstance(act.getApplicationContext());
        collect(collect);
        return true;
    }

    public static void collect(boolean on) {
        if (analytics == null) return;
        analytics.setAnalyticsCollectionEnabled(on);
        FirebaseCrashlytics.getInstance().setCrashlyticsCollectionEnabled(on);
    }

    /** Parametrlər "ad=dəyər" sətirləridir; tam ədədlər rəqəm kimi göndərilir. */
    public static void event(String name, String[] params) {
        if (analytics == null) return;
        Bundle b = new Bundle();
        for (String p : params) {
            int k = p.indexOf('=');
            if (k <= 0) continue;
            String key = p.substring(0, k), value = p.substring(k + 1);
            try { b.putLong(key, Long.parseLong(value)); } catch (NumberFormatException e) { b.putString(key, value); }
        }
        analytics.logEvent(name, b);
    }

    /** C# istisnası: stack sətirləri Crashlytics-də ayrıca çərçivə kimi görünsün. */
    public static void exception(String message, String stack) {
        if (analytics == null) return;
        Throwable t = new Throwable(message);
        ArrayList<StackTraceElement> list = new ArrayList<>();
        for (String line : stack.split("\n")) {
            line = line.trim();
            if (line.isEmpty()) continue;
            int paren = line.indexOf('('), dot = line.lastIndexOf('.', paren < 0 ? line.length() - 1 : paren);
            String cls = dot > 0 ? line.substring(0, dot) : "Unity", method = dot > 0 ? line.substring(dot + 1, paren > dot ? paren : line.length()).trim() : line;
            list.add(new StackTraceElement(cls, method, "cs", -1));
            if (list.size() >= 24) break;
        }
        t.setStackTrace(list.toArray(new StackTraceElement[0]));
        FirebaseCrashlytics.getInstance().recordException(t);
    }
}
