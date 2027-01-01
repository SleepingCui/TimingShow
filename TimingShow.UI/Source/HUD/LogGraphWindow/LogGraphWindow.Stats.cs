using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using UnityFileDialog;
using TimingShow.Options;

namespace TimingShow.HUD.LogGraphWindow
{
    public partial class LogGraphWindow
    {
        private static readonly string[] StatLabelKeys =
        {
            "LogGraph_StatTotalHits",
            "LogGraph_StatUR",
            "LogGraph_StatRatio",
            "LogGraph_StatXAcc"
        };

        private static readonly string[] DistributionStatLabelKeys =
        {
            "LogGraph_DistMean",
            "LogGraph_DistStdDev",
            "LogGraph_DistSkewness",
            "LogGraph_DistKurtosis",
            "LogGraph_DistMedian",
            "LogGraph_DistXPerfectRate",
            "LogGraph_DistCentralZone",
            "LogGraph_DistNonXPerfectEarly"
        };

        private static readonly string[] BaseStatsActionLabelKeys =
        {
            "LogGraph_StatsImport",
            "LogGraph_StatsResetScale"
        };

        private static readonly string[] DistributionStatsActionLabelKeys =
        {
            "LogGraph_DistNormalFit",
            "LogGraph_StatsImport",
            "LogGraph_StatsResetScale",
            "LogGraph_StatsNoClip"
        };

        private void CreateStatsTexts(Transform parent, TMP_FontAsset font)
        {
            _statsTitleText = CreateStatsText(parent, "StatsTitle", i18n.T("LogGraph_StatsTitle"), StatsLabelFontSize, StatsTitleColor, font);

            for (int i = 0; i < StatsRowCount; i++)
            {
                string key = i < StatLabelKeys.Length ? StatLabelKeys[i] : "";
                _statLabels[i] = CreateStatsText(parent, "StatLabel" + i, (i18n.T(key) ?? "").ToUpperInvariant(), StatsLabelFontSize, StatsLabelColor, font);
                _statValues[i] = CreateStatsText(parent, "StatValue" + i, "", StatsValueFontSize, StatsValueColor, font);
            }

            for (int i = 0; i < StatsActionMax; i++)
            {
                TextMeshProUGUI label = CreateStatsText(parent, "StatAction" + i, "", StatsLabelFontSize, StatsLabelColor, font);
                label.alignment = TextAlignmentOptions.Center;
                label.gameObject.SetActive(false);
                _statsActionLabels[i] = label;
            }
        }

        private static TextMeshProUGUI CreateStatsText(Transform parent, string name, string content,
            float fontSize, Color color, TMP_FontAsset font)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (go.GetComponent<RectTransform>() == null) go.AddComponent<RectTransform>();

            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.color = color;
            text.raycastTarget = false;
            text.richText = true;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            if (font != null) text.font = font;
            LogGraphFont.EnsureGlyphs(text.font, content);
            return text;
        }

        private void ApplyStatsFont(TMP_FontAsset font)
        {
            ApplyTextFont(_statsTitleText, font);
            for (int i = 0; i < _statLabels.Length; i++) ApplyTextFont(_statLabels[i], font);
            for (int i = 0; i < _statValues.Length; i++) ApplyTextFont(_statValues[i], font);
            for (int i = 0; i < _statsActionLabels.Length; i++) ApplyTextFont(_statsActionLabels[i], font);
        }


        private void RefreshStats()
        {
            if (!_statsComputed && _data != null)
            {
                ComputeStats();
            }

            PushViewData();

            switch (_view)
            {
                case GraphView.Distribution:
                    UpdateDistributionStatTexts();
                    break;
                case GraphView.Delta:
                    UpdateDeltaStatTexts();
                    break;
                case GraphView.Rolling:
                    UpdateRollingStatTexts();
                    break;
                case GraphView.ReturnMap:
                    UpdateReturnStatTexts();
                    break;
                case GraphView.Combo:
                    UpdateComboStatTexts();
                    break;
                case GraphView.Acf:
                    UpdateAcfStatTexts();
                    break;
                case GraphView.Segmented:
                    UpdatePhaseStatTexts();
                    break;
                case GraphView.Stability:
                    UpdateStabilityStatTexts();
                    break;
                case GraphView.Fatigue:
                    UpdateFatigueStatTexts();
                    break;
                default:
                    UpdateStatTexts();
                    break;
            }

            SetStatsSidebarVisible(StatsVisible);
        }

