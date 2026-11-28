using UnityEngine;
using UnityEngine.Rendering;

namespace WhenElephantsFly
{
    /// <summary>
    /// Uses the dream world's own URP assets while this scene is loaded, and restores the project's
    /// asset when it unloads, so the DigiPhant and course scenes keep their original rendering.
    /// Demo = smooth beside MediaPipe on an M1. Portfolio = expensive, for stills only. F9 toggles in Play.
    /// </summary>
    [ExecuteAlways]
    public class DreamRenderSettings : MonoBehaviour
    {
        public enum Quality { Demo, Portfolio }
        public Quality quality = Quality.Demo;
        public RenderPipelineAsset demo;
        public RenderPipelineAsset portfolio;
        public int targetFrameRate = 60;

        RenderPipelineAsset previous;
        bool applied;

        void OnEnable() { Apply(); }

        public void Apply()
        {
            if (!applied) { previous = QualitySettings.renderPipeline; applied = true; }
            var asset = quality == Quality.Portfolio && portfolio ? portfolio : demo;
            if (asset) QualitySettings.renderPipeline = asset;
            if (Application.isPlaying) { Application.targetFrameRate = targetFrameRate; QualitySettings.vSyncCount = 0; }
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f9Key.wasPressedThisFrame)
            {
                quality = quality == Quality.Demo ? Quality.Portfolio : Quality.Demo;
                Apply();
            }
        }

        void OnDisable()
        {
            if (applied) QualitySettings.renderPipeline = previous;
            applied = false;
        }
    }
}
