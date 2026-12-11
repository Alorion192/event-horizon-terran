using Game.Exploration;
using UnityEngine;
using UnityEngine.UI;
using GameServices.Random;
using Services.Localization;
using Zenject;

namespace Gui.Exploration
{
	public class PlanetInfo : MonoBehaviour
	{
	    [Inject] private readonly ILocalization _localization;
	    [Inject] private readonly IRandom _random;

		public Image Icon;
	    public Image Mask;
		public Text NameText;
		public Text TypeText;
	    public GameObject ExploredMark;

		[SerializeField] private GameContent.PlanetSettings _planetSettings;

        private Material _lighting;

        public void UpdatePlanet(Planet planet)
		{
            bool isPlanet = planet.Type != PlanetType.Asteroids;
            if (isPlanet && _lighting == null)
                _lighting = _planetSettings.CreateLightingMaterial();
            var material = isPlanet ? _lighting : null;
            var star = isPlanet ? GameContent.PlanetSettings.GetStarLight(planet.StarId) : Color.white;
            if (Mask != null)
            {
                bool showMask = material == null && planet.Type is not (PlanetType.Infected or PlanetType.Asteroids);
                Mask.gameObject.SetActive(showMask);
                if (showMask)
                {
                    Mask.transform.localEulerAngles = new Vector3(0, 0, _random.RandomInt(planet.StarId + planet.Index, 360));
                    var shade = Color.Lerp(star, new Color(1f, 1f, 1f, 0f), 0.6f);
                    Mask.color = GameContent.PlanetSettings.GetLightingMaskColor(planet, shade);
                }
            }

			if (ExploredMark)
		        ExploredMark.SetActive(planet.ObjectivesExplored == planet.TotalObjectives);

            NameText.text = planet.Name;
            TypeText.text = planet.HasVolcanicSurface
                ? _localization.GetString("$PlanetTypeBarrenVolcanic")
                : planet.Type.Name(_localization);
			var (image, imageTint) = _planetSettings.LightPlanet(planet, material, new Vector2(-0.80f, 0.60f), star);
			Icon.sprite = image;
            Icon.color = imageTint;
            Icon.material = material;
			Icon.rectTransform.localScale = (planet.Size + 1f)*0.5f*Vector3.one;
		}

        private void OnDestroy()
        {
            if (_lighting != null)
                Destroy(_lighting);
        }
	}
}
