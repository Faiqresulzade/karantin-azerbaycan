// Baku Quarantine - birinci şəxs görünüşü (viewmodel), atəş effektləri, izlər.
// Model sırası: Resources/Weapons/<key>/View (import olunan əllər+silah, Animator) -> Blender sinif modeli -> primitivlər.
// Import olunan modelin Animator-u varsa bu parametrlər ötürülür: Fire (trigger), Reload (bool), ReloadSpeed (float),
// Sprint (bool), Ads (float), Knife (trigger), Throw (trigger), Draw (trigger), Move (float). Bax docs/ASSETS.md.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class WeaponSystem
    {
        int _viewWeapon = -99; bool _viewUpg;
        Transform _view, _viewPivot, _muzzle, _knifeModel, _grenadeModel, _flashMesh;
        // qoşa tapança (gücləndirilmiş Ko-9): sol əldə ikinci nüsxə, öz lüləsi, alovu və geri təpməsi
        Transform _viewL, _muzzleL, _flashMeshL; Light _flashL;
        float _kickL, _flashUntilL; bool _fireLeft, _viewKastet;
        Animator _viewAnim;
        FpArms _arms; GripStyle _styleL;
        WeaponRig _rig; Transform _gripLRest;
        Light _flash;
        float _flashUntil, _bobPhase, _sprintBlend;
        Vector2 _sway;
        bool _animReloading;
        static Material _baseMat, _emisMat;
        static readonly int P_Fire = Animator.StringToHash("Fire"), P_Reload = Animator.StringToHash("Reload"),
            P_ReloadSpeed = Animator.StringToHash("ReloadSpeed"), P_Sprint = Animator.StringToHash("Sprint"), P_Ads = Animator.StringToHash("Ads"),
            P_Knife = Animator.StringToHash("Knife"), P_Throw = Animator.StringToHash("Throw"), P_Draw = Animator.StringToHash("Draw"), P_Move = Animator.StringToHash("Move");

        static Material BaseMat => _baseMat ? _baseMat : (_baseMat = Resources.Load<Material>("FX/M_Base"));
        static Material EmisMat => _emisMat ? _emisMat : (_emisMat = Resources.Load<Material>("FX/M_Emissive"));

        void EnsureViewmodel()
        {
            int id = CurrentWeaponId; bool upg = CurrentUpgraded;
            if (_view != null && _viewWeapon == id && _viewUpg == upg && _viewKastet == HasKastet.Value) return;
            if (_viewPivot != null) Destroy(_viewPivot.gameObject);
            _viewWeapon = id; _viewUpg = upg; _viewKastet = HasKastet.Value;
            _viewL = null; _muzzleL = null; _flashMeshL = null; _flashL = null; _kickL = 0f;
            _arms = null; _rig = null; _gripLRest = null;
            var d = Weapons.Get(id);

            _viewPivot = new GameObject("ViewPivot").transform;
            _viewPivot.SetParent(_ctrl.Cam.transform, false);
            _view = new GameObject("Viewmodel_" + d.Key).transform;
            _view.SetParent(_viewPivot, false);
            _viewAnim = null;

            float len = d.Class switch { WeaponClass.Pistol => 0.2f, WeaponClass.Smg => 0.38f, WeaponClass.Shotgun => 0.7f, WeaponClass.Lmg => 0.75f, WeaponClass.Sniper => 0.85f, WeaponClass.Launcher => 0.8f, WeaponClass.Wonder => 0.3f, _ => 0.65f };
            float h = d.Class == WeaponClass.Lmg ? 0.11f : 0.08f;
            var tint = upg ? Color.Lerp(d.Tint, new Color(0.4f, 0.1f, 0.6f), 0.6f) : d.Tint;
            var model = ArtLibrary.WeaponView(d);
            bool imported = ArtLibrary.HasImportedView(d);
            if (model != null)
            {
                var vm = Instantiate(model, _view, false);
                vm.transform.localPosition = Vector3.zero; vm.transform.localRotation = Quaternion.identity;
                foreach (var c in vm.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var r in vm.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _viewAnim = vm.GetComponentInChildren<Animator>();
                if (!imported) Recolor(vm, tint, upg);
                if (upg) AddCamo(vm);                       // təkmilləşdirilmiş silahın canlı kamuflyajı
                var mz = vm.GetComponentsInChildren<Transform>(true);
                foreach (var t in mz) if (t.name == "Muzzle" || t.name == "muzzle") { _muzzle = t; break; }
                // birinci şəxs qollar (oyunçunun öz personajı) - əllər silahın tutacaqlarına IK ilə
                if (imported)
                {
                    var ph = GetComponent<PlayerHealth>();
                    var armsPf = ArtLibrary.FirstPersonArms(ph != null ? ph.Character : null);
                    if (armsPf != null)
                    {
                        _styleL = FpArms.MakeGrips(_view, d, out var gr, out var gl);
                        _wGripR = gr;
                        _arms = FpArms.Rig(armsPf, _viewPivot);
                        if (_arms != null) { _arms.GripR = gr; _arms.GripL = gl; _arms.StyleL = _styleL; }
                    }
                }
                // klassik qoşa tapança: gücləndirilmiş Ko-9 - sol əldə eyni model, sol əl onun tutacağında
                if (upg && d.DualWieldUpg)
                {
                    _viewL = new GameObject("ViewmodelL_" + d.Key).transform;
                    _viewL.SetParent(_viewPivot, false);
                    var vl = Instantiate(model, _viewL, false);
                    vl.transform.localPosition = Vector3.zero; vl.transform.localRotation = Quaternion.identity;
                    foreach (var cl in vl.GetComponentsInChildren<Collider>()) Destroy(cl);
                    foreach (var rr in vl.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    foreach (var an in vl.GetComponentsInChildren<Animator>()) an.enabled = false;
                    if (!imported) Recolor(vl, tint, upg);
                    AddCamo(vl);
                    foreach (var tr in vl.GetComponentsInChildren<Transform>(true)) if (tr.name == "Muzzle" || tr.name == "muzzle") { _muzzleL = tr; break; }
                    if (_arms != null && _wGripR != null)
                    {
                        var gl2 = new GameObject("GripL2").transform; gl2.SetParent(_viewL, false);
                        gl2.localPosition = _wGripR.localPosition;
                        _arms.GripL = gl2; _arms.StyleL = _styleL = GripStyle.Grip;
                    }
                }
            }
            else
            {
                Part(PrimitiveType.Cube, new Vector3(0, 0, len * 0.5f), new Vector3(0.05f, h, len), tint);
                Part(PrimitiveType.Cube, new Vector3(0, -0.07f, len * 0.25f), new Vector3(0.04f, 0.1f, 0.05f), tint * 0.7f);
                if (d.Class != WeaponClass.Pistol && d.Class != WeaponClass.Wonder)
                    Part(PrimitiveType.Cube, new Vector3(0, -0.07f, len * 0.55f), new Vector3(0.035f, 0.12f, 0.06f), tint * 0.6f);
                Part(PrimitiveType.Cylinder, new Vector3(0, 0.01f, len + 0.06f), new Vector3(0.025f, 0.08f, 0.025f), tint * 0.5f, Quaternion.Euler(90, 0, 0));
                if (d.IsWonder)
                    Part(PrimitiveType.Sphere, new Vector3(0, 0.05f, len * 0.4f), Vector3.one * 0.07f, d.Tint, Quaternion.identity, true);
            }
            {
                // hərəkət edən hissələr + doldurma hərəkəti (qoşa tapançada sol əl silahdadır - sadə enmə)
                _gripLRest = _arms != null ? _arms.GripL : null;
                var (sk, _) = ShellFor(d, true);
                _rig = _viewL != null ? null : new WeaponRig(_view, d, upg, _gripLRest, sk != null ? ShellMesh(sk) : null, AmmoMat, d.Class == WeaponClass.Launcher ? 0.10f : d.Key == "beshatan" ? 0.040f : 0.065f);
            }
            _viewB = FpArms.LocalBounds(_view);      // giliz pəncərəsi buradan (hər atəşdə bütün mesh-ləri dolaşmasın)
            if (_muzzle == null || !_muzzle.IsChildOf(_view))
            {
                _muzzle = new GameObject("Muzzle").transform;
                _muzzle.SetParent(_view, false);
                _muzzle.localPosition = new Vector3(0, 0.01f, len + 0.14f);
            }
            var flashQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(flashQuad.GetComponent<Collider>());
            flashQuad.name = "Flash";
            flashQuad.transform.SetParent(_muzzle, false);
            flashQuad.transform.localScale = Vector3.one * FlashSize;
            var fr = flashQuad.GetComponent<Renderer>();
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var fm = BakuQuarantine.Gameplay.HitFx.MuzzleMat(d.IsWonder ? Color.Lerp(d.Tint, Color.white, 0.25f) : Color.white); if (fm != null) fr.sharedMaterial = fm;
            _flash = _muzzle.gameObject.GetComponent<Light>();
            if (_flash == null) _flash = _muzzle.gameObject.AddComponent<Light>();
            _flash.type = LightType.Point; _flash.range = 6f; _flash.intensity = 3f; _flash.color = d.IsWonder ? d.Tint : new Color(1f, 0.75f, 0.4f);
            _flash.shadows = LightShadows.None; _flash.enabled = false;
            flashQuad.SetActive(false);
            _flashMesh = flashQuad.transform;
            if (_viewL != null)
            {
                if (_muzzleL == null)
                {
                    _muzzleL = new GameObject("MuzzleL").transform; _muzzleL.SetParent(_viewL, false);
                    _muzzleL.localPosition = _view.InverseTransformPoint(_muzzle.position);
                }
                _flashMeshL = Instantiate(flashQuad, _muzzleL, false).transform;
                var lfl = new GameObject("FlashL"); lfl.transform.SetParent(_muzzleL, false);
                _flashL = lfl.AddComponent<Light>();
                _flashL.type = LightType.Point; _flashL.range = 6f; _flashL.intensity = 3f; _flashL.color = _flash.color;
                _flashL.shadows = LightShadows.None; _flashL.enabled = false;
            }

            // bıçaq və qumbara (görünüşdə ayrıca, animasiya ilə çıxır)
            // real modellər (Resources/Weapons/Equip): bıçaq tiyəsi +Z, qumbara ~9 sm; yoxdursa primitiv
            _knifeModel = new GameObject("Knife").transform; _knifeModel.SetParent(_viewPivot, false);
            if (_viewKastet)
            {
                // elektrik kasteti: model (Weapons/Equip/knuckles) yoxdursa dörd halqa; mavi parıltı
                if (!AttachEquip(_knifeModel, "knuckles", Vector3.zero))
                    for (int i = 0; i < 4; i++)
                        PartOn(_knifeModel, PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.033f + i * 0.022f), new Vector3(0.024f, 0.006f, 0.024f), new Color(0.78f, 0.62f, 0.3f), Quaternion.Euler(0, 0, 90), false, 0.85f);
                var glow = new GameObject("GalvaGlow").AddComponent<Light>();
                glow.transform.SetParent(_knifeModel, false);
                glow.type = LightType.Point; glow.range = 1.3f; glow.intensity = 2.2f; glow.color = new Color(0.4f, 0.7f, 1f); glow.shadows = LightShadows.None;
            }
            else if (!AttachEquip(_knifeModel, "knife", new Vector3(0, 0, 0.1f)))
            {
                PartOn(_knifeModel, PrimitiveType.Cube, new Vector3(0, 0, 0.12f), new Vector3(0.012f, 0.03f, 0.2f), HasBowie.Value ? new Color(0.75f, 0.75f, 0.78f) : new Color(0.55f, 0.56f, 0.58f), Quaternion.identity, false, 0.8f);
                PartOn(_knifeModel, PrimitiveType.Cube, new Vector3(0, 0, -0.02f), new Vector3(0.025f, 0.035f, 0.1f), new Color(0.12f, 0.08f, 0.05f), Quaternion.identity, false, 0.1f);
            }
            _knifeModel.gameObject.SetActive(false);
            _grenadeModel = new GameObject("Grenade").transform; _grenadeModel.SetParent(_viewPivot, false);
            if (!AttachEquip(_grenadeModel, "frag", Vector3.zero))
                PartOn(_grenadeModel, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.07f, 0.09f, 0.07f), new Color(0.22f, 0.26f, 0.18f), Quaternion.identity, false, 0.3f);
            _grenadeModel.gameObject.SetActive(false);

            _switchUntil = Mathf.Max(_switchUntil, Time.time + 0.35f);
            if (_viewAnim) _viewAnim.SetTrigger(P_Draw);
        }

        void Recolor(GameObject vm, Color tint, bool upg)
        {
            foreach (var r in vm.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name : "";
                    bool glow = n.Contains("Glow");
                    var src = glow ? EmisMat : BaseMat;
                    if (!src) continue;
                    var m = new Material(src);
                    Color c = n.Contains("GunMetal") ? tint : n.Contains("GunWood") ? new Color(0.3f, 0.16f, 0.07f) : glow ? (upg ? new Color(0.7f, 0.3f, 1f) : new Color(0.2f, 1f, 0.45f)) : new Color(0.06f, 0.06f, 0.065f);
                    m.SetColor("_BaseColor", c);
                    if (glow) m.SetColor("_EmissionColor", c * 4f);
                    m.SetFloat("_Smoothness", n.Contains("GunWood") ? 0.25f : 0.5f);
                    m.SetFloat("_Metallic", n.Contains("GunWood") ? 0f : 0.65f);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>Prosedur animasiya (import olunan Animator varsa parametrlər də ötürülür).</summary>
        void UpdateViewmodel()
        {
            if (_viewPivot == null) return;
            float dt = Time.deltaTime;
            _kick = Mathf.MoveTowards(_kick, 0f, dt * 6f);
            _kickL = Mathf.MoveTowards(_kickL, 0f, dt * 6f);
            bool sprint = _motor != null && _motor.IsSprinting;
            float move = _motor != null ? _motor.MoveAmount : 0f;
            // qaçışa yumşaq keçid (əvvəl silah bir kadrda 28° fırlanırdı, qollar ayrı pozaya keçib qırılırdı)
            _sprintBlend = Mathf.MoveTowards(_sprintBlend, sprint ? 1f : 0f, dt * (sprint ? 5f : 7f));
            float sb = Mathf.SmoothStep(0f, 1f, _sprintBlend);
            _bobPhase += dt * Mathf.Lerp(8f, 12f, sb) * Mathf.Max(0.15f, move);

            bool dual = _viewL != null;      // qoşa tapança: nişanda da mərkəzə gəlmir, iki silah yan-yana
            var cd = Weapons.Get(_viewWeapon < 0 ? 0 : _viewWeapon);
            var hip = dual ? new Vector3(0.14f, -0.128f, 0.44f) : WeaponRig.Hip(cd);
            Vector3 ads; Quaternion adsRot;
            if (dual) { ads = new Vector3(0.10f, -0.105f, 0.40f); adsRot = Quaternion.identity; } else WeaponRig.Ads(cd, out ads, out adsRot);
            float ab = Mathf.SmoothStep(0f, 1f, _adsBlend);
            var pos = Vector3.Lerp(hip, ads, ab) + new Vector3(0, 0, -_kick * Mathf.Lerp(0.055f, 0.03f, ab));
            float bobAmp = (1f - _adsBlend * 0.85f) * move;
            pos += new Vector3(Mathf.Sin(_bobPhase) * 0.012f, Mathf.Abs(Mathf.Cos(_bobPhase)) * 0.01f, 0) * bobAmp;
            var rot = Quaternion.Slerp(Quaternion.identity, adsRot, ab) * Quaternion.Euler(-_kick * Mathf.Lerp(5f, 1.2f, ab), 0, _kickRoll * _kick);
            if (_rig != null)
            {
                bool rlNow = IsReloading;
                _rig.Tick(dt, rlNow ? ReloadProgress : -1f, ReloadAddFrac, _reloadEmpty, Clip, SegPhase);
                pos += _rig.PosOffset; rot *= _rig.RotOffset;
                if (rlNow) sb *= 0.35f;                            // qaçarkən doldurma: silah görünən yerdə qalır
                if (_arms != null) { _arms.GripL = _rig.HandBusy ? _rig.Hand : _gripLRest; _arms.StyleL = _rig.HandBusy ? _rig.HandStyle : _styleL; }
            }
            else if (IsReloading) { float s = Mathf.Sin(ReloadProgress * Mathf.PI); pos += new Vector3(0, -0.2f * s, -0.03f * s); rot *= Quaternion.Euler(25f * s, 0f, 0f); }
            if (sb > 0f)
            {
                // klassik qaçışı: silah aşağı və bir az içəri əyilir, lülə yerə baxır; addımla yüngül səkkiz hərəkəti.
                // Kiçik yan fırlanma - sol əl IK ilə ön tutacağa çatır, qol uzanıb qırılmır.
                pos += new Vector3(-0.03f, -0.05f, -0.04f) * sb
                     + new Vector3(Mathf.Sin(_bobPhase) * 0.018f, Mathf.Sin(_bobPhase * 2f) * 0.008f, 0) * sb * move;
                rot *= Quaternion.Euler(22f * sb, -12f * sb, 16f * sb);
            }
            if (IsSwitching) pos += new Vector3(0, -0.25f * Mathf.Clamp01((_switchUntil - Time.time) / 0.45f), 0);
            if (HandsBusy || _motor.IsMantling) pos += new Vector3(0, -0.3f, 0);
            // bıçaq zərbəsi
            float k = KnifeAnim;
            bool knifeVis = k < 1f;
            if (knifeVis) pos += new Vector3(0.05f, -0.18f * Mathf.Sin(k * Mathf.PI), 0);
            if (_knifeModel)
            {
                _knifeModel.gameObject.SetActive(knifeVis);
                if (knifeVis)
                {
                    float a = Mathf.Sin(k * Mathf.PI);
                    if (_viewKastet)
                    {
                        // kastet: düz irəli yumruq (halqalar sırası üfüqi)
                        _knifeModel.localPosition = new Vector3(0.1f - 0.07f * a, -0.13f + 0.05f * a, 0.2f + 0.32f * a);
                        _knifeModel.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    }
                    else
                    {
                        _knifeModel.localPosition = new Vector3(0.12f - 0.2f * k, -0.12f + 0.05f * a, 0.25f + 0.18f * a);
                        _knifeModel.localRotation = Quaternion.Euler(10f, -60f + 120f * k, -20f);
                    }
                }
            }
            // qumbara
            bool gVis = _cooking || Time.time < _throwUntil && !_throwAxe;
            if (_grenadeModel)
            {
                _grenadeModel.gameObject.SetActive(gVis);
                if (gVis)
                {
                    float t = _cooking ? 0f : 1f - Mathf.Clamp01((_throwUntil - Time.time) / 0.45f);
                    _grenadeModel.localPosition = Vector3.Lerp(new Vector3(-0.18f, -0.08f, 0.3f), new Vector3(-0.05f, 0.1f, 0.9f), t);
                }
                if (gVis) pos += new Vector3(0, -0.15f, 0);
            }
            UpdateAxeView(ref pos);
            // içki: silah aşağı enir, şüşə ağıza qalxır (sağ əl IK ilə şüşədə)
            float du = DrinkProgress;
            bool drinking = du >= 0f && du < 1f;
            if (drinking)
            {
                float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(du / 0.15f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((du - 0.85f) / 0.15f)));
                pos += new Vector3(0.02f, -0.42f, -0.08f) * down;
                rot *= Quaternion.Euler(25f * down, 0f, 0f);
            }
            UpdateBottle(du, drinking);
            // silah ətaləti: baxış dönəndə silah bir az geri qalır (çəki hissi); yerə enəndə silah da enir
            var ld = _ctrl != null ? _ctrl.LastLook : Vector2.zero;
            float swayK = 1f - _adsBlend * 0.8f;
            var swayT = new Vector2(Mathf.Clamp(-ld.x * 0.6f, -4f, 4f), Mathf.Clamp(ld.y * 0.6f, -4f, 4f)) * swayK;
            _sway = Vector2.Lerp(_sway, swayT, 1f - Mathf.Exp(-dt * 10f));
            rot *= Quaternion.Euler(_sway.y, _sway.x, _sway.x * 0.5f);
            pos += new Vector3(_sway.x * 0.0025f, _sway.y * 0.002f, 0f);
            if (_ctrl != null) pos.y += _ctrl.LandDip * 0.35f;
            if (ScopeView) pos.y -= 3f;                              // dürbün görünüşü: silah çərçivədən çıxır
            _view.localPosition = pos;
            _view.localRotation = rot;
            if (_viewL != null)
            {
                // sol tapança: sağın güzgü yerində, öz geri təpməsi ilə
                _viewL.localPosition = new Vector3(-pos.x, pos.y, pos.z + (_kick - _kickL) * 0.06f);
                var rotL = Quaternion.Euler(-_kickL * 6f, 0f, 0f);
                if (sb > 0f) rotL *= Quaternion.Euler(22f * sb, 12f * sb, -16f * sb);
                _viewL.localRotation = rotL;
            }

            // qızmış lülə: uzun atəş bitəndə bir-iki saniyə tüstülənir
            if (_heat > 0f)
            {
                bool hot = _heat > 0.55f && !IsFiring; _heat = Mathf.Max(0f, _heat - dt * (hot ? 0.45f : 0.25f));
                if (hot && _muzzle != null && Time.time >= _wispAt) { _wispAt = Time.time + 0.055f; BakuQuarantine.Gameplay.HitFx.BarrelWisp(_muzzle.position); }
            }
            bool flashOn = Time.time < _flashUntil;
            if (_flash && _flash.enabled != flashOn) _flash.enabled = flashOn;
            ShowFlash(_flashMesh, flashOn);
            bool flashOnL = Time.time < _flashUntilL;
            if (_flashL && _flashL.enabled != flashOnL) _flashL.enabled = flashOnL;
            ShowFlash(_flashMeshL, flashOnL);

            if (_viewAnim)
            {
                _viewAnim.SetBool(P_Sprint, sprint);
                _viewAnim.SetFloat(P_Ads, _adsBlend);
                _viewAnim.SetFloat(P_Move, move);
                bool rl = IsReloading;
                if (rl != _animReloading)
                {
                    _animReloading = rl;
                    _viewAnim.SetBool(P_Reload, rl);
                    _viewAnim.SetFloat(P_ReloadSpeed, rl ? CurrentDef.Reload / Mathf.Max(0.05f, _reloadDur) : 1f);
                }
            }
            UpdateAttachVisual();
        }

        // ---------------------------------------------------------------- təkmil kamuflyaj
        static Material _camoMat;
        internal static void AddCamo(GameObject root)
        {
            if (_camoMat == null) _camoMat = Resources.Load<Material>("FX/M_UpgradeCamo");
            if (_camoMat == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                var mats = r.sharedMaterials;
                if (System.Array.IndexOf(mats, _camoMat) >= 0) continue;
                var list = new Material[mats.Length + 1];
                mats.CopyTo(list, 0); list[mats.Length] = _camoMat;
                r.sharedMaterials = list;
            }
        }

        // ---------------------------------------------------------------- içki içmə: perk alananda
        public const float DrinkTime = 2.1f;
        float _drinkStart = -100f; int _drinkPerk = -1, _lastPerkSeen = -1;
        Transform _bottle, _bottleGrip, _wGripR;
        bool _gulped1, _gulped2;
        public bool IsDrinking => Time.time - _drinkStart < DrinkTime;
        float DrinkProgress => (Time.time - _drinkStart) / DrinkTime;

        void DetectPerkDrink()
        {
            int mask = _health != null ? _health.PerkMask.Value : 0;
            if (_lastPerkSeen < 0 || _health.Life.Value != LifeState.Alive) { _lastPerkSeen = mask; return; }
            int added = mask & ~_lastPerkSeen;
            _lastPerkSeen = mask;
            if (added == 0 || (added & (added - 1)) != 0) return;      // yalnız tək yeni içki (Kölgə Əkizi/Məzar Daşı bərpası deyil)
            int perk = 0; while ((added >> perk) != 1) perk++;
            _drinkStart = Time.time; _drinkPerk = perk; _gulped1 = _gulped2 = false;
            _reloadEnd = 0; IsAds = false;
            BuildBottle(perk);
            ProcAudio.PlayUi(ProcAudio.BottlePop(), 0.8f);
        }

        void BuildBottle(int perk)
        {
            if (_viewPivot == null) return;
            if (_bottle) Destroy(_bottle.gameObject);
            _bottle = new GameObject("PerkBottle").transform; _bottle.SetParent(_viewPivot, false);
            var c = perk >= 0 && perk < Perks.Colors.Length ? Perks.Colors[perk] : new Color(0.8f, 0.2f, 0.2f);
            var glass = new Material(BaseMat); glass.SetColor("_BaseColor", Color.Lerp(c, Color.black, 0.35f)); glass.SetFloat("_Smoothness", 0.92f); glass.SetFloat("_Metallic", 0.1f);
            var label = new Material(EmisMat); label.SetColor("_BaseColor", c); label.SetColor("_EmissionColor", c * 1.4f);
            var cap = new Material(BaseMat); cap.SetColor("_BaseColor", new Color(0.75f, 0.72f, 0.65f)); cap.SetFloat("_Metallic", 0.9f); cap.SetFloat("_Smoothness", 0.7f);
            void P(PrimitiveType t, Vector3 lp, Vector3 ls, Material m)
            {
                var g = GameObject.CreatePrimitive(t); g.transform.SetParent(_bottle, false);
                g.transform.localPosition = lp; g.transform.localScale = ls;
                Destroy(g.GetComponent<Collider>());
                var mr = g.GetComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            P(PrimitiveType.Cylinder, new Vector3(0, 0, 0), new Vector3(0.055f, 0.065f, 0.055f), glass);          // gövdə (13 sm)
            P(PrimitiveType.Cylinder, new Vector3(0, 0.005f, 0), new Vector3(0.057f, 0.03f, 0.057f), label);       // etiket
            P(PrimitiveType.Cylinder, new Vector3(0, 0.085f, 0), new Vector3(0.025f, 0.025f, 0.025f), glass);      // boğaz
            P(PrimitiveType.Cylinder, new Vector3(0, 0.112f, 0), new Vector3(0.028f, 0.006f, 0.028f), cap);        // qapaq
            _bottleGrip = new GameObject("BottleGrip").transform; _bottleGrip.SetParent(_bottle, false);
            _bottleGrip.localPosition = new Vector3(0.03f, -0.01f, 0f);
            _bottle.gameObject.SetActive(false);
        }

        void UpdateBottle(float du, bool drinking)
        {
            if (_bottle == null) return;
            if (_bottle.gameObject.activeSelf != drinking) _bottle.gameObject.SetActive(drinking);
            if (_arms != null) { bool bt = drinking && _bottleGrip; _arms.GripR = bt ? _bottleGrip : _wGripR; _arms.StyleR = bt ? GripStyle.Bottle : GripStyle.Grip; }
            if (!drinking) return;
            // yol: aşağıdan ağıza (0-0.3), içmə - əyilmə (0.3-0.78), atılır (0.8-1)
            Vector3 low = new Vector3(0.2f, -0.34f, 0.3f), mouth = new Vector3(0.045f, -0.085f, 0.17f), away = new Vector3(0.28f, -0.42f, 0.22f);
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(du / 0.3f));
            float tilt = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((du - 0.3f) / 0.2f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((du - 0.72f) / 0.1f)));
            float b = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((du - 0.8f) / 0.2f));
            _bottle.localPosition = Vector3.Lerp(Vector3.Lerp(low, mouth, a), away, b) + new Vector3(0f, 0.012f, 0f) * Mathf.Sin(du * 40f) * tilt;
            _bottle.localRotation = Quaternion.Euler(-72f * tilt, -10f, 12f - 25f * b);
            if (!_gulped1 && du > 0.45f) { _gulped1 = true; ProcAudio.PlayUi(ProcAudio.Gulp(), 0.7f); }
            if (!_gulped2 && du > 0.62f) { _gulped2 = true; ProcAudio.PlayUi(ProcAudio.Gulp(), 0.7f); }
        }

        void AnimTrigger(int id) { if (_viewAnim) _viewAnim.SetTrigger(id); }
        float _kickRoll, _heat, _wispAt;
        void OnFiredAnim()
        {
            AnimTrigger(P_Fire); _rig?.Fired(); _kickRoll = Random.Range(-2.5f, 2.5f);
            var d = CurrentDef; if (d == null) return;
            if (d.Key == "abseron12") Invoke(nameof(EjectLate), 0.26f);          // sürgü çəkiləndə
            else EjectShell(d);
        }
        void EjectLate() { if (CurrentDef != null && CurrentDef.Key == "abseron12") EjectShell(CurrentDef); }
        void OnKnifeAnim() => AnimTrigger(P_Knife);
        void OnThrowAnim() => AnimTrigger(P_Throw);

        // ---------------------------------------------------------------- gilizlər (AMMO Types, ChamferZone): yalnız yerli oyunçu, hovuz
        const int ShellPool = 14;
        Bounds _viewB;
        static Transform[] _shells; static Vector3[] _shellVel, _shellSpin; static float[] _shellUntil; static int _shellNext;
        static readonly System.Collections.Generic.Dictionary<string, Mesh> _shellMesh = new System.Collections.Generic.Dictionary<string, Mesh>();
        static Material _shellMat;

        /// <param name="prop">doldurmada əldə görünən patron (revolver və qoşalülə də daxil)</param>
        static (string key, float len) ShellFor(WeaponDef d, bool prop = false) => d.Class switch
        {
            WeaponClass.Launcher => (prop ? "Shell12G" : null, 0.1f),
            WeaponClass.Shotgun => (d.Key == "olimp" && !prop ? null : "Shell12G", 0.07f),
            WeaponClass.Pistol => d.Key == "hakim" ? (prop ? "Shell12G" : null, 0.065f) : (d.Key == "beshatan" && !prop ? null : "Shell9mm", 0.029f),     // revolver giliz atmır
            WeaponClass.Smg => ("Shell9mm", 0.029f),
            WeaponClass.Sniper => ("Shell308", 0.071f),
            WeaponClass.Rifle or WeaponClass.Lmg => (d.Key == "xezer" || d.Key == "baki74" || d.Key == "bayil" ? "Shell762" : "Shell556", 0.056f),
            _ => (null, 0f),
        };

        static Material AmmoMat
        {
            get
            {
                if (_shellMat != null) return _shellMat;
                var baseMat = BaseMat;
                _shellMat = baseMat != null ? new Material(baseMat) { name = "M_Ammo" } : null;
                if (_shellMat != null)
                {
                    _shellMat.SetColor("_BaseColor", Color.white);
                    var al = ArtLibrary.Load<Texture2D>("FX/T_Ammo_Albedo"); if (al) _shellMat.SetTexture("_BaseMap", al);
                    var nm = ArtLibrary.Load<Texture2D>("FX/T_Ammo_Normal"); if (nm) { _shellMat.SetTexture("_BumpMap", nm); _shellMat.EnableKeyword("_NORMALMAP"); }
                    var ms = ArtLibrary.Load<Texture2D>("FX/T_Ammo_MS"); if (ms) { _shellMat.SetTexture("_MetallicGlossMap", ms); _shellMat.EnableKeyword("_METALLICSPECGLOSSMAP"); _shellMat.SetFloat("_Smoothness", 1f); }
                }
                return _shellMat;
            }
        }

        static Mesh ShellMesh(string key)
        {
            if (_shellMesh.TryGetValue(key, out var m)) return m;
            var go = ArtLibrary.Load<GameObject>("FX/" + key);
            var mf = go != null ? go.GetComponentInChildren<MeshFilter>() : null;
            m = mf != null ? mf.sharedMesh : null;
            _shellMesh[key] = m;
            return m;
        }

        static void EnsureShells()
        {
            if (_shells != null && _shells[0] != null) return;
            _shells = new Transform[ShellPool]; _shellVel = new Vector3[ShellPool]; _shellSpin = new Vector3[ShellPool]; _shellUntil = new float[ShellPool];
            var root = new GameObject("Shells"); DontDestroyOnLoad(root); root.AddComponent<ShellTicker>();
            for (int i = 0; i < ShellPool; i++)
            {
                var g = new GameObject("Shell", typeof(MeshFilter), typeof(MeshRenderer));
                g.transform.SetParent(root.transform, false);
                var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = AmmoMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                g.SetActive(false); _shells[i] = g.transform;
            }
        }

        void EjectShell(WeaponDef d)
        {
            if (d.Ballistic) return;
            var (key, len) = ShellFor(d);
            if (key == null || _view == null || _ctrl == null) return;
            var mesh = ShellMesh(key);
            if (mesh == null) return;
            EnsureShells();
            int k = _shellNext; _shellNext = (_shellNext + 1) % ShellPool;
            var t = _shells[k];
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            float ext = Mathf.Max(mesh.bounds.size.x, Mathf.Max(mesh.bounds.size.y, mesh.bounds.size.z));
            t.localScale = Vector3.one * (ext > 1e-5f ? len / ext : 1f);
            var b = _viewB;
            var port = _view.TransformPoint(new Vector3(b.center.x + b.extents.x * 0.6f, b.max.y - b.size.y * 0.25f, b.min.z + b.size.z * 0.45f));
            t.SetPositionAndRotation(port, _view.rotation * Quaternion.Euler(0, 90, 0));
            var right = _view.right; var up = _view.up;
            _shellVel[k] = right * Random.Range(1.6f, 2.4f) + up * Random.Range(1.2f, 1.8f) - _view.forward * Random.Range(0f, 0.4f);
            _shellSpin[k] = new Vector3(Random.Range(-900f, 900f), Random.Range(-300f, 300f), Random.Range(400f, 1200f));
            _shellUntil[k] = Time.time + 0.9f;
            t.gameObject.SetActive(true);
        }

        sealed class ShellTicker : MonoBehaviour
        {
            void LateUpdate()
            {
                if (_shells == null) return;
                float dt = Time.deltaTime, now = Time.time;
                for (int i = 0; i < _shells.Length; i++)
                {
                    var t = _shells[i];
                    if (t == null || !t.gameObject.activeSelf) continue;
                    if (now >= _shellUntil[i]) { t.gameObject.SetActive(false); continue; }
                    _shellVel[i] += Physics.gravity * dt;
                    t.position += _shellVel[i] * dt;
                    t.rotation *= Quaternion.Euler(_shellSpin[i] * dt);
                }
            }
        }

        const float FlashSize = 0.3f;
        /// <summary>Lülə alovu kameraya baxır; hər atəşdə bucağı və ölçüsü başqadır.</summary>
        void ShowFlash(Transform f, bool on)
        {
            if (!f) return;
            if (f.gameObject.activeSelf != on)
            {
                f.gameObject.SetActive(on);
                if (on)
                {
                    float k = FlashSize * Random.Range(0.75f, 1.2f) * (1f - _adsBlend * 0.35f); var ls = f.parent.lossyScale;     // nişanda görüntünü tutmasın
                    f.localScale = new Vector3(k / Mathf.Max(0.01f, Mathf.Abs(ls.x)), k / Mathf.Max(0.01f, Mathf.Abs(ls.y)), 1f);
                    _flashRoll = Random.Range(0f, 360f);
                }
            }
            if (on && _ctrl != null && _ctrl.Cam != null) f.rotation = _ctrl.Cam.transform.rotation * Quaternion.Euler(0f, 0f, _flashRoll);
        }
        float _flashRoll;

        // ---------------------------------------------------------------- iz və zərbə effektləri (hovuz)
        // Əvvəl hər güllə üçün yeni GameObject + LineRenderer + Material yaradılıb silinirdi, zərbə izi isə hər dəfə yeni
        // Quad primitivi idi (8 s yaşayırdı) - avtomatda saniyədə onlarla ayrılma və GC ilişmələri. İndi sabit hovuzlar.
        const int TracerPool = 16, ImpactPool = 48;
        static LineRenderer[] _tracers;
        static float[] _tracerUntil;
        static int _tracerNext;
        static Transform[] _impacts;
        static int _impactNext;
        static Material _tracerMat, _impactMat;
        static readonly System.Collections.Generic.Dictionary<int, Material> _wonderMats = new System.Collections.Generic.Dictionary<int, Material>();
        static GameObject _fxRoot;

        static void EnsureFxPools()
        {
            if (_fxRoot != null) return;
            _fxRoot = new GameObject("WeaponFxPool");             // səhnə ilə birlikdə silinir, növbəti xəritədə yenidən qurulur
            _tracers = new LineRenderer[TracerPool]; _tracerUntil = new float[TracerPool];
            if (_tracerMat == null) _tracerMat = BakuQuarantine.Gameplay.HitFx.TracerMat();
            for (int i = 0; i < TracerPool; i++)
            {
                var go = new GameObject("Tracer" + i);
                go.transform.SetParent(_fxRoot.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2; lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                lr.sharedMaterial = _tracerMat;
                lr.enabled = false;
                _tracers[i] = lr;
            }
            if (_impactMat == null) _impactMat = BakuQuarantine.Gameplay.HitFx.HoleMat();
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            _impacts = new Transform[ImpactPool];
            for (int i = 0; i < ImpactPool; i++)
            {
                var go = new GameObject("Hole" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(_fxRoot.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = quad;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = _impactMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                go.transform.localScale = Vector3.one * 0.085f;
                go.SetActive(false);
                _impacts[i] = go.transform;
            }
            _fxRoot.AddComponent<FxPoolTicker>();
        }

        static Transform _warmHole;
        static float _warmHoleUntil;

        /// <summary>Hovuzları yaradır və iz/güllə izini bir kadrlıq göstərir ki, şeyderləri isinsin (ShaderWarmup).</summary>
        public static void WarmupFx(Vector3 a, Vector3 b)
        {
            EnsureFxPools(); EnsureShells();
            Tracer(a, b, false, Color.white);
            var n = (a - b).normalized;
            ImpactFx(a + (b - a).normalized * 1.2f, n);
            BakuQuarantine.Gameplay.HitFx.Warm(a + (b - a).normalized * 1.5f);
            _warmHole = _impacts[(_impactNext + ImpactPool - 1) % ImpactPool];
            _warmHoleUntil = Time.time + 0.5f;
        }

        static void Tracer(Vector3 a, Vector3 b, bool wonder, Color wonderTint)
        {
            EnsureFxPools();
            int i = _tracerNext; _tracerNext = (_tracerNext + 1) % TracerPool;
            var lr = _tracers[i];
            if (lr == null) return;
            lr.SetPosition(0, a); lr.SetPosition(1, b);
            lr.startWidth = wonder ? 0.02f : 0.012f; lr.endWidth = wonder ? 0.12f : 0.03f;       // iz lülədə nazikdir: möcüzə silahda 8 sm enli başlanğıc kameraya yaxın ağ konus kimi görünürdü
            lr.startColor = wonder ? Color.white : new Color(1f, 0.82f, 0.5f, 0f); lr.endColor = wonder ? Color.white : new Color(1f, 0.82f, 0.5f, 0.7f);
            if (wonder)
            {
                int key = ((int)(wonderTint.r * 255) << 16) | ((int)(wonderTint.g * 255) << 8) | (int)(wonderTint.b * 255);
                if (!_wonderMats.TryGetValue(key, out var m) || m == null)
                {
                    m = BakuQuarantine.Gameplay.Fx.BeamMat(wonderTint); if (m == null) m = _tracerMat;
                    _wonderMats[key] = m;
                }
                lr.sharedMaterial = m;
            }
            else lr.sharedMaterial = _tracerMat;
            lr.enabled = true;
            _tracerUntil[i] = Time.time + (wonder ? 0.12f : 0.05f);
        }

        static void ImpactFx(Vector3 p, Vector3 n)
        {
            EnsureFxPools();
            var t = _impacts[_impactNext]; _impactNext = (_impactNext + 1) % ImpactPool;
            if (t == null) return;
            t.SetPositionAndRotation(p + n * 0.01f, Quaternion.LookRotation(-n));
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        }

        /// <summary>İzlərin vaxtı bitəndə söndürür (hovuz kökündə bir komponent).</summary>
        sealed class FxPoolTicker : MonoBehaviour
        {
            void LateUpdate()
            {
                if (_tracers == null) return;
                float now = Time.time;
                if (_warmHole != null && now >= _warmHoleUntil) { _warmHole.gameObject.SetActive(false); _warmHole = null; }
                for (int i = 0; i < _tracers.Length; i++)
                    if (_tracers[i] != null && _tracers[i].enabled && now >= _tracerUntil[i]) _tracers[i].enabled = false;
            }
            void OnDestroy() { if (_fxRoot == gameObject) _fxRoot = null; }
        }

        // ---------------------------------------------------------------- atılan bıçaq: tiyə uçur, divara sancılır
        static void BladeFx(Vector3 a, Vector3 b)
        {
            var go = new GameObject("FlyingBlade");
            var dir = b - a; if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            go.transform.SetPositionAndRotation(a, Quaternion.LookRotation(dir));
            if (!AttachEquip(go.transform, "knife", Vector3.zero))
            {
                PartOn(go.transform, PrimitiveType.Cube, new Vector3(0, 0, 0.08f), new Vector3(0.012f, 0.03f, 0.16f), new Color(0.6f, 0.62f, 0.65f), Quaternion.identity, false, 0.8f);
                PartOn(go.transform, PrimitiveType.Cube, new Vector3(0, 0, -0.03f), new Vector3(0.022f, 0.03f, 0.06f), new Color(0.1f, 0.1f, 0.1f), Quaternion.identity, false, 0.1f);
            }
            go.AddComponent<FlyingBlade>().Init(a, b);
        }

        sealed class FlyingBlade : MonoBehaviour
        {
            Vector3 _a, _b; float _t0, _dur; bool _landed;
            public void Init(Vector3 a, Vector3 b) { _a = a; _b = b; _t0 = Time.time; _dur = Mathf.Max(0.03f, Vector3.Distance(a, b) / 70f); }
            void Update()
            {
                if (_landed) return;
                float t = Mathf.Clamp01((Time.time - _t0) / _dur);
                transform.position = Vector3.Lerp(_a, _b, t);
                if (t < 1f) return;
                _landed = true;
                var dir = (_b - _a).normalized;
                // divara/yerə dəydisə 8 s sancılı qalır; zombiyə dəydisə (bədənə girdi) yox olur
                if (Physics.Raycast(_b - dir * 0.4f, dir, out var h, 0.8f, Layers.EnvMask, QueryTriggerInteraction.Ignore))
                {
                    transform.position = h.point - dir * 0.11f;
                    Destroy(gameObject, 8f);
                }
                else Destroy(gameObject);
            }
        }

        static bool AttachEquip(Transform parent, string key, Vector3 pos)
        {
            var pf = ArtLibrary.Equipment(key);
            if (pf == null) return false;
            var go = Instantiate(pf, parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = Quaternion.identity;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return true;
        }

        void Part(PrimitiveType t, Vector3 pos, Vector3 scale, Color c, Quaternion? rot = null, bool glow = false)
            => PartOn(_view, t, pos, scale, c, rot ?? Quaternion.identity, glow, 0.45f);

        static void PartOn(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Color c, Quaternion rot, bool glow, float smooth)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localRotation = rot;
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var src = glow ? EmisMat : BaseMat;
            if (src)
            {
                var m = new Material(src);
                m.SetColor("_BaseColor", c);
                if (glow) m.SetColor("_EmissionColor", c * 4f);
                m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0.6f);
                r.sharedMaterial = m;
            }
        }
    }
}
