using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;
using TimingShow.HUD;
using TimingShow.Logging;
using TimingShow.Diagnostics;

namespace TimingShow.Patches
{
    public static class UIPatches
    {
        [HarmonyPatch(typeof(scrHitTextManager), "ShowHitText")]
        public static class HitTextManagerShowPatch
        {
            public struct ShowTextState
            {
                public int PlayerId;
                public int HitMargin;
            }

            public static int CurrentPlayerId = Players.Unset;
            public static int CurrentHitMargin = -1;

            public static void Prefix(HitMargin hitMargin, scrPlanet planet, out ShowTextState __state)
            {
                __state = new ShowTextState { PlayerId = CurrentPlayerId, HitMargin = CurrentHitMargin };
                CurrentPlayerId = Players.ResolvePlayerId(planet);
                CurrentHitMargin = (int)hitMargin;
            }

            public static void Postfix(ShowTextState __state)
            {
                CurrentPlayerId = __state.PlayerId;
                CurrentHitMargin = __state.HitMargin;
            }
        }

        // jd text
        [HarmonyPatch(typeof(scrHitTextMesh), "Show")]
        [HarmonyPriority(199)]
        public static class HitTextMeshShowPatch
        {
            public static void Postfix(scrHitTextMesh __instance)
            {
                try
                {
                    Apply(__instance);
                }
                catch (Exception e)
                {
                    if (!PatchGuard.Enabled) throw;
                    PatchGuard.Report("scrHitTextMesh.Show", e);
                }
            }

            private static void Apply(scrHitTextMesh __instance)
            {
                if (__instance.text == null) return;

                if (!ModContext.IsEnabled || !ModContext.IsPlaying)
                {
                    RestoreText(__instance);
                    return;
                }

                int rawMargin = (int)__instance.hitMargin;
                HitMan judge = HitMarginCompat.ToJudgeKind(rawMargin);

                if (!ModContext.Settings.ShowOnPlanet || !ShouldReplace(judge))
                {
                    RestoreText(__instance);
                    return;
                }

                PlayerSession player = HitTextManagerShowPatch.CurrentHitMargin == rawMargin
                    ? Players.Get(HitTextManagerShowPatch.CurrentPlayerId)
                    : Players.Get(0);

                Color targetColor = JColors.GetReplacementTextColor(judge, player.IsXPerfect(judge), ModContext.Settings.Planet_EnableXPerfect, player.LastTiming);

                string timingText = ModContext.Settings.Planet_ShowAngle ? ModContext.FormatAngle(player.LastAngle, ModContext.Settings.Perc2)
                    : ModContext.Format(player.LastTiming, ModContext.Settings.Perc2);

                int fontSize = ModContext.Settings.Planet_FontSize;
                TextMeshPro label = __instance.text;
                ReplacedText state = ReplacedTexts.GetOrCreateValue(__instance);
                if (state.Replaced == null || label.text != state.Replaced)
                {
                    state.Text = label.text;
                    state.RichText = label.richText;
                }

                label.richText = true;
                label.text = fontSize == 100 ? timingText : $"<size={fontSize}%>{timingText}</size>";
                label.color = targetColor;
                label.ForceMeshUpdate();
                state.Replaced = label.text;

                if (judge == HitMan.XPerfect && JColors.ShowsXPerfect)
                    SyncXPerfectBorder(__instance, label.text, targetColor);
            }

            private sealed class ReplacedText
            {
                public string Text;
                public string Replaced;
                public bool RichText;
            }
            
            private static readonly ConditionalWeakTable<scrHitTextMesh, ReplacedText> ReplacedTexts = new ConditionalWeakTable<scrHitTextMesh, ReplacedText>();

            private static void RestoreText(scrHitTextMesh instance)
            {
                ReplacedText state;
                if (!ReplacedTexts.TryGetValue(instance, out state) || state.Replaced == null) return;

                TextMeshPro label = instance.text;
                if (label == null) return;
                if (label.text != state.Replaced)
                {
                    state.Replaced = null;
                    return;
                }

                label.richText = state.RichText;
                label.text = state.Text;
                label.ForceMeshUpdate();
                state.Replaced = null;
            }

            private static FieldInfo _xPerfectBorderField;
            private static bool _xPerfectBorderResolved;

            // Keep the border object active so its XPerfect particle is not disabled with it.
            private static void SyncXPerfectBorder(scrHitTextMesh instance, string text, Color color)
            {
                TextMeshPro border = GetXPerfectBorder(instance);
                if (border == null) return;

                border.richText = true;
                border.text = text;
                border.color = color;
                border.ForceMeshUpdate();
            }

