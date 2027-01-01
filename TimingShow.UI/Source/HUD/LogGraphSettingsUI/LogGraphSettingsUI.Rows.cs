using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using TimingShow.HUD.LogGraphWindow;

namespace TimingShow.HUD.LogGraphSettingsUI
{
    public sealed partial class LogGraphSettingsUI
    {
        private enum RowKind
        {
            Section,
            Slider,
            Toggle,
            ColorPick,
            ColorPreview,
            Text,
            Button,
            TextField
        }

        private sealed class Row
        {
            public RowKind Kind;
            public string LabelKey;
            public Rect Rect;
            public float Height;
            public int Column = -1;
            public Rect[] Bars;
            public float Min;
            public float Max;
            public float DefaultValue;
            public bool LogScale;
            public string Format = "F1";
            public Func<float> Get;
            public Action<float> Set;
            public Func<bool> GetToggle;
            public Action<bool> SetToggle;
            public Func<Color> GetColor;
            public int ColorIndex;
            public Rect ResetRect;
            public TextMeshProUGUI ResetLabel;
            public bool ByteDisplay;
            public TextMeshProUGUI Label;
            public TextMeshProUGUI Value;
            public Rect ActionRect;
            public TextMeshProUGUI ActionLabel;
            public string LabelText;
            public Action OnPress;
            public Func<bool> IsEnabled;
            public bool WrapText;
            public bool RebuildOnToggle;
            public Color? LabelColor;
            public LogRangeField Field;
        }

        private const int ColorColumns = 2;

        private void RebuildRows()
        {
            FinishSliderNumberEdit(true);
            ClearSliderValueClick();
            ClearTexts();
            _rows.Clear();

            float w = _panelWidth;
            float h = _panelHeight;
            if (w <= 1f || h <= 1f) return;

            float scale = UiScale;
            float pad = BasePadding * scale;
            float gap = BaseRowGap * scale;
            float fontSize = Mathf.Max(8f, Mathf.Round(BaseFontSize * scale));
            float titleHeight = BaseTitleHeight * scale;

            UpdateViewportMetrics(scale, pad, titleHeight, gap);

            Rect titleRect = new Rect(pad, h - pad - titleHeight, Mathf.Max(1f, w - pad * 2f), titleHeight);
            _titleText = CreateText("SettingsTitle", i18n.T("LogGraph_SettingsTitle"),
                TextAlignmentOptions.MidlineLeft, fontSize, ValueColor, true);
            PlaceText(_titleText, titleRect, false);

            float innerWidth = Mathf.Max(1f, w - pad * 2f);
            float contentWidth = Mathf.Min(innerWidth, BaseContentMaxWidth * scale);
            float left = pad + Mathf.Max(0f, (innerWidth - contentWidth) * 0.5f);

            List<Row> content = BuildRows(scale);
            float contentHeight = MeasureContent(content, pad, gap);
            _contentHeight = contentHeight;
            if (_content != null) _content.sizeDelta = new Vector2(0f, contentHeight);

            float chipGap = Mathf.Max(1f, gap * 0.5f);
            float cellWidth = Mathf.Max(1f, (contentWidth - chipGap * (ColorColumns - 1)) / ColorColumns);
            float y = contentHeight - pad;
            for (int i = 0; i < content.Count; i++)
            {
                Row row = content[i];
                if (row.Column == 0)
                {
                    row.Rect = new Rect(left, y - row.Height, cellWidth, row.Height);
                    FinalizeRow(row, scale, fontSize);
                    float lineHeight = row.Height;
                    if (i + 1 < content.Count && content[i + 1].Column == 1)
                    {
                        Row second = content[i + 1];
                        second.Rect = new Rect(left + cellWidth + chipGap, y - second.Height, cellWidth, second.Height);
                        FinalizeRow(second, scale, fontSize);
                        lineHeight = Mathf.Max(lineHeight, second.Height);
                        i++;
                    }
                    y -= lineHeight + gap;
                    continue;
                }

                if (row.Column == 1)
                {
                    row.Rect = new Rect(left + cellWidth + chipGap, y - row.Height, cellWidth, row.Height);
                    FinalizeRow(row, scale, fontSize);
                    y -= row.Height + gap;
                    continue;
                }

                row.Rect = new Rect(left, y - row.Height, contentWidth, row.Height);
                FinalizeRow(row, scale, fontSize);
                y -= row.Height + gap;
            }

            _scroll = Mathf.Clamp(_scroll, 0f, MaxScroll);
            ApplyScroll();
            MarkDirty();
        }

