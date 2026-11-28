// A sea of clouds around the sugar mountain (reference 06): a horizontal layer whose density comes from a
// tileable noise texture in world space; vertex alpha fades it near the mountain and near the player, so from
// the shore it reads as clouds round the peak, and from above as the peak rising through a cloud sea.
Shader "WhenElephantsFly/Cloud Sea"
{
    Properties
    {
        _MainTex ("Density (R)", 2D) = "white" {}
        _Scale ("Tiles per metre", Float) = 0.004
        _Top ("Lit top colour", Color) = (1, 0.98, 0.95, 1)
        _Shade ("Shaded colour", Color) = (0.72, 0.74, 0.82, 1)
        _Coverage ("Coverage", Range(0, 1)) = 0.55
        _Softness ("Edge softness", Range(0.01, 0.5)) = 0.18
        _Drift ("Drift (m/s)", Vector) = (1.5, 0.6, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-4" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Drift;
                half4 _Top, _Shade;
                float _Scale;
                half _Coverage, _Softness;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half fade : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.fade = v.color.a; o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float2 uv = (i.positionWS.xz + _Drift.xy * _Time.y) * _Scale;
                half n = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).r * 0.65 + SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv * 2.7 + 0.31).r * 0.35;
                half density = smoothstep(1 - _Coverage - _Softness, 1 - _Coverage + _Softness, n);
                Light L = GetMainLight();
                half lit = saturate(n * 1.4 - 0.2);
                half3 col = lerp(_Shade.rgb, _Top.rgb, lit) * (L.color * 0.55 + SampleSH(float3(0, 1, 0)) * 0.6);
                col = MixFog(col, i.fog * 0.5);
                return half4(col, density * i.fade);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
