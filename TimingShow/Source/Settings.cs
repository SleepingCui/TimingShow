using System;
using Newtonsoft.Json;
using UnityEngine;
using System.IO;
using TimingShow.Bridge;
using TimingShow.Logging;

namespace TimingShow
{
    [JsonConverter(typeof(SettingsJsonConverter))]
    public class Settings
    {
        public bool ShowInSongTitle;
        public bool Title_UseJudgeColor;
        public bool Title_ShowAngle;
        public bool Title_Bump;
        public int Title_FontSize = 100;

        public bool ShowOnPlanet;
        public bool Planet_ShowAngle;
        public int Planet_FontSize = 100;
        
        public bool ShowOnDeath;
        public bool ShowOnDeath_ShowAvgTiming = true;
        public bool ShowOnDeath_ShowUR = true;
        public bool ShowOnDeath_ShowXACC = true;
        public bool ShowOnDeath_ShowRatio = true;
        public int ShowOnDeath_FontSize = 60;
        
        public bool ShowInWinPage;
        public bool ShowInWinPage_ShowAvgTiming = true;
        public bool ShowInWinPage_ShowUR = true;
        public bool ShowInWinPage_ShowRatio = true;
        public int ShowInWinPage_FontSize = 60;
        
        public int Perc1 = 1;
        public int Perc2 = 1;
        public int Perc3 = 1;
        public int Perc4 = 1;
        public string Language = i18n.DefaultLanguageCode;
        public bool AutoLanguage;

        public bool UpdateCheckEnabled;
        public bool UpdateAutoUpdate;
        public int Update_CheckDelaySec;
        public string Update_Channel = UpdateChannelStable;
        public string Update_SourceUrl = string.Empty;
        public bool Update_UseProxy;
        public string Update_ProxyUrl = string.Empty;
        public string Update_SkippedVersion = string.Empty;
        public bool Startup_VerifyFiles = true;
        public bool Startup_RuntimeGuard = true;
        public bool SuppressUiMissingNotice;
            
        public bool Coop_TimingHUD = true;
        public bool Coop_AvgHUD = true;
        public bool Coop_URHUD = true;
        public bool Coop_RatioHUD = true;
        public bool Coop_WinPageAllPlayers = true;

        public bool ReplaceTooEarly = true;
        public bool ReplaceVeryEarly = true;
        public bool ReplaceEarlyPerfect = true;
        public bool ReplacePerfect = true;
        public bool ReplaceLatePerfect = true;
        public bool ReplaceVeryLate = true;
        public bool ReplaceTooLate = true;
        public bool ReplaceMultipress = true;
        public bool ReplaceFailMiss = true;
        public bool ReplaceFailOverload = true;
        
        public bool ReplacePerfectMinus = true;
        public bool ReplaceXPerfect = true;
        public bool ReplacePerfectPlus = true;
        public bool ReplaceAuto;
        public bool ReplaceOverPress = true;

        public bool ShowTimingHUD;
        public float HUD_x;
        public float HUD_y;
        public float HUD_scale = 1.0f;
        public bool HUD_bold;
        public int HUD_align;
        public int PercHUD = 1;
        public string HUD_Format = "Timing - {0}";
        public bool HUD_UseJudgeColor;
        public bool HUD_FollowGameColor = true;
        public bool HUD_ShowAngle;
        public bool HUD_Bump;
        public bool HUD_UseCustomFont;
        public string HUD_FontPath = "";

        public bool ShowAvgHUD;
        public float AvgHUD_x;
        public float AvgHUD_y = -0.025f;
        public float AvgHUD_scale = 1.0f;
        public bool AvgHUD_bold;
        public int AvgHUD_align;
        public int PercAvgHUD = 1;
        public string AvgHUD_Format = "AvgTiming - {0}";
        public bool AvgHUD_Bump;
        public bool AvgHUD_UseCustomFont;
        public string AvgHUD_FontPath = "";

        public bool ShowURHUD;
        public float URHUD_x;
        public float URHUD_y = -0.05f;
        public float URHUD_scale = 1.0f;
        public bool URHUD_bold;
        public int URHUD_align;
        public int PercURHUD = 1;
        public string URHUD_Format = "UR - {0}";
        public bool URHUD_UseCustomFont;
        public string URHUD_FontPath = "";
        public bool URHUD_Bump;

