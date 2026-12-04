using System;
using UnityEngine;
using TimingShow.Components;

namespace TimingShow.Options
{
    internal static partial class NewUIOptions
    {
        private static readonly Color ComponentLoadedColor = new Color(0.45f, 0.85f, 0.5f);
        private static readonly Color ComponentFailedColor = new Color(1f, 0.38f, 0.38f);
        private static readonly Color ComponentMissingColor = new Color(1f, 0.7f, 0.3f);

        private static void DrawComponentsSection()
        {
            NewUIWidgets.Hint(i18n.T("Desc_Components"));
            DrawComponentsDirectoryRow();

            ComponentInfo[] components = ComponentHost.All();
            for (int i = 0; i < components.Length; i++) DrawComponentRow(components[i]);

            string[] required = ComponentHost.RequiredComponentIds;
            for (int i = 0; i < required.Length; i++)
            {
                if (ComponentHost.Find(required[i]) == null) DrawMissingComponentRow(required[i]);
            }

            if (ModEntry.ComponentsReady) return;

            string file = ModEntry.MissingComponentFile;
            string message = i18n.T("Label_ComponentMissing");
            if (!string.IsNullOrEmpty(file)) message += " " + file;
            NewUIWidgets.Hint(message, ComponentFailedColor);
        }

        private static void DrawComponentsDirectoryRow()
        {
            string directory = ComponentHost.DirectoryPath;
            if (string.IsNullOrEmpty(directory)) directory = ModContext.ComponentsPath;

            Rect row = NewUIWidgets.Row(28f);
            GUI.Label(new Rect(row.x + 8f, row.y, 120f, row.height), i18n.T("Label_ComponentDirectory"), NewUISkin.LabelStyle);
            GUI.Label(new Rect(row.x + 128f, row.y, Mathf.Max(10f, row.width - 128f - 190f), row.height), string.IsNullOrEmpty(directory) ? "-" : directory, NewUISkin.MutedLabelStyle);
            if (NewUIWidgets.ButtonAt(new Rect(row.xMax - 182f, row.y + 2f, 84f, 24f), i18n.T("Btn_ComponentOpenFolder"))) ComponentActions.OpenFolder(directory);
            if (NewUIWidgets.ButtonAt(new Rect(row.xMax - 92f, row.y + 2f, 84f, 24f), i18n.T("Btn_ComponentRescan"))) ComponentActions.ReloadAll();

            string fallback = ModContext.ComponentsFallbackPath;
            if (string.IsNullOrEmpty(fallback) || string.Equals(fallback, directory, StringComparison.OrdinalIgnoreCase)) return;
            NewUIWidgets.Hint(i18n.T("Label_ComponentFallback") + " " + fallback);
        }

        private static void DrawComponentRow(ComponentInfo info)
        {
            Rect row = NewUIWidgets.Row(24f);
            GUI.Label(new Rect(row.x + 8f, row.y, 190f, row.height), string.IsNullOrEmpty(info.Name) ? info.Id : info.Name, NewUISkin.LabelStyle);
            GUI.Label(new Rect(row.x + 198f, row.y, 56f, row.height), i18n.T(info.Required ? "Label_ComponentRequired" : "Label_ComponentOptional"), NewUISkin.MutedLabelStyle);

            Color previous = GUI.contentColor;
            GUI.contentColor = info.Loaded ? ComponentLoadedColor : ComponentFailedColor;
            GUI.Label(new Rect(row.x + 254f, row.y, Mathf.Max(10f, row.width - 254f - 100f), row.height), i18n.T(info.Loaded ? "Status_ComponentLoaded" : "Status_ComponentFailed"), NewUISkin.StatusLabelStyle);
            GUI.contentColor = previous;

            bool canReload = !info.Loaded || string.Equals(info.Id, ComponentHost.UiId, StringComparison.OrdinalIgnoreCase);
            if (canReload && NewUIWidgets.ButtonAt(new Rect(row.xMax - 92f, row.y + 1f, 84f, 22f), i18n.T("Btn_ComponentReload"))) ComponentActions.Reload(info.Id);

            string detail = info.FileName ?? string.Empty;
            detail += "  ·  API " + info.ApiVersion;
            Version version = info.Assembly == null ? null : info.Assembly.GetName().Version;
            if (version != null) detail += "  ·  v" + version;
            detail += "  ·  " + i18n.T("Label_ComponentFaults") + " " + ComponentHost.FaultCount(info.Id) + "/" + ComponentHost.MaxFaults;
            NewUIWidgets.Hint(detail);

            if (!string.IsNullOrEmpty(info.Error)) NewUIWidgets.Hint(info.Error, ComponentFailedColor);
        }

        private static void DrawMissingComponentRow(string id)
        {
            Rect row = NewUIWidgets.Row(24f);
            GUI.Label(new Rect(row.x + 8f, row.y, 190f, row.height), id, NewUISkin.LabelStyle);
            GUI.Label(new Rect(row.x + 198f, row.y, 56f, row.height), i18n.T("Label_ComponentRequired"), NewUISkin.MutedLabelStyle);

            Color previous = GUI.contentColor;
            GUI.contentColor = ComponentMissingColor;
            GUI.Label(new Rect(row.x + 254f, row.y, row.width - 254f - 8f, row.height), i18n.T("Status_ComponentMissing"), NewUISkin.StatusLabelStyle);
            GUI.contentColor = previous;

            NewUIWidgets.Hint(ComponentHost.DisplayFileName(id));
        }
    }
}
