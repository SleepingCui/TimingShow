using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using TimingShow.Bootstrap;
using UnityModManagerNet;
using UnityEngine;

namespace TimingShow.UMM
{
    internal sealed class RepairPage
    {
        private const string CoreAssemblyName = "TimingShow";

        private readonly UnityModManager.ModEntry _modEntry;
        private readonly RepairInstaller _installer;
        private readonly StartupIntegrityReport _integrity;
        private readonly string _baseDisplayName;
        private readonly bool _uiMode;
        private bool _loadAttempted;
        private bool _loaded;
        private bool _restartRequired;
        private bool _loadFailed;
        private bool _runtimeFailure;
        private bool _uiReloadTried;
        private bool _uiLoadFailed;
        private string _failureDetails;
        private GUIStyle _detailStyle;
        private Vector2 _scroll;

        private RepairPage(UnityModManager.ModEntry modEntry, StartupIntegrityReport integrity, string failureDetails, bool runtimeFailure, bool uiMode)
        {
            _modEntry = modEntry;
            _integrity = integrity;
            _uiMode = uiMode;
            _baseDisplayName = string.IsNullOrEmpty(modEntry.Info.DisplayName) ? CoreAssemblyName : modEntry.Info.DisplayName;
            _loadFailed = !uiMode && failureDetails != null;
            _runtimeFailure = runtimeFailure;
            _failureDetails = failureDetails ?? string.Empty;
            string repository = string.IsNullOrEmpty(modEntry.Info.Repository) ? RepairInstaller.DefaultRepositoryUrl : modEntry.Info.Repository;
            _installer = new RepairInstaller(
                modEntry.Path,
                modEntry.Path,
                null,
                false,
                "TimingShow",
                repository,
                Path.Combine(modEntry.Path, "Settings.json"),
                Path.Combine(modEntry.Path, "Update"),
                "TimingShow.Loader.UMM.dll",
                uiMode ? RepairInstaller.UiFileName : null,
                message => modEntry.Logger.Log((uiMode ? "[ui] " : "[Repair] ") + message),
                message => modEntry.Logger.Error((uiMode ? "[ui] " : "[Repair] ") + message));
        }

        public static bool Start(UnityModManager.ModEntry modEntry, StartupIntegrityReport integrity)
        {
            return Create(modEntry, integrity, null, false, false);
        }

        public static bool StartAfterLoadFailure(UnityModManager.ModEntry modEntry, StartupIntegrityReport integrity, Exception failure)
        {
            return Create(modEntry, integrity, failure == null ? string.Empty : failure.ToString(), false, false);
        }

