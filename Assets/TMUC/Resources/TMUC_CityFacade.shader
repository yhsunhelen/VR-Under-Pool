// The Memory Under Chlorine: distant city for the two exterior endings.
// Plain boxes get procedural facades in world space: floor bands, a grid of windows with a few lit (warm or
// cool), darker glass, a lighter roof edge, and a vertical gradient so towers fade into the haze. Optional
// blinking red aviation light on the highest roofs. No textures; cheap enough for Quest at that distance.
Shader "TMUC/CityFacade"
{
    Properties
    {
        _Wall ("Wall Colour", Color) = (0.36, 0.37, 0.42, 1)
        _WallTop ("Wall Colour (top)", Color) = (0.52, 0.52, 0.58, 1)
        _Glass ("Dark Window Colour", Color) = (0.16, 0.18, 0.23, 1)
        [HDR] _LitWarm ("Lit Window (warm)", Color) = (1.6, 1.1, 0.6, 1)
        [HDR] _LitCool ("Lit Window (cool)", Color) = (0.7, 1.0, 1.4, 1)
        _LitFraction ("Lit Fraction", Range(0, 1)) = 0.12
        _FloorHeight ("Floor Height (m)", Float) = 3.4
        _BayWidth ("Bay Width (m)", Float) = 2.6
        _WindowSize ("Window Size (0-1 of bay)", Vector) = (0.62, 0.55, 0, 0)
        _GradientHeight ("Gradient Height (m)", Float) = 60
        _BeaconHeight ("Beacon Min Height (m)", Float) = 45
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
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Wall, _WallTop, _Glass, _LitWarm, _LitCool;
                half _LitFraction;
                float _FloorHeight, _BayWidth;
                float4 _WindowSize;
                float _GradientHeight, _BeaconHeight;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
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

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float3 p = IN.positionWS;
                half3 N = normalize(IN.normalWS);
                float h = saturate(p.y / _GradientHeight);
                half3 wall = lerp(_Wall.rgb, _WallTop.rgb, h);

                Light light = GetMainLight();
                half3 lit = wall * (SampleSH(N) + light.color * saturate(dot(N, light.direction)) * 0.6);
                half3 colour = lit;

                if (abs(N.y) < 0.5)
                {
                    // Facade: horizontal coordinate along the wall, vertical = height.
                    float3 t = normalize(cross(float3(0, 1, 0), N));
                    float u = dot(p, t) / _BayWidth;
                    float v = p.y / _FloorHeight;
                    float2 cell = floor(float2(u, v));
                    float2 f = frac(float2(u, v)) - 0.5;
                    half window = step(abs(f.x), _WindowSize.x * 0.5) * step(abs(f.y), _WindowSize.y * 0.5) * step(1, v);
                    float id = Hash21(cell + floor(dot(p, N)) * 7.13);
                    half isLit = step(1 - _LitFraction, id);
                    half3 lamp = lerp(_LitWarm.rgb, _LitCool.rgb, step(0.75, Hash21(cell * 1.7 + 3.1)));
                    half3 glass = _Glass.rgb * (0.8 + 0.4 * Hash21(cell + 9.2)) + lit * 0.15;
                    colour = lerp(colour, isLit ? lamp * (0.7 + 0.3 * id) : glass, window);
                    // Floor band lines.
                    colour *= 1 - 0.18 * step(0.46, abs(f.y));
                }
                else if (N.y > 0.5)
                {
                    colour = wall * 0.7 * (SampleSH(N) + light.color * 0.4);
                    // Aviation beacon on tall roofs: a small blinking red dot near the roof centre.
                    float2 rc = frac(p.xz / 9.0) - 0.5;
                    half beacon = step(_BeaconHeight, p.y) * step(length(rc), 0.07) * step(0.5, frac(_Time.y * 0.5 + Hash21(floor(p.xz / 9.0))));
                    colour += half3(3.0, 0.2, 0.15) * beacon;
                }
                colour = MixFog(colour, IN.fogFactor);
                return half4(colour, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
    }
    FallBack "Universal Render Pipeline/Lit"
}
