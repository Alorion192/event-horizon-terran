#ifndef EVENT_HORIZON_VOLCANIC_LAVA_COLOR_INCLUDED
#define EVENT_HORIZON_VOLCANIC_LAVA_COLOR_INCLUDED

half3 ColorizeVolcanicLava(half3 source, half3 palette)
{
    half heat = saturate(source.r * 0.91h + source.g * 0.16h);
    half highlight = smoothstep(0.35h, 0.76h, source.g) * 0.24h;
    return lerp(palette * heat, half3(1.0h, 0.86h, 0.58h) * heat, highlight);
}

#endif
