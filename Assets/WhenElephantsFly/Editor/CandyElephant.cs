using System.Linq;
using UnityEditor;
using UnityEngine;
using WhenElephantsFly.Flight;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Restyles the scene's elephant as a gummy-candy elephant on Rebuild World (Assets/Elephant is not touched):
    /// gummy character materials on the body and the long wing-ears (ears more translucent, inner side a lighter tone),
    /// glossy candy eyes on the eye bones so the face stays readable, softer ear springs, a jelly squash and the birds.
    /// </summary>
    public static class CandyElephant
    {
        const string Mats = DreamWorldBuilder.Root + "/Materials/Candy Elephant";

        /// <summary>Candidate candy colours: (edge where light passes through, deep core).</summary>
        public static readonly (string name, Color edge, Color deep)[] Colours =
        {
            ("Amber", new Color(1f, .74f, .26f), new Color(.80f, .30f, .02f)),
            ("Cherry", new Color(1f, .36f, .30f), new Color(.60f, .02f, .06f)),
            ("Emerald", new Color(.45f, 1f, .55f), new Color(.02f, .42f, .16f)),
            ("Cobalt", new Color(.38f, .62f, 1f), new Color(.03f, .12f, .62f)),
        };
        /// <summary>The colour chosen after comparing them in each world (see the capture tool).</summary>
        public const string Chosen = "Amber";

        public static void Apply(SkinnedMeshRenderer body, ElephantFlight flight, GameObject systems, string colour = Chosen)
        {
            if (!body) return;
            if (!AssetDatabase.IsValidFolder(Mats)) AssetDatabase.CreateFolder(DreamWorldBuilder.Root + "/Materials", "Candy Elephant");
            var shader = Shader.Find("WhenElephantsFly/Gummy Character");
            var original = body.sharedMaterial;
            var skinTex = original && original.HasProperty("_BaseMap") ? original.GetTexture("_BaseMap") : null;
            var c = Colours.First(x => x.name == colour);

            var bodyMat = DreamWorldBuilder.Material($"{Mats}/Candy Elephant Body.mat", shader);
            SetGummy(bodyMat, c.edge, c.deep, transmission: 2.2f, thickness: 1.5f, glow: .3f, wobble: .01f);
            bodyMat.SetTexture("_DetailMap", skinTex);
            bodyMat.SetFloat("_DetailStrength", .62f);

            // Ears: thinner, so more light comes through and the edges glow (beautiful against the sky).
            var earMat = DreamWorldBuilder.Material($"{Mats}/Candy Elephant Ear.mat", shader);
            SetGummy(earMat, Color.Lerp(c.edge, Color.white, .04f), Color.Lerp(c.deep, c.edge, .25f), transmission: 2.9f, thickness: 2.4f, glow: .5f, wobble: .02f);
            earMat.SetTexture("_DetailMap", skinTex);
            earMat.SetFloat("_DetailStrength", .45f);
            var earInner = DreamWorldBuilder.Material($"{Mats}/Candy Elephant Ear Inner.mat", shader);
            SetGummy(earInner, Color.Lerp(c.edge, Color.white, .2f), Color.Lerp(c.edge, c.deep, .45f), transmission: 3.2f, thickness: 2.6f, glow: .55f, wobble: .02f);
            var pink = AssetDatabase.LoadAssetAtPath<Material>(DreamWorldBuilder.Root + "/Materials/Ear Inner Pink.mat");
            if (pink && pink.HasProperty("_BaseMap")) earInner.SetTexture("_DetailMap", pink.GetTexture("_BaseMap"));   // its veins
            earInner.SetFloat("_DetailStrength", .35f);

            body.sharedMaterial = bodyMat;
            foreach (var ear in body.transform.parent.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.name.StartsWith("Ear Wing")))
                ear.sharedMaterials = new[] { earMat, earInner };

            AddEyes(body);

            // A softer, floppier feel (same controls): ears lag a little more, the trunk sways a little more.
            if (flight)
            {
                if (flight.ears) { flight.ears.tipFrequency = 2.2f; flight.ears.damping = .46f; EditorUtility.SetDirty(flight.ears); }
                flight.trunkSway = 12;
                var jiggle = body.transform.parent.GetComponent<CandyJiggle>() ?? body.transform.parent.gameObject.AddComponent<CandyJiggle>();
                jiggle.flight = flight;
                EditorUtility.SetDirty(flight);
            }
            // The flock that keeps the flying elephant company.
            if (flight && systems)
            {
                var root = DreamWorldBuilder.Child(systems, "Flight Birds (companions)");
                var birds = root.AddComponent<FlightBirds>();
                birds.flight = flight;
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                birds.bodyMaterials = new[] { ("Lemon", new Color(1f, .86f, .1f)), ("Turquoise", new Color(.05f, .76f, .8f)), ("Cherry", new Color(.85f, .08f, .14f)),
                                              ("White", new Color(.97f, .97f, .95f)), ("Cobalt", new Color(.06f, .22f, .92f)) }
                    .Select(x => { var m = DreamWorldBuilder.Material($"{Mats}/Bird {x.Item1}.mat", lit); m.SetColor("_BaseColor", x.Item2); m.SetFloat("_Smoothness", .55f); m.SetFloat("_Cull", 0); EditorUtility.SetDirty(m); return m; })
                    .ToArray();
            }
            foreach (var m in new[] { bodyMat, earMat, earInner }) EditorUtility.SetDirty(m);
            Debug.Log($"DREAM_CANDY elephant restyled: {colour} gummy, candy eyes, softer ears");
        }

        /// <summary>Recolour the existing candy materials (for comparing colours without a rebuild).</summary>
        public static void Recolour(string colour)
        {
            var c = Colours.First(x => x.name == colour);
            var b = AssetDatabase.LoadAssetAtPath<Material>($"{Mats}/Candy Elephant Body.mat");
            var e = AssetDatabase.LoadAssetAtPath<Material>($"{Mats}/Candy Elephant Ear.mat");
            var i = AssetDatabase.LoadAssetAtPath<Material>($"{Mats}/Candy Elephant Ear Inner.mat");
            if (b) { b.SetColor("_BaseColor", c.edge); b.SetColor("_DeepColor", c.deep); }
            if (e) { e.SetColor("_BaseColor", Color.Lerp(c.edge, Color.white, .04f)); e.SetColor("_DeepColor", Color.Lerp(c.deep, c.edge, .25f)); }
            if (i) { i.SetColor("_BaseColor", Color.Lerp(c.edge, Color.white, .2f)); i.SetColor("_DeepColor", Color.Lerp(c.edge, c.deep, .45f)); }
        }

        static void SetGummy(Material m, Color edge, Color deep, float transmission, float thickness, float glow, float wobble)
        {
            m.SetColor("_BaseColor", edge);
            m.SetColor("_DeepColor", deep);
            m.SetFloat("_Transmission", transmission);
            m.SetFloat("_TransmissionPower", 3);
            m.SetFloat("_ThicknessPower", thickness);
            m.SetFloat("_Glow", glow);
            m.SetFloat("_Wrap", .7f);
            m.SetFloat("_Smoothness", .86f);
            m.SetFloat("_Reflection", .7f);   // controlled: readable, not a mirror
            m.SetFloat("_SugarScale", 160);
            m.SetFloat("_SugarBump", .04f);   // the faintest surface imperfection
            m.SetFloat("_Sparkle", .25f);
            m.SetColor("_RimColor", new Color(1f, .96f, .88f));
            m.SetFloat("_RimStrength", .42f);
            m.SetFloat("_Wobble", wobble);
        }

        /// <summary>Glossy dark candy eyes with a white catch-light, on the eye bones (they follow the head).</summary>
        static void AddEyes(SkinnedMeshRenderer body)
        {
            var eyeMat = DreamWorldBuilder.Material($"{Mats}/Candy Eye.mat", Shader.Find("Universal Render Pipeline/Lit"));
            eyeMat.SetColor("_BaseColor", new Color(.05f, .03f, .04f));
            eyeMat.SetFloat("_Smoothness", .96f);
            var shine = DreamWorldBuilder.Material($"{Mats}/Candy Eye Shine.mat", Shader.Find("Universal Render Pipeline/Unlit"));
            shine.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(eyeMat); EditorUtility.SetDirty(shine);
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var sphere = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            foreach (var side in new[] { "l", "r" })
            {
                var eye = body.bones.FirstOrDefault(b => b && b.name == $"elephant_{side}_Eye_bone");
                if (!eye) continue;
                var old = eye.Find("Candy Eye"); if (old) Object.DestroyImmediate(old.gameObject);
                var nub = eye.Find($"elephant_{side}_Eye-nub_bone");
                var outward = nub ? (nub.position - eye.position).normalized : (side == "l" ? Vector3.left : Vector3.right);
                var go = new GameObject("Candy Eye");
                go.transform.SetParent(eye, false);
                go.transform.position = eye.position + outward * .05f;
                go.transform.localScale = Vector3.one * .17f / Mathf.Max(.001f, eye.lossyScale.x);
                go.AddComponent<MeshFilter>().sharedMesh = sphere;
                go.AddComponent<MeshRenderer>().sharedMaterial = eyeMat;
                var glint = new GameObject("Shine");
                glint.transform.SetParent(go.transform, false);
                glint.transform.position = go.transform.position + outward * .06f + Vector3.up * .035f + Vector3.forward * .03f;
                glint.transform.localScale = Vector3.one * .28f;
                glint.AddComponent<MeshFilter>().sharedMesh = sphere;
                var r = glint.AddComponent<MeshRenderer>(); r.sharedMaterial = shine; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
