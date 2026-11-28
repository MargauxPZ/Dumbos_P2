using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// Powdered sugar falling like snow around the elephant as it nears the mountain (reference 06): the
    /// particle volume follows the camera, and the snowfall grows from nothing to full strength by place.
    /// From the ground it simply looks like snow; its source (the hands and the sieve) is revealed above.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class DreamSnowfall : MonoBehaviour
    {
        public Transform follow;          // the gameplay camera
        public Transform probe;           // the elephant
        public Vector3 centre;
        public float innerRadius = 14, outerRadius = 38;
        public float maxRate = 420;
        public float heightAbove = 22;

        ParticleSystem ps;

        void Start() { ps = GetComponent<ParticleSystem>(); }

        void LateUpdate()
        {
            if (!ps) return;
            var f = follow ? follow : Camera.main ? Camera.main.transform : null;
            if (f) transform.position = f.position + Vector3.up * heightAbove + f.forward * 10;
            var p = probe ? probe.position : transform.position;
            float d = new Vector2(p.x - centre.x, p.z - centre.z).magnitude;
            float w = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(innerRadius, outerRadius, d));
            var e = ps.emission;
            e.rateOverTime = maxRate * w;
        }
    }
}