        private void FinalizeRow(Row row, float scale, float fontSize)
        {
            LayoutRowBars(row, scale);
            if (row.Kind == RowKind.ColorPick) AddColorChip(row, Mathf.Max(8f, fontSize * 0.9f));
            else if (row.Kind == RowKind.ColorPreview) AddColorPreview(row, fontSize);
            else AddRowText(row, fontSize);
            _rows.Add(row);
        }

        private static float MeasureContent(List<Row> rows, float pad, float gap)
        {
            float height = pad * 2f;
            for (int i = 0; i < rows.Count; i++)
            {
                height += rows[i].Height;
                if (rows[i].Column == 0 && i + 1 < rows.Count && rows[i + 1].Column == 1)
                {
                    height += Mathf.Max(0f, rows[i + 1].Height - rows[i].Height);
                    i++;
                }

                if (i < rows.Count - 1) height += gap;
            }

            return height;
        }

        private void UpdateViewportMetrics(float scale, float pad, float titleHeight, float gap)
        {
            _viewportHeight = Mathf.Max(1f, _panelHeight - pad * 2f - titleHeight - gap);
            if (_viewport == null) return;

            _viewport.anchorMin = Vector2.zero;
            _viewport.anchorMax = Vector2.one;
            _viewport.pivot = new Vector2(0.5f, 0.5f);
            _viewport.offsetMin = new Vector2(0f, pad);
            _viewport.offsetMax = new Vector2(0f, -(pad + titleHeight + gap));
        }

        private List<Row> BuildRows(float scale)
        {
            List<Row> rows = new List<Row>(64);
            float rowHeight = BaseRowHeight * scale;
            float sectionHeight = BaseSectionHeight * scale;

            rows.Add(Section("LogGraph_SectionAppearance"));
            rows.Add(Slider("LogGraph_UiScale", 0.75f, 3f, false, "F2",
                DefaultSettings.LogGraph_UIScale, () => _draft.UiScale, v => _draft.UiScale = v));
            rows.Add(Slider("LogGraph_CornerScale", 0f, 2f, false, "F2",
                DefaultSettings.LogGraph_CornerScale, () => _draft.CornerScale, v => _draft.CornerScale = v));

            rows.Add(Section("LogGraph_SectionDrawing"));
            rows.Add(Slider("Label_PointSize", 1f, 12f, false, "F1",
                DefaultSettings.LogGraph_PointSize, () => _draft.PointSize, v => _draft.PointSize = v));
            Row showAllPointsRow = Toggle("Toggle_ShowAllPoints",
                () => _draft.ShowAllPoints, v => _draft.ShowAllPoints = v);
            showAllPointsRow.RebuildOnToggle = true;
            rows.Add(showAllPointsRow);
            if (_draft.ShowAllPoints) rows.Add(WarningText("Warning_ShowAllPoints"));
            Row maxRenderPointsRow = Slider("Label_MaxRenderPoints", Settings.MinScatterRenderPoints, Settings.MaxScatterRenderPoints, true, "F0",
                DefaultSettings.LogGraph_MaxRenderPoints, () => _draft.MaxRenderPoints, v => _draft.MaxRenderPoints = Mathf.RoundToInt(v));
            maxRenderPointsRow.IsEnabled = () => !_draft.ShowAllPoints;
            rows.Add(maxRenderPointsRow);
            rows.Add(Toggle("Toggle_IgnoreOutliers",
                () => _draft.IgnoreOutliers, v => _draft.IgnoreOutliers = v));
            rows.Add(Toggle("Toggle_UseHitAxis",
                () => _draft.UseHitAxis, v => _draft.UseHitAxis = v));
            rows.Add(Toggle("Toggle_UseJudgeColor",
                () => _draft.UseJudgeColor, v => _draft.UseJudgeColor = v));
            rows.Add(Toggle("Toggle_DistinguishPlayers",
                () => _draft.DistinguishPlayers, v => _draft.DistinguishPlayers = v));

            rows.Add(Section("LogGraph_SectionGuides"));
            rows.Add(Toggle("Toggle_ShowZeroLine",
                () => _draft.ShowZeroLine, v => _draft.ShowZeroLine = v));
            rows.Add(Toggle("Toggle_ShowAvgLine",
                () => _draft.ShowAvgLine, v => _draft.ShowAvgLine = v));
            rows.Add(Toggle("Toggle_ShowGrid",
                () => _draft.ShowGrid, v => _draft.ShowGrid = v));

            rows.Add(Section("LogGraph_SectionBands"));
            rows.Add(Toggle("Toggle_ShowJudgeBands",
                () => _draft.ShowJudgeBands, v => _draft.ShowJudgeBands = v));
            rows.Add(Toggle("Toggle_ShowXpBand",
                () => _draft.ShowXpBand, v => _draft.ShowXpBand = v));
            rows.Add(Toggle("Toggle_BandUseLogDifficulty",
                () => _draft.BandUseLogDifficulty, v => _draft.BandUseLogDifficulty = v));
            Row bandBpmRow = Slider("Label_BandThresholdBpm", 100f, 600f, false, "F0",
                DefaultSettings.LogGraph_BandThresholdBpm, () => _draft.BandThresholdBpm, v => _draft.BandThresholdBpm = v);
            bandBpmRow.IsEnabled = () => !_draft.BandUseLogDifficulty;
            rows.Add(bandBpmRow);

            rows.Add(Section("LogGraph_SectionDetails"));
            rows.Add(Toggle("Toggle_ShowHitDetails",
                () => _draft.ShowHitDetails, v => _draft.ShowHitDetails = v));
            rows.Add(Toggle("Toggle_ShowPerfInfo",
                () => _draft.ShowPerfInfo, v => _draft.ShowPerfInfo = v));

            rows.Add(Section("LogGraph_SectionColors"));
            for (int i = 0; i < ColorSlotCount; i++) rows.Add(ColorChip(i));
            rows.Add(ColorPreviewRow());
            for (int channel = 0; channel < ColorChannelKeys.Length; channel++)
            {
                int c = channel;
                rows.Add(new Row
                {
                    Kind = RowKind.Slider,
                    LabelKey = ColorChannelKeys[c],
                    Min = 0f,
                    Max = 1f,
                    DefaultValue = DefaultColorChannel(_colorIndex, c),
                    Format = "F2",
                    ByteDisplay = true,
                    Height = rowHeight,
                    Get = () => GetColorChannel(_colorIndex, c),
                    Set = v => SetColorChannel(_colorIndex, c, v)
                });
            }

            AddMiscRows(rows);

            return rows;
        }

