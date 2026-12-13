using System.Collections.Generic;
using UnityEngine;

namespace TimingShow.Options
{
    public static class SettingsWindow
    {
        public const float TitleBarHeight = 26f;

        private const float WindowRadius = 8f;
        private const float ContentPadding = 12f;
        private const float CloseSize = 20f;
        private const float ElementRadius = 6f;
        private const int MaxRadius = 30;
        private const int CloseIconResolution = 64;

        private static readonly Color CloseHover = new Color(0.855f, 0.267f, 0.325f, 1f);
        private static readonly Color ClosePressed = new Color(0.702f, 0.204f, 0.259f, 1f);
        private static readonly Dictionary<int, Texture2D> RoundedTextures = new Dictionary<int, Texture2D>();
        private static readonly Dictionary<int, GUIStyle> RoundedStyles = new Dictionary<int, GUIStyle>();

        private static GUIStyle _windowStyle;
        private static GUIStyle _titleStyle;
        private static GUIStyle _labelStyle;
        private static GUIStyle _valueStyle;
        private static GUIStyle _centerStyle;
        private static GUIStyle _centerDimStyle;
        private static Texture2D _closeIcon;

        private static GUISkin _skin;
        private static bool _built;
        private static Color _background;
        private static Color _element;
        private static Color _accent;
        private static Color _text;
        private static Color _textDim;
        private static Color _border;
        private static Color _field;

        public static GUIStyle WindowStyle
        {
            get
            {
                if (_windowStyle != null) return _windowStyle;

                _windowStyle = new GUIStyle
                {
                    border = new RectOffset(0, 0, 0, 0),
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
                return _windowStyle;
            }
        }

        public static bool DrawFrame(Rect rect, string title)
        {
            EnsureStyles();

            Rect inner = new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f);
            DrawRounded(rect, WindowRadius, _border);
            DrawRounded(inner, WindowRadius - 1f, _background);

            Rect titleBar = new Rect(inner.x, inner.y, inner.width, TitleBarHeight);
            DrawRounded(new Rect(titleBar.x, titleBar.y, titleBar.width, TitleBarHeight + WindowRadius - 1f), WindowRadius - 1f, _element);
            DrawRect(new Rect(inner.x, titleBar.yMax, inner.width, WindowRadius), _background);
            DrawRect(new Rect(inner.x + 1f, titleBar.yMax, inner.width - 2f, 1f), Fade(_border, 0.6f));

            GUI.Label(new Rect(inner.x + 14f, titleBar.y, Mathf.Max(20f, inner.width - CloseSize - 36f), TitleBarHeight), title, _titleStyle);

            Rect close = new Rect(inner.xMax - 10f - CloseSize, titleBar.y + (TitleBarHeight - CloseSize) * 0.5f, CloseSize, CloseSize);
            bool hover = close.Contains(Event.current.mousePosition);
            if (hover) DrawRounded(close, CloseSize * 0.5f, Event.current.type == EventType.MouseDown ? ClosePressed : CloseHover);

            Color previous = GUI.color;
            GUI.color = hover ? Color.white : _text;
            GUI.DrawTexture(new Rect(close.x + 4f, close.y + 4f, CloseSize - 8f, CloseSize - 8f), _closeIcon, ScaleMode.ScaleToFit, true);
            GUI.color = previous;

            bool closed = GUI.Button(close, GUIContent.none, GUIStyle.none);
            GUI.DragWindow(new Rect(inner.x, inner.y, inner.width - CloseSize - 20f, TitleBarHeight));
            return closed;
        }

        public static Rect ContentRect(Rect rect)
        {
            float top = rect.y + 1f + TitleBarHeight + 8f;
            float height = Mathf.Max(0f, rect.yMax - 1f - ContentPadding - top);
            return new Rect(rect.x + 1f + ContentPadding, top, rect.width - 2f - ContentPadding * 2f, height);
        }

