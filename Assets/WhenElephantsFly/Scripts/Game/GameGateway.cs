using UnityEngine;

namespace WhenElephantsFly.Game
{
    /// <summary>
    /// The entrance to the next world: a golden glass ring with a glowing veil and swirling light, plus a soft
    /// column of light visible from far away. Flying through it (or close to its centre) opens the next level.
    /// </summary>
    public class GameGateway : MonoBehaviour
    {
        public float radius = 9;
        public Vector3 forward = Vector3.forward;
        Transform ring, veil, column;
        ParticleSystem swirl;
        float bornAt;
        static Mesh torus, quad;

        public static GameGateway Create(Transform parent, Vector3 at, Vector3 forward, float radius, Color accent,
                                         Material ringMat, Material veilMat, Material columnMat, Material sparkleMat)
        {
            if (!torus) torus = GameFx.Torus(1, .07f, 96, 18);
            if (!quad) quad = GameFx.Quad();
            var go = new GameObject("Gateway");
            go.transform.SetParent(parent, false);
            forward.y = 0; if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward.normalized, Vector3.up));
            var g = go.AddComponent<GameGateway>();
            g.radius = radius; g.forward = forward.normalized; g.bornAt = Time.time;
            g.ring = GameFx.Visual("Ring", go.transform, torus, ringMat, true).transform;
            g.ring.localScale = Vector3.one * radius;
            if (veilMat)
            {
                g.veil = GameFx.Visual("Veil", go.transform, quad, veilMat).transform;
                g.veil.localScale = Vector3.one * radius * 2.1f;
            }
            if (columnMat)
            {
                g.column = GameFx.Visual("Light Column", go.transform, quad, columnMat).transform;
                g.column.localPosition = Vector3.up * 40;
                g.column.localScale = new Vector3(radius * 1.2f, 90, 1);
            }
            if (sparkleMat)
            {
                var ps = GameFx.Burst("Swirl", go.transform, sparkleMat, .45f, 1.2f, 2.4f, -.02f);
                var main = ps.main; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.startColor = accent;
                var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = radius; shape.radiusThickness = .1f;
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.orbitalZ = .6f;
                var em = ps.emission; em.rateOverTime = 26;
                ps.Play();
                g.swirl = ps;
            }
            return g;
        }

        /// <summary>True when the segment from a to b crosses the gateway's plane inside the ring (with a margin).</summary>
        public bool Crossed(Vector3 a, Vector3 b, float margin)
        {
            var c = transform.position;
            float da = Vector3.Dot(a - c, forward), db = Vector3.Dot(b - c, forward);
            if (da > 0 || db < 0) return Vector3.Distance(b, c) < radius * .6f;   // also counts hovering at its centre
            float k = da == db ? 0 : da / (da - db);
            var p = Vector3.Lerp(a, b, k);
            return Vector3.Distance(p, c) < radius + margin;
        }

        /// <summary>Stills in edit mode: fully grown now.</summary>
        public void ShowNow() { bornAt = Time.time - 10; Update(); }

        void Update()
        {
            float t = Time.time - bornAt;
            float appear = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 1.4f));
            transform.localScale = Vector3.one * appear;
            if (ring) ring.localRotation = Quaternion.Euler(0, 0, t * 12);
            var cam = Camera.main;
            if (column && cam)
            {
                var to = cam.transform.position - column.position; to.y = 0;
                if (to.sqrMagnitude > .01f) column.rotation = Quaternion.LookRotation(-to, Vector3.up);
            }
            if (veil) veil.localScale = Vector3.one * radius * 2.1f * (1 + Mathf.Sin(Time.time * 1.7f) * .04f);
        }
    }
}
