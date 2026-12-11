using System;
using UnityEngine;

namespace TerranBiomes.Procedural
{
    public enum TerranWorldLayout : byte
    {
        Continental = 0,
        Island = 1
    }

    public enum TerranSurfaceZone : byte
    {
        Water = 0,
        Coast = 1,
        Land = 2
    }

    public struct TerranWorldLayoutStatistics
    {
        public int WaterPixels;
        public int CoastPixels;
        public int LandPixels;

        public int TotalPixels =>
            WaterPixels + CoastPixels + LandPixels;
    }

    /// <summary>
    /// Создаёт бесшовную карту суши, берега и воды.
    /// Результат хранится как byte[], чтобы его было дёшево
    /// использовать на мобильных устройствах.
    /// </summary>
    public static class TerranWorldLayoutMapGenerator
    {
        private const float WaterThreshold = 0.480f;
        private const float LandThreshold = 0.494f;

        public static byte[] GenerateZoneMap(
            int size,
            int seed,
            TerranWorldLayout layout,
            out TerranWorldLayoutStatistics statistics) =>
            GenerateZoneMap(size, seed, layout, out statistics, null);

        internal static byte[] GenerateZoneMap(
            int size,
            int seed,
            TerranWorldLayout layout,
            out TerranWorldLayoutStatistics statistics,
            byte[] coastMask)
        {
            if (size < 2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(size),
                    "Texture size must be at least 2.");
            }

            byte[] zones = new byte[size * size];
            statistics = default(TerranWorldLayoutStatistics);

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;

                    int index = y * size + x;
                    TerranSurfaceZone zone = TerranSurfaceZone.Land;
                    if (layout != TerranWorldLayout.Continental)
                    {
                        float landScore = SampleIslandLandScore(u, v, seed);
                        zone = ClassifyIslandZone(landScore);
                        if (coastMask != null)
                        {
                            // The filtered field crosses the waterline at 0.5 and the inland beach edge at 0.75.
                            const float coastRange = 4f * (LandThreshold - WaterThreshold);
                            float coast = Mathf.Clamp01(0.5f + (landScore - WaterThreshold) / coastRange);
                            coastMask[index] = (byte)Mathf.RoundToInt(coast * 255f);
                        }
                    }
                    zones[index] = (byte)zone;

                    switch (zone)
                    {
                        case TerranSurfaceZone.Water:
                            statistics.WaterPixels++;
                            break;

                        case TerranSurfaceZone.Coast:
                            statistics.CoastPixels++;
                            break;

                        case TerranSurfaceZone.Land:
                            statistics.LandPixels++;
                            break;
                    }
                }
            }

            return zones;
        }

        /// <summary>
        /// Возвращает бесшовное поле пригодности участка под сушу.
        /// </summary>
        public static float SampleIslandLandScore(
            float u,
            float v,
            int seed)
        {
            float macro =
                PeriodicPerlinNoise2D.Fractal(
                    u,
                    v,
                    seed + 401,
                    2,
                    3,
                    0.55f);

            float secondary =
                PeriodicPerlinNoise2D.Fractal(
                    u,
                    v,
                    seed + 577,
                    5,
                    2,
                    0.48f);

            return Mathf.Clamp01(
                macro * 0.84f +
                secondary * 0.16f);
        }

        private static TerranSurfaceZone ClassifyIslandZone(
            float landScore)
        {
            if (landScore < WaterThreshold)
            {
                return TerranSurfaceZone.Water;
            }

            if (landScore < LandThreshold)
            {
                return TerranSurfaceZone.Coast;
            }

            return TerranSurfaceZone.Land;
        }
    }
}


