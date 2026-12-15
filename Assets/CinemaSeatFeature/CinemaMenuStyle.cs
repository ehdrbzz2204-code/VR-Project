using UnityEngine;

namespace CinemaSeatFeature
{
    // Editable defaults stored on CinemaMenu.prefab, not in the scene.
    public sealed class CinemaMenuStyle : MonoBehaviour
    {
        [Header("Menu position and tracking")]
        [Tooltip("Distance in meters from the captured seat/view reference. Changes apply in Play mode.")]
        [Min(0.5f)] public float menuDistance = 1.2f;
        [Tooltip("Overall canvas scale. Lower this if the edges are outside your view.")]
        [Min(0.0001f)] public float menuScale = 0.00105f;
        [Tooltip("Vertical offset from the reference eye height.")]
        public float verticalOffset = -0.05f;
        [Tooltip("Optional head-locked mode. Overrides Follow Rig if enabled.")]
        public bool followHead = false;
        [Tooltip("Follow XR Origin movement and rotation. Both Follow Rig and Follow Head off = world-fixed.")]
        public bool followRig = true;
        [Tooltip("In Follow Rig mode, also follow tracked camera position, but never its local rotation.")]
        public bool followTrackedPosition = true;
        [Tooltip("Keep the menu visible in front of the new seat after moving.")]
        public bool keepMenuOpenAfterMove = true;
        public Color normalSeat = new Color32(62,80,103,255);
        public Color selectedSeat = new Color32(30,123,94,255);
        public Color wheelchairSeat = new Color32(54,99,163,255);
        public Color currentSeat = new Color32(248,192,84,255);
        public Color activeTab = new Color32(36,105,174,255);
        public Color inactiveTab = new Color32(29,42,61,255);
    }
}
