Shader "EventHorizon/Terran Procedural Background"
{
    Properties
    {
        _MainTex ("Surface", 2D) = "white" {}
        [NoScaleOffset] _SurfaceBlendMask ("Surface Blend Mask", 2D) = "black" {}
        [NoScaleOffset] _GroundTex ("Ground", 2D) = "white" {}
        [NoScaleOffset] _ForestTex ("Forest", 2D) = "white" {}
        [IntRange] _SurfaceTiling ("Surface Texture Repeats", Range(1, 8)) = 5
        _LandSaturation ("Land Saturation", Range(0, 1)) = 0.74
        _LandTint ("Land Tint", Color) = (0.84, 0.91, 0.94, 1)
        [HideInInspector] _ForestDetailStrength ("Forest Detail Strength", Range(0, 1)) = 1
        [HideInInspector] _WinterSurface ("Winter Surface", Float) = 0
        [HideInInspector] _RiverColor ("River Color", Color) = (0, 0, 0, 0)
        [HideInInspector] _IslandWaterColor ("Island Water Color", Color) = (0, 0, 0, 0)
        [HideInInspector] _IslandSandColor ("Island Sand Color", Color) = (0, 0, 0, 0)
        [HideInInspector] _SeedMeadowTint ("Seed Meadow Tint", Vector) = (1, 1, 1, 0)
        [HideInInspector] _SeedForestTint ("Seed Forest Tint", Vector) = (1, 1, 1, 0)
        [HideInInspector] _SeedStoneTint ("Seed Stone Tint", Vector) = (1, 1, 1, 0)
        [HideInInspector] [NoScaleOffset] _GroundSiteMask ("Ground Sites", 2D) = "black" {}
        [HideInInspector] _GroundSiteUV ("Ground Site World to UV", Vector) = (0, 0, 0, 0)
        [HideInInspector] _MineralSiteCount ("Mineral Sites", Float) = 0
        [HideInInspector] _RareMineralGlowStrength ("Rare Mineral Glow Strength", Range(0, 1)) = 1

        _DetailTex ("Surface Detail", 2D) = "gray" {}
        _DetailStrength ("Detail Strength", Range(0, 0.25)) = 0.0
        [HideInInspector] _ReliefStrength ("Terrain Relief", Range(0, 1)) = 0.0

        _CloudsTex ("Clouds", 2D) = "white" {}
        _CloudStrength ("Cloud Strength", Range(0, 1)) = 0.0

        _Color ("Color", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
        }

        LOD 150

        CGPROGRAM

        #pragma surface surf Lambert noforwardadd
        #pragma editor_sync_compilation
        #pragma target 2.5
        #pragma target 3.0 TERRAN_MINERAL_SITES
        #pragma multi_compile_local _ TERRAN_MINERAL_SITES

        sampler2D _MainTex;
        sampler2D _SurfaceBlendMask;
        sampler2D _GroundTex;
        sampler2D _ForestTex;
        float _SurfaceTiling;
        half _LandSaturation;
        half _ForestDetailStrength;
        half _WinterSurface;
        fixed4 _LandTint;
        fixed4 _RiverColor;
        fixed4 _IslandWaterColor;
        fixed4 _IslandSandColor;
        half4 _SeedMeadowTint;
        half4 _SeedForestTint;
        half4 _SeedStoneTint;
        sampler2D _GroundSiteMask;
        float4 _GroundSiteUV;
        sampler2D _DetailTex;
        sampler2D _CloudsTex;

        float4 _DetailTex_ST;
        float4 _CloudsTex_ST;

        fixed4 _Color;

        half _DetailStrength;
        half _ReliefStrength;
        half _CloudStrength;

        #ifdef TERRAN_MINERAL_SITES
        #include "TerranMinerals.cginc"
        #endif

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
        };

        half3 ShadeForestCanopy(float2 uv, half2 warp, half3 forestSurface, half3 groundSurface, half canopy)
        {
            // A second, slower repeat groups the small crowns into groves and leaves patches of exposed litter.
            float groveRepeat = max(1.0, floor(_SurfaceTiling * 0.55));
            half3 groves = tex2D(_ForestTex, uv * groveRepeat + warp * 0.58h + float2(0.37, 0.61)).rgb;
            half groveLight = dot(groves, half3(0.2126h, 0.7152h, 0.0722h));
            half group = smoothstep(0.20h, 0.49h, groveLight);
            half canopyGap = (1.0h - smoothstep(0.20h, 0.43h, canopy)) * smoothstep(0.29h, 0.57h, groveLight + warp.x * 0.33h);
            half3 grovesTint = lerp(half3(0.81h, 0.89h, 0.88h), half3(1.14h, 1.13h, 1.06h), group);
            half3 litter = groundSurface * half3(0.94h, 0.88h, 0.75h) * lerp(0.75h, 1.02h, group);
            return lerp(forestSurface, lerp(forestSurface * grovesTint, litter, canopyGap * 0.37h), _ForestDetailStrength);
        }

        half3 ShadeIslandCoast(float coastField, half3 land, half grain, half2 warp, half hillShade)
        {
            float shore = coastField - 0.5;
            float edge = clamp(0.5 * fwidth(shore), 0.0007, 0.020);
            half waterCover = 1.0h - smoothstep(-edge, edge, shore);

            half sandLight = 1.0h + (grain - 0.37h) * 0.60h + (warp.x - 0.5h) * 0.14h;
            half3 drySand = _IslandSandColor.rgb * sandLight * hillShade;
            half3 wetSand = drySand * half3(0.67h, 0.72h, 0.73h);
            half wetReach = lerp(0.075h, 0.145h, warp.y) + (grain - 0.37h) * 0.06h;
            half3 sand = lerp(drySand, wetSand, 1.0h - smoothstep(0.008h, wetReach, shore));
            half inland = shore + (grain - 0.37h) * 0.10h + (warp.y - 0.5h) * 0.05h;
            half3 beach = lerp(sand, land, smoothstep(0.145h, 0.322h, inland));

            half3 sea = _IslandWaterColor.rgb * half3(0.85h, 0.94h, 1.01h);
            half3 shelf = _IslandWaterColor.rgb * half3(1.17h, 1.17h, 1.13h);
            half shallows = smoothstep(-0.25h, -0.024h, shore + (warp.y - 0.5h) * 0.08h);
            half3 water = lerp(sea, shelf, shallows) * (1.0h + (warp.x - 0.5h) * 0.10h);
            half seabed = 0.28h * smoothstep(-0.105h, 0.0h, shore);
            water = lerp(water, wetSand * half3(0.76h, 0.88h, 0.96h), seabed);
            return lerp(beach, water, waterCover);
        }

        void surf(
            Input IN,
            inout SurfaceOutput o)
        {
            float2 uv =
                IN.uv_MainTex;

            half4 baseSurface = tex2D(_MainTex, uv);
            half4 blendMask = tex2D(_SurfaceBlendMask, uv);

            // A blocked nearest texel contributes at least 1/4 of a bilinear sample.
            // Start past that limit to keep both art layers off water and coast.
            half landCoverage = smoothstep(0.76h, 1.0h, blendMask.g);
            half forest = blendMask.r / max(blendMask.g, 0.76h);
            forest = smoothstep(0.12h, 0.88h, forest);

            // Both the warp and the integer art tiling repeat with the map.
            float2 warp = (blendMask.ba - 0.5h) * 0.60h;
            float2 surfaceUV = uv * max(1.0, floor(_SurfaceTiling + 0.5)) + warp;
            fixed3 groundSurface = tex2D(_GroundTex, surfaceUV).rgb;
            half3 forestSurface = tex2D(_ForestTex, surfaceUV).rgb;
            half canopy = dot(forestSurface, half3(0.2126h, 0.7152h, 0.0722h));
            if (forest > 0.01h && _ForestDetailStrength > 0.0h)
                forestSurface = ShadeForestCanopy(uv, warp, forestSurface, groundSurface, canopy);
            half3 landSurface = lerp(groundSurface, forestSurface, forest);
            half landLuma = dot(landSurface, half3(0.2126h, 0.7152h, 0.0722h));
            half landscapeLight = 1.0h + (blendMask.b - 0.5h) * 0.26h;
            if (_WinterSurface > 0.5h)
            {
                // Keep the baked winter palette and snow pattern with grain from the existing art layers.
                half winterGrain = landLuma / lerp(0.37h, 0.32h, forest);
                landSurface = baseSurface.rgb * lerp(1.0h, winterGrain, 0.73h) * landscapeLight * 0.88h;
            }
            else
            {
                landSurface = lerp(landLuma.xxx, landSurface, _LandSaturation) * _LandTint.rgb;
                // Broad dry patches warm the meadows, while the canopy keeps a cooler shade.
                half dryGround = smoothstep(0.41h, 0.67h, blendMask.a);
                half3 meadowTint = lerp(half3(1.03h, 1.02h, 0.98h), half3(1.18h, 1.10h, 0.88h), dryGround);
                half3 forestTint = half3(0.83h, 0.90h, 0.98h);
                landSurface *= lerp(meadowTint * _SeedMeadowTint.rgb, forestTint * _SeedForestTint.rgb, forest) * landscapeLight;
            }
            half grain = dot(groundSurface, half3(0.2126h, 0.7152h, 0.0722h));
            half3 sedimentTint = lerp(half3(1.0h, 1.0h, 1.0h), _SeedStoneTint.rgb, 0.58h);

            // Sample hill lighting and outcrops in map space, and the stone detail at art scale.
            half4 detail = tex2D(_DetailTex, uv * _DetailTex_ST.xy);
            half4 stones = tex2D(_DetailTex, surfaceUV * 2.0 + float2(0.23, 0.31));
            half stoneLight = stones.b / max(stones.a, 0.008h);
            half3 stone = half3(0.448h, 0.433h, 0.404h) * _SeedStoneTint.rgb * lerp(0.46h, 1.24h, stoneLight);
            half openGround = (1.0h - smoothstep(0.07h, 0.58h, forest)) * _ReliefStrength;
            // Ground grain breaks up the exposed soil. The wider stone falloff leaves grass between pebbles.
            half soilEdge = detail.g + (grain - 0.40h) * 0.60h;
            half exposedSoil = 0.68h * smoothstep(0.40h, 0.84h, soilEdge) * openGround;
            half3 stonySoil = grain * half3(1.02h, 0.96h, 0.86h) * sedimentTint;
            landSurface = lerp(landSurface, stonySoil, exposedSoil);
            half scatteredStones = smoothstep(0.11h, 0.62h, detail.g) * stones.a * openGround;
            landSurface = lerp(landSurface, stone, scatteredStones);
            half hillShade = 1.0h + (detail.r - 0.5h) * lerp(0.55h, 0.34h, forest) * _ReliefStrength;
            landSurface *= hillShade;
            // The alpha channel encodes distance to the waterline in atlas texels.
            // Ground detail adds small irregularities. The blend adapts to the pixel footprint.
            float shoreDistance = baseSurface.a - 0.5 + (grain - 0.40h) * 0.064h;
            float edgeWidth = clamp(0.5 * fwidth(shoreDistance), 0.006, 0.030);
            half riverCoverage = _RiverColor.a * (1.0h - smoothstep(-edgeWidth, edgeWidth, shoreDistance));
            half bankCoverage = _RiverColor.a * (1.0h - smoothstep(0.5625h, 0.82h, baseSurface.a));
            half dampEdge = lerp(0.045h, 0.13h, blendMask.a) + (grain - 0.4h) * 0.08h;
            half dampness = 1.0h - smoothstep(0.012h, dampEdge, shoreDistance);
            // Continue the Ground layer across the bare bank where the wet mask suppresses vegetation.
            half3 bareGround = _WinterSurface > 0.5h
                ? baseSurface.rgb * lerp(0.89h, 1.08h, saturate(grain / 0.55h))
                : lerp(grain.xxx, groundSurface, _LandSaturation) * _LandTint.rgb * _SeedMeadowTint.rgb;
            // A world-space mask keeps the prepared ground and contact shadow fixed as the map scrolls.
            float2 siteUV = (IN.worldPos.xy - _GroundSiteUV.xy) * _GroundSiteUV.zw;
            half3 groundSite = tex2D(_GroundSiteMask, siteUV).rgb;
            // Bring out grass patches in the partial clearing around the shadow.
            half fringe = smoothstep(0.08h, 0.30h, groundSite.r) *
                (1.0h - smoothstep(0.46h, 0.74h, groundSite.r)) *
                (1.0h - smoothstep(0.22h, 0.62h, groundSite.g));
            half grassGrain = groundSurface.g - groundSurface.b + (grain - 0.40h) * 0.25h;
            half grassCover = fringe * smoothstep(0.184h, 0.235h, grassGrain) * 0.69h;
            half grassGap = grassCover * groundSite.b;
            half groundWear = saturate(groundSite.r * (1.0h + (grain - 0.40h) * 0.64h) + grassGap * 0.25h);
            half3 siteSoil = lerp(bareGround, grain * half3(0.89h, 0.82h, 0.71h) * sedimentTint, 0.58h);
            landSurface = lerp(landSurface, siteSoil * lerp(1.0h, hillShade, 0.44h), groundWear);
            half3 vergeGrass = bareGround * half3(0.94h, 0.96h, 0.92h) * hillShade;
            landSurface = lerp(landSurface, vergeGrass, grassCover - grassGap);
            landSurface *= 1.0h - groundSite.g * 0.26h;
            half3 wetSoil = grain * half3(0.88h, 0.85h, 0.73h) * sedimentTint;
            half3 bankSurface = lerp(bareGround, wetSoil, dampness);
            fixed3 surface = lerp(baseSurface.rgb, landSurface, landCoverage);
            surface = lerp(surface, bankSurface, bankCoverage);

            // Reuse the periodic warp fields for color variation along the river.
            half depth = baseSurface.a + (blendMask.b - 0.5h) * 0.24h + (grain - 0.35h) * 0.10h;
            half shallows = smoothstep(0.31h, 0.51h, depth);
            half3 deepWater = _RiverColor.rgb * half3(0.83h, 0.86h, 0.87h);
            half3 shallowWater = _RiverColor.rgb * half3(1.30h, 1.08h, 0.93h);
            half waterLight = 1.0h + dot(blendMask.ba - 0.5h, half2(0.30h, 0.28h));
            waterLight += (grain - 0.35h) * lerp(0.22h, 0.56h, shallows);
            half3 riverSurface = lerp(deepWater, shallowWater, shallows) * waterLight;
            // Let the same wet sediment show through the thin shelf of water at the bank.
            half bedReach = lerp(0.038h, 0.074h, blendMask.a);
            half bedVisibility = 0.68h * smoothstep(-bedReach, 0.008h, shoreDistance);
            riverSurface = lerp(riverSurface, wetSoil, bedVisibility);
            surface = lerp(surface, riverSurface, riverCoverage);
            if (_IslandWaterColor.a > 0.0h)
                surface = ShadeIslandCoast(baseSurface.a, landSurface, grain, blendMask.ba, hillShade);

            #ifdef TERRAN_MINERAL_SITES
            half oreDry = smoothstep(0.74h, 0.97h, blendMask.g) * (1.0h - riverCoverage);
            if (_IslandWaterColor.a > 0.0h)
                oreDry *= smoothstep(0.50h, 0.56h, baseSurface.a);
            half3 oreEmission;
            surface = PaintMinerals(siteUV, surface, grain, oreDry, forest, canopy, oreEmission);
            o.Emission = oreEmission;
            #endif

            half detailValue =
                (detail.r - 0.5h) *
                2.0h;

            half detailMultiplier =
                1.0h +
                detailValue *
                _DetailStrength;

            fixed clouds =
                tex2D(
                    _CloudsTex,
                    uv * _CloudsTex_ST.xy).r;

            half cloudMultiplier =
                lerp(
                    1.0h,
                    0.85h + clouds * 0.3h,
                    _CloudStrength);

            o.Albedo =
                surface *
                detailMultiplier *
                _Color.rgb *
                cloudMultiplier;

            o.Alpha = 1.0h;
        }

        ENDCG
    }

    Fallback "Mobile/VertexLit"
}
