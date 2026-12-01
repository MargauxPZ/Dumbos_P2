using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// The elephant's ears as its wings. Each ear is a chain of bones (built by the editor's EarWingBuilder)
    /// skinning a long, thin, rounded membrane. Every frame the chain is posed from angles:
    ///   raise  (about the chord axis): ear up / down, i.e. the flap;
    ///   sweep  (about the vertical):   ear swept back / forward;
    ///   twist  (about the span):       leading edge up / down (feathering).
    /// Mapping from the player's arm: shoulder elevation → root raise, elbow bend → middle of the ear,
    /// wrist (forearm) → ear tip. Each bone follows its target through a damped spring whose response slows
    /// toward the tip, so the tip lags and overshoots a little: believable flexible, fabric-like motion.
    /// When not deployed the ears hang, and a floor constraint lets the long ears drape on the ground.
    /// Runs after the animation and the flight controller (execution order), before the camera.
    /// </summary>
    [DefaultExecutionOrder(450)]
    public class EarWings : MonoBehaviour
    {
        [System.Serializable]
        public class Ear
        {
            public bool rightSide;
            [Tooltip("Chain from the root (attached to the head) to the tip.")]
            public Transform[] bones;
            [Tooltip("Length of the last segment (from the last bone to the tip), metres.")]
            public float tipLength = .9f;
            [Tooltip("Neutral (unposed) local rotation of each bone, saved by the builder. The pose is applied on top of " +
                     "these, never on top of whatever pose the bones were last left in.")]
            [HideInInspector] public Quaternion[] restRotations;
            [System.NonSerialized] public Vector3[] angle, velocity;     // (twist, sweep, raise) per bone
            [System.NonSerialized] public Quaternion[] bind;
        }

        public Ear left = new Ear(), right = new Ear { rightSide = true };
        [Tooltip("The head the ears are attached to (for hanging relative to gravity).")]
        public Transform head;

        [Header("Inputs (set by the flight controller every frame)")]
        public ArmPose leftArm = ArmPose.Down, rightArm = ArmPose.Down;
        [Range(0, 1)] public float deploy;
        [Tooltip("-1 banking left .. +1 banking right.")]
        [Range(-1, 1)] public float bank;
        [Tooltip("Airspeed in m/s (flutter, sweep).")]
        public float airspeed;
        public bool hovering, landingFold;
        public float floorHeight = float.NegativeInfinity;

        [Header("Body (the ears never pass through it)")]
        [Tooltip("Torso capsule end points in the elephant's local space (set by the builder).")]
        public Vector3 bodyA, bodyB;
        public float bodyRadius;
        [Tooltip("Space kept between the ears and the torso, metres.")]
        public float bodyClearance = .08f;
        [Tooltip("Transform the body capsule is expressed in (the elephant model root).")]
        public Transform bodySpace;

        [Header("Hanging pose (not deployed)")]
        [Tooltip("Root angle below horizontal when hanging, degrees (90 = straight down; less = splayed away from the head).")]
        [Range(30, 100)] public float hangDroop = 72;
        [Tooltip("Further droop of the next bones until the ear hangs vertically, degrees per bone.")]
        [Range(0, 30)] public float hangCurl = 2;
        [Tooltip("Bones that hang before the ear starts to roll up.")]
        [Range(1, 7)] public int hangBones = 3;
        [Tooltip("Roll of the lower ear (outward and up) per bone, degrees. 0 = the ear hangs flat against the head and shoulder, like a resting elephant ear.")]
        [Range(0, 90)] public float hangRoll = 0;
        [Tooltip("The hanging ear leans this far back along the shoulder, degrees.")]
        [Range(-30, 75)] public float hangSweepBack = 12;
        [Tooltip("At rest the ear is folded to a natural elephant-ear size: this share of its span (length)...")]
        [Range(.2f, 1)] public float restLength = .5f;
        [Tooltip("...and this share of its chord (width). It unfolds to full size as it deploys.")]
        [Range(.2f, 1)] public float restWidth = .82f;
        [Tooltip("Standing, the ears now and then fan gently out and back, as resting elephants do to cool down, degrees (0 = still).")]
        [Range(0, 30)] public float idleFan = 12;
        [Tooltip("Seconds between idle ear fans.")]
        [Range(2, 20)] public float idleFanPeriod = 7;
        [Tooltip("Clearance kept above the floor by the draped ear.")]
        public float floorClearance = .04f;

        [Header("Arm → ear mapping")]
        [Tooltip("Root raise = arm elevation − this (90: arm horizontal → ear horizontal).")]
        public float elevationForLevel = 90;
        [Range(0, 2)] public float elevationGain = 1.1f;
        [Tooltip("Share of the elbow bend that folds the middle of the ear (degrees per degree, split over the middle bones).")]
        [Range(0, 1.5f)] public float elbowFold = .7f;
        [Tooltip("Share of the wrist (forearm) angle that lifts or drops the ear tip.")]
        [Range(0, 1.5f)] public float wristGain = .8f;
        [Range(-80, 0)] public float minRaise = -88;
        [Range(0, 90)] public float maxRaise = 62;
        [Tooltip("Feathering: twist per degree/second of raise speed (the leading edge dips on the downstroke).")]
        [Range(0, .2f)] public float featherGain = .045f;
        [Range(0, 30)] public float bankAsymmetry = 16;
        [Tooltip("Ears sweep back with airspeed, degrees per m/s.")]
        [Range(0, 3)] public float sweepPerSpeed = .7f;
        [Range(0, 40)] public float maxSpeedSweep = 22;

        [Header("Flexibility")]
        [Tooltip("Spring response at the root, Hz (higher = stiffer).")]
        [Range(.5f, 12)] public float rootFrequency = 6;
        [Tooltip("Spring response at the tip, Hz (lower = more lag toward the tip).")]
        [Range(.5f, 12)] public float tipFrequency = 2.6f;
        [Tooltip("Damping ratio (1 = no overshoot; below 1 = a little fabric overshoot).")]
        [Range(.2f, 1.5f)] public float damping = .55f;
        [Tooltip("Airflow flutter at the tips, degrees per m/s of airspeed.")]
        [Range(0, 1)] public float flutter = .18f;
        [Tooltip("Small automatic stabilising strokes while hovering, degrees.")]
        [Range(0, 25)] public float hoverStroke = 9;

        [Header("Flap stroke (played whole once a flap is recognised, instead of following the arms 1:1)")]
        [Tooltip("Root raise at the top of the stroke, degrees.")]
        [Range(0, 90)] public float flapUp = 48;
        [Tooltip("Root raise at the bottom of the stroke, degrees (negative = below level).")]
        [Range(-90, 0)] public float flapDown = -42;
        [Tooltip("Root raise the stroke starts and ends at, degrees.")]
        [Range(-30, 30)] public float flapLevel = 6;
        [Tooltip("Stroke length range, seconds (follows the player's flap rate within it).")]
        public Vector2 flapDuration = new Vector2(.45f, .9f);
        [Tooltip("Middle of the ear folds this much on the upstroke and opens on the downstroke, degrees.")]
        [Range(0, 60)] public float flapFold = 22;

        /// <summary>A full flap stroke is playing.</summary>
        public bool Flapping => flapT < 1;

        float flapT = 1, flapLength = .7f;
        bool flapQueued;

        /// <summary>Play one full flap. If one is already playing, the next starts right after it.</summary>
        public void Flap(float rate = 0)
        {
            flapLength = Mathf.Clamp(rate > 0 ? .9f / rate : .7f, flapDuration.x, flapDuration.y);
            if (Flapping) flapQueued = true;
            else flapT = 0;
        }

        /// <summary>Stroke shape at phase p (0..1): (root raise, middle fold). Up, a stronger down, back to level.</summary>
        Vector2 FlapStroke(float p)
        {
            float raise;
            if (p < .3f) raise = Mathf.Lerp(flapLevel, flapUp, Mathf.SmoothStep(0, 1, p / .3f));
            else if (p < .75f) raise = Mathf.Lerp(flapUp, flapDown, Mathf.SmoothStep(0, 1, (p - .3f) / .45f));
            else raise = Mathf.Lerp(flapDown, flapLevel, Mathf.SmoothStep(0, 1, (p - .75f) / .25f));
            float fold = p < .3f ? flapFold * Mathf.Sin(p / .3f * Mathf.PI * .5f)
                       : p < .5f ? flapFold * Mathf.Cos((p - .3f) / .2f * Mathf.PI * .5f) : 0;
            return new Vector2(raise, fold);
        }

        /// <summary>Root raise velocity of both ears (degrees/second), for the body's flap bounce.</summary>
        public float RootRaiseVelocity { get; private set; }
        public Vector3 LeftTip => TipOf(left);
        public Vector3 RightTip => TipOf(right);

        float time;
        bool ready;

        void OnEnable() => ready = false;

        /// <summary>Forget the rig state, as entering Play mode does (tests use it).</summary>
        public void Reinitialise() => ready = false;

        void Prepare(Ear e)
        {
            int n = e.bones.Length;
            e.angle = new Vector3[n];
            e.velocity = new Vector3[n];
            e.bind = new Quaternion[n];
            bool saved = e.restRotations != null && e.restRotations.Length == n;
            if (!saved) Debug.LogWarning("EarWings: no saved rest rotations (rebuild the world); using the bones' current rotation.", this);
            for (int i = 0; i < n; i++)
                e.bind[i] = saved ? e.restRotations[i] : e.bones[i] ? e.bones[i].localRotation : Quaternion.identity;
            // Start from the hanging pose, so the first frame does not swing.
            var target = new Vector3[n];
            Targets(e, ArmPose.Down, 0, target);
            for (int i = 0; i < n; i++) e.angle[i] = target[i];
        }

        bool Valid(Ear e) => e != null && e.bones != null && e.bones.Length > 1 && e.bones[0];

        void LateUpdate()
        {
            if (Application.isPlaying) Step(Time.deltaTime);
        }

        /// <summary>Advance the ears by dt seconds (public so edit-mode tests and captures can drive it).</summary>
        public void Step(float dt)
        {
            if (!Valid(left) || !Valid(right)) return;
            // After a script reload in the editor the private "ready" survives but the working arrays do not: prepare again.
            if (!ready || left.angle == null || right.angle == null || left.angle.Length != left.bones.Length || right.angle.Length != right.bones.Length) { Prepare(left); Prepare(right); ready = true; }
            dt = Mathf.Clamp(dt, 0, .05f);
            time += dt;
            if (Flapping)
            {
                flapT += dt / Mathf.Max(flapLength, .05f);
                if (flapT >= 1 && flapQueued) { flapT = 0; flapQueued = false; }
            }
            float before = left.angle[0].z + right.angle[0].z;
            Solve(left, leftArm, dt);
            Solve(right, rightArm, dt);
            float after = left.angle[0].z + right.angle[0].z;
            RootRaiseVelocity = dt > 0 ? (after - before) * .5f / dt : 0;
        }

        /// <summary>Jump straight to the current targets (no spring), e.g. for stills.</summary>
        public void Snap()
        {
            if (!Valid(left) || !Valid(right)) return;
            // After a script reload in the editor the private "ready" survives but the working arrays do not: prepare again.
            if (!ready || left.angle == null || right.angle == null || left.angle.Length != left.bones.Length || right.angle.Length != right.bones.Length) { Prepare(left); Prepare(right); ready = true; }
            foreach (var (e, arm) in new[] { (left, leftArm), (right, rightArm) })
            {
                var target = new Vector3[e.bones.Length];
                Targets(e, arm, 0, target);
                for (int i = 0; i < target.Length; i++) { e.angle[i] = target[i]; e.velocity[i] = Vector3.zero; }
                Pose(e);
            }
        }

        void Solve(Ear e, ArmPose arm, float dt)
        {
            int n = e.bones.Length;
            var target = new Vector3[n];
            Targets(e, arm, e.angle[0].z, target, dt);
            for (int i = 0; i < n; i++)
            {
                float k = n == 1 ? 0 : i / (float)(n - 1);
                float w = 2 * Mathf.PI * Mathf.Lerp(rootFrequency, tipFrequency, k);
                // Semi-implicit damped spring per bone (stable for game frame rates).
                var accel = (target[i] - e.angle[i]) * (w * w) - e.velocity[i] * (2 * damping * w);
                e.velocity[i] += accel * dt;
                e.angle[i] += e.velocity[i] * dt;
            }
            Pose(e);
        }

        void Targets(Ear e, ArmPose arm, float currentRootRaise, Vector3[] target, float dt = 0)
        {
            int n = target.Length;
            float side = e.rightSide ? 1 : -1;
            // Idle fan: a slow swing out and forward now and then (the right ear a moment after the left);
            // the springs make the lower ear follow late, like soft skin.
            float phase = Mathf.Repeat(time / Mathf.Max(idleFanPeriod, .1f) - (e.rightSide ? .06f : 0), 1);
            float fan = phase < .35f ? idleFan * Mathf.Pow(Mathf.Sin(phase / .35f * Mathf.PI), 2) : 0;
            // Hanging pose.
            for (int i = 0; i < n; i++)
                // Twist after a ~90° droop turns the ear within its own plane: negative = backward.
                target[i] = i == 0 ? new Vector3(-hangSweepBack + fan * .8f, 0, -hangDroop + fan)
                          : i < hangBones ? new Vector3(0, 0, -hangCurl)
                          : new Vector3(0, 0, hangRoll);
            if (deploy <= 0) return;

            // Deployed: the player's arm, joint by joint.
            float rootRaise = Mathf.Clamp((arm.elevation - elevationForLevel) * elevationGain, minRaise, maxRaise);
            if (Flapping)
            {
                // A recognised flap plays as a whole stroke; the arm's exact angles are ignored until it ends.
                var stroke = FlapStroke(flapT);
                rootRaise = stroke.x;
                arm = new ArmPose { elevation = arm.elevation, elbow = stroke.y / Mathf.Max(elbowFold, .01f), wrist = 0 };
            }
            else if (hovering) rootRaise += hoverStroke * Mathf.Sin(time * 2 * Mathf.PI * 1.4f);
            rootRaise += bank * side * -bankAsymmetry;          // bank right: right ear drops, left ear lifts
            float raiseSpeed = dt > 0 ? (rootRaise - currentRootRaise) / Mathf.Max(dt, 1e-3f) : 0;
            float sweep = Mathf.Min(airspeed * sweepPerSpeed, maxSpeedSweep) + Mathf.Max(0, arm.elbow) * .25f + bank * side * 6;
            // Pronation: on the downstroke (raise falling) the leading edge dips, like a bird's wing.
            float twist = Mathf.Clamp(raiseSpeed * featherGain, -25, 25);

            int mid0 = Mathf.Max(1, n / 3), mid1 = Mathf.Max(mid0 + 1, 2 * n / 3);
            for (int i = 0; i < n; i++)
            {
                var d = Vector3.zero;
                if (i == 0) d = new Vector3(twist, sweep, rootRaise);
                else if (i < mid1)
                {
                    // Elbow: the middle of the ear folds down as the elbow bends.
                    float fold = i >= mid0 ? -arm.elbow * elbowFold / Mathf.Max(1, mid1 - mid0) : 0;
                    d = new Vector3(twist * .3f, 0, fold);
                }
                else
                {
                    // Wrist: the outer section follows the forearm.
                    d = new Vector3(0, 0, arm.wrist * wristGain / Mathf.Max(1, n - mid1));
                }
                // Airflow flutter, stronger toward the tip.
                float k = i / (float)(n - 1);
                if (airspeed > .5f && !landingFold)
                    d.z += (Mathf.PerlinNoise(time * 3.1f + i * .37f, side * 7.3f) - .5f) * 2 * flutter * airspeed * k * k;
                target[i] = Vector3.Lerp(target[i], d, deploy);
            }
        }

        void Pose(Ear e)
        {
            int n = e.bones.Length;
            float side = e.rightSide ? 1 : -1;
            for (int i = 0; i < n; i++)
            {
                var a = e.angle[i];
                // Local frame: x = outward along the span, y = up, z = chord axis.
                // Left ears have z pointing backward (see EarWingBuilder), so sweep and twist flip sign.
                e.bones[i].localRotation = e.bind[i] * Quaternion.Euler(-a.x * side, a.y * side, a.z);
            }
            // Fold to a natural size at rest, unfold as the ear deploys (scales the whole chain from the root).
            float unfold = Mathf.SmoothStep(0, 1, Mathf.Clamp01(deploy * 1.6f));
            e.bones[0].localScale = new Vector3(Mathf.Lerp(restLength, 1, unfold), 1, Mathf.Lerp(restWidth, 1, unfold));
            KeepOutOfBody(e);
            // Floor: where the ear would pass below the floor, bend it back along the ground (drape).
            if (float.IsNegativeInfinity(floorHeight)) return;
            float floor = floorHeight + floorClearance;
            for (int i = 0; i < n; i++)
            {
                var bone = e.bones[i];
                Vector3 next = i + 1 < n ? e.bones[i + 1].position : TipOf(e);
                if (next.y >= floor) continue;
                var from = next - bone.position;
                float len = from.magnitude;
                if (len < 1e-4f) continue;
                // Bend this segment so it just reaches the floor, then trails along it, backward and outward.
                var back = -Vector3.ProjectOnPlane(head ? head.forward : transform.forward, Vector3.up).normalized;
                var along = Vector3.ProjectOnPlane(from, Vector3.up);
                along = ((along.sqrMagnitude > 1e-4f ? along.normalized : back) + back).normalized;
                // Resting ears stay flat against the body: trail straight back, not out to the side.
                along = Vector3.Slerp(back, along, deploy);
                float h = bone.position.y - floor;
                var to = h > 0 && h < len ? along * Mathf.Sqrt(len * len - h * h) - Vector3.up * h : along * len;
                bone.rotation = Quaternion.FromToRotation(from, to) * bone.rotation;
            }
        }

        /// <summary>Rotates any segment whose end point would enter the torso capsule just enough to clear it.</summary>
        void KeepOutOfBody(Ear e)
        {
            if (bodyRadius <= 0 || !bodySpace) return;
            var a = bodySpace.TransformPoint(bodyA); var b = bodySpace.TransformPoint(bodyB);
            float r = bodyRadius * bodySpace.lossyScale.x + bodyClearance;
            int n = e.bones.Length;
            for (int i = 1; i < n; i++)      // the root itself is attached to the head
            {
                var bone = e.bones[i];
                Vector3 next = i + 1 < n ? e.bones[i + 1].position : TipOf(e);
                var axis = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(next - a, axis) / Mathf.Max(axis.sqrMagnitude, 1e-6f));
                var closest = a + axis * t;
                var off = next - closest;
                float d = off.magnitude;
                if (d >= r) continue;
                var outDir = d > 1e-4f ? off / d : Vector3.ProjectOnPlane(next - bone.position, axis).normalized;
                var wanted = closest + outDir * r;
                var from = next - bone.position; var to = wanted - bone.position;
                // Keep the segment length: rotate toward the cleared point.
                bone.rotation = Quaternion.FromToRotation(from, to.normalized * from.magnitude) * bone.rotation;
            }
        }

        Vector3 TipOf(Ear e)
        {
            if (!Valid(e)) return transform.position;
            var last = e.bones[e.bones.Length - 1];
            return last.position + last.right * e.tipLength * last.lossyScale.x;
        }
    }
}
