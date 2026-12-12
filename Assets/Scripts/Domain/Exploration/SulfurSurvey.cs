using TerranBiomes.Procedural;
using UnityEngine;

namespace Game.Exploration
{
    internal static class SulfurSurvey
    {
        internal const int RecoveredTechnologyId = 62053;
        internal const float FumaroleCycle = 11f;
        internal const float FumaroleBurst = 3.2f;

        internal static bool HasLaboratory(int seed) =>
            TerranEcosystemStateSelector.HashSeed(unchecked(seed + 349541)) % 3u == 0u;

        internal static float FumaroleOffset(int seed) =>
            (TerranEcosystemStateSelector.HashSeed(unchecked(seed + 53321)) & 1023u) * (FumaroleCycle / 1024f);

        internal static bool IsErupting(int seed, float time) =>
            Mathf.Repeat(time + FumaroleOffset(seed), FumaroleCycle) < FumaroleBurst;
    }
}
