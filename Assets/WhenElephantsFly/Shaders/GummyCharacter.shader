// Gummy-candy CHARACTER (the flying elephant): the gummy bears' gel, plus the character's own texture as detail
// (eyes, wrinkles, tusks stay readable), a soft rim light so the silhouette reads against busy scenery, and a very
// slight jelly wobble. Opaque (readable in play), translucency faked as for the bears:
// - thin edges glow lighter, thick centres deepen in colour (view-angle thickness approximation)
// - sunlight transmitted through the body when the sun is behind the candy (backlight glow)
// - wrapped diffuse so shadows stay soft and coloured, like light scattering inside the gel
// - granular sugar: micro-bumped normal plus sparse sparkling glints that fade with distance
Shader "WhenElephantsFly/Gummy Character"
{
    Properties
    {
        _BaseColor ("Edge colour (light)", Color) = (1, 0.6, 0.75, 1)
        _DeepColor ("Core colour (deep)", Color) = (0.85, 0.15, 0.35, 1)
        _ThicknessPower ("Thickness curve", Range(0.2, 4)) = 1.3
        _Wrap ("Diffuse wrap", Range(0, 1)) = 0.6
        _Transmission ("Backlight transmission", Range(0, 4)) = 1.6
        _TransmissionPower ("Transmission tightness", Range(1, 16)) = 4
        _TransmissionDistortion ("Transmission distortion", Range(0, 1)) = 0.35
        _Glow ("Inner glow", Range(0, 1)) = 0.25
        _Smoothness ("Gel smoothness", Range(0, 1)) = 0.72
        _SugarScale ("Sugar grain size (per metre)", Range(4, 200)) = 60
        _SugarBump ("Sugar roughness", Range(0, 1)) = 0.35
        _Sparkle ("Sugar sparkle", Range(0, 8)) = 2.5
        _SparkleDensity ("Sparkle density", Range(0.8, 0.999)) = 0.965
        _Reflection ("Reflection strength", Range(0, 2)) = 0.6
        [Toggle] _Mirrored ("Is a water reflection", Float) = 0
        _DetailMap ("Detail (character texture: luminance darkens)", 2D) = "white" {}
        _DetailStrength ("Detail strength", Range(0, 1)) = 0.6
        _RimColor ("Rim light", Color) = (1, 0.95, 0.85, 1)
        _RimPower ("Rim tightness", Range(1, 8)) = 3.5
        _RimStrength ("Rim strength", Range(0, 2)) = 0.45
        _Wobble ("Jelly wobble (metres)", Range(0, 0.05)) = 0.012
        _WobbleSpeed ("Jelly wobble speed", Range(0, 8)) = 2.4
        _FogAmount ("Fog amount", Range(0, 1)) = 1
        [HideInInspector] _BaseMap ("Base", 2D) = "white" {}
        [HideInInspector] _Cutoff ("Cutoff", Float) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardGummy"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _DeepColor;
                half _ThicknessPower, _Wrap, _Transmission, _TransmissionPower, _TransmissionDistortion, _Glow;
                half _Smoothness, _SugarScale, _SugarBump, _Sparkle, _SparkleDensity, _Reflection, _Mirrored;
                float4 _BaseMap_ST;
                half _Cutoff, _FogAmount;
                float4 _DetailMap_ST;
                half _DetailStrength, _RimPower, _RimStrength, _Wobble, _WobbleSpeed;
                half4 _RimColor;
            CBUFFER_END
            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float fog : TEXCOORD3;
                float2 uv : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                // Jelly: a slow, tiny swell along the normal that travels over the body.
                float3 pos = v.positionOS.xyz + v.normalOS * _Wobble * sin(_Time.y * _WobbleSpeed + dot(v.positionOS.xyz, float3(1.7, 2.3, 1.1)));
                VertexPositionInputs p = GetVertexPositionInputs(pos);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.uv = TRANSFORM_TEX(v.uv, _DetailMap);
                return o;
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 N0 = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 Lflip = float3(1, 1, 1);
                if (_Mirrored > .5)
                {
                    // Shade the reflection as the real object is lit: mirror normal and view about the water plane.
                    N0.y = -N0.y; V.y = -V.y;
                }
                float dist = length(GetCameraPositionWS() - i.positionWS);

                // Sugar grains: per-cell random facet normals in object space (stick to the candy).
                // Grain size in world units, whatever the candy's scale (no blocky grains on giant bears).
                float objectScale = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float3 cell = floor(i.positionOS * objectScale * _SugarScale);
                float3 h = Hash33(cell);
                float grainFade = saturate(1.0 - dist / 60.0);
                float3 N = normalize(N0 + (h - 0.5) * _SugarBump * grainFade);

                float NdotV = saturate(dot(N0, V));
                // Faked thickness: grazing views look through little gel, head-on views through a lot.
                float thickness = pow(NdotV, _ThicknessPower);
                half3 body = lerp(_BaseColor.rgb, _DeepColor.rgb, thickness);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                float3 L = light.direction;
                half shadow = light.shadowAttenuation;

                float wrap = saturate((dot(N, L) + _Wrap) / (1.0 + _Wrap));
                half3 diffuse = body * light.color * wrap * lerp(0.55, 1.0, shadow);

                // Light shining through: strongest when looking toward the sun through the candy.
                float3 Lt = normalize(L + N0 * _TransmissionDistortion);
                float through = pow(saturate(dot(V, -Lt)), _TransmissionPower) * _Transmission;
                half3 transmitted = _BaseColor.rgb * light.color * through * (0.35 + 0.65 * (1.0 - thickness)) * lerp(0.6, 1.0, shadow);

                half3 ambient = SampleSH(N0) * lerp(_BaseColor.rgb, body, 0.5);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                    ambient *= ao.indirectAmbientOcclusion;
                #endif
                half3 glow = _BaseColor.rgb * _Glow * (1.0 - thickness);

                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N0, H)), exp2(10.0 * _Smoothness + 1.0)) * _Smoothness * 0.9;
                float fresnel = pow(1.0 - NdotV, 4.0);
                half3 env = GlossyEnvironmentReflection(reflect(-V, N0), 1.0 - _Smoothness, 1.0) * fresnel * _Reflection;

                // Sparkles: a small fraction of grains act as tiny mirrors toward the sun.
                float glint = step(_SparkleDensity, h.x) * pow(saturate(dot(N, H)), 60.0) * _Sparkle * grainFade;

                // The character's own texture: dark details (eyes, folds, nails) darken the gel; mid-grey skin leaves it.
                half lum = dot(SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.uv).rgb, half3(0.299, 0.587, 0.114));
                half detail = lerp(1, saturate(lum * 2.0), _DetailStrength);
                half rim = pow(1.0 - NdotV, _RimPower) * _RimStrength;
                half3 col = (diffuse + ambient + glow) * detail + transmitted + light.color * (spec * shadow + glint) + env + _RimColor.rgb * rim;
                col = MixFog(col, i.fog * _FogAmount);
                return half4(col, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack Off
}
