using System.Globalization;

namespace TimingShow.HUD
{
    public sealed class LogFatigueDrawer : LogCurveDrawer
    {
        private FatigueData _data;

        internal void SetData(FatigueData data)
        {
            if (ReferenceEquals(_data, data)) return;
            _data = data;
            NotifyDataChanged();
        }

        protected override bool HasData => _data != null && _data.Buckets != null && _data.Buckets.Length > 0;
        protected override int PointCount => _data == null || _data.Buckets == null ? 0 : _data.Buckets.Length;
        protected override double PointX(int index) => _data.Buckets[index].MidCombo;
        protected override double PointY(int index) => _data.Buckets[index].SigmaMs;
        protected override string EmptyKey => "LogGraph_FatigueNoData";
        protected override string AxisXKey => "LogGraph_FatigueAxisX";
        protected override string AxisYKey => "LogGraph_FatigueAxisY";
        protected override string LegendKey => "LogGraph_FatigueLegend";

        protected override string FormatXTick(double value)
        {
            return value.ToString("F0", CultureInfo.InvariantCulture);
        }

        protected override string BuildTip(int index)
        {
            FatigueBucket bucket = _data.Buckets[index];
            string title = string.Format(CultureInfo.InvariantCulture, i18n.T("LogGraph_FatigueTipCombo"),
                bucket.ComboStart, bucket.ComboEnd);
            string sigma = bucket.SigmaMs.ToString("F2", CultureInfo.InvariantCulture);
            string mean = bucket.MeanOffset.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
            string count = bucket.SampleCount.ToString(CultureInfo.InvariantCulture);
            return "<b>" + title + "</b>\n"
                + i18n.T("LogGraph_FatigueTipSigma") + "  " + sigma + "\n"
                + i18n.T("LogGraph_FatigueTipMean") + "  " + mean + "\n"
                + i18n.T("LogGraph_FatigueTipSamples") + "  " + count;
        }
    }
}
