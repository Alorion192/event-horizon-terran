using UnityEngine;

namespace TerranBiomes.Procedural
{
    internal enum RockyTerrainStyle
    {
        Rifts,
        LavaOcean,
        CoolingCrust,
        SulfurFields
    }

    internal static class VolcanicSurfaceStyle
    {
        internal static RockyTerrainStyle SelectBiome(int seed)
        {
            return (TerranEcosystemStateSelector.HashSeed(unchecked(seed + 78467)) & 3u) switch
            {
                2u => RockyTerrainStyle.LavaOcean,
                3u => RockyTerrainStyle.CoolingCrust,
                _ => RockyTerrainStyle.Rifts
            };
        }

        internal static (Color Rock, Color Lava) GetTints(int seed, RockyTerrainStyle biome)
        {
            uint hash = TerranEcosystemStateSelector.HashSeed(unchecked(seed + 93233));
            float warmth = (hash & 1023u) / 1023f;
            if (biome == RockyTerrainStyle.SulfurFields)
            {
                var sulfur = Color.Lerp(new Color(0.94f, 1f, 0.96f), new Color(1.02f, 0.96f, 0.89f), warmth);
                return (sulfur, Color.clear);
            }
            if (biome == RockyTerrainStyle.LavaOcean)
            {
                var ocean = Color.Lerp(new Color(0.88f, 0.212f, 0.090f), new Color(0.95f, 0.285f, 0.110f), warmth);
                return (new Color(0.94f, 0.95f, 0.94f), ocean);
            }

            var rock = Color.Lerp(new Color(0.87f, 0.94f, 1f), new Color(1f, 0.96f, 0.87f), warmth);
            var lava = Color.Lerp(new Color(0.85f, 0.19f, 0.145f), new Color(1f, 0.76f, 0.28f), warmth);
            if (biome == RockyTerrainStyle.CoolingCrust)
                rock *= new Color(0.89f, 0.95f, 1f);
            return (rock, lava);
        }
    }
}
