using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// A place with its own mood. Full strength inside <see cref="innerRadius"/>, fading to nothing
    /// at <see cref="outerRadius"/>. Zones overlap generously so regions melt into each other.
    /// The height range lets future altitude bands have their own light ("the higher, the stranger").
    /// </summary>
    [ExecuteAlways]
    public class LightingZone : MonoBehaviour
    {
        [Min(0)] public float innerRadius = 20;
        [Min(.1f)] public float outerRadius = 55;
        [Tooltip("Vertical extent of full strength, measured from this object (infinite when zero).")]
        [Min(0)] public float height = 0;
        [Min(.1f)] public float heightFalloff = 30;
        public DreamLook look;

        void OnEnable() { if (!SpatialLighting.Zones.Contains(this)) SpatialLighting.Zones.Add(this); }
        void OnDisable() { SpatialLighting.Zones.Remove(this); }

        public float Weight(Vector3 point)
        {
            var d = point - transform.position;
            float horizontal = new Vector2(d.x, d.z).magnitude;
            float w = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(innerRadius, outerRadius, horizontal));
            if (height > 0)
            {
                float above = Mathf.Max(0, Mathf.Abs(d.y) - height);
                w *= 1 - Mathf.SmoothStep(0, 1, above / heightFalloff);
            }
            return w;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = look.sunColor;
            Gizmos.DrawWireSphere(transform.position, innerRadius);
            Gizmos.color = new Color(look.sunColor.r, look.sunColor.g, look.sunColor.b, .3f);
            Gizmos.DrawWireSphere(transform.position, outerRadius);
        }
    }
}
