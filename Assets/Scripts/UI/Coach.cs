// Karantin Azərbaycan - təzə oyunçu üçün məsləhətlər: ayrıca dərs səviyyəsi yoxdur, hər şey oyunun içində, vaxtı çatanda bir dəfə
// göstərilir (hərəkət, atəş, bıçaq, divardan silah, barrikada, keçid, generator, içki, sandıq, gücləndirici, diriltmə...).
// Edilən iş dərhal "öyrənilib" sayılır. Toxunmada uyğun düymə mis rəngdə döyünür. Yaddaş: PlayerPrefs bq_coach (bitmask).
// Eyni komponent oyunun titrəmələrini də verir (Haptics).
using System.Collections.Generic;
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using BakuQuarantine.Player;
using BakuQuarantine.World;
using BakuQuarantine.Zombies;
using UnityEngine;
using UnityEngine.UI;

namespace BakuQuarantine.UI
{
    public class Coach : MonoBehaviour
    {
        const string Pref = "bq_coach";

        /// <summary>Bir məsləhət: nə vaxt göstərilir, nə vaxt öyrənilmiş sayılır, hansı düyməni işarə edir.</summary>
        sealed class Hint
        {
            public string Key, Button;
            public System.Func<Coach, bool> When, Done;
            public float Max = 11f;
        }

        static readonly Hint[] Hints =
        {
            new Hint { Key = "move", When = c => true, Done = c => c._walked > 4f, Max = 20f },
            new Hint { Key = "look", When = c => true, Done = c => c._turned > 140f, Max = 20f },
            new Hint { Key = "fire", Button = "fire", When = c => c.Near(24f) != null, Done = c => c._st.Kills.Value > 0, Max = 16f },
            new Hint { Key = "reload", Button = "reload", When = c => c._ws.Clip <= 2 && c._ws.Reserve > 0, Done = c => c._reloaded, Max = 8f },
            new Hint { Key = "knife", Button = "knife", When = c => c.Round <= 4 && c.Near(3.2f) != null && c._st.Kills.Value > 0, Done = c => c._knifed, Max = 9f },
            new Hint { Key = "powerup", When = c => c.PowerUpNear(), Done = c => c._grabbed, Max = 9f },
            new Hint { Key = "board", Button = "interact", When = c => c.BrokenWindowNear(), Done = c => c._st.BoardsRepaired.Value > 0 },
            new Hint { Key = "wall", Button = "interact", When = c => c.At<WallBuy>(9f, 500), Done = c => c._bought },
            new Hint { Key = "door", When = c => c._st.Points.Value >= 1000 && c.Round >= 2 && c._w.DoorMask.Value == 0, Done = c => c._w.DoorMask.Value != 0 },
            new Hint { Key = "gen", When = c => c._w.DoorMask.Value != 0 && c.Round >= 2 && !c.AnyGenerator(), Done = c => c.AnyGenerator(), Max = 13f },
            new Hint { Key = "perk", When = c => c.AnyGenerator() && c._st.Points.Value >= 2500 && !Perks.Has(c._h.OwnedPerks, Perks.Armor), Done = c => c._h.OwnedPerks != 0 },
            new Hint { Key = "box", Button = "interact", When = c => c.At<MysteryBoxSpot>(8f, 950), Done = c => c._boxed },
            new Hint { Key = "grenade", Button = "grenade", When = c => c._ws.Lethal.Value > 0 && c.Crowd(11f) >= 6, Done = c => c._ws.Lethal.Value < c._lethalWas, Max = 7f },
            new Hint { Key = "pap", When = c => c._w.PowerForPap && c._st.Points.Value >= 5000, Done = c => c._ws.UpgradeMask.Value != 0, Max = 13f },
            new Hint { Key = "revive", Button = "interact", When = c => c.MateDown(), Done = c => c._st.Revives.Value > 0 },
            new Hint { Key = "axe", Button = "axe", When = c => c._ws.HasAxe.Value, Done = c => c._ws.AxeCharging },
            new Hint { Key = "lion", When = c => c.Round >= 3 && c.LionNear(), Done = c => c._w.HeadsFull > 0, Max = 12f },
        };

        PlayerHealth _h; PlayerStats _st; WeaponSystem _ws; WorldState _w;
        int _mask; Hint _cur; int _curIdx = -1; float _since, _nextAt, _tickAt, _walked, _turned; Vector3 _lastPos; float _lastYaw; int _lethalWas;
        bool _reloaded, _knifed, _bought, _boxed, _grabbed;
        RectTransform _panel; Text _text; CanvasGroup _cg; TouchControlsUI _touch; bool _pc;

