using UnityEngine;

namespace TerranBiomes.Procedural
{
    internal enum TerranPaletteFamily
    {
        Moss,
        Spruce,
        Ochre,
        Slate
    }

    public struct TerranStatePalette
    {
        public Color32 Ground;
        public Color32 Meadow;
        public Color32 Mixed;
        public Color32 Forest;
        public Color32 Coast;
        public Color32 Water;
        public Color32 Atmosphere;
        internal Vector3 MeadowTint;
        internal Vector3 ForestTint;
        internal Vector3 StoneTint;

        public TerranStatePalette(
            Color32 ground,
            Color32 meadow,
            Color32 mixed,
            Color32 forest,
            Color32 coast,
            Color32 water,
            Color32 atmosphere)
        {
            Ground = ground;
            Meadow = meadow;
            Mixed = mixed;
            Forest = forest;
            Coast = coast;
            Water = water;
            Atmosphere = atmosphere;
            MeadowTint = Vector3.one;
            ForestTint = Vector3.one;
            StoneTint = Vector3.one;
        }

        internal static TerranPaletteFamily SelectFamily(int seed)
        {
            return (TerranPaletteFamily)(TerranEcosystemStateSelector.HashSeed(unchecked(seed + 18193)) & 3u);
        }

        internal static TerranStatePalette Get(TerranEcosystemState state, int seed)
        {
            var palette = Get(state);
            (Vector3 meadow, Vector3 forest, Vector3 stone, Vector3 water) = SelectFamily(seed) switch
            {
                TerranPaletteFamily.Moss => (
                    new Vector3(0.97f, 1.10f, 0.92f), new Vector3(0.96f, 1.10f, 0.93f),
                    new Vector3(1.00f, 1.045f, 0.98f), new Vector3(0.90f, 1.08f, 0.94f)),
                TerranPaletteFamily.Spruce => (
                    new Vector3(0.87f, 0.99f, 1.10f), new Vector3(0.82f, 1.02f, 1.20f),
                    new Vector3(0.88f, 0.97f, 1.13f), new Vector3(0.86f, 0.90f, 1.20f)),
                TerranPaletteFamily.Ochre => (
                    new Vector3(1.18f, 1.00f, 0.78f), new Vector3(1.10f, 1.00f, 0.84f),
                    new Vector3(1.145f, 0.98f, 0.85f), new Vector3(1.21f, 1.075f, 0.94f)),
                _ => (
                    new Vector3(1.06f, 0.97f, 1.12f), new Vector3(1.025f, 0.94f, 1.17f),
                    new Vector3(1.07f, 0.962f, 1.106f), new Vector3(1.13f, 0.97f, 1.16f))
            };

            // A second hash varies strength and brightness independently of the biome and family.
            uint variation = TerranEcosystemStateSelector.HashSeed(unchecked(seed + 95889));
            float strength = Mathf.Lerp(0.78f, 1f, (variation & 255u) / 255f);
            float brightness = Mathf.Lerp(0.95f, 1.04f, ((variation >> 8) & 255u) / 255f);
            bool winter = state == TerranEcosystemState.Winter;
            float landStrength = winter ? strength * 0.52f : strength;
            float mineralStrength = winter ? strength * 0.65f : strength;
            if (winter)
                brightness = Mathf.Lerp(1f, brightness, 0.60f);

            palette.MeadowTint = Vector3.Lerp(Vector3.one, meadow, landStrength) * brightness;
            palette.ForestTint = Vector3.Lerp(Vector3.one, forest, landStrength) * brightness;
            palette.StoneTint = Vector3.Lerp(Vector3.one, stone, mineralStrength) * brightness;
            palette.Ground = Tint(palette.Ground, Vector3.Lerp(palette.MeadowTint, palette.StoneTint, 0.42f));
            palette.Meadow = Tint(palette.Meadow, palette.MeadowTint);
            palette.Mixed = Tint(palette.Mixed, Vector3.Lerp(palette.MeadowTint, palette.ForestTint, 0.55f));
            palette.Forest = Tint(palette.Forest, palette.ForestTint);
            palette.Coast = Tint(palette.Coast, Vector3.Lerp(Vector3.one, palette.StoneTint, 0.45f));
            palette.Water = Tint(palette.Water, Vector3.Lerp(Vector3.one, water, mineralStrength) * brightness);
            return palette;
        }

        private static Color32 Tint(Color32 color, Vector3 factors)
        {
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(color.r * factors.x), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(color.g * factors.y), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(color.b * factors.z), 0, 255),
                color.a);
        }

        public static TerranStatePalette Get(
            TerranEcosystemState state)
        {
            switch (state)
            {
                case TerranEcosystemState.Winter:
                    return new TerranStatePalette(
                        new Color32(116, 126, 119, 255),
                        new Color32(151, 163, 151, 255),
                        new Color32(105, 125, 113, 255),
                        new Color32(62, 88, 78, 255),
                        new Color32(150, 150, 137, 255),
                        new Color32(55, 101, 126, 255),
                        new Color32(176, 190, 196, 255));

                case TerranEcosystemState.Blooming:
                    return new TerranStatePalette(
                        new Color32(94, 122, 60, 255),
                        new Color32(131, 164, 67, 255),
                        new Color32(66, 121, 49, 255),
                        new Color32(27, 79, 40, 255),
                        new Color32(165, 148, 86, 255),
                        new Color32(39, 109, 139, 255),
                        new Color32(157, 181, 165, 255));

                case TerranEcosystemState.Withering:
                    return new TerranStatePalette(
                        new Color32(105, 91, 55, 255),
                        new Color32(139, 121, 61, 255),
                        new Color32(106, 87, 43, 255),
                        new Color32(62, 67, 38, 255),
                        new Color32(147, 127, 77, 255),
                        new Color32(53, 91, 105, 255),
                        new Color32(154, 140, 112, 255));

                default:
                    return new TerranStatePalette(
                        new Color32(89, 99, 73, 255),
                        new Color32(111, 121, 88, 255),
                        new Color32(74, 94, 65, 255),
                        new Color32(43, 64, 43, 255),
                        new Color32(133, 124, 105, 255),
                        new Color32(52, 77, 85, 255),
                        new Color32(137, 164, 153, 255));
            }
        }
    }
}
