using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using TimingShow.Logging;
using TimingShow.LevelEditor;
using GraphSettingsUI = TimingShow.HUD.LogGraphSettingsUI.LogGraphSettingsUI;

namespace TimingShow.HUD.LogGraphWindow
{
    public partial class LogGraphWindow : MonoBehaviour, LogGraphWindow.ILogGraphPanelInteraction, IPointerExitHandler, ILogGraphSettingsHost
    {
        private const string RootObjectName = "TimingShow_LogGraphCanvas";
        private const string WindowObjectName = "LogGraphWindow";
        private const string GraphContainerObjectName = "GraphContainer";
        private const string PlotAreaObjectName = "PlotArea";
        private const string GraphAreaObjectName = "GraphArea";
        private const string PlotFrameObjectName = "PlotFrame";
        private const string DistributionAreaObjectName = "DistributionArea";
        private const string XaccAreaObjectName = "XaccArea";
        private const string DeltaAreaObjectName = "DeltaArea";
        private const string RollingAreaObjectName = "RollingArea";
        private const string ReturnAreaObjectName = "ReturnArea";
        private const string ComboAreaObjectName = "ComboArea";
        private const string AcfAreaObjectName = "AcfArea";
        private const string OverviewAreaObjectName = "OverviewArea";
        private const string SegmentedAreaObjectName = "SegmentedArea";
        private const string StabilityAreaObjectName = "StabilityArea";
        private const string FatigueAreaObjectName = "FatigueArea";

        private const int CanvasSortingOrder = 320;

        private const string TitleSeparator = " · ";
        
        private const float DefaultWindowWidth = 1440f;
        private const float DefaultWindowHeight = 670f;
        private const float MinWindowWidth = 480f;
        private const float MinWindowHeight = 260f;
        private const float MaxWindowWidth = 1920f;
        private const float MaxWindowHeight = 1080f;
        
        private const float BaseHeaderHeight = 26f;
        private const float BaseHeaderPadding = 3f;
        private const float BaseBorderThickness = 0f;
        private const float BaseContentInset = 8f;
        private const float BaseHeaderInset = 10f;
        private const float BaseTitleLeftPadding = BaseHeaderInset;
        private const float BaseSecondaryTitleFontSize = 10f;
        private const float BaseMetaFontSize = 9.5f;
        private const float BaseMetaWidth = 168f;
        private const float BaseTitleMetaGap = 8f;
        private const float BaseCloseButtonSize = 19f;
        private const float BaseCloseButtonInset = 3f;
        private const float BaseCloseGlyphThickness = 1.2f;
        private const float BaseCloseGlyphInset = 5f;
        private const float BaseSettingsButtonSize = 19f;
        private const float BaseStatsButtonSize = 19f;
        private const float BaseButtonGap = 2f;
        private const float BaseGripSize = 11f;
        private const float BaseGripInset = 4f;
        private const float BaseGripLineThickness = 1f;
        private const float BaseTitleFontSize = 12.5f;
        private const float BaseStatsRatio = 0.16f;
        private const float BaseStatsMinWidth = 100f;
        private const float BaseStatsLabelFontSize = 9.5f;
        private const float BaseStatsValueFontSize = 14f;
        private const float BaseStatsHeaderHeight = 19f;
        private const float BaseStatsRowHeight = 40f;
        private const float BaseStatsActionHeight = 22f;
        private const float BaseStatsActionGap = 3f;
        private const float BaseStatsActionInset = 4f;
        private const float BaseStatsActionTopGap = 8f;
        private const float BaseLogListRatio = 0.18f;
        private const float BaseLogListMinWidth = 150f;
        private const float BaseLogListButtonSize = 19f;
        private const float BaseLogListTitleHeight = 22f;
        private const float BaseLogListRowHeight = 34f;
        private const float BaseLogListPadding = 4f;
        private const float BaseLogListGap = 8f;
        private const float BaseLogListSearchHeight = 24f;
        private const float BaseLogListActionSize = 20f;
        private const float BaseLogListActionGap = 4f;
        private const int LogListMaxRows = 40;
        private const float BaseGraphPadding = 0f;
        private const float BaseChartPadding = 0f;
        private const float BaseAxisGutterLeft = 62f;
        private const float BaseAxisGutterRight = 80f;
        private const float BaseAxisGutterBottom = 24f;
        private const float BaseAxisGutterTop = 10f;
        private const float BaseAxisLabelGap = 5f;
        private const float BaseAxisLabelMargin = 2.5f;
        private const float TextLineRatio = 1.35f;

        private const float OpenAnimDuration = 0.18f;
        private const float OpenAnimStartScale = 0.94f;
        
        private static float UiScale
        {
            get
            {
                Settings settings = ModContext.Settings;
                return settings != null ? Mathf.Clamp(settings.LogGraph_UIScale, 0.75f, 3f) : 1.25f;
            }
        }

