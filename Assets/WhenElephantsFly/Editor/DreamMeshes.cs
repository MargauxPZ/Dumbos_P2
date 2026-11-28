using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Procedural meshes with smooth, high-resolution silhouettes for glossy inflatables.
    /// All meshes weld their seam normals so highlights flow without breaks.
    /// </summary>
    public static class DreamMeshes
    {
        public const string Folder = "Assets/WhenElephantsFly/Meshes";

        // ---------- primitives ----------

        public static Mesh Sphere(string name, int lon = 72, int lat = 48, float radius = .5f)
        {
            return Save(name, Lathe(lon, lat, (u, v) =>
            {
                float theta = v * Mathf.PI, phi = u * Mathf.PI * 2;
                return new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi)) * radius;
            }, new Vector2(1, 1)));
        }

        /// <summary>Torus whose tube can be ribbed (inflatable welds) along its length.</summary>
        public static Mesh Torus(string name, float major, float minor, int segU = 160, int segV = 48, int ribs = 0, float ribDepth = 0, float uvRepeat = 4)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i <= segU; i++)
            {
                float u = i / (float)segU, a = u * Mathf.PI * 2;
                float rib = ribs > 0 ? Mathf.Pow(Mathf.Abs(Mathf.Cos(a * ribs * .5f)), .35f) : 1;
                float r = minor * (1 - ribDepth + ribDepth * rib);
                var centre = new Vector3(Mathf.Cos(a) * major, 0, Mathf.Sin(a) * major);
                var outward = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= segV; j++)
                {
                    float v = j / (float)segV, b = v * Mathf.PI * 2;
                    verts.Add(centre + (outward * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b)) * r);
                    uvs.Add(new Vector2(u * uvRepeat, v));
                }
            }
            Grid(tris, segU, segV);
            return Save(name, Build(verts, uvs, tris));
        }

        /// <summary>
        /// A tube swept along a Catmull-Rom curve, optionally ribbed, with rounded end caps.
        /// UV u runs along the length (scaled so texture cells stay square), v around.
        /// </summary>
        public static Mesh Tube(string name, IList<Vector3> controlPoints, float radius, int samplesPerSpan = 24, int segV = 40, float ribSpacing = 0, float ribDepth = 0, bool caps = true, Func<float, float> radiusOverLength = null)
        {
            var path = SampleCurve(controlPoints, samplesPerSpan);
            var frames = ParallelTransport(path);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float length = 0;
            var lengths = new float[path.Count];
            for (int i = 1; i < path.Count; i++) { length += Vector3.Distance(path[i], path[i - 1]); lengths[i] = length; }
            int capRings = caps ? 10 : 0;
            int rings = 0;
            // Start cap
            for (int k = 0; k < capRings; k++)
            {
                float t = k / (float)capRings; float ang = (1 - t) * Mathf.PI * .5f;
                float rr = RadiusAt(0) * Mathf.Cos(ang);
                AddRing(path[0] - frames[0].t * RadiusAt(0) * Mathf.Sin(ang), frames[0], rr, -RadiusAt(0) * Mathf.Sin(ang));
            }
            for (int i = 0; i < path.Count; i++) AddRing(path[i], frames[i], RadiusAt(i), lengths[i]);
            for (int k = 1; k <= capRings; k++)
            {
                int last = path.Count - 1;
                float t = k / (float)capRings; float ang = t * Mathf.PI * .5f;
                float rr = RadiusAt(last) * Mathf.Cos(ang);
                AddRing(path[last] + frames[last].t * RadiusAt(last) * Mathf.Sin(ang), frames[last], Mathf.Max(rr, .0001f), length + RadiusAt(last) * Mathf.Sin(ang));
            }
            Grid(tris, rings - 1, segV);
            return Save(name, Build(verts, uvs, tris));

            float RadiusAt(int i)
            {
                float s = lengths[i];
                float r = radius * (radiusOverLength != null ? radiusOverLength(s / Mathf.Max(length, 1e-4f)) : 1);
                if (ribSpacing > 0)
                {
                    float f = s / ribSpacing;
                    float rib = Mathf.Pow(Mathf.Abs(Mathf.Cos(f * Mathf.PI)), .3f);
                    r *= 1 - ribDepth + ribDepth * rib;
                }
                return r;
            }

            void AddRing(Vector3 c, Frame f, float r, float s)
            {
                for (int j = 0; j <= segV; j++)
                {
                    float b = j / (float)segV * Mathf.PI * 2;
                    verts.Add(c + (f.n * Mathf.Cos(b) + f.b * Mathf.Sin(b)) * r);
                    uvs.Add(new Vector2(s / (Mathf.PI * 2 * radius), j / (float)segV));
                }
                rings++;
            }
        }

        /// <summary>
        /// Inflated pillow hill: a squashed sphere with a flat buried base and soft lumps,
        /// UV-mapped like a sphere so checker cells curve over the surface as in reference 01.
        /// </summary>
        public static Mesh PillowHill(string name, Vector3 size, int seed, float lumpiness = .12f, int lon = 96, int lat = 64, float sink = .18f)
        {
            var rng = new System.Random(seed);
            var lumps = new List<(Vector3 dir, float amp, float width)>();
            for (int i = 0; i < 7; i++)
            {
                var d = new Vector3((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * .8f + .1f, (float)rng.NextDouble() * 2 - 1).normalized;
                lumps.Add((d, ((float)rng.NextDouble() * 2 - 1) * lumpiness, .35f + (float)rng.NextDouble() * .5f));
            }
            return Save(name, Lathe(lon, lat, (u, v) =>
            {
                float theta = v * Mathf.PI, phi = u * Mathf.PI * 2;
                var d = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(phi));
                // Superellipsoid-ish: fuller shoulders than a sphere, like an over-inflated pillow.
                float full = Mathf.Pow(Mathf.Abs(d.y), 2.6f);
                var p = new Vector3(d.x, d.y, d.z) * (1 + .12f * (1 - full));
                float bump = 0;
                foreach (var l in lumps) bump += l.amp * Mathf.Exp(-(1 - Vector3.Dot(d, l.dir)) / (l.width * .2f));
                p *= 1 + bump;
                p = Vector3.Scale(p, size * .5f);
                // Flatten the underside into the ground.
                p.y = Mathf.Max(p.y, -size.y * .5f * sink);
                return p + Vector3.up * size.y * .5f * sink;
            }, new Vector2(2, 1)));
        }

        /// <summary>
        /// Quilted pillow hill built from a cube-sphere: six welded panels, each with its own UV grid,
        /// so checker cells curve over the surface without pinching at poles (like stitched vinyl).
        /// UVs span 0..uvPerFace on each face; with an 8-cell texture, uvPerFace .5 gives 4×4 cells per panel.
        /// </summary>
        public static Mesh QuiltedPillow(string name, Vector3 size, int seed, float lumpiness = .1f, int n = 40, float uvPerFace = .5f, float sink = .2f, float roundness = .78f)
        {
            var rng = new System.Random(seed);
            var lumps = new List<(Vector3 dir, float amp, float width)>();
            for (int i = 0; i < 6; i++)
            {
                var d = new Vector3((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * .8f + .1f, (float)rng.NextDouble() * 2 - 1).normalized;
                lumps.Add((d, ((float)rng.NextDouble() * 2 - 1) * lumpiness, .35f + (float)rng.NextDouble() * .5f));
            }
            var faces = new (Vector3 normal, Vector3 u, Vector3 v)[]
            {
                (Vector3.up, Vector3.right, Vector3.forward), (Vector3.down, Vector3.right, Vector3.back),
                (Vector3.right, Vector3.back, Vector3.up), (Vector3.left, Vector3.forward, Vector3.up),
                (Vector3.forward, Vector3.right, Vector3.up), (Vector3.back, Vector3.left, Vector3.up),
            };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            foreach (var f in faces)
            {
                int baseIndex = verts.Count;
                for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n; j++)
                {
                    float a = i / (float)n * 2 - 1, b = j / (float)n * 2 - 1;
                    var c = f.normal + f.u * a + f.v * b;
                    // Blend between a rounded box and a sphere: fuller shoulders, softer edges.
                    var s = c.normalized;
                    var box = new Vector3(Mathf.Sign(c.x) * Mathf.Pow(Mathf.Abs(c.x), 1.6f), Mathf.Sign(c.y) * Mathf.Pow(Mathf.Abs(c.y), 1.6f), Mathf.Sign(c.z) * Mathf.Pow(Mathf.Abs(c.z), 1.6f));
                    var p = Vector3.Lerp(box, s, roundness);
                    p = p.normalized * Mathf.Lerp(p.magnitude, 1, .5f);
                    float bump = 0;
                    foreach (var l in lumps) bump += l.amp * Mathf.Exp(-(1 - Vector3.Dot(s, l.dir)) / (l.width * .2f));
                    p *= 1 + bump;
                    p = Vector3.Scale(p, size * .5f);
                    p.y = Mathf.Max(p.y, -size.y * .5f * sink);
                    verts.Add(p + Vector3.up * size.y * .5f * sink);
                    uvs.Add(new Vector2(i / (float)n, j / (float)n) * uvPerFace);
                }
                for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    int p0 = baseIndex + i * (n + 1) + j, p1 = p0 + 1, q0 = p0 + n + 1, q1 = q0 + 1;
                    // Winding chosen so Cross(e1, e2) points along the face normal (outward in Unity).
                    // e1 = q0-p0 runs along u, e2 = p1-p0 along v.
                    if (Vector3.Dot(Vector3.Cross(f.u, f.v), f.normal) > 0) { tris.Add(p0); tris.Add(q0); tris.Add(p1); tris.Add(q0); tris.Add(q1); tris.Add(p1); }
                    else { tris.Add(p0); tris.Add(p1); tris.Add(q0); tris.Add(q0); tris.Add(p1); tris.Add(q1); }
                }
            }
            return Save(name, Build(verts, uvs, tris));
        }

        /// <summary>Puffy many-pointed star (reference 01's pink stars), from a subdivided icosphere.</summary>
        public static Mesh PuffyStar(string name, int points = 6, float spike = .9f, float sharpness = 9, float thickness = .62f, int subdivisions = 5)
        {
            var (verts, tris) = Icosphere(subdivisions);
            var dirs = new List<Vector3>();
            for (int i = 0; i < points; i++) { float a = i / (float)points * Mathf.PI * 2; dirs.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0)); }
            dirs.Add(Vector3.forward); dirs.Add(Vector3.back);
            var uvs = new List<Vector2>();
            for (int i = 0; i < verts.Count; i++)
            {
                var d = verts[i];
                float r = 1;
                for (int k = 0; k < dirs.Count; k++)
                {
                    float amp = k < points ? spike : spike * .28f;
                    r += amp * Mathf.Pow(Mathf.Max(0, Vector3.Dot(d, dirs[k])), sharpness);
                }
                var p = d * r * .5f;
                p.z *= thickness;
                verts[i] = p;
                uvs.Add(new Vector2(Mathf.Atan2(d.z, d.x) / (Mathf.PI * 2) + .5f, d.y * .5f + .5f));
            }
            return Save(name, Build(verts, uvs, tris));
        }

        /// <summary>Ribbon following a curve, gently concave across its width (the liquid path).</summary>
        /// <param name="widthOverLength">Optional width multiplier over the normalised length (0..1), e.g. a river mouth.</param>
        public static Mesh Ribbon(string name, IList<Vector3> points, float width, float dip = .12f, int across = 16, int samplesPerSpan = 16, Func<float, float> widthOverLength = null)
        {
            var path = SampleCurve(points, samplesPerSpan);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float total = 0;
            for (int i = 1; i < path.Count; i++) total += Vector3.Distance(path[i], path[i - 1]);
            float s = 0;
            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0) s += Vector3.Distance(path[i], path[i - 1]);
                var t = (i < path.Count - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1]).normalized;
                var side = Vector3.Cross(Vector3.up, t).normalized;
                float w = width * (widthOverLength != null ? widthOverLength(s / Mathf.Max(total, 1e-4f)) : 1);
                for (int j = 0; j <= across; j++)
                {
                    float x = j / (float)across * 2 - 1;
                    verts.Add(path[i] + side * x * w * .5f + Vector3.down * dip * (1 - x * x));
                    uvs.Add(new Vector2(s / width, j / (float)across));
                }
            }
            Grid(tris, path.Count - 1, across, flip: true);
            return Save(name, Build(verts, uvs, tris));
        }

        /// <summary>Large ground disc, flat along the route corridor, softly undulating elsewhere.</summary>
        public static Mesh Ground(string name, float radius, int rings, int segments, Func<Vector3, float> height, float uvScale = .05f, Func<Vector3, bool> hole = null)
        {
            var verts = new List<Vector3> { new Vector3(0, height(Vector3.zero), 0) };
            var uvs = new List<Vector2> { Vector2.zero };
            var tris = new List<int>();
            for (int r = 1; r <= rings; r++)
            {
                float rr = radius * Mathf.Pow(r / (float)rings, 1.35f);
                for (int s = 0; s < segments; s++)
                {
                    float a = s / (float)segments * Mathf.PI * 2;
                    var p = new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr);
                    p.y = height(p);
                    verts.Add(p);
                    uvs.Add(new Vector2(p.x, p.z) * uvScale);
                }
            }
            bool Hole(int i0, int i1, int i2) => hole != null && hole(verts[i0]) && hole(verts[i1]) && hole(verts[i2]);
            void Tri(int i0, int i1, int i2) { if (!Hole(i0, i1, i2)) { tris.Add(i0); tris.Add(i1); tris.Add(i2); } }
            for (int s = 0; s < segments; s++) Tri(0, 1 + (s + 1) % segments, 1 + s);
            for (int r = 1; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = 1 + (r - 1) * segments + s, b = 1 + (r - 1) * segments + (s + 1) % segments;
                int c = 1 + r * segments + s, d = 1 + r * segments + (s + 1) % segments;
                Tri(a, b, c);
                Tri(b, d, c);
            }
            return Save(name, Build(verts, uvs, tris));
        }

        // ---------- curve helpers ----------

        public struct Frame { public Vector3 t, n, b; }

        public static List<Vector3> SampleCurve(IList<Vector3> p, int samplesPerSpan)
        {
            var result = new List<Vector3>();
            if (p.Count < 2) { result.AddRange(p); return result; }
            for (int i = 0; i < p.Count - 1; i++)
            {
                var p0 = p[Mathf.Max(i - 1, 0)]; var p1 = p[i]; var p2 = p[i + 1]; var p3 = p[Mathf.Min(i + 2, p.Count - 1)];
                for (int k = 0; k < samplesPerSpan; k++)
                {
                    float t = k / (float)samplesPerSpan;
                    result.Add(.5f * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t));
                }
            }
            result.Add(p[p.Count - 1]);
            return result;
        }

        static List<Frame> ParallelTransport(List<Vector3> path)
        {
            var frames = new List<Frame>();
            var t0 = (path[1] - path[0]).normalized;
            var n0 = Vector3.Cross(t0, Mathf.Abs(Vector3.Dot(t0, Vector3.up)) > .95f ? Vector3.right : Vector3.up).normalized;
            frames.Add(new Frame { t = t0, n = n0, b = Vector3.Cross(t0, n0) });
            for (int i = 1; i < path.Count; i++)
            {
                var t = (i < path.Count - 1 ? path[i + 1] - path[i - 1] : path[i] - path[i - 1]).normalized;
                var prev = frames[i - 1];
                var n = (prev.n - Vector3.Dot(prev.n, t) * t).normalized;
                frames.Add(new Frame { t = t, n = n, b = Vector3.Cross(t, n) });
            }
            return frames;
        }

        // ---------- mesh helpers ----------

        static Mesh Lathe(int lon, int lat, Func<float, float, Vector3> f, Vector2 uvScale)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i <= lon; i++)
            for (int j = 0; j <= lat; j++)
            {
                float u = i / (float)lon, v = j / (float)lat;
                verts.Add(f(u, v));
                uvs.Add(new Vector2(u * uvScale.x, (1 - v) * uvScale.y));
            }
            Grid(tris, lon, lat, flip: true);
            return Build(verts, uvs, tris);
        }

        static void Grid(List<int> tris, int a, int b, bool flip = false)
        {
            for (int i = 0; i < a; i++)
            for (int j = 0; j < b; j++)
            {
                int p = i * (b + 1) + j, q = (i + 1) * (b + 1) + j;
                if (!flip) { tris.Add(p); tris.Add(p + 1); tris.Add(q); tris.Add(q); tris.Add(p + 1); tris.Add(q + 1); }
                else { tris.Add(p); tris.Add(q); tris.Add(p + 1); tris.Add(q); tris.Add(q + 1); tris.Add(p + 1); }
            }
        }

        static (List<Vector3>, List<int>) Icosphere(int subdivisions)
        {
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var v = new List<Vector3> {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
            var f = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < subdivisions; s++)
            {
                var cache = new Dictionary<long, int>();
                var nf = new List<int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int idx)) return idx;
                    v.Add(((v[a] + v[b]) * .5f).normalized);
                    cache[key] = v.Count - 1;
                    return v.Count - 1;
                }
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = Mid(f[i], f[i + 1]), b = Mid(f[i + 1], f[i + 2]), c = Mid(f[i + 2], f[i]);
                    nf.AddRange(new[] { f[i], a, c, f[i + 1], b, a, f[i + 2], c, b, a, b, c });
                }
                f = nf;
            }
            return (v, f);
        }

        static Mesh Build(List<Vector3> verts, List<Vector2> uvs, List<int> tris)
        {
            var m = new Mesh { indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            WeldNormals(m);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Average normals of vertices that share a position, hiding UV seams in highlights.</summary>
        internal static void WeldNormals(Mesh m)
        {
            var v = m.vertices; var n = m.normals;
            var groups = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = new Vector3Int(Mathf.RoundToInt(v[i].x * 1000), Mathf.RoundToInt(v[i].y * 1000), Mathf.RoundToInt(v[i].z * 1000));
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<int>();
                list.Add(i);
            }
            foreach (var g in groups.Values)
            {
                if (g.Count < 2) continue;
                var sum = Vector3.zero;
                foreach (int i in g) sum += n[i];
                sum.Normalize();
                foreach (int i in g) n[i] = sum;
            }
            m.normals = n;
        }

        static Mesh Save(string name, Mesh mesh)
        {
            mesh.name = name;
            var path = $"{Folder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return StoreInPlace(mesh, existing);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// Writes a freshly built mesh into an existing mesh asset (keeping its GUID, so prefabs stay linked).
        /// Goes through the Mesh API rather than CopySerialized: in a running editor, CopySerialized leaves the
        /// already-uploaded GPU buffers stale, so a rebuilt mesh would draw nothing until Unity restarts.
        /// </summary>
        /// <summary>Saves a generated mesh as an asset, reusing (and keeping the GUID of) any existing one.</summary>
        public static Mesh StoreAsset(Mesh mesh, string path)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return StoreInPlace(mesh, existing);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        internal static Mesh StoreInPlace(Mesh fresh, Mesh existing)
        {
            existing.Clear();
            existing.name = fresh.name;
            existing.indexFormat = fresh.indexFormat;
            existing.SetVertices(fresh.vertices);
            if (fresh.HasVertexAttribute(VertexAttribute.Normal)) existing.SetNormals(fresh.normals);
            if (fresh.HasVertexAttribute(VertexAttribute.Tangent)) existing.SetTangents(fresh.tangents);
            if (fresh.HasVertexAttribute(VertexAttribute.Color)) existing.SetColors(fresh.colors);
            for (int ch = 0; ch < 8; ch++)
            {
                var attr = VertexAttribute.TexCoord0 + ch;
                if (!fresh.HasVertexAttribute(attr)) continue;
                switch (fresh.GetVertexAttributeDimension(attr))
                {
                    case 2: { var l = new List<Vector2>(); fresh.GetUVs(ch, l); existing.SetUVs(ch, l); break; }
                    case 3: { var l = new List<Vector3>(); fresh.GetUVs(ch, l); existing.SetUVs(ch, l); break; }
                    default: { var l = new List<Vector4>(); fresh.GetUVs(ch, l); existing.SetUVs(ch, l); break; }
                }
            }
            existing.subMeshCount = fresh.subMeshCount;
            for (int sm = 0; sm < fresh.subMeshCount; sm++) existing.SetTriangles(fresh.GetTriangles(sm), sm);
            if (fresh.bindposeCount > 0) { existing.boneWeights = fresh.boneWeights; existing.bindposes = fresh.bindposes; }
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(fresh);
            return existing;
        }
    }
}