        public static bool StartAfterRuntimeFailure(UnityModManager.ModEntry modEntry, string details)
        {
            return Create(modEntry, null, details, true, false);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void StartForUiIfNeeded(UnityModManager.ModEntry modEntry)
        {
            if (TimingShow.ModEntry.UiAvailable) return;
            TimingShow.Settings settings = TimingShow.ModContext.Settings;
            if (settings != null && !settings.NewSettingsUI) return;

            bool missing = !File.Exists(Path.Combine(modEntry.Path, RepairInstaller.UiFileName));
            if (missing && settings != null && settings.SuppressUiMissingNotice) return;

            string error = TimingShow.ModEntry.UiLastError ?? (RepairInstaller.UiFileName + " not found");
            StartForUi(modEntry, error, false);
        }

        public static void StartForUi(UnityModManager.ModEntry modEntry, string details, bool runtimeFailure)
        {
            Create(modEntry, null, details, runtimeFailure, true);
        }

        private static bool Create(UnityModManager.ModEntry modEntry, StartupIntegrityReport integrity, string failureDetails, bool runtimeFailure, bool uiMode)
        {
            RepairPage page = new RepairPage(modEntry, integrity, failureDetails, runtimeFailure, uiMode);
            page.Begin();
            return true;
        }

        private void Begin()
        {
            if (_uiMode)
            {
                CoreCrashWatcher.UiRepairActive = true;
                _modEntry.Logger.Warning("[ui] " + RepairInstaller.UiFileName + " needs repair: " + _failureDetails);
                _modEntry.Info.DisplayName = DisplayNameFor(_installer.State);
                _modEntry.OnToggle = (entry, value) =>
                {
                    if (value)
                    {
                        try
                        {
                            TimingShow.ModEntry.Enable();
                        }
                        catch (Exception e)
                        {
                            _modEntry.Logger.Error("[ui] Failed to enable TimingShow: " + e.Message);
                        }
                    }
                    else
                    {
                        try
                        {
                            TimingShow.ModEntry.Disable();
                        }
                        catch (Exception e)
                        {
                            _modEntry.Logger.Error("[ui] Failed to disable TimingShow: " + e.Message);
                        }
                    }
                    return true;
                };
                _modEntry.OnGUI = entry => Draw();
                _modEntry.OnSaveGUI = entry => TimingShow.ModEntry.SaveSettings();
                _modEntry.OnUpdate = (entry, delta) =>
                {
                    CoreCrashWatcher.Tick();
                    UpdateDisplayName(_installer.State);
                };
                return;
            }

            if (_integrity != null) _modEntry.Logger.Warning("[Integrity] Repairing TimingShow: " + _integrity.Summary);
            _modEntry.Info.DisplayName = DisplayNameFor(_installer.State);
            _modEntry.OnToggle = (entry, value) => true;
            _modEntry.OnGUI = entry => Draw();
            _modEntry.OnSaveGUI = entry => { };
            _modEntry.OnUpdate = (entry, delta) => Tick();
            if (!_loadFailed) _installer.Start();
        }

        private void Tick()
        {
            if (_loaded || _uiMode) return;

            RepairState state = _installer.State;
            if (!_loadAttempted && (state == RepairState.ReadyToLoad || CanLoadUsableCore(state)))
            {
                _loadAttempted = true;
                if (state != RepairState.ReadyToLoad) _modEntry.Logger.Warning("[Integrity] Repair incomplete. Using installed files.");
                TryLoadCore();
            }

            UpdateDisplayName(state);
        }

        private void TryReloadUiOnRepaint()
        {
            if (_loaded || _uiReloadTried || _installer.State != RepairState.ReadyToLoad) return;
            // Load on Repaint so the new UI's first DrawSettingsPage starts on the next Layout.
            if (Event.current.type != EventType.Repaint) return;

            _uiReloadTried = true;
            if (!TimingShow.ModEntry.ReloadUi())
            {
                _uiLoadFailed = true;
                _failureDetails = TimingShow.ModEntry.UiLastError ?? (RepairInstaller.UiFileName + " failed to load");
                UpdateDisplayName(_installer.State);
                return;
            }

            _modEntry.Logger.Log("[ui] " + RepairInstaller.UiFileName + " loaded.");
            CloseUiMode();
        }

        private void CloseUiMode()
        {
            if (_loaded) return;
            _loaded = true;
            _runtimeFailure = false;
            _uiLoadFailed = false;
            CoreCrashWatcher.UiRepairActive = false;
            _modEntry.Info.DisplayName = _baseDisplayName;
            ModBootstrap.Attach(_modEntry);
        }

        private bool CanLoadUsableCore(RepairState state)
        {
            return _integrity != null && _integrity.CoreUsable && (state == RepairState.Failed || state == RepairState.Cancelled);
        }

        private bool RestartPending(RepairState state)
        {
            return !_uiMode && (_restartRequired || state == RepairState.RestartRequired);
        }

        private void UpdateDisplayName(RepairState state)
        {
            if (_loaded) return;
            string name = DisplayNameFor(state);
            if (!string.Equals(_modEntry.Info.DisplayName, name, StringComparison.Ordinal)) _modEntry.Info.DisplayName = name;
        }

        private string DisplayNameFor(RepairState state)
        {
            string name = _baseDisplayName;
            if (_installer.IsRunning) return name + " " + ProgressSuffix();
            if (_uiMode) return name + (_runtimeFailure || _uiLoadFailed ? " [UI error]" : " [UI missing]");
            if (_runtimeFailure) return name + " [Runtime error]";
            if (RestartPending(state)) return name + " [Restart required]";
            if (state == RepairState.Failed) return name + " [Repair failed]";
            if (_loadFailed) return name + " [Load failed]";
            return name + " [Not running]";
        }

        private string ProgressSuffix()
        {
            return "[Repairing... " + FormatPercent() + "]";
        }

        private string FormatPercent()
        {
            return (_installer.Progress * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        private void TryLoadCore()
        {
            string corePath = Path.Combine(_modEntry.Path, RepairInstaller.CoreFileName);
            try
            {
                Assembly core = Assembly.LoadFrom(corePath);
                string name = core.GetName().Name;
                if (!string.Equals(name, CoreAssemblyName, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Unexpected core assembly " + name + ".");

                ResolveEventHandler resolve = (sender, args) =>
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
                AppDomain.CurrentDomain.AssemblyResolve += resolve;

                _modEntry.Info.DisplayName = _baseDisplayName;
                if (!UMMEntry.StartCore(_modEntry))
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolve;
                    throw new InvalidOperationException("TimingShow could not be initialized.");
                }

                UMMEntry.EnableCore();
                _loaded = true;
                _loadFailed = false;
                _failureDetails = string.Empty;
                _modEntry.Logger.Log("[Repair] TimingShow was loaded after the core download.");
                StartForUiIfNeeded(_modEntry);
            }
            catch (Exception e)
            {
                _loadFailed = true;
                _restartRequired = true;
                _failureDetails = e.ToString();
                UpdateDisplayName(_installer.State);
                _modEntry.Logger.Error("[Repair] Failed to start the downloaded core: " + e);
            }
        }

        private GUIStyle DetailStyle
        {
            get
            {
                if (_detailStyle == null) _detailStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
                return _detailStyle;
            }
        }

        private void Draw()
        {
            if (_loaded) return;
            if (_uiMode) TryReloadUiOnRepaint();
            if (_loaded) return;

            RepairState state = _installer.State;
            GUILayout.Label(HeaderText(), DetailStyle);
            GUILayout.Label(StatusText(state), DetailStyle);
            DrawButtons(state);
            DrawDetails();
        }

        private void DrawButtons(RepairState state)
        {
            GUILayout.BeginHorizontal();
            if (_installer.IsRunning)
            {
                if (GUILayout.Button("Cancel", GUILayout.Width(120f))) _installer.Cancel();
            }
            else if (!RestartPending(state) && GUILayout.Button("Repair", GUILayout.Width(120f)))
            {
                Repair();
            }

            if (_uiMode && !_installer.IsRunning && GUILayout.Button("Keep using legacy", GUILayout.Width(150f))) SkipUi();
            else if (!_uiMode && _runtimeFailure && GUILayout.Button("Continue anyway", GUILayout.Width(150f))) Continue();

            GUILayout.FlexibleSpace();
            if (HasDiagnosticError() && GUILayout.Button("Copy error", GUILayout.Width(120f))) CopyError();
            GUILayout.EndHorizontal();
        }

        private void SkipUi()
        {
            _installer.Cancel();
            _modEntry.Logger.Log("[ui] Skipped for this session. TimingShow keeps running with the legacy settings UI.");
            CloseUiMode();
        }

        private void Continue()
        {
            _loaded = true;
            _runtimeFailure = false;
            _failureDetails = string.Empty;
            _modEntry.Info.DisplayName = _baseDisplayName;
            ModBootstrap.Attach(_modEntry);
            try
            {
                UMMEntry.EnableCore();
            }
            catch (Exception e)
            {
                _modEntry.Logger.Error("[Repair] Failed to resume TimingShow: " + e.Message);
            }
        }

        private bool HasDiagnosticError()
        {
            if (!string.IsNullOrEmpty(_failureDetails)) return true;
            if (!string.IsNullOrEmpty(_installer.ErrorMessage)) return true;
            return _integrity != null && _integrity.Problems.Count > 0;
        }

        private void CopyError()
        {
            GUIUtility.systemCopyBuffer = BuildDetails();
            _modEntry.Logger.Log("[Repair] Error details copied to the clipboard.");
        }

        private string HeaderText()
        {
            if (_uiMode) return _runtimeFailure ? "TimingShow UI was stopped after a runtime error." : "TimingShow UI is unavailable.";
            return _runtimeFailure ? "TimingShow was stopped after a runtime error." : "TimingShow is not running.";
        }

        private string StatusText(RepairState state)
        {
            if (_uiMode && _uiLoadFailed) return "The UI component was installed, but failed to load.";
            if (!_uiMode && _runtimeFailure) return "Repair it, continue anyway, or restart the game.";
            if (RestartPending(state)) return "Restart the game to finish repairing.";
            switch (state)
            {
                case RepairState.Checking:
                    return "Checking the latest release.";
                case RepairState.Downloading:
                    return "Downloading " + (_uiMode ? RepairInstaller.UiFileName : "the latest package") + " (" + FormatPercent() + ").";
                case RepairState.Verifying:
                    return "Verifying the downloaded package.";
                case RepairState.Installing:
                    return _uiMode ? "Installing " + RepairInstaller.UiFileName + "." : "Installing the downloaded files.";
                case RepairState.ReadyToLoad:
                    return _uiMode ? "Loading " + RepairInstaller.UiFileName + "." : "Starting the downloaded core.";
                case RepairState.Failed:
                    return "The repair download failed.";
                case RepairState.Cancelled:
                    return "The repair download was cancelled.";
                default:
                    if (_uiMode) return _runtimeFailure
                        ? "Repair the UI component, keep using the legacy settings page, or restart the game."
                        : "The new settings page needs " + RepairInstaller.UiFileName + ". Download it to repair, or keep using the legacy settings page.";
                    return _loadFailed ? "The installed core could not be started." : "The core is not loaded.";
            }
        }

        private void DrawDetails()
        {
            string details = BuildDetails();
            if (details.Length == 0) return;

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(180f));
            GUILayout.Label(details, DetailStyle);
            GUILayout.EndScrollView();
        }

        private string BuildDetails()
        {
            StringBuilder builder = new StringBuilder();
            if (!string.IsNullOrEmpty(_installer.Version)) builder.AppendLine("Version: " + _installer.Version);
            if (_integrity != null)
            {
                string check = _integrity.Enabled ? (_integrity.Problems.Count == 0 ? "passed" : "failed") : "disabled";
                builder.AppendLine("File check: " + check);
                foreach (string problem in _integrity.Problems) builder.AppendLine("  " + problem);
            }
            if (!string.IsNullOrEmpty(_installer.ErrorMessage)) builder.AppendLine("Download error: " + _installer.ErrorMessage);
            if (!string.IsNullOrEmpty(_failureDetails)) builder.AppendLine(_failureDetails);
            return builder.ToString().Trim();
        }

        private void Repair()
        {
            _loadAttempted = false;
            _restartRequired = false;
            _loadFailed = false;
            _uiReloadTried = false;
            _uiLoadFailed = false;
            _runtimeFailure = false;
            _failureDetails = string.Empty;
            _installer.Start();
        }
    }
}
