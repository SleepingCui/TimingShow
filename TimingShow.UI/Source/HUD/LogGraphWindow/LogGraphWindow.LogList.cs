using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TimingShow.Logging;
using TimingShow.Options;

namespace TimingShow.HUD.LogGraphWindow
{
    public partial class LogGraphWindow
    {
        private const float LogListRefreshInterval = 4f;
        private const int LogListMaxEntries = 300;
        private const float LogListTooltipDelay = 0.6f;
        private const float LogListTooltipPadding = 7f;
        private const float LogListTooltipMaxWidth = 380f;

        private enum LogSortMode
        {
            ModifiedDescending,
            ModifiedAscending,
            NameAscending,
            NameDescending,
            SizeDescending,
            SizeAscending
        }

        private sealed class LogFileEntry
        {
            public string Path;
            public string FileName;
            public string Meta;
            public DateTime Modified;
            public long Size;
        }

        private static readonly LogSortMode[] LogSortOrder =
        {
            LogSortMode.ModifiedDescending, LogSortMode.ModifiedAscending,
            LogSortMode.NameAscending, LogSortMode.NameDescending,
            LogSortMode.SizeDescending, LogSortMode.SizeAscending
        };

        private static readonly string[] LogSortKeys =
        {
            "LogGraph_LogSortNewest", "LogGraph_LogSortOldest",
            "LogGraph_LogSortNameAsc", "LogGraph_LogSortNameDesc",
            "LogGraph_LogSortSizeDesc", "LogGraph_LogSortSizeAsc"
        };

        private readonly List<LogFileEntry> _logFiles = new List<LogFileEntry>();
        private readonly List<LogFileEntry> _logScanEntries = new List<LogFileEntry>();
        private volatile List<LogFileEntry> _logScanResult;
        private volatile bool _logScanRunning;
        private volatile int _logScanGeneration;
        private float _logListRefreshTimer;
        private bool _logListOpen;
        private float _logListScroll;
        private const float LogListScrollbarHitWidthBase = 12f;
        private bool _logListScrollbarHovered;
        private bool _logListScrollbarDragging;
        private float _logListScrollbarGrabOffset;
        private int _logListHover = -1;
        private int _pendingLogRow = -1;
        private RectTransform _logListColumn;
        private RectTransform _logListRows;
        private LogListScrollbar _logListScrollbar;
        private TextMeshProUGUI _logListTitle;
        private TextMeshProUGUI[] _logListRowLabels;
        private TextMeshProUGUI[] _logListRowMetaLabels;
        private LogRangeField _logSearchField;
        private string _logSearch = "";
        private float _logSearchFontSize = -1f;
        private LogSortMode _logSort = LogSortMode.ModifiedDescending;
        private LogChartMenu _logSortMenu;
        private readonly string[] _logSortMenuItems = new string[6];
        private bool _logSortMenuOpen;
        private RectTransform _logTooltip;
        private TextMeshProUGUI _logTooltipText;
        private float _logTooltipTimer;
        private int _logTooltipRow = -1;
        private bool _logTooltipVisible;
        private LogChartMenu _logContextMenu;
        private readonly string[] _logContextMenuItems = new string[3];
        private bool _logContextMenuOpen;
        private int _logContextIndex = -1;
        private Vector2 _logContextAnchor;
        private int _logListRowsShown;
        private volatile TimingLogData _pendingLogLoad;
        private volatile string _pendingLogError;
        private volatile int _logLoadGeneration;
        private bool _logLoading;

        private bool LogListVisible => _logListOpen && !(_settingsUI != null && _settingsUI.IsOpen);

        private bool HasLogSearch => !string.IsNullOrWhiteSpace(_logSearch);

        private int SelectedLogIndex
        {
            get
            {
                if (_data == null || string.IsNullOrEmpty(_data.FilePath)) return -1;

                for (int i = 0; i < _logFiles.Count; i++)
                {
                    if (string.Equals(_logFiles[i].Path, _data.FilePath, StringComparison.OrdinalIgnoreCase)) return i;
                }

                return -1;
            }
        }

