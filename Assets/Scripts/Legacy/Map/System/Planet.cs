using UnityEngine;
using GameContent;

namespace StarSystem
{
	public class Planet : MonoBehaviour
	{
		public SpriteRenderer Image;
		public SpriteRenderer Mask;

        private Material _lighting;

        internal void SetAppearance(PlanetSettings settings, Game.Exploration.Planet planet, Vector2 towardStar, Color starLight)
        {
            if (_lighting == null)
                _lighting = settings.CreateLightingMaterial();
            var (sprite, tint) = settings.LightPlanet(planet, _lighting, towardStar, starLight);
            Image.sprite = sprite;
            Image.color = tint;
            if (_lighting != null)
                Image.sharedMaterial = _lighting;
            Mask.enabled = _lighting == null;
        }

        private void OnDestroy()
        {
            if (_lighting != null)
                Destroy(_lighting);
        }
	}
}
