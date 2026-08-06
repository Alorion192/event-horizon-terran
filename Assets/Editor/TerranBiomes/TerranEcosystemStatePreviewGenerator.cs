using System.IO;
using TerranBiomes.Procedural;
using UnityEditor;
using UnityEngine;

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
            "Generate Ecosystem States Preview")]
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
            TerranGeneratedMap map =
                TerranMapGenerator.Generate(
                    Size,
                    Seed,
                    TerranWorldLayout.Continental,
                    TerranVegetationProfile.Mixed,
                    true,
                    state);

            TerranStatePalette palette =
                TerranStatePalette.Get(state);

            Color32[] pixels =
                CreatePreview(map, palette);

            SaveTexture(
                RepeatTwoByTwo(pixels),
                Size * 2,
                Size * 2,
                OutputFolder +
                "/TerranState_" +
                state +
                "_2x2.png");
        }

        private static Color32[] CreatePreview(
            TerranGeneratedMap map,
            TerranStatePalette palette)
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
                    pixels[i] = palette.Water;
                    continue;
                }

                if (zone == TerranSurfaceZone.Coast)
                {
                    pixels[i] = palette.Coast;
                    continue;
                }

                byte vegetation =
                    map.VegetationMask[i];

                Color32 landColor;

                if (vegetation == 0)
                {
                    landColor = palette.Ground;
                }
                else if (vegetation <= 85)
                {
                    landColor = palette.Meadow;
                }
                else if (vegetation <= 170)
                {
                    landColor = palette.Mixed;
                }
                else
                {
                    landColor = palette.Forest;
                }

                float water =
                    map.WaterMask[i] / 255f;

                pixels[i] = Color32.Lerp(
                    landColor,
                    palette.Water,
                    water);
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
