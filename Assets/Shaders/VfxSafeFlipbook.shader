// Baku Quarantine - Vefects "Flipbook" və "Combat Flipbook" hissəcik şeyderlərinin sadə, mobil-təhlükəsiz əvəzi.
// Orijinallar bəzi GL cihazlarında (GLES3/GLCore) tərtib olunmur və bənövşəyi "FallbackError" ilə çəkilir.
// Xüsusiyyət adları orijinallarla eynidir: Vfx.cs Material.CopyPropertiesFromMaterial ilə bütün dəyərləri köçürür.
// _Mode 0: Flipbook - RGB maska -> rəng (_R/_G/_B/_Outline), alfa _MainTexture.a + eroziya (TEXCOORD0.z)
// _Mode 1: Combat Flipbook - maska _MaskTexture, alfa _AlphaTexture
// _Mode 2: Free Blood (yerdəki qan gölməçəsi) - _ErosionTexture.g eroziya ilə alfa, rəng _LUT-dan
Shader "BakuQuarantine/VfxSafeFlipbook"
{
    Properties
    {
        _MainTexture ("Main", 2D) = "white" {}
        _MaskTexture ("Mask (Combat)", 2D) = "white" {}
        _AlphaTexture ("Alpha (Combat)", 2D) = "white" {}
        _R ("R", Color) = (1, 1, 1, 1)
        _G ("G", Color) = (0.6, 0.6, 0.6, 1)
        _B ("B", Color) = (0.3, 0.3, 0.3, 1)
        _Outline ("Outline", Color) = (0, 0, 0, 1)
        _Intensity ("Intensity", Float) = 1
        _Emissive ("Emissive (Combat)", Float) = 1
        _FlatColor ("Flat", Float) = 0
        _ErosionSmoothness ("Erosion smooth", Float) = 0.1
        _AlphaGlow ("Alpha glow (Combat)", Float) = 0
        _ErosionTexture ("Erosion (Blood)", 2D) = "white" {}
        _LUT ("LUT (Blood)", 2D) = "white" {}
        _Mode ("Rejim", Float) = 0
        _Src ("Src", Float) = 5
        _Dst ("Dst", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Fx"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTexture); SAMPLER(sampler_MainTexture);
            TEXTURE2D(_MaskTexture); SAMPLER(sampler_MaskTexture);
            TEXTURE2D(_AlphaTexture); SAMPLER(sampler_AlphaTexture);
            TEXTURE2D(_ErosionTexture); SAMPLER(sampler_ErosionTexture);
            TEXTURE2D(_LUT); SAMPLER(sampler_LUT);
            CBUFFER_START(UnityPerMaterial)
                half4 _R, _G, _B, _Outline; half _Intensity, _Emissive, _FlatColor, _ErosionSmoothness, _AlphaGlow, _Mode, _Src, _Dst;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; float fog : TEXCOORD1; };

            V vert(A v)
            {
                V o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv; o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half4 t; half a;
                half gain;
                if (_Mode > 1.5)
                {
                    half e = SAMPLE_TEXTURE2D(_ErosionTexture, sampler_ErosionTexture, i.uv.xy).g;
                    half ea = smoothstep(i.uv.z, i.uv.z + max(_ErosionSmoothness - i.uv.w, 0.02), e) * i.color.a;
                    half3 lut = SAMPLE_TEXTURE2D(_LUT, sampler_LUT, float2(e, 0.5)).rgb * i.color.rgb * 0.7;
                    return half4(MixFog(lut, i.fog), saturate(ea));
                }
                if (_Mode > 0.5)
                {
                    t = SAMPLE_TEXTURE2D(_MaskTexture, sampler_MaskTexture, i.uv.xy);
                    half4 at = SAMPLE_TEXTURE2D(_AlphaTexture, sampler_AlphaTexture, i.uv.xy);
                    a = saturate(lerp(at.g, at.r, saturate(_AlphaGlow)));
                    gain = _Emissive;
                }
                else
                {
                    t = SAMPLE_TEXTURE2D(_MainTexture, sampler_MainTexture, i.uv.xy);
                    a = smoothstep(i.uv.z, i.uv.z + max(_ErosionSmoothness, 0.001), t.a);
                    gain = _Intensity;
                }
                half4 c = lerp(_Outline, _B, t.b);
                c = lerp(c, _G, t.g);
                c = lerp(c, _R, t.r);
                c = lerp(i.color * c, i.color, _FlatColor) * gain;
                half alpha = saturate(a * i.color.a);
                half3 rgb = MixFog(c.rgb, i.fog);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
