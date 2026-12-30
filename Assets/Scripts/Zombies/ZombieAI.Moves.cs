// Karantin Azərbaycan - zombinin insan kimi səhvləri (server): təqibdən əvvəl ətrafa baxır, yerişdə büdrəyir, ayağından və ya partlayışdan
// vurulanda yıxılıb ayağa qalxır. Yalnız adi yeriyən/qaçan zombilər; pəncərədə, zərbə vaxtı, sprinter, xüsusi düşmən və bossda yoxdur.
// Şəbəkə: yeni dəyişən yoxdur - qonaq düşmənlərin Act dəyişəninin boş qalan qiymətləri işlənir (hadisə başına 1 bayt), yan addım mövqe ilə gedir.
// Balans: itən yol sonra sürətlə qaytarılır (CatchUp), orta sürət dəyişmir.
using BakuQuarantine.Core;
using BakuQuarantine.Gameplay;
using UnityEngine;

namespace BakuQuarantine.Zombies
{
    public partial class ZombieAI
    {
        public const float StumbleTime = 1.05f, FallTime = 0.85f, LieTime = 0.25f, GetUpTime = 1.55f;
        const float StumbleSpeed = 0.35f, StumbleSide = 0.75f, CatchUp = 1.15f;

        /// <summary>Təsadüfi büdrəmə, yıxılma və baxınma; avtomatik testlər söndürür (vaxt ölçən yoxlamalar üçün), oyunda həmişə açıqdır.</summary>
        public static bool Quirks = true;

        float _moveUntil, _stumbleAt, _fallAt, _catchUntil;

        /// <summary>Yıxılıb və ya hələ qalxır (nişan nöqtəsi yerdədir).</summary>
        public bool IsDown => Act.Value >= GuestAct.FallFront && Act.Value <= GuestAct.UpBack;
        bool Clumsy => !IsBoss && !Dead.Value && Special.Value == 0 && Phase.Value == ZombiePhase.Chasing && (Gait.Value == ZombieGait.Walk || Gait.Value == ZombieGait.Run)
                       && _agent.enabled && _agent.isOnNavMesh;
        /// <summary>Yeriş sağ-sol çevrilib (büdrəmədə yana addımın tərəfi). Bədən nömrəsindən: bütün peer-lərdə eyni.</summary>
        public bool Mirrored => (StyleSeed & 1) != 0;
        /// <summary>Bədənin sabit təsadüfi ədədi (Variant hamıda eynidir).</summary>
        public int StyleSeed { get { uint s = Variant.Value > 0 ? (uint)(Variant.Value - 1) : Skin; s = (s + 3u) * 2654435761u; return (int)((s >> 13) & 0xFFFF); } }

        void StartMove(GuestAct act, float time)
        {
            Act.Value = act; _moveUntil = Time.time + time;
            _attackAt = Mathf.Max(_attackAt, _moveUntil + 0.25f);
        }

        /// <summary>Hərəkət bitdi: yola davam; lost - itən saniyələr (bir hissəsi sürətlə qaytarılır).</summary>
        void EndMove(float lost)
        {
            Act.Value = GuestAct.None; _repathAt = 0f; _hasDest = false;
            _catchUntil = Time.time + Mathf.Min(lost / (CatchUp - 1f), 8f);
            if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = false;
            ApplySpeed();
        }

        /// <summary>Doğulma, köçürülmə, sürünənə çevrilmə: yarımçıq hərəkət ləğv olunur.</summary>
        void CancelMove()
        {
            if (IsGuest || IsBoss) return;
            if (Act.Value != GuestAct.None) Act.Value = GuestAct.None;
            _catchUntil = 0f; _stumbleAt = Time.time + Random.Range(5f, 20f); _fallAt = 0f;
        }

        /// <summary>Ölüm: yerdədirsə yerdə qalır (ayaq üstə ölüm animasiyası başlamasın).</summary>
        void EndMoveDead()
        {
            if (IsGuest || IsBoss || Act.Value == GuestAct.None) return;
            Act.Value = Act.Value == GuestAct.FallFront || Act.Value == GuestAct.UpFront ? GuestAct.LieFront : Act.Value == GuestAct.FallBack || Act.Value == GuestAct.UpBack ? GuestAct.LieBack : GuestAct.None;
        }

