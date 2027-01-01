using System.Collections.Generic;
using System.Text;
using TimingShow.LevelEditor;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TimingShow.HUD.LogGraphWindow
{
    public sealed class LogRangeField : MaskableGraphic, IPointerDownHandler, IPointerUpHandler,
        IPointerClickHandler, IDragHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private const int MaxLength = 9;
        private const int MaxTextLength = 260;
        private const float TextInset = 9f;
        private const float CaretWidth = 1.5f;
        private const float CaretBlinkSeconds = 0.53f;
        private const float RepeatDelay = 0.45f;
        private const float RepeatInterval = 0.045f;
        private const float RingThickness = 1.25f;
        private const int UndoLimit = 32;

        private static readonly Color IdleColor = LogGraphTheme.FieldBackground;
        private static readonly Color HoverColor = LogGraphTheme.FieldBackground;
        private static readonly Color EditColor = LogGraphTheme.FieldBackground;
        private static readonly Color HoverBorderColor = LogGraphTheme.Border;
        private static readonly Color FocusBorderColor = LogGraphTheme.Accent;
        private static readonly Color TextColor = LogGraphTheme.TextMain;
        private static readonly Color HintColor = LogGraphTheme.TextDisabled;
        private static readonly Color CaretColor = LogGraphTheme.Accent;
        private static readonly Color SelectionColor = LogGraphTheme.AccentSoft;

        private struct EditState
        {
            public string Value;
            public int Caret;
        }

        private readonly List<EditState> _undo = new List<EditState>();
        private readonly List<EditState> _redo = new List<EditState>();

        private TMP_Text _text;
        private TMP_Text _hint;
        private RectTransform _textRect;
        private System.Action<string> _onChanged;
        private System.Action<LogRangeField> _onCommit;
        private string _value = "";
        private string _valueAtFocus = "";
        private string _metricsText;
        private int _maxLength = MaxLength;
        private bool _textMode;
        private bool _doubleClickOnly;
        private bool _editing;
        private static int _editingCount;
        private bool _hover;
        private bool _caretVisible;
        private bool _dragSelecting;
        private float _caretTimer;
        private float _scroll;
        private float _appliedScroll;
        private float _textWidth;
        private float _caretX;
        private float _selectionStartX;
        private float _selectionEndX;
        private float _lastWidth = -1f;
        private float _lastHeight = -1f;
        private int _caret;
        private int _selectionAnchor;
        private KeyCode _holdKey = KeyCode.None;
        private float _holdTimer;

        public bool IsEditing { get { return _editing; } }

        internal static bool AnyEditing { get { return _editingCount > 0; } }

        public string Value { get { return _value; } }

        private bool HasSelection { get { return _caret != _selectionAnchor; } }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = true;
            material = defaultMaterial;
            color = Color.white;
            useLegacyMeshGeneration = false;
        }

        internal void Initialize(TMP_FontAsset font, float fontSize, string hint, System.Action<string> onChanged,
            System.Action<LogRangeField> onCommit)
        {
            InitializeCore(font, fontSize, hint, MaxLength, false, onChanged, onCommit);
        }

        internal void InitializeText(TMP_FontAsset font, float fontSize, string hint, System.Action<string> onChanged,
            System.Action<LogRangeField> onCommit)
        {
            InitializeCore(font, fontSize, hint, MaxTextLength, true, onChanged, onCommit);
        }

        internal void SetDoubleClickOnly()
        {
            _doubleClickOnly = true;
            SetVerticesDirty();
        }

        private void InitializeCore(TMP_FontAsset font, float fontSize, string hint, int maxLength, bool textMode,
            System.Action<string> onChanged, System.Action<LogRangeField> onCommit)
        {
            _maxLength = Mathf.Max(1, maxLength);
            _textMode = textMode;
            _onChanged = onChanged;
            _onCommit = onCommit;

            GameObject clipGo = new GameObject("TextClip", typeof(RectTransform));
            clipGo.transform.SetParent(transform, false);

            RectTransform clipRect = (RectTransform)clipGo.transform;
            clipRect.anchorMin = Vector2.zero;
            clipRect.anchorMax = Vector2.one;
            clipRect.offsetMin = new Vector2(TextInset, 0f);
            clipRect.offsetMax = new Vector2(-TextInset, 0f);
            clipGo.AddComponent<RectMask2D>();

            _text = CreateLabel("Value", font, fontSize, TextColor, clipRect);
            _text.text = _value;
            _hint = CreateLabel("Hint", font, fontSize, HintColor, clipRect);
            _hint.text = hint ?? "";
            LogGraphFont.EnsureGlyphs(_hint.font, _hint.text);

            _textRect = _text.rectTransform;
            UpdateHintVisibility();
        }

        private static TMP_Text CreateLabel(string name, TMP_FontAsset font, float fontSize, Color color,
            RectTransform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.font = font != null ? font : TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.richText = false;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;

            RectTransform rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return text;
        }

        internal void SetFont(TMP_FontAsset font)
        {
            if (font == null) return;
            SetLabelFont(_text, font);
            SetLabelFont(_hint, font);
            if (_text != null)
            {
                LogGraphFont.EnsureGlyphs(_text.font, ToDisplayText(_value));
                _text.ForceMeshUpdate();
            }
            if (_hint != null) LogGraphFont.EnsureGlyphs(_hint.font, _hint.text);
            UpdateScroll();
            SetVerticesDirty();
        }

        private static void SetLabelFont(TMP_Text label, TMP_FontAsset font)
        {
            if (label == null || label.font == font) return;
            label.font = font;
            label.SetVerticesDirty();
        }

        internal void SetFontSize(float size)
        {
            float clamped = Mathf.Max(8f, size);
            SetLabelFontSize(_text, clamped);
            SetLabelFontSize(_hint, clamped);
            if (_text != null) _text.ForceMeshUpdate();
            UpdateScroll();
            SetVerticesDirty();
        }

        private static void SetLabelFontSize(TMP_Text label, float size)
        {
            if (label == null || Mathf.Approximately(label.fontSize, size)) return;
            label.fontSize = size;
            label.SetVerticesDirty();
        }

        internal void SetValueSilent(string value)
        {
            string next = value ?? "";
            if (_value == next) return;

            _value = next;
            _caret = _value.Length;
            _selectionAnchor = _caret;
            RefreshValueText();
            UpdateHintVisibility();
            UpdateScroll();
            SetVerticesDirty();
        }

        internal void BeginEdit()
        {
            if (_editing) return;

            _editing = true;
            _editingCount++;
            _valueAtFocus = _value;
            _caret = _value.Length;
            _selectionAnchor = _caret;
            _dragSelecting = false;
            _holdKey = KeyCode.None;
            MarkCaretActive();
            UpdateScroll();
            SetVerticesDirty();
        }

        internal void FocusSelectAll()
        {
            BeginEdit();
            SelectAll();
        }

        internal void EndEdit()
        {
            if (!_editing) return;

            _editing = false;
            if (_editingCount > 0) _editingCount--;
            _dragSelecting = false;
            _selectionAnchor = _caret;
            SetVerticesDirty();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            if (!_editing && _doubleClickOnly && (eventData == null || eventData.clickCount < 2)) return;

            bool extend = _editing && IsShiftHeld();
            if (!_editing) BeginEdit();
            _dragSelecting = true;
            _caret = IndexAt(eventData != null ? eventData.position : (Vector2)Input.mousePosition);
            if (!extend) _selectionAnchor = _caret;
            MarkCaretActive();
            UpdateScroll();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            if (!_editing || !_dragSelecting) return;

            _caret = IndexAt(eventData != null ? eventData.position : (Vector2)Input.mousePosition);
            MarkCaretActive();
            UpdateScroll();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _dragSelecting = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            if (eventData == null || eventData.clickCount < 2) return;

            SelectAll();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_hover) return;
            _hover = true;
            SetVerticesDirty();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_hover) return;
            _hover = false;
            SetVerticesDirty();
        }

        internal void Tick()
        {
            if (!_editing) return;

            if (_holdKey != KeyCode.None && !Input.GetKey(_holdKey)) _holdKey = KeyCode.None;

            bool dirty = false;
            bool ctrl = IsControlHeld();
            bool shift = IsShiftHeld();
            bool backspaceTyped = false;
            bool enterTyped = false;

            string typed = Input.inputString;
            for (int i = 0; i < typed.Length; i++)
            {
                char c = typed[i];
                if (c == '\b')
                {
                    backspaceTyped = true;
                    dirty |= DeleteBackward(ctrl);
                }
                else if (c == '\n' || c == '\r')
                {
                    enterTyped = true;
                }
                else if (c >= ' ' && !ctrl)
                {
                    dirty |= ReplaceSelection(c);
                }
            }

            if (ctrl)
            {
                if (Input.GetKeyDown(KeyCode.A)) SelectAll();
                if (Input.GetKeyDown(KeyCode.C)) CopySelection();
                if (Input.GetKeyDown(KeyCode.X)) dirty |= CutSelection();
                if (Input.GetKeyDown(KeyCode.V)) dirty |= PasteClipboard();
                if (Input.GetKeyDown(KeyCode.Z)) dirty |= UndoStep(shift);
                if (Input.GetKeyDown(KeyCode.Y)) dirty |= UndoStep(true);
            }

            if (!backspaceTyped && Hold(KeyCode.Backspace)) dirty |= DeleteBackward(ctrl);
            if (Hold(KeyCode.Delete)) dirty |= DeleteForward(ctrl);

            if (Hold(KeyCode.LeftArrow)) MoveCaret(-1, shift);
            else if (Hold(KeyCode.RightArrow)) MoveCaret(1, shift);
            if (Input.GetKeyDown(KeyCode.Home)) MoveCaretTo(0, shift);
            if (Input.GetKeyDown(KeyCode.End)) MoveCaretTo(_value.Length, shift);

            if (dirty) ApplyValue();
            else if (UpdateScroll()) dirty = true;

            if (enterTyped || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Tab))
            {
                Submit();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CancelEdit();
                return;
            }

            Rect rect = rectTransform != null ? rectTransform.rect : new Rect(0f, 0f, 0f, 0f);
            if (!Mathf.Approximately(rect.width, _lastWidth) || !Mathf.Approximately(rect.height, _lastHeight))
            {
                _lastWidth = rect.width;
                _lastHeight = rect.height;
                UpdateScroll();
                dirty = true;
            }

            _caretTimer += Time.unscaledDeltaTime;
            if (_caretTimer >= CaretBlinkSeconds)
            {
                _caretTimer -= CaretBlinkSeconds;
                _caretVisible = !_caretVisible;
                dirty = true;
            }

            if (dirty) SetVerticesDirty();
        }

        private void Submit()
        {
            EndEdit();
            if (_onCommit != null) _onCommit(this);
        }

        private void CancelEdit()
        {
            EndEdit();
            _dragSelecting = false;
            _value = _valueAtFocus;
            _caret = _value.Length;
            _selectionAnchor = _caret;
            _undo.Clear();
            _redo.Clear();
            ApplyValue();
        }

        private void RefreshValueText()
        {
            if (_text == null) return;
            string display = ToDisplayText(_value);
            LogGraphFont.EnsureGlyphs(_text.font, display);
            _text.text = display;
            _text.ForceMeshUpdate();
        }

        private static string ToDisplayText(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            StringBuilder display = null;
            for (int i = 0; i < value.Length; i++)
            {
                string escaped = EscapeCharacter(value[i]);
                if (escaped == null)
                {
                    if (display != null) display.Append(value[i]);
                    continue;
                }
                if (display == null)
                {
                    display = new StringBuilder(value.Length + 8);
                    display.Append(value, 0, i);
                }
                display.Append(escaped);
            }
            return display != null ? display.ToString() : value;
        }

        private static string EscapeCharacter(char c)
        {
            if (c == '\t') return "\\t";
            if (c == '\r') return "\\r";
            if (c == '\n') return "\\n";
            return char.IsControl(c) ? "\\u" + ((int)c).ToString("X4") : null;
        }

        private int DisplayIndex(int index)
        {
            int count = Mathf.Clamp(index, 0, _value.Length);
            int display = count;
            for (int i = 0; i < count; i++)
            {
                string escaped = EscapeCharacter(_value[i]);
                if (escaped != null) display += escaped.Length - 1;
            }
            return display;
        }

        private void ApplyValue()
        {
            RefreshValueText();
            UpdateHintVisibility();
            MarkCaretActive();
            UpdateScroll();
            SetVerticesDirty();
            if (_onChanged != null) _onChanged(_value);
        }

        private void UpdateHintVisibility()
        {
            if (_hint == null) return;
            bool visible = _value.Length == 0;
            if (_hint.gameObject.activeSelf != visible) _hint.gameObject.SetActive(visible);
        }

        private void MarkCaretActive()
        {
            _caretVisible = true;
            _caretTimer = 0f;
        }

        private void SelectAll()
        {
            _selectionAnchor = 0;
            _caret = _value.Length;
            MarkCaretActive();
            UpdateScroll();
            SetVerticesDirty();
        }

        private bool ReplaceSelection(char c)
        {
            int start = SelectionStart();
            int end = SelectionEnd();
            string candidate = _value.Substring(0, start) + c + _value.Substring(end);
            if (candidate == _value || !IsAcceptable(candidate)) return false;

            RecordUndo();
            _value = candidate;
            _caret = start + 1;
            _selectionAnchor = _caret;
            return true;
        }

        private bool ReplaceSelection(string text)
        {
            int start = SelectionStart();
            int end = SelectionEnd();
            string candidate = _value.Substring(0, start) + text + _value.Substring(end);
            if (candidate == _value || !IsAcceptable(candidate)) return false;

            RecordUndo();
            _value = candidate;
            _caret = start + text.Length;
            _selectionAnchor = _caret;
            return true;
        }

        private bool DeleteBackward(bool whole)
        {
            if (HasSelection) return RemoveSelection();

            if (whole)
            {
                if (_caret <= 0) return false;
                RecordUndo();
                _value = _value.Substring(_caret);
                _caret = 0;
                _selectionAnchor = 0;
                return true;
            }

            if (_caret <= 0) return false;
            RecordUndo();
            _value = _value.Remove(_caret - 1, 1);
            _caret--;
            _selectionAnchor = _caret;
            return true;
        }

        private bool DeleteForward(bool whole)
        {
            if (HasSelection) return RemoveSelection();

            if (whole)
            {
                if (_caret >= _value.Length) return false;
                RecordUndo();
                _value = _value.Substring(0, _caret);
                _selectionAnchor = _caret;
                return true;
            }

            if (_caret >= _value.Length) return false;
            RecordUndo();
            _value = _value.Remove(_caret, 1);
            _selectionAnchor = _caret;
            return true;
        }

        private bool RemoveSelection()
        {
            if (!HasSelection) return false;

            RecordUndo();
            int start = SelectionStart();
            _value = _value.Remove(start, SelectionEnd() - start);
            _caret = start;
            _selectionAnchor = start;
            return true;
        }

        private void CopySelection()
        {
            if (!HasSelection) return;
            GUIUtility.systemCopyBuffer = _value.Substring(SelectionStart(), SelectionEnd() - SelectionStart());
        }

        private bool CutSelection()
        {
            if (!HasSelection) return false;
            CopySelection();
            return RemoveSelection();
        }

        private bool PasteClipboard()
        {
            string buffer = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrEmpty(buffer)) return false;

            int room = _maxLength - (_value.Length - (SelectionEnd() - SelectionStart()));
            if (room <= 0) return false;

            if (_textMode)
            {
                string trimmed = buffer.Length > room ? buffer.Substring(0, room) : buffer;
                trimmed = trimmed.Replace('\r', ' ').Replace('\n', ' ').Trim();
                return trimmed.Length > 0 && ReplaceSelection(trimmed);
            }

            StringBuilder filtered = new StringBuilder(buffer.Length);
            for (int i = 0; i < buffer.Length && filtered.Length < room; i++)
            {
                char c = buffer[i];
                if ((c >= '0' && c <= '9') || c == '.' || c == '-') filtered.Append(c);
            }

            return filtered.Length > 0 && ReplaceSelection(filtered.ToString());
        }

        private void RecordUndo()
        {
            _undo.Add(new EditState { Value = _value, Caret = _caret });
            if (_undo.Count > UndoLimit) _undo.RemoveAt(0);
            _redo.Clear();
        }

        private bool UndoStep(bool redo)
        {
            List<EditState> source = redo ? _redo : _undo;
            List<EditState> target = redo ? _undo : _redo;
            if (source.Count == 0) return false;

            int last = source.Count - 1;
            EditState state = source[last];
            source.RemoveAt(last);
            target.Add(new EditState { Value = _value, Caret = _caret });

            _value = state.Value;
            _caret = Mathf.Clamp(state.Caret, 0, _value.Length);
            _selectionAnchor = _caret;
            return true;
        }

        private void MoveCaret(int direction, bool extend)
        {
            if (!extend && HasSelection)
            {
                MoveCaretTo(direction < 0 ? SelectionStart() : SelectionEnd(), false);
                return;
            }

            MoveCaretTo(_caret + direction, extend);
        }

        private void MoveCaretTo(int index, bool extend)
        {
            _caret = Mathf.Clamp(index, 0, _value.Length);
            if (!extend) _selectionAnchor = _caret;
            MarkCaretActive();
            UpdateScroll();
            SetVerticesDirty();
        }

        private bool Hold(KeyCode key)
        {
            if (Input.GetKeyDown(key))
            {
                _holdKey = key;
                _holdTimer = RepeatDelay;
                return true;
            }

            if (_holdKey != key || !Input.GetKey(key)) return false;

            _holdTimer -= Time.unscaledDeltaTime;
            if (_holdTimer > 0f) return false;

            _holdTimer += RepeatInterval;
            return true;
        }

        private static bool IsControlHeld()
        {
            return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
                || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
        }

        private static bool IsShiftHeld()
        {
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        private bool IsAcceptable(string text)
        {
            if (text.Length > _maxLength) return false;
            if (_textMode) return true;

            int dots = 0;
            int minuses = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '0' && c <= '9') continue;
                if (c == '.')
                {
                    if (++dots > 1) return false;
                    continue;
                }
                if (c == '-')
                {
                    if (++minuses > 1 || i != 0) return false;
                    continue;
                }
                return false;
            }

            return true;
        }

        private int SelectionStart() { return Mathf.Min(_caret, _selectionAnchor); }

        private int SelectionEnd() { return Mathf.Max(_caret, _selectionAnchor); }

        private int IndexAt(Vector2 screenPosition)
        {
            Vector2 local;
            if (rectTransform == null
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPosition, null, out local))
                return _caret;

            Rect rect = rectTransform.rect;
            float x = local.x - rect.xMin - TextInset + _scroll;

            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i <= _value.Length; i++)
            {
                float distance = Mathf.Abs(CaretOffset(i) - x);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = i;
            }

            return best;
        }

        private void RefreshMetrics(bool regenerate)
        {
            if (_text == null) return;

            TMP_TextInfo info = _text.textInfo;
            if (regenerate && _value.Length > 0 && _value != _metricsText && (info == null || info.characterCount == 0))
            {
                _metricsText = _value;
                _text.ForceMeshUpdate();
            }

            _textWidth = TextOffsetWidth();
            _caretX = CaretOffset(_caret);
            if (HasSelection)
            {
                _selectionStartX = CaretOffset(SelectionStart());
                _selectionEndX = CaretOffset(SelectionEnd());
            }

            if (_value.Length > 0)
            {
                if (_textWidth <= 0f) _textWidth = MeasureOffset(_value.Length);
                if (_caret > 0 && _caretX <= 0f) _caretX = MeasureOffset(_caret);
            }
        }

        private float CaretOffset(int index)
        {
            TMP_TextInfo info = _text != null ? _text.textInfo : null;
            if (info == null || info.characterCount == 0) return MeasureOffset(index);

            int count = Mathf.Clamp(DisplayIndex(index), 0, info.characterCount);
            float offset = 0f;
            for (int i = 0; i < count; i++) offset += info.characterInfo[i].xAdvance;
            return offset;
        }

        private float TextOffsetWidth()
        {
            TMP_TextInfo info = _text != null ? _text.textInfo : null;
            if (info == null || info.characterCount == 0) return MeasureOffset(_value.Length);

            float offset = 0f;
            for (int i = 0; i < info.characterCount; i++) offset += info.characterInfo[i].xAdvance;
            return offset;
        }

        private float MeasureOffset(int index)
        {
            int count = Mathf.Clamp(index, 0, _value.Length);
            if (count <= 0) return 0f;

            float size = _text != null ? _text.fontSize : 11f;
            return HitOverlaySkin.EstimateTextWidth(ToDisplayText(_value.Substring(0, count)), size);
        }

        private bool UpdateScroll()
        {
            if (_text == null) return false;

            float previousCaretX = _caretX;
            float previousScroll = _scroll;
            RefreshMetrics(true);

            Rect rect = rectTransform != null ? rectTransform.rect : new Rect(0f, 0f, 0f, 0f);
            float available = rect.width - TextInset * 2f;
            float maxScroll = Mathf.Max(0f, _textWidth + CaretWidth - available);
            if (available <= 0f || maxScroll <= 0f)
            {
                _scroll = 0f;
            }
            else
            {
                if (_caretX - _scroll > available) _scroll = _caretX - available;
                else if (_caretX - _scroll < 0f) _scroll = _caretX;
                _scroll = Mathf.Clamp(_scroll, 0f, maxScroll);
            }

            bool changed = !Mathf.Approximately(previousScroll, _scroll)
                || !Mathf.Approximately(previousCaretX, _caretX);

            if (_textRect != null && !Mathf.Approximately(_scroll, _appliedScroll))
            {
                _appliedScroll = _scroll;
                _textRect.offsetMin = new Vector2(-_scroll, 0f);
                _textRect.offsetMax = new Vector2(-_scroll, 0f);
            }

            return changed;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_doubleClickOnly && !_editing) return;

            Rect rect = rectTransform != null ? rectTransform.rect : new Rect(0f, 0f, 0f, 0f);
            if (rect.width <= 0f || rect.height <= 0f) return;

            Color fill = _editing ? EditColor : (_hover ? HoverColor : IdleColor);
            LogRoundedRect.DrawFilled(vh, rect, 0f, fill, 4);

            Color edge = _editing ? FocusBorderColor : (_hover ? HoverBorderColor : LogGraphTheme.ChipBorder);
            float thickness = _editing ? Mathf.Max(1f, RingThickness) : 1f;
            LogRoundedRect.DrawBorder(vh, rect, 0f, thickness, edge, edge, 4, 0f);

            if (!_editing) return;

            RefreshMetrics(false);

            if (HasSelection)
            {
                float left = Mathf.Clamp(TextInset + _selectionStartX - _scroll, TextInset, CaretLimit(rect));
                float right = Mathf.Clamp(TextInset + _selectionEndX - _scroll, TextInset, CaretLimit(rect));
                if (right > left)
                {
                    Rect selection = new Rect(rect.xMin + left, rect.yMin + rect.height * 0.16f,
                        right - left, rect.height * 0.68f);
                    LogRoundedRect.DrawFilled(vh, selection, 0f, SelectionColor, 4);
                }
                return;
            }

            if (!_caretVisible) return;

            float caretX = Mathf.Clamp(TextInset + _caretX - _scroll, TextInset, CaretLimit(rect));
            Rect caret = new Rect(rect.xMin + caretX - CaretWidth * 0.5f, rect.yMin + rect.height * 0.22f,
                CaretWidth, rect.height * 0.56f);
            LogRoundedRect.DrawFilled(vh, caret, 0f, CaretColor, 4);
        }

        private static float CaretLimit(Rect rect)
        {
            return Mathf.Max(TextInset, rect.width - TextInset);
        }
    }

    public sealed class LogRangeBar : MaskableGraphic
    {
        private static readonly Color BarColor = LogGraphTheme.ChipBackground;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = true;
            material = defaultMaterial;
            color = Color.white;
            useLegacyMeshGeneration = false;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect rect = rectTransform != null ? rectTransform.rect : new Rect(0f, 0f, 0f, 0f);
            if (rect.width <= 0f || rect.height <= 0f) return;

            LogRoundedRect.DrawFilled(vh, rect, 0f, BarColor, 4);
            LogRoundedRect.DrawBorder(vh, rect, 0f, 1f, LogGraphTheme.ChipBorder, LogGraphTheme.ChipBorder, 4, 0f);
        }
    }
}
