// Ten Minutes Until Closing: iridescent surface for the growth and the float ball (URP 14-17).
//
// Growth bodies (MAT_Growth_Body_L2 / _L3): Use Vertex Colour on. The root->tip colour gradient is
//   baked into the mesh by tools/build_pool_hall.py; this shader adds the view-angle colour film.
// Float ball (MAT_FloatBall_Iridescent): Use Vertex Colour off, Metallic 1, Smoothness ~0.95,
//   and put a Reflection Probe in the room.
// Glowing tips (MAT_Growth_Tip_*) do NOT use this shader: give them URP/Lit with Emission so the
//   glow is baked into the lightmaps and tints the walls for free.
//
// Thin film is approximated with a cosine colour palette driven by the view angle, which is cheap
// enough for Quest. Hue Drift > 0 animates the colours over time (intended for level 3).
Shader "TMUC/Iridescent"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Toggle] _UseVertexColor ("Use Vertex Colour", Float) = 1
        [Toggle] _VertexColorSRGB ("Vertex Colour Is sRGB (Linear colour space projects)", Float) = 1
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.6
        _IridStrength ("Iridescence Strength", Range(0, 1)) = 0.35
        _IridBands ("Iridescence Bands", Range(0.2, 4)) = 1.2
        _IridShift ("Hue Offset", Range(0, 1)) = 0
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 2.5
        _HueDrift ("Hue Drift Speed", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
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
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _UseVertexColor;
                half _VertexColorSRGB;
                half _Metallic;
                half _Smoothness;
                half _IridStrength;
                half _IridBands;
                half _IridShift;
                half _FresnelPower;
                half _HueDrift;
                half4 _EmissionColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                float2 lightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  color      : COLOR;
            #if defined(LIGHTMAP_ON)
                float2 lightmapUV : TEXCOORD2;
            #endif
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);

                // Blender exports vertex colours as sRGB; convert when the project renders in linear space.
                half3 vc = _VertexColorSRGB > 0.5 ? SRGBToLinear(IN.color.rgb) : IN.color.rgb;
                OUT.color = half4(lerp(half3(1, 1, 1), vc, _UseVertexColor), 1);
            #if defined(LIGHTMAP_ON)
                OUT.lightmapUV = IN.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
            #endif
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half3 N = normalize(IN.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half NdotV = saturate(dot(N, V));

                // Thin-film colour: hue cycles with view angle (and optionally time).
                half t = (1 - NdotV) * _IridBands + _IridShift + _Time.y * _HueDrift;
                half3 film = 0.5 + 0.5 * cos(6.28318 * (t + half3(0.0, 0.33, 0.67)));
                half fresnel = pow(1 - NdotV, _FresnelPower);

                half3 albedo = _BaseColor.rgb * IN.color.rgb;
                albedo = lerp(albedo, albedo * film * 1.6, _IridStrength * 0.35);   // faint film over the body
                half3 rim = film * _IridStrength * fresnel;                         // strong film at grazing angles

                Light light = GetMainLight(TransformWorldToShadowCoord(IN.positionWS));
                half atten = light.distanceAttenuation * light.shadowAttenuation;
                half3 direct = light.color * atten * saturate(dot(N, light.direction));

            #if defined(LIGHTMAP_ON)
                half3 ambient = SampleLightmap(IN.lightmapUV, N);
            #else
                half3 ambient = SampleSH(N);
            #endif

                half3 H = SafeNormalize(light.direction + V);
                half specPow = exp2(10 * _Smoothness + 1);
                half3 spec = pow(saturate(dot(N, H)), specPow) * _Smoothness * light.color * atten;

                // Metallic surfaces (the ball) show the room reflection, tinted by the film.
                half3 reflection = GlossyEnvironmentReflection(reflect(-V, N), 1 - _Smoothness, 1);
                half3 diffuseLit = albedo * (direct + ambient) * (1 - _Metallic);
                half3 metalLit = reflection * lerp(albedo, film, _IridStrength) * _Metallic;

                half3 colour = diffuseLit + metalLit + spec * lerp(1, film, _IridStrength) + rim * (ambient + direct)
                               + _EmissionColor.rgb;
                colour = MixFog(colour, IN.fogFactor);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        // Shadows, depth and lightmap baking come from URP/Lit. (This makes the shader fall out of the
        // SRP Batcher, which is fine for a handful of growth materials.)
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/META"
    }
    FallBack "Universal Render Pipeline/Lit"
}
