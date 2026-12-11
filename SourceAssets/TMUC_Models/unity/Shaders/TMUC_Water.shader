// Ten Minutes Until Closing: indoor pool water surface (URP 17, single pass, Quest-friendly).
//
// Two copies of one tileable normal map scroll in different directions; their sum drives a fresnel
// blend between the pool colour and the reflection probe / skybox, plus a sharp highlight from the
// main light. No depth or opaque texture is needed, so it works with the Mobile URP asset.
// Ripples from the player's hands come from TMUC.WaterRipples, which writes up to 4 ripple centres
// into _RippleA.._RippleD (xyz = world position, w = start time).
Shader "TMUC/Water"
{
    Properties
    {
        _ShallowColor ("Shallow Colour", Color) = (0.45, 0.78, 0.86, 0.55)
        _DeepColor ("Deep Colour (grazing angle)", Color) = (0.07, 0.30, 0.42, 0.85)
        [Normal][NoScaleOffset] _NormalMap ("Normal Map", 2D) = "bump" {}
        _Tiling ("Normal Tiling (metres per repeat)", Float) = 3
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.6
        _Speed ("Scroll Speed", Float) = 0.04
        _Smoothness ("Smoothness", Range(0, 1)) = 0.96
        _ReflectStrength ("Reflection Strength", Range(0, 2)) = 1
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 4
        _SpecStrength ("Highlight Strength", Range(0, 4)) = 1.2
        _RippleStrength ("Ripple Strength", Range(0, 2)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _Tiling;
                half _NormalStrength;
                float _Speed;
                half _Smoothness;
                half _ReflectStrength;
                half _FresnelPower;
                half _SpecStrength;
                half _RippleStrength;
            CBUFFER_END

            float4 _RippleA, _RippleB, _RippleC, _RippleD;   // global, set by TMUC.WaterRipples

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
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Expanding ring: returns the slope of a damped sine wave travelling out from the centre.
            float2 Ripple(float4 r, float2 xz)
            {
                float age = _Time.y - r.w;
                if (r.w <= 0 || age > 3) return 0;
                float2 d = xz - r.xz;
                float dist = length(d) + 1e-4;
                float front = age * 0.6;
                float wave = cos((dist - front) * 25) * exp(-abs(dist - front) * 8) * exp(-age * 1.2);
                return d / dist * wave;
            }

            half3 SampleWaterNormal(float2 xz)
            {
                float2 uv = xz / _Tiling;
                float t = _Time.y * _Speed;
                half3 a = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv + float2(t, t * 0.6)), _NormalStrength);
                half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv * 1.7 + float2(-t * 0.8, t * 0.9)), _NormalStrength);
                float2 slope = a.xy + b.xy;
                slope += (Ripple(_RippleA, xz) + Ripple(_RippleB, xz) + Ripple(_RippleC, xz) + Ripple(_RippleD, xz)) * _RippleStrength;
                // Tangent space of a horizontal plane: x -> world X, y -> world Z, z -> world up.
                return normalize(half3(slope.x, 1, slope.y));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = SampleWaterNormal(i.positionWS.xz);
                if (i.normalWS.y < 0) n.y = -n.y;                      // ceiling pool in level 3 faces down
                half3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half ndv = saturate(dot(n, v));
                half fresnel = pow(1 - ndv, _FresnelPower);

                half4 col = lerp(_ShallowColor, _DeepColor, saturate(fresnel * 1.5));
                half3 refl = GlossyEnvironmentReflection(reflect(-v, n), 1 - _Smoothness, 1) * _ReflectStrength;
                col.rgb = lerp(col.rgb, refl, fresnel);
                col.a = saturate(col.a + fresnel * 0.5);

                Light main = GetMainLight();
                half3 h = normalize(main.direction + v);
                half spec = pow(saturate(dot(n, h)), 400 * _Smoothness) * _SpecStrength;
                col.rgb += main.color * spec;
                col.a = saturate(col.a + spec);

                col.rgb = MixFog(col.rgb, i.fogFactor);
                return col;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
