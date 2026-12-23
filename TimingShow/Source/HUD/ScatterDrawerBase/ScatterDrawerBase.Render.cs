using System.Collections.Generic;
using System.Globalization;
using TimingShow.Diagnostics;
using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD
{
    public abstract partial class ScatterDrawerBase
    {
        protected virtual void DrawBands(VertexHelper vh, float w, float h, Settings settings, float minY, float maxY)
        {
        }

        protected virtual void RefreshBandWindow()
        {
        }

        protected const int MinRenderPoints = Settings.MinScatterRenderPoints;
        protected const int MaxRenderPoints = Settings.MaxScatterRenderPoints;
        protected const int DefaultRenderPoints = Settings.DefaultScatterRenderPoints;
        private const int FixedVertexBudget = 2048;
        private const int MaxMeshVertexCount = 65535;
        private const int MinCircleSegments = 6;
        private const int MaxCircleSegments = 16;
        private const int MaxAntiAliasPointCount = 1200;
        private const int MaxAvgLineAntialiasPoints = 2400;
        private const int MaxAvgLineJoints = 512;
        private const int MaxLayeredAvgLinePoints = 8000;
        private const int JointSegments = 12;
        private const float CircleFeatherPx = 0.6f;
        protected const int MaxSafePointCount = MaxRenderPoints;

        private static readonly Color DefaultPointColor = new Color(0.30f, 0.76f, 1f, 1f);
        private const float DefaultPointSize = 4f;
        private static readonly Color DefaultZeroLineColor = new Color(1f, 1f, 1f, 0.65f);
        private static readonly Color DefaultAvgLineColor = new Color(1f, 0.85f, 0.20f, 0.95f);
        private static readonly Color DefaultAxisTextColor = new Color(0.80f, 0.80f, 0.80f, 1f);
        private static readonly Color SingleMatchHighlightColor = LogGraphTheme.Accent;
        private const float SingleMatchBackgroundAlpha = 0.30f;

        private struct RenderPoint
        {
            public int SourceIndex;
            public float TimeMs;
            public float OffsetMs;
            public HitMan Judge;
            public bool IsXPerfect;
            public int PlayerId;
        }

        private readonly List<int> _visibleIndices = new List<int>(1024);
        private readonly List<RenderPoint> _renderPoints = new List<RenderPoint>(1024);
        private readonly List<float> _outlierScratch = new List<float>(1024);

        private const int MaxXAxisTicks = 16;
        private const int MaxYAxisTicks = 10;

        private readonly List<float> _xTickFractions = new List<float>(MaxXAxisTicks);
        private readonly List<float> _yTickFractions = new List<float>(MaxYAxisTicks);
        private readonly List<string> _xTickLabels = new List<string>(MaxXAxisTicks);
        private readonly List<string> _yTickLabels = new List<string>(MaxYAxisTicks);
        private int _xTickVisibleCount;
        private int _yTickVisibleCount;

        protected override void DrawReferenceLines(VertexHelper vh, float w, float h)
        {
            Settings settings = ModContext.Settings;
            if (settings == null) return;

            long mark = PerfPhases.Mark();
            DrawBands(vh, w, h, settings, _minY, _maxY);
            PerfPhases.Record(PerfPhase.DrawBands, PerfPhases.Since(mark));

            if (!ScatterShowZeroLine) return;
            if (_minY > 0f || _maxY < 0f) return;

            float rangeY = Mathf.Max(0.01f, _maxY - _minY);
            float y = Mathf.Clamp01((0f - _minY) / rangeY) * h;
            float halfWidth = Mathf.Max(0.5f, 1.5f * Mathf.Max(0.01f, Scale) * 0.5f);
            DrawSegment(vh, new Vector2(0f, y), new Vector2(w, y), halfWidth, ScatterZeroLineColor);
        }

        protected virtual bool IsJudgeVisible(HitMan judge, bool isXPerfect)
        {
            return true;
        }

        protected virtual Color ResolveJudgeColor(HitMan judge, bool isXPerfect)
        {
            return JColors.GetColor(judge, isXPerfect, true);
        }

        protected override void DrawSeries(VertexHelper vh, float w, float h)
        {
            int count = _renderPoints.Count;

            Settings settings = ModContext.Settings;
            float scale = Mathf.Max(0.01f, Scale);
            float radius = Mathf.Max(0.5f, (ScatterPointSize) * scale * 0.5f);
            float rangeY = Mathf.Max(0.01f, _maxY - _minY);

            if (DrawPlotFrame) DrawPlotFrameLines(vh, w, h);

            long mark = PerfPhases.Mark();
            DrawAverageLine(vh, w, h, settings, scale, rangeY);
            PerfPhases.Record(PerfPhase.DrawAverageLine, PerfPhases.Since(mark));

            if (_usesLayeredPoints && count > MaxRenderPoints)
            {
                if (PerfStatsRecorder.IsRecording)
                {
                    PerfStatsRecorder.DrawerStats ds = PerfStatsRecorder.GetDrawer(PerfName);
                    int layeredSegments = LayeredCircleSegmentsFor(count);
                    ds.LastSegments = layeredSegments;
                    ds.SegmentSum += layeredSegments;
                    ds.SegmentSamples++;
                }
                return;
            }

            bool antiAliasPoints = count <= MaxAntiAliasPointCount;
            int remainingVertexBudget = MaxMeshVertexCount - vh.currentVertCount - FixedVertexBudget;
            int circleSegments = CircleSegmentsFor(count, radius, antiAliasPoints, remainingVertexBudget);
            int highlightedSourceIndex = FindHighlightedSourceIndex();

            if (PerfStatsRecorder.IsRecording)
            {
                PerfStatsRecorder.DrawerStats ds = PerfStatsRecorder.GetDrawer(PerfName);
                ds.LastSegments = circleSegments;
                ds.SegmentSum += circleSegments;
                ds.SegmentSamples++;
            }

            mark = PerfPhases.Mark();
            DrawPointRange(vh, 0, count, w, h, circleSegments, antiAliasPoints, highlightedSourceIndex);
            PerfPhases.Record(PerfPhase.DrawPoints, PerfPhases.Since(mark));

            DrawPlayerLegendSwatches(vh, w, h);

            mark = PerfPhases.Mark();
            if (ShowOutOfRangeIndicators) DrawOutOfRangeMarkers(vh, w, h);
            PerfPhases.Record(PerfPhase.DrawOutOfRange, PerfPhases.Since(mark));

            mark = PerfPhases.Mark();
            DrawDetailPanel(vh, scale);
            PerfPhases.Record(PerfPhase.DrawDetail, PerfPhases.Since(mark));
        }

        private int FindHighlightedSourceIndex()
        {
            if (_highlightedSourceIndex < 0) return -1;
            for (int i = 0; i < _renderPoints.Count; i++)
            {
                if (_renderPoints[i].SourceIndex != _highlightedSourceIndex) continue;
                return _highlightedSourceIndex;
            }
            return -1;
        }

        private void DrawPointRange(VertexHelper vh, int startIndex, int endIndex, float w, float h, int circleSegments, bool antiAliasPoints, int highlightedSourceIndex)
        {
            if (startIndex < 0) startIndex = 0;
            int count = Mathf.Min(endIndex, _renderPoints.Count);
            bool judgeColor = ScatterUseJudgeColor;
            Color uniformColor = ScatterPointColor;
            float scale = Mathf.Max(0.01f, Scale);
            float radius = Mathf.Max(0.5f, (ScatterPointSize) * scale * 0.5f);
            bool colorByPlayer = ColorPointsByPlayer;

            HitMan runJudge = HitMan.Unknown;
            bool runXp = false;
            bool runValid = false;
            Color runColor = uniformColor;

            for (int i = startIndex; i < count; i++)
            {
                RenderPoint point = _renderPoints[i];
                if (!IsJudgeVisible(point.Judge, point.IsXPerfect)) continue;
                if (!TryGetPointLocalPosition(point, w, h, out Vector2 center)) continue;

                Color color;
                if (colorByPlayer)
                {
                    color = Coop.PlayerColor(point.PlayerId);
                }
                else if (!judgeColor)
                {
                    color = uniformColor;
                }
                else if (runValid && point.Judge == runJudge && point.IsXPerfect == runXp)
                {
                    color = runColor;
                }
                else
                {
                    runColor = ResolveJudgeColor(point.Judge, point.IsXPerfect);
                    runJudge = point.Judge;
                    runXp = point.IsXPerfect;
                    runValid = true;
                    color = runColor;
                }

                if (highlightedSourceIndex >= 0)
                {
                    if (point.SourceIndex != highlightedSourceIndex)
                    {
                        color.a *= SingleMatchBackgroundAlpha;
                        DrawCircle(vh, center, radius, circleSegments, color, antiAliasPoints);
                    }
                    else
                    {
                        DrawHighlightedPoint(vh, center, radius, circleSegments, color, scale);
                    }
                    continue;
                }
                DrawCircle(vh, center, radius, circleSegments, color, antiAliasPoints);
            }
        }

        protected void DrawBand(VertexHelper vh, float w, float h, float rangeY, float minY, float fromMs, float toMs, Color color)
        {
            float y0 = Mathf.Clamp01((fromMs - minY) / rangeY) * h;
            float y1 = Mathf.Clamp01((toMs - minY) / rangeY) * h;
            if (y1 - y0 < 0.5f) return;

            DrawQuad(vh, new Vector2(0f, y0), new Vector2(w, y1), color);
        }

        private void DrawPlotFrameLines(VertexHelper vh, float w, float h)
        {
            Color color = ScatterAxisTextColor;
            float scale = Mathf.Max(0.01f, Scale);
            float thickness = Mathf.Max(0.5f, 1f * scale * 0.5f);

            Color axisColor = color;
            axisColor.a *= 0.30f;
            DrawSegment(vh, new Vector2(0f, 0f), new Vector2(w, 0f), thickness, axisColor);
            DrawSegment(vh, new Vector2(0f, 0f), new Vector2(0f, h), thickness, axisColor);

            Color frameColor = color;
            frameColor.a *= 0.22f;
            DrawSegment(vh, new Vector2(0f, h), new Vector2(w, h), thickness, frameColor);
            DrawSegment(vh, new Vector2(w, 0f), new Vector2(w, h), thickness, frameColor);

            Color tickColor = color;
            tickColor.a *= 0.45f;
            float tick = Mathf.Max(2f, 4f * scale);
            float tickX = Mathf.Min(tick, Mathf.Max(0f, w * 0.25f));
            float tickY = Mathf.Min(tick, Mathf.Max(0f, h * 0.25f));

            if (UsesDynamicAxisTicks)
            {
                EnsureAxisTicksForDraw(w, h);

                for (int i = 0; i < _xTickFractions.Count; i++)
                {
                    float x = w * _xTickFractions[i];
                    DrawSegment(vh, new Vector2(x, 0f), new Vector2(x, tickY), thickness, tickColor);
                }

                for (int i = 0; i < _yTickFractions.Count; i++)
                {
                    float y = h * _yTickFractions[i];
                    DrawSegment(vh, new Vector2(0f, y), new Vector2(tickX, y), thickness, tickColor);
                }

                return;
            }

            DrawSegment(vh, new Vector2(0f, h), new Vector2(tickX, h), thickness, tickColor);
            DrawSegment(vh, new Vector2(0f, h * 0.5f), new Vector2(tickX, h * 0.5f), thickness, tickColor);
            DrawSegment(vh, new Vector2(0f, 0f), new Vector2(tickX, 0f), thickness, tickColor);
            DrawSegment(vh, new Vector2(0f, 0f), new Vector2(0f, tickY), thickness, tickColor);
            DrawSegment(vh, new Vector2(w, 0f), new Vector2(w, tickY), thickness, tickColor);
        }

        protected override void DrawGridLines(VertexHelper vh, float w, float h)
        {
            if (!ShowGrid)
            {
                base.DrawGridLines(vh, w, h);
                return;
            }

            float scale = Mathf.Max(0.01f, Scale);
            float halfWidth = Mathf.Max(0.25f, 1f * scale * 0.5f);

            Color color = GridColor;
            color.a = Mathf.Clamp(color.a * Mathf.Clamp01(GridAlphaScale), 0.10f, 0.65f);

            if (UsesDynamicAxisTicks)
            {
                EnsureAxisTicksForDraw(w, h);

                for (int i = 0; i < _xTickFractions.Count; i++)
                {
                    float x = w * _xTickFractions[i];
                    DrawSegment(vh, new Vector2(x, 0f), new Vector2(x, h), halfWidth, color);
                }

                for (int i = 0; i < _yTickFractions.Count; i++)
                {
                    float y = h * _yTickFractions[i];
                    DrawSegment(vh, new Vector2(0f, y), new Vector2(w, y), halfWidth, color);
                }

                return;
            }

            float[] fractions = GridLineFractions(GridDivisions);

            for (int i = 0; i < fractions.Length; i++)
            {
                float x = w * fractions[i];
                float y = h * fractions[i];
                DrawSegment(vh, new Vector2(x, 0f), new Vector2(x, h), halfWidth, color);
                DrawSegment(vh, new Vector2(0f, y), new Vector2(w, y), halfWidth, color);
            }
        }

        internal static float[] GridLineFractions(int divisions)
        {
            int n = Mathf.Clamp(divisions, 2, 20);
            float[] fractions = new float[n - 1];

            for (int i = 1; i < n; i++) fractions[i - 1] = (float)i / n;

            return fractions;
        }

        private void EnsureAxisTicksForDraw(float w, float h)
        {
            if (!UsesDynamicAxisTicks || !_hasData) return;
            if (_xTickFractions.Count > 0 || _yTickFractions.Count > 0) return;
            ComputeAxisTicks(w, h, Mathf.Max(0.01f, Scale));
        }

        private void ComputeAxisTicks(float w, float h, float scale)
        {
            _xTickFractions.Clear();
            _xTickLabels.Clear();
            _yTickFractions.Clear();
            _yTickLabels.Clear();

            if (!UsesDynamicAxisTicks || !_hasData || w <= 0f || h <= 0f) return;

            float spanX = _viewXMax - _viewXMin;
            if (spanX > 0f)
            {
                int target = Mathf.Clamp(Mathf.RoundToInt(w / (72f * scale)), 2, MaxXAxisTicks - 2);
                float step = NiceStep(spanX / target);
                if (_useTimeAxis)
                {
                    BuildXTicks(_viewXMin, _viewXMax, spanX, step, true);
                }
                else
                {
                    step = Mathf.Max(1f, Mathf.Ceil(step));
                    BuildXTicks(_viewXMin, _viewXMax, spanX, step, false);
                }
            }

            float spanY = _maxY - _minY;
            if (spanY > 0f)
            {
                int target = Mathf.Clamp(Mathf.RoundToInt(h / (24f * scale)), 2, MaxYAxisTicks - 2);
                BuildYTicks(_minY, _maxY, spanY, NiceStep(spanY / target));
            }
        }

        private void BuildXTicks(float min, float max, float span, float step, bool timeAxis)
        {
            if (!(step > 0f) || !(span > 0f)) return;

            int first = Mathf.CeilToInt(min / step);
            int last = Mathf.FloorToInt(max / step);
            if (last < first || last - first > 64) return;

            for (int k = first; k <= last && _xTickFractions.Count < MaxXAxisTicks; k++)
            {
                double value = (double)k * step;
                float fraction = (float)((value - min) / span);
                if (fraction < -1e-4f || fraction > 1f + 1e-4f) continue;

                _xTickFractions.Add(Mathf.Clamp01(fraction));
                _xTickLabels.Add(timeAxis ? FormatTimeTick((float)value, step) : FormatHitTick((float)value));
            }
        }

        private void BuildYTicks(float min, float max, float span, float step)
        {
            if (!(step > 0f) || !(span > 0f)) return;

            int first = Mathf.CeilToInt(min / step);
            int last = Mathf.FloorToInt(max / step);
            if (last < first || last - first > 32) return;

            for (int k = first; k <= last && _yTickFractions.Count < MaxYAxisTicks; k++)
            {
                double value = (double)k * step;
                float fraction = (float)((value - min) / span);
                if (fraction < -1e-4f || fraction > 1f + 1e-4f) continue;

                _yTickFractions.Add(Mathf.Clamp01(fraction));
                _yTickLabels.Add(FormatYAxisValue((float)value, step));
            }
        }

        private static float NiceStep(float raw)
        {
            if (!(raw > 0f) || float.IsNaN(raw) || float.IsInfinity(raw)) return 1f;

            float exponent = Mathf.Floor(Mathf.Log10(raw));
            float magnitude = Mathf.Pow(10f, exponent);
            float normalized = raw / magnitude;
            float nice = normalized <= 1f ? 1f
                : normalized <= 2f ? 2f
                : normalized <= 2.5f ? 2.5f
                : normalized <= 5f ? 5f
                : 10f;
            return nice * magnitude;
        }

        protected virtual string FormatTimeTick(float ms, float step)
        {
            float secondsStep = step / 1000f;
            int decimals = 0;
            while (decimals < 4 && Mathf.Abs(secondsStep - Mathf.Round(secondsStep)) > 0.0005f)
            {
                secondsStep *= 10f;
                decimals++;
            }

            return (ms / 1000f).ToString("F" + decimals, CultureInfo.InvariantCulture) + "s";
        }

        private static string FormatHitTick(float value)
        {
            int index = Mathf.RoundToInt(value) + 1;
            return "#" + index.ToString(CultureInfo.InvariantCulture);
        }

        private string FormatYAxisValue(float value, float step)
        {
            int decimals = step >= 10f ? 0 : step >= 1f ? 1 : step >= 0.1f ? 2 : step >= 0.01f ? 3 : 4;
            string magnitude = Mathf.Abs(value).ToString("F" + decimals, CultureInfo.InvariantCulture);
            if (value > 0f) return "+" + magnitude + YUnitSuffix;
            if (value < 0f) return "-" + magnitude + YUnitSuffix;
            return magnitude + YUnitSuffix;
        }

        private void DrawOutOfRangeMarkers(VertexHelper vh, float w, float h)
        {
            List<TimingScatterSample> samples = ScatterSamples;
            int count = Mathf.Min(_visibleIndices.Count, samples.Count);
            if (count <= 0) return;

            float scale = Mathf.Max(0.01f, Scale);
            float rangeY = Mathf.Max(0.01f, _maxY - _minY);
            float viewSpan = _viewXMax - _viewXMin;
            bool viewValid = viewSpan > 0f;
            bool judgeColor = ScatterUseJudgeColor;
            Color uniformColor = ScatterPointColor;
            float halfWidth = Mathf.Max(1.5f, 3.2f * scale);
            float height = Mathf.Max(2.5f, 5f * scale);
            float inset = Mathf.Max(1f, 1.5f * scale);
            int drawn = 0;

            for (int i = 0; i < count; i++)
            {
                int sourceIndex = _visibleIndices[i];
                TimingScatterSample sample = samples[sourceIndex];
                if (!IsJudgeVisible(sample.Judge, sample.IsXPerfect)) continue;
                if (!IsInsideViewX(sample, sourceIndex, viewValid)) continue;
                float ny = (sample.OffsetMs - _minY) / rangeY;
                if (ny >= 0f && ny <= 1f) continue;

                float nx = viewValid ? Mathf.Clamp01((DataX(sample, sourceIndex) - _viewXMin) / viewSpan) : 0.5f;
                float x = Mathf.Clamp(nx * w, halfWidth, Mathf.Max(halfWidth, w - halfWidth));
                bool above = ny > 1f;

                Color color = judgeColor ? ResolveJudgeColor(sample.Judge, sample.IsXPerfect) : uniformColor;
                color.a *= 0.85f;

                float baseY = above ? h - inset - height : inset + height;
                float tipY = above ? h - inset : inset;
                DrawTriangle(vh, new Vector2(x, baseY), new Vector2(x, tipY), halfWidth, color);

                drawn++;
                if (drawn >= MaxOutOfRangeIndicators) break;
            }
        }

        private void DrawTriangle(VertexHelper vh, Vector2 baseCenter, Vector2 tip, float halfWidth, Color color)
        {
            int baseIndex = vh.currentVertCount;
            vh.AddVert(new Vector3(baseCenter.x - halfWidth, baseCenter.y, 0f), color, Vector2.zero);
            vh.AddVert(new Vector3(baseCenter.x + halfWidth, baseCenter.y, 0f), color, Vector2.zero);
            vh.AddVert(new Vector3(tip.x, tip.y, 0f), color, Vector2.zero);
            vh.AddTriangle(baseIndex, baseIndex + 1, baseIndex + 2);
        }

        private const float MaxCircleSagittaPx = 0.14f;

        private static int CircleSegmentsFor(int pointCount, float radius, bool antiAlias, int remainingVertexBudget)
        {
            int verticesPerSegment = Mathf.Max(1, pointCount) * (antiAlias ? 2 : 1);
            int byBudget = Mathf.Max(0, remainingVertexBudget) / verticesPerSegment;

            int byRoundness = MaxCircleSegments;
            if (radius > MaxCircleSagittaPx)
            {
                float cosHalf = Mathf.Clamp(1f - MaxCircleSagittaPx / radius, -1f, 1f);
                float step = 2f * Mathf.Acos(cosHalf);
                if (step > 1e-4f) byRoundness = Mathf.CeilToInt((Mathf.PI * 2f) / step);
            }

            return Mathf.Clamp(Mathf.Min(byBudget, byRoundness), MinCircleSegments, MaxCircleSegments);
        }

        private static readonly Dictionary<int, Vector2[]> CircleUnitCache = new Dictionary<int, Vector2[]>();

        private static Vector2[] GetUnitCircle(int segments)
        {
            if (CircleUnitCache.TryGetValue(segments, out Vector2[] unit)) return unit;

            unit = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = (Mathf.PI * 2f * i) / segments;
                unit[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            CircleUnitCache[segments] = unit;
            return unit;
        }

        private void DrawCircle(VertexHelper vh, Vector2 center, float radius, int segments, Color color, bool antiAlias)
        {
            if (radius <= 0f) return;
            if (segments < 3) segments = 3;

            if (antiAlias) AddCirclePolygon(vh, center, radius + CircleFeatherPx, segments, FadeAlpha(color, 0.3f));
            AddCirclePolygon(vh, center, radius, segments, color);
        }

        private void DrawCircle(VertexHelper vh, Vector2 center, float radius, int segments, Color color)
        {
            DrawCircle(vh, center, radius, segments, color, true);
        }

        private void DrawHighlightedPoint(VertexHelper vh, Vector2 center, float radius, int segments, Color color, float scale)
        {
            segments = Mathf.Clamp(Mathf.Max(segments, MaxCircleSegments), MinCircleSegments, MaxCircleSegments);
            float haloRadius = radius + 5f * scale;
            DrawCircle(vh, center, haloRadius, segments, FadeAlpha(SingleMatchHighlightColor, 0.22f), true);

            float ringRadius = radius + Mathf.Max(3.2f, 3.2f * scale);
            DrawCircle(vh, center, ringRadius, segments, SingleMatchHighlightColor, true);

            float pointRadius = Mathf.Max(radius + scale, radius * 1.35f);
            DrawCircle(vh, center, pointRadius, segments, color, true);
        }

        private void AddCirclePolygon(VertexHelper vh, Vector2 center, float radius, int segments, Color color)
        {
            Vector2[] unit = GetUnitCircle(segments);
            int baseIndex = vh.currentVertCount;
            for (int i = 0; i < segments; i++)
            {
                Vector2 p = unit[i];
                vh.AddVert(new Vector3(center.x + p.x * radius, center.y + p.y * radius, 0f), color, Vector2.zero);
            }

            for (int i = 1; i < segments - 1; i++)
            {
                vh.AddTriangle(baseIndex, baseIndex + i, baseIndex + i + 1);
            }
        }

        private void DrawAverageLine(VertexHelper vh, float w, float h, Settings settings, float scale, float rangeY)
        {
            if (!_avgAvailable || !ScatterShowAvgLine) return;
            if (_avgValues.Count != _visibleIndices.Count || _avgValues.Count < 2) return;

            int count = _renderPoints.Count;
            float halfWidth = Mathf.Max(0.5f, 1.6f * scale * 0.5f);
            Color color = ScatterAvgLineColor;

            bool antiAlias = count <= MaxAvgLineAntialiasPoints;
            int cursor = 0;
            bool hasPrev = false;
            bool hasFirst = false;
            int joints = 0;
            Vector2 prev = Vector2.zero;
            Vector2 first = Vector2.zero;
            Vector2 lastDir = Vector2.zero;
            int step = 1;
            if (_usesLayeredPoints && count > MaxRenderPoints)
                step = Mathf.Max(1, Mathf.CeilToInt(count / (float)MaxLayeredAvgLinePoints));

            for (int i = 0; i < count; i += step)
            {
                RenderPoint point = _renderPoints[i];
                while (cursor < _avgValues.Count - 1 && _visibleIndices[cursor] < point.SourceIndex) cursor++;
                float avg = i == count - 1 && _avgSmoothValid ? _avgSmoothValue : _avgValues[cursor];
                float nx = NormalizedX(point);
                float ny = Mathf.Clamp01((avg - _minY) / rangeY);
                Vector2 cur = new Vector2(nx * w, ny * h);

                if (!hasFirst)
                {
                    first = cur;
                    hasFirst = true;
                }

                if (hasPrev)
                {
                    Vector2 dir = cur - prev;
                    if (dir.sqrMagnitude > 0.000001f)
                    {
                        dir = dir.normalized;
                        if (antiAlias && joints < MaxAvgLineJoints && lastDir != Vector2.zero && Vector2.Dot(lastDir, dir) < 0.985f)
                        {
                            DrawCircle(vh, prev, halfWidth, JointSegments, color, true);
                            joints++;
                        }
                        lastDir = dir;
                    }
                    DrawClippedSegment(vh, prev, cur, w, halfWidth, color, antiAlias);
                }
                prev = cur;
                hasPrev = true;
            }
            
            if (hasFirst && first.x > 0.01f)
                DrawClippedSegment(vh, new Vector2(0f, first.y), first, w, halfWidth, color, antiAlias);

            float currentAvg = _avgSmoothValid ? _avgSmoothValue : _avgCurrent;
            float tailNy = Mathf.Clamp01((currentAvg - _minY) / rangeY);
            if (hasPrev)
            {
                Vector2 tail = new Vector2(w, tailNy * h);
                DrawClippedSegment(vh, prev, tail, w, halfWidth, color, antiAlias);
            }
            else
            {
                DrawClippedSegment(vh, new Vector2(0f, tailNy * h), new Vector2(w, tailNy * h), w, halfWidth, color, antiAlias);
            }

            if (AvgLabelStub)
            {
                Color stub = color;
                stub.a *= 0.55f;
                float stubHalf = Mathf.Max(0.5f, halfWidth * 0.8f);
                DrawSegment(vh, new Vector2(w - 1f * scale, tailNy * h), new Vector2(w + 4f * scale, tailNy * h), stubHalf, stub);
            }
        }

        private void DrawClippedSegment(VertexHelper vh, Vector2 a, Vector2 b, float w, float halfWidth, Color color, bool antiAlias)
        {
            if (a.x > b.x) (a, b) = (b, a);
            if (b.x <= 0f || a.x >= w) return;

            float dx = b.x - a.x;
            if (a.x < 0f && dx > 0.0001f) a = new Vector2(0f, Mathf.Lerp(a.y, b.y, (0f - a.x) / dx));
            if (b.x > w && dx > 0.0001f) b = new Vector2(w, Mathf.Lerp(a.y, b.y, (w - a.x) / dx));

            if (b.x - a.x < 0.01f) return;

            if (!antiAlias)
            {
                DrawSegment(vh, a, b, halfWidth, color);
                return;
            }

            float feather = Mathf.Max(0.45f, halfWidth * 0.45f);
            DrawSegment(vh, a, b, halfWidth + feather, FadeAlpha(color, 0.18f));
            DrawSegment(vh, a, b, halfWidth + feather * 0.45f, FadeAlpha(color, 0.32f));
            DrawSegment(vh, a, b, halfWidth, color);
        }

        private static Color FadeAlpha(Color color, float factor)
        {
            color.a *= factor;
            return color;
        }

        private bool TryGetPointLocalPosition(RenderPoint point, float w, float h, out Vector2 local)
        {
            float rangeY = _maxY - _minY;
            if (!(rangeY > 0f))
            {
                local = Vector2.zero;
                return false;
            }

            float nx = NormalizedX(point);
            float ny = (point.OffsetMs - _minY) / rangeY;
            if (nx < 0f || nx > 1f || ny < 0f || ny > 1f)
            {
                local = Vector2.zero;
                return false;
            }

            local = new Vector2(nx * w, ny * h);
            return true;
        }

    }
}
