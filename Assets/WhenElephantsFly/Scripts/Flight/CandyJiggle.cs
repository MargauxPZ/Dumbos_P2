using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Gummy elasticity on the candy elephant's model: a soft squash-and-stretch spring kicked by take-off,
    /// touchdown and each ear stroke, plus a faint breathing swell in the air. Visual only (no physics or collider
    /// change); amplitude is capped so the character never looks unstable.
    /// </summary>
    [DefaultExecutionOrder(650)]   // after ElephantFlight has posed the elephant
    public class CandyJiggle : MonoBehaviour
    {
        public ElephantFlight flight;
        [Range(0, .2f)] public float maxSquash = .08f;
        [Range(.5f, 8)] public float frequency = 3.2f;
        [Range(.05f, 1)] public float damping = .32f;
        [Range(0, 2)] public float takeoffKick = .9f, landingKick = 1.3f, strokeKick = .12f;

        float squash, velocity, lastRaise, time;
        Vector3 baseScale;
        bool ready, subscribed;

        public float Squash => squash;

        void OnEnable() { ready = false; }

        void Init()
        {
            baseScale = transform.localScale;
            ready = true;
            if (flight && !subscribed) { flight.Event += OnFlight; subscribed = true; }
        }

        void OnDisable()
        {
            if (flight && subscribed) { flight.Event -= OnFlight; subscribed = false; }
            if (ready) transform.localScale = baseScale;
        }

        void OnFlight(string kind, string detail)
        {
            if (kind == "takeoff") velocity -= takeoffKick;     // squashes, then stretches up as it leaves the ground
            if (kind == "landed") velocity -= landingKick;      // a soft gummy splat
        }

        void LateUpdate() { if (Application.isPlaying) Step(Time.deltaTime); }

        public void Step(float dt)
        {
            if (!ready) Init();
            if (dt <= 0) return;
            time += dt;
            // Each downstroke of the ears gives a tiny pulse.
            if (flight && flight.ears)
            {
                float raise = flight.ears.RootRaiseVelocity;
                if (lastRaise > 20 && raise <= 20) velocity -= strokeKick;
                lastRaise = raise;
            }
            float w = 2 * Mathf.PI * frequency;
            velocity += (-squash * w * w - velocity * 2 * damping * w) * dt;
            squash = Mathf.Clamp(squash + velocity * dt, -maxSquash, maxSquash);
            float breathe = flight && flight.Airborne ? Mathf.Sin(time * 2.1f) * .008f : 0;
            float s = squash + breathe;
            // Volume-preserving-ish: shorter and wider when squashed, taller and narrower when stretched.
            transform.localScale = Vector3.Scale(baseScale, new Vector3(1 - s * .5f, 1 + s, 1 - s * .5f));
        }
    }
}
