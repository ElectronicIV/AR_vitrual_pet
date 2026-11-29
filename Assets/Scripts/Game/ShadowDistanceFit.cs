using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TetoPet.Game
{
    /// <summary>
    /// Fits the main light's shadow distance to the habitat every frame, so the one shadow map covers only the rug
    /// and its texels get smaller as the camera comes closer: the next best thing to a shadow map per object.
    /// The distance moves in steps, because each change of size makes shadow edges shimmer for a frame.
    /// The render pipeline asset's value is restored when disabled (it would otherwise be saved in the Editor).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ShadowDistanceFit : MonoBehaviour
    {
        [Tooltip("The first active one is fitted (the placed habitat, else the placement preview).")]
        [SerializeField] Transform[] targets;
        [Tooltip("Radius around the target that must keep its shadows, before the target's scale (the rug is 0.41 × 0.55).")]
        [SerializeField] float radius = 0.35f;
        [SerializeField] float minDistance = 0.5f;
        [SerializeField] float maxDistance = 4f;
        [SerializeField] float step = 0.1f;

        UniversalRenderPipelineAsset asset;
        float authoredDistance;

        void OnEnable()
        {
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null) authoredDistance = asset.shadowDistance;
        }

        void OnDisable()
        {
            if (asset != null) asset.shadowDistance = authoredDistance;
        }

        void LateUpdate()
        {
            if (asset == null) return;
            foreach (var target in targets)
            {
                if (target == null || !target.gameObject.activeInHierarchy) continue;
                float needed = Vector3.Distance(transform.position, target.position) + radius * target.lossyScale.x;
                // Shadows fade out over the last part of the distance (the cascade border): keep the rug before it
                needed /= 1f - Mathf.Clamp(asset.cascadeBorder, 0f, 0.5f);
                float distance = Mathf.Clamp(Mathf.Ceil(needed / step) * step, minDistance, maxDistance);
                if (!Mathf.Approximately(distance, asset.shadowDistance)) asset.shadowDistance = distance;
                return;
            }
        }
    }
}