        private Row Section(string key)
        {
            return new Row
            {
                Kind = RowKind.Section,
                LabelKey = key,
                Height = BaseSectionHeight * UiScale
            };
        }

        private Row Slider(string key, float min, float max, bool logScale, string format, float defaultValue,
            Func<float> get, Action<float> set)
        {
            return new Row
            {
                Kind = RowKind.Slider,
                LabelKey = key,
                Min = min,
                Max = max,
                DefaultValue = defaultValue,
                LogScale = logScale,
                Format = format,
                Get = get,
                Set = set,
                Height = BaseRowHeight * UiScale
            };
        }

        private Row Toggle(string key, Func<bool> get, Action<bool> set)
        {
            return new Row
            {
                Kind = RowKind.Toggle,
                LabelKey = key,
                GetToggle = get,
                SetToggle = set,
                Height = BaseRowHeight * UiScale
            };
        }

        private Row Text(string key)
        {
            return new Row { Kind = RowKind.Text, LabelKey = key, Height = BaseTextHeight * UiScale };
        }

        private Row Hint(string key)
        {
            return new Row
            {
                Kind = RowKind.Text,
                LabelKey = key,
                Height = BaseHintHeight * UiScale,
                WrapText = true
            };
        }

        private Row WarningText(string key)
        {
            return new Row
            {
                Kind = RowKind.Text,
                LabelKey = key,
                Height = BaseWarningHeight * UiScale,
                WrapText = true,
                LabelColor = WarningColor
            };
        }

        private Row Button(string key, Action onPress, Func<bool> isEnabled = null, string labelText = null)
        {
            return new Row
            {
                Kind = RowKind.Button,
                LabelKey = key,
                LabelText = labelText,
                OnPress = onPress,
                IsEnabled = isEnabled,
                Height = BaseButtonHeight * UiScale
            };
        }

        private Row ColorChip(int index)
        {
            int slot = index;
            return new Row
            {
                Kind = RowKind.ColorPick,
                LabelKey = ColorSlotKeys[slot],
                ColorIndex = slot,
                GetColor = () => GetColorSlot(slot),
                Column = index % ColorColumns,
                Height = BaseChipHeight * UiScale
            };
        }

        private Row ColorPreviewRow()
        {
            return new Row
            {
                Kind = RowKind.ColorPreview,
                GetColor = () => GetColorSlot(_colorIndex),
                Height = BasePreviewHeight * UiScale
            };
        }

