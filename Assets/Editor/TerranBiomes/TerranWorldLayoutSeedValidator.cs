using System;
using System.Diagnostics;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TerranBiomes.Editor
{
    public static class TerranWorldLayoutSeedValidator
    {
        private const int Size = 128;
        private const int SeedCount = 32;
        private const int BaseSeed = 314159;

        [MenuItem(
            "Tools/Event Horizon/Terran Biomes/" +
            "Validate Island Layout Seeds")]
        public static void Validate()
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            float minimumWater = 100f;
            float maximumWater = 0f;
            float totalWater = 0f;

            float minimumCoast = 100f;
            float maximumCoast = 0f;
            float totalCoast = 0f;

            float minimumLand = 100f;
            float maximumLand = 0f;
            float totalLand = 0f;

            int unusualSeedCount = 0;

            for (int i = 0; i < SeedCount; i++)
            {
                int seed = unchecked(
                    BaseSeed + i * 104729);

                TerranWorldLayoutMapGenerator.GenerateZoneMap(
                    Size,
                    seed,
                    TerranWorldLayout.Island,
                    out TerranWorldLayoutStatistics statistics);

                float total = statistics.TotalPixels;

                float water =
                    statistics.WaterPixels / total * 100f;

                float coast =
                    statistics.CoastPixels / total * 100f;

                float land =
                    statistics.LandPixels / total * 100f;

                minimumWater = Mathf.Min(minimumWater, water);
                maximumWater = Mathf.Max(maximumWater, water);
                totalWater += water;

                minimumCoast = Mathf.Min(minimumCoast, coast);
                maximumCoast = Mathf.Max(maximumCoast, coast);
                totalCoast += coast;

                minimumLand = Mathf.Min(minimumLand, land);
                maximumLand = Mathf.Max(maximumLand, land);
                totalLand += land;

                bool unusual =
                    water < 30f ||
                    water > 55f ||
                    coast < 5f ||
                    coast > 18f ||
                    land < 35f ||
                    land > 65f;

                if (unusual)
                {
                    unusualSeedCount++;

                    Debug.LogWarning(
                        "[Terran Layout Validation] " +
                        "Seed=" + seed +
                        ": Water=" +
                        water.ToString("0.0") + "%, " +
                        "Coast=" +
                        coast.ToString("0.0") + "%, " +
                        "Land=" +
                        land.ToString("0.0") + "%.");
                }
            }

            stopwatch.Stop();

            Debug.Log(
                "[Terran Layout Validation] Tested " +
                SeedCount + " island seeds in " +
                stopwatch.ElapsedMilliseconds + " ms.\n" +
                "Water: min=" +
                minimumWater.ToString("0.0") +
                "%, avg=" +
                (totalWater / SeedCount).ToString("0.0") +
                "%, max=" +
                maximumWater.ToString("0.0") + "%.\n" +
                "Coast: min=" +
                minimumCoast.ToString("0.0") +
                "%, avg=" +
                (totalCoast / SeedCount).ToString("0.0") +
                "%, max=" +
                maximumCoast.ToString("0.0") + "%.\n" +
                "Land: min=" +
                minimumLand.ToString("0.0") +
                "%, avg=" +
                (totalLand / SeedCount).ToString("0.0") +
                "%, max=" +
                maximumLand.ToString("0.0") + "%.\n" +
                "Unusual seeds: " +
                unusualSeedCount + "/" + SeedCount + ".");
        }
    }
}
