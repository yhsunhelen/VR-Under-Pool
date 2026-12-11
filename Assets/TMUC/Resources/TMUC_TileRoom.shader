// The Memory Under Chlorine: the pool hall the bloom ending turns out to be, seen from inside a box around the
// player. White tiles with grout, a blue band low on the walls, caustic light moving over everything.
Shader "TMUC/TileRoom"
{
    Properties
    {
        _Tile ("Tile size (m)", Float) = 0.15
        _Light ("Brightness", Range(0, 2)) = 0.9
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "TileRoom"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Tile; half _Light;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 localPos : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes IN)
            {
                Varyings OUT; UNITY_SETUP_INSTANCE_ID(IN); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = p.positionCS; OUT.positionWS = p.positionWS; OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.localPos = IN.positionOS.xyz;
                return OUT;
            }
            float caustic(float2 p, float t)
            {
                float c = 0;
                for (int i = 0; i < 3; i++) { float2 q = p * (1.2 + i * .8); c += abs(sin(q.x + sin(q.y * 1.3 + t * (.6 + .2 * i)) * 1.6 + t * .4)); }
                return pow(saturate(1 - c / 3), 3);
            }
            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float3 n = abs(normalize(IN.normalWS));
                float3 w = IN.positionWS;
                float2 uv = n.y > .5 ? w.xz : (n.x > .5 ? w.zy : w.xy);
                float2 g = abs(frac(uv / _Tile) - .5);
                half grout = step(.46, max(g.x, g.y));
                float h = IN.localPos.y + .5;   // 0 floor .. 1 ceiling
                half3 tile = n.y > .5 ? (IN.localPos.y < 0 ? half3(.55, .72, .78) : half3(.86, .9, .9)) : (h < .2 ? half3(.25, .5, .7) : half3(.88, .92, .92));
                half3 c = lerp(tile, tile * .55, grout);
                c += half3(.25, .45, .5) * caustic(w.xz * 1.3 + w.y * .4, _Time.y * .6) * (n.y > .5 ? 1 : .55);
                c *= _Light * lerp(.55, 1, saturate(1 - h * .6));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
