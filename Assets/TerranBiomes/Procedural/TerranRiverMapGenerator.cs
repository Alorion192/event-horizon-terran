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
    /// Русло генерируется один раз при загрузке планеты.
    /// </summary>
    public static class TerranRiverMapGenerator
    {
        // Средняя полная ширина около 10 пикселей
        // при размере карты 256.
        private const float BaseHalfWidth = 0.019f;

        // Дополнительный отступ для интерактивных объектов.
        private const float SpawnMargin = 0.015f;

        private const int CenterSmoothingPasses = 2;
        private const int CenterSmoothingRadius = 5;

        private const int WidthSmoothingPasses = 2;
        private const int WidthSmoothingRadius = 3;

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

            float[] rawCenters = new float[size];
            float[] rawHalfWidths = new float[size];

            float baseCenter = Hash01(seed + 17);

            // Сначала строим черновую центральную линию
            // и ширину русла для каждой строки.
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                // Очень крупные плавные изгибы.
                float broadMeander =
                    PeriodicPerlinNoise2D.Fractal(
                        0.173f,
                        v,
                        seed + 503,
                        1,
                        3,
                        0.55f);

                // Средние отклонения русла.
                float mediumMeander =
                    PeriodicPerlinNoise2D.Fractal(
                        0.731f,
                        v,
                        seed + 907,
                        2,
                        2,
                        0.50f);

                // Небольшая локальная неровность.
                float fineMeander =
                    PeriodicPerlinNoise2D.Fractal(
                        0.419f,
                        v,
                        seed + 1291,
                        5,
                        2,
                        0.45f);

                float widthNoise =
                    PeriodicPerlinNoise2D.Fractal(
                        0.287f,
                        v,
                        seed + 1699,
                        3,
                        2,
                        0.48f);

                // Редкие участки расширения русла.
                float bulgeNoise =
                    PeriodicPerlinNoise2D.Fractal(
                        0.613f,
                        v,
                        seed + 2029,
                        1,
                        3,
                        0.55f);

                float bulge = Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(
                        0.56f,
                        0.78f,
                        bulgeNoise));

                rawCenters[y] = Mathf.Repeat(
                    baseCenter +
                    (broadMeander - 0.5f) * 0.78f +
                    (mediumMeander - 0.5f) * 0.26f +
                    (fineMeander - 0.5f) * 0.07f,
                    1f);

                rawHalfWidths[y] =
                    BaseHalfWidth *
                    Mathf.Lerp(
                        0.72f,
                        1.28f,
                        widthNoise) *
                    Mathf.Lerp(
                        1f,
                        1.55f,
                        bulge);
            }

            // Обычное усреднение ломается около границы 0/1.
            // Поэтому центр сглаживается как угол на окружности.
            float[] centers = SmoothCircularCenters(
                rawCenters,
                CenterSmoothingPasses,
                CenterSmoothingRadius);

            float[] halfWidths = SmoothCircularValues(
                rawHalfWidths,
                WidthSmoothingPasses,
                WidthSmoothingRadius);

            TerranRiverStatistics statistics =
                default(TerranRiverStatistics);

            for (int y = 0; y < size; y++)
            {
                float center = centers[y];
                float halfWidth = halfWidths[y];

                float softInnerEdge =
                    halfWidth * 0.74f;

                float spawnOuterEdge =
                    halfWidth + SpawnMargin;

                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;

                    float distance =
                        ToroidalDistance(
                            u,
                            center);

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

        private static float[] SmoothCircularCenters(
            float[] source,
            int passes,
            int radius)
        {
            int length = source.Length;

            float[] current =
                (float[])source.Clone();

            float[] next =
                new float[length];

            for (int pass = 0; pass < passes; pass++)
            {
                for (int i = 0; i < length; i++)
                {
                    float vectorX = 0f;
                    float vectorY = 0f;

                    for (int offset = -radius;
                         offset <= radius;
                         offset++)
                    {
                        int index = PositiveModulo(
                            i + offset,
                            length);

                        float weight =
                            radius + 1 -
                            Mathf.Abs(offset);

                        float angle =
                            current[index] *
                            Mathf.PI * 2f;

                        vectorX +=
                            Mathf.Cos(angle) * weight;

                        vectorY +=
                            Mathf.Sin(angle) * weight;
                    }

                    float resultAngle =
                        Mathf.Atan2(
                            vectorY,
                            vectorX);

                    next[i] = Mathf.Repeat(
                        resultAngle /
                        (Mathf.PI * 2f),
                        1f);
                }

                Swap(ref current, ref next);
            }

            return current;
        }

        private static float[] SmoothCircularValues(
            float[] source,
            int passes,
            int radius)
        {
            int length = source.Length;

            float[] current =
                (float[])source.Clone();

            float[] next =
                new float[length];

            for (int pass = 0; pass < passes; pass++)
            {
                for (int i = 0; i < length; i++)
                {
                    float total = 0f;
                    float totalWeight = 0f;

                    for (int offset = -radius;
                         offset <= radius;
                         offset++)
                    {
                        int index = PositiveModulo(
                            i + offset,
                            length);

                        float weight =
                            radius + 1 -
                            Mathf.Abs(offset);

                        total +=
                            current[index] * weight;

                        totalWeight += weight;
                    }

                    next[i] =
                        total / totalWeight;
                }

                Swap(ref current, ref next);
            }

            return current;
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

        private static int PositiveModulo(
            int value,
            int modulo)
        {
            int result = value % modulo;

            return result < 0
                ? result + modulo
                : result;
        }

        private static void Swap(
            ref float[] first,
            ref float[] second)
        {
            float[] temporary = first;
            first = second;
            second = temporary;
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
