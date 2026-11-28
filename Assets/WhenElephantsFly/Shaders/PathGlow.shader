// A soft band of light on the water that continues the glass river's path through the lagoon.
// Pulses travel along the route (sharp front, soft tail), so the band also shows which way is forward.
Shader "WhenElephantsFly/Path Glow"
{
    Properties
    {
        _ColorA ("Colour A", Color) = (0.45, 0.85, 1, 1)
        _ColorB ("Colour B", Color) = (0.95, 0.65, 1, 1)
        _Base ("Base glow", Range(0, 1)) = 0.18
        _PulseStrength ("Pulse strength", Range(0, 2)) = 0.55
        _PulseDensity ("Pulses per UV unit", Range(0.05, 4)) = 0.75
        _PulseSpeed ("Pulse speed", Range(0, 4)) = 0.85
        _Fade ("Length fade: start, end, width", Vector) = (0, 100, 1.5, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB;
                half _Base, _PulseStrength, _PulseDensity, _PulseSpeed;
                float4 _Fade;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = v.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float across = abs(i.uv.y * 2 - 1);
                float edge = pow(saturate(1 - across * across), 2);
                float phase = frac(i.uv.x * _PulseDensity - _Time.y * _PulseSpeed);
                float pulse = pow(phase, 5);                       // slow rise, sharp drop: reads as motion forward
                float along = smoothstep(_Fade.x, _Fade.x + _Fade.z, i.uv.x) * (1 - smoothstep(_Fade.y - _Fade.z, _Fade.y, i.uv.x));
                half3 tint = lerp(_ColorA.rgb, _ColorB.rgb, 0.5 + 0.5 * sin(i.uv.x * 0.35));
                half3 col = tint * edge * along * (_Base + pulse * _PulseStrength);
                col = MixFogColor(col, half3(0, 0, 0), i.fog);     // additive: fog fades it out, never tints it
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
