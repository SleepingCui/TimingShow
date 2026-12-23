using System;
using UnityEngine;

namespace TimingShow.HUD.LogGraphSettingsUI
{
    public sealed partial class LogGraphSettingsUI
    {
        private sealed class Draft
        {
            public float UiScale = 1.25f;
            public float CornerScale = 0.4f;
            public float PointSize = 4f;
            public bool ShowAllPoints;
            public int MaxRenderPoints = Settings.DefaultScatterRenderPoints;
            public bool IgnoreOutliers;
            public bool UseHitAxis;
            public bool UseJudgeColor = true;
            public bool DistinguishPlayers = true;
            public bool ShowZeroLine;
            public bool ShowAvgLine;
            public bool ShowGrid = true;
            public bool ShowJudgeBands = true;
            public bool ShowXpBand = true;
            public bool ShowHitDetails;
            public bool ShowPerfInfo;
            public bool BandUseLogDifficulty = true;
            public float BandThresholdBpm = 310f;
            public bool UseCustomFont;
            public string FontPath = "";
            public KeyCode ReportKey = KeyCode.F10;
            public Color BgColor = Color.black;
            public Color GridColor = Color.white;
            public Color PointColor = Color.white;
            public Color ZeroLineColor = Color.white;
            public Color AvgLineColor = Color.yellow;
            public Color AxisTextColor = Color.gray;
            public Color BandPerfectColor = Settings.LogGraph_DefaultBandPerfectColor;
            public Color BandElPerfectColor = Settings.LogGraph_DefaultBandElPerfectColor;
            public Color BandEarlyLateColor = Settings.LogGraph_DefaultBandEarlyLateColor;
            public Color BandXpColor = Settings.LogGraph_DefaultBandXpColor;

            public static Draft FromSettings(Settings s)
            {
                Draft d = new Draft();
                if (s == null) return d;

                d.UiScale = s.LogGraph_UIScale;
                d.CornerScale = s.LogGraph_CornerScale;
                d.PointSize = s.LogGraph_PointSize;
                d.ShowAllPoints = s.LogGraph_ShowAllPoints;
                d.MaxRenderPoints = s.LogGraph_MaxRenderPoints;
                d.IgnoreOutliers = s.LogGraph_IgnoreOutliers;
                d.UseHitAxis = s.LogGraph_UseHitAxis;
                d.UseJudgeColor = s.LogGraph_UseJudgeColor;
                d.DistinguishPlayers = s.LogGraph_DistinguishPlayers;
                d.ShowZeroLine = s.LogGraph_ShowZeroLine;
                d.ShowAvgLine = s.LogGraph_ShowAvgLine;
                d.ShowGrid = s.LogGraph_ShowGrid;
                d.ShowJudgeBands = s.LogGraph_ShowJudgeBands;
                d.ShowXpBand = s.LogGraph_ShowXpBand;
                d.ShowHitDetails = s.LogGraph_ShowHitDetails;
                d.ShowPerfInfo = s.LogGraph_ShowPerfInfo;
                d.BandUseLogDifficulty = s.LogGraph_BandUseLogDifficulty;
                d.BandThresholdBpm = s.LogGraph_BandThresholdBpm;
                d.UseCustomFont = s.LogGraph_UseCustomFont;
                d.FontPath = s.LogGraph_FontPath ?? "";
                d.ReportKey = s.ReportKey;
                d.BgColor = s.LogGraph_BgColor;
                d.GridColor = s.LogGraph_GridColor;
                d.PointColor = s.LogGraph_PointColor;
                d.ZeroLineColor = s.LogGraph_ZeroLineColor;
                d.AvgLineColor = s.LogGraph_AvgLineColor;
                d.AxisTextColor = s.LogGraph_AxisTextColor;
                d.BandPerfectColor = s.LogGraph_BandPerfectColor;
                d.BandElPerfectColor = s.LogGraph_BandElPerfectColor;
                d.BandEarlyLateColor = s.LogGraph_BandEarlyLateColor;
                d.BandXpColor = s.LogGraph_BandXpColor;
                return d;
            }

            public void ApplyTo(Settings s)
            {
                if (s == null) return;

                s.LogGraph_UIScale = UiScale;
                s.LogGraph_CornerScale = CornerScale;
                s.LogGraph_PointSize = PointSize;
                s.LogGraph_ShowAllPoints = ShowAllPoints;
                s.LogGraph_MaxRenderPoints = MaxRenderPoints;
                s.LogGraph_IgnoreOutliers = IgnoreOutliers;
                s.LogGraph_UseHitAxis = UseHitAxis;
                s.LogGraph_UseJudgeColor = UseJudgeColor;
                s.LogGraph_DistinguishPlayers = DistinguishPlayers;
                s.LogGraph_ShowZeroLine = ShowZeroLine;
                s.LogGraph_ShowAvgLine = ShowAvgLine;
                s.LogGraph_ShowGrid = ShowGrid;
                s.LogGraph_ShowJudgeBands = ShowJudgeBands;
                s.LogGraph_ShowXpBand = ShowXpBand;
                s.LogGraph_ShowHitDetails = ShowHitDetails;
                s.LogGraph_ShowPerfInfo = ShowPerfInfo;
                s.LogGraph_BandUseLogDifficulty = BandUseLogDifficulty;
                s.LogGraph_BandThresholdBpm = BandThresholdBpm;
                s.LogGraph_UseCustomFont = UseCustomFont;
                s.LogGraph_FontPath = FontPath ?? "";
                s.ReportKey = ReportKey;
                s.LogGraph_BgColor = BgColor;
                s.LogGraph_GridColor = GridColor;
                s.LogGraph_PointColor = PointColor;
                s.LogGraph_ZeroLineColor = ZeroLineColor;
                s.LogGraph_AvgLineColor = AvgLineColor;
                s.LogGraph_AxisTextColor = AxisTextColor;
                s.LogGraph_BandPerfectColor = BandPerfectColor;
                s.LogGraph_BandElPerfectColor = BandElPerfectColor;
                s.LogGraph_BandEarlyLateColor = BandEarlyLateColor;
                s.LogGraph_BandXpColor = BandXpColor;
            }
        }

