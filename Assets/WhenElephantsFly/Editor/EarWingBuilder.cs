using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using WhenElephantsFly.Flight;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Turns the dream elephant's ears into its wings (this scene only; Assets/Elephant is never modified):
    ///  1. a copy of the elephant mesh without the original ear flaps;
    ///  2. per ear, a chain of bones parented to the head bone at the original ear root;
    ///  3. per ear, a long skinned membrane: rounded planform, elliptical (rounded-edge) cross-section,
    ///     a slight cup, grey skin outside (the model's own ear texture) and a soft pink, veined inside;
    ///  4. an <see cref="EarWings"/> component that poses the chains procedurally.
    /// Bind pose: ear extended horizontally, outward from the head; chord along the body; pink side down.
    /// </summary>
    public static class EarWingBuilder
    {
        [Tooltip("Length of each ear from root to tip, metres. Body ≈ 4.6 m, so the span is ≈ 3 × body length.")]
        public const float SpanLength = 4.0f;
        public const int Bones = 8;
        const int Stations = 64, ChordSamples = 18;
        const float RootChord = 1.0f, MaxChord = 2.45f, MaxChordAt = .45f;   // broad, round baby-elephant ears
        const float Thickness = .07f, Cup = .07f;
        const float RootLift = .3f;

        public static EarWings Build(SkinnedMeshRenderer skin, Transform travel)
        {
            var source = skin.sharedMesh;
            var bones = skin.bones;
            Transform Bone(string n) => System.Array.Find(bones, b => b && b.name == n);
            var head = Bone("elephant_Head_bone");
            var model = skin.transform.parent ? skin.transform.parent : skin.transform;

            // ---- 1. body without the original ear flaps ----
            var weights = source.boneWeights;
            var verts = source.vertices;
            var uvs = source.uv;
            var earShare = new float[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var w = weights[i];
                earShare[i] = E(w.boneIndex0, w.weight0) + E(w.boneIndex1, w.weight1) + E(w.boneIndex2, w.weight2) + E(w.boneIndex3, w.weight3);
            }
            float E(int index, float weight) => weight > 0 && bones[index] && bones[index].name.Contains("_Ear") ? weight : 0;
            var body = Object.Instantiate(source);
            body.name = "Elephant (wing ears)";
            int removed = 0;
            for (int sm = 0; sm < body.subMeshCount; sm++)
            {
                var tris = new List<int>(body.GetTriangles(sm));
                var kept = new List<int>(tris.Count);
                for (int t = 0; t < tris.Count; t += 3)
                {
                    // Drop triangles that belong mostly to an ear; triangles on the head keep the attachment closed.
                    float share = (earShare[tris[t]] + earShare[tris[t + 1]] + earShare[tris[t + 2]]) / 3;
                    if (share > .42f) { removed++; continue; }
                    kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]);
                }
                body.SetTriangles(kept, sm);
            }
            int patched = FillHoles(body, verts, source, earShare, System.Array.IndexOf(bones, head));
            // What is left at the attachment follows the head, not the old ear bones (the walk animation swings
            // those, which pulled the leftover edge out into spikes above the new ears).
            {
                int headIndex = System.Array.IndexOf(bones, head);
                var bw = body.boneWeights;
                for (int i = 0; i < bw.Length; i++)
                {
                    if (i >= earShare.Length || earShare[i] <= 0 || headIndex < 0) continue;
                    var w = bw[i];
                    var sum = new Dictionary<int, float>();
                    void Add(int index, float weight)
                    {
                        if (weight <= 0) return;
                        if (bones[index] && bones[index].name.Contains("_Ear")) index = headIndex;
                        sum[index] = (sum.TryGetValue(index, out float s) ? s : 0) + weight;
                    }
                    Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
                    var list = new List<KeyValuePair<int, float>>(sum);
                    list.Sort((a, b) => b.Value.CompareTo(a.Value));
                    float total = 0; for (int k = 0; k < list.Count && k < 4; k++) total += list[k].Value;
                    var nw = new BoneWeight();
                    for (int k = 0; k < list.Count && k < 4; k++)
                    {
                        float v = list[k].Value / total;
                        if (k == 0) { nw.boneIndex0 = list[k].Key; nw.weight0 = v; }
                        else if (k == 1) { nw.boneIndex1 = list[k].Key; nw.weight1 = v; }
                        else if (k == 2) { nw.boneIndex2 = list[k].Key; nw.weight2 = v; }
                        else { nw.boneIndex3 = list[k].Key; nw.weight3 = v; }
                    }
                    bw[i] = nw;
                }
                body.boneWeights = bw;
            }
            body = DreamMeshes.StoreAsset(body, $"{DreamMeshes.Folder}/Elephant Wing Ears Body.asset");
            skin.sharedMesh = body;

            // The model's own ear skin texture region (to dress the outside of the new ears).
            var earUv = new Rect();
            {
                // One ear's island only (the left ear), so the two islands and the gap between them never mix.
                var list = new List<Vector2>();
                for (int i = 0; i < verts.Length; i++)
                {
                    var w = weights[i];
                    if (earShare[i] > .8f && bones[w.boneIndex0] && bones[w.boneIndex0].name.Contains("_l_Ear")) list.Add(uvs[i]);
                }
                list.Sort((a, b) => a.x.CompareTo(b.x));
                float x0 = list.Count > 0 ? list[list.Count / 10].x : 0, x1 = list.Count > 0 ? list[list.Count * 9 / 10].x : 1;
                list.Sort((a, b) => a.y.CompareTo(b.y));
                float y0 = list.Count > 0 ? list[list.Count / 10].y : 0, y1 = list.Count > 0 ? list[list.Count * 9 / 10].y : 1;
                // Only the middle of that range: the island is not rectangular, and the corners of its bounding
                // box fall on the texture's empty (black) background.
                var mid = new Vector2((x0 + x1) * .5f, (y0 + y1) * .5f);
                var half = new Vector2((x1 - x0) * .28f, (y1 - y0) * .28f);
                earUv = Rect.MinMaxRect(mid.x - half.x, mid.y - half.y, mid.x + half.x, mid.y + half.y);
            }

            // ---- 2–3. bones and membranes ----
            var pink = PinkMaterial();
            var outer = skin.sharedMaterial;
            var wings = model.GetComponent<EarWings>() ?? model.gameObject.AddComponent<EarWings>();
            wings.head = head;
            foreach (bool right in new[] { false, true })
            {
                string tag = right ? "r" : "l";
                var ear1 = Bone($"elephant_{tag}_Ear1_bone");
                var ear4 = Bone($"elephant_{tag}_Ear4_bone");
                var fwd = travel.forward; var up = travel.up; var rightDir = travel.right;
                var outward = right ? rightDir : -rightDir;
                // High on the head, like a real ear (its top edge level with the crown): this also covers the old attachment.
                var root = Vector3.Lerp(ear1.position, ear4.position, .35f) - outward * .08f + fwd * -.05f + up * RootLift;
                // Frame: x outward, y up, z = x × y in Unity's convention (forward for the right ear, backward for the left).
                var frame = Quaternion.LookRotation(Vector3.Cross(outward, up), up);

                var chain = new Transform[Bones];
                float seg = SpanLength / Bones;
                var old = head.Find($"Ear Wing {tag.ToUpper()} 0");
                if (old) Object.DestroyImmediate(old.gameObject);
                for (int i = 0; i < Bones; i++)
                {
                    var b = new GameObject($"Ear Wing {tag.ToUpper()} {i}").transform;
                    b.SetParent(i == 0 ? head : chain[i - 1], true);
                    b.SetPositionAndRotation(root + outward * seg * i, frame);
                    b.localScale = Vector3.one;
                    chain[i] = b;
                }

                var go = new GameObject($"Ear Wing {tag.ToUpper()}");
                go.transform.SetParent(skin.transform.parent, false);
                go.transform.localPosition = skin.transform.localPosition;
                go.transform.localRotation = skin.transform.localRotation;
                go.transform.localScale = skin.transform.localScale;
                var mesh = Membrane($"Ear Wing {tag.ToUpper()}", go.transform, root, outward, up, fwd, chain, earUv);
                var r = go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = mesh;
                r.bones = chain;
                r.rootBone = chain[0];
                r.sharedMaterials = new[] { outer, pink };
                r.quality = SkinQuality.Bone2;
                r.localBounds = new Bounds(Vector3.zero, Vector3.one * (SpanLength * 2.4f));
                r.updateWhenOffscreen = false;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

                var ear = new EarWings.Ear { rightSide = right, bones = chain, tipLength = seg,
                    restRotations = System.Array.ConvertAll(chain, t => t.localRotation) };
                if (right) wings.right = ear; else wings.left = ear;
            }
            // Torso capsule (in the model's space) from the vertices carried by the spine and pelvis.
            {
                var inv = model.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                float minZ = float.MaxValue, maxZ = float.MinValue, minY = float.MaxValue, maxY = float.MinValue, maxX = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    var b = bones[weights[i].boneIndex0];
                    if (!b || !(b.name.Contains("Spine") || b.name.Contains("Pelvis"))) continue;
                    var p = inv.MultiplyPoint3x4(verts[i]);
                    minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                    maxX = Mathf.Max(maxX, Mathf.Abs(p.x));
                }
                float radius = Mathf.Max(maxX, (maxY - minY) * .5f) * .98f;
                float cy = (minY + maxY) * .5f;
                wings.bodySpace = model;
                wings.bodyRadius = radius;
                wings.bodyA = new Vector3(0, cy, minZ + radius * .6f);
                // The front cap stops behind the ear roots (the ears attach to the head, ahead of the torso).
                float earRootZ = model.InverseTransformPoint(wings.left.bones[0].position).z;
                wings.bodyB = new Vector3(0, cy, Mathf.Min(maxZ - radius * .3f, earRootZ - radius - .15f));
                Debug.Log($"DREAM_EARWINGS torso capsule {wings.bodyA} → {wings.bodyB}, radius {radius:F2}");
            }
            Debug.Log($"DREAM_EARWINGS removed {removed} ear triangles, patched the head with {patched}; ear UV {earUv}; span {SpanLength} m × 2, {Bones} bones per ear");
            // Leave the ears in their resting pose (rather than straight out) in the saved scene and the Scene view.
            wings.floorHeight = travel ? travel.position.y : float.NegativeInfinity;
            wings.Snap();
            return wings;
        }

        /// <summary>
        /// Closes the openings left in the head where the original ear flaps were cut away, so the skull is never
        /// see-through. Boundary edges created by the cut (edges whose opposite triangle was removed) are joined into
        /// loops (vertices welded by position, so UV seams do not break a loop) and each loop is fan-filled with the
        /// existing vertices, which keep their head skinning. Returns the number of triangles added.
        /// </summary>
        static int FillHoles(Mesh body, Vector3[] verts, Mesh source, float[] earShare, int headIndex)
        {
            var weld = new int[verts.Length];
            var byPos = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < verts.Length; i++)
            {
                var key = Vector3Int.RoundToInt(verts[i] * 2000);
                if (!byPos.TryGetValue(key, out int w)) byPos[key] = w = i;
                weld[i] = w;
            }
            // Directed welded edges of the original mesh and of what was kept.
            var original = new HashSet<(int, int)>();
            for (int sm = 0; sm < source.subMeshCount; sm++)
            {
                var t = source.GetTriangles(sm);
                for (int k = 0; k < t.Length; k += 3)
                    for (int e = 0; e < 3; e++) original.Add((weld[t[k + e]], weld[t[k + (e + 1) % 3]]));
            }
            var kept = new HashSet<(int, int)>();
            var keptTris = new List<int[]>();
            for (int sm = 0; sm < body.subMeshCount; sm++)
            {
                var t = body.GetTriangles(sm); keptTris.Add(t);
                for (int k = 0; k < t.Length; k += 3)
                    for (int e = 0; e < 3; e++) kept.Add((weld[t[k + e]], weld[t[k + (e + 1) % 3]]));
            }
            // Cut edges: kept a→b whose twin b→a existed before but is gone. The hole walks them reversed (b→a).
            var next = new Dictionary<int, int>(); var rep = new Dictionary<int, int>(); var subOf = new Dictionary<int, int>();
            for (int sm = 0; sm < keptTris.Count; sm++)
            {
                var t = keptTris[sm];
                for (int k = 0; k < t.Length; k += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int ia = t[k + e], ib = t[k + (e + 1) % 3];
                        int a = weld[ia], b = weld[ib];
                        if (kept.Contains((b, a)) || !original.Contains((b, a))) continue;
                        next[b] = a; rep[a] = ia; rep[b] = ib; subOf[b] = sm;
                    }
            }
            int added = 0;
            var extra = new List<int>[body.subMeshCount];
            for (int sm = 0; sm < extra.Length; sm++) extra[sm] = new List<int>(body.GetTriangles(sm));
            var normals = body.normals;
            // The patch gets its own vertices: the cut edge mixes the ear's and the head's texture islands, and a
            // fan across both samples the texture's unpainted (black) gap. Each patch takes one point of the
            // nearest head skin instead, and follows the head bone.
            var patchFrom = new List<int>(); var patchUv = new List<Vector2>(); var patchNormal = new List<Vector3>();
            var uv0 = body.uv;
            var headSkin = new List<int>(); var headCentre = Vector3.zero; int headCount = 0;
            {
                var bw0 = body.boneWeights;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (bw0[i].boneIndex0 != headIndex) continue;
                    headCentre += verts[i]; headCount++;
                    if (earShare[i] <= 0) headSkin.Add(i);
                }
                if (headCount > 0) headCentre /= headCount;
            }
            var visited = new HashSet<int>();
            foreach (var start in new List<int>(next.Keys))
            {
                if (visited.Contains(start)) continue;
                var loop = new List<int>();
                int v = start;
                while (!visited.Contains(v) && next.ContainsKey(v)) { visited.Add(v); loop.Add(v); v = next[v]; }
                if (v != start || loop.Count < 3) continue;     // only closed loops
                var centre = Vector3.zero; var avgNormal = Vector3.zero; var newell = Vector3.zero;
                for (int i = 0; i < loop.Count; i++)
                {
                    var a = verts[rep[loop[i]]]; var b = verts[rep[loop[(i + 1) % loop.Count]]];
                    centre += a; avgNormal += normals[rep[loop[i]]];
                    newell += new Vector3((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y));
                }
                centre /= loop.Count;
                // Outward = away from the middle of the head.
                var faceNormal = newell.sqrMagnitude > 1e-12f ? newell.normalized : avgNormal.normalized;
                if (Vector3.Dot(faceNormal, centre - headCentre) < 0) faceNormal = -faceNormal;
                int first = verts.Length + patchFrom.Count;
                // Texture: one point of the head skin nearest the patch (corner by corner would span several
                // texture islands and smear).
                int skin = -1; float best = float.MaxValue;
                foreach (int i in headSkin) { float d = (verts[i] - centre).sqrMagnitude; if (d < best) { best = d; skin = i; } }
                var skinUv = skin >= 0 ? uv0[skin] : uv0[rep[loop[0]]];
                foreach (int l in loop) { patchFrom.Add(rep[l]); patchUv.Add(skinUv); patchNormal.Add(faceNormal); }
                var list = extra[subOf[start]];
                for (int i = 1; i + 1 < loop.Count; i++)
                {
                    list.Add(first); list.Add(first + i); list.Add(first + i + 1);
                    added++;
                }
            }
            if (patchFrom.Count > 0)
            {
                int count = verts.Length + patchFrom.Count;
                if (count > 65535) body.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                var tangents = body.tangents; var colors = body.colors; var weights = body.boneWeights;
                var uvSets = new List<List<Vector2>>();
                for (int ch = 1; ch < 8; ch++) { var l = new List<Vector2>(); body.GetUVs(ch, l); uvSets.Add(l); }
                var nv = new List<Vector3>(verts); var nn = new List<Vector3>(normals); var nuv = new List<Vector2>(uv0);
                var nt = new List<Vector4>(tangents); var nc = new List<Color>(colors); var nw = new List<BoneWeight>(weights);
                for (int k = 0; k < patchFrom.Count; k++)
                {
                    int f = patchFrom[k];
                    nv.Add(verts[f]); nn.Add(patchNormal[k]); nuv.Add(patchUv[k]);
                    if (tangents.Length > 0) nt.Add(tangents[f]);
                    if (colors.Length > 0) nc.Add(colors[f]);
                    nw.Add(headIndex >= 0 ? new BoneWeight { boneIndex0 = headIndex, weight0 = 1 } : weights[f]);
                    foreach (var set in uvSets) if (set.Count > 0) set.Add(set[f]);
                }
                body.SetVertices(nv); body.SetNormals(nn); body.SetUVs(0, nuv);
                if (tangents.Length > 0) body.SetTangents(nt);
                if (colors.Length > 0) body.SetColors(nc);
                for (int ch = 1; ch < 8; ch++) if (uvSets[ch - 1].Count > 0) body.SetUVs(ch, uvSets[ch - 1]);
                body.boneWeights = nw.ToArray();
            }
            for (int sm = 0; sm < extra.Length; sm++) body.SetTriangles(extra[sm], sm);
            return added;
        }

        /// <summary>Planform chord (metres) at normalised span u (0 root .. 1 tip): broad, organic, rounded at the tip.</summary>
        static float Chord(float u)
        {
            float c = u < MaxChordAt
                ? Mathf.Lerp(RootChord, MaxChord, Mathf.SmoothStep(0, 1, u / MaxChordAt))
                : MaxChord * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((u - MaxChordAt) / (1 - MaxChordAt), 2.2f)));
            // A gentle scallop along the trailing edge reads as soft skin, not a cut-out.
            return c * (1 + .025f * Mathf.Sin(u * Mathf.PI * 7));
        }

        static Mesh Membrane(string name, Transform space, Vector3 root, Vector3 outward, Vector3 up, Vector3 fwd, Transform[] chain, Rect earUv)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var bw = new List<BoneWeight>();
            var outerTris = new List<int>(); var innerTris = new List<int>();
            float seg = SpanLength / Bones;
            int ring = ChordSamples * 2;   // top (outside) then bottom (inside), around the elliptical section
            for (int s = 0; s <= Stations; s++)
            {
                float u = s / (float)Stations;
                float span = u * SpanLength;
                float chord = Mathf.Max(.02f, Chord(u));
                float sweepBack = .55f * u * u;                 // the ear flows backward toward its tip
                float thick = Thickness * Mathf.Lerp(1.4f, .55f, u);
                for (int side = 0; side < 2; side++)              // 0 = top (grey outside), 1 = bottom (pink inside)
                {
                    for (int c = 0; c < ChordSamples; c++)
                    {
                        // Cosine spacing: more vertices near the rounded edges.
                        float a = c / (float)(ChordSamples - 1) * Mathf.PI;
                        float x = side == 0 ? Mathf.Cos(a) : -Mathf.Cos(a);      // -1 trailing .. +1 leading
                        float half = Mathf.Sin(a);                               // elliptical thickness → rounded edge
                        float t = thick * .5f * half * (side == 0 ? 1 : -1);
                        float cup = Cup * chord * (1 - x * x);                   // cupped: the pink inside is concave
                        var p = root + outward * span + fwd * (x * chord * .5f - sweepBack) + up * (t + cup * .5f);
                        v.Add(space.InverseTransformPoint(p));
                        var normal = (up * (side == 0 ? 1 : -1) * half + fwd * x * .6f).normalized;
                        n.Add(space.InverseTransformDirection(normal));
                        if (side == 0)
                            uv.Add(new Vector2(earUv.x + (x * .5f + .5f) * earUv.width, earUv.y + Mathf.PingPong(u * 2.2f, 1) * earUv.height));
                        else
                            uv.Add(new Vector2(x * .5f + .5f, u));
                        float f = Mathf.Clamp(span / seg, 0, Bones - 1);
                        int b0 = Mathf.Min(Mathf.FloorToInt(f), Bones - 1), b1 = Mathf.Min(b0 + 1, Bones - 1);
                        float w1 = f - b0;
                        bw.Add(new BoneWeight { boneIndex0 = b0, weight0 = 1 - w1, boneIndex1 = b1, weight1 = w1 });
                    }
                }
                if (s == 0) continue;
                int a0 = (s - 1) * ring, a1 = s * ring;
                for (int side = 0; side < 2; side++)
                {
                    var list = side == 0 ? outerTris : innerTris;
                    for (int c = 0; c < ChordSamples - 1; c++)
                    {
                        int i0 = a0 + side * ChordSamples + c, i1 = i0 + 1, j0 = a1 + side * ChordSamples + c, j1 = j0 + 1;
                        list.Add(i0); list.Add(j0); list.Add(i1);
                        list.Add(i1); list.Add(j0); list.Add(j1);
                    }
                }
            }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            // Winding: make each face's geometric normal agree with its intended normal.
            FixWinding(outerTris, v, n); FixWinding(innerTris, v, n);
            mesh.SetTriangles(outerTris, 0);
            mesh.SetTriangles(innerTris, 1);
            mesh.boneWeights = bw.ToArray();
            var bind = new Matrix4x4[chain.Length];
            for (int i = 0; i < chain.Length; i++) bind[i] = chain[i].worldToLocalMatrix * space.localToWorldMatrix;
            mesh.bindposes = bind;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return DreamMeshes.StoreAsset(mesh, $"{DreamMeshes.Folder}/{name}.asset");
        }

        static void FixWinding(List<int> tris, List<Vector3> v, List<Vector3> n)
        {
            for (int t = 0; t < tris.Count; t += 3)
            {
                var a = v[tris[t]]; var b = v[tris[t + 1]]; var c = v[tris[t + 2]];
                var g = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(g, n[tris[t]] + n[tris[t + 1]] + n[tris[t + 2]]) < 0)
                { int tmp = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = tmp; }
            }
        }

        /// <summary>Soft pink inner skin with fine branching veins (generated; no external assets).</summary>
        static Material PinkMaterial()
        {
            string texPath = $"{DreamWorldBuilder.Root}/Textures/Ear Inner.png";
            Directory.CreateDirectory(Path.GetDirectoryName(texPath));
            const int W = 512, H = 1536;
            var px = new Color[W * H];
            var rng = new System.Random(41);
            var light = new Color(1f, .80f, .80f); var deep = new Color(.93f, .56f, .62f); var vein = new Color(.80f, .40f, .50f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float cx = (x / (float)W) * 2 - 1, cy = y / (float)H;
                    float edge = Mathf.Clamp01(Mathf.Abs(cx) * 1.1f + Mathf.Max(0, cy - .85f) * 3);
                    float n = Mathf.PerlinNoise(x * .03f, y * .03f) * .5f + Mathf.PerlinNoise(x * .11f + 9, y * .11f) * .25f;
                    px[y * W + x] = Color.Lerp(light, deep, edge * .8f + n * .25f);
                }
            // Veins: branching random walks from the root outward.
            for (int k = 0; k < 9; k++)
            {
                float x = W * (.3f + .4f * (float)rng.NextDouble()), y = 0, dir = (float)(rng.NextDouble() - .5) * .6f, width = 3.2f;
                Walk(x, y, dir, width, 0);
            }
            void Walk(float x, float y, float dir, float width, int depth)
            {
                for (int step = 0; step < 900 && y < H && x > 0 && x < W && width > .4f; step++)
                {
                    for (int dy = -3; dy <= 3; dy++)
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            int ix = (int)x + dx, iy = (int)y + dy;
                            if (ix < 0 || iy < 0 || ix >= W || iy >= H) continue;
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            float a = Mathf.Clamp01(1 - d / width) * .55f;
                            px[iy * W + ix] = Color.Lerp(px[iy * W + ix], vein, a);
                        }
                    dir += (float)(rng.NextDouble() - .5) * .18f;
                    x += Mathf.Sin(dir) * 1.6f; y += Mathf.Cos(dir) * 1.6f;
                    width *= .9985f;
                    if (depth < 3 && rng.NextDouble() < .006) Walk(x, y, dir + (rng.NextDouble() < .5 ? -.7f : .7f), width * .7f, depth + 1);
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            importer.wrapMode = TextureWrapMode.Clamp; importer.sRGBTexture = true; importer.SaveAndReimport();
            var mat = DreamWorldBuilder.Material($"{DreamWorldBuilder.Root}/Materials/Ear Inner Pink.mat", Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", .32f);
            mat.SetFloat("_Cull", 0);   // thin skin: never show a hole when seen edge-on
            return mat;
        }
    }
}
