using UnityEngine;

namespace TimingShow.Options
{
    internal static class NewUIComponentBanner
    {
        private const float Height = 44f;
        private const float IconSize = 20f;
        private const float ButtonHeight = 24f;
        private const float ButtonGap = 6f;
        private const float Padding = 12f;

        internal static void Draw()
        {
            string text = TimingShow.Components.ComponentNotice.ProblemText();
            if (text == null) return;

            Rect row = NewUIWidgets.Row(Height);
            Color fill = NewUISkin.Lighten(Color.Lerp(NewUISkin.PanelAlt, NewUISkin.Error, 0.12f), 0.02f);
            NewUISkin.DrawBorder(row, 8f, 1f, NewUISkin.ErrorBorder, fill);

            Rect iconRect = new Rect(row.x + Padding, row.y + (Height - IconSize) * 0.5f, IconSize, IconSize);
            Texture2D icon = NewUISkin.StatusErrorIcon;
            if (icon != null) GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit, true);

            float buttonY = row.y + (Height - ButtonHeight) * 0.5f;
            float textRight = row.xMax - Padding;
            float reloadWidth = NewUISkin.LabelStyle.CalcSize(new GUIContent(i18n.T("Btn_ComponentReload"))).x + 24f;
            float dismissWidth = NewUISkin.LabelStyle.CalcSize(new GUIContent(i18n.T("Btn_ComponentDismiss"))).x + 24f;

            Rect dismissRect = new Rect(textRight - dismissWidth, buttonY, dismissWidth, ButtonHeight);
            if (NewUIWidgets.ButtonAt(dismissRect, i18n.T("Btn_ComponentDismiss")))
            {
                ModContext.Settings.SuppressUiMissingNotice = true;
                ModEntry.SaveSettings();
            }

            Rect reloadRect = new Rect(dismissRect.x - ButtonGap - reloadWidth, buttonY, reloadWidth, ButtonHeight);
            if (NewUIWidgets.ButtonAt(reloadRect, i18n.T("Btn_ComponentReload")))
                TimingShow.Components.ComponentActions.ReloadAll();

            float textX = iconRect.xMax + 10f;
            GUI.Label(new Rect(textX, row.y + (Height - 18f) * 0.5f, Mathf.Max(20f, reloadRect.x - ButtonGap - textX), 18f), text, NewUISkin.LabelStyle);
            NewUIWidgets.Space(2f);
        }
    }
}
