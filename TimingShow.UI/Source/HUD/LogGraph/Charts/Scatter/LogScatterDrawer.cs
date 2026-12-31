using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TimingShow.Logging;

namespace TimingShow.HUD
{
    public class LogScatterDrawer : ScatterDrawerBase
    {
        private const float GridSpacingPx = 120f;
        private List<TimingScatterSample> _samples = new List<TimingScatterSample>();
        private int _dataVersion;
        private bool _isAngle;
        private float _windowBpm;
        private int _difficulty = GameDifficulty.Unknown;
        private float _marginScale = 1f;
        private int _playerCount = 1;
        private LogScatterQuery _query = LogScatterQuery.Empty;
        private int _judgeMask = LogScatterJudgeLegend.AllMask;
        private int[] _hitOrdinals = new int[0];
        public TMP_FontAsset GraphFontAsset => CurrentFontAsset;

        public System.Action AxisMetricsChanged;

        protected override int ScatterPlayerCount
        {
            get { return _playerCount; }
        }

        protected override bool ScatterDistinguishPlayers
        {
            get { return LogSettings == null || LogSettings.LogGraph_DistinguishPlayers; }
        }

        protected override bool AllowPlayerFilter
        {
            get { return LogSettings == null || LogSettings.LogGraph_DistinguishPlayers; }
        }

        protected override void OnAxisMetricsChanged()
        {
            System.Action handler = AxisMetricsChanged;
            if (handler != null) handler();
        }
        
        protected override void ResetPlayerFilter()
        {
            _playerFilter = _playerCount > 1 ? 0 : -1;
        }

        public bool HasQueryFilter => _query.HasFilter;
        public int QueryKeptCount => SampleFilterKept;
        public int QueryHiddenCount => SampleFilterHidden;

        internal bool ShowJudgeLegend
        {
            get { return ScatterUseJudgeColor && !ColorPointsByPlayer; }
        }

        internal bool IsJudgeClassVisible(int index)
        {
            return index >= 0 && index < LogScatterJudgeLegend.Count && (_judgeMask & (1 << index)) != 0;
        }

        internal void ToggleJudgeClass(int index)
        {
            if (index < 0 || index >= LogScatterJudgeLegend.Count) return;

            int bit = 1 << index;
            int mask = (_judgeMask & bit) != 0 ? _judgeMask & ~bit : _judgeMask | bit;
            if (mask == _judgeMask) return;

            _judgeMask = mask;
            _dataVersion++;
            SetVerticesDirty();
        }

        protected override bool IsJudgeVisible(HitMan judge, bool isXPerfect)
        {
            if (!ShowJudgeLegend || _judgeMask == LogScatterJudgeLegend.AllMask) return true;
            return LogScatterJudgeLegend.IsVisible(_judgeMask, judge, isXPerfect);
        }

        protected override Color ResolveJudgeColor(HitMan judge, bool isXPerfect)
        {
            if (LogScatterJudgeLegend.Classify(judge, isXPerfect) == LogScatterJudgeLegend.XPerfect)
                return new Color32(255, 255, 255, byte.MaxValue);
            return base.ResolveJudgeColor(judge, isXPerfect);
        }

        internal void SetQuery(LogScatterQuery query)
        {
            query = query ?? LogScatterQuery.Empty;
            if (_query.Equals(query)) return;
            _query = query;
            _dataVersion++;
            RequestHighlightFocus();
            SetVerticesDirty();
        }

        protected override bool HasSampleFilter => _query.HasFilter;
        protected override bool HighlightSingleFilteredSample => true;

        protected override bool IsSampleIncluded(int sourceIndex, float offset)
        {
            if (_query.HasTiming && !_query.IncludesTiming(offset)) return false;
            if (_query.HasHit && (sourceIndex < 0 || sourceIndex >= _hitOrdinals.Length ||
                !_query.IncludesHit(_hitOrdinals[sourceIndex]))) return false;
            if (_query.JudgeMask != LogScatterJudgeLegend.AllMask)
            {
                TimingScatterSample sample = _samples[sourceIndex];
                if (!LogScatterJudgeLegend.IsVisible(_query.JudgeMask, sample.Judge, sample.IsXPerfect)) return false;
            }
            return true;
        }

