// The Memory Under Chlorine: what the child's goggles reveal in level 1 - a glowing after-image of the stone and
// roots that will be in the pool in level 2. Additive, fresnel-lit, with crawling veins. Invisible unless the global
// _TMUC_Vision (0..1, set by TMUC.GogglesVision while the goggles are held to the eyes) is above zero.
Shader "TMUC/VisionGhost"
{
    Properties
    {
        [HDR] _Color ("Body Glow", Color) = (0.9, 0.3, 1.2, 1)
        [HDR] _VeinColor ("Vein Glow", Color) = (2.0, 0.6, 2.4, 1)
        _VeinScale ("Vein Scale", Float) = 3.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "VisionGhost"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _VeinColor;
                float _VeinScale;
            CBUFFER_END
            half _TMUC_Vision;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half fogFactor : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS; OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            float Hash13(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
            float Noise3(float3 p)
            {
                float3 i = floor(p); float3 f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash13(i), Hash13(i + float3(1, 0, 0)), f.x), lerp(Hash13(i + float3(0, 1, 0)), Hash13(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash13(i + float3(0, 0, 1)), Hash13(i + float3(1, 0, 1)), f.x), lerp(Hash13(i + float3(0, 1, 1)), Hash13(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                half v = _TMUC_Vision;
                if (v <= 0.001) return 0;
                float t = _Time.y;
                half3 N = normalize(IN.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half fres = pow(1 - saturate(abs(dot(N, V))), 2);
                float n = Noise3(IN.positionWS * _VeinScale + float3(0, t * 0.15, 0));
                half vein = pow(saturate(1 - abs(n * 2 - 1)), 9);
                half flicker = 0.85 + 0.15 * sin(t * 6 + IN.positionWS.y * 4);
                half3 c = (_Color.rgb * (0.12 + fres * 1.1) + _VeinColor.rgb * vein * 0.8) * flicker * v;
                c = MixFogColor(c, half3(0, 0, 0), IN.fogFactor);
                return half4(c, 0);
            }
            ENDHLSL
        }
    }
}
