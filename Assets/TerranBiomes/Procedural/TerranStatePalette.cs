using UnityEngine;

namespace TerranBiomes.Procedural
{
    public struct TerranStatePalette
    {
        public Color32 Ground;
        public Color32 Meadow;
        public Color32 Mixed;
        public Color32 Forest;
        public Color32 Coast;
        public Color32 Water;
        public Color32 Atmosphere;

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
                        new Color32(84, 111, 55, 255),
                        new Color32(109, 145, 64, 255),
                        new Color32(64, 110, 48, 255),
                        new Color32(26, 69, 33, 255),
                        new Color32(157, 145, 83, 255),
                        new Color32(38, 91, 116, 255),
                        new Color32(137, 164, 153, 255));
            }
        }
    }
}
