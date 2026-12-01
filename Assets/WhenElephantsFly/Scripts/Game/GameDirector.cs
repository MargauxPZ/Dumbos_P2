using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using WhenElephantsFly.Flight;

namespace WhenElephantsFly.Game
{
    public enum GameMode { Playing, ToGateway, Finished }

    /// <summary>
    /// The game layer over the dream world and the flight: six levels in the connected world, collectibles,
    /// score, gateways between levels, checkpoints and recovery, the final sequence, and saved progress.
    /// Levels come from a GameLevelSet asset; nothing here rebuilds the world.
    /// Keys: 1–6 replay an unlocked level, F6 new game, F7 back to the last checkpoint, R after the finale restarts.
    /// </summary>
    [DefaultExecutionOrder(700)]   // after ElephantFlight (which moves the elephant in LateUpdate)
    public class GameDirector : MonoBehaviour
    {
        public static GameDirector Active { get; private set; }

        public GameLevelSet levels;
        public ElephantFlight flight;
        public DreamGuide glow;
        public GameHud hud;
        public FlightInputHub hub;
        public DreamFinale routeFinale;
        public DreamSnowfall snowfall;
        public DreamCameraRig cameraRig;
        public DreamWorldBounds bounds;

        [Header("Look")]
        public Material starMaterial;
        public Material pearlMaterial, haloMaterial, sparkleMaterial, gatewayMaterial, veilMaterial, columnMaterial;
        [Tooltip("Materials gates can use, found by name (each world's own: vinyl, glass, gummy, stone, pastry…).")]
        public List<Material> gateMaterials = new List<Material>();
        [Tooltip("A completed gate's frame (lit gold).")]
        public Material gateCompletedMaterial;
        [Tooltip("Tunnels' glass skin.")]
        public Material gateGlassMaterial;

        [Header("Progress")]
        [Tooltip("Continue the saved level when Play starts (F6 starts a new game).")]
        public bool resumeSavedProgress = true;
        public bool saveProgress = true;
        [Tooltip("Empty = the app's data folder.")]
        public string savePath = "";

        [Header("Flight assistance")]
        [Tooltip("Master switch for flight assistance (Shift+G toggles it in play). Off = the player has full, unassisted control.")]
        public bool flightAssist = false;
        [Tooltip("How much the game helps on the approach to a circle (0 = none). Each level scales it (gentler later on).\n" +
                 "Near a circle it nudges the elephant onto the line through the opening, eases off excess speed and forgives height errors. " +
                 "It never flies the route for the player.")]
        [Range(0, 2)] public float assistStrength = 1;
        [Tooltip("Away from circles, small heading errors are smoothed along Glow's way, unless the player tilts away on purpose.")]
        public bool smoothSmallErrors = true;
        [Tooltip("Draw a luminous trail along the flight line to the next circle.")]
        public bool showApproachTrail = true;
        public Material trailMaterial;
        [Tooltip("Further than this from the flight line (metres) for 2 s counts as lost: Glow comes back and shows the way.")]
        [Min(8)] public float lostDistance = 24;
        [Tooltip("When missed or lost, hovering (both palms up) this long returns to the last circle.")]
        [Min(1)] public float returnHoldSeconds = 3;

        [Header("Recovery")]
        [Tooltip("This many bumps within 10 s means the elephant is stuck: back to the last checkpoint.")]
        [Min(2)] public int stuckBumps = 5;
        [Tooltip("Seconds near the edge of the flight area before returning to the checkpoint.")]
        [Min(1)] public float outsideSeconds = 6;

        [Tooltip("Camera framing after the last level: distance, height, pitch, field of view.")]
        public Vector4 finaleFraming = new Vector4(70, 34, 22, 66);

        [Header("Moving gummy bears (level 2)")]
        public float gummyBounceHeight = 2.2f;
        public float gummyBouncePeriod = 3.4f;
        [Tooltip("Bears within this distance of a level-2 collectible hop.")]
        public float gummyBounceReach = 12;

        [Header("Sugar storm (level 6)")]
        public float stormStartRate = 60, stormEndRate = 900;

        [Tooltip("Tests drive the game with Step(); otherwise it runs every frame.")]
        [NonSerialized] public bool manualStep;

        public GameProgress Progress { get; private set; } = new GameProgress();
        public GameMode Mode { get; private set; }
        public int LevelIndex { get; private set; }
        public GameLevel Level => levels && LevelIndex < levels.levels.Count ? levels.levels[LevelIndex] : null;
        public int LevelCount => levels ? levels.levels.Count : 0;
        public IReadOnlyList<GameCollectible> Required => required;
        public IReadOnlyList<GameCollectible> Bonus => bonus;
        public GameGateway Gateway => gateway;
        public int RequiredCollected { get { int n = 0; foreach (var c in required) if (c && c.Collected) n++; return n; } }
        public int StarsTotal { get { int n = 0; foreach (var c in required) if (c && (!c.IsGate || c.spot.starInGate)) n++; return n; } }
        public int StarsCollected { get { int n = 0; foreach (var c in required) if (c && c.Collected && (!c.IsGate || c.spot.starInGate)) n++; return n; } }
        public int GatesTotal { get { int n = 0; foreach (var c in required) if (c && c.IsGate) n++; return n; } }
        public int GatesCompleted { get { int n = 0; foreach (var c in required) if (c && c.IsGate && c.Collected) n++; return n; } }
        public int RequiredTotal => required.Count;
        public int Score => levels ? Progress.Score(levels) : 0;
        /// <summary>Seconds since the current objective (collectible or gateway) became the target.</summary>
        public float ObjectiveTime { get; private set; }
        public float LevelTime { get; private set; }
        public GameCollectible NextRequired { get; private set; }
        public bool InOpening { get; private set; }
        /// <summary>The level's flight line (null for an old layout).</summary>
        public GameRoute Route => Level?.Route;
        /// <summary>Where the elephant is along the flight line, and how far from it, metres.</summary>
        public float RouteS { get; private set; }
        public float RouteOffset { get; private set; }
        /// <summary>Flew past the current circle without going through: Glow shows a return loop.</summary>
        public bool Missed { get; private set; }
        /// <summary>Far from the flight line: Glow comes back and shows the way to rejoin it.</summary>
        public bool Lost { get; private set; }
        /// <summary>Seconds missed or lost (the HUD offers the return after a while).</summary>
        public float AstraySeconds { get; private set; }
        public int MissCount { get; private set; }
        /// <summary>The assist's current pull, 0–1 (tests, debugging).</summary>
        public float AssistNow { get; private set; }
        public Vector3 ElephantCentre => flight ? flight.travel.position + Vector3.up * flight.bodyCentre : transform.position;