        public void LoadLog(TimingLogData data)
        {
            _samples = data != null && data.Samples != null ? data.Samples : new List<TimingScatterSample>();
            _isAngle = data != null && data.IsAngle;
            _windowBpm = ComputeWindowBpm(data);
            _difficulty = data != null ? data.Difficulty : GameDifficulty.Unknown;
            _marginScale = data != null && data.MarginScale > 0f ? data.MarginScale : 1f;
            _playerCount = data != null && data.PlayerCount > 0 ? data.PlayerCount : 1;
            _hitOrdinals = new int[_samples.Count];
            int hitOrdinal = 0;
            for (int i = 0; i < _samples.Count; i++)
            {
                if (_samples[i].HasJudge) _hitOrdinals[i] = ++hitOrdinal;
            }
            _dataVersion++;
            RequestHighlightFocus();

            ResetPlayerFilter();
            ResetManualView();
            SetVerticesDirty();
        }



        protected override List<TimingScatterSample> ScatterSamples => _samples;
        protected override int ScatterVersion => _dataVersion;

        protected override bool LevelFinished => true;
        protected override string YUnitSuffix => _isAngle ? "°" : "ms";
        public override string GraphName => "";
        protected override string PerfName => "log-graph";
        
        protected override bool IsEnabled => true;
        protected override bool ShowGraph => true;

        protected override float Scale => LogSettings != null ? Mathf.Clamp(LogSettings.LogGraph_UIScale, 0.75f, 3f) : 1.25f;
        protected override bool ShowPerfInfo => LogSettings != null && LogSettings.LogGraph_ShowPerfInfo;

        protected override float PerfTextOffsetX(float scale)
        {
            return Mathf.Max(2f * scale, AxisBandLeft + 4f * scale);
        }

        protected override float PerfTextOffsetY(float scale, int fontSize)
        {
            return rectTransform.rect.height - AxisBandTop - 16f * (fontSize / 12f) - 4f * scale;
        }
        
        protected override bool ExternalPointerInput => true;
        protected override bool ResetViewOnSizeChange => false;
        
        protected override bool RobustYViewport => true;
        protected override float MaxZoomOutXFactor => 1.25f;
        protected override float MaxZoomOutYFactor => 2f;
        protected override bool ShowOutOfRangeIndicators => true;
        protected override bool DrawPlotFrame => true;
        protected override bool AxisLabelsInside => true;
        protected override bool AvgLabelStub => true;
        protected override float AvgLabelMaxWidthRatio => 0.28f;
        protected override bool HintInFooter => true;
        protected override float GridAlphaScale => 0.6f;
        protected override bool ShowGrid => LogSettings == null || LogSettings.LogGraph_ShowGrid;
        protected override bool UsesDynamicAxisTicks => true;

        protected override void DrawGridLines(VertexHelper vh, float w, float h)
        {
            if (UsesDynamicAxisTicks)
            {
                base.DrawGridLines(vh, w, h);
                return;
            }

            if (!ShowGrid)
            {
                base.DrawGridLines(vh, w, h);
                return;
            }

            float scale = Mathf.Max(0.01f, Scale);
            float halfWidth = Mathf.Max(0.25f, 1f * scale * 0.5f);

            Color color = GridColor;
            color.a = Mathf.Clamp(color.a * Mathf.Clamp01(GridAlphaScale), 0.10f, 0.65f);

            int xDivisions = Mathf.Clamp(Mathf.RoundToInt(w / GridSpacingPx), 4, 24);
            int yDivisions = Mathf.Clamp(Mathf.RoundToInt(h / GridSpacingPx), 4, 24);

            for (int i = 1; i < xDivisions; i++)
            {
                float x = w * i / xDivisions;
                DrawSegment(vh, new Vector2(x, 0f), new Vector2(x, h), halfWidth, color);
            }

            for (int i = 1; i < yDivisions; i++)
            {
                float y = h * i / yDivisions;
                DrawSegment(vh, new Vector2(0f, y), new Vector2(w, y), halfWidth, color);
            }
        }
        
