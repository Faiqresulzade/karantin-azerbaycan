// Baku Quarantine - kodla sintez olunan səslər (səs faylı olmadan işləyir; sonra real SFX ilə əvəz olunacaq).
using System.Collections.Generic;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class ProcAudio
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();
        static AudioSource _ui;

        static AudioClip Make(string key, float seconds, System.Func<float, float, float> f)
        {
            if (Cache.TryGetValue(key, out var c) && c != null) return c;
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            var rnd = new System.Random(key.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Clamp(f(t, (float)(rnd.NextDouble() * 2 - 1)), -1f, 1f);
            }
            c = AudioClip.Create(key, n, 1, Rate, false);
            c.SetData(data, 0);
            Cache[key] = c;
            return c;
        }

        public static AudioClip Gunshot(WeaponClass wc)
        {
            float len = wc == WeaponClass.Shotgun ? 0.45f : wc == WeaponClass.Pistol ? 0.22f : 0.28f;
            float body = wc == WeaponClass.Shotgun ? 90f : wc == WeaponClass.Lmg ? 110f : 160f;
            if (wc == WeaponClass.Wonder)
                return Make("gun_wonder", 0.5f, (t, r) => Mathf.Sin(2 * Mathf.PI * (900 - 1400 * t) * t) * Mathf.Exp(-t * 7) * 0.7f + r * 0.1f * Mathf.Exp(-t * 20));
            return Make("gun_" + wc, len, (t, r) =>
                (r * Mathf.Exp(-t * 28f) * 0.9f) + Mathf.Sin(2 * Mathf.PI * body * t) * Mathf.Exp(-t * 14f) * 0.6f);
        }

        public static AudioClip Siren() => Make("siren", 3.2f, (t, r) =>
        {
            float f = 520f + 260f * Mathf.Sin(2 * Mathf.PI * 0.55f * t);
            float env = Mathf.Clamp01(t * 3f) * Mathf.Clamp01((3.2f - t) * 2f);
            return (Mathf.Sin(2 * Mathf.PI * f * t) * 0.5f + Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t)) * 0.12f) * env * 0.55f;
        });

        public static AudioClip Groan(int variant) => Make("groan" + variant, 1.2f, (t, r) =>
        {
            float f = 85f + variant * 17f + 25f * Mathf.Sin(t * 6f + variant);
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.2f));
            return (Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * f * 2.02f * t) * 0.25f + r * 0.15f) * env * 0.5f;
        });

        /// <summary>Ürək döyüntüsü (lub-dub): aşağı tezlikli iki zərbə - can azalanda HUD çalır.</summary>
        public static AudioClip Heartbeat() => Make("heart", 0.7f, (t, r) =>
        {
            float a = Mathf.Exp(-Mathf.Max(0f, t) * 28f) * (t >= 0f ? 1f : 0f);
            float b = t > 0.22f ? Mathf.Exp(-(t - 0.22f) * 32f) * 0.75f : 0f;
            return (Mathf.Sin(2 * Mathf.PI * 52f * t) + Mathf.Sin(2 * Mathf.PI * 78f * t) * 0.4f) * (a + b) * 0.9f;
        });

        /// <summary>Təkmil silahın atəşinə əlavə qat: qısa enən elektron "zəng".</summary>
        public static AudioClip UpgradeShot() => Make("upgshot", 0.16f, (t, r) =>
        {
            float f = Mathf.Lerp(2600f, 520f, Mathf.Sqrt(t / 0.16f));
            return (Mathf.Sin(2 * Mathf.PI * f * t) * 0.7f + Mathf.Sin(2 * Mathf.PI * f * 1.5f * t) * 0.25f + r * 0.08f) * Mathf.Exp(-t * 22f) * 0.6f;
        });
        /// <summary>Şüşə qapağının açılması.</summary>
        public static AudioClip BottlePop() => Make("pop", 0.18f, (t, r) => (r * 0.7f + Mathf.Sin(2 * Mathf.PI * 900f * t) * 0.5f) * Mathf.Exp(-t * 45f) * 0.8f);
        /// <summary>Qurtum (aşağı "qlup").</summary>
        public static AudioClip Gulp() => Make("gulp", 0.22f, (t, r) =>
        {
            float f = Mathf.Lerp(260f, 140f, t / 0.22f);
            return (Mathf.Sin(2 * Mathf.PI * f * t) + r * 0.15f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.22f)) * 0.55f;
        });

        /// <summary>Taxta qopması: quru çatlama (rezonans tonları + xırıltı).</summary>
        public static AudioClip WoodCrack() => Make("wood", 0.45f, (t, r) =>
        {
            float env = Mathf.Exp(-t * 9f);
            float crackle = r * (Mathf.PerlinNoise(t * 400f, 0.7f) > 0.62f ? 1f : 0.25f);
            return (crackle * 0.55f + Mathf.Sin(2 * Mathf.PI * 190 * t) * 0.25f + Mathf.Sin(2 * Mathf.PI * 430 * t) * 0.18f + Mathf.Sin(2 * Mathf.PI * 970 * t) * 0.1f) * env;
        });
        /// <summary>Taxta yerinə oturur: boğuq zərbə + mismar döyülməsi.</summary>
        public static AudioClip BoardSlam() => Make("slam", 0.5f, (t, r) =>
            Mathf.Sin(2 * Mathf.PI * 95 * t) * Mathf.Exp(-t * 18f) * 0.7f + r * 0.35f * Mathf.Exp(-t * 40f)
            + (t > 0.18f ? Mathf.Sin(2 * Mathf.PI * 1250 * (t - 0.18f)) * Mathf.Exp(-(t - 0.18f) * 35f) * 0.25f + r * 0.15f * Mathf.Exp(-(t - 0.18f) * 60f) : 0f));
        /// <summary>Zombi yerdən çıxır: torpaq tökülməsi + boğuq gurultu.</summary>
        public static AudioClip DirtBurst() => Make("dirt", 0.9f, (t, r) =>
            r * 0.5f * Mathf.Exp(-t * 4f) * (0.5f + 0.5f * Mathf.PerlinNoise(t * 60f, 0.3f)) + Mathf.Sin(2 * Mathf.PI * 55 * t) * 0.35f * Mathf.Exp(-t * 5f));
        /// <summary>Atılan bıçaq: yay zərbəsi (boğuq tıqqıltı + metal cingilti).</summary>
        public static AudioClip BladeLaunch() => Make("blade", 0.3f, (t, r) =>
            Mathf.Sin(2 * Mathf.PI * 170 * t) * Mathf.Exp(-t * 32) * 0.6f + r * 0.3f * Mathf.Exp(-t * 70) + Mathf.Sin(2 * Mathf.PI * 1450 * t) * Mathf.Exp(-t * 16) * 0.14f);
        /// <summary>Partlayan zombinin fitili: fısıltı + yüksələn ton (0.9 s).</summary>
        public static AudioClip Fuse() => Make("fuse", 0.9f, (t, r) =>
            r * 0.22f * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * 30 * t)) + Mathf.Sin(2 * Mathf.PI * (300f + 900f * t) * t) * 0.2f * (t / 0.9f));
        /// <summary>Daş şirin nəriltisi.</summary>
        public static AudioClip Growl() => Make("growl", 0.9f, (t, r) =>
        {
            float f = 62f + 26f * Mathf.Sin(2 * Mathf.PI * 5.5f * t) - 18f * t;
            float saw = Mathf.Repeat(f * t, 1f) * 2f - 1f;
            return (saw * 0.45f + r * 0.35f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.9f)) * (0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 31f * t));
        });
        /// <summary>Məşəl alışır.</summary>
        public static AudioClip Ignite() => Make("ignite", 0.7f, (t, r) => r * Mathf.Exp(-t * 5f) * Mathf.Clamp01(t * 14f) * 0.7f + Mathf.Sin(2 * Mathf.PI * (90 + 160 * t) * t) * Mathf.Exp(-t * 6f) * 0.3f);
        /// <summary>Yanğın tələsinin dövrlü alov səsi.</summary>
        public static AudioClip Flames() => Make("flames", 1.6f, (t, r) => r * (0.28f + 0.12f * Mathf.Sin(2 * Mathf.PI * 3.1f * t) + 0.1f * Mathf.Sin(2 * Mathf.PI * 7.5f * t)));
        /// <summary>Təbərzin doldurulur: hər səviyyədə daha uca ton.</summary>
        public static AudioClip Charge(int level) => Make("charge" + level, 0.35f, (t, r) => Mathf.Sin(2 * Mathf.PI * (330 + 165 * level) * t * (1f + t * 0.6f)) * Mathf.Exp(-t * 7f) * 0.45f);
        /// <summary>Təbərzin ələ qayıdır.</summary>
        public static AudioClip Catch() => Make("catch", 0.22f, (t, r) => (r * 0.5f + Mathf.Sin(2 * Mathf.PI * 190 * t) * 0.6f) * Mathf.Exp(-t * 26f));
        /// <summary>Zaman Bombası: saat tıqqıltısı və geri qayıdış.</summary>
        public static AudioClip Tick() => Make("tick", 0.09f, (t, r) => (Mathf.Sin(2 * Mathf.PI * 2100 * t) * 0.5f + r * 0.3f) * Mathf.Exp(-t * 90f));
        public static AudioClip TimeWarp() => Make("warp", 1.8f, (t, r) =>
        {
            float k = 1f - t / 1.8f;
            return Mathf.Sin(2 * Mathf.PI * (120f + 900f * k * k) * t) * 0.35f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 1.8f)) + r * 0.12f * (1f - k);
        });
        public static AudioClip Step() => Make("step", 0.16f, (t, r) => (r * 0.55f * Mathf.Exp(-t * 70f) + Mathf.Sin(2 * Mathf.PI * 85f * t) * 0.45f * Mathf.Exp(-t * 38f)) * 0.7f);
        public static AudioClip Hitmarker() => Make("hit", 0.06f, (t, r) => Mathf.Sin(2 * Mathf.PI * 2400 * t) * Mathf.Exp(-t * 60) * 0.5f);
        public static AudioClip Purchase() => Make("buy", 0.5f, (t, r) => (Mathf.Sin(2 * Mathf.PI * 880 * t) + Mathf.Sin(2 * Mathf.PI * 1320 * t)) * 0.25f * Mathf.Exp(-t * 6));
        public static AudioClip Denied() => Make("deny", 0.25f, (t, r) => Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 140 * t)) * 0.25f * Mathf.Exp(-t * 8));
        public static AudioClip Reload() => Make("reload", 0.35f, (t, r) => r * (Mathf.Exp(-t * 60) + Mathf.Exp(-Mathf.Abs(t - 0.25f) * 80)) * 0.5f);
        public static AudioClip Hurt() => Make("hurt", 0.3f, (t, r) => (r * 0.5f + Mathf.Sin(2 * Mathf.PI * 180 * t)) * Mathf.Exp(-t * 10) * 0.6f);
        public static AudioClip Swipe() => Make("swipe", 0.25f, (t, r) => r * Mathf.Sin(Mathf.PI * t / 0.25f) * 0.4f);
        public static AudioClip Generator() => Make("gen", 2f, (t, r) => (Mathf.Sin(2 * Mathf.PI * 50 * t) * 0.4f + Mathf.Sin(2 * Mathf.PI * 100 * t) * 0.2f + r * 0.08f) * 0.6f);
        public static AudioClip Heli() => Make("heli", 1f, (t, r) => r * (0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * 14 * t)) * 0.5f);

        // ---- küçə (StreetLife, SkyFx): real fayl varsa (Resources/Audio/World/...) o çalınır
        /// <summary>Qarğa: boğazdan gələn cır "qarr".</summary>
        public static AudioClip Caw(int v) => Make("caw" + v, 0.42f, (t, r) =>
        {
            float f = (610f - 60f * v) * (1f - 0.35f * t), env = Mathf.Clamp01(t * 30f) * Mathf.Clamp01((0.42f - t) * 9f), rasp = 0.55f + 0.45f * Mathf.Sign(Mathf.Sin(2 * Mathf.PI * (78f + 6f * v) * t));
            float saw = Mathf.Repeat(f * t, 1f) * 2f - 1f;
            return (saw * 0.45f + Mathf.Sin(2 * Mathf.PI * f * 2.6f * t) * 0.3f + r * 0.22f) * rasp * env * 0.8f;
        });
        /// <summary>Qanad çalması (qalxanda).</summary>
        public static AudioClip Flap() => Make("flap", 0.9f, (t, r) => r * Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * 7.5f * t)), 6f) * Mathf.Exp(-t * 2.2f) * 0.5f);
        public static AudioClip Squeak(int v) => Make("squeak" + v, 0.3f, (t, r) =>
        {
            float k = Mathf.Repeat(t * 9f, 1f), f = 3300f + 380f * v + 900f * Mathf.Sin(Mathf.PI * k);
            return Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Sin(Mathf.PI * k) * (t < 0.24f ? 0.28f : 0f);
        });
        /// <summary>Şüşə / saxsı sınması: tez sönən yüksək tonlar və qırıntı cingiltisi. pitch: şüşə 1, saxsı 0.35.</summary>
        public static AudioClip Smash(float pitch) => Make("smash" + pitch, 0.7f, (t, r) =>
        {
            float s = r * Mathf.Exp(-t * 34f) * 0.8f;
            for (int i = 0; i < 9; i++)
            {
                float at = i * i * 0.0065f, q = t - at; if (q < 0f) continue;
                s += Mathf.Sin(2 * Mathf.PI * (2100f + 677f * i + 313f * (i % 3)) * pitch * q) * Mathf.Exp(-q * (26f + 5f * (i % 4))) * 0.2f;
            }
            return s;
        });
        /// <summary>Göy gurultusu: çatlama, sonra uzanan alçaq gurultu.</summary>
        public static AudioClip Thunder(int v)
        {
            float a = 0f, b = 0f, c = 0f;
            return Make("thunder" + v, 5.5f, (t, r) =>
            {
                a += (r - a) * 0.055f; b += (a - b) * 0.05f; c += (r - c) * 0.35f;
                float roll = 0.35f + 0.65f * Mathf.PerlinNoise(t * 3.1f + v * 7f, 0.4f), env = Mathf.Clamp01(t * 9f) * Mathf.Exp(-t * 0.62f) * Mathf.Clamp01((5.5f - t) * 1.2f);
                return (b * 9f * roll + a * 1.2f * Mathf.Exp(-t * 1.6f)) * env + c * 0.35f * Mathf.Exp(-t * 7f);
            });
        }
        /// <summary>Maşın siqnalı: iki tonlu, dövrlü (1 s).</summary>
        public static AudioClip CarAlarm() => Make("caralarm", 1f, (t, r) =>
        {
            float f = Mathf.Repeat(t * 2f, 1f) < 0.5f ? 1010f : 760f, k = Mathf.Repeat(t * 4f, 1f), env = Mathf.Clamp01(k * 30f) * Mathf.Clamp01((1f - k) * 14f);
            return (Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t)) * 0.32f + Mathf.Sin(2 * Mathf.PI * f * 1.007f * t) * 0.3f) * env;
        });
        /// <summary>Köhnə radionun xışıltısı (dövrlü, 4 s): efir küyü, uzaq fit, 50 Hz uğultu.</summary>
        public static AudioClip RadioStatic()
        {
            float lp = 0f, hp = 0f;
            return Make("radiostatic", 4f, (t, r) =>
            {
                lp += (r - lp) * 0.42f; float x = lp - hp; hp += (lp - hp) * 0.06f;
                float am = 0.45f + 0.35f * Mathf.Sin(2 * Mathf.PI * 0.5f * t) * Mathf.Sin(2 * Mathf.PI * 1.25f * t), whistle = Mathf.Sin(2 * Mathf.PI * (1400f + 260f * Mathf.Sin(2 * Mathf.PI * 0.25f * t)) * t) * 0.035f;
                return x * am * 0.75f + whistle + Mathf.Sin(2 * Mathf.PI * 50f * t) * 0.05f;
            });
        }
        /// <summary>İşıqlar sönür: transformatorun uğultusu düşür.</summary>
        public static AudioClip PowerDown() => Make("powerdown", 1.8f, (t, r) =>
        {
            float ph = 190f * t - 48f * t * t, env = Mathf.Clamp01(t * 40f) * Mathf.Clamp01((1.8f - t) * 1.3f);
            return (Mathf.Sin(2 * Mathf.PI * ph) * 0.42f + Mathf.Sign(Mathf.Sin(4 * Mathf.PI * ph)) * 0.1f + r * 0.5f * Mathf.Exp(-t * 26f)) * env;
        });

        // ---- menyu səsləri (real UI səsləri gələnə qədər)
        public static AudioClip UiMove() => Make("ui_move", 0.05f, (t, r) => Mathf.Sin(2 * Mathf.PI * 1900 * t) * Mathf.Exp(-t * 90) * 0.35f);
        public static AudioClip UiSelect() => Make("ui_select", 0.14f, (t, r) =>
            (r * 0.55f * Mathf.Exp(-t * 80) + Mathf.Sin(2 * Mathf.PI * 150 * t) * Mathf.Exp(-t * 28) + Mathf.Sin(2 * Mathf.PI * 2600 * t) * 0.18f * Mathf.Exp(-t * 60)) * 0.6f);
        public static AudioClip UiBack() => Make("ui_back", 0.1f, (t, r) => Mathf.Sin(2 * Mathf.PI * (950 - 3200 * t) * t) * Mathf.Exp(-t * 38) * 0.4f);
        public static AudioClip UiStart() => Make("ui_start", 1.1f, (t, r) =>
            Mathf.Sin(2 * Mathf.PI * 52 * t) * Mathf.Exp(-t * 3.5f) * 0.8f + r * Mathf.Exp(-t * 22) * 0.35f +
            Mathf.Sin(2 * Mathf.PI * 233 * t) * Mathf.Exp(-t * 5) * 0.14f + Mathf.Sin(2 * Mathf.PI * 349 * t) * Mathf.Exp(-t * 6) * 0.08f);

        /// <summary>2D (UI) səs - kameraya bağlı mənbə.</summary>
        public static void PlayUi(AudioClip clip, float vol = 1f)
        {
            if (_ui == null)
            {
                var go = new GameObject("UiAudio");
                Object.DontDestroyOnLoad(go);
                _ui = go.AddComponent<AudioSource>();
                _ui.spatialBlend = 0f;
                _ui.ignoreListenerPause = true;      // fasilə menyusunun səsləri işləsin
                _ui.reverbZoneMix = 0f;              // menyu və HUD səsləri küçənin əks-sədasına düşməsin (EchoZone)
            }
            if (clip != null) _ui.PlayOneShot(clip, vol * GameSettings.SfxVolume);
        }

        static AudioSource _gun;
        /// <summary>Öz silahının atəşi: 2D, amma məkanın əks-sədası ilə (EchoZone).</summary>
        public static void PlayGun(AudioClip clip, float vol = 1f)
        {
            if (_gun == null) { var go = new GameObject("GunAudio"); Object.DontDestroyOnLoad(go); _gun = go.AddComponent<AudioSource>(); _gun.spatialBlend = 0f; }
            if (clip != null) _gun.PlayOneShot(clip, vol * GameSettings.SfxVolume);
        }

        // 3D səslər üçün hovuz: hər səs üçün yeni GameObject + AudioSource yaradıb silmək (atəş zamanı saniyədə onlarla)
        // GC və native ayrılma ilişmələri yaradırdı. Boş mənbə yoxdursa ən köhnəsi götürülür.
        const int PoolSize = 28;
        static AudioSource[] _pool;
        static float[] _poolStarted;
        static int _poolNext;

        static void EnsurePool()
        {
            if (_pool != null && _pool[0] != null) return;
            var root = new GameObject("SfxPool");
            Object.DontDestroyOnLoad(root);
            _pool = new AudioSource[PoolSize];
            _poolStarted = new float[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Sfx" + i);
                go.transform.SetParent(root.transform, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.dopplerLevel = 0f;
                _pool[i] = a;
            }
        }

        public static void PlayAt(AudioClip clip, Vector3 pos, float vol = 1f, float maxDist = 60f)
        {
            if (clip == null) return;
            EnsurePool();
            // boş mənbə; yoxdursa ən köhnə başlayanı kəs
            int pick = -1; float oldest = float.MaxValue;
            for (int k = 0; k < PoolSize; k++)
            {
                int i = (_poolNext + k) % PoolSize;
                if (!_pool[i].isPlaying) { pick = i; break; }
                if (_poolStarted[i] < oldest) { oldest = _poolStarted[i]; pick = i; }
            }
            _poolNext = (pick + 1) % PoolSize;
            var a = _pool[pick];
            a.transform.position = pos;
            a.clip = clip; a.volume = vol * GameSettings.SfxVolume; a.maxDistance = maxDist;
            _poolStarted[pick] = Time.unscaledTime;
            a.Play();
        }

        /// <summary>Xəritə yüklənəndə bütün sintez səsləri əvvəlcədən hazırlanır (ilk atəşdə/ilk zombidə ilişmə olmasın).</summary>
        public static void Prewarm()
        {
            EnsurePool();
            foreach (WeaponClass wc in System.Enum.GetValues(typeof(WeaponClass))) Gunshot(wc);
            for (int v = 0; v < 3; v++) Groan(v);
            Siren(); Heartbeat(); Hitmarker(); Purchase(); Denied(); Reload(); Hurt(); Swipe(); Generator(); Heli(); Fuse(); BladeLaunch(); WoodCrack(); BoardSlam(); DirtBurst(); Step();
            UiMove(); UiSelect(); UiBack();
            Growl(); Ignite(); Flames(); for (int v = 0; v < 3; v++) Charge(v); Catch(); Tick(); TimeWarp();
            for (int v = 0; v < 3; v++) { Caw(v); Squeak(v); } for (int v = 0; v < 2; v++) Thunder(v); Flap(); Smash(1f); Smash(0.35f); CarAlarm(); RadioStatic(); PowerDown();
            BottlePop(); Gulp(); UpgradeShot();
        }
    }
}
