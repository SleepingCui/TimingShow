using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace TimingShow.HUD.LogGraphWindow
{
    public partial class LogGraphWindow
    {
        public interface ILogGraphPanelInteraction
        {
            void OnPanelPointerDown(PointerEventData eventData);
            void OnPanelDrag(PointerEventData eventData);
            void OnPanelPointerUp(PointerEventData eventData);
            void OnPanelPointerClick(PointerEventData eventData);
            void OnPanelPointerMove(PointerEventData eventData);
        }
        
        internal class LogGraphWindowPanel : MaskableGraphic,
            IPointerDownHandler, IDragHandler, IPointerUpHandler,
            IPointerClickHandler, IPointerMoveHandler,
            IPointerExitHandler
        {
            private ILogGraphPanelInteraction _dragProxy;
            private ILogGraphPanelInteraction _hoverProxy;
            private IPointerExitHandler _exitProxy;
            private bool _hovered;
            private bool _settingsHovered;
            private bool _settingsActive;
            private bool _statsAvailable;
            private bool _statsVisible;
            private bool _statsHovered;
            private int _statsActionCount = 2;
            private int _statsRowCount = BaseStatsRowCount;
            private int _statsActionHover = -1;
            private bool _statsNoClipActive;
            private bool _statsNormalFitActive;
            private bool _logListOpen;
            private bool _logListVisible;
            private bool _logListChipHovered;
            private int _logListHover = -1;
            private int _logListSelected = -1;
            private float _logListScroll;
            private bool _logSortHovered;
            private bool _logImportHovered;
            private bool _logSortOpen;

            protected override void Awake()
            {
                base.Awake();

                color = Color.white;       
                raycastTarget = true;     
                useLegacyMeshGeneration = false;
            }

            internal void SetDragProxy(ILogGraphPanelInteraction proxy)
            {
                _dragProxy = proxy;
            }

            internal void SetHoverProxy(ILogGraphPanelInteraction proxy, IPointerExitHandler exitProxy)
            {
                _hoverProxy = proxy;
                _exitProxy = exitProxy;
            }

            internal void SetHover(bool hovered)
            {
                if (_hovered == hovered) return;

                _hovered = hovered;
                SetVerticesDirty();
            }

            internal void SetSettingsHover(bool hovered)
            {
                if (_settingsHovered == hovered) return;

                _settingsHovered = hovered;
                SetVerticesDirty();
            }
            
            internal void SetSettingsActive(bool active)
            {
                if (_settingsActive == active) return;

                _settingsActive = active;
                SetVerticesDirty();
            }
            
            internal void SetStatsState(bool available, bool visible, int rowCount)
            {
                if (_statsAvailable == available && _statsVisible == visible && _statsRowCount == rowCount) return;

                _statsAvailable = available;
                _statsVisible = visible;
                _statsRowCount = rowCount;
                if (!visible) _statsActionHover = -1;
                SetVerticesDirty();
            }

            internal void SetStatsHover(bool hovered)
            {
                if (_statsHovered == hovered) return;

                _statsHovered = hovered;
                SetVerticesDirty();
            }

            internal void SetStatsActions(int count, bool noClipActive, bool normalFitActive)
            {
                if (_statsActionCount == count && _statsNoClipActive == noClipActive &&
                    _statsNormalFitActive == normalFitActive) return;

                _statsActionCount = count;
                _statsNoClipActive = noClipActive;
                _statsNormalFitActive = normalFitActive;
                SetVerticesDirty();
            }

            internal void SetStatsActionHover(int index)
            {
                if (_statsActionHover == index) return;

                _statsActionHover = index;
                SetVerticesDirty();
            }

            internal void SetLogListState(bool open, bool visible, int selectedIndex, float scroll)
            {
                if (_logListOpen == open && _logListVisible == visible &&
                    _logListSelected == selectedIndex && Mathf.Approximately(_logListScroll, scroll))
                {
                    return;
                }

                _logListOpen = open;
                _logListVisible = visible;
                _logListSelected = selectedIndex;
                _logListScroll = scroll;
                SetVerticesDirty();
            }

            internal void SetLogListHover(int index)
            {
                if (_logListHover == index) return;

                _logListHover = index;
                SetVerticesDirty();
            }

            internal void SetLogListChipHover(bool hovered)
            {
                if (_logListChipHovered == hovered) return;

                _logListChipHovered = hovered;
                SetVerticesDirty();
            }

            internal void SetLogSortHover(bool hovered)
            {
                if (_logSortHovered == hovered) return;

                _logSortHovered = hovered;
                SetVerticesDirty();
            }

            internal void SetLogImportHover(bool hovered)
            {
                if (_logImportHovered == hovered) return;

                _logImportHovered = hovered;
                SetVerticesDirty();
            }

            internal void SetLogSortOpen(bool open)
            {
                if (_logSortOpen == open) return;

                _logSortOpen = open;
                SetVerticesDirty();
            }
            
            internal void MarkDirty()
            {
                SetVerticesDirty();
            }


            public void OnPointerDown(PointerEventData eventData)
            {
                if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
                if (_dragProxy != null) _dragProxy.OnPanelPointerDown(eventData);
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
                if (_dragProxy != null) _dragProxy.OnPanelDrag(eventData);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
                if (_dragProxy != null) _dragProxy.OnPanelPointerUp(eventData);
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
                if (_dragProxy != null) _dragProxy.OnPanelPointerClick(eventData);
            }

            public void OnPointerMove(PointerEventData eventData)
            {
                if (eventData == null) return;

                if (_hoverProxy != null) _hoverProxy.OnPanelPointerMove(eventData);
                else RefreshHover(eventData.position);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (_exitProxy != null) _exitProxy.OnPointerExit(eventData);
                else
                {
                    SetHover(false);
                    SetSettingsHover(false);
                    SetStatsHover(false);
                    SetLogListChipHover(false);
                    SetLogSortHover(false);
                    SetLogImportHover(false);
                }
            }

            private void RefreshHover(Vector2 screenPosition)
            {
                RectTransform rt = rectTransform;
                if (rt == null) return;

                Vector2 local;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPosition, null, out local))
                {
                    SetHover(false);
                    SetSettingsHover(false);
                    SetStatsHover(false);
                    SetLogListChipHover(false);
                    SetLogSortHover(false);
                    SetLogImportHover(false);
                    return;
                }

                Rect rect = rt.rect;
                float size = Mathf.Min(CloseButtonSize, Mathf.Min(rect.width, rect.height));
                float maxX = rect.xMax - CloseButtonInset;
                float maxY = rect.yMax - ButtonInsetY;
                float minX = maxX - size;
                float minY = maxY - size;

                bool onClose = local.x >= minX && local.x <= maxX && local.y >= minY && local.y <= maxY;
                SetHover(onClose);

                float setMaxX = rect.xMax - CloseButtonInset - CloseButtonSize - ButtonGap;
                float setMaxY = rect.yMax - ButtonInsetY;
                float setMinX = setMaxX - SettingsButtonSize;
                float setMinY = setMaxY - SettingsButtonSize;
                bool onSettings = !onClose && local.x >= setMinX && local.x <= setMaxX
                    && local.y >= setMinY && local.y <= setMaxY;
                SetSettingsHover(onSettings);

                float statsMaxX = setMinX - ButtonGap;
                float statsMaxY = rect.yMax - ButtonInsetY;
                float statsMinX = statsMaxX - StatsButtonSize;
                float statsMinY = statsMaxY - StatsButtonSize;
                SetStatsHover(_statsAvailable && !onClose && !onSettings
                    && local.x >= statsMinX && local.x <= statsMaxX
                    && local.y >= statsMinY && local.y <= statsMaxY);

                float logMaxX = (_statsAvailable ? statsMinX : setMinX) - ButtonGap;
                float logMinX = logMaxX - LogListButtonSize;
                SetLogListChipHover(!onClose && !onSettings
                    && local.x >= logMinX && local.x <= logMaxX
                    && local.y >= setMinY && local.y <= setMaxY);

                Rect toolbar = LogListToolbarRect(rect.width, rect.height, _logListVisible);
                Rect searchRect, sortRect, importRect;
                LogListToolbarRectsCore(toolbar, UiScale, out searchRect, out sortRect, out importRect);
                SetLogSortHover(toolbar.width > 0f && sortRect.Contains(local));
                SetLogImportHover(toolbar.width > 0f && importRect.Contains(local));
            }
            
            protected override void OnRectTransformDimensionsChange()
            {
                base.OnRectTransformDimensionsChange();
                SetVerticesDirty();
            }
            
            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();

                Rect rect = rectTransform != null ? rectTransform.rect : new Rect(0f, 0f, 0f, 0f);
                float w = rect.width;
                float h = rect.height;
                if (w <= 0f || h <= 0f) return;

                float x0 = rect.xMin;
                float y0 = rect.yMin;
                float x1 = rect.xMax;
                float y1 = rect.yMax;
                float corner = Mathf.Min(LogRoundedRect.WindowRadius * UiScale, Mathf.Min(w, h) * 0.5f);
                int panelSegments = LogRoundedRect.SegmentsFor(corner);
                float titleBottom = Mathf.Max(y0, y1 - HeaderHeight);
                float pixel = Mathf.Max(1f, Mathf.Round(UiScale));

                Rect windowRect = new Rect(x0, y0, w, h);
                LogRoundedRect.DrawFilled(vh, windowRect, corner, PanelTopColor, PanelBottomColor,
                    panelSegments, 0f);

                if (y1 > titleBottom && w > 1f)
                {
                    Rect titleRect = new Rect(x0, titleBottom, w, y1 - titleBottom);
                    LogRoundedRect.DrawFilled(vh, titleRect, corner, corner, 0f, 0f,
                        TitleBarTopColor, TitleBarBottomColor, panelSegments, 0f);

                    float edge = Mathf.Max(1f, UiScale);
                    DrawQuad(vh, new Vector2(x0, titleBottom - edge), new Vector2(x1, titleBottom), HeaderEdgeColor);
                }

                LogRoundedRect.DrawBorder(vh, windowRect, corner, pixel, WindowBorderColor, panelSegments);

                float closeMaxX = x1 - CloseButtonInset;
                float closeMaxY = y1 - ButtonInsetY;
                float closeMinX = closeMaxX - CloseButtonSize;
                float closeMinY = closeMaxY - CloseButtonSize;
                if (closeMinX > x0 && closeMinY > y0)
                {
                    float closeCorner = ButtonCorner(CloseButtonSize);
                    int closeSegments = LogRoundedRect.SegmentsFor(closeCorner);
                    Rect closeRect = new Rect(closeMinX, closeMinY, CloseButtonSize, CloseButtonSize);
                    LogRoundedRect.DrawFilled(vh, closeRect, closeCorner,
                        _hovered ? CloseHoverColor : CloseNormalColor, _hovered ? CloseHoverColor : CloseNormalColor,
                        closeSegments, 0f);
                    LogRoundedRect.DrawBorder(vh, closeRect, closeCorner, pixel,
                        _hovered ? CloseHoverColor : LogGraphTheme.ChipBorder, closeSegments);

                    float iconSize = Mathf.Max(4f, CloseButtonSize - CloseGlyphInset * 2f);
                    Vector2 iconCenter = new Vector2((closeMinX + closeMaxX) * 0.5f, (closeMinY + closeMaxY) * 0.5f);
                    Color iconColor = _hovered ? LogGraphTheme.TextMain : IconColor;
                    LogGraphTheme.DrawClose(vh, iconCenter, iconSize, Mathf.Max(1f, CloseGlyphThickness), iconColor);
                }
                
                float setMaxX = closeMinX - ButtonGap;
                float setMaxY = y1 - ButtonInsetY;
                float setMinX = setMaxX - SettingsButtonSize;
                float setMinY = setMaxY - SettingsButtonSize;
                if (setMinX > x0 && setMinY > y0)
                {
                    Color setColor = _settingsActive ? SettingsButtonActiveColor
                        : (_settingsHovered ? SettingsButtonHoverColor : CloseNormalColor);
                    Color setEdge = _settingsActive ? LogGraphTheme.Accent
                        : (_settingsHovered ? LogGraphTheme.Border : LogGraphTheme.ChipBorder);
                    float setCorner = ButtonCorner(SettingsButtonSize);
                    int setSegments = LogRoundedRect.SegmentsFor(setCorner);
                    Rect setRect = new Rect(setMinX, setMinY, SettingsButtonSize, SettingsButtonSize);
                    LogRoundedRect.DrawFilled(vh, setRect, setCorner, setColor, setColor, setSegments, 0f);
                    LogRoundedRect.DrawBorder(vh, setRect, setCorner, pixel, setEdge, setSegments);

                    float iconWidth = Mathf.Max(4f, SettingsButtonSize - CloseGlyphInset * 2f);
                    Vector2 iconCenter = new Vector2((setMinX + setMaxX) * 0.5f, (setMinY + setMaxY) * 0.5f);
                    Color iconColor = _settingsActive || _settingsHovered ? LogGraphTheme.TextMain : IconColor;
                    LogGraphTheme.DrawSliders(vh, iconCenter, iconWidth, iconWidth * 0.66f,
                        Mathf.Max(1f, CloseGlyphThickness), iconColor);
                }

                float statsMaxX = setMinX - ButtonGap;
                float statsMaxY = y1 - ButtonInsetY;
                float statsMinX = statsMaxX - StatsButtonSize;
                float statsMinY = statsMaxY - StatsButtonSize;
                if (_statsAvailable)
                {
                    if (statsMinX > x0 && statsMinY > y0)
                    {
                        Color statsColor = _statsVisible ? SettingsButtonActiveColor
                            : (_statsHovered ? SettingsButtonHoverColor : CloseNormalColor);
                        Color statsEdge = _statsVisible ? LogGraphTheme.Accent
                            : (_statsHovered ? LogGraphTheme.Border : LogGraphTheme.ChipBorder);
                        float statsCorner = ButtonCorner(StatsButtonSize);
                        int statsSegments = LogRoundedRect.SegmentsFor(statsCorner);
                        Rect statsRect = new Rect(statsMinX, statsMinY, StatsButtonSize, StatsButtonSize);
                        LogRoundedRect.DrawFilled(vh, statsRect, statsCorner, statsColor, statsColor, statsSegments, 0f);
                        LogRoundedRect.DrawBorder(vh, statsRect, statsCorner, pixel, statsEdge, statsSegments);

                        float iconWidth = Mathf.Max(4f, StatsButtonSize - CloseGlyphInset * 2f);
                        Vector2 iconCenter = new Vector2((statsMinX + statsMaxX) * 0.5f, (statsMinY + statsMaxY) * 0.5f);
                        Color iconColor = _statsVisible || _statsHovered ? LogGraphTheme.TextMain : IconColor;
                        DrawBarChartIcon(vh, iconCenter, iconWidth, iconColor);
                    }
                }

                float logMaxX = (_statsAvailable ? statsMinX : setMinX) - ButtonGap;
                float logMaxY = statsMaxY;
                float logMinX = logMaxX - LogListButtonSize;
                float logMinY = logMaxY - LogListButtonSize;
                if (logMinX > x0 && logMinY > y0)
                {
                    Color logColor = _logListOpen ? SettingsButtonActiveColor
                        : (_logListChipHovered ? SettingsButtonHoverColor : CloseNormalColor);
                    Color logEdge = _logListOpen ? LogGraphTheme.Accent
                        : (_logListChipHovered ? LogGraphTheme.Border : LogGraphTheme.ChipBorder);
                    float logCorner = ButtonCorner(LogListButtonSize);
                    int logSegments = LogRoundedRect.SegmentsFor(logCorner);
                    Rect logRect = new Rect(logMinX, logMinY, LogListButtonSize, LogListButtonSize);
                    LogRoundedRect.DrawFilled(vh, logRect, logCorner, logColor, logColor, logSegments, 0f);
                    LogRoundedRect.DrawBorder(vh, logRect, logCorner, pixel, logEdge, logSegments);

                    float iconWidth = Mathf.Max(4f, LogListButtonSize - CloseGlyphInset * 2f);
                    Vector2 iconCenter = new Vector2((logMinX + logMaxX) * 0.5f, (logMinY + logMaxY) * 0.5f);
                    Color iconColor = _logListOpen || _logListChipHovered ? LogGraphTheme.TextMain : IconColor;
                    DrawListIcon(vh, iconCenter, iconWidth, iconColor);
                }
                
                Rect sidebar = SidebarRect(w, h, _statsVisible);
                if (sidebar.width > 0f && sidebar.height > 0f)
                {
                    float dividerThickness = Mathf.Max(1f, UiScale);
                    LogRoundedRect.DrawFilled(vh, sidebar, 0f, StatsPanelTopColor, StatsPanelBottomColor, 4, 0f);
                    DrawQuad(vh, new Vector2(sidebar.xMin, sidebar.yMin),
                        new Vector2(sidebar.xMin + dividerThickness, sidebar.yMax), StatsPanelBorderColor);

                    float rowHeaderHeight, rowsOffset, rowHeight, rowLabelHeight, rowValueHeight;
                    StatsRowMetrics(sidebar.height, _statsRowCount, out rowHeaderHeight, out rowsOffset, out rowHeight, out rowLabelHeight, out rowValueHeight);
                    
                    float headerLineY = sidebar.yMax - rowHeaderHeight;
                    if (headerLineY > sidebar.yMin + dividerThickness * 2f)
                    {
                        DrawQuad(vh, new Vector2(sidebar.xMin, headerLineY), new Vector2(sidebar.xMax, headerLineY + dividerThickness), StatsDividerColor);
                    }
                    
                    for (int i = 1; i < _statsRowCount; i++)
                    {
                        float lineY = headerLineY - i * rowHeight;
                        if (lineY <= sidebar.yMin + dividerThickness * 2f) break;
                        DrawQuad(vh, new Vector2(sidebar.xMin, lineY), new Vector2(sidebar.xMax, lineY + dividerThickness), StatsDividerColor);
                    }

                    Rect[] actions = StatsActionRects(sidebar, UiScale, _statsActionCount, _statsRowCount);
                    if (actions != null)
                    {
                        float actionsLineY = actions[0].yMax + BaseStatsActionTopGap * 0.5f * UiScale;
                        if (actionsLineY > sidebar.yMin + dividerThickness * 2f)
                        {
                            DrawQuad(vh, new Vector2(sidebar.xMin, actionsLineY),
                                new Vector2(sidebar.xMax, actionsLineY + dividerThickness), StatsDividerColor);
                        }

                        for (int i = 0; i < actions.Length; i++)
                        {
                            bool active = _statsActionCount > 2 &&
                                ((i == DistributionActionNormalFit && _statsNormalFitActive) ||
                                 (i == DistributionActionNoClip && _statsNoClipActive));
                            bool hovered = i == _statsActionHover;
                            Color fill = active ? LogGraphTheme.AccentSoft
                                : (hovered ? LogGraphTheme.RowHover : LogGraphTheme.ChipBackground);
                            Color edge = active ? LogGraphTheme.Accent : LogGraphTheme.ChipBorder;
                            float actionCorner = Mathf.Min(LogRoundedRect.ControlRadius, actions[i].height * 0.2f);
                            int segments = LogRoundedRect.SegmentsFor(actionCorner);
                            LogRoundedRect.DrawFilled(vh, actions[i], actionCorner, fill, fill, segments, 0f);
                            LogRoundedRect.DrawBorder(vh, actions[i], actionCorner, pixel, edge, segments);
                        }
                    }
                }
                
                Rect logColumn = LogListRect(w, h, _logListVisible);
                if (logColumn.width > 0f && logColumn.height > 0f)
                {
                    float dividerThickness = Mathf.Max(1f, UiScale);
                    LogRoundedRect.DrawFilled(vh, logColumn, 0f, StatsPanelTopColor, StatsPanelBottomColor, 4, 0f);
                    DrawQuad(vh, new Vector2(logColumn.xMax - dividerThickness, logColumn.yMin),
                        new Vector2(logColumn.xMax, logColumn.yMax), StatsPanelBorderColor);

                    float logTitleBottom = logColumn.yMax - LogListTitleHeight;
                    if (logTitleBottom > logColumn.yMin + dividerThickness * 2f)
                    {
                        DrawQuad(vh, new Vector2(logColumn.xMin, logTitleBottom - dividerThickness),
                            new Vector2(logColumn.xMax, logTitleBottom), StatsDividerColor);
                    }

                    Rect toolbar = LogListToolbarRect(w, h, _logListVisible);
                    if (toolbar.width > 0f && toolbar.height > 0f)
                    {
                        Rect searchRect, sortRect, importRect;
                        LogListToolbarRectsCore(toolbar, UiScale, out searchRect, out sortRect, out importRect);

                        float chipCorner = ButtonCorner(sortRect.height);
                        int chipSegments = LogRoundedRect.SegmentsFor(chipCorner);

                        Color sortFill = _logSortOpen ? SettingsButtonActiveColor
                            : (_logSortHovered ? SettingsButtonHoverColor : CloseNormalColor);
                        Color sortEdge = _logSortOpen ? LogGraphTheme.Accent
                            : (_logSortHovered ? LogGraphTheme.Border : LogGraphTheme.ChipBorder);
                        LogRoundedRect.DrawFilled(vh, sortRect, chipCorner, sortFill, sortFill, chipSegments, 0f);
                        LogRoundedRect.DrawBorder(vh, sortRect, chipCorner, pixel, sortEdge, chipSegments);
                        DrawSortIcon(vh, sortRect.center, Mathf.Max(4f, sortRect.width - CloseGlyphInset * 2f),
                            _logSortOpen || _logSortHovered ? LogGraphTheme.TextMain : IconColor);

                        Color importFill = _logImportHovered ? SettingsButtonHoverColor : CloseNormalColor;
                        Color importEdge = _logImportHovered ? LogGraphTheme.Border : LogGraphTheme.ChipBorder;
                        LogRoundedRect.DrawFilled(vh, importRect, chipCorner, importFill, importFill, chipSegments, 0f);
                        LogRoundedRect.DrawBorder(vh, importRect, chipCorner, pixel, importEdge, chipSegments);
                        DrawImportIcon(vh, importRect.center, Mathf.Max(4f, importRect.width - CloseGlyphInset * 2f),
                            _logImportHovered ? LogGraphTheme.TextMain : IconColor);
                    }

                    Rect rows = LogListRowsRect(w, h, _logListVisible);
                    if (rows.height > 0f)
                    {
                        int first = Mathf.RoundToInt(_logListScroll);
                        int visibleRows = Mathf.Clamp(Mathf.FloorToInt(rows.height / Mathf.Max(1f, LogListRowHeight)), 0, LogListMaxRows);
                        for (int i = 0; i < visibleRows; i++)
                        {
                            int index = first + i;
                            if (index == _logListSelected)
                            {
                                Rect highlight = LogListRowRect(rows, i, 0);
                                DrawQuad(vh, new Vector2(highlight.xMin, highlight.yMin),
                                    new Vector2(highlight.xMax, highlight.yMax), LogGraphTheme.AccentSoft);
                            }
                            else if (index == _logListHover)
                            {
                                Rect highlight = LogListRowRect(rows, i, 0);
                                DrawQuad(vh, new Vector2(highlight.xMin, highlight.yMin),
                                    new Vector2(highlight.xMax, highlight.yMax), LogGraphTheme.RowHover);
                            }
                        }
                    }
                }
                
                float gripThickness = Mathf.Max(1f, GripLineThickness);
                float gripMax = GripSize;
                Color grip = GripColor;
                DrawThickLine(vh, new Vector2(x1 - GripInset - gripMax * 0.375f, y0 + GripInset), new Vector2(x1 - GripInset, y0 + GripInset + gripMax * 0.375f), gripThickness, grip);
                DrawThickLine(vh, new Vector2(x1 - GripInset - gripMax * 0.6875f, y0 + GripInset), new Vector2(x1 - GripInset, y0 + GripInset + gripMax * 0.6875f), gripThickness, grip);
                DrawThickLine(vh, new Vector2(x1 - GripInset - gripMax, y0 + GripInset), new Vector2(x1 - GripInset, y0 + GripInset + gripMax), gripThickness, grip);
            }

            private static Color IconColor
            {
                get { return LogGraphTheme.TextMuted; }
            }

            private static void DrawListIcon(VertexHelper vh, Vector2 center, float width, Color color)
            {
                float thickness = Mathf.Max(1f, Mathf.Round(width * 0.11f));
                float spacing = Mathf.Max(thickness + 1f, width * 0.34f);
                float dot = Mathf.Max(1f, Mathf.Round(width * 0.16f));
                float left = center.x - width * 0.5f;
                float lineLeft = left + dot * 1.7f;
                float top = center.y + spacing;

                for (int i = 0; i < 3; i++)
                {
                    float rowCenter = top - i * spacing;
                    DrawQuad(vh, new Vector2(left, rowCenter - dot * 0.5f),
                        new Vector2(left + dot, rowCenter + dot * 0.5f), color);
                    DrawQuad(vh, new Vector2(lineLeft, rowCenter - thickness * 0.5f),
                        new Vector2(center.x + width * 0.5f, rowCenter + thickness * 0.5f), color);
                }
            }

            private static void DrawBarChartIcon(VertexHelper vh, Vector2 center, float width, Color color)
            {
                float thickness = Mathf.Max(1f, Mathf.Round(width * 0.13f));
                float spacing = Mathf.Max(thickness + 1f, width * 0.34f);
                float[] widths = { 1f, 0.66f, 0.36f };
                float top = center.y + spacing;

                for (int i = 0; i < widths.Length; i++)
                {
                    float rowCenter = top - i * spacing;
                    float left = center.x - width * 0.5f;
                    DrawQuad(vh, new Vector2(left, rowCenter - thickness * 0.5f),
                        new Vector2(left + Mathf.Max(thickness, width * widths[i]), rowCenter + thickness * 0.5f), color);
                }
            }
            
            private static void DrawSortIcon(VertexHelper vh, Vector2 center, float width, Color color)
            {
                float thickness = Mathf.Max(1f, Mathf.Round(width * 0.12f));
                float spacing = Mathf.Max(thickness + 1f, width * 0.30f);
                float left = center.x - width * 0.5f;
                float length = width * 0.62f;
                float[] ratios = { 1f, 0.68f, 0.36f };

                for (int i = 0; i < ratios.Length; i++)
                {
                    float rowCenter = center.y + spacing - i * spacing;
                    DrawQuad(vh, new Vector2(left, rowCenter - thickness * 0.5f),
                        new Vector2(left + Mathf.Max(thickness, length * ratios[i]), rowCenter + thickness * 0.5f), color);
                }

                float arrowX = center.x + width * 0.33f;
                DrawQuad(vh, new Vector2(arrowX - thickness * 0.5f, center.y - spacing * 0.95f),
                    new Vector2(arrowX + thickness * 0.5f, center.y + spacing * 1.05f), color);
                DrawThickLine(vh, new Vector2(arrowX - width * 0.13f, center.y - spacing * 0.30f),
                    new Vector2(arrowX, center.y - spacing * 0.98f), thickness, color);
                DrawThickLine(vh, new Vector2(arrowX + width * 0.13f, center.y - spacing * 0.30f),
                    new Vector2(arrowX, center.y - spacing * 0.98f), thickness, color);
            }

            private static void DrawImportIcon(VertexHelper vh, Vector2 center, float width, Color color)
            {
                float thickness = Mathf.Max(1f, Mathf.Round(width * 0.12f));
                float half = width * 0.5f;
                float top = center.y + half * 0.62f;
                float bottom = center.y - half * 0.10f;

                DrawQuad(vh, new Vector2(center.x - thickness * 0.5f, bottom),
                    new Vector2(center.x + thickness * 0.5f, top), color);
                DrawThickLine(vh, new Vector2(center.x - half * 0.36f, bottom + half * 0.36f),
                    new Vector2(center.x, bottom - half * 0.14f), thickness, color);
                DrawThickLine(vh, new Vector2(center.x + half * 0.36f, bottom + half * 0.36f),
                    new Vector2(center.x, bottom - half * 0.14f), thickness, color);
                DrawQuad(vh, new Vector2(center.x - half * 0.74f, center.y - half * 0.64f),
                    new Vector2(center.x + half * 0.74f, center.y - half * 0.64f + thickness), color);
            }

            private static float ButtonCorner(float size)
            {
                return Mathf.Min(LogRoundedRect.ControlRadius * UiScale, size * 0.25f);
            }

            private static void DrawQuad(VertexHelper vh, Vector2 min, Vector2 max, Color color)
            {
                if (max.x <= min.x || max.y <= min.y) return;

                int baseIndex = vh.currentVertCount;
                vh.AddVert(new Vector3(min.x, min.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(min.x, max.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(max.x, max.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(max.x, min.y, 0f), color, Vector2.zero);
                vh.AddTriangle(baseIndex, baseIndex + 1, baseIndex + 2);
                vh.AddTriangle(baseIndex, baseIndex + 2, baseIndex + 3);
            }

            private static void DrawThickLine(VertexHelper vh, Vector2 from, Vector2 to, float thickness, Color color)
            {
                float dx = to.x - from.x;
                float dy = to.y - from.y;
                float length = Mathf.Sqrt(dx * dx + dy * dy);
                if (length <= 0.0001f) return;

                Vector2 direction = new Vector2(dx / length, dy / length);
                Vector2 normal = new Vector2(-direction.y, direction.x) * (thickness * 0.5f);

                int baseIndex = vh.currentVertCount;
                vh.AddVert(new Vector3(from.x - normal.x, from.y - normal.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(from.x + normal.x, from.y + normal.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(to.x + normal.x, to.y + normal.y, 0f), color, Vector2.zero);
                vh.AddVert(new Vector3(to.x - normal.x, to.y - normal.y, 0f), color, Vector2.zero);
                vh.AddTriangle(baseIndex, baseIndex + 1, baseIndex + 2);
                vh.AddTriangle(baseIndex, baseIndex + 2, baseIndex + 3);
            }
        }
    }
}
