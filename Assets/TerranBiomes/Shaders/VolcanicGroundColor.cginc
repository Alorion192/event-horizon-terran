#ifndef EVENT_HORIZON_VOLCANIC_GROUND_COLOR_INCLUDED
#define EVENT_HORIZON_VOLCANIC_GROUND_COLOR_INCLUDED

half3 ShadeVolcanicRock(half3 terrain, half3 coarse, half3 fine, half3 tint, bool sulfur)
{
    const half3 luminance = half3(0.25h, 0.60h, 0.15h);
    half3 detail = lerp(coarse, fine, 0.32h);
    if (sulfur)
    {
        // Preserve the deposit colors and use the stone detail for relief.
        half grain = dot(detail, luminance);
        half shade = lerp(0.66h, 1.24h, smoothstep(0.076h, 0.29h, grain));
        return terrain * tint * shade;
    }

    half3 crust = detail * (0.40h + 3.35h * dot(terrain, luminance));
    return lerp(terrain, crust, 0.77h) * tint;
}

#endif
