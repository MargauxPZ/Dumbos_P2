using System.Collections.Generic;
using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// A small flock that accompanies the elephant while it flies. Driven by the flight states, not by height:
    /// they rise from below at take-off, keep company in flight, glide and hover (some orbit the sides, some ride
    /// above, some trail behind, swapping places now and then), stretch out with speed and draw in when hovering,
    /// and peel away and fade when the elephant lands. No colliders: they never get in the way, and they keep out
    /// of the line between the camera and the elephant.
    /// </summary>
    [DefaultExecutionOrder(660)]
    public class FlightBirds : MonoBehaviour
    {
        public ElephantFlight flight;
        [Range(0, 16)] public int count = 7;
        public Material[] bodyMaterials;
        [Tooltip("Bird size (wingspan, metres).")]
        public float wingspan = 1.3f;

        class Bird
        {
            public Transform root, wingL, wingR;
            public Vector3 position, velocity, scatter;
            public float phase, orbitSpeed, radius, height, presence, delay, flap, roleTimer, bank;
            public int role;   // 0 orbit the sides, 1 ride above, 2 trail behind
        }

        readonly List<Bird> birds = new List<Bird>();
        float time;
        bool wasFlying;
        static Mesh body, wing;

        public int Visible { get { int n = 0; foreach (var b in birds) if (b.presence > .05f) n++; return n; } }

        bool Flying => flight && (flight.State == FlightState.TakingOff || flight.State == FlightState.Flying
                                  || flight.State == FlightState.Gliding || flight.State == FlightState.Hovering);

        void Build()
        {
            if (!body) body = MakeBody();
            if (!wing) wing = MakeWing();
            var rng = new System.Random(7);
            for (int i = 0; i < count; i++)
            {
                var b = new Bird
                {
                    phase = (float)(rng.NextDouble() * Mathf.PI * 2), orbitSpeed = Mathf.Lerp(.45f, .8f, (float)rng.NextDouble()) * (i % 2 == 0 ? 1 : -1),
                    radius = Mathf.Lerp(7, 11, (float)rng.NextDouble()), height = Mathf.Lerp(-.5f, 3.5f, (float)rng.NextDouble()),
                    delay = i * .18f, role = i % 3, roleTimer = Mathf.Lerp(5, 11, (float)rng.NextDouble()),
                    scatter = new Vector3((float)rng.NextDouble() * 2 - 1, .6f, (float)rng.NextDouble() * 2 - 1).normalized,
                };
                var mat = bodyMaterials != null && bodyMaterials.Length > 0 ? bodyMaterials[i % bodyMaterials.Length] : null;
                b.root = new GameObject($"Bird {i + 1}").transform;
                b.root.SetParent(transform, false);
                Part("Body", b.root, body, mat, Vector3.zero, Vector3.one * wingspan);
                b.wingL = new GameObject("Wing L").transform; b.wingL.SetParent(b.root, false);
                b.wingR = new GameObject("Wing R").transform; b.wingR.SetParent(b.root, false);
                Part("Feathers", b.wingL, wing, mat, Vector3.zero, new Vector3(-wingspan, wingspan, wingspan));
                Part("Feathers", b.wingR, wing, mat, Vector3.zero, Vector3.one * wingspan);
                b.root.gameObject.SetActive(false);
                birds.Add(b);
            }
        }

        static void Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 at, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void LateUpdate() { if (Application.isPlaying) Step(Time.deltaTime); }

        /// <summary>Advance the flock by dt (public so edit-mode captures and tests can drive it).</summary>
        public void Step(float dt)
        {
            if (!flight || dt <= 0) return;
            if (birds.Count == 0) Build();
            time += dt;
            bool flying = Flying;
            var travel = flight.travel;
            var centre = travel.position + Vector3.up * (flight.bodyCentre + 1);
            var fwd = Quaternion.Euler(0, flight.Heading, 0) * Vector3.forward;
            var right = Vector3.Cross(Vector3.up, fwd);
            float speed01 = Mathf.Clamp01(flight.Speed / 14f);
            bool hover = flight.State == FlightState.Hovering;
            var cam = Camera.main;
            if (flying && !wasFlying)
                foreach (var b in birds)
                {
                    // Arrive from below and around, as if the take-off called them.
                    b.position = centre + Vector3.down * 4 + Quaternion.Euler(0, b.phase * Mathf.Rad2Deg, 0) * Vector3.forward * 6;
                    b.velocity = Vector3.up * 4;
                }
            wasFlying = flying;
            foreach (var b in birds)
            {
                float target = flying && time > 0 ? 1 : 0;
                if (flying) b.delay = Mathf.Max(0, b.delay - dt); else b.delay = 0;
                b.presence = Mathf.MoveTowards(b.presence, b.delay > 0 ? 0 : target, dt * (flying ? .9f : .7f));
                bool show = b.presence > .01f;
                if (b.root.gameObject.activeSelf != show) b.root.gameObject.SetActive(show);
                if (!show) { if (!flying) b.delay = (birds.IndexOf(b)) * .18f; continue; }

                // Now and then a bird changes place in the formation.
                b.roleTimer -= dt;
                if (b.roleTimer < 0) { b.role = (b.role + 1 + (int)(b.phase * 3) % 2) % 3; b.roleTimer = 6 + (b.phase * 7) % 6; }

                Vector3 goal;
                if (flying)
                {
                    float spin = b.orbitSpeed * (hover ? 1.6f : 1);
                    float a = b.phase + time * spin;
                    float r = b.radius * (hover ? .75f : 1 + speed01 * .4f);
                    var orbit = right * Mathf.Cos(a) * r + fwd * Mathf.Sin(a) * r * .8f + Vector3.up * (b.height + Mathf.Sin(time * .9f + b.phase) * .8f);
                    var above = Vector3.up * (5.5f + b.height * .5f) + right * Mathf.Cos(a * .7f) * 3 + fwd * Mathf.Sin(a * .7f) * 3;
                    var trail = -fwd * (8 + b.radius * .5f) + right * Mathf.Sin(b.phase) * 4 + Vector3.up * (1.5f + b.height * .4f);
                    var slot = b.role == 0 ? orbit : b.role == 1 ? above : trail;
                    // With speed the flock streams out behind; hovering draws it into a tight ring.
                    slot = Vector3.Lerp(slot, trail + right * Mathf.Cos(a) * 3, b.role == 2 ? 0 : speed01 * .45f);
                    goal = centre + slot + fwd * flight.Speed * .25f;
                    // Keep the view clear: no bird between the camera and the elephant.
                    if (cam)
                    {
                        var c = cam.transform.position; var toE = centre - c;
                        float k = Mathf.Clamp01(Vector3.Dot(goal - c, toE) / Mathf.Max(toE.sqrMagnitude, .01f));
                        var closest = c + toE * k; var off = goal - closest;
                        if (k > .15f && k < 1 && off.magnitude < 4) goal = closest + (off.sqrMagnitude > .01f ? off.normalized : right) * 4 + Vector3.up;
                    }
                }
                else goal = b.position + b.scatter * 25 + Vector3.up * 6;   // landed: peel away up and out

                var desired = (goal - b.position) * 1.6f;
                desired = Vector3.ClampMagnitude(desired, 28);
                b.velocity = Vector3.Lerp(b.velocity, desired, 1 - Mathf.Exp(-dt * 2.4f));
                b.position += b.velocity * dt;
                // Orientation: along the flight, banking into turns.
                var v = b.velocity.sqrMagnitude > .04f ? b.velocity : fwd;
                float turn = Vector3.SignedAngle(Vector3.ProjectOnPlane(b.root.forward, Vector3.up), Vector3.ProjectOnPlane(v, Vector3.up), Vector3.up);
                b.bank = Mathf.Lerp(b.bank, Mathf.Clamp(-turn * 2, -45, 45), 1 - Mathf.Exp(-dt * 4));
                b.root.SetPositionAndRotation(b.position, Quaternion.LookRotation(v.normalized, Vector3.up) * Quaternion.Euler(0, 0, b.bank));
                b.root.localScale = Vector3.one * Mathf.SmoothStep(0, 1, b.presence);
                // Wings: quick beats when climbing or catching up, a glide when cruising steadily.
                float effort = Mathf.Clamp01(b.velocity.y * .25f + (goal - b.position).magnitude * .06f + .25f);
                b.flap += dt * Mathf.Lerp(5, 11, effort);
                float beat = Mathf.Sin(b.flap) * Mathf.Lerp(12, 55, effort);
                b.wingL.localRotation = Quaternion.Euler(0, 0, -beat);
                b.wingR.localRotation = Quaternion.Euler(0, 0, beat);
            }
        }

        // ---------------- tiny procedural bird ----------------

        static Mesh MakeBody()
        {
            // A plump teardrop body with a little tail (unit size; scaled by the wingspan).
            var v = new List<Vector3>(); var t = new List<int>();
            const int seg = 10, rings = 8;
            for (int i = 0; i <= rings; i++)
            {
                float u = i / (float)rings, z = Mathf.Lerp(.16f, -.22f, u);
                float r = Mathf.Sin(Mathf.Clamp01(u * 1.1f) * Mathf.PI) * (u < .3f ? .075f : .06f) + .004f;
                for (int j = 0; j <= seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2;
                    v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * .85f, z));
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = i * (seg + 1) + j, b = a + seg + 1;
                    t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
                }
            int s = v.Count;   // tail fan
            v.Add(new Vector3(0, 0, -.2f)); v.Add(new Vector3(-.08f, .01f, -.34f)); v.Add(new Vector3(.08f, .01f, -.34f));
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 1);
            var m = new Mesh { name = "Bird Body" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh MakeWing()
        {
            // A swept, slightly curved wing (right side; mirrored by negative X scale), double-sided.
            var v = new List<Vector3> { new Vector3(.02f, 0, .08f), new Vector3(.02f, 0, -.07f), new Vector3(.28f, .03f, .05f),
                                        new Vector3(.3f, .03f, -.1f), new Vector3(.5f, .05f, -.04f), new Vector3(.47f, .05f, -.16f) };
            var t = new List<int> { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 };
            int n = t.Count;
            for (int i = 0; i < n; i += 3) { t.Add(t[i]); t.Add(t[i + 2]); t.Add(t[i + 1]); }
            var m = new Mesh { name = "Bird Wing" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