        private static float HeaderHeight => BaseHeaderHeight * UiScale;
        private static float HeaderPadding => BaseHeaderPadding * UiScale;
        private static float BorderThickness => BaseBorderThickness * UiScale;
        private static float ContentInset => BaseContentInset * UiScale;
        private static float HeaderInset => BaseHeaderInset * UiScale;
        private static float TitleLeftPadding => BaseTitleLeftPadding * UiScale;
        private static float TitleFontSize => BaseTitleFontSize * UiScale;
        private static float SecondaryTitleFontSize => BaseSecondaryTitleFontSize * UiScale;
        private static float MetaFontSize => BaseMetaFontSize * UiScale;
        private static float MetaWidth => BaseMetaWidth * UiScale;
        private static float TitleMetaGap => BaseTitleMetaGap * UiScale;
        private static float CloseButtonSize => BaseCloseButtonSize * UiScale;
        private static float CloseButtonInset => BaseCloseButtonInset * UiScale;
        private static float ButtonInsetY => Mathf.Max(0f, (HeaderHeight - CloseButtonSize) * 0.5f);
        private static float CloseGlyphThickness => BaseCloseGlyphThickness * UiScale;
        private static float CloseGlyphInset => BaseCloseGlyphInset * UiScale;
        private static float SettingsButtonSize => BaseSettingsButtonSize * UiScale;
        private static float StatsButtonSize => BaseStatsButtonSize * UiScale;
        private static float LogListButtonSize => BaseLogListButtonSize * UiScale;
        private static float LogListTitleHeight => BaseLogListTitleHeight * UiScale;
        private static float LogListRowHeight => BaseLogListRowHeight * UiScale;
        private static float LogListPadding => BaseLogListPadding * UiScale;
        private static float LogListGap => BaseLogListGap * UiScale;
        private static float LogListSearchHeight => BaseLogListSearchHeight * UiScale;
        private static float LogListActionSize => BaseLogListActionSize * UiScale;
        private static float LogListActionGap => BaseLogListActionGap * UiScale;
        private static float ButtonGap => BaseButtonGap * UiScale;
        private static float GripSize => BaseGripSize * UiScale;
        private static float GripInset => BaseGripInset * UiScale;
        private static float GripLineThickness => BaseGripLineThickness * UiScale;
        private static float StatsPanelGap => BaseButtonGap * UiScale;
        private static float StatsLabelFontSize => BaseStatsLabelFontSize * UiScale;
        private static float StatsValueFontSize => BaseStatsValueFontSize * UiScale;
        private static float StatsHeaderHeight => BaseStatsHeaderHeight * UiScale;
        private static float StatsRowHeight => BaseStatsRowHeight * UiScale;
        private static float StatsActionHeight => BaseStatsActionHeight * UiScale;
        private static float StatsActionGap => BaseStatsActionGap * UiScale;
        private static float StatsActionInset => BaseStatsActionInset * UiScale;
        private static float StatsActionTopGap => BaseStatsActionTopGap * UiScale;
        private static float GraphPadding => BaseGraphPadding * UiScale;
        private static float ChartPadding => BaseChartPadding * UiScale;
        private static float AxisGutterLeft => BaseAxisGutterLeft * UiScale;
        private static float AxisGutterRight => BaseAxisGutterRight * UiScale;
        private static float AxisGutterBottom => BaseAxisGutterBottom * UiScale;
        private static float AxisGutterTop => BaseAxisGutterTop * UiScale;
        private static float AxisLabelGap => BaseAxisLabelGap * UiScale;
        private static float AxisLabelMargin => BaseAxisLabelMargin * UiScale;
        private static float TitleRightPadding => CloseButtonSize + SettingsButtonSize + StatsButtonSize + LogListButtonSize + CloseButtonInset * 3f + ButtonGap * 3f;
        
        private static float ContentWidth(float windowWidth) => Mathf.Max(0f, windowWidth - ContentInset * 2f);
        
        private static float ContentHeight(float windowHeight) =>
            Mathf.Max(0f, windowHeight - HeaderHeight - ContentInset * 2f);
        

        private const int StatsRowCount = 8;
        private const int BaseStatsRowCount = 4;
        private const int StabilityStatsRowCount = 3;
        private const int StatsActionMax = 4;
        private const int DistributionActionNormalFit = 0;
        private const int DistributionActionImport = 1;
        private const int DistributionActionResetScale = 2;
        private const int DistributionActionNoClip = 3;

        private static int StatsRowCountFor(GraphView view) =>
            view == GraphView.Distribution ? StatsRowCount : view == GraphView.Stability ? StabilityStatsRowCount : BaseStatsRowCount;

        private int ActiveStatsRowCount => StatsRowCountFor(_view);
        
        private static Rect HeaderRect(float windowWidth, float windowHeight) => new Rect(0f, Mathf.Max(0f, windowHeight - HeaderHeight), Mathf.Max(0f, windowWidth), HeaderHeight);
        private static Rect ContentRect(float windowWidth, float windowHeight) => ContentRectCore(windowWidth, windowHeight, UiScale);

        internal static Rect ContentRectCore(float windowWidth, float windowHeight, float uiScale)
        {
            float inset = BaseContentInset * uiScale;
            float width = Mathf.Max(0f, windowWidth - inset * 2f);
            float height = Mathf.Max(0f, windowHeight - BaseHeaderHeight * uiScale - inset * 2f);
            return new Rect(inset, inset, width, height);
        }
        
        private static float StatsColumnWidth(float windowWidth, bool visible) => StatsColumnWidthCore(windowWidth, UiScale, visible);

        internal static float StatsColumnWidthCore(float windowWidth, float uiScale, bool visible)
        {
            if (!visible) return 0f;

            float contentWidth = Mathf.Max(0f, windowWidth - BaseContentInset * uiScale * 2f);
            float min = BaseStatsMinWidth * uiScale;
            float max = Mathf.Max(min, contentWidth * 0.28f);
            return Mathf.Clamp(contentWidth * BaseStatsRatio, min, max);
        }

        private static float LogListWidth(float windowWidth, bool visible) => LogListWidthCore(windowWidth, UiScale, visible);

        internal static float LogListWidthCore(float windowWidth, float uiScale, bool visible)
        {
            if (!visible) return 0f;

            float contentWidth = Mathf.Max(0f, windowWidth - BaseContentInset * uiScale * 2f);
            float min = BaseLogListMinWidth * uiScale;
            float max = Mathf.Max(min, contentWidth * 0.30f);
            return Mathf.Clamp(contentWidth * BaseLogListRatio, min, max);
        }

