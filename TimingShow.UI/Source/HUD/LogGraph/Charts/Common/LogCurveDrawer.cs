using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD
{
    public abstract class LogCurveDrawer : LogChartDrawer
    {
        private const int YTickCount = 5;
        private const int XTickCount = 5;
        private const int GridDivisions = 4;
        private const int MaxRenderPoints = 2048;

        private double _xMin;
        private double _xMax;
        private double _yMax = 1.0;
        private int _hoverIndex = -1;
        private bool _tipLayoutDirty = true;
        private Vector2 _tipMin;
        private Vector2 _tipMax;

        private TextMeshProUGUI[] _yLabels;
        private TextMeshProUGUI[] _xLabels;
        private TextMeshProUGUI _xAxisTitle;
        private TextMeshProUGUI _yAxisTitle;
        private TextMeshProUGUI _legendLabel;
        private TextMeshProUGUI _emptyLabel;
        private TextMeshProUGUI _tipLabel;

        protected abstract bool HasData { get; }
        protected abstract int PointCount { get; }
        protected abstract double PointX(int index);
        protected abstract double PointY(int index);
        protected abstract string EmptyKey { get; }
        protected abstract string AxisXKey { get; }
        protected abstract string AxisYKey { get; }
        protected abstract string LegendKey { get; }
        protected abstract string FormatXTick(double value);
        protected abstract string BuildTip(int index);

        protected virtual double MinimumYAxisMaximum => 0.0;

        protected virtual void DrawDecorations(VertexHelper vh)
        {
        }

        protected virtual string FormatYTick(double value)
        {
            return value.ToString(System.Math.Abs(value) >= 10.0 ? "F1" : "F2", CultureInfo.InvariantCulture);
        }

        protected void NotifyDataChanged()
        {
            _hoverIndex = -1;
            _tipLayoutDirty = true;
            InvalidateLayout();
        }

        protected override void CreateTextComponents()
        {
            _yLabels = new TextMeshProUGUI[YTickCount];
            for (int i = 0; i < YTickCount; i++)
                _yLabels[i] = CreateText("YLabel" + i, TextAlignmentOptions.MidlineRight, new Vector2(1f, 0.5f));

            _xLabels = new TextMeshProUGUI[XTickCount];
            for (int i = 0; i < XTickCount; i++)
                _xLabels[i] = CreateText("XLabel" + i, TextAlignmentOptions.Top, new Vector2(0.5f, 1f));

            _yAxisTitle = CreateText("YAxisTitle", TextAlignmentOptions.BottomLeft, new Vector2(0f, 0f));
            _xAxisTitle = CreateText("XAxisTitle", TextAlignmentOptions.Top, new Vector2(0.5f, 1f));
            _legendLabel = CreateText("LegendLabel", TextAlignmentOptions.TopRight, new Vector2(1f, 0f));
            _legendLabel.richText = true;
            _emptyLabel = CreateText("EmptyLabel", TextAlignmentOptions.Midline, new Vector2(1f, 0.5f));
            _tipLabel = CreateText("TipLabel", TextAlignmentOptions.TopLeft, new Vector2(0f, 0f));
            _tipLabel.richText = true;
            if (_tipLabel != null) _tipLabel.gameObject.SetActive(false);
        }

        private bool HasUsableData()
        {
            return HasData && PointCount > 0 && HasPlot;
        }

        protected override void ComputeLayout(float width, float height)
        {
            float pad = 6f * UiScale;
            float gap = 6f * UiScale;
            float margin = 3f * UiScale;

            float labelWidth = 0f;
            for (int i = 0; i < YTickCount; i++)
                labelWidth = Mathf.Max(labelWidth, EstimateTextWidth(YLabelContent(i), FontSize * 0.95f));

            float left = labelWidth + gap + margin;
            float bottom = FontSize * 2.6f + margin * 2f;
            float topPad = FontSize * 1.85f;
            float right = gap + margin;

            float plotWidth = Mathf.Max(1f, width - pad * 2f - left - right);
            float plotHeight = Mathf.Max(1f, height - pad * 2f - bottom - topPad);
            PlotRect = new Rect(pad + left, pad + bottom, plotWidth, plotHeight);
            HasPlot = plotWidth > 4f && plotHeight > 4f;

            _xMin = 0.0;
            _xMax = 1.0;
            _yMax = 1.0;
            if (!HasData || PointCount <= 0) return;

            double xMin = double.PositiveInfinity;
            double xMax = double.NegativeInfinity;
            double yMax = 0.0;
            for (int i = 0; i < PointCount; i++)
            {
                double x = PointX(i);
                double y = PointY(i);
                if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y)) continue;
                if (x < xMin) xMin = x;
                if (x > xMax) xMax = x;
                if (y > yMax) yMax = y;
            }
            if (double.IsInfinity(xMin) || double.IsInfinity(xMax)) return;
            if (xMax - xMin < 1e-9)
            {
                xMin -= 0.5;
                xMax += 0.5;
            }
            _xMin = xMin;
            _xMax = xMax;
            _yMax = NiceCeiling(System.Math.Max(yMax, MinimumYAxisMaximum));
        }

        private static double NiceCeiling(double value)
        {
            if (!(value > 0.0) || double.IsNaN(value) || double.IsInfinity(value)) return 1.0;
            double scaled = value * 1.05;
            double magnitude = System.Math.Pow(10.0, System.Math.Floor(System.Math.Log10(scaled)));
            double normalized = scaled / magnitude;
            double nice = normalized <= 1.0 ? 1.0 : normalized <= 2.0 ? 2.0 : normalized <= 2.5 ? 2.5 : normalized <= 5.0 ? 5.0 : 10.0;
            return nice * magnitude;
        }

        private string YLabelContent(int index)
        {
            return FormatYTick(_yMax * index / (YTickCount - 1));
        }

        private string XLabelContent(int index)
        {
            double value = _xMin + (_xMax - _xMin) * index / (XTickCount - 1);
            return FormatXTick(value);
        }

        protected override void ApplyTextLayout(float width, float height)
        {
            _tipLayoutDirty = true;
            bool hasData = HasUsableData();

            SetActive(_emptyLabel, !hasData);
            SetActive(_yAxisTitle, hasData);
            SetActive(_xAxisTitle, hasData);
            SetActive(_legendLabel, hasData);
            for (int i = 0; i < YTickCount; i++) SetActive(_yLabels[i], hasData);
            for (int i = 0; i < XTickCount; i++) SetActive(_xLabels[i], hasData);
            SetActive(_tipLabel, hasData && _hoverIndex >= 0);

            if (!hasData)
            {
                _hoverIndex = -1;
                SetText(_emptyLabel, i18n.T(EmptyKey));
                _emptyLabel.color = AxisTextColor;
                _emptyLabel.fontSize = FontSize;
                Place(_emptyLabel, new Vector2(width * 0.5f, height * 0.5f),
                    new Vector2(Mathf.Max(40f, width - 20f), FontSize * 2f), new Vector2(0.5f, 0.5f));
                return;
            }

            for (int i = 0; i < YTickCount; i++)
            {
                TextMeshProUGUI text = _yLabels[i];
                float y = PlotRect.yMin + PlotRect.height * i / (YTickCount - 1);
                string content = YLabelContent(i);
                Place(text, new Vector2(PlotRect.xMin - 6f * UiScale, y),
                    new Vector2(Mathf.Max(30f, EstimateTextWidth(content, FontSize) + 8f), FontSize * 1.6f),
                    new Vector2(1f, 0.5f));
                SetText(text, content);
                text.color = AxisTextColor;
                text.fontSize = FontSize * 0.95f;
            }

            for (int i = 0; i < XTickCount; i++)
            {
                TextMeshProUGUI text = _xLabels[i];
                float t = i / (float)(XTickCount - 1);
                float x = PlotRect.xMin + PlotRect.width * t;
                Place(text, new Vector2(x, PlotRect.yMin - 1f * UiScale),
                    new Vector2(Mathf.Max(36f, PlotRect.width * 0.24f), FontSize * 1.5f), new Vector2(0.5f, 1f));
                SetText(text, XLabelContent(i));
                text.color = AxisTextColor;
                text.fontSize = FontSize * 0.95f;
            }

            SetText(_yAxisTitle, i18n.T(AxisYKey));
            _yAxisTitle.color = AxisTextColor;
            _yAxisTitle.fontSize = FontSize * 0.95f;
            Place(_yAxisTitle, new Vector2(PlotRect.xMin, PlotRect.yMax + 2f * UiScale),
                new Vector2(Mathf.Max(40f, PlotRect.width * 0.6f), FontSize * 1.5f), new Vector2(0f, 0f));

            SetText(_xAxisTitle, i18n.T(AxisXKey));
            _xAxisTitle.color = AxisTextColor;
            _xAxisTitle.fontSize = FontSize * 0.95f;
            Place(_xAxisTitle, new Vector2(PlotRect.center.x, PlotRect.yMin - FontSize * 1.45f),
                new Vector2(PlotRect.width, FontSize * 1.5f), new Vector2(0.5f, 1f));

            SetText(_legendLabel,
                "<color=#" + ColorToHex(PointColor) + ">" + i18n.T(LegendKey) + "</color>");
            _legendLabel.color = AxisTextColor;
            _legendLabel.fontSize = FontSize * 0.95f;
            Place(_legendLabel, new Vector2(PlotRect.xMax, PlotRect.yMax + 2f * UiScale),
                new Vector2(Mathf.Max(1f, PlotRect.width * 0.75f), FontSize * 1.5f), new Vector2(1f, 0f));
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
                    hover = FindNearest(_xMin + (_xMax - _xMin) * t);
                }
            }

            if (hover == _hoverIndex && !_tipLayoutDirty) return;

            _hoverIndex = hover;
            _tipLayoutDirty = false;
            RefreshTip();
            SetVerticesDirty();
        }

        private int FindNearest(double x)
        {
            int count = PointCount;
            int low = 0;
            int high = count - 1;
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (PointX(middle) < x) low = middle + 1;
                else high = middle;
            }
            if (low > 0 && System.Math.Abs(PointX(low - 1) - x) <= System.Math.Abs(PointX(low) - x)) return low - 1;
            return low;
        }

        private void RefreshTip()
        {
            if (_tipLabel == null) return;

            if (_hoverIndex < 0 || _hoverIndex >= PointCount || !HasUsableData())
            {
                SetActive(_tipLabel, false);
                _tipMin = Vector2.zero;
                _tipMax = Vector2.zero;
                return;
            }

            string content = BuildTip(_hoverIndex);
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
            float x = XToPx(PointX(_hoverIndex));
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
            float width = local.width;
            float height = local.height;
            if (!(width > 0f) || !(height > 0f)) return;

            EnsureLayout();
            DrawQuad(vh, Vector2.zero, new Vector2(width, height), BgColor);
            if (!HasUsableData()) return;

            Color grid = GridColor;
            grid.a *= 0.75f;
            float gridHalf = 0.6f * UiScale;
            for (int i = 0; i <= GridDivisions; i++)
            {
                float y = PlotRect.yMin + PlotRect.height * i / GridDivisions;
                DrawSegment(vh, new Vector2(PlotRect.xMin, y), new Vector2(PlotRect.xMax, y), gridHalf, grid);
            }
            for (int i = 0; i <= GridDivisions; i++)
            {
                float x = PlotRect.xMin + PlotRect.width * i / GridDivisions;
                DrawSegment(vh, new Vector2(x, PlotRect.yMin), new Vector2(x, PlotRect.yMax), gridHalf, grid);
            }

            DrawCurve(vh);
            DrawDecorations(vh);

            Color frame = GridColor;
            frame.a = Mathf.Clamp01(frame.a);
            float frameHalf = 0.7f * UiScale;
            Vector2 bl = new Vector2(PlotRect.xMin, PlotRect.yMin);
            Vector2 br = new Vector2(PlotRect.xMax, PlotRect.yMin);
            Vector2 tr = new Vector2(PlotRect.xMax, PlotRect.yMax);
            Vector2 tl = new Vector2(PlotRect.xMin, PlotRect.yMax);
            DrawSegment(vh, bl, br, frameHalf, frame);
            DrawSegment(vh, br, tr, frameHalf, frame);
            DrawSegment(vh, tr, tl, frameHalf, frame);
            DrawSegment(vh, tl, bl, frameHalf, frame);

            DrawHover(vh);
        }

        private void DrawCurve(VertexHelper vh)
        {
            int count = PointCount;
            int step = Mathf.Max(1, Mathf.CeilToInt(count / (float)MaxRenderPoints));
            float halfWidth = 1.15f * UiScale;
            Color line = PointColor;
            int previous = -1;
            for (int i = 0; i < count; i++)
            {
                double x = PointX(i);
                double y = PointY(i);
                if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y) || y < 0.0)
                {
                    previous = -1;
                    continue;
                }
                bool draw = i % step == 0 || i == count - 1;
                Vector2 point = new Vector2(XToPx(x), YToPx(y));
                if (draw)
                {
                    if (previous >= 0)
                    {
                        Vector2 from = new Vector2(XToPx(PointX(previous)), YToPx(PointY(previous)));
                        DrawSegment(vh, from, point, halfWidth, line);
                    }
                    previous = i;
                }
                if (count <= 64)
                    DrawCircle(vh, point, 2.0f * UiScale, line, 12);
            }
        }

        private void DrawHover(VertexHelper vh)
        {
            if (_hoverIndex < 0 || _hoverIndex >= PointCount) return;
            float x = XToPx(PointX(_hoverIndex));
            Color cross = AxisTextColor;
            cross.a *= 0.55f;
            DrawDashedVertical(vh, x, 5f * UiScale, 4f * UiScale, 0.8f * UiScale, cross);
            Vector2 point = new Vector2(x, YToPx(PointY(_hoverIndex)));
            DrawCircle(vh, point, 3.6f * UiScale, PointColor, 16);
            DrawCircle(vh, point, 1.6f * UiScale, Color.white, 12);

            if (_tipMax.x > _tipMin.x && _tipMax.y > _tipMin.y)
            {
                DrawQuad(vh, _tipMin, _tipMax, TipBgColor);
                Color border = GridColor;
                border.a = 0.75f;
                float half = 0.6f * UiScale;
                Vector2 bl = _tipMin;
                Vector2 br = new Vector2(_tipMax.x, _tipMin.y);
                Vector2 tr = _tipMax;
                Vector2 tl = new Vector2(_tipMin.x, _tipMax.y);
                DrawSegment(vh, bl, br, half, border);
                DrawSegment(vh, br, tr, half, border);
                DrawSegment(vh, tr, tl, half, border);
                DrawSegment(vh, tl, bl, half, border);
            }
        }

        private float XToPx(double value)
        {
            double span = _xMax - _xMin;
            if (!(span > 1e-9)) return PlotRect.center.x;
            return PlotRect.xMin + (float)Mathf.Clamp01((float)((value - _xMin) / span)) * PlotRect.width;
        }

        protected float YToPx(double value)
        {
            if (!(_yMax > 1e-12) || double.IsNaN(value) || double.IsInfinity(value)) return PlotRect.yMin;
            double t = value / _yMax;
            if (t < 0.0) t = 0.0;
            if (t > 1.0) t = 1.0;
            return PlotRect.yMin + (float)t * PlotRect.height;
        }
    }
}
