#if UNITY_EDITOR
using Combat.Background.TerranBiomes;
using UnityEditor;
using UnityEngine;

namespace Editor.TerranBiomes
{
    public static class TerranBiomeCatalogValidator
    {
        [MenuItem("Tools/Event Horizon/Validate Terran Biomes")]
        public static void ValidateAll()
        {
            var guids = AssetDatabase.FindAssets("t:TerranBiomeCatalog");
            var errorCount = 0;

            if (guids.Length == 0)
            {
                Debug.LogWarning("Terran biomes: no TerranBiomeCatalog asset found.");
                return;
            }

            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var catalog = AssetDatabase.LoadAssetAtPath<TerranBiomeCatalog>(path);
                if (catalog == null)
                    continue;

                foreach (var error in catalog.ValidateCatalog())
                {
                    errorCount++;
                    Debug.LogError(error, catalog);
                }
            }

            if (errorCount == 0)
                Debug.Log("Terran biomes: validation passed.");
            else
                Debug.LogError($"Terran biomes: validation failed with {errorCount} error(s).");
        }
    }
}
#endif
