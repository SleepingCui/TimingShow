using System.Globalization;
using TimingShow.Bridge;
using UnityEngine;

namespace TimingShow.Options
{
    public static class LiveStatusText
    {
        public static string Build(LiveHitServer.Status status, bool enabled)
        {
            if (!enabled) return string.Empty;
            if (!status.Running)
                return string.IsNullOrEmpty(status.LastError) ? i18n.T("Status_LiveStopped") : i18n.T("Status_LiveError") + status.LastError;

            string endpoint = (string.IsNullOrEmpty(status.Host) ? LiveHitServer.DefaultAddress : status.Host) + ":" + status.Port;
            return string.Format(CultureInfo.InvariantCulture, i18n.T("Status_LiveListening"), endpoint)
                + " · " + string.Format(CultureInfo.InvariantCulture, i18n.T("Status_LiveClients"), status.Clients);
        }

        public static Color StatusColor(LiveHitServer.Status status)
        {
            return status.Running ? new Color(0.333f, 1f, 0.333f) : new Color(1f, 0.333f, 0.333f);
        }

        public static string Html(LiveHitServer.Status status, bool enabled)
        {
            string text = Build(status, enabled);
            if (text.Length == 0) return string.Empty;
            return "<color=#" + ColorUtility.ToHtmlStringRGB(StatusColor(status)) + "> (" + text + ")</color>";
        }
    }
}
