using System.IO;
using System.Text;
using UnityEngine;
using TMPro;
using TimingShow.Logging;

namespace TimingShow.HUD.LogGraphWindow
{
    public partial class LogGraphWindow
    {
        private void CreateHeaderTexts(Transform parent, TimingLogData data)
        {
            _titleText = CreateHeaderText(parent, "TitleText", BuildTitle(data),
                TitleFontSize, TitlePrimaryColor, TextAlignmentOptions.Left);
            _baseTitle = _titleText != null ? _titleText.text : "";

            string file = BuildFileTitle(data);
            _baseFileTitle = file;
            _fileText = CreateHeaderText(parent, "TitleFileText", file,
                SecondaryTitleFontSize, TitleSecondaryColor, TextAlignmentOptions.Left);
            if (_fileText != null && string.IsNullOrEmpty(file)) _fileText.gameObject.SetActive(false);

            string meta = BuildMetaTitle(data);
            _metaText = CreateHeaderText(parent, "TitleMetaText", meta,
                MetaFontSize, TitleMetaColor, TextAlignmentOptions.MidlineRight);
            if (_metaText != null && string.IsNullOrEmpty(meta)) _metaText.gameObject.SetActive(false);

        }

        private static TextMeshProUGUI CreateHeaderText(Transform parent, string name, string content,
            float fontSize, Color color, TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one;
            go.transform.localRotation = Quaternion.identity;

            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        private void ApplyHeaderFonts(TMP_FontAsset asset)
        {
            ApplyTextFont(_titleText, asset);
            ApplyTextFont(_fileText, asset);
            ApplyTextFont(_metaText, asset);
            if (_chartButton != null) _chartButton.SetFont(asset);
            if (_analyzerButton != null) _analyzerButton.SetFont(asset);
            if (_playerButton != null) _playerButton.SetFont(asset);
            if (_chartMenu != null) _chartMenu.SetFont(asset);
            if (_playerMenu != null) _playerMenu.SetFont(asset);
        }

        private void ApplyWindowFont(TMP_FontAsset font)
        {
            if (font == null) return;
            _graphFont = font;
            ApplyHeaderFonts(font);
            ApplyStatsFont(font);
            ApplyDialogFont(font);
            ApplyLogListFont(font);
        }

        private static void ApplyTextFont(TMP_Text text, TMP_FontAsset asset)
        {
            if (text == null || asset == null) return;
            if (text.font == asset) return;

            text.font = asset;
            LogGraphFont.EnsureGlyphs(asset, text.text);
            text.SetVerticesDirty();
            text.SetLayoutDirty();
        }
        
        private static string BuildTitle(TimingLogData data)
        {
            if (data == null) return "";
            return string.IsNullOrEmpty(data.SongName) ? "?" : data.SongName;
        }
        
        private static string BuildFileTitle(TimingLogData data)
        {
            if (data == null || string.IsNullOrEmpty(data.FilePath)) return "";

            try { return Path.GetFileName(data.FilePath); }
            catch { return data.FilePath; }
        }
        
        private static string BuildMetaTitle(TimingLogData data)
        {
            if (data == null) return "";

            StringBuilder sb = new StringBuilder(48);
            if (data.Bpm > 0.0)
            {
                sb.Append("BPM ");
                sb.Append(data.Bpm.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
                sb.Append("  x");
                sb.Append(data.Speed.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            }
            
            if (data.IsAngle)
            {
                if (sb.Length > 0) sb.Append("   ");
                sb.Append("Angle");
            }

            return sb.ToString();
        }



        private void ApplyLayout(Vector2 size, Vector2 position)
        {
            if (_windowRect == null)
            {
                Close();
                return;
            }

            _windowRect.anchorMin = Vector2.zero;
            _windowRect.anchorMax = Vector2.zero;
            _windowRect.pivot = Vector2.zero;
            _windowRect.sizeDelta = size;
            _windowRect.anchoredPosition = position;

            if (_openAnimElapsed < OpenAnimDuration)
            {
                _openAnimTargetPosition = position;
                _openAnimSize = size;
            }

            ApplyHeaderLayout(size);
            PositionSelectorAndMenus(size);
            if (_dialogOpen) ApplyDialogLayout(size);
            RefreshTitle();
            
            bool settingsOpen = _settingsUI != null && _settingsUI.IsOpen;
            
            ResolveGraphLayout(size.x, size.y);
            Rect container = _resolvedContainerRect;
            Rect plot = _resolvedPlotRect;

            float stripHeight = ToolbarStripHeight();
            if (stripHeight > 0f && plot.height > stripHeight * 2f)
            {
                plot = new Rect(plot.x, plot.y, plot.width, plot.height - stripHeight);
                _resolvedPlotRect = plot;
            }
            
            if (_graphContainerRect != null)
            {
                _graphContainerRect.anchorMin = Vector2.zero;
                _graphContainerRect.anchorMax = Vector2.zero;
                _graphContainerRect.pivot = Vector2.zero;
                _graphContainerRect.anchoredPosition = new Vector2(container.x, container.y);
                _graphContainerRect.sizeDelta = new Vector2(container.width, container.height);
            }
            
            if (_plotAreaRect != null)
            {
                _plotAreaRect.anchorMin = Vector2.zero;
                _plotAreaRect.anchorMax = Vector2.zero;
                _plotAreaRect.pivot = Vector2.zero;
                _plotAreaRect.anchoredPosition = new Vector2(plot.x - container.x, plot.y - container.y);
                _plotAreaRect.sizeDelta = new Vector2(plot.width, plot.height);
            }
            
            if (_graphRect != null)
            {
                _graphRect.anchorMin = Vector2.zero;
                _graphRect.anchorMax = Vector2.one;
                _graphRect.pivot = Vector2.zero;
                _graphRect.offsetMin = Vector2.zero;
                _graphRect.offsetMax = Vector2.zero;
            }
            
            bool statsVisible = StatsVisible;
            if (statsVisible) ApplyStatsLayout(size, ContentHeight(size.y), StatsColumnWidth(size.x, true));
            ApplyLogListLayout(size, ContentHeight(size.y));
            if (settingsOpen) ApplySettingsLayout(size);

            SetStatsSidebarVisible(statsVisible);
            SetGraphPageVisible(!settingsOpen);

            if (_panel != null)
            {
                _panel.SetSettingsActive(settingsOpen);
                _panel.SetStatsState(ViewHasStats(_view), statsVisible, ActiveStatsRowCount);
                _panel.MarkDirty();
            }

            SyncJudgeLegendVisible();
            SyncScatterSearchVisible();
            ApplyRollingControlsLayout(size, settingsOpen);
        }

        private void ApplyRollingControlsLayout(Vector2 size, bool settingsOpen)
        {
            if (_rollingDrawer == null) return;
            if (_view != GraphView.Rolling || settingsOpen)
            {
                _rollingDrawer.LayoutWindowControls(new Rect(), false);
                return;
            }

            float scale = UiScale;
            if (StatsVisible)
            {
                Rect sidebar = SidebarRect(size.x, size.y, true);
                float headerHeight, rowsTop, rowHeight, labelHeight, valueHeight;
                StatsRowMetrics(sidebar.height, BaseStatsRowCount, out headerHeight, out rowsTop, out rowHeight, out labelHeight,
                    out valueHeight);
                Rect[] actions = StatsActionRects(sidebar, scale, StatsActionCount(false), BaseStatsRowCount);
                if (actions == null || actions.Length == 0)
                {
                    _rollingDrawer.LayoutWindowControls(new Rect(), false);
                    return;
                }

                float rowsBottom = sidebar.yMax - rowsTop - BaseStatsRowCount * rowHeight;
                float top = rowsBottom - StatsActionTopGap;
                float bottom = actions[0].yMax + StatsActionTopGap;
                float inset = StatsActionInset;
                Rect area = new Rect(sidebar.x + inset, bottom, Mathf.Max(0f, sidebar.width - inset * 2f),
                    Mathf.Max(0f, top - bottom));
                _rollingDrawer.LayoutWindowControls(area, true);
                return;
            }

            Rect container = _resolvedContainerRect;
            float margin = 6f * scale;
            float width = Mathf.Min(280f * scale, Mathf.Max(0f, container.width - margin * 2f));
            float height = Mathf.Min(96f * scale, Mathf.Max(0f, container.height - margin * 2f));
            Rect fallback = new Rect(container.xMax - margin - width, container.yMin + margin, width, height);
            _rollingDrawer.LayoutWindowControls(fallback, true);
        }
        
        private void ApplyHeaderLayout(Vector2 size)
        {
            if (_titleText == null) return;

            float pad = HeaderPadding;
            float innerHeight = Mathf.Max(1f, HeaderHeight - pad * 2f);

            bool hasFile = _fileText != null && _fileText.gameObject.activeSelf && !string.IsNullOrEmpty(_fileText.text);
            bool hasMeta = _metaText != null && _metaText.gameObject.activeSelf && !string.IsNullOrEmpty(_metaText.text);

            float titleLine = TitleFontSize * TextLineRatio;
            float fileLine = SecondaryTitleFontSize * TextLineRatio;
            float fit = hasFile ? Mathf.Min(1f, innerHeight / Mathf.Max(1f, titleLine + fileLine)) : 1f;

            float titleHeight = hasFile ? titleLine * fit : Mathf.Min(innerHeight, titleLine);
            float fileHeight = hasFile ? fileLine * fit : 0f;
            float titleFontSize = hasFile ? Mathf.Max(8f, TitleFontSize * fit) : TitleFontSize;
            float fileFontSize = Mathf.Max(8f, SecondaryTitleFontSize * fit);
            
            bool hasPlayer = _playerCount > 1;
            Rect chartRect;
            Rect playerRect;
            SelectorRects(size, hasPlayer, out chartRect, out playerRect);
            Rect analyzerRect = AnalyzerRect(chartRect);
            bool showAnalyzer = analyzerRect.width >= 56f * UiScale;
            float selectorsLeft = Mathf.Max(pad, showAnalyzer ? analyzerRect.xMin : (hasPlayer ? playerRect.xMin : chartRect.xMin));

            float metaWidth = Mathf.Min(MetaWidth, Mathf.Max(0f, (size.x - TitleLeftPadding - TitleRightPadding) * 0.4f));
            float titleWidth = Mathf.Max(0f,
                selectorsLeft - (hasMeta ? metaWidth + TitleMetaGap * 2f : TitleMetaGap) - TitleLeftPadding);

            if (!Mathf.Approximately(_titleText.fontSize, titleFontSize)) _titleText.fontSize = titleFontSize;
            _titleText.alignment = hasFile ? TextAlignmentOptions.Left : TextAlignmentOptions.MidlineLeft;

            float blockTop = pad + Mathf.Max(0f, (innerHeight - titleHeight - fileHeight) * 0.5f);

            RectTransform titleRect = _titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(0f, 1f);
            titleRect.pivot = new Vector2(0f, 1f);
            titleRect.anchoredPosition = new Vector2(TitleLeftPadding, -blockTop);
            titleRect.sizeDelta = new Vector2(titleWidth, titleHeight);

            if (_fileText != null)
            {
                if (!Mathf.Approximately(_fileText.fontSize, fileFontSize)) _fileText.fontSize = fileFontSize;

                RectTransform rect = _fileText.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(TitleLeftPadding, -blockTop - titleHeight);
                rect.sizeDelta = new Vector2(titleWidth, fileHeight);
                ApplyEllipsizedText(_fileText, _baseFileTitle, titleWidth);
            }

            if (_metaText != null)
            {
                float metaFontSize = MetaFontSize;
                if (!Mathf.Approximately(_metaText.fontSize, metaFontSize)) _metaText.fontSize = metaFontSize;

                RectTransform rect = _metaText.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.anchoredPosition = new Vector2(selectorsLeft - TitleMetaGap, -HeaderHeight * 0.5f);
                rect.sizeDelta = new Vector2(metaWidth, SelectorHeight);
            }

            _titleText.ForceMeshUpdate();
            if (_fileText != null && _fileText.gameObject.activeSelf) _fileText.ForceMeshUpdate();
            if (_metaText != null && _metaText.gameObject.activeSelf) _metaText.ForceMeshUpdate();
        }

        private static float AnalyzerButtonWidth { get { return 150f * UiScale; } }

        private static Rect AnalyzerRect(Rect chartRect)
        {
            float gap = SelectorGap;
            float available = chartRect.xMin - gap - TitleLeftPadding;
            float width = Mathf.Max(1f, Mathf.Min(AnalyzerButtonWidth, available));
            return new Rect(chartRect.xMin - gap - width, chartRect.y, width, chartRect.height);
        }

        private static float ChartSelectorWidth { get { return 142f * UiScale; } }
        private static float PlayerSelectorWidth { get { return 70f * UiScale; } }
        private static float SelectorGap { get { return 4f * UiScale; } }

        private static float SelectorHeight
        {
            get { return Mathf.Clamp(24f * UiScale, 12f, Mathf.Max(12f, HeaderHeight - HeaderPadding * 2f)); }
        }

        private static void SelectorRects(Vector2 size, bool hasPlayer, out Rect chart, out Rect player)
        {
            float height = SelectorHeight;
            float y = size.y - (HeaderHeight - height) * 0.5f - height;
            float right = size.x - TitleRightPadding;

            chart = new Rect(right - ChartSelectorWidth, y, ChartSelectorWidth, height);
            player = hasPlayer
                ? new Rect(chart.xMin - SelectorGap - PlayerSelectorWidth, y, PlayerSelectorWidth, height)
                : new Rect(0f, 0f, 0f, 0f);
        }

        private void ApplyStatsLayout(Vector2 size, float contentHeight, float statsWidth)
        {
            float panelX = size.x - ContentInset - statsWidth;
            float textX = panelX + 2f * UiScale;
            float textWidth = Mathf.Max(1f, statsWidth - 4f * UiScale);
            float top = HeaderHeight + ContentInset;

            float headerHeight, rowsOffset, rowHeight, labelHeight, valueHeight;
            int rowCount = ActiveStatsRowCount;
            StatsRowMetrics(contentHeight, rowCount, out headerHeight, out rowsOffset, out rowHeight, out labelHeight,
                out valueHeight);
            float rowsTop = top + rowsOffset;

            float labelFontSize = Mathf.Clamp(Mathf.Min(StatsLabelFontSize, labelHeight / 1.55f), 8f, StatsLabelFontSize);
            float valueFontSize = Mathf.Clamp(Mathf.Min(StatsValueFontSize, valueHeight / 1.2f), 8f, StatsValueFontSize);
            if (_playerCount > 1) valueFontSize = Mathf.Max(8f, valueFontSize * 0.8f);

            if (_statsTitleText != null)
            {
                float titleFontSize = Mathf.Clamp(
                    Mathf.Min(StatsValueFontSize * 0.85f, headerHeight / TextLineRatio), 8f, StatsValueFontSize);
                if (!Mathf.Approximately(_statsTitleText.fontSize, titleFontSize)) _statsTitleText.fontSize = titleFontSize;

                RectTransform rect = _statsTitleText.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(textX, -top);
                rect.sizeDelta = new Vector2(textWidth, headerHeight);
            }

            for (int i = 0; i < rowCount; i++)
            {
                if (_statLabels[i] != null)
                {
                    if (!Mathf.Approximately(_statLabels[i].fontSize, labelFontSize)) _statLabels[i].fontSize = labelFontSize;

                    RectTransform rect = _statLabels[i].rectTransform;
                    rect.anchorMin = new Vector2(0f, 1f);
                    rect.anchorMax = new Vector2(0f, 1f);
                    rect.pivot = new Vector2(0f, 1f);
                    rect.anchoredPosition = new Vector2(textX, -(rowsTop + i * rowHeight));
                    rect.sizeDelta = new Vector2(textWidth, labelHeight);
                }

                if (_statValues[i] != null)
                {
                    if (!Mathf.Approximately(_statValues[i].fontSize, valueFontSize)) _statValues[i].fontSize = valueFontSize;

                    RectTransform rect = _statValues[i].rectTransform;
                    rect.anchorMin = new Vector2(0f, 1f);
                    rect.anchorMax = new Vector2(0f, 1f);
                    rect.pivot = new Vector2(0f, 1f);
                    rect.anchoredPosition = new Vector2(textX, -(rowsTop + i * rowHeight + labelHeight));
                    rect.sizeDelta = new Vector2(textWidth, valueHeight);
                }
            }

            int actionCount = StatsActionCount(_view == GraphView.Distribution);
            Rect sidebar = SidebarRect(size.x, size.y, true);
            Rect[] actions = StatsActionRects(sidebar, UiScale, actionCount, rowCount);
            for (int i = 0; i < StatsActionMax; i++)
            {
                TextMeshProUGUI label = _statsActionLabels[i];
                if (label == null) continue;

                bool show = actions != null && i < actionCount;
                if (label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
                if (!show) continue;

                string labelKey = _view == GraphView.Distribution
                    ? DistributionStatsActionLabelKeys[i]
                    : BaseStatsActionLabelKeys[i];
                label.text = i18n.T(labelKey);
                LogGraphFont.EnsureGlyphs(label.font, label.text);
                bool active = _view == GraphView.Distribution &&
                    ((i == DistributionActionNormalFit && _distributionDrawer != null && _distributionDrawer.NormalFitActive) ||
                     (i == DistributionActionNoClip && _distributionNoClip));
                label.color = active ? StatsValueColor : StatsLabelColor;

                float actionFontSize = Mathf.Clamp(Mathf.Min(StatsLabelFontSize, actions[i].height / TextLineRatio),
                    8f, StatsLabelFontSize);
                if (!Mathf.Approximately(label.fontSize, actionFontSize)) label.fontSize = actionFontSize;

                RectTransform rect = label.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(actions[i].x + 2f * UiScale, -(size.y - actions[i].yMax));
                rect.sizeDelta = new Vector2(Mathf.Max(1f, actions[i].width - 4f * UiScale), actions[i].height);
            }

            bool normalFitActive = _view == GraphView.Distribution && _distributionDrawer != null && _distributionDrawer.NormalFitActive;
            if (_panel != null) _panel.SetStatsActions(actionCount, _distributionNoClip, normalFitActive);
        }
        
        private void OnGraphAxisMetricsChanged()
        {
            if (_windowRect == null) return;

            ApplyLayout(_windowRect.sizeDelta, _windowRect.anchoredPosition);
        }

        private void ApplySettingsLayout(Vector2 size)
        {
            if (_settingsUI == null) return;

            Rect settings = SettingsRect(size.x, size.y, StatsVisible, LogListVisible);
            _settingsUI.ApplyLayout(settings.x, settings.y, settings.width, settings.height);
        }

        private void RefreshTitle()
        {
            if (_titleText == null) return;

            string title = _baseTitle ?? "";
            if (_settingsUI != null && _settingsUI.IsOpen)
            {
                title = title + TitleSeparator + i18n.T("LogGraph_SettingsTitle");
            }

            ApplyEllipsizedText(_titleText, title, _titleText.rectTransform.rect.width);
        }

        private static void ApplyEllipsizedText(TextMeshProUGUI text, string source, float maxWidth)
        {
            if (text == null) return;

            source = source ?? "";
            if (source.Length == 0 || maxWidth <= 0f)
            {
                if (text.text != source) text.text = source;
                return;
            }

            if (text.GetPreferredValues(source).x <= maxWidth)
            {
                if (text.text != source) text.text = source;
                return;
            }

            const string suffix = "...";
            int low = 0;
            int high = source.Length;
            while (low < high)
            {
                int mid = (low + high + 1) / 2;
                float width = text.GetPreferredValues(source.Substring(0, mid) + suffix).x;
                if (width <= maxWidth) low = mid;
                else high = mid - 1;
            }

            string truncated = low > 0 ? source.Substring(0, low) + suffix : suffix;
            if (text.text != truncated) text.text = truncated;
        }
        
    }
}
