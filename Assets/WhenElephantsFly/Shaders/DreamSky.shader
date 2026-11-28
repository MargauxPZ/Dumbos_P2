// Gradient dream sky driven by SpatialLighting. Three-band gradient with a soft glow toward the sun
// and gentle large-scale colour drift so the cobalt never looks like a flat fill.
Shader "WhenElephantsFly/Dream Sky"
{
    Properties
    {
        _SkyTop ("Top", Color) = (0.08, 0.12, 0.75, 1)
        _SkyHorizon ("Horizon", Color) = (0.35, 0.30, 0.95, 1)
        _SkyBottom ("Below horizon", Color) = (0.10, 0.10, 0.55, 1)
        _SkyGlow ("Glow colour", Color) = (0.75, 0.55, 1.0, 1)
        _SkyGlowStrength ("Glow strength", Range(0, 4)) = 1
        _HorizonSharpness ("Horizon sharpness", Range(0.5, 8)) = 3.5
        _Drift ("Colour drift", Range(0, 1)) = 0.25
        [NoScaleOffset] _CloudSky ("Cloudy sky (HDR cubemap)", Cube) = "black" {}
        _CloudBlend ("Cloud sky blend", Range(0, 1)) = 0
        _CloudExposure ("Cloud sky exposure", Range(0, 4)) = 1
        _CloudRotation ("Cloud sky rotation", Range(0, 360)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SkyTop, _SkyHorizon, _SkyBottom, _SkyGlow;
                half _SkyGlowStrength, _HorizonSharpness, _Drift, _CloudBlend, _CloudExposure, _CloudRotation;
            CBUFFER_END
            float3 _DreamSunDirection;
            TEXTURECUBE(_CloudSky); SAMPLER(sampler_CloudSky);

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = d.y;
                float above = pow(saturate(up), 1.0 / _HorizonSharpness);
                float below = pow(saturate(-up), 0.6);
                half3 col = lerp(_SkyHorizon.rgb, _SkyTop.rgb, above);
                col = lerp(col, _SkyBottom.rgb, below);
                // Slow, very large colour drift around the dome (no texture needed).
                float drift = sin(atan2(d.z, d.x) * 2.0 + d.y * 3.0) * 0.5 + 0.5;
                col *= lerp(1.0, lerp(0.88, 1.12, drift), _Drift);
                // Glow toward the sun, strongest near the horizon.
                float3 sunDir = normalize(_DreamSunDirection + float3(0, 1e-4, 0));
                float toward = saturate(dot(d, sunDir));
                float glow = pow(toward, 18.0) * 0.5 + pow(toward, 160.0) * 0.8;   // a halo round the sun, not a tinted sky
                glow *= lerp(1.0, 0.35, saturate(up * 2.0));
                col += _SkyGlow.rgb * glow * _SkyGlowStrength;
                // Realistic clouds fade in by place (gummy meadow), only above the horizon.
                if (_CloudBlend > 0.001)
                {
                    float a = radians(_CloudRotation);
                    float3 r = float3(d.x * cos(a) - d.z * sin(a), d.y, d.x * sin(a) + d.z * cos(a));
                    half3 clouds = SAMPLE_TEXTURECUBE_LOD(_CloudSky, sampler_CloudSky, r, 0).rgb * _CloudExposure;
                    float aboveHorizon = smoothstep(-0.02, 0.08, up);
                    col = lerp(col, clouds, _CloudBlend * aboveHorizon);
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
