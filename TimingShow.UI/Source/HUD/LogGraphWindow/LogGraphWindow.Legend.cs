using TMPro;
using UnityEngine;

namespace TimingShow.HUD.LogGraphWindow
{
    public partial class LogGraphWindow
    {
        private const float JudgeLegendHeightBase = 22f;
        private const float JudgeLegendGapBase = 3f;

        private RectTransform _judgeLegendBar;
        private readonly LogJudgeLegendChip[] _judgeLegendChips = new LogJudgeLegendChip[LogScatterJudgeLegend.Count];

        private bool JudgeLegendVisible
        {
            get
            {
                if (_view != GraphView.Scatter) return false;
                if (_settingsUI != null && _settingsUI.IsOpen) return false;
                return _drawer != null && _drawer.ShowJudgeLegend;
            }
        }

        private void CreateJudgeLegend(TMP_FontAsset font)
        {
            GameObject barGo = new GameObject("JudgeLegend", typeof(RectTransform));
            barGo.transform.SetParent(_searchBar != null ? _searchBar : _windowRect, false);

            _judgeLegendBar = (RectTransform)barGo.transform;
            _judgeLegendBar.anchorMin = Vector2.zero;
            _judgeLegendBar.anchorMax = Vector2.zero;
            _judgeLegendBar.pivot = Vector2.zero;

            TMP_FontAsset chipFont = font != null ? font : TMP_Settings.defaultFontAsset;
            for (int i = 0; i < _judgeLegendChips.Length; i++)
            {
                int index = i;
                string label = i18n.T(LogScatterJudgeLegend.LabelKey(i));
                LogGraphFont.EnsureGlyphs(chipFont, label);

                GameObject chipGo = new GameObject("Chip" + index, typeof(RectTransform));
                chipGo.transform.SetParent(_judgeLegendBar, false);

                LogJudgeLegendChip chip = chipGo.AddComponent<LogJudgeLegendChip>();
                chip.Initialize(chipFont, label, () => ToggleJudgeLegend(index));
                _judgeLegendChips[i] = chip;
            }

            barGo.SetActive(false);
        }

        private void ApplyJudgeLegendFont(TMP_FontAsset font)
        {
            if (font == null) return;

            for (int i = 0; i < _judgeLegendChips.Length; i++)
            {
                if (_judgeLegendChips[i] != null) _judgeLegendChips[i].SetFont(font);
            }
        }

        private void SyncJudgeLegendVisible()
        {
            if (_judgeLegendBar == null) return;

            bool visible = _root != null && JudgeLegendVisible;
            bool wasVisible = _judgeLegendBar.gameObject.activeSelf;
            if (wasVisible != visible) _judgeLegendBar.gameObject.SetActive(visible);
            if (!visible) return;

            RefreshJudgeLegendState();

            if (!wasVisible)
            {
                Canvas.ForceUpdateCanvases();
                for (int i = 0; i < _judgeLegendChips.Length; i++)
                {
                    if (_judgeLegendChips[i] != null) _judgeLegendChips[i].RefreshLabel();
                }
            }

            if (ScatterSearchVisible && _searchBar != null && _searchBar.gameObject.activeSelf)
                PositionScatterToolbar(_windowRect != null ? _windowRect.sizeDelta : Vector2.zero);
        }

        private float ToolbarStripHeight()
        {
            return ScatterSearchStripHeight();
        }

        private float JudgeLegendRowWidth()
        {
            float scale = Mathf.Max(0.01f, UiScale);
            float gap = JudgeLegendGapBase * scale;
            float total = 0f;
            for (int i = 0; i < _judgeLegendChips.Length; i++)
            {
                LogJudgeLegendChip chip = _judgeLegendChips[i];
                if (chip == null) continue;
                chip.SetScale(scale);
                total += chip.MeasureWidth() + gap;
            }

            return Mathf.Max(0f, total - gap);
        }

        private float PositionJudgeLegendInline(float left, float bottom, float scale)
        {
            if (_judgeLegendBar == null) return 0f;

            float height = JudgeLegendHeightBase * scale;
            float gap = JudgeLegendGapBase * scale;
            _judgeLegendBar.anchoredPosition = Vector2.zero;
            _judgeLegendBar.sizeDelta = _searchBar != null ? _searchBar.sizeDelta : Vector2.zero;

            float cursor = left;
            for (int i = 0; i < _judgeLegendChips.Length; i++)
            {
                LogJudgeLegendChip chip = _judgeLegendChips[i];
                if (chip == null) continue;

                chip.SetScale(scale);
                float width = chip.MeasureWidth();
                PlaceLegendChild(chip.rectTransform, cursor, bottom, width, height);
                cursor += width + gap;
            }

            return Mathf.Max(0f, cursor - left - gap);
        }

        private static void PlaceLegendChild(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private void RefreshJudgeLegendState()
        {
            if (_drawer == null) return;

            for (int i = 0; i < _judgeLegendChips.Length; i++)
            {
                if (_judgeLegendChips[i] != null) _judgeLegendChips[i].SetChecked(_drawer.IsJudgeClassVisible(i));
            }
        }

        private void ToggleJudgeLegend(int index)
        {
            if (_drawer == null) return;

            _drawer.ToggleJudgeClass(index);
            RefreshJudgeLegendState();
        }
    }
}
