using UnityEngine;

namespace WhenElephantsFly.Game
{
    /// <summary>
    /// A flying point: a luminous four-pointed star (required) or a glowing pearl (bonus) with a soft halo and
    /// a few drifting sparkles. It turns and floats; the halo keeps a minimum size on screen so it reads from far
    /// away. Collected: it swells, flashes and dissolves into light.
    /// </summary>
    public class GameCollectible : MonoBehaviour
    {
        public int level, index;
        public bool bonus;
        public GameSpot spot;

        Transform core, halo;
        ParticleSystem sparkles;
        float phase, bornAt, collectedAt = -1;
        Vector3 basePosition;
        Quaternion baseRotation;
        static Mesh starMesh, quadMesh, pearlMesh;

        // Gates
        Renderer frame, skin;
        Transform veil, aura;
        Material completedFrame;
        MaterialPropertyBlock block;
        // The frame's own look, scaled by the role's brightness (works across the worlds' shaders).
        static readonly string[] ColourProps = { "_BaseColor", "_DeepColor", "_Tint", "_Color" };
        static readonly string[] AmountProps = { "_Transmission", "_Glow" };
        readonly System.Collections.Generic.List<(string name, Color c)> colours = new System.Collections.Generic.List<(string, Color)>();
        readonly System.Collections.Generic.List<(string name, float v)> amounts = new System.Collections.Generic.List<(string, float)>();
        float brightness = 1, roleChangedAt;

        /// <summary>Where a circle stands in the course: the one to fly through now, the one after, later ones, done.</summary>
        public enum Role { Current, Next, Later, Done }
        public Role CurrentRole { get; private set; } = Role.Next;

        /// <summary>Set by the director every frame; the look eases between roles.</summary>
        public void SetRole(Role role)
        {
            if (Collected) role = Role.Done;
            if (role == CurrentRole) return;
            CurrentRole = role;
            roleChangedAt = Application.isPlaying ? Time.time : (float)UnityEditorTime();
        }

        /// <summary>How gates look (set by the director before creating them).</summary>
        public struct GateLook
        {
            public System.Func<string, Material> material;
            public Material completed, veil, glass;
        }
        public static GateLook Look;

        public bool Collected => collectedAt >= 0;
        public bool IsGate => spot != null && spot.IsGate;
        /// <summary>Where it is now (gates may drift, slide or bob).</summary>
        public Vector3 Position => IsGate ? transform.position : basePosition;
        /// <summary>The direction through the opening (gates turn with their motion).</summary>
        public Vector3 Axis => IsGate ? transform.forward : spot.axis.normalized;

        public static GameCollectible Create(Transform parent, int level, int index, bool bonus, GameSpot spot,
                                             Material coreMat, Material pearlMat, Material haloMat, Material sparkleMat)
        {
            if (!starMesh) starMesh = GameFx.Star();
            if (!quadMesh) quadMesh = GameFx.Quad();
            if (!pearlMesh) { var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere); pearlMesh = tmp.GetComponent<MeshFilter>().sharedMesh; DestroyNow(tmp); }
            var go = new GameObject($"{(spot.IsGate ? "Gate " + spot.gate : bonus ? "Bonus" : "Star")} L{level + 1}-{index + 1}");
            go.transform.SetParent(parent, false);
            go.transform.position = spot.position;
            var c = go.AddComponent<GameCollectible>();
            c.level = level; c.index = index; c.bonus = bonus; c.spot = spot;
            c.basePosition = spot.position;
            c.phase = (index * 1.37f + level * .71f) % 6.28f;
            c.bornAt = Time.time;
            if (spot.IsGate)
            {
                c.BuildGate();
                if (!spot.starInGate) return c;
            }
            float size = bonus ? .75f : spot.IsGate ? 1.1f : 1.35f;
            c.core = GameFx.Visual("Core", go.transform, bonus ? pearlMesh : starMesh, bonus ? pearlMat : coreMat).transform;
            c.core.localScale = Vector3.one * size;
            c.halo = GameFx.Visual("Halo", go.transform, quadMesh, haloMat).transform;
            c.halo.localScale = Vector3.one * size * 2.8f;
            if (sparkleMat)
            {
                var ps = GameFx.Burst("Sparkles", go.transform, sparkleMat, .22f, .6f, 1.6f, -.05f);
                var em = ps.emission; em.rateOverTime = bonus ? 2 : 4;
                var main = ps.main; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var shape = ps.shape; shape.radius = size * .9f;
                ps.Play();
                c.sparkles = ps;
            }
            return c;
        }

