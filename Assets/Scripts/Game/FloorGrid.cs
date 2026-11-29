using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Templates.AR;

namespace TetoPet.Game
{
    /// <summary>
    /// The dot grid drawn by the template's ShadowReceiver material, on the detected planes and on the shadow catcher
    /// around the rug. A player setting (saved in PlayerPrefs) fades it out; the shadows stay.
    /// </summary>
    public class FloorGrid : MonoBehaviour
    {
        [SerializeField] ARPlaneManager planeManager;
        [Tooltip("The shadow catcher under and around the rug.")]
        [SerializeField] Renderer shadowCatcher;

        const string Key = "showGrid";
        static readonly int PlaneAlpha = Shader.PropertyToID("_PlaneAlpha");
        Material catcherMaterial;

        public bool Visible
        {
            get => PlayerPrefs.GetInt(Key, 1) == 1;
            set { PlayerPrefs.SetInt(Key, value ? 1 : 0); Apply(); }
        }

        void Awake()
        {
            catcherMaterial = shadowCatcher.material; // an instance: the shared material stays untouched
            Apply();
        }

        void OnEnable() => planeManager.trackablesChanged.AddListener(OnPlanesChanged);
        void OnDisable() => planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
        void OnDestroy() => Destroy(catcherMaterial);

        void OnPlanesChanged(ARTrackablesChangedEventArgs<ARPlane> args)
        {
            foreach (var plane in args.added) ApplyTo(plane);
        }

        void Apply()
        {
            catcherMaterial.SetFloat(PlaneAlpha, Visible ? 1f : 0f);
            foreach (var plane in planeManager.trackables) ApplyTo(plane);
        }

        void ApplyTo(ARPlane plane)
        {
            if (plane.TryGetComponent(out ARPlaneMeshVisualizerFader fader)) fader.SetVisualsImmediate(Visible ? 1f : 0f);
        }
    }
}
