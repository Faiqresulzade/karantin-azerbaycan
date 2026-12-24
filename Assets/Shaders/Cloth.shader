// Karantin Azərbaycan - ipdən asılmış paltar: küləkdə yellənir (nöqtə rənginin R kanalı: 0 ipdə, 1 aşağı kənarda).
// Külək qlobaldır: _BQWind (xyz - istiqamət * güc, w - faza), StreetLife hər kadr verir. İşıq: ay (kölgəli), zondlar, lampalar; arxadan işıq keçir.
Shader "BakuQuarantine/Cloth"
{
    Properties
    {
        [MainTexture] _BaseMap ("Tekstura", 2D) = "white" {}
        [MainColor] _BaseColor ("Rəng", Color) = (1, 1, 1, 1)
        _Sway ("Yellənmə (m)", Range(0, 1.5)) = 0.55
        _Through ("Arxadan işıq", Range(0, 1)) = 0.35
        _Wrinkle ("Qırış", Range(0, 1.5)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _Sway, _Through, _Wrinkle;
        CBUFFER_END
        float4 _BQWind;
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        // dünya nöqtəsi və normalı küləklə: aşağı kənar küləyə tərəf qalxır, üstünə dalğa gəlir
        void Sway(inout float3 w, inout float3 n, float k)
        {
            float ph = dot(w.xz, float2(1.7, 1.3)) + _BQWind.w; float s = length(_BQWind.xz); float3 d = s > 0.001 ? float3(_BQWind.x, 0, _BQWind.z) / s : float3(1, 0, 0);
            float wave = sin(ph * 1.9 + w.y * 2.6) * 0.32 + sin(ph * 4.3 - w.y * 5.1) * 0.12;
            float a = k * k * _Sway * (s * (0.75 + wave) + 0.10 * wave);
            w += d * a; w.y += abs(a) * 0.35 * k; n = normalize(n - d * (cos(ph * 1.9 + w.y * 2.6) * 0.45 * s * k));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; half4 n : TEXCOORD2; half4 sh : TEXCOORD3; float2 raw : TEXCOORD4; };

            V vert(A v)
            {
                V o; float3 w = TransformObjectToWorld(v.p.xyz), n = TransformObjectToWorldNormal(v.n); Sway(w, n, v.c.r);
                o.w = w; o.cs = TransformWorldToHClip(w); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.n = half4(n, ComputeFogFactor(o.cs.z)); o.sh = half4(SampleSH(n), v.c.r); o.raw = v.uv; return o;
            }

            half4 frag(V i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 alb = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                // qırışlar: mismardan aşağı açılan bükmələr; yuxarıda sıx, aşağıda yumşaq. Toxunuş dənəsi və ətəkdə kir.
                float2 q = i.raw; half k = i.sh.w; half fold = sin(q.x * 19.0 + sin(q.y * 3.1 + q.x * 7.0) * 2.1) * 0.45h + sin(q.x * 43.0 - q.y * 9.0 + sin(q.x * 11.0) * 1.5) * 0.3h + sin(q.x * 8.0 + q.y * 5.0) * 0.35h; fold *= lerp(1.0h, 0.45h, k) * _Wrinkle;
                half3 T = normalize(cross(half3(0, 1, 0), i.n.xyz) + half3(0.0001h, 0, 0)); half3 N = normalize(i.n.xyz + T * fold * 0.55h) * IS_FRONT_VFACE(face, 1.0h, -1.0h);
                half weave = frac(sin(dot(floor(q * 260.0), float2(12.9898, 78.233))) * 43758.5453); alb *= (0.90h + 0.12h * weave) * (1.0h - 0.16h * saturate(-fold)) * lerp(1.0h, 0.72h, k * k);
                float4 sc = 0;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    sc = TransformWorldToShadowCoord(i.w);
                #endif
                Light m = GetMainLight(sc, i.w, unity_ProbesOcclusion); half nl = dot(N, m.direction);
                half3 c = i.sh.rgb + m.color * (m.shadowAttenuation * m.distanceAttenuation * (saturate(nl) + saturate(-nl) * _Through));
                #if defined(_ADDITIONAL_LIGHTS)
                    uint cnt = GetAdditionalLightsCount();
                    for (uint k = 0u; k < cnt; k++) { Light l = GetAdditionalLight(k, i.w); half d = dot(N, l.direction); c += l.color * (l.distanceAttenuation * (saturate(d) + saturate(-d) * _Through)); }
                #endif
                c *= alb; return half4(MixFog(c, InitializeInputDataFog(float4(i.w, 1), i.n.w)), 1);
            }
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
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            float4 vert(A v) : SV_POSITION { float3 w = TransformObjectToWorld(v.p.xyz), n = TransformObjectToWorldNormal(v.n); Sway(w, n, v.c.r); return TransformWorldToHClip(w); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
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
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(A v) { V o; float3 w = TransformObjectToWorld(v.p.xyz), n = TransformObjectToWorldNormal(v.n); Sway(w, n, v.c.r); o.p = TransformWorldToHClip(w); o.n = n; return o; }
            half4 frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