        public static bool Button(Rect rect, string text, bool primary = false)
        {
            EnsureStyles();

            Event current = Event.current;
            bool hover = rect.Contains(current.mousePosition);
            bool pressed = hover && current.type == EventType.MouseDown;
            Color background = primary
                ? (pressed ? Lighten(_accent, -0.15f) : (hover ? Lighten(_accent, 0.12f) : _accent))
                : (pressed ? Lighten(_element, -0.10f) : (hover ? Lighten(_element, 0.10f) : _element));

            DrawRounded(rect, ElementRadius, background);
            GUI.Label(new Rect(rect.x + 6f, rect.y, rect.width - 12f, rect.height), text, primary ? _centerStyle : _centerDimStyle);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        public static void Label(Rect rect, string text)
        {
            EnsureStyles();
            GUI.Label(rect, text, _labelStyle);
        }

        public static void ValueLabel(Rect rect, string text)
        {
            EnsureStyles();
            GUI.Label(rect, text, _valueStyle);
        }

        public static float Slider(Rect track, float value, float min, float max)
        {
            EnsureStyles();

            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event current = Event.current;
            bool hover = track.Contains(current.mousePosition);

            switch (current.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (hover && current.button == 0)
                    {
                        GUIUtility.hotControl = id;
                        value = ValueAt(track, current.mousePosition.x, min, max);
                        current.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        value = ValueAt(track, current.mousePosition.x, min, max);
                        current.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        current.Use();
                    }
                    break;
            }

            float barY = track.y + 5f;
            const float barHeight = 6f;
            DrawRounded(new Rect(track.x, barY, track.width, barHeight), 3f, _field);

            float ratio = max > min ? Mathf.Clamp01((value - min) / (max - min)) : 0f;
            float filled = track.width * ratio;
            if (filled > 1f) DrawRounded(new Rect(track.x, barY, filled, barHeight), 3f, _accent);

            float knobSize = hover ? 12f : 10f;
            float knobX = Mathf.Lerp(track.x, track.xMax, ratio);
            DrawRounded(new Rect(knobX - knobSize * 0.5f, track.center.y - knobSize * 0.5f, knobSize, knobSize), knobSize * 0.5f, hover ? Color.white : _text);
            return value;
        }

        public static void Divider(Rect rect)
        {
            EnsureStyles();
            DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), Fade(_border, 0.6f));
        }

        private static float ValueAt(Rect track, float mouseX, float min, float max)
        {
            float ratio = track.width > 0f ? Mathf.Clamp01((mouseX - track.x) / track.width) : 0f;
            return Mathf.Lerp(min, max, ratio);
        }

        private static void EnsureStyles()
        {
            Settings settings = ModContext.Settings;
            Color background = settings != null ? settings.Theme_Background : Settings.Theme_DefaultBackground;
            Color element = settings != null ? settings.Theme_Element : Settings.Theme_DefaultElement;
            Color accent = settings != null ? settings.Theme_Primary : Settings.Theme_DefaultPrimary;
            Color text = settings != null ? settings.Theme_Text : Settings.Theme_DefaultText;

            if (_built && _skin == GUI.skin &&
                SameColor(_background, background) &&
                SameColor(_element, element) &&
                SameColor(_accent, accent) &&
                SameColor(_text, text))
            {
                return;
            }

            background.a = 1f;
            element.a = 1f;
            accent.a = 1f;
            text.a = 1f;

            _background = background;
            _element = element;
            _accent = accent;
            _text = text;
            _textDim = Color.Lerp(text, background, 0.35f);
            _border = Lighten(element, 0.14f);
            _field = Lighten(background, -0.35f);
            _skin = GUI.skin;
            _built = true;

            int size = _skin != null && _skin.label != null && _skin.label.fontSize > 0 ? Mathf.Max(11, _skin.label.fontSize) : 12;
            Font font = _skin != null ? _skin.font : null;

            _titleStyle = TextStyle(font, size, FontStyle.Normal, TextAnchor.MiddleLeft, _text);
            _labelStyle = TextStyle(font, size, FontStyle.Normal, TextAnchor.MiddleLeft, _textDim);
            _valueStyle = TextStyle(font, size, FontStyle.Normal, TextAnchor.MiddleRight, _text);
            _centerStyle = TextStyle(font, size, FontStyle.Normal, TextAnchor.MiddleCenter, _text);
            _centerDimStyle = TextStyle(font, size, FontStyle.Normal, TextAnchor.MiddleCenter, _textDim);

            if (_closeIcon == null) _closeIcon = BuildCloseIcon(CloseIconResolution);
        }

