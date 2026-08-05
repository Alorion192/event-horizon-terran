using System.Diagnostics;
using System.IO;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TerranBiomes.Editor
{
    public static class TerranWorldLayoutPreviewGenerator
    {
        private const int Size = 256;
        private const int Seed = 314159;

        private const string OutputFolder =
            "Assets/TerranBiomes/Generated";

        private static readonly Color32 WaterColor =
            new Color32(38, 91, 116, 255);

        private static readonly Color32 CoastColor =
            new Color32(158, 151, 89, 255);

        private static readonly Color32 LandColor =
            new Color32(80, 128, 58, 255);

        private static readonly TerranWorldLayout[] Layouts =
        {
            TerranWorldLayout.Continental,
            TerranWorldLayout.Island
        };

        [MenuItem(
            "Tools/Event Horizon/Terran Biomes/" +
            "Generate World Layout Preview")]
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
            Stopwatch stopwatch = Stopwatch.StartNew();

            byte[] zones =
                TerranWorldLayoutMapGenerator.GenerateZoneMap(
                    Size,
                    Seed,
                    layout,
                    out TerranWorldLayoutStatistics statistics);

            stopwatch.Stop();

            Color32[] pixels = CreatePreviewPixels(zones);
            Color32[] repeatedPixels =
                RepeatTwoByTwo(pixels);

            string name = "Terran" + layout + "Layout";

            SaveTexture(
                pixels,
                Size,
                Size,
                OutputFolder + "/" + name + "_256.png",
                TextureWrapMode.Repeat);

            SaveTexture(
                repeatedPixels,
                Size * 2,
                Size * 2,
                OutputFolder + "/" + name + "_2x2.png",
                TextureWrapMode.Clamp);

            float total = statistics.TotalPixels;

            float waterPercent =
                statistics.WaterPixels / total * 100f;

            float coastPercent =
                statistics.CoastPixels / total * 100f;

            float landPercent =
                statistics.LandPixels / total * 100f;

            Debug.Log(
                "[Terran Layout] " +
                layout +
                " generated in " +
                stopwatch.ElapsedMilliseconds + " ms. " +
                "Water=" +
                waterPercent.ToString("0.0") + "%, " +
                "Coast=" +
                coastPercent.ToString("0.0") + "%, " +
                "Land=" +
                landPercent.ToString("0.0") + "%.");
        }

        private static Color32[] CreatePreviewPixels(
            byte[] zones)
        {
            Color32[] pixels =
                new Color32[zones.Length];

            for (int i = 0; i < zones.Length; i++)
            {
                TerranSurfaceZone zone =
                    (TerranSurfaceZone)zones[i];

                switch (zone)
                {
                    case TerranSurfaceZone.Water:
                        pixels[i] = WaterColor;
                        break;

                    case TerranSurfaceZone.Coast:
                        pixels[i] = CoastColor;
                        break;

                    default:
                        pixels[i] = LandColor;
                        break;
                }
            }

            return pixels;
        }

        private static Color32[] RepeatTwoByTwo(
            Color32[] source)
        {
            int repeatedSize = Size * 2;

            Color32[] repeated =
                new Color32[repeatedSize * repeatedSize];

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
            TextureWrapMode wrapMode)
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
                Debug.LogWarning(
                    "[Terran Layout] Unable to configure " +
                    assetPath);

                return;
            }

            importer.textureType =
                TextureImporterType.Default;

            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = wrapMode;
            importer.filterMode = FilterMode.Point;

            importer.textureCompression =
                TextureImporterCompression.Uncompressed;

            importer.alphaSource =
                TextureImporterAlphaSource.None;

            importer.SaveAndReimport();
        }
    }
}