        private void ComputeStats()
        {
            _statTotal = 0;
            _statNormalPerfect = 0;
            _statPerfectFamily = 0;
            _statXPerfect = 0;
            _statUr = 0.0;

            _playerCount = _data != null && _data.PlayerCount > 0 ? _data.PlayerCount : 1;
            if (_playerCount > 4) _playerCount = 4;

            EnsureXaccData();

            for (int p = 0; p < 4; p++)
            {
                _statTotalByPlayer[p] = 0;
                _statNormalPerfectByPlayer[p] = 0;
                _statPerfectFamilyByPlayer[p] = 0;
                _statXPerfectByPlayer[p] = 0;
                _statUrByPlayer[p] = 0.0;
            }

            List<TimingScatterSample> samples = _data != null ? _data.Samples : null;
            if (samples != null)
            {
                List<double> all = new List<double>(samples.Count);
                List<double>[] perPlayer = new List<double>[_playerCount];
                for (int p = 0; p < _playerCount; p++) perPlayer[p] = new List<double>();

                for (int i = 0; i < samples.Count; i++)
                {
                    TimingScatterSample sample = samples[i];
                    if (!sample.HasJudge) continue;

                    int p = sample.PlayerId;
                    if (p < 0 || p >= _playerCount) p = 0;

                    _statTotal++;
                    _statTotalByPlayer[p]++;
                    if (HitMarginCompat.IsPerfectFamily(sample.Judge)) { _statPerfectFamily++; _statPerfectFamilyByPlayer[p]++; }
                    if (HitMarginCompat.IsNormalPerfect(sample.Judge)) { _statNormalPerfect++; _statNormalPerfectByPlayer[p]++; }
                    if (sample.IsXPerfect) { _statXPerfect++; _statXPerfectByPlayer[p]++; }

                    if (!float.IsNaN(sample.OffsetMs) && !float.IsInfinity(sample.OffsetMs))
                    {
                        all.Add(sample.OffsetMs);
                        perPlayer[p].Add(sample.OffsetMs);
                    }
                }

                if (all.Count > 0) _statUr = Calc.GetUr(all);
                for (int p = 0; p < _playerCount; p++)
                {
                    if (perPlayer[p].Count > 0) _statUrByPlayer[p] = Calc.GetUr(perPlayer[p]);
                }
            }

            bool isAngle = _data != null && _data.IsAngle;
            bool isR150 = _data != null && string.Equals(_data.HitMarginVersionText, "r150", StringComparison.OrdinalIgnoreCase);
            _distributionStats = DistributionStats.Compute(FilteredSamples(samples), DistributionStats.DefaultBinCount,
                !_distributionNoClip, isAngle, isR150);
            _statsComputed = true;
        }

        private List<TimingScatterSample> FilteredSamples(List<TimingScatterSample> samples)
        {
            int filter = _drawer != null ? _drawer.SelectedPlayerId : -1;
            if (filter < 0 || samples == null) return samples;

            List<TimingScatterSample> filtered = new List<TimingScatterSample>(samples.Count);
            for (int i = 0; i < samples.Count; i++)
            {
                if (samples[i].PlayerId == filter) filtered.Add(samples[i]);
            }
            return filtered;
        }

        private void OnPlayerFilterChanged()
        {
            _statsComputed = false;
            ClearChartCaches();
            UpdatePlayerButtonLabel();
            RefreshStats();

            if (_windowRect != null) ApplyLayout(_windowRect.sizeDelta, _windowRect.anchoredPosition);
        }
        
        private void UpdateStatTexts()
        {
            RestoreScatterStatLabels();

            Settings settings = ModContext.Settings;
            int percentDigits = settings != null ? settings.Perc3 : 1;
            int ratioDigits = settings != null ? settings.PercRatioHUD : 1;
            int ratioMode = settings != null ? settings.Ratio_Mode : Settings.RatioMode_NormalPerfect;

            int players = _playerCount > 1 ? _playerCount : 1;

            if (players <= 1)
            {
                _statTexts[0] = _statTotal.ToString();
                _statTexts[1] = _statUr.ToString("F" + percentDigits);
                _statTexts[2] = ComputeRatioText(_statTotal, _statNormalPerfect, _statPerfectFamily, _statXPerfect, ratioMode, ratioDigits);
                _statTexts[3] = ComputeXAccText(_statTotal, _statXPerfect, percentDigits);
            }
            else
            {
                _statTexts[0] = JoinPlayerValues(players, p => _statTotalByPlayer[p].ToString());
                _statTexts[1] = JoinPlayerValues(players, p => _statUrByPlayer[p].ToString("F" + percentDigits));
                _statTexts[2] = JoinPlayerValues(players, p => ComputeRatioText(
                    _statTotalByPlayer[p], _statNormalPerfectByPlayer[p], _statPerfectFamilyByPlayer[p], _statXPerfectByPlayer[p],
                    ratioMode, ratioDigits));
                _statTexts[3] = JoinPlayerValues(players, p => ComputeXAccText(_statTotalByPlayer[p], _statXPerfectByPlayer[p], percentDigits));
            }

            for (int i = 0; i < 4; i++) SetStatsText(_statValues[i], _statTexts[i]);
            for (int i = 4; i < StatsRowCount; i++) SetStatsText(_statValues[i], "");
        }

