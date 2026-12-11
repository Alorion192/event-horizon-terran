using System;
using UnityEngine;

namespace TerranBiomes.Procedural
{
    public enum TerranRiverStyle : byte
    {
        Calm = 0,
        Meandering = 1,
        Basin = 2
    }

    public struct TerranRiverStatistics
    {
        public int WaterPixels;
        public int SpawnBufferPixels;
        public int SpawnBlockedPixels;
    }

    public sealed class TerranRiverMap
    {
        public int Size { get; }
        public int Seed { get; }
        public TerranRiverStyle Style { get; }

        // Плавная визуальная маска воды: 0–255.
        public byte[] WaterMask { get; }

        // 0 — свободно, 160 — береговой отступ,
        // 255 — сама река, спавн запрещён.
        public byte[] SpawnMask { get; }

        // Signed distance to the visual edge, centered at 0.5 and spanning eight texels.
        internal byte[] VisualDistance { get; }

        public TerranRiverStatistics Statistics { get; }

        internal TerranRiverMap(
            int size,
            int seed,
            TerranRiverStyle style,
            byte[] waterMask,
            byte[] spawnMask,
            byte[] visualDistance,
            TerranRiverStatistics statistics)
        {
            Size = size;
            Seed = seed;
            Style = style;
            WaterMask = waterMask;
            SpawnMask = spawnMask;
            VisualDistance = visualDistance;
            Statistics = statistics;
        }
    }

    public static class TerranRiverMapGenerator
    {
        private const float BaseHalfWidth = 0.0092f;
        private const float EdgeFeather = 0.5f;
        private const float DistanceRange = 4f;
        private const float SpawnMargin = 0.009f;
        private const float MaxBankRelief = 0.0042f;

        public static TerranRiverMap Generate(
            int size,
            int seed,
            TerranRiverStyle? forcedStyle = null)
        {
            if (size < 2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(size),
                    "Texture size must be at least 2.");
            }

            var style = forcedStyle ?? (TerranRiverStyle)(Hash(unchecked(seed + 4099)) % 3u);
            float spawnEdge = EdgeFeather + SpawnMargin * size;
            float distanceLimit = Mathf.Max(DistanceRange, spawnEdge);
            var distances = new float[size * size];
            Array.Fill(distances, float.PositiveInfinity);
            RasterizeCourse(distances, size, seed, style, distanceLimit);

            var waterMask = new byte[distances.Length];
            var spawnMask = new byte[distances.Length];
            var visualDistance = new byte[distances.Length];
            TerranRiverStatistics statistics = default;
            for (int i = 0; i < distances.Length; i++)
            {
                float distance = distances[i];
                if (distance > distanceLimit)
                {
                    visualDistance[i] = 255;
                    continue;
                }

                float edge = Mathf.InverseLerp(-EdgeFeather, EdgeFeather, distance);
                byte water = (byte)Mathf.RoundToInt((1f - Mathf.SmoothStep(0f, 1f, edge)) * 255f);
                waterMask[i] = water;
                float encodedDistance = Mathf.Clamp01(0.5f + distance / (2f * DistanceRange));
                visualDistance[i] = (byte)Mathf.RoundToInt(encodedDistance * 255f);

                if (water >= 128)
                    statistics.WaterPixels++;
                if (distance <= EdgeFeather)
                {
                    spawnMask[i] = 255;
                    statistics.SpawnBlockedPixels++;
                }
                else if (distance <= spawnEdge)
                {
                    spawnMask[i] = 160;
                    statistics.SpawnBufferPixels++;
                }
            }

            return new TerranRiverMap(size, seed, style, waterMask, spawnMask, visualDistance, statistics);
        }

