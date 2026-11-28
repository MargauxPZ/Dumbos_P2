using System.Collections.Generic;
using DigiPhant;
using UnityEditor;
using UnityEngine;
using WhenElephantsFly.Flight;

namespace WhenElephantsFly.EditorTools
{
    /// <summary>
    /// Adds embodied flight to the built dream world: bakes the flight terrain, wires the controller to DigiPhant
    /// locomotion, the ears, the camera and the input sources, and sets flight bounds wide enough for the ear span,
    /// the balloons and the view of the giant hands. Runs at the end of DreamWorldBuilder (after every region).
    /// </summary>
    public static class FlightSetup
    {
        public const float FlightRadius = 380, FlightCeiling = 420;

        public static ElephantFlight Build(GameObject systems, DigiPhantLocomotion locomotion, Transform travel, Camera cam, EarWings ears, DreamWorldBounds bounds)
        {
            // ---- bounds ----
            bounds.flightRadius = FlightRadius;
            bounds.flightCeiling = FlightCeiling;
            bounds.groundHeight = -1;
            bounds.minimumClearance = 1.5f;

            var terrain = BakeTerrain(bounds.centre, FlightRadius + 20);
            // Players that use the microphone need a permission text on macOS (shown in the system prompt).
            if (string.IsNullOrEmpty(PlayerSettings.iOS.microphoneUsageDescription))
                PlayerSettings.iOS.microphoneUsageDescription = "When Elephants Fly listens to the pitch of your humming to make the elephant rise and descend. No audio is recorded or stored.";

            // ---- input and feedback ----
            var root = DreamWorldBuilder.Child(systems, "Flight");
            var hub = root.AddComponent<FlightInputHub>();
            hub.body = root.AddComponent<BodyFlightTracker>();
            var controller = locomotion.GetComponent<DigiPhantController>();
            hub.body.port = (controller ? controller.port : 5055) + 4;
            hub.voice = root.AddComponent<VoicePitchTracker>();
            hub.keyboard = root.AddComponent<SimulatedFlightInput>();

            // ---- controller ----
            var flight = travel.gameObject.GetComponent<ElephantFlight>() ?? travel.gameObject.AddComponent<ElephantFlight>();
            flight.locomotion = locomotion;
            flight.travel = travel;
            flight.body = locomotion.animationMotionRoot;
            flight.ears = ears;
            flight.cameraRig = cam ? cam.GetComponent<DreamCameraRig>() : null;
            flight.terrain = terrain;
            flight.input = hub;
            var all = travel.GetComponentsInChildren<Transform>(true);
            Transform Bone(string n) => System.Array.Find(all, t => t.name == n);
            string[] sides = { "l", "r", "l", "r" };
            string[] upper = { "Humerus", "Humerus", "Femur", "Femur" }, lower = { "Radius", "Radius", "Tibia", "Tibia" }, foot = { "Paw", "Paw", "Toe", "Toe" };
            for (int i = 0; i < 4; i++)
            {
                flight.legUpper[i] = Bone($"elephant_{sides[i]}_{upper[i]}_bone");
                flight.legLower[i] = Bone($"elephant_{sides[i]}_{lower[i]}_bone");
                flight.legFoot[i] = Bone($"elephant_{sides[i]}_{foot[i]}_bone");
            }
            var trunk = new List<Transform>(); var tail = new List<Transform>();
            for (int i = 1; i <= 7; i++) { var t = Bone($"elephant_Trunk{i}_bone"); if (t) trunk.Add(t); }
            for (int i = 1; i <= 5; i++) { var t = Bone($"elephant_Tail{i}_bone"); if (t) tail.Add(t); }
            flight.trunk = trunk.ToArray(); flight.tail = tail.ToArray();
            int legs = 0; foreach (var b in flight.legUpper) if (b) legs++;

            // ---- camera: wide enough to show a ~14 m ear span ----
            if (flight.cameraRig)
            {
                var f = flight.cameraRig.flying;
                // High enough to look down onto the spread ears (seen edge-on they read as ribbons).
                f.distance = 22; f.height = 8.5f; f.aimHeight = 2.5f; f.pitch = 10; f.fieldOfView = 60; f.lookAhead = 1.1f;
            }

            var recorder = root.AddComponent<FlightRecorder>();
            recorder.flight = flight; recorder.hub = hub;
            var hud = root.AddComponent<FlightHud>();
            hud.flight = flight; hud.hub = hub; hud.recorder = recorder;

            var demo = root.AddComponent<FlightDemo>();
            demo.flight = flight; demo.hub = hub;

            var effects = root.AddComponent<FlightEffects>();
            effects.flight = flight; effects.ears = ears;
            var glow = Shader.Find("WhenElephantsFly/Soft Glow");
            effects.trailMaterial = DreamWorldBuilder.Material($"{DreamWorldBuilder.Root}/Materials/Flight Wind Trail.mat", glow);
            effects.trailMaterial.SetColor("_Color", new Color(.92f, .96f, 1f, 1));
            effects.trailMaterial.SetFloat("_Intensity", 1.2f);
            effects.trailMaterial.SetFloat("_ZTest", 4);
            effects.sparkleMaterial = DreamWorldBuilder.Material($"{DreamWorldBuilder.Root}/Materials/Flight Sparkle.mat", glow);
            effects.sparkleMaterial.SetColor("_Color", new Color(1f, .9f, 1f, 1));
            effects.sparkleMaterial.SetFloat("_Intensity", 2.2f);
            effects.sparkleMaterial.SetFloat("_ZTest", 4);

            Debug.Log($"DREAM_FLIGHT wired: legs {legs}/4, trunk {trunk.Count}, tail {tail.Count}, terrain {terrain.size}² cells, radius {FlightRadius} m, ceiling {FlightCeiling} m");
            return flight;
        }

