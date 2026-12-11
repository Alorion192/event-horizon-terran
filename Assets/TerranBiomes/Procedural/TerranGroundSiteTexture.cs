using System.Collections.Generic;
using UnityEngine;

namespace TerranBiomes.Procedural
{
    internal readonly struct TerranGroundSite
    {
        public const float ShadowCoreRadius = 0.29f;

        public readonly Vector2 Position;
        public readonly Vector2 HalfSize;
        public readonly float Rotation;
        public readonly float SoilStrength;
        public readonly bool ThinGrassVerge;
        public readonly float ShadowFeather;
        public readonly Vector2 ShadowOffset;

        public TerranGroundSite(Vector2 position, Vector2 halfSize, float rotation, float soilStrength,
            bool thinGrassVerge = false, float shadowOffsetScale = 1f, float shadowFeatherScale = 1f)
        {
            Position = position;
            HalfSize = Vector2.Max(halfSize, Vector2.one * 1.25f);
            Rotation = rotation;
            SoilStrength = soilStrength;
            ThinGrassVerge = thinGrassVerge;
            ShadowFeather = 0.91f * shadowFeatherScale;
            // Pull the shadow away from the terrain's upper-left light.
            ShadowOffset = new Vector2(0.13f, -0.17f) * (Mathf.Min(HalfSize.x, HalfSize.y) * shadowOffsetScale);
        }

        public float Reach
        {
            get
            {
                float radius = Mathf.Max(HalfSize.x, HalfSize.y);
                float shadowReach = radius * (ShadowCoreRadius + ShadowFeather) + ShadowOffset.magnitude;
                return Mathf.Max(radius * 1.65f, shadowReach);
            }
        }
    }

    internal readonly struct TerranMineralSite
    {
        // Keep this in sync with the terrain shader's two site arrays.
        public const int MaxCount = 32;

        public readonly int Id;
        public readonly int Seed;
        public readonly Vector2 Position;
        public readonly float Radius;
        public readonly float Rotation;
        public readonly bool IsRare;

        public TerranMineralSite(int id, int seed, Vector2 position, float radius, float rotation, bool isRare)
        {
            Id = id;
            Seed = seed;
            Position = position;
            Radius = radius;
            Rotation = rotation;
            IsRare = isRare;
        }
    }

    internal static class TerranGroundSiteTexture
    {
        private const int MaxAxis = 1024;
        private const float TexelsPerUnit = 1.4f;
        private const int Padding = 2;

