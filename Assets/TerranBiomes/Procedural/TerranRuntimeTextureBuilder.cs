using UnityEngine;

namespace TerranBiomes.Procedural
{
    public static class TerranRuntimeTextureBuilder
    {
        private const int VisualBlurPasses = 3;

        public static Texture2D Build(
            TerranGeneratedMap map)
        {
            if (map == null)
            {
                return null;
            }

            Texture2D texture = new Texture2D(
                map.Size,
                map.Size,
                TextureFormat.RGBA32,
                false,
                false);

            texture.name =
                "Terran Procedural " +
                map.Seed;

            texture.wrapMode =
                TextureWrapMode.Repeat;

            texture.filterMode =
                FilterMode.Bilinear;

            Color32[] pixels =
                new Color32[
                    map.Size * map.Size];

            TerranStatePalette palette =
                TerranStatePalette.Get(
                    map.EcosystemState);

            float[] visualVegetation =
                BuildVisualVegetation(map);

            for (int y = 0; y < map.Size; y++)
            {
                for (int x = 0; x < map.Size; x++)
                {
                    int index =
                        y * map.Size + x;

                    pixels[index] =
                        BuildPixel(
                            map,
                            palette,
                            visualVegetation[index],
                            x,
                            y,
                            index);
                }
            }

            texture.SetPixels32(pixels);

            // После загрузки текстуры на GPU
            // CPU-копия пикселей нам больше не нужна.
            texture.Apply(false, true);

            return texture;
        }

        private static float[] BuildVisualVegetation(
            TerranGeneratedMap map)
        {
            int count =
                map.Size * map.Size;

            float[] current =
                new float[count];

            float[] next =
                new float[count];

            for (int i = 0; i < count; i++)
            {
                if (IsVisualLand(map, i))
                {
                    current[i] =
                        map.VegetationMask[i];
                }
            }

            for (int pass = 0;
                 pass < VisualBlurPasses;
                 pass++)
            {
                BlurVegetationPass(
                    map,
                    current,
                    next);

                float[] swap = current;
                current = next;
                next = swap;
            }

            return current;
        }

