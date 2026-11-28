using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Feedback in the world rather than on the HUD: wind trails from the ear tips that strengthen with speed and
    /// lengthen while gliding, iridescent sparkles at take-off, and a soft puff of sugar dust on landing.
    /// </summary>
    [DefaultExecutionOrder(460)]
    public class FlightEffects : MonoBehaviour
    {
        public ElephantFlight flight;
        public EarWings ears;
        public Material trailMaterial, sparkleMaterial;
        [Tooltip("Speed (m/s) where the wind trails start to show, and where they are fully visible.")]
        public Vector2 trailSpeed = new Vector2(5, 14);

        TrailRenderer leftTrail, rightTrail;
        ParticleSystem sparkles, dust;
        bool subscribed;

        void Start()
        {
            if (!flight || !ears) return;
            leftTrail = Trail("Wind Trail L");
            rightTrail = Trail("Wind Trail R");
            sparkles = Burst("Take-off Sparkles", sparkleMaterial, 90, new Color(1f, .75f, .95f), new Color(.7f, .9f, 1f), 3.5f, 1.6f);
            dust = Burst("Landing Dust", sparkleMaterial, 50, new Color(1f, .98f, .95f), new Color(1f, .9f, .95f), 2.2f, 1.1f);
            flight.Event += OnEvent; subscribed = true;
        }

        void OnDestroy() { if (flight && subscribed) flight.Event -= OnEvent; }

        TrailRenderer Trail(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = trailMaterial;
            t.time = .7f; t.minVertexDistance = .3f;
            t.widthCurve = new AnimationCurve(new Keyframe(0, .35f), new Keyframe(1, 0));
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.receiveShadows = false;
            t.emitting = false;
            return t;
        }

        ParticleSystem Burst(string name, Material m, int count, Color a, Color b, float speed, float life)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = .5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(.12f, .32f);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = .15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count * 2;
            var emission = ps.emission; emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 1.2f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        void OnEvent(string kind, string detail)
        {
            var at = flight.transform.position + Vector3.up * 1.5f;
            if (kind == "takeoff" && sparkles) { sparkles.transform.position = at; sparkles.Play(); }
            if (kind == "landed" && dust) { dust.transform.position = flight.transform.position + Vector3.up * .2f; dust.Play(); }
        }

        void LateUpdate()
        {
            if (!flight || !ears || !leftTrail) return;
            float strength = Mathf.InverseLerp(trailSpeed.x, trailSpeed.y, flight.Speed) * (flight.Airborne ? 1 : 0);
            bool gliding = flight.State == FlightState.Gliding;
            foreach (var (t, tip) in new[] { (leftTrail, ears.LeftTip), (rightTrail, ears.RightTip) })
            {
                t.transform.position = tip;
                t.emitting = strength > .02f;
                t.time = gliding ? 1.4f : .7f;
                var c = new Color(1, 1, 1, .55f * strength);
                t.startColor = c; t.endColor = new Color(1, 1, 1, 0);
            }
        }
    }
}
