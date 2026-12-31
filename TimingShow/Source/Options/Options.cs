using System;
using System.IO;
using System.Diagnostics;
using UnityEngine;
using UnityFileDialog;
using static TimingShow.Options.OptionsWidgets;
using TimingShow.Bridge;
using TimingShow.Patches;
using TimingShow.Update;

namespace TimingShow.Options
{
    public static class Options
    {
        private static string _bufferSizeText;
        private static string _maxPointsText;
        private static string _analyzerPortText;
        private static string _analyzerTimeoutText;
        private static string _livePortText;
        private static string _liveAddressText;
        private static string _liveHeartbeatText;
        private static string _liveRingText;
        private static string _liveQueueText;
        private static string _scatterSampleCountText;
        private static string _scatterMaxPointsText;
        private static string _diagBoundsIntervalText;
        private static string _diagBoundsToleranceText;
        private static string _diagBoundsLogLimitText;
        private static string _diagBoundsRepeatText;
        private static string _scatterWarningLimitText;
        private static string _logListDrawBudgetText;
        private static string _graphRedrawIntervalText;
        private static string _updateCheckDelayText;
        private static bool _capturingPanelKey;
        private static int _panelKeySuppressFrame = -1;
        private static GUIStyle _warningLabelStyle;
        private static string _cacheStatus;

        internal static bool HotkeySuppressed
        {
            get { return Ui.UiBridge.SuppressReportHotkey; }
        }

        internal static bool HitPanelHotkeySuppressed
        {
            get
            {
                if (_capturingPanelKey || _panelKeySuppressFrame == Time.frameCount) return true;
                return ModContext.Settings != null && ModContext.Settings.NewSettingsUI
                    && Ui.UiBridge.Available && Ui.UiBridge.IsCapturingKey;
            }
        }

        private static bool _showOtherSettings;
        private static bool _showAdvancedSettings;
        private static bool _showDebugSettings;
        private static bool _uiNoticeClosed;
        private static int _uiNoticeFailureSeen;

        private static bool _foldoutTitleSettings;
        private static bool _foldoutPlanetSettings;
        private static bool _foldoutReplaceSettings;
        private static bool _foldoutDeathSettings;
        private static bool _foldoutWinSettings;
        private static bool _foldoutTimingHUD;
        private static bool _foldoutAvgHUD;
        private static bool _foldoutURHUD;
        private static bool _foldoutRatioHUD;
        private static bool _foldoutLogging;
        private static bool _foldoutXACCGraph;
        private static bool _foldoutTimingScatter;
        private static bool _foldoutEditorHits;

        public static void OnGUI()
        {
            if (!ModContext.IsConfigOpen)
            {
                OptionLogList.OnConfigOpened();
                _capturingPanelKey = false;
            }

            OptionsWidgets.BeginFrame();
            ModContext.LastConfigGuiFrame = Time.frameCount;
            ModContext.UIDirty = true;
            // Poll only during Layout: loading the UI between Layout and Repaint would
            // change the IMGUI layout and leave the previous frame's groups unbalanced.
            if (!ModEntry.UiAvailable && Event.current.type == EventType.Layout) Ui.UiComponentInstaller.Poll();

            if (ModContext.Settings != null && ModContext.Settings.NewSettingsUI && Ui.UiBridge.DrawSettingsPage())
            {
                return;
            }

            UpdateBridge.DrawBanner();
            DrawUiMissingNotice();
            string ciVersion = CiVersionBanner.Text();
            if (ciVersion != null) DrawCiVersionWarning(ciVersion);
            if (ModContext.Settings.InsecureUpdateDebugEnabled) DrawInsecureUpdateWarning();
            DrawLanguageSettings();
            DrawTitleSettings();
            DrawPlanetSettings();
            DrawDeathAndWinSettings();
            DrawTimingHUD();
            DrawAvgHUD();
            DrawURHUD();
            DrawRatioHUD();
            DrawXACCGraphSettings();
            DrawTimingScatterSettings();
            DrawEditorHitSettings();
            DrawLoggingSettings();
            DrawSessionControls();
            OptionLogList.Draw();
            DrawOtherSettings();
            DrawAdvancedSettings();
            CiVersionFooter.Draw();
        }