        private void LayoutRowBars(Row row, float scale)
        {
            Rect r = row.Rect;

            if (row.Kind == RowKind.Slider)
            {
                row.ResetRect = SliderResetRect(r, scale);
                row.Bars = new[] { SliderTrackRect(r, scale) };
            }
            else if (row.Kind == RowKind.Toggle)
            {
                float toggleSize = Mathf.Min(BaseToggleSize * scale, r.height * 0.8f);
                row.Bars = new[]
                {
                    new Rect(r.x + r.width - toggleSize - 2f * scale,
                        r.y + (r.height - toggleSize) * 0.5f, toggleSize, toggleSize)
                };
            }
            else if (row.Kind == RowKind.ColorPick)
            {
                row.ResetRect = ColorResetRect(r, scale);
            }
            else if (row.Kind == RowKind.TextField && row.OnPress != null)
            {
                float width = Mathf.Min(BaseActionButtonWidth * scale, r.width * 0.45f);
                row.ActionRect = new Rect(r.xMax - width, r.y, width, r.height);
            }
        }

        private void AddRowText(Row row, float fontSize)
        {
            if (row.Kind == RowKind.Button)
            {
                AddButton(row, fontSize);
                return;
            }

            if (row.Kind == RowKind.TextField)
            {
                row.Field = CreateField(row, fontSize);
                if (row.ActionRect.width > 0f && !string.IsNullOrEmpty(row.LabelKey))
                {
                    row.ActionLabel = CreateText("RowAction" + _rows.Count, i18n.T(row.LabelKey),
                        TextAlignmentOptions.Center, fontSize, TextColor);
                    PlaceText(row.ActionLabel, row.ActionRect, false);
                }
                return;
            }

            if (row.Kind == RowKind.Section)
            {
                row.Label = CreateText("Section" + _rows.Count, i18n.T(row.LabelKey),
                    TextAlignmentOptions.MidlineLeft, Mathf.Max(8f, fontSize * 0.95f), ValueColor);
                PlaceText(row.Label, row.Rect, false);
                return;
            }

            if (row.Kind == RowKind.Text)
            {
                row.Label = CreateText("RowText" + _rows.Count,
                    row.LabelText ?? (row.LabelKey != null ? i18n.T(row.LabelKey) : ""),
                    row.WrapText ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft,
                    Mathf.Max(8f, fontSize * 0.85f), row.LabelColor ?? TextColor);
                if (row.WrapText)
                {
                    row.Label.textWrappingMode = TextWrappingModes.Normal;
                    row.Label.overflowMode = TextOverflowModes.Truncate;
                }
                else
                {
                    row.Label.overflowMode = TextOverflowModes.Ellipsis;
                }

                PlaceText(row.Label, row.Rect, false);
                return;
            }

            if (string.IsNullOrEmpty(row.LabelKey)) return;

            row.Label = CreateText("RowLabel" + _rows.Count, i18n.T(row.LabelKey),
                TextAlignmentOptions.MidlineLeft, fontSize, TextColor);

            float labelWidth = row.Rect.width * BaseLabelRatio;
            Rect labelRect = new Rect(row.Rect.x, row.Rect.y, labelWidth, row.Rect.height);
            PlaceText(row.Label, labelRect, false);

            if (row.Kind == RowKind.Slider)
            {
                row.Value = CreateText("RowValue" + _rows.Count, FormatValue(row),
                    TextAlignmentOptions.MidlineRight, fontSize, ValueColor);
                Rect valueRect = SliderValueRect(row.Rect, UiScale);
                PlaceText(row.Value, valueRect, true);

                if (row.ResetRect.width > 0f)
                {
                    row.ResetLabel = CreateText("RowReset" + _rows.Count, "R",
                        TextAlignmentOptions.Center, fontSize, TextColor);
                    PlaceText(row.ResetLabel, row.ResetRect, false);
                }
            }
        }

        internal static float ValueColumnWidth(float scale)
        {
            return 48f * scale;
        }

        internal static float SliderResetSize(float rowHeight, float scale)
        {
            return Mathf.Max(1f, Mathf.Min(BaseResetButtonSize * scale, rowHeight * 0.8f));
        }

        internal static Rect SliderResetRect(Rect rowRect, float scale)
        {
            float size = SliderResetSize(rowRect.height, scale);
            float inset = BaseResetButtonInset * scale;
            return new Rect(rowRect.xMax - inset - size, rowRect.y + (rowRect.height - size) * 0.5f, size, size);
        }

