using System;
using System.Collections.Generic;
using UnityEngine;
using Utilites;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Combat.Component.View
{
    public sealed class AsteroidBeltBackdrop : IDisposable
    {
        private static readonly int ViewSize = Shader.PropertyToID("_ViewSize");
        private static readonly int CameraPosition = Shader.PropertyToID("_BeltCamera");
        private static readonly int BeltTime = Shader.PropertyToID("_BeltTime");
        private static readonly int DustFarColor = Shader.PropertyToID("_DustFarColor");
        private static readonly int DustMiddleColor = Shader.PropertyToID("_DustMiddleColor");
        private static readonly int DustNearColor = Shader.PropertyToID("_DustNearColor");
        private static readonly int DustOffsets = Shader.PropertyToID("_DustOffsets");

        private readonly Transform _sky;
        private readonly GameObject _layer;
        private readonly Material _material;
        private readonly Mesh _mesh;
        private readonly float _startTime;

        public static AsteroidBeltBackdrop Create(Transform sky, int seed, bool highQuality)
        {
            var shader = Resources.Load<Shader>("Materials/AsteroidBeltBackdrop");
            return shader != null && shader.isSupported ? new AsteroidBeltBackdrop(sky, shader, seed, highQuality) : null;
        }

        private AsteroidBeltBackdrop(Transform sky, Shader shader, int seed, bool highQuality)
        {
            _sky = sky;
            _startTime = Time.time;
            _mesh = BuildMesh(seed, highQuality);
            _material = new Material(shader) { name = "Asteroid belt ice and dust" };
            var noise = Resources.Load<Texture2D>("Textures/Maps/noise");
            if (noise != null)
                _material.mainTexture = noise;
            var clouds = Resources.Load<Texture2D>("Textures/Maps/clouds");
            if (clouds != null)
                _material.SetTexture("_CloudTex", clouds);
            ConfigureDust(seed);

            // This layer follows the camera but is independent of the sky quad's scale.
            _layer = new GameObject("Asteroid belt ice and dust", typeof(MeshFilter), typeof(MeshRenderer));
            _layer.layer = sky.gameObject.layer;
            _layer.transform.SetParent(sky.parent, false);
            _layer.GetComponent<MeshFilter>().sharedMesh = _mesh;
            _layer.GetComponent<MeshRenderer>().sharedMaterial = _material;
        }

        private void ConfigureDust(int seed)
        {
            // Use a separate generator so palette choices are independent of belt generation and fragment placement.
            var random = RandomState.FromSeed(unchecked(seed + 46389));
            (Color far, Color middle, Color near) = (random.NextUint() & 3u) switch
            {
                0u => (new Color(0.48f, 0.40f, 0.44f), new Color(0.67f, 0.50f, 0.36f), new Color(0.66f, 0.37f, 0.30f)),
                1u => (new Color(0.34f, 0.36f, 0.53f), new Color(0.34f, 0.50f, 0.66f), new Color(0.47f, 0.64f, 0.68f)),
                2u => (new Color(0.35f, 0.32f, 0.49f), new Color(0.59f, 0.44f, 0.58f), new Color(0.69f, 0.44f, 0.46f)),
                _ => (new Color(0.38f, 0.38f, 0.47f), new Color(0.35f, 0.57f, 0.50f), new Color(0.55f, 0.62f, 0.40f))
            };
            float exposure = Mathf.Lerp(0.92f, 1.08f, random.NextFloat());
            var brightness = new Color(exposure, exposure, exposure, 1f);
            _material.SetColor(DustFarColor, far * brightness);
            _material.SetColor(DustMiddleColor, middle * brightness);
            _material.SetColor(DustNearColor, near * brightness);
            _material.SetVector(DustOffsets, new Vector4(
                random.NextFloat(), random.NextFloat(), random.NextFloat(), random.NextFloat()));
        }

        public void Update(Vector2 viewport)
        {
            _layer.transform.localPosition = _sky.localPosition + Vector3.back * 6f;
            _material.SetVector(ViewSize, viewport);
            _material.SetVector(CameraPosition, (Vector2)_sky.position);
            _material.SetFloat(BeltTime, Time.time - _startTime);
        }

        public void Dispose()
        {
            if (_layer != null)
            {
                _layer.SetActive(false);
                Object.Destroy(_layer);
            }
            Object.Destroy(_material);
            Object.Destroy(_mesh);
        }

        private static Mesh BuildMesh(int seed, bool highQuality)
        {
            var random = new Random(unchecked(seed + 82517));
            var shapes = BuildIceShapes(seed);
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var anchors = new List<Vector4>();
            var motion = new List<Vector4>();
            var tints = new List<Color32>();
            var indices = new List<int>();

            // Composite the cloud layers on one quad, before drawing the drifting pieces.
            var cloudAnchor = new Vector4(Range(random, -62f, 62f), Range(random, -48f, 48f), Range(random, -0.54f, 0.43f), 0f);
            AddQuad(Vector2.one * 0.51f, cloudAnchor, new Vector4(0.42f, 0f, 2f, 0.11f), Color.white);
            // Keep the decorative ice small and translucent at both backdrop depths.
            AddIce(highQuality ? 8 : 6, highQuality ? 5 : 4, 0.28f, 0.60f, 1.76f, 0.29f, 0.45f);
            AddIce(highQuality ? 6 : 5, 4, 0.55f, 1.53f, 3.55f, 0.40f, 0.59f);
            AddMotes(highQuality ? 19 : 14, highQuality ? 14 : 10);

            var mesh = new Mesh { name = "Asteroid belt background fragments" };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, anchors);
            mesh.SetUVs(2, motion);
            mesh.SetColors(tints);
            mesh.SetTriangles(indices, 0, false);
            // The shader scatters the fragments across the view from their local geometry.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(256f, 192f, 12f));
            mesh.UploadMeshData(true);
            return mesh;

            void AddIce(int columns, int rows, float parallax, float minSize, float maxSize, float minAlpha, float maxAlpha)
            {
                for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    var shape = shapes[random.Next(shapes.Length)];
                    var anchor = MakeAnchor(random, x, y, columns, rows, Range(random, -0.058f, 0.058f));
                    var settings = new Vector4(parallax, Range(random, 0f, 1f), 0f, Range(random, 0.012f, 0.08f));
                    float size = Mathf.Lerp(minSize, maxSize, Mathf.Pow((float)random.NextDouble(), 1.3f));
                    float light = Range(random, 0.76f, 1f);
                    var tint = new Color(light, light, light, Range(random, minAlpha, maxAlpha));
                    var tilt = Quaternion.Euler(Range(random, -45f, 45f), Range(random, -55f, 55f), 0f);
                    int start = positions.Count;
                    for (int i = 0; i < shape.Points.Length; i++)
                        AddVertex(tilt * shape.Points[i] * size, tilt * shape.Normals[i], Vector2.zero, anchor, settings, tint);
                    foreach (int index in shape.Indices)
                        indices.Add(start + index);
                }
            }

            void AddMotes(int columns, int rows)
            {
                for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    var anchor = MakeAnchor(random, x, y, columns, rows, 0f);
                    var settings = new Vector4(Range(random, 0.69f, 0.85f), 0f, 1f, Range(random, 0.11f, 0.35f));
                    float size = Range(random, 0.042f, 0.118f);
                    AddQuad(new Vector2(size * Range(random, 1f, 1.65f), size), anchor, settings,
                        new Color(0.70f, 0.63f, 0.53f, Range(random, 0.24f, 0.45f)));
                }
            }

            void AddQuad(Vector2 size, Vector4 anchor, Vector4 settings, Color tint)
            {
                int start = positions.Count;
                AddVertex(new Vector2(-size.x, size.y), Vector3.back, new Vector2(0f, 1f), anchor, settings, tint);
                AddVertex(size, Vector3.back, Vector2.one, anchor, settings, tint);
                AddVertex(new Vector2(size.x, -size.y), Vector3.back, new Vector2(1f, 0f), anchor, settings, tint);
                AddVertex(-size, Vector3.back, Vector2.zero, anchor, settings, tint);
                indices.Add(start);
                indices.Add(start + 1);
                indices.Add(start + 2);
                indices.Add(start + 2);
                indices.Add(start + 3);
                indices.Add(start);
            }

            void AddVertex(Vector3 point, Vector3 normal, Vector2 texcoord, Vector4 anchor, Vector4 settings, Color color)
            {
                positions.Add(point);
                normals.Add(normal);
                uv.Add(texcoord);
                anchors.Add(anchor);
                motion.Add(settings);
                tints.Add(color);
            }
        }

        private static (Vector3[] Points, Vector3[] Normals, int[] Indices)[] BuildIceShapes(int seed)
        {
            var random = new Random(unchecked(seed + 11381));
            var shapes = new (Vector3[], Vector3[], int[])[6];
            for (int i = 0; i < shapes.Length; i++)
                shapes[i] = BuildIceFragment(random, i % 3);
            return shapes;
        }

        private static (Vector3[], Vector3[], int[]) BuildIceFragment(Random random, int kind)
        {
            // Chipped slabs, wedges and splinters have one broad split and a fractured rim.
            var outline = kind switch
            {
                0 => new[]
                {
                    new Vector2(-0.46f, -0.20f), new Vector2(0.04f, -0.30f), new Vector2(0.34f, -0.21f),
                    new Vector2(0.40f, -0.10f), new Vector2(0.38f, 0.05f), new Vector2(0.12f, 0.29f),
                    new Vector2(-0.28f, 0.25f), new Vector2(-0.41f, 0.13f)
                },
                1 => new[]
                {
                    new Vector2(-0.53f, -0.08f), new Vector2(-0.28f, -0.22f), new Vector2(0.17f, -0.30f),
                    new Vector2(0.44f, -0.13f), new Vector2(0.36f, 0.22f), new Vector2(0.18f, 0.32f),
                    new Vector2(0.02f, 0.32f), new Vector2(-0.28f, 0.15f)
                },
                _ => new[]
                {
                    new Vector2(-0.42f, -0.22f), new Vector2(-0.32f, -0.24f), new Vector2(0.08f, -0.17f),
                    new Vector2(0.47f, 0.02f), new Vector2(0.30f, 0.135f), new Vector2(0.12f, 0.20f),
                    new Vector2(-0.12f, 0.22f), new Vector2(-0.37f, 0.13f)
                }
            };
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var indices = new List<int>();
            var front = new Vector3[outline.Length];
            var rim = new Vector3[outline.Length];
            var back = new Vector3[outline.Length];
            var edge = new Vector3[4];
            int split = kind == 0 ? 4 : 3;
            var stretch = new Vector2(Range(random, 0.87f, 1.13f), Range(random, 0.81f, 1.12f));
            var shear = new Vector2(Range(random, -0.090f, 0.10f), Range(random, -0.08f, 0.088f));
            float depth = kind == 2 ? Range(random, 0.125f, 0.16f) : Range(random, 0.155f, 0.205f);
            float taper = Range(random, 0.76f, 0.91f);
            float cleave = Range(random, 0.32f, 0.53f);
            float lean = Range(random, -0.115f, 0.115f);
            var cut = new Vector2[outline.Length];
            for (int i = 0; i < outline.Length; i++)
                cut[i] = Vector2.Scale(outline[i], stretch) * Range(random, 0.85f, 0.92f);
            var fractureAxis = Vector2.Perpendicular((cut[split] - cut[0]).normalized);
            Vector3 center = Vector3.zero;
            for (int i = 0; i < outline.Length; i++)
            {
                var vertex = Vector2.Scale(outline[i], stretch);
                var rear = vertex * taper + shear;
                float splitDistance = Vector2.Dot(cut[i] - cut[0], fractureAxis);
                float splitHeight = Mathf.Abs(splitDistance) * cleave + splitDistance * lean;
                front[i] = new Vector3(cut[i].x, cut[i].y, -depth + splitHeight + cut[i].x * 0.10f);
                back[i] = new Vector3(rear.x, rear.y, depth + vertex.y * 0.14f - vertex.x * 0.09f);
                rim[i] = new Vector3(vertex.x, vertex.y, Mathf.Lerp(front[i].z, back[i].z, Range(random, 0.15f, 0.36f)));
                center += front[i] + rim[i] + back[i];
            }
            center /= 3 * outline.Length;

            AddFace(front, 0, split + 1);
            AddFace(front, split, front.Length - split + 1);
            AddFace(back, 0, back.Length);
            JoinRings(front, rim);
            JoinRings(rim, back);
            return (points.ToArray(), normals.ToArray(), indices.ToArray());

            void JoinRings(Vector3[] near, Vector3[] far)
            {
                for (int i = 0; i < near.Length; i++)
                {
                    int next = (i + 1) % near.Length;
                    edge[0] = near[i];
                    edge[1] = near[next];
                    edge[2] = far[next];
                    edge[3] = far[i];
                    AddFace(edge, 0, edge.Length);
                }
            }

            void AddFace(Vector3[] boundary, int first, int count)
            {
                var a = boundary[first];
                var b = boundary[(first + 1) % boundary.Length];
                var c = boundary[(first + 2) % boundary.Length];
                var face = Vector3.Cross(b - a, c - a).normalized;
                bool reverse = Vector3.Dot(face, (a + b + c) / 3f - center) < 0f;
                if (reverse)
                    face = -face;
                int start = points.Count;
                // Duplicate the vertices shared by neighboring faces to keep the fracture visible.
                for (int i = 0; i < count; i++)
                {
                    points.Add(boundary[(first + i) % boundary.Length]);
                    normals.Add(face);
                }
                for (int i = 1; i < count - 1; i++)
                {
                    indices.Add(start);
                    indices.Add(start + (reverse ? i + 1 : i));
                    indices.Add(start + (reverse ? i : i + 1));
                }
            }
        }

        private static Vector4 MakeAnchor(Random random, int x, int y, int columns, int rows, float spin) =>
            new Vector4((x + (float)random.NextDouble()) / columns, (y + (float)random.NextDouble()) / rows,
                Range(random, 0f, 2f * Mathf.PI), spin);

        private static float Range(Random random, float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
