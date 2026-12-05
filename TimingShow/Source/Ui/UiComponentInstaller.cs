using System.IO;
using TimingShow.Bootstrap;

namespace TimingShow.Ui
{
    internal static class UiComponentInstaller
    {
        private const string MelonReleaseId = "TimingShow.Melon";
        private const string UmmReleaseId = "TimingShow";
        private const string MelonLoaderFileName = "TimingShow.Loader.Melon.dll";
        private const string UmmLoaderFileName = "TimingShow.Loader.UMM.dll";

        private static RepairInstaller _installer;
        private static string _lastError = string.Empty;

        public static bool IsRunning
        {
            get { return _installer != null && _installer.IsRunning; }
        }

        public static float Progress
        {
            get { return _installer == null ? 0f : _installer.Progress; }
        }

        public static string LastError
        {
            get { return _lastError; }
        }

        public static void Start()
        {
            if (IsRunning) return;

            _lastError = string.Empty;
            _installer = new RepairInstaller(
                string.IsNullOrEmpty(ModContext.LoaderPath) ? ModContext.ModPath : ModContext.LoaderPath,
                ModContext.ModPath,
                null,
                ModContext.IsMelon,
                ModContext.IsMelon ? MelonReleaseId : UmmReleaseId,
                null,
                Path.Combine(ModContext.ModPath, "Settings.json"),
                Path.Combine(ModContext.DataDirectory, "UiRepair"),
                ModContext.IsMelon ? MelonLoaderFileName : UmmLoaderFileName,
                RepairInstaller.UiFileName,
                message => ModContext.Logger?.Log(message),
                message => ModContext.Logger?.Error(message));
            _installer.Start();
        }

        public static void Poll()
        {
            if (_installer == null) return;

            if (_installer.State == RepairState.ReadyToLoad)
            {
                _installer = null;
                ModEntry.ReloadUi();
                return;
            }

            if (_installer.State == RepairState.Failed) _lastError = _installer.ErrorMessage;
            else if (_installer.State == RepairState.Cancelled) _lastError = string.Empty;
        }
    }
}