        public bool ShowRatioHUD;
        public float RatioHUD_x;
        public float RatioHUD_y = -0.10f;
        public float RatioHUD_scale = 1.0f;
        public bool RatioHUD_bold;
        public int RatioHUD_align;
        public int PercRatioHUD = 1;
        public string RatioHUD_Format = "Ratio - {0}";
        public bool RatioHUD_UseCustomFont;
        public string RatioHUD_FontPath = "";
        public bool RatioHUD_Bump;
        
        public bool Ratio_UseXPerfect;
        
        public int Ratio_Mode = -1;

        public const int RatioMode_NormalPerfect = 0;
        public const int RatioMode_PerfectFamily = 1;
        public const int RatioMode_XPerfect = 2;

        public bool ShowXACCGraph;
        public bool XACCGraph_ShowEnd;
        public bool XACCGraph_ShowPerfInfo;
        public bool XACCGraph_ShowBorder;
        public float XACCGraph_X = 0.05f;
        public float XACCGraph_Y = 0.50f;
        public float XACCGraph_Width = 260f;
        public float XACCGraph_Height = 100f;
        public float XACCGraph_Scale = 1.0f;
        public int XACCGraph_MaxPoints = 250;

        public static readonly Color XACCGraph_DefaultBgColor = new Color(0f, 0f, 0f, 0.6f);
        public static readonly Color XACCGraph_DefaultLineColor = new Color(0.2f, 0.9f, 0.3f, 1f);
        public static readonly Color XACCGraph_DefaultBorderColor = new Color(1f, 1f, 1f, 0.35f);
        public static readonly Color XACCGraph_DefaultGridColor = new Color(1f, 1f, 1f, 1f);
        public static readonly Color XACCGraph_DefaultAxisTextColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        public static readonly Color XACCGraph_DefaultValueTextColor = new Color(1f, 0.9f, 0.3f, 1f);

        public Color XACCGraph_BgColor = XACCGraph_DefaultBgColor;
        public Color XACCGraph_LineColor = XACCGraph_DefaultLineColor;
        public Color XACCGraph_BorderColor = XACCGraph_DefaultBorderColor;
        public Color XACCGraph_GridColor = XACCGraph_DefaultGridColor;
        public Color XACCGraph_AxisTextColor = XACCGraph_DefaultAxisTextColor;
        public Color XACCGraph_ValueTextColor = XACCGraph_DefaultValueTextColor;
        public bool XACCGraph_UseCustomFont;
        public string XACCGraph_FontPath = "";

        public bool ShowTimingScatter;
        public bool TimingScatter_ShowEnd;
        public float TimingScatter_X = 0.05f;
        public float TimingScatter_Y = 0.20f;
        public float TimingScatter_Width = 320f;
        public float TimingScatter_Height = 140f;
        public float TimingScatter_Scale = 1.0f;
        public int TimingScatter_SampleCount = 200;
        public bool TimingScatter_ShowAllPoints;
        public int TimingScatter_MaxRenderPoints = DefaultScatterRenderPoints;
        public float TimingScatter_PointSize = 4f;
        public bool TimingScatter_UseHitAxis;
        public bool TimingScatter_AutoScroll;
        public bool TimingScatter_UseJudgeColor = true;
        public bool TimingScatter_ShowZeroLine = true;
        public bool TimingScatter_ShowAvgLine = true;
        public bool TimingScatter_ShowBorder;
        public bool TimingScatter_IgnoreOutliers;
        public bool TimingScatter_ShowPerfInfo;
        public bool TimingScatter_ShowJudgeBands = true;
        public bool TimingScatter_ShowXpBand = true;
        public bool TimingScatter_BandAutoWindow = true;
        public float TimingScatter_BandThresholdBpm = 310f;

