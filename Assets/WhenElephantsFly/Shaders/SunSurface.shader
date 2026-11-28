// Self-lit surface for the fried-egg sun (reference 05): bright like the sun's disc, with the egg's relief
// (bubbly white, lacy crispy edge, glossy yolk) kept readable through view-dependent shading from the normal map.
// Independent of URP's emission keyword (batch imports strip it) and only lightly fogged.
Shader "WhenElephantsFly/Sun Surface"
{
    Properties
    {
        _MainTex ("Colour", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _Tint ("Tint (HDR)", Color) = (1.4, 1.35, 1.25, 1)
        _Relief ("Relief shading", Range(0, 1)) = 0.45
        _Rim ("Rim highlight", Range(0, 3)) = 0.4
        _Gloss ("Gloss highlight", Range(0, 4)) = 0
        _FogAmount ("Fog amount", Range(0, 1)) = 0.35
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                half _Relief, _Rim, _Gloss, _FogAmount;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 n : TEXCOORD2; float4 t : TEXCOORD3; float fog : TEXCOORD4; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.n = n.normalWS; o.t = float4(n.tangentWS, v.tangentOS.w);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                half3 tn = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                float3 N0 = normalize(i.n), T = normalize(i.t.xyz), B = cross(N0, T) * i.t.w;
                float3 N = normalize(T * tn.x + B * tn.y + N0 * tn.z);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = saturate(dot(N, V));
                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                half shade = lerp(1, 0.55 + 0.45 * ndv, _Relief);
                half3 col = albedo * _Tint.rgb * shade;
                col += _Tint.rgb * pow(1 - saturate(dot(N0, V)), 3) * _Rim;
                // A soft gloss highlight from just above the viewer (wet yolk, shiny white).
                float3 H = normalize(V + float3(0, 0.6, 0));
                col += pow(saturate(dot(N, H)), 60) * _Gloss;
                col = MixFog(col, lerp(1, i.fog, _FogAmount));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
