// Soft round additive glow for the guide bubble's halo and its trail of tiny lights (particles too).
Shader "WhenElephantsFly/Soft Glow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.95, 0.85, 1)
        _Intensity ("Intensity", Range(0, 8)) = 1.4
        _Falloff ("Falloff", Range(0.5, 6)) = 2.2
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test (Always = shine through scenery)", Float) = 4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity, _Falloff;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float fog : TEXCOORD1; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = v.uv;
                o.color = v.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float d = length(i.uv * 2 - 1);
                float a = pow(saturate(1 - d), _Falloff);
                half3 col = _Color.rgb * i.color.rgb * i.color.a * a * _Intensity;
                col = MixFogColor(col, half3(0, 0, 0), i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
