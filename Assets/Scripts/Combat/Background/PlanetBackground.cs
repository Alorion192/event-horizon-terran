using System;
using System.Collections.Generic;
using Combat.Background.TerranBiomes;
using Combat.Component.View;
using Game.Exploration;
using GameServices.Settings;
using Services.Resources;
using UnityEngine;
using Zenject;
using TerranBiomes.Procedural;

namespace Combat.Background
{
    public class PlanetBackground : MonoBehaviour
    {
        // A textured Terran map spans two background mesh widths in world space.
        private const float TexturedTerranUvScale = 0.5f;
        private const float VolcanicUvScale = 0.66f;
        private const float LavaOceanUvScale = 0.54f;
        private const float LavaBubbleSpacing = 9f;

        [SerializeField] private float _size = 50f;
        [SerializeField] private Material _gasPlanetMaterial;
        [SerializeField] private Material _barrenPlanetMaterial;
        [SerializeField] private Shader _volcanicSurfaceShader;
        [SerializeField] private Texture2D _volcanicRockTexture;
        [SerializeField] private Material _infectedPlanetMaterial;
        [SerializeField] private TerranBiomeCatalog _terranBiomeCatalog;
        [SerializeField] private PlanetObjectiveVisualProfile[] _objectiveVisualProfiles;

        [Inject]
        public void Initialize(IResourceLocator resourceLocator, Planet planet, GameSettings settings)
        {
            if (planet == null)
                throw new ArgumentNullException(nameof(planet));

            ReleaseTerranResources();
            ReleaseVolcanicResources();
            ReleaseAsteroidBeltResources();

            _width = _height = _size * Screen.width / Screen.height;
            _planet = planet;

            if (planet.Type != PlanetType.Asteroids)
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
                case PlanetType.Sulfur:
                    InitializeBarrenMaterial(resourceLocator);
                    break;
                case PlanetType.Terran:
                    InitializeTerranMaterial(resourceLocator);
                    break;
                case PlanetType.Asteroids:
                    InitializeAsteroidBeltMaterial(settings.QualityMode > 0);
                    break;
                default:
                    throw new ArgumentException("PlanetBackground: Wrong planet type - " + planet.Type);
            }

            ObjectiveVisuals = null;
            if (_objectiveVisualProfiles != null)
            {
                ObjectiveVisuals = Array.Find(_objectiveVisualProfiles, profile => profile != null && profile.Matches(planet));
                if (ObjectiveVisuals == null && planet.HasVolcanicSurface && HasMagma)
                    ObjectiveVisuals = Array.Find(_objectiveVisualProfiles, profile => profile != null && profile.AppliesToVolcanicSurfaces);
            }
        }

        private void InitializeAsteroidBeltMaterial(bool highQuality)
        {
            var source = highQuality ? Resources.Load<Material>("Materials/CombatBackgroundHQ") : null;
            bool useHighQuality = source != null && source.shader.isSupported;
            if (!useHighQuality)
                source = Resources.Load<Material>("Materials/CombatBackground");

            _asteroidBeltCamera = GetComponentInParent<UnityEngine.Camera>();
            Primitives.CreateRectangle(gameObject.GetMesh(), 1f, 1f, 1f);
            _asteroidBeltMaterial = new Material(source) { name = "Asteroid Belt Sky" };
            _asteroidBeltMaterial.SetVector("_NebulaR", new Vector3(0.42f, 0.14f, 0.13f));
            _asteroidBeltMaterial.SetVector("_NebulaG", new Vector3(0.19f, 0.33f, 0.20f));
            _asteroidBeltMaterial.SetVector("_NebulaB", new Vector3(0.20f, 0.25f, 0.42f));
            var random = new System.Random(_planet.Seed);
            _asteroidBeltOffset = new Vector2((float)random.NextDouble(), (float)random.NextDouble()) * 600f;
            _asteroidBeltBackdrop = AsteroidBeltBackdrop.Create(transform, _planet.Seed, useHighQuality);
            UpdateAsteroidBeltMaterial();
            SetSharedMaterial(_asteroidBeltMaterial);
        }

