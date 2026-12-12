using System.Linq;
using Combat.Unit.Object;
using GameServices.Settings;
using Game.Exploration;
using GameContent;
using Services.Messenger;
using UniRx;
using UnityEngine;
using Zenject;

namespace Combat.Background
{
    public class CombatBackground : MonoBehaviour
    {
        [System.Serializable]
        public struct ColorMatrix
        {
            public Vector3 R;
            public Vector3 G;
            public Vector3 B;
        }

        [Inject] GameSettings _settings;
        [SerializeField] private Material _material;
        [SerializeField] private Material _materialHQ;
        [SerializeField] private PlanetSettings _planetSettings;
        [SerializeField] private ColorMatrix[] _nebulaColors;

        private bool _outOfTimeMode;
        private MeshRenderer _meshRenderer;
        private Material _materialCopy;

        [Inject]
        void Initialize(IMessenger messenger)
        {
            messenger.AddListener<int>(EventType.GraphicsQualityChanged, OnQualityChanged);
        }

        public bool OutOfTimeMode 
        {
            get => _outOfTimeMode;
            set 
            {
                if (_outOfTimeMode == value) return;
                _outOfTimeMode = value;
                _materialCopy.SetInt("_NebulaColorMode", value ? 1 : 0);
            }
        }

        public void Awake()
        {
            _meshRenderer = gameObject.GetComponent<MeshRenderer>();
            InitializeMaterial();
        }

        internal void ApplyPlanetAppearance(SpaceObject unit, Planet planet)
        {
            if (_planetSettings == null || unit.View is not MonoBehaviour view)
                return;

            // Match the diameter of the stock combat sphere at a body scale of one.
            const float diameter = 0.96f;
            var lighting = _planetSettings.CreateLightingMaterial();
            float side = (planet.Seed & 1) == 0 ? 1f : -1f;
            var (sprite, tint) = _planetSettings.LightPlanet(planet, lighting,
                new Vector2(-side * 0.78f, 0.62f), PlanetSettings.GetStarLight(planet.StarId));
            if (sprite == null)
            {
                Destroy(lighting);
                return;
            }

            Sprite battleSprite = null;
            if (lighting != null && !sprite.packed && sprite.associatedAlphaSplitTexture == null &&
                planet.Type is (PlanetType.Barren or PlanetType.Terran or PlanetType.Gas or PlanetType.Sulfur))
            {
                // Give the shader a full quad so the source sprite mesh cannot clip the smooth limb.
                var rect = sprite.rect;
                var pivot = new Vector2(sprite.pivot.x / rect.width, sprite.pivot.y / rect.height);
                battleSprite = Sprite.Create(sprite.texture, rect, pivot, sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                lighting.SetFloat("_BattleDiscRadius", 0.994f);
            }

            var original = view.GetComponentsInChildren<Renderer>(true).Where(renderer => renderer.enabled).ToArray();
            var disk = new GameObject("System planet", typeof(SpriteRenderer)) { layer = view.gameObject.layer };
            disk.transform.SetParent(view.transform, false);
            disk.transform.localPosition = new Vector3(0f, 0f, 0.5f);
            var artSize = sprite.bounds.size;
            disk.transform.localScale = new Vector3(diameter / artSize.x, diameter / artSize.y, 1f);
            var renderer = disk.GetComponent<SpriteRenderer>();
            renderer.sprite = battleSprite != null ? battleSprite : sprite;
            renderer.color = tint;
            renderer.sortingOrder = -100;
            if (lighting != null)
            {
                lighting.EnableKeyword("PLANET_BATTLE_DETAIL");
                renderer.sharedMaterial = lighting;
            }
            foreach (var item in original)
                item.enabled = false;

            unit.AddResource(Disposable.Create(() =>
            {
                if (disk != null)
                {
                    disk.SetActive(false);
                    Destroy(disk);
                }
                foreach (var item in original)
                    if (item != null)
                        item.enabled = true;
                Destroy(battleSprite);
                Destroy(lighting);
            }));
        }

        private void OnQualityChanged(int _)
        {
            InitializeMaterial();
        }

        private void InitializeMaterial()
        {
            if (_materialCopy)
                Destroy(_materialCopy);

            _meshRenderer.material = _settings.QualityMode > 0 ? _materialHQ : _material;
            _materialCopy = _meshRenderer.material;

            SetNebulaColor();
        }

        private void SetNebulaColor()
        {
            var color = _nebulaColors[Random.Range(0,_nebulaColors.Length)];
            _materialCopy.SetVector("_NebulaR", color.R);
            _materialCopy.SetVector("_NebulaG", color.G);
            _materialCopy.SetVector("_NebulaB", color.B);
        }

        private void LateUpdate()
        {
            UpdateSize();
            UpdateMaterial();
        }

        private void UpdateSize()
        {
            float cameraHeight = UnityEngine.Camera.main.orthographicSize * 2;
            Vector2 cameraSize = new Vector2(UnityEngine.Camera.main.aspect * cameraHeight, cameraHeight);

            var scale = new Vector3(cameraSize.x, cameraSize.y, 1.0f);
            transform.localScale = scale;
        }

        private void UpdateMaterial()
        {
            var camera = UnityEngine.Camera.main;

            var height = 2f * camera.orthographicSize;
            var width = height * camera.aspect;

            _materialCopy.SetVector("_Size", new Vector2(width, height));
            _materialCopy.SetVector("_Offset", transform.position);
        }

        private void OnDestroy()
        {
            _meshRenderer.material = null;
            Destroy(_materialCopy);
        }
    }
}
