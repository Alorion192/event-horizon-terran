using System.Collections.Generic;
using UnityEngine;

namespace Combat.Component.View
{
    internal static class GroundRockMesh
    {
        public static void Build(Mesh mesh, float radius, int seed)
        {
            var random = new System.Random(seed);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float width = Range(random, 0.61f, 0.76f);
            AppendFragment(vertices, triangles, random, Vector2.zero, 0.98f * radius, width,
                random.Next(8, 11), heightScale: 1.36f, cornerRoundness: 0.32f);

            // The chips sit along the broken side and fit inside the original docking radius.
            float side = random.Next(2) == 0 ? -1f : 1f;
            AppendFragment(vertices, triangles, random, new Vector2(-0.30f, side * 0.75f) * radius, 0.13f * radius, 0.72f, 6);
            AppendFragment(vertices, triangles, random, new Vector2(0.16f, side * 0.82f) * radius, 0.09f * radius, 0.82f, 5);

            // Partially retain the face normals to show fractures while keeping the shoulders rounded.
            var smoothNormals = new Vector3[vertices.Count];
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                var normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                smoothNormals[a] += normal;
                smoothNormals[b] += normal;
                smoothNormals[c] += normal;
            }

            var positions = new Vector3[triangles.Count];
            var normals = new Vector3[triangles.Count];
            var uv = new Vector2[triangles.Count];
            var indices = new int[triangles.Count];
            var uvOffset = new Vector2(Range(random, 0.4f, 0.6f), Range(random, 0.4f, 0.6f));
            for (int i = 0; i < triangles.Count; i += 3)
            {
                var a = vertices[triangles[i]];
                var b = vertices[triangles[i + 1]];
                var c = vertices[triangles[i + 2]];
                var face = Vector3.Cross(b - a, c - a).normalized;
                for (int j = i; j < i + 3; j++)
                {
                    int index = triangles[j];
                    var point = vertices[index];
                    positions[j] = point;
                    normals[j] = Vector3.Lerp(smoothNormals[index].normalized, face, 0.60f).normalized;
                    uv[j] = uvOffset + new Vector2(point.x + 0.28f * point.z, point.y - 0.16f * point.z);
                    indices[j] = j;
                }
            }

            mesh.Clear(false);
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.RecalculateBounds();
        }

        private static void AppendFragment(List<Vector3> vertices, List<int> triangles, System.Random random,
            Vector2 center, float radius, float width, int corners, float heightScale = 1f, float cornerRoundness = 0f)
        {
            float height = Range(random, 0.34f, 0.48f) * radius * heightScale;
            Vector2 crest = center + new Vector2(Range(random, -0.21f, 0.19f), Range(random, -0.13f, 0.16f)) * radius;
            var rim = new Corner[corners];
            for (int i = 0; i < corners; i++)
            {
                // Clockwise in XY because the exploration camera looks along positive Z.
                float angle = -(i + Range(random, -0.19f, 0.19f)) * 2f * Mathf.PI / corners;
                var point = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * width) * (radius * Range(random, 0.71f, 1f));
                rim[i] = new Corner(point, Range(random, 0.57f, 0.83f), -height * Range(random, 0.40f, 0.94f));
            }

            if (cornerRoundness > 0f)
                rim = RoundCorners(rim, cornerRoundness);

            int start = vertices.Count;
            foreach (var corner in rim)
            {
                var shoulder = Vector2.Lerp(crest, corner.Foot, corner.ShoulderInset);
                vertices.Add(new Vector3(corner.Foot.x, corner.Foot.y, 0f));
                vertices.Add(new Vector3(shoulder.x, shoulder.y, corner.ShoulderZ));
            }

            int peak = vertices.Count;
            vertices.Add(new Vector3(crest.x, crest.y, -height));
            for (int i = 0; i < rim.Length; i++)
            {
                int current = start + 2 * i;
                int next = start + 2 * ((i + 1) % rim.Length);
                triangles.Add(current);
                triangles.Add(next);
                triangles.Add(next + 1);
                triangles.Add(current);
                triangles.Add(next + 1);
                triangles.Add(current + 1);
                triangles.Add(current + 1);
                triangles.Add(next + 1);
                triangles.Add(peak);
            }
        }

        private static Corner[] RoundCorners(Corner[] rim, float setback)
        {
            var rounded = new Corner[rim.Length * 3];
            for (int i = 0; i < rim.Length; i++)
            {
                var corner = rim[i];
                var previous = rim[(i + rim.Length - 1) % rim.Length];
                var next = rim[(i + 1) % rim.Length];
                var entry = Corner.Lerp(corner, previous, setback);
                var exit = Corner.Lerp(corner, next, setback);
                // Sample a short quadratic curve and keep the straight part of each fracture.
                rounded[3 * i] = entry;
                rounded[3 * i + 1] = Corner.Lerp(corner, Corner.Lerp(entry, exit, 0.5f), 0.5f);
                rounded[3 * i + 2] = exit;
            }
            return rounded;
        }

        private readonly struct Corner
        {
            public readonly Vector2 Foot;
            public readonly float ShoulderInset;
            public readonly float ShoulderZ;

            public Corner(Vector2 foot, float shoulderInset, float shoulderZ)
            {
                Foot = foot;
                ShoulderInset = shoulderInset;
                ShoulderZ = shoulderZ;
            }

            public static Corner Lerp(Corner a, Corner b, float t) => new Corner(
                Vector2.Lerp(a.Foot, b.Foot, t),
                Mathf.Lerp(a.ShoulderInset, b.ShoulderInset, t),
                Mathf.Lerp(a.ShoulderZ, b.ShoulderZ, t));
        }

        private static float Range(System.Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