        private static Rect LogListRect(float windowWidth, float windowHeight, bool visible) =>
            LogListRectCore(windowWidth, windowHeight, UiScale, visible);

        internal static Rect LogListRectCore(float windowWidth, float windowHeight, float uiScale, bool visible)
        {
            if (!visible) return new Rect(0f, 0f, 0f, 0f);

            Rect content = ContentRectCore(windowWidth, windowHeight, uiScale);
            return new Rect(content.x, content.y, LogListWidthCore(windowWidth, uiScale, true), content.height);
        }

        private static Rect LogListRowsRect(float windowWidth, float windowHeight, bool visible) =>
            LogListRowsRectCore(windowWidth, windowHeight, UiScale, visible);

        internal static Rect LogListRowsRectCore(float windowWidth, float windowHeight, float uiScale, bool visible)
        {
            Rect column = LogListRectCore(windowWidth, windowHeight, uiScale, visible);
            if (column.width <= 0f || column.height <= 0f) return new Rect(0f, 0f, 0f, 0f);

            float pad = BaseLogListPadding * uiScale;
            float title = BaseLogListTitleHeight * uiScale;
            float toolbar = BaseLogListSearchHeight * uiScale;
            return new Rect(column.x + pad, column.y + pad,
                Mathf.Max(1f, column.width - pad * 2f), Mathf.Max(1f, column.height - title - toolbar - pad * 3f));
        }

        private static Rect LogListToolbarRect(float windowWidth, float windowHeight, bool visible) =>
            LogListToolbarRectCore(windowWidth, windowHeight, UiScale, visible);

        internal static Rect LogListToolbarRectCore(float windowWidth, float windowHeight, float uiScale, bool visible)
        {
            Rect column = LogListRectCore(windowWidth, windowHeight, uiScale, visible);
            if (column.width <= 0f || column.height <= 0f) return new Rect(0f, 0f, 0f, 0f);

            float pad = BaseLogListPadding * uiScale;
            float title = BaseLogListTitleHeight * uiScale;
            float height = Mathf.Max(1f, BaseLogListSearchHeight * uiScale);
            float top = column.yMax - pad - title;
            return new Rect(column.xMin + pad, Mathf.Max(column.yMin, top - height),
                Mathf.Max(1f, column.width - pad * 2f), height);
        }

        internal static void LogListToolbarRectsCore(Rect toolbar, float uiScale, out Rect search, out Rect sort,
            out Rect import)
        {
            float size = Mathf.Max(1f, Mathf.Min(BaseLogListActionSize * uiScale, toolbar.height));
            float gap = BaseLogListActionGap * uiScale;
            float y = toolbar.yMin + (toolbar.height - size) * 0.5f;

            import = new Rect(toolbar.xMax - size, y, size, size);
            sort = new Rect(import.xMin - gap - size, y, size, size);
            search = new Rect(toolbar.xMin, toolbar.yMin, Mathf.Max(1f, sort.xMin - gap - toolbar.xMin), toolbar.height);
        }

        private static Rect LogListRowRect(Rect rows, int rowIndex, int firstRow)
        {
            float rowHeight = LogListRowHeight;
            float top = rows.yMax - (rowIndex - firstRow) * rowHeight;
            return new Rect(rows.x, top - rowHeight, rows.width, rowHeight);
        }
        
        private static Rect WindowRect(float windowWidth, float windowHeight) => new Rect(0f, 0f, Mathf.Max(0f, windowWidth), Mathf.Max(0f, windowHeight));
        
        private static Rect GraphContainerRect(float windowWidth, float windowHeight, bool statsVisible, bool logListVisible) =>
            GraphContainerRectCore(windowWidth, windowHeight, UiScale, statsVisible, logListVisible);

        internal static Rect GraphContainerRectCore(float windowWidth, float windowHeight, float uiScale,
            bool statsVisible, bool logListVisible)
        {
            Rect content = ContentRectCore(windowWidth, windowHeight, uiScale);
            float pad = BaseGraphPadding * uiScale;
            float stats = StatsColumnWidthCore(windowWidth, uiScale, statsVisible);
            float statsGap = stats > 0f ? BaseButtonGap * uiScale : 0f;
            float logList = LogListWidthCore(windowWidth, uiScale, logListVisible);
            float logGap = logList > 0f ? BaseLogListGap * uiScale : 0f;
            return new Rect(content.x + logList + logGap + pad, content.y + pad,
                Mathf.Max(1f, content.width - logList - logGap - stats - statsGap - pad * 2f),
                Mathf.Max(1f, content.height - pad * 2f));
        }
        
        private static Rect SettingsRect(float windowWidth, float windowHeight, bool statsVisible, bool logListVisible)
        {
            Rect content = ContentRect(windowWidth, windowHeight);
            float stats = StatsColumnWidth(windowWidth, statsVisible);
            float statsGap = stats > 0f ? StatsPanelGap : 0f;
            float logList = LogListWidth(windowWidth, logListVisible);
            float logGap = logList > 0f ? LogListGap : 0f;
            return new Rect(content.x, content.y,
                Mathf.Max(1f, content.width - logList - logGap - stats - statsGap), content.height);
        }
        
        private static Rect SidebarRect(float windowWidth, float windowHeight, bool visible)
        {
            if (!visible) return new Rect(0f, 0f, 0f, 0f);

            float width = StatsColumnWidth(windowWidth, true);
            return new Rect(Mathf.Max(0f, windowWidth - ContentInset - width), ContentInset, width, ContentHeight(windowHeight));
        }
        
