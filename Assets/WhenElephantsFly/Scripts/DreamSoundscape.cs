using System.Collections.Generic;
using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// Music and ambience that follow the place, like the light. Each layer is tied to a LightingZone
    /// (or plays everywhere); its volume follows that zone's weight at the elephant's position.
    /// All music layers share tempo, key and loop length and start on the same audio clock tick, so any
    /// mix stays in time. One-shot effects (bubble pops, gummy landings) play in 3D from a small pool.
    /// M mutes or unmutes the music during play.
    /// </summary>
    public class DreamSoundscape : MonoBehaviour
    {
        [System.Serializable]
        public class Layer
        {
            public string name;
            public AudioClip clip;
            [Tooltip("Plays where this zone is strong. Empty = everywhere.")]
            public LightingZone zone;
            [Range(0, 1)] public float volume = .5f;
            public bool music = true;
            [HideInInspector] public AudioSource source;
            [HideInInspector] public float current;
        }

        public Transform probe;
        public List<Layer> layers = new List<Layer>();
        [Range(0, 1)] public float musicVolume = .8f;
        [Range(0, 1)] public float ambienceVolume = .8f;
        [Range(0, 1)] public float effectsVolume = .7f;
        [Tooltip("Seconds for layers to fade when crossing between places.")]
        public float fadeTime = 2.5f;
        public AudioClip[] bubblePops;
        public AudioClip[] gummyLandings;
        [Tooltip("Effects further than this from the listener are skipped.")]
        public float effectRange = 40;

        static DreamSoundscape active;
        /// <summary>Effects volume for other systems' one-shots (1 when there is no soundscape).</summary>
        public static float EffectsVolume => active ? active.effectsVolume : 1;
        readonly List<AudioSource> pool = new List<AudioSource>();
        int next;
        bool musicMuted;
        Transform listener;

        void OnEnable() { active = this; }
        void OnDisable() { if (active == this) active = null; }

        void Start()
        {
            var listenerComponent = FindAnyObjectByType<AudioListener>();
            listener = listenerComponent ? listenerComponent.transform : Camera.main ? Camera.main.transform : transform;
            double startAt = AudioSettings.dspTime + .25;
            foreach (var layer in layers)
            {
                if (!layer.clip) continue;
                var s = gameObject.AddComponent<AudioSource>();
                s.clip = layer.clip;
                s.loop = true;
                s.playOnAwake = false;
                s.spatialBlend = 0;
                s.volume = 0;
                s.priority = layer.music ? 32 : 64;
                s.PlayScheduled(startAt);                 // shared clock: music layers stay in sync
                layer.source = s;
            }
            for (int i = 0; i < 8; i++)
            {
                var go = new GameObject("Effect Voice " + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.minDistance = 4;
                s.maxDistance = effectRange * 1.5f;
                s.dopplerLevel = 0;
                pool.Add(s);
            }
        }

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame) musicMuted = !musicMuted;
            var point = probe ? probe.position : transform.position;
            float blend = 1 - Mathf.Exp(-Time.deltaTime * 3 / Mathf.Max(.05f, fadeTime));
            foreach (var layer in layers)
            {
                if (!layer.source) continue;
                float weight = layer.zone ? layer.zone.Weight(point) : 1;
                float bus = layer.music ? (musicMuted ? 0 : musicVolume) : ambienceVolume;
                layer.current = Mathf.Lerp(layer.current, layer.volume * weight * bus, blend);
                layer.source.volume = layer.current;
            }
        }

        /// <summary>Plays a random clip from the set at a world position (no-op without a soundscape).</summary>
        public static void PlayAt(AudioClip[] clips, Vector3 position, float volume = 1, float pitchJitter = .08f)
        {
            var s = active;
            if (!s || clips == null || clips.Length == 0 || s.pool.Count == 0) return;
            if (s.listener && (s.listener.position - position).sqrMagnitude > s.effectRange * s.effectRange) return;
            var voice = s.pool[s.next = (s.next + 1) % s.pool.Count];
            voice.transform.position = position;
            voice.pitch = 1 + Random.Range(-pitchJitter, pitchJitter);
            voice.PlayOneShot(clips[Random.Range(0, clips.Length)], volume * s.effectsVolume);
        }

        public static void BubblePop(Vector3 position) { if (active) PlayAt(active.bubblePops, position, .8f, .15f); }
        public static void GummyLanding(Vector3 position, float size) { if (active) PlayAt(active.gummyLandings, position, Mathf.Clamp01(.25f + size * .08f), .1f); }
    }
}
