using System;
using System.Collections.Generic;
using UnityEngine;

namespace WhenElephantsFly.Game
{
    /// <summary>
    /// The six levels: names, collectible positions, gateways, starts and per-level features.
    /// Lives in its own asset (Game Levels.asset) so Rebuild World never overwrites edits made in the Inspector.
    /// DigiPhant › When Elephants Fly › Game › Regenerate Level Layout recreates it from the world's landmarks.
    /// </summary>
    [CreateAssetMenu(menuName = "When Elephants Fly/Game Level Set")]
    public class GameLevelSet : ScriptableObject
    {
        public List<GameLevel> levels = new List<GameLevel>();
        [Tooltip("Points for each required collectible.")]
        public int requiredPoints = 100;
        [Tooltip("Points for each optional bonus collectible.")]
        public int bonusPoints = 50;
        [Tooltip("A collectible counts when the elephant's body comes this close, metres (the ears make it wide).")]
        public float collectRadius = 4.6f;
        [Tooltip("Layout generator version (Rebuild World regenerates an older layout).")]
        public int layoutVersion;
    }

    [Serializable]
    public class GameLevel
    {
        public string name = "Level";
        [Tooltip("One line: what this level teaches.")]
        public string objective = "";
        [Header("Start (replay and new game)")]
        public Vector3 start;
        public float startHeading;
        public bool startGrounded = true;
        [Header("Gateway into this level (unused for level 1)")]
        public Vector3 gateway;
        [Tooltip("Direction the elephant flies through the gateway.")]
        public Vector3 gatewayForward = Vector3.forward;
        public float gatewayRadius = 9;
        [Header("Collectibles")]
        public List<GameSpot> required = new List<GameSpot>();
        public List<GameSpot> bonus = new List<GameSpot>();
        [Header("Features")]
        [Tooltip("Gummy bears near the route hop higher (predictable moving obstacles).")]
        public bool bouncingGummies;
        [Tooltip("Powdered sugar falls around the elephant, thicker as the level progresses.")]
        public bool sugarStorm;
        [Tooltip("Accent colour of this level's interface and gateway.")]
        public Color accent = new Color(.62f, .45f, 1f);

        [Header("Flight line")]
        [Tooltip("The smooth trajectory the circles sit on (samples every 2 m, from this level's start to the next " +
                 "level's gateway). Glow flies it, the approach trail draws it. Regenerate Level Layout rebuilds it.")]
        public List<Vector3> route = new List<Vector3>();
        [Tooltip("Flight assistance for this level (multiplies GameDirector's assist strength): gentler later on.")]
        [Range(0, 1.5f)] public float assist = 1;
        [Tooltip("A pass slightly off-centre still counts: metres beyond the opening's radius.")]
        [Min(0)] public float passForgiveness = 1.5f;

        [Header("Finish by landing")]
        [Tooltip("After the last required collectible the level only ends once the elephant lands within this many metres " +
                 "(across) of the landing point. 0: the level ends at the last collectible.")]
        [Min(0)] public float landingRadius;
        [Tooltip("Where to land (top of the surface).")]
        public Vector3 landing;
        public bool FinishesByLanding => landingRadius > 0;

        [NonSerialized] GameRoute cached; [NonSerialized] int cachedCount = -1;
        /// <summary>The flight line (rebuilt when the samples change).</summary>
        public GameRoute Route
        {
            get
            {
                if (cached == null || cachedCount != route.Count) { cached = route.Count >= 2 ? new GameRoute(route) : null; cachedCount = route.Count; }
                return cached;
            }
        }
    }

    /// <summary>Sculptural openings the elephant flies through (aerial gates).</summary>
    public enum GateShape { None, Ring, Triangle, Star, Organic, Hexagon, Arch, Tunnel, Spiral }

    public enum GateMotion { None, Bob, Slide, Wobble, Spin }

    [Serializable]
    public class GameSpot
    {
        public Vector3 position;
        [Tooltip("Optional hint shown when this becomes the next objective (only once).")]
        public string hint = "";
        [Tooltip("Glow leads through this point first (e.g. in front of a ring), until the elephant has passed it.")]
        public bool hasVia;
        public Vector3 via;
        [Header("Fly-through opening (ring, donut)")]
        public bool passThrough;
        public Vector3 axis = Vector3.forward;
        public float holeRadius = 3;
        [Tooltip("Gently steers the elephant onto the opening's axis when lined up (camera control is imprecise).")]
        public bool assist = true;
        [Tooltip("A memorable moment: bigger celebration and sound.")]
        public bool special;

        [Header("Aerial gate (a sculpture to fly through; holeRadius is its opening)")]
        public GateShape gate;
        [Tooltip("Also a star at the gate's centre (one pass collects both).")]
        public bool starInGate;
        [Tooltip("Tube thickness of the frame, metres.")]
        public float frameThickness = .6f;
        [Tooltip("Tunnels and spirals: length along the axis, metres.")]
        public float length = 14;
        [Tooltip("Material name (from GameDirector's gate materials).")]
        public string material = "";
        public GateMotion motion;
        public float motionAmount = 1.5f, motionPeriod = 8;
        [Tooltip("Where the opening sits along the level's flight line, metres.")]
        public float routeDistance = -1;

        public bool IsGate => gate != GateShape.None;
    }
}
