using UnityEngine;
using UnityEngine.InputSystem;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Simulated player for testing and playing without a camera or microphone. It produces the same signals as
    /// the body and voice trackers, including continuous arm angles, so the ears move exactly as they would live.
    /// Keyboard (Play mode):
    ///   Space (hold) flap · G (hold) glide, arms out · A / D tilt left / right · W / S lean forward / back
    ///   B (hold) open palms: brake · ↑ hum high (rise) · N hum the middle note (hold altitude) · ↓ hum low (descend, land)
    /// <see cref="Synth"/> builds the same intents from a script, for automated tests.
    /// </summary>
    public class SimulatedFlightInput : MonoBehaviour
    {
        [Min(.2f)] public float flapRate = 1.2f;
        [Tooltip("Arm stroke amplitude, degrees either side of the middle elevation.")]
        [Range(10, 80)] public float flapAmplitude = 55;
        [Range(40, 120)] public float flapMiddle = 85;
        [Range(.1f, 1)] public float tiltStrength = .8f;
        [Range(.1f, 1)] public float leanStrength = .7f;
        [Range(.2f, 1.2f)] public float humStrength = .8f;

        public bool BodyActive { get; private set; }
        public bool VoiceActive { get; private set; }
        public FlightIntent Current { get; private set; } = FlightIntent.Idle;

        float flapStart = -1, flapTime;
        int cycles;

        void Update()
        {
            var k = Keyboard.current;
            if (k == null) { BodyActive = VoiceActive = false; return; }
            bool flap = k.spaceKey.isPressed, glide = k.gKey.isPressed, brake = k.bKey.isPressed;
            float bank = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0);
            float lean = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0);
            float? pitch = k.upArrowKey.isPressed ? humStrength : k.downArrowKey.isPressed ? -humStrength : k.nKey.isPressed ? 0 : (float?)null;
            BodyActive = flap || glide || brake || bank != 0 || lean != 0;
            VoiceActive = pitch.HasValue;
            if (flap) { if (flapStart < 0) { flapStart = 0; flapTime = 0; } flapTime += Time.deltaTime; } else flapStart = -1;
            Current = Synth(flap ? flapTime : -1, flapRate, flapAmplitude, flapMiddle, glide, bank * tiltStrength, lean * leanStrength, brake, pitch);
        }

        /// <summary>
        /// An intent as the trackers would report it. flapTime: seconds since flapping began (negative = not flapping).
        /// pitch: normalised voice pitch (−1 low .. +1 high) or null for silence.
        /// </summary>
        public static FlightIntent Synth(float flapTime, float rate, float amplitude, float middle, bool glide, float bank, float lean, bool brake, float? pitch, float deadZone = .25f)
        {
            var i = FlightIntent.Idle;
            i.tracking = true;
            if (flapTime >= 0)
            {
                float phase = flapTime * rate * 2 * Mathf.PI;
                float e = middle + amplitude * Mathf.Cos(phase);                     // starts at the top of a stroke
                float elbow = 12 + 18 * Mathf.Max(0, Mathf.Sin(phase));               // elbows soften on the upstroke
                float wrist = -18 * Mathf.Sin(phase);                                 // the hand trails the stroke
                i.left = i.right = new ArmPose { elevation = e, elbow = elbow, wrist = wrist };
                i.flap = Mathf.Clamp01(Mathf.Min(flapTime / .8f, 1) * amplitude * 2 / 90f);
                i.flapRate = rate;
                i.flapCycles = Mathf.FloorToInt(flapTime * rate);
                i.flapBeats = i.flapCycles + 1;
                // Synth restarts at 1 for every new hold; the controller resets its count when flapBeats is 0 between holds.
                i.gesture = "flapping";
            }
            else if (glide) { i.left = i.right = new ArmPose { elevation = 90, elbow = 6, wrist = 0 }; i.glide = 1; i.gesture = "gliding"; }
            else if (brake) { i.left = i.right = new ArmPose { elevation = 45, elbow = 95, wrist = 45 }; i.brake = true; i.gesture = "palms: stop"; }
            if (bank != 0)
            {
                i.bank = Mathf.Clamp(bank, -1, 1);
                // Tilting lowers one shoulder: that arm drops a little, the other rises.
                i.left.elevation -= bank * -10; i.right.elevation -= bank * 10;
                if (i.gesture == "none") i.gesture = bank < 0 ? "tilt left" : "tilt right";
            }
            i.lean = Mathf.Clamp(lean, -1, 1);
            if (pitch.HasValue)
            {
                i.voice = true;
                i.pitch = pitch.Value;
                float a = Mathf.Abs(pitch.Value);
                i.vertical = a <= deadZone ? 0 : Mathf.Sign(pitch.Value) * Mathf.Clamp01((a - deadZone) / (1 - deadZone));
            }
            return i;
        }
    }
}