        private void UpdateAsteroidBeltMaterial()
        {
            // Fill the view even when zoom or the window's aspect ratio changes during a sortie.
            float height = _asteroidBeltCamera != null ? _asteroidBeltCamera.orthographicSize * 2f : _height;
            float width = _asteroidBeltCamera != null ? height * _asteroidBeltCamera.aspect : _width;
            transform.localScale = new Vector3(width, height, 1f);
            var viewport = new Vector2(width, height);
            _asteroidBeltMaterial.SetVector("_Size", viewport);
            _asteroidBeltMaterial.SetVector("_Offset", (Vector2)transform.position + _asteroidBeltOffset);
            _asteroidBeltBackdrop?.Update(viewport);
        }

        private void InitializeGasMaterial()
        {
            SetSharedMaterial(_gasPlanetMaterial);
            _gasPlanetMaterial.color = Color.Lerp(_planet.Color, Color.black, 0.75f);
        }

        private void InitializeBarrenMaterial(IResourceLocator resourceLocator)
        {
            var surface = _planet.Type == PlanetType.Sulfur ? RockyTerrainStyle.SulfurFields : _planet.VolcanicBiome;
            if (surface is { } biome && _volcanicSurfaceShader != null && _volcanicSurfaceShader.isSupported)
            {
                try
                {
                    _volcanicCamera = GetComponentInParent<UnityEngine.Camera>();
                    _volcanicUvScale = biome == RockyTerrainStyle.LavaOcean ? LavaOceanUvScale : VolcanicUvScale;
                    _volcanicTexture = VolcanicSurfaceTextureBuilder.Build(_planet.Seed, biome, out _volcanicSpawnMask);
                    _volcanicMaterial = new Material(_volcanicSurfaceShader)
                    {
                        name = "Volcanic Barren Runtime",
                        mainTexture = _volcanicTexture,
                        mainTextureScale = Vector2.one * _volcanicUvScale
                    };
                    var (rock, lava) = VolcanicSurfaceStyle.GetTints(_planet.Seed, biome);
                    _volcanicMaterial.SetTexture("_RockDetail", _volcanicRockTexture);
                    _volcanicMaterial.SetColor("_RockTint", rock);
                    _volcanicMaterial.SetColor("_LavaTint", lava);
                    _volcanicMaterial.SetFloat("_VolcanicBiome", (float)biome);
                    SetSharedMaterial(_volcanicMaterial);
                    return;
                }
                catch (Exception exception)
                {
                    ReleaseVolcanicResources();
                    Debug.LogWarning("PlanetBackground: could not generate the volcanic surface. " + exception, this);
                }
            }

            SetSharedMaterial(_barrenPlanetMaterial);
            _barrenPlanetMaterial.color = Color.Lerp(_planet.Color, Color.black, 0.3f);
        }

