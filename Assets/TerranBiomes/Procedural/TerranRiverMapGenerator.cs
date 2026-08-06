using System;
using UnityEngine;

namespace TerranBiomes.Procedural
{
    public enum TerranRiverStyle : byte
    {
        Calm = 0,
        Meandering = 1,
        Basin = 2
    }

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
        public TerranRiverStyle Style { get; }

        // Плавная визуальная маска воды: 0–255.
        public byte[] WaterMask { get; }

        // 0 — свободно, 160 — береговой отступ,
        // 255 — сама река, спавн запрещён.
        public byte[] SpawnMask { get; }

        public TerranRiverStatistics Statistics { get; }

        internal TerranRiverMap(
            int size,
            int seed,
            TerranRiverStyle style,
            byte[] waterMask,
            byte[] spawnMask,
            TerranRiverStatistics statistics)
        {
            Size = size;
            Seed = seed;
            Style = style;
            WaterMask = waterMask;
            SpawnMask = spawnMask;
            Statistics = statistics;
        }
    }

    public static class TerranRiverMapGenerator
    {
        private const float BaseHalfWidth = 0.019f;
        private const float SpawnMargin = 0.015f;

        private const int CenterSmoothingPasses = 2;
        private const int CenterSmoothingRadius = 5;

        private const int WidthSmoothingPasses = 2;
        private const int WidthSmoothingRadius = 3;

        private struct RiverStyleSettings
        {
            public float WidthMultiplier;

            public float BroadAmplitude;
            public float MediumAmplitude;
            public float FineAmplitude;

            public float MinimumWidth;
            public float MaximumWidth;

            public float BulgeStrength;
            public float BasinStrength;
        }

        public static TerranRiverMap Generate(
            int size,
            int seed,
            TerranRiverStyle? forcedStyle = null)
        {
            if (size < 2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(size),
                    "Texture size must be at least 2.");
            }

            TerranRiverStyle style =
                forcedStyle ?? SelectStyle(seed);

            RiverStyleSettings settings =
                GetSettings(style);

            int pixelCount = size * size;

            byte[] waterMask = new byte[pixelCount];
            byte[] spawnMask = new byte[pixelCount];

            float[] rawCenters = new float[size];
            float[] rawHalfWidths = new float[size];

            float baseCenter = Hash01(seed + 17);

            // Положение единственного расширения для Basin.
            float basinCenter =
                Hash01(seed + 2467);

            float basinRadius = Mathf.Lerp(
                0.07f,
                0.13f,
                Hash01(seed + 3181));

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                float broadMeander =
                    PeriodicPerlinNoise2D.Fractal(
                        0.173f,
                        v,
                        seed + 503,
                        1,
                        3,
                        0.55f);

                float mediumMeander =
                    PeriodicPerlinNoise2D.Fractal(
                        0.731f,
                        v,
                        seed + 907,
                        2,
                        2,
                        0.50f);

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

                float basinDistance =
                    ToroidalDistance(
                        v,
                        basinCenter);

                float basin = 1f - Mathf.SmoothStep(
                    0f,
                    1f,
                    Mathf.InverseLerp(
                        basinRadius * 0.45f,
                        basinRadius,
                        basinDistance));

                rawCenters[y] = Mathf.Repeat(
                    baseCenter +
                    (broadMeander - 0.5f) *
                    settings.BroadAmplitude +
                    (mediumMeander - 0.5f) *
                    settings.MediumAmplitude +
                    (fineMeander - 0.5f) *
                    settings.FineAmplitude,
                    1f);

                float width =
                    BaseHalfWidth *
                    settings.WidthMultiplier *
                    Mathf.Lerp(
                        settings.MinimumWidth,
                        settings.MaximumWidth,
                        widthNoise);

                width *= Mathf.Lerp(
                    1f,
                    1f + settings.BulgeStrength,
                    bulge);

                width *= Mathf.Lerp(
                    1f,
                    1f + settings.BasinStrength,
                    basin);

                rawHalfWidths[y] = width;
            }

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
                style,
                waterMask,
                spawnMask,
                statistics);
        }

        private static TerranRiverStyle SelectStyle(
            int seed)
        {
            uint hash = Hash(seed + 4099);

            return (TerranRiverStyle)(hash % 3u);
        }

        private static RiverStyleSettings GetSettings(
            TerranRiverStyle style)
        {
            switch (style)
            {
                case TerranRiverStyle.Calm:
                    return new RiverStyleSettings
                    {
                        WidthMultiplier = 0.90f,

                        BroadAmplitude = 0.46f,
                        MediumAmplitude = 0.11f,
                        FineAmplitude = 0.025f,

                        MinimumWidth = 0.85f,
                        MaximumWidth = 1.15f,

                        BulgeStrength = 0.15f,
                        BasinStrength = 0f
                    };

                case TerranRiverStyle.Basin:
                    return new RiverStyleSettings
                    {
                        WidthMultiplier = 0.95f,

                        BroadAmplitude = 0.66f,
                        MediumAmplitude = 0.22f,
                        FineAmplitude = 0.05f,

                        MinimumWidth = 0.80f,
                        MaximumWidth = 1.20f,

                        BulgeStrength = 0.18f,
                        BasinStrength = 1.60f
                    };

                default:
                    return new RiverStyleSettings
                    {
                        WidthMultiplier = 1f,

                        BroadAmplitude = 0.96f,
                        MediumAmplitude = 0.36f,
                        FineAmplitude = 0.08f,

                        MinimumWidth = 0.72f,
                        MaximumWidth = 1.30f,

                        BulgeStrength = 0.35f,
                        BasinStrength = 0f
                    };
            }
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

        private static uint Hash(int value)
        {
            unchecked
            {
                uint hash = (uint)value;

                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                hash *= 0x846CA68Bu;
                hash ^= hash >> 16;

                return hash;
            }
        }

        private static float Hash01(int value)
        {
            return
                (Hash(value) & 0x00FFFFFFu) /
                16777215f;
        }
    }
}
