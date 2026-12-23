using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using MelonLoader;
using MelonLoader.Utils;
using TimingShow.Bootstrap;
using TimingShow.Bridge;
using UnityEngine;

namespace TimingShow.Melon
{
    public partial class MelonEntry : MelonMod
    {
        private string _modPath;
        private string _corePath;
        private bool _coreReady;
        private bool _coreLoaded;
        private bool _coreLoadAttempted;
        private Assembly _coreAssembly;
        private ResolveEventHandler _coreResolver;
        private bool _crashWatcherInstalled;
        private string _crashDetails;
        private string _uiCrashDetails;
        private RepairPage _repair;

        public override void OnInitializeMelon()
        {
            _modPath = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            _corePath = MelonPaths.CoreDirectory;
            MelonPaths.MigrateLegacyCore(_modPath);
            StartupIntegrityReport integrity = StartupIntegrity.Check(_modPath, _corePath, MelonEnvironment.PluginsDirectory, true, StartupIntegrity.ResolveLoaderFileName(_modPath, "TimingShow.Loader.Melon.dll"), Path.Combine(MelonEnvironment.UserDataDirectory, "TimingShow", "Settings.json"));
            if (integrity.Warnings.Count > 0) MelonLogger.Warning("[Integrity] Optional language files: " + integrity.WarningSummary);
            if (integrity.NeedsRepair)
            {
                BeginRepair("TimingShow needs a repair (" + integrity.Summary + "); starting the repair downloader.", integrity);
                return;
            }

            if (!File.Exists(Path.Combine(_corePath, RepairInstaller.CoreFileName)))
            {
                BeginRepair("TimingShow.dll is missing; starting the repair downloader.", null);
                return;
            }

            try
            {
                LoadCoreAssembly();
                InitializeCore(_corePath);
                InstallCrashWatcher();
                StartUiRepairIfNeeded();
            }
            catch (TypeLoadException e)
            {
                BeginFailedRepair("The installed TimingShow core is incompatible with this loader; repair it manually from the window. " + e.Message, e.ToString(), false);
            }
            catch (BadImageFormatException e)
            {
                BeginFailedRepair("The installed TimingShow core is corrupted; repair it manually from the window. " + e.Message, e.ToString(), false);
            }
            catch (Exception e)
            {
                BeginFailedRepair("TimingShow failed to start; repair it manually from the window. " + e.Message, e.ToString(), false);
            }
        }

        private void BeginRepair(string message, StartupIntegrityReport integrity)
        {
            MelonLogger.Warning("[TimingShow] " + message);
            _repair = new RepairPage(_modPath, _corePath, MelonEnvironment.UserDataDirectory, MelonEnvironment.PluginsDirectory, integrity, null, false);
        }

