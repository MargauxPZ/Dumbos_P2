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
        static Mesh starMesh, quadMesh, pearlMesh;

        public bool Collected => collectedAt >= 0;
        public Vector3 Position => basePosition;

        public static GameCollectible Create(Transform parent, int level, int index, bool bonus, GameSpot spot,
                                             Material coreMat, Material pearlMat, Material haloMat, Material sparkleMat)
        {
            if (!starMesh) starMesh = GameFx.Star();
            if (!quadMesh) quadMesh = GameFx.Quad();
            if (!pearlMesh) { var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere); pearlMesh = tmp.GetComponent<MeshFilter>().sharedMesh; DestroyNow(tmp); }
            var go = new GameObject($"{(bonus ? "Bonus" : "Star")} L{level + 1}-{index + 1}");
            go.transform.SetParent(parent, false);
            go.transform.position = spot.position;
            var c = go.AddComponent<GameCollectible>();
            c.level = level; c.index = index; c.bonus = bonus; c.spot = spot;
            c.basePosition = spot.position;
            c.phase = (index * 1.37f + level * .71f) % 6.28f;
            c.bornAt = Time.time;
            float size = bonus ? .75f : 1.35f;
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
        public void ShowNow() { bornAt = -100; Update(); }

        public void Collect() { if (!Collected) collectedAt = Time.time; if (sparkles) sparkles.Stop(); }

        void Update()
        {
            float t = Application.isPlaying ? Time.time : (float)UnityEditorTime();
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