        /// <summary>
        /// Raycasts the world's floor surfaces (temporarily given colliders) on a 2 m grid. Water (lagoon, sea)
        /// and slopes steeper than ~37° are marked not landable.
        /// </summary>
        static FlightTerrain BakeTerrain(Vector3 centre, float radius)
        {
            var floors = new Dictionary<Collider, bool>();       // collider → landable surface type
            var temporary = new List<Collider>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                string n = r.name;
                // The river's liquid is the walkway near the start: the elephant stands on it, not in the channel below.
                bool ground = n == "Mattress Ground" || n == "Sugar Mountain" || n == "Paris Pavement" || n == "Granite Kerb" || n == "Beach"
                              || (n == "Liquid" && r.transform.parent && r.transform.parent.name.StartsWith("Glass River"));
                bool water = n == "Ocean" || n == "Reflective Pool";
                if (!ground && !water) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var c = r.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = mf.sharedMesh;
                temporary.Add(c);
                floors[c] = ground;
            }
            Physics.SyncTransforms();
            var terrain = ScriptableObject.CreateInstance<FlightTerrain>();
            terrain.Allocate(centre, radius, 2);
            int land = 0, wet = 0, empty = 0;
            for (int z = 0; z < terrain.size; z++)
                for (int x = 0; x < terrain.size; x++)
                {
                    var p = terrain.origin + new Vector3(x * terrain.cellSize, 0, z * terrain.cellSize);
                    float best = float.NegativeInfinity; bool landable = false;
                    foreach (var hit in Physics.RaycastAll(new Vector3(p.x, 600, p.z), Vector3.down, 700, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (!floors.TryGetValue(hit.collider, out bool ground)) continue;
                        if (hit.point.y > best) { best = hit.point.y; landable = ground && hit.normal.y > .8f; }
                    }
                    if (float.IsNegativeInfinity(best)) { best = -1; landable = false; empty++; }
                    else if (landable) land++; else wet++;
                    terrain.Set(x, z, best, landable);
                }
            foreach (var c in temporary) Object.DestroyImmediate(c);
            string path = $"{DreamWorldBuilder.Root}/Flight Terrain.asset";
            var existing = AssetDatabase.LoadAssetAtPath<FlightTerrain>(path);
            if (existing) { EditorUtility.CopySerialized(terrain, existing); Object.DestroyImmediate(terrain); terrain = existing; EditorUtility.SetDirty(existing); }
            else AssetDatabase.CreateAsset(terrain, path);
            Debug.Log($"DREAM_FLIGHT terrain baked: {land} landable, {wet} water/steep, {empty} empty cells");
            return terrain;
        }
    }
}
