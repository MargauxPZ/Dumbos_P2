using System.Collections.Generic;
using UnityEngine;

namespace WhenElephantsFly.Game
{
    /// <summary>
    /// A level's flight line: the smooth, continuous trajectory the circles sit on (dense samples from the layout
    /// asset). Glow flies it, the luminous approach trail draws it, the assist measures against it.
    /// Distances along it are "s", in metres from the level's start.
    /// </summary>
    public class GameRoute
    {
        readonly List<Vector3> points;
        readonly float[] s;
        public float Length { get; }
        public int Count => points.Count;
        public IReadOnlyList<Vector3> Points => points;

        public GameRoute(List<Vector3> samples)
        {
            points = samples != null && samples.Count >= 2 ? samples : new List<Vector3> { Vector3.zero, Vector3.forward };
            s = new float[points.Count];
            for (int i = 1; i < points.Count; i++) s[i] = s[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            Length = s[points.Count - 1];
        }

        public float DistanceAt(int i) => s[Mathf.Clamp(i, 0, s.Length - 1)];

        int Segment(float d)
        {
            if (d <= 0) return 0;
            if (d >= Length) return points.Count - 2;
            int lo = 0, hi = s.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (s[mid] <= d) lo = mid; else hi = mid; }
            return lo;
        }

        public Vector3 Evaluate(float d)
        {
            int i = Segment(d);
            float len = s[i + 1] - s[i];
            float t = len > 1e-5f ? Mathf.Clamp01((d - s[i]) / len) : 0;
            var p = Vector3.Lerp(points[i], points[i + 1], t);
            // Past the end: continue straight, so things placed "a little beyond" still make sense.
            if (d > Length) p += (points[points.Count - 1] - points[points.Count - 2]).normalized * (d - Length);
            if (d < 0) p += (points[1] - points[0]).normalized * d;
            return p;
        }

        public Vector3 Tangent(float d)
        {
            float a = Mathf.Clamp(d - 3, 0, Length), b = Mathf.Clamp(d + 3, 0, Length);
            var t = Evaluate(b) - Evaluate(a);
            return t.sqrMagnitude > 1e-6f ? t.normalized : Vector3.forward;
        }

        /// <summary>Nearest point on the route to p, searching around a previous distance (window metres each way).</summary>
        public float Nearest(Vector3 p, float around, float window, out float offset)
        {
            int a = Segment(around - window), b = Segment(around + window);
            float best = float.MaxValue, bestS = around;
            for (int i = a; i <= b && i < points.Count - 1; i++)
            {
                var ab = points[i + 1] - points[i];
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - points[i], ab) / ab.sqrMagnitude) : 0;
                float d = (points[i] + ab * t - p).sqrMagnitude;
                if (d < best) { best = d; bestS = s[i] + t * (s[i + 1] - s[i]); }
            }
            offset = Mathf.Sqrt(best);
            return bestS;
        }

        /// <summary>Nearest over the whole route (start-up, teleports).</summary>
        public float Nearest(Vector3 p, out float offset) => Nearest(p, Length / 2, Length, out offset);

        /// <summary>Points along the route from a to b, every step metres (for the trail and Glow's path).</summary>
        public void Slice(float a, float b, float step, List<Vector3> into)
        {
            into.Clear();
            if (b < a) return;
            for (float d = a; d < b; d += step) into.Add(Evaluate(d));
            into.Add(Evaluate(b));
        }

        // ---------------- building (layout tools) ----------------

        /// <summary>A centripetal Catmull-Rom curve through the control points, sampled every step metres.</summary>
        public static List<Vector3> CatmullRom(IList<Vector3> c, float step)
        {
            var dense = new List<Vector3>();
            if (c.Count < 2) { dense.AddRange(c); return dense; }
            for (int i = 0; i < c.Count - 1; i++)
            {
                var p0 = i > 0 ? c[i - 1] : c[i] * 2 - c[i + 1];
                var p1 = c[i]; var p2 = c[i + 1];
                var p3 = i + 2 < c.Count ? c[i + 2] : c[i + 1] * 2 - c[i];
                int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(p1, p2) / (step * .5f)));
                for (int k = 0; k < n; k++) dense.Add(Centripetal(p0, p1, p2, p3, k / (float)n));
            }
            dense.Add(c[c.Count - 1]);
            return Resample(dense, step);
        }

        static Vector3 Centripetal(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            float t0 = 0, t1 = t0 + Mathf.Max(1e-3f, Mathf.Sqrt(Vector3.Distance(p0, p1)));
            float t2 = t1 + Mathf.Max(1e-3f, Mathf.Sqrt(Vector3.Distance(p1, p2)));
            float t3 = t2 + Mathf.Max(1e-3f, Mathf.Sqrt(Vector3.Distance(p2, p3)));
            float t = Mathf.Lerp(t1, t2, u);
            var a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1;
            var a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2;
            var a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3;
            var b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2;
            var b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3;
            return (t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2;
        }

        /// <summary>Evenly spaced samples along a polyline.</summary>
        public static List<Vector3> Resample(IList<Vector3> line, float step)
        {
            var r = new GameRoute(new List<Vector3>(line));
            var o = new List<Vector3>();
            int n = Mathf.Max(1, Mathf.RoundToInt(r.Length / step));
            for (int i = 0; i <= n; i++) o.Add(r.Evaluate(r.Length * i / n));
            return o;
        }

        /// <summary>Horizontal turning radius at distance d (metres; large = straight), over a ±span window.</summary>
        public float TurnRadius(float d, float span = 8)
        {
            var a = Evaluate(d - span); var b = Evaluate(d); var c = Evaluate(d + span);
            a.y = b.y = c.y = 0;
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c), ca = Vector3.Distance(c, a);
            float area2 = Mathf.Abs(Vector3.Cross(b - a, c - a).y);
            return area2 < 1e-4f ? 9999 : ab * bc * ca / (2 * area2);
        }

        /// <summary>Climb (+) or descent (−) per metre flown, at distance d.</summary>
        public float Slope(float d)
        {
            var a = Evaluate(d - 3); var b = Evaluate(d + 3);
            float flat = new Vector2(b.x - a.x, b.z - a.z).magnitude;
            return flat > 1e-3f ? (b.y - a.y) / flat : 0;
        }

        /// <summary>Change of heading, degrees, between two distances.</summary>
        public float HeadingChange(float a, float b)
        {
            var ta = Tangent(a); var tb = Tangent(b);
            ta.y = tb.y = 0;
            return Vector3.Angle(ta, tb);
        }
    }
}