        public void ReloadAppearance()
        {
            ApplyGraphFont();
            UpdateTextLayoutAndValues();
            SetVerticesDirty();
        }

        protected override bool AllowGameFontFallback => false;

        protected override TMP_FontAsset ResolveGraphFont()
        {
            bool custom = UseCustomFont && !string.IsNullOrEmpty((FontPath ?? "").Trim());
            if (custom)
            {
                TMP_FontAsset asset = base.ResolveGraphFont();
                if (asset != null && asset.atlasPopulationMode == AtlasPopulationMode.Dynamic)
                {
                    AddBundledFallback(asset);
                    return asset;
                }
            }

            return LogGraphFont.Resolve();
        }

        private static void AddBundledFallback(TMP_FontAsset asset)
        {
            TMP_FontAsset fallback = LogGraphFont.Resolve();
            if (fallback == null || ReferenceEquals(fallback, asset)) return;

            if (asset.fallbackFontAssetTable == null)
                asset.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (!asset.fallbackFontAssetTable.Contains(fallback))
                asset.fallbackFontAssetTable.Add(fallback);
        }
        
        private static Settings LogSettings => ModContext.Settings;

        protected override Color BgColor => LogSettings != null ? LogSettings.LogGraph_BgColor : new Color(0f, 0f, 0f, 0.60f);
        protected override Color GridColor => LogSettings != null ? LogSettings.LogGraph_GridColor : new Color(1f, 1f, 1f, 0.16f);
        protected override Color LineColor => LogSettings != null ? LogSettings.LogGraph_PointColor : new Color(0.30f, 0.76f, 1f, 1f);
        protected override bool UseCustomFont => LogSettings != null && LogSettings.LogGraph_UseCustomFont;
        protected override string FontPath => LogSettings != null ? LogSettings.LogGraph_FontPath : "";

        protected override bool ScatterIgnoreOutliers => LogSettings != null && LogSettings.LogGraph_IgnoreOutliers;
        protected override bool ScatterUseJudgeColor => LogSettings == null || LogSettings.LogGraph_UseJudgeColor;
        protected override bool ScatterUseHitAxis => LogSettings != null && LogSettings.LogGraph_UseHitAxis;
        protected override bool ScatterShowZeroLine => LogSettings != null && LogSettings.LogGraph_ShowZeroLine;
        protected override bool ScatterShowAvgLine => LogSettings != null && LogSettings.LogGraph_ShowAvgLine;
        protected override bool ScatterShowAllPoints => LogSettings != null && LogSettings.LogGraph_ShowAllPoints;
        protected override float ScatterPointSize => LogSettings != null ? LogSettings.LogGraph_PointSize : 4f;
        protected override bool ScatterShowHitDetails => LogSettings != null && LogSettings.LogGraph_ShowHitDetails;
        protected override Color ScatterPointColor => LogSettings != null ? LogSettings.LogGraph_PointColor : new Color(0.30f, 0.76f, 1f, 1f);
        protected override Color ScatterZeroLineColor => LogSettings != null ? LogSettings.LogGraph_ZeroLineColor : new Color(1f, 1f, 1f, 0.65f);
        protected override Color ScatterAvgLineColor => LogSettings != null ? LogSettings.LogGraph_AvgLineColor : new Color(1f, 0.85f, 0.20f, 0.95f);
        protected override Color ScatterAxisTextColor => LogSettings != null ? LogSettings.LogGraph_AxisTextColor : new Color(0.80f, 0.80f, 0.80f, 1f);

        protected override string FormatTimeTick(float ms, float step)
        {
            return (ms / 1000f).ToString("F1", CultureInfo.InvariantCulture) + "s";
        }

