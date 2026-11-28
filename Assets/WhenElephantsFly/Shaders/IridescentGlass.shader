// Soap-bubble / clear-vinyl glass for the dream world.
// - Thin-film interference: hue shifts with viewing angle and a slowly swirling film thickness.
// - Environment reflection from reflection probes, Fresnel-weighted.
// - Optional cheap refraction through the URP opaque texture.
// - Sharp main-light highlight plus a soft secondary glint (the "window" highlight in bubbles).
// Premultiplied alpha, no depth write: keep counts on screen modest for the M1.
Shader "WhenElephantsFly/Iridescent Glass"
{
    Properties
    {
        _Tint ("Tint (rgb) / body opacity (a)", Color) = (0.85, 0.9, 1, 0.04)
        _RimOpacity ("Rim opacity", Range(0, 1)) = 0.65
        _FresnelPower ("Fresnel power", Range(0.5, 8)) = 3
        _Iridescence ("Iridescence", Range(0, 2)) = 1
        _FilmThickness ("Film thickness", Range(0.1, 4)) = 1.3
        _FilmSwirl ("Film swirl", Range(0, 2)) = 0.6
        _SwirlSpeed ("Swirl speed", Range(0, 2)) = 0.15
        _Reflection ("Reflection strength", Range(0, 3)) = 1.2
        _Smoothness ("Smoothness", Range(0, 1)) = 0.97
        _Highlight ("Highlight strength", Range(0, 8)) = 3
        _Refraction ("Refraction (needs Opaque Texture)", Range(0, 0.2)) = 0.03
        _RefractionTint ("Refraction tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ForwardIridescent"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _RefractionTint;
                half _RimOpacity, _FresnelPower, _Iridescence, _FilmThickness, _FilmSwirl, _SwirlSpeed;
                half _Reflection, _Smoothness, _Highlight, _Refraction;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float fog : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Cheap thin-film approximation: cosine palette over optical path difference.
            half3 ThinFilm(float t)
            {
                return 0.5 + 0.5 * cos(6.28318 * (t + float3(0.0, 0.33, 0.67)));
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float NdotV = saturate(dot(N, V));
                float fresnel = pow(1.0 - NdotV, _FresnelPower);

                // Film thickness swirls gently over the surface (gravity thins the top of bubbles).
                float3 q = i.positionOS * 2.1;
                float swirl = sin(q.x * 1.7 + _Time.y * _SwirlSpeed * 3.1) * cos(q.z * 1.3 - _Time.y * _SwirlSpeed * 2.3)
                            + sin(q.y * 2.3 + q.x * 0.7 + _Time.y * _SwirlSpeed * 1.7) * 0.6;
                float thickness = _FilmThickness * (0.75 + 0.25 * saturate(0.5 - i.positionOS.y)) + swirl * _FilmSwirl * 0.25;
                half3 film = ThinFilm(thickness * (1.6 - NdotV));
                film = lerp(1.0.xxx, film, _Iridescence * lerp(0.35, 1.0, fresnel));

                float3 R = reflect(-V, N);
                half perceptualRoughness = 1.0 - _Smoothness;
                half3 env = GlossyEnvironmentReflection(R, perceptualRoughness, 1.0);
                half reflectWeight = lerp(0.04, 1.0, fresnel);
                half3 reflection = env * film * reflectWeight * _Reflection;

                Light mainLight = GetMainLight();
                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(N, H)), 380.0) * 1.6 + pow(saturate(dot(N, H)), 40.0) * 0.12;
                half3 highlight = mainLight.color * spec * _Highlight;

                half bodyAlpha = saturate(lerp(_Tint.a, _RimOpacity, fresnel));

                half3 refracted = 0;
                if (_Refraction > 0.0001)
                {
                    float2 uv = i.screenPos.xy / i.screenPos.w;
                    float2 offset = mul((float3x3)UNITY_MATRIX_V, N).xy * _Refraction * (1.0 - fresnel);
                    refracted = SampleSceneColor(uv + offset) * _RefractionTint.rgb * (1.0 - bodyAlpha);
                    // Refraction replaces the background, so the surface becomes fully covering.
                }

                half3 col = _Tint.rgb * bodyAlpha * (mainLight.color * 0.25 + SampleSH(N) * 0.75) + reflection + highlight;
                half alpha = bodyAlpha;
                if (_Refraction > 0.0001) { col += refracted; alpha = 1.0; }
                col = MixFogColor(col, unity_FogColor.rgb * alpha, i.fog);
                return half4(col, saturate(alpha + Luminance(highlight) * 0.5));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
