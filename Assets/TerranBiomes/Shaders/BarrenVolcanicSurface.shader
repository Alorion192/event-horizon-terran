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
            #include "VolcanicGroundColor.cginc"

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

            half3 ShadeLavaOcean(float2 uv, half edge, half grain, half coarse, half3 rock, half3 cooled)
            {
                const half3 luminance = half3(0.25h, 0.60h, 0.15h);
                half depth = smoothstep(0.55h, 0.92h, edge);
                half3 basin = tex2D(_RockDetail, uv * 2.0 + float2(0.63, 0.19)).rgb;
                half broadGrain = dot(basin, luminance);
                half plates = smoothstep(0.13h, 0.25h, broadGrain);
                half clumps = lerp(coarse, grain, 0.68h);
                half exposed = smoothstep(0.082h, 0.245h, clumps);
                float2 bend = (basin.rg - half2(0.19h, 0.14h)) * 0.59;
                float2 currentTravel = frac(_Time.y * float2(0.018, -0.012));
                half current = OceanHeatField(uv + bend * 0.51 + currentTravel);
                half crust = smoothstep(0.137h, 0.267h, clumps + plates * 0.029h + (0.49h - current) * 0.10h) *
                    lerp(0.91h, 0.75h, depth);
                half openLava = smoothstep(0.59h, 0.75h, edge) * (1.0h - crust);
                float2 bubbleOffset;
                half bubbleRelief;
                half bubbleHeat;
                LavaBubbleMotion(uv, grain, coarse, openLava, bubbleOffset, bubbleRelief, bubbleHeat);

                // Finer eddies break up the broad current and carry the glow around cooling fragments.
                float2 moltenUv = uv + bubbleOffset;
                float2 drift = frac(_Time.y * float2(0.012, -0.009));
                float2 eddies = frac(_Time.y * float2(-0.019, 0.014));
                half swirl = OceanHeatField(moltenUv.yx * 2.0 - bend.yx * 0.48 + eddies + float2(0.23, 0.71));
                half flowHeat = lerp(current, swirl, 0.29h);
                half hotCurrent = smoothstep(0.39h, 0.76h, flowHeat);
                half driftGrain = dot(tex2D(_RockDetail, moltenUv * 4.0 + bend + drift + float2(0.34, 0.71)).rgb, luminance);
                half fineGrain = dot(tex2D(_RockDetail, moltenUv.yx * 9.0 - bend.yx + eddies + float2(0.46, 0.10)).rgb, luminance);
                half flicker = smoothstep(0.092h, 0.245h, lerp(driftGrain, fineGrain, 0.32h));
                half embers = smoothstep(0.146h, 0.265h, driftGrain) * smoothstep(0.10h, 0.235h, fineGrain);
                half folds = (1.0h - smoothstep(0.009h, 0.044h, abs(flowHeat - 0.64h + (driftGrain - 0.17h) * 0.20h))) *
                    smoothstep(0.30h, 0.72h, swirl);
                half bank = smoothstep(0.504h, 0.542h, edge) * (1.0h - smoothstep(0.558h, 0.648h, edge));
                // Folds and bubbles are hotter than the body of the current.
                half heat = saturate(0.105h + 0.085h * depth + 0.195h * exposed + 0.34h * hotCurrent +
                    openLava * (0.14h * embers + 0.38h * folds) + 0.14h * bank * flicker + bubbleHeat);
                half3 magma = ColorizeLavaOcean(heat, _LavaTint.rgb);
                half intensity = 1.0h + bubbleRelief + openLava * lerp(-0.12h, 0.085h, flicker);
                magma *= min(intensity, rcp(magma.r));
                half3 raft = cooled * half3(0.74h, 0.68h, 0.63h) + half3(0.046h, 0.008h, 0.004h) * hotCurrent;
                half3 ocean = lerp(magma, raft, crust);

                // A short apron of cooled scoria fades into the liquid. Small hot flecks break up the contact line.
                half wash = smoothstep(0.50h, 0.525h, edge) *
                    (1.0h - smoothstep(0.541h, 0.609h, edge + (broadGrain - 0.16h) * 0.16h));
                half scoria = smoothstep(0.098h, 0.245h, lerp(clumps, broadGrain, 0.30h));
                ocean = lerp(ocean, raft * 0.88h, wash * (0.26h + 0.41h * scoria));
                half contact = smoothstep(0.501h, 0.519h, edge) * (1.0h - smoothstep(0.534h, 0.566h, edge));
                ocean += half3(0.23h, 0.061h, 0.016h) * contact * flicker * (0.28h + embers * 0.72h);
                return lerp(rock, ocean, smoothstep(0.49h, 0.546h, edge));
            }

            half3 ShadeSulfurFields(float2 uv, half edge, half grain, half3 rock)
            {
                const half3 luminance = half3(0.25h, 0.60h, 0.15h);
                half vent = smoothstep(0.467h, 0.535h, edge);
                rock = lerp(rock, half3(0.062h, 0.066h, 0.069h) * (0.78h + grain), vent);

                // Drift layered vapor downwind from the same fractures that anchor the vent mouths.
                half wisps = dot(tex2D(_RockDetail, uv * 6.0 + frac(_Time.y * float2(-0.027, 0.019))).rgb, luminance);
                float2 wind = float2(0.014, -0.021) * (0.61 + 2.4 * wisps);
                float2 eddies = (wisps - 0.18h) * float2(0.020, 0.013);
                half nearGas = smoothstep(0.415h, 0.523h, tex2D(_MainTex, uv - wind * 0.37 + eddies).a);
                half farGas = smoothstep(0.423h, 0.551h, tex2D(_MainTex, uv - wind + eddies * 1.3).a);
                half turbulence = lerp(0.48h, 1.0h, smoothstep(0.086h, 0.26h, wisps));
                half vapor = (nearGas * 0.46h + farGas * 0.25h + vent * 0.16h) * turbulence;
                return lerp(rock, half3(0.66h, 0.66h, 0.56h), vapor);
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                fixed4 surface = tex2D(_MainTex, input.uv);
                // Offset the art layers to avoid repeating the same rock pattern across each plate.
                half3 coarse = tex2D(_RockDetail, input.uv * 3.0).rgb;
                half3 fine = tex2D(_RockDetail, input.uv.yx * 7.0 + float2(0.29, 0.64)).rgb;
                const half3 luminance = half3(0.25h, 0.60h, 0.15h);
                bool sulfur = _VolcanicBiome > 2.5h;
                half3 rock = ShadeVolcanicRock(surface.rgb, coarse, fine, _RockTint.rgb, sulfur);

                half grain = dot(fine, luminance);
                // Bound the edge noise so the CPU placement mask also covers filtered lava banks.
                half edge = surface.a + (min(grain, 0.54h) - 0.17h) * 0.40h;
                if (sulfur)
                    return fixed4(ShadeSulfurFields(input.uv, edge, grain, rock), 1.0h);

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
