using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TimingShow.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD
{
    internal sealed class LogOverviewDrawer : LogChartDrawer
    {
        private static readonly Color PanelColor = new Color(1f, 1f, 1f, 0.035f);
        private static readonly Color PanelHoverColor = new Color(1f, 1f, 1f, 0.09f);
        private static readonly Color PanelBorderColor = new Color(1f, 1f, 1f, 0.10f);
        private static readonly Color MutedTextColor = new Color(0.60f, 0.64f, 0.70f, 1f);
        private static readonly Color TextColor = new Color(0.96f, 0.98f, 1f, 1f);
        private static readonly Color SecondaryTextColor = new Color(0.78f, 0.82f, 0.89f, 1f);
        private static readonly Color WarningColor = new Color(1f, 0.69f, 0.27f, 1f);
        private static readonly Color GreenColor = new Color(0.376f, 1f, 0.306f, 1f);
        private static readonly Color PurpleColor = new Color(0.851f, 0.345f, 1f, 1f);
        private static readonly Color BlueColor = new Color(0.129f, 0.588f, 0.953f, 1f);
        private static readonly Color OrangeColor = new Color(1f, 0.718f, 0.302f, 1f);
        private static readonly Color XScoreColor = new Color(1f, 0.82f, 0.36f, 1f);
        private static readonly Color DifficultyBgColor = new Color(0.129f, 0.588f, 0.953f, 0.13f);
        private static readonly Color DifficultyBorderColor = new Color(0.129f, 0.588f, 0.953f, 0.42f);
        private static readonly Color[] CardColors = { BlueColor, OrangeColor, PurpleColor, GreenColor, XScoreColor };
        private static readonly Color[] MarginColors =
        {
            new Color(1f, 0f, 0f, 1f),
            new Color(1f, 0.435f, 0.306f, 1f),
            new Color(0.627f, 1f, 0.306f, 1f),
            new Color(0.376f, 1f, 0.306f, 1f),
            new Color(0.302f, 0.800f, 1f, 1f),
            new Color(0.376f, 1f, 0.306f, 1f),
            new Color(0.627f, 1f, 0.306f, 1f),
            new Color(1f, 0.435f, 0.306f, 1f),
            new Color(1f, 0f, 0f, 1f),
            new Color(0f, 1f, 0.929f, 1f),
            new Color(0.851f, 0.345f, 1f, 1f),
            new Color(0.851f, 0.345f, 1f, 1f),
            new Color(1f, 1f, 1f, 1f),
            new Color(0.851f, 0.345f, 1f, 1f),
            new Color(0.533f, 0.533f, 0.533f, 1f),
            new Color(0.851f, 0.345f, 1f, 1f),
        };

        private const int MetricTotal = 0;
        private const int MetricMaxCombo = 1;
        private const int MetricUr = 2;
        private const int MetricRatio = 3;
        private const int MetricXScore = 4;
        private const int MetricCount = 5;
        private const int MarginSlotCount = 16;
        private const int ConditionCount = 4;
        private const int DetailRowCount = 6;

        private OverviewData _data;
        private TimingLogData _log;
        private float _scrollOffset;
        private float _maxScroll;
        private float _contentHeight;
        private float _lastWidth;
        private float _lastHeight;
        private bool _detailsExpanded;
        private bool _built;
        private bool _pointerInside;
        private bool _tooltipVisible;
        private bool _detailsHover;
        private Vector2 _pointerLocal;
        private string _tooltipKey;
        private string _tooltipShownKey;

        private Rect _tooltipRectLocal;
        private Rect _headerLineRect;
        private Rect _metricBandRect;
        private Rect _compositionRect;
        private Rect _emptyRect;
        private Rect _detailsButtonRect;
        private Rect _detailsPanelRect;
        private Rect _truncatedRect;
        private Rect _difficultyRect;
        private Rect _qualityAccentRect;
        private Rect _conditionsAccentRect;
        private Rect _xaccRect;
        private Rect _scrollTrackRect;
        private Rect _scrollThumbRect;
        private readonly Rect[] _metricRects = new Rect[MetricCount];
        private readonly Rect[] _marginRects = new Rect[MarginSlotCount];
        private readonly int[] _marginCodes = new int[MarginSlotCount];
        private int _marginCount;
        private int _metricColumns;
        private int _metricRows;
        private readonly string[] _metricTipKeys = new string[MetricCount];
        private string _xaccTipKey;
        private string _truncatedTipKey;

        private TextMeshProUGUI _kickerText;
        private TextMeshProUGUI _songText;
        private TextMeshProUGUI _difficultyText;
        private TextMeshProUGUI _timeText;
        private TextMeshProUGUI _modeText;
        private TextMeshProUGUI _truncatedText;
        private TextMeshProUGUI _qualityHeading;
        private TextMeshProUGUI _xaccLabel;
        private TextMeshProUGUI _xaccValue;
        private TextMeshProUGUI _emptyText;
        private TextMeshProUGUI _conditionsHeading;
        private TextMeshProUGUI _detailsToggleText;
        private readonly TextMeshProUGUI[] _metricTitles = new TextMeshProUGUI[MetricCount];
        private readonly TextMeshProUGUI[] _metricValues = new TextMeshProUGUI[MetricCount];
        private readonly TextMeshProUGUI[] _metricSubs = new TextMeshProUGUI[MetricCount];
        private readonly TextMeshProUGUI[] _marginLabels = new TextMeshProUGUI[MarginSlotCount];
        private readonly TextMeshProUGUI[] _marginValues = new TextMeshProUGUI[MarginSlotCount];
        private readonly TextMeshProUGUI[] _conditionLabels = new TextMeshProUGUI[ConditionCount];
        private readonly TextMeshProUGUI[] _conditionValues = new TextMeshProUGUI[ConditionCount];
        private readonly TextMeshProUGUI[] _detailLabels = new TextMeshProUGUI[DetailRowCount];
        private readonly TextMeshProUGUI[] _detailValues = new TextMeshProUGUI[DetailRowCount];
        private TextMeshProUGUI _tooltipText;

        public void SetData(OverviewData data, TimingLogData log)
        {
            _data = data;
            _log = log;
            _detailsExpanded = false;
            _scrollOffset = 0f;
            _tooltipKey = null;
            _tooltipVisible = false;
            if (_data != null && LogSettings != null) _data.ApplyRatioMode(LogSettings.Ratio_Mode);
            InvalidateLayout();
        }

        internal override void ReloadAppearance()
        {
            base.ReloadAppearance();
            if (_data != null && LogSettings != null) _data.ApplyRatioMode(LogSettings.Ratio_Mode);
            InvalidateLayout();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureBuilt();
            InvalidateLayout();
        }

        private void EnsureBuilt()
        {
            if (_built || !Initialized) return;
            _built = true;

            _kickerText = CreateText("Kicker", TextAlignmentOptions.TopLeft);
            _songText = CreateText("Song", TextAlignmentOptions.TopLeft);
            _songText.overflowMode = TextOverflowModes.Ellipsis;
            _difficultyText = CreateText("Difficulty", TextAlignmentOptions.MidlineLeft);
            _timeText = CreateText("AnalysisTime", TextAlignmentOptions.TopLeft);
            _modeText = CreateText("ValueMode", TextAlignmentOptions.TopLeft);
            _truncatedText = CreateText("Truncated", TextAlignmentOptions.TopRight);
            _truncatedText.overflowMode = TextOverflowModes.Ellipsis;
            _qualityHeading = CreateText("JudgmentQuality", TextAlignmentOptions.TopLeft);
            _xaccLabel = CreateText("XaccLabel", TextAlignmentOptions.TopRight);
            _xaccValue = CreateText("XaccValue", TextAlignmentOptions.TopRight);
            _emptyText = CreateText("EmptyReason", TextAlignmentOptions.TopLeft);
            _conditionsHeading = CreateText("UsageConditions", TextAlignmentOptions.TopLeft);
            _detailsToggleText = CreateText("DetailsToggle", TextAlignmentOptions.MidlineLeft);

            for (int i = 0; i < MetricCount; i++)
            {
                _metricTitles[i] = CreateText("MetricTitle" + i, TextAlignmentOptions.TopLeft);
                _metricTitles[i].overflowMode = TextOverflowModes.Ellipsis;
                _metricValues[i] = CreateText("MetricValue" + i, TextAlignmentOptions.TopLeft);
                _metricSubs[i] = CreateText("MetricSub" + i, TextAlignmentOptions.TopLeft);
                _metricSubs[i].overflowMode = TextOverflowModes.Ellipsis;
            }

            for (int i = 0; i < MarginSlotCount; i++)
            {
                _marginLabels[i] = CreateText("MarginLabel" + i, TextAlignmentOptions.TopLeft);
                _marginLabels[i].overflowMode = TextOverflowModes.Ellipsis;
                _marginValues[i] = CreateText("MarginValue" + i, TextAlignmentOptions.TopRight);
            }

            for (int i = 0; i < ConditionCount; i++)
            {
                _conditionLabels[i] = CreateText("ConditionLabel" + i, TextAlignmentOptions.TopLeft);
                _conditionValues[i] = CreateText("ConditionValue" + i, TextAlignmentOptions.TopLeft);
            }

            for (int i = 0; i < DetailRowCount; i++)
            {
                _detailLabels[i] = CreateText("DetailLabel" + i, TextAlignmentOptions.TopLeft);
                _detailLabels[i].overflowMode = TextOverflowModes.Ellipsis;
                _detailValues[i] = CreateText("DetailValue" + i, TextAlignmentOptions.TopLeft);
                _detailValues[i].textWrappingMode = TextWrappingModes.Normal;
                _detailValues[i].overflowMode = TextOverflowModes.Overflow;
            }

            _tooltipText = CreateText("Tooltip", TextAlignmentOptions.TopLeft);
            _tooltipText.textWrappingMode = TextWrappingModes.Normal;
            _tooltipText.overflowMode = TextOverflowModes.Overflow;
            SetActive(_tooltipText, false);
            HideAllLayoutTexts();
        }

        private TextMeshProUGUI CreateText(string name, TextAlignmentOptions alignment)
        {
            return base.CreateText(name, alignment, new Vector2(0f, 1f));
        }

        protected override void CreateTextComponents()
        {
            EnsureBuilt();
        }

        protected override void ComputeLayout(float width, float height)
        {
            HasPlot = width > 0f && height > 0f;
        }

        private void HideAllLayoutTexts()
        {
            SetActive(_kickerText, false);
            SetActive(_songText, false);
            SetActive(_difficultyText, false);
            SetActive(_timeText, false);
            SetActive(_modeText, false);
            SetActive(_truncatedText, false);
            SetActive(_qualityHeading, false);
            SetActive(_xaccLabel, false);
            SetActive(_xaccValue, false);
            SetActive(_emptyText, false);
            SetActive(_conditionsHeading, false);
            SetActive(_detailsToggleText, false);
            for (int i = 0; i < MetricCount; i++)
            {
                SetActive(_metricTitles[i], false);
                SetActive(_metricValues[i], false);
                SetActive(_metricSubs[i], false);
            }
            for (int i = 0; i < MarginSlotCount; i++)
            {
                SetActive(_marginLabels[i], false);
                SetActive(_marginValues[i], false);
            }
            for (int i = 0; i < ConditionCount; i++)
            {
                SetActive(_conditionLabels[i], false);
                SetActive(_conditionValues[i], false);
            }
            for (int i = 0; i < DetailRowCount; i++)
            {
                SetActive(_detailLabels[i], false);
                SetActive(_detailValues[i], false);
            }
        }

        private void ResetGeometry()
        {
            _headerLineRect = Rect.zero;
            _metricBandRect = Rect.zero;
            _compositionRect = Rect.zero;
            _emptyRect = Rect.zero;
            _detailsButtonRect = Rect.zero;
            _detailsPanelRect = Rect.zero;
            _truncatedRect = Rect.zero;
            _difficultyRect = Rect.zero;
            _qualityAccentRect = Rect.zero;
            _conditionsAccentRect = Rect.zero;
            _xaccRect = Rect.zero;
            _scrollTrackRect = Rect.zero;
            _scrollThumbRect = Rect.zero;
            _marginCount = 0;
            _metricColumns = 0;
            _metricRows = 0;
            _xaccTipKey = null;
            _truncatedTipKey = null;
            for (int i = 0; i < MetricCount; i++)
            {
                _metricRects[i] = Rect.zero;
                _metricTipKeys[i] = null;
            }
            for (int i = 0; i < MarginSlotCount; i++)
            {
                _marginRects[i] = Rect.zero;
                _marginCodes[i] = 0;
            }
        }

        protected override void ApplyTextLayout(float width, float height)
        {
            _lastWidth = width;
            _lastHeight = height;
            float scale = UiScale;
            float pad = 16f * scale;
            float gutter = 8f * scale;
            float contentX = pad;
            float contentWidth = Mathf.Max(32f, width - pad * 2f - gutter);
            float right = contentX + contentWidth;
            ResetGeometry();
            HideAllLayoutTexts();

            float kickerSize = Mathf.Max(7f, FontSize * 0.76f);
            float y = pad;

            ConfigureText(_kickerText, kickerSize, MutedTextColor, TextAlignmentOptions.TopLeft);
            _kickerText.text = i18n.T("LogGraph_OverviewTitle");
            float kickerHeight = kickerSize * 1.35f;
            PlaceContent(_kickerText, contentX, y, contentWidth, kickerHeight);

            float titleSize = Mathf.Max(18f, FontSize * 1.75f);
            float titleTop = y + kickerHeight - 1f * scale;
            float titleHeight = titleSize * 1.3f;
            float truncatedWidth = 0f;
            if (_log != null && _log.Truncated)
            {
                _truncatedTipKey = "LogGraph_OverviewTruncatedTip";
                ConfigureText(_truncatedText, Mathf.Max(8f, FontSize * 0.78f), WarningColor, TextAlignmentOptions.TopRight);
                _truncatedText.text = "⚠ " + i18n.T("LogGraph_OverviewTruncated");
                SetActive(_truncatedText, true);
                truncatedWidth = Mathf.Min(contentWidth * 0.56f, _truncatedText.GetPreferredValues(_truncatedText.text).x + 10f * scale);
                _truncatedRect = new Rect(right - truncatedWidth, titleTop - 1f * scale, truncatedWidth, titleSize * 0.9f + 3f * scale);
                PlaceContent(_truncatedText, right - truncatedWidth, titleTop, truncatedWidth, Mathf.Max(titleSize * 0.9f, _truncatedText.fontSize * 1.6f));
            }

            ConfigureText(_songText, titleSize, TextColor, TextAlignmentOptions.TopLeft);
            _songText.text = SongTitle(_log);
            float songWidth = Mathf.Max(32f, contentWidth - (truncatedWidth > 0f ? truncatedWidth + 8f * scale : 0f));
            PlaceContent(_songText, contentX, titleTop, songWidth, Mathf.Max(titleHeight, titleSize * 1.6f));
            y = titleTop + titleHeight + 2f * scale;

            float metaSize = Mathf.Max(8.5f, FontSize * 0.88f);
            float metaHeight = metaSize * 1.65f;
            float metaX = contentX;
            float metaTop = y;
            string difficulty = _log != null ? GameDifficulty.LocalizedLabel(_log.Difficulty) : i18n.T("LogGraph_OverviewUnknown");
            ConfigureText(_difficultyText, Mathf.Max(8.5f, metaSize * 0.96f), BlueColor, TextAlignmentOptions.MidlineLeft);
            _difficultyText.text = difficulty;
            SetActive(_difficultyText, true);
            float difficultyWidth = Mathf.Min(contentWidth, _difficultyText.GetPreferredValues(difficulty).x + 20f * scale);
            _difficultyRect = new Rect(metaX, metaTop + 1f * scale, difficultyWidth, metaHeight - 2f * scale);
            PlaceContent(_difficultyText, metaX + 9f * scale, metaTop, Mathf.Max(8f, difficultyWidth - 18f * scale), metaHeight);
            metaX += difficultyWidth + 10f * scale;

            string time = i18n.T("LogGraph_MetaAnalysisTime") + "  " + FormatTimestamp(_log != null ? _log.Timestamp : 0L);
            ConfigureText(_timeText, metaSize, SecondaryTextColor, TextAlignmentOptions.TopLeft);
            _timeText.text = time;
            SetActive(_timeText, true);
            float timeWidth = _timeText.GetPreferredValues(time).x + 4f * scale;
            if (metaX + timeWidth > right + 1f && metaX > contentX)
            {
                metaTop += metaHeight + 2f * scale;
                metaX = contentX;
            }
            timeWidth = Mathf.Min(timeWidth, contentWidth);
            PlaceContent(_timeText, metaX, metaTop, timeWidth, metaHeight);
            metaX += timeWidth + 12f * scale;

            string mode = i18n.T("LogGraph_MetaValueMode") + "  " + i18n.T(_log != null && _log.IsAngle ? "LogGraph_MetaAngle" : "LogGraph_MetaTiming");
            ConfigureText(_modeText, metaSize, SecondaryTextColor, TextAlignmentOptions.TopLeft);
            _modeText.text = mode;
            SetActive(_modeText, true);
            float modeWidth = _modeText.GetPreferredValues(mode).x + 4f * scale;
            if (metaX + modeWidth > right + 1f && metaX > contentX)
            {
                metaTop += metaHeight + 2f * scale;
                metaX = contentX;
            }
            PlaceContent(_modeText, metaX, metaTop, Mathf.Min(modeWidth, contentWidth), metaHeight);
            y = metaTop + metaHeight + 3f * scale;
            _headerLineRect = new Rect(contentX, y, contentWidth, Mathf.Max(1f, scale));
            y += 12f * scale;

            DrawMetrics(ref y, contentX, contentWidth, scale);
            DrawQuality(ref y, contentX, contentWidth, scale);
            DrawConditions(ref y, contentX, contentWidth, scale);
            DrawDetails(ref y, contentX, contentWidth, scale);

            float bottom = y + pad;
            _contentHeight = Mathf.Max(height, bottom);
            _maxScroll = Mathf.Max(0f, bottom - height);
            float previousScrollOffset = _scrollOffset;
            _scrollOffset = Mathf.Clamp(_scrollOffset, 0f, _maxScroll);
            if (Mathf.Abs(_scrollOffset - previousScrollOffset) > 0.001f)
            {
                ApplyTextLayout(width, height);
                return;
            }
            ApplyScrollGeometry(width, height, pad, scale);
            ApplyTooltipLayout();
        }

        private void DrawMetrics(ref float y, float contentX, float contentWidth, float scale)
        {
            int cardCount = _data != null && _data.IsAngle ? 4 : 5;
            float minCardWidth = 160f * scale;
            int columns;
            if (contentWidth >= minCardWidth * cardCount + 2f * scale * (cardCount - 1)) columns = cardCount;
            else if (contentWidth >= 118f * scale * 2f + 4f * scale) columns = 2;
            else columns = 1;
            int rows = (cardCount + columns - 1) / columns;
            _metricColumns = columns;
            _metricRows = rows;
            float cardHeight = 106f * scale;
            float bandTop = y;
            float bandHeight = rows * cardHeight;
            _metricBandRect = new Rect(contentX, bandTop, contentWidth, bandHeight);

            bool hasData = _data != null && _data.HasData;
            int[] order = _data != null && _data.IsAngle
                ? new[] { MetricTotal, MetricMaxCombo, MetricRatio, MetricXScore }
                : new[] { MetricTotal, MetricMaxCombo, MetricUr, MetricRatio, MetricXScore };

            for (int slot = 0; slot < cardCount; slot++)
            {
                int column = slot % columns;
                int row = slot / columns;
                float cellLeft = contentX + contentWidth * column / columns;
                float cellRight = contentX + contentWidth * (column + 1) / columns;
                float cellTop = bandTop + row * cardHeight;
                int index = order[slot];
                Rect cell = new Rect(cellLeft, cellTop, cellRight - cellLeft, cardHeight);
                _metricRects[index] = cell;

                string title;
                string value;
                string sub = "";
                string tip = null;
                bool unavailable = false;
                switch (index)
                {
                    case MetricTotal:
                        title = i18n.T("LogGraph_OverviewTotalHits");
                        value = hasData ? _data.TotalHits.ToString("N0", CultureInfo.InvariantCulture) : "—";
                        if (!hasData) { tip = "LogGraph_OverviewNoDataReason"; unavailable = true; }
                        break;
                    case MetricMaxCombo:
                        title = i18n.T("LogGraph_OverviewMaxCombo");
                        value = hasData ? _data.MaxCombo.ToString(CultureInfo.InvariantCulture) : "—";
                        if (!hasData) { tip = "LogGraph_OverviewNoDataReason"; unavailable = true; }
                        break;
                    case MetricUr:
                        title = i18n.T("LogGraph_OverviewUR");
                        if (!hasData) { value = "—"; tip = "LogGraph_OverviewNoDataReason"; unavailable = true; }
                        else if (!_data.UrAvailable) { value = "—"; tip = "LogGraph_OverviewUrUnavailable"; unavailable = true; }
                        else { value = _data.Ur.ToString("F2", CultureInfo.InvariantCulture); tip = "LogGraph_OverviewUrTip"; }
                        break;
                    case MetricRatio:
                        title = i18n.T("LogGraph_OverviewRatio") + " · " + i18n.T(RatioModeKey(_data != null ? _data.RatioMode : 0));
                        if (!hasData)
                        {
                            value = "—";
                            tip = "LogGraph_OverviewNoDataReason";
                            unavailable = true;
                        }
                        else
                        {
                            value = FormatRatio(_data.RatioNumerator, _data.RatioDenominator);
                            tip = "LogGraph_OverviewRatioTip";
                            if (_data.RatioNumerator + _data.RatioDenominator == 0) { value = "—"; unavailable = true; tip = "LogGraph_OverviewNoDataReason"; }
                        }
                        sub = i18n.T("LogGraph_OverviewXPerfectRatio") + "  " + (hasData ? FormatRatio(_data.XPerfectNumerator, _data.XPerfectDenominator) : "—");
                        break;
                    case MetricXScore:
                        title = i18n.T("LogGraph_OverviewXScore");
                        if (!hasData)
                        {
                            value = "—";
                            tip = "LogGraph_OverviewNoDataReason";
                            unavailable = true;
                        }
                        else
                        {
                            value = FormatXScore(_data);
                            tip = "LogGraph_OverviewXScoreTip";
                        }
                        break;
                    default:
                        title = "";
                        value = "—";
                        break;
                }
                _metricTipKeys[index] = tip;

                float titleSize = Mathf.Max(7.5f, FontSize * 0.76f);
                float valueSize = Mathf.Max(18f, FontSize * 1.95f);
                float subSize = Mathf.Max(7.5f, FontSize * 0.74f);
                float inset = 13f * scale;
                float textWidth = Mathf.Max(12f, cell.width - inset * 2f);

                ConfigureText(_metricTitles[index], titleSize, MutedTextColor, TextAlignmentOptions.TopLeft);
                _metricTitles[index].text = title;
                PlaceContent(_metricTitles[index], cell.xMin + inset, cell.yMin + 18f * scale, textWidth, titleSize * 1.6f);

                Color valueColor = unavailable ? MutedTextColor : TextColor;
                ConfigureText(_metricValues[index], valueSize, valueColor, TextAlignmentOptions.TopLeft);
                _metricValues[index].text = value;
                float valueTop = cell.yMin + 18f * scale + titleSize * 1.4f + 1f * scale;
                PlaceContent(_metricValues[index], cell.xMin + inset, valueTop, textWidth, valueSize * 1.28f);
                if (index == MetricXScore && hasData)
                {
                    float preferredWidth = _metricValues[index].GetPreferredValues(value).x;
                    if (preferredWidth > textWidth)
                    {
                        float fittedSize = Mathf.Max(Mathf.Max(10f, FontSize * 0.8f), valueSize * textWidth / preferredWidth);
                        ConfigureText(_metricValues[index], fittedSize, valueColor, TextAlignmentOptions.TopLeft);
                        _metricValues[index].SetVerticesDirty();
                        _metricValues[index].SetLayoutDirty();
                        PlaceContent(_metricValues[index], cell.xMin + inset, valueTop, textWidth, fittedSize * 1.28f);
                    }
                }

                if (!string.IsNullOrEmpty(sub))
                {
                    ConfigureText(_metricSubs[index], subSize, MutedTextColor, TextAlignmentOptions.TopLeft);
                    _metricSubs[index].text = sub;
                    PlaceContent(_metricSubs[index], cell.xMin + inset, valueTop + valueSize * 1.28f + 1f * scale, textWidth, subSize * 1.6f);
                }
            }
            y = bandTop + bandHeight + 16f * scale;
        }

        private void DrawQuality(ref float y, float contentX, float contentWidth, float scale)
        {
            float right = contentX + contentWidth;
            float headingSize = Mathf.Max(11f, FontSize * 1.12f);
            float headingHeight = headingSize * 1.35f;
            float top = y;
            float rightBlockWidth = Mathf.Min(180f * scale, contentWidth * 0.42f);
            float xaccLeft = right - rightBlockWidth;
            _qualityAccentRect = new Rect(contentX, top + 2f * scale, 3f * scale, headingHeight - 4f * scale);
            ConfigureText(_qualityHeading, headingSize, TextColor, TextAlignmentOptions.TopLeft);
            _qualityHeading.text = i18n.T("LogGraph_OverviewJudgmentQuality");
            PlaceContent(_qualityHeading, contentX + 10f * scale, top, Mathf.Max(24f, contentWidth - rightBlockWidth - 20f * scale), headingHeight);
            float labelSize = Mathf.Max(8f, FontSize * 0.76f);
            float xaccSize = Mathf.Max(16f, FontSize * 1.45f);
            ConfigureText(_xaccLabel, labelSize, MutedTextColor, TextAlignmentOptions.TopRight);
            _xaccLabel.text = i18n.T("LogGraph_OverviewXacc");
            PlaceContent(_xaccLabel, xaccLeft, top, rightBlockWidth, labelSize * 1.3f);
            bool hasData = _data != null && _data.HasData;
            Color xaccColor = !hasData || !_data.XaccAvailable ? MutedTextColor : GreenColor;
            ConfigureText(_xaccValue, xaccSize, xaccColor, TextAlignmentOptions.TopRight);
            _xaccValue.text = hasData && _data.XaccAvailable ? _data.Xacc.ToString("F2", CultureInfo.InvariantCulture) + "%" : "—";
            float xaccTop = top + labelSize * 1.3f;
            PlaceContent(_xaccValue, xaccLeft, xaccTop, rightBlockWidth, xaccSize * 1.3f);
            _xaccTipKey = !hasData ? "LogGraph_OverviewNoDataReason" : !_data.XaccAvailable ? "LogGraph_OverviewXaccUnavailable" : "LogGraph_OverviewXaccTip";
            float blockHeight = labelSize * 1.3f + xaccSize * 1.3f;
            _xaccRect = new Rect(xaccLeft, top, rightBlockWidth, blockHeight);
            y = top + Mathf.Max(headingHeight, blockHeight) + 7f * scale;

            if (!hasData)
            {
                float emptyHeight = FontSize * 1.55f + 20f * scale;
                _emptyRect = new Rect(contentX, y, contentWidth, emptyHeight);
                ConfigureText(_emptyText, FontSize, SecondaryTextColor, TextAlignmentOptions.TopLeft);
                _emptyText.text = i18n.T("LogGraph_OverviewNoDataReason");
                PlaceContent(_emptyText, contentX + 13f * scale, y + 10f * scale, Mathf.Max(16f, contentWidth - 26f * scale), emptyHeight - 18f * scale);
                y += emptyHeight + 18f * scale;
                return;
            }

            float barHeight = Mathf.Max(5f * scale, 6f);
            _compositionRect = new Rect(contentX, y, contentWidth, barHeight);
            y += barHeight + 10f * scale;

            _marginCount = 0;
            int[] codes = _data.VisibleMargins ?? new int[0];
            for (int i = 0; i < codes.Length && i < MarginSlotCount; i++)
            {
                _marginCodes[i] = codes[i];
                _marginCount++;
            }

            float gap = 8f * scale;
            float minItem = 128f * scale;
            int columns = Mathf.Clamp(Mathf.FloorToInt((contentWidth + gap) / (minItem + gap)), 1, 4);
            float itemWidth = (contentWidth - gap * (columns - 1)) / columns;
            float rowHeight = Mathf.Max(FontSize * 1.55f, 24f * scale);
            float itemLabelSize = Mathf.Max(9f, FontSize * 0.92f);
            float itemValueSize = Mathf.Max(10f, FontSize * 0.98f);
            int rows = (_marginCount + columns - 1) / columns;
            for (int i = 0; i < _marginCount; i++)
            {
                int row = i / columns;
                int column = i % columns;
                Rect rect = new Rect(contentX + column * (itemWidth + gap), y + row * rowHeight, itemWidth, rowHeight);
                _marginRects[i] = rect;
                int code = _marginCodes[i];
                int count = _data.Counts[code];
                ConfigureText(_marginLabels[i], itemLabelSize, SecondaryTextColor, TextAlignmentOptions.TopLeft);
                _marginLabels[i].text = i18n.T(MarginLabelKey(code, _data.IsR150));
                ConfigureText(_marginValues[i], itemValueSize, count > 0 ? TextColor : MutedTextColor, TextAlignmentOptions.TopRight);
                string countText = count.ToString("N0", CultureInfo.InvariantCulture);
                _marginValues[i].text = countText;
                SetActive(_marginValues[i], true);
                float valueWidth = Mathf.Max(24f * scale, _marginValues[i].GetPreferredValues(countText).x + 2f * scale);
                float labelWidth = Mathf.Max(8f, rect.width - 14f * scale - valueWidth - 4f * scale);
                PlaceContent(_marginLabels[i], rect.xMin + 14f * scale, rect.yMin + 2f * scale, labelWidth, Mathf.Max(rect.height - 4f * scale, itemLabelSize * 1.6f));
                PlaceContent(_marginValues[i], rect.xMin, rect.yMin + 2f * scale, rect.width - 8f * scale, rect.height - 4f * scale);
            }
            y += Mathf.Max(rows * rowHeight, rowHeight) + 14f * scale;
        }

        private void DrawConditions(ref float y, float contentX, float contentWidth, float scale)
        {
            float headingSize = Mathf.Max(11f, FontSize * 1.12f);
            float headingHeight = headingSize * 1.35f;
            float top = y;
            _conditionsAccentRect = new Rect(contentX, top + 2f * scale, 3f * scale, headingHeight - 4f * scale);
            ConfigureText(_conditionsHeading, headingSize, TextColor, TextAlignmentOptions.TopLeft);
            _conditionsHeading.text = i18n.T("LogGraph_OverviewConditions");
            PlaceContent(_conditionsHeading, contentX + 10f * scale, top, Mathf.Max(30f, contentWidth), headingHeight);
            y = top + headingHeight + 3f * scale;

            int columns;
            if (contentWidth >= 320f * scale) columns = 4;
            else if (contentWidth >= 150f * scale) columns = 2;
            else columns = 1;
            float gap = 10f * scale;
            float itemWidth = (contentWidth - gap * (columns - 1)) / columns;
            float labelSize = Mathf.Max(8f, FontSize * 0.76f);
            float valueSize = Mathf.Max(11f, FontSize * 1.12f);
            float labelHeight = labelSize * 1.3f;
            float valueHeight = valueSize * 1.32f;
            float rowHeight = labelHeight + valueHeight + 5f * scale;
            int rows = (ConditionCount + columns - 1) / columns;
            string[] labelKeys = { "LogGraph_MetaMarginScale", "LogGraph_MetaBpm", "LogGraph_MetaSpeed", "LogGraph_MetaPitch" };
            string[] values =
            {
                _log != null ? FormatNumber(_log.MarginScale, "F2") + "×" : "—",
                _log != null ? FormatNumber(_log.Bpm, "F2") : "—",
                _log != null ? FormatNumber(_log.Speed, "F2") + "×" : "—",
                _log != null ? FormatNumber(_log.Pitch, "F3") : "—",
            };
            for (int i = 0; i < ConditionCount; i++)
            {
                int row = i / columns;
                int column = i % columns;
                float left = contentX + column * (itemWidth + gap);
                float itemTop = y + row * rowHeight;
                ConfigureText(_conditionLabels[i], labelSize, MutedTextColor, TextAlignmentOptions.TopLeft);
                _conditionLabels[i].text = i18n.T(labelKeys[i]);
                PlaceContent(_conditionLabels[i], left, itemTop, itemWidth, labelHeight);
                ConfigureText(_conditionValues[i], valueSize, TextColor, TextAlignmentOptions.TopLeft);
                _conditionValues[i].text = values[i];
                PlaceContent(_conditionValues[i], left, itemTop + labelHeight, itemWidth, valueHeight);
            }
            y += rows * rowHeight + 10f * scale;
        }

        private void DrawDetails(ref float y, float contentX, float contentWidth, float scale)
        {
            float buttonHeight = Mathf.Max(30f * scale, FontSize * 2f);
            _detailsButtonRect = new Rect(contentX, y, contentWidth, buttonHeight);
            float buttonSize = Mathf.Max(9.5f, FontSize * 0.98f);
            ConfigureText(_detailsToggleText, buttonSize, BlueColor, TextAlignmentOptions.MidlineLeft);
            _detailsToggleText.text = i18n.T("LogGraph_OverviewDetails") + "    " + (_detailsExpanded ? "−" : "+");
            PlaceContent(_detailsToggleText, contentX + 12f * scale, y, Mathf.Max(16f, contentWidth - 24f * scale), buttonHeight);
            y += buttonHeight + 6f * scale;
            if (!_detailsExpanded) return;

            float panelTop = y;
            float panelPad = 12f * scale;
            float innerX = contentX + panelPad;
            float innerWidth = Mathf.Max(20f, contentWidth - panelPad * 2f);
            float labelSize = Mathf.Max(8f, FontSize * 0.78f);
            float valueSize = Mathf.Max(10f, FontSize * 0.92f);
            float labelWidth = Mathf.Min(132f * scale, innerWidth * 0.34f);
            float columnGap = 8f * scale;
            float valueWidth = Mathf.Max(20f, innerWidth - labelWidth - columnGap);
            string[] labelKeys =
            {
                "LogGraph_MetaLevelPath", "LogGraph_MetaFile", "LogGraph_MetaFormatVersion",
                "LogGraph_MetaJudgeVersion", "LogGraph_MetaHitMarginVersion", "LogGraph_MetaPlayerCount",
            };
            string[] values = DetailValues();
            float cursor = panelTop + panelPad;
            for (int i = 0; i < DetailRowCount; i++)
            {
                ConfigureText(_detailLabels[i], labelSize, MutedTextColor, TextAlignmentOptions.TopLeft);
                _detailLabels[i].text = i18n.T(labelKeys[i]);
                ConfigureText(_detailValues[i], valueSize, TextColor, TextAlignmentOptions.TopLeft);
                _detailValues[i].text = values[i];
                SetActive(_detailValues[i], true);
                float valueHeight = Mathf.Max(valueSize * 1.32f, _detailValues[i].GetPreferredValues(values[i], valueWidth, 0f).y);
                float labelHeight = labelSize * 1.6f;
                float rowHeight = Mathf.Max(valueHeight, labelHeight);
                PlaceContent(_detailLabels[i], innerX, cursor + 1f * scale, labelWidth, labelHeight);
                PlaceContent(_detailValues[i], innerX + labelWidth + columnGap, cursor, valueWidth, valueHeight + 1f * scale);
                cursor += rowHeight + 5f * scale;
            }
            float panelHeight = cursor - panelTop + panelPad - 5f * scale;
            _detailsPanelRect = new Rect(contentX, panelTop, contentWidth, panelHeight);
            y = panelTop + panelHeight + 18f * scale;
        }

        private string[] DetailValues()
        {
            string unknown = i18n.T("LogGraph_OverviewUnknown");
            string path = _log != null && !string.IsNullOrEmpty(_log.LevelPath) ? _log.LevelPath : unknown;
            string file = unknown;
            if (_log != null && !string.IsNullOrEmpty(_log.FilePath))
            {
                try { file = Path.GetFileName(_log.FilePath); }
                catch { file = _log.FilePath; }
            }
            return new[]
            {
                path,
                file,
                _log != null && _log.FormatVersion > 0 ? "v" + _log.FormatVersion.ToString(CultureInfo.InvariantCulture) : unknown,
                _log != null && _log.JudgeCodeVersion > 0 ? "v" + _log.JudgeCodeVersion.ToString(CultureInfo.InvariantCulture) : unknown,
                _log != null && !string.IsNullOrEmpty(_log.HitMarginVersionText) && _log.HitMarginVersionText != "Unknown"
                    ? _log.HitMarginVersionText : unknown,
                _log != null ? _log.PlayerCount.ToString(CultureInfo.InvariantCulture) : unknown,
            };
        }

        private void ApplyScrollGeometry(float width, float height, float pad, float scale)
        {
            if (_maxScroll <= 0f || _contentHeight <= 0f) return;
            float trackWidth = Mathf.Max(2f, 3f * scale);
            float trackX = width - pad + 5f * scale;
            float trackTop = pad;
            float trackHeight = Mathf.Max(1f, height - pad * 2f);
            _scrollTrackRect = new Rect(trackX, trackTop, trackWidth, trackHeight);
            float thumbHeight = Mathf.Clamp(trackHeight * height / _contentHeight, Mathf.Min(24f * scale, trackHeight), trackHeight);
            float fraction = _maxScroll > 0f ? _scrollOffset / _maxScroll : 0f;
            float thumbTop = trackTop + fraction * (trackHeight - thumbHeight);
            _scrollThumbRect = new Rect(trackX, thumbTop, trackWidth, thumbHeight);
        }

        private void ConfigureText(TextMeshProUGUI text, float size, Color color, TextAlignmentOptions alignment)
        {
            if (text == null) return;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
        }

        private void PlaceContent(TextMeshProUGUI text, float x, float top, float width, float height)
        {
            if (text == null) return;
            bool visible = top + height >= _scrollOffset - 0.5f && top <= _scrollOffset + _lastHeight + 0.5f;
            if (!visible)
            {
                SetActive(text, false);
                return;
            }
            float localTop = _lastHeight - (top - _scrollOffset);
            Place(text, new Vector2(x, localTop), new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, height)), new Vector2(0f, 1f));
            SetActive(text, true);
            text.SetVerticesDirty();
            text.SetLayoutDirty();
        }

        protected override void UpdateInteraction()
        {
            if (!Initialized || !HasPlot || rectTransform == null)
            {
                if (_tooltipVisible) HideTooltip();
                return;
            }
            bool inside = RectTransformUtility.RectangleContainsScreenPoint(rectTransform, Input.mousePosition, null);
            if (!inside)
            {
                if (_pointerInside)
                {
                    _pointerInside = false;
                    _tooltipKey = null;
                    _detailsHover = false;
                    HideTooltip();
                    SetVerticesDirty();
                }
                return;
            }
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, Input.mousePosition, null, out local)) return;
            _pointerInside = true;
            _pointerLocal = local;
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.001f && _maxScroll > 0f)
            {
                float next = Mathf.Clamp(_scrollOffset - wheel * 42f * UiScale, 0f, _maxScroll);
                if (Mathf.Abs(next - _scrollOffset) > 0.01f) _scrollOffset = next;
                InvalidateLayout();
            }
            float contentY = _scrollOffset + (_lastHeight - local.y);
            Vector2 contentPoint = new Vector2(local.x, contentY);
            bool hoverButton = _detailsButtonRect.width > 0f && _detailsButtonRect.Contains(contentPoint);
            if (hoverButton != _detailsHover) { _detailsHover = hoverButton; SetVerticesDirty(); }
            if (Input.GetMouseButtonDown(0) && hoverButton)
            {
                _detailsExpanded = !_detailsExpanded;
                _tooltipKey = null;
                HideTooltip();
                InvalidateLayout();
                return;
            }
            string key = FindTooltipKey(contentPoint);
            if (key != _tooltipKey)
            {
                _tooltipKey = key;
                ApplyTooltipLayout();
            }
            else if (key != null)
            {
                UpdateTooltipPosition();
            }
        }

        private string FindTooltipKey(Vector2 contentPoint)
        {
            if (_truncatedTipKey != null && _truncatedRect.width > 0f && _truncatedRect.Contains(contentPoint)) return _truncatedTipKey;
            for (int i = 0; i < MetricCount; i++)
            {
                if (_metricTipKeys[i] != null && _metricRects[i].width > 0f && _metricRects[i].Contains(contentPoint)) return _metricTipKeys[i];
            }
            if (_xaccTipKey != null && _xaccRect.width > 0f && _xaccRect.Contains(contentPoint)) return _xaccTipKey;
            return null;
        }

        private void ApplyTooltipLayout()
        {
            if (!_pointerInside || string.IsNullOrEmpty(_tooltipKey))
            {
                if (_tooltipVisible)
                {
                    _tooltipVisible = false;
                    SetActive(_tooltipText, false);
                    SetVerticesDirty();
                }
                return;
            }
            _tooltipVisible = true;
            SetActive(_tooltipText, true);
            ConfigureText(_tooltipText, Mathf.Max(9f, FontSize * 0.88f), TipTextColor, TextAlignmentOptions.TopLeft);
            if (_tooltipShownKey != _tooltipKey || _tooltipText.text != i18n.T(_tooltipKey))
            {
                _tooltipText.text = i18n.T(_tooltipKey);
                _tooltipShownKey = _tooltipKey;
            }
            UpdateTooltipPosition();
        }

        private void UpdateTooltipPosition()
        {
            if (!_tooltipVisible || _tooltipText == null) return;
            float scale = UiScale;
            float padding = 8f * scale;
            float maxWidth = Mathf.Max(60f, Mathf.Min(280f * scale, _lastWidth - 16f * scale));
            float maxTextWidth = Mathf.Max(20f, maxWidth - padding * 2f);
            SetActive(_tooltipText, true);
            Vector2 preferred = _tooltipText.GetPreferredValues(_tooltipText.text, maxTextWidth, 0f);
            float boxWidth = Mathf.Min(maxWidth, Mathf.Ceil(preferred.x) + padding * 2f);
            float boxHeight = Mathf.Ceil(preferred.y) + padding * 2f;
            float left = _pointerLocal.x + 12f * scale;
            if (left + boxWidth > _lastWidth - 4f * scale) left = _pointerLocal.x - boxWidth - 12f * scale;
            left = Mathf.Clamp(left, 4f * scale, Mathf.Max(4f * scale, _lastWidth - boxWidth - 4f * scale));
            float bottom = _pointerLocal.y + 12f * scale;
            if (bottom + boxHeight > _lastHeight - 4f * scale) bottom = _pointerLocal.y - boxHeight - 12f * scale;
            bottom = Mathf.Clamp(bottom, 4f * scale, Mathf.Max(4f * scale, _lastHeight - boxHeight - 4f * scale));
            _tooltipRectLocal = new Rect(left, bottom, boxWidth, boxHeight);
            Place(_tooltipText, new Vector2(left + padding, bottom + boxHeight - padding), new Vector2(Mathf.Max(8f, boxWidth - padding * 2f), Mathf.Max(8f, boxHeight - padding * 2f)), new Vector2(0f, 1f));
            SetVerticesDirty();
        }

        private void HideTooltip()
        {
            if (!_tooltipVisible) return;
            _tooltipVisible = false;
            SetActive(_tooltipText, false);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (rectTransform == null) return;
            Rect view = rectTransform.rect;
            float width = view.width;
            float height = view.height;
            EnsureLayout();
            if (!HasPlot) return;
            // Text layout toggles TMP children, which Unity forbids while rebuilding this mesh.
            DrawRect(vh, new Rect(0f, 0f, width, height), BgColor);

            if (_headerLineRect.width > 0f) DrawContentRect(vh, _headerLineRect, GridColor);
            if (_difficultyRect.width > 0f) DrawContentRect(vh, _difficultyRect, DifficultyBgColor, DifficultyBorderColor, Mathf.Max(1f, UiScale));

            if (_metricBandRect.width > 0f)
            {
                DrawContentRect(vh, _metricBandRect, PanelColor, PanelBorderColor, Mathf.Max(1f, UiScale));
                for (int column = 1; column < _metricColumns; column++)
                {
                    float x = _metricBandRect.xMin + _metricBandRect.width * column / _metricColumns;
                    DrawContentVertical(vh, x, _metricBandRect.yMin, _metricBandRect.yMax, GridColor);
                }
                for (int row = 1; row < _metricRows; row++)
                {
                    float top = _metricBandRect.yMin + _metricBandRect.height * row / _metricRows;
                    DrawContentHorizontal(vh, _metricBandRect.xMin, _metricBandRect.xMax, top, GridColor);
                }
                for (int i = 0; i < MetricCount; i++)
                {
                    Rect rect = _metricRects[i];
                    if (rect.width <= 0f) continue;
                    float inset = 13f * UiScale;
                    Rect accent = new Rect(rect.xMin + inset, rect.yMin + 9f * UiScale, 24f * UiScale, Mathf.Max(2f, 2.2f * UiScale));
                    DrawContentRect(vh, accent, CardColors[i]);
                }
            }

            if (_qualityAccentRect.width > 0f) DrawContentRect(vh, _qualityAccentRect, BlueColor);
            if (_conditionsAccentRect.width > 0f) DrawContentRect(vh, _conditionsAccentRect, PurpleColor);
            if (_emptyRect.width > 0f) DrawContentRect(vh, _emptyRect, PanelColor, PanelBorderColor, Mathf.Max(1f, UiScale));

            if (_compositionRect.width > 0f) DrawComposition(vh);
            DrawMarginMarkers(vh);
            if (_detailsButtonRect.width > 0f) DrawContentRect(vh, _detailsButtonRect, _detailsHover ? PanelHoverColor : PanelColor, PanelBorderColor, Mathf.Max(1f, UiScale));
            if (_detailsPanelRect.width > 0f) DrawContentRect(vh, _detailsPanelRect, PanelColor, PanelBorderColor, Mathf.Max(1f, UiScale));

            if (_scrollTrackRect.width > 0f)
            {
                DrawLocalRect(vh, _scrollTrackRect, new Color(1f, 1f, 1f, 0.06f));
                DrawLocalRect(vh, _scrollThumbRect, new Color(0.55f, 0.65f, 0.82f, 0.55f));
            }
            if (_tooltipVisible && _tooltipRectLocal.width > 0f)
            {
                DrawLocalRect(vh, _tooltipRectLocal, TipBgColor, new Color(1f, 1f, 1f, 0.22f), Mathf.Max(1f, UiScale));
            }
        }

        private void DrawComposition(VertexHelper vh)
        {
            DrawContentRect(vh, _compositionRect, new Color(1f, 1f, 1f, 0.07f));
            int total = 0;
            int lastVisible = -1;
            for (int i = 0; i < _marginCount; i++)
            {
                int count = Mathf.Max(0, _data.Counts[_marginCodes[i]]);
                total += count;
                if (count > 0) lastVisible = i;
            }
            if (total <= 0) return;
            float x = _compositionRect.xMin;
            float fullWidth = _compositionRect.width;
            for (int i = 0; i < _marginCount; i++)
            {
                int code = _marginCodes[i];
                int count = Mathf.Max(0, _data.Counts[code]);
                if (count <= 0) continue;
                float width = i == lastVisible ? _compositionRect.xMax - x : fullWidth * count / total;
                if (width <= 0f) continue;
                Rect seg = new Rect(x, _compositionRect.yMin, width, _compositionRect.height);
                DrawContentRect(vh, seg, MarginColors[code]);
                x += width;
            }
        }

        private void DrawMarginMarkers(VertexHelper vh)
        {
            float size = Mathf.Max(5f, 7f * UiScale);
            for (int i = 0; i < _marginCount; i++)
            {
                Rect rect = _marginRects[i];
                if (rect.width <= 0f) continue;
                int code = _marginCodes[i];
                Rect marker = new Rect(rect.xMin + 1f * UiScale, rect.yMin + (rect.height - size) * 0.5f, size, size);
                DrawContentRect(vh, marker, MarginColors[code]);
            }
        }

        private Rect ToLocalContent(Rect content)
        {
            return Rect.MinMaxRect(
                content.xMin,
                _lastHeight - (content.yMax - _scrollOffset),
                content.xMax,
                _lastHeight - (content.yMin - _scrollOffset));
        }

        private void DrawContentRect(VertexHelper vh, Rect content, Color fill, Color? border = null, float thickness = 1f)
        {
            DrawLocalRect(vh, ToLocalContent(content), fill, border, thickness);
        }

        private void DrawContentHorizontal(VertexHelper vh, float xMin, float xMax, float contentTop, Color color)
        {
            DrawContentRect(vh, new Rect(xMin, contentTop, xMax - xMin, Mathf.Max(1f, UiScale)), color);
        }

        private void DrawContentVertical(VertexHelper vh, float x, float topMin, float topMax, Color color)
        {
            float width = Mathf.Max(1f, UiScale);
            DrawContentRect(vh, new Rect(x - width * 0.5f, topMin, width, topMax - topMin), color);
        }

        private static void DrawLocalRect(VertexHelper vh, Rect rect, Color fill, Color? border = null, float thickness = 1f)
        {
            if (rect.width <= 0f || rect.height <= 0f) return;
            DrawRect(vh, rect, fill);
            if (border.HasValue && thickness > 0f)
            {
                Color borderColor = border.Value;
                DrawRect(vh, new Rect(rect.xMin, rect.yMin, rect.width, thickness), borderColor);
                DrawRect(vh, new Rect(rect.xMin, rect.yMax - thickness, rect.width, thickness), borderColor);
                DrawRect(vh, new Rect(rect.xMin, rect.yMin, thickness, rect.height), borderColor);
                DrawRect(vh, new Rect(rect.xMax - thickness, rect.yMin, thickness, rect.height), borderColor);
            }
        }

        private static void DrawRect(VertexHelper vh, Rect rect, Color color)
        {
            if (rect.width <= 0f || rect.height <= 0f) return;
            int start = vh.currentVertCount;
            vh.AddVert(new Vector3(rect.xMin, rect.yMin), color, Vector2.zero);
            vh.AddVert(new Vector3(rect.xMin, rect.yMax), color, Vector2.up);
            vh.AddVert(new Vector3(rect.xMax, rect.yMax), color, Vector2.one);
            vh.AddVert(new Vector3(rect.xMax, rect.yMin), color, Vector2.right);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        private static void SetActive(Component component, bool active)
        {
            if (component != null && component.gameObject.activeSelf != active) component.gameObject.SetActive(active);
        }

        private static string SongTitle(TimingLogData log)
        {
            if (log != null && !string.IsNullOrEmpty(log.SongName)) return log.SongName;
            return i18n.T("LogGraph_OverviewUnknown");
        }

        private static string RatioModeKey(int mode)
        {
            if (mode == Settings.RatioMode_PerfectFamily) return "Btn_RatioPerfectFamily";
            if (mode == Settings.RatioMode_XPerfect) return "Btn_RatioXPerfect";
            return "Btn_RatioNormalPerfect";
        }

        private static string MarginLabelKey(int code, bool isR150)
        {
            switch (code)
            {
                case 0: return "Toggle_TooEarly";
                case 1: return "Toggle_VeryEarly";
                case 2: return "Toggle_EarlyPerfect";
                case 3: return isR150 ? "Toggle_PerfectMinus" : "Toggle_Perfect";
                case 4: return "Toggle_XPerfect";
                case 5: return "Toggle_PerfectPlus";
                case 6: return "Toggle_LatePerfect";
                case 7: return "Toggle_VeryLate";
                case 8: return "Toggle_TooLate";
                case 9: return "Toggle_Multipress";
                case 10: return "Toggle_FailMiss";
                case 11: return "Toggle_FailOverload";
                case 12: return "Toggle_Auto";
                case 13: return "Toggle_OverPress";
                case 14: return "Judge_Midspin";
                case 15: return "Judge_FailedFloor";
                default: return "LogGraph_OverviewUnknown";
            }
        }

        private static string FormatTimestamp(long timestamp)
        {
            if (timestamp <= 0) return i18n.T("LogGraph_OverviewUnknown");
            try
            {
                return DateTimeOffset.FromUnixTimeSeconds(timestamp).ToLocalTime()
                    .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }
            catch
            {
                return i18n.T("LogGraph_OverviewUnknown");
            }
        }

        private static string FormatNumber(double value, string format)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || Math.Abs(value) < 1e-9) return "—";
            return value.ToString(format, CultureInfo.InvariantCulture);
        }

        private static string FormatRatio(int numerator, int denominator)
        {
            if (numerator <= 0) return "0:1";
            if (denominator <= 0) return "∞:1";
            double ratio = (double)numerator / denominator;
            double rounded = Math.Round(ratio);
            string text = Math.Abs(ratio - rounded) < 1e-9
                ? rounded.ToString(CultureInfo.InvariantCulture)
                : ratio.ToString("F2", CultureInfo.InvariantCulture);
            return text + ":1";
        }

        private static string FormatXScore(OverviewData data)
        {
            int difference = Math.Max(0, data.MaxXScore - data.XScore);
            return data.XScore.ToString(CultureInfo.InvariantCulture) + " (MAX-" + difference.ToString(CultureInfo.InvariantCulture) + ")";
        }
    }
}
