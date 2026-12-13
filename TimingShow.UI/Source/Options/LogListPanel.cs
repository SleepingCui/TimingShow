using System;
using UnityEngine;
using TimingShow.Logging;

namespace TimingShow.Options
{
    internal static class LogListPanel
    {
        public static void Draw()
        {
            OptionLogList.Prepare();
            OptionLogList.EnsureLogScan();

            OptionLogList.ShowLogList = NewUIWidgets.FoldHeader(i18n.T("Label_LogList"), "log_list", OptionLogList.ShowLogList);
            if (!OptionLogList.ShowLogList) return;

            string logDir;
            try { logDir = OptionLogList.GetLogDirectory(); }
            catch { logDir = string.Empty; }

            var entries = OptionLogList.VisibleEntries;
            long totalBytes = 0;
            for (int i = 0; i < entries.Count; i++) totalBytes += entries[i].Length;

            Rect toolbar = NewUIWidgets.Row(26f);
            if (NewUIWidgets.ButtonAt(new Rect(toolbar.x, toolbar.y, 70f, toolbar.height), i18n.T("Btn_RefreshLogs")))
                OptionLogList.RefreshLogs();

            Rect sortRect = new Rect(toolbar.x + 74f, toolbar.y, 120f, toolbar.height);
            if (NewUIWidgets.ButtonAt(sortRect, OptionLogList.GetSortButtonText()))
                OptionLogList.CycleSort();

            Rect openRect = new Rect(sortRect.xMax + 8f, toolbar.y, 126f, toolbar.height);
            if (NewUIWidgets.ButtonAt(openRect, i18n.T("Btn_OpenLogs"))) OptionLogList.OpenLogDirectory(logDir);

            string summary = string.Format(i18n.T("LogSummary"), entries.Count, OptionLogList.FormatFileSize(totalBytes));
            GUI.Label(new Rect(openRect.xMax + 10f, toolbar.y, Mathf.Max(10f, toolbar.xMax - openRect.xMax - 10f), toolbar.height), summary, NewUISkin.ValueStyle);

            Rect searchRow = NewUIWidgets.Row(28f);
            string query = OptionLogList.SearchQuery ?? string.Empty;
            float clearWidth = string.IsNullOrEmpty(query) ? 0f : 30f;
            Rect searchRect = new Rect(searchRow.x + 6f, searchRow.y + 2f, Mathf.Max(80f, searchRow.width - 12f - clearWidth), searchRow.height - 4f);
            string newQuery = NewUIWidgets.SearchField(searchRect, query, i18n.T("Label_SearchLogs"));
            if (!string.Equals(newQuery, query, StringComparison.Ordinal))
                OptionLogList.SearchQuery = newQuery;

            if (!string.IsNullOrEmpty(OptionLogList.SearchQuery) && NewUIWidgets.ButtonAt(new Rect(searchRect.xMax + 2f, searchRow.y + 2f, 26f, searchRow.height - 4f), "×"))
                OptionLogList.SearchQuery = string.Empty;

            bool autoClean = ModContext.Settings.LogAutoClean;

            Rect retentionRow = NewUIWidgets.Row(26f);
            float keepX = retentionRow.x + 8f;
            string keepPrefix = i18n.T("Label_KeepLogsPrefix");
            float keepPrefixWidth = OptionLogList.MeasureWidth(keepPrefix, NewUISkin.LabelStyle);
            GUI.Label(new Rect(keepX, retentionRow.y, keepPrefixWidth, retentionRow.height), keepPrefix, autoClean ? NewUISkin.LabelStyle : NewUISkin.DimLabelStyle);
            keepX += keepPrefixWidth + 4f;

            string newKeepText = NewUIWidgets.TextField(new Rect(keepX, retentionRow.y + 3f, 56f, retentionRow.height - 6f), OptionLogList.KeepFirstText);
            if (NewUIWidgets.IsNumberDraft(newKeepText, true))
                OptionLogList.ApplyKeepFirstText(newKeepText);
            keepX += 60f;

            string keepSuffix = i18n.T("Label_KeepLogsSuffix");
            GUI.Label(new Rect(keepX, retentionRow.y, Mathf.Max(10f, retentionRow.xMax - keepX), retentionRow.height), keepSuffix, autoClean ? NewUISkin.MutedLabelStyle : NewUISkin.DimLabelStyle);

            float switchX = retentionRow.xMax - NewUIWidgets.SwitchWidth - 2f;
            Rect switchRect = new Rect(switchX, retentionRow.y + (retentionRow.height - NewUIWidgets.SwitchHeight) * 0.5f, NewUIWidgets.SwitchWidth, NewUIWidgets.SwitchHeight);
            string cleanLabel = i18n.T("Toggle_LogAutoClean");
            float cleanLabelWidth = Mathf.Min(retentionRow.width * 0.35f, OptionLogList.MeasureWidth(cleanLabel, NewUISkin.LabelStyle));
            Rect cleanLabelRect = new Rect(switchX - cleanLabelWidth - 10f, retentionRow.y, cleanLabelWidth, retentionRow.height);
            GUI.Label(cleanLabelRect, cleanLabel, autoClean ? NewUISkin.LabelStyle : NewUISkin.DimLabelStyle);
            bool switchHover = switchRect.Contains(Event.current.mousePosition) || cleanLabelRect.Contains(Event.current.mousePosition);
            NewUIWidgets.DrawSwitch(switchRect, autoClean, switchHover);

            bool switchClicked = GUI.Button(switchRect, GUIContent.none, GUIStyle.none);
            bool cleanLabelClicked = GUI.Button(cleanLabelRect, GUIContent.none, GUIStyle.none);
            if (switchClicked || cleanLabelClicked) OptionLogList.ApplyAutoClean(!autoClean);

            OptionLogList.DrawLogGraphPendingOverlay();

            Rect listRect = GUILayoutUtility.GetRect(0f, OptionLogList.LogListHeight, GUILayout.ExpandWidth(true));
            GUILayout.Space(NewUIWidgets.RowGap);
            NewUISkin.DrawRounded(listRect, NewUISkin.ElementRadius, NewUISkin.Field);

            OptionLogList.LogRowHeight = NewUIWidgets.RowHeight + 2f;
            Rect viewport = new Rect(listRect.x + 4f, listRect.y + 4f, listRect.width - 8f, listRect.height - 8f);

            if (entries.Count == 0)
            {
                GUI.Label(new Rect(viewport.x + 4f, viewport.y + 2f, viewport.width - 8f, 26f), i18n.T(OptionLogList.LogEntryCount > 0 ? "Label_NoMatchingLogs" : "Label_NoLogs"), NewUISkin.MutedLabelStyle);
                return;
            }

            OptionLogList.DrawVirtualList(viewport, DrawRow);
        }

