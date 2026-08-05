using System.Diagnostics;
using System.IO;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TerranBiomes.Editor
{
    public static class TerranCombinedPreviewGenerator
    {
        private const int Size = 256;
        private const int Seed = 1618033;

        private const string OutputFolder =
            "Assets/TerranBiomes/Generated";

        private static readonly Color32 WaterColor =
            new Color32(38, 91, 116, 255);

        private static readonly Color32 CoastColor =
            new Color32(157, 145, 83, 255);

        private static readonly TerranWorldLayout[] Layouts =
        {
            TerranWorldLayout.Continental,
            TerranWorldLayout.Island
        };

        [MenuItem(
            "Tools/Event Horizon/Terran Biomes/" +
            "Generate Combined Terran Preview")]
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

            Color32[] vegetationPixels =
                TerranLandscapeMapGenerator
                    .GenerateContinentalSummer(
                        Size,
                        Seed + 101,
                        TerranVegetationProfile.Mixed,
                        out TerranLandscapeStatistics vegetationStats);

            byte[] zones =
                TerranWorldLayoutMapGenerator.GenerateZoneMap(
                    Size,
                    Seed + 7919,
                    layout,
                    out TerranWorldLayoutStatistics layoutStats);

            Color32[] combinedPixels =
                Compose(vegetationPixels, zones);

            stopwatch.Stop();

            Color32[] repeatedPixels =
                RepeatTwoByTwo(combinedPixels);

            string name =
                "TerranCombinedMixed" + layout;

            SaveTexture(
                combinedPixels,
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

            float totalLayout = layoutStats.TotalPixels;

            float waterPercent =
                layoutStats.WaterPixels /
                totalLayout * 100f;

            float coastPercent =
                layoutStats.CoastPixels /
                totalLayout * 100f;

            float landPercent =
                layoutStats.LandPixels /
                totalLayout * 100f;

            Debug.Log(
                "[Terran Combined] " +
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

        private static Color32[] Compose(
            Color32[] vegetationPixels,
            byte[] zones)
        {
            Color32[] combined =
                new Color32[vegetationPixels.Length];

            for (int i = 0; i < combined.Length; i++)
            {
                TerranSurfaceZone zone =
                    (TerranSurfaceZone)zones[i];

                switch (zone)
                {
                    case TerranSurfaceZone.Water:
                        combined[i] = WaterColor;
                        break;

                    case TerranSurfaceZone.Coast:
                        combined[i] = CoastColor;
                        break;

                    default:
                        combined[i] = vegetationPixels[i];
                        break;
                }
            }

            return combined;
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
                    "[Terran Combined] Unable to configure " +
                    assetPath);

                return;
            }

            importer.textureType =
                TextureImporterType.Default;

            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = wrapMode;
            importer.filterMode = FilterMode.Bilinear;

            importer.textureCompression =
                TextureImporterCompression.Uncompressed;

            importer.alphaSource =
                TextureImporterAlphaSource.None;

            importer.SaveAndReimport();
        }
    }
}
