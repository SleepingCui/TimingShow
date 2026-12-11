using System;
using System.IO;
using System.Text;
using MelonLoader;
using TimingShow.Bootstrap;
using UnityEngine;

namespace TimingShow.Melon
{
    internal sealed class UiNoticePage
    {
        private const string ReleaseId = "TimingShow.Melon";
        private const string LoaderFileName = "TimingShow.Loader.Melon.dll";
        private const string SettingsFileName = "Settings.json";
        private const int WindowId = 7331002;
        private const float WindowWidth = 720f;
        private const float WindowHeight = 320f;

        private readonly string _baseDisplayName;
        private readonly string _modPath;
        private readonly string _corePath;
        private readonly string _pluginsDirectory;
        private readonly string _settingsPath;
        private readonly string _updateRoot;
        private RepairInstaller _installer;
        private bool _reloadTried;
        private string _loadMessage = string.Empty;
        private bool _finished;
        private Rect _windowRect = new Rect(120f, 100f, WindowWidth, WindowHeight);
        private GUIStyle _detailStyle;

        public UiNoticePage(string modPath, string corePath, string userDataDirectory, string pluginsDirectory, string displayName)
        {
            _baseDisplayName = string.IsNullOrEmpty(displayName) ? "TimingShow" : displayName;
            _modPath = modPath;
            _corePath = corePath;
            _pluginsDirectory = pluginsDirectory;
            _settingsPath = Path.Combine(userDataDirectory, "TimingShow", SettingsFileName);
            _updateRoot = Path.Combine(userDataDirectory, "TimingShow", "Update");
            MelonLogger.Warning("[TimingShow] [ui] " + TargetFile + " is missing or failed to load: " + ErrorText());
        }

        public bool Finished
        {
            get { return _finished; }
        }

        private string TargetFile
        {
            get { return RepairInstaller.UiFileName; }
        }

        private RepairInstaller Installer
        {
            get
            {
                if (_installer != null) return _installer;

                _installer = new RepairInstaller(
                    _modPath,
                    _corePath,
                    _pluginsDirectory,
                    true,
                    ReleaseId,
                    null,
                    _settingsPath,
                    _updateRoot,
                    LoaderFileName,
                    TargetFile,
                    message => MelonLogger.Msg("[TimingShow] [ui] " + message),
                    message => MelonLogger.Error("[TimingShow] [ui] " + message));
                return _installer;
            }
        }

        public void OnGUI()
        {
            Tick();
            _windowRect.x = Mathf.Clamp(_windowRect.x, 0f, Mathf.Max(0f, Screen.width - _windowRect.width));
            _windowRect.y = Mathf.Clamp(_windowRect.y, 0f, Mathf.Max(0f, Screen.height - _windowRect.height));
            _windowRect = GUILayout.Window(WindowId, _windowRect, DrawWindow, _baseDisplayName + " - UI missing", GUILayout.Width(WindowWidth), GUILayout.Height(WindowHeight));
        }

        private void DrawWindow(int id)
        {
            GUILayout.Label(UiNoticeText.Title, DetailStyle);
            GUILayout.Label(StatusText(), DetailStyle);
            string error = ErrorText();
            if (!string.IsNullOrEmpty(error)) GUILayout.Label(UiNoticeText.ProblemPrefix + error, DetailStyle);
            if (!string.IsNullOrEmpty(_loadMessage)) GUILayout.Label(_loadMessage, DetailStyle);
            DrawButtons();
            GUI.DragWindow(new Rect(0f, 0f, _windowRect.width, 20f));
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
            if (_reloadTried || Installer.State != RepairState.ReadyToLoad) return;
            // Load on Repaint so the new UI's first DrawSettingsPage starts on the next Layout.
            if (Event.current.type != EventType.Repaint) return;

            _reloadTried = true;
            if (!TimingShow.ModEntry.ReloadUi())
            {
                _loadMessage = UiNoticeText.LoadFailed(ErrorText());
                _reloadTried = false;
                return;
            }

            MelonLogger.Msg("[TimingShow] [ui] " + TargetFile + " loaded.");
            _finished = true;
        }

        private void Skip()
        {
            Installer.Cancel();
            MelonLogger.Msg("[TimingShow] [ui] Skipped for this session. TimingShow runs without the new settings UI.");
            _finished = true;
        }

        private void CopyError()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine(Installer.ErrorMessage);
            if (!string.IsNullOrEmpty(_loadMessage)) builder.AppendLine(_loadMessage);
            builder.AppendLine(TimingShow.ModEntry.UiLastError);
            GUIUtility.systemCopyBuffer = builder.ToString().Trim();
        }

        private static string ErrorText()
        {
            return TimingShow.ModEntry.UiLastError ?? (RepairInstaller.UiFileName + " not found");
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
