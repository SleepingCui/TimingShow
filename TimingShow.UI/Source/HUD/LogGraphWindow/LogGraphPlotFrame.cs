using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD.LogGraphWindow
{
    internal sealed class LogGraphPlotFrame : MaskableGraphic
    {
        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 2f || rect.height <= 2f) return;

            LogRoundedRect.DrawBorder(vh, new Rect(rect.xMin + 0.5f, rect.yMin + 0.5f, rect.width - 1f, rect.height - 1f),
                0f, 1f, LogGraphTheme.Border);
        }
    }
}
