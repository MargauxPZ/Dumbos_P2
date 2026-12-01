using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using UnityEngine;

namespace DigiPhant
{
    // MediaPipe owns camera capture; Unity displays its local JPEG preview.
    public class DigiPhantCameraPreview : MonoBehaviour
    {
        public bool autoStartBridge = true;
        [Range(0, 8)] public int cameraIndex;
        public bool showPreview = true;
        [Tooltip("macOS editor: run the camera bridge in Terminal, which can ask for camera access (Unity Hub cannot).")]
        public bool launchThroughTerminal = true;
        public string Status { get; private set; } = "Starting camera...";
        public bool HasLiveFrame => texture != null && Time.realtimeSinceStartup - lastFrame < 2;
        public Texture2D PreviewTexture => HasLiveFrame ? texture : null;
        DigiPhantController controller;
        UdpClient receiver;
        Process ownedBridge;
        int terminalPid;
        float nextPidCheck;
        Texture2D texture;
        float lastFrame = -1000;
        float startAfter;
        float nextRead;
        bool startAttempted;
        string bridgeOutput = "";
        readonly object outputLock = new object();

        void OnEnable()
        {
            if (!Application.isPlaying || Application.isBatchMode) return;
            BeginPreview();
        }
        public void BeginPreview()
        {
            StopPreview();
            controller = GetComponent<DigiPhantController>();
            if (controller == null) { Status = "Missing elephant controls"; return; }
            try
            {
                receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, controller.port + 2));
                receiver.Client.Blocking = false;
                nextRead = 0;
                startAfter = Time.realtimeSinceStartup + 1;
                startAttempted = false;
                Status = "Connecting to camera...";
            }
            catch (Exception e) when (e is SocketException || e is ArgumentOutOfRangeException)
            { Status = "Preview could not start: " + e.Message; }
        }
        public bool AcceptJpeg(byte[] bytes, float now)
        {
            if (bytes == null || bytes.Length < 4 || bytes.Length > 60000 || bytes[0] != 0xff || bytes[1] != 0xd8) return false;
            if (texture == null) texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!ImageConversion.LoadImage(texture, bytes, false)) return false;
            lastFrame = now;
            Status = "Live camera";
            return true;
        }
        public void PollPreview(float now)
        {
            if (receiver == null) return;
            try
            {
                byte[] latest = null;
                var sender = new IPEndPoint(IPAddress.Loopback, 0);
                for (int i = 0; i < 32 && receiver.Available > 0; i++) latest = receiver.Receive(ref sender);
                if (latest != null) AcceptJpeg(latest, now);
            }
            catch (SocketException e) { Status = "Preview connection: " + e.Message; }
        }
        void Update()
        {
            if (receiver == null) return;
            float now = Time.realtimeSinceStartup;
            if (now >= nextRead) { PollPreview(now); nextRead = now + .08f; }
            if (!startAttempted && now >= startAfter)
            {
                startAttempted = true;
                if (autoStartBridge && !HasLiveFrame && !Application.isBatchMode) LaunchBridge();
            }
            if (ownedBridge != null && ownedBridge.HasExited)
            {
                string detail;
                lock (outputLock) detail = bridgeOutput;
                Status = "Camera stopped. Check camera permission or close an old tracking window, then Retry.";
                if (!string.IsNullOrWhiteSpace(detail)) UnityEngine.Debug.LogWarning("DigiPhant camera bridge: " + detail);
                ownedBridge.Dispose();
                ownedBridge = null;
            }
            else if (texture != null && !HasLiveFrame) Status = "Camera feed interrupted";
#if UNITY_EDITOR_OSX
            if (startAttempted) WatchTerminalBridge(now);
#endif
        }
        void LaunchBridge()
        {
#if UNITY_EDITOR
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../DigiPhantStarter/Tracking"));
            string executable = Path.Combine(folder, Application.platform == RuntimePlatform.WindowsEditor
                ? ".venv/Scripts/python.exe" : ".venv/bin/python");
            if (!File.Exists(executable) || !File.Exists(Path.Combine(folder, "pose_landmarker_full.task")))
            { Status = "Camera setup needed: follow DigiPhantStarter/README.md section 3."; return; }
            // WorkingDirectory makes all arguments fixed filenames or validated integers.
            string arguments = "-u bridge.py --no-window --people " + controller.performerCount +
                " --camera " + Mathf.Clamp(cameraIndex, 0, 8) + " --port " + controller.port;
#if UNITY_EDITOR_OSX
            if (launchThroughTerminal) { LaunchInTerminal(folder, arguments); return; }
#endif
            try
            {
                lock (outputLock) bridgeOutput = "";
                var info = new ProcessStartInfo(executable, arguments)
                {
                    WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                ownedBridge = new Process { StartInfo = info };
                ownedBridge.OutputDataReceived += CaptureOutput;
                ownedBridge.ErrorDataReceived += CaptureOutput;
                ownedBridge.Start();
                ownedBridge.BeginOutputReadLine();
                ownedBridge.BeginErrorReadLine();
                Status = "Opening webcam — allow camera access if prompted";
            }
            catch (Exception e)
            {
                ownedBridge?.Dispose(); ownedBridge = null;
                Status = "Camera launch failed: " + e.Message;
            }
#else
            Status = "Start the camera bridge on this computer.";
#endif
        }
#if UNITY_EDITOR_OSX
        // macOS asks the app that launched Unity (Unity Hub) for camera access, and Unity Hub cannot ask, so a
        // bridge started by Unity is killed on the spot. Terminal can ask: the bridge runs in a Terminal window.
        [DllImport("libc", SetLastError = true)] static extern int kill(int pid, int sig);
        [DllImport("libc", SetLastError = true)] static extern int chmod(string path, int mode);
        string TerminalFile(string name) => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp", name));

        void LaunchInTerminal(string folder, string arguments)
        {
            StopTerminalBridge();
            string script = TerminalFile("digiphant-bridge.command"), pidFile = TerminalFile("digiphant-bridge.pid");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(script));
                File.WriteAllText(script,
                    "#!/bin/bash\n" +
                    "# Started by Unity's camera preview. Closes itself when Unity stops it.\n" +
                    "cd '" + folder.Replace("'", "'\\''") + "' || exit 1\n" +
                    ".venv/bin/python " + arguments + " &\n" +
                    "echo $! > '" + pidFile.Replace("'", "'\\''") + "'\n" +
                    "wait $!; code=$?\n" +
                    "[ $code -eq 0 ] || [ $code -eq 143 ] && exit 0\n" +
                    "echo; echo \"Camera bridge stopped (exit $code). Fix the error above, then press Retry in Unity.\"\n");
                chmod(script, 0x1ED);   // 0755
                File.Delete(pidFile);
                Process.Start(new ProcessStartInfo("/usr/bin/open", "-g -a Terminal \"" + script + "\"") { UseShellExecute = false })?.Dispose();
                terminalPid = 0; nextPidCheck = Time.realtimeSinceStartup + 1;
                Status = "Camera opening in a Terminal window: allow camera access for Terminal if asked";
            }
            catch (Exception e) { Status = "Camera launch failed: " + e.Message; }
        }

        void WatchTerminalBridge(float now)
        {
            if (now < nextPidCheck) return;
            nextPidCheck = now + 1;
            if (terminalPid == 0)
            {
                string pidFile = TerminalFile("digiphant-bridge.pid");
                if (File.Exists(pidFile)) int.TryParse(File.ReadAllText(pidFile).Trim(), out terminalPid);
                return;
            }
            if (kill(terminalPid, 0) != 0)
            {
                terminalPid = 0;
                Status = "Camera stopped. See the Terminal window for the error, then Retry.";
            }
        }

        void StopTerminalBridge()
        {
            int pid = terminalPid;
            string pidFile = TerminalFile("digiphant-bridge.pid");
            if (pid == 0 && File.Exists(pidFile)) int.TryParse(File.ReadAllText(pidFile).Trim(), out pid);
            if (pid > 0) kill(pid, 15);   // SIGTERM
            terminalPid = 0;
            try { File.Delete(pidFile); } catch (IOException) { }
        }
