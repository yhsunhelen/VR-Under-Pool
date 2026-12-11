// Ten Minutes Until Closing: indoor pool water surface (URP 17, single pass, Quest-friendly).
//
// Surface: a few long, slow swell waves with deep-water dispersion (so reflections of the ceiling
// panels wobble the way they do in a real pool) plus three normal-map layers moving in different
// directions, so the fine detail evolves in place instead of sliding as one sheet.
// Shading: Schlick fresnel between box-projected probe reflection and the water body, with sharp
// glints from the main light and every ceiling point light.
//
// Water body has two paths:
//  - TMUC_WATER_REFRACTION (enabled by TMUC.PoolHallLook when the URP asset provides depth + opaque
//    textures, i.e. the PC asset): refracted scene colour, per-channel absorption by the distance
//    travelled through the water, in-scattering, animated caustics on the pool floor and a soft
//    shoreline.
//  - otherwise (Quest / Mobile asset): alpha-blended tint, as before.
//
// Ripples: TMUC.WaterRipples writes 8 slots into _TMUCRipples (xyz = world position, w = start time)
// and _TMUCRippleAmp; TMUC.PlayerWaterInteraction writes its own 4 slots into _PlayerRipple0..3.
Shader "TMUC/Water"
{
    Properties
    {
        [Header(Colour)]
        _ShallowColor ("Shallow Tint (alpha = opacity without refraction)", Color) = (0.8, 0.97, 0.97, 0.5)
        _DeepColor ("Deep / Scatter Colour", Color) = (0.06, 0.36, 0.43, 0.85)
        _Absorption ("Absorption per metre (RGB)", Vector) = (0.42, 0.1, 0.075, 0)
        _Scatter ("Scattering per metre", Range(0, 2)) = 0.16

        [Header(Waves)]
        [Normal][NoScaleOffset] _NormalMap ("Normal Map", 2D) = "bump" {}
        _Tiling ("Normal Tiling (metres per repeat)", Float) = 2.4
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.32
        _Speed ("Detail Speed", Float) = 0.035
        _SwellHeight ("Swell Steepness", Range(0, 0.1)) = 0.022

        [Header(Surface)]
        _Smoothness ("Smoothness", Range(0, 1)) = 0.97
        _ReflectStrength ("Reflection Strength", Range(0, 2)) = 1
        _SpecStrength ("Light Glint Strength", Range(0, 4)) = 1.5

        [Header(Refraction PC only)]
        _Refraction ("Refraction Distortion", Range(0, 0.2)) = 0.045
        _CausticStrength ("Caustic Strength", Range(0, 3)) = 0.6
        _CausticScale ("Caustic Cells per metre", Range(0.2, 4)) = 2.1
        _ShoreFade ("Shoreline Fade (m)", Range(0.001, 0.3)) = 0.06

        [Header(Interaction)]
        _RippleStrength ("Ripple Strength", Range(0, 2)) = 1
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
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ TMUC_WATER_REFRACTION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _Absorption;
                half _Scatter;
                float _Tiling;
                half _NormalStrength;
                float _Speed;
                half _SwellHeight;
                half _Smoothness;
                half _ReflectStrength;
                half _SpecStrength;
                half _Refraction;
                half _CausticStrength;
                float _CausticScale;
                half _ShoreFade;
                half _RippleStrength;
            CBUFFER_END

            #define RIPPLE_COUNT 8
            float4 _TMUCRipples[RIPPLE_COUNT];   // global, set by TMUC.WaterRipples
            float _TMUCRippleAmp[RIPPLE_COUNT];
            // Player-only slots: never replace the item/hand ripple slots.
            float4 _PlayerRipple0, _PlayerRipple1, _PlayerRipple2, _PlayerRipple3;
            float4 _PlayerRippleStrengths;
            // Colour out of space (TMUC.ColourOutOfSpace): oil-film sheen through the water, 0 = off.
            half _TMUC_WaterColour;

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

            // ------------------------------------------------------------------ surface slope

            // One ripple packet: a ring that travels out at the group speed while its crests run through it
            // at twice that speed (deep-water dispersion), widening and stretching its wavelength as it goes.
            // Returns the surface slope (dh/dx, dh/dz).
            float2 Ripple(float4 r, float amp, float2 xz)
            {
                float age = _Time.y - r.w;
                if (r.w <= 0 || amp <= 0 || age > 4) return 0;
                float2 d = xz - r.xz;
                float dist = length(d) + 1e-4;
                float front = age * 0.32;
                float width = 0.05 + age * 0.14;
                float x = (dist - front) / width;
                if (abs(x) > 3) return 0;
                float env = exp(-x * x) * exp(-age * 0.85) * rsqrt(1 + dist * 5);
                float k = 34 / (1 + age * 0.8);                    // wavenumber (rad/m), wavelength grows with age
                return d / dist * (cos(k * (dist - 2 * front)) * env * amp);
            }

            float2 RippleSlope(float2 xz)
            {
                float2 s = 0;
                [unroll] for (int i = 0; i < RIPPLE_COUNT; i++) s += Ripple(_TMUCRipples[i], _TMUCRippleAmp[i], xz);
                s += Ripple(_PlayerRipple0, _PlayerRippleStrengths.x, xz);
                s += Ripple(_PlayerRipple1, _PlayerRippleStrengths.y, xz);
                s += Ripple(_PlayerRipple2, _PlayerRippleStrengths.z, xz);
                s += Ripple(_PlayerRipple3, _PlayerRippleStrengths.w, xz);
                return s * _RippleStrength;
            }

            // Long, gentle swell: four sine waves with omega = sqrt(g k), so each wavelength moves at its real speed.
            static const float2 SwellDirs[4] = { float2(0.83, 0.56), float2(-0.37, 0.93), float2(0.98, -0.2), float2(-0.71, -0.7) };
            static const float SwellLengths[4] = { 3.7, 2.3, 1.45, 0.9 };

            float2 SwellSlope(float2 xz)
            {
                float2 s = 0;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float k = TWO_PI / SwellLengths[i];
                    float w = sqrt(9.81 * k) * 0.35;               // slowed: indoor water is barely moving
                    float steep = _SwellHeight * (1 - i * 0.18);
                    s += SwellDirs[i] * (steep * cos(dot(SwellDirs[i], xz) * k - _Time.y * w + i * 1.7));
                }
                return s;
            }

            float2 DetailSlope(float2 xz, float fade)
            {
                float2 uv = xz / _Tiling;
                float t = _Time.y * _Speed;
                half s = _NormalStrength * fade;
                half3 a = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv + float2(t, t * 0.35)), s);
                half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv * 1.63 + float2(-t * 0.7, t * 0.95) + 0.37), s * 0.8);
                half3 c = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv * 0.37 + float2(t * 0.25, -t * 0.45) + 0.71), s * 0.9);
                return -(a.xy + b.xy + c.xy);                      // normal tilt -> height slope
            }

            // ------------------------------------------------------------------ caustics

            float2 Hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // Distance to the nearest edge of an animated Voronoi cell: 0 on the bright caustic lines.
            float CausticEdge(float2 p, float t)
            {
                float2 cell = floor(p), f = frac(p);
                float d1 = 8, d2 = 8;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = 0.5 + 0.42 * sin(t + TWO_PI * Hash2(cell + g));
                    float d = length(g + o - f);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                return d2 - d1;
            }

            half Caustics(float2 xz)
            {
                float t = _Time.y * 0.7;
                float2 p = xz * _CausticScale;
                p += 0.18 * float2(sin(p.y * 1.3 + t), cos(p.x * 1.1 - t * 0.9));   // wobble the web like refracted light
                float e = min(CausticEdge(p, t), CausticEdge(p * 1.41 + 4.3, t * 1.17));
                return exp(-e * 16);
            }

            // ------------------------------------------------------------------ lighting

            // Energy-normalised Blinn-Phong glint, so small lights still read as bright points.
            half Glint(half3 n, half3 v, half3 l)
            {
                const half p = 900;
                half3 h = normalize(l + v);
                return pow(saturate(dot(n, h)), p) * ((p + 8) / (8 * PI)) * saturate(dot(n, l));
            }

            half3 LightGlints(float3 positionWS, float2 screenUV, half3 n, half3 v)
            {
                Light main = GetMainLight();
                half3 glint = main.color * Glint(n, v, main.direction);
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, positionWS);
                    glint += l.color * (l.distanceAttenuation * Glint(n, v, l.direction));
                LIGHT_LOOP_END
            #endif
                return glint * _SpecStrength;
            }

            // ------------------------------------------------------------------ fragment

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 posWS = i.positionWS;
                float3 toCam = _WorldSpaceCameraPos - posWS;
                float camDist = length(toCam);
                half3 v = toCam / camDist;
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);

                // Fade the fine detail with distance so the far end of the pool does not shimmer.
                float fade = lerp(1, 0.35, saturate(camDist / 22));
                float2 slope = SwellSlope(posWS.xz) + DetailSlope(posWS.xz, fade) + RippleSlope(posWS.xz);
                // Tangent space of a horizontal plane: x -> world X, y -> world Z, z -> world up.
                half3 n = normalize(half3(-slope.x, 1, -slope.y));
                half3 up = half3(0, 1, 0);
                if (i.normalWS.y < 0) { n.y = -n.y; up.y = -1; }    // ceiling pool in level 3 faces down

                // Water is about 2% reflective head-on and a mirror at grazing angles.
                half ndv = saturate(dot(n, v));
                half fresnel = 0.02 + 0.98 * pow(1 - ndv, 5);

                // Reflection uses a calmer normal so the probe image wobbles rather than shatters.
                half3 nRefl = normalize(lerp(up, n, 0.65));
                half3 refl = GlossyEnvironmentReflection(reflect(-v, nRefl), posWS, 1 - _Smoothness, 1, screenUV) * _ReflectStrength;
                half3 glints = LightGlints(posWS, screenUV, n, v);

            #if defined(TMUC_WATER_REFRACTION)
                float surfEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float thick0 = sceneEye - surfEye;

                // Bend the view by the surface slope; fall back if the offset lands on something above the water.
                float2 uv = screenUV + n.xz * (_Refraction * saturate(thick0 * 1.5) / max(surfEye * 0.25, 1));
                float sceneEye2 = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                if (sceneEye2 < surfEye) { uv = screenUV; sceneEye2 = sceneEye; }

                // Path length through the water along the view ray, and the point it hits underneath.
                float path = max(sceneEye2 - surfEye, 0) * camDist / surfEye;
                float3 floorWS = posWS - v * path;
                float depth = abs(posWS.y - floorWS.y);

                half3 under = SampleSceneColor(uv);
                half causticFade = saturate(depth * 3) * exp(-depth * 0.35);
                under *= 1 + Caustics(floorWS.xz) * _CausticStrength * causticFade;
                under *= _ShallowColor.rgb * exp(-_Absorption.rgb * path);

                half3 ambient = max(SampleSH(up), 0.05);
                half scatter = 1 - exp(-_Scatter * path);
                half3 body = lerp(under, _DeepColor.rgb * ambient, scatter * _DeepColor.a);

                half4 col;
                col.rgb = lerp(body, refl, fresnel) + glints;
                col.a = saturate(thick0 / _ShoreFade);
            #else
                half4 col = lerp(_ShallowColor, _DeepColor, saturate((1 - ndv) * 1.4));
                col.rgb = lerp(col.rgb, refl, fresnel);
                col.a = saturate(col.a + fresnel * 0.6);
                col.rgb += glints;
                col.a = saturate(col.a + Luminance(glints));
            #endif

                if (_TMUC_WaterColour > 0.001)
                {
                    // Petrol-on-water film, magenta/violet leaning, swirling slowly and shifting with view angle.
                    float tc = _Time.y;
                    half swirl = sin(posWS.x * 1.3 + tc * 0.21 + sin(posWS.z * 0.9 - tc * 0.13) * 2.0) * 0.5
                               + sin(posWS.z * 1.7 - posWS.x * 0.4 + tc * 0.11) * 0.3;
                    half thick = (1 - ndv) * 1.8 + swirl * 0.9 + tc * 0.015;
                    half3 film = 0.5 + 0.5 * cos(6.28318 * (thick + half3(0.0, 0.33, 0.67)));
                    film = lerp(film, film * half3(1.15, 0.55, 1.25) + half3(0.08, 0, 0.05), 0.55);
                    half sheen = _TMUC_WaterColour * (0.55 + 0.45 * swirl);
                    col.rgb = lerp(col.rgb, col.rgb * 0.55 + film * 0.75, saturate(sheen * 0.7));
                    col.rgb += film * sheen * 0.18;
                    col.a = saturate(col.a + sheen * 0.25);
                }

                col.rgb = MixFog(col.rgb, i.fogFactor);
                return col;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
