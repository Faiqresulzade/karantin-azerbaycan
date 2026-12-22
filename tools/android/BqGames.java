// Karantin Azərbaycan - liderlər cədvəli (Google Play Games v2). Yalnız ci/services.id-də games_app_id olanda layihəyə qatılır.
package com.bakuquarantine.services;

import android.app.Activity;
import com.google.android.gms.games.GamesSignInClient;
import com.google.android.gms.games.PlayGames;
import com.google.android.gms.games.PlayGamesSdk;
import com.unity3d.player.UnityPlayer;

public final class BqGames {
    private static volatile boolean signed;

    private BqGames() { }

    /** Play Games hesabı ilə səssiz giriş (v2 özü edir); giriş olmasa göndərmə susur, ShowBoards giriş istəyir. */
    public static void init(Activity act) {
        act.runOnUiThread(() -> {
            PlayGamesSdk.initialize(act.getApplicationContext());
            GamesSignInClient c = PlayGames.getGamesSignInClient(act);
            c.isAuthenticated().addOnCompleteListener(t -> {
                signed = t.isSuccessful() && t.getResult().isAuthenticated();
                if (signed) UnityPlayer.UnitySendMessage("BqServices", "OnBoards", "");      // gözləyən nəticələr göndərilsin
            });
        });
    }

    /** map - xəritənin açarı; cədvəlin ID-si resursdadır (bq_board_...). */
    public static void submit(Activity act, String map, long score) {
        int id = act.getResources().getIdentifier("bq_board_" + map, "string", act.getPackageName());
        if (signed && id != 0) PlayGames.getLeaderboardsClient(act).submitScore(act.getString(id), score);
    }

    /** Cədvəlləri açır; giriş edilməyibsə əvvəl giriş istəyir. */
    public static void show(Activity act) {
        act.runOnUiThread(() -> {
            if (signed) { open(act); return; }
            PlayGames.getGamesSignInClient(act).signIn().addOnCompleteListener(t -> {
                signed = t.isSuccessful() && t.getResult().isAuthenticated();
                if (signed) open(act);
            });
        });
    }

    private static void open(Activity act) {
        PlayGames.getLeaderboardsClient(act).getAllLeaderboardsIntent().addOnSuccessListener(i -> act.startActivityForResult(i, 9004));
    }
}
