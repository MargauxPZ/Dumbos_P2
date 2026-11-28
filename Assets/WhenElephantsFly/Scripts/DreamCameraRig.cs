using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// Third-person camera for the dream world. Follows the elephant's heading with damping and a
    /// little look-ahead, eases upward inside <see cref="RevealZone"/>s, and drops any automatic
    /// framing as soon as the player turns. Separate walking and flight framing presets are kept
    /// so the future flight controller only has to switch <see cref="mode"/> and feed altitude.
    /// Attach to Camera.main; DigiPhantLocomotion.followElephant must be off.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class DreamCameraRig : MonoBehaviour
    {
        public enum Mode { Walking, Flying }

        [System.Serializable]
        public class Framing
        {
            [Min(1)] public float distance = 13;
            public float height = 4.2f;
            [Tooltip("Height above the target that the camera aims at.")]
            public float aimHeight = 2.4f;
            [Tooltip("Base downward pitch added on top of the aim, degrees.")]
            [Range(-30, 45)] public float pitch = 4;
            [Range(20, 90)] public float fieldOfView = 52;
            [Tooltip("How far ahead of the elephant the camera aims, in units per unit of speed.")]
            [Min(0)] public float lookAhead = .9f;
        }

        public Transform target;
        public Mode mode = Mode.Walking;
        public Framing walking = new Framing();
        public Framing flying = new Framing { distance = 18, height = 3, aimHeight = 3, pitch = 0, fieldOfView = 60, lookAhead = 1.4f };

        [Header("Smoothing")]
        [Tooltip("Seconds for the camera to swing behind a new heading.")]
        [Min(.01f)] public float yawSmoothTime = .55f;
        [Min(.01f)] public float positionSmoothTime = .18f;
        [Min(.01f)] public float pitchSmoothTime = 1.1f;
        [Min(.01f)] public float fovSmoothTime = .8f;

        [Header("Reveals")]
        [Tooltip("Upper limit for automatic upward pitch, degrees.")]
        [Range(0, 45)] public float maxRevealPitch = 18;
        [Tooltip("Turning faster than this (degrees/second) suppresses automatic look-up.")]
        [Min(1)] public float turnSuppressDegreesPerSecond = 25;
        [Tooltip("Field of view added at full reveal strength.")]
        [Range(0, 20)] public float revealFovBoost = 6;

        [Header("Collision")]
        [Tooltip("Pull the camera in front of scenery that would block the view of the elephant.")]
        public bool avoidObstacles = true;
        [Min(.05f)] public float collisionRadius = .6f;
        public LayerMask obstacleLayers = ~0;
        [Min(0)] public float minObstacleSize = 7;
        [Tooltip("Extra camera heights tried, in order, before pulling in toward the elephant.")]
        public float[] craneHeights = { 0, 3, 6, 9 };

        [Header("Flight (future)")]
        [Tooltip("Vertical speed of the target, set by the flight controller. Tilts the camera with climbs and dives.")]
        public float verticalSpeed;
        [Range(0, 3)] public float climbPitchPerUnitSpeed = 1.5f;

        [System.NonSerialized] public float revealOverride = -1; // screenshots only

        Camera cam;
        float yaw, yawVelocity, revealPitch, revealPitchVelocity, fov, fovVelocity, lastTargetYaw, turnRate;
        Vector3 position, positionVelocity, lastTargetPosition, speed;
        bool initialised;

        [Tooltip("Seconds to ease between the walking and flying framings (pulls back on take-off to reveal the ears).")]
        [Min(.01f)] public float modeBlendTime = 1.4f;
        float blend, blendVelocity;
        readonly Framing mixed = new Framing();
        /// <summary>The framing in use: walking and flying blended smoothly as the mode changes.</summary>
        public Framing Current
        {
            get
            {
                mixed.distance = Mathf.Lerp(walking.distance, flying.distance, blend);
                mixed.height = Mathf.Lerp(walking.height, flying.height, blend);
                mixed.aimHeight = Mathf.Lerp(walking.aimHeight, flying.aimHeight, blend);
                mixed.pitch = Mathf.Lerp(walking.pitch, flying.pitch, blend);
                mixed.fieldOfView = Mathf.Lerp(walking.fieldOfView, flying.fieldOfView, blend);
                mixed.lookAhead = Mathf.Lerp(walking.lookAhead, flying.lookAhead, blend);
                return mixed;
            }
        }

        void OnEnable() { cam = GetComponent<Camera>(); initialised = false; }

        /// <summary>Jump straight to the resting pose (used on start, after resets and for screenshots).</summary>
        public void Snap()
        {
            if (!target) return;
            Physics.SyncTransforms();
            cam = cam ? cam : GetComponent<Camera>();
            yaw = target.eulerAngles.y;
            lastTargetYaw = yaw;
            blend = mode == Mode.Flying ? 1 : 0; blendVelocity = 0;
            lastTargetPosition = target.position;
            speed = Vector3.zero;
            yawVelocity = revealPitchVelocity = fovVelocity = 0;
            revealPitch = TargetRevealPitch(out _);
            fov = Current.fieldOfView;
            position = DesiredPosition(yaw);
            positionVelocity = Vector3.zero;
            Apply();
            initialised = true;
        }

        void LateUpdate()
        {
            if (!target) return;
            if (!initialised) { Snap(); return; }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);

            // Measure the elephant's own motion; the rig never writes to the target.
            float targetYaw = target.eulerAngles.y;
            turnRate = Mathf.Lerp(turnRate, Mathf.Abs(Mathf.DeltaAngle(lastTargetYaw, targetYaw)) / dt, 1 - Mathf.Exp(-dt * 6));
            lastTargetYaw = targetYaw;
            var velocity = (target.position - lastTargetPosition) / dt;
            speed = Vector3.Lerp(speed, velocity, 1 - Mathf.Exp(-dt * 4));
            lastTargetPosition = target.position;

            // If the camera snapped far away (reset, teleport), recover instantly.
            if ((target.position - position).sqrMagnitude > 60 * 60) { Snap(); return; }

            blend = Mathf.SmoothDamp(blend, mode == Mode.Flying ? 1 : 0, ref blendVelocity, modeBlendTime, Mathf.Infinity, dt);
            yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVelocity, yawSmoothTime, Mathf.Infinity, dt);
            float wanted = TargetRevealPitch(out float strength);
            revealPitch = Mathf.SmoothDamp(revealPitch, wanted, ref revealPitchVelocity, pitchSmoothTime, Mathf.Infinity, dt);
            fov = Mathf.SmoothDamp(fov, Current.fieldOfView + revealFovBoost * strength, ref fovVelocity, fovSmoothTime, Mathf.Infinity, dt);
            position = Vector3.SmoothDamp(position, DesiredPosition(yaw), ref positionVelocity, positionSmoothTime, Mathf.Infinity, dt);
            Apply();
        }

        float TargetRevealPitch(out float strength)
        {
            strength = 0;
            if (!target) return 0;
            if (revealOverride >= 0) { strength = revealOverride; return strength * maxRevealPitch; }
            foreach (var zone in RevealZone.All)
                strength = Mathf.Max(strength, zone.Weight(target.position) * zone.lookUpDegrees / Mathf.Max(1, maxRevealPitch));
            strength = Mathf.Clamp01(strength);
            // Turning is the player asking for control: suppress automatic framing.
            float suppress = Mathf.InverseLerp(turnSuppressDegreesPerSecond, turnSuppressDegreesPerSecond * 2.5f, turnRate);
            strength *= 1 - suppress;
            float climb = mode == Mode.Flying ? verticalSpeed * climbPitchPerUnitSpeed : 0;
            return strength * maxRevealPitch + climb;
        }

        Vector3 DesiredPosition(float atYaw)
        {
            var f = Current;
            var rot = Quaternion.Euler(0, atYaw, 0);
            // Lower the camera a little while looking up, so the sky opens without losing the elephant.
            float lift = f.height - revealPitch * .06f;
            var p = target.position + rot * new Vector3(0, lift, -f.distance);
            var bounds = DreamWorldBounds.Active;
            if (bounds) p = bounds.ClampToFlightVolume(p);
            return AvoidObstacles(p);
        }

        Vector3 AvoidObstacles(Vector3 desired)
        {
            if (!avoidObstacles) return desired;
            var origin = target.position + Vector3.up * Current.aimHeight;
            // First try craning up over the obstacle (keeps the framing wide), then pull in as a last resort.
            Vector3 best = desired; float bestReach = -1;
            foreach (float lift in craneHeights)
            {
                var candidate = desired + Vector3.up * lift;
                float reach = ClearDistance(origin, candidate, out float full);
                if (reach >= full - .05f) return candidate;
                if (reach > bestReach) { bestReach = reach; best = origin + (candidate - origin).normalized * Mathf.Max(reach - .2f, 2.5f); }
            }
            return best;
        }

        float ClearDistance(Vector3 origin, Vector3 to, out float full)
        {
            var dir = to - origin;
            full = dir.magnitude;
            if (full < .01f) return full;
            float nearest = full;
            foreach (var h in Physics.SphereCastAll(origin, collisionRadius, dir / full, full, obstacleLayers, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(target)) continue;
                // Small props (balls, stars) may pass in front briefly; only big scenery moves the camera.
                if (h.collider.bounds.size.magnitude < minObstacleSize) continue;
                if (h.distance > 0 && h.distance < nearest) nearest = h.distance;
            }
            return nearest;
        }

        void Apply()
        {
            var f = Current;
            var rot = Quaternion.Euler(0, yaw, 0);
            var ahead = new Vector3(speed.x, 0, speed.z) * f.lookAhead;
            var aim = target.position + Vector3.up * f.aimHeight + ahead;
            var look = Quaternion.LookRotation(aim - position, Vector3.up);
            look = Quaternion.Euler(look.eulerAngles.x + f.pitch - revealPitch, look.eulerAngles.y, 0);
            transform.SetPositionAndRotation(position, look);
            if (cam) cam.fieldOfView = fov;
        }
    }
}