        private static void DrawLanguageSettings()
        {
            GUILayout.BeginHorizontal();
            foreach (string langCode in i18n.AvailableLanguages)
            {
                if (ActiveButton(i18n.DisplayName(langCode), ModContext.Settings.Language == langCode, 100))
                {
                    ModContext.Settings.Language = langCode;
                    ModContext.Settings.AutoLanguage = false;
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
        }

        private static void DrawTitleSettings()
        {
            FoldoutToggle(i18n.T("Toggle_Title"), ref ModContext.Settings.ShowInSongTitle, ref _foldoutTitleSettings);
            if (ModContext.Settings.ShowInSongTitle && _foldoutTitleSettings)
            {
                SliderInt("Label_Precision", ref ModContext.Settings.Perc1, 0, 5);
                SliderInt("Label_FontSize", ref ModContext.Settings.Title_FontSize, 20, 200);
                Toggle(ref ModContext.Settings.Title_UseJudgeColor, "HUD_UseJudgeColor");
                if (ModContext.Settings.Title_UseJudgeColor)
                {
                    if (!HitMarginCompat.IsR150)
                        Toggle(ref ModContext.Settings.Title_EnableXPerfect, "Enable_XP", OptionsWidgets.ContentIndent + 20f);
                }
                Toggle(ref ModContext.Settings.Title_ShowAngle, "Toggle_ShowAngle");
                Toggle(ref ModContext.Settings.Title_Bump, "Toggle_Bump");
            }
        }

        private static void DrawPlanetSettings()
        {
            FoldoutToggle(i18n.T("Toggle_Planet"), ref ModContext.Settings.ShowOnPlanet, ref _foldoutPlanetSettings);

            if (ModContext.Settings.ShowOnPlanet && _foldoutPlanetSettings)
            {
                SliderInt("Label_Precision", ref ModContext.Settings.Perc2, 0, 5);
                SliderInt("Label_FontSize", ref ModContext.Settings.Planet_FontSize, 20, 200);
                Toggle(ref ModContext.Settings.Planet_ShowAngle, "Toggle_ShowAngle");
                if (!HitMarginCompat.IsR150)
                    Toggle(ref ModContext.Settings.Planet_EnableXPerfect, "Enable_XP");

                string replaceArrow = _foldoutReplaceSettings ? "▲" : "▼";
                GUILayout.BeginHorizontal();
                {
                    GUILayout.Space(OptionsWidgets.ContentIndent);
                    if (GUILayout.Button($"{i18n.T("Setting_Title")} {replaceArrow}", GUILayout.ExpandWidth(false)))
                        _foldoutReplaceSettings = !_foldoutReplaceSettings;
                }
                GUILayout.EndHorizontal();

                if (!_foldoutReplaceSettings) return;

                GUILayout.BeginHorizontal();
                {
                    GUILayout.Space(OptionsWidgets.ContentIndent);
                    GUILayout.BeginVertical();
                    {
                        Toggle(ref ModContext.Settings.ReplaceFailOverload, "Toggle_FailOverload", 0);
                        Toggle(ref ModContext.Settings.ReplaceTooEarly, "Toggle_TooEarly", 0);
                        Toggle(ref ModContext.Settings.ReplaceVeryEarly, "Toggle_VeryEarly", 0);
                        Toggle(ref ModContext.Settings.ReplaceEarlyPerfect, "Toggle_EarlyPerfect", 0);


                        if (HitMarginCompat.IsR150)
                            Toggle(ref ModContext.Settings.ReplacePerfectMinus, "Toggle_PerfectMinus", 0);
                        else
                            Toggle(ref ModContext.Settings.ReplacePerfect, "Toggle_Perfect", 0);
                        
                        if (HitMarginCompat.HasNativeXPerfect)
                        {
                            Toggle(ref ModContext.Settings.ReplaceXPerfect, "Toggle_XPerfect", 0);
                            Toggle(ref ModContext.Settings.ReplacePerfectPlus, "Toggle_PerfectPlus", 0);
                        }

                        Toggle(ref ModContext.Settings.ReplaceLatePerfect, "Toggle_LatePerfect", 0);
                        Toggle(ref ModContext.Settings.ReplaceVeryLate, "Toggle_VeryLate", 0);
                        Toggle(ref ModContext.Settings.ReplaceTooLate, "Toggle_TooLate", 0);
                        Toggle(ref ModContext.Settings.ReplaceFailMiss, "Toggle_FailMiss", 0);
                        Toggle(ref ModContext.Settings.ReplaceMultipress, "Toggle_Multipress", 0);
                        Toggle(ref ModContext.Settings.ReplaceOverPress, "Toggle_OverPress", 0);
                        Toggle(ref ModContext.Settings.ReplaceAuto, "Toggle_Auto", 0);
                    }
                    GUILayout.EndVertical();
                }
                GUILayout.EndHorizontal();
            }
        }

        private static void DrawDeathAndWinSettings()
        {
            FoldoutToggle(i18n.T("Toggle_Death"), ref ModContext.Settings.ShowOnDeath, ref _foldoutDeathSettings);
            if (ModContext.Settings.ShowOnDeath && _foldoutDeathSettings)
            {
                SliderInt("Label_Precision", ref ModContext.Settings.Perc3, 0, 5);
                Toggle(ref ModContext.Settings.ShowOnDeath_ShowAvgTiming, "Toggle_Death_AvgTiming");
                Toggle(ref ModContext.Settings.ShowOnDeath_ShowUR, "Toggle_Death_UR");
                Toggle(ref ModContext.Settings.ShowOnDeath_ShowXACC, "Toggle_Death_XACC");
                Toggle(ref ModContext.Settings.ShowOnDeath_ShowRatio, "Toggle_Death_Ratio");
                SliderInt("Label_FontSize", ref ModContext.Settings.ShowOnDeath_FontSize, 20, 200);
            }
            
            FoldoutToggle(i18n.T("Toggle_Win"), ref ModContext.Settings.ShowInWinPage, ref _foldoutWinSettings);
            if (ModContext.Settings.ShowInWinPage && _foldoutWinSettings)
            {
                SliderInt("Label_Precision", ref ModContext.Settings.Perc4, 0, 5);
                Toggle(ref ModContext.Settings.ShowInWinPage_ShowAvgTiming, "Toggle_Death_AvgTiming");
                Toggle(ref ModContext.Settings.ShowInWinPage_ShowUR, "Toggle_Death_UR");
                Toggle(ref ModContext.Settings.ShowInWinPage_ShowRatio, "Toggle_Death_Ratio");
                Toggle(ref ModContext.Settings.Coop_WinPageAllPlayers, "Toggle_Coop_WinPageAllPlayers");
                SliderInt("Label_FontSize", ref ModContext.Settings.ShowInWinPage_FontSize, 20, 200);
            }
        }

        private static void DrawTimingHUD()
        {
            ToggleFold(i18n.T("Toggle_TimingHUD"), ref ModContext.Settings.ShowTimingHUD, ref _foldoutTimingHUD);
            if (ModContext.Settings.ShowTimingHUD && _foldoutTimingHUD)
            {
                HUDBase(
                    ref ModContext.Settings.HUD_x, ref ModContext.Settings.HUD_y, ref ModContext.Settings.HUD_scale,
                    ref ModContext.Settings.HUD_bold, ref ModContext.Settings.HUD_align, ref ModContext.Settings.HUD_Format,
                    ref ModContext.Settings.PercHUD
                );
                DrawHUDFontSettings(ref ModContext.Settings.HUD_UseCustomFont, ref ModContext.Settings.HUD_FontPath);
                Toggle(ref ModContext.Settings.HUD_UseJudgeColor, "HUD_UseJudgeColor");
                if (ModContext.Settings.HUD_UseJudgeColor)
                {
                    if (HitMarginCompat.IsR150)
                        Toggle(ref ModContext.Settings.HUD_FollowGameColor, "HUD_FollowGameColor", OptionsWidgets.ContentIndent + 20f);
                    else
                        Toggle(ref ModContext.Settings.HUD_EnableXPerfect, "Enable_XP", OptionsWidgets.ContentIndent + 20f);
                }
                Toggle(ref ModContext.Settings.HUD_ShowAngle, "Toggle_ShowAngle");
                Toggle(ref ModContext.Settings.HUD_Bump, "Toggle_Bump");
                Toggle(ref ModContext.Settings.Coop_TimingHUD, "Toggle_CoopPlayers");
            }
        }

        private static void DrawAvgHUD()
        {
            ToggleFold(i18n.T("Toggle_AvgHUD"), ref ModContext.Settings.ShowAvgHUD, ref _foldoutAvgHUD);
            if (ModContext.Settings.ShowAvgHUD && _foldoutAvgHUD)
            {
                HUDBase(
                    ref ModContext.Settings.AvgHUD_x, ref ModContext.Settings.AvgHUD_y, ref ModContext.Settings.AvgHUD_scale,
                    ref ModContext.Settings.AvgHUD_bold, ref ModContext.Settings.AvgHUD_align, ref ModContext.Settings.AvgHUD_Format,
                    ref ModContext.Settings.PercAvgHUD
                );
                DrawHUDFontSettings(ref ModContext.Settings.AvgHUD_UseCustomFont, ref ModContext.Settings.AvgHUD_FontPath);
                Toggle(ref ModContext.Settings.AvgHUD_Bump, "Toggle_Bump");
                Toggle(ref ModContext.Settings.Coop_AvgHUD, "Toggle_CoopPlayers");
            }
        }

        private static void DrawURHUD()
        {
            ToggleFold(i18n.T("Toggle_URHUD"), ref ModContext.Settings.ShowURHUD, ref _foldoutURHUD);
            if (ModContext.Settings.ShowURHUD && _foldoutURHUD)
            {
                HUDBase(
                    ref ModContext.Settings.URHUD_x, ref ModContext.Settings.URHUD_y, ref ModContext.Settings.URHUD_scale,
                    ref ModContext.Settings.URHUD_bold, ref ModContext.Settings.URHUD_align, ref ModContext.Settings.URHUD_Format,
                    ref ModContext.Settings.PercURHUD
                );
                DrawHUDFontSettings(ref ModContext.Settings.URHUD_UseCustomFont, ref ModContext.Settings.URHUD_FontPath);
                Toggle(ref ModContext.Settings.URHUD_Bump, "Toggle_Bump");
                Toggle(ref ModContext.Settings.Coop_URHUD, "Toggle_CoopPlayers");
            }
        }

        private static void DrawRatioHUD()
        {
            ToggleFold(i18n.T("Toggle_RatioHUD"), ref ModContext.Settings.ShowRatioHUD, ref _foldoutRatioHUD);
            if (ModContext.Settings.ShowRatioHUD && _foldoutRatioHUD)
            {
                HUDBase(
                    ref ModContext.Settings.RatioHUD_x, ref ModContext.Settings.RatioHUD_y, ref ModContext.Settings.RatioHUD_scale,
                    ref ModContext.Settings.RatioHUD_bold, ref ModContext.Settings.RatioHUD_align, ref ModContext.Settings.RatioHUD_Format,
                    ref ModContext.Settings.PercRatioHUD
                );
                DrawHUDFontSettings(ref ModContext.Settings.RatioHUD_UseCustomFont, ref ModContext.Settings.RatioHUD_FontPath);
                Toggle(ref ModContext.Settings.RatioHUD_Bump, "Toggle_Bump");
                Toggle(ref ModContext.Settings.Coop_RatioHUD, "Toggle_CoopPlayers");
                RatioModeButtons();
            }
        }

        private static void DrawHUDFontSettings(ref bool useCustomFont, ref string fontPath)
        {
            Toggle(ref useCustomFont, "Toggle_CustomFont");

            GUILayout.BeginHorizontal();
            GUILayout.Space(OptionsWidgets.ContentIndent);
            GUILayout.Label(i18n.T("Label_FontPath"), GUILayout.Width(100));
            string displayPath = string.IsNullOrWhiteSpace(fontPath) ? i18n.T("Label_GameFont") : fontPath;
            GUILayout.Label(displayPath, GUILayout.MinWidth(240), GUILayout.MaxWidth(450));

            if (GUILayout.Button(i18n.T("Btn_SelectFont"), GUILayout.Width(80)))
            {
                string initialDirectory = string.IsNullOrWhiteSpace(fontPath) ? "" : Path.GetDirectoryName(fontPath);
                string selectedFont = FileBrowser.PickFile(
                    initialDirectory,
                    "Font",
                    new[] { "ttf", "otf" },
                    i18n.T("Btn_SelectFont"));

                if (!string.IsNullOrWhiteSpace(selectedFont))
                {
                    string extension = Path.GetExtension(selectedFont);
                    if (string.Equals(extension, ".ttf", System.StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(extension, ".otf", System.StringComparison.OrdinalIgnoreCase))
                    {
                        fontPath = Path.GetFullPath(selectedFont);
                        useCustomFont = true;
                    }
                    else
                    {
                        ModContext.Logger?.Log("Unsupported HUD font file: " + selectedFont);
                    }
                }
            }
            GUILayout.EndHorizontal();
        }

        private static void DrawXACCGraphSettings()
        {
            ToggleFold(i18n.T("Toggle_XACCGraph"), ref ModContext.Settings.ShowXACCGraph, ref _foldoutXACCGraph);
            if (ModContext.Settings.ShowXACCGraph && _foldoutXACCGraph)
            {
                Toggle(ref ModContext.Settings.XACCGraph_ShowEnd, "Toggle_ShowEnd");
                Toggle(ref ModContext.Settings.XACCGraph_ShowPerfInfo, "Toggle_ShowPerfInfo");
                Toggle(ref ModContext.Settings.XACCGraph_ShowBorder, "Toggle_ShowBorder");
                SliderFloat("Label_XOffset", ref ModContext.Settings.XACCGraph_X, 0.0f, 1.0f);
                SliderFloat("Label_YOffset", ref ModContext.Settings.XACCGraph_Y, 0.0f, 1.0f);
                SliderFloat("Label_GraphWidth", ref ModContext.Settings.XACCGraph_Width, 80f, 1200f);
                SliderFloat("Label_GraphHeight", ref ModContext.Settings.XACCGraph_Height, 40f, 600f);
                SliderFloat("Label_Scale", ref ModContext.Settings.XACCGraph_Scale, 0.2f, 3.0f);
                IntField("Label_MaxPoints", ref _maxPointsText, ref ModContext.Settings.XACCGraph_MaxPoints, 20, 5000, 250);

                BeginColorPickerGrid();
                ColorPicker(i18n.T("Label_BgColor"), ref ModContext.Settings.XACCGraph_BgColor, Settings.XACCGraph_DefaultBgColor);
                ColorPicker(i18n.T("Label_LineColor"), ref ModContext.Settings.XACCGraph_LineColor, Settings.XACCGraph_DefaultLineColor);
                ColorPicker(i18n.T("Label_GridColor"), ref ModContext.Settings.XACCGraph_GridColor, Settings.XACCGraph_DefaultGridColor);
                ColorPicker(i18n.T("Label_AxisTextColor"), ref ModContext.Settings.XACCGraph_AxisTextColor, Settings.XACCGraph_DefaultAxisTextColor);
                ColorPicker(i18n.T("Label_InfoTextColor"), ref ModContext.Settings.XACCGraph_ValueTextColor, Settings.XACCGraph_DefaultValueTextColor);
                if (ModContext.Settings.XACCGraph_ShowBorder)
                    ColorPicker(i18n.T("Label_BorderColor"), ref ModContext.Settings.XACCGraph_BorderColor, Settings.XACCGraph_DefaultBorderColor);
                EndColorPickerGrid();

                DrawHUDFontSettings(ref ModContext.Settings.XACCGraph_UseCustomFont, ref ModContext.Settings.XACCGraph_FontPath);
            }
        }

        private static void DrawTimingScatterSettings()
        {
            ToggleFold(i18n.T("Toggle_TimingScatter"), ref ModContext.Settings.ShowTimingScatter, ref _foldoutTimingScatter);
            if (ModContext.Settings.ShowTimingScatter && _foldoutTimingScatter)
            {
                Toggle(ref ModContext.Settings.TimingScatter_ShowEnd, "Toggle_ShowEnd");
                Toggle(ref ModContext.Settings.TimingScatter_IgnoreOutliers, "Toggle_IgnoreOutliers");
                Toggle(ref ModContext.Settings.TimingScatter_ShowPerfInfo, "Toggle_ShowPerfInfo");
                SliderFloat("Label_XOffset", ref ModContext.Settings.TimingScatter_X, 0.0f, 1.0f);
                SliderFloat("Label_YOffset", ref ModContext.Settings.TimingScatter_Y, 0.0f, 1.0f);
                SliderFloat("Label_GraphWidth", ref ModContext.Settings.TimingScatter_Width, 80f, 1200f);
                SliderFloat("Label_GraphHeight", ref ModContext.Settings.TimingScatter_Height, 40f, 600f);
                SliderFloat("Label_Scale", ref ModContext.Settings.TimingScatter_Scale, 0.2f, 3.0f);
                Toggle(ref ModContext.Settings.TimingScatter_ShowAllPoints, "Toggle_ShowAllPoints");
                if (!ModContext.Settings.TimingScatter_ShowAllPoints)
                {
                    IntField("Label_SampleCount", ref _scatterSampleCountText, ref ModContext.Settings.TimingScatter_SampleCount, 10, 20000, 200);
                    IntField("Label_MaxRenderPoints", ref _scatterMaxPointsText, ref ModContext.Settings.TimingScatter_MaxRenderPoints, Settings.MinScatterRenderPoints, Settings.MaxScatterRenderPoints, Settings.DefaultScatterRenderPoints);
                }
                SliderFloat("Label_PointSize", ref ModContext.Settings.TimingScatter_PointSize, 1.0f, 12.0f);

                Toggle(ref ModContext.Settings.TimingScatter_UseHitAxis, "Toggle_UseHitAxis");
                if (!ModContext.Settings.TimingScatter_UseHitAxis) Toggle(ref ModContext.Settings.TimingScatter_AutoScroll, "Toggle_AutoScroll");
                Toggle(ref ModContext.Settings.TimingScatter_UseJudgeColor, "Toggle_UseJudgeColor");
                Toggle(ref ModContext.Settings.TimingScatter_ShowZeroLine, "Toggle_ShowZeroLine");
                Toggle(ref ModContext.Settings.TimingScatter_ShowAvgLine, "Toggle_ShowAvgLine");
                Toggle(ref ModContext.Settings.TimingScatter_ShowBorder, "Toggle_ShowBorder");
                Toggle(ref ModContext.Settings.TimingScatter_ShowJudgeBands, "Toggle_ShowJudgeBands");
                if (ModContext.Settings.TimingScatter_ShowJudgeBands)
                {
                    Toggle(ref ModContext.Settings.TimingScatter_BandAutoWindow, "Toggle_BandAutoWindow");
                    if (!ModContext.Settings.TimingScatter_BandAutoWindow)
                        SliderFloat("Label_BandThresholdBpm", ref ModContext.Settings.TimingScatter_BandThresholdBpm, 100f, 600f);

                    BeginColorPickerGrid();
                    ColorPicker(i18n.T("Label_BandPerfectColor"), ref ModContext.Settings.TimingScatter_BandPerfectColor, Settings.TimingScatter_DefaultBandPerfectColor);
                    ColorPicker(i18n.T("Label_BandElPerfectColor"), ref ModContext.Settings.TimingScatter_BandElPerfectColor, Settings.TimingScatter_DefaultBandElPerfectColor);
                    ColorPicker(i18n.T("Label_BandEarlyLateColor"), ref ModContext.Settings.TimingScatter_BandEarlyLateColor, Settings.TimingScatter_DefaultBandEarlyLateColor);
                    EndColorPickerGrid();
                }

                Toggle(ref ModContext.Settings.TimingScatter_ShowXpBand, "Toggle_ShowXpBand");
                if (ModContext.Settings.TimingScatter_ShowXpBand)
                {
                    BeginColorPickerGrid();
                    ColorPicker(i18n.T("Label_BandXpColor"), ref ModContext.Settings.TimingScatter_BandXpColor, Settings.TimingScatter_DefaultBandXpColor);
                    EndColorPickerGrid();
                }

                BeginColorPickerGrid();
                ColorPicker(i18n.T("Label_BgColor"), ref ModContext.Settings.TimingScatter_BgColor, Settings.TimingScatter_DefaultBgColor);
                ColorPicker(i18n.T("Label_GridColor"), ref ModContext.Settings.TimingScatter_GridColor, Settings.TimingScatter_DefaultGridColor);
                ColorPicker(i18n.T("Label_PointColor"), ref ModContext.Settings.TimingScatter_PointColor, Settings.TimingScatter_DefaultPointColor);
                ColorPicker(i18n.T("Label_ZeroLineColor"), ref ModContext.Settings.TimingScatter_ZeroLineColor, Settings.TimingScatter_DefaultZeroLineColor);
                ColorPicker(i18n.T("Label_AvgLineColor"), ref ModContext.Settings.TimingScatter_AvgLineColor, Settings.TimingScatter_DefaultAvgLineColor);
                ColorPicker(i18n.T("Label_AxisTextColor"), ref ModContext.Settings.TimingScatter_AxisTextColor, Settings.TimingScatter_DefaultAxisTextColor);
                if (ModContext.Settings.TimingScatter_ShowBorder)
                    ColorPicker(i18n.T("Label_BorderColor"), ref ModContext.Settings.TimingScatter_BorderColor, Settings.TimingScatter_DefaultBorderColor);
                EndColorPickerGrid();

                DrawHUDFontSettings(ref ModContext.Settings.TimingScatter_UseCustomFont, ref ModContext.Settings.TimingScatter_FontPath);
            }
        }
        
        private static void DrawEditorHitSettings()
        {
            ToggleFold(i18n.T("Toggle_EditorHits"), ref ModContext.Settings.EditorHits_Enabled, ref _foldoutEditorHits);
            if (!ModContext.Settings.EditorHits_Enabled || !_foldoutEditorHits) return;

            SliderFloat("HitPanel_PanelWidth", ref ModContext.Settings.EditorHits_PanelWidth, 240f, 460f);
            DrawHitPanelKeyRow();

            GUILayout.BeginHorizontal();
            {
                GUILayout.Space(ContentIndent);
                string toggleKey = ModContext.Settings.EditorHits_PanelVisible ? "Btn_HideHitPanel" : "Btn_ShowHitPanel";
                if (GUILayout.Button(i18n.T(toggleKey), GUILayout.Width(200)))
                    ModContext.Settings.EditorHits_PanelVisible = !ModContext.Settings.EditorHits_PanelVisible;
            }
            GUILayout.EndHorizontal();
        }

        private static void DrawHitPanelKeyRow()
        {
            if (ModContext.Settings == null) return;

            GUILayout.BeginHorizontal();
            {
                GUILayout.Space(ContentIndent);
                GUILayout.Label(i18n.T("Label_HitPanelKey"), GUILayout.Width(140));
                KeyCode key = ModContext.Settings.EditorHits_PanelKey;
                string keyText = _capturingPanelKey
                    ? i18n.T("Btn_PressKey")
                    : (key == KeyCode.None ? i18n.T("Status_Disabled") : key.ToString());
                if (GUILayout.Button(keyText, GUILayout.Width(140))) _capturingPanelKey = !_capturingPanelKey;
            }
            GUILayout.EndHorizontal();

            if (!_capturingPanelKey) return;

            Event keyEvent = Event.current;
            if (keyEvent == null || keyEvent.type != EventType.KeyDown || keyEvent.keyCode == KeyCode.None) return;

            if (keyEvent.keyCode != KeyCode.Escape) ModContext.Settings.EditorHits_PanelKey = keyEvent.keyCode;
            _capturingPanelKey = false;
            _panelKeySuppressFrame = Time.frameCount;
            keyEvent.Use();
        }

        private static void DrawLoggingSettings()
        {
            GUILayout.BeginVertical();
            {
                ToggleFold(i18n.T("Toggle_Logging"), ref ModContext.Settings.EnableLogging, ref _foldoutLogging);

                if (ModContext.Settings.EnableLogging && _foldoutLogging)
                {
                SliderInt("Label_Precision", ref ModContext.Settings.PercLog, 0, 5);
                if (!HitMarginCompat.IsR150)
                    Toggle(ref ModContext.Settings.Logger_EnableXPerfect, "Enable_XP");
                Toggle(ref ModContext.Settings.Logger_ShowAngle, "Toggle_ShowAngle");
                Toggle(ref ModContext.Settings.LogAutoplay, "Toggle_LogAutoplay");
                Toggle(ref ModContext.Settings.UseJsonWriter, "Toggle_UseJsonWriter");
                Toggle(ref ModContext.Settings.LogFullClearOnly, "Toggle_LogFullClearOnly");

                // logdir
                GUILayout.BeginHorizontal();
                GUILayout.Space(OptionsWidgets.ContentIndent);
                GUILayout.Label(i18n.T("Label_LogDir"), GUILayout.Width(140));
                string absolutePath = OptionLogList.AbsLogPath(ModContext.Settings.LogDirectory);
                string displayPath = string.IsNullOrWhiteSpace(absolutePath) ? "None" : absolutePath;
                GUILayout.Label(displayPath, GUILayout.MinWidth(280), GUILayout.MaxWidth(480));
                
                if (GUILayout.Button(i18n.T("Btn_Browse"), GUILayout.Width(70)))
                {
                    string defaultDir = OptionLogList.GetLogDirectory();
                    string selectedFolder = FileBrowser.PickFolder(defaultDir, "Folder", new string[0], i18n.T("Label_LogDir"));
                    if (!string.IsNullOrEmpty(selectedFolder))
                    {
                        ModContext.Settings.LogDirectory = Path.GetFullPath(selectedFolder);
                    }
                }
                GUILayout.EndHorizontal();
                
                // lbl buffersize
                GUILayout.BeginHorizontal();
                GUILayout.Space(OptionsWidgets.ContentIndent);
                GUILayout.Label(i18n.T("Label_BufferSize"), GUILayout.Width(140));

                if (_bufferSizeText == null) _bufferSizeText = ModContext.Settings.LogBufferSizeKB.ToString();
                string newBufferSizeText = GUILayout.TextField(_bufferSizeText, GUILayout.Width(80));
                if (newBufferSizeText != _bufferSizeText)
                {
                    if (int.TryParse(newBufferSizeText, out int parsedVal) && parsedVal >= 8 && parsedVal <= 102400)
                    {
                        _bufferSizeText = newBufferSizeText;
                        ModContext.Settings.LogBufferSizeKB = parsedVal;
                    }
                    else
                    {
                        _bufferSizeText = "64";
                        ModContext.Settings.LogBufferSizeKB = 64;
                    }
                }
                GUILayout.EndHorizontal();
                }

                // btn openlogs
                GUILayout.Space(10);
                if (GUILayout.Button(i18n.T("Btn_OpenLogs"), GUILayout.Width(150)))
                {
                try
                {
                    string logDir = OptionLogList.GetLogDirectory();
                    if (!Directory.Exists(logDir)) Directory.CreateDirectory(logDir);
                    Process.Start(new ProcessStartInfo() { FileName = logDir, UseShellExecute = true, Verb = "open" });
                }
                catch (Exception e)
                {
                    ModContext.Logger.Error(e.Message);
                }
                }

            }
            GUILayout.EndVertical();
        }

        private static void DrawSessionControls()
        {
            if (ModContext.Settings == null) return;

            if (GUILayout.Button(i18n.T("Btn_Reset"), GUILayout.Width(150)))
            {
                Players.ResetAll();
            }
        }

        private static void DrawOtherSettings()
        {
            string foldoutArrow = _showOtherSettings ? "▲" : "▼";
            if (GUILayout.Button($"{i18n.T("Btn_Other")} {foldoutArrow}", GUILayout.Width(150)))
                _showOtherSettings = !_showOtherSettings;

            if (!_showOtherSettings) return;

            GUILayout.BeginVertical();
            {
                GUILayout.Space(5);

                bool uiAvailable = Ui.UiBridge.Available;
                bool prevToggleEnabled = GUI.enabled;
                GUI.enabled = uiAvailable;
                bool newUiEnabled = ToggleWithDescription(
                    ModContext.Settings.NewSettingsUI && uiAvailable,
                    "Toggle_NewSettingsUI",
                    uiAvailable ? "Desc_NewSettingsUI" : "Desc_NewSettingsUIUnavailable",
                    indent: 0f
                );
                if (uiAvailable) ModContext.Settings.NewSettingsUI = newUiEnabled;
                GUI.enabled = prevToggleEnabled;

                bool autoLanguage = ModContext.Settings.AutoLanguage;
                Toggle(ref ModContext.Settings.AutoLanguage, "Toggle_AutoLanguage", 0f);
                if (!autoLanguage && ModContext.Settings.AutoLanguage) i18n.ApplyAutoLanguage();

                Toggle(ref ModContext.Settings.SessionReport_Enabled, "Toggle_SessionReport", 0f);

                bool windowOpen = Ui.UiBridge.IsLogGraphOpen;
                bool canToggleWindow = windowOpen || TimingShow.SessionReport.LastSessionReport.HasReport;
                bool prevGuiEnabled = GUI.enabled;
                GUI.enabled = canToggleWindow;

                string buttonKey = windowOpen ? "Btn_CloseLogWindow" : "Btn_OpenLogWindow";
                if (GUILayout.Button(i18n.T(buttonKey), GUILayout.Width(200)))
                {
                    if (windowOpen) TimingShow.SessionReport.LastSessionReport.CloseWindow();
                    else TimingShow.SessionReport.LastSessionReport.OpenWindow();
                }

                GUI.enabled = prevGuiEnabled;

                if (GUILayout.Button(i18n.T("Btn_ClearCache"), GUILayout.Width(200)))
                    _cacheStatus = CacheCleaner.Clear();
                if (!string.IsNullOrEmpty(_cacheStatus))
                    GUILayout.Label(_cacheStatus);

                if (GUILayout.Button(i18n.T("Btn_OpenConfig"), GUILayout.Width(200)))
                    OptionLogList.OpenDirectory(ModContext.DataDirectory);

                UpdateBridge.DrawSettings();
            }
            GUILayout.EndVertical();
        }

        private static void DrawAdvancedSettings()
        {
            string foldoutArrow = _showAdvancedSettings ? "▲" : "▼";
            if (GUILayout.Button($"{i18n.T("Btn_Advanced")} {foldoutArrow}", GUILayout.Width(150)))
                _showAdvancedSettings = !_showAdvancedSettings;

            if (!_showAdvancedSettings) return;

            GUILayout.BeginVertical();
            {
                GUILayout.Space(5);
                
                // hookmode
                XPerfectBridge.HookState currentState = XPerfectBridge.CurrentState;
                string statusDisplayText;
                switch (currentState)
                {
                case XPerfectBridge.HookState.Success:
                    statusDisplayText = $"<color=#55FF55> ({i18n.T("Status_HookSuccess")})</color>";
                    break;
                case XPerfectBridge.HookState.Failed:
                    statusDisplayText = $"<color=#FF5555> ({i18n.T("Status_HookFailed")}{XPerfectBridge.LastErrorMessage})</color>";
                    break;
                case XPerfectBridge.HookState.NotApplicable:
                    statusDisplayText = $"<color=#55CCFF> ({i18n.T("Status_HookNotApplicable")})</color>";
                    break;
                case XPerfectBridge.HookState.Disabled:
                default:
                    statusDisplayText = string.Empty;
                    break;
                }
                
                bool hookSupported = XPerfectBridge.IsSupported;
                bool prevGuiEnabled = GUI.enabled;
                GUI.enabled = hookSupported;

                bool newHookMode = ToggleWithDescription(
                ModContext.Settings.UseHookMode,
                "Toggle_HookMode",
                "Desc_HookMode",
                indent: 0f,
                extraLabelHtml: statusDisplayText
                );

                GUI.enabled = prevGuiEnabled;

                if (hookSupported && newHookMode != ModContext.Settings.UseHookMode)
                {
                ModContext.Settings.UseHookMode = newHookMode;
                if (newHookMode) XPerfectBridge.TryInit(force: true);
                else XPerfectBridge.UnloadHook();
                }

                GUILayout.Space(5);

                bool disableInputHooks = ToggleWithDescription(
                ModContext.Settings.DisableInputHooks,
                "Toggle_DisableInputHooks",
                "Desc_DisableInputHooks",
                indent: 0f
                );

                if (disableInputHooks != ModContext.Settings.DisableInputHooks)
                {
                ModContext.Settings.DisableInputHooks = disableInputHooks;
                if (disableInputHooks) InputPatches.Uninstall(ModContext.HarmonyInstance);
                else InputPatches.Install(ModContext.HarmonyInstance);
                }

                GUILayout.Space(5);

                bool jipperTagsEnabled = ToggleWithDescription(
                ModContext.Settings.JipperOverlayerTagsEnabled,
                "Toggle_JipperOverlayerTags",
                "Desc_JipperOverlayerTags",
                indent: 0f
                );
                if (jipperTagsEnabled != ModContext.Settings.JipperOverlayerTagsEnabled)
                {
                ModContext.Settings.JipperOverlayerTagsEnabled = jipperTagsEnabled;
                JipperOverlayerBridge.ApplySettings();
                }

                GUILayout.Space(5);

                bool previousAnalyzerEnabled = ModContext.Settings.AnalyzerBridgeEnabled;
                bool analyzerEnabled = ToggleWithDescription(
                ModContext.Settings.AnalyzerBridgeEnabled,
                "Toggle_AnalyzerBridge",
                "Desc_AnalyzerBridge",
                indent: 0f
                );
                ModContext.Settings.AnalyzerBridgeEnabled = analyzerEnabled;
                if (previousAnalyzerEnabled && !analyzerEnabled)
                    LogAnalyzerBridge.Stop();

                if (analyzerEnabled)
                {
                IntField("Label_AnalyzerPort", ref _analyzerPortText, ref ModContext.Settings.AnalyzerBridgePort, 0, 65535, 0, 160, 0f);
                IntField("Label_AnalyzerTimeout", ref _analyzerTimeoutText, ref ModContext.Settings.AnalyzerBridgeTimeoutSec,
                    LogAnalyzerBridge.MinTimeoutSeconds, LogAnalyzerBridge.MaxTimeoutSeconds, LogAnalyzerBridge.DefaultTimeoutSeconds, 160, 0f);
                }

                LiveHitServer.Status liveStatus = LiveHitServer.GetStatus();
                bool liveEnabled = ToggleWithDescription(
                ModContext.Settings.LiveServerEnabled,
                "Toggle_LiveServer",
                "Desc_LiveServer",
                indent: 0f,
                extraLabelHtml: LiveStatusText.Html(liveStatus, ModContext.Settings.LiveServerEnabled)
                );
                if (liveEnabled != ModContext.Settings.LiveServerEnabled)
                {
                ModContext.Settings.LiveServerEnabled = liveEnabled;
                LiveHitServer.ApplySettings();
                }

                if (liveEnabled)
                {
                if (_liveAddressText == null) _liveAddressText = ModContext.Settings.LiveServerAddress;
                TextFieldRow("Label_LiveAddress", ref _liveAddressText, out bool addressFocused, 160f, 200f, 0f);
                if (!addressFocused)
                {
                    string address = (_liveAddressText ?? string.Empty).Trim();
                    if (!LiveHitServer.IsValidAddress(address)) _liveAddressText = ModContext.Settings.LiveServerAddress;
                    else if (!string.Equals(address, ModContext.Settings.LiveServerAddress, StringComparison.Ordinal))
                    {
                        ModContext.Settings.LiveServerAddress = address;
                        LiveHitServer.ApplySettings();
                    }
                }
                if (!LiveHitServer.IsLoopbackAddress(ModContext.Settings.LiveServerAddress))
                    IndentedLabel("<color=#888888>" + i18n.T("Hint_LiveLan") + "</color>", 0f);
                int previousLivePort = ModContext.Settings.LiveServerPort;
                IntField("Label_LivePort", ref _livePortText, ref ModContext.Settings.LiveServerPort, 0, 65535, LiveHitServer.DefaultPort, 160, 0f);
                if (previousLivePort != ModContext.Settings.LiveServerPort)
                    LiveHitServer.ApplySettings();
                int previousHeartbeat = ModContext.Settings.LiveServerHeartbeatSec;
                int previousRing = ModContext.Settings.LiveServerRingCapacity;
                int previousQueue = ModContext.Settings.LiveServerQueueCapacity;
                IntField("Label_LiveHeartbeat", ref _liveHeartbeatText, ref ModContext.Settings.LiveServerHeartbeatSec, LiveHitServer.MinHeartbeatSec, LiveHitServer.MaxHeartbeatSec, LiveHitServer.DefaultHeartbeatSec, 160, 0f);
                IntField("Label_LiveRing", ref _liveRingText, ref ModContext.Settings.LiveServerRingCapacity, LiveHitServer.MinRingCapacity, LiveHitServer.MaxRingCapacity, LiveHitServer.DefaultRingCapacity, 160, 0f);
                IntField("Label_LiveQueue", ref _liveQueueText, ref ModContext.Settings.LiveServerQueueCapacity, LiveHitServer.MinQueueCapacity, LiveHitServer.MaxQueueCapacity, LiveHitServer.DefaultQueueCapacity, 160, 0f);
                if (previousHeartbeat != ModContext.Settings.LiveServerHeartbeatSec || previousRing != ModContext.Settings.LiveServerRingCapacity || previousQueue != ModContext.Settings.LiveServerQueueCapacity)
                    LiveHitServer.ApplySettings();
                Toggle(ref ModContext.Settings.LiveServerPushAngle, "Toggle_LivePushAngle", 0f);
                Toggle(ref ModContext.Settings.LiveServerPushMarginScale, "Toggle_LivePushMarginScale", 0f);
                Toggle(ref ModContext.Settings.LiveServerPushTempo, "Toggle_LivePushTempo", 0f);
                if (GUILayout.Button(i18n.T("Btn_OpenLiveAnalyzer"), GUILayout.Width(220f)))
                    Application.OpenURL(LogAnalyzerBridge.CreateLiveUrl(liveStatus.Running ? liveStatus.Port : ModContext.Settings.LiveServerPort));
                }
                GUILayout.Space(8);

                IndentedLabel($"<color=#888888>{i18n.T("Btn_JudgeCompat")}</color>", 0f);
                IndentedLabel($"{i18n.T("Label_DetectedVersion")}{OptionsWidgets.JudgeVersionName(HitMarginCompat.DetectedVersion)}  {i18n.T("Label_ActiveVersion")}{OptionsWidgets.JudgeVersionName(HitMarginCompat.Version)}", 0f);
                int judgeVersion = ModContext.Settings.Judge_Version;
                ChoiceRow("Label_JudgeVersion", ref judgeVersion, new[] { "Btn_JudgeAuto", "Btn_JudgeLegacy", "Btn_JudgeR150" }, 120f);
                if (judgeVersion != ModContext.Settings.Judge_Version)
                {
                ModContext.Settings.Judge_Version = judgeVersion;
                HitMarginCompat.ApplyPolicy();
                }

                bool judgeAutoFallback = ToggleWithDescription(
                ModContext.Settings.Judge_AutoFallback,
                "Toggle_JudgeAutoFallback",
                "Desc_JudgeAutoFallback",
                indent: 0f
                );
                if (judgeAutoFallback != ModContext.Settings.Judge_AutoFallback)
                {
                ModContext.Settings.Judge_AutoFallback = judgeAutoFallback;
                HitMarginCompat.ApplyPolicy();
                }

                GUILayout.Space(8);

                IndentedLabel($"<color=#888888>{i18n.T("Btn_PerfStability")}</color>", 0f);
                IntField("Label_GraphRedrawInterval", ref _graphRedrawIntervalText, ref ModContext.Settings.Graph_RedrawIntervalMs, 0, 1000, 0, 190, 0f);
                bool patchExceptionGuard = ToggleWithDescription(ModContext.Settings.PatchExceptionGuard, "Toggle_PatchExceptionGuard", "Desc_PatchExceptionGuard", "", 0f);
                ModContext.Settings.PatchExceptionGuard = patchExceptionGuard;

                GUILayout.Space(8);

                IndentedLabel($"<color=#888888>{i18n.T("Btn_StartupIntegrity")}</color>", 0f);
                ModContext.Settings.Startup_VerifyFiles = ToggleWithDescription(ModContext.Settings.Startup_VerifyFiles, "Toggle_StartupVerifyFiles", "Desc_StartupVerifyFiles", "", 0f);
                ModContext.Settings.Startup_RuntimeGuard = ToggleWithDescription(ModContext.Settings.Startup_RuntimeGuard, "Toggle_StartupRuntimeGuard", "Desc_StartupRuntimeGuard", "", 0f);

                GUILayout.Space(8);

                if (UpdateBridge.IsAvailable)
                {
                    IndentedLabel($"<color=#888888>{i18n.T("Btn_UpdaterSettings")}</color>", 0f);
                    IntField("Label_UpdateCheckDelay", ref _updateCheckDelayText, ref ModContext.Settings.Update_CheckDelaySec, 0, 300, 0, 190, 0f);
                    IndentedLabel($"<color=#888888>{i18n.T("Desc_UpdateCheckDelay")}</color>", 0f);
                    string previousChannel = ModContext.Settings.Update_Channel;
                    int channel = Settings.ChannelIndex(previousChannel);
                    ChoiceRow("Label_UpdateChannel", ref channel, new[] { "Channel_Master", "Channel_Ci", "Channel_Custom" }, 190f);
                    ModContext.Settings.Update_Channel = Settings.ChannelName(channel);
                    if (ModContext.Settings.Update_Channel == Settings.UpdateChannelCustom)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label(i18n.T("Label_UpdateSourceUrl"), GUILayout.Width(190));
                        ModContext.Settings.Update_SourceUrl = GUILayout.TextField(ModContext.Settings.Update_SourceUrl ?? string.Empty);
                        GUILayout.EndHorizontal();
                        IndentedLabel($"<color=#888888>{i18n.T("Desc_UpdateSourceUrl")}</color>", 0f);
                    }
                    if (previousChannel != ModContext.Settings.Update_Channel && ModContext.Settings.UpdateCheckEnabled) UpdateBridge.CheckNow();
                    Toggle(ref ModContext.Settings.Update_UseProxy, "Toggle_UpdateProxy");
                    IndentedLabel($"<color=#888888>{i18n.T("Desc_UpdateProxy")}</color>", 0f);
                    if (ModContext.Settings.Update_UseProxy)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label(i18n.T("Label_UpdateProxy"), GUILayout.Width(190));
                        ModContext.Settings.Update_ProxyUrl = GUILayout.TextField(ModContext.Settings.Update_ProxyUrl ?? string.Empty);
                        GUILayout.EndHorizontal();
                    }
                    if (!string.IsNullOrEmpty(ModContext.Settings.Update_SkippedVersion))
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label(i18n.T("Label_UpdateSkippedVersion") + ModContext.Settings.Update_SkippedVersion, GUILayout.Width(260));
                        if (GUILayout.Button(i18n.T("Btn_ClearSkippedVersion"), GUILayout.Width(120)))
                            ModContext.Settings.Update_SkippedVersion = string.Empty;
                        GUILayout.EndHorizontal();
                    }

                    GUILayout.Space(8);
                }

                DrawDebugSettings();
            }
            GUILayout.EndVertical();
        }

