namespace TerranBiomes.Procedural
{
    public enum TerranEcosystemState : byte
    {
        Summer = 0,
        Winter = 1,
        Blooming = 2,
        Withering = 3
    }

    public static class TerranEcosystemStateSelector
    {
        public static TerranEcosystemState Select(
            int seed)
        {
            uint hash = HashSeed(unchecked(seed + 6151));

            return (TerranEcosystemState)(
                hash % 4u);
        }

        internal static uint HashSeed(int value)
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
    }
}
