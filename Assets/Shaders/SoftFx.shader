// Baku Quarantine - yumşaq effektlər: lampa halosu və işıq konusu (additiv), yerə yayılan duman (alfa).
// Hissəcik rəngi (vertex color) və tekstura alfası ilə; duman effektində səthlərə yaxınlaşanda yumşalır (soft particles).
//  _BQ_COMBINED: bütün lampaların halosu/konusu bir neçə statik meshdə birləşdirilib (yüzlərlə hissəcik sistemi əvəzinə).
//    TEXCOORD1.xy - halonun kameraya baxan küncü (m), .z - yanıb-sönmə toxumu (0 = sabit). Yanıb-sönmə LightFlicker.Pattern
//    ilə eyni deterministik funksiyadır, ona görə işıq mənbəyi ilə halo sinxron sönür.
//  _BQSoftParticles (qlobal, QualityAutoSelector): 0 olanda dərinlik teksturası oxunmur (Low/Medium-da o yoxdur).
Shader "BakuQuarantine/SoftFx"
{
    Properties
    {
        _BaseMap ("Tekstura", 2D) = "white" {}
        _BaseColor ("Rəng", Color) = (1, 1, 1, 1)
        _Intensity ("Güc", Range(0, 8)) = 1
        _SoftDist ("Yumşaq kənar (m)", Range(0, 4)) = 1
        _VFade ("Şaquli sönmə (konus)", Range(0, 1)) = 0
        _Pull ("Kameraya çəkmə (m, halo)", Range(0, 2)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst", Float) = 1
        _FogToBlack ("Additiv dumanda qaralsın", Float) = 1
        [Toggle(_BQ_COMBINED)] _Combined ("Birləşdirilmiş mesh", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Fx"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma shader_feature_local _BQ_COMBINED
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half4 _BaseColor; half _Intensity, _SoftDist, _VFade, _Pull, _SrcBlend, _DstBlend, _FogToBlack, _Combined;
            CBUFFER_END
            float _BQSoftParticles;

            struct A
            {
                float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR;
            #if defined(_BQ_COMBINED)
                float4 bb : TEXCOORD1;
            #endif
            };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float4 screen : TEXCOORD1; float fog : TEXCOORD2; float eyeZ : TEXCOORD3; };

            // LightFlicker.cs-dəki eyni funksiya (C# ilə bit-bit eynidir)
            uint BqHash(uint x) { x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16; return x; }
            float BqHash01(uint x) { return (float)(BqHash(x) & 0xFFFFFFu) / 16777216.0; }
            float BqFlicker(float t, float seed)
            {
                uint s = (uint)(seed * 1000.0 + 0.5);
                uint w = (uint)floor(t * 0.4);
                if (BqHash01(w * 7919u + s * 13u) < 0.55) return 1.0;           // bu pəncərədə sabit yanır
                uint k = (uint)floor(t * 9.0);
                if (BqHash01(k * 104729u + s * 31u) < 0.32) return 0.04;        // qısa sönmə
                return 0.8 + 0.25 * BqHash01(k * 1299709u + s);
            }

            V vert(A v)
            {
                V o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.color = v.color;
            #if defined(_BQ_COMBINED)
                // halo: mərkəzdən kameraya baxan kvadrat (və divardan bir az kameraya tərəf çəkilir ki, yarısı kəsilməsin)
                float3 toCam = _WorldSpaceCameraPos - posWS;
                posWS += toCam * (_Pull / max(length(toCam), 0.01));
                posWS += UNITY_MATRIX_V[0].xyz * v.bb.x + UNITY_MATRIX_V[1].xyz * v.bb.y;
                if (v.bb.z > 0) o.color *= BqFlicker(_Time.y, v.bb.z);
            #endif
                float3 posVS = TransformWorldToView(posWS);
                o.positionCS = TransformWViewToHClip(posVS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.screen = ComputeScreenPos(o.positionCS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.eyeZ = -posVS.z;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 c = t * _BaseColor * i.color;
                c.rgb *= _Intensity;
                if (_VFade > 0) c *= lerp(1.0, saturate(i.uv.y), _VFade);     // konus: aşağıya doğru sönür
                // yumşaq hissəciklər: səthə yaxın kəsişmə görünməsin (yalnız dərinlik teksturası olan səviyyələrdə)
                if (_SoftDist > 0.001 && _BQSoftParticles > 0.5)
                {
                    float2 suv = i.screen.xy / i.screen.w;
                    float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                    c *= saturate((scene - i.eyeZ) / _SoftDist);
                }
                if (_FogToBlack > 0.5)
                {
                    c.rgb *= c.a;                                                // additiv: alfa rəngə vurulur (əks halda kvadrat görünürdü)
                    c.rgb = MixFogColor(c.rgb, half3(0, 0, 0), i.fog);           // uzaqda dumana qarışıb itir
                }
                else c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
            ENDHLSL
        }
    }
}
