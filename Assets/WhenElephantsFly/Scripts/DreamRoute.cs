using System.Collections.Generic;
using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// The suggested ground route: a spiral from the world centre outward, about 200 units long
    /// (~3 minutes at DigiPhant walking/running speeds). Stored as a dense polyline in world space.
    /// Regions, guides, screenshots and later flight waypoints are placed by distance along it.
    /// </summary>
    public class DreamRoute : MonoBehaviour
    {
        public List<Vector3> points = new List<Vector3>();
        [System.Serializable] public struct Section { public string name; public float start, end; }
        public List<Section> sections = new List<Section>();

        float[] cumulative;

        public float Length { get { Ensure(); return cumulative.Length > 0 ? cumulative[cumulative.Length - 1] : 0; } }

        void Ensure()
        {
            if (cumulative != null && cumulative.Length == points.Count) return;
            cumulative = new float[points.Count];
            for (int i = 1; i < points.Count; i++) cumulative[i] = cumulative[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }

        public void Invalidate() { cumulative = null; }

        /// <summary>Position and forward direction at a distance along the route.</summary>
        public Vector3 Evaluate(float distance, out Vector3 forward)
        {
            Ensure();
            forward = Vector3.forward;
            if (points.Count == 0) return transform.position;
            if (points.Count == 1) return points[0];
            // Beyond either end, continue straight along the end tangent (used for "behind the start").
            if (distance < 0) { forward = (points[1] - points[0]).normalized; return points[0] + forward * distance; }
            if (distance > Length) { forward = (points[points.Count - 1] - points[points.Count - 2]).normalized; return points[points.Count - 1] + forward * (distance - Length); }
            int i = 1;
            while (i < points.Count - 1 && cumulative[i] < distance) i++;
            float span = cumulative[i] - cumulative[i - 1];
            float t = span > 0 ? (distance - cumulative[i - 1]) / span : 0;
            forward = (points[i] - points[i - 1]).normalized;
            return Vector3.Lerp(points[i - 1], points[i], t);
        }

        /// <summary>Point offset sideways (+ left, - right) and upward from the route.</summary>
        public Vector3 Beside(float distance, float left, float up = 0)
        {
            var p = Evaluate(distance, out var f);
            var leftDir = Vector3.Cross(f, Vector3.up).normalized; // Unity is left-handed: forward × up = left
            return p + leftDir * left + Vector3.up * up;
        }

        /// <summary>
        /// Distance along the route of the point nearest to <paramref name="point"/>, searching only within
        /// <paramref name="window"/> metres of <paramref name="hint"/> (so a neighbouring spiral loop never wins).
        /// </summary>
        public float NearestAlong(Vector3 point, float hint, float window) => NearestAlong(point, hint, window, out _);

        public float NearestAlong(Vector3 point, float hint, float window, out float distance)
        {
            Ensure();
            float best = float.MaxValue, at = Mathf.Clamp(hint, 0, Length);
            var p = new Vector2(point.x, point.z);
            for (int i = 1; i < points.Count; i++)
            {
                if (cumulative[i] < hint - window || cumulative[i - 1] > hint + window) continue;
                var a = new Vector2(points[i - 1].x, points[i - 1].z);
                var b = new Vector2(points[i].x, points[i].z);
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best) { best = d; at = Mathf.Lerp(cumulative[i - 1], cumulative[i], t); }
            }
            distance = best;
            return at;
        }

        /// <summary>Horizontal distance from a point to the nearest part of the route.</summary>
        public float DistanceTo(Vector3 point)
        {
            float best = float.MaxValue;
            var p = new Vector2(point.x, point.z);
            for (int i = 1; i < points.Count; i++)
            {
                var a = new Vector2(points[i - 1].x, points[i - 1].z);
                var b = new Vector2(points[i].x, points[i].z);
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(.4f, 1f, 1f, .8f);
            for (int i = 1; i < points.Count; i++) Gizmos.DrawLine(points[i - 1] + Vector3.up * .2f, points[i] + Vector3.up * .2f);
        }
    }
}
