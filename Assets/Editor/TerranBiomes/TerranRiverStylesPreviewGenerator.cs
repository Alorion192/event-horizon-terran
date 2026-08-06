using System.Diagnostics;
using System.IO;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TerranBiomes.Editor
{
    public static class TerranRiverStylesPreviewGenerator
    {
        private const int Size = 256;
        private const int Seed = 8675309;

        private const string OutputFolder =
            "Assets/TerranBiomes/Generated";

        private static readonly Color32 LandColor =
            new Color32(72, 116, 54, 255);

        private static readonly Color32 WaterColor =
            new Color32(42, 109, 143, 255);

        private static readonly TerranRiverStyle[] Styles =
        {
            TerranRiverStyle.Calm,
            TerranRiverStyle.Meandering,
            TerranRiverStyle.Basin
        };

        [MenuItem(
            "Tools/Event Horizon/Terran Biomes/" +
            "Generate River Styles Preview")]
        public static void Generate()
        {
            foreach (TerranRiverStyle style in Styles)
            {
                GenerateStyle(style);
            }

            AssetDatabase.Refresh();
        }

        private static void GenerateStyle(
            TerranRiverStyle style)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            TerranRiverMap river =
                TerranRiverMapGenerator.Generate(
                    Size,
                    Seed,
                    style);

            stopwatch.Stop();

            Color32[] visual =
                CreateVisualPreview(river);

            Color32[] spawn =
                CreateSpawnPreview(river);

            string baseName =
                "TerranRiver_" + style;

            SaveTexture(
                RepeatTwoByTwo(visual),
                Size * 2,
                Size * 2,
                OutputFolder +
                "/" + baseName + "_2x2.png",
                FilterMode.Bilinear);

            SaveTexture(
                RepeatTwoByTwo(spawn),
                Size * 2,
                Size * 2,
                OutputFolder +
                "/" + baseName +
                "_SpawnMask_2x2.png",
                FilterMode.Point);

            float total = Size * Size;

            Debug.Log(
                "[Terran River Style] " +
                style +
                " generated in " +
                stopwatch.ElapsedMilliseconds +
                " ms. Water=" +
                (river.Statistics.WaterPixels /
                 total * 100f).ToString("0.0") +
                "%, Buffer=" +
                (river.Statistics.SpawnBufferPixels /
                 total * 100f).ToString("0.0") +
                "%, Blocked=" +
                (river.Statistics.SpawnBlockedPixels /
                 total * 100f).ToString("0.0") +
                "%.");
        }

        private static Color32[] CreateVisualPreview(
            TerranRiverMap river)
        {
            Color32[] pixels =
                new Color32[river.Size * river.Size];

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Color32.Lerp(
                    LandColor,
                    WaterColor,
                    river.WaterMask[i] / 255f);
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
                byte value = river.SpawnMask[i];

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

                    repeated[y * repeatedSize + x] =
                        source[sourceY * Size + sourceX];
                }
            }

            return repeated;
        }

        private static void SaveTexture(
            Color32[] pixels,
            int width,
            int height,
            string assetPath,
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

            Directory.CreateDirectory(
                Path.GetDirectoryName(absolutePath));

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
            importer.filterMode = filterMode;

            importer.textureCompression =
                TextureImporterCompression.Uncompressed;

            importer.alphaSource =
                TextureImporterAlphaSource.None;

            importer.SaveAndReimport();
        }
    }
}