        private void InitializeTerranMaterial(
            IResourceLocator resourceLocator, bool dryTerrain = false)
        {
            ReleaseTerranResources();

            var profile =
                _terranBiomeCatalog
                    ?.GetByPlanetSeed(
                        _planet.Seed);

            var source =
                profile != null
                    ? profile.BackgroundMaterial
                    : null;

            if (source == null)
            {
                Debug.LogWarning(
                    "PlanetBackground: Terran biome " +
                    "catalog/material is missing. " +
                    "Using the original barren background.",
                    this);

                InitializeBarrenMaterial(
                    resourceLocator);

                return;
            }

            _runtimeTerranMaterial =
                new Material(source)
                {
                    name =
                        source.name +
                        " (Terran Runtime)"
                };

            try
            {
                Shader terranShader = profile.ProceduralBackgroundShader;
                if (terranShader == null)
                    terranShader = Shader.Find("EventHorizon/Terran Procedural Background");

                if (terranShader == null)
                {
                    throw new InvalidOperationException(
                        "Terran procedural shader was not found.");
                }

                _runtimeTerranMaterial.shader =
                    terranShader;

                TerranGeneratedMap map = TerranMapGenerator.GenerateForExploration(256, _planet.Seed, dryTerrain);

                bool hasSurfaceTextures = profile.GroundTexture != null && profile.ForestTexture != null;
                _runtimeTerranTexture = hasSurfaceTextures
                    ? TerranRuntimeTextureBuilder.BuildWithSurfaceBlendMask(map, out _runtimeTerranBlendMask)
                    : TerranRuntimeTextureBuilder.Build(map);

                if (_runtimeTerranBlendMask != null)
                {
                    _runtimeTerranMaterial.SetTexture("_SurfaceBlendMask", _runtimeTerranBlendMask);
                    _runtimeTerranMaterial.SetTexture("_GroundTex", profile.GroundTexture);
                    _runtimeTerranMaterial.SetTexture("_ForestTex", profile.ForestTexture);

                    TerranRuntimeTextureBuilder.ApplySurfacePalette(_runtimeTerranMaterial, map);
                    _runtimeTerranMaterial.SetFloat("_WinterSurface", map.EcosystemState == TerranEcosystemState.Winter ? 1f : 0f);
                }

                if (_runtimeTerranMaterial.HasProperty("_ReliefStrength"))
                {
                    if (_runtimeTerranBlendMask != null)
                        _runtimeTerranRelief = TerranReliefTextureBuilder.Build(map);

                    _runtimeTerranMaterial.SetFloat("_ReliefStrength", _runtimeTerranRelief != null ? 1f : 0f);
                }

                if (_runtimeTerranTexture != null)
                {
                    _terranMap = map;
                    // Один и тот же procedural результат
                    // идёт и в Ground, и в Ground Detail.
                    // При одинаковом UV шейдер выдаёт
                    // исходную карту без смешивания
                    // с вулканической текстурой.
                    _runtimeTerranMaterial.SetTexture(
                        "_MainTex",
                        _runtimeTerranTexture);

                    _runtimeTerranMaterial.SetTextureScale(
                        "_MainTex",
                        Vector2.one * TerranMapUvScale);

                    // Reuse the detail sampler for the baked terrain relief.
                    _runtimeTerranMaterial.SetTexture(
                        "_DetailTex",
                        _runtimeTerranRelief != null ? _runtimeTerranRelief : Texture2D.grayTexture);

                    _runtimeTerranMaterial.SetTextureScale(
                        "_DetailTex",
                        Vector2.one);

                    _runtimeTerranMaterial.SetFloat(
                        "_DetailStrength",
                        0f);

                    // Атмосферный слой тоже пока выключен.
                    _runtimeTerranMaterial.SetTexture(
                        "_CloudsTex",
                        Texture2D.whiteTexture);

                    _runtimeTerranMaterial.SetTextureScale(
                        "_CloudsTex",
                        Vector2.one);

                    _runtimeTerranMaterial.SetFloat(
                        "_CloudStrength",
                        0f);

                    // Новый shader больше не требует
                    // компенсации старого множителя clouds 1.2.
                    _runtimeTerranMaterial.color =
                        Color.white;

                    Debug.Log(
                        "PlanetBackground: generated procedural " +
                        "Terran map. Seed=" +
                        _planet.Seed +
                        ", layout=" +
                        map.Layout +
                        ", vegetation=" +
                        map.VegetationProfile +
                        ", state=" +
                        map.EcosystemState +
                        ".",
                        this);
                }
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "PlanetBackground: procedural Terran " +
                    "generation failed. Using source material.\n" +
                    exception,
                    this);

                ReleaseTerranResources();

                _runtimeTerranMaterial =
                    new Material(source)
                    {
                        name =
                            source.name +
                            " (Terran Runtime Fallback)"
                    };
            }

