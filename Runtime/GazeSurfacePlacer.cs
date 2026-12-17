using UnityEngine;
using UnityEngine.Events;

namespace GazeSurface
{
    /// <summary>
    /// Places something on a surface using nothing but head rotation: no camera, no plane detection, no taps.
    /// The surface is an imaginary horizontal plane a set distance below the eyes (a table when seated, a counter
    /// when standing). Look down at a spot and hold your gaze there: a ring on the surface draws itself round, and
    /// when it's full, <see cref="onPlaced"/> fires with a pose on that spot, turned to face you.
    ///
    /// The placed pose stays fixed in the world. With 3DoF head tracking it turns with the room as the head turns,
    /// but it can't see the head lean or walk, and slow gyro drift can turn it over time: <see cref="Clear"/> lets
    /// the user place again.
    ///
    /// Waits for <see cref="headPose"/> to be ready first, and reports what to tell the user through
    /// <see cref="onHint"/> (null when nothing needs saying).
    /// </summary>
    public class GazeSurfacePlacer : MonoBehaviour
    {
        [Tooltip("The camera that turns with the head (Camera.main if empty).")]
        public Camera viewCamera;
        [Tooltip("Head tracking to wait for before placing (found on the camera's HeadPoseDriver if empty).")]
        public HeadPoseSource headPose;

        [Header("Surface")]
        [Tooltip("How far the surface is below the eyes (metres). About 0.4 seated at a table, 0.9 standing at one.")]
        public float surfaceBelowEyes = 0.42f;
        [Tooltip("Nearest and furthest spots that count (metres, measured along the floor).")]
        public float minDistance = 0.2f;
        public float maxDistance = 1.0f;
        [Tooltip("Looking down less steeply than this (degrees below the horizon) doesn't count as aiming at the surface.")]
        public float minLookDown = 8.6f;

        [Header("Dwell")]
        [Tooltip("Seconds of holding the gaze on a spot to place there.")]
        public float dwellSeconds = 1.5f;
        [Tooltip("How far the gaze spot may wander during the dwell and still count as holding still (metres).")]
        public float holdRadius = 0.04f;

        [Header("Ring on the surface")]
        public bool showRing = true;
        public float ringRadius = 0.06f;
        public float ringWidth = 0.004f;
        public Color ringColor = new Color(1f, 0.85f, 0.55f);

        [Header("Editor")]
        [Tooltip("In the Editor, place straight away on Play, Default Distance in front (R clears, P places in front again).")]
        public bool placeOnPlayInEditor = true;
        [Tooltip("Where PlaceInFront() puts it (metres in front, along the floor).")]
        public float defaultDistance = 0.55f;
        [Tooltip("Draw a faint surface in the Editor so there's something to look at.")]
        public bool drawSurfaceInEditor = true;
        public Color editorSurfaceColor = new Color(0.11f, 0.07f, 0.05f);

        [Header("Messages")]
        public string placeHint = "Look at the table where it should go, and hold still";

        [Header("Events")]
        [Tooltip("Placed: a pose on the surface, its forward (+Z) pointing away from the viewer, so its -Z side faces them.")]
        public UnityEvent<Pose> onPlaced = new UnityEvent<Pose>();
        [Tooltip("Cleared (Clear()): ready to place again.")]
        public UnityEvent onCleared = new UnityEvent();
        [Tooltip("What to tell the user: the place hint, a head-tracking status message, or null once placed.")]
        public UnityEvent<string> onHint = new UnityEvent<string>();

        bool placed;
        bool pendingEditorPlace;
        bool aiming;
        float surfaceY;
        Vector3 holdCenter;
        float holdTime;
        string lastHint = "\u0000";
        LineRenderer ring;
        GameObject editorSurface;
        const int RingSegments = 48;

        /// <summary>Something has been placed (and not cleared).</summary>
        public bool Placed => placed;
        /// <summary>The last placed pose.</summary>
        public Pose PlacedPose { get; private set; }
        /// <summary>World height of the imaginary surface.</summary>
        public float SurfaceHeight => surfaceY;
        /// <summary>0..1 while holding the gaze on a spot before placing (for a reticle).</summary>
        public float PlaceProgress => placed || !aiming ? 0f : Mathf.Clamp01(holdTime / Mathf.Max(0.01f, dwellSeconds));

        /// <summary>
        /// The eyes' height: the head rig (the camera's parent, i.e. the neck pivot) rather than the camera itself,
        /// which bobs a few centimetres with a neck model as the head looks down.
        /// </summary>
        float EyeHeight => viewCamera.transform.parent != null ? viewCamera.transform.parent.position.y : viewCamera.transform.position.y;

