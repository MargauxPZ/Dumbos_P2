using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// Small, material-appropriate idle motion. One component, several gentle channels:
    /// bob (float), sway (tilt), breathe (inflatable squash and stretch), spin.
    /// Every instance gets its own phase so nothing moves in unison.
    /// </summary>
    public class DreamMotion : MonoBehaviour
    {
        [Tooltip("Vertical float amplitude (units) and period (seconds).")]
        public float bobAmplitude = 0, bobPeriod = 7;
        [Tooltip("Tilt amplitude in degrees and period.")]
        public float swayDegrees = 0, swayPeriod = 9;
        [Tooltip("Inflatable breathing: fractional squash and stretch, and period.")]
        public float breathe = 0, breathePeriod = 5;
        [Tooltip("Gummy bounce: hop height (units) and period. Squashes on landing like soft gel.")]
        public float bounceHeight = 0, bouncePeriod = 3;
        [Tooltip("Slow spin, degrees per second, around the local up axis.")]
        public float spinDegreesPerSecond = 0;
        [Tooltip("This object is a reflection under the water: vertical motion and tilt are mirrored.")]
        public bool mirrored;
        [Tooltip("Random phase seed; set by the builder for variety.")]
        public float phase;

        Vector3 basePosition, baseScale;
        float lastCycle;
        Quaternion baseRotation;

        void Awake()
        {
            basePosition = transform.localPosition;
            baseRotation = transform.localRotation;
            baseScale = transform.localScale;
        }

        void Update()
        {
            float t = Time.time + phase;
            var pos = basePosition;
            if (bobAmplitude != 0) pos.y += Mathf.Sin(t * Mathf.PI * 2 / bobPeriod) * bobAmplitude;
            float squash = 0;
            if (bounceHeight != 0)
            {
                // Hop with a pause on the ground; squash while in contact.
                float c = Mathf.Repeat(t / bouncePeriod, 1);
                if (c < lastCycle && !mirrored) DreamSoundscape.GummyLanding(transform.position, transform.lossyScale.y); // touched down
                lastCycle = c;
                float air = Mathf.InverseLerp(.25f, 1, c);
                pos.y += Mathf.Sin(air * Mathf.PI) * bounceHeight;
                squash = c < .25f ? Mathf.Sin(c / .25f * Mathf.PI) * .07f : 0;
            }
            if (mirrored) pos.y = basePosition.y - (pos.y - basePosition.y);
            transform.localPosition = pos;

            var rot = baseRotation;
            if (swayDegrees != 0)
            {
                float a = Mathf.Sin(t * Mathf.PI * 2 / swayPeriod) * swayDegrees;
                float b = Mathf.Sin(t * Mathf.PI * 2 / (swayPeriod * 1.37f) + 1.3f) * swayDegrees * .6f;
                rot = (mirrored ? Quaternion.Euler(-a, 0, -b) : Quaternion.Euler(a, 0, b)) * rot;
            }
            if (spinDegreesPerSecond != 0) rot = Quaternion.AngleAxis(t * spinDegreesPerSecond, transform.parent ? transform.parent.up : Vector3.up) * rot;
            transform.localRotation = rot;

            if (squash != 0) transform.localScale = new Vector3(baseScale.x * (1 + squash * .6f), baseScale.y * (1 - squash), baseScale.z * (1 + squash * .6f));
            else if (bounceHeight != 0) transform.localScale = baseScale;
            if (breathe != 0)
            {
                // Volume-preserving squash: taller means a little narrower.
                float s = Mathf.Sin(t * Mathf.PI * 2 / breathePeriod) * breathe;
                transform.localScale = new Vector3(baseScale.x * (1 - s * .5f), baseScale.y * (1 + s), baseScale.z * (1 - s * .5f));
            }
        }
    }
}
