#ifndef TERRAN_MINERALS_INCLUDED
#define TERRAN_MINERALS_INCLUDED

// TerranMineralSite.MaxCount. Alpha of the ground mask indexes these arrays.
float4 _MineralSites[32];
float4 _MineralStyles[32];
float4 _GroundSiteMask_TexelSize;
float _MineralSiteCount;
half _RareMineralGlowStrength;

float OreHash(float2 p)
{
    p = frac(p * float2(0.1031, 0.11369));
    p += dot(p, p.yx + 19.19);
    return frac(p.x * p.y);
}

half OreNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(OreHash(cell), OreHash(cell + float2(1, 0)), f.x),
        lerp(OreHash(cell + float2(0, 1)), OreHash(cell + 1.0), f.x), f.y);
}

#include "TerranRareMinerals.cginc"

float OutcropEdge(float2 q)
{
    return max(max(abs(q.x + q.y * 0.13) + abs(q.y) * 0.25, abs(q.y + q.x * 0.11) + abs(q.x) * 0.22),
        max(dot(q, float2(0.66, 0.81)), dot(q, float2(-0.74, -0.72))));
}

half3 PaintOutcropSlab(float2 q, float2 light, half3 ground, half3 rock, half3 ore,
    half coarse, half grit, half snow, half richness)
{
    half roughness = (coarse - 0.5h) * 0.29h + (grit - 0.5h) * 0.13h;
    float edge = OutcropEdge(q) + roughness;
    half cover = 1.0h - smoothstep(0.95, 1.04, edge);
    half contact = 1.0h - smoothstep(0.84, 1.23, OutcropEdge(q + light * 0.20) + roughness);
    half facing = smoothstep(-0.75h, 0.62h, dot(q, light));
    half face = 1.0h - smoothstep(0.77, 1.02, edge - facing * 0.13h);
    half strata = smoothstep(-0.14, 0.12, q.y - q.x * 0.17 + roughness);
    half3 side = rock * (0.50h + grit * 0.21h + facing * 0.25h);
    half3 stone = rock * (0.76h + strata * 0.18h + facing * 0.23h + grit * 0.35h);
    stone = lerp(side, stone, face);

    // Broken bands of exposed ore follow the strata across the flatter faces.
    float trace = q.y + q.x * 0.26 + abs(q.x + 0.16) * 0.22 + roughness * 1.34;
    float bandWidth = 0.085 + coarse * 0.21;
    half band = (1.0h - smoothstep(bandWidth * 0.48, bandWidth + 0.115, abs(trace - 0.10))) *
        smoothstep(0.26h, 0.56h, coarse * 0.54h + grit * 0.46h);
    half seam = (1.0h - smoothstep(0.064, 0.214, abs(trace + 0.44 + (coarse - 0.5h) * 0.21h))) *
        smoothstep(0.35h, 0.63h, grit);
    half exposed = saturate(band + seam * 0.58h) * richness * face;
    half3 mineral = ore * (0.68h + grit * 0.47h + facing * 0.09h);
    stone = lerp(stone, mineral, exposed);

    half ledge = snow * smoothstep(0.49h, 0.81h, edge) * facing *
        smoothstep(0.37h, 0.67h, grit * 0.58h + coarse * 0.42h) * (1.0h - exposed);
    stone = lerp(stone, half3(0.70h, 0.74h, 0.74h) * (0.86h + grit * 0.19h), ledge * 0.82h);
    return lerp(ground * (1.0h - contact * 0.31h), stone, cover);
}

