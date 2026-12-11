#ifndef TERRAN_RARE_MINERALS_INCLUDED
#define TERRAN_RARE_MINERALS_INCLUDED

float OreSegment(float2 p, float2 a, float2 b)
{
    float2 segment = b - a;
    float t = saturate(dot(p - a, segment) / dot(segment, segment));
    return length(p - a - segment * t);
}

half3 OreVein(float2 p, half3 surface, half3 shale, half3 ore, half coarse, half speckle, half snow, out half glow)
{
    float2 a = float2(-0.88, 0.41);
    float2 b = float2(-0.53, 0.26);
    float2 c = float2(-0.29, 0.32);
    float2 d = float2(-0.07, 0.02);
    float2 e = float2(0.27, -0.07);
    float2 f = float2(0.51, -0.37);
    float2 g = float2(0.85, -0.49);
    float main = min(min(OreSegment(p, a, b), OreSegment(p, b, c)),
        min(min(OreSegment(p, c, d), OreSegment(p, d, e)), min(OreSegment(p, e, f), OreSegment(p, f, g))));
    float branches = min(min(OreSegment(p, d, float2(-0.24, -0.37)), OreSegment(p, e, float2(0.50, 0.15))),
        min(OreSegment(p, float2(0.50, 0.15), float2(0.77, 0.25)), OreSegment(p, c, float2(-0.19, 0.57))));
    half taper = 1.0h - smoothstep(0.60h, 1.0h, abs(p.x));
    half exposure = (1.0h - smoothstep(0.045h, 0.29h, min(main, branches + 0.09) + (coarse - 0.40h) * 0.13h)) * (0.28h + taper * 0.65h);
    half inset = (1.0h - smoothstep(0.016h, 0.078h, min(main, branches + 0.034))) * taper;
    half intervals = smoothstep(0.25h, 0.58h, coarse * 0.65h + speckle * 0.35h);
    half width = (0.034h + coarse * 0.038h) * taper;
    float seam = min(main, branches + 0.024);
    half mineral = (1.0h - smoothstep(width * 0.22h, width + 0.015h, seam)) * intervals;
    half rim = (1.0h - smoothstep(width, width + 0.052h, seam)) * intervals * taper;
    glow = mineral * 0.84h + rim * 0.16h;
    half3 weathered = lerp(shale * (0.72h + speckle * 0.40h), surface * 0.94h, snow * 0.30h);
    half3 ground = lerp(surface, weathered, exposure * 0.71h);
    ground *= 1.0h - inset * 0.42h;
    return lerp(ground, ore * (0.71h + speckle * 0.36h), mineral * 0.91h);
}

half4 OreChip(float2 p, float2 center, float2 size, float angle, half roughness, half richness)
{
    float sine, cosine;
    sincos(angle, sine, cosine);
    float2 relative = p - center;
    float2 chip = float2(dot(relative, float2(cosine, sine)), dot(relative, float2(-sine, cosine))) / size;
    float2 sides = abs(chip);
    half edge = max(sides.x + 0.34h * sides.y, sides.y + 0.29h * sides.x) + 0.27h * (roughness - 0.48h);
    half cover = 1.0h - smoothstep(0.64h, 1.02h, edge);
    half shade = 0.45h + smoothstep(-0.52h, 0.49h, dot(chip, half2(-0.22h, 0.52h))) * 0.52h;
    half seam = abs(chip.y + 0.47h * chip.x + (roughness - 0.5h) * 0.33h);
    half exposed = (1.0h - smoothstep(0.13h, 0.41h, seam)) * richness;
    half rim = (1.0h - smoothstep(0.24h, 0.58h, seam)) * richness;
    return half4(cover, cover * shade, cover * exposed, cover * rim);
}

half3 OreScatter(float2 p, half3 surface, half3 shale, half3 ore, half coarse, half speckle, half snow, out half glow)
{
    half4 chips = OreChip(p, float2(-0.34, 0.31), float2(0.29, 0.18), -0.25, speckle, 0.88h);
    chips += OreChip(p, float2(0.16, 0.23), float2(0.32, 0.20), 0.56, speckle, 0.87h);
    chips += OreChip(p, float2(-0.08, -0.12), float2(0.25, 0.18), 0.08, speckle, 0.98h);
    chips += OreChip(p, float2(0.42, -0.14), float2(0.25, 0.18), -0.50, speckle, 0.79h);
    chips += OreChip(p, float2(-0.47, -0.18), float2(0.17, 0.105), 0.47, speckle, 0.52h);
    chips += OreChip(p, float2(0.17, -0.40), float2(0.18, 0.10), 0.63, speckle, 0.61h);
    chips += OreChip(p, float2(-0.69, 0.07), float2(0.098, 0.064), -0.18, speckle, 0.34h);
    chips += OreChip(p, float2(0.59, 0.21), float2(0.11, 0.073), 0.72, speckle, 0.50h);
    chips += OreChip(p, float2(0.65, -0.33), float2(0.089, 0.059), 0.18, speckle, 0.44h);
    chips += OreChip(p, float2(-0.41, -0.40), float2(0.081, 0.054), -0.72, speckle, 0.34h);
    chips += OreChip(p, float2(-0.17, 0.52), float2(0.10, 0.054), 0.48, speckle, 0.24h);
    half cover = saturate(chips.x);
    half face = chips.y / max(chips.x, 0.001h);
    half flecks = chips.z / max(chips.x, 0.001h);
    glow = saturate(chips.z * 0.88h + chips.w * 0.12h);
    half beds = (1.0h - smoothstep(0.29h, 0.85h, length(p * float2(0.95, 1.25)))) * smoothstep(0.34h, 0.63h, coarse) * 0.22h;
    half3 ground = lerp(surface, shale * 0.83h, beds * (1.0h - snow * 0.46h));
    half contact = smoothstep(0.06h, 0.39h, cover) * (1.0h - smoothstep(0.51h, 0.88h, cover));
    ground *= 1.0h - contact * 0.13h;
    half3 stone = shale * (0.55h + face * 0.57h + speckle * 0.24h);
    stone = lerp(stone, surface * 1.12h, snow * smoothstep(0.62h, 0.98h, face) * 0.56h);
    stone = lerp(stone, ore * (0.67h + face * 0.36h + speckle * 0.17h), flecks * 0.96h);
    return lerp(ground, stone, cover * (0.76h + speckle * 0.24h));
}

