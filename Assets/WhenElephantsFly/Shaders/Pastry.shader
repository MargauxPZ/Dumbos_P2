// Fried dough for the beignet balloons (reference 04): lit pastry with an oily sheen (smoothness in the
// albedo's alpha), powdered sugar staying matte, wrapped diffuse so the shaded side stays warm and golden.
// Distance fog is only partly applied: the balloons float in clear air above the hazy land, as in the reference.
Shader "WhenElephantsFly/Pastry"
{
    Properties
    {
        _BaseMap ("Colour (A = smoothness)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness multiplier", Range(0, 1)) = 1
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Range(0, 2)) = 1
        _Wrap ("Diffuse wrap", Range(0, 1)) = 0.25
        _Warmth ("Warm bounce in the shade", Color) = (0.55, 0.32, 0.14, 1)
        _Ambient ("Sky light amount", Range(0, 1)) = 0.7
        _Spec ("Sheen strength", Range(0, 2)) = 0.6
        _Reflection ("Reflection strength", Range(0, 2)) = 0.35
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _Warmth;
                half _BumpScale, _Wrap, _Spec, _Reflection, _FogAmount, _Smoothness, _Ambient;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 n : TEXCOORD2; float4 t : TEXCOORD3; float fog : TEXCOORD4; };
            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.n = n.normalWS; o.t = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;
                half smooth = tex.a * _Smoothness;
                half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 N0 = normalize(i.n), T = normalize(i.t.xyz), B = cross(N0, T) * i.t.w;
                float3 N = normalize(T * tn.x + B * tn.y + N0 * tn.z);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight();
                float ndl = dot(N, light.direction);
                half wrap = saturate((ndl + _Wrap) / (1 + _Wrap));
                half3 diffuse = albedo * light.color * wrap;
                // Shade stays warm: sky light plus a little golden light bounced inside the dough.
                half3 ambient = albedo * (SampleSH(N) * _Ambient + _Warmth.rgb * (1 - wrap) * 0.7);
                float3 H = normalize(light.direction + V);
                half spec = pow(saturate(dot(N, H)), exp2(10 * smooth + 1)) * smooth * smooth * _Spec * 4;
                half fresnel = pow(1 - saturate(dot(N0, V)), 4);
                half3 env = GlossyEnvironmentReflection(reflect(-V, N), 1 - smooth, 1) * fresnel * smooth * _Reflection;
                half3 col = diffuse + ambient + light.color * spec * saturate(ndl * 4) + env;
                col = MixFog(col, i.fog * _FogAmount);   // scaling the factor = thinner fog for this surface
                return half4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _Warmth;
                half _BumpScale, _Wrap, _Spec, _Reflection, _FogAmount, _Smoothness, _Ambient;
            CBUFFER_END
            float4 v (float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half f () : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
