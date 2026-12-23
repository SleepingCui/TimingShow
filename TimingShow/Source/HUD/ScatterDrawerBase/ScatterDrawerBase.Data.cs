using System.Collections.Generic;
using TimingShow.Diagnostics;
using UnityEngine;

namespace TimingShow.HUD
{
    public abstract partial class ScatterDrawerBase
    {

        protected virtual List<TimingScatterSample> ScatterSamples => ModContext.TimingScatterSamples;
        protected virtual int ScatterVersion => ModContext.TimingScatterVersion;
        private const float MinYRangeMs = 2f;
        private const float MinYPadMs = 1.5f;
        private const float YPadRatio = 0.08f;
        private const float ViewSmoothTauSeconds = 0.30f;
        private const float AvgSmoothTauSeconds = 0.30f;

        private readonly List<float> _avgValues = new List<float>(1024);
        private bool _avgAvailable;
        private float _avgCurrent;
        private float _avgSmoothValue;
        private bool _avgSmoothValid;
        private bool _avgLabelVisible;

        private bool _hasData;
        private bool _useTimeAxis;
        private float _minY;
        private float _maxY;
        private int _firstSourceIndex;
        private int _lastSourceIndex;
        private float _minTimeMs;
        private float _maxTimeMs;
        private float _liveLeftTimeMs;
        private float _liveRightTimeMs;
        private int _ignoredOutlierCount;
        private int _filterKept;
        private int _filterHidden;
        private int _highlightedSourceIndex = -1;
        private bool _highlightFocusPending;
        private int _visibleSampleCount;
        private readonly List<int> _visibleCandidates = new List<int>(1024);
        private readonly List<int> _selectedSourceIndices = new List<int>(1024);
        private ulong[] _sampleHeapPriorities = new ulong[1024];
        private int[] _sampleHeapSources = new int[1024];

        private float _smoothMinY;
        private float _smoothMaxY;
        private bool _smoothViewValid;
        private float _smoothSpanMs;
        private bool _smoothSpanValid;

        private float _dataYMin;
        private float _dataYMax;
        private readonly List<float> _robustScratch = new List<float>(256);
        private int _lastDataSignature = int.MinValue;
        private float _cachedTargetMinY;
        private float _cachedTargetMaxY;

        protected virtual bool HasSampleFilter => false;
        protected virtual bool IsSampleIncluded(int sourceIndex, float offset) => true;
        protected virtual bool HighlightSingleFilteredSample => false;
        protected int SampleFilterKept => _filterKept;
        protected int SampleFilterHidden => _filterHidden;
        protected int HighlightedSourceIndex => _highlightedSourceIndex;

        protected void RequestHighlightFocus()
        {
            _highlightFocusPending = true;
        }