        private static void RasterizeCourse(
            float[] distances, int size, int seed, TerranRiverStyle style, float padding)
        {
            var knots = CreateCourse(seed, style);
            bool horizontal = (Hash(unchecked(seed + 5741)) & 1u) != 0u;
            int segmentsPerBend = Mathf.Clamp(size / knots.Length, 8, 48);
            int segmentCount = knots.Length * segmentsPerBend;
            float wideningCenter = Hash01(unchecked(seed + 2467));
            float wideningRadius = Mathf.Lerp(0.045f, 0.10f, Hash01(unchecked(seed + 3181)));
            float wideningStrength = style == TerranRiverStyle.Basin ? 1.45f : 0.32f;
            float baseWidth = BaseHalfWidth * size * (style == TerranRiverStyle.Calm ? 0.94f : 1f);
            float minimumWidth = Mathf.Min(1.16f, size * 0.25f);
            Vector2 start = SampleCrossSection(knots[0], knots[1] - GetKnot(knots, -1), 0f, out float startWidth);

            for (int bend = 0; bend < knots.Length; bend++)
            {
                Vector2 before = GetKnot(knots, bend - 1);
                Vector2 from = knots[bend];
                Vector2 to = GetKnot(knots, bend + 1);
                Vector2 after = GetKnot(knots, bend + 2);
                for (int step = 1; step <= segmentsPerBend; step++)
                {
                    float t = (float)step / segmentsPerBend;
                    Vector2 point = SampleBend(before, from, to, after, t, out Vector2 tangent);
                    float position = (float)(bend * segmentsPerBend + step) / segmentCount;
                    Vector2 end = SampleCrossSection(point, tangent, position, out float endWidth);
                    RasterizeSegment(distances, size, start, end, startWidth, endWidth, padding);
                    start = end;
                    startWidth = endWidth;
                }
            }

            Vector2 SampleCrossSection(Vector2 point, Vector2 tangent, float position, out float halfWidth)
            {
                float width = SampleWidth(position);
                float relief = Mathf.Min(width * 0.43f, MaxBankRelief * size);
                float left = Mathf.Max(minimumWidth, width + relief * SampleBankRelief(point, unchecked(seed + 1291)));
                float right = Mathf.Max(minimumWidth, width + relief * SampleBankRelief(point, unchecked(seed + 4889)));

                // Fit a cross-section to both banks and feed the same shape to the distance rasterizer.
                Vector2 normal = new Vector2(-tangent.y, tangent.x).normalized;
                Vector2 shiftedCenter = point + normal * ((left - right) * 0.5f / size);
                halfWidth = (left + right) * 0.5f;
                return ToTexels(shiftedCenter, size, horizontal);
            }

            float SampleWidth(float position)
            {
                float noise = PeriodicPerlinNoise2D.Fractal(0.287f, position, unchecked(seed + 1699), 4, 2);
                float reach = Mathf.InverseLerp(0.32f, 0.68f, noise);
                float width = baseWidth * Mathf.SmoothStep(0.63f, 1.46f, reach);
                float delta = Mathf.Abs(Mathf.Repeat(position - wideningCenter + 0.5f, 1f) - 0.5f);
                float widening = 1f + wideningStrength * Mathf.SmoothStep(1f, 0f, delta / wideningRadius);
                return Mathf.Max(minimumWidth, width * widening);
            }
        }

        private static Vector2[] CreateCourse(int seed, TerranRiverStyle style)
        {
            int count = 6 + (int)(Hash(unchecked(seed + 6311)) % 3u);
            float amplitude = style == TerranRiverStyle.Meandering ? 0.22f : 0.165f;
            if (style == TerranRiverStyle.Basin)
                amplitude = 0.185f;

            float center = Hash01(unchecked(seed + 17));
            float phase = Hash01(unchecked(seed + 3671));
            int right = (int)(Hash(unchecked(seed + 8599)) % (uint)count);
            int left = (right + 2 + (int)(Hash(unchecked(seed + 9463)) % (uint)(count - 3))) % count;
            var knots = new Vector2[count];

            // Uneven spacing and asymmetric bend sizes give short turns and long sweeps.
            for (int i = 0; i < count; i++)
            {
                float offset = (Hash01(unchecked(seed + 7883 + i * 937)) - 0.5f) * 1.44f;
                float spacing = (Hash01(unchecked(seed + 4259 + i * 8191)) - 0.5f) * 0.95f;
                knots[i] = new Vector2(center + offset * amplitude, phase + (i + spacing) / count);
            }
            knots[right].x = center + amplitude;
            knots[left].x = center - 0.86f * amplitude;
            return knots;
        }

