using System.Collections.Generic;
using UnityEngine;

namespace WhenElephantsFly.Game
{
    /// <summary>Procedural meshes, chimes and particle bursts for the game layer (no new art assets needed).</summary>
    public static class GameFx
    {
        // ---------------- meshes ----------------

        /// <summary>A four-pointed star with a faceted, gem-like bulge on both faces (height 2, centred).</summary>
        public static Mesh Star()
        {
            const int points = 4;
            var v = new List<Vector3>(); var t = new List<int>();
            var outline = new Vector3[points * 2];
            for (int i = 0; i < outline.Length; i++)
            {
                float a = i * Mathf.PI / points + Mathf.PI / 2;
                float r = i % 2 == 0 ? 1f : .3f;
                outline[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0);
            }
            foreach (float side in new[] { 1f, -1f })
            {
                var apex = new Vector3(0, 0, .26f * side);
                for (int i = 0; i < outline.Length; i++)
                {
                    var a = outline[i]; var b = outline[(i + 1) % outline.Length];
                    int k = v.Count;
                    v.Add(apex); v.Add(a); v.Add(b);   // separate vertices: flat facets catch the light
                    if (side > 0) { t.Add(k); t.Add(k + 2); t.Add(k + 1); } else { t.Add(k); t.Add(k + 1); t.Add(k + 2); }
                }
            }
            var m = new Mesh { name = "Game Star" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        public static Mesh Torus(float major, float minor, int segU = 64, int segV = 16)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= segU; i++)
            {
                float u = i / (float)segU * Mathf.PI * 2;
                var dir = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0);
                for (int j = 0; j <= segV; j++)
                {
                    float w = j / (float)segV * Mathf.PI * 2;
                    var normal = dir * Mathf.Cos(w) + Vector3.forward * Mathf.Sin(w);
                    v.Add(dir * major + normal * minor); n.Add(normal); uv.Add(new Vector2(i / (float)segU, j / (float)segV));
                }
            }
            for (int i = 0; i < segU; i++)
                for (int j = 0; j < segV; j++)
                {
                    int a = i * (segV + 1) + j, b = a + segV + 1;
                    t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
                }
            var m = new Mesh { name = "Game Torus" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        public static Mesh Quad()
        {
            var m = new Mesh { name = "Game Quad" };
            m.SetVertices(new List<Vector3> { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
            m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        public static GameObject Visual(string name, Transform parent, Mesh mesh, Material mat, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        // ---------------- particles ----------------

        /// <summary>A non-looping particle system that only emits on request (bursts).</summary>
        public static ParticleSystem Burst(string name, Transform parent, Material mat, float size = .5f, float speed = 6, float life = 1.1f, float gravity = -.15f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false;
            main.duration = 1;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .5f, size);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            var em = ps.emission; em.rateOverTime = 0;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .4f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, .2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
            return ps;
        }

        public static void Emit(ParticleSystem ps, Vector3 at, int count, Color color, float radius = .4f)
        {
            if (!ps) return;
            var p = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true, startColor = color };
            var shape = ps.shape; shape.radius = radius;
            ps.Emit(p, count);
        }

        // ---------------- sound ----------------

        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        /// <summary>A bell-like chime: each note is a sine with soft inharmonic partials and an exponential decay.</summary>
        public static AudioClip Chime(string name, float[] notesHz, float spacing, float decay, float length)
        {
            if (clips.TryGetValue(name, out var c) && c) return c;
            const int rate = 44100;
            int n = Mathf.CeilToInt(rate * length);
            var data = new float[n];
            for (int k = 0; k < notesHz.Length; k++)
            {
                int start = Mathf.FloorToInt(k * spacing * rate);
                float f = notesHz[k];
                for (int i = start; i < n; i++)
                {
                    float t = (i - start) / (float)rate;
                    float env = Mathf.Min(1, t / .004f) * Mathf.Exp(-t / decay);
                    float s = Mathf.Sin(2 * Mathf.PI * f * t) + .35f * Mathf.Sin(2 * Mathf.PI * f * 2.01f * t) * Mathf.Exp(-t / (decay * .4f))
                              + .18f * Mathf.Sin(2 * Mathf.PI * f * 3.98f * t) * Mathf.Exp(-t / (decay * .25f));
                    data[i] += s * env * .22f;
                }
            }
            float peak = 0; foreach (var x in data) peak = Mathf.Max(peak, Mathf.Abs(x));
            if (peak > .95f) for (int i = 0; i < n; i++) data[i] *= .95f / peak;
            c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(data, 0);
            clips[name] = c;
            return c;
        }

        // Pentatonic steps above C6 for rising collect chimes.
        static readonly float[] Scale = { 1046.5f, 1174.7f, 1318.5f, 1568f, 1760f, 2093f, 2349.3f, 2637f, 3136f, 3520f, 4186f, 4698.6f };

        public static AudioClip Collect(int step) { int i = Mathf.Clamp(step, 0, Scale.Length - 1); return Chime("collect" + i, new[] { Scale[i] * .5f, Scale[i] }, .07f, .35f, 1.2f); }
        public static AudioClip BonusChime() => Chime("bonus", new[] { 1568f, 2093f, 2637f }, .05f, .3f, 1.1f);
        public static AudioClip PassThrough() => Chime("through", new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1568f }, .06f, .9f, 2.4f);
        public static AudioClip LevelComplete() => Chime("complete", new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 783.99f, 1046.5f, 1318.5f }, .12f, .8f, 3f);
        public static AudioClip Gateway() => Chime("gateway", new[] { 392f, 587.33f, 783.99f, 1174.7f }, .09f, 1.1f, 2.6f);
        public static AudioClip Finale() => Chime("finale", new[] { 261.63f, 392f, 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1568f, 2093f }, .16f, 1.6f, 5f);
        public static AudioClip Bump() => Chime("bump", new[] { 196f, 146.8f }, .05f, .18f, .6f);
    }
}
