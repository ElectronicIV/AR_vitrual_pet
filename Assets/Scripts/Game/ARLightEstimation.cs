using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

namespace TetoPet.Game
{
    /// <summary>
    /// Lights the scene like the real room: ARCore's estimate of the main light's direction, color and intensity
    /// drives this directional light, and its spherical harmonics drive the ambient light.
    /// Values the platform doesn't provide keep the light as authored.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class ARLightEstimation : MonoBehaviour
    {
        [SerializeField] ARCameraManager cameraManager;
        [Tooltip("Multiplier on the estimated intensities, to taste.")]
        [SerializeField] float intensityScale = 1f;
        [Tooltip("Seconds to ease toward a new estimate, so the light doesn't flicker.")]
        [SerializeField] float smoothing = 0.3f;

        Light sun;
        float authoredIntensity;
        Color authoredColor;
        Quaternion targetRotation;
        float targetIntensity;
        Color targetColor;

        void Awake()
        {
            sun = GetComponent<Light>();
            authoredIntensity = targetIntensity = sun.intensity;
            authoredColor = targetColor = sun.color;
            targetRotation = transform.rotation;
        }

        void OnEnable() => cameraManager.frameReceived += OnFrame;

        void OnDisable() => cameraManager.frameReceived -= OnFrame;

        void OnFrame(ARCameraFrameEventArgs args)
        {
            var e = args.lightEstimation;
            if (e.mainLightDirection.HasValue)
                targetRotation = Quaternion.LookRotation(e.mainLightDirection.Value);
            if (e.mainLightColor.HasValue)
                targetColor = e.mainLightColor.Value;
            if (e.mainLightIntensityLumens.HasValue)
                targetIntensity = authoredIntensity * Mathf.Clamp(e.averageMainLightBrightness ?? 1f, 0.2f, 2f) * intensityScale;
            else if (e.averageBrightness.HasValue)
                targetIntensity = authoredIntensity * Mathf.Clamp(e.averageBrightness.Value * 2f, 0.2f, 2f) * intensityScale;
            if (e.colorCorrection.HasValue && !e.mainLightColor.HasValue)
                targetColor = authoredColor * e.colorCorrection.Value;
            if (e.ambientSphericalHarmonics.HasValue)
            {
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientProbe = e.ambientSphericalHarmonics.Value;
            }
        }

        void Update()
        {
            float k = smoothing <= 0f ? 1f : 1f - Mathf.Exp(-Time.deltaTime / smoothing);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, k);
            sun.intensity = Mathf.Lerp(sun.intensity, targetIntensity, k);
            sun.color = Color.Lerp(sun.color, targetColor, k);
        }
    }
}