        public static readonly Color TimingScatter_DefaultBgColor = new Color(0f, 0f, 0f, 0.60f);
        public static readonly Color TimingScatter_DefaultGridColor = new Color(1f, 1f, 1f, 0.35f);
        public static readonly Color TimingScatter_DefaultZeroLineColor = new Color(1f, 1f, 1f, 0.65f);
        public static readonly Color TimingScatter_DefaultAvgLineColor = new Color(1f, 0.85f, 0.20f, 0.95f);
        public static readonly Color TimingScatter_DefaultPointColor = new Color(0.30f, 0.76f, 1f, 1f);
        public static readonly Color TimingScatter_DefaultAxisTextColor = new Color(0.80f, 0.80f, 0.80f, 1f);
        public static readonly Color TimingScatter_DefaultBorderColor = new Color(1f, 1f, 1f, 0.35f);
        public static readonly Color TimingScatter_DefaultBandPerfectColor = new Color(0.25f, 0.90f, 0.35f, 0.14f);
        public static readonly Color TimingScatter_DefaultBandElPerfectColor = new Color(1f, 0.85f, 0.20f, 0.12f);
        public static readonly Color TimingScatter_DefaultBandEarlyLateColor = new Color(0.95f, 0.40f, 0.30f, 0.10f);
        public static readonly Color TimingScatter_DefaultBandXpColor = new Color(77f / 255f, 204f / 255f, 1f, 0.14f);

        public Color TimingScatter_BgColor = TimingScatter_DefaultBgColor;
        public Color TimingScatter_GridColor = TimingScatter_DefaultGridColor;
        public Color TimingScatter_ZeroLineColor = TimingScatter_DefaultZeroLineColor;
        public Color TimingScatter_AvgLineColor = TimingScatter_DefaultAvgLineColor;
        public Color TimingScatter_PointColor = TimingScatter_DefaultPointColor;
        public Color TimingScatter_AxisTextColor = TimingScatter_DefaultAxisTextColor;
        public Color TimingScatter_BorderColor = TimingScatter_DefaultBorderColor;
        public Color TimingScatter_BandPerfectColor = TimingScatter_DefaultBandPerfectColor;
        public Color TimingScatter_BandElPerfectColor = TimingScatter_DefaultBandElPerfectColor;
        public Color TimingScatter_BandEarlyLateColor = TimingScatter_DefaultBandEarlyLateColor;
        public Color TimingScatter_BandXpColor = TimingScatter_DefaultBandXpColor;
        public bool TimingScatter_UseCustomFont;
        public string TimingScatter_FontPath = "";
        
        public float LogGraph_UIScale = 1.25f;
        public float LogGraph_CornerScale = 0.4f;
        public float LogGraph_WindowWidth = 1440f;
        public float LogGraph_WindowHeight = 670f;
        public bool LogGraph_UseHitAxis;
        public bool LogGraph_UseJudgeColor = true;
        public bool LogGraph_DistinguishPlayers = true;
        public bool LogGraph_ShowZeroLine = true;
        public bool LogGraph_ShowAvgLine = true;
        public bool LogGraph_ShowGrid = true;
        public bool LogGraph_ShowJudgeBands = true;
        public bool LogGraph_ShowXpBand = true;
        public bool LogGraph_ShowHitDetails;
        public bool LogGraph_ShowPerfInfo;
        public bool LogGraph_BandUseLogDifficulty = true;
        public float LogGraph_BandThresholdBpm = 310f;
        public bool LogGraph_IgnoreOutliers;
        public bool LogGraph_ShowAllPoints;
        public int LogGraph_MaxRenderPoints = DefaultScatterRenderPoints;
        public float LogGraph_PointSize = 4f;
        public static readonly Color LogGraph_DefaultBgColor = new Color(0.106f, 0.106f, 0.106f, 1f);
        public static readonly Color LogGraph_DefaultGridColor = new Color(1f, 1f, 1f, 0.16f);
        public static readonly Color LogGraph_DefaultZeroLineColor = new Color(1f, 1f, 1f, 0.65f);
        public static readonly Color LogGraph_DefaultAvgLineColor = new Color(1f, 0.85f, 0.20f, 0.95f);
        public static readonly Color LogGraph_DefaultPointColor = new Color(0.30f, 0.76f, 1f, 1f);
        public static readonly Color LogGraph_DefaultAxisTextColor = new Color(0.80f, 0.80f, 0.80f, 1f);
        public static readonly Color LogGraph_DefaultBandPerfectColor = new Color(0.25f, 0.90f, 0.35f, 0.14f);
        public static readonly Color LogGraph_DefaultBandElPerfectColor = new Color(1f, 0.85f, 0.20f, 0.12f);
        public static readonly Color LogGraph_DefaultBandEarlyLateColor = new Color(0.95f, 0.40f, 0.30f, 0.10f);
        public static readonly Color LogGraph_DefaultBandXpColor = new Color(77f / 255f, 204f / 255f, 1f, 0.14f);

