// The Memory Under Chlorine: "the colour out of space" spreading over the pool hall as an oil-film sheen.
//
// Drawn as a thin overlay copy of room surfaces (children named "ColourFilm", baked by
// TMUC > Colour Out of Space > Bake film into scenes). Everything is driven by globals that
// TMUC.ColourOutOfSpace sets per scene, so one material serves every room:
//   _TMUC_ColourSource  xyz = where it seeps from (the pool water or the next door), w = current radius (m)
//   _TMUC_ColourAmount  0..1 overall strength (0 = invisible; the renderers are also switched off)
//
// Inside the radius the film appears in noisy oily blotches whose thin-film hue shifts with view angle
// (like petrol on water), pushed toward the magenta/violet of the film's palette. The advancing front
// glows as a pink seam, and fine glitter twinkles as the head moves. All procedural: no textures.
Shader "TMUC/ColourFilm"
{
    Properties
    {
        _Intensity ("Film Intensity", Range(0, 2)) = 0.75
        _Opacity ("Film Opacity", Range(0, 1)) = 0.38
        _Scale ("Blotch Scale (per metre)", Range(0.1, 3)) = 0.7
        _EdgeWidth ("Front Width (m)", Range(0.2, 5)) = 1.6
        [HDR] _EdgeColor ("Front Colour", Color) = (1.4, 0.45, 1.25, 1)
        _Glitter ("Glitter", Range(0, 3)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ColourFilm"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Intensity;
                half _Opacity;
                half _Scale;
                half _EdgeWidth;
                half4 _EdgeColor;
                half _Glitter;
            CBUFFER_END

            float4 _TMUC_ColourSource;
            half _TMUC_ColourAmount;
            float4 _TMUC_ColourStyle;      // x seam, y glitter, z edge noise (m), w sheet (0 blotches .. 1 one slick)
            float _TMUC_ColourMaxHeight;   // film only below source.y + this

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
                half3  normalWS   : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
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
                float a = Hash13(i), b = Hash13(i + float3(1, 0, 0));
                float c = Hash13(i + float3(0, 1, 0)), d = Hash13(i + float3(1, 1, 0));
                float e = Hash13(i + float3(0, 0, 1)), g = Hash13(i + float3(1, 0, 1));
                float h = Hash13(i + float3(0, 1, 1)), k = Hash13(i + float3(1, 1, 1));
                return lerp(lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y),
                            lerp(lerp(e, g, f.x), lerp(h, k, f.x), f.y), f.z);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                half amount = _TMUC_ColourAmount;
                if (amount <= 0.001) return 0;

                float t = _Time.y;
                float3 p = IN.positionWS;
                half3 N = normalize(IN.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(p);
                half ndv = saturate(abs(dot(N, V)));

                // Where the front has reached: a noisy, slowly crawling edge around the source.
                float n = Noise3(p * _Scale) * 0.65 + Noise3(p * _Scale * 2.7 + float3(0, t * 0.05, 0)) * 0.35;
                float front = _TMUC_ColourSource.w - distance(p, _TMUC_ColourSource.xyz) + (n - 0.5) * _TMUC_ColourStyle.z;
                half below = saturate((_TMUC_ColourSource.y + _TMUC_ColourMaxHeight - p.y) / 0.3);
                half cover = saturate(front / _EdgeWidth) * below;
                half seam = exp(-abs(front) * 2.2) * below * _TMUC_ColourStyle.x;
                if (cover <= 0.001 && seam <= 0.02) return 0;

                // Oily blotches, merging into a continuous sheet deeper inside.
                // Separate oily pools with clean tile between them; they only thicken a little deeper inside.
                half blot = smoothstep(0.48, 0.72, Noise3(p * _Scale * 1.3 + float3(t * 0.02, 0, -t * 0.015)));
                blot = lerp(blot, smoothstep(0.3, 0.6, blot + 0.15), saturate(front / 10) * 0.6);
                blot = lerp(blot, 1, _TMUC_ColourStyle.w);

                // Thin film: hue from film thickness (noise) and view angle, drifting slowly.
                half thick = n * 2.2 + (1 - ndv) * 1.6 + t * 0.02;
                half3 film = 0.5 + 0.5 * cos(6.28318 * (thick + half3(0.0, 0.33, 0.67)));
                film = lerp(film, film * half3(1.15, 0.55, 1.25) + half3(0.08, 0, 0.05), 0.55);

                // Glitter: sparse cells that twinkle; the view term makes them shift with head motion.
                float3 g = p * 18 + V * 1.5;
                float h = Hash13(floor(g));
                half3 gc = frac(g) - 0.5;
                half glitter = step(0.988, h) * saturate(1 - length(gc) * 6) * (0.5 + 0.5 * sin(t * 3 + h * 40)) * _Glitter * _TMUC_ColourStyle.y * blot;

                // Real oil film is faint head-on and bright at grazing angles.
                half grazing = lerp(0.4, 1.0, pow(1 - ndv, 1.5));
                half alpha = cover * blot * _Opacity * amount * grazing;
                half3 rgb = film * alpha * _Intensity
                          + _EdgeColor.rgb * seam * 0.45 * amount * blot
                          + film * glitter * cover * amount * 1.5;
                rgb = MixFogColor(rgb, half3(0, 0, 0), IN.fogFactor);
                return half4(rgb, alpha * 0.6);
            }
            ENDHLSL
        }
    }
}