        private static void StatsRowMetrics(float contentHeight, int rowCount, out float headerHeight, out float rowsTop,
            out float rowHeight, out float labelHeight, out float valueHeight)
        {
            headerHeight = Mathf.Min(StatsHeaderHeight, Mathf.Max(1f, contentHeight * 0.3f));
            rowsTop = headerHeight;
            float rowsHeight = Mathf.Max(1f, contentHeight - headerHeight);
            rowHeight = Mathf.Min(StatsRowHeight, rowsHeight / Mathf.Max(1, rowCount));
            labelHeight = Mathf.Min(rowHeight * 0.42f, StatsLabelFontSize * 1.55f);
            valueHeight = Mathf.Max(1f, rowHeight - labelHeight);
        }

        private static int StatsActionCount(bool distributionView) => distributionView ? 4 : 2;

        private static Rect[] StatsActionRects(Rect sidebar, float uiScale, int count, int rowCount)
        {
            if (sidebar.width <= 0f || sidebar.height <= 0f || count <= 0) return null;

            float headerHeight, rowsTop, rowHeight, labelHeight, valueHeight;
            StatsRowMetrics(sidebar.height, rowCount, out headerHeight, out rowsTop, out rowHeight, out labelHeight,
                out valueHeight);

            float inset = BaseStatsActionInset * uiScale;
            float height = BaseStatsActionHeight * uiScale;
            float gap = BaseStatsActionGap * uiScale;
            float rowsBottom = sidebar.yMax - headerHeight - rowCount * rowHeight;
            float bottom = sidebar.yMin + inset;
            float block = count * height + (count - 1) * gap;
            float blockTop = bottom + block;
            if (blockTop > rowsBottom - BaseStatsActionTopGap * uiScale) return null;

            Rect[] rects = new Rect[count];
            float width = Mathf.Max(1f, sidebar.width - inset * 2f);
            float y = bottom;
            for (int i = count - 1; i >= 0; i--)
            {
                rects[i] = new Rect(sidebar.x + inset, y, width, height);
                y += height + gap;
            }

            return rects;
        }
        
        private static void GraphRects(float windowWidth, float windowHeight, float yAxisLabelWidth, float footerHeight,
            bool statsVisible, bool logListVisible,
            out Rect container, out Rect yAxis, out Rect plot, out Rect xAxis, out Rect topGutter, out Rect rightBand)
        {
            GraphRectsCore(windowWidth, windowHeight, yAxisLabelWidth, footerHeight, UiScale, statsVisible, logListVisible,
                out container, out yAxis, out plot, out xAxis, out topGutter, out rightBand);
        }

        internal static void GraphRectsCore(float windowWidth, float windowHeight, float yAxisLabelWidth,
            float footerHeight, float uiScale, bool statsVisible, bool logListVisible,
            out Rect container, out Rect yAxis, out Rect plot, out Rect xAxis, out Rect topGutter, out Rect rightBand)
        {
            container = GraphContainerRectCore(windowWidth, windowHeight, uiScale, statsVisible, logListVisible);

            float pad = BaseChartPadding * uiScale;
            float innerX = container.x + pad;
            float innerY = container.y + pad;
            float innerWidth = Mathf.Max(1f, container.width - pad * 2f);
            float innerHeight = Mathf.Max(1f, container.height - pad * 2f);

            float labelGap = BaseAxisLabelGap * uiScale;
            float labelMargin = BaseAxisLabelMargin * uiScale;
            float gutterRight = Mathf.Min(BaseAxisGutterRight * uiScale, innerWidth * 0.32f);
            float maxGutterLeft = Mathf.Max(1f, innerWidth * 0.35f);
            float leftLabelWidth = yAxisLabelWidth > 1f
                ? yAxisLabelWidth
                : Mathf.Max(1f, BaseAxisGutterLeft * uiScale - labelGap - labelMargin);
            float gutterLeft = Mathf.Clamp(leftLabelWidth + labelGap + labelMargin, 1f, maxGutterLeft);
            float gutterTop = Mathf.Min(BaseAxisGutterTop * uiScale, innerHeight * 0.10f);

            float axisFontSize = Mathf.Clamp(Mathf.RoundToInt(12f * uiScale), 8f, 32f);
            float fallbackFooter = 3f * uiScale + 16f * (axisFontSize / 12f) + 1f;
            float footer = footerHeight > 1f ? footerHeight : fallbackFooter;
            float gutterBottom = Mathf.Clamp(footer, Mathf.Min(BaseAxisGutterBottom * uiScale, innerHeight * 0.16f), Mathf.Max(1f, innerHeight * 0.40f));

            plot = new Rect(innerX, innerY, innerWidth, innerHeight);
            yAxis = new Rect(innerX, innerY, Mathf.Max(1f, gutterLeft), innerHeight);
            xAxis = new Rect(innerX, innerY, innerWidth, Mathf.Max(1f, gutterBottom));
            topGutter = new Rect(innerX, innerY + innerHeight - Mathf.Max(1f, gutterTop), innerWidth, Mathf.Max(1f, gutterTop));
            rightBand = new Rect(innerX + innerWidth - Mathf.Max(1f, gutterRight), innerY, Mathf.Max(1f, gutterRight), innerHeight);
        }
        
        private Rect _resolvedContainerRect;
        private Rect _resolvedYAxisRect;
        private Rect _resolvedPlotRect;
        private Rect _resolvedXAxisRect;
        private Rect _resolvedTopGutterRect;
        private Rect _resolvedRightBandRect;
        private bool _graphLayoutResolved;

