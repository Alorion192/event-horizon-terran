using UnityEngine;

namespace Combat.Component.View
{
    internal static class BeltRockMesh
    {
        public static void Build(Mesh mesh, Mesh source, float radius, int seed)
        {
            var random = new System.Random(seed);
            float blockiness = Range(random, 0.30f, 0.57f);
            var axes = random.Next(3) switch
            {
                0 => new Vector3(1f, Range(random, 0.79f, 0.94f), Range(random, 0.71f, 0.86f)),
                1 => new Vector3(1f, Range(random, 0.51f, 0.66f), Range(random, 0.53f, 0.73f)),
                _ => new Vector3(1f, Range(random, 0.78f, 0.93f), Range(random, 0.46f, 0.62f))
            };
            var orientation = Quaternion.Euler(Range(random, -32f, 32f), Range(random, -35f, 35f), Range(random, 0f, 360f));
            var phase = new Vector3(Range(random, 8f, 64f), Range(random, 8f, 64f), Range(random, 8f, 64f));
            var fractures = new (Vector3 Normal, float Distance)[5];
            fractures[0] = (new Vector3(1f, Range(random, -0.75f, 0.75f), Range(random, -0.65f, 0.65f)).normalized,
                Range(random, 0.70f, 0.90f));
            fractures[1] = (new Vector3(-1f, Range(random, -0.75f, 0.75f), Range(random, -0.65f, 0.65f)).normalized,
                Range(random, 0.77f, 0.97f));
            for (int i = 2; i < fractures.Length; i++)
            {
                float angle = 2f * Mathf.PI * (i + Range(random, -0.23f, 0.23f)) / (fractures.Length - 2);
                var normal = new Vector3(Range(random, -0.58f, 0.58f), Mathf.Cos(angle), Mathf.Sin(angle)).normalized;
                fractures[i] = (normal, Range(random, 0.68f, 0.93f));
            }

            // Keep the existing rock's topology and UVs. Only its radial profile and the lighting normals change.
            var vertices = source.vertices;
            var triangles = source.triangles;
            var normals = new Vector3[vertices.Length];
            var faceNormals = new Vector3[vertices.Length];
            float largestExtent = 0f;
            for (int i = 0; i < vertices.Length; i++)
            {
                var direction = vertices[i].normalized;
                float faceDistance = 1f / Mathf.Max(Mathf.Abs(direction.x), Mathf.Max(Mathf.Abs(direction.y), Mathf.Abs(direction.z)));
                var noise = phase + direction * 2.7f;
                float roughness = Mathf.Lerp(0.85f, 1.12f, 0.61f * Mathf.PerlinNoise(noise.x, noise.y) +
                    0.39f * Mathf.PerlinNoise(noise.y + 13.7f, noise.z));
                float reach = Mathf.Lerp(1f, faceDistance, blockiness) * roughness;
                var normal = direction;
                foreach (var fracture in fractures)
                {
                    float alignment = Vector3.Dot(direction, fracture.Normal);
                    if (alignment * reach <= fracture.Distance)
                        continue;

                    reach = fracture.Distance / alignment;
                    normal = Vector3.Lerp(direction, fracture.Normal, 0.84f);
                }

                vertices[i] = orientation * Vector3.Scale(direction * reach, axes);
                normals[i] = (orientation * new Vector3(normal.x / axes.x, normal.y / axes.y, normal.z / axes.z)).normalized;
                largestExtent = Mathf.Max(largestExtent, vertices[i].sqrMagnitude);
            }

            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i];
                int b = triangles[i + 1];
                int c = triangles[i + 2];
                var face = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                faceNormals[a] += face;
                faceNormals[b] += face;
                faceNormals[c] += face;
            }

            // Fit the new shapes inside the original asteroid's nominal radius.
            float scale = radius / Mathf.Sqrt(largestExtent);
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] *= scale;
                normals[i] = Vector3.Lerp(normals[i], faceNormals[i].normalized, 0.48f).normalized;
            }

            mesh.Clear(false);
            mesh.vertices = vertices;
            mesh.uv = source.uv;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }

        private static float Range(System.Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
