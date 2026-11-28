// Mountain dusted with powdered sugar (reference 06): dark volcanic rock below, sugar above a ragged snow line
// that also settles on gentle slopes; the sugar sparkles finely. World-space UVs (planar on XZ, with a
// side projection for steep faces) so the rock texture never stretches on cliffs.
Shader "WhenElephantsFly/Sugar Mountain"
{
    Properties
    {
        _RockMap ("Rock colour", 2D) = "white" {}
        _RockNormal ("Rock normal", 2D) = "bump" {}
        _RockTint ("Rock tint", Color) = (0.72, 0.6, 0.52, 1)
        _RockScale ("Rock tiles per metre", Float) = 0.035
        _Sugar ("Sugar colour", Color) = (0.97, 0.96, 0.95, 1)
        _SnowLine ("Sugar line (world Y)", Float) = 120
        _SnowBlend ("Sugar line softness (m)", Float) = 26
        _SlopeHold ("Sugar holds on slopes", Range(0, 1)) = 0.55
        _Sparkle ("Sugar sparkle", Range(0, 6)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_RockMap); SAMPLER(sampler_RockMap);
            TEXTURE2D(_RockNormal); SAMPLER(sampler_RockNormal);
            CBUFFER_START(UnityPerMaterial)
                half4 _RockTint, _Sugar;
                float _RockScale, _SnowLine, _SnowBlend;
                half _SlopeHold, _Sparkle;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            half4 frag (Varyings i) : SV_Target
            {
                float3 N0 = normalize(i.normalWS);
                // Biplanar mapping: top (XZ) and the dominant side.
                float3 w = abs(N0); w = pow(w, 4); w /= (w.x + w.y + w.z);
                float2 uvTop = i.positionWS.xz * _RockScale, uvX = i.positionWS.zy * _RockScale, uvZ = i.positionWS.xy * _RockScale;
                half3 rock = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvTop).rgb * w.y + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvX).rgb * w.x + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvZ).rgb * w.z;
                half3 tnTop = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, uvTop));
                float3 N = normalize(N0 + float3(tnTop.x, 0, tnTop.y) * 0.6 * w.y + float3(0, tnTop.y, tnTop.x) * 0.6 * w.x + float3(tnTop.x, tnTop.y, 0) * 0.6 * w.z);
                rock *= _RockTint.rgb;

                // Ragged sugar line: height, broken up by rock texture luminance and large-scale noise, plus slope holding.
                float ragged = (Luminance(rock) - 0.3) * 60 + sin(i.positionWS.x * 0.03) * cos(i.positionWS.z * 0.027) * 14;
                float byHeight = smoothstep(_SnowLine - _SnowBlend, _SnowLine + _SnowBlend, i.positionWS.y + ragged);
                float bySlope = smoothstep(1 - _SlopeHold, 1 - _SlopeHold * 0.4, N0.y);
                float sugar = saturate(byHeight * (0.35 + 0.65 * bySlope) + byHeight * byHeight * 0.4);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light L = GetMainLight(shadowCoord);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half3 albedo = lerp(rock, _Sugar.rgb, sugar);
                float3 Ns = normalize(lerp(N, N0, sugar * 0.7));
                half ndl = saturate(dot(Ns, L.direction) * 0.85 + 0.15);
                half3 col = albedo * (L.color * ndl * L.shadowAttenuation + SampleSH(Ns));
                // Fine sparkle: sugar grains catching the light.
                float3 cell = floor(i.positionWS * 3.0);
                float glint = step(0.985, Hash(cell)) * pow(saturate(dot(reflect(-V, Ns), L.direction)), 8) * _Sparkle * sugar;
                col += L.color * glint * L.shadowAttenuation;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    FallBack Off
}
