using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace TetoPet.Game
{
    /// <summary>
    /// One-finger input for touchscreens, with the mouse as a stand-in in the Editor.
    /// Presses that start on the UI are ignored, so buttons never reach the AR scene.
    /// </summary>
    public static class PointerInput
    {
        static readonly List<RaycastResult> UiHits = new List<RaycastResult>();
        static int pressFrame = -1;
        static bool pressStartedOnUi;

        static Pointer Current => (Pointer)Touchscreen.current ?? Pointer.current;

        public static Vector2 Position => Current != null ? Current.position.ReadValue() : Vector2.zero;

        public static bool IsPressed => Current != null && Current.press.isPressed && !StartedOnUi;

        public static bool WasPressedThisFrame => Current != null && Current.press.wasPressedThisFrame && !StartedOnUi;

        public static bool WasReleasedThisFrame => Current != null && Current.press.wasReleasedThisFrame && !StartedOnUi;

        /// <summary>Whether the current press began over a UI element (checked once per press).</summary>
        static bool StartedOnUi
        {
            get
            {
                var p = Current;
                if (p.press.wasPressedThisFrame && pressFrame != Time.frameCount)
                {
                    pressFrame = Time.frameCount;
                    pressStartedOnUi = IsOverUi(p.position.ReadValue());
                }
                return pressStartedOnUi;
            }
        }

        public static bool IsOverUi(Vector2 screenPosition)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            UiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPosition }, UiHits);
            return UiHits.Count > 0;
        }
    }
}
