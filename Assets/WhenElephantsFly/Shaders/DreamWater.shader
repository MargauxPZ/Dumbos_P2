// Calm reflective water for the gummy meadow (reference 02) and later the ocean.
// Two scrolling analytic wave sets give soft ripples; Fresnel-weighted probe reflection (box-projected
// local probe recommended); shallow tint with refraction through the opaque texture; sun glints;
// soft shoreline fade across the ribbon (uv.y) and at both ends (uv.x within _FadeRange).
Shader "WhenElephantsFly/Dream Water"
{
    Properties
    {
        _ShallowColor ("Shallow tint", Color) = (0.70, 0.88, 1.0, 1)
        _DeepColor ("Deep tint", Color) = (0.25, 0.55, 0.95, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.82
        _Reflection ("Reflection strength", Range(0, 2)) = 1.15
        _FresnelPower ("Fresnel power", Range(1, 8)) = 4
        _WaveScale ("Ripple size (per metre)", Range(0.05, 4)) = 0.55
        _WaveStrength ("Ripple strength", Range(0, 1)) = 0.12
        _WaveSpeed ("Ripple speed", Range(0, 2)) = 0.25
        _Refraction ("Refraction", Range(0, 0.1)) = 0.02
        _Glint ("Sun glint", Range(0, 10)) = 4
        _GlintBroad ("Broad glitter path", Range(0, 4)) = 0
        _GlintBroadPower ("Glitter path tightness", Range(4, 400)) = 60
        _EdgeFade ("Shore fade width (0-0.5)", Range(0.01, 0.5)) = 0.18
        _FadeRange ("Length fade: start, end, width", Vector) = (0, 1000, 4, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardWater"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor;
                half _Opacity, _Reflection, _FresnelPower, _WaveScale, _WaveStrength, _WaveSpeed, _Refraction, _Glint, _EdgeFade, _GlintBroad, _GlintBroadPower;
                float4 _FadeRange;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; float4 screenPos : TEXCOORD2; float fog : TEXCOORD3; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = v.uv;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Sum of directional sine waves; returns the slope (dh/dx, dh/dz).
            float2 Waves(float2 p, float t)
            {
                float2 slope = 0;
                const float2 dirs[5] = { float2(1, 0.3), float2(-0.4, 1), float2(0.7, -0.8), float2(-1, -0.2), float2(0.2, 0.9) };
                float freq = 1, amp = 1;
                [unroll] for (int k = 0; k < 5; k++)
                {
                    float2 d = normalize(dirs[k]);
                    float phase = dot(d, p) * freq + t * (1.3 + k * 0.37);
                    slope += d * cos(phase) * amp * freq;
                    freq *= 1.73; amp *= 0.52;
                }
                return slope;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed * 4;
                float2 slope = Waves(i.positionWS.xz * _WaveScale, t) * _WaveStrength;
                float3 N = normalize(float3(-slope.x, 1, -slope.y));
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float NdotV = saturate(dot(N, V));
                float fresnel = 0.02 + 0.98 * pow(1.0 - NdotV, _FresnelPower);

                float3 R = reflect(-V, N);
                half3 env = GlossyEnvironmentReflection(R, i.positionWS, 0.03, 1.0, GetNormalizedScreenSpaceUV(i.positionCS));

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                float3 H = normalize(light.direction + V);
                half glint = (pow(saturate(dot(N, H)), 900) * _Glint + pow(saturate(dot(N, H)), _GlintBroadPower) * _GlintBroad) * light.shadowAttenuation;

                float2 uv = i.screenPos.xy / i.screenPos.w;
                half3 under = SampleSceneColor(uv + N.xz * _Refraction);
                half3 body = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(1 - NdotV));
                half3 transmitted = lerp(under, under * body, _Opacity) ;

                // Shore fade across the ribbon and at its two ends.
                float across = min(i.uv.y, 1 - i.uv.y);
                float shore = smoothstep(0, _EdgeFade, across);
                float along = smoothstep(_FadeRange.x, _FadeRange.x + _FadeRange.z, i.uv.x) * (1 - smoothstep(_FadeRange.y - _FadeRange.z, _FadeRange.y, i.uv.x));
                float alpha = shore * along;

                half3 col = lerp(transmitted, env * _Reflection, fresnel) + light.color * glint;
                col = MixFog(col, i.fog);
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