        void Start()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera != null)
            {
                surfaceY = EyeHeight - surfaceBelowEyes;
                if (headPose == null && viewCamera.TryGetComponent<HeadPoseDriver>(out var driver)) headPose = driver.source;
            }
            if (showRing) BuildRing();
#if UNITY_EDITOR
            if (drawSurfaceInEditor) BuildEditorSurface();
            pendingEditorPlace = placeOnPlayInEditor; // next frame, once everything else has started
#endif
        }

        void OnDestroy()
        {
            if (ring != null) { Destroy(ring.sharedMaterial); Destroy(ring.gameObject); }
            if (editorSurface != null) Destroy(editorSurface);
        }

        void Update()
        {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (placed && kb != null && kb.rKey.wasPressedThisFrame) Clear();
            else if (!placed && kb != null && kb.pKey.wasPressedThisFrame) PlaceInFront();
#endif
            if (pendingEditorPlace) { pendingEditorPlace = false; PlaceInFront(); }
            if (placed || viewCamera == null) { ShowRing(false, default, 0f); return; }

            if (headPose != null && headPose.Status != HeadPoseStatus.Ready)
            {
                Hint(headPose.StatusMessage); // not ready (or none): say so, and don't aim yet
                aiming = false; holdTime = 0f; ShowRing(false, default, 0f);
                return;
            }
            Hint(placeHint);

            aiming = GazeOnSurface(out var spot);
            if (!aiming) { holdTime = 0f; ShowRing(false, default, 0f); return; }

            if (holdTime <= 0f || (spot - holdCenter).sqrMagnitude > holdRadius * holdRadius)
            {
                holdCenter = spot; // moved: start holding again from here
                holdTime = 0.0001f;
            }
            else
            {
                holdCenter = Vector3.Lerp(holdCenter, spot, 1f - Mathf.Exp(-Time.deltaTime / 0.3f));
                holdTime += Time.deltaTime;
            }
            ShowRing(true, holdCenter, PlaceProgress);
            if (holdTime >= dwellSeconds) PlaceAt(holdCenter);
        }

        /// <summary>Where the gaze meets the imaginary surface, if it does within reach.</summary>
        public bool GazeOnSurface(out Vector3 spot)
        {
            spot = default;
            if (viewCamera == null) return false;
            var cam = viewCamera.transform;
            var dir = cam.forward;
            if (dir.y > -Mathf.Sin(minLookDown * Mathf.Deg2Rad)) return false; // looking ahead or up
            float t = (surfaceY - cam.position.y) / dir.y;
            spot = cam.position + dir * t;
            var flat = spot - cam.position; flat.y = 0f;
            float d = flat.magnitude;
            return d >= minDistance && d <= maxDistance;
        }

        /// <summary>Places on the surface straight ahead (by heading, not by gaze).</summary>
        public void PlaceInFront()
        {
            if (viewCamera == null) return;
            var cam = viewCamera.transform;
            var flat = cam.forward; flat.y = 0f;
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
            var spot = cam.position + flat.normalized * defaultDistance;
            spot.y = surfaceY;
            PlaceAt(spot);
        }

        /// <summary>Places at a point (its height is put on the surface), turned to face the viewer.</summary>
        public void PlaceAt(Vector3 position)
        {
            position.y = surfaceY;
            placed = true;
            holdTime = 0f;
            ShowRing(false, default, 0f);
            Hint(null);
            PlacedPose = new Pose(position, Quaternion.Euler(0f, FacingViewerYaw(position), 0f));
            onPlaced.Invoke(PlacedPose);
        }

        /// <summary>Forgets the placement so the user can place again (also the cure for gyro drift).</summary>
        public void Clear()
        {
            if (!placed) return;
            placed = false;
            holdTime = 0f;
            lastHint = "\u0000";
            onCleared.Invoke();
        }

        void Hint(string text)
        {
            if (text == lastHint) return;
            lastHint = text;
            onHint.Invoke(text);
        }

        /// <summary>Yaw that points +Z away from the viewer (so the -Z side faces them).</summary>
        float FacingViewerYaw(Vector3 position)
        {
            var away = position - viewCamera.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-6f) away = viewCamera.transform.forward;
            away.y = 0f;
            return away.sqrMagnitude < 1e-8f ? 0f : Quaternion.LookRotation(away.normalized, Vector3.up).eulerAngles.y;
        }

        void BuildRing()
        {
            var go = new GameObject("Gaze Placement Ring") { hideFlags = HideFlags.DontSave };
            ring = go.AddComponent<LineRenderer>();
            ring.useWorldSpace = true;
            ring.loop = false;
            ring.widthMultiplier = ringWidth;
            ring.numCapVertices = 2;
            ring.sharedMaterial = new Material(UnlitShader()) { color = ringColor };
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.enabled = false;
        }

        /// <summary>A circle on the surface at the gaze spot that draws itself round as the dwell fills.</summary>
        void ShowRing(bool show, Vector3 center, float progress)
        {
            if (ring == null) return;
            ring.enabled = show;
            if (!show) return;
            float p = Mathf.Max(0.04f, progress);
            int n = Mathf.Max(2, Mathf.CeilToInt(RingSegments * p) + 1);
            ring.positionCount = n;
            float sweep = p * Mathf.PI * 2f;
            for (int i = 0; i < n; i++)
            {
                float a = sweep * i / (n - 1);
                ring.SetPosition(i, center + new Vector3(Mathf.Sin(a) * ringRadius, 0.001f, Mathf.Cos(a) * ringRadius));
            }
        }

        void BuildEditorSurface()
        {
            editorSurface = GameObject.CreatePrimitive(PrimitiveType.Quad);
            editorSurface.name = "Surface (Editor only)";
            editorSurface.hideFlags = HideFlags.DontSave;
            Destroy(editorSurface.GetComponent<Collider>());
            var cam = viewCamera != null ? viewCamera.transform.position : Vector3.zero;
            editorSurface.transform.SetPositionAndRotation(new Vector3(cam.x, surfaceY - 0.012f, cam.z + 0.55f), Quaternion.Euler(90f, 0f, 0f));
            editorSurface.transform.localScale = new Vector3(1.4f, 0.9f, 1f);
            editorSurface.GetComponent<MeshRenderer>().sharedMaterial = new Material(UnlitShader()) { color = editorSurfaceColor };
        }

        /// <summary>URP's unlit shader, or the built-in pipeline's.</summary>
        static Shader UnlitShader() =>
            Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
    }
}