        private static GUIStyle WarningStyle
        {
            get
            {
                if (_warningLabelStyle == null)
                    _warningLabelStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true };
                return _warningLabelStyle;
            }
        }

        private static void DrawCiVersionWarning(string text)
        {
            GUILayout.Label($"<color=#F79009>{text}</color>", WarningStyle);
        }

        private static void DrawInsecureUpdateWarning()
        {
            GUILayout.Label($"<color=#F79009>{i18n.T("Warning_InsecureUpdateDebug")}</color>", WarningStyle);
        }

        private static void DrawUiMissingNotice()
        {
            int failureCount = Ui.UiBridge.FailureCount;
            if (failureCount != _uiNoticeFailureSeen)
            {
                _uiNoticeFailureSeen = failureCount;
                _uiNoticeClosed = false;
            }

            if (_uiNoticeClosed) return;
            if (ModEntry.UiAvailable || ModContext.Settings == null || !ModContext.Settings.NewSettingsUI) return;
            Ui.UiBridgeState state = Ui.UiBridge.State;
            if (state == Ui.UiBridgeState.NotAttempted || state == Ui.UiBridgeState.Loaded) return;
            bool missing = state == Ui.UiBridgeState.Missing;
            // The earlier "do not show again" only covers a missing component; every failed load or runtime error is a new problem.
            if (missing && ModContext.Settings.SuppressUiMissingNotice) return;

            bool downloading = Ui.UiComponentInstaller.IsRunning;
            string error = downloading ? string.Empty : Ui.UiComponentInstaller.LastError;

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(i18n.T(missing ? "Desc_NewSettingsUIUnavailable" : "Desc_NewSettingsUIError"), WarningStyle);
            if (!string.IsNullOrEmpty(ModEntry.UiLastError)) GUILayout.Label($"<color=#FF5555>{ModEntry.UiLastError}</color>", WarningStyle);
            if (!string.IsNullOrEmpty(error)) GUILayout.Label($"<color=#FF5555>{error}</color>", WarningStyle);

            if (downloading) GUILayout.Label(i18n.T("Text_UiDownloading") + " " + Mathf.FloorToInt(Ui.UiComponentInstaller.Progress * 100f) + "%", WarningStyle);

            GUILayout.BeginHorizontal();
            bool previousEnabled = GUI.enabled;
            GUI.enabled = !downloading;
            if (GUILayout.Button(i18n.T("Btn_Retry"), GUILayout.Width(90f))) ModEntry.ReloadUi();
            if (GUILayout.Button(i18n.T("Btn_UiDownload"), GUILayout.Width(120f))) Ui.UiComponentInstaller.Start();
            GUI.enabled = previousEnabled;
            if (GUILayout.Button(i18n.T("Btn_Close"), GUILayout.Width(90f))) _uiNoticeClosed = true;
            if (missing && GUILayout.Button(i18n.T("Btn_ComponentDismiss"), GUILayout.Width(120f)))
            {
                ModContext.Settings.SuppressUiMissingNotice = true;
                ModEntry.SaveSettings();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.Space(8);
        }

        private static void DrawDebugSettings()
        {
            string debugFoldoutArrow = _showDebugSettings ? "▲" : "▼";
            if (GUILayout.Button($"{i18n.T("Btn_Debug")} {debugFoldoutArrow}", GUILayout.Width(150)))
                _showDebugSettings = !_showDebugSettings;

            IndentedLabel($"<color=#888888>{i18n.T("Desc_DebugWarning")}</color>", 0f);

            if (!_showDebugSettings) return;

            GUILayout.Space(5);

            Toggle(ref ModContext.Settings.Diag_PerfLogEnabled, "Toggle_DiagPerfLog", 0f);
            Toggle(ref ModContext.Settings.Diag_GraphBounds, "Toggle_DiagGraphBounds", 0f);
            Toggle(ref ModContext.Settings.Diag_InputTrace, "Toggle_DiagInputTrace", 0f);
            Toggle(ref ModContext.Settings.Diag_TrackMeshBounds, "Toggle_DiagTrackMesh", 0f);

            if (UpdateBridge.IsAvailable)
            {
                bool updateTrace = ModContext.Settings.Diag_UpdateTrace;
                bool previousGuiEnabled = GUI.enabled;
                GUI.enabled = UpdateBridge.Supported;
                Toggle(ref ModContext.Settings.Diag_UpdateTrace, "Toggle_DiagUpdateTrace", 0f);
                Toggle(ref ModContext.Settings.Debug_SkipUpdateChecksum, "Toggle_DebugSkipChecksum", 0f);
                Toggle(ref ModContext.Settings.Debug_SkipTlsValidation, "Toggle_DebugSkipTls", 0f);
                GUI.enabled = previousGuiEnabled;
                if (!updateTrace && ModContext.Settings.Diag_UpdateTrace) UpdateBridge.CheckNow();
            }

            FloatField("Label_DiagBoundsInterval", ref _diagBoundsIntervalText, ref ModContext.Settings.Diag_BoundsIntervalSec, 0.1f, 5f, indent: 0f);
            FloatField("Label_DiagBoundsTolerance", ref _diagBoundsToleranceText, ref ModContext.Settings.Diag_BoundsTolerancePx, 0f, 4f, indent: 0f);
            IntField("Label_DiagBoundsLogLimit", ref _diagBoundsLogLimitText, ref ModContext.Settings.Diag_BoundsLogLimit, 1, 200, 40, 190, 0f);
            FloatField("Label_DiagBoundsRepeat", ref _diagBoundsRepeatText, ref ModContext.Settings.Diag_BoundsLogRepeatSec, 0f, 30f, indent: 0f);

            IntField("Label_ScatterWarningLimit", ref _scatterWarningLimitText, ref ModContext.Settings.Diag_ScatterWarningLimit, 0, 50, 5, 190, 0f);
            IntField("Label_LogListDrawBudget", ref _logListDrawBudgetText, ref ModContext.Settings.LogListDrawBudget, 4, 400, 60, 190, 0f);

            GUILayout.Space(5);
        }
    }
}
