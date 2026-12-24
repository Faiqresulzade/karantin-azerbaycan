// Baku Quarantine - səs rejissoru (hər peer-də): raund musiqisi, oyun sonu, power-up elanları, içki cinglləri,
// personaj danışıqları (səs + altyazı), xəritə ambiyansı. Səs faylları ArtLibrary konvensiyası ilə tapılır:
//   Audio/Music/RoundStart, RoundEnd, GameOver, Victory, Ambient/<xəritə>   Audio/Announcer/<powerup>
//   Audio/Perks/<perk>/Drink   Audio/Voice/<personaj>/<hadisə>/*
// Fayl yoxdursa susur (prosedur səslər ayrıca işləyir). Səs səviyyələri GameSettings-dən.
using BakuQuarantine.Core;
using BakuQuarantine.Player;
using UnityEngine;

namespace BakuQuarantine.Audio
{
    public class AudioDirector : MonoBehaviour
    {
        AudioSource _music, _stinger, _voice, _ambient;

        void Start()
        {
            _music = Make("Music", false);
            _stinger = Make("Stinger", false);
            _voice = Make("Voice", false);
            _ambient = Make("Ambient", true);
            var map = Maps.Current;
            var amb = map != null ? ArtLibrary.RandomSound("Music/Ambient/" + map.Key) : null;
            if (amb == null) amb = ArtLibrary.RandomSound("Ambience/Wind");          // CC0 külək fonu
            if (amb != null) { _ambient.clip = amb; _ambient.Play(); }
            GameEvents.OnRoundStarted += OnRoundStarted;
            GameEvents.OnRoundEnded += OnRoundEnded;
            GameEvents.OnMatchEnded += OnMatchEnded;
            GameEvents.OnPowerUpGrabbed += OnPowerUp;
            GameEvents.OnLocalPerk += OnPerk;
            GameEvents.OnVoiceLine += OnVoice;
            GameEvents.OnSecretMusic += OnSecret;
            GameSettings.OnChanged += ApplyVolumes;
            ApplyVolumes();
        }

        void OnDestroy()
        {
            GameEvents.OnRoundStarted -= OnRoundStarted;
            GameEvents.OnRoundEnded -= OnRoundEnded;
            GameEvents.OnMatchEnded -= OnMatchEnded;
            GameEvents.OnPowerUpGrabbed -= OnPowerUp;
            GameEvents.OnLocalPerk -= OnPerk;
            GameEvents.OnVoiceLine -= OnVoice;
            GameEvents.OnSecretMusic -= OnSecret;
            GameSettings.OnChanged -= ApplyVolumes;
        }

        AudioSource Make(string name, bool loop)
        {
            var go = new GameObject("Audio_" + name);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false; a.loop = loop; a.spatialBlend = 0f; a.reverbZoneMix = 0f;
            return a;
        }

        void ApplyVolumes()
        {
            if (_music) _music.volume = GameSettings.MusicVolume;
            if (_stinger) _stinger.volume = GameSettings.MusicVolume;
            if (_ambient) _ambient.volume = GameSettings.MusicVolume * 0.45f;
            if (_voice) _voice.volume = GameSettings.VoiceVolume;
        }

        void Play(AudioSource src, string path)
        {
            var c = ArtLibrary.RandomSound(path);
            if (c == null || src == null) return;
            src.Stop(); src.clip = c; src.Play();
        }

        /// <summary>Gizli narlar: Music/Secret (yoxdursa menyu musiqisi). Boss musiqisi onu kəsə bilər.</summary>
        void OnSecret()
        {
            Play(_music, ArtLibrary.RandomSound("Music/Secret") != null ? "Music/Secret" : "Music/Menu");
        }

        void OnRoundStarted(int r) => Play(_stinger, "Music/RoundStart");
        void OnRoundEnded(int r) => Play(_stinger, "Music/RoundEnd");
        void OnMatchEnded(MatchResult r) => Play(_music, r == MatchResult.Victory ? "Music/Victory" : "Music/GameOver");
        void OnPowerUp(PowerUpKind k, ulong by)
        {
            if (ArtLibrary.RandomSound("Announcer/" + PowerUps.Keys[(int)k]) != null) Play(_stinger, "Announcer/" + PowerUps.Keys[(int)k]);
            else Play(_stinger, "FX/PowerUp");
        }

        bool _bossMusic;
        float _distantAt = 25f;
        void Update()
        {
            // hərdən uzaqdan fırtına/siren (şəhər fəlakətdədir), 50-110 s-dən bir, aşağı səs
            if (Time.time >= _distantAt)
            {
                _distantAt = Time.time + Random.Range(50f, 110f);
                var c = ArtLibrary.RandomSound("Ambience/Distant");
                if (c != null && _ambient != null) _ambient.PlayOneShot(c, 0.55f);
            }
            // boss çıxanda ayrıca musiqi (Audio/Music/Boss), ölüncə sönür
            var gs = BakuQuarantine.Networking.GameStateManager.Instance;
            bool boss = gs != null && gs.BossActive.Value;
            if (boss == _bossMusic || _music == null) return;
            _bossMusic = boss;
            if (boss) Play(_music, "Music/Boss");
            else if (_music.isPlaying && _music.clip != null && _music.clip.name != null) _music.Stop();
        }
        void OnPerk(int perk) { if (perk >= 0 && perk < Perks.Count) Play(_stinger, $"Perks/{Perks.Keys[perk]}/Drink"); }

        void OnVoice(string key, ulong who)
        {
            var ph = PlayerHealth.ForClient(who);
            var ch = ph != null ? ph.Character : null;
            if (ch == null) return;
            // fayllar 0, 1... adlanır (tools/voice/split.py) və VoiceLines-dakı cümlələrin sırası ilədir: altyazı səslə eyni olur
            var set = ArtLibrary.Sounds($"Voice/{ch.Key}/{key}"); if (set.Length == 0 && key.StartsWith("perk_")) set = ArtLibrary.Sounds($"Voice/{ch.Key}/perk");
            var clip = set.Length > 0 ? set[Random.Range(0, set.Length)] : null; int idx = clip != null && int.TryParse(clip.name, out int k) ? k : -1;
            if (clip != null)
            {
                if (ph.IsOwner) { _voice.Stop(); _voice.clip = clip; _voice.Play(); }
                else AudioSource.PlayClipAtPoint(clip, ph.transform.position + Vector3.up * 1.6f, GameSettings.VoiceVolume);
            }
            var text = VoiceLines.Pick(ch.Key, key, idx);
            if (!string.IsNullOrEmpty(text)) GameEvents.Subtitle(ch.Name, ch.Color, text);
        }
    }
}