        private void BeginFailedRepair(string message, string details, bool runtimeFailure)
        {
            MelonLogger.Warning("[TimingShow] " + message);
            _repair = new RepairPage(_modPath, _corePath, MelonEnvironment.UserDataDirectory, MelonEnvironment.PluginsDirectory, null, details, runtimeFailure);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void StartUiRepairIfNeeded()
        {
            if (ModEntry.UiAvailable) return;
            Settings settings = ModContext.Settings;
            if (settings != null && !settings.NewSettingsUI) return;

            bool missing = !File.Exists(Path.Combine(_corePath, RepairInstaller.UiFileName));
            if (missing && settings != null && settings.SuppressUiMissingNotice) return;

            string error = ModEntry.UiLastError ?? (RepairInstaller.UiFileName + " not found");
            MelonLogger.Warning("[TimingShow] [ui] " + RepairInstaller.UiFileName + " needs repair: " + error);
            _repair = RepairPage.CreateForUi(_modPath, _corePath, MelonEnvironment.UserDataDirectory, MelonEnvironment.PluginsDirectory, error, false);
        }

        private void InstallCrashWatcher()
        {
            if (_crashWatcherInstalled) return;
            _crashWatcherInstalled = true;
            Application.logMessageReceived += OnGameLog;
        }

        private void ReportCoreException(Exception e)
        {
            if (_crashDetails != null || IsGuardDisabled()) return;
            _crashDetails = "TimingShow reported an error at runtime:\n" + e;
        }

        private void ReportUiException(Exception e)
        {
            if (_crashDetails != null || _uiCrashDetails != null || _repair != null || IsGuardDisabled()) return;
            _uiCrashDetails = "TimingShow UI reported an error at runtime:\n" + e;
        }

        private void OnGameLog(string condition, string stackTrace, LogType type)
        {
            if (_coreLoaded && ModContext.PreciseFailureDetection) return;
            if (_crashDetails != null) return;
            if (!CoreFailureDetector.IsCoreCrash(condition, stackTrace)) return;
            if (IsGuardDisabled()) return;
            _crashDetails = "TimingShow reported an error at runtime:\n" + condition + "\n" + stackTrace;
        }

        private static bool IsGuardDisabled()
        {
            Settings settings = ModContext.Settings;
            if (settings != null) return !settings.Startup_RuntimeGuard;
            string settingsPath = Path.Combine(MelonEnvironment.UserDataDirectory, "TimingShow", "Settings.json");
            return !StartupIntegrity.IsRuntimeGuardEnabled(settingsPath);
        }

        private void EnterRuntimeFailurePage()
        {
            string details = _crashDetails;
            _crashDetails = null;
            _uiCrashDetails = null;
            if (_crashWatcherInstalled)
            {
                Application.logMessageReceived -= OnGameLog;
                _crashWatcherInstalled = false;
            }

            _repair?.Dispose();
            _repair = null;
            _coreReady = false;
            _coreLoadAttempted = false;
            StopCrashedCore();
            BeginFailedRepair("TimingShow stopped after a runtime error; repair it manually from the window.", details, true);
        }

        private void EnterUiFailurePage()
        {
            string details = _uiCrashDetails;
            _uiCrashDetails = null;
            if (_repair != null) return;

            MelonLogger.Error("[TimingShow] TimingShow UI stopped after a runtime error; opening the repair page.");
            _repair = RepairPage.CreateForUi(_modPath, _corePath, MelonEnvironment.UserDataDirectory, MelonEnvironment.PluginsDirectory, details, true);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ResumeCore()
        {
            _repair.Dispose();
            _repair = null;
            _coreReady = true;
            _coreLoadAttempted = false;
            InstallCrashWatcher();
            try
            {
                ModEntry.Enable();
            }
            catch (Exception e)
            {
                MelonLogger.Error("[TimingShow] Failed to resume after a runtime error: " + e.Message);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void StopCrashedCore()
        {
            try
            {
                ModEntry.Disable();
            }
            catch (Exception e)
            {
                MelonLogger.Error("[TimingShow] Failed to stop the core after a runtime error: " + e.Message);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void InitializeCore(string corePath)
        {
            ModEntry.Initialize(corePath, MelonLogger.Msg, MelonLogger.Warning, MelonLogger.Error);
            _coreLoaded = true;
            ModContext.IsMelon = true;
            ModContext.LoaderPath = _modPath;
            ModContext.RuntimeErrorReporter = ReportCoreException;
            ModContext.UiRuntimeErrorReporter = ReportUiException;

            string dataPath = Path.Combine(MelonEnvironment.UserDataDirectory, "TimingShow");
            Directory.CreateDirectory(dataPath);
            ModContext.DataPath = dataPath;
            MelonCoreSetup.MigrateSettings(corePath, dataPath, message => ModContext.Logger.Log(message), message => ModContext.Logger.Error(message));
            MelonCoreSetup.MigrateSettings(_modPath, dataPath, message => ModContext.Logger.Log(message), message => ModContext.Logger.Error(message));

            bool firstRun = !File.Exists(Path.Combine(dataPath, "Settings.json"));
            ModContext.Settings = Settings.Load(dataPath);
            if (ModContext.Settings != null && Settings.IsLegacyLogDirectory(ModContext.Settings.LogDirectory))
                ModContext.Settings.LogDirectory = Settings.DefaultLogDirectory();

            i18n.LoadLanguages(corePath);
            MelonHotkeys.Initialize(ModContext.Settings);
            ModEntry.InitializeJudgeCompat();
            XPerfectBridge.TryInit();
            var harmony = new HarmonyLib.Harmony("TimingShow.Loader.Melon");
            ModContext.HarmonyInstance = harmony;
            ModEntry.Enable();

            MelonCoreSetup.ScheduleStartupHint(firstRun);
            MelonCoreSetup.InitializeUpdater(corePath, Info.Version);
            _coreReady = true;
        }

        public override void OnUpdate()
        {
            if (_crashDetails != null)
            {
                EnterRuntimeFailurePage();
                return;
            }

            if (_uiCrashDetails != null)
            {
                EnterUiFailurePage();
                return;
            }

            if (_repair != null)
            {
                if (_repair.IsUiMode)
                {
                    if (_repair.ContinueRequested || _repair.UiReloaded)
                    {
                        _repair.Dispose();
                        _repair = null;
                        return;
                    }

                    _repair.Tick();
                    return;
                }

                if (_repair.ContinueRequested)
                {
                    ResumeCore();
                    return;
                }

                _repair.Tick();
                if (_repair.ShouldLoadCore && !_coreLoadAttempted)
                {
                    _coreLoadAttempted = true;
                    TryLoadCore();
                }
                return;
            }

            if (!_coreReady) return;
            UpdateCore();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void LoadCoreAssembly()
        {
            if (_coreAssembly != null) return;
            string corePath = Path.Combine(_corePath, RepairInstaller.CoreFileName);
            Assembly core = Assembly.LoadFrom(corePath);
            string name = core.GetName().Name;
            if (!string.Equals(name, "TimingShow", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Unexpected core assembly " + name + ".");

            _coreResolver = (sender, args) =>
            {
                try
                {
                    return string.Equals(new AssemblyName(args.Name).Name, name, StringComparison.OrdinalIgnoreCase) ? core : null;
                }
                catch (Exception)
                {
                    return null;
                }
            };
            AppDomain.CurrentDomain.AssemblyResolve += _coreResolver;
            _coreAssembly = core;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void TryLoadCore()
        {
            try
            {
                LoadCoreAssembly();

                InitializeCore(_corePath);
                InstallCrashWatcher();
                _repair.Dispose();
                _repair = null;
                MelonLogger.Msg("[TimingShow] Loaded after the core download.");
                StartUiRepairIfNeeded();
            }
            catch (Exception e)
            {
                if (_coreResolver != null)
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= _coreResolver;
                    _coreResolver = null;
                }
                MelonLogger.Error("[TimingShow] Failed to load the downloaded core: " + e);
                _repair?.MarkLoadFailed(e.ToString());
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void UpdateCore()
        {
            // IMGUI key events reach OnGUI before OnUpdate in the same frame, so the key that finishes rebinding must not toggle the window.
            if (_isRebinding || _suppressHotkeyFrame == Time.frameCount) return;
            var key = ModContext.Settings.ConfigKey;
            if (key == KeyCode.None) key = KeyCode.F9;
            if (!MelonHotkeys.IsPressed(key, ModContext.Settings.ConfigKeyModifiers)) return;
            if (_showSettings) CloseSettings();
            else OpenSettings();
        }

        public override void OnGUI()
        {
            if (_repair != null)
            {
                _repair.OnGUI();
                return;
            }

            if (!_coreReady) return;

            try
            {
                DrawCoreSettings();
            }
            catch (Exception e)
            {
                ReportCoreException(e);
                throw;
            }
        }

        public override void OnApplicationQuit()
        {
            if (!_coreReady) return;
            QuitCore();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void QuitCore()
        {
            ModEntry.SaveSettings();
            ModEntry.Disable();
        }
    }
}
