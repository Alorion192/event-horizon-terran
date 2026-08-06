using System;
using UnityEngine;

namespace TerranBiomes.Procedural
{
    public struct TerranRiverStatistics
    {
        public int WaterPixels;
        public int SpawnBufferPixels;
        public int SpawnBlockedPixels;
    }

    public sealed class TerranRiverMap
    {
        public int Size { get; }
        public int Seed { get; }

        // Плавная визуальная маска воды: 0–255.
        public byte[] WaterMask { get; }

        // 0 — свободно, 160 — береговой отступ,
        // 255 — сама река, спавн запрещён.
        public byte[] SpawnMask { get; }

        public TerranRiverStatistics Statistics { get; }

        internal TerranRiverMap(
            int size,
            int seed,
            byte[] waterMask,
            byte[] spawnMask,
            TerranRiverStatistics statistics)
        {
            Size = size;
            Seed = seed;
            WaterMask = waterMask;
            SpawnMask = spawnMask;
            Statistics = statistics;
        }
    }

    /// <summary>
    /// Создаёт лёгкую бесшовную реку на закольцованной карте.
    /// Форма вычисляется один раз при генерации планеты.
    /// </summary>
    public static class TerranRiverMapGenerator
    {
        // Полная средняя ширина реки:
        // примерно 9 пикселей при размере 256.
        private const float BaseHalfWidth = 0.018f;

        // Дополнительная зона запрета спавна:
        // примерно 4 пикселя с каждой стороны.
        private const float SpawnMargin = 0.016f;

        public static TerranRiverMap Generate(
            int size,
            int seed)
        {
            if (size < 2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(size),
                    "Texture size must be at least 2.");
            }

            int pixelCount = size * size;

            byte[] waterMask = new byte[pixelCount];
            byte[] spawnMask = new byte[pixelCount];

            float[] centers = new float[size];
            float[] halfWidths = new float[size];

            float baseCenter = Hash01(seed + 17);

            // Сначала один раз вычисляем положение
            // и ширину русла для каждой строки.
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                float broadMeander =
                    PeriodicPerlinNoise2D.Fractal(
                        0.173f,
                        v,
                        seed + 503,
                        2,
                        3,
                        0.52f);

                float fineMeander =
                    PeriodicPerlinNoise2D.Fractal(
                        0.731f,
                        v,
                        seed + 907,
                        5,
                        2,
                        0.46f);

                float widthNoise =
                    PeriodicPerlinNoise2D.Fractal(
                        0.419f,
                        v,
                        seed + 1291,
                        3,
                        2,
                        0.48f);

                centers[y] = Mathf.Repeat(
                    baseCenter +
                    (broadMeander - 0.5f) * 0.62f +
                    (fineMeander - 0.5f) * 0.14f,
                    1f);

                halfWidths[y] =
                    BaseHalfWidth *
                    Mathf.Lerp(
                        0.72f,
                        1.35f,
                        widthNoise);
            }

            TerranRiverStatistics statistics =
                default(TerranRiverStatistics);

            for (int y = 0; y < size; y++)
            {
                float center = centers[y];
                float halfWidth = halfWidths[y];

                float softInnerEdge =
                    halfWidth * 0.72f;

                float spawnOuterEdge =
                    halfWidth + SpawnMargin;

                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;

                    float distance =
                        ToroidalDistance(u, center);

                    float edgeProgress =
                        Mathf.InverseLerp(
                            softInnerEdge,
                            halfWidth,
                            distance);

                    float visualWater =
                        1f - Mathf.SmoothStep(
                            0f,
                            1f,
                            edgeProgress);

                    int index = y * size + x;

                    byte waterValue =
                        (byte)Mathf.RoundToInt(
                            visualWater * 255f);

                    waterMask[index] = waterValue;

                    if (distance <= halfWidth)
                    {
                        spawnMask[index] = 255;
                        statistics.SpawnBlockedPixels++;
                    }
                    else if (distance <= spawnOuterEdge)
                    {
                        spawnMask[index] = 160;
                        statistics.SpawnBufferPixels++;
                    }

                    if (waterValue >= 128)
                    {
                        statistics.WaterPixels++;
                    }
                }
            }

            return new TerranRiverMap(
                size,
                seed,
                waterMask,
                spawnMask,
                statistics);
        }

        private static float ToroidalDistance(
            float first,
            float second)
        {
            float difference =
                Mathf.Abs(first - second);

            return Mathf.Min(
                difference,
                1f - difference);
        }

        private static float Hash01(int value)
        {
            unchecked
            {
                uint hash = (uint)value;

                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                hash *= 0x846CA68Bu;
                hash ^= hash >> 16;

                return
                    (hash & 0x00FFFFFFu) /
                    16777215f;
            }
        }
    }
}
