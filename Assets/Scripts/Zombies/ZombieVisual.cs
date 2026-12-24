// Baku Quarantine - zombinin görünüşü və səsi (hər peer-də). Import olunmuş model varsa (Resources/Characters/Zombies,
// Humanoid + Animator) onu işlədir və parametrləri ötürür: Speed (float), Gait (int 0 yeriş/1 qaçış/2 sprint/3 sürünmə),
// Crawl, Tear, Rise, Climb, Dead, Stunned (bool), Attack (trigger). Yoxdursa primitiv model prosedur animasiya ilə hərəkət edir.
// Parçalanma (qol/baş) GameSettings.Gore = Full olanda göstərilir.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Zombies
{
    public partial class ZombieVisual : MonoBehaviour
    {
        static readonly int P_Speed = Animator.StringToHash("Speed"), P_Gait = Animator.StringToHash("Gait"), P_Crawl = Animator.StringToHash("Crawl"),
            P_Tear = Animator.StringToHash("Tear"), P_Rise = Animator.StringToHash("Rise"), P_Climb = Animator.StringToHash("Climb"),
            P_Dead = Animator.StringToHash("Dead"), P_Stunned = Animator.StringToHash("Stunned"), P_Attack = Animator.StringToHash("Attack"),
            P_AnimSpeed = Animator.StringToHash("AnimSpeed"), P_NomWalk = Animator.StringToHash("NomWalk"), P_NomRun = Animator.StringToHash("NomRun"),
            P_ActSpeed = Animator.StringToHash("ActSpeed"), P_LenRise = Animator.StringToHash("LenRise"), P_LenClimb = Animator.StringToHash("LenClimb"), P_NomSprint = Animator.StringToHash("NomSprint"), P_NomCrawl = Animator.StringToHash("NomCrawl");

        Transform _visual, _torso, _head, _armL, _armR, _legL, _legR;
        Renderer[] _primitiveRenderers;
        Transform _helmet;
        bool _helmetShown = true;
        GameObject _model;
        Animator _anim;
        int _modelVariant = -1;
        AudioSource _audio;
        float _phase, _attackAnim, _fall, _groanAt;
        float _smoothSpeed, _animSpeed = 1f;
        bool _hasAnimSpeed, _hasAct; float _lenRise, _lenClimb, _riseAt; int _riseFx; float _nomWalk, _nomRun, _nomSprint, _nomCrawl;   // klipin öz sürəti (m/s, bu modelin ölçüsündə)
        int _lastAttack;
        byte _lostShown = 255;
        Vector3 _lastPos;

        void Awake()
        {
            _audio = GetComponent<AudioSource>();
            if (_audio != null) { _audio.maxDistance = 42f; _audio.minDistance = 2f; _audio.spread = 60f; }   // BO2: sürü uzaqdan eşidilir
            _visual = transform.Find("Visual");
            if (_visual)
            {
                _torso = _visual.Find("Torso"); _head = _visual.Find("Torso/Head");
                _armL = _visual.Find("Torso/ArmL"); _armR = _visual.Find("Torso/ArmR");
                _legL = _visual.Find("LegL"); _legR = _visual.Find("LegR");
                _primitiveRenderers = _visual.GetComponentsInChildren<Renderer>(true);
            }
        }

        public void ResetVisual()
        {
            if (_rag != null) { RagdollKit.Remove(_rag); _rag = null; }
            _ragTried = false;
            RestoreBones();
            _specialShown = 255;
            _fall = 0f; _attackAnim = 0f; _lostShown = 255; _lastPos = transform.position;
            _groanAt = Time.time + Random.Range(1f, 6f);
            if (_visual) { _visual.localRotation = Quaternion.identity; _visual.localPosition = Vector3.zero; }
            foreach (var t in new[] { _armL, _armR, _head, _legL, _legR }) if (t) t.gameObject.SetActive(true);
            _helmetShown = true;
            if (_anim) { _anim.Rebind(); _anim.Update(0f); }
        }

        void EnsureModel(ZombieAI z)
        {
            int v = z.Variant.Value;
            if (_modelVariant == v || _visual == null) return;
            _modelVariant = v;
            if (_rag != null) { RagdollKit.Remove(_rag); _rag = null; }
            ClearGuestParts();
            if (_model) Destroy(_model);
            _model = null; _anim = null;
            GameObject src = null;
            if (z.IsBoss) src = ArtLibrary.BossModel(Maps.Current.BossKey);
            else
            {
                var set = ArtLibrary.ZombieModels();
                if (set.Length > 0) src = set[v % set.Length];
            }
            bool imported = src != null;
            // primitiv modelin kolliziyaları (HitBox) qalır, import olunmuş model varsa renderləri gizlənir
            if (_primitiveRenderers != null) foreach (var r in _primitiveRenderers) if (r) r.enabled = !imported;
            if (!imported) return;
            _model = Instantiate(src, _visual, false);
            _model.name = "Model";
            _modelBaseScale = _model.transform.localScale; _specialScale = 1f;
            foreach (var c in _model.GetComponentsInChildren<Collider>()) if (c.GetComponent<HitBox>() == null) Destroy(c);
            _anim = _model.GetComponentInChildren<Animator>();
            CacheBones(); AttachEyes(src.name, z.IsBoss); _gibShown = 0; _specialShown = 255;
            _hasAnimSpeed = false; _hasAct = false; _lenRise = _lenClimb = 0f;
            if (_anim != null && _anim.runtimeAnimatorController != null)
            {
                foreach (var p in _anim.parameters) { if (p.nameHash == P_AnimSpeed) _hasAnimSpeed = true; if (p.nameHash == P_ActSpeed) _hasAct = true; }
                if (_hasAct) { _lenRise = _anim.GetFloat(P_LenRise); _lenClimb = _anim.GetFloat(P_LenClimb); }
                if (_hasAnimSpeed)
                {
                    // humanoid klip sürəti normallaşdırılıb: modelin ölçüsünə (humanScale × miqyas) vurulur
                    float k = Mathf.Max(0.1f, _anim.humanScale) * Mathf.Max(0.1f, _anim.transform.lossyScale.y);
                    _nomWalk = _anim.GetFloat(P_NomWalk) * k; _nomRun = _anim.GetFloat(P_NomRun) * k;
                    _nomSprint = _anim.GetFloat(P_NomSprint) * k; _nomCrawl = _anim.GetFloat(P_NomCrawl) * k;
                }
            }
            SetHitboxes(!z.IsDead);
        }

        /// <summary>Zərbə zonaları: import olunmuş modelin HitBox-ları varsa onlar, yoxdursa primitiv modelinki işləyir.</summary>
        public void SetHitboxes(bool on)
        {
            bool modelBoxes = _model != null && _model.GetComponentInChildren<HitBox>(true) != null;
            if (_visual == null) return;
            foreach (var c in _visual.GetComponentsInChildren<Collider>(true))
            {
                bool inModel = _model != null && c.transform.IsChildOf(_model.transform);
                c.enabled = on && (modelBoxes ? inModel : !inModel);
            }
        }

        ZombiePhase _lastPhase = ZombiePhase.Dead;
        float _flinch, _hurtAt, _stepAt; Vector3 _flinchDir; bool _screamed;

        // ---- parçalanma (import olunmuş humanoid model): qopan əzanın sümüyü sıfır miqyas, kəsikdən qan, uçan ət parçası
        Transform _bHead, _bArmL, _bArmR, _bLegL, _bLegR;
        byte _gibShown; ZombieAI _z;
        RagdollKit.Handle _rag; bool _ragTried;

        // ---- xüsusi düşmənlər: görünüş (miqyas, rəng, alov/parıltı, fitil)
        byte _specialShown = 255; GameObject _specialFx; Light _specialLight;
        Vector3 _modelBaseScale = Vector3.one; float _specialScale = 1f, _fuseCueAt; bool _specialTinted;
        static readonly int P_BaseColor = Shader.PropertyToID("_BaseColor");

        static float SpecialScaleOf(byte k) => k == ZombieAI.SpecialExploder ? 1.12f : k == ZombieAI.SpecialJumper ? 0.88f : k == ZombieAI.SpecialHooker ? 1.32f : k == ZombieAI.SpecialVolt ? 1.12f : 1f;

        void ApplySpecial(ZombieAI z)
        {
            byte k = z.Special.Value;
            if (k == _specialShown) return;          // model dəyişəndə EnsureModel, hovuzdan qayıdanda ResetVisual sıfırlayır
            _specialShown = k;
            if (_specialFx) { Destroy(_specialFx); _specialFx = null; }
            if (_specialLight) { Destroy(_specialLight.gameObject); _specialLight = null; }
            ClearGuestParts();
            if (_model != null)
            {
                float s = SpecialScaleOf(k);
                _model.transform.localScale = _modelBaseScale * s;
                // klip sürəti modelin ölçüsünə vurulub: miqyas dəyişəndə nominal sürətlər də dəyişir (ayaqlar sürüşməsin)
                float ratio = s / _specialScale;
                _nomWalk *= ratio; _nomRun *= ratio; _nomSprint *= ratio; _nomCrawl *= ratio;
                _specialScale = s;
            }
            if (k != 0 || _specialTinted)
            {
                var root = _model != null ? _model.transform : _visual;
                MaterialPropertyBlock mpb = null;
                if (k != 0)
                {
                    mpb = new MaterialPropertyBlock();
                    mpb.SetColor(P_BaseColor, k == ZombieAI.SpecialExploder ? new Color(1f, 0.72f, 0.5f)
                        : k == ZombieAI.SpecialBurner ? new Color(0.32f, 0.26f, 0.22f) : k == ZombieAI.SpecialHooker ? new Color(0.42f, 0.36f, 0.28f)
                        : k == ZombieAI.SpecialGhost ? new Color(0.6f, 0.85f, 1.15f) : k == ZombieAI.SpecialVolt ? new Color(0.3f, 0.42f, 0.7f) : new Color(0.78f, 0.9f, 0.72f));
                }
                if (root != null)
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                        if (r is MeshRenderer || r is SkinnedMeshRenderer) r.SetPropertyBlock(mpb);
                _specialTinted = k != 0;
            }
            if (k == 0) return;
            if (k == ZombieAI.SpecialBurner) _specialFx = BakuQuarantine.Gameplay.Vfx.Attach("Burn", transform, Vector3.up * 1.0f, 1f);
            if (k >= ZombieAI.SpecialHooker) BuildGuestParts(k);
            if (k == ZombieAI.SpecialExploder || k == ZombieAI.SpecialBurner || k == ZombieAI.SpecialGhost || k == ZombieAI.SpecialVolt)
            {
                var lg = new GameObject("SpecialLight"); lg.transform.SetParent(transform, false); lg.transform.localPosition = Vector3.up * 1.1f;
                _specialLight = lg.AddComponent<Light>();
                _specialLight.type = LightType.Point; _specialLight.shadows = LightShadows.None;
                _specialLight.color = k == ZombieAI.SpecialGhost ? new Color(0.5f, 0.8f, 1f) : k == ZombieAI.SpecialVolt ? new Color(0.35f, 0.6f, 1f) : k == ZombieAI.SpecialExploder ? new Color(1f, 0.55f, 0.15f) : new Color(1f, 0.45f, 0.1f);
                _specialLight.range = 3.5f; _specialLight.intensity = 1.5f;
            }
        }

        void AnimateSpecial(ZombieAI z)
        {
            byte k = z.Special.Value;
            if (k == 0) return;
            bool alive = !z.IsDead;
            if (_specialLight) _specialLight.enabled = alive;
            if (k >= ZombieAI.SpecialHooker) AnimateGuest(z, alive);
            if (!alive) return;
            if (k == ZombieAI.SpecialExploder)
            {
                // oyunçu yaxındadırsa fitil: sürətli nəbz, güclü işıq, fısıltı (server 1.8 m-də fitili yandırır)
                float near = float.MaxValue;
                foreach (var p in BakuQuarantine.Player.PlayerHealth.All)
                    if (p != null && p.IsAlive) near = Mathf.Min(near, (p.transform.position - transform.position).sqrMagnitude);
                bool fuse = near < 2.3f * 2.3f;
                float w = 0.5f + 0.5f * Mathf.Sin(Time.time * (fuse ? 26f : 6f));
                if (_model != null && _rag == null) _model.transform.localScale = _modelBaseScale * (_specialScale * (1f + (fuse ? 0.07f : 0.035f) * w));
                if (_specialLight) _specialLight.intensity = 0.6f + (fuse ? 3.4f : 1.6f) * w;
                if (fuse && Time.time >= _fuseCueAt && _audio != null) { _audio.PlayOneShot(ProcAudio.Fuse(), 0.9f * GameSettings.SfxVolume); _fuseCueAt = Time.time + 1.1f; }
            }
            else if (_specialLight)
                _specialLight.intensity = 0.8f + 1.4f * Mathf.PerlinNoise(Time.time * 7f, GetInstanceID() * 0.01f);
        }
        static Material _gibMat; static int _gibCount;

        void CacheBones()
        {
            _bHead = _bArmL = _bArmR = _bLegL = _bLegR = null;
            if (_anim == null || !_anim.isHuman) return;
            _bHead = _anim.GetBoneTransform(HumanBodyBones.Head);
            _bArmL = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _bArmR = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _bLegL = _anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            _bLegR = _anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        }

        // ---- gözlər: baş sümüyünə nisbətən yerləri (m, modelin oxlarında; tools/blender ilə T-pozada ölçülüb). Model yenicə yaradılıb,
        // Animator hələ işləməyib - sümüklər T-pozadadır, ona görə nöqtələr sümüyə düzgün bağlanır.
        static readonly System.Collections.Generic.Dictionary<string, (Vector3 l, Vector3 r)> EyeAt = new System.Collections.Generic.Dictionary<string, (Vector3, Vector3)>
        {
            { "zombie_0", (new Vector3(-0.033f, 0.106f, 0.119f), new Vector3(0.031f, 0.108f, 0.125f)) }, { "zombie_1", (new Vector3(-0.034f, 0.033f, 0.091f), new Vector3(0.033f, 0.032f, 0.091f)) },
            { "zombie_2", (new Vector3(-0.036f, 0.107f, 0.088f), new Vector3(0.037f, 0.109f, 0.086f)) }, { "zombie_3", (new Vector3(-0.038f, 0.072f, 0.095f), new Vector3(0.040f, 0.071f, 0.095f)) },
            { "zombie_4", (new Vector3(-0.045f, 0.054f, 0.105f), new Vector3(0.029f, 0.053f, 0.105f)) }, { "zombie_5", (new Vector3(-0.036f, 0.038f, 0.149f), new Vector3(0.038f, 0.038f, 0.150f)) },
        };
        Transform _eyeL, _eyeR;
        void AttachEyes(string key, bool boss)
        {
            _eyeL = _eyeR = null;
            if (boss || _bHead == null || !EyeAt.TryGetValue(key, out var e)) return;
            var root = _anim.transform; float s = Mathf.Abs(root.lossyScale.y);
            Transform Eye(string n, Vector3 o)
            {
                var t = new GameObject(n).transform;
                t.SetPositionAndRotation(_bHead.position + root.rotation * (o * s), root.rotation); t.SetParent(_bHead, true);
                return t;
            }
            _eyeL = Eye("EyeL", e.l); _eyeR = Eye("EyeR", e.r);
        }

        /// <summary>Gözlərin dünya nöqtələri və üzün istiqaməti (baş qopubsa yoxdur).</summary>
        public bool TryEyes(out Vector3 l, out Vector3 r, out Vector3 fwd)
        {
            l = r = fwd = Vector3.zero;
            if (_eyeL == null || _eyeR == null || (_gibShown & ZombieAI.LostHead) != 0) return false;
            l = _eyeL.position; r = _eyeR.position; fwd = _eyeL.forward;
            return true;
        }

        /// <summary>Başın dünya nöqtəsi (humanoid sümük və ya primitiv baş).</summary>
        public bool TryHeadPoint(out Vector3 p)
        {
            var b = _bHead != null ? _bHead : _model == null ? _head : null;
            p = b != null ? b.position + Vector3.up * 0.08f : Vector3.zero;
            return b != null;
        }

        void RestoreBones()
        {
            foreach (var b in new[] { _bHead, _bArmL, _bArmR, _bLegL, _bLegR }) if (b) b.localScale = Vector3.one;
            _gibShown = 0;
        }

        void LateUpdate()
        {
            if (_model == null || _z == null) return;
            byte lost = GameSettings.GoreEnabled ? _z.Lost.Value : (byte)(_z.Lost.Value & ZombieAI.LostLegs);
            // Animator miqyası yazmır, amma sıfırlanma üçün hər kadr tətbiq edirik (ragdoll-da da)
            if ((lost & ZombieAI.LostHead) != 0 && _bHead) _bHead.localScale = Vector3.zero;
            if ((lost & ZombieAI.LostArmL) != 0 && _bArmL) _bArmL.localScale = Vector3.zero;
            if ((lost & ZombieAI.LostArmR) != 0 && _bArmR) _bArmR.localScale = Vector3.zero;
            if ((lost & ZombieAI.LostLegs) != 0) { if (_bLegL) _bLegL.localScale = Vector3.zero; if (_bLegR) _bLegR.localScale = Vector3.zero; }
            byte fresh = (byte)(lost & ~_gibShown);
            if (fresh != 0)
            {
                _gibShown |= fresh;
                if (GameSettings.GoreEnabled)
                {
                    if ((fresh & ZombieAI.LostHead) != 0 && _bHead) Gib(_bHead.position, true);
                    if ((fresh & ZombieAI.LostArmL) != 0 && _bArmL) Gib(_bArmL.position, false);
                    if ((fresh & ZombieAI.LostArmR) != 0 && _bArmR) Gib(_bArmR.position, false);
                    if ((fresh & ZombieAI.LostLegs) != 0 && _bLegL) Gib(_bLegL.position, false);
                }
            }
            RagdollKit.Tick(_rag);
        }

        void Gib(Vector3 pos, bool head)
        {
            BakuQuarantine.Gameplay.HitFx.Burst(pos, _flinchDir, head ? 1f : 0.55f);
            var snd = ArtLibrary.RandomSound("Zombies/Gore") ?? ArtLibrary.RandomSound("Zombies/Flesh");
            if (snd != null) ProcAudio.PlayAt(snd, pos, head ? 1f : 0.8f, 28f);
            int n = head ? 3 : 1;
            for (int i = 0; i < n && _gibCount < 24; i++)
            {
                if (_gibMat == null)
                {
                    var b = Resources.Load<Material>("FX/M_Base");
                    _gibMat = b != null ? new Material(b) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    _gibMat.SetColor("_BaseColor", new Color(0.32f, 0.03f, 0.03f)); _gibMat.SetFloat("_Smoothness", 0.55f);
                }
                var go = Piece("Gib", pos + Random.insideUnitSphere * 0.05f, head ? Vector3.one * Random.Range(0.07f, 0.12f) : new Vector3(0.09f, 0.16f, 0.09f), _gibMat);
                var rb = go.AddComponent<Rigidbody>(); rb.mass = 1.5f;
                var push = _z != null ? _z.DeathPush.Value * 0.5f : Vector3.zero;
                rb.linearVelocity = (Random.insideUnitSphere + Vector3.up * 1.4f) * 2.6f + push;
                rb.angularVelocity = Random.insideUnitSphere * 10f;
                _gibCount++;
                Destroy(go, 3.5f);
                GibCountdown();
            }
        }
        /// <summary>Uçan parça: künclü mesh + qutu kolliziya (fizikanı çağıran əlavə edir).</summary>
        static GameObject Piece(string n, Vector3 pos, Vector3 size, Material m)
        {
            var go = new GameObject(n) { layer = Layers.IgnoreRaycast };
            go.transform.SetPositionAndRotation(pos, Random.rotation); go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = BakuQuarantine.Gameplay.HitFx.Chunk;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<BoxCollider>().size = Vector3.one * 0.7f;
            return go;
        }

        static void GibCountdown() { if (_gibTicker == null) { _gibTicker = new GameObject("GibTicker").AddComponent<GibTicker>(); DontDestroyOnLoad(_gibTicker.gameObject); } _gibTicker.Add(); }
        static GibTicker _gibTicker;
        sealed class GibTicker : MonoBehaviour
        {
            readonly System.Collections.Generic.List<float> _t = new System.Collections.Generic.List<float>();
            public void Add() => _t.Add(Time.time + 3.5f);
            void Update() { for (int i = _t.Count - 1; i >= 0; i--) if (Time.time >= _t[i]) { _t.RemoveAt(i); _gibCount = Mathf.Max(0, _gibCount - 1); } }
        }

        void OnDisable()
        {
            if (_rag != null) { RagdollKit.Remove(_rag); _rag = null; }
        }

        /// <summary>Atan oyunçunun öz ekranında: güllə bu zombiyə dəydi (səs + səndələmə). Server zərəri ayrıca hesablayır.</summary>
        public void OnLocalHit(bool head, Vector3 point, Vector3 dir)
        {
            var flesh = ArtLibrary.RandomSound(head ? "Zombies/Gore" : "Zombies/Flesh") ?? ArtLibrary.RandomSound("Zombies/Flesh");
            if (flesh != null) ProcAudio.PlayAt(flesh, point, head ? 1f : 0.8f, 25f);
            if (Time.time >= _hurtAt && Random.value < (head ? 0.7f : 0.45f))
            {
                _hurtAt = Time.time + 0.9f;
                PlayOneShot("Zombies/Hurt", null, 0.85f);
            }
            _flinch = Mathf.Min(1f, _flinch + (head ? 0.9f : 0.55f));
            dir.y = 0f; _flinchDir = dir.sqrMagnitude > 0.001f ? dir.normalized : -transform.forward;
        }

        public void Tick(ZombieAI z)
        {
            _z = z;
            EnsureModel(z);
            ApplySpecial(z);
            AnimateSpecial(z);
            // partlayışla ölüm: ragdoll (limitə görə; olmasa adi ölüm animasiyası)
            if (z.IsDead && !_ragTried && _anim != null && z.DeathPush.Value != Vector3.zero)
            {
                _ragTried = true;
                _rag = RagdollKit.Build(_anim, z.DeathPush.Value);
            }
            if (z.IsBoss) UpdateHelmet(z);
            if (z.Phase.Value != _lastPhase)
            {
                if (z.Phase.Value == ZombiePhase.Rising) { StartRise(); _screamed = false; }
                // qaçan zombi hücuma keçəndə qışqırır (BO2: sprinter-in ilk nərəsi)
                if (z.Phase.Value == ZombiePhase.Chasing && !_screamed && (z.Gait.Value == ZombieGait.Run || z.Gait.Value == ZombieGait.Sprint) && _audio)
                {
                    _screamed = true; _groanAt = Time.time + Random.Range(2f, 4f);
                    _audio.pitch = Random.Range(0.9f, 1.1f);
                    PlayOneShot("Zombies/Sprint", ProcAudio.Groan(1), 1f);
                }
                if (z.Phase.Value == ZombiePhase.Dead && _lastPhase != ZombiePhase.Dead && _audio)
                {
                    _audio.pitch = z.IsBoss ? 0.6f : Random.Range(0.9f, 1.1f);
                    PlayOneShot("Zombies/Death", ProcAudio.Groan(2), 0.9f);
                    PlayOneShot("Zombies/BodyFall", null, 0.6f);
                    BakuQuarantine.Gameplay.Vfx.Spawn("BloodPool", transform.position + Vector3.up * 0.05f, Quaternion.Euler(0, Random.Range(0f, 360f), 0), 8f, z.IsBoss ? 1.6f : 1f, 0.15f);
                }
                _lastPhase = z.Phase.Value;
            }
            var dp = transform.position - _lastPos; dp.y = 0f;
            float speed = dp.magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
            _lastPos = transform.position;
            if (speed > 15f) speed = _smoothSpeed;                 // teleport/hovuzdan çıxma - sıçrayışı sayma
            _smoothSpeed = Mathf.Lerp(_smoothSpeed, speed, 1f - Mathf.Exp(-Time.deltaTime * 6f));   // şəbəkə titrəməsi
            if (z.AttackCount.Value != _lastAttack)
            {
                _lastAttack = z.AttackCount.Value; _attackAnim = 1f;
                PlayOneShot("Zombies/Attack", ProcAudio.Swipe(), 0.7f);
                if (_anim) _anim.SetTrigger(P_Attack);
            }
            _attackAnim = Mathf.MoveTowards(_attackAnim, 0f, Time.deltaTime * 2.5f);
            if (_audio && !z.IsDead && Time.time >= _groanAt)
            {
                _groanAt = Time.time + Random.Range(3f, 8f);
                _audio.pitch = z.IsBoss ? 0.6f : Random.Range(0.85f, 1.15f) + (z.Special.Value == ZombieAI.SpecialJumper ? 0.3f : z.Special.Value == ZombieAI.SpecialExploder ? -0.15f : 0f);
                string set = z.Gait.Value == ZombieGait.Sprint ? "Zombies/Sprint" : "Zombies/Groan";
                PlayOneShot(set, ProcAudio.Groan(Random.Range(0, 3)), 0.8f);
            }
            ApplyGore(z);
            // addım səsləri (yaxındakı zombilər): sürətə görə ritm; sürünən zombi sürünmə səsi
            if (_audio && !z.IsDead && _smoothSpeed > 0.35f && Time.time >= _stepAt)
            {
                _stepAt = Time.time + Mathf.Clamp(0.62f / Mathf.Sqrt(_smoothSpeed), 0.24f, 0.85f) * (z.IsCrawler ? 2.2f : 1f);
                var lis = Camera.main;
                if (lis == null || (lis.transform.position - transform.position).sqrMagnitude < 20f * 20f)
                    PlayOneShot(z.IsCrawler ? "Zombies/Crawl" : "Zombies/Footstep", null, z.IsCrawler ? 0.5f : 0.32f);
            }
            _flinch = Mathf.MoveTowards(_flinch, 0f, Time.deltaTime * 5f);
            if (_anim && _rag == null)
            {
                if (_visual)
                {
                    if (z.Phase.Value == ZombiePhase.Rising) TickRise(z);
                    else _visual.localPosition = Vector3.Lerp(_visual.localPosition, Vector3.zero, Time.deltaTime * 8f);
                    // zərbədən səndələmə: model güllə istiqamətində bir az itələnir və arxaya əyilir
                    if (_flinch > 0.001f)
                    {
                        float f = _flinch * _flinch;
                        _visual.position += _flinchDir * (0.12f * f);
                        _visual.localRotation = Quaternion.Euler(-14f * f, 0f, 0f);
                    }
                    else if (_visual.localRotation != Quaternion.identity) _visual.localRotation = Quaternion.identity;
                }
                if (_hasAnimSpeed)
                {
                    float nom = z.IsCrawler ? _nomCrawl : z.Gait.Value == ZombieGait.Sprint ? _nomSprint : z.Gait.Value == ZombieGait.Run ? _nomRun : _nomWalk;
                    // yavaş Mixamo klipləri (yeriş ~0.4, sürünmə ~0.12 m/s) daha çox sürətləndirilə bilər, qaçış az
                    float hi = z.IsCrawler ? 3.2f : z.Gait.Value == ZombieGait.Walk ? 2.4f : z.Gait.Value == ZombieGait.Sprint ? 2.2f : 1.8f;
                    float target = nom > 0.05f ? Mathf.Clamp(_smoothSpeed / nom, 0.55f, hi) : 1f;
                    if (_smoothSpeed < 0.15f) target = 1f;        // dayanıb: kontroller Idle-a keçir
                    _animSpeed = Mathf.Lerp(_animSpeed, target, 1f - Mathf.Exp(-Time.deltaTime * 4f));
                    _anim.SetFloat(P_AnimSpeed, _animSpeed);
                }
                if (_hasAct) _anim.SetFloat(P_ActSpeed, z.Phase.Value == ZombiePhase.Rising ? (_lenRise > 0f && !z.IsBoss ? _lenRise / Mathf.Max(0.2f, z.RiseTime) : 1f) : _lenClimb > 0f ? _lenClimb / GameConfig.ClimbTime(z.Gait.Value) : 1f);
                _anim.SetFloat(P_Speed, _smoothSpeed);
                _anim.SetInteger(P_Gait, (int)z.Gait.Value);
                _anim.SetBool(P_Crawl, z.IsCrawler);
                _anim.SetBool(P_Tear, z.Phase.Value == ZombiePhase.Tearing || z.Phase.Value == ZombiePhase.Locking);
                _anim.SetBool(P_Rise, z.Phase.Value == ZombiePhase.Rising);
                _anim.SetBool(P_Climb, z.Phase.Value == ZombiePhase.Climbing);
                _anim.SetBool(P_Dead, z.IsDead);
                _anim.SetBool(P_Stunned, z.Stunned.Value);
                return;
            }
            if (_rag != null) return;                 // ragdoll fizikası idarə edir
            AnimatePrimitive(z, speed);
        }

        /// <summary>Boss kaskası: import olunmuş modeldə adında "helmet" olan obyekt, primitivdə kodla yaradılır.</summary>
        void UpdateHelmet(ZombieAI z)
        {
            if (_helmet == null)
            {
                if (_model != null)
                {
                    foreach (var t in _model.GetComponentsInChildren<Transform>(true))
                        if (t.name.ToLowerInvariant().Contains("helmet")) { _helmet = t; break; }
                }
                else if (_head != null)
                {
                    var h = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Destroy(h.GetComponent<Collider>());
                    h.name = "Helmet";
                    h.transform.SetParent(_head, false);
                    h.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                    h.transform.localScale = new Vector3(1.12f, 0.3f, 1.12f);
                    var src = _head.GetComponent<Renderer>();
                    if (src != null && src.sharedMaterial != null)
                    {
                        var m = new Material(src.sharedMaterial);
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.22f, 0.22f, 0.24f));
                        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.85f);
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.55f);
                        h.GetComponent<Renderer>().sharedMaterial = m;
                    }
                    _helmet = h.transform;
                }
            }
            bool on = z.Helmet.Value && !z.IsDead;
            if (_helmet != null && _helmet.gameObject.activeSelf != on) _helmet.gameObject.SetActive(on);
            if (_helmetShown && !z.Helmet.Value) PlayOneShot("Zombies/HelmetOff", ProcAudio.Hitmarker(), 1f);
            _helmetShown = z.Helmet.Value;
        }

        void PlayOneShot(string set, AudioClip fallback, float vol)
        {
            if (_audio == null) return;
            var c = ArtLibrary.RandomSound(set);
            if (c == null) c = fallback;
            if (c != null) _audio.PlayOneShot(c, vol * GameSettings.SfxVolume);
        }

        void ApplyGore(ZombieAI z)
        {
            byte lost = GameSettings.GoreEnabled ? z.Lost.Value : (byte)(z.Lost.Value & ZombieAI.LostLegs);
            if (lost == _lostShown) return;
            _lostShown = lost;
            if (_armL) _armL.gameObject.SetActive((lost & ZombieAI.LostArmL) == 0);
            if (_armR) _armR.gameObject.SetActive((lost & ZombieAI.LostArmR) == 0);
            if (_head) _head.gameObject.SetActive((lost & ZombieAI.LostHead) == 0 || !z.IsDead);
            if (_legL) _legL.gameObject.SetActive((lost & ZombieAI.LostLegs) == 0);
            if (_legR) _legR.gameObject.SetActive((lost & ZombieAI.LostLegs) == 0);
        }

        void AnimatePrimitive(ZombieAI z, float speed)
        {
            if (_visual == null) return;
            var phase = z.Phase.Value;
            if (z.IsDead)
            {
                _fall = Mathf.MoveTowards(_fall, 1f, Time.deltaTime * 2.2f);
                float e = 1f - (1f - _fall) * (1f - _fall);
                _visual.localRotation = Quaternion.Euler(-85f * e, 0, 0);
                _visual.localPosition = new Vector3(0, 0.1f * e, -0.4f * e);
                return;
            }
            if (phase == ZombiePhase.Rising) TickRise(z);
            else _visual.localPosition = Vector3.Lerp(_visual.localPosition, Vector3.zero, Time.deltaTime * 8f);
            bool crawl = z.IsCrawler;
            bool tear = phase == ZombiePhase.Tearing || phase == ZombiePhase.Locking;
            bool run = z.Gait.Value == ZombieGait.Run || z.Gait.Value == ZombieGait.Sprint;
            _phase += Time.deltaTime * Mathf.Clamp(speed, 0.5f, 6.5f) * (crawl ? 3f : run ? 2.2f : 3.2f);
            float s = Mathf.Sin(_phase), amp = crawl ? 10f : run ? 40f : 24f;
            if (_legL) _legL.localRotation = Quaternion.Euler(s * amp, 0, 0);
            if (_legR) _legR.localRotation = Quaternion.Euler(-s * amp, 0, 0);
            float armBase = crawl ? -150f : tear ? -100f + Mathf.Sin(Time.time * 9f) * 35f : -80f + Mathf.Sin(_phase * 0.5f) * 6f;
            float swing = _attackAnim > 0 ? Mathf.Sin(_attackAnim * Mathf.PI) * 70f : 0f;
            if (_armL) _armL.localRotation = Quaternion.Euler(armBase + s * 8f + swing, 0, 8f);
            if (_armR) _armR.localRotation = Quaternion.Euler(armBase - s * 8f + swing - (tear ? 40f : 0f), 0, -8f);
            if (_torso)
            {
                float lean = crawl ? 80f : z.Gait.Value == ZombieGait.Sprint ? 30f : run ? 22f : 10f + swing * 0.15f;
                _torso.localRotation = Quaternion.Euler(lean, Mathf.Sin(_phase) * 6f, Mathf.Sin(_phase * 0.5f) * 5f);
            }
            if (crawl) _visual.localPosition = new Vector3(0, -0.55f, 0);
            if (_head) _head.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f) * 10f, Mathf.Sin(Time.time * 1.1f) * 15f, Mathf.Sin(Time.time * 2.3f) * 12f);
            if (z.Stunned.Value && _torso) _torso.localRotation *= Quaternion.Euler(Mathf.Sin(Time.time * 40f) * 6f, 0, Mathf.Sin(Time.time * 33f) * 6f);
        }

        /// <summary>Server yerdən qalxmanı başlayanda çağırılır ki, model yerin altından çıxsın.</summary>
        public void StartRise()
        {
            _riseAt = Time.time; _riseFx = 0;
            if (_visual) _visual.localPosition = new Vector3(0, -1.7f, 0);
            RiseDirt();
        }

        // üzüüstə klip (StandUp_3) torpağın altından başlayır: əvvəl baş və əllər, sonra çiyin, diz, axırda ayaq üstə
        static readonly float[] RiseT = { 0f, 0.10f, 0.30f, 0.50f, 0.65f, 1f }, RiseY = { -0.62f, -0.32f, -0.23f, -0.12f, 0f, 0f };
        void TickRise(ZombieAI z)
        {
            float p = Mathf.Clamp01((Time.time - _riseAt) / Mathf.Max(0.2f, z.RiseTime)), y;
            if (_lenRise > 0f && !z.IsBoss && !z.IsCrawler)
            {
                int i = 1; while (i < RiseT.Length - 1 && p > RiseT[i]) i++;
                y = Mathf.Lerp(RiseY[i - 1], RiseY[i], Mathf.InverseLerp(RiseT[i - 1], RiseT[i], p)) * (_model != null ? _model.transform.lossyScale.y : 1f);
            }
            else y = -1.7f * (1f - Mathf.SmoothStep(0f, 1f, p));                 // dik çıxan (boss, primitiv model)
            _visual.localPosition = new Vector3(0f, y, 0f);
            if (_riseFx < 2 && p > (_riseFx == 0 ? 0.16f : 0.38f))               // əllə qazanda və gövdə çıxanda torpaq yenə dağılır
            {
                _riseFx++; var cam = Camera.main;
                if (cam != null && (cam.transform.position - transform.position).sqrMagnitude < 25f * 25f) BakuQuarantine.Gameplay.HitFx.Dirt(transform.position + transform.forward * (_riseFx == 1 ? 0.45f : 0.1f));
            }
        }

        static Material _dirtMat;
        /// <summary>BO2: zombi yerdən çıxanda torpaq partlayışı - toz, xırda kəsəklər (HitFx), dörd iri parça, gurultu (kameraya 35 m-dən
        /// yaxın). İri parçalar ət parçaları ilə eyni limitdən istifadə edir (eyni anda ≤24 fizika obyekti).</summary>
        void RiseDirt()
        {
            var cam = Camera.main;
            var pos = transform.position;
            if (cam == null || (cam.transform.position - pos).sqrMagnitude > 35f * 35f) return;
            BakuQuarantine.Gameplay.HitFx.Dirt(pos);
            ProcAudio.PlayAt(ProcAudio.DirtBurst(), pos, 0.9f, 22f);
            if (_dirtMat == null)
            {
                var b = Resources.Load<Material>("FX/M_Base");
                if (b != null) { _dirtMat = new Material(b); _dirtMat.SetColor("_BaseColor", new Color(0.36f, 0.29f, 0.22f)); _dirtMat.SetFloat("_Smoothness", 0.05f); }
            }
            if (_dirtMat == null) return;
            for (int i = 0; i < 4 && _gibCount < 24; i++)
            {
                var go = Piece("Dirt", pos + new Vector3(Random.Range(-0.35f, 0.35f), 0.08f, Random.Range(-0.35f, 0.35f)), Vector3.one * Random.Range(0.05f, 0.11f), _dirtMat);
                var rb = go.AddComponent<Rigidbody>(); rb.mass = 0.5f;
                rb.linearVelocity = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(2.5f, 4.5f), Random.Range(-1.2f, 1.2f));
                rb.angularVelocity = Random.insideUnitSphere * 8f;
                _gibCount++;
                Destroy(go, 1.6f);
                GibCountdown();
            }
        }
    }
}
