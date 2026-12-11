using UnityEngine;

namespace TerranBiomes.Procedural
{
    internal enum VolcanicBiome
    {
        Rifts,
        LavaOcean,
        CoolingCrust
    }

    internal static class VolcanicSurfaceStyle
    {
        internal static VolcanicBiome SelectBiome(int seed)
        {
            return (TerranEcosystemStateSelector.HashSeed(unchecked(seed + 78467)) & 3u) switch
            {
                2u => VolcanicBiome.LavaOcean,
                3u => VolcanicBiome.CoolingCrust,
                _ => VolcanicBiome.Rifts
            };
        }

        internal static (Color Rock, Color Lava) GetTints(int seed)
        {
            var biome = SelectBiome(seed);
            uint hash = TerranEcosystemStateSelector.HashSeed(unchecked(seed + 93233));
            float warmth = (hash & 1023u) / 1023f;
            if (biome == VolcanicBiome.LavaOcean)
            {
                var ocean = ((hash >> 10) % 3u) switch
                {
                    0u => Color.Lerp(new Color(0.96f, 0.32f, 0.145f), new Color(0.995f, 0.365f, 0.163f), warmth),
                    1u => Color.Lerp(new Color(0.985f, 0.437f, 0.157f), new Color(1f, 0.486f, 0.181f), warmth),
                    _ => Color.Lerp(new Color(0.99f, 0.554f, 0.190f), new Color(1f, 0.607f, 0.218f), warmth)
                };
                return (new Color(0.94f, 0.95f, 0.94f), ocean);
            }

            var rock = Color.Lerp(new Color(0.87f, 0.94f, 1f), new Color(1f, 0.96f, 0.87f), warmth);
            var lava = Color.Lerp(new Color(0.85f, 0.19f, 0.145f), new Color(1f, 0.76f, 0.28f), warmth);
            if (biome == VolcanicBiome.CoolingCrust)
                rock *= new Color(0.89f, 0.95f, 1f);
            return (rock, lava);
        }
    }
}