        /// <summary>Game events: collect, bonus, through, complete, gateway, final, recover, collision, level.</summary>
        public event Action<string, string> Event;

        readonly List<GameCollectible> required = new List<GameCollectible>(), bonus = new List<GameCollectible>();
        GameGateway gateway;
        Transform root;
        ParticleSystem burst, bigBurst;
        AudioSource audioSource;
        Vector3 lastCentre, checkpoint;
        float checkpointHeading, outsideTime, clock;
        bool checkpointAir, started;
        readonly Queue<float> bumps = new Queue<float>();
        readonly List<Collider> disabledForOpening = new List<Collider>();
        Vector3 openingAt; float openingClear;
        float stormBaseRate; Vector3 stormBaseCentre; float stormBaseInner, stormBaseOuter;
        float[] savedFraming; bool framingSaved;
        readonly List<Vector3> guide = new List<Vector3>(), returnPath = new List<Vector3>();
        float lostTime, hoverHold, returnBuiltAt = -10;
        LineRenderer trail; MaterialPropertyBlock trailBlock;
        bool hasGuide; int returnIndex;
        readonly List<Vector3> trailPoints = new List<Vector3>();

        void Awake()
        {
            Active = this;
            // The editor's static preview of the course is replaced by the live objects.
            var preview = transform.Find("Game Course (editor preview)");
            if (preview) Destroy(preview.gameObject);
            // The balloons hold their places in the sky during the game (they still bob, wander and sway),
            // so the level-4 collectibles stay where they were placed relative to them.
            foreach (var b in FindObjectsByType<DreamBalloonDrift>(FindObjectsSortMode.None)) b.angularSpeed = 0;
        }

        void OnDestroy() { if (Active == this) Active = null; }

