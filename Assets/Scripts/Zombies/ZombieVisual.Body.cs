// Karantin Azərbaycan - bədən dili: hər zombi öz yerişi ilə gəlir. Tərz bədən nömrəsindən çıxır (ZombieAI.StyleSeed) - bütün peer-lərdə eynidir,
// şəbəkədən keçmir. Kontroller: Style (üç yeriş, iki qaçış klipi) və Mirror (sağ-sol) - ayrıca animasiya qatı yoxdur.
// Üstünə, yalnız yaxındakı zombilərdə, 7 sümüyün ucuz dönməsi (LateUpdate): baş oyunçuya baxır, gövdə bir tərəfə əyilir, bir qol sallanır,
// oyunçu yaxındadırsa qollar ona uzanır; axsama - addımın bir yarısı ləng, bir yarısı cəld (model kökə nisbətən sürüşür ki, ayaq yerdə qalsın).
using BakuQuarantine.Core;
using BakuQuarantine.Player;
using UnityEngine;

namespace BakuQuarantine.Zombies
{
    public partial class ZombieVisual
    {
        static readonly int P_Style = Animator.StringToHash("Style"), P_Mirror = Animator.StringToHash("Mirror"), P_Act = Animator.StringToHash("Act");
        static readonly int[] P_NomW = { Animator.StringToHash("NomWalk0"), Animator.StringToHash("NomWalk1"), Animator.StringToHash("NomWalk2") }, P_CycW = { Animator.StringToHash("CycWalk0"), Animator.StringToHash("CycWalk1"), Animator.StringToHash("CycWalk2") },
            P_NomR = { Animator.StringToHash("NomRun0"), Animator.StringToHash("NomRun1") }, P_CycR = { Animator.StringToHash("CycRun0"), Animator.StringToHash("CycRun1") };

        const int Chest = 0, Neck = 1, Head = 2, UpL = 3, UpR = 4, LoL = 5, LoR = 6, Bones = 7;
        readonly Transform[] _pb = new Transform[Bones]; readonly Quaternion[] _praw = new Quaternion[Bones], _pset = new Quaternion[Bones];
        Transform _handL, _handR;
        bool _hasBody, _hasStyle;
        int _style; bool _mirror; float _limp, _lean, _pitch, _gaze; int _limpArm;          // _limpArm: -1 sol, 1 sağ, 0 yoxdur
        float _cycWalk, _cycRun, _limpZ, _limpS, _bodyW, _reachW, _lookYaw, _lookPitch, _lookAt; PlayerHealth _lookTarget;

        /// <summary>Bədən dilinin işlədiyi məsafə (m): zəif telefonda yalnız burnunun ucundakı.</summary>
        static float BodyRange { get { switch (PerfTiers.Level) { case 0: return 7f; case 1: return 13f; case 2: return 20f; default: return 26f; } } }

        int _seed = -1;
        /// <summary>Tərz (model və ya bədən dəyişəndə): eyni nömrə həmişə eyni yeriş. Dəyişibsə true.</summary>
        bool PickStyle(ZombieAI z)
        {
            int s = z.StyleSeed; if (s == _seed) return false;
            _seed = s; _mirror = !z.IsBoss && z.Mirrored;
            _style = z.IsBoss ? 0 : (s >> 1) % 3;
            int a = (s >> 3) % 5; _limpArm = z.IsBoss ? 0 : a == 0 ? -1 : a == 1 ? 1 : 0;                                // hər beşdən ikisində bir qol işləmir
            float r1 = ((s >> 5) & 31) / 31f, r2 = ((s >> 8) & 31) / 31f, r3 = ((s >> 10) & 31) / 31f;
            _limp = 0.06f + 0.22f * r1; _lean = Mathf.Lerp(-7f, 7f, r2); _pitch = Mathf.Lerp(-6f, 3f, r3); _gaze = Mathf.Lerp(0.45f, 1f, r2 > 0.5f ? r3 : 1f - r3);
            return true;
        }

