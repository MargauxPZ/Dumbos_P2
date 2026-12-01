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

        [Header("Recovery")]
        [Tooltip("This many bumps within 10 s means the elephant is stuck: back to the last checkpoint.")]
        [Min(2)] public int stuckBumps = 5;
        [Tooltip("Seconds near the edge of the flight area before returning to the checkpoint.")]
        [Min(1)] public float outsideSeconds = 6;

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
        bool checkpointAir, viaPassed, started;
        readonly Queue<float> bumps = new Queue<float>();
        readonly List<Collider> disabledForOpening = new List<Collider>();
        Vector3 openingAt; float openingClear;
        float stormBaseRate; Vector3 stormBaseCentre; float stormBaseInner, stormBaseOuter;
        float[] savedFraming; bool framingSaved;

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
            if (glow) glow.game = this;
            if (Progress.levels.Count == 0) Progress.BeginRun(0);
            int level = Mathf.Clamp(Progress.currentLevel, 0, Mathf.Max(0, LevelCount - 1));
            bool resumed = level > 0 || Progress.Level(0).required.Count > 0;
            if (Progress.finished) { Progress.finished = false; level = 0; Progress.BeginRun(0); resumed = false; }
            StartLevel(level, keepCollected: true, place: level > 0);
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
                flight.ResetToGround();
            }
            else flight.Teleport(level.gateway, StartHeading(level, index), FlightState.Hovering, 0);
            if (glow) glow.SnapNow();
            lastCentre = ElephantCentre;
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
            if (next != NextRequired) { ObjectiveTime = 0; viaPassed = false; }
            NextRequired = next;
        }

        /// <summary>Where Glow should lead: the next collectible (through its via point first), the gateway, or nothing.</summary>
        public Vector3? GlowTarget
        {
            get
            {
                if (Mode == GameMode.ToGateway && gateway) return gateway.transform.position;
                if (Mode != GameMode.Playing || !NextRequired) return null;
                var s = NextRequired.spot;
                return s.hasVia && !viaPassed ? s.via : NextRequired.Position;
            }
        }

        /// <summary>
        /// The route Glow flies ahead of the elephant: the approach point, through the opening's centre and out the
        /// other side, then on toward the following objective. Every point is a validated waypoint (layout check),
        /// so Glow never cuts through scenery between them. Returns false when there is nothing to lead to.
        /// </summary>
        public bool GlowPath(List<Vector3> path)
        {
            path.Clear();
            if (Mode == GameMode.ToGateway && gateway)
            {
                var g = gateway.transform; float r = gateway.radius;
                // Line up only if the elephant is still well before the gateway; otherwise straight through.
                if (Vector3.Dot(ElephantCentre - g.position, gateway.forward) < -(r + 12)) path.Add(g.position - gateway.forward * (r + 10));
                path.Add(g.position); path.Add(g.position + gateway.forward * (r + 12));
                return true;
            }
            if (Mode != GameMode.Playing || !NextRequired) return false;
            AddObjective(NextRequired, !viaPassed, path);
            // Then the one after, so Glow flows on instead of stopping dead.
            bool after = false;
            foreach (var c in required)
            {
                if (c == NextRequired) { after = true; continue; }
                if (after && c && !c.Collected) { AddObjective(c, true, path); break; }
            }
            return true;
        }

        void AddObjective(GameCollectible c, bool includeVia, List<Vector3> path)
        {
            var s = c.spot;
            if (s.hasVia && includeVia) path.Add(s.via);
            if (s.passThrough || c.IsGate)
            {
                var axis = c.Axis;
                var from = path.Count > 0 ? path[path.Count - 1] : ElephantCentre;
                if (Vector3.Dot(c.Position - from, axis) < 0) axis = -axis;   // the side we come from
                float half = c.IsGate && (s.gate == GateShape.Tunnel || s.gate == GateShape.Spiral) ? s.length / 2 : 0;
                path.Add(c.Position - axis * (half + 4));
                path.Add(c.Position);
                path.Add(c.Position + axis * (half + 9));
            }
            else path.Add(c.Position);
        }

        Material FindGateMaterial(string name)
        {
            foreach (var m in gateMaterials) if (m && m.name == name) return m;
            return gateMaterials.Count > 0 ? gateMaterials[0] : starMaterial;
        }

        /// <summary>The actual next objective (ignoring via points), for hints.</summary>
        public Vector3? Objective => Mode == GameMode.ToGateway && gateway ? gateway.transform.position
                                    : Mode == GameMode.Playing && NextRequired ? NextRequired.Position : (Vector3?)null;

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
            if (Mode == GameMode.Playing)
            {
                LevelTime += dt;
                Progress.Level(LevelIndex).seconds += dt;
                UpdateVia(centre);
                AssistOpening(centre, dt);
                CheckCollect(centre);
                if (Level.sugarStorm) UpdateStorm(centre);
            }
            else if (Mode == GameMode.ToGateway && gateway && gateway.Crossed(lastCentre, centre, 3))
                EnterNextLevel();
            UpdateRecovery(centre, dt);
            lastCentre = centre;
        }

        void UpdateVia(Vector3 centre)
        {
            if (!NextRequired || !NextRequired.spot.hasVia) return;
            var s = NextRequired.spot;
            if (viaPassed)
            {
                // Missed the opening and flew on: lead back round to the approach point for another try.
                var dir = (NextRequired.Position - s.via).normalized;
                if (Vector3.Dot(centre - NextRequired.Position, dir) > 14) { viaPassed = false; Event?.Invoke("missed", $"{NextRequired.level + 1}-{NextRequired.index + 1}"); }
                return;
            }
            // Passed = close to the approach point, or already in line with the opening between it and the star.
            var axis = (NextRequired.Position - s.via).normalized;
            var rel = centre - s.via;
            float along = Vector3.Dot(rel, axis);
            float lateral = (rel - axis * along).magnitude;
            if (Vector3.Distance(centre, s.via) < 7 || (along > 0 && lateral < (s.passThrough ? s.holeRadius + 4 : 8)))
                viaPassed = true;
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
        /// An opening counts only when the elephant's centre crosses its plane inside the opening: flying past the
        /// outside or touching the frame does not. Gates are strict (their clear radius); the world's own openings
        /// (the donut, the floating ring) allow half a metre because their meshes are irregular.
        /// </summary>
        public bool ThroughOpening(GameCollectible c, Vector3 centre) => ThroughOpening(c, lastCentre, centre);

        public static bool ThroughOpening(GameCollectible c, Vector3 from, Vector3 to)
        {
            var n = c.Axis;
            float da = Vector3.Dot(from - c.Position, n), db = Vector3.Dot(to - c.Position, n);
            if (Mathf.Sign(da) == Mathf.Sign(db) && da != 0 && db != 0) return false;
            float k = Mathf.Abs(da - db) < 1e-5f ? 0 : da / (da - db);
            var p = Vector3.Lerp(from, to, k);
            float allowed = c.IsGate ? c.spot.holeRadius : c.spot.holeRadius + .5f;
            return Vector3.Distance(p, c.Position) < allowed;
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
                // Checkpoint: the star itself, or for an opening, a little beyond it on the way out.
                var safe = c.Position;
                if (c.spot.passThrough || c.IsGate)
                {
                    var exit = c.Axis;
                    if (Vector3.Dot(exit, centreNow - lastCentre) < 0) exit = -exit;
                    float half = c.IsGate && (c.spot.gate == GateShape.Tunnel || c.spot.gate == GateShape.Spiral) ? c.spot.length / 2 : 0;
                    safe += exit * (c.spot.holeRadius + 10 + half);
                }
                SetCheckpoint(safe, flight.Heading, true);
                Event?.Invoke(c.IsGate ? "gate" : special ? "through" : "collect", $"{c.level + 1}-{c.index + 1}");
                if (hud) hud.Collected(c, special);
            }
            else
            {
                Event?.Invoke("bonus", $"{c.level + 1}-{c.index + 1}");
                if (hud) hud.Collected(c, false);
            }
            NextObjective();
            if (!c.bonus && RequiredCollected >= RequiredTotal) CompleteLevel();
            else Save();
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
                f.distance = 70; f.height = 34; f.pitch = 22; f.fieldOfView = 66;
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

        void AssistOpening(Vector3 centre, float dt)
        {
            InOpening = false;
            // Colliders switched off for an opening come back only once the elephant is well clear of it
            // (the next objective may already be another star while the body is still inside the hole).
            if (disabledForOpening.Count > 0 && Vector3.Distance(centre, openingAt) > openingClear) RestoreOpening();
            var c = NextRequired;
            if (!c || !c.spot.passThrough) { if (disabledForOpening.Count == 0) flight.tuckEars = false; return; }
            var s = c.spot;
            float tHalf = c.IsGate && (s.gate == GateShape.Tunnel || s.gate == GateShape.Spiral) ? s.length / 2 : 0;
            var axis = c.Axis;
            var to = c.Position - centre;
            if (Vector3.Dot(to, axis) < 0) axis = -axis;           // whichever side the elephant comes from
            float along = Vector3.Dot(to, axis);
            var lateral = to - axis * along;
            var fwd = Quaternion.Euler(0, flight.Heading, 0) * Vector3.forward;
            var flatAxis = new Vector3(axis.x, 0, axis.z);
            bool lined = flatAxis.sqrMagnitude > .1f && Vector3.Dot(fwd, flatAxis.normalized) > .55f;
            float reach = s.holeRadius + 7;
            if (s.assist && lined && along > -3 - tHalf && along < 26 + tHalf && lateral.magnitude < reach)
            {
                // Closer = firmer, like a gentle magnet onto the axis.
                float w = Mathf.InverseLerp(26, 4, along) * Mathf.InverseLerp(reach, s.holeRadius * .5f, lateral.magnitude);
                w = Mathf.Max(w, along < 6 ? .8f : 0);
                flight.Assist(lateral * Mathf.Clamp01(w * 2.2f * dt), Mathf.Atan2(flatAxis.x, flatAxis.z) * Mathf.Rad2Deg, 70 * w * dt);
                InOpening = along < 10 + tHalf && lateral.magnitude < s.holeRadius + 1.5f;
            }
            flight.tuckEars = InOpening;
            if (InOpening && disabledForOpening.Count == 0)
            {
                // Inside the opening the body sphere would scrape the rim: let the elephant through.
                float half = c.IsGate && (s.gate == GateShape.Tunnel || s.gate == GateShape.Spiral) ? s.length / 2 : 0;
                float reachOff = Mathf.Sqrt((s.holeRadius + s.frameThickness * 2 + 2) * (s.holeRadius + s.frameThickness * 2 + 2) + half * half) + 1;
                foreach (var col in Physics.OverlapSphere(c.Position, Mathf.Max(s.holeRadius + 3.5f, reachOff), ~0, QueryTriggerInteraction.Ignore))
                    if (col.enabled && !col.transform.IsChildOf(flight.travel)) { col.enabled = false; disabledForOpening.Add(col); }
                openingAt = c.Position; openingClear = s.holeRadius + 9 + half;
            }
            if (disabledForOpening.Count > 0) flight.tuckEars = true;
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
                flight.ResetToGround();
            }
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