        private void CreateLogList(TMP_FontAsset font)
        {
            GameObject columnGo = new GameObject("LogListColumn", typeof(RectTransform));
            columnGo.transform.SetParent(_windowRect, false);
            _logListColumn = (RectTransform)columnGo.transform;
            _logListColumn.anchorMin = Vector2.zero;
            _logListColumn.anchorMax = Vector2.zero;
            _logListColumn.pivot = Vector2.zero;

            GameObject rowsGo = new GameObject("LogListRows", typeof(RectTransform), typeof(RectMask2D));
            rowsGo.transform.SetParent(_logListColumn, false);
            _logListRows = (RectTransform)rowsGo.transform;
            _logListRows.anchorMin = Vector2.zero;
            _logListRows.anchorMax = Vector2.zero;
            _logListRows.pivot = Vector2.zero;

            _logListTitle = CreateLogListText(_logListColumn, "LogListTitle", font, TextAlignmentOptions.MidlineLeft);
            _logListTitle.color = LogGraphTheme.TextMain;
            _logListTitle.text = i18n.T("LogGraph_LogListTitle");
            _logSearchField = CreateLogSearchField(font);

            _logListRowLabels = new TextMeshProUGUI[LogListMaxRows];
            _logListRowMetaLabels = new TextMeshProUGUI[LogListMaxRows];
            for (int i = 0; i < _logListRowLabels.Length; i++)
            {
                _logListRowLabels[i] = CreateLogListText(_logListRows, "LogListRow" + i, font, TextAlignmentOptions.MidlineLeft);
                _logListRowLabels[i].gameObject.SetActive(false);

                _logListRowMetaLabels[i] = CreateLogListText(_logListRows, "LogListRowMeta" + i, font, TextAlignmentOptions.MidlineLeft);
                _logListRowMetaLabels[i].color = LogGraphTheme.TextFaint;
                _logListRowMetaLabels[i].gameObject.SetActive(false);
            }

            GameObject scrollbarGo = new GameObject("LogListScrollbar", typeof(RectTransform));
            scrollbarGo.transform.SetParent(_logListColumn, false);
            _logListScrollbar = scrollbarGo.AddComponent<LogListScrollbar>();
            RectTransform scrollbarRect = _logListScrollbar.rectTransform;
            scrollbarRect.anchorMin = Vector2.zero;
            scrollbarRect.anchorMax = Vector2.zero;
            scrollbarRect.pivot = Vector2.zero;
            scrollbarGo.SetActive(false);

            _logContextMenuItems[0] = i18n.T("Btn_OpenLogFile");
            _logContextMenuItems[1] = i18n.T("LogGraph_OpenInAnalyzer");
            _logContextMenuItems[2] = i18n.T("Btn_DeleteLog");
            for (int i = 0; i < _logContextMenuItems.Length; i++) LogGraphFont.EnsureGlyphs(font, _logContextMenuItems[i]);

            _logContextMenu = CreateMenu("LogContextMenu", font, OnLogContextMenuItemSelected);
            _logContextMenu.gameObject.SetActive(false);

            for (int i = 0; i < _logSortMenuItems.Length; i++)
            {
                _logSortMenuItems[i] = i18n.T(LogSortKeys[i]);
                LogGraphFont.EnsureGlyphs(font, _logSortMenuItems[i]);
            }

            _logSortMenu = CreateMenu("LogSortMenu", font, OnLogSortMenuItemSelected);
            _logSortMenu.gameObject.SetActive(false);

            CreateLogTooltip(font);

            columnGo.SetActive(false);
        }

        private void ApplyLogListFont(TMP_FontAsset font)
        {
            ApplyTextFont(_logListTitle, font);
            if (_logListRowLabels != null) for (int i = 0; i < _logListRowLabels.Length; i++) ApplyTextFont(_logListRowLabels[i], font);
            if (_logListRowMetaLabels != null) for (int i = 0; i < _logListRowMetaLabels.Length; i++) ApplyTextFont(_logListRowMetaLabels[i], font);
            if (_logSearchField != null) _logSearchField.SetFont(font);
            if (_logSortMenu != null) _logSortMenu.SetFont(font);
            if (_logContextMenu != null) _logContextMenu.SetFont(font);
            ApplyTextFont(_logTooltipText, font);
        }

        private static TextMeshProUGUI CreateLogListText(Transform parent, string name, TMP_FontAsset font,
            TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
            text.font = font != null ? font : TMP_Settings.defaultFontAsset;
            text.text = "";
            text.color = LogGraphTheme.TextMuted;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }

        private LogRangeField CreateLogSearchField(TMP_FontAsset font)
        {
            GameObject go = new GameObject("LogListSearch", typeof(RectTransform));
            go.transform.SetParent(_logListColumn, false);

            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;

            LogRangeField field = go.AddComponent<LogRangeField>();
            field.InitializeText(font, 11f, i18n.T("LogGraph_LogListSearchHint"), OnLogSearchChanged, null);
            return field;
        }

        private void CreateLogTooltip(TMP_FontAsset font)
        {
            GameObject go = new GameObject("LogListTooltip", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_windowRect, false);
            _logTooltip = (RectTransform)go.transform;
            _logTooltip.anchorMin = Vector2.zero;
            _logTooltip.anchorMax = Vector2.zero;
            _logTooltip.pivot = Vector2.zero;

            Image background = go.GetComponent<Image>();
            background.color = LogGraphTheme.Panel;
            background.raycastTarget = false;

            _logTooltipText = CreateLogListText(_logTooltip, "Text", font, TextAlignmentOptions.TopLeft);
            _logTooltipText.color = LogGraphTheme.TextMain;
            _logTooltipText.textWrappingMode = TextWrappingModes.Normal;
            _logTooltipText.overflowMode = TextOverflowModes.Overflow;

            RectTransform textRect = _logTooltipText.rectTransform;
            textRect.anchorMin = new Vector2(0f, 1f);
            textRect.anchorMax = new Vector2(0f, 1f);
            textRect.pivot = new Vector2(0f, 1f);
            textRect.anchoredPosition = Vector2.zero;

            go.SetActive(false);
        }

