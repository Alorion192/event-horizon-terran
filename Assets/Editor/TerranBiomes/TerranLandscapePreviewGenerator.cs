using System.Diagnostics;
using System.IO;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TerranBiomes.Editor
{
    public static class TerranLandscapePreviewGenerator
    {
        private const int Size = 256;
        private const int Seed = 271828;

        private const string OutputFolder =
            "Assets/TerranBiomes/Generated";

        private static readonly TerranVegetationProfile[] Profiles =
        {
            TerranVegetationProfile.Meadow,
            TerranVegetationProfile.Mixed,
            TerranVegetationProfile.Forest
        };

        [MenuItem(
            "Tools/Event Horizon/Terran Biomes/" +
            "Generate Vegetation Profiles Preview")]
        public static void Generate()
        {
            foreach (TerranVegetationProfile profile in Profiles)
            {
                GenerateProfile(profile);
            }

            AssetDatabase.Refresh();
        }

        private static void GenerateProfile(
            TerranVegetationProfile profile)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();

            Color32[] pixels =
                TerranLandscapeMapGenerator
                    .GenerateContinentalSummer(
                        Size,
                        Seed,
                        profile,
                        out TerranLandscapeStatistics statistics);

            stopwatch.Stop();

            Color32[] repeatedPixels =
                RepeatTwoByTwo(pixels);

            string name =
                "Terran" + profile + "Summer";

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

            float meadowPercent =
                statistics.MeadowPixels / total * 100f;

            float mixedPercent =
                statistics.MixedPixels / total * 100f;

            float forestPercent =
                statistics.ForestPixels / total * 100f;

            Debug.Log(
                "[Terran Landscape] " +
                profile +
                " generated in " +
                stopwatch.ElapsedMilliseconds + " ms. " +
                "Meadow=" +
                meadowPercent.ToString("0.0") + "%, " +
                "Mixed=" +
                mixedPercent.ToString("0.0") + "%, " +
                "Forest=" +
                forestPercent.ToString("0.0") + "%.");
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
                    "[Terran Landscape] Unable to configure " +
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
