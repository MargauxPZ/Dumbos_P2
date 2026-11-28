using DigiPhant;
using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// One place to configure how far the elephant may travel, now (walking) and later (flight).
    /// Walking: copies <see cref="walkRadius"/> into DigiPhantLocomotion.stageRadius at start-up,
    /// so the DigiPhant code stays untouched. Flight: future controllers read the flight values.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class DreamWorldBounds : MonoBehaviour
    {
        [Tooltip("Locomotion component whose stage radius is set from walkRadius. Optional.")]
        public DigiPhantLocomotion locomotion;
        [Tooltip("World centre. The elephant starts here and the spiral route winds outward from it.")]
        public Vector3 centre;
        [Min(0)] public float walkRadius = 50;
        [Header("Future flight")]
        [Min(0)] public float flightRadius = 140;
        public float groundHeight = 0;
        [Min(1)] public float flightCeiling = 160;
        [Min(0)] public float minimumClearance = 1.5f;

        public static DreamWorldBounds Active { get; private set; }

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; }

        void Awake()
        {
            if (locomotion) locomotion.stageRadius = walkRadius;
        }

        /// <summary>Clamp a point into the flyable volume (used by the camera now, by flight later).</summary>
        public Vector3 ClampToFlightVolume(Vector3 p)
        {
            var flat = new Vector3(p.x - centre.x, 0, p.z - centre.z);
            if (flat.magnitude > flightRadius) flat = flat.normalized * flightRadius;
            float y = Mathf.Clamp(p.y, groundHeight + minimumClearance, groundHeight + flightCeiling);
            return new Vector3(centre.x + flat.x, y, centre.z + flat.z);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, .8f, .2f, .8f);
            DrawCircle(centre, walkRadius);
            Gizmos.color = new Color(.4f, .8f, 1f, .6f);
            DrawCircle(centre, flightRadius);
            DrawCircle(centre + Vector3.up * flightCeiling, flightRadius);
        }

        static void DrawCircle(Vector3 c, float r)
        {
            Vector3 prev = c + new Vector3(r, 0, 0);
            for (int i = 1; i <= 64; i++)
            {
                float a = i / 64f * Mathf.PI * 2;
                var next = c + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
    }
}
