using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Combines the input sources into one <see cref="FlightIntent"/> per frame.
    /// Body channels come from live tracking when it is fresh, otherwise from the keyboard simulator;
    /// the vertical channel comes from the live voice when it is valid, otherwise from the keyboard's hum keys.
    /// Each source is labelled so feedback, logs and the research data always say which one was used.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class FlightInputHub : MonoBehaviour
    {
        public enum Mode { Auto, LiveOnly, KeyboardOnly }
        public Mode mode = Mode.Auto;
        public BodyFlightTracker body;
        public VoicePitchTracker voice;
        public SimulatedFlightInput keyboard;
        [Tooltip("Voice flight: the arms no longer flap; a pitch above the dead zone (right side of the meter) flaps the ears, faster the higher it goes. Toggled in the Shift+Tab window.")]
        public bool voiceFlap;
        [Tooltip("Flap rate (strokes per second) at the dead-zone edge and at the top of the range, in voice flight.")]
        public Vector2 voiceFlapRate = new Vector2(.9f, 1.6f);

        const string VoiceFlapPref = "flight.voiceflap";
        float voicePhase; int voiceBeats;

        public bool VoiceFlap
        {
            get => voiceFlap;
            set { voiceFlap = value; PlayerPrefs.SetInt(VoiceFlapPref, value ? 1 : 0); }
        }

        void Awake() => voiceFlap = PlayerPrefs.GetInt(VoiceFlapPref, voiceFlap ? 1 : 0) == 1;

        public FlightIntent Current { get; private set; } = FlightIntent.Idle;
        public string BodySource { get; private set; } = "none";
        public string VoiceSource { get; private set; } = "none";
        /// <summary>Tests and scripted demos: when set, replaces all live and keyboard input.</summary>
        [System.NonSerialized] public System.Func<FlightIntent> scripted;

        void Update() => Current = Compose();

        public FlightIntent Compose()
        {
            if (scripted != null) { BodySource = VoiceSource = "scripted"; return scripted(); }
            var i = FlightIntent.Idle;
            bool live = mode != Mode.KeyboardOnly && body && body.Fresh;
            bool keys = mode != Mode.LiveOnly && keyboard && keyboard.BodyActive;
            if (live && !keys)
            {
                i.tracking = true;
                i.left = body.Left; i.right = body.Right;
                i.flap = body.Flap; i.flapRate = body.FlapRate; i.flapCycles = body.FlapCycles; i.flapBeats = body.FlapBeats;
                i.glide = body.Glide; i.bank = body.BankValue; i.lean = body.LeanValue; i.brake = body.Brake;
                i.gesture = body.Gesture;
                BodySource = "camera";
            }
            else if (keyboard && mode != Mode.LiveOnly)
            {
                var k = keyboard.Current;
                i = k;
                i.voice = false; i.pitch = 0; i.vertical = 0;
                i.tracking = keys;
                BodySource = keys ? "keyboard" : "none";
            }
            else BodySource = "none";

            bool liveVoice = mode != Mode.KeyboardOnly && voice && voice.Valid;
            bool keyVoice = mode != Mode.LiveOnly && keyboard && keyboard.VoiceActive;
            if (keyVoice)
            {
                var k = keyboard.Current;
                i.voice = true; i.pitch = k.pitch; i.vertical = k.vertical;
                VoiceSource = "keyboard";
            }
            else if (liveVoice)
            {
                i.voice = true; i.pitch = voice.Normalized; i.vertical = voice.Vertical;
                VoiceSource = voice.InGrace ? "voice (breath)" : "voice";
            }
            else VoiceSource = "none";
            if (voiceFlap) FlapFromVoice(ref i, Time.deltaTime);
            return i;
        }

        /// <summary>Voice flight: replaces the arm flap with strokes driven by a high pitch; otherwise the ears glide.</summary>
        void FlapFromVoice(ref FlightIntent i, float dt)
        {
            float drive = i.voice ? Mathf.Clamp01(i.vertical) : 0;
            if (drive <= 0)
            {
                i.flap = 0; i.flapRate = 0; i.flapCycles = 0; i.flapBeats = 0;
                i.glide = Mathf.Max(i.glide, 1);
                voicePhase = 0; voiceBeats = 0;
                return;
            }
            float rate = Mathf.Lerp(voiceFlapRate.x, voiceFlapRate.y, drive);
            if (voiceBeats == 0) voiceBeats = 1;                     // first stroke starts at once
            voicePhase += rate * dt;
            while (voicePhase >= 1) { voicePhase -= 1; voiceBeats++; }
            i.flap = Mathf.Lerp(.5f, 1, drive);
            i.flapRate = rate;
            i.flapCycles = voiceBeats;
            i.flapBeats = voiceBeats;
            i.glide = 0;
            i.gesture = "voice flap";
        }
    }
}
