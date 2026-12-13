using TimingShow.Logging;

namespace TimingShow.Ui
{
    public interface ITimingShowUiModule
    {
        void Initialize();

        void SetEnabled(bool enabled);

        bool SuppressReportHotkey { get; }

        bool IsCapturingKey { get; }

        bool IsLogGraphOpen { get; }

        bool OpenLogGraph(TimingLogData data);

        void CloseLogGraph();

        void EnsureEditorPanel();

        void DestroyEditorPanel();

        void DrawSettingsPage();
    }
}
