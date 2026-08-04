using System;
using System.Collections.Generic;
using UnityEngine;

namespace Combat.Background.TerranBiomes
{
    [CreateAssetMenu(
        fileName = "TerranBiomeCatalog",
        menuName = "Event Horizon/Terran Biomes/Biome Catalog")]
    public sealed class TerranBiomeCatalog : ScriptableObject
    {
        [SerializeField] private TerranBiomeProfile[] _profiles = Array.Empty<TerranBiomeProfile>();

        public int Count => _profiles?.Length ?? 0;

        public TerranBiomeProfile GetByPlanetSeed(int planetSeed)
        {
            if (_profiles == null || _profiles.Length == 0)
                return null;

            // Stable for negative values too, including int.MinValue.
            var unsignedSeed = unchecked((uint)planetSeed);
            var index = (int)(Mix(unsignedSeed) % (uint)_profiles.Length);
            return _profiles[index];
        }

        public TerranBiomeProfile GetById(TerranBiomeId id)
        {
            if (_profiles == null)
                return null;

            foreach (var profile in _profiles)
            {
                if (profile != null && profile.Id == id)
                    return profile;
            }

            return null;
        }

        private static uint Mix(uint value)
        {
            // Small deterministic integer mixer. It avoids visible biome stripes
            // when nearby planets happen to have sequential seeds.
            value ^= value >> 16;
            value *= 0x7feb352d;
            value ^= value >> 15;
            value *= 0x846ca68b;
            value ^= value >> 16;
            return value;
        }

#if UNITY_EDITOR
        public string[] ValidateCatalog()
        {
            var errors = new List<string>();
            var ids = new HashSet<TerranBiomeId>();

            if (_profiles == null || _profiles.Length == 0)
            {
                errors.Add($"{name}: no biome profiles assigned.");
                return errors.ToArray();
            }

            for (var i = 0; i < _profiles.Length; i++)
            {
                var profile = _profiles[i];
                if (profile == null)
                {
                    errors.Add($"{name}: profiles[{i}] is null.");
                    continue;
                }

                if (!ids.Add(profile.Id))
                    errors.Add($"{name}: duplicate biome id {profile.Id}.");

                errors.AddRange(profile.ValidateProfile());
            }

            return errors.ToArray();
        }
#endif
    }
}
