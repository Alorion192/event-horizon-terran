Shader "EventHorizon/Painted Planet"
{
    Properties
    {
        [PerRendererData] _MainTex ("Planet", 2D) = "white" {}
        [PerRendererData] _AlphaTex ("External alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable external alpha", Float) = 0
        [HideInInspector] _RendererColor ("Renderer color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _GlowTex ("Lava glow mask", 2D) = "black" {}
        [HideInInspector] _SpriteUV ("Planet UV origin and inverse size", Vector) = (0, 0, 1, 1)
        [HideInInspector] _GlowUV ("Glow UV origin and size", Vector) = (0, 0, 1, 1)
        [HideInInspector] _BattleDiscRadius ("Battle disc radius", Float) = 0
        _LightDirection ("Direction to star", Vector) = (-0.68, 0.45, 0.58, 0)
        _LightTint ("Star light", Color) = (1, 0.96, 0.90, 1)
        _Atmosphere ("Atmospheric rim", Color) = (0.44, 0.61, 0.82, 0.19)
        _LavaPalette ("Lava color", Color) = (0.95, 0.46, 0.22, 0)
        [HideInInspector] _LavaOcean ("Lava ocean", Float) = 0

        [HideInInspector] _StencilComp ("Stencil comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil write mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil read mask", Float) = 255
        [HideInInspector] _ColorMask ("Color mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "CanUseSpriteAtlas" = "True" "IgnoreProjector" = "True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Pass
        {
            CGPROGRAM
            #pragma target 2.5
            #pragma vertex PlanetVert
            #pragma fragment PlanetFrag
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #pragma multi_compile_local_fragment _ PLANET_BATTLE_DETAIL
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnitySprites.cginc"
            #include "UnityUI.cginc"
            #include "../../TerranBiomes/Shaders/VolcanicLavaColor.cginc"

            sampler2D _GlowTex;
            float4 _SpriteUV;
            float4 _GlowUV;
            float4 _ClipRect;
            half3 _LightDirection;
            half3 _LightTint;
            half4 _Atmosphere;
            half4 _LavaPalette;
            half _LavaOcean;
            #ifdef PLANET_BATTLE_DETAIL
            float4 _MainTex_TexelSize;
            float _BattleDiscRadius;
            #endif

            struct PlanetVaryings
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                fixed4 color : COLOR0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            PlanetVaryings PlanetVert(appdata_t input)
            {
                PlanetVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.vertex = UnityObjectToClipPos(UnityFlipSprite(input.vertex, _Flip));
                output.uv = input.texcoord;
                output.local = input.vertex.xy;
                output.color = input.color * _Color * _RendererColor;
                return output;
            }

            #ifdef PLANET_BATTLE_DETAIL
            half SmoothBattleDisc(float2 discOffset, inout float2 paintUV)
            {
                if (_BattleDiscRadius <= 0.0)
                    return 1.0h;

                float radius = length(discOffset);
                float edgeWidth = max(fwidth(radius), 0.00001);
                float2 texels = _MainTex_TexelSize.xy * _SpriteUV.zw * 2.0;
                float insideRadius = max(0.0, _BattleDiscRadius - 1.5 * max(texels.x, texels.y));
                // Sample the painted color just inside the original alpha fringe.
                float paintScale = saturate(insideRadius / max(radius, 0.00001));
                paintUV += (paintScale - 1.0) * discOffset * (0.5 / _SpriteUV.zw);
                return saturate(0.5 + (_BattleDiscRadius - radius) / edgeWidth);
            }

            half3 SharpenPlanetSurface(float2 uv, half4 center)
            {
                float2 texelsPerPixel = fwidth(uv) * _MainTex_TexelSize.zw;
                half magnification = 1.0h - smoothstep(0.48h, 0.98h, max(texelsPerPixel.x, texelsPerPixel.y));
                float2 texel = _MainTex_TexelSize.xy;
                float2 inset = texel * 1.5;
                float2 upperUV = _SpriteUV.xy + rcp(_SpriteUV.zw) - inset;
                if (magnification <= 0.0h || center.a < 0.88h ||
                    any(uv < _SpriteUV.xy + inset) || any(uv > upperUV))
                    return center.rgb;

                half4 left = SampleSpriteTexture(uv - float2(texel.x, 0.0));
                half4 right = SampleSpriteTexture(uv + float2(texel.x, 0.0));
                half4 down = SampleSpriteTexture(uv - float2(0.0, texel.y));
                half4 up = SampleSpriteTexture(uv + float2(0.0, texel.y));

                // Preserve the silhouette and keep the result within the local colors to avoid halos.
                half coverage = min(min(left.a, right.a), min(down.a, up.a));
                half strength = magnification * smoothstep(0.88h, 1.0h, min(center.a, coverage));
                half3 average = (left.rgb + right.rgb + down.rgb + up.rgb) * 0.25h;
                half3 lower = min(center.rgb, min(min(left.rgb, right.rgb), min(down.rgb, up.rgb)));
                half3 upper = max(center.rgb, max(max(left.rgb, right.rgb), max(down.rgb, up.rgb)));
                return clamp(center.rgb + (center.rgb - average) * strength, lower, upper);
            }
            #endif

            half4 PlanetFrag(PlanetVaryings input) : SV_Target
            {
                float2 discUV = (input.uv - _SpriteUV.xy) * _SpriteUV.zw;
                float2 discOffset = discUV * 2.0 - 1.0;
                float2 paintUV = input.uv;
                half coverage = 1.0h;
                #ifdef PLANET_BATTLE_DETAIL
                coverage = SmoothBattleDisc(discOffset, paintUV);
                #endif
                half4 painted = SampleSpriteTexture(paintUV);
                half3 planetColor = painted.rgb;
                #ifdef PLANET_BATTLE_DETAIL
                planetColor = SharpenPlanetSurface(paintUV, painted);
                #endif
                half2 offset = discOffset;
                half height = sqrt(saturate(1.0h - dot(offset, offset)));
                half solarAngle = dot(half3(offset, height), _LightDirection);
                half day = smoothstep(-0.25h, 0.83h, solarAngle);
                half daySide = lerp(0.24h + height * 0.10h, 1.17h, day);
                half3 daylight = lerp(half3(0.76h, 0.83h, 0.98h), _LightTint, day);

                // Recolor the painted magma and add the separate glow only over its hot spots.
                float2 glowPosition = saturate((paintUV - _SpriteUV.xy) * _SpriteUV.zw);
                half4 glow = tex2D(_GlowTex, _GlowUV.xy + glowPosition * _GlowUV.zw);
                half emission = glow.a * glow.r * _LavaPalette.a;
                half redness = (painted.r - max(painted.g, painted.b)) / max(painted.r, 0.04h);
                half rim = pow(1.0h - height, 4.0h) * smoothstep(-0.19h, 0.74h, solarAngle);
                half3 rimGlow = _Atmosphere.rgb * (rim * _Atmosphere.a);
                half3 color;
                if (_LavaOcean > 0.5h)
                {
                    // The painted shoreline and glow mask anchor the moving heat to the ocean.
                    half ocean = max(smoothstep(0.29h, 0.62h, redness) * smoothstep(0.18h, 0.34h, painted.r),
                        saturate(emission * 5.0h));
                    half current = OceanHeatField(glowPosition * 1.37 + frac(_Time.y * float2(0.011, -0.008)));
                    half heat = saturate(0.04h + planetColor.r * 0.82h +
                        (current - 0.48h) * 0.24h + emission * 0.53h);
                    half hot = smoothstep(0.45h, 0.90h, heat);
                    half glowLight = lerp(0.51h, 0.97h, day) * lerp(0.69h, 1.0h, height) + 0.21h * hot * (1.0h - day);
                    half3 litRock = planetColor * input.color.rgb * daylight * daySide;
                    color = lerp(litRock, ColorizeLavaOcean(heat, _LavaPalette.rgb) * glowLight, ocean) + rimGlow;
                }
                else
                {
                    half lava = max(smoothstep(0.24h, 0.56h, redness) * smoothstep(0.07h, 0.23h, painted.r),
                        saturate(emission * 3.0h)) * _LavaPalette.a;
                    half3 surface = lerp(planetColor, ColorizeVolcanicLava(planetColor, _LavaPalette.rgb), lava);
                    color = surface * input.color.rgb * daylight * daySide;
                    color += rimGlow + _LavaPalette.rgb * emission * (0.39h + 0.24h * (1.0h - day));
                }

                half alpha = painted.a * coverage * input.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                alpha *= UnityGet2DClipping(input.local, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001h);
                #endif
                return half4(color * alpha, alpha);
            }
            ENDCG
        }
    }
}
