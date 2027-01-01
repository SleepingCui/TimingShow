using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TimingShow.HUD.LogGraphWindow;
using TimingShow.LevelEditor;

namespace TimingShow.HUD.LogGraphSettingsUI
{
    public sealed partial class LogGraphSettingsUI : MonoBehaviour
    {
        private const float BasePadding = 8f;
        private const float BaseContentMaxWidth = 560f;
        private const float BaseTitleHeight = 22f;
        private const float BaseRowHeight = 22f;
        private const float BaseSectionHeight = 28f;
        private const float BaseChipHeight = 24f;
        private const float BasePreviewHeight = 36f;
        private const float BaseButtonHeight = 24f;
        private const float BaseFieldHeight = 26f;
        private const float BaseTextHeight = 20f;
        private const float BaseHintHeight = 36f;
        private const float BaseWarningHeight = 60f;
        private const float BaseRowGap = 2f;
        private const float BaseFontSize = 12f;
        private const float BaseTrackHeight = 6f;
        private const float BaseToggleSize = 16f;
        private const float BaseResetButtonSize = 16f;
        private const float BaseResetButtonInset = 2f;
        private const float BaseResetValueGap = 2f;
        private const float BaseActionButtonWidth = 88f;
        private const float BaseLabelRatio = 0.40f;
        private const float BaseScrollStep = 52f;
        private const float LineHeightRatio = 1.4f;
        private const float NotifyInterval = 0.05f;
        private const float SaveDelay = 0.5f;

        private static readonly Color PanelTopColor = LogGraphTheme.PanelTop;
        private static readonly Color PanelBottomColor = LogGraphTheme.PanelBottom;
        private static readonly Color SheetBorderColor = LogGraphTheme.Border;
        private static readonly Color BorderColor = LogGraphTheme.ChipBorder;
        private static readonly Color RowHoverColor = LogGraphTheme.RowHover;
        private static readonly Color TabColor = LogGraphTheme.ChipBackground;
        private static readonly Color TrackColor = LogGraphTheme.Track;
        private static readonly Color AccentColor = LogGraphTheme.Accent;
        private static readonly Color TextColor = LogGraphTheme.TextMuted;
        private static readonly Color ValueColor = LogGraphTheme.TextMain;
        private static readonly Color WarningColor = LogGraphTheme.Rgb(255, 199, 87);

        private ILogGraphSettingsHost _host;
        private TMP_FontAsset _font;
        private SettingsPanelGraphic _graphic;
        private SettingsPanelGraphic _rowsGraphic;
        private RectTransform _viewport;
        private RectTransform _content;
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<TextMeshProUGUI> _texts = new List<TextMeshProUGUI>();
        private readonly List<LogRangeField> _fields = new List<LogRangeField>();
        private TextMeshProUGUI _titleText;

        internal static bool CapturingReportKey;
        private static int _suppressHotkeyFrame = -1;

        private bool _open;
        private int _colorIndex;
        private Row _colorPreviewRow;

        private Draft _draft = new Draft();

        private Row _activeRow;
        private int _activeBar = -1;
        private Row _hoverRow;
        private Row _hoverResetRow;
        private Row _hoverActionRow;
        private bool _pendingRebuild;
        private float _lastLeft = float.NaN;
        private float _lastBottom = float.NaN;
        private float _lastWidth = float.NaN;
        private float _lastHeight = float.NaN;
        private float _lastScale = float.NaN;
        private float _panelWidth;
        private float _panelHeight;
        private float _viewportHeight;
        private float _contentHeight;
        private float _scroll;
        private bool _notifyPending;
        private float _notifyReadyAt;
        private bool _savePending;
        private float _saveReadyAt;

        private static Settings S => ModContext.Settings;
        private static readonly Settings DefaultSettings = new Settings();
        private RectTransform Rect => (RectTransform)transform;

        private static float UiScale
        {
            get
            {
                Settings settings = S;
                return settings != null ? Mathf.Clamp(settings.LogGraph_UIScale, 0.75f, 3f) : 1.25f;
            }
        }

        internal static bool SuppressReportHotkey
        {
            get { return CapturingReportKey || _suppressHotkeyFrame == Time.frameCount; }
        }

        public bool IsOpen => _open;

