// Karantin Azərbaycan - təkmilləşdirilmiş silahın kamuflyajı (BO2-dəki kimi canlı örtük): silahın öz materialının ÜSTÜNDƏN
// ikinci material kimi çəkilir (additiv). Obyekt fəzasında axan enerji damarları + altıbucaqlı şəbəkə + kənar parıltısı.
// Naxış metrlə ölçülür (obyektin miqyası çıxılır), ona görə müxtəlif ölçülü modellərdə eyni sıxlıqdadır. GLES3 (target 3.5).
Shader "BakuQuarantine/UpgradeCamo"
{
    Properties
    {
        _ColorA ("Rəng A", Color) = (0.55, 0.15, 1.0, 1)
        _ColorB ("Rəng B", Color) = (0.1, 0.75, 1.0, 1)
        _Scale ("Naxış sıxlığı (1/m)", Range(2, 60)) = 22
        _Speed ("Axın sürəti", Range(0, 4)) = 0.9
        _Line ("Damar gücü", Range(0, 6)) = 2.2
        _Hex ("Şəbəkə gücü", Range(0, 3)) = 0.45
        _Rim ("Kənar gücü", Range(0, 4)) = 1.3
        _Base ("Əsas parıltı", Range(0, 1)) = 0.06
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Camo"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB;
                float _Scale, _Speed, _Line, _Hex, _Rim, _Base;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 p : TEXCOORD0; float3 nw : TEXCOORD1; float3 vw : TEXCOORD2; };

            V vert(A i)
            {
                V o;
                float3 ws = TransformObjectToWorld(i.pos.xyz);
                o.cs = TransformWorldToHClip(ws);
                // obyekt fəzası, metrə çevrilmiş (miqyas çıxılır)
                float sc = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                o.p = i.pos.xyz * sc * _Scale;
                o.nw = TransformObjectToWorldNormal(i.n);
                o.vw = GetWorldSpaceViewDir(ws);
                return o;
            }

            float hexDist(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float2 a = fmod(abs(p), s) - s * 0.5;
                float2 b = fmod(abs(p - s * 0.5), s) - s * 0.5;
                float2 g = dot(a, a) < dot(b, b) ? a : b;
                float2 q = abs(g);
                return max(dot(q, normalize(float2(1.0, 1.7320508))), q.x);   // 0 mərkəz ... 0.5 kənar
            }

            half4 frag(V i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float3 p = i.p;
                // axan damarlar: üç sinus dalğasının hasilindən incə xətlər
                float n = sin(p.x * 0.9 + t * 1.3) * sin(p.y * 1.3 - t * 0.9) * sin(p.z * 0.7 + t * 0.6);
                float band = abs(frac(n * 2.5 + t * 0.2) - 0.5);
                float veins = smoothstep(0.07, 0.0, band);
                // altıbucaqlı şəbəkə (lülə boyunca, yavaş nəbz)
                float h = hexDist(float2(p.z * 0.35, p.y * 0.35 + p.x * 0.2));
                float hexLine = smoothstep(0.43, 0.5, h) * (0.55 + 0.45 * sin(t * 2.0 + p.z * 0.3));
                float3 nw = normalize(i.nw), vw = normalize(i.vw);
                float rim = pow(1.0 - saturate(dot(nw, vw)), 3.0);
                float mixv = 0.5 + 0.5 * sin(t * 0.7 + p.z * 0.15 + p.y * 0.1);
                half3 col = lerp(_ColorA.rgb, _ColorB.rgb, mixv);
                float e = veins * _Line + hexLine * _Hex + rim * _Rim + _Base;
                return half4(col * e, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
