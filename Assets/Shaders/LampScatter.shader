// Karantin Azərbaycan - küçə lampasının dumandakı işığı. Əvvəl içi boş konus qabığı idi: kənarları kəskin kəsilirdi, havada üçbucaq görünürdü (Faig, 2026-12-30).
// İndi hər lampa kameraya baxan bir kvadratdır, hər pikseldə baxış şüası boyu səpilən işıq hesablanır (nöqtəvi mənbənin inteqralı, 4 nümunə):
// lampaya yaxın güclü, uzaqlaşdıqca 1/r ilə sönür; papaq yuxarını örtür, yan sərhəd geniş və yumşaqdır - heç yerdə düz kənar yoxdur.
// Mesh: POSITION - lampanın mərkəzi, COLOR - lampanın rəngi (isti / lüminessent), TEXCOORD1.xy - küncün yeri (m), .z - yanıb-sönmə toxumu, .w - radius (m).  Bir lay, tekstura yoxdur.
Shader "BakuQuarantine/LampScatter"
{
    Properties
    {
        _BaseColor ("Rəng", Color) = (1, 0.7, 0.4, 1)
        _Intensity ("Güc", Range(0, 2)) = 0.05
        _Pull ("Kameraya çəkmə (m)", Range(0, 3)) = 1.2
        _Shade ("Papağın kənarı: kosinus (sönür, tam)", Vector) = (-0.05, 0.85, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Fx"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; float4 _Shade; half _Intensity, _Pull;
            CBUFFER_END
            float _BQSoftParticles;

            struct A { float4 positionOS : POSITION; half4 color : COLOR; float4 bb : TEXCOORD1; };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                nointerpolation float4 lamp : TEXCOORD1;                 // lampanın yeri, radius
                float4 screen : TEXCOORD2;
                float2 fogK : TEXCOORD3;                                  // duman, güc (yanıb-sönmə və yaxında itmə)
                nointerpolation half3 color : COLOR;
            };

            // SoftFx.shader və LightFlicker.cs ilə eyni
            uint BqHash(uint x) { x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16; return x; }
            float BqHash01(uint x) { return (float)(BqHash(x) & 0xFFFFFFu) / 16777216.0; }
            float BqFlicker(float t, float seed)
            {
                uint s = (uint)(seed * 1000.0 + 0.5);
                uint w = (uint)floor(t * 0.4);
                if (BqHash01(w * 7919u + s * 13u) < 0.55) return 1.0;
                uint k = (uint)floor(t * 9.0);
                if (BqHash01(k * 104729u + s * 31u) < 0.32) return 0.04;
                return 0.8 + 0.25 * BqHash01(k * 1299709u + s);
            }

            #define DROP 0.42                                             // kvadrat aşağı sürüşür: işıq papağın altındadır

            V vert(A v)
            {
                V o; o.color = v.color.rgb * _BaseColor.rgb;
                float3 lamp = TransformObjectToWorld(v.positionOS.xyz); float R = v.bb.w;
                float3 c = lamp - float3(0, R * DROP, 0), toCam = _WorldSpaceCameraPos - c; float L = max(length(toCam), 0.01);
                c += toCam * (min(_Pull, L * 0.5) / L);
                o.posWS = c + UNITY_MATRIX_V[0].xyz * v.bb.x + UNITY_MATRIX_V[1].xyz * v.bb.y;
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.lamp = float4(lamp, R);
                o.screen = ComputeScreenPos(o.positionCS);
                o.fogK.x = ComputeFogFactor(o.positionCS.z);
                o.fogK.y = saturate((L - 0.8) * 0.5) * (v.bb.z > 0 ? BqFlicker(_Time.y, v.bb.z) : 1.0);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 dir = normalize(i.posWS - _WorldSpaceCameraPos), oc = i.lamp.xyz - _WorldSpaceCameraPos;
                float t0 = dot(oc, dir); float3 q = dir * t0 - oc;        // şüanın lampaya ən yaxın nöqtəsi (lampaya görə)
                float r = length(q) + 0.05, R = i.lamp.w;
                float3 e = q + float3(0, R * DROP, 0); float w = saturate(1.0 - dot(e, e) / (R * R)); w *= w;     // kvadratın kənarında tam sıfır
                float scene = 1e5;
                if (_BQSoftParticles > 0.5)
                    scene = LinearEyeDepth(SampleSceneDepth(i.screen.xy / i.screen.w), _ZBufferParams) / max(0.05, dot(dir, -UNITY_MATRIX_V[2].xyz));
                // bərabər bucaqlı nümunələr: 1/d² vuruğu öz-özünə ixtisar olunur, qalan yalnız papağın kölgəsi və məsafədir
                static const float K[4] = { -1.6, -0.42, 0.42, 1.6 };
                float s = 0;
                for (int k = 0; k < 4; k++)
                {
                    float tk = r * K[k]; float3 p = q + dir * tk; float d = length(p) + 1e-3;
                    float f = saturate(1.0 - d / (R * 1.45));
                    s += smoothstep(_Shade.x, _Shade.y, -p.y / d) * f * f * saturate((scene - (t0 + tk)) * 1.5 + 0.5);
                }
                float3 c = i.color * (_Intensity * i.fogK.y * w * s * 0.25 / (r + 0.12));
                return half4(MixFogColor(c, half3(0, 0, 0), i.fogK.x), 0);
            }
            ENDHLSL
        }
    }
}
