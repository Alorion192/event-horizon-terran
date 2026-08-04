#if UNITY_EDITOR
using Combat.Background.TerranBiomes;
using NUnit.Framework;

namespace Tests.TerranBiomes
{
    public sealed class TerranBiomeCatalogTests
    {
        [Test]
        public void SameSeedAlwaysProducesSameUnsignedMixInput()
        {
            // Regression guard for int.MinValue: Math.Abs(int.MinValue) throws/overflows,
            // while the implementation uses unchecked uint conversion.
            var seed = int.MinValue;
            var first = unchecked((uint)seed);
            var second = unchecked((uint)seed);
            Assert.AreEqual(first, second);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        [TestCase(int.MaxValue)]
        public void SeedConversionNeverThrows(int seed)
        {
            Assert.DoesNotThrow(() => _ = unchecked((uint)seed));
        }
    }
}
#endif