        private static string ComputeRatioText(int total, int normalPerfect, int perfectFamily, int xPerfect, int ratioMode, int ratioDigits)
        {
            int target;
            switch (ratioMode)
            {
                case Settings.RatioMode_PerfectFamily:
                    target = perfectFamily;
                    break;
                case Settings.RatioMode_XPerfect:
                    target = xPerfect;
                    break;
                default:
                    target = normalPerfect;
                    break;
            }

            int other = total - target;
            if (total == 0) return "0:1";
            if (other <= 0) return "infinity";
            return ((double)target / other).ToString("F" + ratioDigits) + ":1";
        }

        private static string ComputeXAccText(int total, int xPerfect, int percentDigits)
        {
            float xAcc = total > 0 ? (float)xPerfect / total * 100f : 0f;
            return xAcc.ToString("F" + percentDigits) + "%";
        }

        private static string JoinPlayerValues(int players, System.Func<int, string> value)
        {
            StringBuilder sb = new StringBuilder(64);
            for (int p = 0; p < players; p++)
            {
                if (p > 0) sb.Append("  ");
                sb.Append("<color=#");
                sb.Append(ColorUtility.ToHtmlStringRGB(Coop.PlayerColor(p)));
                sb.Append('>');
                sb.Append(Coop.Label(p));
                sb.Append(' ');
                sb.Append(value(p));
                sb.Append("</color>");
            }
            return sb.ToString();
        }

        private void RestoreScatterStatLabels()
        {
            for (int i = 0; i < StatsRowCount; i++)
            {
                if (_statLabels[i] == null) continue;
                string key = i < StatLabelKeys.Length ? StatLabelKeys[i] : "";
                SetStatsText(_statLabels[i], (i18n.T(key) ?? "").ToUpperInvariant());
            }

            SetStatsText(_statsTitleText, i18n.T("LogGraph_StatsTitle"));
        }

        private void UpdateDistributionStatTexts()
        {
            DistributionStats stats = _distributionStats;
            bool hasData = stats != null && stats.HasData;
            string unit = _data != null && _data.IsAngle ? "\u00b0" : "ms";

            for (int i = 0; i < StatsRowCount; i++)
            {
                if (_statLabels[i] == null) continue;
                SetStatsText(_statLabels[i], (i18n.T(DistributionStatLabelKeys[i]) ?? "").ToUpperInvariant());
            }

            string[] values = new string[StatsRowCount];
            values[0] = hasData ? FormatStat(stats.Mean, 2) + unit : "-";
            values[1] = hasData ? FormatStat(stats.StdDev, 2) + unit : "-";
            values[2] = hasData ? FormatStat(stats.Skewness, 3) : "-";
            values[3] = hasData ? FormatStat(stats.ExcessKurtosis, 3) : "-";
            int valid = hasData ? stats.ValidCount : 0;
            values[4] = hasData ? FormatStat(stats.Median, 2) + unit : "-";
            values[5] = hasData && valid > 0 ? FormatStat(100.0 * stats.XPerfectCount / valid, 2) + "%" : "-";
            values[6] = hasData && stats.HasCentralZone && valid > 0
                ? FormatStat(100.0 * stats.CentralZoneCount / valid, 2) + "%" : "-";
            values[7] = hasData && valid > 0
                ? FormatStat(100.0 * stats.NonXPerfectEarlyCount / valid, 2) + "%" : "-";

            for (int i = 0; i < StatsRowCount; i++) SetStatsText(_statValues[i], values[i]);

            if (_statsTitleText != null)
            {
                int clipped = hasData ? stats.ClippedCount : 0;
                string title = string.Format(i18n.T("LogGraph_DistSampleCount"), valid);
                if (clipped > 0) title = title + "  |  " + string.Format(i18n.T("LogGraph_DistClipped"), clipped);
                SetStatsText(_statsTitleText, title);
            }
        }

