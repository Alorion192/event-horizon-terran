using System;
using Game.Exploration;
using UnityEngine;
using Zenject;

namespace Combat.Background.TerranBiomes
{
    /// <summary>
    /// Scene-level source of the currently selected Terran biome.
    /// Add one component to ExplorationScene and assign the catalog.
    /// It does not touch bases, turrets, ships, rewards or wrecks.
    /// </summary>
    public sealed class TerranBiomeRuntime : MonoBehaviour
    {
        [SerializeField] private TerranBiomeCatalog _catalog;

        public TerranBiomeProfile ActiveProfile { get; private set; }
        public bool IsTerran { get; private set; }

        [Inject]
        public void Initialize(Planet planet)
        {
            if (planet == null)
                throw new ArgumentNullException(nameof(planet));

            IsTerran = planet.Type == PlanetType.Terran;
            ActiveProfile = IsTerran && _catalog != null
                ? _catalog.GetByPlanetSeed(planet.Seed)
                : null;

            if (IsTerran && ActiveProfile == null)
            {
                Debug.LogWarning(
                    "TerranBiomeRuntime: no valid Terran biome profile. " +
                    "The game will fall back to the original barren environment.",
                    this);
            }
        }

        public GameObject GetDecoration(TerranDecorKind kind, int localSalt)
        {
            if (ActiveProfile == null)
                return null;

            // localSalt should come from the existing level generator so the same
            // planet remains deterministic between visits.
            var random = new System.Random(unchecked(localSalt * 397 ^ (int)ActiveProfile.Id));
            return ActiveProfile.GetDecoration(kind, random);
        }
    }
}
