using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static WhenElephantsFly.EditorTools.DreamWorldBuilder;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Region 06, the beignet hot-air balloons (reference 04): giant jam-filled beignets float through the sky
    /// as balloons. Each envelope is a plump fried-dough dome (golden-brown, a pale band round the middle,
    /// powdered sugar on top) tapering through faint gores to a skirt; one side is torn open on a crumb lip
    /// with glossy red jam bulging out and dripping. Fine ropes hang a tiny wicker basket with two passengers.
    /// Nine balloons drift slowly round the whole world, so every region has silhouettes in its sky.
    /// Local units: the envelope is 2.24 wide; a balloon's scale is in metres per unit (about 14).
    /// </summary>
    public static class BalloonRegion
    {
        const string Mats = Root + "/Materials/Beignet Balloons";
        const int Gores = 16;
        const float BasketTop = -1.37f, BasketBottom = -1.55f, BasketHalf = .145f, RopeTopY = -.66f;
        const float OpeningY = -.16f, OpeningHalfPhi = .33f, OpeningHalfY = .30f;

        public static readonly List<DreamBalloonDrift> Balloons = new List<DreamBalloonDrift>();
        const int ShotBalloon = 1;   // the balloon in the reference-04 still

        // (angle from the hero balloon, orbit radius, basket height, metres per unit)
        static readonly (float angle, float radius, float basket, float scale)[] Layout =
        {
            (0, 230, 34, 16), (40, 160, 70, 13), (80, 250, 55, 15), (120, 200, 95, 14), (160, 255, 40, 16),
            (200, 170, 50, 13), (240, 240, 85, 15), (280, 255, 105, 16), (320, 190, 60, 14),
        };

        public static void Build(GameObject region, DreamRoute route, Vector3 start, float startYaw)
        {
            Directory.CreateDirectory(Mats);
            Balloons.Clear();

            var envelopeHigh = Save(EnvelopeMesh(192, 128), "Beignet Envelope");
            var envelopeLow = Save(EnvelopeMesh(64, 44), "Beignet Envelope Low");
            var jamMesh = Save(JamMesh(), "Beignet Jam");
            var ropeMesh = Save(RopeMesh(), "Balloon Ropes");
            var (dough, jam, wicker, rim, cloth, skin, hair) = MakeMaterials();

            // The hero balloon hangs straight ahead of the elephant's first view, low on the horizon.
            var heroPos = start + Quaternion.Euler(0, startYaw - 3, 0) * Vector3.forward * 230;
            float heroAngle = Mathf.Atan2(heroPos.x - start.x, heroPos.z - start.z) * Mathf.Rad2Deg;
            var (mCentre, _, _) = MountainRegion.Layout(route);
            var rng = new System.Random(64);

            for (int i = 0; i < Layout.Length; i++)
            {
                var (dAngle, radius, basket, scale) = Layout[i];
                var root = Child(region, $"Beignet Balloon {i + 1}");
                root.transform.localScale = Vector3.one * scale;

                var env = Child(root, "Envelope");
                env.AddComponent<MeshFilter>().sharedMesh = envelopeHigh;
                var envR = Renderer(env, dough);
                var envLow = Child(root, "Envelope (far)");
                envLow.AddComponent<MeshFilter>().sharedMesh = envelopeLow;
                var envLowR = Renderer(envLow, dough);
                var jamGo = Child(root, "Jam");
                jamGo.AddComponent<MeshFilter>().sharedMesh = jamMesh;
                var jamR = Renderer(jamGo, jam);

                // Ropes, basket and passengers hang from a pivot so the basket can swing behind the envelope.
                var rig = Child(root, "Basket Rig");
                rig.transform.localPosition = new Vector3(0, RopeTopY, 0);
                var ropes = Child(rig, "Ropes");
                ropes.transform.localPosition = new Vector3(0, -RopeTopY, 0);
                ropes.AddComponent<MeshFilter>().sharedMesh = ropeMesh;
                var ropesR = Renderer(ropes, rim);
                var basketGo = Box(rig, "Wicker Basket", new Vector3(0, (BasketTop + BasketBottom) * .5f - RopeTopY, 0), new Vector3(BasketHalf * 2, BasketTop - BasketBottom, BasketHalf * 2), wicker);
                basketGo.AddComponent<BoxCollider>();
                var rimGo = Box(rig, "Basket Rim", new Vector3(0, BasketTop - RopeTopY, 0), new Vector3(BasketHalf * 2 + .012f, .02f, BasketHalf * 2 + .012f), rim);
                var people = new List<Renderer>();
                for (int k = 0; k < 2; k++)
                {
                    float x = k == 0 ? -.05f : .055f;
                    var body = Primitive(PrimitiveType.Capsule, rig, $"Passenger {k + 1}", new Vector3(x, BasketTop - RopeTopY - .005f, .03f), new Vector3(.055f, .05f, .04f), cloth);
                    var head = Primitive(PrimitiveType.Sphere, rig, $"Passenger {k + 1} Head", new Vector3(x, BasketTop - RopeTopY + .065f, .03f), Vector3.one * .036f, skin);
                    var hairGo = Primitive(PrimitiveType.Sphere, rig, $"Passenger {k + 1} Hair", new Vector3(x, BasketTop - RopeTopY + .074f, .025f), new Vector3(.038f, .026f, .038f), hair);
                    people.Add(body); people.Add(head); people.Add(hairGo);
                }

                // Near: full detail. Far: a lighter envelope, the jam and the basket.
                var lod = root.AddComponent<LODGroup>();
                var near = new List<Renderer> { envR, jamR, ropesR, basketGo.GetComponent<Renderer>(), rimGo.GetComponent<Renderer>() };
                near.AddRange(people);
                lod.SetLODs(new[]
                {
                    new LOD(.22f, near.ToArray()),
                    new LOD(.004f, new[] { envLowR, jamR, basketGo.GetComponent<Renderer>(), rimGo.GetComponent<Renderer>() }),
                });
                lod.RecalculateBounds();

                // For flight later: the envelope and basket are solid.
                var sphere = root.AddComponent<SphereCollider>();
                sphere.center = new Vector3(0, .05f, 0); sphere.radius = 1.0f;

                var drift = root.AddComponent<DreamBalloonDrift>();
                drift.centre = new Vector3(start.x, 0, start.z);
                drift.radius = radius;
                drift.startAngle = heroAngle + dAngle;
                drift.basketHeight = start.y + basket;
                drift.hangBelow = -BasketBottom * scale;
                drift.angularSpeed = -.2f;
                drift.phase = i == 0 ? 0 : (float)rng.NextDouble() * Mathf.PI * 2;
                drift.facingOffset = i == 0 ? 0 : i == ShotBalloon ? 180 : (float)(rng.NextDouble() * 60 - 30);
                drift.bobPeriod = 19 + (float)rng.NextDouble() * 8;
                drift.basketPeriod = 2 * Mathf.PI * Mathf.Sqrt((RopeTopY - BasketBottom) * scale / 9.81f);
                drift.basketRig = rig.transform;
                drift.mountainCentre = mCentre;
                drift.mountainRadius = MountainRegion.BaseRadius + 20;
                drift.mountainHeight = MountainRegion.PeakHeight + 15;   // ridges and the cloud collar
                drift.clearance = 30;
                drift.Apply(0);
                Balloons.Add(drift);
            }

            // At balloon altitude (above every ground still) the air turns clear and sunny, as in reference 04,
            // with the sun behind the viewer of the hero shot so the jam glistens.
            var (camPos, focus) = HeroShot();
            var view = focus - camPos;
            var zone = Child(region, "Lighting Zone (balloon altitude)").AddComponent<LightingZone>();
            zone.transform.position = new Vector3(start.x, start.y + 120, start.z);
            zone.innerRadius = 600; zone.outerRadius = 800;
            zone.height = 40; zone.heightFalloff = 20;   // 80-160 m: nothing on the ground reaches it
            zone.look = BalloonLook(Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg + 65);
        }

        public static DreamLook BalloonLook(float sunYaw) => new DreamLook
        {
            sunAngles = new Vector2(38, sunYaw),
            sunColor = new Color(1f, .92f, .78f), sunIntensity = 1.4f, shadowStrength = .7f,
            ambientSky = new Color(.55f, .66f, .88f), ambientEquator = new Color(.78f, .76f, .70f), ambientGround = new Color(.42f, .46f, .32f),
            skyTop = new Color(.16f, .40f, .84f), skyHorizon = new Color(.70f, .82f, .95f), skyBottom = new Color(.80f, .84f, .86f),
            skyGlow = new Color(1f, .95f, .85f), skyGlowStrength = .25f,
            fogColor = new Color(.74f, .83f, .93f), fogDensity = .0006f,
            exposure = 0, saturation = 14, contrast = 16, colorFilter = Color.white, reflectionIntensity = 1f,
            cloudBlend = .3f, cloudExposure = .95f,
        };

        /// <summary>
        /// The reference-04 still: telephoto, three-quarters onto the torn side of a balloon whose opening faces
        /// out of the world, so the camera looks inward over the dream.
        /// </summary>
        static (Vector3 from, Vector3 to) HeroShot()
        {
            var b = Balloons[ShotBalloon].transform;
            float s = b.localScale.x;
            var facing = b.forward; facing.y = 0; facing.Normalize();   // the torn side
            var camDir = Quaternion.Euler(0, 30, 0) * facing;
            var focus = b.position + Vector3.down * .3f * s;
            // Slightly below, looking up: the balloon against the sky, the land a hazy strip at the bottom.
            return (focus + camDir * 6.8f * s + Vector3.down * .35f * s, focus + Vector3.up * .12f * s);
        }

        static MeshRenderer Renderer(GameObject go, Material m)
        {
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;   // far above the shadow distance
            return r;
        }

        static GameObject Box(GameObject parent, string name, Vector3 pos, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static Renderer Primitive(PrimitiveType type, GameObject parent, string name, Vector3 pos, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        // ---------------- envelope shape ----------------

        // The profile runs t = 0 (crown) .. 1 (closed mouth): dome, tapering belly, skirt, mouth.
        static void Profile(float t, out float y, out float r)
        {
            if (t <= .42f) { float th = t / .42f * Mathf.PI * .5f; y = -.08f + .76f * Mathf.Cos(th); r = 1.16f * Mathf.Sin(th); }
            else if (t <= .86f) { float s = (t - .42f) / .44f; y = -.08f - .83f * s; r = .31f + .85f * Mathf.Pow(1 - Mathf.Pow(s, 1.6f), .7f); }
            else if (t <= .97f) { float s = (t - .86f) / .11f; y = -.91f - .24f * s; r = .31f - .04f * s; }
            else { float s = (t - .97f) / .03f; y = -1.15f + .06f * s; r = .27f * (1 - s); }
        }

        /// <summary>Envelope radius at height y (dome and belly), for placing the jam on the surface.</summary>
        static float RadiusAt(float y)
        {
            if (y >= -.08f) { float q = (y + .08f) / .76f; return 1.16f * Mathf.Sqrt(Mathf.Max(0, 1 - q * q)); }
            float s = Mathf.Clamp01((-.08f - y) / .83f);
            return .31f + .85f * Mathf.Pow(1 - Mathf.Pow(s, 1.6f), .7f);
        }

        /// <summary>Distance-like measure from the torn opening's centre: 1 at its ragged edge.</summary>
        static float Opening(float phi, float y)
        {
            float dx = phi / OpeningHalfPhi, dy = (y - OpeningY) / OpeningHalfY;
            float e = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
            return e * (1 + .07f * Mathf.Sin(5 * a + 1.3f) + .05f * Mathf.Sin(9 * a + .4f) + .035f * Mathf.Sin(17 * a + 2) + .025f * Mathf.Sin(29 * a + 4.1f) + .06f * (Mathf.PerlinNoise(a * 1.7f + 3, .5f) - .5f));
        }

        static float Noise3(Vector3 p) =>
            (Mathf.PerlinNoise(p.x + 11.3f, p.y + 3.1f) + Mathf.PerlinNoise(p.y + 31.7f, p.z + 7.9f) + Mathf.PerlinNoise(p.z + 71.3f, p.x + 19.4f)) / 3f - .5f;

        static float Radius(float phi, float t, out float y)
        {
            Profile(t, out y, out float r);
            if (t >= .97f) return r;
            var dir = new Vector3(Mathf.Sin(phi), y, Mathf.Cos(phi));
            float g = Mathf.Abs(Mathf.Sin(phi * Gores * .5f));
            float w = Mathf.Lerp(.006f, .045f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, -.45f, y)));
            r *= 1 - w + w * Mathf.Sqrt(g);                                     // puffed gores, creased seams
            r *= 1 - .016f * Mathf.Exp(-Mathf.Pow((y + .10f) / .03f, 2));       // the beignet's seam above the pale band
            r *= 1 + .014f * Mathf.Exp(-Mathf.Pow((y + .27f) / .13f, 2));       // the band puffs out slightly
            r *= 1 + .022f * Noise3(dir * 2.5f) + .008f * Noise3(dir * 8f);     // fried-dough irregularity
            if (t < .86f)
            {
                float e = Opening(Mathf.Atan2(Mathf.Sin(phi), Mathf.Cos(phi)), y);
                float top = Mathf.Clamp01((y - OpeningY) / OpeningHalfY);
                r += -.12f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.0f, .6f, e))
                     + .032f * (1 + .6f * top) * Mathf.Exp(-Mathf.Pow((e - 1.02f) / .09f, 2));   // torn crumb lip
            }
            return r;
        }

        static Mesh EnvelopeMesh(int lon, int lat)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i <= lon; i++)
            for (int j = 0; j <= lat; j++)
            {
                float u = i / (float)lon, t = j / (float)lat;
                float phi = (u - .5f) * Mathf.PI * 2;   // the seam is at the back; the opening faces +z
                float r = Radius(phi, t, out float y);
                v.Add(new Vector3(Mathf.Sin(phi) * r, y, Mathf.Cos(phi) * r));
                uv.Add(new Vector2(u, 1 - t));
            }
            for (int i = 0; i < lon; i++)
            for (int j = 0; j < lat; j++)
            {
                int a = i * (lat + 1) + j, b = a + 1, c = a + lat + 1, d = c + 1;
                tris.AddRange(new[] { a, b, c, c, b, d });
            }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            int probe = (lon / 4) * (lat + 1) + (int)(lat * .45f);   // a vertex on the side, near the equator
            if (Vector3.Dot(m.normals[probe], new Vector3(v[probe].x, 0, v[probe].z)) < 0)
            {
                for (int k = 0; k < tris.Count; k += 3) { int tmp = tris[k + 1]; tris[k + 1] = tris[k + 2]; tris[k + 2] = tmp; }
                m.SetTriangles(tris, 0); m.RecalculateNormals();
            }
            DreamMeshes.WeldNormals(m);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        // ---------------- jam ----------------

        static Vector3 Surface(float phi, float y, float lift) { float r = RadiusAt(y) + lift; return new Vector3(Mathf.Sin(phi) * r, y, Mathf.Cos(phi) * r); }

        static Mesh JamMesh()
        {
            // Glossy lumps filling the crater and bulging out, plus one drip running down over the pale band.
            var blobs = new List<(float phi, float y, float rx, float ry)>();
            var jr = new System.Random(7);
            for (int tries = 0; blobs.Count < 10 && tries < 2000; tries++)
            {
                float phi = ((float)jr.NextDouble() * 2 - 1) * OpeningHalfPhi;
                float y = OpeningY + ((float)jr.NextDouble() * 2 - 1) * OpeningHalfY;
                float e = Opening(phi, y);
                float sag = Mathf.InverseLerp(OpeningY + OpeningHalfY, OpeningY - OpeningHalfY, y);   // jam pools low
                if (e > .62f + .12f * sag) continue;
                float size = Mathf.Lerp(.11f, .17f, (float)jr.NextDouble()) * Mathf.Lerp(.85f, 1.15f, sag);
                blobs.Add((phi, y, size, size * Mathf.Lerp(.75f, .95f, (float)jr.NextDouble())));
            }
            var ellipsoids = new List<(Vector3 c, Vector3 radii, Quaternion rot)>();
            foreach (var b in blobs)
            {
                var n = new Vector3(Mathf.Sin(b.phi), 0, Mathf.Cos(b.phi));
                var c = Surface(b.phi, b.y, -.035f);
                ellipsoids.Add((c, new Vector3(b.rx, b.ry, .075f), Quaternion.LookRotation(n, Vector3.up)));
            }
            var drip = new List<Vector3>();
            for (int k = 0; k <= 6; k++) { float y = Mathf.Lerp(-.36f, -.60f, k / 6f); drip.Add(Surface(-.12f + .02f * k / 6f, y, .012f)); }
            float Sdf(Vector3 p)
            {
                float d = 10;
                foreach (var e in ellipsoids) d = DreamSdf.SmoothUnion(d, DreamSdf.Ellipsoid(p, e.c, e.radii, e.rot), .07f);
                for (int k = 0; k < drip.Count - 1; k++)
                {
                    float rad = Mathf.Lerp(.03f, .02f, k / (float)(drip.Count - 1));
                    d = DreamSdf.SmoothUnion(d, DreamSdf.Capsule(p, drip[k], drip[k + 1], rad), .03f);
                }
                d = DreamSdf.SmoothUnion(d, DreamSdf.Sphere(p, drip[drip.Count - 1] + Vector3.down * .012f, .034f), .02f);
                return d;
            }
            var bounds = new Bounds(new Vector3(0, -.22f, .97f), new Vector3(.9f, .98f, .58f));
            return DreamSdf.Mesh(Sdf, bounds, .011f);
        }

        // ---------------- ropes ----------------

        static Mesh RopeMesh()
        {
            const float radius = .0035f; const int sides = 5;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tris = new List<int>();
            for (int k = 0; k < 8; k++)
            {
                float phi = (k * 45 + 22.5f) * Mathf.Deg2Rad;
                var top = Surface(phi, RopeTopY, .004f);
                var corner = new Vector3(Mathf.Sign(Mathf.Sin(phi)) * (BasketHalf - .01f), BasketTop, Mathf.Sign(Mathf.Cos(phi)) * (BasketHalf - .01f));
                var axis = (corner - top).normalized;
                var side = Vector3.Cross(axis, Vector3.up).normalized; var up = Vector3.Cross(side, axis);
                int baseIndex = v.Count;
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2;
                    var o = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    v.Add(top + o * radius); n.Add(o);
                    v.Add(corner + o * radius); n.Add(o);
                }
                for (int s = 0; s < sides; s++)
                {
                    int a0 = baseIndex + s * 2, a1 = a0 + 1, b0 = baseIndex + (s + 1) % sides * 2, b1 = b0 + 1;
                    tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(tris, 0);
            // Make sure the faces point outward (cheap check on the first quad).
            var tv = m.vertices;
            var fn = Vector3.Cross(tv[tris[1]] - tv[tris[0]], tv[tris[2]] - tv[tris[0]]);
            if (Vector3.Dot(fn, n[tris[0]] + n[tris[1]] + n[tris[2]]) < 0)
            {
                for (int k = 0; k < tris.Count; k += 3) { int tmp = tris[k + 1]; tris[k + 1] = tris[k + 2]; tris[k + 2] = tmp; }
                m.SetTriangles(tris, 0);
            }
            m.RecalculateBounds();
            return m;
        }

        // ---------------- materials and textures ----------------

        static (Material dough, Material jam, Material wicker, Material rim, Material cloth, Material skin, Material hair) MakeMaterials()
        {
            var (albedo, normal) = PastryTextures();
            var pastry = Shader.Find("WhenElephantsFly/Pastry");
            var dough = Material($"{Mats}/Beignet Dough.mat", pastry);
            dough.SetTexture("_BaseMap", albedo);
            dough.SetColor("_BaseColor", Color.white);
            dough.SetTexture("_BumpMap", normal); dough.SetFloat("_BumpScale", 1f);
            dough.SetFloat("_Smoothness", 1);
            dough.SetFloat("_FogAmount", .2f);
            dough.SetFloat("_Ambient", .45f);
            dough.SetColor("_Warmth", new Color(.62f, .34f, .12f));

            var jam = Material($"{Mats}/Raspberry Jam.mat", Shader.Find("WhenElephantsFly/Gummy"));
            jam.SetColor("_BaseColor", new Color(.62f, .0f, .03f));
            jam.SetColor("_DeepColor", new Color(.26f, .0f, .01f));
            jam.SetFloat("_ThicknessPower", 1.1f);
            jam.SetFloat("_Transmission", 1.0f);
            jam.SetFloat("_Glow", .05f);
            jam.SetFloat("_Smoothness", .96f); jam.SetFloat("_Wrap", .3f);
            jam.SetFloat("_SugarBump", 0);
            jam.SetFloat("_Sparkle", 0);
            jam.SetFloat("_Reflection", 1.3f);
            jam.SetFloat("_FogAmount", .2f);

            var wicker = Material($"{Mats}/Wicker.mat", pastry);
            wicker.SetTexture("_BaseMap", WickerTexture());
            wicker.SetTextureScale("_BaseMap", new Vector2(2, 1.5f));
            wicker.SetColor("_BaseColor", Color.white);
            wicker.SetFloat("_Smoothness", .2f); wicker.SetFloat("_FogAmount", .35f);

            Material Plain(string name, Color c, float smooth)
            {
                var m = Material($"{Mats}/{name}.mat", pastry);
                m.SetTexture("_BaseMap", null); m.SetTexture("_BumpMap", null); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_FogAmount", .35f);
                return m;
            }
            return (dough, jam, wicker,
                Plain("Rope and Leather", new Color(.36f, .25f, .16f), .25f),
                Plain("Passenger Jacket", new Color(.12f, .16f, .28f), .3f),
                Plain("Passenger Skin", new Color(.86f, .64f, .50f), .35f),
                Plain("Passenger Hair", new Color(.20f, .13f, .08f), .3f));
        }

        static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
        }

        /// <summary>
        /// Fried-dough skin painted in the envelope's own coordinates (u round, v down the profile):
        /// deep golden-brown, a pale band round the middle, gore seams with faint load tapes, fine pores,
        /// powdered sugar on the dome and a creamy crumb round the torn opening. Alpha is smoothness.
        /// </summary>
        static (Texture2D albedo, Texture2D normal) PastryTextures()
        {
            const int W = 2048, H = 1024;
            var col = new Color[W * H];
            var height = new float[W * H];
            for (int py = 0; py < H; py++)
            {
                float t = 1 - (py + .5f) / H;
                Profile(t, out float y, out float pr);
                for (int px = 0; px < W; px++)
                {
                    float phi = ((px + .5f) / W - .5f) * Mathf.PI * 2;
                    var dir = new Vector3(Mathf.Sin(phi) * Mathf.Max(pr, .3f), y, Mathf.Cos(phi) * Mathf.Max(pr, .3f));
                    float big = Noise3(dir * 3) + .5f, mid = Noise3(dir * 11) + .5f, fine = Noise3(dir * 60) + .5f;
                    float rnd = Hash(px, py);

                    // Golden-brown by height: darker crown, golden shoulders, pale band, brown belly, golden skirt.
                    Color c;
                    var brownTop = Color.Lerp(new Color(.52f, .21f, .03f), new Color(.76f, .36f, .07f), big);
                    var golden = Color.Lerp(new Color(.80f, .40f, .08f), new Color(.92f, .54f, .15f), big);
                    var pale = Color.Lerp(new Color(.88f, .68f, .38f), new Color(.96f, .83f, .56f), mid);
                    var belly = Color.Lerp(new Color(.42f, .17f, .03f), new Color(.62f, .28f, .06f), big);
                    var skirt = Color.Lerp(new Color(.82f, .54f, .22f), new Color(.93f, .69f, .36f), big);
                    if (y > .25f) c = Color.Lerp(golden, brownTop, Mathf.InverseLerp(.25f, .6f, y));
                    else c = golden;
                    float bandTop = -.10f + (mid - .5f) * .03f, bandBottom = -.40f + (big - .5f) * .08f;
                    float band = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(bandTop + .012f, bandTop - .012f, y)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(bandBottom - .06f, bandBottom + .03f, y));
                    var lower = Color.Lerp(belly, skirt, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.62f, -.95f, y)));
                    lower = Color.Lerp(lower, golden, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.62f, -.44f, y)) * .7f);
                    if (y < bandTop) c = lower;
                    c = Color.Lerp(c, pale, band);
                    if (t > .97f) c = new Color(.30f, .17f, .07f);   // inside the mouth
                    else if (y < -1.10f) c *= .7f;                      // the skirt's darker rim
                    c *= .93f + fine * .14f;
                    float smooth = Mathf.Lerp(.42f, .30f, band);
                    float h = big * .5f + mid * .35f + fine * .25f;

                    // Gore seams and their faint load tapes.
                    float seam = Mathf.Abs(Mathf.Sin(phi * Gores * .5f));
                    float tape = Mathf.Exp(-Mathf.Pow(seam / .012f, 2)) * (y < -.08f ? .55f : .3f);
                    c = Color.Lerp(c, new Color(.95f, .86f, .68f), tape);
                    float crease = Mathf.Exp(-Mathf.Pow(seam / .05f, 2)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.1f, -.5f, y));
                    c = Color.Lerp(c, c * .62f, crease * .7f);
                    h -= Mathf.Exp(-Mathf.Pow(seam / .03f, 2)) * .25f;

                    // Pores.
                    if (rnd > .993f) { c *= .78f; h -= .4f; }

                    // The torn opening: creamy crumb with air holes, toasted at the edge.
                    float e = t < .86f ? Opening(phi, y) : 9;
                    float crumb = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.16f, 1.06f, e));
                    if (crumb > 0)
                    {
                        var cr = Color.Lerp(new Color(.86f, .73f, .48f), new Color(.98f, .92f, .76f), mid) * (rnd > .9f ? .82f : 1);
                        cr = Color.Lerp(cr, new Color(.80f, .56f, .28f), Mathf.Exp(-Mathf.Pow((e - 1.07f) / .03f, 2)) * .6f);
                        c = Color.Lerp(c, cr, crumb);
                        smooth = Mathf.Lerp(smooth, .12f, crumb);
                        h = Mathf.Lerp(h, mid * .4f + (rnd > .88f ? -.5f : rnd * .3f), crumb);
                    }

                    // Powdered sugar: thick on the dome, thinning into speckles towards the shoulders.
                    float amount = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.06f, .55f, y)) * (.6f + .8f * (big - .5f) + .25f);
                    float clump = Noise3(dir * 24) + .5f;
                    float speck = clump * .55f + fine * .2f + rnd * .25f;
                    float sugar = Mathf.Clamp01((amount - (1 - speck)) * 6) * (crumb > .5f ? .3f : 1);
                    if (sugar > 0)
                    {
                        c = Color.Lerp(c, new Color(.98f, .97f, .95f) * (.94f + rnd * .06f), sugar * .92f);
                        smooth = Mathf.Lerp(smooth, .08f, sugar);
                        h += sugar * (.25f + rnd * .3f);
                    }
                    c.a = smooth;
                    col[py * W + px] = c;
                    height[py * W + px] = h;
                }
            }
            var albedo = new Texture2D(W, H, TextureFormat.RGBA32, true);
            albedo.SetPixels(col); albedo.Apply();
            var nt = new Texture2D(W, H, TextureFormat.RGBA32, true, true);
            var np = new Color[W * H];
            for (int py = 0; py < H; py++)
            for (int px = 0; px < W; px++)
            {
                float l = height[py * W + (px - 1 + W) % W], r = height[py * W + (px + 1) % W];
                float d = height[Mathf.Max(0, py - 1) * W + px], u = height[Mathf.Min(H - 1, py + 1) * W + px];
                var n = new Vector3((l - r) * 1.6f, (d - u) * 1.6f, 1).normalized;
                np[py * W + px] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
            }
            nt.SetPixels(np); nt.Apply();
            var a = WriteTexture(albedo, "Beignet Dough_Albedo", false, 2048);
            var n2 = WriteTexture(nt, "Beignet Dough_Normal", true, 2048);
            return (a, n2);
        }

        static Texture2D WickerTexture()
        {
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                int row = y / 16, colm = x / 32;
                float across = Mathf.Sin((y % 16) / 16f * Mathf.PI);           // rounded weaver strands
                bool over = (row + colm) % 2 == 0;
                float stake = Mathf.Exp(-Mathf.Pow(((x % 32) - 16) / 3f, 2));   // upright stakes showing between
                float shade = (.55f + .45f * across) * (over ? 1 : .78f) * (1 - stake * .35f * (over ? 0 : 1));
                var c = Color.Lerp(new Color(.55f, .38f, .20f), new Color(.82f, .64f, .40f), shade) * (.92f + Hash(x, y) * .1f);
                c.a = .5f;
                px[y * S + x] = c;
            }
            tex.SetPixels(px); tex.Apply();
            return WriteTexture(tex, "Wicker_Albedo", false, 256);
        }

        static Texture2D WriteTexture(Texture2D tex, string name, bool normal, int maxSize)
        {
            Directory.CreateDirectory(DreamTextures.Folder);
            string path = $"{DreamTextures.Folder}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = !normal;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = false;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.wrapModeU = TextureWrapMode.Repeat;
            imp.wrapModeV = normal || name.StartsWith("Beignet") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.maxTextureSize = maxSize;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Mesh Save(Mesh m, string name)
        {
            m.name = name;
            var path = $"{DreamMeshes.Folder}/Balloons/{name}.asset";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ---------------- viewpoints ----------------

        public static void AddViewpoints(GameObject views, DreamRoute route)
        {
            if (Balloons.Count == 0) return;
            void Cine(string name, Vector3 from, Vector3 to, float fov)
            {
                var v = Child(views, name).AddComponent<DreamViewpoint>();
                v.kind = DreamViewpoint.Kind.Cinematic;
                v.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, Vector3.up));
                v.fieldOfView = fov;
            }
            // Reference 04's framing: telephoto, a little above the balloon, the land spread out far below.
            var (from, to) = HeroShot();
            Cine("C18 A beignet balloon", from, to, 32);

            // The opening view without the elephant: the first balloon hanging over the dome, straight ahead.
            var ground = route.Beside(4, .5f, 3.2f);
            var hero = Balloons[0].transform.position;
            var d = hero - ground;
            float elevation = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            var flat = new Vector3(d.x, 0, d.z).normalized;
            Cine("C19 A balloon over the inflatables", ground, ground + flat * 100 + Vector3.up * 100 * Mathf.Tan(elevation * .6f * Mathf.Deg2Rad), 46);
            var g = Child(views, "G18 A balloon on the horizon").AddComponent<DreamViewpoint>();
            g.kind = DreamViewpoint.Kind.Gameplay; g.routeDistance = 8; g.lookUp = .35f;
        }
    }
}
