using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// One arm of the player, expressed as angles (degrees), already normalised to the player's body:
    /// elevation 0 = arm hanging at the side, 90 = horizontal, 180 = straight up;
    /// elbow 0 = straight arm, 90 = right angle; wrist = forearm elevation relative to the upper arm
    /// (positive = hand higher than the straight continuation of the upper arm).
    /// Maps onto the ear: shoulder → ear root, elbow → middle of the ear, wrist → ear tip.
    /// </summary>
    [System.Serializable]
    public struct ArmPose
    {
        public float elevation, elbow, wrist;
        public static ArmPose Down => new ArmPose { elevation = 5, elbow = 5, wrist = 0 };
        public static ArmPose Lerp(ArmPose a, ArmPose b, float t) => new ArmPose
        {
            elevation = Mathf.Lerp(a.elevation, b.elevation, t),
            elbow = Mathf.Lerp(a.elbow, b.elbow, t),
            wrist = Mathf.Lerp(a.wrist, b.wrist, t),
        };
    }

    /// <summary>
    /// Everything the flight controller and the ears need from the player for one frame, already filtered.
    /// Channels are kept separate on purpose: arms → ears and propulsion, shoulder tilt → steering,
    /// torso lean → speed, open palms → braking, voice pitch → vertical movement.
    /// </summary>
    [System.Serializable]
    public struct FlightIntent
    {
        [Tooltip("Body tracking is present and confident this frame.")]
        public bool tracking;
        public ArmPose left, right;
        [Tooltip("0..1 flapping effort (amplitude × recency of repeated, synchronised arm strokes).")]
        public float flap;
        [Tooltip("Flap cycles per second (0 when not flapping).")]
        public float flapRate;
        [Tooltip("Number of complete flap cycles detected since flapping began (used for take-off).")]
        public int flapCycles;
        [Tooltip("Running count of recognised flap strokes (top of a synchronised stroke). Each change plays one full ear flap.")]
        public int flapBeats;
        [Tooltip("0..1: both arms held out horizontally and still (airplane pose).")]
        public float glide;
        [Tooltip("-1 (lean/turn left) .. +1 (right), after dead zone.")]
        public float bank;
        [Tooltip("-1 (lean back: slow down) .. +1 (lean forward: accelerate), after dead zone.")]
        public float lean;
        [Tooltip("Open palms 'stop' gesture, confirmed (held long enough).")]
        public bool brake;
        [Tooltip("A reliable vocal pitch is present (or within the breathing grace period).")]
        public bool voice;
        [Tooltip("Pitch relative to the player's calibrated range: -1 low note, 0 middle note, +1 high note.")]
        public float pitch;
        [Tooltip("-1 descend .. +1 ascend, after the neutral dead zone (0 = hold altitude).")]
        public float vertical;
        [Tooltip("Short description of the current gesture for feedback and logs.")]
        public string gesture;

        public static FlightIntent Idle => new FlightIntent { left = ArmPose.Down, right = ArmPose.Down, gesture = "none" };
    }

    public enum FlightState { Grounded, Preparing, TakingOff, Flying, Gliding, Hovering, Landing }
}
