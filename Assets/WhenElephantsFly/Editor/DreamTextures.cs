using System.IO;
using UnityEditor;
using UnityEngine;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>Procedural texture generation for the dream world (saved as PNG assets).</summary>
    public static class DreamTextures
    {
        public const string Folder = "Assets/WhenElephantsFly/Textures";

        /// <summary>
        /// Quilted inflatable checker: each cell is a soft pillow with a pinched seam, like the
        /// welded vinyl panels in reference 01. Writes albedo and a matching normal map.
        /// </summary>
        public static (Texture2D albedo, Texture2D normal) QuiltedChecker(string name, Color a, Color b, int cells = 8, int size = 1024, float puff = 1f)
        {
            var albedoPath = $"{Folder}/{name}_Albedo.png";
            var normalPath = $"{Folder}/{name}_Normal.png";
            var height = new float[size * size];
            var albedo = new Color[size * size];
            float cell = size / (float)cells;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = x / cell, cy = y / cell;
                int ix = Mathf.FloorToInt(cx), iy = Mathf.FloorToInt(cy);
                float fx = (cx - ix) * 2 - 1, fy = (cy - iy) * 2 - 1;
                // Pillow: high in the middle, rounded, falling into a narrow seam.
                float px = 1 - fx * fx, py = 1 - fy * fy;
                float pillow = Mathf.Pow(Mathf.Clamp01(px * py), .45f);
                float seam = Mathf.SmoothStep(0, 1, Mathf.Min(Mathf.Abs(fx) > .93f ? (1 - Mathf.Abs(fx)) / .07f : 1, Mathf.Abs(fy) > .93f ? (1 - Mathf.Abs(fy)) / .07f : 1));
                height[y * size + x] = pillow * seam;
                var c = ((ix + iy) & 1) == 0 ? a : b;
                // Seams sit slightly in shadow; pillow tops a touch lighter (baked micro-occlusion).
                float shade = Mathf.Lerp(.78f, 1.04f, Mathf.Pow(pillow * seam, .5f));
                albedo[y * size + x] = new Color(c.r * shade, c.g * shade, c.b * shade, 1);
            }
            var albedoTex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            albedoTex.SetPixels(albedo);
            albedoTex.Apply();
            WritePng(albedoTex, albedoPath);
            WritePng(NormalFromHeight(height, size, 5f * puff), normalPath);
            Object.DestroyImmediate(albedoTex);
            return (Import(albedoPath, false), Import(normalPath, true));
        }

        /// <summary>Soft lengthwise seams and fine vinyl grain for plain inflatables (normal map only).</summary>
        public static Texture2D VinylSeams(string name, int seams = 6, int size = 1024, float strength = 3f)
        {
            var path = $"{Folder}/{name}_Normal.png";
            var height = new float[size * size];
            var rng = new System.Random(7);
            var grain = new float[size * size];
            for (int i = 0; i < grain.Length; i++) grain[i] = (float)rng.NextDouble();
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = y / (float)size * seams;
                float f = v - Mathf.Floor(v);
                float seam = Mathf.SmoothStep(0, 1, Mathf.Min(f, 1 - f) / .06f);
                float g = Blur(grain, size, x, y) * .015f;
                height[y * size + x] = seam * .6f + g;
            }
            WritePng(NormalFromHeight(height, size, strength), path);
            return Import(path, true);
        }

        /// <summary>Scattered round dots (the speckled translucent ball in reference 01).</summary>
        public static Texture2D Dots(string name, Color background, Color dot, int count = 90, int size = 1024, int seed = 3)
        {
            var path = $"{Folder}/{name}_Albedo.png";
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = background;
            var rng = new System.Random(seed);
            for (int n = 0; n < count; n++)
            {
                float cx = (float)rng.NextDouble() * size, cy = (float)rng.NextDouble() * size;
                float r = size * (.008f + (float)rng.NextDouble() * .012f);
                for (int y = (int)(cy - r - 2); y <= cy + r + 2; y++)
                for (int x = (int)(cx - r * 1.6f - 2); x <= cx + r * 1.6f + 2; x++)
                {
                    int wx = (x % size + size) % size, wy = (y % size + size) % size;
                    // Dots are slightly stretched horizontally to stay round on the sphere's equator.
                    float d = Mathf.Sqrt(Mathf.Pow((x - cx) / 1.6f, 2) + Mathf.Pow(y - cy, 2));
                    float t = Mathf.Clamp01(r - d + .5f);
                    px[wy * size + wx] = Color.Lerp(px[wy * size + wx], dot, t);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            WritePng(tex, path);
            Object.DestroyImmediate(tex);
            return Import(path, false);
        }

        /// <summary>Iridescent liquid gradient for the glass river (cobalt → cyan → lilac → pink).</summary>
        public static Texture2D LiquidGradient(string name, int width = 512, int height = 64)
        {
            var path = $"{Folder}/{name}_Albedo.png";
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            var stops = new[] { new Color(.06f, .22f, .98f), new Color(.02f, .78f, .86f), new Color(.55f, .95f, .15f), new Color(1f, .82f, .10f), new Color(.10f, .40f, 1f) };   // cobalt, turquoise, acid, lemon
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float across = Mathf.Abs(y / (float)(height - 1) * 2 - 1);
                float t = (x / (float)width + across * .35f) * (stops.Length - 1) % (stops.Length - 1);
                int i = Mathf.FloorToInt(t);
                var c = Color.Lerp(stops[i], stops[Mathf.Min(i + 1, stops.Length - 1)], Mathf.SmoothStep(0, 1, t - i));
                c = Color.Lerp(c, Color.white, Mathf.Pow(across, 6) * .45f);
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            WritePng(tex, path);
            Object.DestroyImmediate(tex);
            return Import(path, false);
        }

        static float Blur(float[] src, int size, int x, int y)
        {
            float s = 0;
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                s += src[((y + dy + size) % size) * size + (x + dx + size) % size];
            return s / 25f;
        }

        static Texture2D NormalFromHeight(float[] h, int size, float strength)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float l = h[y * size + (x - 1 + size) % size], r = h[y * size + (x + 1) % size];
                float d = h[((y - 1 + size) % size) * size + x], u = h[((y + 1) % size) * size + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1).normalized;
                px[y * size + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static void WritePng(Texture2D tex, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }

        static Texture2D Import(string path, bool normal)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 8;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
