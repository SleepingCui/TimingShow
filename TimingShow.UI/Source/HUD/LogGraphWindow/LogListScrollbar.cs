using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD.LogGraphWindow
{
    internal sealed class LogListScrollbar : MaskableGraphic
    {
        internal const float TrackWidthBase = 6f;
        internal const float MinThumbHeightBase = 24f;

        private float _scale = 1f;
        private float _viewportFraction = 1f;
        private float _scroll;
        private bool _hovered;
        private bool _dragging;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            material = defaultMaterial;
            color = Color.white;
            useLegacyMeshGeneration = false;
        }

        internal void SetLayout(float scale, float viewportFraction, float scroll)
        {
            scale = Mathf.Max(0.01f, scale);
            viewportFraction = Mathf.Clamp01(viewportFraction);
            scroll = Mathf.Clamp01(scroll);
            if (Mathf.Approximately(_scale, scale)
                && Mathf.Approximately(_viewportFraction, viewportFraction)
                && Mathf.Approximately(_scroll, scroll)) return;

            _scale = scale;
            _viewportFraction = viewportFraction;
            _scroll = scroll;
            SetVerticesDirty();
        }

        internal void SetInteraction(bool hovered, bool dragging)
        {
            if (_hovered == hovered && _dragging == dragging) return;
            _hovered = hovered;
            _dragging = dragging;
            SetVerticesDirty();
        }

        internal static float ThumbHeight(float trackHeight, float viewportFraction, float scale)
        {
            if (trackHeight <= 0f) return 0f;
            float proportional = trackHeight * Mathf.Clamp(viewportFraction, 0.01f, 1f);
            return Mathf.Min(trackHeight, Mathf.Max(MinThumbHeightBase * scale, proportional));
        }

        internal static Rect ThumbRect(Rect track, float viewportFraction, float scroll, float scale)
        {
            float height = ThumbHeight(track.height, viewportFraction, scale);
            float travel = Mathf.Max(0f, track.height - height);
            float top = track.yMax - travel * Mathf.Clamp01(scroll);
            return new Rect(track.x, top - height, track.width, height);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform != null ? rectTransform.rect : new Rect();
            if (rect.width <= 0f || rect.height <= 0f) return;

            float radius = rect.width * 0.5f;
            LogRoundedRect.DrawFilled(vh, rect, radius, LogGraphTheme.Track, 4);

            Rect thumb = ThumbRect(rect, _viewportFraction, _scroll, _scale);
            Color thumbColor = _dragging
                ? LogGraphTheme.Accent
                : _hovered ? LogGraphTheme.Mix(LogGraphTheme.Knob, Color.white, 0.25f) : LogGraphTheme.Knob;
            LogRoundedRect.DrawFilled(vh, thumb, radius, thumbColor, 4);
        }
    }
}
