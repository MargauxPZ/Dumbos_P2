using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// Wayfinding: a glowing guide bubble floats ahead of the elephant along the route, leaving a light
    /// trail; it waits and pulses when the elephant strays. A small chevron at the screen edge points to
    /// it when it is out of view, and a one-line hint appears at the start.
    /// Progress is tracked locally along the route, so it never jumps to the spiral's neighbouring loop.
    /// </summary>
    public class DreamGuide : MonoBehaviour
    {
        public DreamRoute route;
        public Transform elephant;
        public Camera viewCamera;
        [Tooltip("How far ahead of the elephant (along the route) the bubble floats, metres.")]
        public float lead = 18;
        public float height = 6.2f;   // floats above the elephant's head in the gameplay framing
        [Tooltip("Beyond this distance from the route the bubble stops and waits, pulsing.")]
        public float strayDistance = 9;
        public float moveSmoothTime = .9f;
        [Header("Hints")]
        public bool showStartHint = true;
        public string startHint = "Follow the glowing bubble";
        public float hintSeconds = 7;
        public bool showEdgeChevron = true;

        [Header("Game: Glow, the companion")]
        [Tooltip("When set, the bubble leads to the game's next objective instead of along the route.")]
        public Game.GameDirector game;
        [Tooltip("How far ahead of the elephant Glow floats, metres.")]
        public float gameLead = 13;
        [Tooltip("Beyond this distance Glow pulses and waits for the elephant.")]
        public float waitDistance = 28;
        [Tooltip("Glow's top speed, m/s (it never races away).")]
        public float gameMaxSpeed = 22;
        [Tooltip("Glow keeps this far from solid scenery, metres.")]
        public float clearance = 2.4f;   // the elephant's body radius (1.6 m) plus a margin

        Transform bubble, glow;
        ParticleSystem trail;
        Vector3 velocity;
        float progress, pulse, startTime;
        Texture2D chevron, dot;
        GUIStyle hintStyle;   // cached: no per-frame allocations (avoids GC hitches)
        Vector3? flyTarget;
        bool hidden;
        float celebrateAt = -10; bool celebrateBig;
        readonly RaycastHit[] hits = new RaycastHit[16];
        public bool Waiting { get; private set; }

        public float Progress => progress;

        /// <summary>Finale: fly into the finish ring and vanish (the ring's burst takes over).</summary>
        public void FlyInto(Vector3 point) { flyTarget = point; }

        /// <summary>After a restart: reappear ahead of the elephant.</summary>
        public void ShowAgain()
        {
            flyTarget = null;
            hidden = false;
            if (bubble) bubble.gameObject.SetActive(true);
            if (trail) trail.Play();
            SnapNow();
        }

        void Start()
        {
            bubble = transform.Find("Bubble");
            glow = transform.Find("Bubble/Glow");
            trail = GetComponentInChildren<ParticleSystem>();
            if (!viewCamera) viewCamera = Camera.main;
            progress = route ? route.NearestAlong(elephant.position, 0, 1000) : 0;
            transform.position = Target(progress + lead);
            startTime = Time.time;
            chevron = MakeChevron();
            dot = MakeDot();
            if (GameActive && game.trailMaterial) MakeLightTrail(game.trailMaterial);
        }

        TrailRenderer lightTrail;

        /// <summary>A continuous ribbon of light behind Glow, so its way through each circle stays visible.</summary>
        void MakeLightTrail(Material m)
        {
            if (lightTrail) return;
            var anchor = bubble ? bubble : transform;
            lightTrail = anchor.gameObject.AddComponent<TrailRenderer>();
            lightTrail.sharedMaterial = m;
            lightTrail.time = 2.2f;
            lightTrail.minVertexDistance = .4f;
            lightTrail.widthCurve = new AnimationCurve(new Keyframe(0, 1.1f), new Keyframe(1, 0));
            lightTrail.textureMode = LineTextureMode.Stretch;
            lightTrail.alignment = LineAlignment.View;
            lightTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_ColorA", new Color(1f, .95f, .75f) * 1.6f);
            block.SetColor("_ColorB", new Color(.75f, .9f, 1f) * 1.4f);
            block.SetFloat("_Base", .85f);
            block.SetFloat("_PulseStrength", 0);
            block.SetVector("_Fade", new Vector4(-1, 1, .95f, 0));   // bright at Glow, fading along the tail
            lightTrail.SetPropertyBlock(block);
        }

        /// <summary>Lead ahead of the elephant: a little further at speed, closer when slow (always reachable).</summary>
        float LeadNow => game && game.flight ? Mathf.Clamp(8 + game.flight.Speed * .6f, 10, 17) : gameLead;

        Vector3 Target(float s) => route.Evaluate(s, out _) + Vector3.up * height;

        /// <summary>A collectible was taken: Glow spins and flares (bigger for special moments).</summary>
        public void Celebrate(bool big) { celebrateAt = Time.time; celebrateBig = big; if (trail) trail.Emit(big ? 40 : 15); }

        /// <summary>Place the bubble at once (start, teleports, screenshots).</summary>
        public void SnapNow()
        {
            if (GameActive && elephant)
            {
                transform.position = GameDesired(game.ElephantCentre);
                velocity = Vector3.zero;
                return;
            }
            if (!route || !elephant) return;
            progress = route.NearestAlong(elephant.position, 0, 1000);
            transform.position = Target(Mathf.Min(progress + lead, route.Length));
            velocity = Vector3.zero;
        }

        bool GameActive => game && game.isActiveAndEnabled;

        void Update()
        {
            if (GameActive && elephant) { GameUpdate(Time.deltaTime); return; }
            if (!route || !elephant) return;
            if (flyTarget.HasValue)
            {
                transform.position = Vector3.SmoothDamp(transform.position, flyTarget.Value, ref velocity, .45f);
                if (!hidden && Vector3.Distance(transform.position, flyTarget.Value) < .6f)
                {
                    hidden = true;
                    if (bubble) bubble.gameObject.SetActive(false);
                    if (trail) trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
                return;
            }
            // Local search around the last progress: the spiral's next loop is ~33 m away and must never win.
            progress = route.NearestAlong(elephant.position, progress, 22, out float off);   // one local scan per frame
            bool waiting = off > strayDistance;
            float goal = Mathf.Min(progress + (waiting ? lead * .5f : lead), route.Length);
            var target = Target(goal) + Vector3.up * Mathf.Sin(Time.time * 1.3f) * .35f;
            transform.position = Vector3.SmoothDamp(transform.position, target, ref velocity, moveSmoothTime);

            // Breathing pulse; stronger while waiting for the player to come back.
            pulse = Mathf.Lerp(pulse, waiting ? 1 : 0, Time.deltaTime * 2);
            float beat = 1 + Mathf.Sin(Time.time * (waiting ? 5f : 2.2f)) * (waiting ? .12f : .04f);
            if (bubble) bubble.localScale = Vector3.one * 2.6f * beat;
            if (glow) glow.localScale = Vector3.one * (3.4f + pulse * 1.6f) * beat;
            if (glow && viewCamera) glow.rotation = Quaternion.LookRotation(glow.position - viewCamera.transform.position);
        }

        // ---------------- game mode ----------------

        /// <summary>Advance Glow by dt (public so edit-mode tests can drive it).</summary>
        public void GameUpdate(float dt)
        {
            var e = game.ElephantCentre;
            var desired = GameDesired(e);
            float sep = Vector3.Distance(transform.position, e);
            // Waiting: the elephant fell behind or is heading away from Glow.
            var fwd = elephant.forward;
            Waiting = sep > waitDistance || (sep > gameLead * .6f && Vector3.Dot(fwd, (transform.position - e).normalized) < -.2f);
            bool astray = game.Missed || game.Lost;   // showing the way back: pulse, but keep moving briskly ahead
            transform.position = Vector3.SmoothDamp(transform.position, desired + Vector3.up * Mathf.Sin(Time.time * 1.3f) * .3f,
                                                    ref velocity, Waiting ? .75f : .5f, gameMaxSpeed, Mathf.Max(dt, 1e-4f));
            float c = Mathf.Clamp01((Time.time - celebrateAt) / (celebrateBig ? 1.4f : .8f));
            float flare = c < 1 ? Mathf.Sin(c * Mathf.PI) * (celebrateBig ? .9f : .45f) : 0;
            pulse = Mathf.Lerp(pulse, Waiting || astray ? 1 : 0, dt * 2);
            float beat = 1 + Mathf.Sin(Time.time * (Waiting || astray ? 5f : 2.2f)) * (Waiting || astray ? .14f : .04f) + flare;
            if (bubble) { bubble.localScale = Vector3.one * 2.6f * beat; if (c < 1) bubble.localRotation = Quaternion.Euler(0, c * 720, 0); }
            if (glow) glow.localScale = Vector3.one * (3.4f + pulse * 1.8f + flare * 4) * beat;
            if (glow && viewCamera) glow.rotation = Quaternion.LookRotation(glow.position - viewCamera.transform.position);
        }

        /// <summary>
        /// Where Glow wants to be: a lead ahead of the elephant toward the objective, showing the climb or descent
        /// clearly, never inside scenery and never behind a wall (it lifts or steps aside until the way is clear).
        /// </summary>
        readonly System.Collections.Generic.List<Vector3> glowRoute = new System.Collections.Generic.List<Vector3>();

        Vector3 GameDesired(Vector3 e)
        {
            if (!game.GlowPath(glowRoute) || glowRoute.Count == 0)
                return e + Vector3.up * 3.5f + elephant.forward * 6;   // finale / nothing left: stay close
            // Past the last point, keep going a little in the same direction (never sit on a star and hide it).
            var last = glowRoute[glowRoute.Count - 1];
            var before = glowRoute.Count > 1 ? glowRoute[glowRoute.Count - 2] : e;
            var tail = last - before; tail.y = 0;
            if (tail.sqrMagnitude > .01f) glowRoute.Add(last + tail.normalized * 4 + Vector3.up * .6f);
            // Fly the glowRoute: a lead ahead of the elephant along it, through every opening's centre.
            var cur = e; float remain = LeadNow; var desired = glowRoute[glowRoute.Count - 1];
            var t = glowRoute[0];
            bool firstLeg = true, found = false;
            foreach (var p in glowRoute)
            {
                float d = Vector3.Distance(cur, p);
                if (d >= remain) { desired = cur + (p - cur) / Mathf.Max(d, 1e-4f) * remain; found = true; break; }
                remain -= d; cur = p; firstLeg = false;
            }
            if (!found) firstLeg = false;
            var to = t - e;
            if (game.flight)
            {
                float floor = game.flight.FloorAt(desired, out _);
                desired.y = Mathf.Max(desired.y, floor + 2.2f);
            }
            // Beyond the first point the glowRoute itself is validated: follow it exactly (through every opening).
            if (!firstLeg || !Blocked(e, desired)) return desired;
            // Find a clear spot: up first (over roofs and bears), then to either side, closest to the target wins.
            var side = Vector3.Cross(Vector3.up, to).normalized;
            Vector3 best = e + Vector3.up * 4; float bestScore = float.MaxValue;
            foreach (float k in new[] { 5f, 10f, 16f, 24f })
                foreach (var offset in new[] { Vector3.up * k, side * k, -side * k, (Vector3.up + side) * k * .7f, (Vector3.up - side) * k * .7f })
                {
                    var c = desired + offset;
                    if (Blocked(e, c)) continue;
                    float score = Vector3.Distance(c, t) + offset.magnitude * .3f;
                    if (score < bestScore) { bestScore = score; best = c; }
                }
            return best;
        }

        bool Blocked(Vector3 from, Vector3 to)
        {
            var d = to - from; float len = d.magnitude;
            if (len < .01f) return false;
            int n = Physics.SphereCastNonAlloc(from, clearance, d / len, hits, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!hits[i].transform.IsChildOf(elephant) && hits[i].distance > 0) return true;
            return false;
        }

        void OnGUI()
        {
            if (!viewCamera) return;
            float alpha = showStartHint && !GameActive ? Mathf.Clamp01(1 - (Time.time - startTime - (hintSeconds - 1.5f)) / 1.5f) : 0;
            if (alpha > 0)
            {
                if (hintStyle == null) hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                hintStyle.fontSize = Mathf.Max(18, Screen.height / 30);
                var style = hintStyle;
                var r = new Rect(0, Screen.height * .78f, Screen.width, Screen.height * .08f);
                GUI.color = new Color(0, 0, 0, .35f * alpha);
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), startHint, style);
                GUI.color = new Color(1, 1, 1, alpha);
                GUI.Label(r, startHint, style);
                GUI.color = Color.white;
            }
            if (!showEdgeChevron || flyTarget.HasValue) return;
            var rect = viewCamera.pixelRect;   // the DigiPhant panel can shrink the game view
            var vp = viewCamera.WorldToViewportPoint(transform.position);
            bool visible = vp.z > 0 && vp.x > .04f && vp.x < .96f && vp.y > .06f && vp.y < .94f;
            if (visible) return;
            // Direction to the bubble on screen (behind the camera: mirror so the arrow still points the right way).
            var dir = new Vector2(vp.x - .5f, vp.y - .5f);
            if (vp.z < 0) dir = -dir;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector2.down;
            dir.Normalize();
            float edgeX = rect.x + rect.width * (.5f + dir.x * .44f), edgeY = Screen.height - (rect.y + rect.height * (.5f + dir.y * .42f));
            float size = Mathf.Max(36, Screen.height / 18f);
            float angle = Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg;
            var m = GUI.matrix;
            GUI.color = new Color(1, 1, 1, .85f);
            GUI.DrawTexture(new Rect(edgeX - size * .7f, edgeY - size * .7f, size * 1.4f, size * 1.4f), dot);
            GUIUtility.RotateAroundPivot(angle, new Vector2(edgeX, edgeY));
            GUI.DrawTexture(new Rect(edgeX - size * .5f, edgeY - size * .5f, size, size), chevron);
            GUI.matrix = m;
            GUI.color = Color.white;
        }

        /// <summary>Rounded chevron pointing right, white with a soft edge (drawn rotated on screen).</summary>
        public static Texture2D MakeChevron()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = x / (n - 1f) * 2 - 1, v = y / (n - 1f) * 2 - 1;
                // Distance to a ">" made of two thick rounded strokes.
                float d1 = Segment(u, v, -.35f, .55f, .35f, 0), d2 = Segment(u, v, -.35f, -.55f, .35f, 0);
                float a = Mathf.Clamp01((.17f - Mathf.Min(d1, d2)) / .05f);
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            t.Apply();
            return t;
        }

        static Texture2D MakeDot()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x / (n - 1f) * 2 - 1, y / (n - 1f) * 2 - 1).magnitude;
                float a = Mathf.Clamp01((.95f - d) / .08f) * .45f;
                t.SetPixel(x, y, new Color(.30f, .22f, .85f, a));
            }
            t.Apply();
            return t;
        }

        static float Segment(float px, float py, float ax, float ay, float bx, float by)
        {
            var p = new Vector2(px, py); var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
            var ab = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - a - ab * h).magnitude;
        }
    }
}
