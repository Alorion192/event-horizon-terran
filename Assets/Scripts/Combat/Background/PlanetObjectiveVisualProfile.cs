using System;
using Combat.Unit.Object;
using Game.Exploration;
using UniRx;
using UnityEngine;

namespace Combat.Background
{
    [CreateAssetMenu(menuName = "Event Horizon/Exploration/Planet Objective Visuals")]
    public sealed class PlanetObjectiveVisualProfile : ScriptableObject
    {
        [SerializeField, Tooltip("Use this profile on any planet with a generated lava surface.")]
        private bool _useOnVolcanicSurfaces;
        [SerializeField] private PlanetType _planetType = PlanetType.Barren;
        [SerializeField] private int _planetSeed;
        [SerializeField] private ModelOverride[] _models = Array.Empty<ModelOverride>();

        internal bool AppliesToVolcanicSurfaces => _useOnVolcanicSurfaces;

        internal bool Matches(Planet planet) =>
            !_useOnVolcanicSurfaces && planet.Type == _planetType && planet.Seed == _planetSeed;

        internal void Apply(SpaceObject objective, ObjectiveInfo info, MaterialPropertyBlock volcanicGround)
        {
            var prefab = GetModel(info);
            if (prefab == null || !(objective.View is MonoBehaviour view))
                return;

            var renderers = Array.FindAll(view.GetComponentsInChildren<Renderer>(true), renderer => renderer.enabled);
            var model = Instantiate(prefab, view.transform, false);
            if (volcanicGround != null && model.TryGetComponent<Renderer>(out var surface) &&
                surface.sharedMaterial != null && surface.sharedMaterial.HasProperty("_TerrainUV"))
                surface.SetPropertyBlock(volcanicGround);

            foreach (var renderer in renderers)
                renderer.enabled = false;

            objective.AddResource(Disposable.Create(() =>
            {
                if (model != null)
                {
                    model.SetActive(false);
                    Destroy(model);
                }

                foreach (var renderer in renderers)
                    if (renderer != null)
                        renderer.enabled = true;
            }));
        }

        private GameObject GetModel(ObjectiveInfo objective)
        {
            foreach (var modelOverride in _models)
            {
                if (modelOverride.Type != objective.Type || modelOverride.Variants == null || modelOverride.Variants.Length == 0)
                    continue;

                var variants = modelOverride.Variants;
                return variants[unchecked((uint)objective.Seed) % (uint)variants.Length];
            }

            return null;
        }

        [Serializable]
        private struct ModelOverride
        {
            public ObjectiveType Type;
            [Tooltip("A renderer-only prefab placed at the objective's origin and scale.")]
            public GameObject[] Variants;
        }
    }
}
