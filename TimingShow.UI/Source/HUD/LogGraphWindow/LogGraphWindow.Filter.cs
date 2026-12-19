using System.Globalization;
using TMPro;
using UnityEngine;

namespace TimingShow.HUD.LogGraphWindow
{
    public partial class LogGraphWindow
    {
        private const float SearchBarHeightBase = 28f;
        private const float SearchBarPaddingBase = 4f;
        private const float SearchGapBase = 5f;
        private const float SearchButtonWidthBase = 26f;
        private const float SearchButtonGapBase = 2f;
        private const float SearchIconSizeBase = 14f;
        private const float SearchLegendGapBase = 10f;
        private const float SearchStackedGapBase = 2f;
        private const float SearchFontSizeBase = 11f;
        private const float SearchFieldWidthBase = 220f;
        private const float SearchStatusWidthBase = 96f;
        private const float SearchStatusMinWidthBase = 60f;
        private const float SearchFieldMinWidthBase = 90f;

        private static readonly Color SearchErrorColor = new Color(0.95f, 0.48f, 0.48f, 1f);

        private RectTransform _searchBar;
        private LogRangeField _searchField;
        private LogPillButton _searchClearButton;
        private LogPillButton _searchHelpButton;
        private TMP_Text _searchStatusText;
        private bool _searchInvalid;

        private bool ScatterSearchVisible
        {
            get { return _view == GraphView.Scatter && (_settingsUI == null || !_settingsUI.IsOpen); }
        }

        private float ScatterSearchStripHeight()
        {
            if (!ScatterSearchVisible) return 0f;
            float scale = Mathf.Max(0.01f, UiScale);
            float barHeight = SearchBarHeightBase;
            if (ScatterToolbarStacked()) barHeight += JudgeLegendHeightBase + SearchStackedGapBase;
            return (barHeight + SearchBarPaddingBase * 2f) * scale;
        }

        private bool ScatterToolbarStacked()
        {
            if (_judgeLegendBar == null || !JudgeLegendVisible) return false;
            float scale = Mathf.Max(0.01f, UiScale);
            float buttons = (SearchButtonWidthBase * 2f + SearchButtonGapBase) * scale;
            float required = JudgeLegendRowWidth() + (SearchLegendGapBase + SearchGapBase) * scale
                + (SearchFieldMinWidthBase + SearchBarPaddingBase * 2f) * scale + buttons;
            return ResolvedPlotRect().width < required;
        }

        private void CreateScatterSearch(TMP_FontAsset font)
        {
            GameObject barGo = new GameObject("ScatterSearch", typeof(RectTransform));
            barGo.transform.SetParent(_windowRect, false);

            _searchBar = (RectTransform)barGo.transform;
            _searchBar.anchorMin = Vector2.zero;
            _searchBar.anchorMax = Vector2.zero;
            _searchBar.pivot = Vector2.zero;
            barGo.AddComponent<LogRangeBar>();

            _searchField = CreateSearchField(font);
            _searchClearButton = CreateSearchButton("Clear", LogGraphIconTextures.Clear, ResetScatterSearch);
            _searchHelpButton = CreateSearchButton("Help", LogGraphIconTextures.Help, ShowSearchHelp);
            _searchStatusText = CreateSearchText("Status", "", font, TextAlignmentOptions.MidlineRight);
            _searchStatusText.color = LogGraphTheme.TextFaint;
            _searchStatusText.overflowMode = TextOverflowModes.Ellipsis;

            barGo.SetActive(false);
        }

        private TMP_Text CreateSearchText(string name, string content, TMP_FontAsset font, TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_searchBar, false);

            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset textFont = font != null ? font : TMP_Settings.defaultFontAsset;
            LogGraphFont.EnsureGlyphs(textFont, content);
            text.font = textFont;
            text.text = content;
            text.color = LogGraphTheme.TextMuted;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        private LogRangeField CreateSearchField(TMP_FontAsset font)
        {
            GameObject go = new GameObject("QueryField", typeof(RectTransform));
            go.transform.SetParent(_searchBar, false);

            LogRangeField field = go.AddComponent<LogRangeField>();
            field.InitializeText(font, SearchFontSizeBase * UiScale, i18n.T("LogGraph_SearchHint"), OnSearchQueryChanged, null);
            return field;
        }

