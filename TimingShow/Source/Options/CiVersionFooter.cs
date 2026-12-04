using UnityEngine;

namespace TimingShow.Options
{
    internal static class CiVersionFooter
    {
        internal static void Draw()
        {
#if CI_VERSION
            GUILayout.Space(6f);
            GUILayout.Label("Commit " + CiBuildInfo.CommitHash + " | Build " + CiBuildInfo.BuildTime, Style, GUILayout.ExpandWidth(true));
#endif
        }

#if CI_VERSION
        private static GUIStyle _style;

        private static GUIStyle Style
        {
            get
            {
                int fontSize = Mathf.Max(9, GUI.skin.label.fontSize - 3);
                if (_style == null || _style.fontSize != fontSize)
                {
                    _style = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleRight,
                        richText = false,
                        wordWrap = false,
                        fontSize = fontSize
                    };
                    _style.normal.textColor = new Color(0.55f, 0.55f, 0.55f, 1f);
                }
                return _style;
            }
        }
#endif
    }
}
