// Karantin Azərbaycan - mükafatlı video reklam (Google AdMob) və razılıq pəncərəsi (UMP). Layihəyə yalnız ci/services.id-də AdMob
// ID-ləri olanda qatılır (Assets/Editor/Setup/AndroidServices.cs). C# tərəfi: Assets/Scripts/Core/Services.cs.
package com.bakuquarantine.services;

import android.app.Activity;
import android.os.Handler;
import android.os.Looper;
import com.google.android.gms.ads.AdError;
import com.google.android.gms.ads.AdRequest;
import com.google.android.gms.ads.FullScreenContentCallback;
import com.google.android.gms.ads.LoadAdError;
import com.google.android.gms.ads.MobileAds;
import com.google.android.gms.ads.RequestConfiguration;
import com.google.android.gms.ads.rewarded.RewardedAd;
import com.google.android.gms.ads.rewarded.RewardedAdLoadCallback;
import com.google.android.ump.ConsentInformation;
import com.google.android.ump.ConsentRequestParameters;
import com.google.android.ump.UserMessagingPlatform;
import com.unity3d.player.UnityPlayer;

public final class BqAds {
    private static final String TARGET = "BqServices";                 // C#-dakı obyektin adı
    private static final long LIFE = 55 * 60 * 1000L;                  // yüklənmiş video 1 saatdan sonra açılmır
    private static final Handler MAIN = new Handler(Looper.getMainLooper());
    private static String unit = "";
    private static RewardedAd ad;
    private static boolean loading, started, earned;
    private static int fails;
    private static ConsentInformation consent;

    private BqAds() { }

    /** Razılıq vəziyyətini yoxlayır (tələb olunan ölkədə pəncərə göstərir), sonra videonu yükləməyə başlayır. */
    public static void init(final Activity act, final boolean strict) {
        int id = act.getResources().getIdentifier("bq_admob_rewarded", "string", act.getPackageName());
        unit = id == 0 ? "" : act.getString(id);
        act.runOnUiThread(() -> {
            consent = UserMessagingPlatform.getConsentInformation(act);
            // strict: razılıq tələb edən ölkə - cavab olmadan reklam istənilmir; başqa yerdə UMP xətası (hesabda mesaj qurulmayıb) mane olmur
            consent.requestConsentInfoUpdate(act, new ConsentRequestParameters.Builder().build(),
                () -> UserMessagingPlatform.loadAndShowConsentFormIfRequired(act, error -> { if (!strict || consent.canRequestAds()) start(act); }),
                error -> { if (!strict || consent.canRequestAds()) start(act); });
            if (consent.canRequestAds()) start(act);                    // əvvəlki açılışda verilmiş razılıq
        });
    }

    private static void start(final Activity act) {
        if (started) return;
        started = true;
        MobileAds.setRequestConfiguration(new RequestConfiguration.Builder().setMaxAdContentRating(RequestConfiguration.MAX_AD_CONTENT_RATING_T).build());
        new Thread(() -> MobileAds.initialize(act, status -> act.runOnUiThread(() -> load(act)))).start();
    }

    private static void load(final Activity act) {
        if (loading || ad != null || unit.isEmpty()) return;
        loading = true;
        RewardedAd.load(act, unit, new AdRequest.Builder().build(), new RewardedAdLoadCallback() {
            @Override public void onAdLoaded(RewardedAd loaded) {
                loading = false; fails = 0; ad = loaded;
                send("ready");
                MAIN.postDelayed(() -> { if (ad == loaded) { ad = null; send("gone"); load(act); } }, LIFE);
            }
            @Override public void onAdFailedToLoad(LoadAdError e) {
                loading = false; fails = Math.min(fails + 1, 6);
                MAIN.postDelayed(() -> load(act), 15000L << (fails - 1));               // 15 s, 30 s ... 8 dəq
            }
        });
    }

    public static void show(final Activity act) {
        act.runOnUiThread(() -> {
            final RewardedAd a = ad;
            ad = null; earned = false;
            if (a == null) { send("failed"); load(act); return; }
            a.setFullScreenContentCallback(new FullScreenContentCallback() {
                @Override public void onAdDismissedFullScreenContent() { send(earned ? "reward" : "closed"); load(act); }
                @Override public void onAdFailedToShowFullScreenContent(AdError e) { send("failed"); load(act); }
            });
            a.show(act, item -> earned = true);
        });
    }

    /** Reklam seçimini dəyişmək (Ayarlar). */
    public static void privacy(final Activity act) { act.runOnUiThread(() -> UserMessagingPlatform.showPrivacyOptionsForm(act, e -> { })); }

    private static void send(String s) { UnityPlayer.UnitySendMessage(TARGET, "OnAd", s); }
}
