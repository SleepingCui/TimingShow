using System;
using System.Collections.Generic;

namespace TimingShow.HUD
{
    internal sealed class StabilityPoint
    {
        public int WindowStart;
        public int WindowEnd;
        public double Ur;
    }

    internal sealed class StabilityData
    {
        public const int WindowSize = 100;
        public const int MinWindowSize = 5;
        public StabilityPoint[] Points;
        public int TotalHits;
        public double MeanUr;
        public double MaxUr;
        public bool HasData;

        public static StabilityData Compute(List<TimingScatterSample> samples, int playerId)
        {
            StabilityData data = new StabilityData();
            data.Points = new StabilityPoint[0];
            if (samples == null) return data;

            double[] offsets = new double[samples.Count];
            int total = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                TimingScatterSample sample = samples[i];
                if (!sample.HasJudge) continue;
                if (playerId >= 0 && sample.PlayerId != playerId) continue;
                float offset = sample.OffsetMs;
                if (float.IsNaN(offset) || float.IsInfinity(offset)) continue;
                offsets[total] = offset;
                total++;
            }
            data.TotalHits = total;
            if (total < MinWindowSize) return data;

            List<StabilityPoint> points = new List<StabilityPoint>(total - MinWindowSize + 1);
            double urSum = 0.0;
            double maxUr = 0.0;
            int windowStart = 0;
            double sum = 0.0;
            double sumSq = 0.0;
            for (int i = 0; i < total; i++)
            {
                double value = offsets[i];
                sum += value;
                sumSq += value * value;
                if (i - windowStart + 1 > WindowSize)
                {
                    double dropped = offsets[windowStart];
                    sum -= dropped;
                    sumSq -= dropped * dropped;
                    windowStart++;
                }

                int windowCount = i - windowStart + 1;
                if (windowCount < MinWindowSize) continue;
                double mean = sum / windowCount;
                double variance = sumSq / windowCount - mean * mean;
                if (variance < 0.0) variance = 0.0;
                double ur = Math.Sqrt(variance) * 10.0;
                StabilityPoint point = new StabilityPoint();
                point.WindowStart = windowStart;
                point.WindowEnd = i;
                point.Ur = ur;
                points.Add(point);
                urSum += ur;
                if (ur > maxUr || points.Count == 1) maxUr = ur;
            }

            data.Points = points.ToArray();
            data.MeanUr = urSum / points.Count;
            data.MaxUr = maxUr;
            data.HasData = true;
            return data;
        }
    }
}
