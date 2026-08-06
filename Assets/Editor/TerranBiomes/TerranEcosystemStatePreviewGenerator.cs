using System.Diagnostics;
using System.IO;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TerranBiomes.Editor
{
    public static class TerranEcosystemStatePreviewGenerator
    {
        private const int Size = 256;
        private const int Seed = 1618033;

        private const string OutputFolder =
            "Assets/TerranBiomes/Generated";

        private static readonly TerranEcosystemState[] States =
        {
            TerranEcosystemState.Summer,
            TerranEcosystemState.Winter,
            TerranEcosystemState.Blooming,
            TerranEcosystemState.Withering
        };

        [MenuItem(
            "Tools/Event Horizon/Terran Biomes/" +
            "Generate Integrated Ecosystem States Preview")]
        public static void Generate()
        {
            foreach (TerranEcosystemState state in States)
            {
                GenerateState(state);
            }

            AssetDatabase.Refresh();
        }

        private static void GenerateState(
            TerranEcosystemState state)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            TerranGeneratedMap map =
                TerranMapGenerator.Generate(
                    Size,
                    Seed,
                    TerranWorldLayout.Continental,
                    TerranVegetationProfile.Mixed,
                    true,
                    state);

            stopwatch.Stop();

            TerranStatePalette palette =
                TerranStatePalette.Get(state);

            Color32[] pixels =
                CreatePreview(map, palette);

            SaveTexture(
                RepeatTwoByTwo(pixels),
                Size * 2,
                Size * 2,
                OutputFolder +
                "/TerranIntegratedState_" +
                state +
                "_2x2.png");

            int seasonalMemory =
                map.SeasonalMask != null
                    ? map.SeasonalMask.Length
                    : 0;

            Debug.Log(
                "[Terran Integrated State] " +
                state +
                " generated in " +
                stopwatch.ElapsedMilliseconds +
                " ms. Seasonal mask=" +
                seasonalMemory / 1024 +
                " KiB.");
        }

        private static Color32[] CreatePreview(
            TerranGeneratedMap map,
            TerranStatePalette palette)
        {
            Color32[] pixels =
                new Color32[map.Size * map.Size];

            for (int y = 0; y < map.Size; y++)
            {
                for (int x = 0; x < map.Size; x++)
                {
                    int index = y * map.Size + x;

                    TerranSurfaceZone zone =
                        (TerranSurfaceZone)
                        map.SurfaceZones[index];

                    if (zone == TerranSurfaceZone.Water)
                    {
                        pixels[index] = palette.Water;
                        continue;
                    }

                    if (zone == TerranSurfaceZone.Coast)
                    {
                        pixels[index] = palette.Coast;
                        continue;
                    }

                    byte vegetation =
                        map.VegetationMask[index];

                    Color32 landColor =
                        GetLandColor(
                            vegetation,
                            palette);

                    float water =
                        map.WaterMask[index] / 255f;

                    Color32 baseColor =
                        Color32.Lerp(
                            landColor,
                            palette.Water,
                            water);

                    float seasonal =
                        SampleSeasonalMask(
                            map,
                            x,
                            y);

                    // Не закрашиваем сезонным слоем
                    // реку и её мягкую кромку.
                    seasonal *= 1f - water;

                    seasonal *= GetSeasonalWeight(
                        map.EcosystemState,
                        vegetation);

                    Color32 accent =
                        GetSeasonalAccent(
                            map.EcosystemState);

                    pixels[index] =
                        Color32.Lerp(
                            baseColor,
                            accent,
                            seasonal);
                }
            }

            return pixels;
        }

        private static Color32 GetLandColor(
            byte vegetation,
            TerranStatePalette palette)
        {
            if (vegetation == 0)
            {
                return palette.Ground;
            }

            if (vegetation <= 85)
            {
                return palette.Meadow;
            }

            if (vegetation <= 170)
            {
                return palette.Mixed;
            }

            return palette.Forest;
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
            if (!map.HasSeasonalMask)
            {
                return 0f;
            }

            int maskSize = map.SeasonalMaskSize;

            float u =
                (mapX + 0.5f) / map.Size;

            float v =
                (mapY + 0.5f) / map.Size;

            float pixelX =
                u * maskSize - 0.5f;

            float pixelY =
                v * maskSize - 0.5f;

            int x0 = Mathf.FloorToInt(pixelX);
            int y0 = Mathf.FloorToInt(pixelY);

            float blendX = pixelX - x0;
            float blendY = pixelY - y0;

            int x1 = x0 + 1;
            int y1 = y0 + 1;

            x0 = PositiveModulo(x0, maskSize);
            x1 = PositiveModulo(x1, maskSize);
            y0 = PositiveModulo(y0, maskSize);
            y1 = PositiveModulo(y1, maskSize);

            float bottomLeft =
                map.SeasonalMask[
                    y0 * maskSize + x0] / 255f;

            float bottomRight =
                map.SeasonalMask[
                    y0 * maskSize + x1] / 255f;

            float topLeft =
                map.SeasonalMask[
                    y1 * maskSize + x0] / 255f;

            float topRight =
                map.SeasonalMask[
                    y1 * maskSize + x1] / 255f;

            float bottom =
                Mathf.Lerp(
                    bottomLeft,
                    bottomRight,
                    blendX);

            float top =
                Mathf.Lerp(
                    topLeft,
                    topRight,
                    blendX);

            return Mathf.Lerp(
                bottom,
                top,
                blendY);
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

        private static Color32[] RepeatTwoByTwo(
            Color32[] source)
        {
            int repeatedSize = Size * 2;

            Color32[] repeated =
                new Color32[
                    repeatedSize * repeatedSize];

            for (int y = 0; y < repeatedSize; y++)
            {
                int sourceY = y % Size;

                for (int x = 0; x < repeatedSize; x++)
                {
                    int sourceX = x % Size;

                    repeated[
                        y * repeatedSize + x] =
                        source[
                            sourceY * Size + sourceX];
                }
            }

            return repeated;
        }

        private static void SaveTexture(
            Color32[] pixels,
            int width,
            int height,
            string assetPath)
        {
            string projectRoot =
                Directory.GetParent(
                    Application.dataPath).FullName;

            string absolutePath = Path.Combine(
                projectRoot,
                assetPath.Replace(
                    '/',
                    Path.DirectorySeparatorChar));

            string directory =
                Path.GetDirectoryName(absolutePath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Texture2D texture = new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false,
                false);

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            File.WriteAllBytes(
                absolutePath,
                texture.EncodeToPNG());

            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(
                assetPath,
                ImportAssetOptions.ForceUpdate);

            TextureImporter importer =
                AssetImporter.GetAtPath(assetPath)
                as TextureImporter;

            if (importer == null)
            {
                return;
            }

            importer.textureType =
                TextureImporterType.Default;

            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;

            importer.textureCompression =
                TextureImporterCompression.Uncompressed;

            importer.alphaSource =
                TextureImporterAlphaSource.None;

            importer.SaveAndReimport();
        }
    }
}
