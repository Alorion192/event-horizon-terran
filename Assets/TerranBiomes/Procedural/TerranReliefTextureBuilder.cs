using UnityEngine;

namespace TerranBiomes.Procedural
{
    internal static class TerranReliefTextureBuilder
    {
        private const int AtlasSize = 128;
        private const int StoneCount = 118;

        public static Texture2D Build(TerranGeneratedMap map)
        {
            var pixels = BuildPixels(map.Seed);
            var texture = new Texture2D(AtlasSize, AtlasSize, TextureFormat.RGBA32, true, true)
            {
                name = "Terran Relief " + map.Seed,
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
                Object.Destroy(texture);
                throw;
            }
        }

        internal static Color32[] BuildPixels(int seed)
        {
            var elevations = new float[AtlasSize * AtlasSize];
            var pixels = new Color32[elevations.Length];
            for (int y = 0; y < AtlasSize; y++)
            for (int x = 0; x < AtlasSize; x++)
            {
                float u = (x + 0.5f) / AtlasSize;
                float v = (y + 0.5f) / AtlasSize;
                elevations[y * AtlasSize + x] =
                    PeriodicPerlinNoise2D.Fractal(u, v, unchecked(seed + 29173), 3, 2, 0.33f);
            }

            for (int y = 0; y < AtlasSize; y++)
            for (int x = 0; x < AtlasSize; x++)
            {
                int index = y * AtlasSize + x;
                float dx = (elevations[Index(x + 1, y)] - elevations[Index(x - 1, y)]) * (AtlasSize * 0.10f);
                float dy = (elevations[Index(x, y + 1)] - elevations[Index(x, y - 1)]) * (AtlasSize * 0.10f);
                float light = 0.5f + (0.60f * dx - 0.80f * dy) / Mathf.Sqrt(1f + dx * dx + dy * dy);

                float u = (x + 0.5f) / AtlasSize;
                float v = (y + 0.5f) / AtlasSize;
                float rock = PeriodicPerlinNoise2D.Fractal(u, v, unchecked(seed + 36433), 10, 2, 0.37f);
                rock += (elevations[index] - 0.5f) * 0.17f;
                float edgeNoise = PeriodicPerlinNoise2D.Fractal(u, v, unchecked(seed + 48119), 34, 1);
                rock += (edgeNoise - 0.5f) * 0.30f;
                // Keep the low values around each outcrop so loose stones can extend into the grass.
                float scree = Mathf.InverseLerp(0.543f, 0.690f, rock);
                pixels[index] = new Color32(ToByte(light), ToByte(scree), 0, 0);
            }

            // R/G are sampled across the map. B/A form a separate repeatable tile of shaded stones.
            DrawStones(pixels, seed);
            return pixels;
        }

        private static void DrawStones(Color32[] pixels, int seed)
        {
            var random = new System.Random(unchecked(seed + 1747));
            for (int i = 0; i < StoneCount; i++)
            {
                float radius = Mathf.Lerp(0.94f, 3.8f, Mathf.Pow((float)random.NextDouble(), 2.4f));
                float width = radius * Mathf.Lerp(0.62f, 1.0f, (float)random.NextDouble());
                float rotation = (float)random.NextDouble() * 2f * Mathf.PI;
                var axis = new Vector2(Mathf.Cos(rotation), Mathf.Sin(rotation));
                var center = new Vector2((float)random.NextDouble() * AtlasSize,
                    (float)random.NextDouble() * AtlasSize);
                float baseLight = Mathf.Lerp(0.55f, 0.84f, (float)random.NextDouble());
                PaintStone(pixels, center, axis, radius, width, baseLight);
            }
        }

        private static void PaintStone(
            Color32[] pixels, Vector2 center, Vector2 axis, float radius, float width, float baseLight)
        {
            float reach = radius * 1.45f;
            float feather = Mathf.Min(0.55f, 0.65f / width);
            int left = Mathf.FloorToInt(center.x - reach);
            int right = Mathf.FloorToInt(center.x + reach);
            int bottom = Mathf.FloorToInt(center.y - reach);
            int top = Mathf.FloorToInt(center.y + reach);
            for (int y = bottom; y <= top; y++)
            for (int x = left; x <= right; x++)
            {
                float dx = x + 0.5f - center.x;
                float dy = y + 0.5f - center.y;
                float along = Mathf.Abs(dx * axis.x + dy * axis.y) / radius;
                float across = Mathf.Abs(dy * axis.x - dx * axis.y) / width;
                float outline = Mathf.Max(along, across) + 0.34f * Mathf.Min(along, across);
                float opacity = Mathf.SmoothStep(1f, 0f, (outline - 1f + feather) / feather);
                float sx = dx / radius - 0.22f;
                float sy = dy / radius + 0.27f;
                float shadow = 0.40f * Mathf.SmoothStep(1f, 0f, (sx * sx + sy * sy - 0.65f) / 0.73f);
                int index = Index(x, y);
                Paint(pixels, index, 0.08f, shadow);
                float light = baseLight + (0.24f * dy - 0.18f * dx) / radius - 0.15f * outline;
                Paint(pixels, index, light, opacity);
            }
        }

        private static void Paint(Color32[] pixels, int index, float light, float opacity)
        {
            if (opacity <= 0f)
                return;

            var pixel = pixels[index];
            float opacityBehind = 1f - opacity;
            pixel.b = ToByte(Mathf.Clamp01(light) * opacity + pixel.b / 255f * opacityBehind);
            pixel.a = ToByte(opacity + pixel.a / 255f * opacityBehind);
            pixels[index] = pixel;
        }

        private static int Index(int x, int y)
        {
            // AtlasSize is a power of two, so this also wraps negative neighbors.
            return (y & (AtlasSize - 1)) * AtlasSize + (x & (AtlasSize - 1));
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
        }
    }
}