        /// <summary>Server: büdrəyir - yavaşlayıb yana 2-3 addım atır.</summary>
        public bool ServerStumble()
        {
            if (!IsServer || !Clumsy || Act.Value != GuestAct.None) return false;
            _stumbleAt = Time.time + Random.Range(10f, 28f) * (Gait.Value == ZombieGait.Run ? 1.4f : 1f);
            StartMove(GuestAct.Stumble, StumbleTime);
            return true;
        }

        /// <summary>Server: yıxılır (front - üzüüstə, dizləri qatlanır; əks halda arxası üstə) və özü qalxır.</summary>
        public bool ServerKnockDown(bool front)
        {
            if (!IsServer || !Clumsy || (Act.Value != GuestAct.None && Act.Value != GuestAct.Stumble && Act.Value != GuestAct.Look)) return false;
            _fallAt = Time.time + 9f;
            StartMove(front ? GuestAct.FallFront : GuestAct.FallBack, FallTime + LieTime);
            return true;
        }

        /// <summary>Ölməyən zərbəyə bədənin reaksiyası. Qırma hər saçma üçün ayrıca çağırır - ehtimal zərərin payına görədir, _fallAt təkrarı kəsir.</summary>
        void React(float dmg, HitZone zone, DamageKind kind)
        {
            if (!Quirks || !Clumsy || Time.time < _fallAt || IsDown) return;
            float part = dmg / Mathf.Max(1f, _maxHp);
            if (kind == DamageKind.Explosive || kind == DamageKind.Wonder) { if (Random.value < Mathf.Clamp(part * 2f, 0.2f, 0.6f)) ServerKnockDown(false); return; }
            if (kind != DamageKind.Bullet && kind != DamageKind.Melee) return;
            if (zone == HitZone.Leg) { if (Random.value < Mathf.Clamp(part * 0.9f, 0.03f, 0.25f)) ServerKnockDown(true); }
            else if (zone == HitZone.Torso && part > 0.2f && Time.time >= _stumbleAt - 8f && Random.value < 0.2f
                     && (_target == null || (_target.transform.position - transform.position).sqrMagnitude > 9f)) ServerStumble();       // burnunun ucunda zərbəsi gecikməsin
        }

        /// <summary>Yerdən çıxan və ya pəncərədən keçən zombi bəzən bir anlıq durub ətrafa baxır, sonra oyunçunu görüb yeriyir.</summary>
        void MaybeLook()
        {
            if (!Quirks || !Clumsy || Act.Value != GuestAct.None) return;
            bool walk = Gait.Value == ZombieGait.Walk;
            if (Random.value < (walk ? 0.45f : 0.2f)) StartMove(GuestAct.Look, walk ? Random.Range(0.7f, 1.2f) : 0.5f);
        }

        /// <summary>Təsadüfi büdrəmə (yol yenilənəndə bir dəfə yoxlanır): oyunçuya çatmağa hələ var, yol açıqdır.</summary>
        void MaybeStumble(float dist)
        {
            if (!Quirks || dist < 4.5f || Time.time < _stumbleAt || _agent.velocity.sqrMagnitude < 0.09f) return;
            ServerStumble();
        }

        /// <summary>true - bu kadr adi təqib işləmir.</summary>
        bool MoveTick(bool stunned)
        {
            if (Act.Value == GuestAct.None || IsGuest || IsBoss) return false;
            if (Special.Value != 0 || IsCrawler) { CancelMove(); return false; }
            bool done = Time.time >= _moveUntil;
            switch (Act.Value)
            {
                case GuestAct.Stumble:
                    if (done || stunned) { EndMove(StumbleTime * (1f - StumbleSpeed)); return false; }
                    _agent.isStopped = false; _agent.speed = GameConfig.GaitSpeed(Gait.Value) * _speedMul * StumbleSpeed;
                    _agent.Move(transform.right * ((Mirrored ? -StumbleSide : StumbleSide) * Time.deltaTime));             // NavMesh-dən çıxmır
                    return true;
                case GuestAct.FallFront:
                case GuestAct.FallBack:
                    Halt();
                    if (done) StartMove(Act.Value == GuestAct.FallFront ? GuestAct.UpFront : GuestAct.UpBack, GetUpTime);
                    return true;
                case GuestAct.UpFront:
                case GuestAct.UpBack:
                    Halt();
                    if (done) EndMove(FallTime + LieTime + GetUpTime);
                    return !done;
                case GuestAct.Look:
                    Halt();
                    if (done) EndMove(1f);
                    return !done;
            }
            return false;
        }

        void Halt() { _agent.isStopped = true; _agent.velocity = Vector3.zero; }
    }
}