        private static void BlurVegetationPass(
            TerranGeneratedMap map,
            float[] source,
            float[] destination)
        {
            int size = map.Size;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int index =
                        y * size + x;

                    if (!IsVisualLand(
                        map,
                        index))
                    {
                        destination[index] = 0f;
                        continue;
                    }

                    float sum = 0f;
                    float weightSum = 0f;

                    for (int oy = -1;
                         oy <= 1;
                         oy++)
                    {
                        int sy =
                            PositiveModulo(
                                y + oy,
                                size);

                        for (int ox = -1;
                             ox <= 1;
                             ox++)
                        {
                            int sx =
                                PositiveModulo(
                                    x + ox,
                                    size);

                            int sampleIndex =
                                sy * size + sx;

                            if (!IsVisualLand(
                                map,
                                sampleIndex))
                            {
                                continue;
                            }

                            float weight;

                            if (ox == 0 &&
                                oy == 0)
                            {
                                weight = 4f;
                            }
                            else if (
                                ox == 0 ||
                                oy == 0)
                            {
                                weight = 2f;
                            }
                            else
                            {
                                weight = 1f;
                            }

                            sum +=
                                source[sampleIndex] *
                                weight;

                            weightSum += weight;
                        }
                    }

                    destination[index] =
                        weightSum > 0f
                            ? sum / weightSum
                            : source[index];
                }
            }
        }

        private static bool IsVisualLand(
            TerranGeneratedMap map,
            int index)
        {
            TerranSurfaceZone zone =
                (TerranSurfaceZone)
                map.SurfaceZones[index];

            if (zone !=
                TerranSurfaceZone.Land)
            {
                return false;
            }

            // Река сама отвечает за свой
            // визуальный переход.
            // Не даём воде размывать
            // растительность вокруг неё.
            if (map.WaterMask[index] >= 128)
            {
                return false;
            }

            return true;
        }

        private static Color32 BuildPixel(
            TerranGeneratedMap map,
            TerranStatePalette palette,
            float visualVegetation,
            int x,
            int y,
            int index)
        {
            TerranSurfaceZone zone =
                (TerranSurfaceZone)
                map.SurfaceZones[index];

            if (zone ==
                TerranSurfaceZone.Water)
            {
                return palette.Water;
            }

            if (zone ==
                TerranSurfaceZone.Coast)
            {
                return palette.Coast;
            }

            Color32 landColor =
                GetSmoothLandColor(
                    visualVegetation,
                    palette);

            landColor =
                ApplyGroundDetail(
                    landColor,
                    map,
                    x,
                    y,
                    map.VegetationMask[index]);

            float water =
                map.WaterMask[index] /
                255f;

            Color32 baseColor =
                Color32.Lerp(
                    landColor,
                    palette.Water,
                    water);

            if (!map.HasSeasonalMask)
            {
                return baseColor;
            }

            float seasonal =
                SampleSeasonalMask(
                    map,
                    x,
                    y);

            seasonal *= 1f - water;

            seasonal *=
                GetSeasonalWeight(
                    map.EcosystemState,
                    map.VegetationMask[index]);

            Color32 accent =
                GetSeasonalAccent(
                    map.EcosystemState);

            return Color32.Lerp(
                baseColor,
                accent,
                seasonal);
        }

        private static Color32 GetSmoothLandColor(
            float vegetation,
            TerranStatePalette palette)
        {
            if (vegetation <= 1f)
            {
                return palette.Ground;
            }

            if (vegetation <= 85f)
            {
                return palette.Meadow;
            }

            if (vegetation <= 170f)
            {
                float t =
                    Mathf.InverseLerp(
                        85f,
                        170f,
                        vegetation);

                t = Smooth01(t);

                return Color32.Lerp(
                    palette.Meadow,
                    palette.Mixed,
                    t);
            }

            {
                float t =
                    Mathf.InverseLerp(
                        170f,
                        255f,
                        vegetation);

                t = Smooth01(t);

                return Color32.Lerp(
                    palette.Mixed,
                    palette.Forest,
                    t);
            }
        }

        private static float Smooth01(
            float value)
        {
            value =
                Mathf.Clamp01(value);

            return value *
                   value *
                   (3f - 2f * value);
        }

        private static Color32 ApplyGroundDetail(
    Color32 source,
    TerranGeneratedMap map,
    int x,
    int y,
    byte vegetation)
        {
            float u =
                (x + 0.5f) /
                map.Size;

            float v =
                (y + 0.5f) /
                map.Size;

            float noise =
                PeriodicPerlinNoise2D.Fractal(
                    u,
                    v,
                    map.Seed + 32003,
                    12,
                    3,
                    0.45f);

            // Переводим 0..1 в -1..1.
            // Fractal noise большую часть времени находится
            // около 0.5, поэтому немного расширяем его
            // фактический диапазон для визуального слоя.
            float signedNoise =
                Mathf.Clamp(
                    (noise - 0.5f) * 4f,
                    -1f,
                    1f);

            float strength;

            if (vegetation <= 85)
            {
                // Луга немного разнообразнее.
                strength = 0.065f;
            }
            else if (vegetation <= 170)
            {
                strength = 0.055f;
            }
            else
            {
                // В лесу меньше перепадов яркости,
                // чтобы он не превратился в рябь.
                strength = 0.045f;
            }

            float multiplier =
                1f +
                signedNoise *
                strength;

            return new Color32(
                ClampByte(source.r * multiplier),
                ClampByte(source.g * multiplier),
                ClampByte(source.b * multiplier),
                source.a);
        }

        private static byte ClampByte(
            float value)
        {
            return (byte)Mathf.Clamp(
                Mathf.RoundToInt(value),
                0,
                255);
        }

        private static float GetSeasonalWeight(
            TerranEcosystemState state,
            byte vegetation)
        {
            switch (state)
            {
                case TerranEcosystemState.Winter:
                    return 0.88f;

                case TerranEcosystemState.Blooming:
                    if (vegetation == 0)
                    {
                        return 0f;
                    }

                    if (vegetation <= 85)
                    {
                        return 0.90f;
                    }

                    if (vegetation <= 170)
                    {
                        return 0.68f;
                    }

                    return 0.22f;

                case TerranEcosystemState.Withering:
                    if (vegetation == 0)
                    {
                        return 0f;
                    }

                    if (vegetation <= 85)
                    {
                        return 0.82f;
                    }

                    if (vegetation <= 170)
                    {
                        return 0.68f;
                    }

                    return 0.36f;

                default:
                    return 0f;
            }
        }

        private static Color32 GetSeasonalAccent(
            TerranEcosystemState state)
        {
            switch (state)
            {
                case TerranEcosystemState.Winter:
                    return new Color32(
                        220, 229, 228, 255);

                case TerranEcosystemState.Blooming:
                    return new Color32(
                        166, 181, 91, 255);

                case TerranEcosystemState.Withering:
                    return new Color32(
                        128, 91, 44, 255);

                default:
                    return new Color32(
                        255, 255, 255, 255);
            }
        }

        private static float SampleSeasonalMask(
            TerranGeneratedMap map,
            int mapX,
            int mapY)
        {
            int size =
                map.SeasonalMaskSize;

            float u =
                (mapX + 0.5f) /
                map.Size;

            float v =
                (mapY + 0.5f) /
                map.Size;

            float px =
                u * size - 0.5f;

            float py =
                v * size - 0.5f;

            int x0 =
                Mathf.FloorToInt(px);

            int y0 =
                Mathf.FloorToInt(py);

            float tx = px - x0;
            float ty = py - y0;

            int x1 = x0 + 1;
            int y1 = y0 + 1;

            x0 = PositiveModulo(
                x0,
                size);

            y0 = PositiveModulo(
                y0,
                size);

            x1 = PositiveModulo(
                x1,
                size);

            y1 = PositiveModulo(
                y1,
                size);

            float a =
                map.SeasonalMask[
                    y0 * size + x0] /
                255f;

            float b =
                map.SeasonalMask[
                    y0 * size + x1] /
                255f;

            float c =
                map.SeasonalMask[
                    y1 * size + x0] /
                255f;

            float d =
                map.SeasonalMask[
                    y1 * size + x1] /
                255f;

            float bottom =
                Mathf.Lerp(
                    a,
                    b,
                    tx);

            float top =
                Mathf.Lerp(
                    c,
                    d,
                    tx);

            return Mathf.Lerp(
                bottom,
                top,
                ty);
        }

        private static int PositiveModulo(
            int value,
            int modulo)
        {
            int result =
                value % modulo;

            return result < 0
                ? result + modulo
                : result;
        }
    }
}
