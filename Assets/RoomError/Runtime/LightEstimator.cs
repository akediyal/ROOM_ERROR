using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

namespace RoomError
{
    /// <summary>Applies ARCore light estimation (main light direction/intensity/colour, ambient SH) so furniture matches the room.</summary>
    public sealed class LightEstimator : MonoBehaviour
    {
        public ARCameraManager CameraManager;
        public Light MainLight;
        public bool Active { get; private set; }
        float baseIntensity;

        void OnEnable()
        {
            baseIntensity = MainLight.intensity;
            if (CameraManager != null) CameraManager.frameReceived += OnFrame;
        }

        void OnDisable()
        {
            if (CameraManager != null) CameraManager.frameReceived -= OnFrame;
        }

        void OnFrame(ARCameraFrameEventArgs args)
        {
            var le = args.lightEstimation;
            bool any = false;
            if (le.averageMainLightBrightness.HasValue)
            {
                MainLight.intensity = Mathf.Lerp(MainLight.intensity, baseIntensity * Mathf.Clamp(le.averageMainLightBrightness.Value * 1.6f, 0.35f, 1.6f), 0.2f);
                any = true;
            }
            else if (le.averageBrightness.HasValue)
            {
                MainLight.intensity = Mathf.Lerp(MainLight.intensity, baseIntensity * Mathf.Clamp(le.averageBrightness.Value * 2.2f, 0.35f, 1.6f), 0.2f);
                any = true;
            }

            if (le.colorCorrection.HasValue)
            {
                var c = le.colorCorrection.Value;
                float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b), 0.001f);
                MainLight.color = Color.Lerp(MainLight.color, new Color(c.r / m, c.g / m, c.b / m), 0.2f);
                any = true;
            }
            else if (le.mainLightColor.HasValue)
            {
                var c = le.mainLightColor.Value;
                float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b), 0.001f);
                MainLight.color = Color.Lerp(MainLight.color, new Color(c.r / m, c.g / m, c.b / m), 0.2f);
                any = true;
            }

            if (le.mainLightDirection.HasValue)
            {
                var d = le.mainLightDirection.Value;
                // Keep shadows readable: never let the estimated light graze the floor.
                if (d.y > -0.4f) d.y = -0.4f;
                MainLight.transform.rotation = Quaternion.Slerp(MainLight.transform.rotation, Quaternion.LookRotation(d.normalized), 0.15f);
                any = true;
            }

            if (le.ambientSphericalHarmonics.HasValue)
            {
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientProbe = le.ambientSphericalHarmonics.Value;
                any = true;
            }
            else if (le.averageBrightness.HasValue)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                float b = Mathf.Clamp(le.averageBrightness.Value, 0.2f, 1f);
                RenderSettings.ambientLight = new Color(b, b, b) * 0.9f;
            }
            Active = any;
        }
    }
}
