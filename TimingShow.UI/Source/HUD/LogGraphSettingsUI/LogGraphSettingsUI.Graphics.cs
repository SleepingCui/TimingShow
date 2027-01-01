using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD.LogGraphSettingsUI
{
    public sealed partial class LogGraphSettingsUI
    {
        internal sealed class SettingsPanelGraphic : MaskableGraphic
        {
            private const float Feather = 1f;

            private LogGraphSettingsUI _owner;
            private bool _rowsMode;

            protected override void Awake()
            {
                base.Awake();
                color = Color.white;
                raycastTarget = false;
                useLegacyMeshGeneration = false;
            }

            internal void Bind(LogGraphSettingsUI owner)
            {
                _owner = owner;
            }

            internal void SetRowsMode(bool rowsMode)
            {
                _rowsMode = rowsMode;
            }

            internal void MarkDirty()
            {
                SetVerticesDirty();
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                if (_owner == null) return;

                if (_rowsMode)
                {
                    DrawRows(vh);
                    return;
                }

                DrawPanel(vh);
            }

            private void DrawPanel(VertexHelper vh)
            {
                RectTransform rect = rectTransform;
                if (rect == null) return;

                Rect area = rect.rect;
                if (area.width <= 0f || area.height <= 0f) return;

                float scale = UiScale;
                Rect panelRect = Snap(area);
                float w = panelRect.width;
                float h = panelRect.height;

                float border = Mathf.Max(1f, Mathf.Round(scale));
                float panelCorner = Mathf.Min(LogRoundedRect.PanelRadius * scale, Mathf.Min(w, h) * 0.5f);
                int panelSegments = LogRoundedRect.SegmentsFor(panelCorner);

                LogRoundedRect.DrawFilled(vh, panelRect, panelCorner, PanelTopColor, PanelBottomColor,
                    panelSegments, 0f);
                LogRoundedRect.DrawBorder(vh, panelRect, panelCorner, border,
                    SheetBorderColor, SheetBorderColor, panelSegments, 0f);

                float pad = BasePadding * scale;
                float titleHeight = BaseTitleHeight * scale;
                float separateY = Mathf.Round(panelRect.yMax - pad - titleHeight);
                DrawQuad(vh, new Vector2(panelRect.x + border, separateY),
                    new Vector2(panelRect.xMax - border, separateY + border), SheetBorderColor);

                DrawScrollbar(vh, panelRect, pad, border, scale);
            }

            private void DrawScrollbar(VertexHelper vh, Rect panelRect, float pad, float border, float scale)
            {
                float viewportHeight = _owner._viewportHeight;
                float contentHeight = _owner._contentHeight;
                if (viewportHeight <= 0f || contentHeight <= viewportHeight) return;

                float thickness = Mathf.Max(2f, 3f * scale);
                float trackX = panelRect.xMax - border - pad - thickness;
                Rect track = new Rect(trackX, panelRect.y + pad, thickness, viewportHeight);
                LogRoundedRect.DrawFilled(vh, track, thickness * 0.5f, TrackColor, TrackColor, 6, 0f);

                float t = Mathf.Clamp01(_owner._scroll / Mathf.Max(1f, contentHeight - viewportHeight));
                float thumbHeight = Mathf.Max(24f * scale, track.height * viewportHeight / contentHeight);
                float travel = Mathf.Max(0f, track.height - thumbHeight);
                Rect thumb = new Rect(track.x, track.yMax - thumbHeight - travel * t, thickness, thumbHeight);
                LogRoundedRect.DrawFilled(vh, thumb, thickness * 0.5f, ValueColor, ValueColor, 6, 0f);
            }

            private void DrawRows(VertexHelper vh)
            {
                List<Row> rows = _owner._rows;
                float scale = UiScale;

                for (int i = 0; i < rows.Count; i++)
                {
                    Row row = rows[i];
                    Rect rowRect = Snap(row.Rect);
                    float rowCorner = Mathf.Min(LogRoundedRect.ControlRadius * scale, rowRect.height * 0.3f);

                    if (row.Kind == RowKind.Section)
                    {
                        float lineY = Mathf.Round(row.Rect.yMin);
                        DrawQuad(vh, new Vector2(rowRect.x, lineY), new Vector2(rowRect.xMax, lineY + 1f),
                            SheetBorderColor);
                        continue;
                    }

                    if (IsInteractive(row.Kind) && ReferenceEquals(row, _owner._hoverRow))
                    {
                        LogRoundedRect.DrawFilled(vh, rowRect, rowCorner,
                            RowHoverColor, RowHoverColor, LogRoundedRect.SegmentsFor(rowCorner), 0f);
                    }

                    switch (row.Kind)
                    {
                        case RowKind.Button:
                            DrawButton(vh, row, rowRect, scale, ReferenceEquals(row, _owner._hoverRow));
                            break;

                        case RowKind.Slider:
                            DrawSlider(vh, row, scale, ReferenceEquals(row, _owner._hoverResetRow));
                            break;

                        case RowKind.ColorPick:
                            DrawColorChip(vh, row, scale, _owner._colorIndex == row.ColorIndex);
                            break;

                        case RowKind.ColorPreview:
                            DrawColorPreview(vh, row, rowRect, scale);
                            break;

                        case RowKind.Toggle:
                            DrawToggle(vh, row, scale);
                            break;

                        case RowKind.TextField:
                            if (row.ActionRect.width > 0f)
                                DrawButton(vh, row, Snap(row.ActionRect), scale, ReferenceEquals(row, _owner._hoverActionRow));
                            break;
                    }
                }
            }

            private static bool IsInteractive(RowKind kind)
            {
                return kind == RowKind.Button || kind == RowKind.Slider || kind == RowKind.ColorPick
                    || kind == RowKind.Toggle || kind == RowKind.TextField;
            }

            private static void DrawSlider(VertexHelper vh, Row row, float scale, bool resetHovered)
            {
                if (row.Bars == null || row.Bars.Length == 0 || row.Get == null) return;

                Rect bar = Snap(row.Bars[0]);
                LogRoundedRect.DrawFilled(vh, bar, 0f, TrackColor, TrackColor, 4, 0f);
                LogRoundedRect.DrawBorder(vh, bar, 0f, 1f, BorderColor, BorderColor, 4, 0f);

                float t = Mathf.InverseLerp(row.Min, row.Max, row.Get());
                if (row.LogScale && row.Min > 0f && row.Max > row.Min)
                    t = Mathf.Log(Mathf.Max(row.Min, row.Get()) / row.Min) / Mathf.Log(row.Max / row.Min);

                bool enabled = row.IsEnabled == null || row.IsEnabled();
                float opacity = enabled ? 1f : 0.4f;
                t = Mathf.Clamp01(t);
                float fillRight = bar.x + bar.width * t;
                if (fillRight > bar.x)
                {
                    Color fillColor = AccentColor;
                    fillColor.a *= opacity;
                    Rect fill = new Rect(bar.x, bar.y, fillRight - bar.x, bar.height);
                    LogRoundedRect.DrawFilled(vh, fill, 0f, fillColor, fillColor, 4, 0f);
                }

                float knobWidth = Mathf.Max(3f, 4f * scale);
                float knobCenter = Mathf.Clamp(fillRight, bar.x + knobWidth * 0.5f, bar.xMax - knobWidth * 0.5f);
                Rect knob = new Rect(knobCenter - knobWidth * 0.5f, bar.y - 1.5f * scale,
                    knobWidth, bar.height + 3f * scale);
                Color knobColor = ValueColor;
                knobColor.a *= opacity;
                LogRoundedRect.DrawFilled(vh, knob, 0f, knobColor, knobColor, 4, 0f);

                if (row.ResetRect.width <= 0f) return;

                float value = row.Get();
                bool resettable = enabled && SliderValueDiffers(value, row.DefaultValue);
                Rect resetRect = Snap(row.ResetRect);
                bool resetActive = resetHovered && resettable;
                DrawButton(vh, row, resetRect, scale, resetActive);

                Color iconColor = resettable ? (resetHovered ? ValueColor : TextColor) : TextColor;
                if (!resettable) iconColor.a *= 0.35f;
                if (row.ResetLabel != null) row.ResetLabel.color = iconColor;
            }

            private static void DrawColorChip(VertexHelper vh, Row row, float scale, bool selected)
            {
                if (row.GetColor == null) return;

                Rect rowRect = Snap(row.Rect);
                float rowCorner = Mathf.Min(LogRoundedRect.ControlRadius * scale, rowRect.height * 0.3f);
                int rowSegments = LogRoundedRect.SegmentsFor(rowCorner);
                LogRoundedRect.DrawFilled(vh, rowRect, rowCorner, TabColor, TabColor, rowSegments, 0f);

                float swatch = ColorSwatchSize(rowRect.height, scale);
                float sx = rowRect.x + 4f * scale;
                float sy = rowRect.y + (rowRect.height - swatch) * 0.5f;
                Rect swatchRect = new Rect(sx, sy, swatch, swatch);
                float swatchCorner = Mathf.Min(LogRoundedRect.SwatchRadius * scale, swatch * 0.5f);
                int swatchSegments = LogRoundedRect.SegmentsFor(swatchCorner);
                LogRoundedRect.DrawFilled(vh, swatchRect, swatchCorner,
                    new Color(0.5f, 0.5f, 0.5f, 1f), new Color(0.5f, 0.5f, 0.5f, 1f), swatchSegments, Feather);
                LogRoundedRect.DrawFilled(vh, swatchRect, swatchCorner, row.GetColor(), row.GetColor(),
                    swatchSegments, Feather);

                if (row.ResetRect.width > 0f)
                {
                    Rect resetRect = Snap(row.ResetRect);
                    float resetCorner = Mathf.Min(LogRoundedRect.SmallRadius * scale, resetRect.height * 0.35f);
                    int resetSegments = LogRoundedRect.SegmentsFor(resetCorner);
                    Color resetFill = selected ? RowHoverColor : TabColor;
                    LogRoundedRect.DrawFilled(vh, resetRect, resetCorner, resetFill, resetFill, resetSegments, 0f);
                    LogRoundedRect.DrawBorder(vh, resetRect, resetCorner, 1f, BorderColor, BorderColor, resetSegments, 0f);
                }

                float thickness = selected ? Mathf.Max(1f, Mathf.Round(1.5f * scale)) : 1f;
                Color edge = selected ? AccentColor : BorderColor;
                LogRoundedRect.DrawBorder(vh, rowRect, rowCorner, thickness, edge, edge, rowSegments, 0f);
            }

            private static void DrawColorPreview(VertexHelper vh, Row row, Rect rowRect, float scale)
            {
                if (row.GetColor == null) return;

                float corner = Mathf.Min(LogRoundedRect.SmallRadius * scale, rowRect.height * 0.35f);
                int segments = LogRoundedRect.SegmentsFor(corner);
                LogRoundedRect.DrawFilled(vh, rowRect, corner, row.GetColor(), row.GetColor(), segments, 0f);
                LogRoundedRect.DrawBorder(vh, rowRect, corner, 1f, BorderColor, BorderColor, segments, 0f);
            }

            private static void DrawButton(VertexHelper vh, Row row, Rect rowRect, float scale, bool hovered)
            {
                bool enabled = row.IsEnabled == null || row.IsEnabled();
                Color fill = hovered ? RowHoverColor : TabColor;
                Color edge = hovered ? LogGraphTheme.Border : BorderColor;

                if (!enabled)
                {
                    fill.a *= 0.4f;
                    edge.a *= 0.5f;
                }

                float corner = Mathf.Min(LogRoundedRect.ControlRadius * scale, rowRect.height * 0.35f);
                int segments = LogRoundedRect.SegmentsFor(corner);
                LogRoundedRect.DrawFilled(vh, rowRect, corner, fill, fill, segments, 0f);
                LogRoundedRect.DrawBorder(vh, rowRect, corner, 1f, edge, edge, segments, 0f);
            }

            private static void DrawToggle(VertexHelper vh, Row row, float scale)
            {
                if (row.Bars == null || row.Bars.Length == 0 || row.GetToggle == null) return;

                Rect box = Snap(row.Bars[0]);
                bool on = row.GetToggle();

                float size = Mathf.Min(box.width, box.height);
                float corner = Mathf.Min(LogRoundedRect.ControlRadius * scale, size * 0.15f);
                int segments = LogRoundedRect.SegmentsFor(corner);
                LogRoundedRect.DrawFilled(vh, box, corner, on ? AccentColor : TrackColor, on ? AccentColor : TrackColor, segments, 0f);
                LogRoundedRect.DrawBorder(vh, box, corner, 1f, on ? AccentColor : BorderColor, on ? AccentColor : BorderColor, segments, 0f);

                if (!on) return;

                float thickness = Mathf.Max(1f, Mathf.Round(1.5f * scale));
                Vector2 start = new Vector2(box.x + size * 0.24f, box.y + size * 0.50f);
                Vector2 valley = new Vector2(box.x + size * 0.43f, box.y + size * 0.30f);
                Vector2 end = new Vector2(box.x + size * 0.76f, box.y + size * 0.72f);
                DrawLine(vh, start, valley, thickness, ValueColor);
                DrawLine(vh, valley, end, thickness, ValueColor);
            }

            private static void DrawLine(VertexHelper vh, Vector2 from, Vector2 to, float thickness, Color color)
            {
                float dx = to.x - from.x;
                float dy = to.y - from.y;
                float length = Mathf.Sqrt(dx * dx + dy * dy);
                if (length <= 0.0001f) return;

                Vector2 normal = new Vector2(-dy, dx) * (thickness * 0.5f / length);
                int baseIndex = vh.currentVertCount;
                vh.AddVert(new Vector3(from.x - normal.x, from.y - normal.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(from.x + normal.x, from.y + normal.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(to.x + normal.x, to.y + normal.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(to.x - normal.x, to.y - normal.y, 0f), color, Vector2.zero);
                vh.AddTriangle(baseIndex, baseIndex + 1, baseIndex + 2);
                vh.AddTriangle(baseIndex, baseIndex + 2, baseIndex + 3);
            }

            private static void DrawQuad(VertexHelper vh, Vector2 min, Vector2 max, Color color)
            {
                if (max.x <= min.x || max.y <= min.y) return;

                int baseIndex = vh.currentVertCount;
                vh.AddVert(new Vector3(min.x, min.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(min.x, max.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(max.x, max.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(max.x, min.y, 0f), color, Vector2.zero);
                vh.AddTriangle(baseIndex, baseIndex + 1, baseIndex + 2);
                vh.AddTriangle(baseIndex, baseIndex + 2, baseIndex + 3);
            }

            // Whole-pixel edges keep one-pixel strokes and borders at a constant weight.
            private static Rect Snap(Rect rect)
            {
                return new Rect(Mathf.Round(rect.x), Mathf.Round(rect.y),
                    Mathf.Max(1f, Mathf.Round(rect.width)), Mathf.Max(1f, Mathf.Round(rect.height)));
            }
        }
    }
}
