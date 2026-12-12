using System;
using UnityEngine;

namespace TerranBiomes.Procedural
{
    internal static class VolcanicSurfaceTextureBuilder
    {
        private const int Size = 512;
        internal const int SpawnMaskSize = Size / 2;
        // The shader's maximum edge offset and antialiasing can reveal lava before alpha reaches 0.5.
        private const byte MagmaEdge = 75;
        private const int PlateCount = 6;
        private static readonly Color Basalt = new Color32(31, 31, 36, 255);
        private static readonly Color Ash = new Color32(104, 93, 82, 255);
        private static readonly Color BakedRock = new Color32(108, 61, 42, 255);
        private static readonly Color SulfurDust = new Color32(120, 106, 69, 255);
        private static readonly Color SulfurCrust = new Color32(191, 170, 94, 255);
        private static readonly Color BleachedStone = new Color32(183, 174, 135, 255);

        public static Texture2D Build(int seed, RockyTerrainStyle biome, out byte[] spawnMask)
        {
            var pixels = BuildPixels(seed, biome);
            spawnMask = BuildSpawnMask(pixels);
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = $"Volcanic surface {biome} · {seed}",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            try
            {
                texture.SetPixels32(pixels);
                texture.Apply(true, true);
                return texture;
            }
            catch
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }

        internal static byte[] BuildSpawnMask(Color32[] pixels)
        {
            var mask = new byte[SpawnMaskSize * SpawnMaskSize];
            for (int y = 0; y < SpawnMaskSize; y++)
            for (int x = 0; x < SpawnMaskSize; x++)
                if (TouchesMagma(pixels, 2 * x, 2 * y))
                    mask[y * SpawnMaskSize + x] = byte.MaxValue;

            return mask;
        }

        private static bool TouchesMagma(Color32[] pixels, int x, int y)
        {
            // Pool each 2x2 block and its bilinear neighbors, including across tile edges.
            for (int dy = -1; dy <= 2; dy++)
            for (int dx = -1; dx <= 2; dx++)
                if (pixels[Index(x + dx, y + dy)].a >= MagmaEdge)
                    return true;

            return false;
        }

        internal static Color32[] BuildPixels(int seed, RockyTerrainStyle biome)
        {
            var random = new System.Random(unchecked(seed + 4817));
            var plates = new Vector2[PlateCount * PlateCount];
            for (int i = 0; i < plates.Length; i++)
                plates[i] = new Vector2(0.13f + (float)random.NextDouble() * 0.74f,
                    0.13f + (float)random.NextDouble() * 0.74f);

            var landCenter = new Vector2((float)random.NextDouble(), (float)random.NextDouble());
            float landAspect = (float)random.NextDouble();
            var landRadii = new Vector2(Mathf.Lerp(0.31f, 0.40f, landAspect), Mathf.Lerp(0.41f, 0.32f, landAspect));
            var heights = new float[Size * Size];
            var pixels = new Color32[heights.Length];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size;
                float v = (y + 0.5f) / Size;
                float warpX = PeriodicPerlinNoise2D.Fractal(u, v, unchecked(seed + 2801), 5, 2) - 0.5f;
                float warpY = PeriodicPerlinNoise2D.Fractal(u, v, unchecked(seed + 6131), 5, 2) - 0.5f;
                float grain = PeriodicPerlinNoise2D.Fractal(u, v, unchecked(seed + 22157), 24, 2);
                float fracturedU = (u + 0.23f * warpX + 0.043f * (grain - 0.5f)) * PlateCount;
                float fracturedV = (v + 0.23f * warpY - 0.033f * (grain - 0.5f)) * PlateCount;
                float edge = PlateEdge(plates, fracturedU, fracturedV);

                float hill = PeriodicPerlinNoise2D.Fractal(u, v, unchecked(seed + 11243), 3, 3);
                float heat = PeriodicPerlinNoise2D.Fractal(u, v, unchecked(seed + 31069), 3, 2);
                var (rock, height, lavaDistance) = biome switch
                {
                    RockyTerrainStyle.LavaOcean => OceanSurface(seed, u, v, warpX, warpY, grain, hill, edge, landCenter, landRadii),
                    RockyTerrainStyle.CoolingCrust => CooledSurface(u, v, warpX, warpY, grain, hill, heat, edge),
                    RockyTerrainStyle.SulfurFields => SulfurSurface(seed, u, v, warpX, warpY, grain, hill, heat, edge),
                    _ => RiftSurface(seed, u, v, grain, hill, heat, edge)
                };
                // Alpha is a signed distance field. The shader resolves the edge at the current zoom.
                rock.a = Mathf.Clamp01(0.5f + lavaDistance * 8.0f);
                int index = y * Size + x;
                heights[index] = height;
                pixels[index] = rock;
            }

            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int index = y * Size + x;
                float dx = heights[Index(x + 1, y)] - heights[Index(x - 1, y)];
                float dy = heights[Index(x, y + 1)] - heights[Index(x, y - 1)];
                float light = Mathf.Clamp(1f + (-0.55f * dx + 0.83f * dy) * Size * 0.056f, 0.63f, 1.34f);
                Color rock = pixels[index];
                Color surface = rock * light;
                surface.a = rock.a;
                pixels[index] = surface;
            }

