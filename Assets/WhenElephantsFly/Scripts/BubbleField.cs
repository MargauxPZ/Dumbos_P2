using System.Collections.Generic;
using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// Iridescent bubbles that drift on a slow breeze, wobble, and occasionally pop and reappear
    /// elsewhere in the field. Bubbles are child objects created by the builder (so they show up in
    /// edit-mode screenshots); this script only animates them, using one shared material for instancing.
    /// </summary>
    public class BubbleField : MonoBehaviour
    {
        public Vector3 size = new Vector3(60, 24, 60);
        public float minHeight = 1.2f;
        public Vector3 breeze = new Vector3(.35f, .12f, .2f);
        [Tooltip("Average seconds between pops, per bubble.")]
        public float popInterval = 40;
        [Min(.05f)] public float popSeconds = .12f;
        [Min(.05f)] public float growSeconds = 1.6f;
        public int seed = 11;

        class Bubble { public Transform t; public float radius, phase, wobble, life, state; public Vector3 drift; }
        readonly List<Bubble> bubbles = new List<Bubble>();
        System.Random rng;

        void Start()
        {
            rng = new System.Random(seed);
            foreach (Transform child in transform)
            {
                bubbles.Add(new Bubble
                {
                    t = child,
                    radius = child.localScale.x,
                    phase = Rand() * 100,
                    wobble = .03f + Rand() * .04f,
                    life = popInterval * (.3f + Rand() * 1.4f),
                    state = 1,
                    drift = new Vector3(Rand() - .5f, Rand() * .6f, Rand() - .5f) * .5f
                });
            }
        }

        float Rand() => (float)rng.NextDouble();

        void Update()
        {
            float dt = Time.deltaTime, time = Time.time;
            foreach (var b in bubbles)
            {
                var p = b.t.localPosition;
                p += (breeze + b.drift + new Vector3(Mathf.Sin(time * .31f + b.phase), Mathf.Sin(time * .23f + b.phase * 1.7f) * .6f, Mathf.Cos(time * .27f + b.phase))) * dt * .6f;
                // Wrap inside the field so the population stays even.
                var half = size * .5f;
                if (p.x > half.x) p.x -= size.x; else if (p.x < -half.x) p.x += size.x;
                if (p.z > half.z) p.z -= size.z; else if (p.z < -half.z) p.z += size.z;
                if (p.y > size.y) p.y = minHeight; else if (p.y < minHeight) p.y = minHeight;
                b.t.localPosition = p;

                b.life -= dt;
                if (b.life <= 0 && b.state >= 1) { b.state = .999f; DreamSoundscape.BubblePop(b.t.position); } // start popping
                if (b.state < 1 && b.state > 0)
                {
                    b.state -= dt / popSeconds;
                    if (b.state <= 0)
                    {
                        // Reappear somewhere else and grow back.
                        b.t.localPosition = new Vector3((Rand() - .5f) * size.x, minHeight + Rand() * (size.y - minHeight), (Rand() - .5f) * size.z);
                        b.state = -growSeconds;
                        b.life = popInterval * (.5f + Rand());
                    }
                }
                else if (b.state < 0) { b.state = Mathf.Min(1, b.state + dt); if (b.state >= 0) b.state = 1; }

                float scale = b.state >= 1 ? 1 : b.state > 0 ? 1 + (1 - b.state) * .35f : Mathf.SmoothStep(0, 1, 1 + b.state / growSeconds);
                float w = Mathf.Sin(time * 2.1f + b.phase) * b.wobble;
                var s = b.radius * scale;
                b.t.localScale = new Vector3(s * (1 + w), s * (1 - w), s * (1 + w * .5f));
                if (b.state > 0 && b.state < 1 && b.t.gameObject.activeSelf && b.state < .05f) b.t.gameObject.SetActive(false);
                else if (!b.t.gameObject.activeSelf && b.state < 0) b.t.gameObject.SetActive(true);
            }
        }
    }
}