        private void UpdateDeltaStatTexts()
        {
            DeltaData data = _deltaData;
            bool hasData = data != null && data.HasData;
            string unit = UnitSuffix;

            ApplyChartStats(
                new[] { "LogGraph_DeltaPairs", "LogGraph_DeltaMeanAbs", "LogGraph_DeltaMedianAbs", "LogGraph_DeltaMean" },
                new[]
                {
                    hasData ? data.PairCount.ToString() : "-",
                    hasData ? FormatStat(data.MeanAbs, 2) + unit : "-",
                    hasData ? FormatStat(data.MedianAbs, 2) + unit : "-",
                    hasData ? FormatSigned(data.Mean, 2) + unit : "-"
                });
        }

        private void UpdateRollingStatTexts()
        {
            RollingData data = _rollingData;
            bool hasData = data != null && data.HasData;
            string unit = UnitSuffix;

            ApplyChartStats(
                new[] { "LogGraph_RollingHead", "LogGraph_RollingTail", "LogGraph_RollingDrift" },
                new[]
                {
                    hasData ? FormatStat(data.HeadMean, 2) + unit : "-",
                    hasData ? FormatStat(data.TailMean, 2) + unit : "-",
                    hasData ? FormatSigned(data.Drift, 2) + unit : "-",
                    ""
                });
        }

        private void UpdateReturnStatTexts()
        {
            ReturnData data = _returnData;
            bool hasData = data != null && data.HasData;

            string verdict = "-";
            if (hasData && !double.IsNaN(data.Correlation))
            {
                if (data.Correlation < -0.3) verdict = i18n.T("LogGraph_ReturnOvercorrect");
                else if (data.Correlation > 0.3) verdict = i18n.T("LogGraph_ReturnDrift");
                else verdict = i18n.T("LogGraph_ReturnIndependent");
            }

            ApplyChartStats(
                new[] { "LogGraph_ReturnPairs", "LogGraph_ReturnCorr", "LogGraph_ReturnVerdict" },
                new[]
                {
                    hasData ? data.PairCount.ToString() : "-",
                    hasData ? FormatStat(data.Correlation, 3) : "-",
                    verdict,
                    ""
                });
        }

