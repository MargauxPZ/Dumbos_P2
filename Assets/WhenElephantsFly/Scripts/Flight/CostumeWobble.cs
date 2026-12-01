using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Cartoon follow-through for a costume piece (the circus hat, the ruffled collar): the piece pivots about its
    /// base and lags behind the head's movement on a soft spring, with a faint idle sway. Visual only.
    /// </summary>
    [DefaultExecutionOrder(660)]   // after CandyJiggle
    public class CostumeWobble : MonoBehaviour
    {
        [Range(.5f, 10)] public float frequency = 3f;
        [Range(.05f, 1)] public float damping = .22f;
        [Tooltip("Lean per m/s² of head acceleration, degrees.")]
        [Range(0, 5)] public float lean = 1.4f;
        [Range(0, 45)] public float maxAngle = 22;
        [Tooltip("Gentle idle sway, degrees.")]
        [Range(0, 10)] public float idleSway = 3;

        Quaternion rest;
        Vector3 lastPos, lastVel;
        Vector2 angle, spin;
        float time;
        bool ready;

        void OnEnable() { ready = false; }
        void OnDisable() { if (ready) transform.localRotation = rest; }
        void LateUpdate() { if (Application.isPlaying) Step(Time.deltaTime); }

        public void Step(float dt)
        {
            if (!ready) { rest = transform.localRotation; lastPos = transform.position; lastVel = Vector3.zero; ready = true; return; }
            if (dt <= 0) return;
            time += dt;
            var vel = (transform.position - lastPos) / dt;
            var acc = Vector3.ClampMagnitude((vel - lastVel) / dt, 40);
            lastPos = transform.position; lastVel = vel;
            var parentRot = transform.parent ? transform.parent.rotation : Quaternion.identity;
            var a = Quaternion.Inverse(parentRot * rest) * acc;
            // The tip lags: pushed forward, it leans back; pushed right, it leans left.
            var drive = new Vector2(-a.z, a.x) * lean;
            float w = 2 * Mathf.PI * frequency;
            spin += (w * w * (drive - angle) - spin * 2 * damping * w) * dt;
            angle = Vector2.ClampMagnitude(angle + spin * dt, maxAngle);
            float sway = Mathf.Sin(time * 1.7f) * idleSway;
            transform.localRotation = rest * Quaternion.Euler(angle.x + Mathf.Sin(time * 1.1f + 1) * idleSway * .5f, 0, angle.y + sway);
        }
    }
}
