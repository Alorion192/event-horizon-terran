using UnityEngine;

namespace Combat.Component.View
{
    public class AsteroidView : MeshView
    {
        private const string BeltOreKeyword = "BELT_ORE";
        private static readonly int SnowAmount = Shader.PropertyToID("_SnowAmount");
        private static readonly int OrePhase = Shader.PropertyToID("_OrePhase");
        private static readonly int RockRadius = Shader.PropertyToID("_RockRadius");

        [SerializeField] private int _detailLevel = 6;
        [SerializeField] private float _meshSize = 1.0f;
        [SerializeField] private float _noiseFrequency = 5f;
        [SerializeField] private float _noisePower = 0.2f;

        public void SetGroundShape(int seed, float rotation)
        {
            var shape = GetShapeMesh("Ground meteorite");
            GroundRockMesh.Build(shape, _meshSize, seed);
            _meshFilter.sharedMesh = shape;
            AutoRotate = false;
            transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
        }

        public void SetBeltShape(int seed, Shader rockShader = null, bool hasOre = true)
        {
            var shape = GetShapeMesh("Asteroid belt rock");
            BeltRockMesh.Build(shape, _mesh, _meshSize, seed);
            _meshFilter.sharedMesh = shape;
            AutoRotate = true;

            if (rockShader == null || !rockShader.isSupported)
                return;

            var material = OverrideShader(rockShader);
            if (hasOre)
            {
                material.EnableKeyword(BeltOreKeyword);
                var random = new System.Random(unchecked(seed + 104729));
                material.SetVector(OrePhase, new Vector4((float)random.NextDouble() * 45f, (float)random.NextDouble() * 45f,
                    (float)random.NextDouble() * 45f, (float)random.NextDouble() * 0.28f - 0.14f));
                material.SetFloat(RockRadius, _meshSize);
            }
            else
            {
                material.DisableKeyword(BeltOreKeyword);
            }
        }

        public void SetGroundSnow(Shader shader, float amount)
        {
            OverrideShader(shader).SetFloat(SnowAmount, amount);
        }

        private Material OverrideShader(Shader shader)
        {
            if (_surfaceMaterial == null)
            {
                _surfaceMaterial = GetComponent<MeshRenderer>().material;
                _originalShader = _surfaceMaterial.shader;
            }
            _surfaceMaterial.shader = shader;
            return _surfaceMaterial;
        }

        private Mesh GetShapeMesh(string name)
        {
            if (_shapeMesh == null)
                _shapeMesh = new Mesh();
            _shapeMesh.name = name;
            return _shapeMesh;
        }

        public override void Dispose()
        {
            // A pooled view starts the next use with its original material and shape.
            if (_surfaceMaterial != null)
            {
                if (_surfaceMaterial.IsKeywordEnabled(BeltOreKeyword))
                    _surfaceMaterial.DisableKeyword(BeltOreKeyword);
                _surfaceMaterial.shader = _originalShader;
            }
            _surfaceMaterial = null;
            _originalShader = null;

            if (_shapeMesh != null && _meshFilter != null && _meshFilter.sharedMesh == _shapeMesh)
                _meshFilter.sharedMesh = _mesh;
            AutoRotate = true;
            base.Dispose();
        }

        protected override void OnGameObjectCreated()
        {
            base.OnGameObjectCreated();

            _meshFilter = GetComponent<MeshFilter>();
            _mesh = _meshFilter.mesh;
            Primitives.CreateSphere(_mesh, _meshSize, _detailLevel, _noiseFrequency, _noisePower);
        }

        protected override void OnGameObjectDestroyed()
        {
            base.OnGameObjectDestroyed();
            GameObject.Destroy(_mesh);
            GameObject.Destroy(_shapeMesh);
        }

        private Material _surfaceMaterial;
        private Shader _originalShader;
        private MeshFilter _meshFilter;
        private Mesh _mesh;
        private Mesh _shapeMesh;
    }
}
