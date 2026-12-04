using System.Globalization;

namespace TimingShow.Bootstrap
{
    internal static class UiNoticeText
    {
        public const string Title = "A required TimingShow component is missing";

        public const string Body = "TimingShow cannot start without this component. Download it to repair the installation, or continue with the mod disabled.";

        public const string ProblemPrefix = "Missing or broken component: ";

        public const string Download = "Download component";

        public const string Skip = "Continue with the mod disabled";

        public const string Cancel = "Cancel";

        public const string CopyError = "Copy error";

        public const string Checking = "Checking for updates...";

        public const string Verifying = "Verifying the download...";

        public const string Installing = "Installing the component...";

        public const string Enabling = "Loading the component...";

        public const string Cancelled = "The download was cancelled.";

        public static string Downloading(float progress)
        {
            return "Downloading the component " + (progress * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        public static string Failed(string error)
        {
            return "Download failed: " + error;
        }

        public static string LoadFailed(string error)
        {
            return "The component was installed but failed to load: " + error;
        }
    }
}
