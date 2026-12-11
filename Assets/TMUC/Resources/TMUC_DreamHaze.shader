// The Memory Under Chlorine: drifting purple "dream" haze and glowing spores (URP 17, Quest friendly).
//
// Used by DreamAtmosphere for its particle systems. The texture holds two noise channels (R, G) and a soft
// round mask (A). Two scrolling noise samples shape the haze, the same cosine thin-film palette as
// TMUC/Iridescent tints it like an oil film, and contour lines of the noise give faint glowing "veins"
// (the electric streaks in the overgrown roots of the reference images).
//
// Output is premultiplied (Blend One OneMinusSrcAlpha), so _Additive = 1 turns the same shader into a
// purely additive glow for the spores without another blend state.
// Fades out near the camera so sheets never cut through the player's head in VR.
// Lives in Resources so it is always included in builds.
Shader "TMUC/DreamHaze"
{
    Properties
    {
        _MainTex ("Noise (RG) / Mask (A)", 2D) = "white" {}
        [HDR] _Color ("Colour", Color) = (0.55, 0.3, 1, 0.3)
        _NoiseAmount ("Noise Amount", Range(0, 1)) = 1
        _IridStrength ("Iridescence", Range(0, 1)) = 0.6
        _IridBands ("Iridescence Bands", Range(0.2, 6)) = 2
        _HueDrift ("Hue Drift Speed", Range(0, 0.5)) = 0.03
        _VeinStrength ("Vein Strength", Range(0, 4)) = 1
        [HDR] _VeinColor ("Vein Colour", Color) = (0.7, 0.5, 1.4, 1)
        _FlowSpeed ("Flow Speed", Range(0, 1)) = 0.04
        _NearFade ("Near Fade (start, end metres)", Vector) = (0.5, 2, 0, 0)
        _Additive ("Additive", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True" "PreviewType" = "Plane"
        }

        Pass
        {
            Name "DreamHaze"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _NoiseAmount;
                half _IridStrength;
                half _IridBands;
                half _HueDrift;
                half _VeinStrength;
                half4 _VeinColor;
                half _FlowSpeed;
                float4 _NearFade;
                half _Additive;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
                half4  color      : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float t = _Time.y;

                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).a;
                half n1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv * 0.8 + float2(t, t * 0.6) * _FlowSpeed).r;
                half n2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex,
                              IN.uv * 0.55 + IN.positionWS.xz * 0.035 + float2(-t * 0.7, t * 0.4) * _FlowSpeed).g;

                // Wispy body: thresholded noise, broken up by a second, slower layer.
                half shape = saturate(n1 * 1.5 - 0.25) * (0.55 + 0.75 * n2);
                half density = mask * lerp(1, shape, _NoiseAmount);

                // Oil-film colour (same palette as TMUC/Iridescent), shifting across space and slowly in time.
                half hue = n2 * _IridBands + dot(IN.positionWS, float3(0.045, 0.03, 0.05)) + t * _HueDrift;
                half3 film = 0.5 + 0.5 * cos(6.28318 * (hue + half3(0.0, 0.33, 0.67)));
                half3 col = _Color.rgb * IN.color.rgb;
                col = lerp(col, col * film * 2.0, _IridStrength * saturate(n1 * 1.2));

                // Thin glowing contour lines that crawl as the noise scrolls.
                half vein = pow(saturate(1 - abs(n2 * 2 - 1)), 14) * _VeinStrength * mask * _NoiseAmount;

                float dist = distance(IN.positionWS, GetCameraPositionWS());
                half fade = saturate((dist - _NearFade.x) / max(_NearFade.y - _NearFade.x, 0.001));
                half alpha = saturate(density * _Color.a * IN.color.a * fade);

                // Haze takes the scene fog colour; additive glow fades to nothing in fog instead of brightening it.
                col = lerp(MixFog(col, IN.fogFactor), MixFogColor(col, half3(0, 0, 0), IN.fogFactor), _Additive);
                half3 glow = MixFogColor(_VeinColor.rgb * vein, half3(0, 0, 0), IN.fogFactor) * fade * IN.color.a;

                return half4(col * alpha + glow, alpha * (1 - _Additive));
            }
            ENDHLSL
        }
    }
}
