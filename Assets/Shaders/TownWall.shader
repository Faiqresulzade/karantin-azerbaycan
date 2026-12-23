// Karantin Azərbaycan - şəhər səthi: daş + üstündə qopmuş suvaq (iki tekstura dəsti), çirk və his. Bir materialla bütün bina:
// təkrarlanan tekstura hiss olunmur, çünki qatların sərhədini nöqtə rəngi (Blender: tools/blender/town/kit.py) və daşın hündürlüyü verir.
//   Nöqtə rəngi: R suvaq payı, G çirk, B AO, A his.   Tekstura alfası: hündürlük.
//   _TWO_LAYER söndürüləndə bir qatdır (daş haşiyə, taxta, dəmir): bir albedo + bir normal oxunuşu.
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
            float4 _BaseMap_ST;
            half4 _BaseColor, _ColorB, _Dirt;
            float _ScaleA, _ScaleB;
            half _Bump, _Smooth, _Metal, _Two, _Cull;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MapB); TEXTURE2D(_BumpB);

        // k: suvaq payı 0..1 (normal qarışığı üçün də), h: hündürlük
        half3 TownAlbedo(float2 uv, half4 vc, out half k, out half h)
        {
            half4 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _ScaleA); half3 c = a.rgb * _BaseColor.rgb; h = a.a; k = 0;
            #if defined(_TWO_LAYER)
                half4 b = SAMPLE_TEXTURE2D(_MapB, sampler_BaseMap, uv * _ScaleB);
                half f = vc.r - (a.a - 0.5h) * 0.55h + (b.a - 0.5h) * 0.4h;          // suvaq əvvəl çıxıntılı daşdan qopur
                k = saturate((f - 0.46h) * 14.0h);
                half edge = (1.0h - abs(k * 2.0h - 1.0h)) * 0.55h;                    // suvağın qalınlığı: kənarda nazik kölgə
                c = lerp(c, b.rgb * _ColorB.rgb, k) * (1.0h - edge); h = lerp(a.a, b.a, k);
            #endif
            c *= lerp(half3(1, 1, 1), _Dirt.rgb, saturate(vc.g * 0.8h));
            return lerp(c, half3(0.020h, 0.017h, 0.015h), saturate(vc.a * 0.86h));
        }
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM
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
                float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 normalWS : TEXCOORD2; half4 tangentWS : TEXCOORD3; half4 color : COLOR;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 4);
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0; VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz); VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.uv = v.uv; o.color = v.color;
                o.normalWS = half4(n.normalWS, ComputeFogFactor(p.positionCS.z)); o.tangentWS = half4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                OUTPUT_LIGHTMAP_UV(v.staticLightmapUV, unity_LightmapST, o.staticLightmapUV);
                #if !defined(LIGHTMAP_ON)
                    o.vertexSH = SampleSHVertex(n.normalWS);
                #endif
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half k, h; half3 alb = TownAlbedo(i.uv, i.color, k, h);
                half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv * _ScaleA), _Bump);
                #if defined(_TWO_LAYER)
                    nt = lerp(nt, UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpB, sampler_BumpMap, i.uv * _ScaleB), _Bump), k);
                #endif
                half3 N = i.normalWS.xyz * (IS_FRONT_VFACE(face, 1.0h, -1.0h)), B = i.tangentWS.w * cross(N, i.tangentWS.xyz);
                InputData d = (InputData)0; d.positionWS = i.positionWS; d.positionCS = i.positionCS; d.normalWS = normalize(nt.x * i.tangentWS.xyz + nt.y * B + nt.z * N);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS); d.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1), i.normalWS.w);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.bakedGI = SAMPLE_GI(i.staticLightmapUV, i.vertexSH, d.normalWS); d.shadowMask = SAMPLE_SHADOWMASK(i.staticLightmapUV);
                // ən qaranlıq künc də tam qara olmasın (kiçik detalların lightmap teksellərini də örtür)
                d.bakedGI += (d.normalWS.y > 0 ? lerp(unity_AmbientEquator.rgb, unity_AmbientSky.rgb, d.normalWS.y) : lerp(unity_AmbientEquator.rgb, unity_AmbientGround.rgb, -d.normalWS.y)) * 0.45h * i.color.b;
                SurfaceData s = (SurfaceData)0; s.albedo = alb; s.metallic = _Metal; s.smoothness = _Smooth * (0.5h + h) * (1.0h - 0.6h * i.color.a); s.normalTS = nt; s.alpha = 1;
                s.occlusion = lerp(0.45h, 1.0h, saturate(h * 1.6h + k * 0.4h)) * lerp(0.35h, 1.0h, i.color.b);
                half4 c = UniversalFragmentPBR(d, s); c.rgb = MixFog(c.rgb, d.fogCoord); return half4(c.rgb, 1);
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
            half4 frag(V i) : SV_Target { half k, h; MetaInput m = (MetaInput)0; m.Albedo = TownAlbedo(i.uv, i.c, k, h); return UnityMetaFragment(m); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
