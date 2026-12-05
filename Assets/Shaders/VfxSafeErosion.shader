// Baku Quarantine - Vefects "Particles Erosion" (od/tüstü) şeyderinin sadə, mobil-təhlükəsiz əvəzi (bax VfxSafeFlipbook).
// Maska x hərəkətli maska x iki səs-küy -> rəng və alfa; TEXCOORD1.x həll olma, .zw hərəkətli maska sürüşməsi.
Shader "BakuQuarantine/VfxSafeErosion"
{
    Properties
    {
        _MaskTexture ("Mask", 2D) = "white" {}
        _MaskMoveTexture ("Mask Move", 2D) = "white" {}
        _Noise_01_Texture ("Noise 1", 2D) = "white" {}
        _Noise_02_Texture ("Noise 2", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 0)
        _Noise01Scale ("N1 scale", Vector) = (0.8, 0.8, 0, 0)
        _Noise02Scale ("N2 scale", Vector) = (1, 1, 0, 0)
        _Noise01Speed ("N1 speed", Vector) = (0.5, 0.5, 0, 0)
        _Noise02Speed ("N2 speed", Vector) = (-0.2, 0.4, 0, 0)
        _MaskMoveScale ("Mask move scale", Vector) = (1, 1, 0, 0)
        _MaskScale ("Mask scale", Vector) = (1, 1, 0, 0)
        _MaskOffset ("Mask offset", Vector) = (0, 0, 0, 0)
        _MaskMultiply ("Mask mul", Float) = 1
        _MaskMoveMultiply ("Mask move mul", Float) = 1
        _NoisesMultiply ("Noises mul", Float) = 1
        _MaskPower ("Mask pow", Float) = 1
        _NoisesPower ("Noises pow", Float) = 1
        _MaskMovePower ("Mask move pow", Float) = 1
        _OpacityBoost ("Opacity boost", Float) = 5
        _EmissionIntensity ("Emission", Float) = 1
        _WindSpeed ("Wind", Float) = 1
        _MaskSpeed ("Mask speed", Float) = 0
        _Dissolve ("Dissolve", Float) = 0
        _Src1 ("Src", Float) = 5
        _Dst1 ("Dst", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Fx"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src1] [_Dst1]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MaskTexture); SAMPLER(sampler_MaskTexture);
            TEXTURE2D(_MaskMoveTexture); SAMPLER(sampler_MaskMoveTexture);
            TEXTURE2D(_Noise_01_Texture); SAMPLER(sampler_Noise_01_Texture);
            TEXTURE2D(_Noise_02_Texture); SAMPLER(sampler_Noise_02_Texture);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float4 _Noise01Scale, _Noise02Scale, _Noise01Speed, _Noise02Speed, _MaskMoveScale, _MaskScale, _MaskOffset;
                half _MaskMultiply, _MaskMoveMultiply, _NoisesMultiply, _MaskPower, _NoisesPower, _MaskMovePower, _OpacityBoost, _EmissionIntensity;
                float _WindSpeed, _MaskSpeed, _Dissolve, _Src1, _Dst1;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 uv1 : TEXCOORD1; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 uv1 : TEXCOORD1; half4 color : COLOR; float fog : TEXCOORD2; };

            V vert(A v)
            {
                V o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv; o.uv1 = v.uv1; o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float w = _WindSpeed * _Time.y;
                half n1 = SAMPLE_TEXTURE2D(_Noise_01_Texture, sampler_Noise_01_Texture, i.uv * _Noise01Scale.xy + w * _Noise01Speed.xy).r;
                half n2 = SAMPLE_TEXTURE2D(_Noise_02_Texture, sampler_Noise_02_Texture, i.uv * _Noise02Scale.xy + w * _Noise02Speed.xy).r;
                half noises = saturate(pow(max(n1 * n2, 1e-4), _NoisesPower) * _NoisesMultiply);
                half m = SAMPLE_TEXTURE2D(_MaskTexture, sampler_MaskTexture, i.uv * _MaskScale.xy + _MaskOffset.xy + float2(w * _MaskSpeed, 0)).r;
                m = saturate(pow(max(m, 1e-4), _MaskPower) * _MaskMultiply);
                half mm = SAMPLE_TEXTURE2D(_MaskMoveTexture, sampler_MaskMoveTexture, i.uv * _MaskMoveScale.xy + i.uv1.zw).r;
                mm = saturate(pow(max(mm, 1e-4), _MaskMovePower) * _MaskMoveMultiply);
                half v = saturate(m * mm * noises);
                half3 rgb = (_Color.rgb * i.color.rgb) * v * _EmissionIntensity;
                half a = saturate(i.color.a * saturate(saturate(v * _OpacityBoost) - (i.uv1.x + _Dissolve)));
                return half4(MixFog(rgb, i.fog), a);
            }
            ENDHLSL
        }
    }
}