        void Start()
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(FlightDemo.EditorAutopilotFlag, false)) { resumeSavedProgress = false; saveProgress = false; }
#endif
            if (!started) Begin(Load());
        }

        GameProgress Load()
        {
            if (!saveProgress || !resumeSavedProgress) return new GameProgress();
            return GameProgress.Load(string.IsNullOrEmpty(savePath) ? null : savePath);
        }

        void Save() { if (saveProgress) Progress.Save(string.IsNullOrEmpty(savePath) ? null : savePath); }

        /// <summary>Starts the game with the given progress (tests pass their own). Resumes its current level.</summary>
        public void Begin(GameProgress progress)
        {
            started = true;
            Progress = progress ?? new GameProgress();
            if (!root) root = new GameObject("Game Objects").transform;
            if (!audioSource) { audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.spatialBlend = 0; }
            if (!burst && sparkleMaterial) burst = GameFx.Burst("Collect Burst", root, sparkleMaterial, .55f, 7, 1.1f);
            if (!bigBurst && sparkleMaterial) bigBurst = GameFx.Burst("Celebration", root, sparkleMaterial, .9f, 11, 2.2f, -.05f);
            if (snowfall) { stormBaseRate = snowfall.maxRate; stormBaseCentre = snowfall.centre; stormBaseInner = snowfall.innerRadius; stormBaseOuter = snowfall.outerRadius; }
            if (flight) { flight.Event -= OnFlightEvent; flight.Event += OnFlightEvent; }
            MakeTrail();
            if (glow) glow.game = this;
            if (Progress.levels.Count == 0) Progress.BeginRun(0);
            int level = Mathf.Clamp(Progress.currentLevel, 0, Mathf.Max(0, LevelCount - 1));
            bool resumed = level > 0 || Progress.Level(0).required.Count > 0;
            if (Progress.finished) { Progress.finished = false; level = 0; Progress.BeginRun(0); resumed = false; }
            StartLevel(level, keepCollected: true, place: level > 0);
            if (level == 0 && flight && !flight.Airborne) { FaceStart(Level); flight.ResetToGround(); }
            if (resumed && hud) hud.Toast($"Welcome back: level {level + 1}, {Level.name}   //   F6 new game", 6);
        }

        void OnFlightEvent(string kind, string detail)
        {
            if (kind != "collision") return;
            Progress.Level(LevelIndex).collisions++;
            bumps.Enqueue(clock);
            Emit(burst, ElephantCentre, 14, new Color(1, .9f, .95f));
            Play(GameFx.Bump(), .35f);
            if (hud) hud.Bump();
            Event?.Invoke("collision", detail);
        }

        // ---------------- levels ----------------

        /// <summary>Activates a level: spawns its collectibles (skipping ones already counted in this run).</summary>
        void StartLevel(int index, bool keepCollected, bool place)
        {
            ClearSpawned();
            LevelIndex = index;
            Mode = GameMode.Playing;
            Progress.currentLevel = index;
            Progress.unlocked = Mathf.Max(Progress.unlocked, index + 1);
            if (!keepCollected) Progress.BeginRun(index);
            var level = Level;
            var record = Progress.Level(index);
            GameCollectible.Look = new GameCollectible.GateLook
            {
                material = FindGateMaterial, completed = gateCompletedMaterial, veil = veilMaterial, glass = gateGlassMaterial,
            };
            for (int i = 0; i < level.required.Count; i++)
            {
                var c = GameCollectible.Create(root, index, i, false, level.required[i], starMaterial, pearlMaterial, haloMaterial, sparkleMaterial);
                if (record.required.Contains(i)) { c.Collect(); c.gameObject.SetActive(false); }
                required.Add(c);
            }
            for (int i = 0; i < level.bonus.Count; i++)
            {
                var c = GameCollectible.Create(root, index, i, true, level.bonus[i], starMaterial, pearlMaterial, haloMaterial, sparkleMaterial);
                if (record.bonus.Contains(i)) { c.Collect(); c.gameObject.SetActive(false); }
                bonus.Add(c);
            }
            if (level.bouncingGummies) MakeGummiesHop(level);
            if (place) PlaceAtStart(level, index);
            SetCheckpoint(index == 0 && !place ? (flight ? flight.travel.position : level.start) : StartPoint(level, index), StartHeading(level, index), index > 0);
            LevelTime = 0;
            NextObjective();
            lastCentre = ElephantCentre;
            Save();
            if (hud) hud.LevelStarted(index, level);
            Event?.Invoke("level", level.name);
        }

        static Vector3 StartPoint(GameLevel l, int index) => index == 0 ? l.start : l.gateway;
        static float StartHeading(GameLevel l, int index) =>
            index == 0 ? l.startHeading : Mathf.Atan2(l.gatewayForward.x, l.gatewayForward.z) * Mathf.Rad2Deg;

        void PlaceAtStart(GameLevel level, int index)
        {
            if (!flight) return;
            if (index == 0)
            {
                if (flight.locomotion) flight.locomotion.ResetPosition();
                FaceStart(level);
                flight.ResetToGround();
            }
            else flight.Teleport(level.gateway, StartHeading(level, index), FlightState.Hovering, 0);
            if (glow) glow.SnapNow();
            lastCentre = ElephantCentre;
        }

        /// <summary>On the ground at the start: face along the flight line (toward the first circle).</summary>
        void FaceStart(GameLevel level)
        {
            if (!flight || !flight.travel || flight.Airborne) return;
            if (Vector3.Distance(flight.travel.position, level.start) > 6) return;
            flight.travel.rotation = Quaternion.Euler(0, level.startHeading, 0);
        }

        void ClearSpawned()
        {
            foreach (var c in required) if (c) Remove(c.gameObject);
            foreach (var c in bonus) if (c) Remove(c.gameObject);
            required.Clear(); bonus.Clear();
            if (gateway) Remove(gateway.gameObject);
            gateway = null;
            RestoreOpening();
        }

        static void Remove(UnityEngine.Object o) { if (Application.isPlaying) UnityEngine.Object.Destroy(o); else DestroyImmediate(o); }

        void NextObjective()
        {
            GameCollectible next = null;
            foreach (var c in required) if (c && !c.Collected) { next = c; break; }
            if (next != NextRequired) { ObjectiveTime = 0; Missed = false; returnPath.Clear(); }
            NextRequired = next;
        }

        /// <summary>Where Glow should lead: the next circle, the gateway, or nothing.</summary>
        public Vector3? GlowTarget
        {
            get
            {
                if (Mode == GameMode.ToGateway && gateway) return gateway.transform.position;
                if (AwaitingLanding) return Level.landing + Vector3.up * 2;
                if (Mode != GameMode.Playing || !NextRequired) return null;
                return NextRequired.Position;
            }
        }

        /// <summary>
        /// The way Glow flies and the trail shows, starting at the elephant: along the flight line through the next
        /// circle's centre and a little beyond; when missed, a wide return loop round to the approach; when lost, a
        /// gentle curve back onto the line first. Every piece is either the validated flight line or a loop checked
        /// for clear air. Returns false when there is nothing to lead to.
        /// </summary>
        public bool GlowPath(List<Vector3> path)
        {
            path.Clear();
            var route = Route;
            if (Mode == GameMode.Finished) return false;
            if (route == null)
            {
                var t = GlowTarget; if (!t.HasValue) return false;
                path.Add(ElephantCentre); path.Add(t.Value); return true;
            }
            float goal = GoalDistance(route);
            if ((Missed || Lost) && returnPath.Count > 1)
            {
                // The return loop (from where the elephant is on it), then on along the line through the circle.
                // Progress along the loop only moves forward (the loop passes close to itself near the circle).
                int from = NearestIndex(returnPath, ElephantCentre, Mathf.Max(0, returnIndex - 4), Mathf.Min(returnPath.Count, returnIndex + 40));
                returnIndex = Mathf.Max(returnIndex, from);
                for (int i = returnIndex; i < returnPath.Count; i++) path.Add(returnPath[i]);
                float join = route.Nearest(returnPath[returnPath.Count - 1], out _);
                for (float d = join + 3; d < goal; d += 3) path.Add(route.Evaluate(d));
                path.Add(route.Evaluate(goal));
                return true;
            }
            float start = Mathf.Min(RouteS, goal - 1);
            for (float d = start; d < goal; d += 3) path.Add(route.Evaluate(d));
            path.Add(route.Evaluate(goal));
            if (Mode == GameMode.ToGateway && gateway) path.Add(gateway.transform.position + gateway.forward * (gateway.radius + 12));
            if (AwaitingLanding) path.Add(Level.landing + Vector3.up * 2);
            return true;
        }

        /// <summary>How far along the line guidance runs: a little past the next circle (or to the gateway).</summary>
        float GoalDistance(GameRoute route)
        {
            if (Mode == GameMode.ToGateway) return route.Length;
            if (NextRequired) return Mathf.Min(route.Length + 10, SpotDistance(NextRequired) + 12);
            return route.Length;
        }

        public float SpotDistance(GameCollectible c)
        {
            if (c.spot.routeDistance >= 0) return c.spot.routeDistance;
            var r = Route; return r != null ? r.Nearest(c.Position, out _) : 0;
        }

        static int NearestIndex(List<Vector3> pts, Vector3 p, int from = 0, int to = int.MaxValue)
        {
            int best = from; float bd = float.MaxValue;
            for (int i = from; i < Mathf.Min(to, pts.Count); i++) { float d = (pts[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        Material FindGateMaterial(string name)
        {
            foreach (var m in gateMaterials) if (m && m.name == name) return m;
            return gateMaterials.Count > 0 ? gateMaterials[0] : starMaterial;
        }

        /// <summary>The actual next objective (ignoring via points), for hints.</summary>
        public Vector3? Objective => Mode == GameMode.ToGateway && gateway ? gateway.transform.position
                                    : Mode == GameMode.Playing && NextRequired ? NextRequired.Position
                                    : AwaitingLanding ? Level.landing : (Vector3?)null;

        // ---------------- per frame ----------------

        void LateUpdate()
        {
            if (!manualStep) Step(Time.deltaTime);
        }

        void Update()
        {
            if (manualStep) return;
            var k = Keyboard.current;
            if (k == null) return;
            if (k.f6Key.wasPressedThisFrame) NewGame(false);
            if (k.f7Key.wasPressedThisFrame) Recover("manual");
            if (k.shiftKey.isPressed && k.gKey.wasPressedThisFrame)
            {
                flightAssist = !flightAssist;
                if (hud) hud.Toast(flightAssist ? "Flight assist on   //   Shift+G to turn off" : "Flight assist off   //   Shift+G to turn on", 2.5f);
            }
            if (Mode == GameMode.Finished && k.rKey.wasPressedThisFrame) NewGame(true);
            for (int i = 0; i < Mathf.Min(6, LevelCount); i++)
            {
                var key = i switch { 0 => k.digit1Key, 1 => k.digit2Key, 2 => k.digit3Key, 3 => k.digit4Key, 4 => k.digit5Key, _ => k.digit6Key };
                if (key.wasPressedThisFrame) ReplayLevel(i);
            }
        }

        /// <summary>The elephant was moved without flying (teleport, test): don't treat the jump as a flight path.</summary>
        public void Teleported() { lastCentre = ElephantCentre; }

        public void Step(float dt)
        {
            if (!started || !flight || !levels || Level == null) return;
            var centre = ElephantCentre;
            clock += dt;
            ObjectiveTime += dt;
            UpdateRoute(centre, dt);
            hasGuide = GlowPath(guide);
            if (Mode == GameMode.Playing)
            {
                LevelTime += dt;
                Progress.Level(LevelIndex).seconds += dt;
                ApproachAssist(centre, dt);
                CheckCollect(centre);
                CheckLanding();
                if (Level.sugarStorm) UpdateStorm(centre);
            }
            else if (Mode == GameMode.ToGateway && gateway)
            {
                ApproachAssist(centre, dt);
                if (gateway.Crossed(lastCentre, centre, 3 + Level.passForgiveness)) EnterNextLevel();
            }
            UpdateRoles();
            UpdateTrail();
            UpdateRecovery(centre, dt);
            lastCentre = centre;
        }

        // ---------------- the flight line: progress, missed, lost ----------------

        void UpdateRoute(Vector3 centre, float dt)
        {
            var route = Route;
            if (route == null) return;
            float s = route.Nearest(centre, RouteS, 40, out float off);
            if (off > 30) s = route.Nearest(centre, out off);   // teleported, or far away: search the whole line
            RouteS = s; RouteOffset = off;
            if (Mode == GameMode.Finished) { Missed = Lost = false; return; }

            // Missed: past the current circle (along the line) without going through it.
            if (Mode == GameMode.Playing && NextRequired && !Missed)
            {
                float gs = SpotDistance(NextRequired);
                var through = route.Tangent(gs);
                if (s > gs + 4 && off < lostDistance * 1.5f && Vector3.Dot(centre - NextRequired.Position, through) > 1.5f)
                {
                    Missed = true; Lost = false; MissCount++;
                    BuildReturn(centre, gs);
                    Event?.Invoke("missed", $"{NextRequired.level + 1}-{NextRequired.index + 1}");
                    if (hud) hud.Toast("Missed it: follow Glow round for another go", 3.5f);
                }
            }
            if (Missed && NextRequired)
            {
                // Back on the approach (well before the circle, close to the line): the normal guidance takes over.
                float gs = SpotDistance(NextRequired);
                if (s < gs - 10 && off < 10 && Vector3.Dot(Quaternion.Euler(0, flight.Heading, 0) * Vector3.forward, route.Tangent(s)) > .7f) { Missed = false; returnPath.Clear(); }
                else if (clock - returnBuiltAt > 2 && NearestDistance(returnPath, centre) > 16) BuildReturn(centre, gs);   // wandered off the loop: redraw it from here
            }
            // Lost: far from the line for a while.
            lostTime = off > lostDistance ? lostTime + dt : 0;
            if (!Lost && !Missed && lostTime > 2)
            {
                Lost = true;
                BuildRejoin(centre);
                Event?.Invoke("lost", $"{off:F0}");
            }
            if (Lost)
            {
                if (off < lostDistance * .5f) { Lost = false; returnPath.Clear(); }
                else if (clock - returnBuiltAt > 2 && NearestDistance(returnPath, centre) > 16) BuildRejoin(centre);
            }
            AstraySeconds = Missed || Lost ? AstraySeconds + dt : 0;
        }

        static float NearestDistance(List<Vector3> pts, Vector3 p)
        {
            if (pts.Count == 0) return float.MaxValue;
            float bd = float.MaxValue;
            foreach (var q in pts) bd = Mathf.Min(bd, (q - p).sqrMagnitude);
            return Mathf.Sqrt(bd);
        }

        /// <summary>
        /// A wide, flyable loop back to the approach of the missed circle: carry on a little, turn round with a
        /// 24 m radius (twice the elephant's tightest, never an about-turn on the spot), on whichever side is clear,
        /// and join the flight line 40 m before the opening, lined up with it.
        /// </summary>
        void BuildReturn(Vector3 e, float gateS)
        {
            returnBuiltAt = clock;
            var f = Quaternion.Euler(0, flight.Heading, 0) * Vector3.forward;
            Pick(e, f, Mathf.Max(0, gateS - 40), 8);
        }

        /// <summary>A gentle curve from where the lost elephant is, back onto the line a little ahead (toward the circle).</summary>
        void BuildRejoin(Vector3 e)
        {
            var route = Route; returnBuiltAt = clock;
            float goal = NextRequired && Mode == GameMode.Playing ? SpotDistance(NextRequired) : route.Length;
            float joinS = Mathf.Clamp(RouteS + 18, 0, Mathf.Max(0, goal - 25));
            var f = Quaternion.Euler(0, flight.Heading, 0) * Vector3.forward;
            Pick(e, f, joinS, 4);
        }

        /// <summary>
        /// The shortest path that never turns tighter than the radius, from the elephant (going straight a few metres
        /// first) to the flight line at aimS, arriving lined up with it (a Dubins path). Of the clear ones, the shortest.
        /// </summary>
        void Pick(Vector3 e, Vector3 f, float aimS, float straight)
        {
            var route = Route;
            var end = route.Evaluate(aimS); var et = route.Tangent(aimS);
            List<Vector3> best = null; float bestScore = float.MaxValue;
            foreach (float radius in new[] { 24f, 19 })
            {
                foreach (float run in new[] { straight, straight + 12 })
                {
                    var pts = GameDubins.Path(e, f, run, end, et, radius, 1.5f);
                    if (pts == null) continue;
                    EaseHeights(pts, e.y, end.y);
                    float score = Length(pts) + (Clear(pts) ? 0 : 10000) + FloorPenalty(pts);
                    if (score < bestScore) { bestScore = score; best = pts; }
                }
                if (bestScore < 10000) break;
            }
            returnPath.Clear(); returnIndex = 0;
            if (best != null) returnPath.AddRange(best);
        }

        /// <summary>Heights ease from the elephant's to the line's along the way, and stay well above the floor.</summary>
        void EaseHeights(List<Vector3> pts, float from, float to)
        {
            float total = Mathf.Max(1, Length(pts)), d = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) d += Vector3.Distance(new Vector3(pts[i].x, 0, pts[i].z), new Vector3(pts[i - 1].x, 0, pts[i - 1].z));
                var p = pts[i];
                p.y = Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, d / total));
                if (i > 0 && i < pts.Count - 1) p.y = Mathf.Max(p.y, flight.FloorAt(p, out _) + 6);
                pts[i] = p;
            }
        }

        static float Length(List<Vector3> pts) { float l = 0; for (int i = 1; i < pts.Count; i++) l += Vector3.Distance(pts[i - 1], pts[i]); return l; }

        bool Clear(List<Vector3> pts)
        {
            for (int i = 1; i < pts.Count; i++)
            {
                var d = pts[i] - pts[i - 1]; float len = d.magnitude;
                if (len < .01f) continue;
                foreach (var h in Physics.SphereCastAll(pts[i - 1], 2.4f, d / len, len, ~0, QueryTriggerInteraction.Ignore))
                    if (!h.transform.IsChildOf(flight.travel) && (!root || !h.transform.IsChildOf(root))) return false;
            }
            return true;
        }

        float FloorPenalty(List<Vector3> pts)
        {
            float pen = 0;
            for (int i = 0; i < pts.Count; i += 3) { float floor = flight.FloorAt(pts[i], out _); if (pts[i].y < floor + 5) pen += 200; }
            return pen;
        }

        void CheckCollect(Vector3 centre)
        {
            centreNow = centre;
            for (int i = 0; i < required.Count + bonus.Count; i++)
            {
                var c = i < required.Count ? required[i] : bonus[i - required.Count];
                if (!c || c.Collected) continue;
                bool opening = c.spot.passThrough || c.IsGate;
                if (opening ? ThroughOpening(c, centre) : SegmentDistance(c.Position, lastCentre, centre) < levels.collectRadius) Collect(c);
                if (Mode != GameMode.Playing) return;
            }
        }

        /// <summary>
        /// An opening counts when the elephant's centre crosses its plane inside the opening, with a forgiving margin
        /// (the level's passForgiveness, about the frame's width and a bit): a slightly off-centre pass counts,
        /// flying past the outside does not.
        /// </summary>
        public bool ThroughOpening(GameCollectible c, Vector3 centre) => ThroughOpening(c, lastCentre, centre, Forgiveness(c));

        /// <summary>Metres beyond the opening that still count (a slightly off-centre pass is a pass).</summary>
        public float Forgiveness(GameCollectible c) => c.IsGate ? (Level != null ? Level.passForgiveness : 1.5f) : 1.2f;

        public static bool ThroughOpening(GameCollectible c, Vector3 from, Vector3 to, float forgiveness = 0)
        {
            var n = c.Axis;
            float da = Vector3.Dot(from - c.Position, n), db = Vector3.Dot(to - c.Position, n);
            if (Mathf.Sign(da) == Mathf.Sign(db) && da != 0 && db != 0) return false;
            float k = Mathf.Abs(da - db) < 1e-5f ? 0 : da / (da - db);
            var p = Vector3.Lerp(from, to, k);
            return Vector3.Distance(p, c.Position) < c.spot.holeRadius + forgiveness;
        }

        static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0 : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }

        Vector3 centreNow;

        void Collect(GameCollectible c)
        {
            if (!Progress.Collect(LevelIndex, c.index, c.bonus)) { c.Collect(); return; }   // already counted
            c.Collect();
            int count = Progress.Level(LevelIndex).required.Count;
            bool special = c.spot.special || (c.spot.passThrough && !c.IsGate);
            if (c.IsGate)
            {
                // Through a gate: a ring of colour bursts round the opening, the frame lights up gold.
                Emit(bigBurst, c.Position, 140, Level.accent, c.spot.holeRadius);
                Emit(burst, c.Position, 80, new Color(1f, .9f, .6f), c.spot.holeRadius * .8f);
                Play(c.spot.special ? GameFx.PassThrough() : GameFx.GateChime(GatesCompleted - 1), .85f);
            }
            else
            {
                Emit(burst, c.Position, special ? 120 : c.bonus ? 30 : 55, c.bonus ? new Color(.75f, .95f, 1f) : new Color(1f, .93f, .8f), special ? 1.6f : .6f);
                if (special) Emit(bigBurst, c.Position, 90, Level.accent, 2.5f);
                Play(special ? GameFx.PassThrough() : c.bonus ? GameFx.BonusChime() : GameFx.Collect(count - 1), special ? .9f : .7f);
            }
            if (glow) glow.Celebrate(special);
            if (!c.bonus)
            {
                // Checkpoint: on the flight line a little beyond the circle, facing along it (the next one in view).
                var safe = c.Position; float heading = flight.Heading;
                var route = Route;
                if (route != null && (c.spot.passThrough || c.IsGate))
                {
                    float s = SpotDistance(c) + 12;
                    safe = route.Evaluate(s) - Vector3.up * flight.bodyCentre;
                    var t = route.Tangent(s); heading = Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg;
                }
                else if (c.spot.passThrough || c.IsGate)
                {
                    var exit = c.Axis;
                    if (Vector3.Dot(exit, centreNow - lastCentre) < 0) exit = -exit;
                    safe += exit * (c.spot.holeRadius + 10);
                }
                SetCheckpoint(safe, heading, true);
                Event?.Invoke(c.IsGate ? "gate" : special ? "through" : "collect", $"{c.level + 1}-{c.index + 1}");
                if (hud) hud.Collected(c, special);
            }
            else
            {
                Event?.Invoke("bonus", $"{c.level + 1}-{c.index + 1}");
                if (hud) hud.Collected(c, false);
            }
            NextObjective();
            if (!c.bonus && RequiredCollected >= RequiredTotal && !Level.FinishesByLanding) CompleteLevel();
            else
            {
                if (AwaitingLanding && hud) hud.Toast("Now hum low to land on the platform!", 5);
                Save();
            }
        }

        /// <summary>Every required collectible is in; the level ends on touchdown at its landing point.</summary>
        public bool AwaitingLanding => Mode == GameMode.Playing && Level != null && Level.FinishesByLanding && RequiredCollected >= RequiredTotal;

        void CheckLanding()
        {
            if (!AwaitingLanding || flight.Airborne) return;
            var p = flight.travel.position;
            var flat = new Vector2(p.x - Level.landing.x, p.z - Level.landing.z);
            if (flat.magnitude <= Level.landingRadius && Mathf.Abs(p.y - Level.landing.y) < 2) CompleteLevel();
        }

        void CompleteLevel()
        {
            var record = Progress.Level(LevelIndex);
            record.complete = true;
            record.best = Mathf.Max(record.best, Progress.RunPoints(LevelIndex, levels));
            Emit(bigBurst, ElephantCentre, 220, Level.accent, 3);
            Emit(burst, ElephantCentre, 120, new Color(1, .95f, .85f), 2.5f);
            Play(GameFx.LevelComplete(), .9f);
            if (glow) glow.Celebrate(true);
            RestoreOpening();
            bool last = LevelIndex >= LevelCount - 1;
            int points = record.required.Count * levels.requiredPoints;
            int bonusPoints = record.bonus.Count * levels.bonusPoints;
            if (hud) hud.LevelComplete(LevelIndex, Level, record.required.Count, RequiredTotal, points, bonusPoints, last ? null : levels.levels[LevelIndex + 1].name);
            Event?.Invoke("complete", Level.name);
            if (last) { Finish(); return; }
            Progress.unlocked = Mathf.Max(Progress.unlocked, LevelIndex + 2);
            var next = levels.levels[LevelIndex + 1];
            gateway = GameGateway.Create(root, next.gateway, next.gatewayForward, next.gatewayRadius, next.accent,
                                         gatewayMaterial, veilMaterial, columnMaterial, sparkleMaterial);
            Mode = GameMode.ToGateway;
            ObjectiveTime = 0;
            Save();
        }

        void EnterNextLevel()
        {
            Play(GameFx.Gateway(), .8f);
            Emit(bigBurst, gateway.transform.position, 140, levels.levels[LevelIndex + 1].accent, gateway.radius);
            Event?.Invoke("gateway", levels.levels[LevelIndex + 1].name);
            int next = LevelIndex + 1;
            Progress.BeginRun(next);
            StartLevel(next, keepCollected: true, place: false);
        }

        void Finish()
        {
            Mode = GameMode.Finished;
            Progress.finished = true;
            Progress.unlocked = LevelCount;
            Save();
            Play(GameFx.Finale(), 1);
            Emit(bigBurst, ElephantCentre, 400, new Color(1, .9f, .7f), 6);
            if (glow) glow.Celebrate(true);
            if (cameraRig && !framingSaved)
            {
                // Pull the camera back and up: the whole dream spreads out below the sugar clouds.
                var f = cameraRig.flying;
                savedFraming = new[] { f.distance, f.height, f.pitch, f.fieldOfView }; framingSaved = true;
                f.distance = finaleFraming.x; f.height = finaleFraming.y; f.pitch = finaleFraming.z; f.fieldOfView = finaleFraming.w;
            }
            if (hud) hud.Finale(Score);
            Event?.Invoke("final", Score.ToString());
        }

        /// <summary>Starts again from level 1. keepUnlocks: levels stay unlocked for replay (after the finale).</summary>
        public void NewGame(bool keepUnlocks)
        {
            int unlocked = keepUnlocks ? Progress.unlocked : 1;
            var bests = new List<GameProgress.LevelRecord>(Progress.levels);
            Progress = new GameProgress { unlocked = unlocked };
            if (keepUnlocks) foreach (var b in bests) Progress.levels.Add(new GameProgress.LevelRecord { best = b.best, complete = b.complete });
            RestoreFraming();
            Progress.BeginRun(0);
            StartLevel(0, keepCollected: true, place: true);
            if (hud) hud.Toast(keepUnlocks ? "A new flight begins   //   1–6 revisit a level" : "New game", 3.5f);
        }

        /// <summary>Replays an unlocked level from its start (its best score is kept).</summary>
        public void ReplayLevel(int index)
        {
            if (index < 0 || index >= LevelCount) return;
            if (index + 1 > Progress.unlocked) { if (hud) hud.Toast($"Level {index + 1} is still locked", 2.5f); return; }
            RestoreFraming();
            Progress.finished = false;
            Progress.BeginRun(index);
            StartLevel(index, keepCollected: true, place: true);
        }

        void RestoreFraming()
        {
            if (framingSaved && cameraRig)
            {
                var f = cameraRig.flying;
                f.distance = savedFraming[0]; f.height = savedFraming[1]; f.pitch = savedFraming[2]; f.fieldOfView = savedFraming[3];
            }
            framingSaved = false;
        }

        // ---------------- openings (ring, donut) ----------------

        /// <summary>
        /// Gentle flight assistance (strength = assistStrength × the level's assist): on the approach to the next
        /// circle it eases the elephant toward the line through the opening's centre (sideways and in height), turns
        /// it a little toward the opening's axis, eases off excess speed and steadies it for the last metres. Away
        /// from circles it only smooths small heading errors along Glow's way. It never flies the
        /// route: a player heading elsewhere, or tilting firmly, keeps full control.
        /// </summary>
        void ApproachAssist(Vector3 centre, float dt)
        {
            InOpening = false; AssistNow = 0;
            if (disabledForOpening.Count > 0 && Vector3.Distance(centre, openingAt) > openingClear) RestoreOpening();
            float k = flightAssist ? assistStrength * (Level != null ? Level.assist : 1) : 0;
            var c = Mode == GameMode.Playing ? NextRequired : null;
            var fwd = Quaternion.Euler(0, flight.Heading, 0) * Vector3.forward;
            var intent = flight.LastIntent;
            // Deliberately steering away = tilting firmly the other way from where the way goes (then: back off).
            bool Away(Vector3 dir) { float ang = Vector3.SignedAngle(fwd, new Vector3(dir.x, 0, dir.z), Vector3.up); return Mathf.Abs(intent.bank) > .35f && Mathf.Abs(ang) > 4 && Mathf.Sign(intent.bank) != Mathf.Sign(ang); }

            if (c && (c.spot.passThrough || c.IsGate) && !Missed && flight.Airborne)
            {
                var s = c.spot;
                var axis = c.Axis;
                var to = c.Position - centre;
                if (Vector3.Dot(to, axis) < 0) axis = -axis;           // the side we come from
                float along = Vector3.Dot(to, axis);
                var lateral = to - axis * along;
                var flatAxis = new Vector3(axis.x, 0, axis.z);
                float facing = flatAxis.sqrMagnitude > .01f ? Vector3.Dot(fwd, flatAxis.normalized) : 0;
                bool small = s.holeRadius < 4;                          // the donut: a magnet, camera control is too coarse for it
                float reach = small ? s.holeRadius + 7 : s.holeRadius + 12;
                float range = small ? 26 : 32;
                if (s.assist && facing > (small ? .55f : .45f) && along > -2 && along < range && lateral.magnitude < reach)
                {
                    // Closer = firmer: nothing at the edge of the zone, most in the last few metres.
                    float w = Mathf.InverseLerp(range, 5, along) * Mathf.Clamp01(1.15f - lateral.magnitude / reach);
                    if (Away(to) && !small) w *= .3f;                   // the player is steering away on purpose: back off
                    if (small) w = Mathf.Max(w, along < 6 ? .8f : 0);
                    AssistNow = Mathf.Clamp01(w * k);
                    // Toward the line through the centre (sideways and height: imperfect altitude is forgiven).
                    float pull = small ? 2.2f : 1.1f;
                    flight.Assist(lateral * Mathf.Clamp01(w * k * pull * dt), Mathf.Atan2(flatAxis.x, flatAxis.z) * Mathf.Rad2Deg, (small ? 70 : 38) * w * k * dt);
                    // Not too fast into it (a calm, steady final approach).
                    flight.AssistSpeed(small ? 9 : 12.5f, 3.5f * w * k, dt);
                    float inside = s.holeRadius + Forgiveness(c) + (small ? .3f : 1.5f);
                    InOpening = along < 9 && lateral.magnitude < inside;
                }
                flight.tuckEars = InOpening && (small || s.holeRadius < 6);
                if (InOpening && disabledForOpening.Count == 0)
                {
                    // In the final metres the frame (or the donut's rim) never stops the elephant: let it through.
                    float reachOff = s.holeRadius + s.frameThickness * 2 + 3.5f;
                    foreach (var col in Physics.OverlapSphere(c.Position, reachOff, ~0, QueryTriggerInteraction.Ignore))
                        if (col.enabled && !col.transform.IsChildOf(flight.travel)) { col.enabled = false; disabledForOpening.Add(col); }
                    openingAt = c.Position; openingClear = s.holeRadius + 10;
                }
                if (disabledForOpening.Count > 0 && small) flight.tuckEars = true;
                if (AssistNow > 0) return;
            }
            else if (disabledForOpening.Count == 0) flight.tuckEars = false;

            // Elsewhere: smooth small heading errors along Glow's way (the line, or the return loop), unless the player
            // is steering away from it on purpose.
            if (smoothSmallErrors && hasGuide && guide.Count >= 3 && flight.Airborne)
            {
                int near = NearestIndex(guide, centre, 0, 12);
                float off = Vector3.Distance(guide[near], centre);
                // The way 6–10 m ahead.
                int ahead = near; float run = 0;
                while (ahead + 1 < guide.Count - 1 && run < 6) { run += Vector3.Distance(guide[ahead], guide[ahead + 1]); ahead++; }
                var t = guide[Mathf.Min(ahead + 1, guide.Count - 1)] - guide[ahead];
                var flatT = new Vector3(t.x, 0, t.z);
                if (off < 14 && flatT.sqrMagnitude > .01f && Vector3.Angle(fwd, flatT) < 30 && !Away(flatT))
                {
                    var side = guide[near] - centre; var tn = t.normalized; side -= tn * Vector3.Dot(side, tn);
                    AssistNow = Mathf.Max(AssistNow, .15f * k);
                    flight.Assist(side * Mathf.Clamp01(.3f * k * dt), Mathf.Atan2(flatT.x, flatT.z) * Mathf.Rad2Deg, 8 * k * dt);
                }
            }
        }

        // ---------------- what to fly to: circle hierarchy and the approach trail ----------------

        /// <summary>The next circle shines and pulses, the one after is softer, later ones dim; done ones go quiet.</summary>
        void UpdateRoles()
        {
            bool afterCurrent = false, nextSet = false;
            foreach (var c in required)
            {
                if (!c) continue;
                GameCollectible.Role role;
                if (c.Collected) role = GameCollectible.Role.Done;
                else if (Mode == GameMode.Playing && c == NextRequired) { role = GameCollectible.Role.Current; afterCurrent = true; }
                else if (afterCurrent && !nextSet) { role = GameCollectible.Role.Next; nextSet = true; }
                else role = GameCollectible.Role.Later;
                c.SetRole(role);
            }
        }

        void MakeTrail()
        {
            if (trail || !trailMaterial || !root) return;
            var go = new GameObject("Approach Trail");
            go.transform.SetParent(root, false);
            trail = go.AddComponent<LineRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.useWorldSpace = true;
            trail.textureMode = LineTextureMode.Tile;
            trail.textureScale = new Vector2(.25f, 1);
            trail.numCornerVertices = 3;
            trail.alignment = LineAlignment.View;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.widthCurve = new AnimationCurve(new Keyframe(0, .15f), new Keyframe(.12f, .9f), new Keyframe(1, 1.2f));
            trailBlock = new MaterialPropertyBlock();
        }

        /// <summary>The luminous trail: from just ahead of the elephant along Glow's way to the next circle.</summary>
        void UpdateTrail()
        {
            if (!trail) return;
            bool show = showApproachTrail && Mode != GameMode.Finished && hasGuide;
            trailPoints.Clear();
            if (show)
            {
                // Start a few metres ahead of the elephant so the trail never covers it.
                var e = ElephantCentre; int first = 0;
                while (first < guide.Count - 2 && Vector3.Distance(guide[first], e) < 5) first++;
                for (int i = first; i < guide.Count; i++) trailPoints.Add(guide[i]);
                show = trailPoints.Count >= 2;
            }
            trail.enabled = show;
            if (!show) return;
            trail.positionCount = trailPoints.Count;
            for (int i = 0; i < trailPoints.Count; i++) trail.SetPosition(i, trailPoints[i]);
            trail.GetPropertyBlock(trailBlock);
            var accent = Level != null ? Level.accent : Color.white;
            trailBlock.SetColor("_ColorA", Color.Lerp(accent, Color.white, .35f) * 1.4f);
            trailBlock.SetColor("_ColorB", new Color(1f, .9f, .65f) * 1.2f);
            trailBlock.SetVector("_Fade", new Vector4(-1, 1e6f, 1, 0));   // no length fade: the width eases in near the elephant
            trailBlock.SetFloat("_Base", .55f);
            trail.SetPropertyBlock(trailBlock);
        }

        void RestoreOpening()
        {
            foreach (var col in disabledForOpening) if (col) col.enabled = true;
            disabledForOpening.Clear();
            if (flight) flight.tuckEars = false;
        }

        // ---------------- level features ----------------

        void MakeGummiesHop(GameLevel level)
        {
            foreach (var m in FindObjectsByType<DreamMotion>(FindObjectsSortMode.None))
            {
                if (!m.name.StartsWith("Gummy Bear")) continue;
                var p = m.transform.position;
                foreach (var s in level.required)
                {
                    var d = new Vector2(p.x - s.position.x, p.z - s.position.z).magnitude;
                    if (d < gummyBounceReach) { m.bounceHeight = gummyBounceHeight; m.bouncePeriod = gummyBouncePeriod; break; }
                }
            }
        }

        void UpdateStorm(Vector3 centre)
        {
            if (!snowfall) return;
            float k = RequiredTotal > 0 ? RequiredCollected / (float)RequiredTotal : 0;
            snowfall.centre = centre;
            snowfall.innerRadius = 60; snowfall.outerRadius = 120;
            snowfall.maxRate = Mathf.Lerp(stormStartRate, stormEndRate, k * k);
        }

        void RestoreStorm()
        {
            if (!snowfall || stormBaseOuter <= 0) return;
            snowfall.maxRate = stormBaseRate; snowfall.centre = stormBaseCentre;
            snowfall.innerRadius = stormBaseInner; snowfall.outerRadius = stormBaseOuter;
        }

        // ---------------- checkpoints and recovery ----------------

        void SetCheckpoint(Vector3 p, float heading, bool air)
        {
            checkpoint = p; checkpointHeading = heading; checkpointAir = air;
        }

        void UpdateRecovery(Vector3 centre, float dt)
        {
            while (bumps.Count > 0 && clock - bumps.Peek() > 10) bumps.Dequeue();
            if (bumps.Count >= stuckBumps) { Recover("stuck"); return; }
            // Optional return when astray: hover (both palms up) for a few seconds, back to the last circle.
            hoverHold = (Missed || Lost) && flight.State == FlightState.Hovering ? hoverHold + dt : 0;
            if (hoverHold > returnHoldSeconds) { Recover("returned"); return; }
            if (bounds)
            {
                var flat = new Vector2(centre.x - bounds.centre.x, centre.z - bounds.centre.z).magnitude;
                outsideTime = flat > bounds.flightRadius - 8 ? outsideTime + dt : 0;
                if (outsideTime > outsideSeconds) Recover("outside");
            }
        }

        /// <summary>Back to the last safe point: progress and points are kept, Glow takes over again.</summary>
        public void Recover(string why)
        {
            bumps.Clear(); outsideTime = 0;
            RestoreOpening();
            if (!flight) return;
            if (Mode == GameMode.ToGateway && gateway)
            {
                // Heading for the next world: a clean run-up straight at the gateway.
                var f = gateway.forward;
                flight.Teleport(gateway.transform.position - f * (gateway.radius + 14), Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, FlightState.Hovering, 0);
            }
            else if (checkpointAir) flight.Teleport(checkpoint + Vector3.up * .5f, checkpointHeading, FlightState.Hovering, 0);
            else
            {
                if (LevelIndex == 0 && flight.locomotion) flight.locomotion.ResetPosition();
                if (LevelIndex == 0) FaceStart(Level);
                flight.ResetToGround();
            }
            Missed = Lost = false; returnPath.Clear(); lostTime = 0; hoverHold = 0; AstraySeconds = 0;
            Progress.Level(LevelIndex).recoveries++;
            lastCentre = ElephantCentre;
            if (glow) glow.SnapNow();
            if (hud) hud.Recovered(why);
            Event?.Invoke("recover", why);
            Save();
        }

        // ---------------- helpers ----------------

        void Emit(ParticleSystem ps, Vector3 at, int count, Color color, float radius = .6f) => GameFx.Emit(ps, at, count, color, radius);

        void Play(AudioClip clip, float volume)
        {
            if (!audioSource || !clip || !Application.isPlaying) return;
            float fx = DreamSoundscape.EffectsVolume;
            audioSource.PlayOneShot(clip, volume * fx);
        }

        void OnDisable()
        {
            RestoreOpening();
            RestoreStorm();
            RestoreFraming();
            if (flight) flight.Event -= OnFlightEvent;
        }
    }
}
