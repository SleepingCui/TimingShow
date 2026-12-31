using System;
using System.Collections.Generic;

namespace TimingShow.HUD
{
    internal sealed class PhaseSegment
    {
        public int Index;
        public int FirstHit;
        public int LastHit;
        public int HitCount;
        public int XPerfectCount;
        public double XPerfectRate;
        public int SevereCount;
        public double Ur;
        public bool UrAvailable;
    }

    internal sealed class PhaseData
    {
        public const int MaxSegments = 10;
        public PhaseSegment[] Segments;
        public int SegmentCount;
        public int TotalHits;
        public double Ur;
        public int XPerfectCount;
        public double XPerfectRate;
        public int SevereCount;
        public double LateSevereShare;
        public bool HasData;

        public static PhaseData Compute(List<TimingScatterSample> samples, int playerId)
        {
            PhaseData data = new PhaseData();
            data.Segments = new PhaseSegment[0];
            if (samples == null) return data;

            List<TimingScatterSample> hits = new List<TimingScatterSample>();
            for (int i = 0; i < samples.Count; i++)
            {
                TimingScatterSample sample = samples[i];
                if (!sample.HasJudge) continue;
                if (playerId >= 0 && sample.PlayerId != playerId) continue;
                float offset = sample.OffsetMs;
                if (float.IsNaN(offset) || float.IsInfinity(offset)) continue;
                hits.Add(sample);
            }

            int total = hits.Count;
            data.TotalHits = total;
            if (total == 0) return data;

            int segmentCount = Math.Min(MaxSegments, total);
            data.SegmentCount = segmentCount;
            data.Segments = new PhaseSegment[segmentCount];
            double overallMean = 0.0;
            double overallM2 = 0.0;
            for (int i = 0; i < segmentCount; i++)
            {
                int start = i * total / segmentCount;
                int end = (i + 1) * total / segmentCount;
                PhaseSegment segment = new PhaseSegment();
                segment.Index = i + 1;
                segment.FirstHit = start + 1;
                segment.LastHit = end;
                segment.HitCount = end - start;
                double segmentMean = 0.0;
                double segmentM2 = 0.0;
                for (int j = start; j < end; j++)
                {
                    TimingScatterSample sample = hits[j];
                    if (sample.Judge == HitMan.XPerfect)
                    {
                        segment.XPerfectCount++;
                        data.XPerfectCount++;
                    }
                    if (IsSevere(sample.Judge))
                    {
                        segment.SevereCount++;
                        data.SevereCount++;
                    }

                    double value = sample.OffsetMs;
                    int segmentSamples = j - start + 1;
                    double segmentDelta = value - segmentMean;
                    segmentMean += segmentDelta / segmentSamples;
                    segmentM2 += segmentDelta * (value - segmentMean);

                    double overallDelta = value - overallMean;
                    overallMean += overallDelta / (j + 1);
                    overallM2 += overallDelta * (value - overallMean);
                }
                segment.XPerfectRate = (double)segment.XPerfectCount / segment.HitCount * 100.0;
                segment.UrAvailable = segment.HitCount > 0;
                segment.Ur = UrFromM2(segmentM2, segment.HitCount);
                data.Segments[i] = segment;
            }

            data.Ur = UrFromM2(overallM2, total);
            data.XPerfectRate = (double)data.XPerfectCount / total * 100.0;
            int lateSegmentCount = (int)Math.Ceiling(segmentCount * 0.2);
            int lateSevere = 0;
            for (int i = segmentCount - lateSegmentCount; i < segmentCount; i++) lateSevere += data.Segments[i].SevereCount;
            data.LateSevereShare = data.SevereCount > 0 ? (double)lateSevere / data.SevereCount * 100.0 : 0.0;
            data.HasData = total >= 4;
            return data;
        }

        private static bool IsSevere(HitMan judge)
        {
            return judge == HitMan.TooEarly || judge == HitMan.VeryEarly || judge == HitMan.VeryLate || judge == HitMan.TooLate;
        }

        private static double UrFromM2(double m2, int count)
        {
            if (count <= 0) return 0.0;
            double variance = m2 / count;
            if (variance < 0.0) variance = 0.0;
            return Math.Sqrt(variance) * 10.0;
        }
    }
}