        private void ApplyLogListLayout(Vector2 size, float contentHeight)
        {
            if (_logListColumn == null) return;

            bool visible = LogListVisible;
            if (_panel != null) _panel.SetLogListState(_logListOpen, visible, SelectedLogIndex, _logListScroll);
            if (!visible)
            {
                CancelLogListScrollbarInteraction();
                if (_logSearchField != null && _logSearchField.IsEditing) _logSearchField.EndEdit();
                if (_logListColumn.gameObject.activeSelf) _logListColumn.gameObject.SetActive(false);
                return;
            }

            if (!_logListColumn.gameObject.activeSelf) _logListColumn.gameObject.SetActive(true);

            Rect column = LogListRectCore(size.x, size.y, UiScale, true);
            _logListColumn.anchoredPosition = new Vector2(column.x, column.y);
            _logListColumn.sizeDelta = new Vector2(column.width, column.height);

            Rect toolbar = LogListToolbarRectCore(size.x, size.y, UiScale, true);
            Rect searchRect, sortRect, importRect;
            LogListToolbarRectsCore(toolbar, UiScale, out searchRect, out sortRect, out importRect);

            if (_logSearchField != null)
            {
                RectTransform search = _logSearchField.rectTransform;
                search.anchoredPosition = new Vector2(searchRect.x - column.x, searchRect.y - column.y);
                search.sizeDelta = new Vector2(searchRect.width, searchRect.height);

                float searchFont = Mathf.Clamp(Mathf.Min(11f * UiScale, searchRect.height * 0.48f), 8f, 16f);
                if (!Mathf.Approximately(searchFont, _logSearchFontSize))
                {
                    _logSearchFontSize = searchFont;
                    _logSearchField.SetFontSize(searchFont);
                }
            }

            float pad = LogListPadding;
            float rowHeight = Mathf.Max(1f, LogListRowHeight);

            if (_logListTitle != null)
            {
                RectTransform rect = _logListTitle.rectTransform;
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(pad, -pad);
                rect.sizeDelta = new Vector2(Mathf.Max(1f, column.width - pad * 2f), LogListTitleHeight);

                float titleFont = Mathf.Clamp(Mathf.Min(12f * UiScale, LogListTitleHeight / TextLineRatio), 8f, 20f);
                if (!Mathf.Approximately(_logListTitle.fontSize, titleFont)) _logListTitle.fontSize = titleFont;
                SetLogListText(_logListTitle, BuildLogListTitle());
            }

            Rect rows = LogListRowsRectCore(size.x, size.y, UiScale, true);
            if (_logListRows != null)
            {
                _logListRows.anchoredPosition = new Vector2(rows.x - column.x, rows.y - column.y);
                _logListRows.sizeDelta = new Vector2(rows.width, rows.height);
            }

            _logListRowsShown = Mathf.Clamp(Mathf.FloorToInt(rows.height / rowHeight), 0, LogListMaxRows);
            float maxScroll = Mathf.Max(0f, _logFiles.Count - _logListRowsShown);
            _logListScroll = Mathf.Clamp(_logListScroll, 0f, maxScroll);
            ApplyLogListScrollbarLayout(column, rows, maxScroll);
            Rect rowContentRect = rows;
            if (maxScroll > 0f && _logListRowsShown > 0)
                rowContentRect.width = Mathf.Max(1f, rows.width - LogListScrollbarHitWidth());
            int first = Mathf.RoundToInt(_logListScroll);
            int selected = SelectedLogIndex;

            float nameFont = Mathf.Clamp(Mathf.Min(11.5f * UiScale, rowHeight * 0.42f), 8f, 18f);
            float metaFont = Mathf.Clamp(Mathf.Min(9f * UiScale, rowHeight * 0.30f), 7f, 16f);
            string emptyLabel = i18n.T(HasLogSearch ? "LogGraph_LogListNoMatch" : "LogGraph_LogListEmpty");
            for (int i = 0; i < _logListRowLabels.Length; i++)
            {
                TextMeshProUGUI label = _logListRowLabels[i];
                TextMeshProUGUI meta = _logListRowMetaLabels != null ? _logListRowMetaLabels[i] : null;
                if (label == null) continue;

                if (_logFiles.Count == 0)
                {
                    bool showEmpty = i == 0;
                    if (label.gameObject.activeSelf != showEmpty) label.gameObject.SetActive(showEmpty);
                    if (meta != null && meta.gameObject.activeSelf) meta.gameObject.SetActive(false);
                    if (!showEmpty) continue;

                    PlaceLogListRow(label, i, rowContentRect, nameFont, rowHeight, 0f, 1f);
                    label.color = LogGraphTheme.TextFaint;
                    SetLogListText(label, emptyLabel);
                    continue;
                }

                int index = first + i;
                bool show = i < _logListRowsShown && index >= 0 && index < _logFiles.Count;
                if (label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
                if (meta != null && meta.gameObject.activeSelf != show) meta.gameObject.SetActive(show);
                if (!show) continue;

                LogFileEntry entry = _logFiles[index];
                PlaceLogListRow(label, i, rowContentRect, nameFont, rowHeight, 0f, 0.56f);
                label.color = index == selected ? LogGraphTheme.TextMain : LogGraphTheme.TextMuted;
                SetLogListText(label, entry.FileName);

                if (meta == null) continue;
                PlaceLogListRow(meta, i, rowContentRect, metaFont, rowHeight, 0.56f, 0.44f);
                meta.color = index == selected ? LogGraphTheme.TextMuted : LogGraphTheme.TextFaint;
                SetLogListText(meta, entry.Meta);
            }

            if (_logContextMenuOpen) PositionLogContextMenu();
            if (_logSortMenuOpen) PositionLogSortMenu();
        }

        private void PlaceLogListRow(TextMeshProUGUI label, int row, Rect rows, float fontSize, float rowHeight,
            float topFraction, float heightFraction)
        {
            RectTransform rect = label.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(0f, -row * rowHeight - rowHeight * topFraction);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, rows.width), Mathf.Max(1f, rowHeight * heightFraction));