        private static float ComputeWindowBpm(TimingLogData data)
        {
            if (data == null || data.Bpm <= 0.0) return 0f;

            double pitch = data.Pitch > 0.0 ? data.Pitch : 1.0;
            double speed = data.Speed > 0.0 ? data.Speed : 1.0;
            double windowBpm = data.Bpm * pitch * speed;
            return windowBpm > 0.0 && !double.IsNaN(windowBpm) ? (float)windowBpm : 0f;
        }

        protected override void DrawBands(VertexHelper vh, float w, float h, Settings settings, float minY, float maxY)
        {
            if (settings == null || _isAngle) return;

            float rangeY = Mathf.Max(0.01f, maxY - minY);

            if (settings.LogGraph_ShowJudgeBands)
            {
                float perfectMs, elPerfectMs, passMs;
                TimingScatterDrawer.GetLogWindowMs(_windowBpm, ResolveThresholdBpm(settings), _marginScale,
                    out perfectMs, out elPerfectMs, out passMs);

                if (passMs > 0f)
                {
                    DrawBand(vh, w, h, rangeY, minY, -passMs, -elPerfectMs, settings.LogGraph_BandEarlyLateColor);
                    DrawBand(vh, w, h, rangeY, minY, elPerfectMs, passMs, settings.LogGraph_BandEarlyLateColor);
                    DrawBand(vh, w, h, rangeY, minY, -elPerfectMs, -perfectMs, settings.LogGraph_BandElPerfectColor);
                    DrawBand(vh, w, h, rangeY, minY, perfectMs, elPerfectMs, settings.LogGraph_BandElPerfectColor);
                    DrawBand(vh, w, h, rangeY, minY, -perfectMs, perfectMs, settings.LogGraph_BandPerfectColor);
                }
            }

            if (settings.LogGraph_ShowXpBand)
            {
                float xpMs = TimingScatterDrawer.GetLogXpWindowMs(_windowBpm, _marginScale);
                if (xpMs > 0f) DrawBand(vh, w, h, rangeY, minY, -xpMs, xpMs, settings.LogGraph_BandXpColor);
            }
        }

        private float ResolveThresholdBpm(Settings settings)
        {
            if (settings == null) return GameDifficulty.NormalThresholdBpm;
            if (_difficulty >= GameDifficulty.Lenient && settings.LogGraph_BandUseLogDifficulty) return GameDifficulty.ThresholdBpm(_difficulty);
            return Mathf.Clamp(settings.LogGraph_BandThresholdBpm, 100f, 600f);
        }

        protected override int ComputeSettingsHash()
        {
            unchecked
            {
                int hash = base.ComputeSettingsHash();
                Settings s = LogSettings;
                if (s == null) return hash;

                hash = hash * 31 + (s.LogGraph_ShowJudgeBands ? 1 : 0);
                hash = hash * 31 + (s.LogGraph_ShowXpBand ? 1 : 0);
                hash = hash * 31 + (s.LogGraph_BandUseLogDifficulty ? 1 : 0);
                hash = hash * 31 + s.LogGraph_BandThresholdBpm.GetHashCode();
                hash = hash * 31 + s.LogGraph_BandPerfectColor.GetHashCode();
                hash = hash * 31 + s.LogGraph_BandElPerfectColor.GetHashCode();
                hash = hash * 31 + s.LogGraph_BandEarlyLateColor.GetHashCode();
                hash = hash * 31 + s.LogGraph_BandXpColor.GetHashCode();
                return hash;
            }
        }

        protected override int ScatterMaxRenderPoints
        {
            get
            {
                int configured = DefaultRenderPoints;
                if (LogSettings != null)
                    configured = Mathf.Clamp(LogSettings.LogGraph_MaxRenderPoints, MinRenderPoints, MaxRenderPoints);

                return configured;
            }
        }

        protected override void UpdateTransform()
        {
            RectTransform rect = rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
