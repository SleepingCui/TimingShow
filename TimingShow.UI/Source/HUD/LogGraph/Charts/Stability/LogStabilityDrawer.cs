using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD
{
    public sealed class LogStabilityDrawer : LogCurveDrawer
    {
        private StabilityData _data;

        internal void SetData(StabilityData data)
        {
            if (ReferenceEquals(_data, data)) return;
            _data = data;
            NotifyDataChanged();
        }

        protected override bool HasData => _data != null && _data.HasData;
        protected override int PointCount => _data == null || _data.Points == null ? 0 : _data.Points.Length;
        protected override double PointX(int index) => _data.Points[index].WindowEnd + 1.0;
        protected override double PointY(int index) => _data.Points[index].Ur;
        protected override string EmptyKey => "LogGraph_StabilityNoData";
        protected override string AxisXKey => "LogGraph_StabilityAxisX";
        protected override string AxisYKey => "LogGraph_StabilityAxisY";
        protected override string LegendKey => "LogGraph_StabilityLegend";

        protected override double MinimumYAxisMaximum => 10.0;

        protected override void DrawDecorations(VertexHelper vh)
        {
            Color reference = new Color32(242, 102, 77, 153);
            DrawDashedHorizontal(vh, YToPx(10.0), 6f * UiScale, 4f * UiScale, 0.75f * UiScale, reference);
        }

        protected override string FormatXTick(double value)
        {
            return value.ToString("F0", CultureInfo.InvariantCulture);
        }

        protected override string BuildTip(int index)
        {
            StabilityPoint point = _data.Points[index];
            string title = string.Format(CultureInfo.InvariantCulture, i18n.T("LogGraph_StabilityTipWindow"),
                point.WindowStart + 1, point.WindowEnd + 1);
            string value = point.Ur.ToString("F2", CultureInfo.InvariantCulture);
            return "<b>" + title + "</b>\n<color=#" + ColorToHex(PointColor) + ">"
                + i18n.T("LogGraph_StabilityLegend") + "</color>  " + value;
        }
    }
}
