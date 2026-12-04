using System;
using System.IO;
using System.Text;
using TimingShow.Bootstrap;
using UnityModManagerNet;
using UnityEngine;

namespace TimingShow.UMM
{
    internal sealed class UiNoticePage
    {
        private const string ReleaseId = "TimingShow.Components";
        private const string LoaderFileName = "TimingShow.Loader.UMM.dll";

        private readonly UnityModManager.ModEntry _modEntry;
        private readonly string _baseDisplayName;
        private readonly string _componentsDirectory;
        private RepairInstaller _installer;
        private string _installerTarget;
        private bool _closed;
        private bool _reloadTried;
        private string _loadMessage = string.Empty;
        private GUIStyle _detailStyle;

        private UiNoticePage(UnityModManager.ModEntry modEntry)
        {
            _modEntry = modEntry;
            _baseDisplayName = string.IsNullOrEmpty(modEntry.Info.DisplayName) ? "TimingShow" : modEntry.Info.DisplayName;
            _componentsDirectory = Path.Combine(modEntry.Path, "Components");
        }

        public static void Start(UnityModManager.ModEntry modEntry)
        {
            if (TimingShow.ModEntry.ComponentsReady) return;
            UiNoticePage page = new UiNoticePage(modEntry);
            page.Begin();
        }

        private string TargetFile
        {
            get { return TimingShow.ModEntry.MissingComponentFile ?? RepairInstaller.UiFileName; }
        }

        private RepairInstaller Installer
        {
            get
            {
                string target = TargetFile;
                if (_installer != null && string.Equals(_installerTarget, target, StringComparison.OrdinalIgnoreCase)) return _installer;

                string repository = string.IsNullOrEmpty(_modEntry.Info.Repository) ? RepairInstaller.DefaultRepositoryUrl : _modEntry.Info.Repository;
                _installer = new RepairInstaller(
                    _componentsDirectory,
                    null,
                    false,
                    ReleaseId,
                    repository,
                    Path.Combine(_modEntry.Path, "Settings.json"),
                    Path.Combine(_modEntry.Path, "Update"),
                    LoaderFileName,
                    target,
                    message => _modEntry.Logger.Log("[components] " + message),
                    message => _modEntry.Logger.Error("[components] " + message));
                _installerTarget = target;
                return _installer;
            }
        }

        private void Begin()
        {
            _modEntry.Logger.Warning("[components] " + TargetFile + " is missing or failed to load: " + (TimingShow.ModEntry.MissingComponentDetail ?? TimingShow.ModEntry.UiLastError));
            _modEntry.Info.DisplayName = _baseDisplayName + " [component missing]";
            _modEntry.OnGUI = entry => Draw();
            _modEntry.OnSaveGUI = entry => TimingShow.ModEntry.SaveSettings();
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
                        _modEntry.Logger.Error("[components] Failed to enable TimingShow: " + e.Message);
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
                        _modEntry.Logger.Error("[components] Failed to disable TimingShow: " + e.Message);
                    }
                }
                return true;
            };
        }

        private void Draw()
        {
            Tick();
            GUILayout.Label(UiNoticeText.Title, DetailStyle);
            GUILayout.Label(StatusText(), DetailStyle);
            if (!string.IsNullOrEmpty(TimingShow.ModEntry.MissingComponentDetail)) GUILayout.Label(UiNoticeText.ProblemPrefix + TimingShow.ModEntry.MissingComponentDetail, DetailStyle);
            if (!string.IsNullOrEmpty(_loadMessage)) GUILayout.Label(_loadMessage, DetailStyle);
            DrawButtons();
        }

        private void DrawButtons()
        {
            GUILayout.BeginHorizontal();
            if (Installer.IsRunning)
            {
                if (GUILayout.Button(UiNoticeText.Cancel, GUILayout.Width(140f))) Installer.Cancel();
            }
            else
            {
                if (GUILayout.Button(UiNoticeText.Download, GUILayout.Width(200f))) Download();
                if (GUILayout.Button(UiNoticeText.Skip, GUILayout.Width(140f))) Skip();
            }

            GUILayout.FlexibleSpace();
            if (!string.IsNullOrEmpty(Installer.ErrorMessage) && GUILayout.Button(UiNoticeText.CopyError, GUILayout.Width(160f))) CopyError();
            GUILayout.EndHorizontal();
        }

        private void Download()
        {
            _reloadTried = false;
            _loadMessage = string.Empty;
            Installer.Start();
        }

        private void Tick()
        {
            if (_closed || _reloadTried) return;
            if (Installer.State != RepairState.ReadyToLoad) return;

            _reloadTried = true;
            if (!TimingShow.ModEntry.ReloadComponents())
            {
                _loadMessage = UiNoticeText.LoadFailed(TimingShow.ModEntry.MissingComponentFile ?? TimingShow.ModEntry.UiLastError);
                _reloadTried = false;
                return;
            }

            TimingShow.ModEntry.ReloadUi();
            _modEntry.Logger.Log("[components] " + TargetFile + " loaded.");
            Close();
        }

        private void Skip()
        {
            Installer.Cancel();
            _modEntry.Logger.Log("[components] Skipped for this session. TimingShow stays disabled.");
            Close();
        }

        private void Close()
        {
            if (_closed) return;
            _closed = true;
            _modEntry.Info.DisplayName = _baseDisplayName;
            ModBootstrap.Attach(_modEntry);
        }

        private void CopyError()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine(Installer.ErrorMessage);
            if (!string.IsNullOrEmpty(_loadMessage)) builder.AppendLine(_loadMessage);
            builder.AppendLine(TimingShow.ModEntry.UiLastError);
            GUIUtility.systemCopyBuffer = builder.ToString().Trim();
        }

        private string StatusText()
        {
            if (!string.IsNullOrEmpty(_loadMessage)) return _loadMessage;

            switch (Installer.State)
            {
                case RepairState.Checking:
                    return UiNoticeText.Checking;
                case RepairState.Downloading:
                    return UiNoticeText.Downloading(Installer.Progress);
                case RepairState.Verifying:
                    return UiNoticeText.Verifying;
                case RepairState.Installing:
                    return UiNoticeText.Installing;
                case RepairState.ReadyToLoad:
                    return UiNoticeText.Enabling;
                case RepairState.Failed:
                    return UiNoticeText.Failed(Installer.ErrorMessage);
                case RepairState.Cancelled:
                    return UiNoticeText.Cancelled;
                default:
                    return UiNoticeText.Body;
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
    }
}
