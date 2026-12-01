using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WhenElephantsFly.Flight
{
    /// <summary>
    /// Research data for "translating human movement into an incompatible nonhuman body".
    /// Per session, in Recordings/Flight (next to Assets in the editor; the app's data folder in a build):
    ///   flight_&lt;stamp&gt;.csv          timestamped samples (default 20 Hz): derived body signals, arm angles, gestures,
    ///                                vocal pitch and confidence, elephant pose, altitude, velocities, state, sources;
    ///   flight_&lt;stamp&gt;_events.jsonl  one JSON object per event (take-off, landing, collision, tracking lost/regained,
    ///                                state changes, calibration);
    ///   flight_&lt;stamp&gt;_summary.json  totals when the session ends.
    /// No audio is recorded: only the pitch estimate and its confidence. Optional raw 2D landmarks (off by default).
    /// F5 starts / stops recording.
    /// </summary>
    [DefaultExecutionOrder(600)]
    public class FlightRecorder : MonoBehaviour
    {
        public ElephantFlight flight;
        public FlightInputHub hub;
        public bool recordOnStart = true;
        [Range(1, 60)] public float samplesPerSecond = 20;
        [Tooltip("Also write P1's raw 2D landmarks (image coordinates) in each row.")]
        public bool includeRawLandmarks;
        public string folder = "";

        public bool Recording { get; private set; }
        public string CurrentFile { get; private set; } = "";
        public int Rows { get; private set; }

        StreamWriter csv, events;
        float nextSample, startTime, airborneSince = -1, airTime;
        bool lastTracking = true, subscribed;
        int takeoffs, landings, collisions, interruptions;
        string stamp;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        void Start() { if (recordOnStart) Begin(); }

        void OnDisable() => End();
        void OnApplicationQuit() => End();

        public string Folder()
        {
            if (!string.IsNullOrEmpty(folder)) return folder;
            string root = Application.isEditor ? Directory.GetParent(Application.dataPath).FullName : Application.persistentDataPath;
            return Path.Combine(root, "Recordings", "Flight");
        }

        public void Begin()
        {
            if (Recording && csv != null) return;   // (after a script reload in the editor "Recording" can survive without its files)
            Directory.CreateDirectory(Folder());
            stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv);
            CurrentFile = Path.Combine(Folder(), $"flight_{stamp}.csv");
            csv = new StreamWriter(CurrentFile, false, new UTF8Encoding(false));
            events = new StreamWriter(Path.Combine(Folder(), $"flight_{stamp}_events.jsonl"), false, new UTF8Encoding(false));
            csv.WriteLine(Header());
            Recording = true; Rows = 0;
            startTime = Time.realtimeSinceStartup; nextSample = 0;
            takeoffs = landings = collisions = interruptions = 0; airTime = 0; airborneSince = -1;
            if (flight && !subscribed) { flight.Event += OnFlightEvent; subscribed = true; }
            Log("session", "start", "");
        }

        public void End()
        {
            if (!Recording) return;
            if (csv == null) { Recording = false; return; }
            Log("session", "end", "");
            if (airborneSince >= 0) airTime += Time.realtimeSinceStartup - airborneSince;
            float duration = Time.realtimeSinceStartup - startTime;
            var summary = new StringBuilder();
            summary.Append("{\n");
            summary.Append($"  \"file\": \"{Path.GetFileName(CurrentFile)}\",\n");
            summary.Append($"  \"durationSeconds\": {duration.ToString("F2", Inv)},\n");
            summary.Append($"  \"airborneSeconds\": {airTime.ToString("F2", Inv)},\n");
            summary.Append($"  \"rows\": {Rows},\n  \"takeoffs\": {takeoffs},\n  \"landings\": {landings},\n");
            summary.Append($"  \"collisions\": {collisions},\n  \"trackingInterruptions\": {interruptions},\n");
            summary.Append($"  \"audioStored\": false\n}}\n");
            File.WriteAllText(Path.Combine(Folder(), $"flight_{stamp}_summary.json"), summary.ToString());
            csv?.Flush(); csv?.Close(); events?.Flush(); events?.Close();
            csv = null; events = null;
            Recording = false;
            if (flight && subscribed) { flight.Event -= OnFlightEvent; subscribed = false; }
        }

        void OnFlightEvent(string kind, string detail)
        {
            if (kind == "takeoff") { takeoffs++; airborneSince = Time.realtimeSinceStartup; }
            if (kind == "landed") { landings++; if (airborneSince >= 0) { airTime += Time.realtimeSinceStartup - airborneSince; airborneSince = -1; } }
            if (kind == "collision") collisions++;
            Log("flight", kind, detail);
        }

        public void Log(string source, string kind, string detail)
        {
            if (events == null) return;
            float t = Time.realtimeSinceStartup - startTime;
            events.WriteLine($"{{\"t\": {t.ToString("F3", Inv)}, \"source\": \"{source}\", \"event\": \"{kind}\", \"detail\": \"{Escape(detail)}\"}}");
        }

        static string Escape(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.f5Key.wasPressedThisFrame) { if (Recording) End(); else Begin(); }
            if (!Recording || csv == null || !flight) return;
            var body = hub ? hub.body : null;
            bool tracking = body && body.Fresh;
            if (lastTracking && !tracking) { interruptions++; Log("tracking", "lost", ""); }
            if (!lastTracking && tracking) Log("tracking", "regained", "");
            lastTracking = tracking;
            float t = Time.realtimeSinceStartup - startTime;
            if (t < nextSample) return;
            nextSample = t + 1 / samplesPerSecond;
            WriteRow(t);
        }

        /// <summary>Writes one row now (tests drive the recorder without the play loop).</summary>
        public void SampleNow() { if (Recording && csv != null && flight) WriteRow(Time.realtimeSinceStartup - startTime); }

        string Header()
        {
            var h = "t,state,x,y,z,heading,altitude,floor,landable,speed,vertical_speed,bank_state,takeoff_charge," +
                    "body_source,tracking,flap,flap_rate,flap_cycles,glide,bank_in,lean_in,brake,gesture," +
                    "l_elevation,l_elbow,l_wrist,r_elevation,r_elbow,r_wrist,shoulder_tilt_deg,torso_lean_deg,hips_visible," +
                    "voice_source,voice,pitch_norm,vertical_cmd,pitch_hz,pitch_raw_hz,pitch_confidence,voice_rms,collisions";
            if (includeRawLandmarks)
                foreach (var n in new[] { "nose", "l_shoulder", "r_shoulder", "l_elbow", "r_elbow", "l_wrist", "r_wrist", "l_hip", "r_hip" })
                    h += $",{n}_x,{n}_y,{n}_vis";
            return h;
        }

        void WriteRow(float t)
        {
            var i = flight.LastIntent;
            var body = hub ? hub.body : null;
            var voice = hub ? hub.voice : null;
            var p = flight.transform.position;
            var sb = new StringBuilder(512);
            void F(float v, string fmt = "F3") { sb.Append(','); sb.Append(v.ToString(fmt, Inv)); }
            void S(string v) { sb.Append(','); sb.Append((v ?? "").Replace(",", ";")); }
            void B(bool v) { sb.Append(','); sb.Append(v ? '1' : '0'); }
            sb.Append(t.ToString("F3", Inv));
            S(flight.State.ToString());
            F(p.x); F(p.y); F(p.z); F(flight.Heading, "F1"); F(flight.Altitude); F(flight.Floor); B(flight.FloorLandable);
            F(flight.Speed); F(flight.VerticalSpeed); F(flight.Bank); F(flight.TakeoffCharge);
            S(hub ? hub.BodySource : "none"); B(i.tracking); F(i.flap); F(i.flapRate); sb.Append(',').Append(i.flapCycles);
            F(i.glide); F(i.bank); F(i.lean); B(i.brake); S(i.gesture);
            F(i.left.elevation, "F1"); F(i.left.elbow, "F1"); F(i.left.wrist, "F1");
            F(i.right.elevation, "F1"); F(i.right.elbow, "F1"); F(i.right.wrist, "F1");
            F(body ? body.ShoulderTiltDegrees : 0, "F2"); F(body ? body.TorsoLeanDegrees : 0, "F2"); B(body && body.HipsVisible);
            S(hub ? hub.VoiceSource : "none"); B(i.voice); F(i.pitch); F(i.vertical);
            F(voice ? voice.Hz : 0, "F1"); F(voice ? voice.RawHz : 0, "F1"); F(voice ? voice.Confidence : 0); F(voice ? voice.Rms : 0, "F4");
            sb.Append(',').Append(flight.Collisions);
            if (includeRawLandmarks)
            {
                var lm = body ? body.LastImageLandmarks : null;
                for (int k = 0; k < 9; k++)
                {
                    bool ok = lm != null && lm.Length >= (k + 1) * 4;
                    F(ok ? lm[k * 4] : 0, "F4"); F(ok ? lm[k * 4 + 1] : 0, "F4"); F(ok ? lm[k * 4 + 3] : 0, "F2");
                }
            }
            csv.WriteLine(sb.ToString());
            Rows++;
            if (Rows % 100 == 0) { csv.Flush(); events.Flush(); }
        }
    }
}
