using System;
using System.IO;
using System.Runtime.CompilerServices;
using TimingShow.Bootstrap;
using UnityModManagerNet;
using UnityEngine;

namespace TimingShow.UMM
{
    internal static class CoreCrashWatcher
    {
        private static UnityModManager.ModEntry _modEntry;
        private static string _settingsPath;
        private static string _details;
        private static string _uiDetails;
        internal static bool CoreLoaded;
        internal static bool UiRepairActive;

        public static void Install(UnityModManager.ModEntry modEntry)
        {
            if (_modEntry == modEntry)
            {
                modEntry.OnUpdate = (entry, delta) => Tick();
                return;
            }
            if (_modEntry != null) return;
            _modEntry = modEntry;
            _settingsPath = Path.Combine(modEntry.Path, "Settings.json");
            Application.logMessageReceived += OnGameLog;
            modEntry.OnUpdate = (entry, delta) => Tick();
        }

        public static void ReportException(Exception e)
        {
            if (_details != null || IsGuardDisabled()) return;
            _details = "TimingShow reported an error at runtime:\n" + e;
        }

        public static void ReportUiException(Exception e)
        {
            if (_details != null || _uiDetails != null || UiRepairActive || IsGuardDisabled()) return;
            _uiDetails = "TimingShow UI reported an error at runtime:\n" + e;
        }

        private static bool IsGuardDisabled()
        {
            TimingShow.Settings settings = TimingShow.ModContext.Settings;
            if (settings != null) return !settings.Startup_RuntimeGuard;
            return !StartupIntegrity.IsRuntimeGuardEnabled(_settingsPath);
        }

        private static void OnGameLog(string condition, string stackTrace, LogType type)
        {
            if (CoreLoaded && TimingShow.ModContext.PreciseFailureDetection) return;
            if (_details != null) return;
            if (!CoreFailureDetector.IsCoreCrash(condition, stackTrace)) return;
            if (IsGuardDisabled()) return;
            _details = "TimingShow reported an error at runtime:\n" + condition + "\n" + stackTrace;
        }

        internal static void Tick()
        {
            if (_details != null)
            {
                UnityModManager.ModEntry modEntry = _modEntry;
                string details = _details;
                _details = null;
                _uiDetails = null;
                _modEntry = null;
                UiRepairActive = false;
                if (modEntry == null) return;

                Application.logMessageReceived -= OnGameLog;
                modEntry.Logger.Error("[Repair] TimingShow stopped after a runtime error; entering the repair page.");
                StopCore(modEntry);
                RepairPage.StartAfterRuntimeFailure(modEntry, details);
                return;
            }

            if (_uiDetails == null) return;
            UnityModManager.ModEntry uiModEntry = _modEntry;
            string uiDetails = _uiDetails;
            _uiDetails = null;
            if (uiModEntry == null || UiRepairActive) return;

            uiModEntry.Logger.Error("[Repair] TimingShow UI stopped after a runtime error; entering the repair page.");
            RepairPage.StartForUi(uiModEntry, uiDetails, true);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StopCore(UnityModManager.ModEntry modEntry)
        {
            try
            {
                TimingShow.ModEntry.Disable();
            }
            catch (Exception e)
            {
                modEntry.Logger.Error("[Repair] Failed to stop the TimingShow core after a runtime error: " + e.Message);
            }
        }
    }
}
