Shader "EventHorizon/Volcanic Magma Crystal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Painted crystal", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [MaterialToggle] PixelSnap ("Pixel Snap", Float) = 0
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        [HideInInspector] _TerrainMap ("Volcanic surface", 2D) = "black" {}
        [HideInInspector] _RockDetail ("Rock grain", 2D) = "gray" {}
        [HideInInspector] _RockTint ("Rock tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _TerrainUV ("World to volcanic UV", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "False" "DisableBatching" = "True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex CrystalVertex
            #pragma fragment CrystalFragment
            #pragma target 2.5
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            sampler2D _TerrainMap;
            sampler2D _RockDetail;
            half4 _RockTint;
            float4 _TerrainUV;

            struct CrystalVaryings
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR0;
                float2 paintUV : TEXCOORD0;
                float2 terrainUV : TEXCOORD1;
                half2 light : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CrystalVaryings CrystalVertex(appdata_t vertex)
            {
                v2f sprite = SpriteVert(vertex);
                CrystalVaryings output;
                UNITY_INITIALIZE_OUTPUT(CrystalVaryings, output);
                UNITY_TRANSFER_VERTEX_OUTPUT_STEREO(sprite, output);
                output.vertex = sprite.vertex;
                output.color = sprite.color;
                // The prefab expands this quad by the same ratio to leave room for the ground apron.
                output.paintUV = (sprite.texcoord - 0.5) * float2(1.18, 1.28) + 0.5;
                float2 world = mul(unity_ObjectToWorld, UnityFlipSprite(vertex.vertex.xyz, _Flip)).xy;
                output.terrainUV = world * _TerrainUV.xy + _TerrainUV.zw;
                half2 axis = normalize(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)).xy);
                half2 sunlight = half2(-0.55h, 0.83h);
                output.light = half2(dot(sunlight, axis), dot(sunlight, half2(-axis.y, axis.x)));
                return output;
            }

            half2 BasaltChip(float2 uv, float2 center, float2 size, half2 axis, half grain, half2 light)
            {
                float2 offset = uv - center;
                half2 across = half2(-axis.y, axis.x);
                float2 facet = float2(dot(offset, axis), dot(offset, across)) / size;
                float2 edges = abs(facet);
                float edge = max(edges.x + 0.49 * edges.y, edges.y + 0.18 * edges.x) + 0.37 * (grain - 0.17);
                half cover = 1.0h - smoothstep(0.82h, 1.06h, edge);
                half face = dot(facet, half2(-0.31h, 0.55h));
                half lightSide = dot(light, across) * 0.25h;
                half shade = lerp(0.26h, 0.98h, smoothstep(-0.34h, 0.21h, face + lightSide + grain * 0.69h));
                return half2(cover, cover * shade);
            }

            half RootFracture(float2 uv, float2 start, float2 end, float phase, half grain)
            {
                float2 lengthwise = end - start;
                float2 offset = uv - start;
                float along = dot(offset, lengthwise) / dot(lengthwise, lengthwise);
                float2 across = normalize(float2(-lengthwise.y, lengthwise.x));
                float kink = sin(along * 14.0 + phase) * 0.012 + sin(along * 27.0 + phase) * 0.006 + (grain - 0.20) * 0.055;
                float distance = abs(dot(offset, across) - kink);
                float width = lerp(0.014, 0.005, saturate(along));
                half taper = smoothstep(-0.035h, 0.06h, along) * (1.0h - smoothstep(0.52h, 1.0h, along));
                return (1.0h - smoothstep(width * 0.28, width, distance)) * taper;
            }

            half4 CrystalFragment(CrystalVaryings input) : SV_Target
            {
                float2 uv = input.paintUV;
                half4 paint = SampleSpriteTexture(uv);
                paint.a *= step(0.0, min(uv.x, uv.y)) * step(max(uv.x, uv.y), 1.0);
                // The red and copper in the painting mark the internal melt, including the narrow fractures.
                half ember = smoothstep(0.096h, 0.34h, paint.r - paint.g)
                    * smoothstep(0.18h, 0.43h, paint.r - paint.b)
                    * smoothstep(0.27h, 0.60h, paint.r);
                half core = smoothstep(0.28h, 0.68h, paint.g) * ember;
                half wave = 0.5h + 0.5h * sin(_Time.y * 1.68 - uv.y * 1.43);
                half pulse = smoothstep(0.03h, 0.95h, wave);

                half3 rock = paint.rgb * half3(0.89h, 0.86h, 0.85h);
                rock *= 1.0h - ember * (1.0h - pulse) * 0.44h;
                rock += (half3(0.235h, 0.146h, 0.038h) * ember + half3(0.061h, 0.157h, 0.071h) * core)
                    * pulse;

                float2 foot = uv - float2(0.47, 0.124);
                float2 falloff = (foot + input.light * float2(0.052, 0.044)) / float2(0.35, 0.18);
                half wideShadow = 1.0h - smoothstep(0.18h, 1.0h, dot(falloff, falloff));
                if (_TerrainUV.x <= 0.0)
                {
                    half2 ground = (uv - half2(0.51h, 0.12h)) / half2(0.30h, 0.115h);
                    half shadow = (1.0h - smoothstep(0.13h, 1.0h, dot(ground, ground))) * 0.42h * (1.0h - paint.a);
                    return half4(rock * input.color.rgb * paint.a + half3(0.022h, 0.017h, 0.016h) * shadow, paint.a + shadow)
                        * input.color.a;
                }

                half4 ground = tex2D(_TerrainMap, input.terrainUV);
                half3 coarse = tex2D(_RockDetail, input.terrainUV * 3.0).rgb;
                half3 fine = tex2D(_RockDetail, input.terrainUV.yx * 7.0 + float2(0.29, 0.64)).rgb;
                const half3 luminance = half3(0.25h, 0.60h, 0.15h);
                half grain = dot(fine, luminance);
                half magma = ground.a + (min(grain, 0.54h) - 0.17h) * 0.40h;
                half dry = 1.0h - smoothstep(0.37h, 0.445h, magma);
                half3 crust = lerp(coarse, fine, 0.32h) * (0.40h + 3.35h * dot(ground.rgb, luminance));
                half3 basalt = lerp(ground.rgb, crust, 0.77h) * _RockTint.rgb;

                // Lower the painted foot below a broken line of native basalt.
                half crushed = smoothstep(0.09h, 0.43h, grain);
                half burialLine = 0.122h + 0.023h * sin(uv.x * 23.0 + 1.4) + (crushed - 0.5h) * 0.068h;
                half submerged = (1.0h - smoothstep(burialLine - 0.032h, burialLine + 0.047h, uv.y)) * dry;
                half dustyFoot = (1.0h - smoothstep(0.10h, 0.31h, uv.y)) * dry * (1.0h - ember * 0.72h);
                rock = lerp(rock, basalt * (0.95h + crushed * 0.36h), dustyFoot * 0.62h);
                half alpha = paint.a * (1.0h - submerged);

                float2 contact = (foot + float2(0.015, 0.010)) / float2(0.27, 0.11);
                half tightShadow = (1.0h - smoothstep(0.30h, 1.0h, dot(contact, contact)));
                half fractures = RootFracture(uv, float2(0.474, 0.105), float2(0.594, -0.104), 0.7, grain);
                fractures += RootFracture(uv, float2(0.473, 0.081), float2(0.257, -0.038), 2.7, grain) * 0.65h;
                fractures += RootFracture(uv, float2(0.581, 0.099), float2(0.806, 0.146), 4.3, grain) * 0.47h;
                half shadow = saturate(wideShadow * 0.26h + tightShadow * 0.52h + fractures * 0.54h) * dry * (1.0h - alpha);
                half4 layer = half4(rock * input.color.rgb * alpha + basalt * 0.23h * shadow, alpha + shadow);

                // A few uneven chips cross the silhouette nearest the viewer and share the ground texture.
                half2 chips = BasaltChip(uv, float2(0.342, 0.123), float2(0.068, 0.040), half2(0.82h, -0.57h), grain, input.light);
                chips += BasaltChip(uv, float2(0.410, 0.070), float2(0.067, 0.041), half2(0.91h, 0.41h), grain, input.light);
                chips += BasaltChip(uv, float2(0.527, 0.109), float2(0.076, 0.043), half2(0.96h, -0.27h), grain, input.light);
                chips += BasaltChip(uv, float2(0.611, 0.142), float2(0.061, 0.033), half2(0.71h, 0.70h), grain, input.light) * 0.84h;
                chips += BasaltChip(uv, float2(0.275, 0.038), float2(0.031, 0.021), half2(0.94h, 0.34h), grain, input.light) * 0.74h;
                chips += BasaltChip(uv, float2(0.662, 0.069), float2(0.036, 0.019), half2(0.97h, -0.23h), grain, input.light) * 0.81h;
                half chipAlpha = saturate(chips.x) * dry * (0.78h + 0.15h * crushed);
                half chipLight = chips.y / max(chips.x, 0.001h);
                half3 chipColor = basalt * (0.66h + chipLight * 0.65h) +
                    half3(0.041h, 0.025h, 0.016h) * chipLight * (0.81h + crushed * 0.32h);
                return (layer * (1.0h - chipAlpha) + half4(chipColor, 1.0h) * chipAlpha) * input.color.a;
            }
            ENDCG
        }
    }
}
