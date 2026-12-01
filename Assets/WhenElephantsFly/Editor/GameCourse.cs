using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using WhenElephantsFly.Flight;
using WhenElephantsFly.Game;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Designs the game as ONE continuous flight line through the six worlds (a roller-coaster track, not a set of
    /// checkpoints), then places the circles on it:
    ///  1. hand-laid anchor points per world (open sky round the centre, the Paris street and its donut, round the
    ///     beignet balloon, a wave over the sunset sea, a climbing spiral beside the sugar mountain);
    ///  2. a smooth curve through them, relaxed until it is clear of scenery (the elephant's body plus a margin), above
    ///     the floor, with gentle turns and climbs the elephant can actually fly (measured: about 11.5 m turning
    ///     radius at full tilt, climb 5 m/s and descent 4 m/s at a 10 m/s cruise);
    ///  3. circles on the straight stretches, square to the line, spaced for the cruise speed, big at first.
    /// The line runs from each level's start to the next level's gateway, so finishing a level flows on.
    /// </summary>
    public static class GameCourse
    {
        public const int Version = 3;
        const float Step = 2;

        /// <summary>Comfort limits per level: what a first-time player can follow with body and voice.</summary>
        public struct Comfort
        {
            public float minTurnRadius, maxSlope, hole, minSpacing, maxSpacing, firstOffset;
            public float spacing, frame;
            /// <summary>The line must curve no tighter than this over the 20 m before a circle (no sharp turn into it).</summary>
            public float approachRadius;
            /// <summary>Clearance kept between a frame and scenery (the street is narrow).</summary>
            public float frameMargin;
            public GateShape[] shapes; public string[] materials; public GateMotion motion; public float motionAmount, motionPeriod;
        }

        public static readonly Comfort[] Levels =
        {
            // 1 Playground: big circles, gentle curves, short gaps, barely any height change. (The one bend after
            // take-off is tighter, 18–20 m, but flown at take-off speed: about the same turn rate as 35 m at cruise.)
            new Comfort { minTurnRadius = 18, approachRadius = 34, frameMargin = .9f, maxSlope = .14f, hole = 7.6f, spacing = 40, minSpacing = 30, maxSpacing = 56, firstOffset = 16, frame = .75f,
                          shapes = new[] { GateShape.Ring, GateShape.Organic, GateShape.Hexagon, GateShape.Ring }, materials = new[] { "Vinyl Cobalt", "Vinyl Tangerine", "Vinyl Lemon", "Vinyl Cherry" } },
            // 2 Gummy: a gentle slalom, a little more height.
            new Comfort { minTurnRadius = 25, approachRadius = 24, frameMargin = .9f, maxSlope = .2f, hole = 7.2f, spacing = 44, minSpacing = 32, maxSpacing = 62, firstOffset = 26, frame = .95f,
                          shapes = new[] { GateShape.Organic, GateShape.Ring }, materials = new[] { "Gummy Emerald", "Gummy Purple", "Gummy Orange", "Gummy Cobalt", "Gummy Cherry", "Gummy Amber" },
                          motion = GateMotion.Wobble, motionAmount = .8f, motionPeriod = 6 },
            // 3 Paris: precision in the street (narrower openings, the donut).
            new Comfort { minTurnRadius = 22, approachRadius = 30, frameMargin = .35f, maxSlope = .22f, hole = 5.2f, spacing = 26, minSpacing = 18, maxSpacing = 60, firstOffset = 30, frame = .45f,
                          shapes = new[] { GateShape.Arch, GateShape.Ring }, materials = new[] { "Smooth Stone Trim", "Wrought Iron" } },
            // 4 Bakery: round the drifting balloon, climbing then descending; the circles bob.
            new Comfort { minTurnRadius = 25, approachRadius = 30, frameMargin = .9f, maxSlope = .26f, hole = 6.8f, spacing = 46, minSpacing = 34, maxSpacing = 64, firstOffset = 28, frame = 1f,
                          shapes = new[] { GateShape.Ring, GateShape.Organic }, materials = new[] { "Beignet Dough", "Raspberry Jam" },
                          motion = GateMotion.Bob, motionAmount = 1.6f, motionPeriod = 7 },
            // 5 Sunset: a wave over the sea, every crest and trough a change of note.
            new Comfort { minTurnRadius = 30, approachRadius = 35, frameMargin = .9f, maxSlope = .36f, hole = 6.8f, spacing = 42, minSpacing = 32, maxSpacing = 60, firstOffset = 30, frame = .5f,
                          shapes = new[] { GateShape.Ring, GateShape.Arch }, materials = new[] { "Soap Bubble", "Finish Ring Gold Glass", "Glass Lemon" } },
            // 6 Sugar storm: all together, a long climbing spiral above the clouds.
            new Comfort { minTurnRadius = 30, approachRadius = 38, frameMargin = .9f, maxSlope = .3f, hole = 6.4f, spacing = 46, minSpacing = 34, maxSpacing = 64, firstOffset = 30, frame = .55f,
                          shapes = new[] { GateShape.Hexagon, GateShape.Star, GateShape.Ring }, materials = new[] { "Game Gate Ice", "Sieve Steel" },
                          motion = GateMotion.Spin, motionAmount = 1.2f },
        };

        /// <summary>Assist strength per level (multiplies GameDirector.assistStrength): strongest at first.</summary>
        static readonly float[] Assist = { 1.2f, 1f, 1f, .85f, .8f, .75f };
        static readonly float[] Forgiveness = { 2.6f, 2.2f, 1.6f, 1.8f, 1.8f, 1.5f };

        /// <summary>Hints for the first circles of each level (shown once, when the circle becomes the target).</summary>
        static readonly string[][] Hints =
        {
            new[] { "Flap your arms to take off: fly through the big circle ahead.", "Lower a shoulder to turn: follow Glow round the curve.", "Stretch your arms out to glide.", "", "", "", "", "Hum a slightly higher note to rise a little." },
            new[] { "Lower your right shoulder: weave right…", "…then your left: a gentle slalom.", "", "Hum higher: the next circle is a little higher.", "" },
            new[] { "Into the street: stay in the middle.", "Line up with the hole and fly straight through the donut!", "", "", "" },
            new[] { "Hum a higher note: climb round the beignet balloon.", "", "", "The circles bob: aim for their middle.", "Hum lower to come down the other side." },
            new[] { "Hum higher for the crest…", "…and lower for the trough. Follow the wave.", "", "", "", "" },
            new[] { "Climb the spiral: keep humming high and lean into the turn.", "", "", "", "", "", "", "", "", "The last circle, above the sugar clouds!" },
        };

        // ---------------- the anchors ----------------

        struct Anchor { public Vector3 p; public int level; public bool pinned; public string tag; }
        static Anchor A(float x, float y, float z, int level, string tag = null) => new Anchor { p = new Vector3(x, y, z), level = level, tag = tag };

        static List<Anchor> Anchors(Transform donut)
        {
            var a = new List<Anchor>();
            // ---- 1 Playground: take off toward the open meadow, then one long gentle left loop round the inflatables.
            a.Add(A(0, 9.5f, 0, 0, "start"));
            // Straight out over open grass (between the pillow hill and the gummy bears) to the first, biggest circle.
            // Then the one tight bend of the level, taken slowly just after take-off, between the hill and the façades.
            a.Add(A(8.5f, 10, 10.5f, 0)); a.Add(A(17, 10.3f, 21, 0)); a.Add(A(20, 10.5f, 30, 0)); a.Add(A(17, 10.6f, 39, 0)); a.Add(A(9, 10.8f, 45, 0));
            a.Add(A(-2, 11, 50, 0)); a.Add(A(-16, 11, 58, 0)); a.Add(A(-31, 11, 68, 0)); a.Add(A(-56, 11, 78, 0)); a.Add(A(-84, 11.5f, 80, 0)); a.Add(A(-104, 12, 64, 0));
            a.Add(A(-111, 12.5f, 38, 0)); a.Add(A(-106, 13, 10, 0)); a.Add(A(-96, 13.5f, -18, 0)); a.Add(A(-79, 14, -44, 0));
            a.Add(A(-55, 14, -62, 0)); a.Add(A(-27, 14, -74, 0));
            // ---- 2 Gummy: a slalom east past the meadow, a wide swing north over the sea, back west.
            a.Add(A(6, 14, -80, 1, "gateway"));
            for (int i = 1; i <= 8; i++)
            {
                float x = 6 + i * 15, w = (x - 6) / 90f * 2 * Mathf.PI;
                a.Add(A(x, 13.5f + 2.5f * Mathf.Sin(w * .5f), -82 - 7.5f * Mathf.Sin(w), 1));
            }
            a.Add(A(150, 17, -70, 1)); a.Add(A(156, 17, -46, 1)); a.Add(A(146, 17, -25, 1)); a.Add(A(124, 16.5f, -15, 1)); a.Add(A(100, 16, -14, 1));
            // ---- 3 Paris: sweep into the street, straight through the donut, out past the last façades.
            a.Add(A(72, 15, -21, 2, "gateway"));
            a.Add(A(52, 14, -18, 2)); a.Add(A(39, 12, -7, 2)); a.Add(A(33.8f, 10, 6, 2)); a.Add(A(32.7f, 8.5f, 17, 2));
            if (donut)
            {
                var c = donut.position; var ax = donut.forward; ax.y = 0; ax.Normalize();
                if (Vector3.Dot(ax, Vector3.forward) < 0) ax = -ax;   // flown northward
                foreach (float k in new[] { -14f, -7, 0, 7, 14 }) a.Add(new Anchor { p = c + ax * k, level = 2, pinned = true, tag = k == 0 ? "donut" : null });
            }
            a.Add(A(31.6f, 8.2f, 68, 2)); a.Add(A(31, 9.5f, 82, 2)); a.Add(A(30.6f, 11.5f, 97, 2)); a.Add(A(29.5f, 14, 113, 2));
            // ---- 4 Bakery: climb round the east and north of the big beignet balloon, then glide down to the sea.
            a.Add(A(28, 17, 130, 3, "gateway"));
            a.Add(A(31, 21, 152, 3)); a.Add(A(37, 26.5f, 178, 3)); a.Add(A(36, 32, 204, 3)); a.Add(A(26, 37.5f, 229, 3));
            a.Add(A(9, 42, 253, 3)); a.Add(A(-15, 45, 267, 3)); a.Add(A(-40, 44, 259, 3)); a.Add(A(-56, 40, 241, 3));
            a.Add(A(-68, 34, 225, 3));
            // ---- 5 Sunset: a wave along the shore of the sunset sea, then down toward the mountain's foot.
            for (int i = 0; i <= 7; i++)
            {
                float th = (-20 - i * 6) * Mathf.Deg2Rad, r = 230 + i * 1.5f;
                float y = 22 + 7 * Mathf.Cos(i * Mathf.PI / 2);   // crest, mid, trough, mid… every ~24 m
                a.Add(A(Mathf.Sin(th) * r, y, Mathf.Cos(th) * r, 4, i == 0 ? "gateway" : null));
            }
            a.Add(A(-219, 24, 92, 4)); a.Add(A(-215, 27, 68, 4)); a.Add(A(-205, 24, 46, 4)); a.Add(A(-194, 26, 24, 4));
            // ---- 6 Sugar storm: a climbing spiral in the open air beside the mountain, finishing above the clouds.
            var centre = new Vector3(-140, 0, -50);
            float y0 = 30, perDeg = .26f * 2 * Mathf.PI * 50 / 360;   // slope .26 on a 50 m radius
            for (int deg = 0; deg <= 560; deg += 30)
            {
                float f = deg * Mathf.Deg2Rad, r = 50 + 5 * Mathf.Sin(f * 2);
                var p = centre + new Vector3(-Mathf.Cos(f) * r, y0 + deg * perDeg, -Mathf.Sin(f) * r);
                a.Add(new Anchor { p = p, level = 5, tag = deg == 0 ? "gateway" : deg == 560 ? "final" : null });
            }
            return a;
        }

        // ---------------- design ----------------

        public static void Design(GameLevelSet set, ElephantFlight flight, StringBuilder sb)
        {
            Physics.SyncTransforms();
            var donut = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Donut" && t.parent && t.parent.name == "The Impossible Donut");
            var anchors = Anchors(donut);
            var line = GameRoute.CatmullRom(anchors.Select(x => x.p).ToList(), Step);
            // Straight runs that must not move (through the donut): from the first to the last pinned anchor.
            var pins = anchors.Where(x => x.pinned).Select(x => x.p).ToList();
            var segments = new List<(Vector3 a, Vector3 b)>();
            if (pins.Count >= 2) segments.Add((pins[0], pins[pins.Count - 1]));
            var ignore = flight.travel;
            Relax(line, anchors, segments, flight, ignore, sb);

            // Cut into levels at the gateway anchors (each level's line runs on to the next level's gateway).
            var cuts = new List<int> { 0 };
            var anchorAt = AnchorSamples(line, anchors);
            for (int k = 0; k < anchors.Count; k++) if (anchors[k].tag == "gateway") cuts.Add(anchorAt[k]);
            cuts.Add(line.Count - 1);
            var donutAt = donut ? donut.position : Vector3.positiveInfinity;
            for (int li = 0; li < set.levels.Count && li < 6; li++)
            {
                var lv = set.levels[li];
                var pts = line.GetRange(cuts[li], cuts[li + 1] - cuts[li] + 1);
                lv.route = GameRoute.Resample(pts, Step);
                lv.assist = Assist[li];
                lv.passForgiveness = Forgiveness[li];
                var route = new GameRoute(lv.route);
                if (li > 0)
                {
                    lv.gateway = route.Evaluate(0);
                    lv.gatewayForward = route.Tangent(4); lv.gatewayForward.y = 0; lv.gatewayForward.Normalize();
                    lv.gatewayRadius = 9;
                    lv.start = lv.gateway;
                }
                else { lv.start = Vector3.zero; lv.startHeading = Heading(route.Tangent(14)); lv.startGrounded = true; }
                PlaceCircles(lv, li, route, flight, donut, sb);
                PlacePearls(lv, li, route, flight);
                sb.AppendLine(Report(li, lv, route, flight));
                sb.AppendLine($"   circles at: {string.Join(", ", lv.required.Select(x => $"{x.routeDistance:F0}{(x.IsGate ? "" : "*")}(r{x.holeRadius:F1})"))}");
            }
        }

        static float Heading(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        static int Nearest(List<Vector3> line, Vector3 p)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < line.Count; i++) { float d = (line[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        /// <summary>Clearance round the line: the body (1.6 m) plus a margin for wobble and the ears.</summary>
        public const float Clearance = 3.6f;
        /// <summary>The body's centre stays this far above the floor (the flight keeps the feet 3.5 m up over land).</summary>
        public const float AboveFloor = 6.4f;

        static void Relax(List<Vector3> line, List<Anchor> anchors, List<(Vector3 a, Vector3 b)> segments, ElephantFlight flight, Transform ignore, StringBuilder sb)
        {
            var probe = new GameObject("route probe") { hideFlags = HideFlags.HideAndDontSave };
            var sphere = probe.AddComponent<SphereCollider>(); sphere.radius = Clearance;
            var cols = new Collider[32];
            int pushed = 0;
            bool[] pinned = null; int[] level = null;
            void Classify()
            {
                pinned = new bool[line.Count]; level = new int[line.Count];
                // Levels: each sample takes the level of the last anchor it has passed (anchors in order along the line).
                var at = AnchorSamples(line, anchors);
                for (int k = 0; k < anchors.Count; k++)
                    for (int i = at[k]; i < (k + 1 < anchors.Count ? at[k + 1] : line.Count); i++) level[i] = anchors[k].level;
                foreach (var (a, b) in segments)
                    for (int i = 0; i < line.Count; i++)
                    {
                        var ab = b - a; float t = Vector3.Dot(line[i] - a, ab) / ab.sqrMagnitude;
                        var q = a + ab * Mathf.Clamp01(t);
                        if (t >= -.01f && t <= 1.01f && Vector3.Distance(q, line[i]) < 6) { line[i] = q; pinned[i] = true; }
                    }
            }
            Classify();
            try
            {
                for (int it = 0; it < 110; it++)
                {
                    // Smooth (a gentle, roller-coaster curve) …
                    var copy = line.ToArray();
                    for (int i = 1; i < line.Count - 1; i++)
                        if (!pinned[i]) line[i] = copy[i] + .25f * ((copy[i - 1] + copy[i + 1]) * .5f - copy[i]);
                    // … limit the climb and descent …
                    for (int pass = 0; pass < 2; pass++)
                        for (int k = 1; k < line.Count; k++)
                        {
                            int i = pass == 0 ? k : line.Count - 1 - k, j = pass == 0 ? i - 1 : i + 1;
                            if (pinned[i]) continue;
                            float max = Levels[level[i]].maxSlope * .9f;
                            var d = line[i] - line[j]; float flat = new Vector2(d.x, d.z).magnitude;
                            float dy = Mathf.Clamp(d.y, -max * flat, max * flat);
                            line[i] = new Vector3(line[i].x, line[j].y + dy, line[i].z);
                        }
                    // … above the floor and clear of scenery.
                    for (int i = 0; i < line.Count; i++)
                    {
                        if (pinned[i]) continue;
                        var p = line[i];
                        float floor = flight.TerrainFloor(p, out _);
                        if (p.y < floor + AboveFloor) p.y = floor + AboveFloor;
                        for (int k = 0; k < 3; k++)
                        {
                            int n = Physics.OverlapSphereNonAlloc(p, Clearance, cols, ~0, QueryTriggerInteraction.Ignore);
                            bool moved = false;
                            for (int c = 0; c < n; c++)
                            {
                                if (cols[c].transform.IsChildOf(ignore) || cols[c] == sphere) continue;
                                if (Physics.ComputePenetration(sphere, p, Quaternion.identity, cols[c], cols[c].transform.position, cols[c].transform.rotation, out var dir, out float dist))
                                { p += dir * (dist + .05f); moved = true; }
                            }
                            if (!moved) break;
                            if (it == 109 && k == 2) pushed++;
                        }
                        line[i] = p;
                    }
                    if (it % 20 == 19)
                    {
                        // Keep the samples evenly spaced (smoothing pulls them together on curves).
                        var res = GameRoute.Resample(line, Step);
                        line.Clear(); line.AddRange(res);
                        Classify();
                    }
                }
            }
            finally { Object.DestroyImmediate(probe); }
            sb.AppendLine($"flight line: {new GameRoute(line).Length:F0} m in all, {pushed} samples still pressed against scenery after relaxing");
        }

        /// <summary>The sample nearest each anchor, in order along the line (the spiral passes over itself).</summary>
        static int[] AnchorSamples(List<Vector3> line, List<Anchor> anchors)
        {
            var at = new int[anchors.Count]; int from = 0;
            for (int k = 0; k < anchors.Count; k++)
            {
                int best = from; float bd = float.MaxValue;
                for (int i = from; i < Mathf.Min(line.Count, from + 160); i++) { float d = (line[i] - anchors[k].p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
                at[k] = best; from = best;
            }
            return at;
        }

        // ---------------- circles ----------------

        static void PlaceCircles(GameLevel lv, int li, GameRoute route, ElephantFlight flight, Transform donut, StringBuilder sb)
        {
            var c = Levels[li];
            lv.required.Clear();
            var forced = new List<(float s, GameSpot spot)>();
            if (li == 2 && donut)
            {
                var hole = donut.position;
                float s = route.Nearest(hole, out float off);
                var axis = route.Tangent(s);
                forced.Add((s, new GameSpot { position = hole, passThrough = true, axis = new Vector3(axis.x, 0, axis.z).normalized, holeRadius = 2.15f, special = true, routeDistance = s }));
                if (off > .5f) sb.AppendLine($"L3: the line passes {off:F1} m from the donut's centre");
            }
            float end = route.Length - (li == 5 ? 0 : 24);
            float sPos = c.firstOffset; int shape = 0;
            int guard = 0;
            while (sPos < end && guard++ < 200)
            {
                // Next forced opening comes first if it is close.
                var f = forced.FirstOrDefault(x => x.s >= sPos - c.spacing * .5f && x.s < sPos + c.spacing * .6f && !lv.required.Contains(x.spot));
                if (f.spot != null) { lv.required.Add(f.spot); sPos = f.s + Mathf.Max(c.minSpacing, c.spacing * .8f); continue; }
                GameSpot placed = null; float placedAt = 0;
                // Search forward for a gently curving, clear spot in view of the previous circle; if none, accept a
                // slightly tighter curve before giving up on this stretch (no long empty gaps).
                foreach (float relax in new[] { 1f, .78f })
                {
                    for (float d = 0; d < c.maxSpacing - c.minSpacing && sPos + d < end && placed == null; d += 2)
                    {
                        float s = sPos + d;
                        if (forced.Any(x => Mathf.Abs(x.s - s) < c.minSpacing)) continue;
                        if (MinRadius(route, s - 20, s + 5) < c.approachRadius * relax) continue;   // no sharp turn just before it
                        if (Mathf.Abs(route.Slope(s)) > Mathf.Tan(20 * Mathf.Deg2Rad)) continue;
                        var last = lv.required.Count > 0 ? lv.required[lv.required.Count - 1] : null;
                        if (last != null && s - last.routeDistance <= c.maxSpacing && !InView(route, last, s, relax < 1 ? 44 : 38)) continue;   // seen from the previous one
                        var g = MakeCircle(route, s, c, li, shape, lv.required.Count);
                        if (li == 5 && s > route.Length - 8) g.holeRadius = c.hole + 2.6f;
                        if (Fits(g, flight, c.frameMargin)) { placed = g; placedAt = s; break; }
                        // Too tight here: a slightly smaller opening (never below the level's comfort size − 1 m).
                        g.holeRadius = c.hole - 1;
                        if (Fits(g, flight, c.frameMargin)) { placed = g; placedAt = s; break; }
                    }
                    if (placed != null) break;
                }
                if (placed == null) { sPos += c.spacing * .5f; continue; }
                lv.required.Add(placed); shape++;
                sPos = placedAt + c.spacing;
            }
            // The last level ends with its widest, special circle exactly at the end of the line.
            if (li == 5)
            {
                float s = route.Length - 2;
                if (lv.required.Count > 0 && route.Length - lv.required[lv.required.Count - 1].routeDistance < c.minSpacing) lv.required.RemoveAt(lv.required.Count - 1);
                var g = MakeCircle(route, s, c, li, shape, lv.required.Count);
                g.holeRadius = c.hole + 3; g.special = true; g.gate = GateShape.Ring; g.material = "Finish Ring Gold Glass"; g.motion = GateMotion.None;
                lv.required.Add(g);
            }
            foreach (var x in forced) if (!lv.required.Contains(x.spot)) lv.required.Add(x.spot);
            lv.required = lv.required.OrderBy(x => x.routeDistance).ToList();
            var hints = Hints[li];
            for (int i = 0; i < lv.required.Count; i++)
                if (string.IsNullOrEmpty(lv.required[i].hint) && i < hints.Length) lv.required[i].hint = hints[i];
            if (li == 2) { var d = lv.required.FirstOrDefault(x => x.special); if (d != null) d.hint = "Line up with the hole and fly straight through the donut!"; }
        }

        static float MinRadius(GameRoute route, float a, float b)
        {
            float r = 9999;
            for (float d = Mathf.Max(4, a); d <= Mathf.Min(route.Length - 4, b); d += 2) r = Mathf.Min(r, route.TurnRadius(d, 6));
            return r;
        }

        /// <summary>Flying out of the previous circle along the line, this spot is within the camera's view.</summary>
        static bool InView(GameRoute route, GameSpot prev, float s, float degrees)
        {
            var look = route.Tangent(prev.routeDistance + 6);
            var to = route.Evaluate(s) - prev.position;
            return Vector3.Angle(new Vector3(look.x, 0, look.z), new Vector3(to.x, 0, to.z)) < degrees;
        }

        static GameSpot MakeCircle(GameRoute route, float s, Comfort c, int li, int shape, int count)
        {
            var p = route.Evaluate(s);
            var axis = route.Tangent(s);
            var flat = new Vector3(axis.x, 0, axis.z).normalized;
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(axis.y, -1, 1)), -20 * Mathf.Deg2Rad, 20 * Mathf.Deg2Rad);
            axis = flat * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
            var g = new GameSpot
            {
                position = p, axis = axis.normalized, passThrough = true, holeRadius = c.hole, frameThickness = c.frame,
                gate = c.shapes[shape % c.shapes.Length], material = c.materials[(shape + li) % c.materials.Length],
                starInGate = true, motion = c.motion, motionAmount = c.motionAmount, motionPeriod = c.motionPeriod,
                assist = true, routeDistance = s, length = 0,
            };
            // Level 4's balloons drift: a couple of circles slide gently sideways too (predictable, slow).
            if (li == 3 && count % 3 == 2) { g.motion = GateMotion.Slide; g.motionAmount = 2.2f; g.motionPeriod = 9; }
            // Level 6: some spin, the others are still (a spinning star is a moving obstacle of its own).
            if (li == 5 && g.gate != GateShape.Star) g.motion = GateMotion.None;
            return g;
        }

        static bool Fits(GameSpot g, ElephantFlight flight, float margin)
        {
            if (g.position.y - (g.holeRadius + g.frameThickness) < flight.TerrainFloor(g.position, out _) + 1) return false;
            return GameSetup.FrameClear(g, flight.travel, margin) && GameSetup.PassageClear(g, flight.travel);
        }

        static void PlacePearls(GameLevel lv, int li, GameRoute route, ElephantFlight flight)
        {
            lv.bonus.Clear();
            // Optional pearls: a little above or beside the line between two circles (a small, safe detour).
            var gates = lv.required.Select(x => x.routeDistance).ToList();
            for (int k = 0; k + 1 < gates.Count && lv.bonus.Count < 2; k += Mathf.Max(1, gates.Count / 2))
            {
                float s = (gates[k] + gates[k + 1]) / 2;
                var p = route.Evaluate(s); var t = route.Tangent(s); var side = Vector3.Cross(Vector3.up, t).normalized;
                foreach (var off in new[] { Vector3.up * 5.5f, side * 7, -side * 7, Vector3.up * 3.5f })
                {
                    var q = p + off;
                    if (Physics.CheckSphere(q, 3, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (q.y < flight.TerrainFloor(q, out _) + AboveFloor) continue;
                    lv.bonus.Add(new GameSpot { position = q, routeDistance = s });
                    break;
                }
            }
        }

        // ---------------- analysis ----------------

        public struct Metrics
        {
            public float length, minRadius, minRadiusAt, maxSlope, maxSlopeAt, minSpacing, maxSpacing, minClear, minClearAt, worstApproachTurn, worstNextAngle;
            public int blockedSamples, hiddenNext, gates;
            public float minHole, tightestApproach;
        }

        public static Metrics Measure(GameLevel lv, GameRoute route, ElephantFlight flight, int li)
        {
            var m = new Metrics { length = route.Length, minRadius = 9999, minClear = 99, minHole = 99, tightestApproach = 9999 };
            Physics.SyncTransforms();
            for (float s = 6; s < route.Length - 6; s += 2)
            {
                float r = route.TurnRadius(s, 8);
                if (r < m.minRadius) { m.minRadius = r; m.minRadiusAt = s; }
                float sl = Mathf.Abs(route.Slope(s));
                if (sl > m.maxSlope) { m.maxSlope = sl; m.maxSlopeAt = s; }
            }
            // Clearance along the line (for the body, ignoring the circles themselves and the donut's own hole).
            foreach (var p in route.Points)
            {
                if (lv.required.Any(g => g.special && !g.IsGate && Vector3.Distance(g.position, p) < 16)) continue;
                if (Physics.CheckSphere(p, flight.bodyRadius + .6f, ~0, QueryTriggerInteraction.Ignore) && Physics.OverlapSphere(p, flight.bodyRadius + .6f, ~0, QueryTriggerInteraction.Ignore).Any(c => !c.transform.IsChildOf(flight.travel)))
                    m.blockedSamples++;
            }
            var gs = lv.required;
            m.gates = gs.Count; m.minSpacing = 999; m.maxSpacing = 0;
            float prev = 0;
            for (int i = 0; i < gs.Count; i++)
            {
                float s = gs[i].routeDistance;
                if (i > 0 || li > 0) { float gap = s - prev; m.minSpacing = Mathf.Min(m.minSpacing, gap); m.maxSpacing = Mathf.Max(m.maxSpacing, gap); }
                prev = s;
                m.minHole = Mathf.Min(m.minHole, gs[i].holeRadius);
                if (!gs[i].special || gs[i].IsGate) m.worstApproachTurn = Mathf.Max(m.worstApproachTurn, route.HeadingChange(s - 18, s + 2));
                m.tightestApproach = Mathf.Min(m.tightestApproach, MinRadius(route, s - 20, s + 5));
                if (i + 1 < gs.Count)
                {
                    // From inside this circle, flying along the line, the next one is in view (angle) and not hidden.
                    var a = gs[i].position; var b = gs[i + 1].position;
                    var look = route.Tangent(s + 6);
                    float ang = Vector3.Angle(new Vector3(look.x, 0, look.z), new Vector3(b.x - a.x, 0, b.z - a.z));
                    m.worstNextAngle = Mathf.Max(m.worstNextAngle, ang);
                    var hits = Physics.RaycastAll(a + (b - a).normalized * 3, (b - a).normalized, Vector3.Distance(a, b) - 6, ~0, QueryTriggerInteraction.Ignore);
                    if (hits.Any(h => !h.transform.IsChildOf(flight.travel) && !h.transform.name.StartsWith("Frame") && h.transform.parent?.name != "Game Course (editor preview)")) m.hiddenNext++;
                }
            }
            return m;
        }

        static string Report(int li, GameLevel lv, GameRoute route, ElephantFlight flight)
        {
            var m = Measure(lv, route, flight, li);
            return $"L{li + 1} {lv.name}: line {m.length:F0} m, {m.gates} circles (spacing {m.minSpacing:F0}–{m.maxSpacing:F0} m, smallest opening {m.minHole:F1} m), " +
                   $"tightest turn radius {m.minRadius:F0} m at {m.minRadiusAt:F0} m, steepest {Mathf.Atan(m.maxSlope) * Mathf.Rad2Deg:F0}° at {m.maxSlopeAt:F0} m, " +
                   $"{m.blockedSamples} blocked samples, tightest curve into a circle {m.tightestApproach:F0} m, next circle up to {m.worstNextAngle:F0}° off the line of flight, {m.hiddenNext} hidden";
        }
    }
}
