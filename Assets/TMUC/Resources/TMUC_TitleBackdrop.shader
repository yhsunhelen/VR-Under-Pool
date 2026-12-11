// The Memory Under Chlorine: title-screen surroundings. Drawn on the inside of a large sphere around the player:
// deep pool water, slow caustics overhead, a drifting oil-film band at the horizon and a pool lamp glowing below.
Shader "TMUC/TitleBackdrop"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.005, 0.02, 0.03, 1)
        _Shallow ("Shallow", Color) = (0.03, 0.16, 0.19, 1)
        _Film ("Film Strength", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "TitleBackdrop"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow; half _Film;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            float caustic(float2 p, float t)
            {
                float c = 0;
                for (int i = 0; i < 3; i++)
                {
                    float2 q = p * (1.4 + i * 0.9);
                    c += abs(sin(q.x + sin(q.y * 1.3 + t * (0.6 + 0.2 * i)) * 1.6 + t * 0.4));
                }
                return pow(saturate(1 - c / 3), 3);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float3 d = normalize(IN.dir);
                float t = _Time.y;
                half up = saturate(d.y * 0.5 + 0.5);
                half3 c = lerp(_Deep.rgb, _Shallow.rgb, pow(up, 1.6));
                // caustics on the water surface overhead
                float2 sp = d.xz / max(d.y, 0.15) * 2.2;
                c += half3(0.10, 0.32, 0.34) * caustic(sp, t * 0.35) * saturate(d.y * 2.5);
                // oil-film band drifting at the horizon
                float az = atan2(d.z, d.x);
                float band = exp(-pow((d.y - 0.05 - 0.06 * sin(az * 3 + t * 0.15)) / 0.10, 2));
                float ph = az * 2.5 + d.y * 9 + t * 0.12;
                half3 film = 0.5 + 0.5 * cos(6.2831 * (ph + float3(0, 0.33, 0.67)));
                c += film * band * _Film * 0.35;
                // the pool lamp below
                c += half3(0.20, 0.55, 0.55) * pow(saturate(-d.y), 6) * 0.6;
                // slow vertical light shafts
                c += half3(0.04, 0.12, 0.13) * pow(saturate(sin(az * 7 + t * 0.05) * 0.5 + 0.5), 12) * saturate(d.y + 0.3);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
