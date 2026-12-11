Shader "EventHorizon/Terran Crater Edge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [MaterialToggle] PixelSnap ("Pixel Snap", Float) = 0
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        [HideInInspector] _EdgePhase ("Edge Phase", Vector) = (0, 0, 0, 0)
        [HideInInspector] _EdgeTint ("Edge Tint", Vector) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "CanUseSpriteAtlas" = "True"
            "DisableBatching" = "True"
        }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex CraterVertex
            #pragma fragment CraterFragment
            #pragma target 2.5
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            float4 _EdgePhase;
            half4 _EdgeTint;

            struct CraterVaryings
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR0;
                float2 texcoord : TEXCOORD0;
                float2 local : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CraterVaryings CraterVertex(appdata_t vertex)
            {
                v2f sprite = SpriteVert(vertex);
                CraterVaryings output;
                UNITY_INITIALIZE_OUTPUT(CraterVaryings, output);
                UNITY_TRANSFER_VERTEX_OUTPUT_STEREO(sprite, output);
                output.vertex = sprite.vertex;
                output.color = sprite.color;
                output.texcoord = sprite.texcoord;
                // Both terrain crater sprites span one object-space unit about their pivot.
                output.local = vertex.vertex.xy * 2.0;
                return output;
            }

            float EdgeHash(float2 cell)
            {
                cell = frac(cell * float2(0.1031, 0.11369));
                cell += dot(cell, cell.yx + 19.19);
                return frac(cell.x * cell.y);
            }

            half EdgeNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                float bottom = lerp(EdgeHash(cell), EdgeHash(cell + float2(1, 0)), t.x);
                float top = lerp(EdgeHash(cell + float2(0, 1)), EdgeHash(cell + 1.0), t.x);
                return lerp(bottom, top, t.y);
            }

            fixed4 CraterFragment(CraterVaryings input) : SV_Target
            {
                fixed4 rock = SampleSpriteTexture(input.texcoord);
                half rim = smoothstep(0.54h, 0.78h, length(input.local));
                // Break up the existing feathering outside the rim, preserving the center and the sprite boundary.
                half folds = EdgeNoise(input.local * 3.4 + _EdgePhase.xy);
                half grains = EdgeNoise(input.local * 10.1 + _EdgePhase.yx);
                half textureGrain = rock.g - 0.5h;
                half rockPatches = smoothstep(0.35h, 0.67h, folds * 0.72h + grains * 0.28h + textureGrain * 0.22h);
                fixed4 color = rock * input.color;
                color.rgb *= lerp(half3(1.0h, 1.0h, 1.0h), _EdgeTint.rgb, rim);
                color.a *= lerp(1.0h, lerp(0.32h, 1.0h, rockPatches), rim);
                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