        public Color LogGraph_BgColor = LogGraph_DefaultBgColor;
        public Color LogGraph_GridColor = LogGraph_DefaultGridColor;
        public Color LogGraph_ZeroLineColor = LogGraph_DefaultZeroLineColor;
        public Color LogGraph_AvgLineColor = LogGraph_DefaultAvgLineColor;
        public Color LogGraph_PointColor = LogGraph_DefaultPointColor;
        public Color LogGraph_AxisTextColor = LogGraph_DefaultAxisTextColor;
        public Color LogGraph_BandPerfectColor = LogGraph_DefaultBandPerfectColor;
        public Color LogGraph_BandElPerfectColor = LogGraph_DefaultBandElPerfectColor;
        public Color LogGraph_BandEarlyLateColor = LogGraph_DefaultBandEarlyLateColor;
        public Color LogGraph_BandXpColor = LogGraph_DefaultBandXpColor;
        public bool LogGraph_UseCustomFont;
        public string LogGraph_FontPath = "";

        public bool SessionReport_Enabled;

        public bool EditorHits_Enabled;
        public float EditorHits_MarkerSize = 35f;
        public float EditorHits_AngleScale = 1f;
        public bool EditorHits_ShowTooltip = true;
        public float EditorHits_MarkerOpacity = 1f;
        public int EditorHits_ColorMode;
        public int EditorHits_MarkerShape;
        public bool EditorHits_DimUnmatched = true;
        public bool EditorHits_PanelVisible = true;
        public KeyCode EditorHits_PanelKey = KeyCode.F6;
        public float EditorHits_PanelScale = 1f;
        public float EditorHits_PanelWidth = 280f;
        public float EditorHits_PanelX = -1f;
        public float EditorHits_PanelY = -1f;

        public bool Title_EnableXPerfect;
        public bool Planet_EnableXPerfect;
        public bool HUD_EnableXPerfect;
        public bool Logger_EnableXPerfect;

        public bool EnableLogging;
        public bool LogAutoplay;
        public bool LogFullClearOnly;
        public bool Logger_ShowAngle;
        public string LogDirectory = DefaultLogDirectory();
        public int PercLog = 4;
        public int LogBufferSizeKB = 64;

        public bool UseHookMode;
        public bool DisableInputHooks;
        public bool UseJsonWriter;

        public bool AnalyzerBridgeEnabled = true;
        public int AnalyzerBridgePort;
        public int AnalyzerBridgeTimeoutSec = LogAnalyzerBridge.DefaultTimeoutSeconds;

        public bool JipperOverlayerTagsEnabled;

        public bool LiveServerEnabled;
        public string LiveServerAddress = LiveHitServer.DefaultAddress;
        public int LiveServerPort = LiveHitServer.DefaultPort;
        public int LiveServerHeartbeatSec = LiveHitServer.DefaultHeartbeatSec;
        public int LiveServerRingCapacity = LiveHitServer.DefaultRingCapacity;
        public int LiveServerQueueCapacity = LiveHitServer.DefaultQueueCapacity;
        public bool LiveServerPushAngle = true;
        public bool LiveServerPushMarginScale = true;
        public bool LiveServerPushTempo = true;

        public int Judge_Version;
        public bool Judge_AutoFallback = true;

        public int Graph_RedrawIntervalMs;
        public bool PatchExceptionGuard = true;

        public int LogSort = 0;

        public int LogListDrawBudget = 60;

        public bool LogAutoClean;

        public int LogKeepCount = 50;

