using UnityEngine;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// The flyable world's floor, baked by the builder: a square height grid around the world centre covering
    /// the mattress ground, Paris street, beach, sugar mountain, lagoon and sea, with a "landable" flag per cell
    /// (water and steep slopes are not). Props with colliders (hills, rings, buildings, balloons) are found by
    /// physics at run time and can be landed on when their surface is flat enough.
    /// Heights are packed as 16 bits per cell (centimetre steps); the lowest bit is the landable flag.
    /// </summary>
    public class FlightTerrain : ScriptableObject
    {
        public Vector3 origin;          // world position of cell (0, 0)
        public float cellSize = 2;
        public int size;                // cells per side
        public float baseHeight = -40;  // height of value 0
        [HideInInspector] public byte[] data;

        const float Step = .01f;

        public void Allocate(Vector3 centre, float radius, float cell)
        {
            cellSize = cell;
            size = Mathf.CeilToInt(radius * 2 / cell) + 1;
            origin = new Vector3(centre.x - radius, 0, centre.z - radius);
            data = new byte[size * size * 2];
        }

        public void Set(int x, int z, float height, bool landable)
        {
            int v = Mathf.Clamp(Mathf.RoundToInt((height - baseHeight) / Step), 0, 65535);
            v = (v & ~1) | (landable ? 1 : 0);
            int i = (z * size + x) * 2;
            data[i] = (byte)(v & 255); data[i + 1] = (byte)(v >> 8);
        }

        int Raw(int x, int z)
        {
            x = Mathf.Clamp(x, 0, size - 1); z = Mathf.Clamp(z, 0, size - 1);
            int i = (z * size + x) * 2;
            return data[i] | (data[i + 1] << 8);
        }

        public bool Covers(Vector3 p) => data != null && data.Length > 0 &&
            p.x >= origin.x && p.z >= origin.z && p.x <= origin.x + (size - 1) * cellSize && p.z <= origin.z + (size - 1) * cellSize;

        /// <summary>Floor height (bilinear) and whether the nearest cell is landable.</summary>
        public float Height(Vector3 p, out bool landable)
        {
            landable = false;
            if (data == null || data.Length == 0) return 0;
            float fx = (p.x - origin.x) / cellSize, fz = (p.z - origin.z) / cellSize;
            int x0 = Mathf.FloorToInt(fx), z0 = Mathf.FloorToInt(fz);
            float tx = fx - x0, tz = fz - z0;
            int a = Raw(x0, z0), b = Raw(x0 + 1, z0), c = Raw(x0, z0 + 1), d = Raw(x0 + 1, z0 + 1);
            int nearest = tx < .5f ? (tz < .5f ? a : c) : (tz < .5f ? b : d);
            landable = (nearest & 1) == 1;
            float h(int v) => baseHeight + (v & ~1) * Step;
            return Mathf.Lerp(Mathf.Lerp(h(a), h(b), tx), Mathf.Lerp(h(c), h(d), tx), tz);
        }
    }
}
