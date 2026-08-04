using System;
using Combat.Background.TerranBiomes;
using Game.Exploration;
using Services.Resources;
using UnityEngine;
using Zenject;

namespace Combat.Background
{
    public class PlanetBackground : MonoBehaviour
    {
        [SerializeField] private float _size = 50f;
        [SerializeField] private Material _gasPlanetMaterial;
        [SerializeField] private Material _barrenPlanetMaterial;
        [SerializeField] private Material _infectedPlanetMaterial;
        [SerializeField] private TerranBiomeCatalog _terranBiomeCatalog;

        [Inject]
        public void Initialize(IResourceLocator resourceLocator, Planet planet)
        {
            if (planet == null)
                throw new ArgumentNullException(nameof(planet));

            _width = _height = _size * Screen.width / Screen.height;
            _planet = planet;

            Primitives.CreatePlane(gameObject.GetMesh(), _width, _height, 8);
            switch (planet.Type)
            {
                case PlanetType.Gas:
                    InitializeGasMaterial();
                    break;
                case PlanetType.Infected:
                    InitializeInfectedMaterial(resourceLocator);
                    break;
                case PlanetType.Barren:
                    InitializeBarrenMaterial(resourceLocator);
                    break;
                case PlanetType.Terran:
                    InitializeTerranMaterial(resourceLocator);
                    break;
                default:
                    throw new ArgumentException("PlanetBackground: Wrong planet type - " + planet.Type);
            }
        }

        private void InitializeGasMaterial()
        {
            SetSharedMaterial(_gasPlanetMaterial);
            _gasPlanetMaterial.color = Color.Lerp(_planet.Color, Color.black, 0.75f);
        }

        private void InitializeBarrenMaterial(IResourceLocator resourceLocator)
        {
            SetSharedMaterial(_barrenPlanetMaterial);
            _barrenPlanetMaterial.color = Color.Lerp(_planet.Color, Color.black, 0.3f);
        }

        private void InitializeTerranMaterial(IResourceLocator resourceLocator)
        {
            var profile = _terranBiomeCatalog?.GetByPlanetSeed(_planet.Seed);
            var source = profile != null ? profile.BackgroundMaterial : null;

            if (source == null)
            {
                Debug.LogWarning(
                    "PlanetBackground: Terran biome catalog/material is missing. " +
                    "Using the original barren background.",
                    this);
                InitializeBarrenMaterial(resourceLocator);
                return;
            }

            // Per-instance copy prevents one planet from changing the material
            // color/offset of another scene object through sharedMaterial.
            _runtimeTerranMaterial = new Material(source)
            {
                name = source.name + " (Terran Runtime)"
            };

            if (_runtimeTerranMaterial.mainTexture != null)
                _runtimeTerranMaterial.mainTexture.wrapMode = TextureWrapMode.Repeat;

            _runtimeTerranMaterial.color = source.color;
            SetSharedMaterial(_runtimeTerranMaterial);
        }

        private void InitializeInfectedMaterial(IResourceLocator resourceLocator)
        {
            SetSharedMaterial(_infectedPlanetMaterial);
            _infectedPlanetMaterial.color = Color.Lerp(_planet.Color, Color.black, 0.3f);
        }

        private void SetSharedMaterial(Material material)
        {
            if (material == null)
                throw new InvalidOperationException("PlanetBackground: material is not assigned.");

            var renderer = gameObject.GetComponent<MeshRenderer>();
            if (renderer == null)
                renderer = gameObject.AddComponent<MeshRenderer>();

            renderer.sharedMaterial = material;
        }

        private void LateUpdate()
        {
            if (_planet == null)
                return;

            switch (_planet.Type)
            {
                case PlanetType.Gas:
                    UpdateGasMaterial();
                    break;
                case PlanetType.Infected:
                    UpdateInfectedMaterial();
                    break;
                case PlanetType.Barren:
                    UpdateBarrenMaterial();
                    break;
                case PlanetType.Terran:
                    UpdateTerranMaterial();
                    break;
            }
        }

        private void UpdateBarrenMaterial()
        {
            if (_barrenPlanetMaterial != null)
                _barrenPlanetMaterial.mainTextureOffset = GetTextureOffset();
        }

        private void UpdateTerranMaterial()
        {
            if (_runtimeTerranMaterial != null)
                _runtimeTerranMaterial.mainTextureOffset = GetTextureOffset();
            else
                UpdateBarrenMaterial();
        }

        private void UpdateInfectedMaterial()
        {
            if (_infectedPlanetMaterial != null)
                _infectedPlanetMaterial.mainTextureOffset = GetTextureOffset();
        }

        private Vector2 GetTextureOffset()
        {
            var offset = (Vector2)transform.position;
            offset.x /= _width;
            offset.y /= _height;
            offset.x -= Mathf.FloorToInt(offset.x);
            offset.y -= Mathf.FloorToInt(offset.y);
            return offset;
        }

        private void UpdateGasMaterial()
        {
            if (_gasPlanetMaterial == null)
                return;

            var offset = GetTextureOffset();
            _gasPlanetMaterial.mainTextureOffset = offset;

            var decalOffset = offset * 2;
            decalOffset.x -= Mathf.FloorToInt(decalOffset.x);
            decalOffset.y -= Mathf.FloorToInt(decalOffset.y);
            _gasPlanetMaterial.SetTextureOffset("_DecalTex", decalOffset);

            var cloudOffset = offset * 3;
            cloudOffset.x -= Mathf.FloorToInt(cloudOffset.x);
            cloudOffset.y -= Mathf.FloorToInt(cloudOffset.y);
            _gasPlanetMaterial.SetTextureOffset("_CloudsTex", cloudOffset);
        }

        private void OnDestroy()
        {
            if (_runtimeTerranMaterial != null)
                Destroy(_runtimeTerranMaterial);
        }

        private Planet _planet;
        private Material _runtimeTerranMaterial;
        private float _width;
        private float _height;
    }
}
