using System.Diagnostics;
using System.IO;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TerranBiomes.Editor
{
    public static class TerranSeasonalMaskPreviewGenerator
    {
        private const int Size = 128;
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
            "Generate Seasonal Masks Preview")]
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

            TerranSeasonalMask mask =
                TerranSeasonalMaskGenerator.Generate(
                    Size,
                    Seed,
                    state);

            stopwatch.Stop();

            Color32[] pixels =
                CreatePreview(mask);

            SaveTexture(
                RepeatTwoByTwo(pixels),
                Size * 2,
                Size * 2,
                OutputFolder +
                "/TerranSeasonMask_" +
                state +
                "_2x2.png");

            TerranSeasonalMaskStatistics stats =
                mask.Statistics;

            float activePercent =
                stats.ActivePixels /
                (float)stats.TotalPixels *
                100f;

            float averageIntensity =
                stats.IntensitySum /
                (float)stats.TotalPixels /
                255f *
                100f;

            Debug.Log(
                "[Terran Seasonal Mask] " +
                state +
                " generated in " +
                stopwatch.ElapsedMilliseconds +
                " ms. Active=" +
                activePercent.ToString("0.0") +
                "%, Average intensity=" +
                averageIntensity.ToString("0.0") +
                "%.");
        }

        private static Color32[] CreatePreview(
            TerranSeasonalMask mask)
        {
            Color32[] pixels =
                new Color32[mask.Size * mask.Size];

            Color32 background =
                new Color32(20, 24, 20, 255);

            Color32 accent =
                GetAccent(mask.State);

            for (int i = 0; i < pixels.Length; i++)
            {
                float intensity =
                    mask.Values[i] / 255f;

                pixels[i] = Color32.Lerp(
                    background,
                    accent,
                    intensity);
            }

            return pixels;
        }

        private static Color32 GetAccent(
            TerranEcosystemState state)
        {
            switch (state)
            {
                case TerranEcosystemState.Winter:
                    return new Color32(
                        213, 228, 235, 255);

                case TerranEcosystemState.Blooming:
                    return new Color32(
                        218, 172, 116, 255);

                case TerranEcosystemState.Withering:
                    return new Color32(
                        157, 104, 50, 255);

                default:
                    return new Color32(
                        20, 24, 20, 255);
            }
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

