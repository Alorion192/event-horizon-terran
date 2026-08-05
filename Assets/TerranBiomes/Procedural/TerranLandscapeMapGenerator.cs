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

    public struct TerranLandscapeStatistics
    {
        public int MeadowPixels;
        public int MixedPixels;
        public int ForestPixels;

        public int TotalPixels =>
            MeadowPixels + MixedPixels + ForestPixels;
    }

    /// <summary>
    /// Создаёт бесшовную карту растительного покрова.
    /// Сейчас вся карта считается континентальной сушей.
    /// </summary>
    public static class TerranLandscapeMapGenerator
    {
        private static readonly Color MeadowColor =
            new Color(0.43f, 0.57f, 0.25f, 1f);

        private static readonly Color MixedColor =
            new Color(0.25f, 0.43f, 0.19f, 1f);

        private static readonly Color ForestColor =
            new Color(0.10f, 0.27f, 0.13f, 1f);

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

            float profileBias = GetProfileBias(profile);

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;

                    // Крупные природные области.
                    float macro = PeriodicPerlinNoise2D.Fractal(
                        u,
                        v,
                        seed + 101,
                        2,
                        2,
                        0.55f);

                    // Распределение лесов и лугов.
                    float vegetation =
                        PeriodicPerlinNoise2D.Fractal(
                            u,
                            v,
                            seed + 211,
                            4,
                            3,
                            0.52f);

                    float vegetationScore = Mathf.Clamp01(
                        vegetation * 0.78f +
                        macro * 0.22f +
                        profileBias);

                    TerranVegetationKind kind;
                    Color color;

                    if (vegetationScore < 0.43f)
                    {
                        kind = TerranVegetationKind.Meadow;

                        color = Color.Lerp(
                            MeadowColor,
                            MixedColor,
                            Mathf.InverseLerp(
                                0.24f,
                                0.51f,
                                vegetationScore));
                    }
                    else if (vegetationScore < 0.60f)
                    {
                        kind = TerranVegetationKind.Mixed;

                        color = Color.Lerp(
                            MeadowColor,
                            ForestColor,
                            Mathf.InverseLerp(
                                0.40f,
                                0.65f,
                                vegetationScore));
                    }
                    else
                    {
                        kind = TerranVegetationKind.Forest;

                        color = Color.Lerp(
                            MixedColor,
                            ForestColor,
                            Mathf.InverseLerp(
                                0.55f,
                                0.78f,
                                vegetationScore));
                    }

                    // Используем уже вычисленный macro:
                    // отдельный шум яркости больше не нужен.
                    float brightness = Mathf.Lerp(
                        0.94f,
                        1.06f,
                        macro);

                    color.r *= brightness;
                    color.g *= brightness;
                    color.b *= brightness;
                    color.a = 1f;

                    pixels[y * size + x] = (Color32)color;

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
            }

            return pixels;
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