            SetSharedMaterial(
                _runtimeTerranMaterial);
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
                case PlanetType.Sulfur:
                    UpdateBarrenMaterial();
                    break;
                case PlanetType.Terran:
                    UpdateTerranMaterial();
                    break;
                case PlanetType.Asteroids:
                    UpdateAsteroidBeltMaterial();
                    break;
            }
        }

        private void UpdateBarrenMaterial()
        {
            if (_volcanicMaterial != null)
                UpdateVolcanicMaterial();
            else if (_barrenPlanetMaterial != null)
                _barrenPlanetMaterial.mainTextureOffset = GetTextureOffset();
        }

        private void UpdateVolcanicMaterial()
        {
            if (_volcanicCamera != null && _terranTexturePeriod.x > 0f)
            {
                // Grow the rendered quad with the view, while keeping the terrain and placement UVs in world space.
                float viewHeight = 2.10f * _volcanicCamera.orthographicSize;
                float width = Mathf.Max(_width, viewHeight * _volcanicCamera.aspect);
                float height = Mathf.Max(_height, viewHeight);
                transform.localScale = new Vector3(width / _width, height / _height, 1f);
                _volcanicMaterial.mainTextureScale = new Vector2(width / _terranTexturePeriod.x, height / _terranTexturePeriod.y);
            }
            UpdateSurfaceOffset(_volcanicMaterial, _volcanicUvScale);
        }

        private float TerranMapUvScale => _runtimeTerranBlendMask != null ? TexturedTerranUvScale : 1f;

        internal TerranEcosystemState? TerranEcosystem => _terranMap?.EcosystemState;
        internal PlanetObjectiveVisualProfile ObjectiveVisuals { get; private set; }
        internal bool HasMagma => _volcanicSpawnMask != null;

        private bool HasVolcanicTerrainMapping => HasMagma && _terranTexturePeriod.x > 0f && _terranTexturePeriod.y > 0f;
        private Vector4 VolcanicTerrainUv => new Vector4(
            1f / _terranTexturePeriod.x, 1f / _terranTexturePeriod.y, _volcanicUvScale * 0.5f, _volcanicUvScale * 0.5f);

        internal bool IsSulfurVent(Vector2 position)
        {
            if (_planet.Type != PlanetType.Sulfur || !HasVolcanicTerrainMapping)
                return false;

            var uv = VolcanicTerrainUv;
            const int size = VolcanicSurfaceTextureBuilder.SpawnMaskSize;
            int x = Mathf.FloorToInt(Mathf.Repeat(position.x * uv.x + uv.z, 1f) * size) % size;
            int y = Mathf.FloorToInt(Mathf.Repeat(position.y * uv.y + uv.w, 1f) * size) % size;
            return _volcanicSpawnMask[y * size + x] != 0;
        }

        internal MaterialPropertyBlock CreateVolcanicGroundProperties()
        {
            if (!HasVolcanicTerrainMapping)
                return null;

            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_TerrainMap", _volcanicTexture);
            properties.SetTexture("_RockDetail", _volcanicRockTexture);
            properties.SetColor("_RockTint", _volcanicMaterial.GetColor("_RockTint"));
            properties.SetVector("_TerrainUV", VolcanicTerrainUv);
            return properties;
        }

        internal Material CreateVolcanicCraterMaterial(float radius)
        {
            if (!HasVolcanicTerrainMapping)
                return null;

            var shader = Resources.Load<Shader>("Materials/VolcanicGroundCrater");
            if (shader == null || !shader.isSupported)
                return null;

            var material = new Material(shader) { name = "Volcanic ground crater" };
            material.SetTexture("_TerrainMap", _volcanicTexture);
            material.SetTexture("_RockDetail", _volcanicRockTexture);
            material.SetColor("_RockTint", _volcanicMaterial.GetColor("_RockTint"));
            material.SetVector("_TerrainUV", VolcanicTerrainUv);
            material.SetFloat("_CraterRadius", radius);
            material.SetFloat("_SulfurTerrain", _planet.Type == PlanetType.Sulfur ? 1f : 0f);
            return material;
        }

        internal bool SupportsGroundSites =>
            _runtimeTerranBlendMask != null &&
            _runtimeTerranMaterial != null &&
            _runtimeTerranMaterial.HasProperty("_GroundSiteMask");

        internal bool SupportsMineralSites => SupportsGroundSites &&
            _runtimeTerranMaterial.HasProperty("_MineralSiteCount") &&
            _runtimeTerranMaterial.shader.isSupported && SystemInfo.graphicsShaderLevel >= 30;

        internal TerranObjectivePlacement CreateObjectivePlacement(Vector2 area, bool dryTerrain = false)
        {
            if (_volcanicMaterial != null)
            {
                // A larger tile gives wide objectives more dry ground if the default layout is too tight.
                SetSurfacePeriod(_volcanicMaterial, area, _volcanicUvScale, singleTile: dryTerrain);
                if (_planet.VolcanicBiome == RockyTerrainStyle.LavaOcean)
                {
                    // Keep the bubbles the same size in the world and repeat them across each terrain tile seam.
                    var cells = _terranTexturePeriod / LavaBubbleSpacing;
                    _volcanicMaterial.SetVector("_LavaBubbleGrid", new Vector4(
                        Mathf.Max(Mathf.Round(cells.x), 1f), Mathf.Max(Mathf.Round(cells.y), 1f), 0f, 0f));
                }
                UpdateVolcanicMaterial();
                return new TerranObjectivePlacement(_volcanicSpawnMask, VolcanicSurfaceTextureBuilder.SpawnMaskSize,
                    _terranTexturePeriod, area, _volcanicUvScale * 0.5f);
            }

            if (dryTerrain)
                InitializeTerranMaterial(null, dryTerrain: true);
            if (_terranMap == null)
                return null;

            SetSurfacePeriod(_runtimeTerranMaterial, area, TerranMapUvScale);
            UpdateTerranMaterial();
            return new TerranObjectivePlacement(_terranMap.SpawnMask, _terranMap.Size, _terranTexturePeriod, area, TerranMapUvScale * 0.5f);
        }

        private void SetSurfacePeriod(Material material, Vector2 area, float uvScale, bool singleTile = false)
        {
            // Use a world period independent of the window, with a whole number of tiles per scene wrap.
            float preferredPeriod = _size * (16f / 9f) / uvScale;
            _terranWorldArea = area;
            _terranTexturePeriod = singleTile ? area : new Vector2(
                area.x / Mathf.Max(1, Mathf.RoundToInt(area.x / preferredPeriod)),
                area.y / Mathf.Max(1, Mathf.RoundToInt(area.y / preferredPeriod)));
            material.mainTextureScale = new Vector2(_width / _terranTexturePeriod.x, _height / _terranTexturePeriod.y);
        }

        internal float GetWinterSnow(Vector2 position)
        {
            if (TerranEcosystem != TerranEcosystemState.Winter || !_terranMap.HasSeasonalMask || _terranWorldArea.x <= 0f)
                return 0f;

            Vector2 uv = GetTerranSurfaceUV(position);
            return TerranRuntimeTextureBuilder.SampleSeasonalMask(_terranMap.SeasonalMask, _terranMap.SeasonalMaskSize,
                uv.x, uv.y);
        }

        internal Color? GetTerranGroundColor(Vector2 position, Vector2 halfSize)
        {
            if (_terranMap == null || _terranWorldArea.x <= 0f)
                return null;

            var sampleExtent = new Vector2(halfSize.x / _terranTexturePeriod.x, halfSize.y / _terranTexturePeriod.y);
            return TerranRuntimeTextureBuilder.SampleGroundColor(_terranMap, GetTerranSurfaceUV(position), sampleExtent);
        }

        private Vector2 GetTerranSurfaceUV(Vector2 position)
        {
            float phase = TerranMapUvScale * 0.5f;
            return new Vector2(position.x / _terranTexturePeriod.x + phase, position.y / _terranTexturePeriod.y + phase);
        }

        internal bool SetGroundSites(IReadOnlyList<TerranGroundSite> sites, IReadOnlyList<TerranMineralSite> minerals)
        {
            if (!SupportsGroundSites)
                return false;

            bool hasMinerals = SupportsMineralSites && _terranWorldArea.x > 0f && _terranWorldArea.y > 0f &&
                minerals != null && minerals.Count > 0 && minerals.Count <= TerranMineralSite.MaxCount;
            Texture2D mask;
            Vector4 worldToUv;
            try
            {
                mask = TerranGroundSiteTexture.Build(sites, out worldToUv, _terranWorldArea, hasMinerals ? minerals : null);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("PlanetBackground: could not build the Terran ground sites. " + exception, this);
                return false;
            }

            _runtimeTerranMaterial.SetTexture("_GroundSiteMask", mask != null ? mask : Texture2D.blackTexture);
            _runtimeTerranMaterial.SetVector("_GroundSiteUV", worldToUv);
            Destroy(_runtimeTerranSiteMask);
            _runtimeTerranSiteMask = mask;
            if (SupportsMineralSites)
            {
                _runtimeTerranMaterial.SetFloat("_MineralSiteCount", hasMinerals ? minerals.Count : 0f);
                if (hasMinerals)
                    SetMineralProperties(minerals, worldToUv);
                else
                    _runtimeTerranMaterial.DisableKeyword("TERRAN_MINERAL_SITES");
            }
            return hasMinerals;
        }

        private void SetMineralProperties(IReadOnlyList<TerranMineralSite> minerals, Vector4 worldToUv)
        {
            var sites = new Vector4[TerranMineralSite.MaxCount];
            var styles = new Vector4[TerranMineralSite.MaxCount];
            for (int i = 0; i < minerals.Count; i++)
            {
                var mineral = minerals[i];
                var phase = TerranEcosystemStateSelector.HashSeed(mineral.Seed);
                var angle = mineral.Rotation * Mathf.Deg2Rad;
                sites[i] = new Vector4(mineral.Position.x * worldToUv.z, mineral.Position.y * worldToUv.w,
                    1f / mineral.Radius, phase & 1023u);
                // Style zero is ordinary ore. The three rare deposits keep their seed-selected variants.
                float style = mineral.IsRare ? 1u + phase % 3u : 0u;
                styles[i] = new Vector4(Mathf.Cos(angle), Mathf.Sin(angle), style, GetWinterSnow(mineral.Position));
            }
            _runtimeTerranMaterial.SetVectorArray("_MineralSites", sites);
            _runtimeTerranMaterial.SetVectorArray("_MineralStyles", styles);
            _runtimeTerranMaterial.EnableKeyword("TERRAN_MINERAL_SITES");
        }

        private void UpdateTerranMaterial()
        {
            if (_runtimeTerranMaterial == null)
            {
                UpdateBarrenMaterial();
                return;
            }
            UpdateSurfaceOffset(_runtimeTerranMaterial, TerranMapUvScale);
        }

        private void UpdateSurfaceOffset(Material material, float uvScale)
        {
            if (_terranWorldArea.x <= 0f)
            {
                material.mainTextureOffset = GetTextureOffset(uvScale);
                return;
            }

            var position = transform.position;
            var center = new Vector2(position.x / _terranTexturePeriod.x, position.y / _terranTexturePeriod.y);
            var offset = center + Vector2.one * (uvScale * 0.5f) - material.mainTextureScale * 0.5f;
            material.mainTextureOffset = new Vector2(Mathf.Repeat(offset.x, 1f), Mathf.Repeat(offset.y, 1f));
        }

        private void UpdateInfectedMaterial()
        {
            if (_infectedPlanetMaterial != null)
                _infectedPlanetMaterial.mainTextureOffset = GetTextureOffset();
        }

        private Vector2 GetTextureOffset(float uvScale = 1f)
        {
            var offset = (Vector2)transform.position;
            offset.x = offset.x / _width * uvScale;
            offset.y = offset.y / _height * uvScale;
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
            ReleaseTerranResources();
            ReleaseVolcanicResources();
            ReleaseAsteroidBeltResources();
        }

        private void ReleaseAsteroidBeltResources()
        {
            _asteroidBeltBackdrop?.Dispose();
            _asteroidBeltBackdrop = null;
            if (_asteroidBeltMaterial != null)
                transform.localScale = Vector3.one;
            Destroy(_asteroidBeltMaterial);
            _asteroidBeltMaterial = null;
            _asteroidBeltCamera = null;
        }

        private void ReleaseVolcanicResources()
        {
            if (_volcanicMaterial != null)
                transform.localScale = Vector3.one;
            Destroy(_volcanicMaterial);
            Destroy(_volcanicTexture);
            _volcanicMaterial = null;
            _volcanicTexture = null;
            _volcanicSpawnMask = null;
            _volcanicCamera = null;
        }

        private void ReleaseTerranResources()
        {
            Destroy(_runtimeTerranMaterial);
            Destroy(_runtimeTerranTexture);
            Destroy(_runtimeTerranBlendMask);
            Destroy(_runtimeTerranRelief);
            Destroy(_runtimeTerranSiteMask);
            _runtimeTerranMaterial = null;
            _runtimeTerranTexture = null;
            _runtimeTerranBlendMask = null;
            _runtimeTerranRelief = null;
            _runtimeTerranSiteMask = null;
            _terranMap = null;
            _terranWorldArea = Vector2.zero;
        }

        private Planet _planet;
        private UnityEngine.Camera _asteroidBeltCamera;
        private Material _asteroidBeltMaterial;
        private AsteroidBeltBackdrop _asteroidBeltBackdrop;
        private Vector2 _asteroidBeltOffset;
        private Material _volcanicMaterial;
        private Texture2D _volcanicTexture;
        private byte[] _volcanicSpawnMask;
        private float _volcanicUvScale;
        private UnityEngine.Camera _volcanicCamera;
        private Material _runtimeTerranMaterial;
        private Texture2D _runtimeTerranTexture;
        private Texture2D _runtimeTerranBlendMask;
        private Texture2D _runtimeTerranRelief;
        private Texture2D _runtimeTerranSiteMask;
        private TerranGeneratedMap _terranMap;
        private Vector2 _terranWorldArea;
        private Vector2 _terranTexturePeriod;
        private float _width;
        private float _height;
    }
}
