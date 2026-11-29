using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

namespace TetoPet.Game
{
    /// <summary>
    /// Lights the scene like the real room: ARCore's estimate of the main light's direction, color and intensity
    /// drives this directional light, and its spherical harmonics drive the ambient light.
    /// The render has no HDR (mobile), so both are capped: a light color above 1 would clip the plush to white.
    /// Values the platform doesn't provide keep the light as authored.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class ARLightEstimation : MonoBehaviour
    {
        [SerializeField] ARCameraManager cameraManager;
        [Tooltip("Multiplier on the estimated main light, to taste.")]
        [SerializeField] float intensityScale = 1f;
        [SerializeField] Vector2 intensityRange = new Vector2(0.25f, 1f);
        [Tooltip("Multiplier on the estimated ambient light.")]
        [SerializeField] float ambientScale = 1f;
        [Tooltip("Brightest the ambient light may get, in any direction.")]
        [SerializeField] float maxAmbient = 0.5f;
        [Tooltip("Seconds to ease toward a new estimate, so the light doesn't flicker.")]
        [SerializeField] float smoothing = 0.3f;
        [Tooltip("Debug: logs the raw estimates once per second (logcat on Android).")]
        [SerializeField] bool logEstimates;

        static readonly Vector3[] AmbientProbeDirections =
            { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        readonly Color[] ambientSamples = new Color[AmbientProbeDirections.Length];

        Light sun;
        Quaternion targetRotation;
        float targetIntensity;
        Color targetColor;
        float nextLog;

        void Awake()
        {
            sun = GetComponent<Light>();
            targetIntensity = sun.intensity;
            targetColor = sun.color;
            targetRotation = transform.rotation;
        }

        void OnEnable() => cameraManager.frameReceived += OnFrame;

        void OnDisable() => cameraManager.frameReceived -= OnFrame;

        void OnFrame(ARCameraFrameEventArgs args)
        {
            var e = args.lightEstimation;
            if (logEstimates && Time.unscaledTime >= nextLog)
            {
                nextLog = Time.unscaledTime + 1f;
                Debug.Log($"[Light] dir {e.mainLightDirection} color {e.mainLightColor} lumens {e.mainLightIntensityLumens} " +
                          $"mainBrightness {e.averageMainLightBrightness} brightness {e.averageBrightness} " +
                          $"correction {e.colorCorrection} ambient {(e.ambientSphericalHarmonics.HasValue ? e.ambientSphericalHarmonics.Value[0, 0] + "," + e.ambientSphericalHarmonics.Value[1, 0] + "," + e.ambientSphericalHarmonics.Value[2, 0] : "-")} " +
                          $"-> intensity {sun.intensity:F2} color {sun.color}");
            }

            if (e.mainLightColor.HasValue)
            {
                // ARCore's color is HDR radiance: remove the energy conservation term and move it to gamma
                // (as in Unity's HDR light estimation sample), then split it into a hue and an intensity.
                var c = (e.mainLightColor.Value / Mathf.PI).gamma;
                float magnitude = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                // Before its first real estimate, ARCore reports a black light pointing straight down: ignore it
                if (magnitude > 1e-4f)
                {
                    targetColor = new Color(c.r / magnitude, c.g / magnitude, c.b / magnitude);
                    targetIntensity = ClampIntensity(magnitude);
                    if (e.mainLightDirection.HasValue)
                        targetRotation = Quaternion.LookRotation(e.mainLightDirection.Value);
                }
            }
            else if (e.mainLightDirection.HasValue)
            {
                targetRotation = Quaternion.LookRotation(e.mainLightDirection.Value);
            }
            else
            {
                if (e.averageBrightness.HasValue)
                    targetIntensity = ClampIntensity(e.averageBrightness.Value);
                if (e.colorCorrection.HasValue)
                    targetColor = e.colorCorrection.Value;
            }

            if (e.ambientSphericalHarmonics.HasValue)
            {
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientProbe = CapAmbient(e.ambientSphericalHarmonics.Value * ambientScale);
            }
        }

        float ClampIntensity(float value) => Mathf.Clamp(value * intensityScale, intensityRange.x, intensityRange.y);

        /// <summary>Scales the ambient light down so that no direction is brighter than <see cref="maxAmbient"/>.</summary>
        SphericalHarmonicsL2 CapAmbient(SphericalHarmonicsL2 sh)
        {
            sh.Evaluate(AmbientProbeDirections, ambientSamples);
            float brightest = 0f;
            foreach (var s in ambientSamples) brightest = Mathf.Max(brightest, s.maxColorComponent);
            return brightest > maxAmbient ? sh * (maxAmbient / brightest) : sh;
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
