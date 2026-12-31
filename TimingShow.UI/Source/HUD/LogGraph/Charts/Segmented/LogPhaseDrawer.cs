using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD
{
    public sealed class LogPhaseDrawer : LogChartDrawer
    {
        private const int PanelCount = 3;
        private const int XLabelSlotCount = 5;

        private PhaseData _data;
        private readonly Rect[] _panelRects = new Rect[PanelCount];
        private TextMeshProUGUI[] _panelTitles;
        private TextMeshProUGUI[] _xLabels;
        private TextMeshProUGUI _xAxisTitle;
        private TextMeshProUGUI _severeNote;
        private TextMeshProUGUI _emptyLabel;
        private TextMeshProUGUI _tipLabel;
        private int _hoverSegment = -1;
        private bool _tipLayoutDirty = true;
        private Vector2 _tipMin;
        private Vector2 _tipMax;

        internal void SetData(PhaseData data)
        {
            if (ReferenceEquals(_data, data)) return;
            _data = data;
            _hoverSegment = -1;
            _tipLayoutDirty = true;
            InvalidateLayout();
        }

        private bool HasData => _data != null && _data.HasData;

        private int AxisLabelSegmentIndex(int labelIndex)
        {
            int count = _data.SegmentCount;
            if (count <= 0) return -1;
            if (count <= XLabelSlotCount) return labelIndex < count ? labelIndex : -1;
            return Mathf.Min(count - 1, Mathf.RoundToInt(labelIndex * (count - 1f) / (XLabelSlotCount - 1)));
        }

        private float SegmentCenterX(int segmentIndex)
        {
            return PlotRect.xMin + PlotRect.width * (segmentIndex + 0.5f) / _data.SegmentCount;
        }

        protected override void CreateTextComponents()
        {
            _panelTitles = new TextMeshProUGUI[PanelCount];
            for (int i = 0; i < PanelCount; i++)
                _panelTitles[i] = CreateText("PanelTitle" + i, TextAlignmentOptions.BottomLeft, new Vector2(0f, 0f));

            _xLabels = new TextMeshProUGUI[XLabelSlotCount];
            for (int i = 0; i < XLabelSlotCount; i++)
                _xLabels[i] = CreateText("XLabel" + i, TextAlignmentOptions.Top, new Vector2(0.5f, 1f));

            _xAxisTitle = CreateText("XAxisTitle", TextAlignmentOptions.Top, new Vector2(0.5f, 1f));
            _severeNote = CreateText("SevereNote", TextAlignmentOptions.Top, new Vector2(0.5f, 1f));
            _emptyLabel = CreateText("EmptyLabel", TextAlignmentOptions.Midline, new Vector2(0.5f, 0.5f));
            _tipLabel = CreateText("TipLabel", TextAlignmentOptions.TopLeft, new Vector2(0f, 0f));
            _tipLabel.richText = true;
            if (_tipLabel != null) _tipLabel.gameObject.SetActive(false);
        }

        protected override void ComputeLayout(float width, float height)
        {
            float pad = 6f * UiScale;
            float margin = 3f * UiScale;
            float topPad = FontSize * 1.9f;
            float bottom = FontSize * 4.65f;
            float plotWidth = Mathf.Max(1f, width - pad * 2f - margin * 2f);
            float plotHeight = Mathf.Max(1f, height - pad * 2f - topPad - bottom);
            PlotRect = new Rect(pad + margin, pad + bottom, plotWidth, plotHeight);

            float gap = FontSize * 1.35f;
            float panelHeight = (plotHeight - gap * (PanelCount - 1)) / PanelCount;
            HasPlot = plotWidth > 4f && panelHeight > 4f;
            for (int i = 0; i < PanelCount; i++)
            {
                float y = PlotRect.yMax - panelHeight - i * (panelHeight + gap);
                _panelRects[i] = new Rect(PlotRect.xMin, y, plotWidth, Mathf.Max(1f, panelHeight));
            }
        }

        private double MaxUr()
        {
            double max = 0.0;
            for (int i = 0; i < _data.Segments.Length; i++)
            {
                PhaseSegment segment = _data.Segments[i];
                if (segment.UrAvailable && segment.Ur > max) max = segment.Ur;
            }
            return max;
        }

        private double MaxXPerfectRate()
        {
            double max = 0.0;
            for (int i = 0; i < _data.Segments.Length; i++)
            {
                PhaseSegment segment = _data.Segments[i];
                if (segment.HitCount > 0 && segment.XPerfectRate > max) max = segment.XPerfectRate;
            }
            return max;
        }

        private int MaxSevereCount()
        {
            int max = 0;
            for (int i = 0; i < _data.Segments.Length; i++)
            {
                PhaseSegment segment = _data.Segments[i];
                if (segment.HitCount > 0 && segment.SevereCount > max) max = segment.SevereCount;
            }
            return max;
        }

        protected override void ApplyTextLayout(float width, float height)
        {
            _tipLayoutDirty = true;
            bool hasData = HasData && HasPlot;
            SetActive(_emptyLabel, !hasData);
            SetActive(_xAxisTitle, hasData);
            SetActive(_severeNote, hasData);
            for (int i = 0; i < PanelCount; i++) SetActive(_panelTitles[i], hasData);
            for (int i = 0; i < _xLabels.Length; i++) SetActive(_xLabels[i], hasData);
            SetActive(_tipLabel, hasData && _hoverSegment >= 0);

            if (!hasData)
            {
                _hoverSegment = -1;
                SetText(_emptyLabel, i18n.T("LogGraph_PhaseNoData"));
                _emptyLabel.color = AxisTextColor;
                _emptyLabel.fontSize = FontSize;
                Place(_emptyLabel, new Vector2(width * 0.5f, height * 0.5f),
                    new Vector2(Mathf.Max(40f, width - 20f), FontSize * 2f), new Vector2(0.5f, 0.5f));
                return;
            }

            string urPeak = MaxUr().ToString("F2", CultureInfo.InvariantCulture);
            string xpPeak = MaxXPerfectRate().ToString("F1", CultureInfo.InvariantCulture) + "%";
            string severePeak = MaxSevereCount().ToString(CultureInfo.InvariantCulture);
            SetPanelTitle(0, "LogGraph_PhaseURTitle", urPeak);
            SetPanelTitle(1, "LogGraph_PhaseXPerfectTitle", xpPeak);
            SetPanelTitle(2, "LogGraph_PhaseSevereTitle", severePeak);
            for (int i = 0; i < PanelCount; i++)
            {
                Place(_panelTitles[i], new Vector2(_panelRects[i].xMin, _panelRects[i].yMax + 2f * UiScale),
                    new Vector2(_panelRects[i].width, FontSize * 1.55f), new Vector2(0f, 0f));
                _panelTitles[i].color = AxisTextColor;
                _panelTitles[i].fontSize = FontSize * 0.95f;
            }

            for (int i = 0; i < _xLabels.Length; i++)
            {
                int segmentIndex = AxisLabelSegmentIndex(i);
                if (segmentIndex < 0)
                {
                    SetActive(_xLabels[i], false);
                    continue;
                }
                float x = SegmentCenterX(segmentIndex);
                TextMeshProUGUI label = _xLabels[i];
                Place(label, new Vector2(x, PlotRect.yMin - 2f * UiScale),
                    new Vector2(PlotRect.width * 0.21f, FontSize * 1.5f), new Vector2(0.5f, 1f));
                SetText(label, _data.Segments[segmentIndex].Index.ToString(CultureInfo.InvariantCulture));
                label.color = AxisTextColor;
                label.fontSize = FontSize * 0.9f;
            }

            SetText(_xAxisTitle, i18n.T("LogGraph_PhaseAxisX"));
            _xAxisTitle.color = AxisTextColor;
            _xAxisTitle.fontSize = FontSize * 0.95f;
            Place(_xAxisTitle, new Vector2(PlotRect.center.x, PlotRect.yMin - FontSize * 1.5f),
                new Vector2(PlotRect.width, FontSize * 1.5f), new Vector2(0.5f, 1f));

            string severeNote = i18n.T("LogGraph_PhaseSevereMeaning");
            SetText(_severeNote, severeNote);
            _severeNote.color = AxisTextColor;
            float noteFontSize = FontSize * 0.82f;
            _severeNote.fontSize = noteFontSize;
            Vector2 notePreferred = _severeNote.GetPreferredValues(severeNote);
            if (IsFinite(notePreferred.x) && notePreferred.x > PlotRect.width && PlotRect.width > 0f)
            {
                noteFontSize = Mathf.Max(8f, noteFontSize * PlotRect.width / notePreferred.x);
                _severeNote.fontSize = noteFontSize;
            }
            Place(_severeNote, new Vector2(PlotRect.center.x, PlotRect.yMin - FontSize * 3.05f),
                new Vector2(PlotRect.width, FontSize * 1.45f), new Vector2(0.5f, 1f));
        }

        private void SetPanelTitle(int panel, string key, string peak)
        {
            SetText(_panelTitles[panel], string.Format(CultureInfo.InvariantCulture, i18n.T(key), peak));
        }

        protected override void UpdateInteraction()
        {
            int hover = -1;
            if (Initialized && HasPlot && HasData && rectTransform != null)
            {
                Vector2 local;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, Input.mousePosition, null, out local)
                    && local.x >= PlotRect.xMin && local.x <= PlotRect.xMax
                    && local.y >= PlotRect.yMin && local.y <= PlotRect.yMax)
                {
                    float t = Mathf.Clamp01((local.x - PlotRect.xMin) / Mathf.Max(1e-4f, PlotRect.width));
                    int segmentIndex = Mathf.Min(_data.SegmentCount - 1, Mathf.FloorToInt(t * _data.SegmentCount));
                    if (_data.Segments[segmentIndex].HitCount > 0) hover = segmentIndex;
                }
            }

            if (hover == _hoverSegment && !_tipLayoutDirty) return;
            _hoverSegment = hover;
            _tipLayoutDirty = false;
            RefreshTip();
            SetVerticesDirty();
        }

        private void RefreshTip()
        {
            if (_tipLabel == null) return;
            if (_hoverSegment < 0 || !HasData || _hoverSegment >= _data.Segments.Length)
            {
                SetActive(_tipLabel, false);
                _tipMin = Vector2.zero;
                _tipMax = Vector2.zero;
                return;
            }

            PhaseSegment segment = _data.Segments[_hoverSegment];
            string title = string.Format(CultureInfo.InvariantCulture, i18n.T("LogGraph_PhaseTipTitle"),
                segment.Index, segment.FirstHit, segment.LastHit);
            string ur = segment.Ur.ToString("F2", CultureInfo.InvariantCulture);
            string xp = segment.XPerfectCount.ToString(CultureInfo.InvariantCulture) + "/"
                + segment.HitCount.ToString(CultureInfo.InvariantCulture) + " ("
                + segment.XPerfectRate.ToString("F1", CultureInfo.InvariantCulture) + "%)";
            string content = "<b>" + title + "</b>\n"
                + i18n.T("LogGraph_PhaseTipUr") + "  " + ur + "\n"
                + i18n.T("LogGraph_PhaseTipXPerfect") + "  " + xp + "\n"
                + i18n.T("LogGraph_PhaseTipSevere") + "  " + segment.SevereCount.ToString(CultureInfo.InvariantCulture);

            float tipFontSize = FontSize * 0.92f;
            SetText(_tipLabel, content);
            _tipLabel.color = TipTextColor;
            _tipLabel.fontSize = tipFontSize;
            float padX = 6f * UiScale;
            float padY = 4f * UiScale;
            Vector2 preferred = _tipLabel.GetPreferredValues(content);
            float contentWidth = IsFinite(preferred.x) && preferred.x > 0f ? preferred.x : 170f * UiScale;
            float contentHeight = IsFinite(preferred.y) && preferred.y > 0f ? preferred.y : tipFontSize * 4.5f;
            float boxWidth = contentWidth + padX * 2f;
            float boxHeight = contentHeight + padY * 2f;

            float x = SegmentCenterX(_hoverSegment);
            float minX = x + 10f * UiScale;
            float minY = PlotRect.yMax - boxHeight - 8f * UiScale;
            Rect rect = rectTransform.rect;
            float lowX = rect.xMin + 2f * UiScale;
            float lowY = rect.yMin + 2f * UiScale;
            float highX = Mathf.Max(lowX, rect.xMax - boxWidth - 2f * UiScale);
            float highY = Mathf.Max(lowY, rect.yMax - boxHeight - 2f * UiScale);
            minX = Mathf.Clamp(minX, lowX, highX);
            minY = Mathf.Clamp(minY, lowY, highY);
            _tipMin = new Vector2(minX, minY);
            _tipMax = new Vector2(minX + boxWidth, minY + boxHeight);
            Place(_tipLabel, new Vector2(minX + padX, minY + padY),
                new Vector2(contentWidth + 4f * UiScale, contentHeight + 2f * UiScale), new Vector2(0f, 0f));
            SetActive(_tipLabel, true);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect local = rectTransform != null ? rectTransform.rect : new Rect(0f, 0f, 0f, 0f);
            if (!(local.width > 0f) || !(local.height > 0f)) return;

            EnsureLayout();
            DrawQuad(vh, Vector2.zero, new Vector2(local.width, local.height), BgColor);
            if (!HasData || !HasPlot) return;

            Color grid = GridColor;
            grid.a *= 0.6f;
            float half = 0.6f * UiScale;
            for (int panel = 0; panel < PanelCount; panel++)
            {
                Rect rect = _panelRects[panel];
                for (int i = 0; i <= 2; i++)
                {
                    float y = rect.yMin + rect.height * i / 2f;
                    DrawSegment(vh, new Vector2(rect.xMin, y), new Vector2(rect.xMax, y), half, grid);
                }
            }
            Color separator = GridColor;
            separator.a *= 0.3f;
            for (int i = 1; i < _data.SegmentCount; i++)
            {
                float x = PlotRect.xMin + PlotRect.width * i / _data.SegmentCount;
                DrawSegment(vh, new Vector2(x, _panelRects[PanelCount - 1].yMin),
                    new Vector2(x, _panelRects[0].yMax), 0.4f * UiScale, separator);
            }

            if (_hoverSegment >= 0 && _hoverSegment < _data.SegmentCount)
            {
                float slot = PlotRect.width / _data.SegmentCount;
                float xMin = PlotRect.xMin + slot * _hoverSegment;
                DrawQuad(vh, new Vector2(xMin, _panelRects[PanelCount - 1].yMin),
                    new Vector2(xMin + slot, _panelRects[0].yMax), new Color(1f, 1f, 1f, 0.045f));
            }

            double maxUr = MaxUr();
            double maxXp = MaxXPerfectRate();
            int maxSevere = MaxSevereCount();
            for (int i = 0; i < _data.Segments.Length; i++)
            {
                PhaseSegment segment = _data.Segments[i];
                if (segment.HitCount <= 0) continue;
                bool hovered = i == _hoverSegment;
                float slot = PlotRect.width / _data.SegmentCount;
                float barWidth = slot * 0.64f;
                float center = PlotRect.xMin + slot * (i + 0.5f);
                float xMin = center - barWidth * 0.5f;
                float xMax = center + barWidth * 0.5f;

                if (segment.UrAvailable && maxUr > 0.0)
                    DrawBar(vh, _panelRects[0], xMin, xMax, segment.Ur / maxUr, hovered ? Lighten(PointColor, 0.25f) : WithAlpha(PointColor, 0.82f));
                if (maxXp > 0.0)
                    DrawBar(vh, _panelRects[1], xMin, xMax, segment.XPerfectRate / maxXp, hovered ? Lighten(XPerfectBarColor, 0.25f) : WithAlpha(XPerfectBarColor, 0.82f));
                if (maxSevere > 0)
                    DrawBar(vh, _panelRects[2], xMin, xMax, (double)segment.SevereCount / maxSevere, hovered ? Lighten(SevereBarColor, 0.25f) : WithAlpha(SevereBarColor, 0.82f));
            }

            Color frame = GridColor;
            frame.a = Mathf.Clamp01(frame.a);
            float frameHalf = 0.65f * UiScale;
            for (int panel = 0; panel < PanelCount; panel++)
            {
                Rect rect = _panelRects[panel];
                DrawSegment(vh, new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMax, rect.yMin), frameHalf, frame);
            }

            if (_hoverSegment >= 0 && _hoverSegment < _data.Segments.Length && _data.Segments[_hoverSegment].HitCount > 0)
            {
                float x = SegmentCenterX(_hoverSegment);
                Color cross = AxisTextColor;
                cross.a *= 0.45f;
                DrawDashedVertical(vh, x, 5f * UiScale, 4f * UiScale, 0.75f * UiScale, cross);
                if (_tipMax.x > _tipMin.x && _tipMax.y > _tipMin.y)
                {
                    DrawQuad(vh, _tipMin, _tipMax, TipBgColor);
                    Color border = GridColor;
                    border.a = 0.75f;
                    Vector2 bl = _tipMin;
                    Vector2 br = new Vector2(_tipMax.x, _tipMin.y);
                    Vector2 tr = _tipMax;
                    Vector2 tl = new Vector2(_tipMin.x, _tipMax.y);
                    DrawSegment(vh, bl, br, frameHalf, border);
                    DrawSegment(vh, br, tr, frameHalf, border);
                    DrawSegment(vh, tr, tl, frameHalf, border);
                    DrawSegment(vh, tl, bl, frameHalf, border);
                }
            }
        }

        private static readonly Color XPerfectBarColor = new Color32(255, 196, 78, 255);
        private static readonly Color SevereBarColor = new Color32(255, 104, 110, 255);

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private static Color Lighten(Color color, float amount)
        {
            color.r = Mathf.Lerp(color.r, 1f, amount);
            color.g = Mathf.Lerp(color.g, 1f, amount);
            color.b = Mathf.Lerp(color.b, 1f, amount);
            color.a = Mathf.Min(1f, color.a + 0.12f);
            return color;
        }

        private static void DrawBar(VertexHelper vh, Rect panel, float xMin, float xMax, double ratio, Color color)
        {
            if (double.IsNaN(ratio) || double.IsInfinity(ratio) || ratio <= 0.0) return;
            if (ratio > 1.0) ratio = 1.0;
            float height = panel.height * (float)ratio;
            if (height < 1.5f) height = Mathf.Min(panel.height, 1.5f);
            DrawQuad(vh, new Vector2(xMin, panel.yMin), new Vector2(xMax, panel.yMin + height), color);
        }
    }
}
