// Karantin Azərbaycan - döyüş effektlərinin tək hissəcik şeyderi (HitFx, QuadFx, AirFx): bir tekstura oxunuşu, işıqsız, zəif GPU üçün yüngül.
// "Resources" qovluğundadır ki, yığıma materialsız düşsün (Resources.Load<Shader>("FxParticle")).
//   R kanalı - işıqlanma / forma, A - örtmə; _FX_FIRE: G kanalı - od (rəngi hissəcikdən, nüvəsi ağarır), R isə tüstüdür (_BaseColor).
//   Qarışdırma əvvəlcədən vurulmuş alfadır: _Add 0 - adi örtmə, 1 - işıq kimi toplanır; od tüstünün üstünə həmişə toplanır.
//   Kameraya çox yaxın hissəcik əriyir (_Near), səthlə kəsişmə yumşalır (_Soft, yalnız dərinlik teksturası olan səviyyələrdə: _BQSoftParticles).
Shader "BakuQuarantine/FxParticle"
{
    Properties
    {
        _BaseMap ("Tekstura", 2D) = "white" {}
        _BaseColor ("Rəng (odda: tüstünün, toplananda alovun rəngi)", Color) = (1, 1, 1, 1)
        _Gain ("Güc", Range(0, 12)) = 1
        _Add ("Toplanma (0 örtmə, 1 işıq)", Range(0, 1)) = 0
        _Soft ("Yumşaq kəsişmə (m)", Range(0, 4)) = 0
        _Near ("Yaxında itmə: başlanğıc (m), 1/uzunluq", Vector) = (0, 1000, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Fx"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_local _ _FX_FIRE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half4 _BaseColor; float4 _Near; half _Gain, _Add, _Soft;
            CBUFFER_END
            float _BQSoftParticles;

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float4 screen : TEXCOORD1; float fog : TEXCOORD2; float eyeZ : TEXCOORD3; };

            V vert(A v)
            {
                V o;
                float3 posVS = TransformWorldToView(TransformObjectToWorld(v.positionOS.xyz));
                o.positionCS = TransformWViewToHClip(posVS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.eyeZ = -posVS.z;
                o.color = v.color;
                o.color.a *= _BaseColor.a * (half)saturate((o.eyeZ - _Near.x) * _Near.y);
                o.screen = ComputeScreenPos(o.positionCS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half a = i.color.a;
                if (_Soft > 0.001 && _BQSoftParticles > 0.5)
                {
                    float scene = LinearEyeDepth(SampleSceneDepth(i.screen.xy / i.screen.w), _ZBufferParams);
                    a *= (half)saturate((scene - i.eyeZ) / _Soft);
                }
                half cover = t.a * a;
            #if defined(_FX_FIRE)
                // gövdə hissəciyin rəngindədir, qızmış nüvə ağarır
                half e = t.g; half3 tint = i.color.rgb * lerp(half3(1, 1, 1), _BaseColor.rgb, _Add);
                half3 fire = tint * (saturate(e * 2.2h) * (0.35h + 0.65h * e) * 1.6h) + (tint * 0.35h + half3(0.65h, 0.62h, 0.5h)) * (saturate(e * 2.0h - 0.8h) * 1.3h);
                half3 rgb = t.r * _BaseColor.rgb * (cover * (1.0h - _Add)) + fire * (a * _Gain);
            #else
                half3 rgb = t.r * _BaseColor.rgb * i.color.rgb * (cover * _Gain);
            #endif
                half outA = cover * (1.0h - _Add);
                rgb = MixFogColor(rgb, unity_FogColor.rgb * outA, i.fog);
                return half4(rgb, outA);
            }
            ENDHLSL
        }
    }
}
