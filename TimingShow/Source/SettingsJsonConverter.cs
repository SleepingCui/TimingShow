using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TimingShow
{
    public class SettingsJsonConverter : JsonConverter
    {
        private const string VersionKey = "SettingsVersion";
        private const string LegacyRootValueKey = "Show";

        private sealed class Mapping
        {
            public readonly FieldInfo Field;
            public readonly string Path;
            public readonly string[] Parts;

            public Mapping(FieldInfo field, string path)
            {
                Field = field;
                Path = path;
                Parts = path.Split('.');
            }
        }

        private sealed class LegacyGroup
        {
            public readonly string Name;
            public FieldInfo Root;

            public LegacyGroup(string name)
            {
                Name = name;
            }
        }

        private static readonly string[] RootSections = { "General", "Theme", "Display", "Graphs", "Logging", "Updates", "Advanced" };
        private static readonly FieldInfo[] AllFields;
        private static readonly Dictionary<string, FieldInfo> AllFieldsByName = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
        private static readonly List<Mapping> Mappings = new List<Mapping>();
        private static readonly Dictionary<string, Mapping> MappingsByPath = new Dictionary<string, Mapping>(StringComparer.Ordinal);
        private static readonly HashSet<string> MappedFieldNames = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> LegacyOnlyFields = new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(Settings.Ratio_UseXPerfect),
            nameof(Settings.Debug_CustomUpdateUrl),
            nameof(Settings.Debug_UpdateUrl)
        };
        private static readonly Dictionary<string, LegacyGroup> LegacyGroupsByName = new Dictionary<string, LegacyGroup>(StringComparer.OrdinalIgnoreCase);

        static SettingsJsonConverter()
        {
            List<FieldInfo> fields = new List<FieldInfo>();
            foreach (FieldInfo field in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.IsStatic || field.IsLiteral || field.IsInitOnly) continue;
                fields.Add(field);
                AllFieldsByName.Add(field.Name, field);
            }
            AllFields = fields.ToArray();

            BuildSchema();
            BuildLegacyGroups();
            ValidateSchema();
        }

        private static void Map(string path, string fieldName)
        {
            FieldInfo field;
            if (!AllFieldsByName.TryGetValue(fieldName, out field)) throw new InvalidOperationException("Unknown settings field: " + fieldName);
            if (!MappedFieldNames.Add(fieldName)) throw new InvalidOperationException("Settings field mapped more than once: " + fieldName);
            if (MappingsByPath.ContainsKey(path)) throw new InvalidOperationException("Settings path mapped more than once: " + path);
            Mapping mapping = new Mapping(field, path);
            Mappings.Add(mapping);
            MappingsByPath.Add(path, mapping);
        }

        private static void BuildSchema()
        {
            Map("SettingsVersion", nameof(Settings.SettingsVersion));

            Map("General.Language", nameof(Settings.Language));
            Map("General.AutoLanguage", nameof(Settings.AutoLanguage));
            Map("General.NewSettingsUI", nameof(Settings.NewSettingsUI));
            Map("General.WindowScale", nameof(Settings.WindowScale));
            Map("General.ShowConfigHintOnStart", nameof(Settings.ShowConfigHintOnStart));
            Map("General.SuppressUiMissingNotice", nameof(Settings.SuppressUiMissingNotice));
            Map("General.SessionReport", nameof(Settings.SessionReport_Enabled));
            Map("General.Hotkeys.Config", nameof(Settings.ConfigKey));
            Map("General.Hotkeys.ConfigModifiers", nameof(Settings.ConfigKeyModifiers));
            Map("General.Hotkeys.Report", nameof(Settings.ReportKey));

            Map("Theme.Primary", nameof(Settings.Theme_Primary));
            Map("Theme.Background", nameof(Settings.Theme_Background));
            Map("Theme.Element", nameof(Settings.Theme_Element));
            Map("Theme.Text", nameof(Settings.Theme_Text));

            Map("Display.SongTitle.Enabled", nameof(Settings.ShowInSongTitle));
            Map("Display.SongTitle.Precision", nameof(Settings.Perc1));
            Map("Display.SongTitle.FontSize", nameof(Settings.Title_FontSize));
            Map("Display.SongTitle.UseJudgeColor", nameof(Settings.Title_UseJudgeColor));
            Map("Display.SongTitle.EnableXPerfect", nameof(Settings.Title_EnableXPerfect));
            Map("Display.SongTitle.ShowAngle", nameof(Settings.Title_ShowAngle));
            Map("Display.SongTitle.Bump", nameof(Settings.Title_Bump));

            Map("Display.Planet.Enabled", nameof(Settings.ShowOnPlanet));
            Map("Display.Planet.Precision", nameof(Settings.Perc2));
            Map("Display.Planet.FontSize", nameof(Settings.Planet_FontSize));
            Map("Display.Planet.ShowAngle", nameof(Settings.Planet_ShowAngle));
            Map("Display.Planet.EnableXPerfect", nameof(Settings.Planet_EnableXPerfect));
            Map("Display.Planet.Replacements.TooEarly", nameof(Settings.ReplaceTooEarly));
            Map("Display.Planet.Replacements.VeryEarly", nameof(Settings.ReplaceVeryEarly));
            Map("Display.Planet.Replacements.EarlyPerfect", nameof(Settings.ReplaceEarlyPerfect));
            Map("Display.Planet.Replacements.Perfect", nameof(Settings.ReplacePerfect));
            Map("Display.Planet.Replacements.LatePerfect", nameof(Settings.ReplaceLatePerfect));
            Map("Display.Planet.Replacements.VeryLate", nameof(Settings.ReplaceVeryLate));
            Map("Display.Planet.Replacements.TooLate", nameof(Settings.ReplaceTooLate));
            Map("Display.Planet.Replacements.Multipress", nameof(Settings.ReplaceMultipress));
            Map("Display.Planet.Replacements.FailMiss", nameof(Settings.ReplaceFailMiss));
            Map("Display.Planet.Replacements.FailOverload", nameof(Settings.ReplaceFailOverload));
            Map("Display.Planet.Replacements.PerfectMinus", nameof(Settings.ReplacePerfectMinus));
            Map("Display.Planet.Replacements.XPerfect", nameof(Settings.ReplaceXPerfect));
            Map("Display.Planet.Replacements.PerfectPlus", nameof(Settings.ReplacePerfectPlus));
            Map("Display.Planet.Replacements.Auto", nameof(Settings.ReplaceAuto));
            Map("Display.Planet.Replacements.OverPress", nameof(Settings.ReplaceOverPress));

            Map("Display.Death.Enabled", nameof(Settings.ShowOnDeath));
            Map("Display.Death.Precision", nameof(Settings.Perc3));
            Map("Display.Death.FontSize", nameof(Settings.ShowOnDeath_FontSize));
            Map("Display.Death.ShowAvgTiming", nameof(Settings.ShowOnDeath_ShowAvgTiming));
            Map("Display.Death.ShowUR", nameof(Settings.ShowOnDeath_ShowUR));
            Map("Display.Death.ShowXACC", nameof(Settings.ShowOnDeath_ShowXACC));
            Map("Display.Death.ShowRatio", nameof(Settings.ShowOnDeath_ShowRatio));

            Map("Display.WinPage.Enabled", nameof(Settings.ShowInWinPage));
            Map("Display.WinPage.Precision", nameof(Settings.Perc4));
            Map("Display.WinPage.FontSize", nameof(Settings.ShowInWinPage_FontSize));
            Map("Display.WinPage.ShowAvgTiming", nameof(Settings.ShowInWinPage_ShowAvgTiming));
            Map("Display.WinPage.ShowUR", nameof(Settings.ShowInWinPage_ShowUR));
            Map("Display.WinPage.ShowRatio", nameof(Settings.ShowInWinPage_ShowRatio));
            Map("Display.WinPage.CoopAllPlayers", nameof(Settings.Coop_WinPageAllPlayers));

            Map("Display.HUD.Timing.Enabled", nameof(Settings.ShowTimingHUD));
            Map("Display.HUD.Timing.Precision", nameof(Settings.PercHUD));
            Map("Display.HUD.Timing.X", nameof(Settings.HUD_x));
            Map("Display.HUD.Timing.Y", nameof(Settings.HUD_y));
            Map("Display.HUD.Timing.Scale", nameof(Settings.HUD_scale));
            Map("Display.HUD.Timing.Bold", nameof(Settings.HUD_bold));
            Map("Display.HUD.Timing.Alignment", nameof(Settings.HUD_align));
            Map("Display.HUD.Timing.Format", nameof(Settings.HUD_Format));
            Map("Display.HUD.Timing.Bump", nameof(Settings.HUD_Bump));
            Map("Display.HUD.Timing.ShowAngle", nameof(Settings.HUD_ShowAngle));
            Map("Display.HUD.Timing.UseJudgeColor", nameof(Settings.HUD_UseJudgeColor));
            Map("Display.HUD.Timing.FollowGameColor", nameof(Settings.HUD_FollowGameColor));
            Map("Display.HUD.Timing.EnableXPerfect", nameof(Settings.HUD_EnableXPerfect));
            Map("Display.HUD.Timing.UseCustomFont", nameof(Settings.HUD_UseCustomFont));
            Map("Display.HUD.Timing.FontPath", nameof(Settings.HUD_FontPath));
            Map("Display.HUD.Timing.Coop", nameof(Settings.Coop_TimingHUD));

            Map("Display.HUD.Average.Enabled", nameof(Settings.ShowAvgHUD));
            Map("Display.HUD.Average.Precision", nameof(Settings.PercAvgHUD));
            Map("Display.HUD.Average.X", nameof(Settings.AvgHUD_x));
            Map("Display.HUD.Average.Y", nameof(Settings.AvgHUD_y));
            Map("Display.HUD.Average.Scale", nameof(Settings.AvgHUD_scale));
            Map("Display.HUD.Average.Bold", nameof(Settings.AvgHUD_bold));
            Map("Display.HUD.Average.Alignment", nameof(Settings.AvgHUD_align));
            Map("Display.HUD.Average.Format", nameof(Settings.AvgHUD_Format));
            Map("Display.HUD.Average.Bump", nameof(Settings.AvgHUD_Bump));
            Map("Display.HUD.Average.UseCustomFont", nameof(Settings.AvgHUD_UseCustomFont));
            Map("Display.HUD.Average.FontPath", nameof(Settings.AvgHUD_FontPath));
            Map("Display.HUD.Average.Coop", nameof(Settings.Coop_AvgHUD));

            Map("Display.HUD.UR.Enabled", nameof(Settings.ShowURHUD));
            Map("Display.HUD.UR.Precision", nameof(Settings.PercURHUD));
            Map("Display.HUD.UR.X", nameof(Settings.URHUD_x));
            Map("Display.HUD.UR.Y", nameof(Settings.URHUD_y));
            Map("Display.HUD.UR.Scale", nameof(Settings.URHUD_scale));
            Map("Display.HUD.UR.Bold", nameof(Settings.URHUD_bold));
            Map("Display.HUD.UR.Alignment", nameof(Settings.URHUD_align));
            Map("Display.HUD.UR.Format", nameof(Settings.URHUD_Format));
            Map("Display.HUD.UR.Bump", nameof(Settings.URHUD_Bump));
            Map("Display.HUD.UR.UseCustomFont", nameof(Settings.URHUD_UseCustomFont));
            Map("Display.HUD.UR.FontPath", nameof(Settings.URHUD_FontPath));
            Map("Display.HUD.UR.Coop", nameof(Settings.Coop_URHUD));

            Map("Display.HUD.Ratio.Enabled", nameof(Settings.ShowRatioHUD));
            Map("Display.HUD.Ratio.Precision", nameof(Settings.PercRatioHUD));
            Map("Display.HUD.Ratio.X", nameof(Settings.RatioHUD_x));
            Map("Display.HUD.Ratio.Y", nameof(Settings.RatioHUD_y));
            Map("Display.HUD.Ratio.Scale", nameof(Settings.RatioHUD_scale));
            Map("Display.HUD.Ratio.Bold", nameof(Settings.RatioHUD_bold));
            Map("Display.HUD.Ratio.Alignment", nameof(Settings.RatioHUD_align));
            Map("Display.HUD.Ratio.Format", nameof(Settings.RatioHUD_Format));
            Map("Display.HUD.Ratio.Bump", nameof(Settings.RatioHUD_Bump));
            Map("Display.HUD.Ratio.UseCustomFont", nameof(Settings.RatioHUD_UseCustomFont));
            Map("Display.HUD.Ratio.FontPath", nameof(Settings.RatioHUD_FontPath));
            Map("Display.HUD.Ratio.Coop", nameof(Settings.Coop_RatioHUD));
            Map("Display.HUD.Ratio.Mode", nameof(Settings.Ratio_Mode));

            Map("Display.EditorHits.Enabled", nameof(Settings.EditorHits_Enabled));
            Map("Display.EditorHits.MarkerSize", nameof(Settings.EditorHits_MarkerSize));
            Map("Display.EditorHits.AngleScale", nameof(Settings.EditorHits_AngleScale));
            Map("Display.EditorHits.ShowTooltip", nameof(Settings.EditorHits_ShowTooltip));
            Map("Display.EditorHits.MarkerOpacity", nameof(Settings.EditorHits_MarkerOpacity));
            Map("Display.EditorHits.ColorMode", nameof(Settings.EditorHits_ColorMode));
            Map("Display.EditorHits.MarkerShape", nameof(Settings.EditorHits_MarkerShape));
            Map("Display.EditorHits.DimUnmatched", nameof(Settings.EditorHits_DimUnmatched));
            Map("Display.EditorHits.Panel.Visible", nameof(Settings.EditorHits_PanelVisible));
            Map("Display.EditorHits.Panel.Key", nameof(Settings.EditorHits_PanelKey));
            Map("Display.EditorHits.Panel.Scale", nameof(Settings.EditorHits_PanelScale));
            Map("Display.EditorHits.Panel.Width", nameof(Settings.EditorHits_PanelWidth));
            Map("Display.EditorHits.Panel.X", nameof(Settings.EditorHits_PanelX));
            Map("Display.EditorHits.Panel.Y", nameof(Settings.EditorHits_PanelY));

            Map("Graphs.RedrawIntervalMs", nameof(Settings.Graph_RedrawIntervalMs));

            Map("Graphs.XACC.Enabled", nameof(Settings.ShowXACCGraph));
            Map("Graphs.XACC.ShowEnd", nameof(Settings.XACCGraph_ShowEnd));
            Map("Graphs.XACC.ShowPerfInfo", nameof(Settings.XACCGraph_ShowPerfInfo));
            Map("Graphs.XACC.ShowBorder", nameof(Settings.XACCGraph_ShowBorder));
            Map("Graphs.XACC.X", nameof(Settings.XACCGraph_X));
            Map("Graphs.XACC.Y", nameof(Settings.XACCGraph_Y));
            Map("Graphs.XACC.Width", nameof(Settings.XACCGraph_Width));
            Map("Graphs.XACC.Height", nameof(Settings.XACCGraph_Height));
            Map("Graphs.XACC.Scale", nameof(Settings.XACCGraph_Scale));
            Map("Graphs.XACC.MaxPoints", nameof(Settings.XACCGraph_MaxPoints));
            Map("Graphs.XACC.Colors.Background", nameof(Settings.XACCGraph_BgColor));
            Map("Graphs.XACC.Colors.Line", nameof(Settings.XACCGraph_LineColor));
            Map("Graphs.XACC.Colors.Border", nameof(Settings.XACCGraph_BorderColor));
            Map("Graphs.XACC.Colors.Grid", nameof(Settings.XACCGraph_GridColor));
            Map("Graphs.XACC.Colors.AxisText", nameof(Settings.XACCGraph_AxisTextColor));
            Map("Graphs.XACC.Colors.ValueText", nameof(Settings.XACCGraph_ValueTextColor));
            Map("Graphs.XACC.Font.UseCustom", nameof(Settings.XACCGraph_UseCustomFont));
            Map("Graphs.XACC.Font.Path", nameof(Settings.XACCGraph_FontPath));

            Map("Graphs.TimingScatter.Enabled", nameof(Settings.ShowTimingScatter));
            Map("Graphs.TimingScatter.ShowEnd", nameof(Settings.TimingScatter_ShowEnd));
            Map("Graphs.TimingScatter.X", nameof(Settings.TimingScatter_X));
            Map("Graphs.TimingScatter.Y", nameof(Settings.TimingScatter_Y));
            Map("Graphs.TimingScatter.Width", nameof(Settings.TimingScatter_Width));
            Map("Graphs.TimingScatter.Height", nameof(Settings.TimingScatter_Height));
            Map("Graphs.TimingScatter.Scale", nameof(Settings.TimingScatter_Scale));
            Map("Graphs.TimingScatter.SampleCount", nameof(Settings.TimingScatter_SampleCount));
            Map("Graphs.TimingScatter.ShowAllPoints", nameof(Settings.TimingScatter_ShowAllPoints));
            Map("Graphs.TimingScatter.MaxRenderPoints", nameof(Settings.TimingScatter_MaxRenderPoints));
            Map("Graphs.TimingScatter.PointSize", nameof(Settings.TimingScatter_PointSize));
            Map("Graphs.TimingScatter.UseHitAxis", nameof(Settings.TimingScatter_UseHitAxis));
            Map("Graphs.TimingScatter.AutoScroll", nameof(Settings.TimingScatter_AutoScroll));
            Map("Graphs.TimingScatter.UseJudgeColor", nameof(Settings.TimingScatter_UseJudgeColor));
            Map("Graphs.TimingScatter.ShowZeroLine", nameof(Settings.TimingScatter_ShowZeroLine));
            Map("Graphs.TimingScatter.ShowAvgLine", nameof(Settings.TimingScatter_ShowAvgLine));
            Map("Graphs.TimingScatter.ShowBorder", nameof(Settings.TimingScatter_ShowBorder));
            Map("Graphs.TimingScatter.IgnoreOutliers", nameof(Settings.TimingScatter_IgnoreOutliers));
            Map("Graphs.TimingScatter.ShowPerfInfo", nameof(Settings.TimingScatter_ShowPerfInfo));
            Map("Graphs.TimingScatter.ShowJudgeBands", nameof(Settings.TimingScatter_ShowJudgeBands));
            Map("Graphs.TimingScatter.ShowXPerfectBand", nameof(Settings.TimingScatter_ShowXpBand));
            Map("Graphs.TimingScatter.BandAutoWindow", nameof(Settings.TimingScatter_BandAutoWindow));
            Map("Graphs.TimingScatter.BandThresholdBpm", nameof(Settings.TimingScatter_BandThresholdBpm));
            Map("Graphs.TimingScatter.Colors.Background", nameof(Settings.TimingScatter_BgColor));
            Map("Graphs.TimingScatter.Colors.Grid", nameof(Settings.TimingScatter_GridColor));
            Map("Graphs.TimingScatter.Colors.ZeroLine", nameof(Settings.TimingScatter_ZeroLineColor));
            Map("Graphs.TimingScatter.Colors.AverageLine", nameof(Settings.TimingScatter_AvgLineColor));
            Map("Graphs.TimingScatter.Colors.Point", nameof(Settings.TimingScatter_PointColor));
            Map("Graphs.TimingScatter.Colors.AxisText", nameof(Settings.TimingScatter_AxisTextColor));
            Map("Graphs.TimingScatter.Colors.Border", nameof(Settings.TimingScatter_BorderColor));
            Map("Graphs.TimingScatter.Colors.BandPerfect", nameof(Settings.TimingScatter_BandPerfectColor));
            Map("Graphs.TimingScatter.Colors.BandElPerfect", nameof(Settings.TimingScatter_BandElPerfectColor));
            Map("Graphs.TimingScatter.Colors.BandEarlyLate", nameof(Settings.TimingScatter_BandEarlyLateColor));
            Map("Graphs.TimingScatter.Colors.BandXPerfect", nameof(Settings.TimingScatter_BandXpColor));
            Map("Graphs.TimingScatter.Font.UseCustom", nameof(Settings.TimingScatter_UseCustomFont));
            Map("Graphs.TimingScatter.Font.Path", nameof(Settings.TimingScatter_FontPath));

            Map("Graphs.Log.UIScale", nameof(Settings.LogGraph_UIScale));
            Map("Graphs.Log.CornerScale", nameof(Settings.LogGraph_CornerScale));
            Map("Graphs.Log.WindowWidth", nameof(Settings.LogGraph_WindowWidth));
            Map("Graphs.Log.WindowHeight", nameof(Settings.LogGraph_WindowHeight));
            Map("Graphs.Log.UseHitAxis", nameof(Settings.LogGraph_UseHitAxis));
            Map("Graphs.Log.UseJudgeColor", nameof(Settings.LogGraph_UseJudgeColor));
            Map("Graphs.Log.DistinguishPlayers", nameof(Settings.LogGraph_DistinguishPlayers));
            Map("Graphs.Log.ShowZeroLine", nameof(Settings.LogGraph_ShowZeroLine));
            Map("Graphs.Log.ShowAvgLine", nameof(Settings.LogGraph_ShowAvgLine));
            Map("Graphs.Log.ShowGrid", nameof(Settings.LogGraph_ShowGrid));
            Map("Graphs.Log.ShowJudgeBands", nameof(Settings.LogGraph_ShowJudgeBands));
            Map("Graphs.Log.ShowXPerfectBand", nameof(Settings.LogGraph_ShowXpBand));
            Map("Graphs.Log.ShowHitDetails", nameof(Settings.LogGraph_ShowHitDetails));
            Map("Graphs.Log.ShowPerfInfo", nameof(Settings.LogGraph_ShowPerfInfo));
            Map("Graphs.Log.BandUseLogDifficulty", nameof(Settings.LogGraph_BandUseLogDifficulty));
            Map("Graphs.Log.BandThresholdBpm", nameof(Settings.LogGraph_BandThresholdBpm));
            Map("Graphs.Log.IgnoreOutliers", nameof(Settings.LogGraph_IgnoreOutliers));
            Map("Graphs.Log.ShowAllPoints", nameof(Settings.LogGraph_ShowAllPoints));
            Map("Graphs.Log.MaxRenderPoints", nameof(Settings.LogGraph_MaxRenderPoints));
            Map("Graphs.Log.PointSize", nameof(Settings.LogGraph_PointSize));
            Map("Graphs.Log.Colors.Background", nameof(Settings.LogGraph_BgColor));
            Map("Graphs.Log.Colors.Grid", nameof(Settings.LogGraph_GridColor));
            Map("Graphs.Log.Colors.ZeroLine", nameof(Settings.LogGraph_ZeroLineColor));
            Map("Graphs.Log.Colors.AverageLine", nameof(Settings.LogGraph_AvgLineColor));
            Map("Graphs.Log.Colors.Point", nameof(Settings.LogGraph_PointColor));
            Map("Graphs.Log.Colors.AxisText", nameof(Settings.LogGraph_AxisTextColor));
            Map("Graphs.Log.Colors.BandPerfect", nameof(Settings.LogGraph_BandPerfectColor));
            Map("Graphs.Log.Colors.BandElPerfect", nameof(Settings.LogGraph_BandElPerfectColor));
            Map("Graphs.Log.Colors.BandEarlyLate", nameof(Settings.LogGraph_BandEarlyLateColor));
            Map("Graphs.Log.Colors.BandXPerfect", nameof(Settings.LogGraph_BandXpColor));
            Map("Graphs.Log.Font.UseCustom", nameof(Settings.LogGraph_UseCustomFont));
            Map("Graphs.Log.Font.Path", nameof(Settings.LogGraph_FontPath));

            Map("Logging.Enabled", nameof(Settings.EnableLogging));
            Map("Logging.Autoplay", nameof(Settings.LogAutoplay));
            Map("Logging.FullClearOnly", nameof(Settings.LogFullClearOnly));
            Map("Logging.ShowAngle", nameof(Settings.Logger_ShowAngle));
            Map("Logging.EnableXPerfect", nameof(Settings.Logger_EnableXPerfect));
            Map("Logging.Precision", nameof(Settings.PercLog));
            Map("Logging.BufferSizeKB", nameof(Settings.LogBufferSizeKB));
            Map("Logging.UseJsonWriter", nameof(Settings.UseJsonWriter));
            Map("Logging.Directory", nameof(Settings.LogDirectory));
            Map("Logging.List.Sort", nameof(Settings.LogSort));
            Map("Logging.List.DrawBudget", nameof(Settings.LogListDrawBudget));
            Map("Logging.List.AutoClean", nameof(Settings.LogAutoClean));
            Map("Logging.List.KeepCount", nameof(Settings.LogKeepCount));

            Map("Updates.Enabled", nameof(Settings.UpdateCheckEnabled));
            Map("Updates.AutoUpdate", nameof(Settings.UpdateAutoUpdate));
            Map("Updates.CheckDelaySec", nameof(Settings.Update_CheckDelaySec));
            Map("Updates.Channel", nameof(Settings.Update_Channel));
            Map("Updates.SourceUrl", nameof(Settings.Update_SourceUrl));
            Map("Updates.SkippedVersion", nameof(Settings.Update_SkippedVersion));
            Map("Updates.Proxy.Enabled", nameof(Settings.Update_UseProxy));
            Map("Updates.Proxy.Url", nameof(Settings.Update_ProxyUrl));

            Map("Advanced.Input.UseHookMode", nameof(Settings.UseHookMode));
            Map("Advanced.Input.DisableInputHooks", nameof(Settings.DisableInputHooks));
            Map("Advanced.PatchExceptionGuard", nameof(Settings.PatchExceptionGuard));
            Map("Advanced.Judge.Version", nameof(Settings.Judge_Version));
            Map("Advanced.Judge.AutoFallback", nameof(Settings.Judge_AutoFallback));
            Map("Advanced.AnalyzerBridge.Enabled", nameof(Settings.AnalyzerBridgeEnabled));
            Map("Advanced.AnalyzerBridge.Port", nameof(Settings.AnalyzerBridgePort));
            Map("Advanced.AnalyzerBridge.TimeoutSec", nameof(Settings.AnalyzerBridgeTimeoutSec));
            Map("Advanced.JipperOverlayerTags.Enabled", nameof(Settings.JipperOverlayerTagsEnabled));
            Map("Advanced.LiveServer.Enabled", nameof(Settings.LiveServerEnabled));
            Map("Advanced.LiveServer.Address", nameof(Settings.LiveServerAddress));
            Map("Advanced.LiveServer.Port", nameof(Settings.LiveServerPort));
            Map("Advanced.LiveServer.HeartbeatSec", nameof(Settings.LiveServerHeartbeatSec));
            Map("Advanced.LiveServer.RingCapacity", nameof(Settings.LiveServerRingCapacity));
            Map("Advanced.LiveServer.QueueCapacity", nameof(Settings.LiveServerQueueCapacity));
            Map("Advanced.LiveServer.Push.Angle", nameof(Settings.LiveServerPushAngle));
            Map("Advanced.LiveServer.Push.MarginScale", nameof(Settings.LiveServerPushMarginScale));
            Map("Advanced.LiveServer.Push.Tempo", nameof(Settings.LiveServerPushTempo));
            Map("Advanced.Startup.VerifyFiles", nameof(Settings.Startup_VerifyFiles));
            Map("Advanced.Startup.RuntimeGuard", nameof(Settings.Startup_RuntimeGuard));
            Map("Advanced.Diagnostics.GraphBounds", nameof(Settings.Diag_GraphBounds));
            Map("Advanced.Diagnostics.PerfLogEnabled", nameof(Settings.Diag_PerfLogEnabled));
            Map("Advanced.Diagnostics.InputTrace", nameof(Settings.Diag_InputTrace));
            Map("Advanced.Diagnostics.TrackMeshBounds", nameof(Settings.Diag_TrackMeshBounds));
            Map("Advanced.Diagnostics.UpdateTrace", nameof(Settings.Diag_UpdateTrace));
            Map("Advanced.Diagnostics.BoundsIntervalSec", nameof(Settings.Diag_BoundsIntervalSec));
            Map("Advanced.Diagnostics.BoundsTolerancePx", nameof(Settings.Diag_BoundsTolerancePx));
            Map("Advanced.Diagnostics.BoundsLogLimit", nameof(Settings.Diag_BoundsLogLimit));
            Map("Advanced.Diagnostics.BoundsLogRepeatSec", nameof(Settings.Diag_BoundsLogRepeatSec));
            Map("Advanced.Diagnostics.ScatterWarningLimit", nameof(Settings.Diag_ScatterWarningLimit));
            Map("Advanced.Debug.SkipUpdateChecksum", nameof(Settings.Debug_SkipUpdateChecksum));
            Map("Advanced.Debug.SkipTlsValidation", nameof(Settings.Debug_SkipTlsValidation));
        }

        private static void BuildLegacyGroups()
        {
            foreach (FieldInfo field in AllFields)
            {
                int separator = field.Name.IndexOf('_');
                if (separator <= 0) continue;
                string name = field.Name.Substring(0, separator);
                LegacyGroup group;
                if (!LegacyGroupsByName.TryGetValue(name, out group))
                {
                    group = new LegacyGroup(name);
                    LegacyGroupsByName.Add(name, group);
                }
            }

            foreach (FieldInfo field in AllFields)
            {
                if (field.Name.IndexOf('_') >= 0) continue;
                LegacyGroup group;
                if (LegacyGroupsByName.TryGetValue(field.Name, out group)) group.Root = field;
            }
        }

        private static void ValidateSchema()
        {
            if (Mappings.Count == 0 || Mappings[0].Path != VersionKey) throw new InvalidOperationException("Settings schema must start with " + VersionKey);
            foreach (FieldInfo field in AllFields)
            {
                if (!MappedFieldNames.Contains(field.Name) && !LegacyOnlyFields.Contains(field.Name))
                    throw new InvalidOperationException("Settings field is not mapped: " + field.Name);
            }
        }

        public static bool HasCurrentLayout(string json)
        {
            try
            {
                JObject root = JObject.Parse(json);
                if (root.GetValue(VersionKey, StringComparison.OrdinalIgnoreCase) == null) return false;
                foreach (string section in RootSections)
                {
                    if (!(root.GetValue(section, StringComparison.OrdinalIgnoreCase) is JObject)) return false;
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public override bool CanConvert(Type objectType)
        {
            return objectType == typeof(Settings);
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            Settings settings = (Settings)value;
            JObject root = new JObject();
            foreach (Mapping mapping in Mappings)
            {
                object fieldValue = mapping.Field.GetValue(settings);
                JToken token = fieldValue == null ? JValue.CreateNull() : JToken.FromObject(fieldValue, serializer);
                SetPath(root, mapping.Parts, token);
            }
            root.WriteTo(writer);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return null;

            JObject json = JObject.Load(reader);
            Settings settings = new Settings();
            HashSet<string> loadedFields = new HashSet<string>(StringComparer.Ordinal);
            foreach (Mapping mapping in Mappings)
            {
                JToken token = FindValue(json, mapping.Parts);
                if (token == null || token.Type == JTokenType.Null) continue;
                mapping.Field.SetValue(settings, token.ToObject(mapping.Field.FieldType, serializer));
                loadedFields.Add(mapping.Field.Name);
            }

            Dictionary<string, JToken> legacyValues = FlattenLegacy(json);
            foreach (FieldInfo field in AllFields)
            {
                if (loadedFields.Contains(field.Name)) continue;
                JToken token;
                if (!legacyValues.TryGetValue(field.Name, out token) || token.Type == JTokenType.Null) continue;
                field.SetValue(settings, token.ToObject(field.FieldType, serializer));
            }
            return settings;
        }

        private static void SetPath(JObject root, string[] parts, JToken value)
        {
            JObject current = root;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                JObject child = current[parts[i]] as JObject;
                if (child == null)
                {
                    child = new JObject();
                    current[parts[i]] = child;
                }
                current = child;
            }
            current[parts[parts.Length - 1]] = value;
        }

        private static JToken FindValue(JObject root, string[] parts)
        {
            JToken current = root;
            foreach (string part in parts)
            {
                JObject obj = current as JObject;
                if (obj == null) return null;
                current = obj.GetValue(part, StringComparison.OrdinalIgnoreCase);
                if (current == null) return null;
            }
            return current;
        }

        private static Dictionary<string, JToken> FlattenLegacy(JObject json)
        {
            Dictionary<string, JToken> values = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
            foreach (JProperty property in json.Properties())
            {
                LegacyGroup group;
                JObject nested = property.Value as JObject;
                if (nested != null && LegacyGroupsByName.TryGetValue(property.Name, out group))
                {
                    foreach (JProperty child in nested.Properties())
                    {
                        if (group.Root != null && string.Equals(child.Name, LegacyRootValueKey, StringComparison.OrdinalIgnoreCase))
                            values[group.Root.Name] = child.Value;
                        else
                            values[group.Name + "_" + child.Name] = child.Value;
                    }
                    continue;
                }
                values[property.Name] = property.Value;
            }
            return values;
        }
    }
}
