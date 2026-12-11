// The Memory Under Chlorine, level 2: the pool's water. With _Invert = 1 it is visible in the real world and
// fades out through the goggles (global _TMUC_Vision): a pale, oily surface with moving caustic lines and a soft glow where it meets the walls.
Shader "TMUC/MemoryWater"
{
    Properties
    {
        _Color ("Water", Color) = (0.25, 0.75, 0.85, 0.32)
        _Line ("Caustic lines", Color) = (0.8, 1.0, 1.0, 0.8)
        _Film ("Oil film", Range(0, 1)) = 0.5
        _Invert ("Visible without goggles (1) / with (0)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "MemoryWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Line; half _Film, _Invert;
            CBUFFER_END
            half _TMUC_Vision;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = p.positionCS; OUT.positionWS = p.positionWS; OUT.uv = IN.uv;
                return OUT;
            }

            float caustic(float2 p, float t)
            {
                float c = 0;
                for (int i = 0; i < 3; i++)
                {
                    float2 q = p * (1.3 + i * 0.85);
                    c += abs(sin(q.x + sin(q.y * 1.2 + t * (0.7 + 0.25 * i)) * 1.7 + t * 0.5));
                }
                return pow(saturate(1 - c / 3), 4);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                half v = lerp(_TMUC_Vision, 1 - _TMUC_Vision, _Invert);
                if (v <= 0.005) return 0;
                float t = _Time.y;
                float2 w = IN.positionWS.xz;
                half c = caustic(w * 1.6, t);
                float edge = min(min(IN.uv.x, 1 - IN.uv.x), min(IN.uv.y, 1 - IN.uv.y));
                half rim = saturate(1 - edge * 12);
                float ph = w.x * 0.35 + w.y * 0.22 + sin(w.y * 0.6 + t * 0.3) * 0.6 + t * 0.05;
                half3 film = 0.5 + 0.5 * cos(6.2831 * (ph + float3(0, 0.33, 0.67)));
                half3 col = lerp(_Color.rgb, film, _Film * 0.35) + _Line.rgb * c * _Line.a + rim * half3(0.5, 0.9, 1);
                half a = (_Color.a + c * 0.35 + rim * 0.4) * v;
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