        private void ResolveGraphLayout(float windowWidth, float windowHeight)
        {
            float yAxisLabelWidth = _drawer != null ? _drawer.AxisLabelWidth : 0f;
            float footerHeight = _drawer != null ? _drawer.AxisFooterHeight : 0f;

            Rect container, yAxis, plot, xAxis, topGutter, rightBand;
            GraphRects(windowWidth, windowHeight, yAxisLabelWidth, footerHeight, StatsVisible, LogListVisible,
                out container, out yAxis, out plot, out xAxis, out topGutter, out rightBand);

            _resolvedContainerRect = container;
            _resolvedYAxisRect = yAxis;
            _resolvedPlotRect = plot;
            _resolvedXAxisRect = xAxis;
            _resolvedTopGutterRect = topGutter;
            _resolvedRightBandRect = rightBand;
            _graphLayoutResolved = true;

            if (_drawer == null) return;

            float bandLeft = _resolvedYAxisRect.width;
            float bandBottom = _resolvedXAxisRect.height;
            float bandRight = _resolvedRightBandRect.width;
            float bandTop = _resolvedTopGutterRect.height;
            _drawer.SetAxisBands(bandLeft, bandBottom, bandRight, bandTop);
        }

        private Rect ResolvedPlotRect()
        {
            if (!_graphLayoutResolved && _windowRect != null)
            {
                Vector2 size = _windowRect.sizeDelta;
                ResolveGraphLayout(size.x, size.y);
            }

            return _resolvedPlotRect;
        }
        
        private static readonly Color PanelTopColor = LogGraphTheme.PanelTop;
        private static readonly Color PanelBottomColor = LogGraphTheme.PanelBottom;
        private static readonly Color WindowBorderColor = LogGraphTheme.Border;
        private static readonly Color TitleBarTopColor = LogGraphTheme.HeaderTop;
        private static readonly Color TitleBarBottomColor = LogGraphTheme.HeaderBottom;
        private static readonly Color HeaderEdgeColor = LogGraphTheme.Separator;
        private static readonly Color CloseNormalColor = LogGraphTheme.ChipBackground;
        private static readonly Color CloseHoverColor = LogGraphTheme.DangerHover;
        private static readonly Color GripColor = LogGraphTheme.TextDisabled;
        private static readonly Color SettingsButtonHoverColor = LogGraphTheme.RowHover;
        private static readonly Color TitlePrimaryColor = LogGraphTheme.TextMain;
        private static readonly Color TitleSecondaryColor = LogGraphTheme.TextMuted;
        private static readonly Color TitleMetaColor = LogGraphTheme.TextFaint;
        private static readonly Color SettingsButtonActiveColor = LogGraphTheme.Accent;
        private static readonly Color StatsPanelTopColor = LogGraphTheme.Section;
        private static readonly Color StatsPanelBottomColor = LogGraphTheme.Section;
        private static readonly Color StatsPanelBorderColor = LogGraphTheme.Separator;
        private static readonly Color StatsDividerColor = LogGraphTheme.Separator;
        private static readonly Color StatsLabelColor = LogGraphTheme.TextMuted;
        private static readonly Color StatsValueColor = LogGraphTheme.TextMain;
        private static readonly Color StatsTitleColor = LogGraphTheme.TextMuted;
        private static readonly Color GraphContainerTopColor = new Color(0f, 0f, 0f, 0f);
        private static readonly Color GraphContainerBottomColor = new Color(0f, 0f, 0f, 0f);
        private static readonly Color GraphContainerBorderColor = new Color(0f, 0f, 0f, 0f);

        private static LogGraphWindow _instance;
        private static GameObject _root;
        private RectTransform _windowRect;
        private LogGraphWindowPanel _panel;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _fileText;
        private TextMeshProUGUI _metaText;
        private string _baseTitle;
        private string _baseFileTitle;
        private LogScatterDrawer _drawer;
        private RectTransform _graphContainerRect;
        private RectTransform _plotAreaRect;
        private RectTransform _graphRect;
        private TimingLogData _data;
        private bool _closed;
        private bool _pendingTextRefresh;
        private CanvasGroup _canvasGroup;
        private float _openAnimElapsed;
        private Vector2 _openAnimTargetPosition;
        private Vector2 _openAnimSize;
        private TextMeshProUGUI _statsTitleText;
        private readonly TextMeshProUGUI[] _statLabels = new TextMeshProUGUI[StatsRowCount];
        private readonly TextMeshProUGUI[] _statValues = new TextMeshProUGUI[StatsRowCount];
        private readonly TextMeshProUGUI[] _statsActionLabels = new TextMeshProUGUI[StatsActionMax];
        private int _pendingStatsAction = -1;
        private bool _distributionNoClip;
        private readonly string[] _statTexts = new string[4];
        private bool _statsComputed;
        private int _statTotal;
        private int _statNormalPerfect;
        private int _statPerfectFamily;
        private int _statXPerfect;
        private double _statUr;
        private int _playerCount = 1;
        private readonly int[] _statTotalByPlayer = new int[4];
        private readonly int[] _statNormalPerfectByPlayer = new int[4];
        private readonly int[] _statPerfectFamilyByPlayer = new int[4];
        private readonly int[] _statXPerfectByPlayer = new int[4];
        private readonly double[] _statUrByPlayer = new double[4];
        private GraphSettingsUI _settingsUI;
        private bool _dragging;
        private bool _resizing;
        private bool _updateFallbackDrag;
        private Vector2 _dragStartScreen;
        private Vector2 _windowAtDragStart;
        private Vector2 _sizeAtDragStart;
        private bool _graphPanActive;
        private bool _graphPanRunning;
        private LogDistributionDrawer _distributionDrawer;
        private RectTransform _distributionRect;
        private DistributionStats _distributionStats;
        private TMP_FontAsset _graphFont;
        private enum PendingButton { None, Close, Settings, Stats, LogList, LogSort, LogImport }
        private PendingButton _pendingButton = PendingButton.None;
        
