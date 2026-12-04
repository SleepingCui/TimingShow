using System;
using System.IO;
using System.Reflection;
using TimingShow.Components;
using TimingShow.Logging;

namespace TimingShow.Ui
{
    internal static class UiBridge
    {
        private const string UiComponentId = "ui";
        private const string UiAssemblyFileName = "TS.Component.UI.dll";
        private const string LegacyUiFileName = "TimingShow.UI.dll";
        private const string UiModuleTypeName = "TimingShow.Ui.TimingShowUiModule";

        private static ITimingShowUiModule _module;
        private static bool _loadAttempted;
        private static string _lastError;

        internal static bool Available
        {
            get { return _module != null; }
        }

        internal static string LastError
        {
            get { return _lastError; }
        }

        internal static void MigrateLegacy()
        {
            string directory = ComponentsDirectory();
            string target = Path.Combine(directory, UiAssemblyFileName);
            if (File.Exists(target)) return;

            string legacy = Path.Combine(ModDirectory(), LegacyUiFileName);
            if (!File.Exists(legacy)) return;

            try
            {
                Directory.CreateDirectory(directory);
                File.Move(legacy, target);
                ModContext.Logger?.Log("Migrated " + LegacyUiFileName + " to " + target);
            }
            catch (Exception e)
            {
                LogError("failed to migrate " + LegacyUiFileName + ": " + e.GetType().Name + ": " + e.Message);
            }
        }

        internal static bool EnsureLoaded()
        {
            if (_module != null) return true;
            if (_loadAttempted) return false;
            _loadAttempted = true;

            try
            {
                ComponentHost.Initialize(ComponentsDirectory());

                Assembly assembly = ComponentHost.GetAssembly(UiComponentId);
                if (assembly == null)
                {
                    string error = ComponentHost.GetError(UiComponentId);
                    _lastError = string.IsNullOrEmpty(error) ? UiAssemblyFileName + " not found" : error;
                    LogError(_lastError);
                    return false;
                }

                Type type = assembly.GetType(UiModuleTypeName, false);
                if (type == null)
                {
                    _lastError = UiModuleTypeName + " not found in " + UiAssemblyFileName;
                    ComponentHost.MarkFaulted(UiComponentId, _lastError);
                    LogError(_lastError);
                    return false;
                }

                ITimingShowUiModule module = Activator.CreateInstance(type) as ITimingShowUiModule;
                if (module == null)
                {
                    _lastError = UiAssemblyFileName + " does not expose a compatible UI module";
                    ComponentHost.MarkFaulted(UiComponentId, _lastError);
                    LogError(_lastError);
                    return false;
                }

                _module = module;
                ModContext.Logger?.Log("UI module loaded from " + UiAssemblyFileName);
                return true;
            }
            catch (Exception e)
            {
                DropModule("load", e);
                return false;
            }
        }

        internal static void Initialize()
        {
            if (!EnsureLoaded()) return;

            ITimingShowUiModule module = _module;
            if (module == null) return;
            try
            {
                module.Initialize();
            }
            catch (Exception e)
            {
                DropModule("initialize", e);
            }
        }

        internal static void SetEnabled(bool enabled)
        {
            if (enabled && _module == null)
            {
                if (!EnsureLoaded()) return;
                Initialize();
                if (_module == null) return;
            }

            ITimingShowUiModule module = _module;
            if (module == null) return;

            try
            {
                module.SetEnabled(enabled);
            }
            catch (Exception e)
            {
                DropModule(enabled ? "enable" : "disable", e);
            }

            if (!enabled)
            {
                _module = null;
                _loadAttempted = false;
                _lastError = null;
            }
        }

        internal static bool Reload()
        {
            _module = null;
            _loadAttempted = false;
            _lastError = null;
            return EnsureLoaded();
        }

        internal static bool SuppressReportHotkey
        {
            get
            {
                ITimingShowUiModule module = _module;
                if (module == null) return false;
                try
                {
                    return module.SuppressReportHotkey;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        internal static bool IsLogGraphOpen
        {
            get
            {
                ITimingShowUiModule module = _module;
                if (module == null) return false;
                try
                {
                    return module.IsLogGraphOpen;
                }
                catch (Exception e)
                {
                    DropModule("query", e);
                    return false;
                }
            }
        }

        internal static bool OpenLogGraph(TimingLogData data)
        {
            ITimingShowUiModule module = _module;
            if (module == null) return false;
            try
            {
                return module.OpenLogGraph(data);
            }
            catch (Exception e)
            {
                DropModule("open log graph", e);
                return false;
            }
        }

        internal static void CloseLogGraph()
        {
            ITimingShowUiModule module = _module;
            if (module == null) return;
            try
            {
                module.CloseLogGraph();
            }
            catch (Exception e)
            {
                DropModule("close log graph", e);
            }
        }

        internal static void EnsureEditorPanel()
        {
            ITimingShowUiModule module = _module;
            if (module == null) return;
            try
            {
                module.EnsureEditorPanel();
            }
            catch (Exception e)
            {
                DropModule("create editor panel", e);
            }
        }

        internal static void DestroyEditorPanel()
        {
            ITimingShowUiModule module = _module;
            if (module == null) return;
            try
            {
                module.DestroyEditorPanel();
            }
            catch (Exception e)
            {
                DropModule("destroy editor panel", e);
            }
        }

        internal static bool DrawSettingsPage()
        {
            if (_module == null && !EnsureLoaded()) return false;

            ITimingShowUiModule module = _module;
            if (module == null) return false;
            try
            {
                module.DrawSettingsPage();
                return true;
            }
            catch (Exception e)
            {
                DropModule("draw settings", e);
                return false;
            }
        }

        private static string ComponentsDirectory()
        {
            if (!string.IsNullOrEmpty(ModContext.ComponentsPath)) return ModContext.ComponentsPath;
            return Path.Combine(ModDirectory(), "Components");
        }

        private static string ModDirectory()
        {
            try
            {
                string location = typeof(ModEntry).Assembly.Location;
                if (!string.IsNullOrEmpty(location)) return Path.GetDirectoryName(location);
            }
            catch (Exception)
            {
            }
            return ModContext.ModPath ?? string.Empty;
        }

        private static void DropModule(string operation, Exception e)
        {
            _lastError = operation + " failed: " + e.GetType().Name + ": " + e.Message;
            _module = null;
            ComponentHost.MarkFaulted(UiComponentId, _lastError);
            LogError("UI module " + _lastError);
        }

        private static void LogError(string message)
        {
            if (ModContext.Logger != null) ModContext.Logger.Error(message);
            else Console.WriteLine(message);
        }
    }
}
