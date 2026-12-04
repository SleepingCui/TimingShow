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

        private sealed class LogFileEntry
        {
            public string Path;
            public string FileName;
            public string Meta;
            public DateTime Modified;
        }

        private readonly List<LogFileEntry> _logFiles = new List<LogFileEntry>();
        private volatile List<LogFileEntry> _logScanResult;
        private volatile bool _logScanRunning;
        private volatile int _logScanGeneration;
        private float _logListRefreshTimer;
        private bool _logListOpen;
        private float _logListScroll;
        private int _logListHover = -1;
        private int _pendingLogRow = -1;
        private RectTransform _logListColumn;
        private RectTransform _logListRows;
        private TextMeshProUGUI _logListTitle;
        private TextMeshProUGUI[] _logListRowLabels;
        private TextMeshProUGUI[] _logListRowMetaLabels;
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

            _logContextMenuItems[0] = i18n.T("Btn_OpenLogFile");
            _logContextMenuItems[1] = i18n.T("LogGraph_OpenInAnalyzer");
            _logContextMenuItems[2] = i18n.T("Btn_DeleteLog");
            for (int i = 0; i < _logContextMenuItems.Length; i++) LogGraphFont.EnsureGlyphs(font, _logContextMenuItems[i]);

            _logContextMenu = CreateMenu("LogContextMenu", font, OnLogContextMenuItemSelected);
            _logContextMenu.gameObject.SetActive(false);

            columnGo.SetActive(false);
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

        private void ApplyLogListLayout(Vector2 size, float contentHeight)
        {
            if (_logListColumn == null) return;

            bool visible = LogListVisible;
            if (_panel != null) _panel.SetLogListState(_logListOpen, visible, SelectedLogIndex, _logListScroll);
            if (!visible)
            {
                if (_logListColumn.gameObject.activeSelf) _logListColumn.gameObject.SetActive(false);
                return;
            }

            if (!_logListColumn.gameObject.activeSelf) _logListColumn.gameObject.SetActive(true);

            Rect column = LogListRectCore(size.x, size.y, UiScale, true);
            _logListColumn.anchoredPosition = new Vector2(column.x, column.y);
            _logListColumn.sizeDelta = new Vector2(column.width, column.height);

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
            int first = Mathf.RoundToInt(_logListScroll);
            int selected = SelectedLogIndex;

            float nameFont = Mathf.Clamp(Mathf.Min(11.5f * UiScale, rowHeight * 0.42f), 8f, 18f);
            float metaFont = Mathf.Clamp(Mathf.Min(9f * UiScale, rowHeight * 0.30f), 7f, 16f);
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

                    PlaceLogListRow(label, i, rows, nameFont, rowHeight, 0f, 1f);
                    label.color = LogGraphTheme.TextFaint;
                    SetLogListText(label, i18n.T("LogGraph_LogListEmpty"));
                    continue;
                }

                int index = first + i;
                bool show = i < _logListRowsShown && index >= 0 && index < _logFiles.Count;
                if (label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
                if (meta != null && meta.gameObject.activeSelf != show) meta.gameObject.SetActive(show);
                if (!show) continue;

                LogFileEntry entry = _logFiles[index];
                PlaceLogListRow(label, i, rows, nameFont, rowHeight, 0f, 0.56f);
                label.color = index == selected ? LogGraphTheme.TextMain : LogGraphTheme.TextMuted;
                SetLogListText(label, entry.FileName);

                if (meta == null) continue;
                PlaceLogListRow(meta, i, rows, metaFont, rowHeight, 0.56f, 0.44f);
                meta.color = index == selected ? LogGraphTheme.TextMuted : LogGraphTheme.TextFaint;
                SetLogListText(meta, entry.Meta);
            }

            if (_logContextMenuOpen) PositionLogContextMenu();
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
            return _logFiles.Count > 0
                ? title + "  " + _logFiles.Count.ToString(CultureInfo.InvariantCulture)
                : title;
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
                        Modified = info.LastWriteTime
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
            _logFiles.Clear();
            if (scan != null) _logFiles.AddRange(scan);

            if (_logListHover >= _logFiles.Count) SetLogListHover(-1);
            Vector2 size = _windowRect != null ? _windowRect.sizeDelta : Vector2.zero;
            ApplyLogListLayout(size, ContentHeight(size.y));
        }

        private void ToggleLogListPanel()
        {
            if (_settingsUI != null && _settingsUI.IsOpen) ToggleSettingsPanel();

            CloseMenus();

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
            int hover = -1;
            if (LogListVisible && _windowRect != null)
            {
                Vector2 local;
                int row;
                if (ScreenToLocal(screenPosition, out local) &&
                    HitLogListRows(local, _windowRect.sizeDelta, out row))
                {
                    hover = row;
                }
            }

            SetLogListHover(hover);
        }

        private bool HitLogListRows(Vector2 local, Vector2 size, out int rowIndex)
        {
            rowIndex = -1;
            if (!LogListVisible || size.x <= 0f || size.y <= 0f) return false;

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

            for (int i = _logFiles.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_logFiles[i].Path, path, StringComparison.OrdinalIgnoreCase)) _logFiles.RemoveAt(i);
            }

            if (_windowRect != null) ApplyLogListLayout(_windowRect.sizeDelta, ContentHeight(_windowRect.sizeDelta.y));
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

            ResetRangeFilter();
            RefreshStats();
            UpdatePlayerButtonLabel();
            SyncRangeFilterVisible();
            SyncJudgeLegendVisible();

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
