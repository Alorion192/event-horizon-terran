using System;

namespace TerranBiomes.Procedural
{
    public static class TerranMapGenerator
    {
        public static TerranGeneratedMap Generate(
            int size,
            int seed,
            TerranWorldLayout layout,
            TerranVegetationProfile vegetationProfile,
            bool includeRiver = false,
            TerranEcosystemState? forcedState = null)
        {
            if (size < 2)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(size),
                    "Texture size must be at least 2.");
            }

            TerranEcosystemState ecosystemState =
                forcedState ??
                TerranEcosystemStateSelector.Select(seed);

            TerranSeasonalMask seasonalMask = null;

            if (ecosystemState !=
                TerranEcosystemState.Summer)
            {
                int seasonalSize =
                    Math.Max(2, size / 2);

                seasonalMask =
                    TerranSeasonalMaskGenerator.Generate(
                        seasonalSize,
                        seed + 23003,
                        ecosystemState);
            }

            byte[] surfaceZones =
                TerranWorldLayoutMapGenerator.GenerateZoneMap(
                    size,
                    seed + 7919,
                    layout,
                    out TerranWorldLayoutStatistics layoutStats);

            TerranRiverMap river = null;

            if (includeRiver &&
                layout == TerranWorldLayout.Continental)
            {
                river = TerranRiverMapGenerator.Generate(
                    size,
                    seed + 15401);
            }

            int pixelCount = size * size;

            byte[] vegetationMask =
                new byte[pixelCount];

            byte[] waterMask =
                new byte[pixelCount];

            byte[] spawnMask =
                new byte[pixelCount];

            TerranGeneratedMapStatistics statistics =
                new TerranGeneratedMapStatistics
                {
                    WaterPixels = layoutStats.WaterPixels,
                    CoastPixels = layoutStats.CoastPixels,
                    LandPixels = layoutStats.LandPixels
                };

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;

                for (int x = 0; x < size; x++)
                {
                    int index = y * size + x;

                    TerranSurfaceZone zone =
                        (TerranSurfaceZone)
                        surfaceZones[index];

                    switch (zone)
                    {
                        case TerranSurfaceZone.Water:
                            waterMask[index] = 255;
                            spawnMask[index] = 255;
                            continue;

                        case TerranSurfaceZone.Coast:
                            waterMask[index] = 96;
                            spawnMask[index] = 160;
                            continue;
                    }

                    if (river != null)
                    {
                        byte riverWater =
                            river.WaterMask[index];

                        byte riverSpawn =
                            river.SpawnMask[index];

                        if (riverWater > waterMask[index])
                        {
                            waterMask[index] =
                                riverWater;
                        }

                        if (riverSpawn > spawnMask[index])
                        {
                            spawnMask[index] =
                                riverSpawn;
                        }

                        if (riverWater >= 128)
                        {
                            continue;
                        }
                    }

                    float u = (x + 0.5f) / size;

                    TerranVegetationSample sample =
                        TerranLandscapeMapGenerator.Sample(
                            u,
                            v,
                            seed + 101,
                            vegetationProfile);

                    vegetationMask[index] =
                        sample.MaskValue;

                    statistics.VegetationEvaluatedPixels++;

                    switch (sample.Kind)
                    {
                        case TerranVegetationKind.Meadow:
                            statistics.MeadowPixels++;
                            break;

                        case TerranVegetationKind.Mixed:
                            statistics.MixedPixels++;
                            break;

                        case TerranVegetationKind.Forest:
                            statistics.ForestPixels++;
                            break;
                    }
                }
            }

            int seasonalMaskSize =
                seasonalMask != null
                    ? seasonalMask.Size
                    : 0;

            byte[] seasonalValues =
                seasonalMask != null
                    ? seasonalMask.Values
                    : null;

            return new TerranGeneratedMap(
                size,
                seed,
                layout,
                vegetationProfile,
                ecosystemState,
                surfaceZones,
                vegetationMask,
                waterMask,
                spawnMask,
                seasonalMaskSize,
                seasonalValues,
                statistics);
        }
    }
}
