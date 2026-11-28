// Soft vertical column of light marking the end of the circuit (drawn on a camera-facing upright quad).
Shader "WhenElephantsFly/Beam Glow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.85, 0.55, 1)
        _Intensity ("Intensity", Range(0, 6)) = 1.3
        _Width ("Core width", Range(0.02, 1)) = 0.28
        _Shimmer ("Shimmer", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity, _Width, _Shimmer;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert (Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 frag (Varyings i) : SV_Target
            {
                float x = abs(i.uv.x * 2 - 1) / _Width;
                float core = exp(-x * x * 3);
                float height = smoothstep(0, .06, i.uv.y) * pow(1 - i.uv.y, 1.6);
                float shimmer = 1 + _Shimmer * sin(i.uv.y * 40 - _Time.y * 3) * 0.5;
                return half4(_Color.rgb * core * height * shimmer * _Intensity, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
