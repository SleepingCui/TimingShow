using TimingShow.HUD.LogGraphSettingsUI;
using TimingShow.HUD.LogGraphWindow;
using TimingShow.LevelEditor;
using TimingShow.Logging;
using TimingShow.Options;

namespace TimingShow.Ui
{
    public sealed class TimingShowUiModule : ITimingShowUiModule
    {
        private bool _enabled;

        public void Initialize()
        {
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            if (enabled)
            {
                EditorHitMarkerController.EnsureHost();
                return;
            }

            LogGraphWindow.Close();
            EditorHitMarkerController.DestroyHost();
        }

        public bool SuppressReportHotkey
        {
            get { return LogGraphSettingsUI.SuppressReportHotkey; }
        }

        public bool IsCapturingKey
        {
            get { return NewUIWidgets.IsCapturingKey; }
        }

        public bool IsLogGraphOpen
        {
            get { return LogGraphWindow.IsOpen; }
        }

        public bool OpenLogGraph(TimingLogData data)
        {
            return LogGraphWindow.Open(data);
        }

        public void CloseLogGraph()
        {
            LogGraphWindow.Close();
        }

        public void EnsureEditorPanel()
        {
            if (_enabled) EditorHitMarkerController.EnsureHost();
        }

        public void DestroyEditorPanel()
        {
            EditorHitMarkerController.DestroyHost();
        }

        public void DrawSettingsPage()
        {
            NewUIOptions.Draw();
        }
    }
}