        public static Texture2D Build(IReadOnlyList<TerranGroundSite> sites, out Vector4 worldToUv, Vector2 period = default,
            IReadOnlyList<TerranMineralSite> minerals = null)
        {
            worldToUv = Vector4.zero;
            bool wrap = period.x > 0f && period.y > 0f;
            bool hasMinerals = wrap && (minerals?.Count ?? 0) > 0;
            if (sites.Count == 0 && !hasMinerals)
                return null;

            bool needsGrassChannel = false;
            foreach (var site in sites)
                needsGrassChannel |= site.ThinGrassVerge;

            bool useRG16 = !needsGrassChannel && !hasMinerals && SystemInfo.SupportsTextureFormat(TextureFormat.RG16);
            var format = useRG16 ? TextureFormat.RG16 : TextureFormat.RGBA32;
            int stride = useRG16 ? 2 : 4;
            byte[] pixels = wrap
                ? RasterizePeriodic(sites, hasMinerals ? minerals : null, stride, period, out int width, out int height, out worldToUv)
                : Rasterize(sites, stride, out width, out height, out worldToUv);
            var texture = new Texture2D(width, height, format, false, true)
            {
                name = "Terran Ground Sites",
                wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            try
            {
                texture.SetPixelData(pixels, 0);
                texture.Apply(false, true);
                return texture;
            }
            catch
            {
                Object.Destroy(texture);
                throw;
            }
        }

        internal static byte[] Rasterize(
            IReadOnlyList<TerranGroundSite> sites, int stride, out int width, out int height, out Vector4 worldToUv)
        {
            Vector2 min = sites[0].Position - Vector2.one * sites[0].Reach;
            Vector2 max = sites[0].Position + Vector2.one * sites[0].Reach;
            foreach (var site in sites)
            {
                Vector2 reach = Vector2.one * site.Reach;
                min = Vector2.Min(min, site.Position - reach);
                max = Vector2.Max(max, site.Position + reach);
            }

            Vector2 span = max - min;
            float density = Mathf.Min(TexelsPerUnit, (MaxAxis - 2 * Padding) / Mathf.Max(span.x, span.y));
            width = Mathf.Min(MaxAxis, Mathf.CeilToInt(span.x * density) + 2 * Padding);
            height = Mathf.Min(MaxAxis, Mathf.CeilToInt(span.y * density) + 2 * Padding);
            Vector2 origin = min - Vector2.one * (Padding / density);
            worldToUv = new Vector4(origin.x, origin.y, density / width, density / height);
            var pixels = new byte[width * height * stride];
            foreach (var site in sites)
                Stamp(pixels, width, height, stride, site, site.Position - origin, Vector2.one * density, false);
            return pixels;
        }

        private static byte[] RasterizePeriodic(IReadOnlyList<TerranGroundSite> sites,
            IReadOnlyList<TerranMineralSite> minerals, int stride, Vector2 period,
            out int width, out int height, out Vector4 worldToUv)
        {
            width = Mathf.Clamp(Mathf.CeilToInt(period.x * TexelsPerUnit), 1, MaxAxis);
            height = Mathf.Clamp(Mathf.CeilToInt(period.y * TexelsPerUnit), 1, MaxAxis);
            var density = new Vector2(width / period.x, height / period.y);
            worldToUv = new Vector4(0f, 0f, 1f / period.x, 1f / period.y);
            var pixels = new byte[width * height * stride];
            foreach (var site in sites)
            {
                var center = new Vector2(Mathf.Repeat(site.Position.x, period.x), Mathf.Repeat(site.Position.y, period.y));
                Stamp(pixels, width, height, stride, site, center, density, true);
            }
            if (minerals != null)
            {
                for (int i = 0; i < minerals.Count; i++)
                    StampMineralIndex(pixels, width, height, density, period, minerals[i], (byte)(i + 1));
            }
            return pixels;
        }

        private static void StampMineralIndex(byte[] pixels, int width, int height, Vector2 density, Vector2 period,
            TerranMineralSite site, byte index)
        {
            // Alpha stores a discrete site index. The shader samples the texel center independently of the filtered RGB mask.
            var center = Vector2.Scale(new Vector2(Mathf.Repeat(site.Position.x, period.x), Mathf.Repeat(site.Position.y, period.y)), density);
            float radius = site.Radius * 1.18f + 0.75f / Mathf.Min(density.x, density.y);
            var reach = density * radius;
            int top = Mathf.CeilToInt(center.y + reach.y);
            int right = Mathf.CeilToInt(center.x + reach.x);
            for (int y = Mathf.FloorToInt(center.y - reach.y); y < top; y++)
            for (int x = Mathf.FloorToInt(center.x - reach.x); x < right; x++)
            {
                float dx = (x + 0.5f - center.x) / density.x;
                float dy = (y + 0.5f - center.y) / density.y;
                if (dx * dx + dy * dy <= radius * radius)
                    pixels[(Wrap(y, height) * width + Wrap(x, width)) * 4 + 3] = index;
            }
        }

        private static void Stamp(byte[] pixels, int width, int height, int stride, TerranGroundSite site,
            Vector2 position, Vector2 density, bool wrap)
        {
            Vector2 center = Vector2.Scale(position, density);
            Vector2 reach = density * site.Reach;
            int left = Mathf.FloorToInt(center.x - reach.x);
            int right = Mathf.CeilToInt(center.x + reach.x);
            int bottom = Mathf.FloorToInt(center.y - reach.y);
            int top = Mathf.CeilToInt(center.y + reach.y);
            if (!wrap)
            {
                left = Mathf.Max(0, left);
                right = Mathf.Min(width - 1, right);
                bottom = Mathf.Max(0, bottom);
                top = Mathf.Min(height - 1, top);
            }
            float angle = site.Rotation * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            Vector2 inverseSize = new Vector2(1f / site.HalfSize.x, 1f / site.HalfSize.y);
            int edgeSeed = unchecked(Mathf.RoundToInt(site.Position.x * 16f) * 397 ^
                Mathf.RoundToInt(site.Position.y * 16f));
            Vector2 offset = site.ShadowOffset;
            Vector2 shadow = new Vector2(
                (offset.x * cos + offset.y * sin) / site.HalfSize.x,
                (offset.y * cos - offset.x * sin) / site.HalfSize.y);

            for (int y = bottom; y <= top; y++)
            for (int x = left; x <= right; x++)
            {
                float dx = (x + 0.5f - center.x) / density.x;
                float dy = (y + 0.5f - center.y) / density.y;
                var local = new Vector2((dx * cos + dy * sin) * inverseSize.x, (dy * cos - dx * sin) * inverseSize.y);
                int index = wrap
                    ? (Wrap(y, height) * width + Wrap(x, width)) * stride
                    : (y * width + x) * stride;
                float soilRadius = local.magnitude;
                if (soilRadius > 0.76f && soilRadius < 1.60f)
                {
                    // Coherent notches break up the outer fade while leaving the center compacted.
                    float noise = PeriodicPerlinNoise2D.Fractal(
                        local.x * 0.27f + 0.31f, local.y * 0.27f + 0.53f, edgeSeed, 6, 2, 0.39f);
                    float notch = 0.34f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.67f, noise));
                    soilRadius += notch * Mathf.InverseLerp(0.76f, 1.12f, soilRadius);

                    if (site.ThinGrassVerge)
                    {
                        // Break up the smoother stretches of the verge.
                        float gap = 0.94f * Mathf.SmoothStep(1f, 0f, (noise - 0.45f) / 0.13f);
                        pixels[index + 2] = (byte)Mathf.Max(pixels[index + 2], Mathf.RoundToInt(gap * 255f));
                    }
                }
                float ground = site.SoilStrength * Mathf.SmoothStep(1f, 0f, (soilRadius - 0.68f) / 0.92f);
                float contactDistance = (local - shadow).magnitude;
                float contact = Mathf.SmoothStep(1f, 0f,
                    (contactDistance - TerranGroundSite.ShadowCoreRadius) / site.ShadowFeather);
                pixels[index] = (byte)Mathf.Max(pixels[index], Mathf.RoundToInt(ground * 255f));
                pixels[index + 1] = (byte)Mathf.Max(pixels[index + 1], Mathf.RoundToInt(contact * 255f));
            }
        }

        private static int Wrap(int coordinate, int axis) => (coordinate % axis + axis) % axis;
    }
}