        static double UnityEditorTime()
        {
#if UNITY_EDITOR
            return UnityEditor.EditorApplication.timeSinceStartup;
#else
            return Time.time;
#endif
        }

        static void DestroyNow(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        /// <summary>Stills and tests in edit mode: skip the fade-in and orient the halo now.</summary>
        public void ShowNow() { bornAt = -100; roleChangedAt = -100; Update(); }

        public void Collect()
        {
            if (!Collected) collectedAt = Application.isPlaying ? Time.time : (float)UnityEditorTime();
            if (sparkles) sparkles.Stop();
            if (IsGate)
            {
                // Completed: the frame flashes lit gold, then the gate shrinks away (see UpdateGate).
                if (frame && completedFrame) frame.sharedMaterial = completedFrame;
                // No longer an obstacle on the way to what's next.
                if (frame && frame.TryGetComponent<MeshCollider>(out var col)) col.enabled = false;
                if (core) core.gameObject.SetActive(false);
                if (halo) halo.gameObject.SetActive(false);
            }
        }

        void BuildGate()
        {
            var s = spot;
            baseRotation = Quaternion.LookRotation(s.axis.sqrMagnitude > 1e-4f ? s.axis.normalized : Vector3.forward, Vector3.up);
            transform.rotation = baseRotation;
            var mesh = GameFx.GateFrame(s, index + level * 7);
            var mat = Look.material != null ? Look.material(s.material) : null;
            var f = GameFx.Visual("Frame", transform, mesh, mat, true);
            frame = f.GetComponent<Renderer>();
            var col = f.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            completedFrame = Look.completed;
            if (s.gate == GateShape.Tunnel && Look.glass)
                skin = GameFx.Visual("Glass Skin", transform, GameFx.TunnelSkin(s.holeRadius + s.frameThickness, s.length), Look.glass).GetComponent<Renderer>();
            if (Look.veil)
            {
                // A soft glow across the opening: "this one is next", and where to aim.
                if (!quadMesh) quadMesh = GameFx.Quad();
                veil = GameFx.Visual("Opening Glow", transform, quadMesh, Look.veil).transform;
                veil.localScale = Vector3.one * s.holeRadius * 2.1f;
                // And a wide aura round the whole frame, pulsing, only on the circle to fly through now.
                aura = GameFx.Visual("Beacon Aura", transform, quadMesh, Look.veil).transform;
                aura.localScale = Vector3.one * (s.holeRadius + s.frameThickness) * 3f;
                aura.localPosition = Vector3.forward * .3f;
            }
            if (mat)
            {
                foreach (var n in ColourProps) if (mat.HasProperty(n)) colours.Add((n, mat.GetColor(n)));
                foreach (var n in AmountProps) if (mat.HasProperty(n)) amounts.Add((n, mat.GetFloat(n)));
            }
            block = new MaterialPropertyBlock();
        }

        void UpdateGate(float t)
        {
            var s = spot;
            float w = (t / Mathf.Max(.5f, s.motionPeriod) + phase / 6.28f) * Mathf.PI * 2;
            var pos = basePosition; var rot = baseRotation;
            switch (s.motion)
            {
                case GateMotion.Bob: pos += Vector3.up * Mathf.Sin(w) * s.motionAmount; break;
                case GateMotion.Slide: pos += baseRotation * Vector3.right * Mathf.Sin(w) * s.motionAmount; break;
                case GateMotion.Wobble: rot = baseRotation * Quaternion.Euler(Mathf.Sin(w) * s.motionAmount * 4, Mathf.Sin(w * .7f) * s.motionAmount * 3, Mathf.Sin(w * 1.3f) * s.motionAmount * 5); break;
                case GateMotion.Spin: rot = baseRotation * Quaternion.Euler(0, 0, t * s.motionAmount * 12); break;
            }
            transform.SetPositionAndRotation(pos, rot);
            float appear = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - bornAt) / 1.2f));
            transform.localScale = Vector3.one * Mathf.Lerp(.6f, 1, appear);
            var role = CurrentRole;
            float pulse = .5f + .5f * Mathf.Sin(t * 3.2f);
            float target = role == Role.Current ? 1.3f + pulse * .25f : role == Role.Next ? .85f : role == Role.Later ? .38f : 1;
            brightness = Mathf.Lerp(brightness, target, 1 - Mathf.Exp(-Mathf.Max(0, t - roleChangedAt + .02f) * 4));
            if (role == Role.Current) transform.localScale *= 1 + pulse * .025f;
            else if (role == Role.Later) transform.localScale *= .94f;
            if (Collected)
            {
                // Passed: a short golden swell, then it shrinks away (the burst particles carry the light on).
                float k = Mathf.Clamp01((t - collectedAt) / .8f);
                transform.localScale = Vector3.one * (1 + Mathf.Sin(Mathf.Min(k * 3, 1) * Mathf.PI) * .12f) * (1 - Mathf.SmoothStep(0, 1, (k - .2f) / .8f));
                if (k >= 1) { gameObject.SetActive(false); return; }
            }
            if (frame && !Collected && (colours.Count > 0 || amounts.Count > 0))
            {
                frame.GetPropertyBlock(block);
                foreach (var (n, c0) in colours) { var c = c0 * brightness; c.a = c0.a; block.SetColor(n, c); }
                foreach (var (n, v) in amounts) block.SetFloat(n, v * Mathf.Min(1.3f, brightness));
                frame.SetPropertyBlock(block);
            }
            else if (frame && Collected) frame.SetPropertyBlock(null);
            if (veil)
            {
                float done = Collected ? Mathf.Clamp01((t - collectedAt) / 1.5f) : 0;
                bool lit = role == Role.Current || role == Role.Next || (Collected && done < 1);
                veil.gameObject.SetActive(lit);
                veil.localScale = Vector3.one * s.holeRadius * 2.1f * (1 + Mathf.Sin(t * 2 + phase) * .04f + done * .6f);   // a membrane in the opening
                veil.GetComponent<Renderer>().GetPropertyBlock(block);
                block.SetFloat("_Intensity", Collected ? .9f * (1 - done) : role == Role.Current ? .75f + pulse * .55f : .3f);
                veil.GetComponent<Renderer>().SetPropertyBlock(block);
            }
            if (aura)
            {
                aura.gameObject.SetActive(role == Role.Current && !Collected);
                if (aura.gameObject.activeSelf)
                {
                    var cam = Camera.main;
                    aura.GetComponent<Renderer>().GetPropertyBlock(block);
                    block.SetFloat("_Intensity", .22f + pulse * .3f);
                    aura.GetComponent<Renderer>().SetPropertyBlock(block);
                }
            }
            if (core)
            {
                core.localRotation = Quaternion.Euler(0, t * 55 + phase * 30, 0);
                core.localScale = Vector3.one * 1.1f * (role == Role.Current ? 1.25f + pulse * .15f : role == Role.Next ? 1 : .7f);
            }
            if (halo) halo.gameObject.SetActive(!Collected && role != Role.Later);
        }

        void Update()
        {
            float t = Application.isPlaying ? Time.time : (float)UnityEditorTime();
            if (IsGate) { UpdateGate(t); return; }
            var cam = Camera.main;
            if (Collected)
            {
                // Swell and dissolve (the burst particles carry the light away).
                float k = Mathf.Clamp01((t - collectedAt) / .55f);
                float s = Mathf.Lerp(1.25f, 0, k * k) * (1 + Mathf.Sin(k * Mathf.PI) * .6f);
                transform.localScale = Vector3.one * s;
                if (k >= 1) gameObject.SetActive(false);
            }
            else
            {
                float appear = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - bornAt) / .9f));
                transform.position = basePosition + Vector3.up * Mathf.Sin(t * 1.1f + phase) * .35f;
                transform.localScale = Vector3.one * appear;
                if (core) core.localRotation = Quaternion.Euler(0, t * 55 + phase * 30, Mathf.Sin(t * .7f + phase) * 8);
            }
            if (halo && cam)
            {
                halo.rotation = Quaternion.LookRotation(halo.position - cam.transform.position);
                // Keep a minimum apparent size: readable from far away, unchanged up close.
                float dist = Vector3.Distance(cam.transform.position, halo.position);
                float baseSize = (bonus ? .75f : 1.35f) * 2.8f;
                float pulse = 1 + Mathf.Sin(t * 2.4f + phase) * .08f;
                halo.localScale = Vector3.one * Mathf.Max(baseSize, dist * .04f) * pulse / Mathf.Max(.01f, transform.localScale.x);
            }
        }
    }
}