        private LogPillButton CreateSearchButton(string name, Texture2D icon, System.Action onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_searchBar, false);

            LogPillButton button = go.AddComponent<LogPillButton>();
            button.InitializeIcon(icon, onClick);
            return button;
        }

        private void ApplyScatterSearchFont(TMP_FontAsset font)
        {
            ApplySearchFont(_searchStatusText, font);
            if (_searchField != null) _searchField.SetFont(font);
        }

        private static void ApplySearchFont(TMP_Text text, TMP_FontAsset font)
        {
            if (text == null || font == null || text.font == font) return;
            text.font = font;
            text.SetVerticesDirty();
        }

        private void SyncScatterSearchVisible()
        {
            if (_searchBar == null) return;

            bool visible = _root != null && ScatterSearchVisible;
            if (_searchBar.gameObject.activeSelf != visible)
            {
                if (!visible) EndSearchEditing();
                _searchBar.gameObject.SetActive(visible);
            }

            if (!visible) return;

            PositionScatterToolbar(_windowRect != null ? _windowRect.sizeDelta : Vector2.zero);
            UpdateScatterSearchStatus();
        }

        private void PositionScatterToolbar(Vector2 size)
        {
            if (_searchBar == null) return;

            float scale = Mathf.Max(0.01f, UiScale);
            bool stacked = _judgeLegendBar != null && JudgeLegendVisible && ScatterToolbarStacked();
            float barHeight = (SearchBarHeightBase + (stacked ? JudgeLegendHeightBase + SearchStackedGapBase : 0f)) * scale;
            float pad = SearchBarPaddingBase * scale;
            float gap = SearchGapBase * scale;
            float buttonWidth = SearchButtonWidthBase * scale;
            float buttonGap = SearchButtonGapBase * scale;
            float statusWidth = SearchStatusWidthBase * scale;
            float statusMinWidth = SearchStatusMinWidthBase * scale;
            float fieldMinWidth = SearchFieldMinWidthBase * scale;

            Rect plot = ResolvedPlotRect();
            float width = Mathf.Max(0f, plot.width);
            float x = plot.x;
            float y = Mathf.Clamp(plot.yMax + pad, 0f, Mathf.Max(0f, size.y - barHeight));

            _searchBar.anchoredPosition = new Vector2(x, y);
            _searchBar.sizeDelta = new Vector2(width, barHeight);

            float fontSize = SearchFontSizeBase * scale;
            float rowHeight = SearchBarHeightBase * scale;
            float fieldHeight = Mathf.Max(16f * scale, rowHeight - pad * 1.2f);
            float fieldY = (rowHeight - fieldHeight) * 0.5f;

            float cursor = pad;
            if (_judgeLegendBar != null && JudgeLegendVisible)
            {
                float legendY = stacked
                    ? barHeight - JudgeLegendHeightBase * scale
                    : (rowHeight - JudgeLegendHeightBase * scale) * 0.5f;
                float legendWidth = PositionJudgeLegendInline(pad, legendY, scale);
                if (!stacked) cursor += legendWidth + SearchLegendGapBase * scale;
            }

            float rightEdge = width - pad;
            float helpX = rightEdge - buttonWidth;
            float clearX = helpX - buttonGap - buttonWidth;
            float fieldRight = clearX - gap;
            float available = Mathf.Max(0f, fieldRight - cursor);
            float actualStatusWidth = Mathf.Min(statusWidth, Mathf.Max(0f, available - fieldMinWidth - gap));
            bool showStatus = actualStatusWidth >= statusMinWidth;
            float fieldWidth = Mathf.Min(SearchFieldWidthBase * scale, Mathf.Max(0f, available - (showStatus ? actualStatusWidth + gap : 0f)));
            float fieldX = fieldRight - fieldWidth;
            float statusX = fieldX - gap - actualStatusWidth;

            if (_searchStatusText.gameObject.activeSelf != showStatus) _searchStatusText.gameObject.SetActive(showStatus);
            PlaceSearchChild(_searchStatusText.rectTransform, statusX, 0f, showStatus ? actualStatusWidth : 0f, rowHeight);
            PlaceSearchChild(_searchField.rectTransform, fieldX, fieldY, fieldWidth, fieldHeight);
            PlaceSearchChild(_searchClearButton.rectTransform, clearX, fieldY, buttonWidth, fieldHeight);
            PlaceSearchChild(_searchHelpButton.rectTransform, helpX, fieldY, buttonWidth, fieldHeight);

            _searchStatusText.fontSize = fontSize;
            _searchField.SetFontSize(fontSize);
            _searchClearButton.SetIconSize(SearchIconSizeBase * scale);
            _searchHelpButton.SetIconSize(SearchIconSizeBase * scale);
        }

