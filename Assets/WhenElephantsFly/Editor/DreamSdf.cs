using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Signed-distance modelling for organic candy shapes (gummy bears, sugar rosettes).
    /// Shapes are smooth unions of primitives; <see cref="Mesh"/> extracts a surface with "surface nets"
    /// (one vertex per boundary cell, quads across sign-changing edges) and SDF-gradient normals,
    /// which gives soft, gel-like silhouettes without lookup tables.
    /// </summary>
    public static class DreamSdf
    {
        public static float Sphere(Vector3 p, Vector3 c, float r) => (p - c).magnitude - r;

        public static float Capsule(Vector3 p, Vector3 a, Vector3 b, float r)
        {
            var pa = p - a; var ba = b - a;
            float h = Mathf.Clamp01(Vector3.Dot(pa, ba) / ba.sqrMagnitude);
            return (pa - ba * h).magnitude - r;
        }

        /// <summary>Approximate ellipsoid distance (good enough for blending).</summary>
        public static float Ellipsoid(Vector3 p, Vector3 c, Vector3 radii, Quaternion rotation)
        {
            var q = Quaternion.Inverse(rotation) * (p - c);
            float k0 = new Vector3(q.x / radii.x, q.y / radii.y, q.z / radii.z).magnitude;
            float k1 = new Vector3(q.x / (radii.x * radii.x), q.y / (radii.y * radii.y), q.z / (radii.z * radii.z)).magnitude;
            return k1 > 1e-6f ? k0 * (k0 - 1) / k1 : -Mathf.Min(radii.x, Mathf.Min(radii.y, radii.z));
        }

        public static float SmoothUnion(float a, float b, float k)
        {
            float h = Mathf.Clamp01(.5f + .5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1 - h);
        }

        public static float SmoothSubtract(float d, float from, float k)
        {
            float h = Mathf.Clamp01(.5f - .5f * (from + d) / k);
            return Mathf.Lerp(from, -d, h) + k * h * (1 - h);
        }

        /// <summary>Extracts the zero surface of <paramref name="sdf"/> inside <paramref name="bounds"/>.</summary>
        public static Mesh Mesh(Func<Vector3, float> sdf, Bounds bounds, float cellSize)
        {
            var min = bounds.min - Vector3.one * cellSize * 2;
            var size = bounds.size + Vector3.one * cellSize * 4;
            int nx = Mathf.CeilToInt(size.x / cellSize), ny = Mathf.CeilToInt(size.y / cellSize), nz = Mathf.CeilToInt(size.z / cellSize);
            var field = new float[(nx + 1) * (ny + 1) * (nz + 1)];
            int Idx(int x, int y, int z) => x + (nx + 1) * (y + (ny + 1) * z);
            Vector3 Pos(int x, int y, int z) => min + new Vector3(x, y, z) * cellSize;
            for (int z = 0; z <= nz; z++) for (int y = 0; y <= ny; y++) for (int x = 0; x <= nx; x++) field[Idx(x, y, z)] = sdf(Pos(x, y, z));

            var cellVertex = new Dictionary<int, int>();
            var verts = new List<Vector3>();
            int CellKey(int x, int y, int z) => x + nx * (y + ny * z);
            // Corner offsets and the 12 cube edges.
            var corners = new Vector3Int[8];
            for (int i = 0; i < 8; i++) corners[i] = new Vector3Int(i & 1, (i >> 1) & 1, (i >> 2) & 1);
            int[,] edges = { {0,1},{2,3},{4,5},{6,7},{0,2},{1,3},{4,6},{5,7},{0,4},{1,5},{2,6},{3,7} };

            for (int z = 0; z < nz; z++) for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
            {
                int inside = 0;
                var v = new float[8];
                for (int i = 0; i < 8; i++) { v[i] = field[Idx(x + corners[i].x, y + corners[i].y, z + corners[i].z)]; if (v[i] < 0) inside++; }
                if (inside == 0 || inside == 8) continue;
                var sum = Vector3.zero; int count = 0;
                for (int e = 0; e < 12; e++)
                {
                    float a = v[edges[e, 0]], b = v[edges[e, 1]];
                    if ((a < 0) == (b < 0)) continue;
                    float t = a / (a - b);
                    sum += Vector3.Lerp(corners[edges[e, 0]], corners[edges[e, 1]], t);
                    count++;
                }
                cellVertex[CellKey(x, y, z)] = verts.Count;
                verts.Add(Pos(x, y, z) + sum / count * cellSize);
            }

            var tris = new List<int>();
            // For each grid edge with a sign change, connect the four cells around it.
            for (int z = 1; z < nz; z++) for (int y = 1; y < ny; y++) for (int x = 1; x < nx; x++)
            {
                float f0 = field[Idx(x, y, z)];
                Quad(f0, field[Idx(x + 1, y, z)], CellKey(x, y - 1, z - 1), CellKey(x, y, z - 1), CellKey(x, y, z), CellKey(x, y - 1, z));
                Quad(f0, field[Idx(x, y + 1, z)], CellKey(x - 1, y, z - 1), CellKey(x - 1, y, z), CellKey(x, y, z), CellKey(x, y, z - 1));
                Quad(f0, field[Idx(x, y, z + 1)], CellKey(x - 1, y - 1, z), CellKey(x, y - 1, z), CellKey(x, y, z), CellKey(x - 1, y, z));
            }
            void Quad(float a, float b, int c0, int c1, int c2, int c3)
            {
                if ((a < 0) == (b < 0)) return;
                if (!cellVertex.TryGetValue(c0, out int i0) || !cellVertex.TryGetValue(c1, out int i1) ||
                    !cellVertex.TryGetValue(c2, out int i2) || !cellVertex.TryGetValue(c3, out int i3)) return;
                if (a < 0) { tris.Add(i0); tris.Add(i1); tris.Add(i2); tris.Add(i0); tris.Add(i2); tris.Add(i3); }
                else { tris.Add(i0); tris.Add(i2); tris.Add(i1); tris.Add(i0); tris.Add(i3); tris.Add(i2); }
            }

            // Smooth normals from the field gradient.
            var normals = new Vector3[verts.Count];
            float h = cellSize * .5f;
            for (int i = 0; i < verts.Count; i++)
            {
                var p = verts[i];
                normals[i] = new Vector3(sdf(p + Vector3.right * h) - sdf(p - Vector3.right * h),
                    sdf(p + Vector3.up * h) - sdf(p - Vector3.up * h),
                    sdf(p + Vector3.forward * h) - sdf(p - Vector3.forward * h)).normalized;
            }
            // Fix winding to agree with the gradient (outward).
            for (int t = 0; t < tris.Count; t += 3)
            {
                var a = verts[tris[t]]; var b = verts[tris[t + 1]]; var c = verts[tris[t + 2]];
                var n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, normals[tris[t]] + normals[tris[t + 1]] + normals[tris[t + 2]]) < 0) { int tmp = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = tmp; }
            }
            var mesh = new Mesh { indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            var uv = new Vector2[verts.Count];
            for (int i = 0; i < verts.Count; i++) uv[i] = new Vector2(verts[i].x, verts[i].y);
            mesh.uv = uv;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------- candy shapes ----------

        /// <summary>A classic gummy bear: chunky, slightly flattened front-to-back, 1 unit tall, feet at y = 0.</summary>
        public static float GummyBear(Vector3 p, float pose)
        {
            p.z /= .72f; // gummy bears are flatter than they are wide
            float k = .09f;
            float d = Ellipsoid(p, new Vector3(0, .40f, 0), new Vector3(.26f, .30f, .24f), Quaternion.identity);          // body
            d = SmoothUnion(d, Sphere(p, new Vector3(0, .76f, 0), .2f), k);                                           // head
            d = SmoothUnion(d, Sphere(p, new Vector3(-.15f, .93f, 0), .075f), .04f);                                  // ears
            d = SmoothUnion(d, Sphere(p, new Vector3(.15f, .93f, 0), .075f), .04f);
            d = SmoothUnion(d, Ellipsoid(p, new Vector3(0, .71f, .13f), new Vector3(.085f, .065f, .07f), Quaternion.identity), .05f); // muzzle
            float wave = pose * .12f;
            d = SmoothUnion(d, Capsule(p, new Vector3(-.2f, .55f, 0), new Vector3(-.36f, .42f + wave, .02f), .085f), .07f); // arms
            d = SmoothUnion(d, Capsule(p, new Vector3(.2f, .55f, 0), new Vector3(.36f, .42f - wave * .5f, .02f), .085f), .07f);
            d = SmoothUnion(d, Capsule(p, new Vector3(-.13f, .2f, 0), new Vector3(-.16f, .08f, .03f), .095f), .07f);       // legs
            d = SmoothUnion(d, Capsule(p, new Vector3(.13f, .2f, 0), new Vector3(.16f, .08f, .03f), .095f), .07f);
            d = Mathf.Max(d, -p.y + .001f); // flat underside
            return d * .72f;                // compensate for the z squash (keeps the field near-metric)
        }

        /// <summary>Sugar rosette: spiralling layers of cupped petals (the candy flowers in reference 02).</summary>
        public static float Rosette(Vector3 p, int petals, int seed)
        {
            var rng = new System.Random(seed);
            // Dense sugar rose: a tall bud wrapped by increasingly open, overlapping petals.
            float d = Ellipsoid(p, new Vector3(0, .26f, 0), new Vector3(.16f, .22f, .16f), Quaternion.identity);
            int layers = 5;
            for (int l = 0; l < layers; l++)
            {
                float ring = .07f + l * .1f;
                int count = petals + l * 2;
                float tilt = 6 + l * 13;
                float offset = (float)rng.NextDouble() * 360;
                for (int i = 0; i < count; i++)
                {
                    float a = offset + i * 360f / count;
                    var rot = Quaternion.Euler(0, a, 0) * Quaternion.Euler(-tilt, 0, 0);
                    var c = Quaternion.Euler(0, a, 0) * new Vector3(0, .17f + .045f * (layers - l), ring);
                    var petal = Ellipsoid(p, c, new Vector3(.1f + l * .022f, .045f, .13f + l * .02f), rot);
                    d = SmoothUnion(d, petal, .03f);
                }
            }
            return Mathf.Max(d, -p.y);
        }
    }
}
