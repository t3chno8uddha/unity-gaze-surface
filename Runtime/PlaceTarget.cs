using UnityEngine;

namespace GazeSurface
{
    /// <summary>
    /// The no-code way to use the placer: hides <see cref="target"/> until something is placed, then moves it to the
    /// placed pose and grows it in; hides it again when the placement is cleared. Put it next to a
    /// <see cref="GazeSurfacePlacer"/> (or point <see cref="placer"/> at one) and drop your object into Target.
    /// The target's pivot goes on the surface, so pivot it at its bottom (or set Lift).
    /// </summary>
    public class PlaceTarget : MonoBehaviour
    {
        public GazeSurfacePlacer placer;
        [Tooltip("The object to put on the surface (hidden until placed).")]
        public Transform target;
        [Tooltip("Raise the target this far above the surface (metres), e.g. half its height if its pivot is in its middle.")]
        public float lift;
        [Tooltip("Extra turn around the vertical axis after facing the viewer (degrees).")]
        public float yawOffset;
        [Tooltip("Seconds to grow from nothing to full size when placed (0 = appear at once).")]
        public float growSeconds = 0.35f;

        Vector3 fullScale = Vector3.one;
        float growT = 1f;

        void Awake()
        {
            if (placer == null) placer = GetComponent<GazeSurfacePlacer>();
            if (placer == null) placer = FindAnyObjectByType<GazeSurfacePlacer>();
            if (target != null)
            {
                fullScale = target.localScale;
                if (placer == null || !placer.Placed) target.gameObject.SetActive(false);
            }
            if (placer != null)
            {
                placer.onPlaced.AddListener(OnPlaced);
                placer.onCleared.AddListener(OnCleared);
            }
        }

        void OnDestroy()
        {
            if (placer == null) return;
            placer.onPlaced.RemoveListener(OnPlaced);
            placer.onCleared.RemoveListener(OnCleared);
        }

        void OnPlaced(Pose pose)
        {
            if (target == null) return;
            target.SetPositionAndRotation(pose.position + Vector3.up * lift, pose.rotation * Quaternion.Euler(0f, yawOffset, 0f));
            target.gameObject.SetActive(true);
            growT = growSeconds > 0f ? 0f : 1f;
            target.localScale = fullScale * Ease(growT);
        }

        void OnCleared()
        {
            if (target != null) target.gameObject.SetActive(false);
        }

        void Update()
        {
            if (growT >= 1f || target == null) return;
            growT = Mathf.Min(1f, growT + Time.deltaTime / growSeconds);
            target.localScale = fullScale * Ease(growT);
        }

        /// <summary>Ease-out with a little overshoot.</summary>
        static float Ease(float t)
        {
            const float s = 1.6f;
            t -= 1f;
            return 1f + t * t * ((s + 1f) * t + s);
        }
    }
}