        protected override void UpdateData()
        {
            ResetViewOnLayoutChange();

            int dataSignature = ComputeDataSignature();
            if (_hasData && dataSignature == _lastDataSignature)
            {
                RefreshLiveView();
                return;
            }
            _lastDataSignature = dataSignature;
            int previousHighlight = _highlightedSourceIndex;

            _visibleIndices.Clear();
            _renderPoints.Clear();
            _visibleSampleCount = 0;
            _hasData = false;
            _useTimeAxis = false;
            if (!_manualViewActive)
            {
                _minY = 0f;
                _maxY = 0f;
            }
            _firstSourceIndex = 0;
            _lastSourceIndex = 0;
            _minTimeMs = 0f;
            _maxTimeMs = 0f;
            _liveLeftTimeMs = 0f;
            _liveRightTimeMs = 0f;
            _avgValues.Clear();
            _avgAvailable = false;
            _avgCurrent = 0f;
            _ignoredOutlierCount = 0;
            _filterKept = 0;
            _filterHidden = 0;
            _highlightedSourceIndex = -1;

            List<TimingScatterSample> samples = ScatterSamples;
            int total = samples.Count;
            if (total == 0)
            {
                _smoothViewValid = false;
                _smoothSpanValid = false;
                _avgSmoothValid = false;
                ResetManualView();
                _autoXMin = 0f;
                _autoXMax = 0f;
                _dataXMin = 0f;
                _dataXMax = 0f;
                _autoYMin = 0f;
                _autoYMax = 0f;
                PrepareRenderLayers(0);
                return;
            }

            Settings settings = ModContext.Settings;
            bool finished = LevelFinished;

            int take = int.MaxValue;
            if (!FullRangeMode)
            {
                int window = settings != null ? Mathf.Clamp(settings.TimingScatter_SampleCount, 1, 100000) : 200;
                take = window;
            }

            long mark = PerfPhases.Mark();
            int collected = 0;
            int scanned = 0;
            for (int i = total - 1; i >= 0 && scanned < take; i--)
            {
                if (!samples[i].HasJudge) continue;
                scanned++;
                if (_playerFilter >= 0 && samples[i].PlayerId != _playerFilter) continue;
                if (!IsSampleIncluded(i, samples[i].OffsetMs))
                {
                    _filterHidden++;
                    continue;
                }
                _filterKept++;
                _visibleIndices.Add(i);
                collected++;
            }
            if (_filterKept == 1 && collected == 1 && HighlightSingleFilteredSample)
            {
                _highlightedSourceIndex = _visibleIndices[0];
                _visibleIndices.Clear();
                collected = 0;
                scanned = 0;
                for (int i = total - 1; i >= 0 && scanned < take; i--)
                {
                    if (!samples[i].HasJudge) continue;
                    scanned++;
                    if (_playerFilter >= 0 && samples[i].PlayerId != _playerFilter) continue;
                    _visibleIndices.Add(i);
                    collected++;
                }
            }
            PerfPhases.Record(PerfPhase.DataFilter, PerfPhases.Since(mark));
            if (collected == 0)
            {
                _smoothViewValid = false;
                _smoothSpanValid = false;
                _avgSmoothValid = false;
                ResetManualView();
                _autoXMin = 0f;
                _autoXMax = 0f;
                _dataXMin = 0f;
                _dataXMax = 0f;
                _autoYMin = 0f;
                _autoYMax = 0f;
                PrepareRenderLayers(0);
                return;
            }
            _visibleIndices.Reverse();
            if (finished && ScatterIgnoreOutliers)
            {
                mark = PerfPhases.Mark();
                collected = ApplyOutlierFilter(samples, collected);
                PerfPhases.Record(PerfPhase.DataOutliers, PerfPhases.Since(mark));

                if (PerfStatsRecorder.IsRecording && _ignoredOutlierCount > 0)
                    PerfStatsRecorder.GetDrawer(PerfName).OutliersExcluded += _ignoredOutlierCount;
            }

            mark = PerfPhases.Mark();
            float minOffset = float.MaxValue;
            float maxOffset = float.MinValue;
            float minTime = float.MaxValue;
            float maxTime = float.MinValue;
            bool timeValid = true;

            for (int i = 0; i < collected; i++)
            {
                TimingScatterSample s = samples[_visibleIndices[i]];
                if (s.OffsetMs < minOffset) minOffset = s.OffsetMs;
                if (s.OffsetMs > maxOffset) maxOffset = s.OffsetMs;

                if (s.TimeMs < 0f) timeValid = false;
                else
                {
                    if (s.TimeMs < minTime) minTime = s.TimeMs;
                    if (s.TimeMs > maxTime) maxTime = s.TimeMs;
                }
            }
            PerfPhases.Record(PerfPhase.DataBounds, PerfPhases.Since(mark));

            _dataYMin = minOffset;
            _dataYMax = maxOffset;

            _hasData = true;
            _firstSourceIndex = _visibleIndices[0];
            _lastSourceIndex = _visibleIndices[collected - 1];

            if (timeValid)
            {
                _minTimeMs = minTime;
                _maxTimeMs = maxTime;
            }
            bool wantHitAxis = ScatterUseHitAxis;
            _useTimeAxis = !wantHitAxis && timeValid && (maxTime - minTime) >= MinTimeAxisRangeMs;

            UpdateLiveTimeWindow();
            if (_useTimeAxis)
            {
                _dataXMin = minTime;
                _dataXMax = maxTime;
                _autoXMin = Mathf.Min(_liveLeftTimeMs, _liveRightTimeMs);
                _autoXMax = Mathf.Max(_liveLeftTimeMs, _liveRightTimeMs);
            }
            else
            {
                _dataXMin = _firstSourceIndex;
                _dataXMax = _lastSourceIndex;
                _autoXMin = _firstSourceIndex;
                _autoXMax = _lastSourceIndex;
            }

            int axisMode = _useTimeAxis ? 1 : 0;
            if (axisMode != _viewAxisMode)
            {
                _viewAxisMode = axisMode;
                ResetManualView();
            }

            float viewLow = minOffset;
            float viewHigh = maxOffset;
            if (RobustYViewport && collected >= RobustViewportMinSamples)
            {
                mark = PerfPhases.Mark();
                ComputeRobustYBounds(samples, collected, ref viewLow, ref viewHigh);
                if (_highlightedSourceIndex >= 0)
                {
                    float highlightedOffset = samples[_highlightedSourceIndex].OffsetMs;
                    if (highlightedOffset < viewLow) viewLow = highlightedOffset;
                    if (highlightedOffset > viewHigh) viewHigh = highlightedOffset;
                }
                PerfPhases.Record(PerfPhase.DataRobustBounds, PerfPhases.Since(mark));
            }

            float range = viewHigh - viewLow;
            float targetMinY;
            float targetMaxY;
            if (range < MinYRangeMs)
            {
                float mid = (viewLow + viewHigh) * 0.5f;
                targetMinY = mid - MinYRangeMs * 0.5f;
                targetMaxY = mid + MinYRangeMs * 0.5f;
            }
            else
            {
                float pad = Mathf.Max(MinYPadMs, range * YPadRatio);
                targetMinY = viewLow - pad;
                targetMaxY = viewHigh + pad;
            }

            _cachedTargetMinY = targetMinY;
            _cachedTargetMaxY = targetMaxY;
            ApplyViewScaling(targetMinY, targetMaxY, minOffset, maxOffset);

            if (!_manualViewActive)
            {
                _viewXMin = _autoXMin;
                _viewXMax = _autoXMax;
            }
            if (_highlightedSourceIndex >= 0)
            {
                if (_highlightFocusPending || previousHighlight != _highlightedSourceIndex) ResetManualView();
                if (!_manualViewActive) CenterViewOnSample(samples[_highlightedSourceIndex], _highlightedSourceIndex);
            }
            _highlightFocusPending = false;

            mark = PerfPhases.Mark();
            BuildAverageSeries(samples, collected);
            PerfPhases.Record(PerfPhase.DataAverage, PerfPhases.Since(mark));

            mark = PerfPhases.Mark();
            BuildRenderPoints(samples, collected);
            PerfPhases.Record(PerfPhase.DataRender, PerfPhases.Since(mark));
        }

