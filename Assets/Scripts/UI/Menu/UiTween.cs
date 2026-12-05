// Baku Quarantine - UI üçün kiçik animasiya icraçısı (vaxt miqyasından asılı deyil: fasilədə də işləyir).
// Redaktorda (CI kadrları, play rejimi yoxdur) Instant = true - hər animasiya dərhal son vəziyyətinə keçir.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BakuQuarantine.UI
{
    public sealed class UiTween : MonoBehaviour
    {
        struct Job { public UnityEngine.Object Owner; public bool HasOwner; public float T0, Dur, Delay; public Action<float> Step; public Action Done; public int Id; }

        static UiTween _inst;
        static int _nextId = 1;
        readonly List<Job> _jobs = new List<Job>();
        readonly List<Job> _add = new List<Job>();

        /// <summary>Redaktorda kadr üçün: animasiyalar gözlənilmədən son vəziyyətə keçir.</summary>
        public static bool Instant;

        static UiTween Inst
        {
            get
            {
                if (_inst != null) return _inst;
                var go = new GameObject("UiTween") { hideFlags = HideFlags.HideInHierarchy };
                if (Application.isPlaying) DontDestroyOnLoad(go);
                _inst = go.AddComponent<UiTween>();
                return _inst;
            }
        }

        /// <summary>p: 0..1 (ease-out). Owner silinəndə iş dayanır. Qaytarılan id ilə Kill.</summary>
        public static int Run(UnityEngine.Object owner, float dur, Action<float> step, Action done = null, float delay = 0f)
        {
            if (Instant || !Application.isPlaying)
            {
                step?.Invoke(1f); done?.Invoke();
                return 0;
            }
            var j = new Job { Owner = owner, HasOwner = owner != null, T0 = Time.unscaledTime, Dur = Mathf.Max(0.0001f, dur), Delay = delay, Step = step, Done = done, Id = _nextId++ };
            Inst._add.Add(j);
            if (delay <= 0f) step?.Invoke(0f);
            return j.Id;
        }

        public static void Kill(int id)
        {
            if (_inst == null || id == 0) return;
            _inst._jobs.RemoveAll(j => j.Id == id);
            _inst._add.RemoveAll(j => j.Id == id);
        }

        public static float EaseOut(float p) { p = Mathf.Clamp01(p); float q = 1f - p; return 1f - q * q * q; }
        public static float EaseInOut(float p) { p = Mathf.Clamp01(p); return p * p * (3f - 2f * p); }

        void Update()
        {
            if (_add.Count > 0) { _jobs.AddRange(_add); _add.Clear(); }
            float now = Time.unscaledTime;
            for (int i = _jobs.Count - 1; i >= 0; i--)
            {
                var j = _jobs[i];
                if (j.HasOwner && j.Owner == null) { _jobs.RemoveAt(i); continue; }
                float t = now - j.T0 - j.Delay;
                if (t < 0f) continue;
                float p = Mathf.Clamp01(t / j.Dur);
                try { j.Step?.Invoke(EaseOut(p)); }
                catch (Exception e) { Debug.LogException(e); _jobs.RemoveAt(i); continue; }
                if (p >= 1f)
                {
                    _jobs.RemoveAt(i);
                    try { j.Done?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
                }
            }
        }
    }
}
