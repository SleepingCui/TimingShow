using System;
using System.Diagnostics;
using System.IO;

namespace TimingShow.Components
{
    internal static class ComponentActions
    {
        internal static void Reload(string id)
        {
            ComponentInfo info = ComponentHost.Find(id);
            if (!ComponentHost.Reload(id)) return;
            if (string.Equals(id, ComponentHost.UiId, StringComparison.OrdinalIgnoreCase))
            {
                ModEntry.ReloadUi();
                return;
            }

            if (info != null && info.Required) ModEntry.UpdateComponentState();
        }

        internal static void ReloadAll()
        {
            ModEntry.ReloadComponents();
        }

        internal static void OpenFolder(string directory)
        {
            if (string.IsNullOrEmpty(directory)) return;
            try
            {
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
                Process.Start("explorer.exe", "\"" + directory + "\"");
            }
            catch (Exception e)
            {
                ModContext.Logger?.Error("Failed to open component folder: " + e.GetType().Name + ": " + e.Message);
            }
        }
    }
}
