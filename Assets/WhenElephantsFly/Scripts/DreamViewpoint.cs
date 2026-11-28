using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// A saved shot for review and portfolio stills.
    /// Cinematic: this transform is the camera (elephant hidden).
    /// Gameplay: the elephant is placed on the route at <see cref="routeDistance"/> and framed by
    /// the real gameplay camera rig, so the still shows what players actually see.
    /// </summary>
    public class DreamViewpoint : MonoBehaviour
    {
        public enum Kind { Cinematic, Gameplay }
        public Kind kind = Kind.Cinematic;
        [Range(10, 100)] public float fieldOfView = 45;
        [Tooltip("Gameplay shots: distance along the route where the elephant stands.")]
        public float routeDistance;
        [Tooltip("Gameplay shots: heading change from the route direction, degrees.")]
        public float headingOffset;
        [Tooltip("Gameplay shots: reveal look-up applied (0-1), as if inside a reveal zone.")]
        [Range(0, 1)] public float lookUp;
    }
}