        private static bool DiagnoseInput
        {
            get
            {
                Settings settings = ModContext.Settings;
                return settings != null && settings.Diag_InputTrace;
            }
        }

        private static void Trace(string message)
        {
            if (!DiagnoseInput) return;
            ModLog.UnityLog("[LogGraphWindow] " + message);
        }
        
        public static bool IsOpen
        {
            get { return _instance != null && _root != null; }
        }


        
        public static bool Open(TimingLogData data)
        {
            if (data == null)
            {
                ModContext.Logger?.Error("[LogGraphWindow] Cannot open scatter plot window: log data is null");
                return false;
            }

            Close();

            try
            {
                Build(data);
            }
            catch (System.Exception e)
            {
                ModContext.Logger?.Error("[LogGraphWindow] Failed to create scatter plot window: " + e);
                Close();
            }

            return IsOpen;
        }
        
        public static void Close()
        {
            GameObject root = _root;

            _root = null;
            _instance = null;
            _dragProxy = null;
            _hoverProxy = null;
            _exitProxy = null;

            InputGate.ClearWindowArea();

            if (root != null) Destroy(root);
        }
        

        private static void Build(TimingLogData data)
        {
            LogRoundedRect.SyncFromSettings();

            float screenWidth = Screen.width;
            float screenHeight = Screen.height;
            
            Vector2 savedSize = SavedWindowSize();
            float width = Mathf.Clamp(savedSize.x, MinWindowWidth, Mathf.Max(MinWindowWidth, screenWidth));
            float height = Mathf.Clamp(savedSize.y, MinWindowHeight, Mathf.Max(MinWindowHeight, screenHeight));
            Vector2 size = ClampSize(new Vector2(width, height), screenWidth, screenHeight);
            Vector2 position = ClampPosition(
                new Vector2((screenWidth - size.x) * 0.5f, (screenHeight - size.y) * 0.5f),
                size, screenWidth, screenHeight);
            
            GameObject root = new GameObject(RootObjectName);
            root.transform.SetParent(null, false);
            if (root.GetComponent<RectTransform>() == null) root.AddComponent<RectTransform>();

            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasSortingOrder;
            
            CanvasGroup canvasGroup = root.AddComponent<CanvasGroup>();
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;
            canvasGroup.alpha = 0f;

            root.AddComponent<GraphicRaycaster>();
            
            GameObject windowGo = new GameObject(WindowObjectName);
            windowGo.transform.SetParent(root.transform, false);
            RectTransform windowRect = windowGo.GetComponent<RectTransform>();
            if (windowRect == null) windowRect = windowGo.AddComponent<RectTransform>();

            LogGraphWindow window = root.AddComponent<LogGraphWindow>();
            _root = root;
            _instance = window;
            window._windowRect = windowRect;
            window._closed = false;
            window._canvasGroup = canvasGroup;
            
            _dragProxy = window;
            _hoverProxy = window;
            _exitProxy = window;

            LogGraphWindowPanel panel = windowGo.AddComponent<LogGraphWindowPanel>();
            window._panel = panel;
            ApplyProxy();
            
            window.CreateHeaderTexts(windowGo.transform, data);

            GameObject graphContainerGo = new GameObject(GraphContainerObjectName);
            graphContainerGo.transform.SetParent(windowGo.transform, false);
            RectTransform graphContainerRect = graphContainerGo.GetComponent<RectTransform>();
            if (graphContainerRect == null) graphContainerRect = graphContainerGo.AddComponent<RectTransform>();
            graphContainerRect.anchorMin = Vector2.zero;
            graphContainerRect.anchorMax = Vector2.zero;
            graphContainerRect.pivot = Vector2.zero;
            graphContainerRect.offsetMin = Vector2.zero;
            graphContainerRect.offsetMax = Vector2.zero;
            graphContainerGo.AddComponent<RectMask2D>();


            GameObject plotAreaGo = new GameObject(PlotAreaObjectName);
            plotAreaGo.transform.SetParent(graphContainerGo.transform, false);
            RectTransform plotAreaRect = plotAreaGo.GetComponent<RectTransform>();
            if (plotAreaRect == null) plotAreaRect = plotAreaGo.AddComponent<RectTransform>();
            plotAreaRect.anchorMin = Vector2.zero;
            plotAreaRect.anchorMax = Vector2.zero;
            plotAreaRect.pivot = Vector2.zero;
            plotAreaRect.offsetMin = Vector2.zero;
            plotAreaRect.offsetMax = Vector2.zero;

            GameObject graphAreaGo = new GameObject(GraphAreaObjectName);
            graphAreaGo.transform.SetParent(plotAreaGo.transform, false);
            RectTransform graphRect = graphAreaGo.GetComponent<RectTransform>();
            if (graphRect == null) graphRect = graphAreaGo.AddComponent<RectTransform>();
            graphRect.anchorMin = Vector2.zero;
            graphRect.anchorMax = Vector2.one;
            graphRect.pivot = Vector2.zero;
            graphRect.offsetMin = Vector2.zero;
            graphRect.offsetMax = Vector2.zero;

            LogScatterDrawer drawer = graphAreaGo.AddComponent<LogScatterDrawer>();
            window._drawer = drawer;
            if (drawer != null) drawer.AxisMetricsChanged = window.OnGraphAxisMetricsChanged;
            if (drawer != null) drawer.PlayerFilterChanged = window.OnPlayerFilterChanged;
            window._graphContainerRect = graphContainerRect;
            window._plotAreaRect = plotAreaRect;
            window._graphRect = graphRect;

            GameObject plotFrameGo = new GameObject(PlotFrameObjectName);
            plotFrameGo.transform.SetParent(plotAreaGo.transform, false);
            RectTransform plotFrameRect = plotFrameGo.GetComponent<RectTransform>();
            if (plotFrameRect == null) plotFrameRect = plotFrameGo.AddComponent<RectTransform>();
            plotFrameRect.anchorMin = Vector2.zero;
            plotFrameRect.anchorMax = Vector2.one;
            plotFrameRect.pivot = Vector2.zero;
            plotFrameRect.offsetMin = Vector2.zero;
            plotFrameRect.offsetMax = Vector2.zero;
            plotFrameGo.AddComponent<LogGraphPlotFrame>();

            GameObject distributionGo = new GameObject(DistributionAreaObjectName);
            distributionGo.transform.SetParent(graphContainerGo.transform, false);
            RectTransform distributionRect = distributionGo.GetComponent<RectTransform>();
            if (distributionRect == null) distributionRect = distributionGo.AddComponent<RectTransform>();
            distributionRect.anchorMin = Vector2.zero;
            distributionRect.anchorMax = Vector2.one;
            distributionRect.pivot = Vector2.zero;
            distributionRect.offsetMin = Vector2.zero;
            distributionRect.offsetMax = Vector2.zero;

            LogDistributionDrawer distributionDrawer = distributionGo.AddComponent<LogDistributionDrawer>();
            window._distributionDrawer = distributionDrawer;
            window._distributionRect = distributionRect;

            RectTransform xaccRect;
            GameObject xaccGo = CreateChartArea(graphContainerGo.transform, XaccAreaObjectName,
                out xaccRect);
            LogXaccDrawer xaccDrawer = xaccGo.AddComponent<LogXaccDrawer>();
            window._xaccDrawer = xaccDrawer;
            window._xaccRect = xaccRect;

            GameObject deltaGo = CreateChartArea(graphContainerGo.transform, DeltaAreaObjectName,
                out window._deltaRect);
            window._deltaDrawer = deltaGo.AddComponent<LogDistributionDrawer>();

            GameObject rollingGo = CreateChartArea(graphContainerGo.transform, RollingAreaObjectName,
                out window._rollingRect);
            window._rollingDrawer = rollingGo.AddComponent<LogRollingDrawer>();
            window._rollingDrawer.WindowSizeChanged = window.OnRollingWindowChanged;

            GameObject returnGo = CreateChartArea(graphContainerGo.transform, ReturnAreaObjectName,
                out window._returnRect);
            window._returnDrawer = returnGo.AddComponent<LogReturnDrawer>();

            GameObject comboGo = CreateChartArea(graphContainerGo.transform, ComboAreaObjectName,
                out window._comboRect);
            window._comboDrawer = comboGo.AddComponent<LogComboDrawer>();

            GameObject acfGo = CreateChartArea(graphContainerGo.transform, AcfAreaObjectName,
                out window._acfRect);
            window._acfDrawer = acfGo.AddComponent<LogAcfDrawer>();

            GameObject overviewGo = CreateChartArea(graphContainerGo.transform, OverviewAreaObjectName,
                out window._overviewRect);
            window._overviewDrawer = overviewGo.AddComponent<LogOverviewDrawer>();

            GameObject segmentedGo = CreateChartArea(graphContainerGo.transform, SegmentedAreaObjectName,
                out window._phaseRect);
            window._phaseDrawer = segmentedGo.AddComponent<LogPhaseDrawer>();

            GameObject stabilityGo = CreateChartArea(graphContainerGo.transform, StabilityAreaObjectName,
                out window._stabilityRect);
            window._stabilityDrawer = stabilityGo.AddComponent<LogStabilityDrawer>();

            GameObject fatigueGo = CreateChartArea(graphContainerGo.transform, FatigueAreaObjectName,
                out window._fatigueRect);
            window._fatigueDrawer = fatigueGo.AddComponent<LogFatigueDrawer>();

            TMP_FontAsset graphFont = null;
            if (drawer != null)
            {
                drawer.LoadLog(data);
                graphFont = drawer.GraphFontAsset;
            }

            window._graphFont = graphFont;
            if (window._distributionDrawer != null) window._distributionDrawer.Initialize(graphFont);
            if (window._xaccDrawer != null) window._xaccDrawer.Initialize(graphFont);
            if (window._deltaDrawer != null) window._deltaDrawer.Initialize(graphFont);
            if (window._rollingDrawer != null) window._rollingDrawer.SetWindowControlHost(windowRect);
            if (window._rollingDrawer != null) window._rollingDrawer.Initialize(graphFont);
            if (window._returnDrawer != null) window._returnDrawer.Initialize(graphFont);
            if (window._comboDrawer != null) window._comboDrawer.Initialize(graphFont);
            if (window._acfDrawer != null) window._acfDrawer.Initialize(graphFont);
            if (window._overviewDrawer != null) window._overviewDrawer.Initialize(graphFont);
            if (window._phaseDrawer != null) window._phaseDrawer.Initialize(graphFont);
            if (window._stabilityDrawer != null) window._stabilityDrawer.Initialize(graphFont);
            if (window._fatigueDrawer != null) window._fatigueDrawer.Initialize(graphFont);

            window._viewAreas = new RectTransform[ViewCount];
            window._viewAreas[(int)GraphView.Scatter] = plotAreaRect;
            window._viewAreas[(int)GraphView.Distribution] = distributionRect;
            window._viewAreas[(int)GraphView.Xacc] = xaccRect;
            window._viewAreas[(int)GraphView.Delta] = window._deltaRect;
            window._viewAreas[(int)GraphView.Rolling] = window._rollingRect;
            window._viewAreas[(int)GraphView.ReturnMap] = window._returnRect;
            window._viewAreas[(int)GraphView.Combo] = window._comboRect;
            window._viewAreas[(int)GraphView.Acf] = window._acfRect;
            window._viewAreas[(int)GraphView.Overview] = window._overviewRect;
            window._viewAreas[(int)GraphView.Segmented] = window._phaseRect;
            window._viewAreas[(int)GraphView.Stability] = window._stabilityRect;
            window._viewAreas[(int)GraphView.Fatigue] = window._fatigueRect;

            for (int i = 0; i < window._viewAreas.Length; i++)
            {
                if (window._viewAreas[i] != null)
                    window._viewAreas[i].gameObject.SetActive(i == (int)window._view);
            }

            window.ApplyHeaderFonts(graphFont);

            window._data = data;
            window.CreateStatsTexts(windowGo.transform, graphFont);
            window.RefreshStats();
            window._settingsUI = GraphSettingsUI.Create(windowRect, window, graphFont);
            window.CreateChartUi(graphFont);
            window.CreateLogList(graphFont);
            window.CreateDialog(graphFont);
            window.ApplyLayout(size, position);
            window._pendingTextRefresh = true;
            window._openAnimTargetPosition = position;
            window._openAnimSize = size;
        }

