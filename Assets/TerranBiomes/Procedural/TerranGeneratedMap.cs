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

        // Значения TerranSurfaceZone.
        public byte[] SurfaceZones { get; }

        // 0 — растительности нет,
        // 85 — луг, 170 — смешанная, 255 — лес.
        public byte[] VegetationMask { get; }

        // 0 — суша, 96 — берег, 255 — вода.
        public byte[] WaterMask { get; }

        // 0 — свободно, 160 — берег,
        // 255 — спавн запрещён.
        public byte[] SpawnMask { get; }

        public TerranGeneratedMapStatistics
            Statistics { get; }

        internal TerranGeneratedMap(
            int size,
            int seed,
            TerranWorldLayout layout,
            TerranVegetationProfile vegetationProfile,
            byte[] surfaceZones,
            byte[] vegetationMask,
            byte[] waterMask,
            byte[] spawnMask,
            TerranGeneratedMapStatistics statistics)
        {
            Size = size;
            Seed = seed;
            Layout = layout;
            VegetationProfile = vegetationProfile;

            SurfaceZones = surfaceZones;
            VegetationMask = vegetationMask;
            WaterMask = waterMask;
            SpawnMask = spawnMask;

            Statistics = statistics;
        }
    }
}
