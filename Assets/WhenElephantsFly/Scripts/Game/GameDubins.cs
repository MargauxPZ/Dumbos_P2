using System.Collections.Generic;
using UnityEngine;

namespace WhenElephantsFly.Game
{
    /// <summary>
    /// Dubins paths: the shortest way from one position and heading to another that never turns tighter than a
    /// given radius (left/right arcs and straights). Used for the return loop after a missed circle and the way back
    /// when lost, so the guidance is always something the elephant can really fly, arriving lined up.
    /// Works in the horizontal plane (x, z); heights are set by the caller.
    /// </summary>
    public static class GameDubins
    {
        enum Seg { L, S, R }
        static readonly Seg[][] Words =
        {
            new[] { Seg.L, Seg.S, Seg.L }, new[] { Seg.R, Seg.S, Seg.R }, new[] { Seg.L, Seg.S, Seg.R },
            new[] { Seg.R, Seg.S, Seg.L }, new[] { Seg.R, Seg.L, Seg.R }, new[] { Seg.L, Seg.R, Seg.L },
        };

        static float Mod2Pi(float a) { a %= 2 * Mathf.PI; return a < 0 ? a + 2 * Mathf.PI : a; }

        /// <summary>
        /// Samples (every step metres) from start, first going straight for run metres along startDir, then the
        /// shortest Dubins path to end arriving along endDir. Null if none exists.
        /// </summary>
        public static List<Vector3> Path(Vector3 start, Vector3 startDir, float run, Vector3 end, Vector3 endDir, float radius, float step)
        {
            var f = new Vector2(startDir.x, startDir.z); if (f.sqrMagnitude < 1e-4f) f = Vector2.up; f.Normalize();
            var g = new Vector2(endDir.x, endDir.z); if (g.sqrMagnitude < 1e-4f) g = Vector2.up; g.Normalize();
            var pts = new List<Vector3> { start };
            var p0 = new Vector2(start.x, start.z);
            for (float d = step; d <= run; d += step) pts.Add(new Vector3(p0.x + f.x * d, 0, p0.y + f.y * d));
            p0 += f * run;
            float th0 = Mathf.Atan2(f.y, f.x), th1 = Mathf.Atan2(g.y, g.x);
            var p1 = new Vector2(end.x, end.z);
            float dx = (p1.x - p0.x) / radius, dy = (p1.y - p0.y) / radius;
            float D = Mathf.Sqrt(dx * dx + dy * dy), phi = Mathf.Atan2(dy, dx);
            float a = Mod2Pi(th0 - phi), b = Mod2Pi(th1 - phi);
            float bestLen = float.MaxValue; int bestWord = -1; float bt = 0, bp = 0, bq = 0;
            for (int w = 0; w < 6; w++)
                if (Solve(w, a, b, D, out float t, out float p, out float q) && t + p + q < bestLen) { bestLen = t + p + q; bestWord = w; bt = t; bp = p; bq = q; }
            if (bestWord < 0) return null;
            // Integrate the three segments.
            var pos = p0; float th = th0;
            var word = Words[bestWord];
            float[] lens = { bt * radius, bp * radius, bq * radius };
            float carry = 0;
            for (int k = 0; k < 3; k++)
            {
                float len = lens[k], done = 0;
                float s = step - carry;
                while (done + s <= len)
                {
                    Advance(ref pos, ref th, word[k], s, radius);
                    done += s; s = step;
                    pts.Add(new Vector3(pos.x, 0, pos.y));
                }
                Advance(ref pos, ref th, word[k], len - done, radius);
                carry = len - done;
            }
            pts.Add(new Vector3(end.x, 0, end.z));
            return pts;
        }

        static void Advance(ref Vector2 pos, ref float th, Seg seg, float ds, float r)
        {
            if (ds <= 0) return;
            if (seg == Seg.S) { pos += new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * ds; return; }
            float dth = (seg == Seg.L ? 1 : -1) * ds / r;
            // Exact arc: chord along the mid heading.
            float chord = 2 * r * Mathf.Sin(Mathf.Abs(dth) / 2);
            float mid = th + dth / 2;
            pos += new Vector2(Mathf.Cos(mid), Mathf.Sin(mid)) * chord;
            th += dth;
        }

        static bool Solve(int w, float a, float b, float d, out float t, out float p, out float q)
        {
            t = p = q = 0;
            float sa = Mathf.Sin(a), sb = Mathf.Sin(b), ca = Mathf.Cos(a), cb = Mathf.Cos(b), cab = Mathf.Cos(a - b);
            switch (w)
            {
                case 0: // LSL
                {
                    float psq = 2 + d * d - 2 * cab + 2 * d * (sa - sb); if (psq < 0) return false;
                    float tmp = Mathf.Atan2(cb - ca, d + sa - sb);
                    t = Mod2Pi(-a + tmp); p = Mathf.Sqrt(psq); q = Mod2Pi(b - tmp); return true;
                }
                case 1: // RSR
                {
                    float psq = 2 + d * d - 2 * cab + 2 * d * (sb - sa); if (psq < 0) return false;
                    float tmp = Mathf.Atan2(ca - cb, d - sa + sb);
                    t = Mod2Pi(a - tmp); p = Mathf.Sqrt(psq); q = Mod2Pi(-b + tmp); return true;
                }
                case 2: // LSR
                {
                    float psq = -2 + d * d + 2 * cab + 2 * d * (sa + sb); if (psq < 0) return false;
                    p = Mathf.Sqrt(psq);
                    float tmp = Mathf.Atan2(-ca - cb, d + sa + sb) - Mathf.Atan2(-2, p);
                    t = Mod2Pi(-a + tmp); q = Mod2Pi(-Mod2Pi(b) + tmp); return true;
                }
                case 3: // RSL
                {
                    float psq = -2 + d * d + 2 * cab - 2 * d * (sa + sb); if (psq < 0) return false;
                    p = Mathf.Sqrt(psq);
                    float tmp = Mathf.Atan2(ca + cb, d - sa - sb) - Mathf.Atan2(2, p);
                    t = Mod2Pi(a - tmp); q = Mod2Pi(b - tmp); return true;
                }
                case 4: // RLR
                {
                    float tmp = (6 - d * d + 2 * cab + 2 * d * (sa - sb)) / 8; if (Mathf.Abs(tmp) > 1) return false;
                    p = Mod2Pi(2 * Mathf.PI - Mathf.Acos(tmp));
                    t = Mod2Pi(a - Mathf.Atan2(ca - cb, d - sa + sb) + Mod2Pi(p / 2));
                    q = Mod2Pi(a - b - t + Mod2Pi(p)); return true;
                }
                default: // LRL
                {
                    float tmp = (6 - d * d + 2 * cab + 2 * d * (-sa + sb)) / 8; if (Mathf.Abs(tmp) > 1) return false;
                    p = Mod2Pi(2 * Mathf.PI - Mathf.Acos(tmp));
                    t = Mod2Pi(-a - Mathf.Atan2(ca - cb, d + sa - sb) + p / 2);
                    q = Mod2Pi(Mod2Pi(b) - a - t + Mod2Pi(p)); return true;
                }
            }
        }
    }
}