            if (!Mathf.Approximately(label.fontSize, fontSize)) label.fontSize = fontSize;
        }

        private string BuildLogListTitle()
        {
            if (_logLoading) return i18n.T("LogGraph_LogListLoading");

            string title = i18n.T("LogGraph_LogListTitle");
            if (_logFiles.Count == 0) return title;

            string count = _logFiles.Count.ToString(CultureInfo.InvariantCulture);
            if (_logFiles.Count != _logScanEntries.Count)
                count += "/" + _logScanEntries.Count.ToString(CultureInfo.InvariantCulture);

            return title + "  " + count;
        }

        private static void SetLogListText(TextMeshProUGUI text, string value)
        {
            if (text == null) return;

            value = value ?? "";
            if (text.text == value) return;

            text.text = value;
            LogGraphFont.EnsureGlyphs(text.font, value);
        }

        private void TickLogList()
        {
            if (_logSearchField != null) _logSearchField.Tick();
            TickLogTooltip();

            if (_logListOpen)
            {
                _logListRefreshTimer += Time.unscaledDeltaTime;
                if (_logListRefreshTimer >= LogListRefreshInterval)
                {
                    _logListRefreshTimer = 0f;
                    if (!_logContextMenuOpen) StartLogScan();
                }
            }

            List<LogFileEntry> scan = _logScanResult;
            if (scan != null)
            {
                _logScanResult = null;
                ApplyLogScan(scan);
            }

            TimingLogData loaded = _pendingLogLoad;
            if (loaded != null)
            {
                _pendingLogLoad = null;
                _logLoading = false;
                ReloadLogData(loaded);
                return;
            }

            string error = _pendingLogError;
            if (error == null) return;

            _pendingLogError = null;
            _logLoading = false;
            Vector2 size = _windowRect != null ? _windowRect.sizeDelta : Vector2.zero;
            ApplyLogListLayout(size, ContentHeight(size.y));
            ShowDialog(i18n.T("LogGraph_LogListTitle"),
                string.Format(CultureInfo.InvariantCulture, i18n.T("LogGraph_LogListFailed"), error));
        }

