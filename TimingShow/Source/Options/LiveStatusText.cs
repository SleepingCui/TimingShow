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

            string text = string.Format(CultureInfo.InvariantCulture, i18n.T("Status_LiveListening"), "127.0.0.1:" + status.Port)
                + " · " + string.Format(CultureInfo.InvariantCulture, i18n.T("Status_LiveClients"), status.Clients);
            if (!status.HasSession) return text + " · " + i18n.T("Status_LiveWaiting");
            if (status.SessionEnded) return text + " · " + i18n.T("Status_LiveEnded");
            return text + " · " + string.Format(CultureInfo.InvariantCulture, i18n.T("Status_LiveHits"), status.Session, status.Hits);
        }

        public static Color StatusColor(LiveHitServer.Status status)
        {
            if (!status.Running) return new Color(1f, 0.333f, 0.333f);
            if (status.SessionEnded) return new Color(0.333f, 0.8f, 1f);
            return new Color(0.333f, 1f, 0.333f);
        }

        public static string Html(LiveHitServer.Status status, bool enabled)
        {
            string text = Build(status, enabled);
            if (text.Length == 0) return string.Empty;
            return "<color=#" + ColorUtility.ToHtmlStringRGB(StatusColor(status)) + "> (" + text + ")</color>";
        }
    }
}
