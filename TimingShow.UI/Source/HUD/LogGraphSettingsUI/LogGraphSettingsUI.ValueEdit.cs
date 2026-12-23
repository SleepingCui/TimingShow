using System.Globalization;
using UnityEngine;
using TimingShow.HUD.LogGraphWindow;

namespace TimingShow.HUD.LogGraphSettingsUI
{
    public sealed partial class LogGraphSettingsUI
    {
        private const float ValueDoubleClickInterval = 0.4f;
        private const float ValueDoubleClickDistance = 8f;

        private LogRangeField _numberField;
        private Row _numberEditRow;
        private Row _valueClickRow;
        private float _valueClickTime;
        private Vector2 _valueClickMouse;

        private bool IsSliderValueHit(Row row, Vector2 local)
        {
            return row != null && row.Kind == RowKind.Slider && row.Get != null && row.Set != null
                && (row.IsEnabled == null || row.IsEnabled())
                && SliderValueRect(row.Rect, UiScale).Contains(local);
        }

        private void HandleSliderValueClick(Row row)
        {
            float now = Time.unscaledTime;
            Vector2 mouse = Input.mousePosition;
            if (ReferenceEquals(row, _valueClickRow) && now - _valueClickTime <= ValueDoubleClickInterval
                && (mouse - _valueClickMouse).sqrMagnitude <= ValueDoubleClickDistance * ValueDoubleClickDistance)
            {
                ClearSliderValueClick();
                BeginSliderValueEdit(row);
                return;
            }

            _valueClickRow = row;
            _valueClickTime = now;
            _valueClickMouse = mouse;
        }

        private void ClearSliderValueClick()
        {
            _valueClickRow = null;
            _valueClickTime = float.NegativeInfinity;
        }

        private LogRangeField EnsureSliderNumberField()
        {
            if (_numberField != null) return _numberField;

            GameObject go = new GameObject("SliderNumberField", typeof(RectTransform));
            go.transform.SetParent(_content != null ? _content : transform, false);
            _numberField = go.AddComponent<LogRangeField>();
            _numberField.Initialize(_font, Mathf.Max(8f, BaseFontSize * UiScale), "",
                null, OnSliderNumberCommitted);
            go.SetActive(false);
            return _numberField;
        }

        private void BeginSliderValueEdit(Row row)
        {
            if (row == null || row.Get == null || row.Set == null) return;
            if (row.IsEnabled != null && !row.IsEnabled()) return;

            EndEditingFields();
            LogRangeField field = EnsureSliderNumberField();
            float scale = UiScale;
            Rect valueRect = SliderValueRect(row.Rect, scale);
            RectTransform rt = field.rectTransform;
            field.transform.SetAsLastSibling();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(valueRect.xMin, row.Rect.yMin);
            rt.sizeDelta = new Vector2(Mathf.Max(1f, valueRect.width), Mathf.Max(1f, row.Rect.height));
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            field.SetFont(_font);
            field.SetFontSize(Mathf.Max(8f, Mathf.Round(BaseFontSize * scale)));
            field.SetValueSilent(FormatSliderEditValue(row));
            _numberEditRow = row;
            _activeRow = null;
            _activeBar = -1;
            _hoverResetRow = null;
            field.gameObject.SetActive(true);
            field.FocusSelectAll();
            MarkDirty();
        }

        private string FormatSliderEditValue(Row row)
        {
            float value = row.Get != null ? row.Get() : row.Min;
            if (row.ByteDisplay)
                return Mathf.RoundToInt(Mathf.Clamp01(value) * 255f).ToString(CultureInfo.InvariantCulture);
            return value.ToString(row.Format, CultureInfo.InvariantCulture);
        }

        private void TickSliderNumberField(Vector2 mouse, bool mouseDown)
        {
            if (_numberField == null || _numberEditRow == null) return;

            if (mouseDown && !RectTransformUtility.RectangleContainsScreenPoint(_numberField.rectTransform, mouse, null))
            {
                FinishSliderNumberEdit(true);
                return;
            }

            _numberField.Tick();
            if (_numberEditRow != null && !_numberField.IsEditing) FinishSliderNumberEdit(false);
        }

        private bool IsPointerOnSliderNumberField(Vector2 mouse)
        {
            return _numberField != null && _numberEditRow != null && _numberField.IsEditing
                && _numberField.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(_numberField.rectTransform, mouse, null);
        }

        private void OnSliderNumberCommitted(LogRangeField field)
        {
            FinishSliderNumberEdit(true);
        }

        private void FinishSliderNumberEdit(bool apply)
        {
            Row row = _numberEditRow;
            LogRangeField field = _numberField;
            _numberEditRow = null;
            if (field == null) return;

            if (field.IsEditing) field.EndEdit();
            if (apply && row != null) ApplySliderNumber(row, field.Value);
            if (field.gameObject.activeSelf) field.gameObject.SetActive(false);
            _activeRow = null;
            _activeBar = -1;
            MarkDirty();
        }

        private void ApplySliderNumber(Row row, string text)
        {
            if (row == null || row.Set == null) return;

            float parsed;
            if (!float.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)
                || float.IsNaN(parsed) || float.IsInfinity(parsed))
                return;

            row.Set(NormalizeSliderEditedValue(row, parsed));
            CommitDraft();
        }

        private static float NormalizeSliderEditedValue(Row row, float parsed)
        {
            if (row.ByteDisplay) return Mathf.Round(Mathf.Clamp(parsed, 0f, 255f)) / 255f;

            float value = Mathf.Clamp(parsed, row.Min, row.Max);
            int decimals = row.Format == "F0" ? 0 : row.Format == "F2" ? 2 : 1;
            float multiplier = Mathf.Pow(10f, decimals);
            return Mathf.Clamp(Mathf.Round(value * multiplier) / multiplier, row.Min, row.Max);
        }
    }
}
