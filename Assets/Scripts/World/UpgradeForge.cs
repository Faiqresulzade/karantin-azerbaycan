// Baku Quarantine - silah gücləndirici: bütün generatorlar yananda işləyir, 5000 xal,
// 3.6 san gözləmə, 15 san ərzində götürülməsə silah itir.
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using BakuQuarantine.Networking;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class UpgradeForge : Interactable
    {
        public Light Glow;
        public Transform ItemAnchor;

        Transform _item;
        int _itemShown = -99;

        public override bool Lockable => true;
        public override bool BossTargetable(WorldState w) => w != null && w.PowerForPap && w.Pap.Value == PapPhase.Idle;

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Weapons == null) return "";
            if (!GameStateManager.MagicOn) return "";                 // oyun ayarı: sandıqsız/içkisiz
            if (!w.PowerForPap) return Loc.Get("need_power");
            if (w.Pap.Value == PapPhase.Ready) return w.PapUser.Value == c.ClientId ? $"{Loc.Get("take")}: {Weapons.DisplayName(w.PapWeapon.Value, true)}{AttachSuffix(w)}" : "";
            if (w.Pap.Value != PapPhase.Idle) return "";
            int id = c.Weapons.CurrentWeaponId;
            if (c.Weapons.LastStand || !c.Weapons.HasWeapon(id)) return "";
            if (c.Weapons.IsUpgraded(id)) return Attachments.Any(Weapons.Get(id)) ? Price($"{Loc.Get("repack")}: {Weapons.DisplayName(id, true)}", GameConfig.RepackCost) : "";
            if (w.FreeUpgrade(id)) return Loc.Format("upgrade_free", Weapons.Get(id).Name);
            return Price($"{Loc.Get("upgrade")}: {Weapons.Get(id).Name}", GameConfig.UpgradeCost);
        }

        static string AttachSuffix(WorldState w) => w.PapAttach.Value == 0 ? "" : " + " + Attachments.Name((Attachment)w.PapAttach.Value);

        public override bool ServerUse(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Weapons == null) return false;
            if (w.Pap.Value == PapPhase.Ready) return w.ServerTakePap(c.Health, c.Weapons);
            return w.ServerUsePap(c.Health, c.Stats, c.Weapons);
        }

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null) return;
            if (Glow)
            {
                Glow.enabled = w.PowerForPap && GameStateManager.MagicOn;
                Glow.intensity = w.Pap.Value == PapPhase.Working ? 5f + Mathf.Sin(Time.time * 25f) * 2f : 3f;
            }
            int show = w.Pap.Value == PapPhase.Ready ? w.PapWeapon.Value : -99;
            if (show != _itemShown)
            {
                _itemShown = show;
                if (_item) Destroy(_item.gameObject);
                if (show >= 0)
                {
                    _item = new GameObject("PapItem").transform;
                    _item.SetParent(ItemAnchor ? ItemAnchor : transform, false);
                    _item.localPosition = ItemAnchor ? Vector3.zero : new Vector3(0, 1.3f, 0.6f);
                    var d = Weapons.Get(show);
                    var model = ArtLibrary.WeaponWorld(d);
                    GameObject vis;
                    if (model != null) { vis = Instantiate(model, _item, false); foreach (var col in vis.GetComponentsInChildren<Collider>()) Destroy(col); }
                    else
                    {
                        vis = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(vis.GetComponent<Collider>());
                        vis.transform.SetParent(_item, false); vis.transform.localScale = new Vector3(0.6f, 0.08f, 0.05f);
                    }
                    foreach (var r in vis.GetComponentsInChildren<Renderer>())
                    {
                        var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb);
                        mpb.SetColor("_BaseColor", new Color(0.45f, 0.15f, 0.7f)); mpb.SetColor("_EmissionColor", new Color(0.6f, 0.2f, 1f) * 1.5f);
                        r.SetPropertyBlock(mpb);
                    }
                }
            }
            if (_item) _item.Rotate(0, 60f * Time.deltaTime, 0, Space.Self);
            Effects(w.Pap.Value);
        }

        // iş gedəndə qaynaq kimi qığılcım və şimşək, hazır olanda parıltı, gözləyəndə bənövşəyi zərrələr
        static readonly Color Violet = new Color(0.72f, 0.40f, 1f);
        PapPhase _was; float _fxAt, _arcAt;
        void Effects(PapPhase ph)
        {
            var at = ItemAnchor ? ItemAnchor.position : transform.TransformPoint(new Vector3(0f, 1.3f, 0.6f)); float t = Time.time;
            if (ph != _was) { if (HitFx.Near(at, 40f) && ph != PapPhase.Idle) HitFx.Reward(at, Violet, ph == PapPhase.Ready ? 1.5f : 1f); _was = ph; }
            if (ph == PapPhase.Idle || t < _fxAt) return;
            _fxAt = t + (ph == PapPhase.Working ? 0.09f : 0.2f); if (!HitFx.Near(at, 24f)) return;
            if (ph == PapPhase.Ready) { HitFx.Motes(at, Violet, 1.4f, 0.4f, 0.8f); return; }
            HitFx.Shower(at + Random.insideUnitSphere * 0.15f, Vector3.up * 0.7f + Random.insideUnitSphere * 0.7f, 6f, 4.2f, Random.value < 0.4f ? Violet : new Color(1f, 0.78f, 0.45f));
            if (t >= _arcAt) { _arcAt = t + Random.Range(0.3f, 0.7f); QuadFx.Fire.Face(QuadFx.Arc + Random.Range(0, 2), at, Vector3.zero, 0.4f, 0.8f, 0.12f, Violet, 0.9f, Random.Range(0f, 360f)); HitFx.Trail(at, 0.35f, 0.22f); }
        }
    }
}
