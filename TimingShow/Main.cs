using System;
using TimingShow.HUD;
using OptionsPage = TimingShow.Options.Options;

namespace TimingShow
{
    public static class ModEntry
    {
        public static void Initialize(string modPath, IModLogger logger)
        {
            ModContext.ModPath = modPath;
            ModContext.LoaderPath = modPath;
            ModContext.DataPath = modPath;
            ModContext.Logger = logger;
            Patches.PlayStatePatches.RegisterSceneHook();
            Ui.UiBridge.Initialize();
        }

        public static void Initialize(string modPath, Action<string> log, Action<string> error)
        {
            Initialize(modPath, new DelegateLogger(log, error));
        }

        public static void Initialize(string modPath, Action<string> log, Action<string> warning, Action<string> error)
        {
            Initialize(modPath, new DelegateLogger(log, warning, error));
        }

        public static void InitializeJudgeCompat()
        {
            HitMarginCompat.Initialize();
            ModContext.Logger.Log($"Detected version: {HitMarginCompat.DetectedVersion}, using: {HitMarginCompat.Version}");
            if (HitMarginCompat.DetectedVersion == HitMarginVersion.Unknown)
                ModContext.Logger.Error($"Unrecognized HitMargin enum version, using {HitMarginCompat.Version}");
        }

        public static void Enable()
        {
            if (ModContext.IsEnabled) return;
            ModContext.IsEnabled = true;
            Patch();
            Bridge.JipperOverlayerBridge.ApplySettings();
            SessionReport.SessionReportHotkey.EnsureHost();
            Ui.UiBridge.SetEnabled(true);
            Bridge.LiveHitServer.ApplySettings();
        }

        private static void Patch()
        {
            bool patched = false;
            try
            {
                ModContext.HarmonyInstance?.PatchAll();
                patched = true;
            }
            catch (Exception e)
            {
                ModContext.Logger.Error($"PatchAll failed: {e.GetType().Name}: {e.Message}");
            }
            Diagnostics.CrashInspector.Install(ModContext.HarmonyInstance);
            if (ModContext.Settings == null || !ModContext.Settings.DisableInputHooks)
                Patches.InputPatches.Install(ModContext.HarmonyInstance);
            if (patched) ModContext.Logger.Log("Patched");
        }

        public static void Disable()
        {
            ModContext.IsEnabled = false;
            Patches.PlayStatePatches.EndSession();
            Bridge.JipperOverlayerBridge.Stop();
            Bridge.LiveHitServer.Stop();
            Patches.InputPatches.Uninstall(ModContext.HarmonyInstance);
            Diagnostics.CrashInspector.Uninstall(ModContext.HarmonyInstance);
            ModContext.HarmonyInstance?.UnpatchAll(ModContext.HarmonyInstance.Id);
            Players.ResetAll();
            ModContext.ClearTimingScatterSamples();
            HUDMan.Destroy();
            LevelEditor.EditorHitSnapshot.Clear();
            Ui.UiBridge.SetEnabled(false);
            SessionReport.SessionReportHotkey.DestroyHost();
            SessionReport.LastSessionReport.Clear();
        }

        public static void OnGUI()
        {
            OptionsPage.OnGUI();
        }

        public static bool UiAvailable
        {
            get { return Ui.UiBridge.Available; }
        }

        public static string UiLastError
        {
            get { return Ui.UiBridge.LastError; }
        }

        public static bool ReloadUi()
        {
            bool loaded = Ui.UiBridge.Reload();
            if (loaded && ModContext.IsEnabled) Ui.UiBridge.SetEnabled(true);
            return loaded;
        }

        public static void SaveSettings()
        {
            if (ModContext.Settings == null)
            {
                ModContext.Logger.Error("SaveSettings: Settings is NULL!!!");
                return;
            }
            ModContext.Settings.Save(ModContext.DataDirectory);
            Bridge.JipperOverlayerBridge.ApplySettings();
            Bridge.LiveHitServer.ApplySettings();
        }
    }
}
