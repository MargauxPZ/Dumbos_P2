using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// A beignet hot-air balloon (reference 04) drifting on the dream's slow wind: every balloon turns round
    /// the world centre at the same angular speed (so they never meet), wanders a little in and out, bobs,
    /// sways, and keeps its jam-filled opening roughly towards the player. The basket swings a beat behind.
    /// Over the sugar mountain the balloon rises to stay clear of the slopes.
    /// The pose is a pure function of time, so the builder can place the balloon exactly as it starts.
    /// </summary>
    public class DreamBalloonDrift : MonoBehaviour
    {
        [Header("Orbit (set by the builder)")]
        public Vector3 centre;
        public float radius = 200, startAngle;
        [Tooltip("Height of the basket's bottom above sea level.")]
        public float basketHeight = 50;
        [Tooltip("World distance from this pivot down to the bottom of the basket.")]
        public float hangBelow = 20;
        [Tooltip("Degrees per second round the centre (all balloons share it).")]
        public float angularSpeed = -.2f;

        [Header("Life")]
        public float radialWander = 5, wanderPeriod = 70;
        public float bobAmplitude = 1.6f, bobPeriod = 22;
        public float facingSwing = 35, facingPeriod = 95, facingOffset;
        public float swayDegrees = .8f;
        public Transform basketRig;
        public float basketSwing = 1.3f, basketPeriod = 5.5f;
        public float phase;

        [Header("Keep clear of the sugar mountain")]
        public Vector3 mountainCentre;
        public float mountainRadius, mountainHeight, clearance = 30;

        void Update() => Apply(Time.time);

        public void Apply(float t)
        {
            const float Tau = Mathf.PI * 2;
            float a = (startAngle + angularSpeed * t) * Mathf.Deg2Rad;
            float r = radius + radialWander * Mathf.Sin(Tau * t / wanderPeriod + phase);
            var pos = centre + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r;

            float basket = basketHeight;
            if (mountainRadius > 0)
            {
                float d = new Vector2(pos.x - mountainCentre.x, pos.z - mountainCentre.z).magnitude;
                float ground = mountainCentre.y + mountainHeight * Mathf.Pow(1 - Mathf.Clamp01(d / mountainRadius), 1.55f);
                basket = SoftMax(basket, ground + clearance, 12);
            }
            pos.y = basket + hangBelow + bobAmplitude * Mathf.Sin(Tau * t / bobPeriod + phase * 1.7f);

            var toCentre = centre - pos;
            float yaw = Mathf.Atan2(toCentre.x, toCentre.z) * Mathf.Rad2Deg + facingOffset + facingSwing * Mathf.Sin(Tau * t / facingPeriod + phase);
            var rot = Quaternion.Euler(swayDegrees * Mathf.Sin(Tau * t / 13 + phase), yaw, swayDegrees * Mathf.Sin(Tau * t / 17 + phase * 1.3f));
            transform.SetPositionAndRotation(pos, rot);

            if (basketRig)
            {
                float lag = phase + .9f;   // the basket answers the envelope's sway a beat later
                basketRig.localRotation = Quaternion.Euler(
                    basketSwing * Mathf.Sin(Tau * t / basketPeriod + lag),
                    0,
                    basketSwing * .7f * Mathf.Sin(Tau * t / (basketPeriod * 1.13f) + lag * 2));
            }
        }

        static float SoftMax(float a, float b, float k)
        {
            float h = Mathf.Clamp01(.5f + .5f * (b - a) / k);
            return Mathf.Lerp(a, b, h) + k * h * (1 - h) * .5f;
        }
    }
}