        public bool Diag_GraphBounds;
        public bool Diag_PerfLogEnabled;
        public bool Diag_InputTrace;
        public bool Diag_TrackMeshBounds;
        public bool Diag_UpdateTrace;
        public float Diag_BoundsIntervalSec = 1f;
        public float Diag_BoundsTolerancePx = 0.5f;
        public int Diag_BoundsLogLimit = 40;
        public float Diag_BoundsLogRepeatSec = 5f;
        public int Diag_ScatterWarningLimit = 5;

        public bool Debug_CustomUpdateUrl;
        public string Debug_UpdateUrl = string.Empty;
        public bool Debug_SkipUpdateChecksum;
        public bool Debug_SkipTlsValidation;

        [JsonIgnore]
        public bool InsecureUpdateDebugEnabled
        {
            get { return Debug_SkipUpdateChecksum || Debug_SkipTlsValidation; }
        }

        public static readonly Color Theme_DefaultPrimary = new Color(0.0784f, 0.3216f, 0.8f, 1f);
        public static readonly Color Theme_DefaultBackground = Color.black;
        public static readonly Color Theme_DefaultElement = new Color(0.1451f, 0.1529f, 0.1686f, 1f);
        public static readonly Color Theme_LegacyElement = new Color(0.1922f, 0.2f, 0.2196f, 1f);
        public static readonly Color Theme_DefaultText = new Color(0.9137f, 0.9255f, 0.9373f, 1f);

        public bool NewSettingsUI = true;
        public Color Theme_Primary = Theme_DefaultPrimary;
        public Color Theme_Background = Theme_DefaultBackground;
        public Color Theme_Element = Theme_DefaultElement;
        public Color Theme_Text = Theme_DefaultText;

        public const int LogSort_Time = 0;
        public const int LogSort_Size = 1;
        public const int LogSort_SongName = 2;

        //ml only
        public KeyCode ConfigKey = KeyCode.F9;
        public HotkeyModifiers ConfigKeyModifiers = HotkeyModifiers.None;
        public KeyCode ReportKey = KeyCode.F10;
        public bool ShowConfigHintOnStart;
        public float WindowScale = 1f;
        public const float MinWindowScale = 0.75f;
        public const float MaxWindowScale = 2f;
        
        
        
        public const int MinScatterRenderPoints = 20;
        public const int DefaultScatterRenderPoints = 3000;
        public const int MaxScatterRenderPoints = 6000;
        public const int CurrentSettingsVersion = 18;
        public const string UpdateChannelStable = "stable";
        public const string UpdateChannelPreview = "preview";
        public const string UpdateChannelCustom = "custom";
        public int SettingsVersion;

        #region cfgsettings
        
        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Converters = { new ColorConverter() }
        };

        public static Settings Load(string modPath)
        {
            string filePath = Path.Combine(modPath, "Settings.json");
            try
            {
                if (File.Exists(filePath))
                {
                    string json = File.ReadAllText(filePath);
                    var settings = JsonConvert.DeserializeObject<Settings>(json, JsonSettings);
                    if (settings != null)
                    {
                        if (settings.ConfigKey == KeyCode.None)
                        {
                            settings.ConfigKey = KeyCode.F9;
                            settings.ConfigKeyModifiers = HotkeyModifiers.None;
                        }
                        int loadedVersion = settings.SettingsVersion;
                        bool isLegacyConfig = json.IndexOf("settingsVersion", StringComparison.OrdinalIgnoreCase) < 0;
                        bool needsRewrite = loadedVersion != CurrentSettingsVersion || !SettingsJsonConverter.HasCurrentLayout(json);
                        if (needsRewrite) BackupSettingsBeforeMigration(filePath);
                        settings.Migrate(isLegacyConfig);
                        settings.Sanitize();
                        if (needsRewrite) settings.Save(modPath);
                        return settings;
                    }
                }
            }
            catch (Exception e)
            {
                ModContext.Logger?.Error($"Failed to load settings: {e.Message}");
            }
            return new Settings
            {
                SettingsVersion = CurrentSettingsVersion,
                Ratio_Mode = RatioMode_NormalPerfect
            };
        }

