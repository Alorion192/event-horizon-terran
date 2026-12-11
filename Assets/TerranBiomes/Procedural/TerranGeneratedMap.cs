namespace TerranBiomes.Procedural
{
    public struct TerranGeneratedMapStatistics
    {
        public int WaterPixels;
        public int CoastPixels;
        public int LandPixels;

        public int MeadowPixels;
        public int MixedPixels;
        public int ForestPixels;

        public int VegetationEvaluatedPixels;

        public int TotalPixels =>
            WaterPixels + CoastPixels + LandPixels;
    }

    public sealed class TerranGeneratedMap
    {
        public int Size { get; }
        public int Seed { get; }

        public TerranWorldLayout Layout { get; }

        public TerranVegetationProfile
            VegetationProfile { get; }

        public TerranEcosystemState
            EcosystemState { get; }

        public byte[] SurfaceZones { get; }
        public byte[] VegetationMask { get; }
        public byte[] WaterMask { get; }
        public byte[] SpawnMask { get; }
        internal byte[] VisualRiverDistance { get; }
        internal byte[] VisualCoastMask { get; }

        // Маска меньше основной карты:
        // 128x128 для карты 256x256.
        public int SeasonalMaskSize { get; }
        public byte[] SeasonalMask { get; }

        public bool HasSeasonalMask =>
            SeasonalMask != null &&
            SeasonalMaskSize > 0;

        public TerranGeneratedMapStatistics
            Statistics { get; }

        internal TerranGeneratedMap(
            int size,
            int seed,
            TerranWorldLayout layout,
            TerranVegetationProfile vegetationProfile,
            TerranEcosystemState ecosystemState,
            byte[] surfaceZones,
            byte[] vegetationMask,
            byte[] waterMask,
            byte[] spawnMask,
            int seasonalMaskSize,
            byte[] seasonalMask,
            TerranGeneratedMapStatistics statistics,
            byte[] visualRiverDistance,
            byte[] visualCoastMask)
        {
            Size = size;
            Seed = seed;
            Layout = layout;
            VegetationProfile = vegetationProfile;
            EcosystemState = ecosystemState;

            SurfaceZones = surfaceZones;
            VegetationMask = vegetationMask;
            WaterMask = waterMask;
            SpawnMask = spawnMask;
            VisualRiverDistance = visualRiverDistance;
            VisualCoastMask = visualCoastMask;

            SeasonalMaskSize = seasonalMaskSize;
            SeasonalMask = seasonalMask;

            Statistics = statistics;
        }
    }
}
