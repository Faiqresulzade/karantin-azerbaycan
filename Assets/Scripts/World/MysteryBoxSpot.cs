// Baku Quarantine - sirli sandığın yerləşə biləcəyi nöqtə (BO2): fırlanma (4.2 san), nəticə (12 san ancaq alan götürə bilər),
// oyuncaq ayı (xal qaytarılır, sandıq başqa yerə uçur), Ucuz Bazar zamanı bütün yerlər açıq və qiymət 10.
using System.Collections.Generic;
using System.Linq;
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class MysteryBoxSpot : Interactable
    {
        public int Location;
        public bool StartCandidate = true;
        public GameObject BoxVisual;      // sandıq (yoxdursa gizlənir)
        public GameObject EmptyVisual;    // sandıq burada olmayanda (BO2: işarə/oyuncaq)
        public Transform Lid;
        public Light Glow;

        public static List<MysteryBoxSpot> All => SceneRegistry.Get<MysteryBoxSpot>(s => s.Location);

        Transform _float;
        int _floatShown = -99;
        float _cycleAt;
        TextMesh _label;

        static string ItemName(int item) => item == WorldState.ItemDecoy ? Equipment.Name(ThrowableKind.Decoy) : item == WorldState.ItemEmp ? Equipment.Name(ThrowableKind.Emp) : item == WorldState.ItemTimeBomb ? Equipment.Name(ThrowableKind.TimeBomb) : item >= 0 ? Weapons.Get(item).Name : "";

        public override bool Lockable => true;
        public override bool BossTargetable(WorldState w) => w != null && !w.FireSale && w.BoxLocation.Value == Location && w.Box.Value == BoxPhase.Idle;

        public override string Prompt(InteractContext c)
        {
            var w = c.World;
            if (w == null) return "";
            if (w.Box.Value == BoxPhase.Result && w.BoxSpot.Value == Location)
                return w.BoxUser.Value == c.ClientId ? $"{Loc.Get("take")}: {ItemName(w.BoxWeapon.Value)}" : "";
            if (!w.BoxAt(Location) || w.Box.Value != BoxPhase.Idle) return "";
            return Price(Loc.Get("box"), w.BoxCostNow);
        }

        public override bool ServerUse(InteractContext c)
        {
            var w = c.World;
            if (w == null || c.Weapons == null) return false;
            if (w.Box.Value == BoxPhase.Result && w.BoxSpot.Value == Location) return w.ServerTakeBoxItem(this, c.Health, c.Weapons);
            return w.ServerUseBox(this, c.Health, c.Stats, c.Weapons);
        }

        void Update()
        {
            var w = WorldState.Instance;
            if (w == null) return;
            bool here = w.BoxAt(Location) || (w.Box.Value == BoxPhase.Moving && w.BoxLocation.Value == Location) || w.BoxSpot.Value == Location;
            if (BoxVisual && BoxVisual.activeSelf != here) BoxVisual.SetActive(here);
            if (EmptyVisual && EmptyVisual.activeSelf == here) EmptyVisual.SetActive(!here);
            bool mine = w.BoxSpot.Value == Location;
            var phase = mine ? w.Box.Value : BoxPhase.Idle;
            if (w.Box.Value == BoxPhase.Moving && w.BoxLocation.Value == Location) phase = BoxPhase.Moving;

            // qapaq
            if (Lid)
            {
                float open = phase == BoxPhase.Idle ? 0f : 1f;
                Lid.localRotation = Quaternion.Slerp(Lid.localRotation, Quaternion.Euler(-open * 70f, 0, 0), Time.deltaTime * 6f);
            }
            if (Glow) Glow.intensity = phase == BoxPhase.Idle ? 2f : 4f + Mathf.Sin(Time.time * 12f);
            // sandıq uçub gedir
            if (BoxVisual)
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                float rise = phase == BoxPhase.Moving && nm != null ? Mathf.Clamp01(1f - (float)((w.BoxEnd.Value - nm.ServerTime.Time) / GameConfig.BoxMoveTime)) : 0f;
                BoxVisual.transform.localPosition = new Vector3(0, rise * rise * 9f, 0);
                BoxVisual.transform.localRotation = Quaternion.Euler(0, rise * 540f, 0);
            }
            UpdateFloating(w, phase);
        }

        GameObject _boxFx;

        void UpdateFloating(WorldState w, BoxPhase phase)
        {
            // açıq sandıqdan qalxan parıltı (BO2 sirli qutu işığı)
            bool open = phase == BoxPhase.Spinning || phase == BoxPhase.Result;
            if (open && _boxFx == null) _boxFx = BakuQuarantine.Gameplay.Vfx.Attach("BoxGlow", transform, Vector3.up * 0.8f, 0.8f);
            else if (!open && _boxFx != null) { Destroy(_boxFx); _boxFx = null; }
            int show = -99;
            if (phase == BoxPhase.Spinning)
            {
                if (Time.time >= _cycleAt)
                {
                    var pool = Weapons.All.Where(x => Maps.Current.InBox(x)).ToList();
                    _cycleAt = Time.time + 0.12f;
                    show = pool.Count > 0 ? pool[Random.Range(0, pool.Count)].Id : 0;
                }
                else show = _floatShown;
            }
            else if (phase == BoxPhase.Result) show = w.BoxWeapon.Value;
            else if (phase == BoxPhase.Teddy) show = -50;
            if (show == _floatShown) { AnimateFloat(phase); return; }
            _floatShown = show;
            if (_float) Destroy(_float.gameObject);
            if (show == -99) return;
            _float = new GameObject("BoxItem").transform;
            _float.SetParent(transform, false);
            _float.localPosition = new Vector3(0, 1.0f, 0.5f);
            GameObject vis;
            if (show == -50) vis = Teddy(_float);
            else if (show == WorldState.ItemDecoy) vis = Prim(_float, PrimitiveType.Cylinder, new Vector3(0.12f, 0.08f, 0.12f), new Color(0.7f, 0.1f, 0.08f));
            else if (show == WorldState.ItemTimeBomb) { vis = Gadgets.BuildTimeBomb(_float).gameObject; vis.transform.localScale = Vector3.one * 0.7f; }
            else if (show == WorldState.ItemEmp) vis = Prim(_float, PrimitiveType.Cylinder, new Vector3(0.1f, 0.06f, 0.1f), new Color(0.2f, 0.45f, 0.9f));
            else
            {
                var d = Weapons.Get(show);
                var model = ArtLibrary.WeaponWorld(d);
                if (model != null)
                {
                    vis = Instantiate(model, _float, false);
                    foreach (var col in vis.GetComponentsInChildren<Collider>()) Destroy(col);
                    vis.transform.localRotation = Quaternion.Euler(0, 90, 0);
                }
                else vis = Prim(_float, PrimitiveType.Cube, new Vector3(0.6f, 0.08f, 0.05f), d.Tint);
            }
            if (phase == BoxPhase.Result)
            {
                var lab = new GameObject("Label"); lab.transform.SetParent(_float, false); lab.transform.localPosition = new Vector3(0, 0.25f, 0);
                lab.transform.localRotation = Quaternion.Euler(0, 180, 0);
                _label = lab.AddComponent<TextMesh>();
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                _label.font = font; _label.fontSize = 48; _label.characterSize = 0.03f; _label.anchor = TextAnchor.MiddleCenter;
                _label.text = ItemName(show); _label.color = new Color(1f, 0.95f, 0.75f);
                lab.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                lab.AddComponent<FaceCamera>();   // sandığın hansı tərəfindən baxılsa da düz oxunsun
            }
            AnimateFloat(phase);
        }

        void AnimateFloat(BoxPhase phase)
        {
            if (!_float) return;
            float y = phase == BoxPhase.Spinning ? 0.9f + Mathf.Clamp01((Time.time % 4.2f) / 4.2f) * 0.35f : 1.25f;
            _float.localPosition = new Vector3(0, y + Mathf.Sin(Time.time * 2f) * 0.03f, 0.5f);
        }

        static GameObject Prim(Transform parent, PrimitiveType t, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            var m = Resources.Load<Material>("FX/M_Base");
            if (m) { var r = go.GetComponent<Renderer>(); r.sharedMaterial = m; var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", c); r.SetPropertyBlock(mpb); }
            return go;
        }

        static GameObject Teddy(Transform parent)
        {
            var root = new GameObject("Teddy"); root.transform.SetParent(parent, false);
            var brown = new Color(0.42f, 0.28f, 0.16f);
            Prim(root.transform, PrimitiveType.Sphere, new Vector3(0.22f, 0.26f, 0.18f), brown);
            var head = Prim(root.transform, PrimitiveType.Sphere, Vector3.one * 0.16f, brown); head.transform.localPosition = new Vector3(0, 0.2f, 0);
            var e1 = Prim(root.transform, PrimitiveType.Sphere, Vector3.one * 0.06f, brown); e1.transform.localPosition = new Vector3(-0.06f, 0.28f, 0);
            var e2 = Prim(root.transform, PrimitiveType.Sphere, Vector3.one * 0.06f, brown); e2.transform.localPosition = new Vector3(0.06f, 0.28f, 0);
            return root;
        }
    }
}
