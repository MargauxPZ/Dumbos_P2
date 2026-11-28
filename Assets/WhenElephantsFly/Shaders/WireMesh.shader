// Fine metal mesh of a kitchen sieve (reference 06): a procedural woven grid cut out with clip(), shaded as
// brushed stainless steel with probe reflections. Double sided, so the bowl's inside shows through the mesh.
Shader "WhenElephantsFly/Wire Mesh"
{
    Properties
    {
        _Color ("Steel colour", Color) = (0.78, 0.8, 0.83, 1)
        _Cells ("Grid cells across (U, V)", Vector) = (220, 60, 0, 0)
        _Wire ("Wire thickness (0-0.5)", Range(0.02, 0.5)) = 0.22
        _Smoothness ("Smoothness", Range(0, 1)) = 0.7
        _DistanceSolid ("Solid beyond (m)", Float) = 600
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Cells;
                half _Wire, _Smoothness;
                float _DistanceSolid;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; float fog : TEXCOORD3; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv; o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float dist = length(GetCameraPositionWS() - i.positionWS);
                float2 g = frac(i.uv * _Cells.xy);
                float2 d = min(g, 1 - g);
                // Far away the grid would alias: thicken the wires so the mesh reads as a grey veil.
                float wire = lerp(_Wire, 0.5, saturate(dist / _DistanceSolid));
                clip(wire - min(d.x, d.y) - 0.0001);
                float3 N = normalize(i.normalWS) * (front ? 1 : -1);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light L = GetMainLight();
                half ndl = saturate(dot(N, L.direction)) * 0.7 + 0.3;
                half3 env = GlossyEnvironmentReflection(reflect(-V, N), 1 - _Smoothness, 1);
                float3 H = normalize(L.direction + V);
                half spec = pow(saturate(dot(N, H)), 40) * 0.8;
                half3 col = _Color.rgb * (L.color * ndl * 0.6 + SampleSH(N) * 0.5) + env * _Color.rgb * 0.7 + L.color * spec;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
