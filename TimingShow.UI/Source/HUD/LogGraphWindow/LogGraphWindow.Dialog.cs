using System;
using System.Diagnostics;
using System.IO;
using TMPro;
using TimingShow.Bridge;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TimingShow.HUD.LogGraphWindow
{
    public partial class LogGraphWindow
    {
        private RectTransform _dialogRoot;
        private LogGraphDialogPanel _dialogPanel;
        private TextMeshProUGUI _dialogTitleText;
        private TextMeshProUGUI _dialogMessageText;
        private LogPillButton _dialogOkButton;
        private LogPillButton _dialogCancelButton;
        private Action _dialogAction;
        private bool _dialogOpen;

        private static float DialogWidth { get { return 420f * UiScale; } }
        private static float DialogHeight { get { return 180f * UiScale; } }
        private static float DialogTitleHeight { get { return 26f * UiScale; } }
        private static float DialogPadding { get { return 12f * UiScale; } }

        private void CreateDialog(TMP_FontAsset font)
        {
            GameObject rootGo = new GameObject("Dialog", typeof(RectTransform));
            rootGo.transform.SetParent(_windowRect, false);
            _dialogRoot = rootGo.GetComponent<RectTransform>();
            _dialogRoot.anchorMin = Vector2.zero;
            _dialogRoot.anchorMax = Vector2.one;
            _dialogRoot.pivot = Vector2.zero;
            _dialogRoot.offsetMin = Vector2.zero;
            _dialogRoot.offsetMax = Vector2.zero;

            GameObject blockerGo = new GameObject("Blocker", typeof(RectTransform), typeof(Image));
            blockerGo.transform.SetParent(_dialogRoot, false);
            Stretch(blockerGo.GetComponent<RectTransform>());
            Image blocker = blockerGo.GetComponent<Image>();
            blocker.color = new Color(0f, 0f, 0f, 0.55f);
            blocker.raycastTarget = true;
            blockerGo.AddComponent<LogGraphDialogBlocker>().Initialize(HideDialog);

            GameObject panelGo = new GameObject("Panel", typeof(RectTransform));
            panelGo.transform.SetParent(_dialogRoot, false);
            RectTransform panelRect = panelGo.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            _dialogPanel = panelGo.AddComponent<LogGraphDialogPanel>();

            _dialogTitleText = CreateDialogText(panelGo.transform, "Title", font, LogGraphTheme.TextMain, TextAlignmentOptions.MidlineLeft);
            _dialogMessageText = CreateDialogText(panelGo.transform, "Message", font, LogGraphTheme.TextMuted, TextAlignmentOptions.TopLeft);
            _dialogMessageText.textWrappingMode = TextWrappingModes.Normal;

            GameObject okGo = new GameObject("OkButton", typeof(RectTransform));
            okGo.transform.SetParent(panelGo.transform, false);
            _dialogOkButton = okGo.AddComponent<LogPillButton>();
            _dialogOkButton.Initialize(font, OnDialogConfirmClick);
            _dialogOkButton.SetLabel(i18n.T("LogGraph_DialogOk"));
            LogGraphFont.EnsureGlyphs(font, i18n.T("LogGraph_DialogOk"));

            GameObject cancelGo = new GameObject("CancelButton", typeof(RectTransform));
            cancelGo.transform.SetParent(panelGo.transform, false);
            _dialogCancelButton = cancelGo.AddComponent<LogPillButton>();
            _dialogCancelButton.Initialize(font, HideDialog);
            _dialogCancelButton.SetLabel(i18n.T("Btn_Cancel"));
            LogGraphFont.EnsureGlyphs(font, i18n.T("Btn_Cancel"));
            cancelGo.SetActive(false);

            _dialogRoot.gameObject.SetActive(false);
        }

        private static TextMeshProUGUI CreateDialogText(Transform parent, string name, TMP_FontAsset font, Color color, TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.text = "";
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            if (font != null) text.font = font;
            return text;
        }

        private void ApplyDialogFont(TMP_FontAsset font)
        {
            ApplyTextFont(_dialogTitleText, font);
            ApplyTextFont(_dialogMessageText, font);
            if (_dialogOkButton != null) _dialogOkButton.SetFont(font);
            if (_dialogCancelButton != null) _dialogCancelButton.SetFont(font);
        }

        private static void Stretch(RectTransform rect)
        {
            if (rect == null) return;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void ShowDialog(string title, string message)
        {
            if (_dialogRoot == null) return;

            CloseMenus();
            _dialogAction = null;
            _dialogOpen = true;
            SetDialogText(_dialogTitleText, title);
            SetDialogText(_dialogMessageText, message);

            string okLabel = i18n.T("LogGraph_DialogOk");
            if (_dialogOkButton != null)
            {
                _dialogOkButton.SetLabel(okLabel);
                LogGraphFont.EnsureGlyphs(_graphFont, okLabel);
            }

            if (_dialogCancelButton != null) _dialogCancelButton.gameObject.SetActive(false);

            _dialogRoot.gameObject.SetActive(true);
            _dialogRoot.SetAsLastSibling();
            ApplyDialogLayout(_windowRect != null ? _windowRect.sizeDelta : Vector2.zero);
        }

        private void ShowConfirm(string title, string message, string confirmLabel, Action onConfirm)
        {
            ShowDialog(title, message);
            if (!_dialogOpen) return;

            _dialogAction = onConfirm;
            if (_dialogOkButton != null)
            {
                _dialogOkButton.SetLabel(confirmLabel);
                LogGraphFont.EnsureGlyphs(_graphFont, confirmLabel);
            }

            if (_dialogCancelButton != null)
            {
                _dialogCancelButton.gameObject.SetActive(true);
                LogGraphFont.EnsureGlyphs(_graphFont, i18n.T("Btn_Cancel"));
            }

            ApplyDialogLayout(_windowRect != null ? _windowRect.sizeDelta : Vector2.zero);
        }

        private void OnDialogConfirmClick()
        {
            Action action = _dialogAction;
            HideDialog();
            if (action != null) action();
        }

        private void HideDialog()
        {
            if (!_dialogOpen) return;
            _dialogOpen = false;
            _dialogAction = null;
            if (_dialogRoot != null) _dialogRoot.gameObject.SetActive(false);
        }

        private static void SetDialogText(TextMeshProUGUI text, string value)
        {
            if (text == null) return;
            string content = value ?? "";
            if (text.text != content) text.text = content;
            if (text.font != null) LogGraphFont.EnsureGlyphs(text.font, content);
        }

        private void ApplyDialogLayout(Vector2 size)
        {
            if (_dialogRoot == null || _dialogPanel == null) return;

            float width = Mathf.Min(DialogWidth, Mathf.Max(1f, size.x - DialogPadding * 2f));
            float height = Mathf.Min(DialogHeight, Mathf.Max(1f, size.y - DialogPadding * 2f));
            _dialogPanel.rectTransform.sizeDelta = new Vector2(width, height);
            _dialogPanel.SetTitleHeight(DialogTitleHeight);

            float pad = DialogPadding;
            float titleHeight = DialogTitleHeight;
            float buttonHeight = 24f * UiScale;
            float okWidth = 76f * UiScale;

            if (_dialogTitleText != null)
            {
                _dialogTitleText.fontSize = Mathf.Clamp(12f * UiScale, 9f, 30f);
                RectTransform rect = _dialogTitleText.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(pad, 0f);
                rect.sizeDelta = new Vector2(-pad * 2f, titleHeight);
            }

            if (_dialogMessageText != null)
            {
                _dialogMessageText.fontSize = Mathf.Clamp(11f * UiScale, 9f, 26f);
                RectTransform rect = _dialogMessageText.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(0f, 1f);
                rect.offsetMin = new Vector2(pad, pad + buttonHeight + 8f * UiScale);
                rect.offsetMax = new Vector2(-pad, -(titleHeight + 8f * UiScale));
            }

            if (_dialogOkButton != null)
            {
                RectTransform rect = _dialogOkButton.rectTransform;
                rect.anchorMin = new Vector2(1f, 0f);
                rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(1f, 0f);
                rect.anchoredPosition = new Vector2(-pad, pad);
                rect.sizeDelta = new Vector2(okWidth, buttonHeight);
                _dialogOkButton.SetFontSize(Mathf.Clamp(11f * UiScale, 8f, 30f));
            }

            if (_dialogCancelButton != null && _dialogCancelButton.gameObject.activeSelf)
            {
                RectTransform rect = _dialogCancelButton.rectTransform;
                rect.anchorMin = new Vector2(1f, 0f);
                rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(1f, 0f);
                rect.anchoredPosition = new Vector2(-(pad + okWidth + 8f * UiScale), pad);
                rect.sizeDelta = new Vector2(okWidth, buttonHeight);
                _dialogCancelButton.SetFontSize(Mathf.Clamp(11f * UiScale, 8f, 30f));
            }
        }

        private void OpenAnalyzer()
        {
            if (_dialogOpen) return;
            OpenAnalyzerForPath(_data != null ? _data.FilePath : null);
        }

        private void OpenAnalyzerForPath(string filePath)
        {
            CloseMenus();

            var settings = ModContext.Settings;
            if (settings == null || !settings.AnalyzerBridgeEnabled)
            {
                ShowDialog(i18n.T("LogGraph_AnalyzerDialogTitle"), i18n.T("LogGraph_AnalyzerDisabled"));
                return;
            }

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                ShowDialog(i18n.T("LogGraph_AnalyzerDialogTitle"),
                    string.Format(i18n.T("LogGraph_LogListOpenFailed"), filePath ?? ""));
                return;
            }

            try
            {
                string url = LogAnalyzerBridge.CreateUrl(filePath, settings.AnalyzerBridgePort, settings.AnalyzerBridgeTimeoutSec);
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
            catch (Exception e)
            {
                ModContext.Logger.Error("Failed to open log analyzer: " + e.Message);
                ShowDialog(i18n.T("LogGraph_AnalyzerDialogTitle"), string.Format(i18n.T("LogGraph_AnalyzerFailed"), e.Message));
            }
        }

        internal class LogGraphDialogBlocker : MonoBehaviour, IPointerClickHandler
        {
            private Action _onClick;

            internal void Initialize(Action onClick)
            {
                _onClick = onClick;
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (_onClick != null) _onClick();
            }
        }

        internal class LogGraphDialogPanel : MaskableGraphic
        {
            private float _titleHeight;

            protected override void Awake()
            {
                base.Awake();

                color = Color.white;
                raycastTarget = true;
                useLegacyMeshGeneration = false;
            }

            internal void SetTitleHeight(float height)
            {
                if (Mathf.Approximately(_titleHeight, height)) return;

                _titleHeight = height;
                SetVerticesDirty();
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();

                Rect rect = rectTransform.rect;
                float corner = Mathf.Min(LogRoundedRect.PanelRadius * UiScale, Mathf.Min(rect.width, rect.height) * 0.5f);
                int segments = LogRoundedRect.SegmentsFor(corner);
                LogRoundedRect.DrawFilled(vh, rect, corner, LogGraphTheme.PanelTop, LogGraphTheme.PanelBottom, segments, 0f);
                LogRoundedRect.DrawBorder(vh, rect, corner, Mathf.Max(1f, Mathf.Round(UiScale)), LogGraphTheme.Border, segments);

                if (_titleHeight > 0f && rect.height > _titleHeight)
                {
                    float y = rect.yMax - _titleHeight;
                    AddQuad(vh, new Rect(rect.xMin, y - 0.5f, rect.width, 1f), LogGraphTheme.Separator);
                }
            }

            private static void AddQuad(VertexHelper vh, Rect rect, Color color)
            {
                int start = vh.currentVertCount;
                vh.AddVert(new Vector3(rect.xMin, rect.yMin), color, Vector2.zero);
                vh.AddVert(new Vector3(rect.xMin, rect.yMax), color, Vector2.zero);
                vh.AddVert(new Vector3(rect.xMax, rect.yMax), color, Vector2.zero);
                vh.AddVert(new Vector3(rect.xMax, rect.yMin), color, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start + 2, start + 3, start);
            }
        }
    }
}
