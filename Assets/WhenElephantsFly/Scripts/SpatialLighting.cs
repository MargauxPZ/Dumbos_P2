using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WhenElephantsFly
{
    /// <summary>Everything that defines the mood of one place in the dream.</summary>
    [System.Serializable]
    public struct DreamLook
    {
        [Header("Sun")]
        public Vector2 sunAngles;          // x = elevation (pitch), y = azimuth (yaw), degrees
        [ColorUsage(false, true)] public Color sunColor;
        public float sunIntensity;
        public float shadowStrength;
        [Header("Ambient (trilight)")]
        [ColorUsage(false, true)] public Color ambientSky;
        [ColorUsage(false, true)] public Color ambientEquator;
        [ColorUsage(false, true)] public Color ambientGround;
        [Header("Sky")]
        public Color skyTop, skyHorizon, skyBottom;
        public Color skyGlow;
        [Range(0, 4)] public float skyGlowStrength;
        [Header("Fog")]
        public Color fogColor;
        public float fogDensity;
        [Header("Grading")]
        public float exposure;
        public float saturation;
        public float contrast;
        public Color colorFilter;
        public float reflectionIntensity;
        [Header("Clouds")]
        [Range(0, 1)] public float cloudBlend;      // 0 = pure dream gradient, 1 = realistic cloudy sky
        public float cloudExposure;

        public static DreamLook Lerp(DreamLook a, DreamLook b, float t)
        {
            return new DreamLook
            {
                sunAngles = new Vector2(Mathf.Lerp(a.sunAngles.x, b.sunAngles.x, t), Mathf.LerpAngle(a.sunAngles.y, b.sunAngles.y, t)),
                sunColor = Color.Lerp(a.sunColor, b.sunColor, t),
                sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                shadowStrength = Mathf.Lerp(a.shadowStrength, b.shadowStrength, t),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t),
                ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t),
                ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
                skyTop = Color.Lerp(a.skyTop, b.skyTop, t),
                skyHorizon = Color.Lerp(a.skyHorizon, b.skyHorizon, t),
                skyBottom = Color.Lerp(a.skyBottom, b.skyBottom, t),
                skyGlow = Color.Lerp(a.skyGlow, b.skyGlow, t),
                skyGlowStrength = Mathf.Lerp(a.skyGlowStrength, b.skyGlowStrength, t),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
                exposure = Mathf.Lerp(a.exposure, b.exposure, t),
                saturation = Mathf.Lerp(a.saturation, b.saturation, t),
                contrast = Mathf.Lerp(a.contrast, b.contrast, t),
                colorFilter = Color.Lerp(a.colorFilter, b.colorFilter, t),
                reflectionIntensity = Mathf.Lerp(a.reflectionIntensity, b.reflectionIntensity, t),
                cloudBlend = Mathf.Lerp(a.cloudBlend, b.cloudBlend, t),
                cloudExposure = Mathf.Lerp(a.cloudExposure, b.cloudExposure, t),
            };
        }
    }

    /// <summary>
    /// Blends the world's light by position, not time: each <see cref="LightingZone"/> owns a mood,
    /// and the probe point (elephant now, flying camera later) takes a weighted mix.
    /// Walking back to a region brings its light back. Runs in edit mode so screenshots match play.
    /// </summary>
    [ExecuteAlways]
    public class SpatialLighting : MonoBehaviour
    {
        public static readonly List<LightingZone> Zones = new List<LightingZone>();

        [Tooltip("Where the light is sampled. Usually the elephant's travel root.")]
        public Transform probe;
        public Light sun;
        public Volume volume;
        public Material skyMaterial;
        [Tooltip("Mood used where no zone reaches.")]
        public DreamLook fallback;
        [Tooltip("How strongly the nearest place wins over overlapping neighbours (1 = plain average). Higher keeps each region's own mood, blending only near borders.")]
        [Range(1, 8)] public float sharpness = 3;
        [Tooltip("Seconds to settle after crossing into a new mood, so fast flight never flickers.")]
        [Min(0)] public float settleTime = .6f;

        DreamLook current;
        bool hasCurrent;
        ColorAdjustments adjustments;

        static readonly int SkyTop = Shader.PropertyToID("_SkyTop"), SkyHorizon = Shader.PropertyToID("_SkyHorizon"),
            SkyBottom = Shader.PropertyToID("_SkyBottom"), SkyGlow = Shader.PropertyToID("_SkyGlow"),
            SkyGlowStrength = Shader.PropertyToID("_SkyGlowStrength"), CloudBlend = Shader.PropertyToID("_CloudBlend"), CloudExposure = Shader.PropertyToID("_CloudExposure"), SunDir = Shader.PropertyToID("_DreamSunDirection");

        public DreamLook Sample(Vector3 point)
        {
            float total = 0, strongest = 0;
            var weights = new List<(LightingZone zone, float w)>();
            foreach (var zone in Zones)
            {
                if (!zone || !zone.isActiveAndEnabled) continue;
                float raw = zone.Weight(point);
                if (raw <= 0) continue;
                strongest = Mathf.Max(strongest, raw);
                float w = Mathf.Pow(raw, sharpness);      // the nearest place dominates; borders still blend
                weights.Add((zone, w));
                total += w;
            }
            if (total <= 0) return fallback;
            // Sequential blend gives a correct weighted average for every field.
            var look = weights[0].zone.look;
            float acc = weights[0].w;
            for (int i = 1; i < weights.Count; i++)
            {
                acc += weights[i].w;
                look = DreamLook.Lerp(look, weights[i].zone.look, weights[i].w / acc);
            }
            // Fade toward the fallback where zones are weak.
            return DreamLook.Lerp(fallback, look, Mathf.Clamp01(strongest));
        }

        void OnEnable() { hasCurrent = false; }

        void LateUpdate()
        {
            Vector3 point = probe ? probe.position : transform.position;
            var target = Sample(point);
            if (!hasCurrent || !Application.isPlaying || settleTime <= 0) { current = target; hasCurrent = true; }
            else current = DreamLook.Lerp(current, target, 1 - Mathf.Exp(-Time.deltaTime / settleTime));
            Apply(current);
        }

        /// <summary>Force the light to match a point immediately (screenshots, teleports).</summary>
        public void ApplyAt(Vector3 point) { current = Sample(point); hasCurrent = true; Apply(current); }

        void Apply(DreamLook l)
        {
            if (sun)
            {
                sun.transform.rotation = Quaternion.Euler(l.sunAngles.x, l.sunAngles.y, 0);
                sun.color = l.sunColor;
                sun.intensity = l.sunIntensity;
                sun.shadowStrength = l.shadowStrength;
                Shader.SetGlobalVector(SunDir, -sun.transform.forward);
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = l.ambientSky;
            RenderSettings.ambientEquatorColor = l.ambientEquator;
            RenderSettings.ambientGroundColor = l.ambientGround;
            RenderSettings.fog = l.fogDensity > 0;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = l.fogColor;
            RenderSettings.fogDensity = l.fogDensity;
            RenderSettings.reflectionIntensity = l.reflectionIntensity;
            if (skyMaterial)
            {
                skyMaterial.SetColor(SkyTop, l.skyTop);
                skyMaterial.SetColor(SkyHorizon, l.skyHorizon);
                skyMaterial.SetColor(SkyBottom, l.skyBottom);
                skyMaterial.SetColor(SkyGlow, l.skyGlow);
                skyMaterial.SetFloat(SkyGlowStrength, l.skyGlowStrength);
                skyMaterial.SetFloat(CloudBlend, l.cloudBlend);
                skyMaterial.SetFloat(CloudExposure, l.cloudExposure);
            }
            if (volume && volume.profile)
            {
                if (!adjustments) volume.profile.TryGet(out adjustments);
                if (adjustments)
                {
                    adjustments.postExposure.Override(l.exposure);
                    adjustments.saturation.Override(l.saturation);
                    adjustments.contrast.Override(l.contrast);
                    adjustments.colorFilter.Override(l.colorFilter);
                }
            }
        }
    }
}