        internal static Rect SliderValueRect(Rect rowRect, float scale)
        {
            Rect reset = SliderResetRect(rowRect, scale);
            float width = ValueColumnWidth(scale);
            return new Rect(reset.xMin - BaseResetValueGap * scale - width, rowRect.y, width, rowRect.height);
        }

        internal static Rect SliderTrackRect(Rect rowRect, float scale)
        {
            Rect value = SliderValueRect(rowRect, scale);
            float barLeft = rowRect.x + rowRect.width * BaseLabelRatio;
            float barRight = value.x - 4f * scale;
            float trackHeight = Mathf.Max(6f, Mathf.Min(BaseTrackHeight * scale, rowRect.height * 0.7f));
            float barY = rowRect.y + (rowRect.height - trackHeight) * 0.5f;
            return new Rect(barLeft, barY, Mathf.Max(1f, barRight - barLeft), trackHeight);
        }

        internal static bool SliderValueDiffers(float value, float defaultValue)
        {
            return Mathf.Abs(value - defaultValue) > Mathf.Max(0.0001f, Mathf.Abs(defaultValue) * 0.0001f);
        }

        private static bool SliderCanReset(Row row)
        {
            if (row == null || row.Kind != RowKind.Slider || row.Get == null) return false;
            if (row.IsEnabled != null && !row.IsEnabled()) return false;
            return SliderValueDiffers(row.Get(), row.DefaultValue);
        }

        private void ResetSlider(Row row)
        {
            if (!SliderCanReset(row) || row.Set == null) return;

            row.Set(row.DefaultValue);
            _activeRow = null;
            _activeBar = -1;
            _hoverRow = null;
            _hoverResetRow = null;
            CommitDraft();
            RebuildRows();
        }

        private void AddButton(Row row, float fontSize)
        {
            row.Label = CreateText("Button" + row.LabelKey,
                row.LabelText ?? (row.LabelKey != null ? i18n.T(row.LabelKey) : ""),
                TextAlignmentOptions.Center, fontSize, TextColor);
            PlaceText(row.Label, row.Rect, false);
        }

        private void PlaceText(TextMeshProUGUI text, Rect rect, bool right)
        {
            if (text == null) return;

            RectTransform rt = text.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            if (right)
            {
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(rect.xMax, rect.yMin);
            }
            else
            {
                rt.pivot = Vector2.zero;
                rt.anchoredPosition = new Vector2(rect.xMin, rect.yMin);
            }

            rt.sizeDelta = new Vector2(Mathf.Max(1f, rect.width), Mathf.Max(1f, rect.height));
            text.ForceMeshUpdate();
        }

        private TextMeshProUGUI CreateText(string name, string content, TextAlignmentOptions alignment,
            float fontSize, Color color, bool root = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root || _content == null ? transform : _content, false);
            go.transform.localScale = Vector3.one;
            go.transform.localRotation = Quaternion.identity;

            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) text.font = _font;
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            _texts.Add(text);
            return text;
        }

        private LogRangeField CreateField(Row row, float fontSize)
        {
            GameObject go = new GameObject("RowField" + _rows.Count, typeof(RectTransform));
            go.transform.SetParent(_content != null ? _content : transform, false);
            go.transform.localScale = Vector3.one;
            go.transform.localRotation = Quaternion.identity;

            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            Rect rect = row.Rect;
            if (row.ActionRect.width > 0f)
                rect.width = Mathf.Max(1f, row.ActionRect.x - BaseRowGap * UiScale - rect.x);

            rt.anchoredPosition = new Vector2(rect.xMin, rect.yMin);
            rt.sizeDelta = new Vector2(Mathf.Max(1f, rect.width), Mathf.Max(1f, rect.height));

            LogRangeField field = go.AddComponent<LogRangeField>();
            field.InitializeText(_font, fontSize, i18n.T("LogGraph_FontFieldHint"), OnFontPathChanged, OnFontPathCommitted);
            field.SetValueSilent(_draft.FontPath ?? "");
            _fields.Add(field);
            return field;
        }

        private void ClearTexts()
        {
            for (int i = 0; i < _texts.Count; i++)
            {
                if (_texts[i] != null) Destroy(_texts[i].gameObject);
            }

            for (int i = 0; i < _fields.Count; i++)
            {
                if (_fields[i] != null) Destroy(_fields[i].gameObject);
            }

            _fields.Clear();
            _texts.Clear();
            _titleText = null;
            _colorPreviewRow = null;
        }
    }
}
