Shader "EventHorizon/Volcanic Barren Surface"
{
    Properties
    {
        _MainTex ("Volcanic surface", 2D) = "black" {}
        [NoScaleOffset] _RockDetail ("Rock grain", 2D) = "gray" {}
        _RockTint ("Rock tint", Color) = (1, 1, 1, 1)
        _LavaTint ("Lava color", Color) = (0.96, 0.46, 0.22, 1)
        [HideInInspector] _VolcanicBiome ("Volcanic biome", Float) = 0
        [HideInInspector] _LavaBubbleGrid ("Bubble cells per terrain tile", Vector) = (18, 18, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.5
            #include "UnityCG.cginc"
            #include "VolcanicLavaColor.cginc"

            sampler2D _MainTex;
            sampler2D _RockDetail;
            float4 _MainTex_ST;
            half4 _RockTint;
            half4 _LavaTint;
            half _VolcanicBiome;
            float4 _LavaBubbleGrid;

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(appdata_img input)
            {
                Varyings output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = TRANSFORM_TEX(input.texcoord, _MainTex);
                return output;
            }

            half LavaCurrent(float2 uv, half2 grain)
            {
                // Move both bands in map space to keep the highlights smooth at any zoom.
                // Integer spatial frequencies and wrapped phases also preserve the atlas seam.
                float2 phase = float2(dot(uv, float2(20.0, 3.0)), dot(uv, float2(4.0, 17.0)));
                phase += grain * float2(1.45, 1.30) - frac(_Time.y * 0.125);
                half2 ripple = sin(6.2831853 * phase);
                return dot(ripple, half2(0.54h, 0.46h));
            }

            half3 RiftLavaColor(half heat)
            {
                return lerp(half3(0.54h, 0.131h, 0.044h), half3(0.99h, 0.54h, 0.19h), heat);
            }

            half3 AnimateLava(half3 lava, half current, half grain, half liquid)
            {
                half crest = smoothstep(0.04h, 0.86h, current);
                half glint = smoothstep(0.36h, 0.91h, current) * lerp(0.58h, 1.0h, smoothstep(0.09h, 0.24h, grain));
                lava *= 1.0h + liquid * lerp(-0.19h, 0.165h, crest);
                return lava + half3(0.032h, 0.154h, 0.075h) * liquid * glint;
            }

            float4 BubbleCellRandom(float2 cell)
            {
                float4 value = frac((cell.xyxy + float4(19.73, 7.61, 13.27, 24.79)) *
                    float4(0.1031, 0.1030, 0.0973, 0.1099));
                value += dot(value, value.wzxy + 33.33);
                return frac((value.xxyz + value.yzzw) * value.zywx);
            }

            void LavaBubbleMotion(float2 uv, half grain, half coarse, half molten,
                out float2 offset, out half relief, out half extraHeat)
            {
                offset = 0.0;
                relief = 0.0h;
                extraHeat = 0.0h;
                if (molten <= 0.0h)
                    return;

                float2 grid = frac(uv) * _LavaBubbleGrid.xy;
                float4 cell = BubbleCellRandom(floor(grid));
                float cycle = _Time.y * lerp(0.135, 0.23, cell.z) + cell.w;
                float age = frac(cycle) * 5.0;
                if (age >= 1.0)
                    return;

                float3 variant = frac(cell.xyz + floor(cycle) * float3(0.618034, 0.414214, 0.381966));
                float2 localOffset = frac(grid) - lerp(0.28, 0.72, variant.xy);
                half influence = molten * (1.0 - smoothstep(0.18, 0.275, length(localOffset)));
                if (influence <= 0.0h)
                    return;

                float size = lerp(0.073, 0.153, variant.z);
                float sine, cosine;
                sincos(variant.y * 6.2831853, sine, cosine);
                float2 axis = float2(cosine, sine);
                float2 shape = float2(dot(localOffset, axis), dot(localOffset, float2(-axis.y, axis.x))) / size;
                shape.y = shape.y * lerp(1.06, 1.46, variant.x) + 0.23 * shape.x * shape.x;
                shape += float2(grain - 0.17h, coarse - 0.17h) * float2(1.03, 1.46);

                float growth = lerp(0.28, 1.0, smoothstep(0.0, 0.56, age));
                float2 dome = shape / growth;
                half rising = smoothstep(0.04, 0.25, age) * (1.0 - smoothstep(0.54, 0.69, age));
                half bulge = (1.0 - smoothstep(0.19, 1.12, length(dome))) * rising;
                half crest = (1.0 - smoothstep(0.11, 1.03, length(dome + float2(0.27, 0.20)))) * rising;
                half shade = (1.0 - smoothstep(0.18, 1.05, length(dome - float2(0.30, 0.22)))) * rising;
                float2 shoulder = (dome + float2(0.31, 0.32)) * float2(0.88, 1.87);
                half glint = (1.0 - smoothstep(0.09, 0.68, length(shoulder))) * rising;
                half pocket = (1.0 - smoothstep(0.14, 0.61, length(dome - float2(0.09, 0.11)))) *
                    rising * smoothstep(0.23, 0.54, age);

                // The dome pushes the existing lava grain outward, then slumps to one side.
                float slump = smoothstep(0.54, 0.97, age);
                float2 runout = (shape - float2(0.93, 0.18) * slump) * float2(0.69, 1.24);
                half spread = smoothstep(0.55, 0.68, age) * (1.0 - smoothstep(0.68, 1.0, age));
                half spill = (1.0 - smoothstep(0.16, 1.09, length(runout))) * spread;
                half hollow = (1.0 - smoothstep(0.12, 0.78, length(shape))) *
                    smoothstep(0.56, 0.65, age) * (1.0 - smoothstep(0.71, 0.88, age));
                offset = influence * (-localOffset * (0.70h * bulge) + (localOffset * 0.29 - axis * (size * 0.62)) * spill) /
                    _LavaBubbleGrid.xy;
                relief = influence * (crest * 0.19h - shade * 0.23h - pocket * 0.18h - hollow * 0.32h);
                extraHeat = influence * (0.46h * crest + 0.28h * glint + 0.35h * spill) *
                    lerp(0.60h, 1.13h, smoothstep(0.075h, 0.25h, grain));
            }

            half OceanHeatField(float2 uv)
            {
                // Wrap the corner samples along with the terrain atlas so the current crosses its seam.
                const float2 tiling = float2(9.0, 11.0);
                float2 grid = frac(uv) * tiling;
                float2 cell = floor(grid);
                float2 blend = frac(grid);
                blend *= blend * (3.0 - 2.0 * blend);
                float2 neighbor = cell + 1.0;
                neighbor -= tiling * step(tiling, neighbor);
                float4 corners = float4(cell.x, neighbor.x, cell.x, neighbor.x) +
                    37.0 * float4(cell.yy, neighbor.yy);
                float4 values = frac(corners * 0.103107 + 0.173);
                values = frac(values * (33.33 + values) * (1.73 + values));
                return lerp(lerp(values.x, values.y, blend.x), lerp(values.z, values.w, blend.x), blend.y);
            }

            half3 ShadeLavaOcean(float2 uv, half edge, half grain, half coarse, half3 rock, half3 cooled)
            {
                const half3 luminance = half3(0.25h, 0.60h, 0.15h);
                half depth = smoothstep(0.55h, 0.92h, edge);
                half3 basin = tex2D(_RockDetail, uv * 2.0 + float2(0.63, 0.19)).rgb;
                half broadGrain = dot(basin, luminance);
                half plates = smoothstep(0.13h, 0.25h, broadGrain);
                half clumps = lerp(coarse, grain, 0.68h);
                half exposed = smoothstep(0.082h, 0.245h, clumps);
                half crust = smoothstep(0.138h, 0.277h, clumps + plates * 0.038h) * lerp(0.91h, 0.73h, depth);
                half openLava = smoothstep(0.59h, 0.75h, edge) * (1.0h - crust);
                float2 bubbleOffset;
                half bubbleRelief;
                half bubbleHeat;
                LavaBubbleMotion(uv, grain, coarse, openLava, bubbleOffset, bubbleRelief, bubbleHeat);

                // Drift broad hot pockets around the underlying relief, underneath the finer shimmer.
                float2 moltenUv = uv + bubbleOffset;
                float2 bend = (basin.rg - half2(0.19h, 0.14h)) * 0.46;
                float2 currentTravel = frac(_Time.y * float2(0.018, -0.012));
                half current = smoothstep(0.33h, 0.81h, OceanHeatField(moltenUv + bend * 0.36 + currentTravel));
                half currentHeat = openLava * (1.0h - 0.43h * crust) * lerp(-0.115h, 0.40h, current);
                half heat = saturate(0.13h + exposed * 0.46h + currentHeat + bubbleHeat);
                half3 magma = RiftLavaColor(heat) *
                    lerp(0.60h, 0.95h, exposed * 0.76h + depth * 0.24h);

                float2 drift = frac(_Time.y * float2(0.012, -0.009));
                float2 eddies = frac(_Time.y * float2(-0.019, 0.014));
                half driftGrain = dot(tex2D(_RockDetail, moltenUv * 4.0 + bend + drift + float2(0.34, 0.71)).rgb, luminance);
                half fineGrain = dot(tex2D(_RockDetail, moltenUv.yx * 9.0 - bend.yx + eddies + float2(0.46, 0.10)).rgb, luminance);
                half flicker = smoothstep(0.092h, 0.245h, lerp(driftGrain, fineGrain, 0.32h));
                half embers = smoothstep(0.146h, 0.265h, driftGrain) * smoothstep(0.10h, 0.235h, fineGrain);
                half liquid = smoothstep(0.536h, 0.70h, edge) * (1.0h - crust) * lerp(1.0h, 0.61h, plates);
                magma *= 1.0h + bubbleRelief + liquid * lerp(-0.13h, 0.16h, flicker);
                magma += half3(0.14h, 0.103h, 0.035h) * (embers * liquid);
                // Tint the existing heat ramp. The basalt and crust keep their original shading.
                half3 palette = _LavaTint.rgb / half3(0.99h, 0.46h, 0.165h);
                half hottest = smoothstep(0.64h, 0.95h, heat);
                magma *= lerp(palette, half3(1.0h, 1.0h, 1.0h), hottest * 0.26h);
                half3 raft = cooled * lerp(0.63h, 0.87h, exposed);
                half3 ocean = lerp(magma, raft, crust);

                // A short apron of cooled scoria fades into the liquid. Small hot flecks break up the contact line.
                half wash = smoothstep(0.50h, 0.525h, edge) *
                    (1.0h - smoothstep(0.541h, 0.609h, edge + (broadGrain - 0.16h) * 0.16h));
                half scoria = smoothstep(0.098h, 0.245h, lerp(clumps, broadGrain, 0.30h));
                ocean = lerp(ocean, raft * 0.88h, wash * (0.26h + 0.41h * scoria));
                half contact = smoothstep(0.501h, 0.519h, edge) * (1.0h - smoothstep(0.534h, 0.566h, edge));
                ocean += half3(0.21h, 0.105h, 0.031h) * palette * contact * flicker * (0.28h + embers * 0.72h);
                return lerp(rock, ocean, smoothstep(0.49h, 0.546h, edge));
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 surface = tex2D(_MainTex, input.uv);
                // Offset the art layers to avoid repeating the same rock pattern across each plate.
                half3 coarse = tex2D(_RockDetail, input.uv * 3.0).rgb;
                half3 fine = tex2D(_RockDetail, input.uv.yx * 7.0 + float2(0.29, 0.64)).rgb;
                const half3 luminance = half3(0.25h, 0.60h, 0.15h);
                half rockLight = dot(surface.rgb, luminance);
                half3 crust = lerp(coarse, fine, 0.32h) * (0.40h + 3.35h * rockLight);
                half3 rock = lerp(surface.rgb, crust, 0.77h) * _RockTint.rgb;

                half grain = dot(fine, luminance);
                // Bound the edge noise so the CPU placement mask also covers filtered lava banks.
                half edge = surface.a + (min(grain, 0.54h) - 0.17h) * 0.40h;
                half feather = clamp(0.5h * fwidth(edge), 0.006h, 0.055h);
                half lavaCover = smoothstep(0.5h - feather, 0.5h + feather, edge);
                half warmRim = smoothstep(0.32h, 0.54h, edge);
                rock += half3(0.059h, 0.013h, 0.003h) * warmRim;

                // Small fragments break up the warm surface between the larger plates.
                half3 cooled = rock * half3(1.09h, 0.83h, 0.70h) + half3(0.050h, 0.009h, 0.002h);
                half coarseGrain = dot(coarse, luminance);
                if (_VolcanicBiome > 0.5h && _VolcanicBiome < 1.5h)
                {
                    half3 ocean = ShadeLavaOcean(input.uv, edge, grain, coarseGrain, rock, cooled);
                    return fixed4(lerp(rock, ocean, lavaCover), 1.0h);
                }

                half solidified = step(1.5h, _VolcanicBiome);
                half clumps = lerp(coarseGrain, grain, 0.68h);
                half depth = smoothstep(0.51h, 0.87h, edge);
                half fragments = smoothstep(0.166h, 0.221h, clumps) * lerp(0.77h, 0.44h, depth);
                half3 hotEdge = lerp(rock, RiftLavaColor(0.0h), smoothstep(0.49h, 0.606h, edge));
                half3 lava = lerp(hotEdge, RiftLavaColor(1.0h), depth);
                lava *= lerp(0.82h, 1.11h, smoothstep(0.09h, 0.24h, grain));

                // Only modulate the hot interior. The bank, lava edge and cooled fragments stay fixed.
                half liquid = smoothstep(0.53h, 0.69h, edge) * (1.0h - 0.53h * fragments) * lerp(1.0h, 0.20h, solidified);
                half current = LavaCurrent(input.uv, half2(coarseGrain, grain));
                lava = AnimateLava(lava, current, grain, liquid);
                lava = lerp(ColorizeVolcanicLava(lava, _LavaTint.rgb) * lerp(1.0h, 0.64h, solidified), cooled, fragments);
                return fixed4(lerp(rock, lava, lavaCover), 1.0h);
            }
            ENDCG
        }
    }
}