        private void StartLogScan()
        {
            if (_logScanRunning) return;

            string directory = OptionLogList.GetLogDirectory();
            if (string.IsNullOrEmpty(directory)) return;

            int generation = ++_logScanGeneration;
            _logScanRunning = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<LogFileEntry> result = ScanLogDirectory(directory);
                if (generation == _logScanGeneration) _logScanResult = result;
                _logScanRunning = false;
            });
        }

        private static List<LogFileEntry> ScanLogDirectory(string directory)
        {
            List<LogFileEntry> entries = new List<LogFileEntry>();
            try
            {
                if (!Directory.Exists(directory)) return entries;

                string[] files = Directory.GetFiles(directory);
                for (int i = 0; i < files.Length; i++)
                {
                    string path = files[i];
                    if (!TimingLogReader.IsSupportedLogFile(path)) continue;
                    if (TimingLogger.IsFileBeingWritten(path)) continue;

                    FileInfo info = new FileInfo(path);
                    if (!info.Exists) continue;

                    entries.Add(new LogFileEntry
                    {
                        Path = info.FullName,
                        FileName = info.Name,
                        Meta = info.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                            + " · " + OptionLogList.FormatFileSize(info.Length),
                        Modified = info.LastWriteTime,
                        Size = info.Length
                    });
                }
            }
            catch (Exception e)
            {
                ModLog.UnityLog("Failed to scan log directory: " + e.Message);
                return entries;
            }

            entries.Sort((a, b) => b.Modified.CompareTo(a.Modified));
            if (entries.Count > LogListMaxEntries) entries.RemoveRange(LogListMaxEntries, entries.Count - LogListMaxEntries);
            return entries;
        }

        private void ApplyLogScan(List<LogFileEntry> scan)
        {
            CloseLogContextMenu();
            CloseLogSortMenu();
            _logScanEntries.Clear();
            if (scan != null) _logScanEntries.AddRange(scan);

            RebuildLogView();
        }

        private void RebuildLogView()
        {
            string query = _logSearch != null ? _logSearch.Trim() : "";
            _logFiles.Clear();
            for (int i = 0; i < _logScanEntries.Count; i++)
            {
                LogFileEntry entry = _logScanEntries[i];
                if (query.Length > 0 && entry.FileName.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                _logFiles.Add(entry);
            }

            SortLogView();
            if (_logListHover >= _logFiles.Count) SetLogListHover(-1);
            RelayoutLogList();
        }

        private void SortLogView()
        {
            switch (_logSort)
            {
                case LogSortMode.ModifiedAscending:
                    _logFiles.Sort((a, b) => a.Modified.CompareTo(b.Modified));
                    break;
                case LogSortMode.NameAscending:
                    _logFiles.Sort((a, b) => string.Compare(a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase));
                    break;
                case LogSortMode.NameDescending:
                    _logFiles.Sort((a, b) => string.Compare(b.FileName, a.FileName, StringComparison.OrdinalIgnoreCase));
                    break;
                case LogSortMode.SizeDescending:
                    _logFiles.Sort((a, b) => b.Size.CompareTo(a.Size));
                    break;
                case LogSortMode.SizeAscending:
                    _logFiles.Sort((a, b) => a.Size.CompareTo(b.Size));
                    break;
                default:
                    _logFiles.Sort((a, b) => b.Modified.CompareTo(a.Modified));
                    break;
            }
        }

        private void OnLogSearchChanged(string value)
        {
            string next = value ?? "";
            if (string.Equals(_logSearch, next, StringComparison.Ordinal)) return;

            _logSearch = next;
            _logListScroll = 0f;
            HideLogTooltip();
            RebuildLogView();
        }

        private void RelayoutLogList()
        {
            if (_windowRect == null) return;

            Vector2 size = _windowRect.sizeDelta;
            ApplyLogListLayout(size, ContentHeight(size.y));
        }

        private void ToggleLogSortMenu()
        {
            if (_logSortMenuOpen)
            {
                CloseLogSortMenu();
                return;
            }

            if (_logSortMenu == null) return;

            CloseMenus();
            HideLogTooltip();
            _logSortMenuOpen = true;
            _logSortMenu.SetItems(_logSortMenuItems, (int)_logSort);
            PositionLogSortMenu();
            _logSortMenu.transform.SetAsLastSibling();
            _logSortMenu.gameObject.SetActive(true);
            if (_panel != null) _panel.SetLogSortOpen(true);
        }

        private void PositionLogSortMenu()
        {
            if (!_logSortMenuOpen || _logSortMenu == null || _windowRect == null) return;

            Vector2 size = _windowRect.sizeDelta;
            Rect toolbar = LogListToolbarRectCore(size.x, size.y, UiScale, true);
            Rect searchRect, sortRect, importRect;
            LogListToolbarRectsCore(toolbar, UiScale, out searchRect, out sortRect, out importRect);

            float padding = LogListPadding;
            float width = Mathf.Clamp(170f * UiScale, 120f, Mathf.Max(120f, size.x - padding * 2f));
            _logSortMenu.SetLayout(width, 21f * UiScale, 3f * UiScale);

            float height = _logSortMenu.MenuHeight;
            float x = Mathf.Clamp(sortRect.xMax - width, padding, Mathf.Max(padding, size.x - width - padding));
            float y = Mathf.Clamp(sortRect.yMin - height - padding, padding,
                Mathf.Max(padding, size.y - HeaderHeight - padding - height));

            RectTransform rect = _logSortMenu.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private void CloseLogSortMenu()
        {
            if (!_logSortMenuOpen) return;

            _logSortMenuOpen = false;
            if (_logSortMenu != null) _logSortMenu.gameObject.SetActive(false);
            if (_panel != null) _panel.SetLogSortOpen(false);
        }

        private bool IsPointerInsideLogSortMenu(Vector2 screenPosition)
        {
            return _logSortMenuOpen && _logSortMenu != null
                && RectTransformUtility.RectangleContainsScreenPoint(_logSortMenu.rectTransform, screenPosition, null);
        }

        private void OnLogSortMenuItemSelected(int itemIndex)
        {
            CloseLogSortMenu();
            if (itemIndex < 0 || itemIndex >= LogSortOrder.Length) return;

            LogSortMode mode = LogSortOrder[itemIndex];
            if (_logSort == mode) return;

            _logSort = mode;
            _logListScroll = 0f;
            HideLogTooltip();
            RebuildLogView();
        }

        private void ImportLogFromList()
        {
            ImportLogFile();
            StartLogScan();
        }

        private void TickLogTooltip()
        {
            if (!LogListVisible || _logSortMenuOpen || _logContextMenuOpen || _dragging || _resizing
                || _logListScrollbarDragging)
            {
                HideLogTooltip();
                return;
            }

            int row = _logListHover;
            if (row < 0 || row != _logTooltipRow)
            {
                HideLogTooltip();
                _logTooltipRow = row;
                return;
            }

            if (_logTooltipVisible) return;

            _logTooltipTimer += Time.unscaledDeltaTime;
            if (_logTooltipTimer < LogListTooltipDelay) return;

            ShowLogTooltip(row);
        }

        private void ShowLogTooltip(int index)
        {
            if (_logTooltip == null || _logTooltipText == null || _windowRect == null) return;
            if (index < 0 || index >= _logFiles.Count) return;

            LogFileEntry entry = _logFiles[index];
            string content = entry.FileName + "\n" + entry.Meta;
            Vector2 size = _windowRect.sizeDelta;
            float padding = LogListTooltipPadding * UiScale;
            float maxWidth = Mathf.Clamp(size.x * 0.6f, 120f * UiScale, LogListTooltipMaxWidth * UiScale);

            _logTooltipText.fontSize = Mathf.Clamp(10.5f * UiScale, 9f, 18f);
            _logTooltipText.text = content;
            LogGraphFont.EnsureGlyphs(_logTooltipText.font, content);

            RectTransform textRect = _logTooltipText.rectTransform;
            textRect.sizeDelta = new Vector2(maxWidth * 2f, 1f);
            _logTooltipText.ForceMeshUpdate();
            float width = Mathf.Clamp(_logTooltipText.preferredWidth + padding * 2f, 48f * UiScale, maxWidth);
            textRect.sizeDelta = new Vector2(width - padding * 2f, 1f);
            _logTooltipText.ForceMeshUpdate();
            float height = _logTooltipText.preferredHeight + padding * 2f;
            textRect.sizeDelta = new Vector2(width - padding * 2f, height - padding * 2f);

            Vector2 mouse;
            if (!ScreenToLocal(Input.mousePosition, out mouse)) mouse = new Vector2(size.x * 0.5f, size.y * 0.5f);
            float x = Mathf.Clamp(mouse.x + 14f * UiScale, 2f, Mathf.Max(2f, size.x - width - 2f));
            float y = Mathf.Clamp(mouse.y - height - 12f * UiScale, 2f, Mathf.Max(2f, size.y - height - 2f));

            _logTooltip.anchoredPosition = new Vector2(x, y);
            _logTooltip.sizeDelta = new Vector2(width, height);
            _logTooltip.SetAsLastSibling();
            _logTooltip.gameObject.SetActive(true);
            _logTooltipVisible = true;
            _logTooltipTimer = 0f;
        }

        private void HideLogTooltip()
        {
            _logTooltipTimer = 0f;
            _logTooltipRow = -1;
            if (!_logTooltipVisible) return;

            _logTooltipVisible = false;
            if (_logTooltip != null) _logTooltip.gameObject.SetActive(false);
        }

        private void ToggleLogListPanel()
        {
            if (_settingsUI != null && _settingsUI.IsOpen) ToggleSettingsPanel();

            CloseMenus();
            HideLogTooltip();

            _logListOpen = !_logListOpen;
            _logListRefreshTimer = 0f;
            _pendingLogRow = -1;
            if (_logListOpen)
            {
                _logListScroll = 0f;
                StartLogScan();
            }
            else
            {
                SetLogListHover(-1);
            }

            if (_windowRect != null) ApplyLayout(_windowRect.sizeDelta, _windowRect.anchoredPosition);
            Trace(_logListOpen ? "log list opened" : "log list closed");
        }

        private void SetLogListHover(int index)
        {
            if (_logListHover == index) return;

            _logListHover = index;
            if (_panel != null) _panel.SetLogListHover(index);
        }

        private void RefreshLogListHover(Vector2 screenPosition)
        {
            if (_logListScrollbarDragging)
            {
                SetLogListHover(-1);
                return;
            }

            int hover = -1;
            bool overScrollbar = false;
            if (LogListVisible && _windowRect != null)
            {
                Vector2 local;
                if (ScreenToLocal(screenPosition, out local))
                {
                    Vector2 size = _windowRect.sizeDelta;
                    overScrollbar = HitLogListScrollbar(local, size);
                    int row;
                    if (!overScrollbar && HitLogListRows(local, size, out row)) hover = row;
                }
            }

            if (_logListScrollbarHovered != overScrollbar)
            {
                _logListScrollbarHovered = overScrollbar;
                RefreshLogListScrollbarInteraction();
            }

            SetLogListHover(hover);
        }

        private bool HitLogListRows(Vector2 local, Vector2 size, out int rowIndex)
        {
            rowIndex = -1;
            if (!LogListVisible || size.x <= 0f || size.y <= 0f) return false;
            if (HitLogListScrollbar(local, size)) return false;

            Rect rows = LogListRowsRectCore(size.x, size.y, UiScale, true);
            if (local.x < rows.xMin || local.x > rows.xMax || local.y < rows.yMin || local.y > rows.yMax) return false;

            float rowHeight = Mathf.Max(1f, LogListRowHeight);
            int row = Mathf.FloorToInt((rows.yMax - local.y) / rowHeight);
            if (row < 0 || row >= _logListRowsShown) return false;

            int index = Mathf.RoundToInt(_logListScroll) + row;
            if (index < 0 || index >= _logFiles.Count) return false;

            rowIndex = index;
            return true;
        }

        private float LogListScrollbarHitWidth()
        {
            return LogListScrollbarHitWidthBase * UiScale;
        }

        private Rect LogListScrollbarHitRect(Rect rows)
        {
            float width = Mathf.Min(LogListScrollbarHitWidth(), rows.width);
            return new Rect(rows.xMax - width, rows.y, width, rows.height);
        }

        private bool HitLogListScrollbar(Vector2 local, Vector2 size)
        {
            if (!LogListVisible || _logListScrollbar == null || size.x <= 0f || size.y <= 0f) return false;
            if (_logListRowsShown <= 0 || _logFiles.Count <= _logListRowsShown) return false;

            Rect rows = LogListRowsRectCore(size.x, size.y, UiScale, true);
            return LogListScrollbarHitRect(rows).Contains(local);
        }

        private void ApplyLogListScrollbarLayout(Rect column, Rect rows, float maxScroll)
        {
            if (_logListScrollbar == null) return;

            bool scrollable = maxScroll > 0f && _logListRowsShown > 0;
            if (_logListScrollbar.gameObject.activeSelf != scrollable)
                _logListScrollbar.gameObject.SetActive(scrollable);
            if (!scrollable)
            {
                CancelLogListScrollbarInteraction();
                return;
            }

            Rect hit = LogListScrollbarHitRect(rows);
            float scale = Mathf.Max(0.01f, UiScale);
            float trackWidth = LogListScrollbar.TrackWidthBase * scale;
            RectTransform rect = _logListScrollbar.rectTransform;
            rect.anchoredPosition = new Vector2(hit.center.x - trackWidth * 0.5f - column.x, rows.y - column.y);
            rect.sizeDelta = new Vector2(trackWidth, rows.height);

            float viewport = Mathf.Clamp01(_logListRowsShown / (float)_logFiles.Count);
            float normalized = maxScroll > 0f ? Mathf.Clamp01(_logListScroll / maxScroll) : 0f;
            _logListScrollbar.SetLayout(scale, viewport, normalized);
            RefreshLogListScrollbarInteraction();
        }

        private void RefreshLogListScrollbarInteraction()
        {
            if (_logListScrollbar == null) return;
            _logListScrollbar.SetInteraction(_logListScrollbarHovered || _logListScrollbarDragging,
                _logListScrollbarDragging);
        }

        private void CancelLogListScrollbarInteraction()
        {
            _logListScrollbarDragging = false;
            _logListScrollbarHovered = false;
            _logListScrollbarGrabOffset = 0f;
            RefreshLogListScrollbarInteraction();
        }

        private void EndLogListScrollbarDrag()
        {
            if (!_logListScrollbarDragging) return;
            _logListScrollbarDragging = false;
            _logListScrollbarGrabOffset = 0f;
            RefreshLogListScrollbarInteraction();
        }

        private void BeginLogListScrollbarDrag(Vector2 local, Vector2 size)
        {
            if (_logListScrollbar == null || _windowRect == null) return;

            float maxScroll = Mathf.Max(0f, _logFiles.Count - _logListRowsShown);
            if (maxScroll <= 0f) return;

            Rect rows = LogListRowsRectCore(size.x, size.y, UiScale, true);
            Rect hit = LogListScrollbarHitRect(rows);
            float scale = Mathf.Max(0.01f, UiScale);
            float viewport = Mathf.Clamp01(_logListRowsShown / (float)_logFiles.Count);
            float normalized = Mathf.Clamp01(_logListScroll / maxScroll);
            Rect thumb = LogListScrollbar.ThumbRect(hit, viewport, normalized, scale);

            _logListScrollbarDragging = true;
            _logListScrollbarHovered = true;
            if (local.y < thumb.yMin || local.y > thumb.yMax)
            {
                float grab = thumb.height * 0.5f;
                float bottom = Mathf.Clamp(local.y - grab, hit.yMin, hit.yMax - thumb.height);
                float travel = Mathf.Max(0f, hit.height - thumb.height);
                float progress = travel > 0f ? (hit.yMax - thumb.height - bottom) / travel : 0f;
                _logListScroll = Mathf.Clamp(progress * maxScroll, 0f, maxScroll);
                _logListScrollbarGrabOffset = grab;
            }
            else
            {
                _logListScrollbarGrabOffset = Mathf.Clamp(local.y - thumb.yMin, 0f, thumb.height);
            }

            _pendingLogRow = -1;
            HideLogTooltip();
            ApplyLogListLayout(size, ContentHeight(size.y));
        }

        private void UpdateLogListScrollbarDrag(Vector2 screen)
        {
            if (!_logListScrollbarDragging || _windowRect == null) return;

            Vector2 local;
            if (!ScreenToLocal(screen, out local)) return;

            Vector2 size = _windowRect.sizeDelta;
            float maxScroll = Mathf.Max(0f, _logFiles.Count - _logListRowsShown);
            if (maxScroll <= 0f)
            {
                EndLogListScrollbarDrag();
                return;
            }

            Rect rows = LogListRowsRectCore(size.x, size.y, UiScale, true);
            Rect hit = LogListScrollbarHitRect(rows);
            float scale = Mathf.Max(0.01f, UiScale);
            float viewport = Mathf.Clamp01(_logListRowsShown / (float)_logFiles.Count);
            float thumbHeight = LogListScrollbar.ThumbHeight(hit.height, viewport, scale);
            float bottom = Mathf.Clamp(local.y - _logListScrollbarGrabOffset, hit.yMin, hit.yMax - thumbHeight);
            float travel = Mathf.Max(0f, hit.height - thumbHeight);
            if (travel <= 0f) return;

            float progress = (hit.yMax - thumbHeight - bottom) / travel;
            float next = Mathf.Clamp(progress * maxScroll, 0f, maxScroll);
            if (Mathf.Approximately(next, _logListScroll)) return;

            _logListScroll = next;
            HideLogTooltip();
            ApplyLogListLayout(size, ContentHeight(size.y));
        }

        private bool TryScrollLogList(Vector2 screenPosition, float wheel)
        {
            if (!LogListVisible || Mathf.Approximately(wheel, 0f) || _windowRect == null) return false;
            if (_logContextMenuOpen) return true;

            Vector2 local;
            if (!ScreenToLocal(screenPosition, out local)) return false;

            Vector2 size = _windowRect.sizeDelta;
            Rect column = LogListRectCore(size.x, size.y, UiScale, true);
            if (local.x < column.xMin || local.x > column.xMax || local.y < column.yMin || local.y > column.yMax) return false;

            int rows = Mathf.Max(1, _logListRowsShown);
            float maxScroll = Mathf.Max(0f, _logFiles.Count - rows);
            float next = Mathf.Clamp(Mathf.Round(_logListScroll - wheel * 3f), 0f, maxScroll);
            if (Mathf.Approximately(next, _logListScroll)) return true;

            _logListScroll = next;
            HideLogTooltip();
            ApplyLogListLayout(size, ContentHeight(size.y));
            return true;
        }

        private void BeginLoadLog(int index)
        {
            if (index < 0 || index >= _logFiles.Count) return;
            BeginLoadLogPath(_logFiles[index].Path);
        }

        private void BeginLoadLogPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (_data != null && string.Equals(path, _data.FilePath, StringComparison.OrdinalIgnoreCase)) return;

            _logLoading = true;
            _pendingLogError = null;
            int generation = ++_logLoadGeneration;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                TimingLogData data;
                string error;
                bool ok = TimingLogReader.TryRead(path, out data, out error);
                if (generation != _logLoadGeneration) return;

                if (ok && data != null) _pendingLogLoad = data;
                else _pendingLogError = string.IsNullOrEmpty(error) ? path : error;
            });

            Vector2 size = _windowRect != null ? _windowRect.sizeDelta : Vector2.zero;
            ApplyLogListLayout(size, ContentHeight(size.y));
        }

        private void OpenLogContextMenu(int index, Vector2 local)
        {
            if (_logContextMenu == null || index < 0 || index >= _logFiles.Count) return;

            CloseMenus();
            _logContextIndex = index;
            _logContextAnchor = local;
            _logContextMenuOpen = true;
            _logContextMenu.SetItems(_logContextMenuItems, -1);
            PositionLogContextMenu();
            _logContextMenu.transform.SetAsLastSibling();
            _logContextMenu.gameObject.SetActive(true);
            Trace("log context menu opened for " + _logFiles[index].FileName);
        }

        private void PositionLogContextMenu()
        {
            if (!_logContextMenuOpen || _logContextMenu == null || _windowRect == null) return;

            Vector2 size = _windowRect.sizeDelta;
            float padding = LogListPadding;
            float width = Mathf.Clamp(190f * UiScale, 120f, Mathf.Max(120f, size.x - padding * 2f));
            _logContextMenu.SetLayout(width, 22f * UiScale, 3f * UiScale);
            float height = _logContextMenu.MenuHeight;
            float x = Mathf.Clamp(_logContextAnchor.x, padding, Mathf.Max(padding, size.x - width - padding));
            float y = Mathf.Clamp(_logContextAnchor.y - height, padding,
                Mathf.Max(padding, size.y - HeaderHeight - padding - height));

            RectTransform rect = _logContextMenu.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private void CloseLogContextMenu()
        {
            if (!_logContextMenuOpen) return;

            _logContextMenuOpen = false;
            _logContextIndex = -1;
            if (_logContextMenu != null) _logContextMenu.gameObject.SetActive(false);
        }

        private void OnLogContextMenuItemSelected(int itemIndex)
        {
            int index = _logContextIndex;
            CloseLogContextMenu();
            if (index < 0 || index >= _logFiles.Count) return;

            LogFileEntry entry = _logFiles[index];
            if (itemIndex == 0)
            {
                OpenLogFileFromList(entry.Path);
                return;
            }

            if (itemIndex == 1)
            {
                OpenAnalyzerForPath(entry.Path);
                return;
            }

            if (itemIndex == 2) ConfirmDeleteLog(entry);
        }

        private void OpenLogFileFromList(string path)
        {
            if (!File.Exists(path))
            {
                ShowDialog(i18n.T("LogGraph_LogListTitle"),
                    string.Format(CultureInfo.InvariantCulture, i18n.T("LogGraph_LogListOpenFailed"), path));
                return;
            }

            OptionLogList.OpenLogFile(path);
        }

        private void ConfirmDeleteLog(LogFileEntry entry)
        {
            ShowConfirm(i18n.T("LogGraph_LogListDeleteTitle"),
                string.Format(CultureInfo.InvariantCulture, i18n.T("LogGraph_LogListDeleteConfirm"), entry.FileName),
                i18n.T("Btn_DeleteLog"),
                () => DeleteLogFile(entry.Path));
        }

        private void DeleteLogFile(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e)
            {
                ModContext.Logger.Error("Failed to delete log file " + path + ": " + e.Message);
                ShowDialog(i18n.T("LogGraph_LogListDeleteTitle"),
                    string.Format(CultureInfo.InvariantCulture, i18n.T("LogGraph_LogListDeleteFailed"), e.Message));
                return;
            }

            for (int i = _logScanEntries.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_logScanEntries[i].Path, path, StringComparison.OrdinalIgnoreCase)) _logScanEntries.RemoveAt(i);
            }

            RebuildLogView();
            StartLogScan();
            Trace("log deleted: " + path);
        }

        private void ReloadLogData(TimingLogData data)
        {
            if (data == null) return;

            _data = data;
            _statsComputed = false;
            _xaccData = null;
            _playerCount = data.PlayerCount > 0 ? Mathf.Min(data.PlayerCount, 4) : 1;
            ClearChartCaches();

            if (_drawer != null) _drawer.LoadLog(data);

            _baseTitle = BuildTitle(data);
            if (_titleText != null)
            {
                _titleText.text = _baseTitle;
                LogGraphFont.EnsureGlyphs(_titleText.font, _baseTitle);
            }

            _baseFileTitle = BuildFileTitle(data);
            if (_fileText != null)
            {
                _fileText.text = _baseFileTitle;
                _fileText.gameObject.SetActive(!string.IsNullOrEmpty(_baseFileTitle));
            }

            if (_metaText != null)
            {
                string meta = BuildMetaTitle(data);
                _metaText.text = meta;
                _metaText.gameObject.SetActive(!string.IsNullOrEmpty(meta));
                LogGraphFont.EnsureGlyphs(_metaText.font, meta);
            }

            ResetScatterSearch();
            RefreshStats();
            UpdatePlayerButtonLabel();
            SyncScatterSearchVisible();

            if (_windowRect != null)
            {
                ApplyLayout(_windowRect.sizeDelta, _windowRect.anchoredPosition);
                RefreshButtonHover(Input.mousePosition);
            }

            _pendingTextRefresh = true;
            Trace("log loaded: " + data.FilePath);
        }
    }
}
