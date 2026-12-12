using UnityEngine;
using UnityEngine.Sprites;
using Game.Exploration;
using TerranBiomes.Procedural;

namespace GameContent
{
    [CreateAssetMenu(fileName = "PlanetSettings", menuName = "ScriptableObjects/PlanetSettings", order = 1)]
    public class PlanetSettings : ScriptableObject
    {
        [SerializeField] private Sprite _asteroidBelt;
        [SerializeField] private Sprite _infectedPlanet;
        [SerializeField] private Sprite[] _gasPlanets;
        [SerializeField] private Sprite[] _barrenPlanets;
        [SerializeField] private Sprite[] _volcanicPlanets;
        [SerializeField] private Sprite[] _volcanicGlowMasks;
        [SerializeField] private Sprite _lavaOceanPlanet;
        [SerializeField] private Sprite _lavaOceanGlow;
        [SerializeField] private Sprite _cooledVolcanicPlanet;
        [SerializeField] private Sprite _cooledVolcanicGlow;
        [SerializeField] private Sprite _sulfurPlanet;
        [SerializeField] private Material _planetLighting;
        [SerializeField] private Sprite[] _terranPlanets;

        public Sprite GetPlanetImage(Planet planet) => GetPlanetSprites(planet).Image;

        internal Material CreateLightingMaterial() =>
            _planetLighting != null && _planetLighting.shader.isSupported ? new Material(_planetLighting) : null;

        internal (Sprite Image, Color Tint) LightPlanet(Planet planet, Material material, Vector2 towardStar, Color starLight)
        {
            var (image, glow, tint, lava) = GetPlanetSprites(planet);
            if (material == null || image == null)
                return (image, tint);

            var uv = DataUtility.GetOuterUV(image);
            material.SetVector("_SpriteUV", new Vector4(uv.x, uv.y, 1f / (uv.z - uv.x), 1f / (uv.w - uv.y)));
            if (glow != null)
            {
                var glowUv = DataUtility.GetOuterUV(glow);
                material.SetTexture("_GlowTex", glow.texture);
                material.SetVector("_GlowUV", new Vector4(glowUv.x, glowUv.y, glowUv.z - glowUv.x, glowUv.w - glowUv.y));
            }
            else
            {
                material.SetTexture("_GlowTex", Texture2D.blackTexture);
            }
            material.SetColor("_LavaPalette", glow != null ? lava : Color.clear);
            material.SetFloat("_LavaOcean", glow != null && image == _lavaOceanPlanet ? 1f : 0f);

            var sun = towardStar.sqrMagnitude > 0.001f ? towardStar.normalized : new Vector2(-0.80f, 0.60f);
            var light = new Vector3(sun.x * 0.83f, sun.y * 0.83f, 0.56f).normalized;
            material.SetVector("_LightDirection", light);
            material.SetColor("_LightTint", Color.Lerp(Color.white, starLight, 0.22f));
            var atmosphere = planet.Type switch
            {
                PlanetType.Terran => new Color(0.26f, 0.55f, 0.90f, 0.32f),
                PlanetType.Gas => new Color(0.78f, 0.64f, 0.49f, 0.22f),
                PlanetType.Infected => new Color(0.56f, 0.43f, 0.68f, 0.21f),
                PlanetType.Sulfur => new Color(0.68f, 0.61f, 0.35f, 0.16f),
                _ => planet.HasVolcanicSurface ? new Color(0.69f, 0.24f, 0.10f, 0.13f) : new Color(0.54f, 0.47f, 0.40f, 0.10f)
            };
            material.SetColor("_Atmosphere", atmosphere);
            return (image, tint);
        }

        internal static Color GetStarLight(int starId)
        {
            // The legacy star palette reseeds Unity's random generator; lighting must not affect gameplay draws.
            var state = Random.state;
            try { return global::Star.GetStarColor(starId); }
            finally { Random.state = state; }
        }

        internal (Sprite Image, Sprite Glow, Color ImageTint, Color GlowTint) GetPlanetSprites(Planet planet)
        {
            if (planet.Type == PlanetType.Sulfur)
            {
                var (sulfurTint, _) = VolcanicSurfaceStyle.GetTints(planet.Seed, RockyTerrainStyle.SulfurFields);
                return (GetPlanetImage(planet.Type, planet.Seed), null, sulfurTint, Color.clear);
            }
            if (planet.VolcanicBiome is not { } biome)
                return (GetPlanetImage(planet.Type, planet.Seed), null, Color.white, Color.white);

            var (rockTint, lavaTint) = VolcanicSurfaceStyle.GetTints(planet.Seed, biome);
            (Sprite image, Sprite glow) = biome switch
            {
                RockyTerrainStyle.LavaOcean => (_lavaOceanPlanet, _lavaOceanGlow),
                RockyTerrainStyle.CoolingCrust => (_cooledVolcanicPlanet, _cooledVolcanicGlow),
                _ => (null, null)
            };
            if (image == null && _volcanicPlanets is { Length: > 0 })
            {
                int index = Mathf.Abs(planet.Seed % _volcanicPlanets.Length);
                image = _volcanicPlanets[index];
                glow = _volcanicGlowMasks != null && index < _volcanicGlowMasks.Length ? _volcanicGlowMasks[index] : null;
            }
            return image != null
                ? (image, glow, rockTint, lavaTint)
                : (GetPlanetImage(planet.Type, planet.Seed), null, Color.white, Color.white);
        }

        internal static Color GetLightingMaskColor(Planet planet, Color maskColor)
        {
            if (!planet.HasVolcanicSurface)
                return maskColor;

            // Shade the basalt with a dark tint. The lava glow is drawn over this mask.
            return new Color(maskColor.r * 0.30f, maskColor.g * 0.26f, maskColor.b * 0.23f, maskColor.a);
        }

        public Sprite GetPlanetImage(PlanetType type, int seed)
        {
            switch (type)
            {
                case PlanetType.Infected:
                    return _infectedPlanet;
                case PlanetType.Sulfur:
                    return _sulfurPlanet != null ? _sulfurPlanet : GetPlanetImage(PlanetType.Barren, seed);
                case PlanetType.Barren:
                    return _barrenPlanets[Mathf.Abs(seed) % _barrenPlanets.Length];
                case PlanetType.Gas:
                    return _gasPlanets[Mathf.Abs(seed) % _gasPlanets.Length];
                case PlanetType.Terran:
                    return _terranPlanets[Mathf.Abs(seed) % _terranPlanets.Length];
                case PlanetType.Asteroids:
                    return _asteroidBelt;
                default:
                    throw new System.ArgumentException();
            }
        }
    }
}
