Shader "EventHorizon/Sulfur Laboratory Dust"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        [HideInInspector] _TerrainMap ("Sulfur surface", 2D) = "black" {}
        [HideInInspector] _RockDetail ("Rock grain", 2D) = "gray" {}
        [HideInInspector] _RockTint ("Rock tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _TerrainUV ("World to volcanic UV", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "False" "DisableBatching" = "True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex LaboratoryVertex
            #pragma fragment LaboratoryFragment
            #pragma target 2.5
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"
            #include "../../TerranBiomes/Shaders/VolcanicGroundColor.cginc"

            sampler2D _TerrainMap;
            sampler2D _RockDetail;
            half4 _RockTint;
            float4 _TerrainUV;

            struct LaboratoryVaryings
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR0;
                float2 uv : TEXCOORD0;
                float2 terrainUV : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            LaboratoryVaryings LaboratoryVertex(appdata_t vertex)
            {
                v2f sprite = SpriteVert(vertex);
                LaboratoryVaryings output;
                UNITY_INITIALIZE_OUTPUT(LaboratoryVaryings, output);
                UNITY_TRANSFER_VERTEX_OUTPUT_STEREO(sprite, output);
                output.vertex = sprite.vertex;
                output.color = sprite.color;
                output.uv = sprite.texcoord;
                float2 world = mul(unity_ObjectToWorld, UnityFlipSprite(vertex.vertex.xyz, _Flip)).xy;
                output.terrainUV = world * _TerrainUV.xy + _TerrainUV.zw;
                return output;
            }

            half4 LaboratoryFragment(LaboratoryVaryings input) : SV_Target
            {
                half4 paint = SampleSpriteTexture(input.uv) * input.color;
                half4 surface = tex2D(_TerrainMap, input.terrainUV);
                half3 coarse = tex2D(_RockDetail, input.terrainUV * 3.0).rgb;
                half3 fine = tex2D(_RockDetail, input.terrainUV.yx * 7.0 + float2(0.29, 0.64)).rgb;
                const half3 luminance = half3(0.25h, 0.60h, 0.15h);
                half grain = dot(fine, luminance);
                half grit = smoothstep(0.07h, 0.32h, grain);
                half edge = surface.a + (min(grain, 0.54h) - 0.17h) * 0.40h;
                half dry = 1.0h - smoothstep(0.37h, 0.445h, edge);
                half3 soil = ShadeVolcanicRock(surface.rgb, coarse, fine, _RockTint.rgb, true);

                // Terrain shows through the outer drift, with a shallower deposit on the lower panels.
                float2 uv = input.uv;
                float driftLine = uv.x + (uv.y - 0.52) * 0.24 + sin(uv.y * 26.0) * 0.026 + (grit - 0.4) * 0.063;
                half drift = 1.0h - smoothstep(0.095h, 0.32h, driftLine);
                float lowerLine = uv.y + sin(uv.x * 17.0 - 0.6) * 0.035 + (grit - 0.4) * 0.051;
                half lower = (1.0h - smoothstep(0.225h, 0.405h, lowerLine)) * (0.44h + 0.56h * drift);
                half dust = saturate(drift + 0.71h * lower) * dry;
                half3 deposit = soil * (0.96h + 0.36h * grit)
                    + half3(0.043h, 0.034h, 0.011h) * (0.62h + 0.38h * grit);
                paint.rgb = lerp(paint.rgb, deposit, dust * (0.26h + 0.47h * grit));
                paint.a *= 1.0h - smoothstep(0.43h, 0.95h, drift + 0.19h * lower) * dry * 0.94h;
                return half4(paint.rgb * paint.a, paint.a);
            }
            ENDCG
        }
    }
}