        private static void BackupSettingsBeforeMigration(string filePath)
        {
            try
            {
                File.Copy(filePath, filePath + ".bak", true);
                ModContext.Logger?.Log("Backed up settings to " + filePath + ".bak");
            }
            catch (Exception e)
            {
                ModContext.Logger?.Warning($"Failed to back up settings: {e.Message}");
            }
        }
        
        private void Migrate(bool isLegacyConfig)
        {
            bool migrated = false;

            if (isLegacyConfig || SettingsVersion < 1)
            {
                ReplacePerfectMinus = ReplacePerfect;
                ReplacePerfectPlus = ReplacePerfect;
                ReplaceXPerfect = Planet_EnableXPerfect;
                ReplaceOverPress = ReplaceFailMiss;
                ReplaceAuto = false;

                migrated = true;
            }

            if (SettingsVersion < 2)
            {
                if (Mathf.Approximately(TimingScatter_BandXpColor.r, 77f / 255f) &&
                    Mathf.Approximately(TimingScatter_BandXpColor.g, 204f / 255f) &&
                    Mathf.Approximately(TimingScatter_BandXpColor.b, 1f) &&
                    Mathf.Approximately(TimingScatter_BandXpColor.a, 1f))
                {
                    TimingScatter_BandXpColor.a = TimingScatter_BandPerfectColor.a;
                }

                migrated = true;
            }

            if (SettingsVersion < 5 &&
                (Mathf.Approximately(EditorHits_MarkerSize, 4f) || Mathf.Approximately(EditorHits_MarkerSize, 7f)))
            {
                EditorHits_MarkerSize = 35f;
                migrated = true;
            }

            if (SettingsVersion < 6 && SameColor(Theme_Element, Theme_LegacyElement))
            {
                Theme_Element = Theme_DefaultElement;
                migrated = true;
            }

            if (SettingsVersion < 8 && !NewSettingsUI)
            {
                NewSettingsUI = true;
                migrated = true;
            }

            if (SettingsVersion < 9 && IsLegacyLogDirectory(LogDirectory))
            {
                LogDirectory = DefaultLogDirectory();
                migrated = true;
            }

            if (SettingsVersion < 11)
            {
                if (string.IsNullOrWhiteSpace(Update_SourceUrl) && Debug_CustomUpdateUrl && !string.IsNullOrWhiteSpace(Debug_UpdateUrl))
                    Update_SourceUrl = Debug_UpdateUrl.Trim();
                Debug_CustomUpdateUrl = false;
                migrated = true;
            }

            if (SettingsVersion < 12 && Update_Channel != UpdateChannelCustom && !string.IsNullOrWhiteSpace(Update_SourceUrl))
            {
                Update_Channel = UpdateChannelCustom;
                migrated = true;
            }

            if (SettingsVersion < 13 && !AnalyzerBridgeEnabled)
            {
                AnalyzerBridgeEnabled = true;
                migrated = true;
            }

            if (SettingsVersion < 14)
            {
                if (LiveServerPort <= 0 || LiveServerPort > 65535) LiveServerPort = LiveHitServer.DefaultPort;
                migrated = true;
            }

            if (SettingsVersion < 15)
            {
                LiveServerEnabled = false;
                migrated = true;
            }

            if (SettingsVersion < 17)
            {
                if (TimingScatter_MaxRenderPoints == 800) TimingScatter_MaxRenderPoints = DefaultScatterRenderPoints;
                if (LogGraph_MaxRenderPoints == 800) LogGraph_MaxRenderPoints = DefaultScatterRenderPoints;
                migrated = true;
            }

            if (SettingsVersion < CurrentSettingsVersion)
            {
                SettingsVersion = CurrentSettingsVersion;
                migrated = true;
            }

            if (Ratio_Mode < 0)
            {
                Ratio_Mode = Ratio_UseXPerfect ? RatioMode_XPerfect : RatioMode_NormalPerfect;
                migrated = true;
            }

            if (migrated)
            {
                ModContext.Logger?.Log("Settings migrated to ver " + CurrentSettingsVersion);
            }
        }
        
