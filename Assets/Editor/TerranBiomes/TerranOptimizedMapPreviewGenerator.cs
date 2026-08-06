using System.Diagnostics;
using System.IO;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TerranBiomes.Editor
{
    public static class TerranOptimizedMapPreviewGenerator
    {
        private const int Size = 256;
        private const int Seed = 1618033;

        private const string OutputFolder =
            "Assets/TerranBiomes/Generated";

        private static readonly Color32 WaterColor =
            new Color32(38, 91, 116, 255);

        private static readonly Color32 CoastColor =
            new Color32(157, 145, 83, 255);

        private static readonly Color32 MeadowColor =
            new Color32(109, 145, 64, 255);

        private static readonly Color32 MixedColor =
            new Color32(64, 110, 48, 255);

        private static readonly Color32 ForestColor =
            new Color32(26, 69, 33, 255);

        private static readonly TerranWorldLayout[] Layouts =
        {
            TerranWorldLayout.Continental,
            TerranWorldLayout.Island
        };

        [MenuItem(
            "Tools/Event Horizon/Terran Biomes/" +
            "Generate Optimized Terran Map Preview")]
        public static void Generate()
        {
            foreach (TerranWorldLayout layout in Layouts)
            {
                GenerateLayout(layout);
            }

            AssetDatabase.Refresh();
        }

        private static void GenerateLayout(
            TerranWorldLayout layout)
        {
            bool includeRiver =
                layout == TerranWorldLayout.Continental;

            Stopwatch stopwatch = Stopwatch.StartNew();

            TerranGeneratedMap map =
                TerranMapGenerator.Generate(
                    Size,
                    Seed,
                    layout,
                    TerranVegetationProfile.Mixed,
                    includeRiver);

            stopwatch.Stop();

            Color32[] mapPixels =
                CreateMapPreview(map);

            Color32[] spawnPixels =
                CreateSpawnPreview(map);

            SaveTexture(
                mapPixels,
                Size,
                Size,
                OutputFolder +
                "/TerranOptimized" +
                layout +
                "_256.png",
                TextureWrapMode.Repeat,
                FilterMode.Bilinear);

            SaveTexture(
                RepeatTwoByTwo(mapPixels),
                Size * 2,
                Size * 2,
                OutputFolder +
                "/TerranOptimized" +
                layout +
                "_2x2.png",
                TextureWrapMode.Clamp,
                FilterMode.Bilinear);

            SaveTexture(
                RepeatTwoByTwo(spawnPixels),
                Size * 2,
                Size * 2,
                OutputFolder +
                "/TerranOptimized" +
                layout +
                "_SpawnMask_2x2.png",
                TextureWrapMode.Clamp,
                FilterMode.Point);

            TerranGeneratedMapStatistics stats =
                map.Statistics;

            float total = stats.TotalPixels;

            float evaluatedPercent =
                stats.VegetationEvaluatedPixels /
                total * 100f;

            float memoryKilobytes =
                (total * 4f +
                 (map.SeasonalMask != null
                     ? map.SeasonalMask.Length
                     : 0)) /
                1024f;

            int visualWaterPixels =
                CountMaskAtLeast(
                    map.WaterMask,
                    128);

            int spawnBufferPixels =
                CountMaskEqual(
                    map.SpawnMask,
                    160);

            int blockedPixels =
                CountMaskEqual(
                    map.SpawnMask,
                    255);

            string hydrologyInfo =
                includeRiver
                    ? " River water=" +
                      (visualWaterPixels / total * 100f)
                          .ToString("0.0") +
                      "%, Spawn buffer=" +
                      (spawnBufferPixels / total * 100f)
                          .ToString("0.0") +
                      "%, Blocked=" +
                      (blockedPixels / total * 100f)
                          .ToString("0.0") +
                      "%."
                    : string.Empty;

            Debug.Log(
                "[Terran Optimized] " +
                layout +
                " generated in " +
                stopwatch.ElapsedMilliseconds + " ms. " +
                "Vegetation evaluated for " +
                evaluatedPercent.ToString("0.0") +
                "% of pixels. " +
                "Water=" +
                (stats.WaterPixels / total * 100f)
                    .ToString("0.0") +
                "%, Coast=" +
                (stats.CoastPixels / total * 100f)
                    .ToString("0.0") +
                "%, Land=" +
                (stats.LandPixels / total * 100f)
                    .ToString("0.0") +
                "%." +
                hydrologyInfo +
                " Runtime masks=" +
                memoryKilobytes.ToString("0") +
                " KiB.");
        }

        private static Color32[] CreateMapPreview(
            TerranGeneratedMap map)
        {
            Color32[] pixels =
                new Color32[map.Size * map.Size];

            for (int i = 0; i < pixels.Length; i++)
            {
                TerranSurfaceZone zone =
                    (TerranSurfaceZone)
                    map.SurfaceZones[i];

                if (zone == TerranSurfaceZone.Water)
                {
                    pixels[i] = WaterColor;
                    continue;
                }

                if (zone == TerranSurfaceZone.Coast)
                {
                    pixels[i] = CoastColor;
                    continue;
                }

                byte vegetation =
                    map.VegetationMask[i];

                Color32 landColor;

                if (vegetation <= 85)
                {
                    landColor = MeadowColor;
                }
                else if (vegetation <= 170)
                {
                    landColor = MixedColor;
                }
                else
                {
                    landColor = ForestColor;
                }

                float water =
                    map.WaterMask[i] / 255f;

                pixels[i] = Color32.Lerp(
                    landColor,
                    WaterColor,
                    water);
            }

            return pixels;
        }

        private static Color32[] CreateSpawnPreview(
            TerranGeneratedMap map)
        {
            Color32[] pixels =
                new Color32[map.Size * map.Size];

            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = map.SpawnMask[i];

                pixels[i] =
                    new Color32(
                        value,
                        value,
                        value,
                        255);
            }

            return pixels;
        }

        private static int CountMaskAtLeast(
            byte[] mask,
            byte threshold)
        {
            int count = 0;

            for (int i = 0; i < mask.Length; i++)
            {
                if (mask[i] >= threshold)
                {
                    count++;
                }
            }

            return count;
        }

        private static int CountMaskEqual(
            byte[] mask,
            byte value)
        {
            int count = 0;

            for (int i = 0; i < mask.Length; i++)
            {
                if (mask[i] == value)
                {
                    count++;
                }
            }

            return count;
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
            string assetPath,
            TextureWrapMode wrapMode,
            FilterMode filterMode)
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
            importer.wrapMode = wrapMode;
            importer.filterMode = filterMode;

            importer.textureCompression =
                TextureImporterCompression.Uncompressed;

            importer.alphaSource =
                TextureImporterAlphaSource.None;

            importer.SaveAndReimport();
        }
    }
}