        private static GameObject CreateChartArea(Transform parent, string name, out RectTransform rect)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            rect = go.GetComponent<RectTransform>();
            if (rect == null) rect = go.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return go;
        }
        
        private void Update()
        {
            InputGate.BeginBypass();
            try
            {
                UpdateCore();
            }
            finally
            {
                InputGate.EndBypass();
            }
        }

        private void UpdateCore()
        {
            if (_root == null)
            {
                if (!_closed)
                {
                    _closed = true;
                    _instance = null;
                    _dragProxy = null;
                    _hoverProxy = null;
                    _exitProxy = null;
                    _dragging = false;
                    _resizing = false;
                    _updateFallbackDrag = false;
                    _graphPanActive = false;
                    _logListScrollbarDragging = false;
                    _logListScrollbarHovered = false;
                    _logListScrollbarGrabOffset = 0f;
                }
                return;
            }

            if (_windowRect == null)
            {
                Close();
                return;
            }

            if (_pendingTextRefresh)
            {
                _pendingTextRefresh = false;
                RefreshAllTextMeshes();
            }

            UpdateOpenAnimation();
            InputGate.SetWindowArea(new Rect(_windowRect.anchoredPosition, _windowRect.sizeDelta), WindowCapturesKeys());
            TickScatterSearch();
            TickLogList();

            if (_dialogOpen && Input.GetKeyDown(KeyCode.Escape))
                HideDialog();

            if ((_chartMenuOpen || _playerMenuOpen || _logContextMenuOpen || _logSortMenuOpen)
                && Input.GetKeyDown(KeyCode.Escape))
                CloseMenus();

            SyncSettingsInteraction();
            UpdateBoundsDiagnostics();
            if (!_dragging && !_dialogOpen) RefreshButtonHover(Input.mousePosition);
            UpdateInputFallback();
        }

