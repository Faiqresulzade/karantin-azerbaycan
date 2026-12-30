// Karantin Azərbaycan - doldurma: vaxtlar silah cədvəlindəndir, patron ReloadAdd anında daraqda sayılır (ondan sonra bıçaq və ya
// silah dəyişmək hərəkəti kəssə də patron qalır - "reload cancel"). Qırma, revolver və qumbaraatan patron-patron dolur, atəş düyməsi
// doldurmanı dayandırır. Ləğv: _reloadEnd = 0. Görünüş WeaponRig-dədir.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public partial class WeaponSystem
    {
        float _reloadFrom, _reloadAddAt, _segFrom, _segStep, _segAdd, _reloadScale = 1f;
        bool _reloadAdded, _reloadSeg, _reloadEmpty, _sndIn, _sndBolt;
        int _segLeft;
        float _dryAt;

        /// <summary>Patron daraqda sayılan anın doldurmadakı yeri (0..1).</summary>
        float ReloadAddFrac => Mathf.Clamp01((_reloadAddAt - _reloadFrom) / Mathf.Max(0.01f, _reloadDur));
        /// <summary>Patron-patron doldurmada cari patronun gedişi (mənfi - başlanğıc və ya son).</summary>
        float SegPhase => _reloadSeg && _segLeft > 0 && Time.time >= _segFrom ? Mathf.Clamp01((Time.time - _segFrom) / Mathf.Max(0.01f, _segStep)) : -1f;

        void UpdateReload(WeaponDef d, AmmoState a, int mag, bool upg, int perks, bool busy)
        {
            // Əvvəlcə bitmiş doldurma bağlanır, sonra yenisi yoxlanır. (Əks sırada boş daraq bitdiyi kadrda yenidən dolmağa
            // başlayırdı və heç vaxt dolmurdu.)
            TickReload(d, a, mag);
            bool ask = GameInput.ConsumeReload();
            if (!IsReloading && !busy && a.reserve > 0 && a.clip < mag && (ask || a.clip == 0)) StartReload(d, a, mag, upg, perks);
            else if (a.clip == 0 && a.reserve == 0 && !busy && GameInput.Fire && !_fireWasHeld && Time.time >= _dryAt)
            {
                _dryAt = Time.time + 0.25f; ReloadSound("Dry", 0.7f);                 // patron yoxdur: quru çaxma
            }
        }

        void StartReload(WeaponDef d, AmmoState a, int mag, bool upg, int perks)
        {
            _reloadScale = Perks.ReloadMul(perks) * Attachments.Reload(CurrentAttach);
            _reloadFrom = Time.time; _reloadEmpty = a.clip == 0; _reloadAdded = false; _sndIn = _sndBolt = false;
            _reloadSeg = Weapons.Segmented(d, upg);
            if (_reloadSeg)
            {
                _segLeft = Mathf.Min(mag - a.clip, a.reserve);
                _segStep = d.SegStep * _reloadScale; _segAdd = d.SegAdd * _reloadScale;
                _segFrom = Time.time + d.SegStart * _reloadScale;
                _reloadDur = (d.SegStart + d.SegStep * _segLeft + d.SegEnd) * _reloadScale;
                _reloadAddAt = _segFrom + _segAdd;
            }
            else
            {
                _reloadDur = Weapons.ReloadTime(d, upg, _reloadEmpty) * _reloadScale;
                _reloadAddAt = Time.time + Mathf.Min(Weapons.ReloadAddTime(d, upg) * _reloadScale, _reloadDur * 0.9f);
                ReloadSound(_rig != null && _rig.Kind == ReloadKind.Break ? "Break" : d.IsWonder ? "Reload" : "MagOut", 0.75f);
            }
            _reloadEnd = Time.time + _reloadDur;
            _burstLeft = 0; ReloadFxRpc(_reloadDur);
            if (Perks.Has(perks, Perks.Cherry) && Time.time >= _cherryReady)
            {
                _cherryReady = Time.time + GameConfig.CherryCooldown;
                CherryRpc(1f - a.clip / (float)Mathf.Max(1, mag));
            }
        }

        void TickReload(WeaponDef d, AmmoState a, int mag)
        {
            if (_reloadEnd <= 0f) return;
            float now = Time.time;
            if (_reloadSeg)
            {
                while (_segLeft > 0 && now >= _segFrom + _segAdd && !_reloadAdded)
                {
                    if (a.reserve > 0 && a.clip < mag) { a.clip++; a.reserve--; }
                    _reloadAdded = true;
                    ReloadSound("ShellIn", 0.75f);
                }
                if (_segLeft > 0 && _reloadAdded && now >= _segFrom + _segStep)
                {
                    _segLeft--; _segFrom += _segStep; _reloadAdded = false;
                    // atəş düyməsi: əldəki patronla kifayətlən
                    if (_segLeft > 0 && GameInput.Fire) { _segLeft = 0; _reloadEnd = now + d.SegEnd * _reloadScale; _reloadDur = _reloadEnd - _reloadFrom; }
                }
                if (_segLeft == 0 && !_sndBolt && _reloadEmpty && now >= _reloadEnd - 0.55f * _reloadScale) { _sndBolt = true; if (d.Key == "abseron12") ReloadSound("Pump", 0.8f); else ReloadSound("Bolt", 0.7f); }
            }
            else
            {
                if (!_sndIn && now >= _reloadAddAt - 0.06f) { _sndIn = true; ReloadSound(d.Class == WeaponClass.Pistol && d.SegStep > 0f || _rig != null && _rig.Kind == ReloadKind.Break ? "ShellIn" : "MagIn", 0.85f); }
                if (!_reloadAdded && now >= _reloadAddAt)
                {
                    int take = Mathf.Min(mag - a.clip, a.reserve);
                    a.clip += take; a.reserve -= take; _reloadAdded = true;
                }
                float boltAt = _reloadAddAt + (_reloadEnd - _reloadAddAt) * (_rig != null && _rig.Kind == ReloadKind.Break ? 0.42f : 0.50f);
                if (!_sndBolt && now >= boltAt)
                {
                    _sndBolt = true;
                    if (_rig != null && _rig.Kind == ReloadKind.Break) ReloadSound("Break", 0.9f);
                    else if (_reloadEmpty && !d.IsWonder && !d.Ballistic && d.Class != WeaponClass.Launcher) ReloadSound("Bolt", 0.85f);
                }
            }
            if (now >= _reloadEnd) _reloadEnd = 0f;
        }

        void ReloadSound(string kind, float vol)
        {
            var c = ArtLibrary.WeaponSound(CurrentDef, kind) ?? ArtLibrary.RandomSound("Weapons/_Common/" + kind);
            if (c == null) c = kind == "Dry" || kind == "Pin" ? ProcAudio.Tick() : ProcAudio.Reload();
            ProcAudio.PlayUi(c, vol);
        }
    }
}
