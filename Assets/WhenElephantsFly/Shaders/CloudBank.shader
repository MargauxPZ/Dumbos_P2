// Sunset cloud bank on the horizon (reference 05): dark, cool cloud bodies whose upper edges catch the
// warm light of the (egg) sun behind them. Drawn on large far-away quads; ignores fog (it IS the distance).
// Texture: R = density, G = how close to the lit top edge.
Shader "WhenElephantsFly/Cloud Bank"
{
    Properties
    {
        _MainTex ("Cloud density (R) / top light (G)", 2D) = "white" {}
        _Body ("Body colour", Color) = (0.28, 0.20, 0.30, 1)
        _Rim ("Lit rim colour", Color) = (1.0, 0.62, 0.38, 1)
        _Glow ("Backlight glow", Color) = (1.0, 0.75, 0.45, 1)
        _RimPower ("Rim tightness", Range(0.2, 6)) = 1.6
        _Opacity ("Opacity", Range(0, 1)) = 0.96
    }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Body, _Rim, _Glow;
                half _RimPower, _Opacity;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 raw : TEXCOORD1; };
            Varyings vert (Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = TRANSFORM_TEX(v.uv, _MainTex); o.raw = v.uv; return o; }
            half4 frag (Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half density = t.r, top = t.g;
                half3 col = lerp(_Body.rgb, _Rim.rgb, pow(top, _RimPower));
                col += _Glow.rgb * pow(saturate(1 - density), 3) * top * 0.8;   // thin, lit edges glow
                half sides = smoothstep(0, .14, i.raw.x) * smoothstep(1, .86, i.raw.x);   // no straight edges at the quad's ends
                return half4(col, saturate(density * _Opacity * sides));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