        private static void DrawRow(OptionLogList.LogListEntry entry, Rect row)
        {
            Event current = Event.current;
            if (current != null && row.Contains(current.mousePosition))
                NewUISkin.DrawRounded(new Rect(row.x + 1f, row.y + 1f, row.width - 2f, row.height - 2f), 5f, NewUISkin.Fade(NewUISkin.Accent, 0.18f));

            float x = row.x + 8f;
            float innerWidth = Mathf.Max(1f, row.xMax - 6f - x);
            float labelHeight = Mathf.Max(1f, row.height - 4f);
            float labelY = row.y + 2f;
            float buttonY = row.y + 3f;
            float buttonHeight = Mathf.Max(1f, row.height - 6f);

            const float sizeWidth = 74f;
            const float timeWidth = 130f;
            const float buttonGap = 4f;

            bool analyzerEnabled = ModContext.Settings.AnalyzerBridgeEnabled;
            string analyzeLabel = i18n.T("Btn_AnalyzeLog");
            string graphLabel = i18n.T("Btn_ViewLogGraph");
            string openFileLabel = i18n.T("Btn_OpenLogFile");

            bool deletePending = OptionLogList.IsDeletePending(entry.FullPath);
            bool deleteArmed = OptionLogList.IsDeleteArmed(entry.FullPath);
            string deleteLabel = deletePending ? i18n.T("Btn_DeletingLog") : i18n.T("Btn_DeleteLog");

            float analyzeWidth = MeasureLogRowButton(analyzeLabel);
            float graphWidth = MeasureLogRowButton(graphLabel);
            float openFileWidth = MeasureLogRowButton(openFileLabel);
            float deleteWidth = MeasureLogRowButton(deleteLabel);

            int buttonCount = analyzerEnabled ? 4 : 3;
            float buttonsWidth = graphWidth + openFileWidth + deleteWidth + (analyzerEnabled ? analyzeWidth : 0f) + buttonGap * (buttonCount - 1);
            float nameWidth = Mathf.Max(60f, innerWidth - sizeWidth - timeWidth - buttonsWidth - 8f);

            GUI.Label(new Rect(x, labelY, nameWidth, labelHeight), OptionLogList.TruncateToWidth(entry.FileName, NewUISkin.LabelStyle, nameWidth), NewUISkin.LabelStyle);
            x += nameWidth;

            GUI.Label(new Rect(x, labelY, sizeWidth, labelHeight), OptionLogList.FormatFileSize(entry.Length), NewUISkin.MutedLabelStyle);
            x += sizeWidth;

            GUI.Label(new Rect(x, labelY, timeWidth, labelHeight), OptionLogList.FormatTimestamp(entry.Timestamp), NewUISkin.MutedLabelStyle);

            float rightX = row.xMax - 6f;
            Rect deleteRect = new Rect(rightX - deleteWidth, buttonY, deleteWidth, buttonHeight);
            rightX = deleteRect.x - buttonGap;
            Rect openFileRect = new Rect(rightX - openFileWidth, buttonY, openFileWidth, buttonHeight);
            rightX = openFileRect.x - buttonGap;
            Rect graphRect = new Rect(rightX - graphWidth, buttonY, graphWidth, buttonHeight);
            rightX = graphRect.x - buttonGap;
            Rect analyzeRect = new Rect(rightX - analyzeWidth, buttonY, analyzeWidth, buttonHeight);

            if (analyzerEnabled && NewUIWidgets.ButtonAt(analyzeRect, analyzeLabel))
                OptionLogList.OpenLogInAnalyzer(entry.FullPath);

            if (NewUIWidgets.ButtonAt(graphRect, graphLabel))
                OptionLogList.OpenLogGraphWindow(entry.FullPath);

            if (NewUIWidgets.ButtonAt(openFileRect, openFileLabel))
                OptionLogList.OpenLogFile(entry.FullPath);

            if (NewUIWidgets.ButtonAt(deleteRect, deleteLabel, deleteArmed, !deletePending, new Color(0.85f, 0.22f, 0.22f)))
                OptionLogList.HandleDeleteClick(entry.FullPath);
        }

        private static float MeasureLogRowButton(string text)
        {
            return Mathf.Max(62f, OptionLogList.MeasureWidth(text, NewUISkin.CenterDimStyle) + 18f);
        }
    }
}
