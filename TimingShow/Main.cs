using System;
using TimingShow.HUD;
using OptionsPage = TimingShow.Options.Options;

namespace TimingShow
{
    public static class ModEntry
    {
        public static void Initialize(string modPath, IModLogger logger)
        {
            Initialize(modPath, System.IO.Path.Combine(modPath, "Components"), logger);
        }

        public static void Initialize(string modPath, string componentsPath, IModLogger logger)
        {
            Initialize(modPath, componentsPath, null, logger);
        }

        public static void Initialize(string modPath, string componentsPath, string fallbackComponentsPath, IModLogger logger)
        {
            ModContext.ModPath = modPath;
            ModContext.DataPath = modPath;
            ModContext.ComponentsPath = componentsPath;
            ModContext.ComponentsFallbackPath = fallbackComponentsPath;
            ModContext.Logger = logger;
            Ui.UiBridge.MigrateLegacy();
            Components.ComponentHost.Initialize(componentsPath);
            UpdateComponents();
            Patches.PlayStatePatches.RegisterSceneHook();
            if (ComponentsReady) Ui.UiBridge.Initialize();
        }

        public static void Initialize(string modPath, string componentsPath, Action<string> log, Action<string> error)
        {
            Initialize(modPath, componentsPath, new DelegateLogger(log, error));
        }

        public static void Initialize(string modPath, string componentsPath, string fallbackComponentsPath, Action<string> log, Action<string> error)
        {
            Initialize(modPath, componentsPath, fallbackComponentsPath, new DelegateLogger(log, error));
        }

        public static void Initialize(string modPath, Action<string> log, Action<string> error)
        {
            Initialize(modPath, System.IO.Path.Combine(modPath, "Components"), null, new DelegateLogger(log, error));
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
            if (!ComponentsReady)
            {
                ModContext.Logger.Error($"Cannot enable TimingShow: required component is missing ({MissingComponentFile}).");
                return;
            }
            ModContext.IsEnabled = true;
            try
            {
                ModContext.HarmonyInstance?.PatchAll();
            }
            catch (Exception e)
            {
                ModContext.Logger.Error($"PatchAll failed: {e.GetType().Name}: {e.Message}");
            }
            if (ModContext.Settings == null || !ModContext.Settings.DisableInputHooks)
                Patches.InputPatches.Install(ModContext.HarmonyInstance);
            SessionReport.SessionReportHotkey.EnsureHost();
            Ui.UiBridge.SetEnabled(true);
        }

        public static void Disable()
        {
            ModContext.IsEnabled = false;
            Patches.InputPatches.Uninstall(ModContext.HarmonyInstance);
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

        public static bool ComponentsReady { get; private set; }

        public static string MissingComponentFile { get; private set; }

        public static string MissingComponentDetail { get; private set; }

        public static bool ReloadComponents()
        {
            Components.ComponentHost.Reset();
            Components.ComponentHost.Initialize(ModContext.ComponentsPath);
            UpdateComponents();
            if (!ComponentsReady) return false;
            Ui.UiBridge.Initialize();
            if (ModContext.IsEnabled) ModContext.IsEnabled = false;
            if (ModContext.Settings != null) Enable();
            return true;
        }

        private static void UpdateComponents()
        {
            string missing = Components.ComponentHost.MissingRequired();
            ComponentsReady = string.IsNullOrEmpty(missing);
            MissingComponentFile = Components.ComponentHost.FirstMissingRequiredFile();
            MissingComponentDetail = Components.ComponentHost.MissingRequiredDetail();
            if (ComponentsReady) return;
            MissingComponentFile = MissingComponentFile ?? RepairFileName(missing);
            ModContext.Logger.Error($"Required component missing: {missing}. Expected in {ModContext.ComponentsPath}.");
        }

        private static string RepairFileName(string missing)
        {
            string id = missing == null ? string.Empty : missing.Split(',')[0].Trim();
            return string.IsNullOrEmpty(id) ? null : Components.ComponentHost.FilePrefix + id + Components.ComponentHost.FileExtension;
        }

        internal static bool UpdateComponentState()
        {
            UpdateComponents();
            if (!ComponentsReady) return false;
            if (!ModContext.IsEnabled) Enable();
            return true;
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
        }
    }
}
