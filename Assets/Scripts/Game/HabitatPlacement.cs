using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace TetoPet.Game
{
    /// <summary>
    /// Places the habitat (the rug and everything on it) on a real horizontal surface.
    /// While placing, a see-through preview follows the screen center on detected planes; a tap places it.
    /// The habitat is then parented to an anchor attached to the plane, and plane detection stops:
    /// it saves battery and planes stop drifting. <see cref="BeginPlacement"/> starts over ("Move rug").
    /// In the Editor without AR, a virtual floor below the camera stands in for the planes.
    /// </summary>
    public class HabitatPlacement : MonoBehaviour
    {
        [SerializeField] ARRaycastManager raycastManager;
        [SerializeField] ARPlaneManager planeManager;
        [SerializeField] ARAnchorManager anchorManager;
        [SerializeField] Camera arCamera;

        [Tooltip("The rug and everything on it.")]
        [SerializeField] Transform habitat;
        [Tooltip("See-through copy of the rug shown where it would be placed.")]
        [SerializeField] Transform preview;

        [Tooltip("Size of the habitat and its preview. 1 is the models' size (Teto 16 cm tall, rug 41 × 55 cm).")]
        [SerializeField] float habitatScale = 2f;
        [Tooltip("Farther surfaces are refused, to keep the habitat at a believable scale. " +
                 "At scale 2 the rug is floor-sized: a phone held standing is about 1.5 m from the floor.")]
        [SerializeField] float maxDistance = 3f;
        [Tooltip("Editor without AR: height of the virtual floor below the camera.")]
        [SerializeField] float editorFloorDepth = 0.6f;

        public bool IsPlaced { get; private set; }
        public bool HasTarget { get; private set; }

        public event Action Placed;
        public event Action PlacementStarted;

        static readonly List<ARRaycastHit> Hits = new List<ARRaycastHit>();
        Pose targetPose;
        ARPlane targetPlane;
        ARAnchor anchor;

        void Awake() => habitat.localScale = preview.localScale = Vector3.one * habitatScale;

        void Start() => BeginPlacement();

        public void BeginPlacement()
        {
            IsPlaced = false;
            habitat.gameObject.SetActive(false);
            SetPlaneDetection(true);
            PlacementStarted?.Invoke();
        }

        void Update()
        {
            if (IsPlaced) return;
            HasTarget = FindTarget(out targetPose, out targetPlane);
            preview.gameObject.SetActive(HasTarget);
            if (!HasTarget) return;
            preview.SetPositionAndRotation(targetPose.position, targetPose.rotation);
            if (PointerInput.WasPressedThisFrame) Place();
        }

        bool FindTarget(out Pose pose, out ARPlane plane)
        {
            plane = null;
            pose = default;
            var center = new Vector2(Screen.width / 2f, Screen.height / 2f);
            if (IsArRunning)
            {
                if (!raycastManager.Raycast(center, Hits, TrackableType.PlaneWithinPolygon)) return false;
                foreach (var hit in Hits)
                {
                    var p = planeManager.GetPlane(hit.trackableId);
                    if (p == null || p.alignment != PlaneAlignment.HorizontalUp || hit.distance > maxDistance) continue;
                    plane = p;
                    pose = new Pose(hit.pose.position, FacingCamera(hit.pose.position));
                    return true;
                }
                return false;
            }
            // Editor fallback: a virtual floor below the camera
            var ray = arCamera.ScreenPointToRay(center);
            var floor = new Plane(Vector3.up, arCamera.transform.position + Vector3.down * editorFloorDepth);
            if (!floor.Raycast(ray, out float d) || d > maxDistance + editorFloorDepth) return false;
            var point = ray.GetPoint(d);
            pose = new Pose(point, FacingCamera(point));
            return true;
        }

        static bool IsArRunning => ARSession.state >= ARSessionState.SessionInitializing;

        /// <summary>Upright, with the habitat's front (+Z) turned toward the camera.</summary>
        Quaternion FacingCamera(Vector3 position)
        {
            var toCamera = arCamera.transform.position - position;
            toCamera.y = 0f;
            return toCamera.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(toCamera.normalized, Vector3.up);
        }

        void Place()
        {
            if (anchor != null)
            {
                habitat.SetParent(null, true);
                Destroy(anchor.gameObject);
                anchor = null;
            }
            if (targetPlane != null) anchor = anchorManager.AttachAnchor(targetPlane, targetPose);
            if (anchor != null)
            {
                habitat.SetParent(anchor.transform, false);
                habitat.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                // AttachAnchor keeps the pose's rotation only if the platform allows it: face the camera again
                habitat.rotation = targetPose.rotation;
            }
            else
            {
                habitat.SetParent(null, false);
                habitat.SetPositionAndRotation(targetPose.position, targetPose.rotation);
            }
            habitat.gameObject.SetActive(true);
            preview.gameObject.SetActive(false);
            SetPlaneDetection(false);
            IsPlaced = true;
            Placed?.Invoke();
        }

        void SetPlaneDetection(bool on)
        {
            if (planeManager == null) return;
            planeManager.enabled = on;
            foreach (var plane in planeManager.trackables) plane.gameObject.SetActive(on);
        }
    }
}
