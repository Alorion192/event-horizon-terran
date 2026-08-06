using System.Diagnostics;
using System.IO;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TerranBiomes.Editor
{
    public static class TerranRiverPreviewGenerator
    {
        private const int Size = 256;
        private const int Seed = 8675309;

        private const string OutputFolder =
            "Assets/TerranBiomes/Generated";

        private static readonly Color32 LandColor =
            new Color32(72, 116, 54, 255);

        private static readonly Color32 WaterColor =
            new Color32(42, 109, 143, 255);

        [MenuItem(
            "Tools/Event Horizon/Terran Biomes/" +
            "Generate Procedural River Preview")]
        public static void Generate()
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            TerranRiverMap river =
                TerranRiverMapGenerator.Generate(
                    Size,
                    Seed);

            stopwatch.Stop();

            Color32[] visualPixels =
                CreateVisualPreview(river);

            Color32[] spawnPixels =
                CreateSpawnPreview(river);

            SaveTexture(
                visualPixels,
                Size,
                Size,
                OutputFolder +
                "/TerranRiver_256.png",
                TextureWrapMode.Repeat,
                FilterMode.Bilinear);

            SaveTexture(
                RepeatTwoByTwo(visualPixels),
                Size * 2,
                Size * 2,
                OutputFolder +
                "/TerranRiver_2x2.png",
                TextureWrapMode.Clamp,
                FilterMode.Bilinear);

            SaveTexture(
                RepeatTwoByTwo(spawnPixels),
                Size * 2,
                Size * 2,
                OutputFolder +
                "/TerranRiver_SpawnMask_2x2.png",
                TextureWrapMode.Clamp,
                FilterMode.Point);

            float total = Size * Size;

            TerranRiverStatistics stats =
                river.Statistics;

            Debug.Log(
                "[Terran River] Generated " +
                Size + "x" + Size +
                " seamless river in " +
                stopwatch.ElapsedMilliseconds + " ms. " +
                "Water=" +
                (stats.WaterPixels / total * 100f)
                    .ToString("0.0") +
                "%, Spawn buffer=" +
                (stats.SpawnBufferPixels / total * 100f)
                    .ToString("0.0") +
                "%, Blocked=" +
                (stats.SpawnBlockedPixels / total * 100f)
                    .ToString("0.0") +
                "%.");
        }

        private static Color32[] CreateVisualPreview(
            TerranRiverMap river)
        {
            Color32[] pixels =
                new Color32[river.Size * river.Size];

            for (int i = 0; i < pixels.Length; i++)
            {
                float water =
                    river.WaterMask[i] / 255f;

                pixels[i] = Color32.Lerp(
                    LandColor,
                    WaterColor,
                    water);
            }

            return pixels;
        }

        private static Color32[] CreateSpawnPreview(
            TerranRiverMap river)
        {
            Color32[] pixels =
                new Color32[river.Size * river.Size];

            for (int i = 0; i < pixels.Length; i++)
            {
                byte value =
                    river.SpawnMask[i];

                pixels[i] = new Color32(
                    value,
                    value,
                    value,
                    255);
            }

            return pixels;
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