        private void UpdateComboStatTexts()
        {
            ComboData data = _comboData;
            bool hasData = data != null && data.HasData;

            ApplyChartStats(
                new[] { "LogGraph_ComboStreaks", "LogGraph_ComboLongest", "LogGraph_ComboAverage" },
                new[]
                {
                    hasData ? data.RunCount.ToString() : "-",
                    hasData ? data.LongestRun.ToString() : "-",
                    hasData ? data.AverageRun.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) : "-",
                    ""
                });
        }

        private void UpdateAcfStatTexts()
        {
            AcfData data = _acfData;
            bool hasData = data != null && data.HasData;
            AcfEntry lag1 = hasData ? data.Lag1 : null;
            AcfEntry strongest = hasData ? data.Strongest : null;

            string lag1Pairs = lag1 != null ? lag1.Pairs.ToString() : "-";
            string lag1R = lag1 != null ? FormatStat(lag1.R, 3) : "-";
            string strongestLag = strongest != null ? "lag " + strongest.Lag : "-";
            string strongestR = strongest != null ? FormatStat(strongest.R, 3) : "-";

            ApplyChartStats(
                new[] { "LogGraph_AcfPairs", "LogGraph_AcfLag1", "LogGraph_AcfStrongest", "LogGraph_AcfStrongestR" },
                new[] { lag1Pairs, lag1R, strongestLag, strongestR });
        }

        private void UpdatePhaseStatTexts()
        {
            PhaseData data = _phaseData;
            bool hasData = data != null && data.HasData;
            ApplyChartStats(
                new[]
                {
                    "LogGraph_PhaseStatOverallUr",
                    "LogGraph_PhaseStatXPerfectRate",
                    "LogGraph_PhaseStatSevere",
                    "LogGraph_PhaseStatLateShare"
                },
                new[]
                {
                    hasData ? FormatStat(data.Ur, 2) : "-",
                    hasData ? FormatStat(data.XPerfectRate, 2) + "%" : "-",
                    hasData ? data.SevereCount.ToString() : "-",
                    hasData && data.SevereCount > 0 ? FormatStat(data.LateSevereShare, 2) + "%" : "-"
                });
        }

        private void UpdateStabilityStatTexts()
        {
            StabilityData data = _stabilityData;
            bool hasData = data != null && data.HasData && data.Points != null && data.Points.Length > 0;
            ApplyChartStats(
                new[]
                {
                    "LogGraph_StabilityStatMean",
                    "LogGraph_StabilityStatMax",
                    "LogGraph_StabilityStatWindowSize"
                },
                new[]
                {
                    hasData ? FormatStat(data.MeanUr, 2) : "-",
                    hasData ? FormatStat(data.MaxUr, 2) : "-",
                    StabilityData.WindowSize.ToString()
                });
        }

        private void UpdateFatigueStatTexts()
        {
            FatigueData data = _fatigueData;
            bool hasData = data != null && data.Buckets != null && data.Buckets.Length > 0;
            bool hasSlope = hasData && data.SlopeAvailable;
            ApplyChartStats(
                new[]
                {
                    "LogGraph_FatigueStatSlope",
                    "LogGraph_FatigueStatR2",
                    "LogGraph_FatigueStatMaxCombo",
                    "LogGraph_FatigueStatBuckets"
                },
                new[]
                {
                    hasSlope ? FormatSigned(data.SlopePer100, 2) + " ms" : "-",
                    hasSlope && data.R2Available ? FormatStat(data.R2, 3) : "-",
                    hasData ? data.MaxCombo.ToString() : "-",
                    hasData ? data.Buckets.Length.ToString() : "-"
                });
        }

        private void ApplyChartStats(string[] labelKeys, string[] values)
        {
            for (int i = 0; i < StatsRowCount; i++)
            {
                string label = i < labelKeys.Length ? (i18n.T(labelKeys[i]) ?? "").ToUpperInvariant() : "";
                SetStatsText(_statLabels[i], label);

                string value = i < values.Length ? values[i] : "";
                SetStatsText(_statValues[i], value);
            }

            SetStatsText(_statsTitleText, i18n.T("LogGraph_StatsTitle"));
        }

        private static void SetStatsText(TextMeshProUGUI text, string value)
        {
            if (text == null) return;
            if (text.text == value) return;

            text.text = value;
            LogGraphFont.EnsureGlyphs(text.font, value);
        }

        private void ExecuteStatsAction(int index)
        {
            if (_view == GraphView.Distribution)
            {
                switch (index)
                {
                    case DistributionActionNormalFit:
                        ToggleDistributionNormalFit();
                        break;
                    case DistributionActionImport:
                        ImportLogFile();
                        break;
                    case DistributionActionResetScale:
                        ResetUiScale();
                        break;
                    case DistributionActionNoClip:
                        ToggleDistributionNoClip();
                        break;
                }
                return;
            }

            switch (index)
            {
                case 0:
                    ImportLogFile();
                    break;
                case 1:
                    ResetUiScale();
                    break;
            }
        }

        private void ImportLogFile()
        {
            try
            {
                string selected = FileBrowser.PickFile(
                    OptionLogList.GetLogDirectory(),
                    "Log",
                    new[] { "json", "tlog", "gz" },
                    i18n.T("LogGraph_StatsImport"));

                if (string.IsNullOrWhiteSpace(selected)) return;
                BeginLoadLogPath(selected);
            }
            catch (Exception e)
            {
                ModLog.UnityLog("Failed to pick log file: " + e.Message);
            }
        }

        private void ResetUiScale()
        {
            Settings settings = ModContext.Settings;
            if (settings == null) return;

            settings.LogGraph_UIScale = 1.25f;
            settings.Sanitize();
            if (!string.IsNullOrEmpty(ModContext.DataDirectory)) settings.Save(ModContext.DataDirectory);
            OnLogGraphSettingsChanged();
            Trace("stats action: reset UI scale");
        }

        private void ToggleDistributionNoClip()
        {
            if (_view != GraphView.Distribution) return;

            _distributionNoClip = !_distributionNoClip;
            _statsComputed = false;
            RefreshStats();
            if (_windowRect != null) ApplyLayout(_windowRect.sizeDelta, _windowRect.anchoredPosition);
            Trace("stats action: clipping " + (_distributionNoClip ? "enabled" : "disabled"));
        }

        private void ToggleDistributionNormalFit()
        {
            if (_view != GraphView.Distribution || _distributionDrawer == null) return;

            _distributionDrawer.ToggleNormalFit();
            if (_windowRect != null) ApplyLayout(_windowRect.sizeDelta, _windowRect.anchoredPosition);
            Trace("stats action: normal fit");
        }

        private string UnitSuffix
        {
            get { return _data != null && _data.IsAngle ? "°" : "ms"; }
        }

        private static string FormatSigned(double value, int digits)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "-";
            string text = value.ToString("F" + digits, System.Globalization.CultureInfo.InvariantCulture);
            if (value > 0.0) text = "+" + text;
            return text;
        }

        private static string FormatStat(double value, int digits)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "-";
            return value.ToString("F" + digits, System.Globalization.CultureInfo.InvariantCulture);
        }


    }
}