        private float MaxScroll => Mathf.Max(0f, _contentHeight - _viewportHeight);

        public static LogGraphSettingsUI Create(RectTransform parent, ILogGraphSettingsHost host, TMP_FontAsset font)
        {
            if (parent == null) return null;

            GameObject go = new GameObject("LogGraphSettingsPanel");
            go.transform.SetParent(parent, false);
            if (go.GetComponent<RectTransform>() == null) go.AddComponent<RectTransform>();

            LogGraphSettingsUI ui = go.AddComponent<LogGraphSettingsUI>();
            ui._host = host;
            ui._font = LogGraphFont.ResolveSettingsFont(font)
                ?? TMP_Settings.defaultFontAsset;

            ui._graphic = go.AddComponent<SettingsPanelGraphic>();
            ui._graphic.Bind(ui);
            ui._graphic.SetRowsMode(false);

            GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform));
            viewportGo.transform.SetParent(go.transform, false);
            ui._viewport = (RectTransform)viewportGo.transform;
            ui._viewport.anchorMin = Vector2.zero;
            ui._viewport.anchorMax = Vector2.one;
            ui._viewport.pivot = new Vector2(0.5f, 0.5f);
            ui._viewport.offsetMin = Vector2.zero;
            ui._viewport.offsetMax = Vector2.zero;
            viewportGo.AddComponent<RectMask2D>();