half3 OreShelf(float2 p, half3 surface, half3 shale, half3 ore, half coarse, half speckle, half snow, out half glow)
{
    half width = 1.0h - smoothstep(0.43h, 0.91h, abs(p.x + 0.09));
    half shoulder = 1.0h - smoothstep(0.26h, 0.79h, abs(p.x - 0.18));
    half edge = p.y * 1.25 + 0.16 * p.x + (OreNoise(float2(p.x * 3.1, 0.73)) - 0.5h) * 0.22h + (coarse - 0.45h) * 0.088h;
    half upper = width * (1.0h - smoothstep(0.08h, 0.25h, abs(edge - 0.11h)));
    half lower = shoulder * (1.0h - smoothstep(0.051h, 0.19h, abs(edge + 0.14h)));
    half exposure = saturate(upper + lower * 0.74h) * (0.66h + speckle * 0.34h);
    half stepLight = smoothstep(0.035h, 0.16h, edge) + smoothstep(-0.205h, -0.084h, edge) * 0.55h;
    half3 stone = shale * (0.68h + stepLight * 0.29h + speckle * 0.26h);
    half ledgeFrost = snow * upper * smoothstep(0.34h, 0.66h, speckle * 0.68h + stepLight * 0.28h);
    stone = lerp(stone, surface * 1.19h, ledgeFrost * 0.72h);
    half ledge1 = abs(edge - 0.022h);
    half ledge2 = abs(edge + 0.156h);
    half interval1 = smoothstep(0.31h, 0.67h, coarse) * width;
    half interval2 = smoothstep(0.33h, 0.70h, speckle) * shoulder * 0.85h;
    half seams = saturate((1.0h - smoothstep(0.017h, 0.070h, ledge1)) * interval1 +
        (1.0h - smoothstep(0.014h, 0.050h, ledge2)) * interval2);
    half rim = saturate((1.0h - smoothstep(0.040h, 0.095h, ledge1)) * interval1 +
        (1.0h - smoothstep(0.029h, 0.078h, ledge2)) * interval2);
    glow = (seams * 0.86h + rim * 0.14h) * exposure;
    stone = lerp(stone, ore * (0.80h + speckle * 0.34h), seams);
    half contact = shoulder * (1.0h - smoothstep(0.034h, 0.18h, abs(edge + 0.25h))) * (0.45h + coarse * 0.49h);
    return lerp(surface * (1.0h - contact * 0.30h), stone, exposure);
}

half3 PaintRareMinerals(float2 p, half3 surface, half coarse, half speckle, half snow,
    half woodland, half canopy, half dry, float style, float seed, out half3 emission)
{
    half localLight = dot(surface, half3(0.2126h, 0.7152h, 0.0722h));
    half3 shale = lerp(half3(0.33h, 0.32h, 0.30h), surface, 0.40h + snow * 0.21h);
    half moss = smoothstep(0.33h, 0.69h, coarse * 0.57h + speckle * 0.43h) * woodland;
    half3 mossyStone = lerp(surface * half3(1.05h, 1.06h, 0.83h), half3(0.29h, 0.33h, 0.24h), 0.36h);
    shale = lerp(shale, mossyStone, moss * 0.65h);
    half3 ore = half3(0.51h, 0.62h, 0.60h) * lerp(0.82h, 1.12h, saturate(localLight * 1.9h));
    ore = lerp(ore, ore * half3(0.96h, 0.98h, 0.87h), woodland * 0.44h);
    half3 result;
    half veinGlow;
    if (style < 1.5)
        result = OreVein(p, surface, shale, ore, coarse, speckle, snow, veinGlow);
    else if (style < 2.5)
        result = OreScatter(p, surface, shale, ore, coarse, speckle, snow, veinGlow);
    else
        result = OreShelf(p, surface, shale, ore, coarse, speckle, snow, veinGlow);

    // A few patches of the actual canopy cover the edges. The ore remains exposed at the center.
    half verge = smoothstep(0.17h, 0.92h, length(p * float2(1.0, 1.17)));
    half leafPatches = smoothstep(0.31h, 0.55h, canopy + (coarse - 0.44h) * 0.26h + (speckle - 0.48h) * 0.22h);
    half overgrowth = woodland * leafPatches * (0.09h + verge * 0.72h);
    half visibility = dry * (1.0h - overgrowth);
    half3 glowColor = lerp(half3(0.055h, 0.165h, 0.142h), half3(0.081h, 0.226h, 0.196h), snow);
    // A four-second pulse with a stable phase per site. The mineral shapes and surface color stay still.
    float phase = frac(seed * 0.61803399) * 6.2831853;
    half pulse = 0.95h + 0.13h * sin(_Time.y * 1.5707963 + phase);
    emission = glowColor * (_RareMineralGlowStrength * veinGlow * visibility * pulse);
    return lerp(surface, result, visibility);
}

#endif
