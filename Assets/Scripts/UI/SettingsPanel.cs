// Baku Quarantine - ayarlar (menyuda və oyundakı fasilədə eyni): tablar - Qrafika / Nəzarət / Səs / Oyun.
// Böyük Qayıdış üslubu: mono "eyebrow", stensil başlıq, seçici (‹ dəyər ›), sürüşgəclər; uzun siyahı sürüşür.
// Kətan hündürlüyə görə miqyaslanır (1080 vahid) - bax LobbyUI / PauseMenu.
using System;
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public static class SettingsPanel
    {
        const float RowW = 1000f, RowStep = 96f;

        public static void Build(Transform parent, Action onBack, bool inGame)
        {
            MenuKit.Eyebrow(parent, "Eyebrow", new Vector2(0, 1), new Vector2(110, -52), 900, Loc.Get(inGame ? "m_paused" : "m_settings_sub"));
            MenuKit.Tri(parent, new Vector2(0, 1), new Vector2(110, -92));
            UiKit.Label(parent, "Title", new Vector2(0, 1), new Vector2(110, -104), new Vector2(1000, 120), UiKit.Up(Loc.Get("settings")), 110, UiKit.Paper, TextAnchor.UpperLeft, false, UiKit.Display);
            MenuKit.Small(parent, "Back", new Vector2(1, 1), new Vector2(-90, -48), new Vector2(250, 70), Loc.Get("m_back"), () => onBack?.Invoke(), 28);

            // sürüşən sahə
            var view = UiKit.Rect(parent, "View", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -330), new Vector2(RowW + 40, 0));
            view.offsetMin = new Vector2(110, 70);
            view.offsetMax = new Vector2(110 + RowW + 40, -330);
            UiKit.Image(view, new Color(0, 0, 0, 0.001f), null, true);
            view.gameObject.AddComponent<RectMask2D>();
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.vertical = true; sr.viewport = view; sr.scrollSensitivity = 30f;
            sr.movementType = ScrollRect.MovementType.Clamped;

            var tabs = new List<MenuEntry>();
            var pages = new List<RectTransform>();
            string[] names = { "m_tab_graphics", "m_tab_controls", "m_tab_audio", "m_tab_game" };
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var page = UiKit.Rect(view, "Page" + i, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
                pages.Add(page);
                var t = MenuKit.Small(parent, "Tab" + i, new Vector2(0, 1), new Vector2(110 + i * 252, -244), new Vector2(240, 66), Loc.Get(names[i]), null, 28);
                t.OnClick = () => Select(idx, tabs, pages, sr);
                tabs.Add(t);
            }

            // ---- Qrafika
            var g = new Rows(pages[0]);
            g.Selector(Loc.Get("quality"), QualityLabel, d =>
            {
                // sıra: Avto -> Low -> Medium -> High -> Ultra
                int max = QualitySettings.names.Length - 1;
                int cur = QualityAutoSelector.IsAuto ? -1 : QualitySettings.GetQualityLevel();
                int nxt = cur + d;
                if (nxt > max) nxt = -1;
                if (nxt < -1) nxt = max;
                QualityAutoSelector.Set(nxt);
            });
            g.Slider(Loc.Get("m_bright"), 0f, 1f, () => GameSettings.Brightness, v => GameSettings.Brightness = v, Pct);
            g.Slider(Loc.Get("m_fov"), 65f, 90f, () => GameSettings.FieldOfView, v => GameSettings.FieldOfView = v, v => Mathf.RoundToInt(v).ToString());
            g.Toggle(Loc.Get("fps"), () => GameSettings.ShowFps, v => GameSettings.ShowFps = v);
            g.Note(Loc.Get("m_quality_note"));

            // ---- Nəzarət
            var c = new Rows(pages[1]);
            c.Slider(Loc.Get("sens"), 0.2f, 4f, () => GameSettings.LookSensitivity, v => GameSettings.LookSensitivity = v, v => v.ToString("0.00"));
            c.Slider(Loc.Get("ads_sens"), 0.2f, 1.5f, () => GameSettings.AdsSensitivity, v => GameSettings.AdsSensitivity = v, v => v.ToString("0.00"));
            c.Selector(Loc.Get("gyro"), GyroLabel, d => GameSettings.Gyro = (GyroMode)(((int)GameSettings.Gyro + d + 3) % 3));
            c.Slider(Loc.Get("m_gyro_sens"), 0.2f, 3f, () => GameSettings.GyroSensitivity, v => GameSettings.GyroSensitivity = v, v => v.ToString("0.00"));
            c.Toggle(Loc.Get("m_invert_y"), () => GameSettings.InvertY, v => GameSettings.InvertY = v);
            c.Toggle(Loc.Get("aim_assist"), () => GameSettings.AimAssist, v => GameSettings.AimAssist = v);
            c.Toggle(Loc.Get("look_accel"), () => GameSettings.LookAccel, v => GameSettings.LookAccel = v);
            c.Toggle(Loc.Get("autofire"), () => GameSettings.AutoFire, v => GameSettings.AutoFire = v);
            c.Toggle(Loc.Get("m_vibration"), () => GameSettings.Vibration, v => { GameSettings.Vibration = v; Haptics.Buy(); });
            c.Selector(Loc.Get("m_ads_mode"), () => Loc.Get(GameSettings.AdsToggle ? "m_tap" : "m_hold"), d => GameSettings.AdsToggle = !GameSettings.AdsToggle);
            c.Selector(Loc.Get("m_crouch_mode"), () => Loc.Get(GameSettings.CrouchToggle ? "m_tap" : "m_hold"), d => GameSettings.CrouchToggle = !GameSettings.CrouchToggle);
            if (inGame && GameInput.UsingTouch)
                c.Item(Loc.Get("layout"), () =>
                {
                    onBack?.Invoke();
                    PauseMenu.Instance?.Close();
                    var tc = UnityEngine.Object.FindFirstObjectByType<TouchControlsUI>();
                    if (tc != null) tc.BeginEdit();
                });

            // ---- Səs
            var a = new Rows(pages[2]);
            a.Slider(Loc.Get("m_music"), 0f, 1f, () => GameSettings.MusicVolume, v => GameSettings.MusicVolume = v, Pct);
            a.Slider(Loc.Get("m_sfx"), 0f, 1f, () => GameSettings.SfxVolume, v => GameSettings.SfxVolume = v, Pct);
            a.Slider(Loc.Get("m_voice"), 0f, 1f, () => GameSettings.VoiceVolume, v => GameSettings.VoiceVolume = v, Pct);

            // ---- Oyun
            var o = new Rows(pages[3]);
            o.Selector(Loc.Get("gore"), () => Loc.Get(GameSettings.Gore == GoreLevel.Full ? "gore_full" : "gore_reduced"),
                d => GameSettings.Gore = GameSettings.Gore == GoreLevel.Full ? GoreLevel.Reduced : GoreLevel.Full);
            // açanda məsləhətlər əvvəldən göstərilir
            o.Toggle(Loc.Get("m_hints"), () => GameSettings.Hints, v => { GameSettings.Hints = v; if (v) Coach.Forget(); });
            if (Services.HasStats) o.Toggle(Loc.Get("m_stats"), () => Services.Stats, v => Services.Stats = v);
            if (!inGame && Services.AdPrivacyRow) o.Item(Loc.Get("m_ad_consent"), Services.AdPrivacy);
            if (!inGame)
                o.Selector(Loc.Get("m_language"), () => Loc.LangName, d =>
                {
                    Loc.Lang = (Lang)(((int)Loc.Lang + d + 3) % 3);
                    UnityEngine.SceneManagement.SceneManager.LoadScene(RelayManager.MenuScene);   // bütün mətnlər yenidən qurulsun
                });

            Select(0, tabs, pages, sr);
        }

        static void Select(int idx, List<MenuEntry> tabs, List<RectTransform> pages, ScrollRect sr)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].gameObject.SetActive(i == idx);
                tabs[i].SetActiveLook(i == idx);
            }
            sr.content = pages[idx];
            pages[idx].anchoredPosition = Vector2.zero;
            sr.velocity = Vector2.zero;
        }

        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";

        static string QualityLabel()
        {
            string lv = QualitySettings.names[QualitySettings.GetQualityLevel()];
            return QualityAutoSelector.IsAuto ? $"{Loc.Get("auto")} · {lv}" : lv;
        }

        static string GyroLabel() => Loc.Get(GameSettings.Gyro == GyroMode.Off ? "gyro_off" : GameSettings.Gyro == GyroMode.AdsOnly ? "gyro_ads" : "gyro_always");

        /// <summary>Səhifədə sətirləri yuxarıdan aşağı düzür və səhifənin hündürlüyünü böyüdür (sürüşmə üçün).</summary>
        class Rows
        {
            readonly RectTransform _page;
            float _y;
            int _n;
            public Rows(RectTransform page) { _page = page; }

            Vector2 Next(float h)
            {
                var p = new Vector2(0, -_y);
                _y += h + (RowStep - 84f);
                _page.sizeDelta = new Vector2(0, _y + 20f);
                _n++;
                return p;
            }

            public void Selector(string label, Func<string> value, Action<int> change)
                => MenuKit.Selector(_page, "Row" + _n, new Vector2(0, 1), Next(84), RowW, label, value, change);

            public void Toggle(string label, Func<bool> get, Action<bool> set)
                => MenuKit.Toggle(_page, "Row" + _n, new Vector2(0, 1), Next(84), RowW, label, get, set);

            public void Slider(string label, float min, float max, Func<float> get, Action<float> set, Func<float, string> fmt)
                => MenuKit.Slider(_page, "Row" + _n, new Vector2(0, 1), Next(84), RowW, label, min, max, get, set, fmt);

            public void Item(string title, Action onClick)
                => MenuKit.Item(_page, "Row" + _n, new Vector2(0, 1), Next(84), new Vector2(RowW, 84), title, null, onClick, 32);

            public void Note(string text)
            {
                var t = UiKit.Label(_page, "Note" + _n, new Vector2(0, 1), Next(70), new Vector2(RowW, 70), text, 24, UiKit.Mute, TextAnchor.UpperLeft);
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
        }
    }
}
