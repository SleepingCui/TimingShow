using System.Text;

namespace TimingShow.Components
{
    internal static class ComponentNotice
    {
        internal static bool Suppressed
        {
            get { return ModContext.Settings != null && ModContext.Settings.SuppressUiMissingNotice; }
        }

        internal static string ProblemText()
        {
            if (Suppressed) return null;

            StringBuilder builder = new StringBuilder();
            ComponentInfo[] components = ComponentHost.All();
            for (int i = 0; i < components.Length; i++)
            {
                ComponentInfo info = components[i];
                if (info.Required || info.Loaded) continue;
                AppendLine(builder, string.Format(i18n.T("Component_NoticeFailed"), FileNameOf(info), info.Error));
            }

            string[] optional = ComponentHost.OptionalComponentIds;
            for (int i = 0; i < optional.Length; i++)
            {
                if (ComponentHost.Find(optional[i]) != null) continue;
                AppendLine(builder, string.Format(i18n.T("Component_NoticeMissing"), ComponentHost.DisplayFileName(optional[i])));
            }

            return builder.Length == 0 ? null : builder.ToString();
        }

        private static void AppendLine(StringBuilder builder, string line)
        {
            if (builder.Length > 0) builder.Append('\n');
            builder.Append(line);
        }

        private static string FileNameOf(ComponentInfo info)
        {
            return string.IsNullOrEmpty(info.FileName) ? ComponentHost.DisplayFileName(info.Id) : info.FileName;
        }
    }
}
