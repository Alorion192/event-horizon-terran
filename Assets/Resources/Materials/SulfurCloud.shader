Shader "EventHorizon/Sulfur Cloud"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "False" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment SulfurCloudFragment
            #pragma target 2.5
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            half4 SulfurCloudFragment(v2f input) : SV_Target
            {
                float2 local = input.texcoord - 0.5;
                float time = _Time.y * 0.31;
                float2 drift = float2(sin(time), cos(time)) * 0.067;
                half baseVapor = SampleSpriteTexture(0.5 + 0.87 * local - drift).a;
                float2 curled = float2(-local.y, local.x);
                half upperVapor = SampleSpriteTexture(float2(0.44, 0.54) + 1.23 * curled + 0.76 * drift).a;
                half wisps = SampleSpriteTexture(0.5 + 2.38 * local + float2(0.15, -0.07) + 1.65 * drift).a;

                half density = saturate(0.70h * baseVapor + 0.76h * upperVapor + 0.12h * wisps);
                // Feather the wisps across the trigger edge while keeping the hazardous core readable.
                half radius = length(local);
                half spread = radius + (0.35h - density) * 0.16h;
                half edge = (1.0h - smoothstep(0.32h, 0.52h, spread)) * (1.0h - smoothstep(0.466h, 0.5h, radius));
                half alpha = edge * (0.26h + 0.60h * smoothstep(0.07h, 0.86h, density)) * input.color.a;
                half light = saturate(0.24h + 0.49h * upperVapor + 0.33h * wisps + 0.21h * baseVapor);
                half3 gas = lerp(half3(0.57h, 0.55h, 0.44h), half3(0.99h, 0.96h, 0.83h), light) * input.color.rgb;
                return half4(gas * alpha, alpha);
            }
            ENDCG
        }
    }
}