        private static Vector2 GetKnot(Vector2[] knots, int index)
        {
            int wrapped = PositiveModulo(index, knots.Length);
            // The curve in the next tile is translated by one period along its course.
            return knots[wrapped] + Vector2.up * ((index - wrapped) / knots.Length);
        }

        private static float SampleBankRelief(Vector2 point, int seed)
        {
            float noise = PeriodicPerlinNoise2D.Fractal(point.x, point.y, seed, 26, 2, 0.42f);
            return Mathf.SmoothStep(-1f, 1f, Mathf.InverseLerp(0.31f, 0.69f, noise));
        }

        private static Vector2 SampleBend(
            Vector2 before, Vector2 start, Vector2 end, Vector2 after, float t, out Vector2 tangent)
        {
            // Catmull-Rom derivatives keep the bank normals continuous at the joins.
            if (t == 1f)
            {
                tangent = after - start;
                return end;
            }

            Vector2 linear = end - before;
            Vector2 quadratic = 2f * before - 5f * start + 4f * end - after;
            Vector2 cubic = 3f * start - before - 3f * end + after;
            tangent = linear + t * (2f * quadratic + 3f * t * cubic);
            return start + 0.5f * t * (linear + t * (quadratic + t * cubic));
        }

        private static Vector2 ToTexels(Vector2 point, int size, bool horizontal)
        {
            return (horizontal ? new Vector2(point.y, point.x) : point) * size;
        }

        private static void RasterizeSegment(
            float[] distances, int size, Vector2 start, Vector2 end, float startWidth, float endWidth, float padding)
        {
            Vector2 direction = end - start;
            float inverseLengthSquared = 1f / Mathf.Max(direction.sqrMagnitude, 1e-8f);
            float reach = Mathf.Max(startWidth, endWidth) + padding;
            int minX = Mathf.FloorToInt(Mathf.Min(start.x, end.x) - reach);
            int maxX = Mathf.FloorToInt(Mathf.Max(start.x, end.x) + reach);
            int minY = Mathf.FloorToInt(Mathf.Min(start.y, end.y) - reach);
            int maxY = Mathf.FloorToInt(Mathf.Max(start.y, end.y) + reach);

            // Visit the segment's neighborhood in unwrapped coordinates on the periodic map.
            for (int y = minY; y <= maxY; y++)
            {
                int row = PositiveModulo(y, size) * size;
                float dy = y + 0.5f - start.y;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x + 0.5f - start.x;
                    float t = Mathf.Clamp01((dx * direction.x + dy * direction.y) * inverseLengthSquared);
                    float normalX = dx - t * direction.x;
                    float normalY = dy - t * direction.y;
                    float distance = Mathf.Sqrt(normalX * normalX + normalY * normalY) -
                        Mathf.Lerp(startWidth, endWidth, t);
                    int index = row + PositiveModulo(x, size);
                    distances[index] = Mathf.Min(distances[index], distance);
                }
            }
        }

        private static int PositiveModulo(int value, int modulo)
        {
            int result = value % modulo;
            return result < 0 ? result + modulo : result;
        }

        private static uint Hash(int value)
        {
            unchecked
            {
                uint hash = (uint)value;
                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                hash *= 0x846CA68Bu;
                hash ^= hash >> 16;
                return hash;
            }
        }

        private static float Hash01(int value)
        {
            return (Hash(value) & 0x00FFFFFFu) / 16777215f;
        }
    }
}