        private int ComputeDataSignature()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + ScatterVersion;
                Rect rect = rectTransform.rect;
                hash = hash * 31 + rect.width.GetHashCode();
                hash = hash * 31 + rect.height.GetHashCode();
                hash = hash * 31 + ComputeSettingsHash();
                return hash;
            }
        }

        protected void InvalidateDataCache()
        {
            _lastDataSignature = int.MinValue;
        }

        private void RefreshLiveView()
        {
            UpdateLiveTimeWindow();

            if (_useTimeAxis)
            {
                _autoXMin = Mathf.Min(_liveLeftTimeMs, _liveRightTimeMs);
                _autoXMax = Mathf.Max(_liveLeftTimeMs, _liveRightTimeMs);
            }

            ApplyViewScaling(_cachedTargetMinY, _cachedTargetMaxY, _dataYMin, _dataYMax);

            if (!_manualViewActive)
            {
                _viewXMin = _autoXMin;
                _viewXMax = _autoXMax;
            }
            if (_highlightedSourceIndex >= 0 && !_manualViewActive)
                CenterViewOnSample(ScatterSamples[_highlightedSourceIndex], _highlightedSourceIndex);

            BuildRenderPoints(ScatterSamples, _visibleIndices.Count);
        }

        private int ApplyOutlierFilter(List<TimingScatterSample> samples, int count)
        {
            _ignoredOutlierCount = 0;
            if (count < 4) return count;

            _outlierScratch.Clear();
            for (int i = 0; i < count; i++)
            {
                float value = samples[_visibleIndices[i]].OffsetMs;
                if (!float.IsNaN(value)) _outlierScratch.Add(value);
            }
            if (_outlierScratch.Count < 4) return count;

            _outlierScratch.Sort();
            float q1 = _outlierScratch[Mathf.FloorToInt(_outlierScratch.Count * 0.25f)];
            float q3 = _outlierScratch[Mathf.FloorToInt(_outlierScratch.Count * 0.75f)];
            float iqr = q3 - q1;
            if (float.IsNaN(iqr) || float.IsInfinity(iqr)) return count;

            float lowerBound = q1 - 1.5f * iqr;
            float upperBound = q3 + 1.5f * iqr;

            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                float value = samples[_visibleIndices[i]].OffsetMs;
                if ((value >= lowerBound && value <= upperBound) || _visibleIndices[i] == _highlightedSourceIndex)
                {
                    _visibleIndices[kept++] = _visibleIndices[i];
                }
            }
            if (kept <= 0 || kept == count) return count;

            _ignoredOutlierCount = count - kept;
            _visibleIndices.RemoveRange(kept, _visibleIndices.Count - kept);
            return kept;
        }

        private void ComputeRobustYBounds(List<TimingScatterSample> samples, int collected, ref float low, ref float high)
        {
            _robustScratch.Clear();
            for (int i = 0; i < collected; i++)
            {
                float v = samples[_visibleIndices[i]].OffsetMs;
                if (float.IsNaN(v) || float.IsInfinity(v)) continue;
                _robustScratch.Add(v);
            }

            int n = _robustScratch.Count;
            if (n < RobustViewportMinSamples) return;

            _robustScratch.Sort();
            int loIndex = Mathf.Clamp(Mathf.FloorToInt((n - 1) * Mathf.Clamp01(RobustLowerPercentile)), 0, n - 1);
            int hiIndex = Mathf.Clamp(Mathf.CeilToInt((n - 1) * Mathf.Clamp01(RobustUpperPercentile)), 0, n - 1);
            if (hiIndex < loIndex) hiIndex = loIndex;

            low = _robustScratch[loIndex];
            high = _robustScratch[hiIndex];
        }

        private void UpdateLiveTimeWindow()
        {
            _liveLeftTimeMs = _minTimeMs;
            _liveRightTimeMs = _maxTimeMs;

            if (!LiveScrollActive)
            {
                _smoothSpanValid = false;
                return;
            }

            float now = (float)Patches.PlayStatePatches.GetSessionTimeMs();
            if (now <= _maxTimeMs) return;

            float spanTarget = Mathf.Max(MinTimeAxisRangeMs, _maxTimeMs - _minTimeMs);
            if (!_smoothSpanValid)
            {
                _smoothSpanMs = spanTarget;
                _smoothSpanValid = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / ViewSmoothTauSeconds);
                _smoothSpanMs = Mathf.Lerp(_smoothSpanMs, spanTarget, k);
            }

            _liveRightTimeMs = now;
            _liveLeftTimeMs = now - _smoothSpanMs;
        }

        private void ApplyViewScaling(float targetMinY, float targetMaxY, float dataMinY, float dataMaxY)
        {
            if (!LiveScrollActive)
            {
                _smoothViewValid = false;
                _autoYMin = targetMinY;
                _autoYMax = targetMaxY;
            }
            else
            {
                if (!_smoothViewValid)
                {
                    _smoothMinY = targetMinY;
                    _smoothMaxY = targetMaxY;
                    _smoothViewValid = true;
                }
                else
                {
                    float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / ViewSmoothTauSeconds);
                    _smoothMinY = Mathf.Lerp(_smoothMinY, targetMinY, k);
                    _smoothMaxY = Mathf.Lerp(_smoothMaxY, targetMaxY, k);
                }

                _smoothMinY = Mathf.Min(_smoothMinY, dataMinY);
                _smoothMaxY = Mathf.Max(_smoothMaxY, dataMaxY);

                _autoYMin = _smoothMinY;
                _autoYMax = _smoothMaxY;
            }

            if (!_manualViewActive)
            {
                _minY = _autoYMin;
                _maxY = _autoYMax;
                return;
            }
            if (_maxY < dataMinY || _minY > dataMaxY)
            {
                _minY = Mathf.Min(_minY, dataMinY);
                _maxY = Mathf.Max(_maxY, dataMaxY);
            }
        }

        private void BuildAverageSeries(List<TimingScatterSample> samples, int count)
        {
            Settings settings = ModContext.Settings;
            if (!ScatterShowAvgLine) return;
            bool dropOutliers = LevelFinished && ScatterIgnoreOutliers;
            bool restrictToVisible = dropOutliers || _playerFilter >= 0 || HasSampleFilter;

            int visible = 0;
            double sum = 0.0;
            int judged = 0;

            for (int i = 0; i < samples.Count && visible < count; i++)
            {
                TimingScatterSample s = samples[i];
                if (!s.HasJudge) continue;

                if (restrictToVisible && !(visible < count && _visibleIndices[visible] == i))
                    continue;

                sum += s.OffsetMs;
                judged++;

                if (_visibleIndices[visible] == i)
                {
                    _avgValues.Add((float)(sum / judged));
                    visible++;
                }
            }

            if (_avgValues.Count > 0)
            {
                _avgAvailable = true;
                _avgCurrent = _avgValues[_avgValues.Count - 1];
            }
        }

        private void BuildRenderPoints(List<TimingScatterSample> samples, int count)
        {
            BuildRenderPointsCore(samples, count);
            _pointLayerDataSerial++;
            PrepareRenderLayers(_renderPoints.Count);
        }

        private void BuildRenderPointsCore(List<TimingScatterSample> samples, int count)
        {
            _renderPoints.Clear();
            _visibleSampleCount = 0;
            _visibleCandidates.Clear();

            int limit = EffectivePointLimit;
            float viewSpan = _viewXMax - _viewXMin;
            bool viewXValid = viewSpan > 0f;
            bool viewYValid = _maxY - _minY > 0f;

            for (int i = 0; i < count; i++)
            {
                int sourceIndex = _visibleIndices[i];
                TimingScatterSample sample = samples[sourceIndex];
                if (IsSampleVisible(sample, sourceIndex, viewXValid, viewYValid)) _visibleCandidates.Add(sourceIndex);
            }

            _visibleSampleCount = _visibleCandidates.Count;
            if (_visibleSampleCount == 0) return;
            if (_visibleSampleCount <= limit)
            {
                for (int i = 0; i < _visibleCandidates.Count; i++)
                    _renderPoints.Add(ToRenderPoint(samples, _visibleCandidates[i]));
                RecordRenderedPoints(_visibleSampleCount);
                return;
            }

            bool reservedHighlight = _highlightedSourceIndex >= 0 && _visibleCandidates.Remove(_highlightedSourceIndex);
            int sampleLimit = reservedHighlight ? limit - 1 : limit;
            if (sampleLimit > 0)
            {
                EnsureSampleHeapCapacity(sampleLimit);
                SelectStableSampleCore(_visibleCandidates, sampleLimit, _selectedSourceIndices, _sampleHeapPriorities, _sampleHeapSources);
                for (int i = 0; i < _selectedSourceIndices.Count; i++)
                    _renderPoints.Add(ToRenderPoint(samples, _selectedSourceIndices[i]));
            }
            if (reservedHighlight)
            {
                RenderPoint highlighted = ToRenderPoint(samples, _highlightedSourceIndex);
                int insertAt = _renderPoints.Count;
                while (insertAt > 0 && _renderPoints[insertAt - 1].SourceIndex > highlighted.SourceIndex) insertAt--;
                _renderPoints.Insert(insertAt, highlighted);
            }
            RecordRenderedPoints(_visibleSampleCount);
        }

        private void RecordRenderedPoints(int sourceCount)
        {
            if (!PerfStatsRecorder.IsRecording) return;
            int dropped = sourceCount - _renderPoints.Count;
            if (dropped <= 0) return;
            PerfStatsRecorder.GetDrawer(PerfName).DroppedPoints += dropped;
        }

        private static RenderPoint ToRenderPoint(List<TimingScatterSample> samples, int sourceIndex)
        {
            TimingScatterSample s = samples[sourceIndex];
            return new RenderPoint
            {
                SourceIndex = sourceIndex,
                TimeMs = s.TimeMs,
                OffsetMs = s.OffsetMs,
                Judge = s.Judge,
                IsXPerfect = s.IsXPerfect,
                PlayerId = s.PlayerId
            };
        }

        private void EnsureSampleHeapCapacity(int limit)
        {
            if (_sampleHeapPriorities.Length >= limit) return;

            int size = _sampleHeapPriorities.Length;
            while (size < limit) size *= 2;
            _sampleHeapPriorities = new ulong[size];
            _sampleHeapSources = new int[size];
        }

        internal static void SelectStableSample(List<int> candidates, int limit, List<int> selected)
        {
            selected.Clear();
            if (candidates == null || candidates.Count == 0 || limit <= 0) return;
            if (limit >= candidates.Count)
            {
                selected.AddRange(candidates);
                selected.Sort();
                return;
            }

            SelectStableSampleCore(candidates, limit, selected, new ulong[limit], new int[limit]);
        }

        private static void SelectStableSampleCore(List<int> candidates, int limit, List<int> selected, ulong[] heapPriorities, int[] heapSources)
        {
            selected.Clear();
            int heapCount = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                int sourceIndex = candidates[i];
                ulong priority = StableSamplePriority(sourceIndex);
                if (heapCount < limit)
                {
                    PushSampleHeap(heapPriorities, heapSources, heapCount, priority, sourceIndex);
                    heapCount++;
                    continue;
                }

                if (!IsWorseSamplePriority(heapPriorities[0], heapSources[0], priority, sourceIndex)) continue;
                ReplaceSampleHeapRoot(heapPriorities, heapSources, heapCount, priority, sourceIndex);
            }

            for (int i = 0; i < heapCount; i++) selected.Add(heapSources[i]);
            selected.Sort();
        }

        internal static ulong StableSamplePriority(int sourceIndex)
        {
            unchecked
            {
                ulong value = (ulong)(uint)sourceIndex + 0x9E3779B97F4A7C15UL;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }
        }

        private static bool IsWorseSamplePriority(ulong priority, int sourceIndex, ulong otherPriority, int otherSourceIndex)
        {
            return priority > otherPriority || (priority == otherPriority && sourceIndex > otherSourceIndex);
        }

        private static void PushSampleHeap(ulong[] heapPriorities, int[] heapSources, int count, ulong priority, int sourceIndex)
        {
            int index = count;
            while (index > 0)
            {
                int parent = (index - 1) >> 1;
                if (!IsWorseSamplePriority(priority, sourceIndex, heapPriorities[parent], heapSources[parent])) break;

                heapPriorities[index] = heapPriorities[parent];
                heapSources[index] = heapSources[parent];
                index = parent;
            }

            heapPriorities[index] = priority;
            heapSources[index] = sourceIndex;
        }

        private static void ReplaceSampleHeapRoot(ulong[] heapPriorities, int[] heapSources, int count, ulong priority, int sourceIndex)
        {
            int index = 0;
            while (true)
            {
                int child = index * 2 + 1;
                if (child >= count) break;

                int right = child + 1;
                if (right < count && IsWorseSamplePriority(heapPriorities[right], heapSources[right], heapPriorities[child], heapSources[child]))
                    child = right;
                if (!IsWorseSamplePriority(heapPriorities[child], heapSources[child], priority, sourceIndex)) break;

                heapPriorities[index] = heapPriorities[child];
                heapSources[index] = heapSources[child];
                index = child;
            }

            heapPriorities[index] = priority;
            heapSources[index] = sourceIndex;
        }

        protected override int GetDataCount() => _renderPoints.Count;

        protected override float GetDataValue(int index) => _renderPoints[index].OffsetMs;

        protected override float GetMinY() => _minY;

        protected override float GetMaxY() => _maxY;

        private float DataX(TimingScatterSample sample, int sourceIndex)
        {
            return _useTimeAxis ? sample.TimeMs : sourceIndex;
        }

        private bool IsInsideViewX(TimingScatterSample sample, int sourceIndex, bool viewValid)
        {
            if (!viewValid) return true;
            float x = DataX(sample, sourceIndex);
            return x >= _viewXMin && x <= _viewXMax;
        }

        private bool IsSampleVisible(TimingScatterSample sample, int sourceIndex, bool viewXValid, bool viewYValid)
        {
            return viewYValid
                && IsInsideViewX(sample, sourceIndex, viewXValid)
                && sample.OffsetMs >= _minY && sample.OffsetMs <= _maxY
                && IsJudgeVisible(sample.Judge, sample.IsXPerfect);
        }

        private float NormalizedX(RenderPoint point)
        {
            float span = _viewXMax - _viewXMin;
            if (!(span > 0f)) return 0.5f;

            float x = _useTimeAxis ? point.TimeMs : point.SourceIndex;
            return (x - _viewXMin) / span;
        }

    }
}
