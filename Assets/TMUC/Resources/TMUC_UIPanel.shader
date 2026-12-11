// The Memory Under Chlorine: flat UI panels, lamps, beams and title bubbles. Unlit, alpha-blended, vertex colour
// (so particle systems can tint it). _Round turns a quad into a soft disc; _Edge adds a thin bright border.
Shader "TMUC/UIPanel"
{
    Properties
    {
        _Color ("Color", Color) = (0.02, 0.08, 0.09, 0.85)
        _MainTex ("Texture (alpha)", 2D) = "white" {}
        _EdgeColor ("Edge Color", Color) = (0.55, 1, 0.9, 1)
        _Edge ("Edge Width (uv)", Range(0, 0.1)) = 0
        _Round ("Round (0/1)", Range(0, 1)) = 0
        _Fade ("Vertical fade (beams)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "UIPanel"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color, _EdgeColor;
                half _Edge, _Round, _Fade, _ZTest;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv; OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                half4 c = _Color * IN.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float2 d = IN.uv - 0.5;
                if (_Round > 0.5)
                {
                    half r = length(d) * 2;
                    c.a *= saturate((1 - r) * 6) * (0.55 + 0.45 * saturate(1 - r));
                    c.rgb += _EdgeColor.rgb * _Edge * 10 * saturate(1 - abs(r - 0.82) * 12);
                }
                else if (_Edge > 0)
                {
                    float e = min(0.5 - abs(d.x), 0.5 - abs(d.y));
                    half k = saturate(1 - e / _Edge);
                    c = lerp(c, half4(_EdgeColor.rgb, max(c.a, _EdgeColor.a)), k * k);
                }
                if (_Fade > 0) c.a *= saturate(1 - abs(IN.uv.y - 0.5) * 2) * _Fade + (1 - _Fade);
                return c;
            }
            ENDHLSL
        }
    }
}
