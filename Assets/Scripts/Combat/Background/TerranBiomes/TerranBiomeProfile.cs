using System;
using UnityEngine;

namespace Combat.Background.TerranBiomes
{
    [CreateAssetMenu(
        fileName = "TerranBiomeProfile",
        menuName = "Event Horizon/Terran Biomes/Biome Profile")]
    public sealed class TerranBiomeProfile : ScriptableObject
    {
        [SerializeField] private TerranBiomeId _id;
        [SerializeField] private Material _backgroundMaterial;

        [Header("Procedural surface")]
        [SerializeField] private Shader _proceduralBackgroundShader;
        [SerializeField] private Texture2D _groundTexture;
        [SerializeField] private Texture2D _forestTexture;

        [Header("Environment only — bases, turrets and wrecks are unchanged")]
        [SerializeField] private GameObject[] _largeDecorations = Array.Empty<GameObject>();
        [SerializeField] private GameObject[] _smallDecorations = Array.Empty<GameObject>();
        [SerializeField] private GameObject[] _craterReplacements = Array.Empty<GameObject>();
        [SerializeField] private GameObject[] _ambientEffects = Array.Empty<GameObject>();

        public TerranBiomeId Id => _id;
        public Material BackgroundMaterial => _backgroundMaterial;
        public Shader ProceduralBackgroundShader => _proceduralBackgroundShader;
        public Texture2D GroundTexture => _groundTexture;
        public Texture2D ForestTexture => _forestTexture;

        public GameObject GetDecoration(TerranDecorKind kind, System.Random random)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            var collection = kind switch
            {
                TerranDecorKind.LargeRock => _largeDecorations,
                TerranDecorKind.SmallRock => _smallDecorations,
                TerranDecorKind.CraterReplacement => _craterReplacements,
                TerranDecorKind.AmbientEffect => _ambientEffects,
                _ => Array.Empty<GameObject>(),
            };

            if (collection == null || collection.Length == 0)
                return null;

            return collection[random.Next(collection.Length)];
        }

#if UNITY_EDITOR
        public string[] ValidateProfile()
        {
            var errors = new System.Collections.Generic.List<string>();

            if (_backgroundMaterial == null)
                errors.Add($"{name}: background material is not assigned.");

            ValidateArray(_largeDecorations, nameof(_largeDecorations), errors);
            ValidateArray(_smallDecorations, nameof(_smallDecorations), errors);
            ValidateArray(_craterReplacements, nameof(_craterReplacements), errors);
            ValidateArray(_ambientEffects, nameof(_ambientEffects), errors);

            return errors.ToArray();
        }

        private void ValidateArray(
            GameObject[] items,
            string fieldName,
            System.Collections.Generic.ICollection<string> errors)
        {
            if (items == null)
                return;

            for (var i = 0; i < items.Length; i++)
            {
                if (items[i] == null)
                    errors.Add($"{name}: {fieldName}[{i}] is null.");
            }
        }
#endif
    }
}
