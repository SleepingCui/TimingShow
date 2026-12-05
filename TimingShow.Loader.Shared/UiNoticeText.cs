using System.Globalization;

namespace TimingShow.Bootstrap
{
    internal static class UiNoticeText
    {
        public const string Title = "The TimingShow UI component is missing";

        public const string Body = "The new settings page needs this file. Download it to repair the installation, or keep using the legacy settings page.";

        public const string ProblemPrefix = "Missing or broken UI component: ";

        public const string Download = "Download UI component";

        public const string Skip = "Keep using the legacy settings page";

        public const string Cancel = "Cancel";

        public const string CopyError = "Copy error";

        public const string Checking = "Checking for updates...";

        public const string Verifying = "Verifying the download...";

        public const string Installing = "Installing the UI component...";

        public const string Enabling = "Loading the UI component...";

        public const string Cancelled = "The download was cancelled.";

        public static string Downloading(float progress)
        {
            return "Downloading the UI component " + (progress * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        public static string Failed(string error)
        {
            return "Download failed: " + error;
        }

        public static string LoadFailed(string error)
        {
            return "The UI component was installed but failed to load: " + error;
        }
    }
}
