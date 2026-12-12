#ifndef EVENT_HORIZON_VOLCANIC_LAVA_COLOR_INCLUDED
#define EVENT_HORIZON_VOLCANIC_LAVA_COLOR_INCLUDED

half3 ColorizeVolcanicLava(half3 source, half3 palette)
{
    half heat = saturate(source.r * 0.91h + source.g * 0.16h);
    half highlight = smoothstep(0.35h, 0.76h, source.g) * 0.24h;
    return lerp(palette * heat, half3(1.0h, 0.86h, 0.58h) * heat, highlight);
}

half3 ColorizeLavaOcean(half heat, half3 palette)
{
    half glow = smoothstep(0.08h, 0.74h, heat);
    half core = smoothstep(0.74h, 0.98h, heat);
    half3 magma = lerp(half3(0.18h, 0.034h, 0.031h), palette, glow);
    return lerp(magma, half3(1.0h, 0.41h, 0.14h), core);
}

half OceanHeatField(float2 uv)
{
    // Interpolate across wrapped corner samples so currents cross the terrain tile seam.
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

#endif
