// Karantin Azərbaycan - şəhər səthi: daş + üstündə qopmuş suvaq (iki tekstura dəsti), çirk və his. Bir materialla bütün bina:
// təkrarlanan tekstura hiss olunmur, çünki qatların sərhədini nöqtə rəngi (Blender: tools/blender/town/kit.py) və daşın hündürlüyü verir.
//   Nöqtə rəngi: R suvaq payı, G çirk, B AO, A his.   Tekstura alfası: hündürlük.
//   _TWO_LAYER söndürüləndə bir qatdır (daş haşiyə, taxta, dəmir): bir albedo + bir normal oxunuşu.
//   Low və Medium: _BQDetail (yaxından görünən dənə: qum, məsamə, çınqıl...) yalnız kameraya yaxın pikseldə oxunur - budaq məsafəyə görədir (_BQNear), ayrıca
//     variant yoxdur. Dənənin hündürlüyü suvağın kənarını da qırır, yoxsa sıxılmış hündürlüyün kvadratları pilləkən kimi görünürdü.
//   _BQ_SURF_HQ (qlobal, yalnız High və Ultra, World/TownSurface.cs qoyur): dənə hər yerdə, üstəlik _BQStone - hörgü xəritəsi: hər daşın öz çaları, parıltısı və azca əyilməsi olur.
//     Hörgü sıraları təkrar-təkrar sürüşdürülür (_Rows), suvağın kənarı milimetrlik qırıqdır, yağış izi, gölməçə, lightmap-dan lampa parıltısı.
Shader "BakuQuarantine/TownWall"
{
    Properties
    {
        [MainTexture] _BaseMap ("Daş (A: hündürlük)", 2D) = "white" {}
        [Normal] _BumpMap ("Daş normalı", 2D) = "bump" {}
        [MainColor] _BaseColor ("Daş rəngi", Color) = (1, 1, 1, 1)
        _ScaleA ("Daş: 1 / m", Float) = 0.5
        [Toggle(_TWO_LAYER)] _Two ("İki qat", Float) = 0
        _MapB ("Suvaq (A: hündürlük)", 2D) = "white" {}
        [Normal] _BumpB ("Suvaq normalı", 2D) = "bump" {}
        _ColorB ("Suvaq rəngi", Color) = (1, 1, 1, 1)
        _ScaleB ("Suvaq: 1 / m", Float) = 0.4
        _Bump ("Normal gücü", Range(0, 2)) = 1.2
        _Smooth ("Hamarlıq", Range(0, 1)) = 0.22
        _Metal ("Metal", Range(0, 1)) = 0
        _Dirt ("Çirk rəngi", Color) = (0.34, 0.28, 0.23, 1)
        _ScaleD ("Dənə: 1 / m", Float) = 2
        _DetA ("Daşın dənəsi (kvadrat nömrəsi)", Float) = 0
        _DetB ("Suvağın dənəsi", Float) = 1
        _DetK ("Dənə gücü", Range(0, 2)) = 1
        _Stone ("Hörgü xəritəsi (-1: yoxdur)", Float) = -1
        _StoneK ("Daşların fərqi", Range(0, 2)) = 0
        _Rows ("Sıra: say, sürüşmə, addım", Vector) = (0, 0, 0, 0)
        _Wet ("Gölməçə", Range(0, 1)) = 0
        _Patch ("Hörgüsüz səth: sahələrə böl", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "UniversalMaterialType" = "Lit" }
        LOD 300
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _Rows;
            half4 _BaseColor, _ColorB, _Dirt;
            float _ScaleA, _ScaleB, _ScaleD, _Stone, _DetA, _DetB, _Patch;
            half _Bump, _Smooth, _Metal, _Two, _Cull, _DetK, _StoneK, _Wet;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MapB); TEXTURE2D(_BumpB); TEXTURE2D_ARRAY(_BQDetail); SAMPLER(sampler_BQDetail);
        float4 _BQNear;                                                    // Low/Medium: x - dənənin söndüyü məsafə (m, 0 = söndürülüb), y - 1 / keçidin eni, z - teksturanın GPU-dakı ölçüsü, w - güc

        struct TownS { half3 alb, nt; half h, k, gloss, occ, wet; };       // wet: gölməçənin payı

        // böyük ləkələr: 3-9 m dalğa + 1.5-2 m-lik sahələr, nöqtədə hesablanır (piksel başına bir vurma)
        half TownMacro(float3 p)
        {
            float a = sin(p.x * 0.83 + p.y * 0.61 + 1.7 * sin(p.z * 0.57)) * sin(p.z * 0.74 - p.y * 0.38 + 1.3 * sin(p.x * 0.49 + 2.1));
            return (half)(a + 0.40 * sin(p.x * 3.7 + p.y * 2.9 + p.z * 1.3) * sin(p.z * 3.9 - p.y * 3.3 + p.x * 1.1 + 0.7));
        }

        // Low / Medium: dənə, w: yaxınlıq payı, z: kameradan dərinlik. LOD əl ilədir: budağın içində törəmə olmaz, bir oxunuş bir oxunuş qalır.
        half4 TownGrain(float2 uv, float z, float kind, half w)
        {
            float lod = log2(z) + log2(1.4 * _BQNear.z * _ScaleD / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y)) + _GlobalMipBias.x * 0.5;      // piksel neçə tekseldir; 0.7: az çözünürlükdə iri dənə
            return (SAMPLE_TEXTURE2D_ARRAY_LOD(_BQDetail, sampler_BQDetail, uv * (_ScaleD * 0.7), kind, lod) * 2.0h - 1.0h) * (max(_DetK, 0.95h) * (half)_BQNear.w * w);
        }

        half3 TownDirt(half3 c, half4 vc, half h, half macro)
        {
            c *= 1.0h + macro * half3(0.13h, 0.115h, 0.09h);
            c *= lerp(half3(1, 1, 1), _Dirt.rgb, saturate(vc.g * (1.18h - 0.72h * h)));     // çirk çuxurlara və dərzlərə yığılır
            return lerp(c, half3(0.020h, 0.017h, 0.015h), saturate(vc.a * 0.86h));
        }

        // k: suvaq payı 0..1 (normal qarışığı üçün də), h: hündürlük, d: dənə (uzaqda və lightmap keçidində 0)
        half3 TownAlbedo(float2 uv, half4 vc, half macro, float z, bool grain, out half k, out half h, out half4 d)
        {
            half4 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _ScaleA); k = 0; d = 0;
            #if defined(_TWO_LAYER)
                half4 b = SAMPLE_TEXTURE2D(_MapB, sampler_BaseMap, uv * _ScaleB); half s = 18.0h;
                half f = vc.r - (a.a - 0.5h) * 0.38h + (b.a - 0.5h) * 0.24h - 0.495h;          // suvaq əvvəl çıxıntılı daşdan qopur
            #endif
            if (grain)                                                                       // sabitdir: lightmap keçidində bu hissə kompilyasiyada silinir
            {
                half n = (half)saturate((_BQNear.x - z) * _BQNear.y);                        // 1: yaxın, 0: uzaq. Hər şey n-ə vurulur - budağın sərhədi görünmür
                UNITY_BRANCH if (n > 0)
                {
                    #if defined(_TWO_LAYER)
                        d = TownGrain(uv, z, f > 0 ? _DetB : _DetA, n); f += d.a * 0.042h; s += 26.0h * n;                 // kənar dənə boyu qırılır və kəskinləşir
                        half u = saturate(1.0h + f * 15.0h); a.rgb *= 1.0h - u * u * 0.42h * n;                             // suvağın qalınlığı daşın üstünə kölgə salır
                        b.rgb *= 1.0h + d.b + (b.a - 0.45h) * 0.18h * n; b.a += d.a * 0.16h;
                    #else
                        d = TownGrain(uv, z, _DetA, n);
                    #endif
                    a.rgb *= 1.0h + d.b + (a.a - 0.45h) * 0.18h * n; a.a += d.a * 0.16h;
                }
            }
            half3 c = a.rgb * _BaseColor.rgb; h = a.a;
            #if defined(_TWO_LAYER)
                k = saturate(f * s + 0.5h); half edge = (1.0h - abs(k * 2.0h - 1.0h)) * 0.55h;    // suvağın qalınlığı: kənarda nazik kölgə
                c = lerp(c, b.rgb * _ColorB.rgb, k) * (1.0h - edge); h = lerp(a.a, b.a, k);
            #endif
            return TownDirt(c, vc, h, macro);
        }

        #if defined(_BQ_SURF_HQ)
        TEXTURE2D_ARRAY(_BQStone); SAMPLER(sampler_BQStone);

        // Hörgüsü olmayan səth (suvaq, asfalt, beton) əyri sahələrə bölünür, hər sahə teksturanın başqa yerini göstərir - təkrar itir.
        // Yalnız sahələrin sərhədində (pikselin ~1/4-i) ikinci oxunuş var, keçid hündürlüyə görədir. t: 0 = tək oxunuş, 0.5 = sərhəd
        struct TownArea { float2 o0, o1; half t, tone; };
        TownArea TownSplit(float2 uv, float seed)
        {
            float n = 0.95 * (sin(uv.x * 0.83 + 1.7 * sin(uv.y * 0.61 + seed)) + sin(uv.y * 0.97 + 1.5 * sin(uv.x * 0.67 - seed))) + 0.12 * sin(uv.x * 4.1 + 2.0 * sin(uv.y * 3.7)), c = floor(n), f = n - c, s = f > 0.5 ? 1 : -1;
            TownArea a; a.t = (half)saturate(0.5 - (0.5 - abs(f - 0.5)) * 2.9); a.o0 = frac(c * float2(0.618034, 0.381) + seed); a.o1 = frac((c + s) * float2(0.618034, 0.381) + seed);
            float2 q = frac(float2(c, c + s) * 0.7236) * 2.0 - 1.0; a.tone = (half)lerp(q.x, q.y, a.t); return a;
        }
        void TownTap(TEXTURE2D_PARAM(ta, sa), TEXTURE2D_PARAM(tn, sn), float2 uv, float2 dx, float2 dy, TownArea r, out half4 c, out half3 n)
        {
            c = SAMPLE_TEXTURE2D_GRAD(ta, sa, uv + r.o0, dx, dy); n = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(tn, sn, uv + r.o0, dx, dy), _Bump);
            UNITY_BRANCH if (r.t > 0)
            {
                half4 d = SAMPLE_TEXTURE2D_GRAD(ta, sa, uv + r.o1, dx, dy); half w = saturate(0.5h + (r.t - 0.5h) * 2.4h + (d.a - c.a) * 0.7h);
                c = lerp(c, d, w); n = lerp(n, UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(tn, sn, uv + r.o1, dx, dy), _Bump), w);
            }
        }

        // up: üzün yuxarı baxması (döşəmə 1, divar 0)
        TownS TownFine(float2 uv, half4 vc, half macro, float3 pw, half up)
        {
            TownS o; float2 ua = uv * _ScaleA, dx = ddx(ua), dy = ddy(ua), ux = ddx(uv), uy = ddy(uv); float px = sqrt(abs(ux.x * uy.y - ux.y * uy.x)) + 1e-6;     // px: pikselin eni, m
            // hər hörgü sırası (və ya hər təkrar) yana sürüşür: eyni daş alt-alta düşmür. Sərhəd dərzin içindədir.
            float sh = frac(floor(ua.y * _Rows.x + _Rows.y) * 0.618034); ua.x += _Rows.z > 0 ? floor(sh * _Rows.z) / _Rows.z : sh;
            TownArea za = (TownArea)0; if (_Patch > 0) za = TownSplit(uv, 0.7);
            half4 a; half3 n; TownTap(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), ua, dx, dy, za, a, n); half3 c = a.rgb * _BaseColor.rgb; half h = a.a, tone = za.tone;

            // hörgü xəritəsi: hər daşın mərkəzi -> daşa xas iki təsadüfi ədəd (şəhər boyu təkrarlanmır)
            half2 r = 0; half e = 1;
            UNITY_BRANCH if (_Stone >= 0)
            {
                half3 s = SAMPLE_TEXTURE2D_ARRAY_GRAD(_BQStone, sampler_BQStone, ua, _Stone, dx * _GlobalMipBias.y, dy * _GlobalMipBias.y).rgb; float2 q = ua + (s.rg - 0.5) * 0.5;
                r = (half2)sin(float2(dot(q, float2(27.1, 41.7)), dot(q, float2(-33.3, 23.9)) + 1.7)) * _StoneK; e = s.b;
            }

            half k = 0;
            #if defined(_TWO_LAYER)
                float2 ub = uv * _ScaleB; TownArea zb = TownSplit(uv, 3.1); half4 b; half3 nb; TownTap(TEXTURE2D_ARGS(_MapB, sampler_BaseMap), TEXTURE2D_ARGS(_BumpB, sampler_BumpMap), ub, ddx(ub), ddy(ub), zb, b, nb); half ah = _Stone >= 0 ? a.a * 0.24h + min(e * 1.3h, 1.0h) * 0.52h + r.x * 0.13h : a.a;      // hörgüdə suvaq dərzdə qalır, bəzi daşlar bütöv açılır
                float f = vc.r - (ah - 0.5h) * 0.55h + (b.a - 0.5h) * 0.26h;
                half4 D = SAMPLE_TEXTURE2D_ARRAY(_BQDetail, sampler_BQDetail, uv * _ScaleD, f > 0.47 ? _DetB : _DetA);
            #else
                half4 D = SAMPLE_TEXTURE2D_ARRAY(_BQDetail, sampler_BQDetail, uv * _ScaleD, _DetA);
            #endif
            D = (D * 2.0h - 1.0h) * _DetK;

            // daş: çalar, dərz xətti, hər daş bir az başqa tərəfə baxır (lampa işığını növbə ilə tutur)
            half ins = saturate((e + D.a * 0.22h - 0.10h) * 6.0h);
            c *= (1.0h + r.x * 0.17h * ins + tone * 0.05h) * lerp(half3(1, 1, 1), half3(1.07h, 1.0h, 0.90h), r.y * 0.6h * ins) * (0.84h + 0.16h * ins); n.xy += r * 0.055h * ins;
            c *= 1.0h + saturate((0.36h - h) * 5.0h) * ins * saturate(r.y * 3.0h) * 0.85h;           // gözə çarpan tünd oyuq daşların yarısında silinir: uzaqdan şəbəkə kimi təkrarlanırdı
            half dep = (h - 0.45h) * 0.7h - (1.0h - ins) * 0.24h;                      // gölməçə üçün dərinlik (dənəsiz)

            #if defined(_TWO_LAYER)
                // suvağın kənarı: f yamacına bölünür, kənara qədər məsafə (m, metr) alınır - hər məsafədə kəskindir, qırığı 1-3 sm. Yamac hörgü xəritəsindən
                // götürülür (daşın kənarında dik, üzündə yastı): ekran törəməsi sıxılmış hündürlüyün damalarını göstərirdi, o yalnız istiqaməti verir
                float fx = ddx(f), fy = ddy(f), det = ux.x * uy.y - ux.y * uy.x; float2 g = float2(fx * uy.y - fy * ux.y, fy * ux.x - fx * uy.x) / (abs(det) < 1e-12 ? 1e-12 : det); float sl = 1.1 + 7.0 * saturate((0.80 - e) * 6.0) * saturate(e * 12.0), gn = length(g);
                float m = (f - 0.47) / sl + D.a * min(0.030, 0.045 / sl); f = clamp(f, 0.0, 1.0);
                k = (half)clamp(saturate(m / max(px * 1.4, 0.0012) + 0.5), saturate((f - 0.53) * 20.0), saturate((f - 0.41) * 20.0));
                half under = (half)(saturate(1.0 + m / 0.022) * saturate((f - 0.32) * 8.0)), rim = (half)(saturate(1.0 - m / 0.010) * saturate((0.60 - f) * 9.0)) * k; half2 gd = (half2)(g / max(gn, 1.5)); half fine = (half)saturate(1.6 - px * 160.0) * (1.0h - 0.8h * up); under *= 1.0h - 0.6h * up;      // yerdə torpaq qalın deyil
                half3 cb = b.rgb * _ColorB.rgb * (1.0h + zb.tone * 0.07h);
                c *= 1.0h - under * under * (1.0h - k) * (0.42h + 0.22h * gd.y);        // suvağın altındakı kölgə, yuxarıdan asılanda tünd
                cb *= 1.0h - rim * 0.28h * fine; nb.xy -= gd * rim * 0.75h * fine;
                c = lerp(c, cb, k); n = lerp(n, nb, k); h = lerp(a.a, b.a, k); ins = lerp(ins, 1.0h, k); dep = lerp(dep, (b.a - 0.5h) * 0.5h, k);
            #endif

            c *= 1.0h + D.b; n.xy += D.rg; h = saturate(h + D.a * 0.16h);
            // yağış izi: divarda yuxarıdan aşağı, ləkəli
            half st = (half)(sin(uv.x * 9.3 + 2.0 * sin(uv.x * 2.7 + pw.y * 0.21)) * sin(uv.x * 23.1 + 0.6 * sin(pw.y * 1.3)) * 0.5 + 0.5); st = saturate(st * st * 1.5h - 0.35h + macro * 0.45h) * (1.0h - up) * saturate(0.35h + 0.9h * vc.g);
            c *= 1.0h - st * half3(0.26h, 0.30h, 0.34h) * (1.15h - 0.5h * h);
            c = TownDirt(c, vc, h, macro);

            // gölməçə: əvvəl dərz və çuxur dolur
            half w = 0;
            UNITY_BRANCH if (_Wet > 0)
            {
                float2 p = pw.xz; half pn = (half)(sin(p.x * 1.31 + 1.9 * sin(p.y * 0.83 + 0.4)) * sin(p.y * 1.17 + 1.6 * sin(p.x * 0.71 + 1.9)) + 0.35 * sin(p.x * 4.3 + 2.0 * sin(p.y * 3.1)));
                w = saturate((pn * 0.55h + macro * 0.25h - 0.21h - dep) * 4.0h) * _Wet * up * saturate(vc.b * 5.0h - 4.0h);
            }
            c *= 1.0h - 0.42h * w; n = lerp(n, half3(0, 0, 1), saturate(w * 1.15h - 0.12h));
            o.alb = c; o.nt = n; o.h = h; o.k = k; o.wet = w;
            o.gloss = lerp(saturate(_Smooth * (0.38h + 1.05h * h) * (1.0h + 0.35h * r.y) + D.a * 0.10h) * (1.0h - 0.6h * vc.a), 0.94h, w);
            o.occ = lerp(0.45h, 1.0h, saturate(h * 1.6h + k * 0.4h)) * (0.78h + 0.22h * ins); return o;
        }
        #endif
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _TWO_LAYER
            #define _NORMALMAP 1
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT                  // _LOW/_MEDIUM yalnız VR telefonlarda istənir
            #pragma multi_compile_fragment _ _BQ_SURF_HQ
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; float2 staticLightmapUV : TEXCOORD1; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; float4 positionWS : TEXCOORD1; half4 normalWS : TEXCOORD2; half4 tangentWS : TEXCOORD3; half4 color : COLOR;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 4);
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0; VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz); VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS; o.positionWS = float4(p.positionWS, p.positionCS.w); o.uv = float3(v.uv, TownMacro(p.positionWS)); o.color = v.color;
                o.normalWS = half4(n.normalWS, ComputeFogFactor(p.positionCS.z)); o.tangentWS = half4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                OUTPUT_LIGHTMAP_UV(v.staticLightmapUV, unity_LightmapST, o.staticLightmapUV);
                #if !defined(LIGHTMAP_ON)
                    o.vertexSH = SampleSHVertex(n.normalWS);
                #endif
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                #if defined(_BQ_SURF_HQ)
                    TownS q = TownFine(i.uv.xy, i.color, i.uv.z, i.positionWS.xyz, saturate(i.normalWS.y * 4.0h - 3.0h)); half3 nt = q.nt;
                #else
                    half k, h; half4 g; half3 alb = TownAlbedo(i.uv.xy, i.color, i.uv.z, i.positionWS.w, true, k, h, g);
                    half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv.xy * _ScaleA), _Bump);
                    #if defined(_TWO_LAYER)
                        nt = lerp(nt, UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpB, sampler_BumpMap, i.uv.xy * _ScaleB), _Bump), k);
                    #endif
                    nt.xy += g.rg;
                #endif
                half3 N = i.normalWS.xyz * (IS_FRONT_VFACE(face, 1.0h, -1.0h)), B = i.tangentWS.w * cross(N, i.tangentWS.xyz);
                InputData d = (InputData)0; d.positionWS = i.positionWS.xyz; d.positionCS = i.positionCS; d.normalWS = normalize(nt.x * i.tangentWS.xyz + nt.y * B + nt.z * N);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS.xyz); d.fogCoord = InitializeInputDataFog(float4(i.positionWS.xyz, 1), i.normalWS.w);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    d.shadowCoord = TransformWorldToShadowCoord(i.positionWS.xyz);
                #endif
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.bakedGI = SAMPLE_GI(i.staticLightmapUV, i.vertexSH, d.normalWS); d.shadowMask = SAMPLE_SHADOWMASK(i.staticLightmapUV);
                // ən qaranlıq künc də tam qara olmasın (kiçik detalların lightmap teksellərini də örtür)
                d.bakedGI += (d.normalWS.y > 0 ? lerp(unity_AmbientEquator.rgb, unity_AmbientSky.rgb, d.normalWS.y) : lerp(unity_AmbientEquator.rgb, unity_AmbientGround.rgb, -d.normalWS.y)) * 0.45h * i.color.b;
                SurfaceData s = (SurfaceData)0; s.metallic = _Metal; s.normalTS = nt; s.alpha = 1;
                #if defined(_BQ_SURF_HQ)
                    s.albedo = q.alb; s.smoothness = q.gloss; s.occlusion = q.occ * lerp(0.35h, 1.0h, i.color.b);
                #else
                    s.albedo = alb; s.smoothness = saturate(_Smooth * (0.5h + h)) * (1.0h - 0.6h * i.color.a);
                    s.occlusion = lerp(0.45h, 1.0h, saturate(h * 1.6h + k * 0.4h)) * lerp(0.35h, 1.0h, i.color.b);
                #endif
                half4 c = UniversalFragmentPBR(d, s);
                #if defined(_BQ_SURF_HQ) && defined(LIGHTMAP_ON) && defined(DIRLIGHTMAP_COMBINED)
                    // küçə lampaları tam baked-dir və özləri parıltı vermir: istiqamət lightmap-dan götürülür, daşın və yaş yerin üstündə lampa parlayır
                    half3 ld = SAMPLE_TEXTURE2D_LIGHTMAP(LIGHTMAP_INDIRECTION_NAME, LIGHTMAP_SAMPLER_NAME, i.staticLightmapUV).xyz - 0.5h; half ll = length(ld);
                    BRDFData bd; half al = 1; InitializeBRDFData(s.albedo, s.metallic, half3(0, 0, 0), min(s.smoothness, 0.82h), al, bd);
                    c.rgb += min(DirectBRDFSpecular(bd, d.normalWS, ld / max(ll, 1e-3h), d.viewDirectionWS), 24.0h) * bd.specular * d.bakedGI * saturate(ll * 2.4h - 0.15h) * saturate(s.smoothness * 2.6h - 0.3h) * s.occlusion;
                #endif
                c.rgb = MixFog(c.rgb, d.fogCoord); return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 vert(float4 p : POSITION, float3 n : NORMAL) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(p.xyz), nw = TransformObjectToWorldNormal(n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 l = normalize(_LightPosition - w);
                #else
                    float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w, nw, l)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 p : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(float4 p : POSITION, float3 n : NORMAL) { V o; o.p = TransformObjectToHClip(p.xyz); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _TWO_LAYER
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; };
            V vert(A v) { V o; o.p = UnityMetaVertexPosition(v.p.xyz, v.uv1, v.uv2); o.uv = v.uv; o.c = v.c; return o; }
            half4 frag(V i) : SV_Target { half k, h; half4 g; MetaInput m = (MetaInput)0; m.Albedo = TownAlbedo(i.uv, i.c, 0, 1, false, k, h, g); return UnityMetaFragment(m); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
