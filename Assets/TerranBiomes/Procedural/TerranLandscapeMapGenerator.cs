using System;
using UnityEngine;

namespace TerranBiomes.Procedural
{
    public enum TerranVegetationKind : byte
    {
        Meadow = 0,
        Mixed = 1,
        Forest = 2
    }

    public enum TerranVegetationProfile : byte
    {
        Meadow = 0,
        Mixed = 1,
        Forest = 2
    }

    public struct TerranVegetationSample
    {
        public TerranVegetationKind Kind;
        public float Score;
        public float Brightness;
        public byte MaskValue;
    }

    public struct TerranLandscapeStatistics
    {
        public int MeadowPixels;
        public int MixedPixels;
        public int ForestPixels;

        public int TotalPixels =>
            MeadowPixels + MixedPixels + ForestPixels;
    }

    public static class TerranLandscapeMapGenerator
    {
        private static readonly Color MeadowColor =
            new Color(0.43f, 0.57f, 0.25f, 1f);

        private static readonly Color MixedColor =
            new Color(0.25f, 0.43f, 0.19f, 1f);

        private static readonly Color ForestColor =
            new Color(0.10f, 0.27f, 0.13f, 1f);

        public static TerranVegetationSample Sample(
            float u,
            float v,
            int seed,
            TerranVegetationProfile profile)
        {
            float macro = PeriodicPerlinNoise2D.Fractal(
                u,
                v,
                seed + 101,
                2,
                2,
                0.43f);

            float vegetation =
                PeriodicPerlinNoise2D.Fractal(
                    u,
                    v,
                    seed + 211,
                    5,
                    2,
                    0.48f);

            // The broad field lays out the clearings and woods. Finer variation shapes their edges.
            float score = Mathf.Clamp01(
                0.5f +
                (macro - 0.5f) * 1.50f +
                (vegetation - 0.5f) * 0.60f +
                GetProfileBias(profile));

            TerranVegetationKind kind;
            byte maskValue;

            if (score < 0.458f)
            {
                kind = TerranVegetationKind.Meadow;
                maskValue = 85;
            }
            else if (score < 0.548f)
            {
                kind = TerranVegetationKind.Mixed;
                maskValue = 170;
            }
            else
            {
                kind = TerranVegetationKind.Forest;
                maskValue = 255;
            }

            return new TerranVegetationSample
            {
                Kind = kind,
                Score = score,
                Brightness = Mathf.Lerp(
                    0.94f,
                    1.06f,
                    macro),
                MaskValue = maskValue
            };
        }

        public static Color32[] GenerateContinentalSummer(
            int size,
            int seed,
            TerranVegetationProfile profile,
            out TerranLandscapeStatistics statistics)
        {
            if (size < 2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(size),
                    "Texture size must be at least 2.");
            }

            Color32[] pixels = new Color32[size * size];
            statistics = default(TerranLandscapeStatistics);

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;

                    TerranVegetationSample sample =
                        Sample(u, v, seed, profile);

                    pixels[y * size + x] =
                        GetPreviewColor(sample);

                    AddStatistics(
                        sample.Kind,
                        ref statistics);
                }
            }

            return pixels;
        }

        private static Color32 GetPreviewColor(
            TerranVegetationSample sample)
        {
            Color color;

            switch (sample.Kind)
            {
                case TerranVegetationKind.Meadow:
                    color = Color.Lerp(
                        MeadowColor,
                        MixedColor,
                        Mathf.InverseLerp(
                            0.24f,
                            0.51f,
                            sample.Score));
                    break;

                case TerranVegetationKind.Forest:
                    color = Color.Lerp(
                        MixedColor,
                        ForestColor,
                        Mathf.InverseLerp(
                            0.55f,
                            0.78f,
                            sample.Score));
                    break;

                default:
                    color = Color.Lerp(
                        MeadowColor,
                        ForestColor,
                        Mathf.InverseLerp(
                            0.40f,
                            0.65f,
                            sample.Score));
                    break;
            }

            color.r *= sample.Brightness;
            color.g *= sample.Brightness;
            color.b *= sample.Brightness;
            color.a = 1f;

            return (Color32)color;
        }

        private static void AddStatistics(
            TerranVegetationKind kind,
            ref TerranLandscapeStatistics statistics)
        {
            switch (kind)
            {
                case TerranVegetationKind.Meadow:
                    statistics.MeadowPixels++;
                    break;

                case TerranVegetationKind.Mixed:
                    statistics.MixedPixels++;
                    break;

                case TerranVegetationKind.Forest:
                    statistics.ForestPixels++;
                    break;
            }
        }

        private static float GetProfileBias(
            TerranVegetationProfile profile)
        {
            switch (profile)
            {
                case TerranVegetationProfile.Meadow:
                    return -0.13f;

                case TerranVegetationProfile.Forest:
                    return 0.13f;

                default:
                    return 0f;
            }
        }
    }
}