half3 PaintMineralOutcrop(float2 p, float2 light, float2 seed, half3 surface, half coarse, half grit,
    half snow, half woodland, half canopy)
{
    float spread = lerp(0.86, 1.14, frac(seed.x));
    p.x *= spread;
    p.y += p.x * (frac(seed.y * 0.37) - 0.5) * 0.35;
    half3 rock = lerp(half3(0.34h, 0.34h, 0.32h), surface * 1.13h, (0.26h + woodland * 0.27h) * (1.0h - snow * 0.72h));
    half3 ore = lerp(half3(0.79h, 0.64h, 0.40h), half3(0.83h, 0.72h, 0.47h), snow);
    half soil = (1.0h - smoothstep(0.42h, 1.00h, length((p + float2(0.025, 0.08)) * float2(1.0, 1.38)) +
        (coarse - 0.5h) * 0.32h)) * (0.32h + grit * 0.25h);
    half3 ground = lerp(surface, rock * (0.80h + grit * 0.32h), soil * (1.0h - snow * 0.47h));

    half4 chips = OreChip(p, float2(-0.70, -0.26), float2(0.13, 0.079), -0.24, grit, 0.68h);
    chips += OreChip(p, float2(-0.45, -0.46), float2(0.12, 0.078), 0.44, grit, 0.56h);
    chips += OreChip(p, float2(0.62, -0.45), float2(0.12, 0.083), 0.37, grit, 0.67h);
    chips += OreChip(p, float2(0.78, -0.15), float2(0.105, 0.060), -0.59, grit, 0.50h);
    chips += OreChip(p, float2(0.32, 0.50), float2(0.115, 0.081), -0.16, grit, 0.64h);
    half2 chipFace = chips.yz / max(chips.x, 0.001h);
    half3 chipColor = lerp(rock * (0.39h + chipFace.x * 0.61h), ore * 0.81h, chipFace.y * 0.79h);
    ground = lerp(ground, chipColor, saturate(chips.x));

    float offset = frac(seed.x * 1.37) - 0.5;
    float2 ledge = (p - float2(0.49, 0.18 + offset * 0.25)) / float2(0.28 + offset * 0.10, 0.20);
    float2 back = (p - float2(-0.18, 0.12)) / float2(0.66, 0.38 + offset * 0.12);
    float2 front = (p - float2(0.11, -0.25 - frac(seed.y) * 0.08)) / float2(0.55, 0.24);
    front.y -= front.x * offset * 0.50;
    ground = PaintOutcropSlab(ledge, light, ground, rock, ore, coarse, grit, snow, 0.79h);
    ground = PaintOutcropSlab(back, light, ground, rock, ore, coarse, grit, snow, 1.0h);
    ground = PaintOutcropSlab(front, light, ground, rock, ore, coarse, grit, snow, 0.94h);

    half fringe = smoothstep(0.32h, 0.94h, length(p * float2(1.0, 1.28)));
    half growth = woodland * fringe * smoothstep(0.31h, 0.59h, canopy + (coarse - 0.5h) * 0.31h);
    return lerp(ground, surface, growth * 0.60h);
}

half3 PaintMinerals(float2 siteUV, half3 surface, half grain, half dry, half forest, half canopy, out half3 emission)
{
    emission = 0.0h;
    if (dry < 0.04h)
        return surface;

    // Sample alpha at a texel center so the ID cannot blend with nearby sites.
    float2 indexUV = (floor(frac(siteUV) * _GroundSiteMask_TexelSize.zw) + 0.5) * _GroundSiteMask_TexelSize.xy;
    int index = (int)floor(tex2D(_GroundSiteMask, indexUV).a * 255.0 + 0.5) - 1;
    if (index < 0 || index >= (int)_MineralSiteCount)
        return surface;

    float4 site = _MineralSites[index];
    float4 style = _MineralStyles[index];
    float2 wrapped = frac(siteUV - site.xy + 0.5) - 0.5;
    float2 offset = wrapped * site.z / _GroundSiteUV.zw;
    if (max(abs(offset.x), abs(offset.y)) > 1.23)
        return surface;

    float2 axis = style.xy;
    float2 across = float2(-axis.y, axis.x);
    float2 p = float2(dot(offset, axis), dot(offset, across));
    float2 seed = frac(site.w * float2(0.137, 0.291)) * 37.0;
    half coarse = OreNoise(p * 7.5 + seed);
    half speckle = saturate(OreNoise(p * 38.0 + seed.yx) * 0.48h + grain * 1.20h);
    p += (float2(coarse, OreNoise(p.yx * 9.1 + seed)) - 0.5) * 0.068;

    half snow = smoothstep(0.08h, 0.81h, style.w);
    half woodland = smoothstep(0.21h, 0.79h, forest) * (1.0h - snow * 0.54h);
    if (style.z < 0.5)
    {
        float2 sun = float2(-0.61, 0.79);
        float2 light = float2(dot(sun, axis), dot(sun, across));
        half grit = lerp(speckle, OreNoise(p * 83.0 + seed.yx * 2.71), 0.34h);
        half3 outcrop = PaintMineralOutcrop(p, light, seed, surface, coarse, grit, snow, woodland, canopy);
        return lerp(surface, outcrop, dry);
    }

    return PaintRareMinerals(p, surface, coarse, speckle, snow, woodland, canopy, dry, style.z, site.w, emission);
}

#endif
