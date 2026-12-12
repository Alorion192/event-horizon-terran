using TerranBiomes.Procedural;

namespace Game.Exploration
{
    internal static class VolcanicSurvey
    {
        internal const int RepairTechnologyId = 62054;

        internal static bool HasGeothermalStation(int seed) =>
            TerranEcosystemStateSelector.HashSeed(unchecked(seed + 80629)) % 3u == 0u;
    }
}
