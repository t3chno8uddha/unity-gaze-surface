using UnityEngine;
using UnityEngine.UI;

namespace GazeSurface
{
    /// <summary>
    /// A head-locked dot in the middle of the view, so the user knows where they're aiming, with a ring around it
    /// that fills while they hold still on a spot (<see cref="GazeSurfacePlacer.PlaceProgress"/>). Optionally shows
    /// the placer's hints (what to do, or why tracking isn't ready) in a Text under it.
    /// Use <see cref="Create"/> to build one in code, or set up the Images yourself.
    /// </summary>
    public class GazeReticle : MonoBehaviour
    {
        public GazeSurfacePlacer placer;
        public Image dot;
        public Image ring;
        [Tooltip("Optional: shows the placer's hints.")]
        public Text hint;
        public Color idle = new Color(1f, 0.95f, 0.85f, 0.45f);
        public Color active = new Color(1f, 0.85f, 0.55f, 0.95f);
        [Tooltip("Hide the dot once something is placed.")]
        public bool hideWhenPlaced = true;

        void Awake()
        {
            if (placer == null) placer = FindAnyObjectByType<GazeSurfacePlacer>();
            if (placer != null) placer.onHint.AddListener(ShowHint);
            ShowHint(null);
        }

        void OnDestroy()
        {
            if (placer != null) placer.onHint.RemoveListener(ShowHint);
        }

        void ShowHint(string text)
        {
            if (hint == null) return;
            hint.text = text ?? "";
            hint.enabled = !string.IsNullOrEmpty(text);
        }

        void Update()
        {
            float progress = placer != null ? placer.PlaceProgress : 0f;
            bool visible = !(hideWhenPlaced && placer != null && placer.Placed);
            if (dot != null)
            {
                dot.enabled = visible;
                dot.color = Color.Lerp(idle, active, progress > 0f ? 1f : 0f);
            }
            if (ring != null)
            {
                ring.fillAmount = progress;
                ring.enabled = visible && progress > 0.001f;
                ring.color = active;
            }
        }

        /// <summary>
        /// Builds a screen-space reticle (dot, ring and, if a font is given, a hint line under it).
        /// Pass a round sprite (e.g. the editor's built-in "UI/Skin/Knob.psd"); without one the dot is square.
        /// </summary>
        public static GazeReticle Create(GazeSurfacePlacer placer, Sprite round = null, Font font = null, int sortingOrder = 100)
        {
            var go = new GameObject("Gaze Reticle", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            RectTransform Child(string name, Vector2 size, Vector2 position)
            {
                var child = new GameObject(name, typeof(RectTransform));
                var rt = (RectTransform)child.transform;
                rt.SetParent(go.transform, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = size;
                rt.anchoredPosition = position;
                return rt;
            }
            Image Round(string name, float size)
            {
                var img = Child(name, new Vector2(size, size), Vector2.zero).gameObject.AddComponent<Image>();
                img.sprite = round;
                img.raycastTarget = false;
                return img;
            }

            var reticle = go.AddComponent<GazeReticle>();
            reticle.placer = placer;
            reticle.ring = Round("Ring", 56f);
            reticle.ring.type = Image.Type.Filled;
            reticle.ring.fillMethod = Image.FillMethod.Radial360;
            reticle.ring.fillOrigin = (int)Image.Origin360.Top;
            reticle.ring.fillAmount = 0f;
            reticle.dot = Round("Dot", 14f);
            if (font != null)
            {
                var text = Child("Hint", new Vector2(1400f, 120f), new Vector2(0f, -110f)).gameObject.AddComponent<Text>();
                text.font = font;
                text.fontSize = 40;
                text.alignment = TextAnchor.UpperCenter;
                text.color = new Color(1f, 0.95f, 0.85f, 0.95f);
                text.raycastTarget = false;
                reticle.hint = text;
            }
            return reticle;
        }
    }
}