        private static GUIStyle TextStyle(Font font, int size, FontStyle fontStyle, TextAnchor anchor, Color color)
        {
            GUIStyle style = new GUIStyle
            {
                font = font,
                fontSize = size,
                fontStyle = fontStyle,
                alignment = anchor,
                richText = false,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0)
            };

            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
            style.onNormal.textColor = color;
            style.onHover.textColor = color;
            style.onActive.textColor = color;
            style.onFocused.textColor = color;
            return style;
        }

        private static bool SameColor(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.0005f && Mathf.Abs(a.g - b.g) < 0.0005f &&
                   Mathf.Abs(a.b - b.b) < 0.0005f && Mathf.Abs(a.a - b.a) < 0.0005f;
        }

        private static Color Lighten(Color color, float amount)
        {
            Color result = amount >= 0f ? Color.Lerp(color, Color.white, amount) : Color.Lerp(color, Color.black, -amount);
            result.a = color.a;
            return result;
        }

        private static Color Fade(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }

        private static void DrawRect(Rect rect, Color color)
        {
            if (rect.width <= 0f || rect.height <= 0f || color.a <= 0f) return;
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void DrawRounded(Rect rect, float radius, Color color)
        {
            if (rect.width <= 0.5f || rect.height <= 0.5f || color.a <= 0f) return;

            int r = Mathf.Clamp(Mathf.RoundToInt(radius), 1, MaxRadius);
            if (rect.width < r * 2f + 1f || rect.height < r * 2f + 1f)
                r = Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(rect.width, rect.height) * 0.5f));

            Color previous = GUI.color;
            GUI.color = color;
            GUI.Box(rect, GUIContent.none, RoundedStyle(r));
            GUI.color = previous;
        }

        private static GUIStyle RoundedStyle(int radius)
        {
            GUIStyle style;
            if (RoundedStyles.TryGetValue(radius, out style) && style != null) return style;

            style = new GUIStyle { border = new RectOffset(radius, radius, radius, radius) };
            style.normal.background = RoundedTexture(radius);
            RoundedStyles[radius] = style;
            return style;
        }

        private static Texture2D RoundedTexture(int radius)
        {
            Texture2D texture;
            if (RoundedTextures.TryGetValue(radius, out texture) && texture != null) return texture;

            int size = radius * 2 + 2;
            texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.DontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float coverage = Coverage(x + 0.5f, y + 0.5f, size, radius);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            RoundedTextures[radius] = texture;
            return texture;
        }

        private static float Coverage(float x, float y, int size, int radius)
        {
            float cx = Mathf.Clamp(x, radius, size - radius);
            float cy = Mathf.Clamp(y, radius, size - radius);
            float dx = x - cx;
            float dy = y - cy;
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01(radius - distance + 0.5f);
        }

        private static Texture2D BuildCloseIcon(int size)
        {
            Vector2 start = new Vector2(size * 0.3f, size * 0.3f);
            Vector2 end = new Vector2(size * 0.7f, size * 0.7f);
            Vector2 otherStart = new Vector2(size * 0.7f, size * 0.3f);
            Vector2 otherEnd = new Vector2(size * 0.3f, size * 0.7f);
            float halfStroke = size * 0.055f;

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 point = new Vector2(x + 0.5f, y + 0.5f);
                    float distance = Mathf.Min(SegmentDistance(point, start, end), SegmentDistance(point, otherStart, otherEnd));
                    float coverage = Mathf.Clamp01(halfStroke + 0.5f - distance);
                    if (coverage <= 0f) continue;
                    pixels[(size - 1 - y) * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
                }
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.DontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static float SegmentDistance(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 segment = end - start;
            float lengthSquared = segment.sqrMagnitude;
            float t = lengthSquared <= 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared);
            return (point - (start + segment * t)).magnitude;
        }
    }
}
