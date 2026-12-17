using UnityEngine;

namespace GazeSurface
{
    /// <summary>
    /// Turns the camera with the head (3DoF). The camera stays at the rig's position; there's no positional
    /// tracking: whatever is placed stays put relative to the head's position (see GazeSurfacePlacer).
    /// If the glasses' SDK drives its own camera, disable this and point the other components at that camera.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class HeadPoseDriver : MonoBehaviour
    {
        public HeadPoseSource source;
        [Tooltip("Optional: small neck model, so the eyes move a little forward and up as the head turns (metres).")]
        public Vector3 neckToEyes = new Vector3(0f, 0.08f, 0.08f);
        public bool useNeckModel = true;

        Vector3 basePosition;

        void Awake() => basePosition = transform.localPosition;

        void LateUpdate() => Apply();
        void Update() => Apply(); // before others read the camera this frame

        void Apply()
        {
            if (source == null || !source.TryGetRotation(out var r)) return;
            transform.localRotation = r;
            transform.localPosition = useNeckModel ? basePosition - neckToEyes + r * neckToEyes : basePosition;
        }
    }
}