        private string FormatValue(Row row)
        {
            float value = row.Get != null ? row.Get() : row.Min;
            if (row.ByteDisplay) return Mathf.RoundToInt(Mathf.Clamp01(value) * 255f).ToString();
            return value.ToString(row.Format);
        }

        private void CommitDraft()
        {
            Settings settings = S;
            if (settings == null) return;

            _draft.ApplyTo(settings);
            settings.Sanitize();
            _draft = Draft.FromSettings(settings);

            RefreshRowValues();
            RequestNotify();
            ScheduleSave();
            MarkDirty();
        }

        private void RefreshRowValues()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                Row row = _rows[i];
                if (row.Kind == RowKind.Slider && row.Value != null) row.Value.text = FormatValue(row);
            }

            RefreshColorPreview();
        }

        private void RequestNotify()
        {
            _notifyPending = true;
            _notifyReadyAt = Time.unscaledTime + NotifyInterval;
        }

        private void FlushNotify()
        {
            if (!_notifyPending) return;

            _notifyPending = false;
            if (_host != null) _host.OnLogGraphSettingsChanged();
        }

        private void ScheduleSave()
        {
            _savePending = true;
            _saveReadyAt = Time.unscaledTime + SaveDelay;
        }

        private void FlushPendingSave()
        {
            if (!_savePending) return;

            _savePending = false;
            SaveSettings();
        }

        private void ResetChartSettings()
        {
            Settings defaults = DefaultSettings;
            Settings settings = S;
            if (settings == null) return;

            settings.LogGraph_UIScale = defaults.LogGraph_UIScale;
            settings.LogGraph_CornerScale = defaults.LogGraph_CornerScale;
            settings.LogGraph_PointSize = defaults.LogGraph_PointSize;
            settings.LogGraph_ShowAllPoints = defaults.LogGraph_ShowAllPoints;
            settings.LogGraph_MaxRenderPoints = defaults.LogGraph_MaxRenderPoints;
            settings.LogGraph_IgnoreOutliers = defaults.LogGraph_IgnoreOutliers;
            settings.LogGraph_UseHitAxis = defaults.LogGraph_UseHitAxis;
            settings.LogGraph_UseJudgeColor = defaults.LogGraph_UseJudgeColor;
            settings.LogGraph_DistinguishPlayers = defaults.LogGraph_DistinguishPlayers;
            settings.LogGraph_ShowZeroLine = defaults.LogGraph_ShowZeroLine;
            settings.LogGraph_ShowAvgLine = defaults.LogGraph_ShowAvgLine;
            settings.LogGraph_ShowGrid = defaults.LogGraph_ShowGrid;
            settings.LogGraph_ShowJudgeBands = defaults.LogGraph_ShowJudgeBands;
            settings.LogGraph_ShowXpBand = defaults.LogGraph_ShowXpBand;
            settings.LogGraph_ShowHitDetails = defaults.LogGraph_ShowHitDetails;
            settings.LogGraph_ShowPerfInfo = defaults.LogGraph_ShowPerfInfo;
            settings.LogGraph_BandUseLogDifficulty = defaults.LogGraph_BandUseLogDifficulty;
            settings.LogGraph_BandThresholdBpm = defaults.LogGraph_BandThresholdBpm;
            settings.LogGraph_UseCustomFont = defaults.LogGraph_UseCustomFont;
            settings.LogGraph_FontPath = defaults.LogGraph_FontPath;
            settings.LogGraph_BgColor = defaults.LogGraph_BgColor;
            settings.LogGraph_GridColor = defaults.LogGraph_GridColor;
            settings.LogGraph_PointColor = defaults.LogGraph_PointColor;
            settings.LogGraph_ZeroLineColor = defaults.LogGraph_ZeroLineColor;
            settings.LogGraph_AvgLineColor = defaults.LogGraph_AvgLineColor;
            settings.LogGraph_AxisTextColor = defaults.LogGraph_AxisTextColor;
            settings.LogGraph_BandPerfectColor = defaults.LogGraph_BandPerfectColor;
            settings.LogGraph_BandElPerfectColor = defaults.LogGraph_BandElPerfectColor;
            settings.LogGraph_BandEarlyLateColor = defaults.LogGraph_BandEarlyLateColor;
            settings.LogGraph_BandXpColor = defaults.LogGraph_BandXpColor;

            _draft = Draft.FromSettings(settings);
            _colorIndex = 0;
            _activeRow = null;
            _hoverRow = null;
            _hoverResetRow = null;
            CommitDraft();
            RebuildRows();
        }

        private static void SaveSettings()
        {
            try
            {
                Settings settings = S;
                if (settings != null && !string.IsNullOrEmpty(ModContext.DataDirectory))
                    settings.Save(ModContext.DataDirectory);
            }
            catch (Exception e)
            {
                ModContext.Logger?.Error("[LogGraphSettingsUI] Failed to save settings: " + e.Message);
            }
        }

        private void MarkDirty()
        {
            if (_graphic != null) _graphic.MarkDirty();
            if (_rowsGraphic != null) _rowsGraphic.MarkDirty();
        }
    }
}
