using UnityEngine;

namespace TerranBiomes.Procedural
{
    /// <summary>
    /// Лёгкий детерминированный градиентный шум,
    /// бесшовно замыкающийся по X и Y.
    /// </summary>
    public static class PeriodicPerlinNoise2D
    {
        private const float Diagonal = 0.70710678118f;

        private static readonly Vector2[] Gradients =
        {
            new Vector2(1f, 0f),
            new Vector2(-1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0f, -1f),
            new Vector2(Diagonal, Diagonal),
            new Vector2(-Diagonal, Diagonal),
            new Vector2(Diagonal, -Diagonal),
            new Vector2(-Diagonal, -Diagonal)
        };

        public static float Fractal(
            float u,
            float v,
            int seed,
            int basePeriod,
            int octaves,
            float persistence = 0.5f)
        {
            basePeriod = Mathf.Max(1, basePeriod);
            octaves = Mathf.Clamp(octaves, 1, 6);
            persistence = Mathf.Clamp01(persistence);

            u = Mathf.Repeat(u, 1f);
            v = Mathf.Repeat(v, 1f);

            float total = 0f;
            float totalAmplitude = 0f;
            float amplitude = 1f;

            for (int octave = 0; octave < octaves; octave++)
            {
                int frequency = 1 << octave;
                int period = basePeriod * frequency;

                float x = u * period;
                float y = v * period;

                total += SampleRaw(
                    x,
                    y,
                    period,
                    unchecked(seed + octave * 1013)) * amplitude;

                totalAmplitude += amplitude;
                amplitude *= persistence;
            }

            float normalized = totalAmplitude > 0f
                ? total / totalAmplitude
                : 0f;

            return Mathf.Clamp01(normalized * 0.5f + 0.5f);
        }

        private static float SampleRaw(
            float x,
            float y,
            int period,
            int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            int x1 = x0 + 1;
            int y1 = y0 + 1;

            float localX = x - x0;
            float localY = y - y0;

            float fadeX = Fade(localX);
            float fadeY = Fade(localY);

            float n00 = GradientDot(x0, y0, x, y, period, seed);
            float n10 = GradientDot(x1, y0, x, y, period, seed);
            float n01 = GradientDot(x0, y1, x, y, period, seed);
            float n11 = GradientDot(x1, y1, x, y, period, seed);

            float bottom = Mathf.Lerp(n00, n10, fadeX);
            float top = Mathf.Lerp(n01, n11, fadeX);

            return Mathf.Lerp(bottom, top, fadeY);
        }

        private static float GradientDot(
            int gridX,
            int gridY,
            float x,
            float y,
            int period,
            int seed)
        {
            int wrappedX = PositiveModulo(gridX, period);
            int wrappedY = PositiveModulo(gridY, period);

            uint hash = Hash(wrappedX, wrappedY, seed);
            Vector2 gradient = Gradients[hash & 7u];

            float offsetX = x - gridX;
            float offsetY = y - gridY;

            return gradient.x * offsetX + gradient.y * offsetY;
        }

        private static float Fade(float value)
        {
            return value * value * value *
                   (value * (value * 6f - 15f) + 10f);
        }

        private static int PositiveModulo(int value, int modulo)
        {
            int result = value % modulo;
            return result < 0 ? result + modulo : result;
        }

        private static uint Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint hash = (uint)seed;

                hash ^= (uint)x * 0x9E3779B9u;
                hash ^= (uint)y * 0x85EBCA6Bu;

                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                hash *= 0x846CA68Bu;
                hash ^= hash >> 16;

                return hash;
            }
        }
    }
}
