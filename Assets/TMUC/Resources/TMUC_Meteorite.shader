// The Memory Under Chlorine: the stone that fell into the pool in level 2 (the colour's source).
// Dark porous rock with an oil-film sheen at grazing angles and glowing magenta/violet veins that pulse slowly.
// Simple main light + SH lighting like TMUC/Iridescent; shadows/depth from URP/Lit. VR single-pass safe.
Shader "TMUC/Meteorite"
{
    Properties
    {
        _BaseColor ("Rock Colour", Color) = (0.07, 0.06, 0.08, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
        _FilmStrength ("Oil Film", Range(0, 1)) = 0.6
        [HDR] _VeinColor ("Vein Colour", Color) = (2.2, 0.5, 2.0, 1)
        _VeinScale ("Vein Scale", Range(0.5, 10)) = 3.2
        _VeinSharpness ("Vein Sharpness", Range(2, 30)) = 11
        _PulseSpeed ("Pulse Speed", Range(0, 3)) = 0.9
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
                half _FilmStrength;
                half4 _VeinColor;
                half _VeinScale;
                half _VeinSharpness;
                half _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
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
                OUT.positionOS = IN.positionOS.xyz;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash13(i), Hash13(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash13(i + float3(0, 1, 0)), Hash13(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash13(i + float3(0, 0, 1)), Hash13(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash13(i + float3(0, 1, 1)), Hash13(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float t = _Time.y;
                half3 N = normalize(IN.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half ndv = saturate(dot(N, V));

                // Porous surface: darker pits from noise.
                float3 p = IN.positionOS * _VeinScale;
                float n1 = Noise3(p);
                float n2 = Noise3(p * 2.3 + 7.1);
                half3 albedo = _BaseColor.rgb * (0.65 + 0.7 * n2);

                // Veins: contour lines of the noise, slowly crawling and pulsing.
                float vn = Noise3(p * 0.8 + float3(0, t * 0.04, 0)) * 0.7 + n1 * 0.3;
                half vein = pow(saturate(1 - abs(vn * 2 - 1)), _VeinSharpness);
                half pulse = 0.65 + 0.35 * sin(t * _PulseSpeed + n1 * 3.0);

                // Thin-film sheen (same palette as the colour film), strongest at grazing angles.
                half thick = n1 * 2.0 + (1 - ndv) * 1.8 + t * 0.03;
                half3 film = 0.5 + 0.5 * cos(6.28318 * (thick + half3(0.0, 0.33, 0.67)));
                film = lerp(film, film * half3(1.15, 0.55, 1.25) + half3(0.08, 0, 0.05), 0.55);
                half rim = pow(1 - ndv, 3) * _FilmStrength;

                Light light = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                half atten = light.distanceAttenuation * light.shadowAttenuation;
                half3 direct = light.color * atten * saturate(dot(N, light.direction));
                half3 ambient = SampleSH(N);
                half3 H = SafeNormalize(light.direction + V);
                half spec = pow(saturate(dot(N, H)), exp2(10 * _Smoothness + 1)) * _Smoothness;

                half3 colour = albedo * (direct + ambient)
                             + spec * light.color * atten * lerp(1, film, _FilmStrength)
                             + film * rim * (ambient + 0.15)
                             + _VeinColor.rgb * vein * pulse
                             + _VeinColor.rgb * 0.06 * pulse * (1 - ndv);   // faint inner glow
                colour = MixFog(colour, IN.fogFactor);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
    FallBack "Universal Render Pipeline/Lit"
}
