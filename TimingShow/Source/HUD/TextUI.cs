using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace TimingShow.HUD
{
    public class TextUI : MonoBehaviour
    {
        public Canvas canvas;
        public RectTransform rootRect;
        public GameObject textObject;
        public TMP_Text text;
        public TMP_Text borderText;
        public GameObject borderObject;
        public Shadow shadow;

        private string _fontConfigKey;
        private TMP_FontAsset _customFontAsset;
        private string _customFontPath;
        private Material _shadowMaterial;
        private Material _borderFallbackMaterial;
        private bool _borderUsesFallback;

        private static FieldInfo _xPerfectBorderField;
        private static bool _xPerfectBorderFieldResolved;

        private void Awake()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10001;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            rootRect = gameObject.GetComponent<RectTransform>();
            textObject = new GameObject("TextComponent");
            textObject.transform.SetParent(transform, false);

            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0.5f, 0.5f);
            textRect.anchorMax = new Vector2(0.5f, 0.5f);
            textRect.pivot = new Vector2(0.5f, 0.5f);
            textRect.sizeDelta = new Vector2(1000f, 200f);

            text = textObject.AddComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            text.richText = true;
            text.font = TMP_Settings.defaultFontAsset;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;

            shadow = textObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(2f, -2f);
            shadow.enabled = false;
            ApplyTMPShadow();
            CreateBorderText();
        }

        private void CreateBorderText()
        {
            borderObject = new GameObject("XPerfectBorder");
            borderObject.transform.SetParent(transform, false);

            RectTransform borderRect = borderObject.AddComponent<RectTransform>();
            borderRect.anchorMin = new Vector2(0.5f, 0.5f);
            borderRect.anchorMax = new Vector2(0.5f, 0.5f);
            borderRect.pivot = new Vector2(0.5f, 0.5f);
            borderRect.sizeDelta = new Vector2(1000f, 200f);

            borderText = borderObject.AddComponent<TextMeshProUGUI>();
            borderText.raycastTarget = false;
            borderText.richText = true;
            borderText.font = text.font;
            borderText.color = Color.white;
            borderText.alignment = text.alignment;
            borderText.textWrappingMode = text.textWrappingMode;
            borderText.overflowMode = text.overflowMode;
            borderText.fontSize = text.fontSize;
            borderText.fontStyle = text.fontStyle;
            borderObject.transform.SetSiblingIndex(0);
            borderObject.SetActive(false);
        }

        public void SetText(string value)
        {
            if (text != null)
                text.text = value;
            if (borderText != null)
                borderText.text = value;
        }

        public void SetSize(int size)
        {
            if (text != null && text.fontSize != size)
                text.fontSize = size;
            if (borderText != null && borderText.fontSize != size)
                borderText.fontSize = size;
        }

        public void SetPosition(float x, float y)
        {
            if (textObject == null) return;

            Vector2 position = new Vector2(x * Screen.width, y * Screen.height);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchoredPosition = position;

            if (borderObject != null)
            {
                RectTransform borderRect = borderObject.GetComponent<RectTransform>();
                if (borderRect != null) borderRect.anchoredPosition = position;
            }
        }

        public void ApplyFont(bool useCustomFont, string fontPath)
        {
            if (text == null) return;

            string normalizedPath = string.IsNullOrWhiteSpace(fontPath) ? "" : Path.GetFullPath(fontPath);
            string configKey = useCustomFont ? "custom:" + normalizedPath : "game";
            if (configKey == _fontConfigKey) return;

            TMP_FontAsset fontAsset;
            if (useCustomFont)
            {
                if (_customFontPath != normalizedPath || _customFontAsset == null)
                {
                    _customFontPath = normalizedPath;
                    _customFontAsset = LoadCustomFont(normalizedPath);
                }
                fontAsset = _customFontAsset;
            }
            else
            {
                fontAsset = FindGameFont();
            }
            if (fontAsset == null) fontAsset = TMP_Settings.defaultFontAsset;
            if (fontAsset == null)
            {
                _fontConfigKey = configKey;
                return;
            }

            text.font = fontAsset;
            ApplyTMPShadow();
            if (borderText != null)
            {
                borderText.font = fontAsset;
                borderText.fontSize = text.fontSize;
                ApplyBorderMaterial();
                borderText.SetVerticesDirty();
                borderText.SetLayoutDirty();
            }
            text.SetVerticesDirty();
            text.SetLayoutDirty();
            _fontConfigKey = configKey;
        }

        private void ApplyTMPShadow()
        {
            if (text == null || text.fontSharedMaterial == null) return;

            if (_shadowMaterial != null)
                Object.Destroy(_shadowMaterial);

            _shadowMaterial = new Material(text.fontSharedMaterial);
            _shadowMaterial.name = "TimingShow_TMP_ShadowMaterial";
            if (_shadowMaterial.HasProperty(ShaderUtilities.ID_UnderlayColor))
            {
                _shadowMaterial.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                _shadowMaterial.SetColor(
                    ShaderUtilities.ID_UnderlayColor,
                    new Color(0f, 0f, 0f, 0.45f));
                _shadowMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.1f);
                _shadowMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.1f);
                _shadowMaterial.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.1f);
                _shadowMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.05f);
                text.fontMaterial = _shadowMaterial;
            }
        }

        private void ApplyBorderMaterial()
        {
            if (borderText == null || text == null || text.font == null) return;

            Material nativeMaterial = FindNativeXPerfectBorderMaterial(text.font);
            if (nativeMaterial != null)
            {
                borderText.fontSharedMaterial = nativeMaterial;
                _borderUsesFallback = false;
                return;
            }

            Material source = text.fontSharedMaterial != null ? text.fontSharedMaterial : text.fontMaterial;
            if (source == null) return;

            if (_borderFallbackMaterial != null)
                Object.Destroy(_borderFallbackMaterial);

            _borderFallbackMaterial = new Material(source);
            _borderFallbackMaterial.name = "TimingShow_TMP_XPerfectBorderMaterial";
            if (_borderFallbackMaterial.HasProperty("_OutlineWidth"))
            {
                _borderFallbackMaterial.EnableKeyword("OUTLINE_ON");
                _borderFallbackMaterial.SetFloat("_OutlineWidth", 0.2f);
                _borderFallbackMaterial.SetColor("_OutlineColor", Color.white);
                _borderFallbackMaterial.SetFloat("_OutlineSoftness", 0f);
            }

            borderText.fontSharedMaterial = _borderFallbackMaterial;
            _borderUsesFallback = true;
        }

        private static Material FindNativeXPerfectBorderMaterial(TMP_FontAsset font)
        {
            FieldInfo field = XPerfectBorderField;
            if (field == null) return null;

            try
            {
                scrHitTextMesh[] hitTexts = Resources.FindObjectsOfTypeAll<scrHitTextMesh>();
                if (hitTexts == null) return null;

                for (int i = 0; i < hitTexts.Length; i++)
                {
                    if (hitTexts[i] == null) continue;

                    object value = field.GetValue(hitTexts[i]);
                    TMP_Text border = value as TMP_Text;
                    if (border == null)
                    {
                        Component component = value as Component;
                        if (component != null) border = component.GetComponent<TMP_Text>();
                    }
                    if (border == null)
                    {
                        GameObject go = value as GameObject;
                        if (go != null) border = go.GetComponent<TMP_Text>();
                    }

                    if (border != null && border.font == font)
                    {
                        Material material = border.fontMaterial;
                        if (material != null) return material;
                        if (border.fontSharedMaterial != null) return border.fontSharedMaterial;
                    }
                }
            }
            catch (System.Exception e)
            {
                ModLog.UnityLog("Failed to find XPerfect border material: " + e.Message);
            }

            return null;
        }

        private static FieldInfo XPerfectBorderField
        {
            get
            {
                if (_xPerfectBorderFieldResolved) return _xPerfectBorderField;

                _xPerfectBorderFieldResolved = true;
                try
                {
                    _xPerfectBorderField = typeof(scrHitTextMesh).GetField(
                        "xPerfectBorder",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                }
                catch (System.Exception e)
                {
                    ModLog.UnityLog("Failed to find XPerfect border field: " + e.Message);
                }

                return _xPerfectBorderField;
            }
        }

        internal static TMP_FontAsset FindGameFont()
        {
            try
            {
                scrHitTextMesh[] hitTexts = Resources.FindObjectsOfTypeAll<scrHitTextMesh>();
                for (int i = 0; i < hitTexts.Length; i++)
                {
                    if (hitTexts[i] != null && hitTexts[i].text != null && hitTexts[i].text.font != null)
                        return hitTexts[i].text.font;
                }
            }
            catch (System.Exception e)
            {
                ModLog.UnityLog("Failed to find game HUD font: " + e.Message);
            }

            return TMP_Settings.defaultFontAsset;
        }

        private static TMP_FontAsset LoadCustomFont(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                ModLog.UnityLog("HUD font file does not exist: " + path);
                return null;
            }

            string extension = Path.GetExtension(path);
            if (!string.Equals(extension, ".ttf", System.StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".otf", System.StringComparison.OrdinalIgnoreCase))
            {
                ModLog.UnityLog("Unsupported HUD font file: " + path);
                return null;
            }

            try
            {
                Font sourceFont = new Font();
                MethodInfo loadFromPath = typeof(Font).GetMethod(
                    "Internal_CreateFontFromPath",
                    BindingFlags.Static | BindingFlags.NonPublic);
                if (loadFromPath == null)
                {
                    ModLog.UnityLog("Unity does not expose font loading from path");
                    return null;
                }

                loadFromPath.Invoke(null, new object[] { sourceFont, path });
                TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(sourceFont);
                if (fontAsset != null)
                {
                    fontAsset.name = "TimingShow_CustomFont_" + Path.GetFileNameWithoutExtension(path);
                    Object.DontDestroyOnLoad(fontAsset);
                }
                return fontAsset;
            }
            catch (System.Exception e)
            {
                ModLog.UnityLog("Failed to load HUD font: " + e.Message);
                return null;
            }
        }

        public void SetAlignment(int align)
        {
            if (text == null) return;
            switch (align)
            {
                case 0: text.alignment = TextAlignmentOptions.MidlineLeft; break;
                case 1: text.alignment = TextAlignmentOptions.Center; break;
                case 2: text.alignment = TextAlignmentOptions.MidlineRight; break;
                default: text.alignment = TextAlignmentOptions.Center; break;
            }
            if (borderText != null)
                borderText.alignment = text.alignment;
        }

        public void SetBold(bool bold)
        {
            FontStyles style = bold ? FontStyles.Bold : FontStyles.Normal;
            if (text != null)
                text.fontStyle = style;
            if (borderText != null)
                borderText.fontStyle = style;
        }

        public void SetXPerfectBorder(bool active, Color color, string content)
        {
            if (borderObject == null || borderText == null) return;

            if (borderObject.activeSelf != active)
                borderObject.SetActive(active);
            if (!active) return;

            if (!string.IsNullOrEmpty(content))
                borderText.text = content;
            borderText.color = color;
            if (_borderUsesFallback && _borderFallbackMaterial != null && _borderFallbackMaterial.HasProperty("_OutlineColor"))
            {
                _borderFallbackMaterial.SetColor("_OutlineColor", color);
            }
            borderText.ForceMeshUpdate();
        }
    }
}
