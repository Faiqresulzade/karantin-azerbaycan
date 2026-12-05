// Baku Quarantine - pəncərə arxasında saxta otaq ("interior mapping"): hər pəncərə şüşəsinin arxasında baxış bucağına görə
// dəyişən dərinlikli otaq (yan divarlar, döşəmə, tavan, arxa divar), təsadüfi pərdə/mebel siluetləri; gecə bəzi otaqlarda işıq
// yanır. Pəncərə üzlərinin UV-si 0..1-dir (Blender PER_FACE_UV). Ucuzdur: bir neçə riyazi əməliyyat, tekstura oxunuşu 1.
Shader "BakuQuarantine/InteriorWindow"
{
    Properties
    {
        _BaseMap ("Pəncərə (çərçivə + şüşə)", 2D) = "white" {}
        _FrameMix ("Çərçivə qatı", Range(0, 1)) = 1.0
        _RoomDepth ("Otaq dərinliyi", Range(0.2, 2)) = 0.8
        _WallColor ("Divar", Color) = (0.42, 0.36, 0.3, 1)
        _FloorColor ("Döşəmə", Color) = (0.18, 0.13, 0.1, 1)
        _CeilColor ("Tavan", Color) = (0.55, 0.52, 0.48, 1)
        _LitColor ("Yanan otaq işığı", Color) = (1.0, 0.72, 0.42, 1)
        _LitChance ("Yanan otaq payı", Range(0, 1)) = 0.12
        _LitIntensity ("İşıq gücü", Range(0, 8)) = 2.2
        _DarkLevel ("Qaranlıq otaq parlaqlığı", Range(0, 1)) = 0.08
        _CellSize ("Pəncərə addımı (m)", Float) = 1.6
        _Reflect ("Şüşə əksi", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _FrameMix, _RoomDepth, _LitChance, _LitIntensity, _DarkLevel, _CellSize, _Reflect;
                half4 _WallColor, _FloorColor, _CeilColor, _LitColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 viewTS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = v.uv;
                float3 camOS = TransformWorldToObject(GetCameraPositionWS());
                float3 viewOS = v.positionOS.xyz - camOS;                    // kameradan səthə
                float3 bitan = cross(v.normalOS, v.tangentOS.xyz) * v.tangentOS.w;
                o.viewTS = float3(dot(viewOS, v.tangentOS.xyz), dot(viewOS, bitan), dot(viewOS, v.normalOS));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = frac(i.uv);
                // pəncərənin "id"-si: dünya mövqeyi pəncərə addımı ilə kvantlanır (eyni pəncərənin bütün pikselləri eyni)
                float2 cell = floor(float2(i.positionWS.x + i.positionWS.z, i.positionWS.y) / _CellSize);
                float r = hash12(cell), r2 = hash12(cell + 17.3), r3 = hash12(cell + 41.7);

                // otaq qutusunda şüa (tangent fəzası; z - səthdən içəri)
                float3 dir = normalize(i.viewTS); dir.z = -abs(dir.z);
                float depth = _RoomDepth * lerp(0.7, 1.3, r2);
                float3 pos = float3(uv * 2.0 - 1.0, 0.0);
                float3 d = float3(dir.xy, dir.z / depth);
                float3 id = 1.0 / d;
                float3 k = abs(id) - pos * id;
                float kMin = min(min(k.x, k.y), k.z);
                float3 hit = pos + kMin * d;                                   // x,y: -1..1, z: 0..-1

                half3 col;
                half shade;
                if (kMin == k.z)       { col = _WallColor.rgb * lerp(0.8, 1.15, r3); shade = 1.0; }                     // arxa divar
                else if (kMin == k.x)  { col = _WallColor.rgb * lerp(0.75, 1.0, r3); shade = 0.8; }                     // yan divar
                else if (hit.y < 0.0)  { col = _FloorColor.rgb; shade = 0.6; }                                         // döşəmə
                else                   { col = _CeilColor.rgb; shade = 1.1; }                                          // tavan
                // dərinliyə görə qaralma (künclər)
                shade *= lerp(0.55, 1.0, saturate(1.0 + hit.z));
                // pərdələr: bəzi pəncərələrdə yanlarda tünd zolaq
                float curtain = step(0.45, r2) * (smoothstep(0.32, 0.2, uv.x) + smoothstep(0.68, 0.8, uv.x));
                // mebel silueti (şkaf/divan) arxa divarın altında
                float furn = step(0.5, r3) * step(hit.y, -0.35) * step(abs(hit.x - (r - 0.5)), 0.45) * step(kMin, k.z + 0.001);

                bool lit = r < _LitChance;
                half3 light = lit ? _LitColor.rgb * _LitIntensity * (0.75 + 0.25 * saturate(hit.y + 1.0)) : half3(_DarkLevel, _DarkLevel, _DarkLevel * 1.1);
                half3 room = col * shade * light;
                room = lerp(room, room * 0.15, furn);
                room = lerp(room, lit ? _LitColor.rgb * 0.55 * _LitIntensity * half3(0.9, 0.55, 0.4) : room * 0.4, saturate(curtain) * 0.85);

                // çərçivə/şüşə teksturası üstə (çərçivə açıq, şüşə tünd: parlaqlığa görə maska)
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv * _BaseMap_ST.xy + _BaseMap_ST.zw);
                // çərçivə maskası teksturanın öz həndəsəsindən (gen_textures.window: kənar 0.435, mərkəzi şaquli və 0.38-də üfüqi tir)
                float2 fxy = abs(uv - 0.5);
                half frame = max(smoothstep(0.425, 0.44, max(fxy.x, fxy.y)),
                                 max(1.0 - smoothstep(0.012, 0.022, fxy.x), 1.0 - smoothstep(0.012, 0.022, abs(uv.y - 0.38))));
                // çərçivə ətraf işıqla işıqlanır
                Light mainL = GetMainLight();
                half3 amb = SampleSH(i.normalWS);
                half3 frameLit = tex.rgb * (amb + mainL.color * saturate(dot(i.normalWS, mainL.direction)) * 0.6);
                // şüşə əksi (fresnel + reflection probe)
                float3 V = normalize(GetCameraPositionWS() - i.positionWS);
                half fres = pow(1.0 - saturate(dot(V, i.normalWS)), 4.0);
                half3 refl = GlossyEnvironmentReflection(reflect(-V, i.normalWS), 0.15, 1.0);
                half3 glass = room * lerp(1.0, saturate(tex.rgb * 3.0), 0.35) + refl * (_Reflect * (0.25 + 0.75 * fres));
                half3 c = lerp(glass, frameLit, frame * _FrameMix);
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }

        // kölgə və dərinlik (SSAO, kölgələr üçün)
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
