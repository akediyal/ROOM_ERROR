using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RoomError
{
    /// <summary>
    /// Restrained screen-space treatment for ANOMALY: colour drift, vignette, grain and brief glitch pulses.
    /// Most of the strangeness is in world space (see AnomalyEnvironment); this is only the seasoning.
    /// </summary>
    public sealed class PostFX
    {
        readonly Volume volume;
        readonly Vignette vignette;
        readonly ColorAdjustments color;
        readonly FilmGrain grain;
        readonly ChromaticAberration chroma;
        readonly LensDistortion lens;
        readonly UniversalAdditionalCameraData camData;
        public float Strangeness;
        float pulse, exposureDip;

        public PostFX(Volume v, Camera cam)
        {
            volume = v;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            vignette = profile.Add<Vignette>(true);
            color = profile.Add<ColorAdjustments>(true);
            grain = profile.Add<FilmGrain>(true);
            chroma = profile.Add<ChromaticAberration>(true);
            lens = profile.Add<LensDistortion>(true);
            vignette.smoothness.Override(0.45f);
            grain.type.Override(FilmGrainLookup.Thin2);
            grain.response.Override(0.75f);
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            volume.weight = 1;
            camData = cam.GetComponent<UniversalAdditionalCameraData>();
            SetEnabled(false);
        }

        public void SetEnabled(bool on)
        {
            if (camData != null) camData.renderPostProcessing = on;
            volume.enabled = on;
            if (!on) { Strangeness = 0; pulse = 0; exposureDip = 0; }
        }

        public void Glitch(float strength) => pulse = Mathf.Max(pulse, strength);
        public void Dip(float amount) => exposureDip = Mathf.Max(exposureDip, amount);

        public void Tick(float dt)
        {
            if (!volume.enabled) return;
            float s = Mathf.Clamp01(Strangeness);
            pulse = Mathf.MoveTowards(pulse, 0, dt * 2.5f);
            exposureDip = Mathf.MoveTowards(exposureDip, 0, dt * 1.5f);
            vignette.intensity.Override(0.12f + 0.3f * s + pulse * 0.2f);
            vignette.color.Override(Color.Lerp(Color.black, new Color(0.12f, 0.1f, 0.02f), s));
            color.saturation.Override(-22f * s);
            color.contrast.Override(6f * s);
            color.colorFilter.Override(Color.Lerp(Color.white, new Color(1f, 0.96f, 0.80f), s));
            color.postExposure.Override(-0.15f * s - exposureDip * 2.5f);
            grain.intensity.Override(0.12f + 0.45f * s + pulse * 0.3f);
            chroma.intensity.Override(Mathf.Clamp01(0.05f * s + pulse));
            lens.intensity.Override(-0.25f * pulse);
        }
    }
}
