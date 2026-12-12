Shader "EventHorizon/Sulfur Fumaroles"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        [HideInInspector] _FumaroleTiming ("Offset, cycle, burst", Vector) = (0, 11, 3.2, 0)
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
            #pragma fragment FumaroleFragment
            #pragma target 2.5
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            float4 _FumaroleTiming;

            static const float2 Wind = float2(0.62, 0.785);

            float2 AlongWind(float2 delta)
            {
                return float2(dot(delta, Wind), dot(delta, float2(-Wind.y, Wind.x)));
            }

            half SteamJet(float2 uv, float2 vent, float reach, float width, float phase)
            {
                float2 local = AlongWind(uv - vent);
                float drift = sin(local.x * 17.0 - phase) * max(0.0, local.x) * 0.20;
                float spread = width * (0.50 + max(0.0, local.x) * 2.8);
                half core = 1.0h - smoothstep(0.28h, 1.0h, abs(local.y - drift) / spread);
                half length = smoothstep(-0.027h, 0.025h, local.x)
                    * (1.0h - smoothstep(reach * 0.29h, reach, local.x));
                return core * length;
            }

            half SteamPuff(float2 uv, float2 vent, float progress, float size, float phase, half billow)
            {
                float travel = saturate(progress);
                float2 local = AlongWind(uv - vent);
                local.x -= travel * 0.37;
                local.y -= sin(travel * 6.0 + phase) * travel * 0.062;
                float2 spread = float2(0.054 + travel * 0.121, 0.035 + travel * 0.100) * size;
                local /= spread;
                half density = 1.0h - smoothstep(0.20h, 1.18h, dot(local, local) + billow * 0.24h);
                half life = smoothstep(0.0h, 0.18h, travel) * (1.0h - smoothstep(0.58h, 1.0h, travel));
                return density * life;
            }

            fixed4 FumaroleFragment(v2f input) : SV_Target
            {
                fixed4 painted = SampleSpriteTexture(input.texcoord) * input.color;
                painted.rgb *= painted.a;
                float elapsed = frac((_Time.y + _FumaroleTiming.x) / _FumaroleTiming.y) * _FumaroleTiming.y;
                if (elapsed >= _FumaroleTiming.z)
                    return painted;

                float age = elapsed / _FumaroleTiming.z;
                float2 uv = input.texcoord;
                float2 grain = (uv - Wind * age * 0.22) * 58.0;
                half billow = sin(grain.x + 1.4 * cos(grain.y * 0.72)) * cos(grain.y - grain.x * 0.28) * 0.65h
                    + sin(grain.x * 1.9 + grain.y * 1.53) * 0.35h;

                const float2 frontVent = float2(0.414, 0.521);
                const float2 rearVent = float2(0.612, 0.654);
                const float2 sideVent = float2(0.603, 0.443);
                half venting = smoothstep(0.0h, 0.12h, age) * (1.0h - smoothstep(0.69h, 0.98h, age));
                half jets = SteamJet(uv, frontVent, 0.25, 0.080, age * 7.0) * 0.86h;
                jets += SteamJet(uv, rearVent, 0.20, 0.067, age * 8.0 + 1.1) * 0.69h;
                jets += SteamJet(uv, sideVent, 0.16, 0.048, age * 7.0 + 3.0) * 0.54h;
                jets = saturate(jets * venting);

                half cloud = SteamPuff(uv, frontVent, age * 1.16, 1.12, 2.0, billow) * 0.87h;
                cloud += SteamPuff(uv, frontVent, age * 1.28 - 0.24, 0.88, 0.6, billow) * 0.63h;
                cloud += SteamPuff(uv, rearVent, age * 1.15 - 0.06, 0.87, 3.4, billow) * 0.76h;
                cloud += SteamPuff(uv, sideVent, age * 1.18 - 0.15, 0.70, 5.2, billow) * 0.62h;
                half steam = 1.0h - (1.0h - jets) * (1.0h - saturate(cloud * (0.88h + 0.18h * billow)));
                float2 border = min(uv, 1.0 - uv);
                half alpha = steam * smoothstep(0.009h, 0.105h, min(border.x, border.y)) * input.color.a;
                half3 vapor = lerp(half3(0.68h, 0.68h, 0.63h), half3(0.92h, 0.90h, 0.78h),
                    saturate(0.38h + 0.44h * jets + 0.23h * billow));
                return half4(painted.rgb * (1.0h - alpha) + vapor * alpha, painted.a * (1.0h - alpha) + alpha);
            }
            ENDCG
        }
    }
}