            private static TextMeshPro GetXPerfectBorder(scrHitTextMesh instance)
            {
                if (!_xPerfectBorderResolved)
                {
                    _xPerfectBorderResolved = true;
                    try
                    {
                        _xPerfectBorderField = typeof(scrHitTextMesh).GetField(
                            "xPerfectBorder",
                            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    }
                    catch (Exception e)
                    {
                        ModLog.UnityLog($"xPerfectBorder not available, skipping native border handling: {e.Message}");
                    }
                }
                if (_xPerfectBorderField == null) return null;

                try
                {
                    object border = _xPerfectBorderField.GetValue(instance);
                    if (border is TextMeshPro text) return text;
                    if (border is Component component) return component.GetComponent<TextMeshPro>();
                    if (border is GameObject go) return go.GetComponent<TextMeshPro>();
                }
                catch (Exception e)
                {
                    ModLog.UnityLog($"Failed to access xPerfectBorder: {e.Message}");
                }

                return null;
            }

            private static bool ShouldReplace(HitMan judge)
            {
                Settings s = ModContext.Settings;
                switch (judge)
                {
                    case HitMan.TooEarly: return s.ReplaceTooEarly;
                    case HitMan.VeryEarly: return s.ReplaceVeryEarly;
                    case HitMan.EarlyPerfect: return s.ReplaceEarlyPerfect;
                    case HitMan.PerfectMinus: return HitMarginCompat.IsR150 ? s.ReplacePerfectMinus : s.ReplacePerfect;
                    case HitMan.XPerfect: return s.ReplaceXPerfect;
                    case HitMan.PerfectPlus: return s.ReplacePerfectPlus;
                    case HitMan.LatePerfect: return s.ReplaceLatePerfect;
                    case HitMan.VeryLate: return s.ReplaceVeryLate;
                    case HitMan.TooLate: return s.ReplaceTooLate;
                    case HitMan.Multipress: return s.ReplaceMultipress;
                    case HitMan.FailMiss: return s.ReplaceFailMiss;
                    case HitMan.FailOverload: return s.ReplaceFailOverload;
                    case HitMan.OverPress: return s.ReplaceOverPress;
                    case HitMan.Auto: return s.ReplaceAuto;
                    default: return false;
                }
            }
        }

        // fail text
        internal static class FailTextRenderer
        {
            public static void Apply(scrController __instance)
            {
                if (!ModContext.IsEnabled || ModContext.Settings == null) return;
                if (ModContext.Settings.ShowOnDeath && __instance.txtTryCalibrating != null)
                {
                    string lines = Coop.JoinLines(BuildDeathLine);
                    if (!string.IsNullOrEmpty(lines))
                    {
                        int fontSize = ModContext.Settings.ShowOnDeath_FontSize;
                        __instance.txtTryCalibrating.text = $"<size={fontSize}%>{lines}</size>";
                    }
                }
            }

            private static string BuildDeathLine(PlayerSession player)
            {
                Settings s = ModContext.Settings;
                List<string> items = new List<string>();

                if (s.ShowOnDeath_ShowAvgTiming)
                {
                    items.Add($"{i18n.T("Avg_Timing")}{ModContext.Format(Calc.Mean(player.Offsets), s.Perc3)}");
                }

                if (s.ShowOnDeath_ShowUR)
                {
                    items.Add($"{i18n.T("Label_UR")}{Calc.GetUr(player.Offsets).ToString("F" + s.Perc3)}");
                }

                if (s.ShowOnDeath_ShowXACC)
                {
                    items.Add($"XACC: {(GetPercentXAcc(player) * 100f).ToString("F" + s.Perc3)}%");
                }

                if (s.ShowOnDeath_ShowRatio)
                {
                    items.Add($"Ratio: {Calc.GetRatioText(player)}");
                }

                return items.Count > 0 ? string.Join("    ", items) : null;
            }
        }

        internal static float GetPercentXAcc(PlayerSession player)
        {
            try
            {
                scrPlayerManager manager = ADOBase.playerManager;
                if (manager == null) return 0f;

                scrPlayer[] players = manager.players;
                if (players == null || player.PlayerId >= players.Length) return 0f;

                scrPlayer owner = players[player.PlayerId];
                if (owner == null || owner.marginTracker == null) return 0f;

                return owner.marginTracker.percentXAcc;
            }
            catch (Exception e)
            {
                ModLog.UnityLog("GetPercentXAcc failed: " + e.Message);
                return 0f;
            }
        }

        // finish text
        internal static class WinPageTextRenderer
        {
            public static void Apply(scrController __instance)
            {
                if (!ModContext.IsEnabled || ModContext.Settings == null) return;
                if (!ModContext.Settings.ShowInWinPage) return;

                if (__instance.detailedResults != null && __instance.detailedResults.textComponent != null && __instance.detailedResults.gameObject.activeSelf)
                {
                    int fontSize = ModContext.Settings.ShowInWinPage_FontSize;
                    string[] resultsArray = GetResultsArray(__instance.detailedResults);

                    if (Coop.IsCoop && !ModContext.Settings.Coop_WinPageAllPlayers)
                    {
                        if (resultsArray != null)
                        {
                            for (int i = 0; i < resultsArray.Length; i++)
                            {
                                string line = BuildWinLine(Players.Get(i));
                                if (string.IsNullOrEmpty(line)) continue;
                                resultsArray[i] += $"<size={fontSize}%>    {line}</size>";
                            }
                        }
                    }
                    else
                    {
                        string lines = Coop.JoinLines(BuildWinLine, "    ");
                        if (!string.IsNullOrEmpty(lines))
                        {
                            string info = $"<size={fontSize}%>{lines}</size>";

                            if (resultsArray != null)
                            {
                                for (int i = 0; i < resultsArray.Length; i++) resultsArray[i] += info;
                            }
                            __instance.detailedResults.textComponent.text += info;
                        }
                    }
                }
            }