            GameObject contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewportGo.transform, false);
            ui._content = (RectTransform)contentGo.transform;
            ui._content.anchorMin = new Vector2(0f, 0f);
            ui._content.anchorMax = new Vector2(1f, 0f);
            ui._content.pivot = Vector2.zero;
            ui._content.anchoredPosition = Vector2.zero;
            ui._content.sizeDelta = Vector2.zero;

            ui._rowsGraphic = contentGo.AddComponent<SettingsPanelGraphic>();
            ui._rowsGraphic.Bind(ui);
            ui._rowsGraphic.SetRowsMode(true);

            ui._open = false;
            go.SetActive(false);
            return ui;
        }

        public void SetFont(TMP_FontAsset font)
        {
            TMP_FontAsset target = LogGraphFont.ResolveSettingsFont(font)
                ?? TMP_Settings.defaultFontAsset;
            if (target == null || target == _font) return;

            _font = target;
            for (int i = 0; i < _texts.Count; i++)
            {
                if (_texts[i] != null) _texts[i].font = target;
            }

            for (int i = 0; i < _fields.Count; i++)
            {
                if (_fields[i] != null) _fields[i].SetFont(target);
            }

            if (_numberField != null) _numberField.SetFont(target);
            MarkDirty();
        }

        public void SetOpen(bool open)
        {
            if (_open == open) return;

            _open = open;
            if (!open) FinishSliderNumberEdit(true);
            gameObject.SetActive(open);

            if (open)
            {
                _lastWidth = float.NaN;
                _scroll = 0f;
                _pendingRebuild = false;
                _notifyPending = false;
                SetReportKeyCapture(false);
                _draft = Draft.FromSettings(S);
                RebuildRows();
            }
            else
            {
                EndEditingFields();
                FlushNotify();
                FlushPendingSave();
                SetReportKeyCapture(false);
                _activeRow = null;
                _activeBar = -1;
                _hoverRow = null;
                _hoverResetRow = null;
                _pendingRebuild = false;
            }
        }

        public void Toggle()
        {
            SetOpen(!_open);
        }

        public void ApplyLayout(float left, float bottom, float width, float height)
        {
            float scale = UiScale;
            if (left == _lastLeft && bottom == _lastBottom && width == _lastWidth
                && height == _lastHeight && scale == _lastScale)
            {
                return;
            }

            _lastLeft = left;
            _lastBottom = bottom;
            _lastWidth = width;
            _lastHeight = height;
            _lastScale = scale;

            RectTransform rect = Rect;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(left, bottom);
            rect.sizeDelta = new Vector2(width, height);

            _panelWidth = width;
            _panelHeight = height;

            if (_activeRow != null && _activeRow.Kind == RowKind.Slider)
            {
                _pendingRebuild = true;
                MarkDirty();
                return;
            }

            RebuildRows();
            MarkDirty();
        }

        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            if (!_open) return false;

            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect, screenPosition, null, out local))
                return false;

            return new Rect(0f, 0f, _panelWidth, _panelHeight).Contains(local);
        }

        private void Update()
        {
            if (!_open) return;

            InputGate.BeginBypass();
            try
            {
                UpdateCore();
            }
            finally
            {
                InputGate.EndBypass();
            }
        }

        private void UpdateCore()
        {
            Vector2 mouse = Input.mousePosition;
            Vector2 panelLocal;
            bool insidePanel = RectTransformUtility.ScreenPointToLocalPointInRectangle(
                Rect, mouse, null, out panelLocal)
                && new Rect(0f, 0f, _panelWidth, _panelHeight).Contains(panelLocal);
            bool insideViewport = insidePanel && _viewport != null
                && RectTransformUtility.RectangleContainsScreenPoint(_viewport, mouse, null);

            Vector2 local = Vector2.zero;
            bool hasLocal = insideViewport && _content != null
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(_content, mouse, null, out local);

            if (insidePanel) HandleWheel();

            bool mouseDown = Input.GetMouseButtonDown(0);
            TickFields(mouse, mouseDown);
            TickSliderNumberField(mouse, mouseDown);
            TickReportKeyCapture();

            if (mouseDown)
            {
                if (IsPointerOnSliderNumberField(mouse))
                {
                    _activeRow = null;
                    _activeBar = -1;
                    ClearSliderValueClick();
                }
                else
                {
                    _activeRow = hasLocal ? FindRow(local, out _activeBar) : null;
                    if (_activeRow != null)
                    {
                        if (!IsSliderValueHit(_activeRow, local)) ClearSliderValueClick();
                        HandlePress(_activeRow, local);
                    }
                    else
                    {
                        ClearSliderValueClick();
                    }
                }
            }
            else if (_activeRow != null && Input.GetMouseButton(0))
            {
                HandleDrag(_activeRow, local);
            }

            if (Input.GetMouseButtonUp(0))
            {
                bool wasDragging = _activeRow != null;
                _activeRow = null;
                _activeBar = -1;
                if (wasDragging) FlushNotify();
                if (_pendingRebuild)
                {
                    _pendingRebuild = false;
                    RebuildRows();
                }
            }

            Row hover = hasLocal ? FindRow(local, out _) : null;
            if (!ReferenceEquals(hover, _hoverRow))
            {
                _hoverRow = hover;
                MarkDirty();
            }

            Row hoverReset = hover != null && hover.ResetRect.width > 0f
                && hover.ResetRect.Contains(local) && SliderCanReset(hover) ? hover : null;
            if (!ReferenceEquals(hoverReset, _hoverResetRow))
            {
                _hoverResetRow = hoverReset;
                MarkDirty();
            }

            Row hoverAction = hover != null && hover.ActionRect.width > 0f
                && hover.ActionRect.Contains(local) ? hover : null;
            if (!ReferenceEquals(hoverAction, _hoverActionRow))
            {
                _hoverActionRow = hoverAction;
                MarkDirty();
            }

            if (_notifyPending && Time.unscaledTime >= _notifyReadyAt) FlushNotify();
            if (_savePending && Time.unscaledTime >= _saveReadyAt)
            {
                _savePending = false;
                SaveSettings();
            }
        }

        private void HandleWheel()
        {
            float delta = Input.mouseScrollDelta.y;
            if (Mathf.Abs(delta) < 0.01f) return;

            float max = MaxScroll;
            if (max <= 0f) return;

            _scroll = Mathf.Clamp(_scroll - delta * BaseScrollStep * UiScale, 0f, max);
            ApplyScroll();
            MarkDirty();
        }

        private void ApplyScroll()
        {
            if (_content == null) return;

            _content.anchoredPosition = new Vector2(0f, _viewportHeight - _contentHeight + _scroll);
        }

        private Row FindRow(Vector2 local, out int barIndex)
        {
            barIndex = -1;

            for (int i = 0; i < _rows.Count; i++)
            {
                Row row = _rows[i];
                if (!row.Rect.Contains(local)) continue;

                if (row.Bars != null)
                {
                    for (int b = 0; b < row.Bars.Length; b++)
                    {
                        if (row.Bars[b].Contains(local))
                        {
                            barIndex = b;
                            break;
                        }
                    }
                }

                return row;
            }

            return null;
        }

        private void HandlePress(Row row, Vector2 local)
        {
            switch (row.Kind)
            {
                case RowKind.Button:
                    if (row.IsEnabled != null && !row.IsEnabled()) return;

                    EndEditingFields();
                    if (row.OnPress != null) row.OnPress();
                    return;
                case RowKind.TextField:
                    if (row.ActionRect.width <= 0f || !row.ActionRect.Contains(local)) return;
                    if (row.IsEnabled != null && !row.IsEnabled()) return;

                    EndEditingFields();
                    if (row.OnPress != null) row.OnPress();
                    return;
                case RowKind.Toggle:
                    bool value = !(row.GetToggle != null && row.GetToggle());
                    row.SetToggle?.Invoke(value);
                    CommitDraft();
                    if (row.RebuildOnToggle)
                    {
                        _activeRow = null;
                        _activeBar = -1;
                        _hoverRow = null;
                        RebuildRows();
                    }
                    MarkDirty();
                    return;
                case RowKind.ColorPick:
                    if (row.ResetRect.width > 0f && row.ResetRect.Contains(local))
                    {
                        ResetColorSlot(row.ColorIndex);
                        return;
                    }

                    if (_colorIndex != row.ColorIndex)
                    {
                        _colorIndex = row.ColorIndex;
                        _activeRow = null;
                        _hoverRow = null;
                        RebuildRows();
                        MarkDirty();
                    }

                    return;
                case RowKind.Slider:
                    if (row.ResetRect.width > 0f && row.ResetRect.Contains(local))
                    {
                        _activeRow = null;
                        _activeBar = -1;
                        if (SliderCanReset(row)) ResetSlider(row);
                        return;
                    }

                    if (row.IsEnabled != null && !row.IsEnabled())
                    {
                        _activeRow = null;
                        _activeBar = -1;
                        return;
                    }

                    if (IsSliderValueHit(row, local))
                    {
                        _activeRow = null;
                        _activeBar = -1;
                        HandleSliderValueClick(row);
                        return;
                    }

                    HandleDrag(row, local);
                    return;
            }
        }

        private void HandleDrag(Row row, Vector2 local)
        {
            if (row.IsEnabled != null && !row.IsEnabled()) return;
            if (row.Bars == null || row.Bars.Length == 0) return;

            int bar = _activeBar;
            if (bar < 0 || bar >= row.Bars.Length)
            {
                bar = 0;
                float best = float.MaxValue;
                for (int i = 0; i < row.Bars.Length; i++)
                {
                    float distance = Mathf.Abs(local.x - row.Bars[i].center.x);
                    if (distance < best)
                    {
                        best = distance;
                        bar = i;
                    }
                }

                if (row.Kind == RowKind.Slider) bar = 0;
            }

            float t = Mathf.Clamp01(row.Bars[bar].width > 0f
                ? (local.x - row.Bars[bar].x) / row.Bars[bar].width
                : 0f);

            if (row.Kind == RowKind.Slider)
            {
                float value = row.LogScale
                    ? Mathf.Round(row.Min * Mathf.Pow(row.Max / row.Min, t))
                    : Mathf.Lerp(row.Min, row.Max, t);

                if (row.Max <= 20f && row.Min >= 1f) value = Mathf.Round(value * 10f) / 10f;

                row.Set?.Invoke(value);
                CommitDraft();
            }
        }

        private void TickFields(Vector2 mouse, bool mouseDown)
        {
            for (int i = 0; i < _fields.Count; i++)
            {
                LogRangeField field = _fields[i];
                if (field == null) continue;

                if (mouseDown && field.IsEditing
                    && !RectTransformUtility.RectangleContainsScreenPoint(field.rectTransform, mouse, null))
                {
                    field.EndEdit();
                    OnFontPathCommitted(field);
                }

                field.Tick();
            }
        }

        private void EndEditingFields()
        {
            for (int i = 0; i < _fields.Count; i++)
            {
                LogRangeField field = _fields[i];
                if (field == null || !field.IsEditing) continue;

                field.EndEdit();
                OnFontPathCommitted(field);
            }
        }

        private void OnDestroy()
        {
            CapturingReportKey = false;
            FinishSliderNumberEdit(false);
            FlushPendingSave();
        }
    }
}
