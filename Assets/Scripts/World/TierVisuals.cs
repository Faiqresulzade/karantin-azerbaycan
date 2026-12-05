// Baku Quarantine - keyfiyyət səviyyəsinə görə xəritənin vizual "ağırlıqları": post-effektlər (bloom, dən, xromatik),
// lampa konusları, yerə yayılan duman, propların/ağacların kölgə proksiləri. Səviyyə dəyişəndə (menyu və ya PerfGovernor)
// dərhal yenidən tətbiq olunur. MapRuntime xəritə səhnəsi açılanda əlavə edir.
using System.Collections.Generic;
using BakuQuarantine.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BakuQuarantine.World
{
    public class TierVisuals : MonoBehaviour
    {
        GameObject _cones, _mist;
        readonly List<Renderer> _propProxies = new List<Renderer>(), _foliageProxies = new List<Renderer>();
        Bloom _bloom; FilmGrain _grain; ChromaticAberration _chroma;

        void Start()
        {
            _cones = GameObject.Find("/Atmosphere/LampCones");
            _mist = GameObject.Find("/Atmosphere/Mist");
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!r.name.EndsWith("_ShadowProxy")) continue;
                if (r.gameObject.layer == Layers.Foliage) _foliageProxies.Add(r);
                else if (r.gameObject.layer == Layers.Props) _propProxies.Add(r);
            }
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (!v.isGlobal || v.sharedProfile == null) continue;
                var p = v.profile;                                   // nüsxə: asset dəyişmir
                if (p.TryGet(out Bloom b)) _bloom = b;
                if (p.TryGet(out FilmGrain g)) _grain = g;
                if (p.TryGet(out ChromaticAberration c)) _chroma = c;
            }
            Apply();
            QualityAutoSelector.OnTierChanged += Apply;
        }

        void OnDestroy() => QualityAutoSelector.OnTierChanged -= Apply;

        void Apply()
        {
            var t = PerfTiers.Current;
            if (_cones) _cones.SetActive(t.Cones);
            if (_mist) _mist.SetActive(t.Mist);
            foreach (var r in _propProxies) if (r) r.enabled = t.PropShadows;
            foreach (var r in _foliageProxies) if (r) r.enabled = t.FoliageShadows;
            if (_bloom != null)
            {
                _bloom.active = t.Bloom;
                // mobil: dörddəbir çözünürlükdən başla, az iterasiya (Ultra - yarım)
                _bloom.downscale.Override(PerfTiers.Level >= 3 ? BloomDownscaleMode.Half : BloomDownscaleMode.Quarter);
                _bloom.maxIterations.Override(PerfTiers.Level >= 3 ? 6 : 4);
                _bloom.highQualityFiltering.Override(false);
            }
            if (_grain != null) _grain.active = t.FilmGrain;
            if (_chroma != null) _chroma.active = t.Chromatic;
            var cam = Camera.main;
            if (cam != null) QualityAutoSelector.ApplyCamera(cam);
        }
    }
}