#endif
        void CaptureOutput(object sender, DataReceivedEventArgs args)
        {
            if (args.Data == null) return;
            lock (outputLock)
            {
                bridgeOutput += args.Data + "\n";
                if (bridgeOutput.Length > 4000) bridgeOutput = bridgeOutput.Substring(bridgeOutput.Length - 4000);
            }
        }
        public void StopPreview()
        {
            receiver?.Close(); receiver = null;
            if (ownedBridge != null)
            {
                try { if (!ownedBridge.HasExited) ownedBridge.Kill(); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                ownedBridge.Dispose(); ownedBridge = null;
            }
#if UNITY_EDITOR_OSX
            StopTerminalBridge();
#endif
            if (texture != null)
            {
                if (Application.isPlaying) Destroy(texture);
                else DestroyImmediate(texture);
            }
            texture = null;
            lastFrame = -1000;
        }
        void OnDisable() => StopPreview();
        public void DrawInline(float width)
        {
            if (!showPreview) return;
            if (HasLiveFrame)
            {
                Rect picture = GUILayoutUtility.GetRect(width, width * texture.height / texture.width, GUILayout.ExpandWidth(true));
                GUI.DrawTexture(picture, texture, ScaleMode.ScaleToFit);
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label(Status, new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 11 });
            if (GUILayout.Button("Retry", GUILayout.Width(54))) BeginPreview();
            GUILayout.EndHorizontal();
        }
        void OnGUI()
        {
            if (!showPreview || (controller != null && controller.showControls)) return;
            float width = Mathf.Clamp(Screen.width * .2f, 160, 280);
            if (HasLiveFrame)
            {
                float height = width * texture.height / texture.width;
                GUI.DrawTexture(new Rect(Screen.width - width - 12, 12, width, height), texture, ScaleMode.StretchToFill);
                return;
            }
            var labelStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 11, alignment = TextAnchor.UpperRight };
            GUI.Label(new Rect(Screen.width - width - 12, 12, width, 40), Status, labelStyle);
            if (GUI.Button(new Rect(Screen.width - 66, 54, 54, 24), "Retry")) BeginPreview();
        }
    }
}