        int Round => GameStateManager.Instance != null ? GameStateManager.Instance.Round.Value : 0;

        /// <summary>Məsləhətlər yenidən göstərilsin (ayarlarda açılanda).</summary>
        public static void Forget() { PlayerPrefs.DeleteKey(Pref); PlayerPrefs.Save(); _forget = true; }
        static bool _forget;

        public void Init(RectTransform root)
        {
            _mask = PlayerPrefs.GetInt(Pref, 0);
            _pc = !GameInput.UsingTouch;
            _panel = UiKit.At(root, "Coach", new Vector2(0.5f, 1), new Vector2(0, -262), new Vector2(900, 62));
            UiKit.Image(_panel, new Color(0.04f, 0.05f, 0.04f, 0.78f));
            UiKit.Image(UiKit.Rect(_panel, "Bar", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(6, 0)), UiKit.Brass);
            _text = UiKit.Text(UiKit.Rect(_panel, "T", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4, 0), Vector2.zero), "", 33, UiKit.Paper, TextAnchor.MiddleCenter);
            _text.supportRichText = true;
            _cg = _panel.gameObject.AddComponent<CanvasGroup>(); _cg.blocksRaycasts = false; _cg.alpha = 0f;
            _panel.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            GameEvents.OnLocalHitmarker += OnHit; GameEvents.OnLocalPurchase += OnBuy; GameEvents.OnPowerUpGrabbed += OnPower;
            GameEvents.OnPlayerDowned += OnDown; GameEvents.OnExplosion += OnBlast; GameEvents.OnTimeTravel += OnWarp;
        }

        void OnDisable()
        {
            GameEvents.OnLocalHitmarker -= OnHit; GameEvents.OnLocalPurchase -= OnBuy; GameEvents.OnPowerUpGrabbed -= OnPower;
            GameEvents.OnPlayerDowned -= OnDown; GameEvents.OnExplosion -= OnBlast; GameEvents.OnTimeTravel -= OnWarp;
            if (_h) _h.OnHurt -= Haptics.Hurt;
        }

        void OnHit(bool lethal) { if (lethal) { Haptics.Hit(); if (_ws && _ws.IsKnifing) _knifed = true; } }
        void OnBuy(bool ok)
        {
            if (!ok) return;
            Haptics.Buy(); _bought = true;
            if (_w && _w.Box.Value != BoxPhase.Idle) _boxed = true;
        }
        void OnPower(PowerUpKind k, ulong by) { if (_h && by == _h.OwnerClientId) { _grabbed = true; Haptics.Buy(); } }
        void OnDown(ulong who) { if (_h && who == _h.OwnerClientId) Haptics.Down(); }
        void OnWarp(int r) => Haptics.Pulse(140, 160, 0.2f);
        void OnBlast(Vector3 p, float r)
        {
            if (!_h) return;
            float d = Vector3.Distance(p, _h.transform.position), k = 1f - d / Mathf.Max(6f, r * 2.5f);
            if (k > 0f) Haptics.Blast(k);
        }

        // ================================================================ şərtlər
        ZombieAI Near(float r)
        {
            var p = _h.transform.position; ZombieAI best = null; float bd = r * r;
            for (int i = 0; i < ZombieAI.Active.Count; i++) { var z = ZombieAI.Active[i]; if (z == null || z.IsDead) continue; float d = (z.transform.position - p).sqrMagnitude; if (d < bd) { bd = d; best = z; } }
            return best;
        }
        int Crowd(float r) { int n = 0; var p = _h.transform.position; for (int i = 0; i < ZombieAI.Active.Count; i++) { var z = ZombieAI.Active[i]; if (z != null && !z.IsDead && (z.transform.position - p).sqrMagnitude < r * r) n++; } return n; }
        bool PowerUpNear() { var a = Gameplay.Pickup.All; for (int i = 0; i < a.Count; i++) if (a[i] != null && a[i].Type.Value == Gameplay.PickupType.PowerUp && (a[i].transform.position - _h.transform.position).sqrMagnitude < 18f * 18f) return true; return false; }
        bool BrokenWindowNear() { var a = BarricadeWindow.All; for (int i = 0; i < a.Count; i++) if (a[i] != null && _w.BoardsAt(a[i].Index) < GameConfig.BoardsPerWindow - 1 && (a[i].transform.position - _h.transform.position).sqrMagnitude < 5f * 5f) return true; return false; }
        bool At<T>(float r, int points) where T : Interactable
        {
            if (_st.Points.Value < points) return false;
            var a = Interactable.All;
            for (int i = 0; i < a.Count; i++) if (a[i] is T && (a[i].transform.position - _h.transform.position).sqrMagnitude < r * r && (!(a[i] is MysteryBoxSpot b) || _w.BoxAt(b.Location))) return true;
            return false;
        }
        bool AnyGenerator() { for (int i = 0; i < _w.GenState.Count; i++) if (_w.Gen(i) != GenPhase.Off) return true; return false; }
        bool MateDown() { foreach (var p in PlayerHealth.All) if (p != null && p != _h && p.IsDowned) return true; return false; }
        bool LionNear() { var a = LionHead.All; for (int i = 0; i < a.Count; i++) if (a[i] != null && _w.HeadMealsOf(i) < GameConfig.HeadMeals && (a[i].transform.position - _h.transform.position).sqrMagnitude < 8f * 8f) return true; return false; }

