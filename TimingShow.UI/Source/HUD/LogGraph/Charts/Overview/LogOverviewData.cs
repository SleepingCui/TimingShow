using System;
using System.Collections.Generic;
using TimingShow.Logging;

namespace TimingShow.HUD
{
    internal sealed class OverviewData
    {
        private static readonly int[] R150Order = { 9, 0, 1, 2, 3, 4, 5, 6, 7, 8, 10, 11, 12, 13, 14, 15 };
        private static readonly int[] LegacyOrder = { 9, 0, 1, 2, 4, 3, 6, 7, 8, 10, 11, 12, 13 };

        public int TotalHits;
        public int MaxCombo;
        public double Ur;
        public bool UrAvailable;
        public bool IsAngle;
        public int[] Counts = new int[16];
        public double Xacc;
        public bool XaccAvailable;
        public int RatioMode;
        public int RatioNumerator;
        public int RatioDenominator;
        public int XPerfectNumerator;
        public int XPerfectDenominator;
        public int XScore;
        public int MaxXScore;
        public bool IsR150;
        public bool HasData;
        public int[] VisibleMargins = new int[0];

        private int _normalPerfectCount;
        private int _perfectFamilyCount;

        public static OverviewData Compute(List<TimingScatterSample> samples, TimingLogData log, int playerId, int ratioMode)
        {
            OverviewData data = new OverviewData();
            data.IsAngle = log != null && log.IsAngle;
            data.IsR150 = IsR150Log(log);

            List<double> offsets = new List<double>();
            double weightedSum = 0.0;
            int weightedCount = 0;
            int combo = 0;
            int maxCombo = 0;
            int total = 0;
            int xPerfectCount = 0;
            HashSet<int> scorableFloors = new HashSet<int>();
            bool allHitsHaveExactFloorId = true;

            if (samples != null)
            {
                for (int i = 0; i < samples.Count; i++)
                {
                    TimingScatterSample sample = samples[i];
                    if (!sample.HasJudge) continue;
                    if (playerId >= 0 && sample.PlayerId != playerId) continue;

                    total++;
                    int judge = (int)sample.Judge;
                    if (judge >= 0 && judge < data.Counts.Length) data.Counts[judge]++;
                    if (sample.IsXPerfect) xPerfectCount++;
                    if (sample.Judge != HitMan.Auto && sample.Judge != HitMan.Midspin)
                    {
                        if (sample.HasFloorId && !sample.FloorIdEstimated && sample.FloorId > 0) scorableFloors.Add(sample.FloorId);
                        else allHitsHaveExactFloorId = false;
                    }

                    bool keepsStreak = HitMarginCompat.IsPerfectFamily(sample.Judge) || sample.Judge == HitMan.Auto;
                    if (keepsStreak)
                    {
                        combo++;
                        if (combo > maxCombo) maxCombo = combo;
                    }
                    else
                    {
                        combo = 0;
                    }

                    if (!data.IsAngle && IsFinite(sample.OffsetMs)) offsets.Add(sample.OffsetMs);

                    float? weight = XaccData.WeightOf(sample.Judge);
                    if (weight.HasValue)
                    {
                        weightedSum += weight.Value;
                        weightedCount++;
                    }
                }
            }

            data.TotalHits = total;
            data.MaxCombo = maxCombo;
            data.HasData = total > 0;
            data.XScore = data.Counts[(int)HitMan.XPerfect] * 2 + data.Counts[(int)HitMan.PerfectMinus] + data.Counts[(int)HitMan.PerfectPlus];
            int scorableFloorCount = allHitsHaveExactFloorId
                ? scorableFloors.Count
                : total - data.Counts[(int)HitMan.Auto] - data.Counts[(int)HitMan.Midspin]
                    - data.Counts[(int)HitMan.Multipress] - data.Counts[(int)HitMan.OverPress];
            data.MaxXScore = Math.Max(0, scorableFloorCount) * 2;
            data.UrAvailable = !data.IsAngle && offsets.Count > 0;
            if (data.UrAvailable) data.Ur = Calc.GetUr(offsets);
            data.XaccAvailable = total > 0 && weightedCount > 0;
            if (data.XaccAvailable) data.Xacc = weightedSum / weightedCount * 100.0;
            data.XPerfectNumerator = xPerfectCount;
            data.XPerfectDenominator = total - xPerfectCount;
            data._normalPerfectCount = data.IsR150 ? data.Counts[5] : data.Counts[3];
            data._perfectFamilyCount = data.Counts[2] + data.Counts[3] + data.Counts[4] + data.Counts[5] + data.Counts[6];
            data.BuildVisibleMargins();
            data.ApplyRatioMode(ratioMode);
            return data;
        }

        internal void ApplyRatioMode(int ratioMode)
        {
            RatioMode = ratioMode;
            if (ratioMode == Settings.RatioMode_PerfectFamily) RatioNumerator = _perfectFamilyCount;
            else if (ratioMode == Settings.RatioMode_XPerfect) RatioNumerator = XPerfectNumerator;
            else RatioNumerator = _normalPerfectCount;
            RatioDenominator = TotalHits - RatioNumerator;
        }

        private void BuildVisibleMargins()
        {
            int[] order = IsR150 ? R150Order : LegacyOrder;
            List<int> codes = new List<int>(16);
            for (int i = 0; i < order.Length; i++)
            {
                int code = order[i];
                if ((code == (int)HitMan.FailMiss || code == (int)HitMan.Auto) && Counts[code] == 0) continue;
                codes.Add(code);
            }
            if (!IsR150)
            {
                if (Counts[14] > 0) codes.Add(14);
                if (Counts[15] > 0) codes.Add(15);
            }
            VisibleMargins = codes.ToArray();
        }

        private static bool IsR150Log(TimingLogData log)
        {
            if (log == null || string.IsNullOrEmpty(log.HitMarginVersionText)) return false;
            return log.HitMarginVersionText.IndexOf("r150", StringComparison.OrdinalIgnoreCase) >= 0
                || log.HitMarginVersionText.IndexOf("Game34", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
