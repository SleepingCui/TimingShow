using System;
using System.Collections.Generic;

namespace TimingShow.HUD
{
    internal sealed class FatigueBucket
    {
        public int ComboStart;
        public int ComboEnd;
        public double MidCombo;
        public int SampleCount;
        public double MeanOffset;
        public double SigmaMs;
        public double Ur;
    }

    internal sealed class FatigueData
    {
        public const int BucketWidth = 10;
        public const int MinSamplesPerBucket = 5;
        public const int MinMaxCombo = 60;
        public FatigueBucket[] Buckets;
        public int TotalHits;
        public int MaxCombo;
        public bool SlopeAvailable;
        public double SlopePer100;
        public double R2;
        public bool R2Available;

        private sealed class BucketAccumulator
        {
            public int ComboStart;
            public int Count;
            public double Mean;
            public double M2;
        }

        public static FatigueData Compute(List<TimingScatterSample> samples, int playerId)
        {
            FatigueData data = new FatigueData();
            data.Buckets = new FatigueBucket[0];
            if (samples == null) return data;

            List<BucketAccumulator> accumulators = new List<BucketAccumulator>();
            int combo = 0;
            int totalHits = 0;
            int maxCombo = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                TimingScatterSample sample = samples[i];
                if (!sample.HasJudge) continue;
                if (playerId >= 0 && sample.PlayerId != playerId) continue;

                bool keepsStreak = HitMarginCompat.IsPerfectFamily(sample.Judge) || sample.Judge == HitMan.Auto;
                if (keepsStreak)
                {
                    combo++;
                    if (combo > maxCombo) maxCombo = combo;
                }
                else
                {
                    combo = 0;
                    continue;
                }

                if (sample.Judge == HitMan.Auto) continue;
                float offset = sample.OffsetMs;
                if (float.IsNaN(offset) || float.IsInfinity(offset)) continue;
                totalHits++;

                int bucketIndex = (combo - 1) / BucketWidth;
                while (accumulators.Count <= bucketIndex)
                {
                    BucketAccumulator added = new BucketAccumulator();
                    added.ComboStart = accumulators.Count * BucketWidth + 1;
                    accumulators.Add(added);
                }
                BucketAccumulator accumulator = accumulators[bucketIndex];
                accumulator.Count++;
                double value = offset;
                double delta = value - accumulator.Mean;
                accumulator.Mean += delta / accumulator.Count;
                accumulator.M2 += delta * (value - accumulator.Mean);
            }

            data.TotalHits = totalHits;
            data.MaxCombo = maxCombo;

            List<FatigueBucket> buckets = new List<FatigueBucket>();
            for (int i = 0; i < accumulators.Count; i++)
            {
                BucketAccumulator accumulator = accumulators[i];
                if (accumulator.Count < MinSamplesPerBucket) continue;

                FatigueBucket bucket = new FatigueBucket();
                bucket.ComboStart = accumulator.ComboStart;
                bucket.ComboEnd = accumulator.ComboStart + BucketWidth - 1;
                bucket.MidCombo = (bucket.ComboStart + bucket.ComboEnd) / 2.0;
                bucket.SampleCount = accumulator.Count;
                bucket.MeanOffset = accumulator.Mean;
                double variance = accumulator.M2 / accumulator.Count;
                if (variance < 0.0) variance = 0.0;
                bucket.SigmaMs = Math.Sqrt(variance);
                bucket.Ur = bucket.SigmaMs * 10.0;
                buckets.Add(bucket);
            }
            data.Buckets = buckets.ToArray();

            if (data.Buckets.Length < 2 || maxCombo < MinMaxCombo) return data;

            int bucketCount = data.Buckets.Length;
            double sumX = 0.0;
            double sumY = 0.0;
            for (int i = 0; i < bucketCount; i++)
            {
                sumX += data.Buckets[i].MidCombo;
                sumY += data.Buckets[i].SigmaMs;
            }
            double meanX = sumX / bucketCount;
            double meanY = sumY / bucketCount;
            double sxx = 0.0;
            double sxy = 0.0;
            for (int i = 0; i < bucketCount; i++)
            {
                double dx = data.Buckets[i].MidCombo - meanX;
                sxx += dx * dx;
                sxy += dx * (data.Buckets[i].SigmaMs - meanY);
            }
            if (sxx <= 0.0) return data;

            double slope = sxy / sxx;
            double intercept = meanY - slope * meanX;
            double sse = 0.0;
            double sst = 0.0;
            for (int i = 0; i < bucketCount; i++)
            {
                double y = data.Buckets[i].SigmaMs;
                double predicted = intercept + slope * data.Buckets[i].MidCombo;
                double residual = y - predicted;
                sse += residual * residual;
                double dy = y - meanY;
                sst += dy * dy;
            }

            data.SlopeAvailable = true;
            data.SlopePer100 = slope * 100.0;
            if (sst > 0.0)
            {
                data.R2 = 1.0 - sse / sst;
                data.R2Available = true;
            }
            return data;
        }
    }
}