        void CacheBody()
        {
            for (int i = 0; i < Bones; i++) _pb[i] = null;
            _hasBody = false; _handL = _handR = null; ResetBody();
            if (_anim == null || !_anim.isHuman) return;
            var ch = _anim.GetBoneTransform(HumanBodyBones.Chest);
            _pb[Chest] = ch != null ? ch : _anim.GetBoneTransform(HumanBodyBones.Spine);
            var n = _anim.GetBoneTransform(HumanBodyBones.Neck); _pb[Head] = _bHead; _pb[Neck] = n;
            _pb[UpL] = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm); _pb[UpR] = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm); _pb[LoL] = _bArmL; _pb[LoR] = _bArmR;
            _handL = _anim.GetBoneTransform(HumanBodyBones.LeftHand); _handR = _anim.GetBoneTransform(HumanBodyBones.RightHand);
            _hasBody = _handL != null && _handR != null; for (int i = 0; i < Bones; i++) if (_pb[i] == null) _hasBody = false; else _pset[i] = new Quaternion(9f, 9f, 9f, 9f);
        }

        float ModelK => Mathf.Max(0.1f, _anim.humanScale) * Mathf.Max(0.1f, _anim.transform.lossyScale.y);       // humanoid klip sürəti normallaşdırılıb

        /// <summary>Kontrollerdən seçilmiş yerişin öz sürəti və dövrünün uzunluğu (k: modelin ölçüsü).</summary>
        void ReadStyle(float k)
        {
            _hasStyle = false; _cycWalk = _cycRun = 0f;
            int w = 0, r = 0;                                                               // klipi çatmayan növ sonuncunu göstərir (blend tree də belədir)
            foreach (var p in _anim.parameters)
            {
                if (p.nameHash == P_Style) _hasStyle = true;
                for (int i = 1; i <= _style; i++) { if (i < 3 && p.nameHash == P_NomW[i]) w = Mathf.Max(w, i); if (i < 2 && p.nameHash == P_NomR[i]) r = Mathf.Max(r, i); }
            }
            if (!_hasStyle) return;
            _nomWalk = _anim.GetFloat(P_NomW[w]) * k; _cycWalk = _anim.GetFloat(P_CycW[w]) * k; _nomRun = _anim.GetFloat(P_NomR[r]) * k; _cycRun = _anim.GetFloat(P_CycR[r]) * k;
        }

        /// <summary>Gövdənin dünya nöqtəsi (yıxılan zombiyə nişan almaq üçün).</summary>
        public bool TryChestPoint(out Vector3 p) { p = _pb[Chest] != null ? _pb[Chest].position : Vector3.zero; return _pb[Chest] != null; }

        /// <summary>Axsama: animasiyanın sürətinə vuruq; model eyni ritmlə kökün qabağına-arxasına keçir (ayaq sürüşmür).</summary>
        float Limp(ZombieAI z)
        {
            float cyc = z.Gait.Value == ZombieGait.Walk ? _cycWalk : z.Gait.Value == ZombieGait.Run ? _cycRun : 0f, amp = z.Gait.Value == ZombieGait.Run ? _limp * 0.45f : _limp, want = 0f, mul = 1f; _limpS = 0f;
            if (_bodyW > 0.01f && cyc > 0.1f && _smoothSpeed > 0.3f && z.Phase.Value == ZombiePhase.Chasing && z.Act.Value == GuestAct.None && _attackAnim <= 0f)
            {
                float a = _anim.GetCurrentAnimatorStateInfo(0).normalizedTime * 2f * Mathf.PI; amp *= _bodyW; _limpS = Mathf.Sin(a) * _bodyW;
                mul = 1f + amp * Mathf.Sin(a); want = -amp * Mathf.Min(cyc, 2f) / (2f * Mathf.PI) * Mathf.Cos(a);
            }
            if (_visual != null && (want != 0f || _limpZ != 0f))
            {
                float nz = Mathf.Abs(want - _limpZ) < 0.002f ? want : Mathf.Lerp(_limpZ, want, 1f - Mathf.Exp(-Time.deltaTime * 14f));
                var p = _visual.localPosition; p.z += nz - _limpZ; _visual.localPosition = p; _limpZ = nz;
            }
            return mul;
        }

        static bool Same(Quaternion a, Quaternion b) => a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;

        /// <summary>Sümüyü dünya fəzasında q qədər döndərir.</summary>
        void Turn(int i, Quaternion q) { var t = _pb[i]; t.rotation = q * t.rotation; }

        /// <summary>Əzanı istiqamətə tərəf döndərir (w - pay).</summary>
        void Aim(int i, Vector3 cur, Vector3 want, float w)
        {
            if (w < 0.01f || cur.sqrMagnitude < 1e-6f) return;                              // qopmuş əza: sıfır uzunluq
            Turn(i, Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, want), w));
        }

        /// <summary>LateUpdate: animasiyadan sonra. Uzaqda heç bir iş görmür.</summary>
        void BodyLanguage()
        {
            if (!_hasBody || _rag != null || _z.IsBoss) return;
            var act = _z.Special.Value == 0 ? _z.Act.Value : GuestAct.None; var phase = _z.Phase.Value;
            bool on = !_z.IsDead && !_z.IsCrawler && !_z.Stunned.Value && (act == GuestAct.None || act == GuestAct.Look) && (phase == ZombiePhase.Chasing || phase == ZombiePhase.ToWindow);
            if (!on && _bodyW <= 0f) return;
            if (on && Time.time >= _lookAt)
            {
                _lookAt = Time.time + 0.25f; _lookTarget = null; float bd = 18f * 18f;
                var all = PlayerHealth.All; for (int i = 0; i < all.Count; i++) { var p = all[i]; if (p == null || !p.IsTargetable) continue; float d = (p.transform.position - transform.position).sqrMagnitude; if (d < bd) { bd = d; _lookTarget = p; } }
                var cam = Camera.main; float r = BodyRange; _inRange = cam != null && (cam.transform.position - transform.position).sqrMagnitude < r * r;
            }
            float was = _bodyW; _bodyW = Mathf.MoveTowards(_bodyW, on && _inRange ? 1f : 0f, Time.deltaTime * 4f);
            if (_bodyW <= 0f && was <= 0f) return;                                       // uzaqdakı sürü üçün buradan o yana heç nə hesablanmır
            // Animator görünməyən modelin sümüklərini yazmır: onda keçən dəfəki dönmənin üstünə yenisi yığılmasın - təmiz pozadan başlayır
            for (int i = 0; i < Bones; i++) { var q = _pb[i].localRotation; if (Same(q, _pset[i])) _pb[i].localRotation = _praw[i]; else _praw[i] = q; }
            if (_bodyW <= 0f) return;
            bool hit = _attackAnim > 0f || _anim.GetCurrentAnimatorStateInfo(0).shortNameHash == P_Attack; _calm = Mathf.MoveTowards(_calm, hit ? 0f : 1f, Time.deltaTime * 5f);      // zərbə klipinin öz qolları görünsün
            float w = _bodyW, atk = _calm; Vector3 fwd = transform.forward, right = transform.right;
            // gövdə: daimi əyilmə + axsayan ayağa düşəndə yırğalanma
            Turn(Chest, Quaternion.AngleAxis((_lean + _limpS * _limp * 26f) * w * atk, fwd) * Quaternion.AngleAxis(_pitch * w * atk, right));
            // qollar
            float reach = 0f; Vector3 to = fwd;
            if (_lookTarget != null)
            {
                to = _lookTarget.transform.position + Vector3.up * 1.25f - _pb[Chest].position; float d = to.magnitude;
                if (act == GuestAct.None && d > 0.1f && Vector3.Dot(to, fwd) > 0f) reach = Mathf.InverseLerp(3.6f, 1.7f, d);
            }
            _reachW = Mathf.MoveTowards(_reachW, reach * atk, Time.deltaTime * 3f);
            for (int side = -1; side <= 1; side += 2)
            {
                int up = side < 0 ? UpL : UpR, lo = side < 0 ? LoL : LoR; var hand = side < 0 ? _handL : _handR; bool dead = _limpArm == side; float k = dead ? 0.78f * w * atk : 0.75f * _reachW * w;
                if (k < 0.01f) continue;
                Vector3 want = dead ? Vector3.down + right * (side * (0.16f + 0.05f * _limpS)) + fwd * (0.06f + 0.10f * _limpS) : to.normalized + right * (side * 0.16f) + Vector3.up * 0.06f;
                Aim(up, _pb[lo].position - _pb[up].position, want, k);
                Aim(lo, hand.position - _pb[lo].position, dead ? Vector3.down + fwd * 0.18f : want, k * (dead ? 0.85f : 0.7f));
            }
            // baş: oyunçuya (insanın boynu qədər - yana 60, yuxarı-aşağı 40 dərəcə); baxınma zamanı sağa-sola
            float yaw = 0f, pit = 0f; bool see = false;
            if (act == GuestAct.Look) { yaw = Mathf.Sin(Time.time * 4.2f + _lean) * 48f; see = true; }
            else if (_lookTarget != null)
            {
                var l = transform.InverseTransformDirection(_lookTarget.transform.position + Vector3.up * 1.55f - _pb[Head].position);
                yaw = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg; pit = Mathf.Atan2(l.y, Mathf.Sqrt(l.x * l.x + l.z * l.z)) * Mathf.Rad2Deg; see = Mathf.Abs(yaw) < 105f;
                yaw = Mathf.Clamp(yaw, -60f, 60f); pit = Mathf.Clamp(pit, -40f, 40f);
            }
            float e = 1f - Mathf.Exp(-Time.deltaTime * 6f); _lookYaw = Mathf.Lerp(_lookYaw, see ? yaw : 0f, e); _lookPitch = Mathf.Lerp(_lookPitch, see ? pit : 0f, e);
            if (_eyeL != null)
            {
                var want = transform.rotation * (Quaternion.Euler(-_lookPitch, _lookYaw, 0f) * Vector3.forward);
                var q = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(_eyeL.forward, want), 58f); float g = _gaze * w * (0.5f + 0.5f * atk);
                Turn(Neck, Quaternion.Slerp(Quaternion.identity, q, 0.4f * g)); Turn(Head, Quaternion.Slerp(Quaternion.identity, q, 0.6f * g));
            }
            for (int i = 0; i < Bones; i++) _pset[i] = _pb[i].localRotation;
        }
        bool _inRange; float _calm = 1f;

        void ResetBody() { _limpZ = _limpS = _bodyW = _reachW = _lookYaw = _lookPitch = 0f; _lookTarget = null; _lookAt = 0f; _inRange = false; _calm = 1f; }
    }
}