        private bool WindowCapturesKeys()
        {
            if (_dialogOpen) return true;
            if (_chartMenuOpen || _playerMenuOpen || _logContextMenuOpen || _logSortMenuOpen) return true;
            if (_settingsUI != null && _settingsUI.IsOpen) return true;
            return LogRangeField.AnyEditing;
        }

        private void RefreshAllTextMeshes()
        {
            if (_root == null) return;

            Canvas.ForceUpdateCanvases();

            TMP_Text[] texts = _root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null) texts[i].ForceMeshUpdate();
            }
        }

        private void UpdateOpenAnimation()
        {
            if (_openAnimElapsed >= OpenAnimDuration) return;
            if (_windowRect == null || _dragging || _resizing) return;

            _openAnimElapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(_openAnimElapsed / OpenAnimDuration);
            float eased = 1f - Mathf.Pow(1f - progress, 3f);
            float scale = Mathf.LerpUnclamped(OpenAnimStartScale, 1f, eased);
            _windowRect.localScale = new Vector3(scale, scale, 1f);
            _windowRect.anchoredPosition = _openAnimTargetPosition + _openAnimSize * ((1f - scale) * 0.5f);
            if (_canvasGroup != null) _canvasGroup.alpha = eased;

            if (progress < 1f) return;

            _windowRect.localScale = Vector3.one;
            _windowRect.anchoredPosition = _openAnimTargetPosition;
            if (_canvasGroup != null) _canvasGroup.alpha = 1f;
        }

        private void OnDestroy()
        {
            InputGate.ClearWindowArea();

            if (_instance == this) _instance = null;
            _closed = true;

            if (_graphPanActive)
            {
                _graphPanActive = false;
                if (_drawer != null) _drawer.EndPan();
            }

            _dragging = false;
            _resizing = false;
            _updateFallbackDrag = false;
            _logListScrollbarDragging = false;
            _logListScrollbarHovered = false;
            _logListScrollbarGrabOffset = 0f;

            if (_root != null && _root == gameObject)
            {
                _root = null;
                _dragProxy = null;
                _hoverProxy = null;
                _exitProxy = null;
            }

            if (ModContext.Settings == null || !ModContext.Settings.Diag_TrackMeshBounds)
                GraphDrawerBase.TrackMeshBounds = false;
        }


    }
}
