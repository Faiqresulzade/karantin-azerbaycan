// Baku Quarantine - oyunçu ayarları (PlayerPrefs). Bütün menyular və sistemlər buradan oxuyur.
using System;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public enum GyroMode : byte { Off, AdsOnly, Always }
    public enum GoreLevel : byte { Full, Reduced }

    public static class GameSettings
    {
        public static event Action OnChanged;

        static bool _loaded;
        static float _sens, _adsSens, _gyroSens, _music, _sfx, _voice, _bright, _fov = 65f;
        static GyroMode _gyro;
        static GoreLevel _gore;
        static bool _autoFire, _invertY, _showFps, _adsToggle, _crouchToggle, _specialEnemies, _aimAssist, _lookAccel;
        static string _layout;
        static int _startRound = 1; static bool _headOnly, _magic = true, _easy, _vibration = true, _hints = true;

        static void Ensure()
        {
            if (_loaded) return;
            _loaded = true;
            _sens = PlayerPrefs.GetFloat("bq_sens", 1f);
            _adsSens = PlayerPrefs.GetFloat("bq_ads_sens", 0.6f);
            _gyro = (GyroMode)PlayerPrefs.GetInt("bq_gyro", (int)GyroMode.Off);
            _gyroSens = PlayerPrefs.GetFloat("bq_gyro_sens", 1f);
            _autoFire = PlayerPrefs.GetInt("bq_autofire", 1) == 1;
            _aimAssist = PlayerPrefs.GetInt("bq_aim_assist", 1) == 1;
            _lookAccel = PlayerPrefs.GetInt("bq_look_accel", 1) == 1;
            _gore = (GoreLevel)PlayerPrefs.GetInt("bq_gore", (int)GoreLevel.Full);
            _invertY = PlayerPrefs.GetInt("bq_invert_y", 0) == 1;
            _showFps = PlayerPrefs.GetInt("bq_fps", 0) == 1;
            _specialEnemies = PlayerPrefs.GetInt("bq_special_enemies", 1) == 1;
            _adsToggle = PlayerPrefs.GetInt("bq_ads_toggle", 1) == 1;
            _crouchToggle = PlayerPrefs.GetInt("bq_crouch_toggle", 1) == 1;
            _music = PlayerPrefs.GetFloat("bq_vol_music", 0.7f);
            _sfx = PlayerPrefs.GetFloat("bq_vol_sfx", 1f);
            _voice = PlayerPrefs.GetFloat("bq_vol_voice", 1f);
            _layout = PlayerPrefs.GetString("bq_layout", "");
            _startRound = PlayerPrefs.GetInt("bq_rule_round", 1);
            _headOnly = PlayerPrefs.GetInt("bq_rule_head", 0) == 1;
            _magic = PlayerPrefs.GetInt("bq_rule_magic", 1) == 1;
            _easy = PlayerPrefs.GetInt("bq_rule_easy", 0) == 1;
            _vibration = PlayerPrefs.GetInt("bq_vibration", 1) == 1;
            _hints = PlayerPrefs.GetInt("bq_hints", 1) == 1;
            _bright = PlayerPrefs.GetFloat("bq_bright", 0.5f);
            _fov = PlayerPrefs.GetFloat("bq_fov", 65f);
        }

        static void Changed() { PlayerPrefs.Save(); OnChanged?.Invoke(); }

        public static float LookSensitivity { get { Ensure(); return _sens; } set { Ensure(); _sens = Mathf.Clamp(value, 0.2f, 4f); PlayerPrefs.SetFloat("bq_sens", _sens); Changed(); } }
        public static float AdsSensitivity { get { Ensure(); return _adsSens; } set { Ensure(); _adsSens = Mathf.Clamp(value, 0.2f, 1.5f); PlayerPrefs.SetFloat("bq_ads_sens", _adsSens); Changed(); } }
        public static GyroMode Gyro { get { Ensure(); return _gyro; } set { Ensure(); _gyro = value; PlayerPrefs.SetInt("bq_gyro", (int)value); Changed(); } }
        public static float GyroSensitivity { get { Ensure(); return _gyroSens; } set { Ensure(); _gyroSens = Mathf.Clamp(value, 0.2f, 3f); PlayerPrefs.SetFloat("bq_gyro_sens", _gyroSens); Changed(); } }
        /// <summary>Nişan yardımı (toxunma): hədəf üzərində yavaşlama, izləmə, nişan alanda hədəfə çəkilmə.</summary>
        public static bool LookAccel { get { Ensure(); return _lookAccel; } set { Ensure(); _lookAccel = value; PlayerPrefs.SetInt("bq_look_accel", value ? 1 : 0); Changed(); } }
        public static bool AimAssist { get { Ensure(); return _aimAssist; } set { Ensure(); _aimAssist = value; PlayerPrefs.SetInt("bq_aim_assist", value ? 1 : 0); Changed(); } }
        public static bool AutoFire { get { Ensure(); return _autoFire; } set { Ensure(); _autoFire = value; PlayerPrefs.SetInt("bq_autofire", value ? 1 : 0); Changed(); } }
        public static GoreLevel Gore { get { Ensure(); return _gore; } set { Ensure(); _gore = value; PlayerPrefs.SetInt("bq_gore", (int)value); Changed(); } }
        public static bool InvertY { get { Ensure(); return _invertY; } set { Ensure(); _invertY = value; PlayerPrefs.SetInt("bq_invert_y", value ? 1 : 0); Changed(); } }
        /// <summary>Xüsusi düşmənlər (partlayan/sıçrayan/yanıq zombilər) - ana menyuda host seçir; server oxuyur.</summary>
        public static bool SpecialEnemies { get { Ensure(); return _specialEnemies; } set { Ensure(); _specialEnemies = value; PlayerPrefs.SetInt("bq_special_enemies", value ? 1 : 0); Changed(); } }
        // ---- oyun ayarları (MatchRules) - host menyuda seçir
        public static int StartRound { get { Ensure(); return _startRound; } set { Ensure(); _startRound = Mathf.Clamp(value, 1, 20); PlayerPrefs.SetInt("bq_rule_round", _startRound); Changed(); } }
        public static bool HeadshotsOnly { get { Ensure(); return _headOnly; } set { Ensure(); _headOnly = value; PlayerPrefs.SetInt("bq_rule_head", value ? 1 : 0); Changed(); } }
        public static bool Magic { get { Ensure(); return _magic; } set { Ensure(); _magic = value; PlayerPrefs.SetInt("bq_rule_magic", value ? 1 : 0); Changed(); } }
        public static bool EasyMode { get { Ensure(); return _easy; } set { Ensure(); _easy = value; PlayerPrefs.SetInt("bq_rule_easy", value ? 1 : 0); Changed(); } }
        /// <summary>Titrəmə (Haptics).</summary>
        public static bool Vibration { get { Ensure(); return _vibration; } set { Ensure(); _vibration = value; PlayerPrefs.SetInt("bq_vibration", value ? 1 : 0); Changed(); } }
        /// <summary>Oyun içi məsləhətlər (Coach).</summary>
        public static bool Hints { get { Ensure(); return _hints; } set { Ensure(); _hints = value; PlayerPrefs.SetInt("bq_hints", value ? 1 : 0); Changed(); } }
        /// <summary>Ekranın parlaqlığı 0..1 (0.5 = oyunun öz görünüşü) - TierVisuals tətbiq edir.</summary>
        public static float Brightness { get { Ensure(); return _bright; } set { Ensure(); _bright = Mathf.Clamp01(value); PlayerPrefs.SetFloat("bq_bright", _bright); Changed(); } }
        /// <summary>Baxış bucağı CoD ölçüsündə (4:3 üfüqi): 65 = BO2 konsol, 90 = geniş.</summary>
        public static float FieldOfView { get { Ensure(); return _fov; } set { Ensure(); _fov = Mathf.Clamp(Mathf.Round(value), 65f, 90f); PlayerPrefs.SetFloat("bq_fov", _fov); Changed(); } }
        public static bool ShowFps { get { Ensure(); return _showFps; } set { Ensure(); _showFps = value; PlayerPrefs.SetInt("bq_fps", value ? 1 : 0); Changed(); } }
        public static bool AdsToggle { get { Ensure(); return _adsToggle; } set { Ensure(); _adsToggle = value; PlayerPrefs.SetInt("bq_ads_toggle", value ? 1 : 0); Changed(); } }
        public static bool CrouchToggle { get { Ensure(); return _crouchToggle; } set { Ensure(); _crouchToggle = value; PlayerPrefs.SetInt("bq_crouch_toggle", value ? 1 : 0); Changed(); } }
        public static float MusicVolume { get { Ensure(); return _music; } set { Ensure(); _music = Mathf.Clamp01(value); PlayerPrefs.SetFloat("bq_vol_music", _music); Changed(); } }
        public static float SfxVolume { get { Ensure(); return _sfx; } set { Ensure(); _sfx = Mathf.Clamp01(value); PlayerPrefs.SetFloat("bq_vol_sfx", _sfx); Changed(); } }
        public static float VoiceVolume { get { Ensure(); return _voice; } set { Ensure(); _voice = Mathf.Clamp01(value); PlayerPrefs.SetFloat("bq_vol_voice", _voice); Changed(); } }

        /// <summary>Toxunma düymələrinin düzülüşü (JSON, TouchLayout). Boş = standart.</summary>
        public static string ButtonLayout { get { Ensure(); return _layout; } set { Ensure(); _layout = value ?? ""; PlayerPrefs.SetString("bq_layout", _layout); Changed(); } }

        public static bool GoreEnabled => Gore == GoreLevel.Full;
    }
}
