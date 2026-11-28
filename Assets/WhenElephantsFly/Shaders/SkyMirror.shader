// Mirror of the sky for still water: drawn on a surface far below the water line, it samples the
// reflection probe in the direction the camera would see in a perfect horizontal mirror.
// Together with mirrored copies of the objects standing in the water, this gives sharp, wobbling
// reflections through the ripple-refracting water surface without rendering the scene twice.
Shader "WhenElephantsFly/Sky Mirror"
{
    Properties
    {
        _WaterLevel ("Water level (world Y)", Float) = 0.06
        _Tint ("Tint", Color) = (0.82, 0.92, 1, 1)
        _Exposure ("Exposure", Range(0, 2)) = 0.9
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardSkyMirror"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _WaterLevel;
                half _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 d = normalize(i.positionWS - GetCameraPositionWS());
                d.y = -d.y;   // the ray as reflected by a flat water surface
                half3 sky = GlossyEnvironmentReflection(d, 0.0, 1.0) * _Exposure * _Tint.rgb;
                return half4(MixFog(sky, i.fog * 0.5 + 0.5), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
