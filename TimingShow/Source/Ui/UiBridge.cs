using System;
using System.IO;
using System.Reflection;
using TimingShow.Logging;

namespace TimingShow.Ui
{
    internal static class UiBridge
    {
        private const string AssemblyFileName = "TimingShow.UI.dll";
        private const string ModuleTypeName = "TimingShow.Ui.TimingShowUiModule";

        private static ITimingShowUiModule _module;
        private static Assembly _moduleAssembly;
        private static bool _loadAttempted;
        private static string _lastError;
        private static int _runtimeFailures;

        internal static bool Available
        {
            get { return _module != null; }
        }

        internal static string LastError
        {
            get { return _lastError; }
        }

        internal static int RuntimeFailureCount
        {
            get { return _runtimeFailures; }
        }

        internal static bool EnsureLoaded()
        {
            if (_module != null) return true;
            if (_loadAttempted) return false;
            _loadAttempted = true;

            try
            {
                string path = FindAssembly();
                if (path == null)
                {
                    _lastError = AssemblyFileName + " not found in " + ModContext.ModPath;
                    LogError(_lastError);
                    return false;
                }

                Assembly assembly = Assembly.Load(File.ReadAllBytes(path));
                Type type = assembly.GetType(ModuleTypeName, false);
                if (type == null)
                {
                    _lastError = ModuleTypeName + " not found in " + AssemblyFileName;
                    LogError(_lastError);
                    return false;
                }

                ITimingShowUiModule module = Activator.CreateInstance(type) as ITimingShowUiModule;
                if (module == null)
                {
                    _lastError = AssemblyFileName + " does not expose a compatible UI module";
                    LogError(_lastError);
                    return false;
                }

                _module = module;
                _moduleAssembly = assembly;
                _lastError = null;
                ModContext.Logger?.Log("UI module loaded from " + path);
                return true;
            }
            catch (Exception e)
            {
                DropModule("load", e, false);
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
                DropModule("initialize", e, false);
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
                DropModule(enabled ? "enable" : "disable", e, false);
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
            _runtimeFailures = 0;
            if (!EnsureLoaded()) return false;
            Initialize();
            return _module != null;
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

        internal static bool IsCapturingKey
        {
            get
            {
                ITimingShowUiModule module = _module;
                if (module == null) return false;
                try
                {
                    return module.IsCapturingKey;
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

        private static string FindAssembly()
        {
            string[] roots = { ModContext.ModPath, ModDirectory() };
            for (int i = 0; i < roots.Length; i++)
            {
                if (string.IsNullOrEmpty(roots[i])) continue;
                string path = Path.Combine(roots[i], AssemblyFileName);
                if (File.Exists(path)) return path;
            }
            return null;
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

        internal static bool OwnsType(Type type)
        {
            return type != null && _moduleAssembly != null && type.Assembly == _moduleAssembly;
        }

        internal static void ReportRuntimeFailure(Exception e)
        {
            DropModule("runtime", e);
        }

        private static void DropModule(string operation, Exception e, bool runtimeError = true)
        {
            // An error thrown by the core itself while the module called into it is a core fault, not a module fault.
            if (runtimeError && Diagnostics.CrashInspector.OriginOf(e) == Diagnostics.FailureOrigin.Core) ModContext.ReportRuntimeError(e);
            else if (runtimeError) _runtimeFailures++;
            _lastError = operation + " failed: " + e.GetType().Name + ": " + e.Message;
            _module = null;
            LogError("UI module " + _lastError);
        }

        private static void LogError(string message)
        {
            if (ModContext.Logger != null) ModContext.Logger.Error(message);
            else Console.WriteLine(message);
        }
    }
}
