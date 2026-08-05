using System.Diagnostics;
using System.IO;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TerranBiomes.Editor
{
    public static class TerranNoisePreviewGenerator
    {
        private const int Size = 256;
        private const int Seed = 123456;

        private const string OutputFolder =
            "Assets/TerranBiomes/Generated";

        [MenuItem(
            "Tools/Event Horizon/Terran Biomes/Generate Periodic Noise Preview")]
        public static void Generate()
        {
            Stopwatch generationStopwatch = Stopwatch.StartNew();

            Color32[] tilePixels = GeneratePackedMask();

            generationStopwatch.Stop();

            Stopwatch previewStopwatch = Stopwatch.StartNew();

            Color32[] repeatedPixels = RepeatTwoByTwo(tilePixels);

            SaveTexture(
                tilePixels,
                Size,
                Size,
                OutputFolder + "/TerranNoiseMask_256.png",
                TextureWrapMode.Repeat);

            SaveTexture(
                repeatedPixels,
                Size * 2,
                Size * 2,
                OutputFolder + "/TerranNoiseMask_2x2.png",
                TextureWrapMode.Clamp);

            previewStopwatch.Stop();

            float macroError = CalculateMaximumSeamError(
                Seed + 11,
                3,
                3);

            float vegetationError = CalculateMaximumSeamError(
                Seed + 29,
                6,
                3);

            float moistureError = CalculateMaximumSeamError(
                Seed + 47,
                4,
                2);

            AssetDatabase.Refresh();

            Debug.Log(
                "[Terran Noise] Generated " +
                Size + "x" + Size +
                " packed mask in " +
                generationStopwatch.ElapsedMilliseconds + " ms. " +
                "Preview export/import preparation: " +
                previewStopwatch.ElapsedMilliseconds + " ms. " +
                "Maximum mathematical seam errors: " +
                "R=" + macroError.ToString("0.000000") + ", " +
                "G=" + vegetationError.ToString("0.000000") + ", " +
                "B=" + moistureError.ToString("0.000000"));
        }

        private static Color32[] GeneratePackedMask()
        {
            Color32[] pixels = new Color32[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                float v = (y + 0.5f) / Size;

                for (int x = 0; x < Size; x++)
                {
                    float u = (x + 0.5f) / Size;

                    float macro = PeriodicPerlinNoise2D.Fractal(
                        u,
                        v,
                        Seed + 11,
                        3,
                        3);

                    float vegetation = PeriodicPerlinNoise2D.Fractal(
                        u,
                        v,
                        Seed + 29,
                        6,
                        3);

                    float moisture = PeriodicPerlinNoise2D.Fractal(
                        u,
                        v,
                        Seed + 47,
                        4,
                        2);

                    pixels[y * Size + x] = new Color(
                        macro,
                        vegetation,
                        moisture,
                        1f);
                }
            }

            return pixels;
        }

        private static Color32[] RepeatTwoByTwo(Color32[] source)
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

        private static float CalculateMaximumSeamError(
            int seed,
            int period,
            int octaves)
        {
            const int samples = 128;
            float maximumError = 0f;

            for (int i = 0; i <= samples; i++)
            {
                float position = i / (float)samples;

                float horizontalError = Mathf.Abs(
                    PeriodicPerlinNoise2D.Fractal(
                        0f,
                        position,
                        seed,
                        period,
                        octaves) -
                    PeriodicPerlinNoise2D.Fractal(
                        1f,
                        position,
                        seed,
                        period,
                        octaves));

                float verticalError = Mathf.Abs(
                    PeriodicPerlinNoise2D.Fractal(
                        position,
                        0f,
                        seed,
                        period,
                        octaves) -
                    PeriodicPerlinNoise2D.Fractal(
                        position,
                        1f,
                        seed,
                        period,
                        octaves));

                maximumError = Mathf.Max(
                    maximumError,
                    horizontalError,
                    verticalError);
            }

            return maximumError;
        }

        private static void SaveTexture(
            Color32[] pixels,
            int width,
            int height,
            string assetPath,
            TextureWrapMode wrapMode)
        {
            string projectRoot =
                Directory.GetParent(Application.dataPath).FullName;

            string absolutePath = Path.Combine(
                projectRoot,
                assetPath.Replace(
                    '/',
                    Path.DirectorySeparatorChar));

            string directory = Path.GetDirectoryName(absolutePath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Texture2D texture = new Texture2D(
                width,
                height,
                TextureFormat.RGBA32,
                false,
                true);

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
                AssetImporter.GetAtPath(assetPath) as TextureImporter;

            if (importer == null)
            {
                Debug.LogWarning(
                    "[Terran Noise] Unable to configure " +
                    assetPath);

                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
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
