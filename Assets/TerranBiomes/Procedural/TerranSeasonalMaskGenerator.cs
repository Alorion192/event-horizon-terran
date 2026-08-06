using System;
using UnityEngine;

namespace TerranBiomes.Procedural
{
    public struct TerranSeasonalMaskStatistics
    {
        public int ActivePixels;
        public long IntensitySum;
        public int TotalPixels;
    }

    public sealed class TerranSeasonalMask
    {
        public int Size { get; }
        public int Seed { get; }

        public TerranEcosystemState State { get; }

        // 0 — сезонного покрытия нет,
        // 255 — максимальная интенсивность.
        public byte[] Values { get; }

        public TerranSeasonalMaskStatistics
            Statistics { get; }

        internal TerranSeasonalMask(
            int size,
            int seed,
            TerranEcosystemState state,
            byte[] values,
            TerranSeasonalMaskStatistics statistics)
        {
            Size = size;
            Seed = seed;
            State = state;
            Values = values;
            Statistics = statistics;
        }
    }

    public static class TerranSeasonalMaskGenerator
    {
        private struct StateSettings
        {
            public float Start;
            public float End;
            public float Power;
            public int SeedOffset;
        }

        public static TerranSeasonalMask Generate(
            int size,
            int seed,
            TerranEcosystemState state)
        {
            if (size < 2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(size),
                    "Texture size must be at least 2.");
            }

            int pixelCount = size * size;
            byte[] values = new byte[pixelCount];

            TerranSeasonalMaskStatistics statistics =
                new TerranSeasonalMaskStatistics
                {
                    TotalPixels = pixelCount
                };

            // У обычного летнего состояния дополнительного
            // сезонного слоя пока нет.
            if (state == TerranEcosystemState.Summer)
            {
                return new TerranSeasonalMask(
                    size,
                    seed,
                    state,
                    values,
                    statistics);
            }

            StateSettings settings =
                GetSettings(state);

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;

                    float macro =
                        PeriodicPerlinNoise2D.Fractal(
                            u,
                            v,
                            seed + settings.SeedOffset,
                            3,
                            2,
                            0.55f);

                    float detail =
                        PeriodicPerlinNoise2D.Fractal(
                            u,
                            v,
                            seed + settings.SeedOffset + 701,
                            8,
                            2,
                            0.45f);

                    float score =
                        macro * 0.78f +
                        detail * 0.22f;

                    float normalized =
                        Mathf.InverseLerp(
                            settings.Start,
                            settings.End,
                            score);

                    float intensity =
                        Mathf.SmoothStep(
                            0f,
                            1f,
                            normalized);

                    intensity = Mathf.Pow(
                        intensity,
                        settings.Power);

                    byte value =
                        (byte)Mathf.RoundToInt(
                            intensity * 255f);

                    int index = y * size + x;
                    values[index] = value;

                    statistics.IntensitySum += value;

                    // Очень слабые значения не считаем
                    // заметным сезонным покрытием.
                    if (value >= 32)
                    {
                        statistics.ActivePixels++;
                    }
                }
            }

            return new TerranSeasonalMask(
                size,
                seed,
                state,
                values,
                statistics);
        }

        private static StateSettings GetSettings(
            TerranEcosystemState state)
        {
            switch (state)
            {
                case TerranEcosystemState.Winter:
                    return new StateSettings
                    {
                        Start = 0.44f,
                        End = 0.72f,
                        Power = 1.10f,
                        SeedOffset = 1103
                    };

                case TerranEcosystemState.Blooming:
                    return new StateSettings
                    {
                        Start = 0.46f,
                        End = 0.66f,
                        Power = 1.10f,
                        SeedOffset = 2207
                    };

                case TerranEcosystemState.Withering:
                    return new StateSettings
                    {
                        Start = 0.45f,
                        End = 0.72f,
                        Power = 1.10f,
                        SeedOffset = 3301
                    };

                default:
                    return new StateSettings
                    {
                        Start = 1f,
                        End = 1f,
                        Power = 1f,
                        SeedOffset = 0
                    };
            }
        }
    }
}