        public static string DefaultLogDirectory()
        {
            string root = ModContext.DataPath;
            if (string.IsNullOrEmpty(root)) return Path.GetFullPath(Path.Combine(Application.dataPath, "../Mods/TimingShow/Logs"));
            return Path.GetFullPath(Path.Combine(root, "Logs"));
        }

        public static bool IsLegacyLogDirectory(string logDirectory)
        {
            if (string.IsNullOrWhiteSpace(logDirectory)) return true;
            try
            {
                string absolute = Path.IsPathRooted(logDirectory)
                    ? Path.GetFullPath(logDirectory)
                    : Path.GetFullPath(Path.Combine(Application.dataPath, "..", logDirectory));
                string legacy = Path.GetFullPath(Path.Combine(Application.dataPath, "../Mods/TimingShow/Logs"));
                return string.Equals(absolute.TrimEnd('\\', '/'), legacy.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool SameColor(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.001f && Mathf.Abs(a.g - b.g) < 0.001f &&
                   Mathf.Abs(a.b - b.b) < 0.001f && Mathf.Abs(a.a - b.a) < 0.001f;
        }
        
        private static string StripValueSuffix(string format)
        {
            if (string.IsNullOrEmpty(format)) return format;
            return format
                .Replace("{0}ms", "{0}")
                .Replace("{0}°", "{0}")
                .Replace("{0}:1", "{0}");
        }

        public void Sanitize()
        {
            HUD_Format = StripValueSuffix(HUD_Format);
            if (AvgHUD_Format == "Avg - {0}") AvgHUD_Format = "AvgTiming - {0}";
            AvgHUD_Format = StripValueSuffix(AvgHUD_Format);
            URHUD_Format = StripValueSuffix(URHUD_Format);
            RatioHUD_Format = StripValueSuffix(RatioHUD_Format);

            XACCGraph_X = Mathf.Clamp01(XACCGraph_X);
            XACCGraph_Y = Mathf.Clamp01(XACCGraph_Y);
            XACCGraph_Width = Mathf.Clamp(XACCGraph_Width, 80f, 1200f);
            XACCGraph_Height = Mathf.Clamp(XACCGraph_Height, 40f, 600f);
            XACCGraph_Scale = Mathf.Clamp(XACCGraph_Scale, 0.2f, 3f);

            TimingScatter_X = Mathf.Clamp01(TimingScatter_X);
            TimingScatter_Y = Mathf.Clamp01(TimingScatter_Y);
            TimingScatter_Width = Mathf.Clamp(TimingScatter_Width, 80f, 1200f);
            TimingScatter_Height = Mathf.Clamp(TimingScatter_Height, 40f, 600f);
            TimingScatter_Scale = Mathf.Clamp(TimingScatter_Scale, 0.2f, 3f);
            TimingScatter_SampleCount = Mathf.Clamp(TimingScatter_SampleCount, 10, 20000);
            TimingScatter_MaxRenderPoints = Mathf.Clamp(TimingScatter_MaxRenderPoints, MinScatterRenderPoints, MaxScatterRenderPoints);
            TimingScatter_PointSize = Mathf.Clamp(TimingScatter_PointSize, 1f, 12f);
            TimingScatter_BandThresholdBpm = Mathf.Clamp(TimingScatter_BandThresholdBpm, 100f, 600f);

            EditorHits_MarkerSize = Mathf.Clamp(EditorHits_MarkerSize, 1f, 100f);
            EditorHits_AngleScale = Mathf.Clamp(EditorHits_AngleScale, 0f, 3f);
            EditorHits_MarkerOpacity = Mathf.Clamp(EditorHits_MarkerOpacity, 0.1f, 1f);
            EditorHits_ColorMode = Mathf.Clamp(EditorHits_ColorMode, 0, 2);
            EditorHits_MarkerShape = Mathf.Clamp(EditorHits_MarkerShape, 0, 2);
            EditorHits_PanelScale = Mathf.Clamp(EditorHits_PanelScale, 0.75f, 2.5f);
            EditorHits_PanelWidth = Mathf.Clamp(EditorHits_PanelWidth, 240f, 460f);

            Judge_Version = Mathf.Clamp(Judge_Version, 0, 2);
            Graph_RedrawIntervalMs = Mathf.Clamp(Graph_RedrawIntervalMs, 0, 1000);

            WindowScale = Mathf.Clamp(WindowScale, MinWindowScale, MaxWindowScale);
            ConfigKeyModifiers &= HotkeyModifiers.Ctrl | HotkeyModifiers.Shift | HotkeyModifiers.Alt;
            LogGraph_MaxRenderPoints = Mathf.Clamp(LogGraph_MaxRenderPoints, MinScatterRenderPoints, MaxScatterRenderPoints);
            LogGraph_PointSize = Mathf.Clamp(LogGraph_PointSize, 1f, 12f);
            LogGraph_BandThresholdBpm = Mathf.Clamp(LogGraph_BandThresholdBpm, 100f, 600f);
            LogGraph_UIScale = Mathf.Clamp(LogGraph_UIScale, 0.75f, 3f);
            LogGraph_CornerScale = Mathf.Clamp(LogGraph_CornerScale, 0f, 2f);
            
            if (LogGraph_WindowWidth > 0f) LogGraph_WindowWidth = Mathf.Clamp(LogGraph_WindowWidth, 480f, 1920f);
            if (LogGraph_WindowHeight > 0f) LogGraph_WindowHeight = Mathf.Clamp(LogGraph_WindowHeight, 260f, 1080f);
            
            Perc1 = Mathf.Clamp(Perc1, 0, 5);
            Perc2 = Mathf.Clamp(Perc2, 0, 5);
            Perc3 = Mathf.Clamp(Perc3, 0, 5);
            Perc4 = Mathf.Clamp(Perc4, 0, 5);
            PercHUD = Mathf.Clamp(PercHUD, 0, 5);
            PercAvgHUD = Mathf.Clamp(PercAvgHUD, 0, 5);
            PercURHUD = Mathf.Clamp(PercURHUD, 0, 5);
            PercRatioHUD = Mathf.Clamp(PercRatioHUD, 0, 5);
            PercLog = Mathf.Clamp(PercLog, 0, 5);
            Update_CheckDelaySec = Mathf.Clamp(Update_CheckDelaySec, 0, 300);
            Update_Channel = ChannelName(ChannelIndex(Update_Channel));
            Update_SourceUrl = (Update_SourceUrl ?? string.Empty).Trim();
            Update_ProxyUrl = (Update_ProxyUrl ?? string.Empty).Trim();
            Update_SkippedVersion = (Update_SkippedVersion ?? string.Empty).Trim();
            LiveServerAddress = string.IsNullOrWhiteSpace(LiveServerAddress) ? LiveHitServer.DefaultAddress : LiveServerAddress.Trim();
            LiveServerPort = Mathf.Clamp(LiveServerPort, 0, 65535);
            LiveServerHeartbeatSec = Mathf.Clamp(LiveServerHeartbeatSec, LiveHitServer.MinHeartbeatSec, LiveHitServer.MaxHeartbeatSec);
            LiveServerRingCapacity = Mathf.Clamp(LiveServerRingCapacity, LiveHitServer.MinRingCapacity, LiveHitServer.MaxRingCapacity);
            LiveServerQueueCapacity = Mathf.Clamp(LiveServerQueueCapacity, LiveHitServer.MinQueueCapacity, LiveHitServer.MaxQueueCapacity);
        }

        public static int ChannelIndex(string channel)
        {
            if (string.Equals(channel, UpdateChannelPreview, StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(channel, UpdateChannelCustom, StringComparison.OrdinalIgnoreCase)) return 2;
            return 0;
        }

        public static string ChannelName(int index)
        {
            if (index == 1) return UpdateChannelPreview;
            if (index == 2) return UpdateChannelCustom;
            return UpdateChannelStable;
        }

        public void Save(string modPath)
        {
            try
            {
                string filePath = Path.Combine(modPath, "Settings.json");
                string json = JsonConvert.SerializeObject(this, Formatting.Indented, JsonSettings);
                File.WriteAllText(filePath, json);
            }
            catch (Exception e)
            {
                ModContext.Logger?.Error($"Failed to save settings: {e.Message}");
            }
        }
            
        #endregion
    }
}