            return pixels;
        }

        private static (Color, float, float) RiftSurface(int seed, float u, float v, float grain, float hill, float heat, float edge)
        {
            float active = Smooth(0.455f, 0.67f, heat + (grain - 0.5f) * 0.26f);
            float openRock = Smooth(0.29f, 0.71f, grain);
            float width = Mathf.Lerp(0.010f, 0.047f, active) * Mathf.Lerp(0.49f, 1.46f, openRock);
            float wall = 1f - Smooth(width * 0.70f, width + 0.047f, edge);
            float rimDistance = edge + (grain - 0.5f) * 0.061f;
            float ledge = Smooth(width * 0.80f, width + 0.027f, rimDistance) *
                (1f - Smooth(width + 0.035f, width + 0.109f, rimDistance));
            float raisedCrust = ledge * Mathf.Lerp(0.34f, 1f, openRock);
            float hollow = 1f - Smooth(0.01f, 0.16f, rimDistance);
            float height = hill * 0.44f + grain * 0.10f - hollow * 0.020f
                - wall * Mathf.Lerp(0.014f, 0.033f, active) + raisedCrust * 0.022f;
            Color rock = Color.Lerp(Basalt, Ash, Smooth(0.32f, 0.72f, hill + (grain - 0.5f) * 0.50f));
            rock *= 1f - hollow * 0.18f - wall * 0.14f;
            rock = Color.Lerp(rock, BakedRock, hollow * active * 0.30f);
            float lavaDistance = Mathf.Min(width - edge, (active - 0.29f) * 0.10f);
            if (lavaDistance > -0.018f && width > 0.026f)
            {
                float crust = PeriodicPerlinNoise2D.Fractal(u, v, unchecked(seed + 43117), 68, 2);
                float islands = Smooth(0.563f, 0.702f, crust) * Smooth(0.026f, 0.047f, width);
                lavaDistance -= 0.069f * islands * Smooth(-0.018f, 0.011f, lavaDistance);
            }
            return (rock, height, lavaDistance);
        }

        private static (Color, float, float) OceanSurface(int seed, float u, float v, float warpX, float warpY,
            float grain, float hill, float edge, Vector2 center, Vector2 radii)
        {
            // A broad basalt landmass always leaves a dry interior for exploration targets.
            float x = Mathf.Repeat(u - center.x + warpX * 0.45f + 0.5f, 1f) - 0.5f;
            float y = Mathf.Repeat(v - center.y + warpY * 0.45f + 0.5f, 1f) - 0.5f;
            float shelf = (new Vector2(x / radii.x, y / radii.y).magnitude - 1f) * 0.28f;
            float coast = shelf + (hill - 0.5f) * 0.083f + (grain - 0.5f) * 0.045f;
            float lavaDistance = coast;
            if (coast > -0.02f)
            {
                float cluster = PeriodicPerlinNoise2D.Fractal(u + 0.13f * warpY, v + 0.16f * warpX, unchecked(seed + 78119), 10, 2);
                lavaDistance = Mathf.Min(lavaDistance, (0.672f - cluster) * 0.29f);
            }

            float drop = Smooth(-0.048f, 0.012f, lavaDistance);
            float ridge = Smooth(-0.081f, -0.044f, lavaDistance) * (1f - drop);
            float clefts = 1f - Smooth(0.016f, 0.094f, edge);
            float height = hill * 0.37f + grain * 0.086f - 0.14f * drop + 0.035f * ridge - clefts * 0.022f;
            Color rock = Color.Lerp(Basalt, Ash, Smooth(0.31f, 0.72f, hill + (grain - 0.5f) * 0.46f));
            rock = Color.Lerp(rock, BakedRock, ridge * 0.24f);
            rock *= 1f - drop * 0.26f - clefts * 0.14f;
            return (rock, height, lavaDistance);
        }

        private static (Color, float, float) CooledSurface(float u, float v, float warpX, float warpY,
            float grain, float hill, float heat, float edge)
        {
            float foldPhase = 6.2831853f * (v * 13f + u * 5f + 2.7f * warpY - 0.88f * warpX + 1.35f * (hill - 0.5f));
            float folds = Smooth(0.25f, 0.94f, 0.5f + 0.5f * Mathf.Sin(foldPhase));
            float flows = folds * Smooth(0.28f, 0.62f, hill + (grain - 0.5f) * 0.18f);
            float seams = 1f - Smooth(0.012f, 0.085f, edge + (grain - 0.50f) * 0.05f);
            float height = hill * 0.28f + grain * 0.074f + flows * 0.038f - seams * 0.024f;
            float ash = Smooth(0.32f, 0.70f, hill + (grain - 0.50f) * 0.53f + flows * 0.12f);
            Color rock = Color.Lerp(new Color32(30, 30, 36, 255), new Color32(92, 83, 80, 255), ash);
            rock *= 1f - seams * 0.25f + flows * 0.12f;
            return (rock, height, CoolingFractureDistance(grain, heat, edge));
        }

        private static (Color, float, float) SulfurSurface(int seed, float u, float v, float warpX, float warpY,
            float grain, float hill, float heat, float edge)
        {
            // Fumaroles use the cooling fissures that determine objective placement.
            float ventDistance = CoolingFractureDistance(grain, heat, edge);
            float deposits = PeriodicPerlinNoise2D.Fractal(u + 0.23f * warpX, v + 0.19f * warpY,
                unchecked(seed + 12917), 6, 3);
            float floor = deposits + (grain - 0.50f) * 0.29f + (0.50f - hill) * 0.19f;
            float nearVent = Smooth(-0.027f, -0.003f, ventDistance);
            float crust = Smooth(0.530f, 0.615f, floor + 0.038f * nearVent);
            float shelf = Smooth(0.487f, 0.543f, floor) * (1f - crust);
            float chips = Smooth(0.34f, 0.68f, grain);
            float clefts = 1f - Smooth(0.015f, 0.105f, edge + (grain - 0.50f) * 0.045f);
            float height = hill * 0.34f + grain * 0.076f - clefts * 0.022f + crust * 0.015f + shelf * 0.009f;
            Color sulfur = Color.Lerp(SulfurDust, SulfurCrust, Mathf.Lerp(0.72f, 1f, chips));
            Color basalt = Color.Lerp(Basalt, Ash, Smooth(0.32f, 0.72f, hill + (grain - 0.50f) * 0.49f));
            basalt *= 1f - clefts * 0.16f;
            Color rock = Color.Lerp(basalt * new Color(0.90f, 0.94f, 1.05f), SulfurDust, shelf * 0.63f);
            rock = Color.Lerp(rock, sulfur, crust);
            rock = Color.Lerp(rock, BleachedStone, nearVent * Mathf.Lerp(0.34f, 0.67f, chips));
            return (rock, height, ventDistance);
        }

        private static float CoolingFractureDistance(float grain, float heat, float edge)
        {
            float hot = heat + (grain - 0.5f) * 0.20f;
            return Mathf.Min(Mathf.Lerp(-0.011f, 0.010f, Smooth(0.55f, 0.69f, hot)) - edge * 1.3f,
                (hot - 0.563f) * 0.37f);
        }

        private static float PlateEdge(Vector2[] plates, float x, float y)
        {
            int column = Mathf.FloorToInt(x);
            int row = Mathf.FloorToInt(y);
            float firstDistance = float.PositiveInfinity;
            float secondDistance = float.PositiveInfinity;
            Vector2 first = Vector2.zero;
            Vector2 second = Vector2.zero;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int px = column + dx;
                int py = row + dy;
                int wrappedX = (px % PlateCount + PlateCount) % PlateCount;
                int wrappedY = (py % PlateCount + PlateCount) % PlateCount;
                Vector2 center = plates[wrappedY * PlateCount + wrappedX];
                var delta = new Vector2(px + center.x - x, py + center.y - y);
                float distance = delta.sqrMagnitude;
                if (distance < firstDistance)
                {
                    secondDistance = firstDistance;
                    second = first;
                    firstDistance = distance;
                    first = delta;
                }
                else if (distance < secondDistance)
                {
                    secondDistance = distance;
                    second = delta;
                }
            }

            // Distance to the bisector between the two nearby plates.
            return (secondDistance - firstDistance) / (2f * (second - first).magnitude);
        }

        private static float Smooth(float start, float end, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

        private static int Index(int x, int y) => (y & (Size - 1)) * Size + (x & (Size - 1));
    }
}