        private static void PlaceSearchChild(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private void TickScatterSearch()
        {
            if (_searchBar == null || !_searchBar.gameObject.activeInHierarchy) return;

            if (_searchField != null) _searchField.Tick();
            UpdateScatterSearchStatus();
        }

        private void OnSearchQueryChanged(string value)
        {
            ApplyScatterSearchQuery();
        }

        private void ApplyScatterSearchQuery()
        {
            string text = _searchField != null ? _searchField.Value : null;
            LogScatterQuery query;
            bool valid = LogScatterQuery.TryParse(text, out query);
            _searchInvalid = !valid;
            if (_drawer != null) _drawer.SetQuery(valid ? query : LogScatterQuery.Empty);
            UpdateScatterSearchStatus();
        }

        private void ResetScatterSearch()
        {
            if (_searchField != null) _searchField.SetValueSilent("");
            ApplyScatterSearchQuery();
            EndSearchEditing();
        }

        private void ShowSearchHelp()
        {
            EndSearchEditing();
            ShowDialog(i18n.T("LogGraph_SearchHelpTitle"), i18n.T("LogGraph_SearchHelpBody"));
        }

        private void UpdateScatterSearchStatus()
        {
            if (_searchStatusText != null)
            {
                string status = "";
                Color color = LogGraphTheme.TextFaint;
                if (_searchInvalid)
                {
                    status = i18n.T("LogGraph_SearchInvalid");
                    color = SearchErrorColor;
                }
                else if (_drawer != null && _drawer.HasQueryFilter)
                {
                    int total = _drawer.QueryKeptCount + _drawer.QueryHiddenCount;
                    status = string.Format(CultureInfo.InvariantCulture, i18n.T("LogGraph_SearchCount"),
                        _drawer.QueryKeptCount, total);
                }
                if (_searchStatusText.text != status) _searchStatusText.text = status;
                _searchStatusText.color = color;
            }

        }

        private void EndSearchEditing()
        {
            if (_searchField != null) _searchField.EndEdit();
        }

        private void EndSearchEditingOnClick(Vector2 screenPosition)
        {
            if (_searchField != null && _searchField.IsEditing && !IsPointerInsideField(_searchField, screenPosition))
                _searchField.EndEdit();
        }

        private bool IsPointerInsideScatterSearch(Vector2 screenPosition)
        {
            if (_searchBar == null || !_searchBar.gameObject.activeInHierarchy) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(_searchBar, screenPosition, null);
        }

        private static bool IsPointerInsideField(LogRangeField field, Vector2 screenPosition)
        {
            if (field == null || !field.gameObject.activeInHierarchy) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(field.rectTransform, screenPosition, null);
        }
    }
}
