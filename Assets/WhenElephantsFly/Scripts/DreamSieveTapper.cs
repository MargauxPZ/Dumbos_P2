using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// The giant hands at work (reference 06): one hand taps the sieve's rim at a gentle rhythm; each tap
    /// jiggles the sieve and releases a puff of powdered sugar, while a fine stream keeps falling between taps.
    /// </summary>
    public class DreamSieveTapper : MonoBehaviour
    {
        public Transform tappingHand;
        public Transform sieve;
        public Transform holdingHand;
        public ParticleSystem stream;
        public ParticleSystem puff;
        [Min(.3f)] public float period = 1.7f;
        public float tapDegrees = 9;
        public float shakeDegrees = 1.4f;
        public float baseRate = 160, tapBurst = 260;

        Quaternion handRest, sieveRest, holdRest;
        Vector3 sievePos;
        float lastPhase;

        void Start()
        {
            if (tappingHand) handRest = tappingHand.localRotation;
            if (sieve) { sieveRest = sieve.localRotation; sievePos = sieve.localPosition; }
            if (holdingHand) holdRest = holdingHand.localRotation;
        }

        void Update()
        {
            float phase = Mathf.Repeat(Time.time / period, 1);
            // Tap: quick drop (first 18%), slower lift; the sieve answers with a decaying jiggle.
            float tap = phase < .18f ? Mathf.Sin(phase / .18f * Mathf.PI * .5f) : Mathf.Exp(-(phase - .18f) * 7);
            if (tappingHand) tappingHand.localRotation = handRest * Quaternion.Euler(tap * tapDegrees, 0, 0);
            float since = phase < .14f ? 1 : (phase - .14f) * period;
            float jiggle = phase < .14f ? 0 : Mathf.Sin(since * 26) * Mathf.Exp(-since * 5);
            if (sieve)
            {
                sieve.localRotation = sieveRest * Quaternion.Euler(jiggle * shakeDegrees, 0, jiggle * shakeDegrees * .6f);
                sieve.localPosition = sievePos + Vector3.down * Mathf.Max(0, jiggle) * .004f;
            }
            if (holdingHand) holdingHand.localRotation = holdRest * Quaternion.Euler(jiggle * shakeDegrees * .5f, 0, 0);
            if (stream)
            {
                var e = stream.emission;
                e.rateOverTime = baseRate + tapBurst * Mathf.Max(0, jiggle);
            }
            if (phase >= .14f && lastPhase < .14f && puff) puff.Emit(3);
            lastPhase = phase;
        }
    }
}
