using System.Collections.Generic;
using UnityEngine;

namespace WhenElephantsFly
{
    /// <summary>
    /// A soft spherical area that invites the gameplay camera to look up (or toward a point).
    /// The camera only blends toward it gently; it never takes steering away from the player.
    /// </summary>
    public class RevealZone : MonoBehaviour
    {
        public static readonly List<RevealZone> All = new List<RevealZone>();

        [Min(.1f)] public float innerRadius = 10;
        [Min(.1f)] public float outerRadius = 22;
        [Tooltip("Extra upward camera pitch at full strength, in degrees.")]
        [Range(0, 40)] public float lookUpDegrees = 14;
        [Tooltip("Optional point of interest. If set, the camera also eases its aim height toward it.")]
        public Transform focus;
        [Range(0, 1)] public float focusWeight = .35f;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public float Weight(Vector3 point)
        {
            float d = Vector3.Distance(point, transform.position);
            return 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(innerRadius, outerRadius, d));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1, .6f, .9f, .9f);
            Gizmos.DrawWireSphere(transform.position, innerRadius);
            Gizmos.color = new Color(1, .6f, .9f, .3f);
            Gizmos.DrawWireSphere(transform.position, outerRadius);
        }
    }
}