        // ================================================================ dövr
        void Update()
        {
            var me = PlayerHealth.Local;
            if (me != _h)
            {
                if (_h) _h.OnHurt -= Haptics.Hurt;
                _h = me; _st = me ? me.GetComponent<PlayerStats>() : null; _ws = me ? me.GetComponent<WeaponSystem>() : null;
                if (me) { me.OnHurt += Haptics.Hurt; _lastPos = me.transform.position; _lastYaw = me.transform.eulerAngles.y; }
            }
            _w = WorldState.Instance;
            if (_panel == null) return;
            if (_forget) { _forget = false; _mask = 0; _walked = _turned = 0f; _reloaded = _knifed = _bought = _boxed = _grabbed = false; }
            bool ready = GameSettings.Hints && _h && _st && _ws && _w && _w.IsSpawned && _h.IsAlive && Round >= 1 && !GamePause.Paused;
            if (_cur != null && _cg.alpha < 1f && ready) _cg.alpha = Mathf.MoveTowards(_cg.alpha, 1f, Time.deltaTime * 4f);
            if (_h)
            {
                var p = _h.transform.position; float step = (p - _lastPos).magnitude; if (step < 2f) _walked += step; _lastPos = p;
                float yaw = _h.transform.eulerAngles.y; _turned += Mathf.Abs(Mathf.DeltaAngle(_lastYaw, yaw)); _lastYaw = yaw;
                if (_ws && _ws.IsReloading) _reloaded = true;
            }
            if (Time.time < _tickAt) return;
            _tickAt = Time.time + 0.25f;
            if (!ready) { if (_cur != null) Hide(false); return; }
            if (_cur != null)
            {
                float t = Time.time - _since;
                bool done = t > 1.2f && _cur.Done(this);
                if (done || t > _cur.Max) Hide(true);
                return;
            }
            // artıq edilən işlər səssizcə keçilir
            for (int i = 0; i < Hints.Length; i++)
            {
                if ((_mask & (1 << i)) != 0) continue;
                if (i > 2 && Hints[i].Done(this) && Hints[i].Key != "grenade") { Learn(i); continue; }
                if (Time.time < _nextAt || !Hints[i].When(this)) continue;
                Show(i);
                return;
            }
        }

        void Show(int i)
        {
            _cur = Hints[i]; _curIdx = i; _since = Time.time; _lethalWas = _ws.Lethal.Value;
            string k = "coach_" + _cur.Key;
            _text.text = Loc.Get(_pc && Loc.Has(k + "_pc") ? k + "_pc" : k);
            _panel.gameObject.SetActive(true); _cg.alpha = 0f;
            _panel.sizeDelta = new Vector2(Mathf.Min(1500f, _text.preferredWidth + 80f), 62f);
            if (_touch == null) _touch = GetComponent<TouchControlsUI>();
            if (_touch && _cur.Button != null) _touch.Pulse(_cur.Button);
            ProcAudio.PlayUi(ProcAudio.UiMove(), 0.7f);
        }

        void Hide(bool learned)
        {
            if (_touch) _touch.Pulse(null);
            if (learned) Learn(_curIdx);
            _cur = null; _curIdx = -1; _nextAt = Time.time + 2.5f;
            _panel.gameObject.SetActive(false);
        }

        void Learn(int i)
        {
            if (i < 0 || (_mask & (1 << i)) != 0) return;
            _mask |= 1 << i;
            PlayerPrefs.SetInt(Pref, _mask);
        }
    }
}