            private static string BuildWinLine(PlayerSession player)
            {
                Settings s = ModContext.Settings;
                List<string> items = new List<string>();

                if (s.ShowInWinPage_ShowAvgTiming)
                {
                    items.Add(i18n.T("Avg_Timing") + ModContext.Format(Calc.Mean(player.Offsets), s.Perc4));
                }

                if (s.ShowInWinPage_ShowUR)
                {
                    items.Add(i18n.T("Label_UR") + Calc.GetUr(player.Offsets).ToString("F" + Math.Max(0, s.Perc4)));
                }

                if (s.ShowInWinPage_ShowRatio)
                {
                    items.Add($"Ratio: {Calc.GetRatioText(player)}");
                }

                return items.Count > 0 ? string.Join("    ", items) : null;
            }

            private static FieldInfo _resultsField;
            private static bool _resultsFieldResolved;

            private static string[] GetResultsArray(DetailedResults detailedResults)
            {
                if (!_resultsFieldResolved)
                {
                    _resultsFieldResolved = true;
                    try
                    {
                        _resultsField = typeof(DetailedResults).GetField("results", BindingFlags.NonPublic | BindingFlags.Instance);
                    }
                    catch (Exception e)
                    {
                        ModLog.UnityLog($"DetailedResults.results not available: {e.Message}");
                    }
                }
                if (_resultsField == null) return null;

                try
                {
                    return _resultsField.GetValue(detailedResults) as string[];
                }
                catch (Exception e)
                {
                    ModLog.UnityLog($"Failed to read DetailedResults.results: {e.Message}");
                    return null;
                }
            }
        }

        // lvl name
        [HarmonyPatch(typeof(scrUIController), "Update")]
        public static class UIReplacePatch
        {
            private static readonly System.Diagnostics.Stopwatch _perfSw = new System.Diagnostics.Stopwatch();
            private static string _titleBase;
            private static int _titleBaseSize = 100;
            private static int _titleAppliedSize = -1;

            public static void Postfix(scrUIController __instance)
            {
                try
                {
                    UpdateHud(__instance);
                }
                catch (Exception e)
                {
                    if (!PatchGuard.Enabled) throw;
                    PatchGuard.Report("scrUIController.Update", e);
                }
            }

            private static void UpdateHud(scrUIController __instance)
            {
                if (!ModContext.IsEnabled) return;

                if (ModContext.IsPlaying)
                {
                    int perfFrameId = PerfStatsRecorder.BeginFrame();

                    HitBump.Tick(Time.deltaTime * 1000.0);

                    if (ModContext.Settings.ShowInSongTitle && __instance.txtLevelName != null)
                        ApplyTitleText(__instance);

                    PlayStatePatches.SyncPauseState();
                    _perfSw.Restart();
                    HUDMan.Update();
                    _perfSw.Stop();
                    PerfStatsRecorder.MarkHudEnd();

                    PerfStatsRecorder.EndFrame(perfFrameId, Time.unscaledDeltaTime * 1000f, (float)_perfSw.Elapsed.TotalMilliseconds);
                }
                else
                {
                    ModContext.UIDirty = false;
                    HitBump.StopAll();
                    BumpTrigger.Reset();
                    _titleBase = null;
                    _titleAppliedSize = -1;
                }
            }

            private static void ApplyTitleText(scrUIController ui)
            {
                if (ModContext.UIDirty)
                {
                    BumpTrigger.Title(Coop.Join(BuildTitleValue));
                    _titleBase = Coop.Join(BuildTitlePart);
                    _titleBaseSize = ModContext.Settings.Title_FontSize;
                    _titleAppliedSize = -1;
                }

                if (_titleBase == null) return;

                int size = ModContext.Settings.Title_Bump
                    ? BumpAnim.Scale(_titleBaseSize, HitBump.Title.Ease)
                    : _titleBaseSize;
                if (size == _titleAppliedSize) return;

                ui.txtLevelName.supportRichText = true;
                ui.txtLevelName.text = size == 100 ? _titleBase : $"<size={size}%>{_titleBase}</size>";
                _titleAppliedSize = size;
            }

            private static string BuildTitleValue(PlayerSession player)
            {
                Settings s = ModContext.Settings;
                return s.Title_ShowAngle
                    ? ModContext.FormatAngle(player.LastAngle, s.Perc1)
                    : ModContext.Format(player.LastTiming, s.Perc1);
            }

            private static string BuildTitlePart(PlayerSession player)
            {
                string value = BuildTitleValue(player);

                Settings s = ModContext.Settings;
                if (s.Title_UseJudgeColor)
                {
                    Color color = JColors.GetReplacementTextColor(player.LastJudge, player.IsXPerfect(player.LastJudge), s.Title_EnableXPerfect, player.LastTiming);
                    value = "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + value + "</color>";
                }

                return value;
            }
        }
    }
}
