using HarmonyLib;
using System;
using System.Diagnostics;
using System.Reflection;
using UnityEngine.SceneManagement;
using static TimingShow.Patches.TimingCalcPatches;
using TimingShow.HUD;
using TimingShow.Logging;
using TimingShow.Diagnostics;

namespace TimingShow.Patches
{
    public static class PlayStatePatches
    {
        private static readonly Stopwatch SessionTimer = new Stopwatch();
        private static bool _isGamePaused;
        private static bool _applicationQuitHooked;
        private static readonly FieldInfo WinTimeField = typeof(scrController).GetField("winTime", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static double GetSessionTimeMs()
        {
            return SessionTimer.IsRunning ? SessionTimer.Elapsed.TotalMilliseconds : -1.0;
        }

        internal static bool IsPlayableScene()
        {
            return scnGame.instance != null || scnEditor.instance != null;
        }

        public static void SyncPauseState()
        {
            if (!ModContext.IsPlaying || scrController.instance == null)
                return;

            bool isPaused = scrController.instance.paused;
            if (isPaused == _isGamePaused)
                return;

            _isGamePaused = isPaused;
            if (isPaused)
            {
                SessionTimer.Stop();
                ModLog.UnityLog("session paused");
            }
            else
            {
                SessionTimer.Start();
                ModLog.UnityLog("session resumed");
            }
        }

        
        private const string GameplaySceneName = "scnGame";
        
        public static void CaptureSessionEndReport()
        {
            if (ModContext.IsPlaying && !ModContext.IsLevelFinished)
                SessionReport.LastSessionReport.Capture("session end");
        }

        public static void EndSession(bool captureReport = true)
        {
            if (captureReport) CaptureSessionEndReport();
            SessionTimer.Stop();
            _isGamePaused = false;
            ModContext.IsPlaying = false;
            Players.ResetAll();
            ModContext.ClearTimingScatterSamples();
            TimingLogger.CloseSession();
            PerfStatsRecorder.EndSession("quit");
            HUDMan.Destroy();
        }

        public static void RegisterSceneHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (!_applicationQuitHooked)
            {
                _applicationQuitHooked = true;
                UnityEngine.Application.quitting += OnApplicationQuitting;
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!ModContext.IsEnabled)
                return;
            if (scene.name == GameplaySceneName)
                return;

            LevelEditor.EditorHitSnapshot.ClearPending();
            EndSession();
        }

        private static void OnApplicationQuitting()
        {
            if (!ModContext.IsEnabled) return;
            EndSession();
        }

        // start playing
        [HarmonyPatch(typeof(scrController), "Start_Rewind")]
        public static class LevelStartPatch
        {
            public static void Postfix()
            {
                if (!IsPlayableScene()) return;

                SessionTimer.Restart();
                _isGamePaused = false;
                ModContext.IsPlaying = true;
                ModContext.IsLevelFinished = false;
                TimingLogger.BeginLevelStart();

                Players.ResetAll();
                ModLog.UnityLog($"coop players = {Players.Count}");

                ModContext.ClearXAccHistory();
                ModContext.XAccVersion++;
                ModContext.ClearTimingScatterSamples();
                LevelEditor.EditorHitSnapshot.ClearPending();
                ModContext.UIDirty = true;
                
                SessionReport.LastSessionReport.CloseOnLevelStart();
                try
                {
                    var reportController = scrController.instance;
                    var reportConductor = scrController.conductor ?? scrConductor.instance ?? (reportController != null && reportController.chosenPlanet != null ? reportController.chosenPlanet.conductor : null);
                    double reportBpm = reportConductor != null ? reportConductor.bpm : 0.0;
                    double reportSpeed = reportController != null && reportController.planetarySystem != null ? reportController.planetarySystem.speed : 1.0;
                    double reportPitch = reportConductor != null && reportConductor.song != null ? reportConductor.song.pitch : 1.0;
                    string reportSong = scnGame.instance != null && scnGame.instance.levelData != null ? scnGame.instance.levelData.songFilename : null;
                    string reportLevel = scnGame.instance != null ? scnGame.instance.levelPath : null;
                    SessionReport.LastSessionReport.BeginSession(reportSong, reportLevel, reportBpm, reportSpeed, reportPitch);
                }
                catch (Exception reportEx)
                {
                    ModContext.Logger?.Error("Failed to capture session report metadata: " + reportEx.Message);
                }
                JColors.ResetCache();
                HitBump.StopAll();
                BumpTrigger.Reset();

                if (ModContext.Settings != null && ModContext.Settings.Diag_PerfLogEnabled)
                {
                    try
                    {
                        string perfLevelPath = scnGame.instance != null ? scnGame.instance.levelPath : null;
                        string perfSongName = scnGame.instance != null && scnGame.instance.levelData != null ? scnGame.instance.levelData.songFilename : null;
                        PerfStatsRecorder.StartSession(perfLevelPath, perfSongName);
                    }
                    catch (Exception perfEx)
                    {
                        ModLog.UnityLog("Failed to start perf session: " + perfEx.Message);
                    }
                }

                bool isAuto = RDC.auto;
                bool writeLog = ModContext.Settings.EnableLogging && (!isAuto || ModContext.Settings.LogAutoplay);
                bool writeLive = Bridge.LiveHitServer.IsRunning;
                if (!ModContext.IsEnabled || scrController.instance == null || (!writeLog && !writeLive))
                {
                    TimingLogger.CloseSession();
                    return;
                }

                try
                {
                    if (scnGame.instance == null || scnGame.instance.levelData == null) return;

                    var controller = scrController.instance;
                    var conductor = scrController.conductor ?? scrConductor.instance ?? (controller != null && controller.chosenPlanet != null ? controller.chosenPlanet.conductor : null);
                    double bpm = conductor != null ? conductor.bpm : 0;
                    double speed = controller != null && controller.planetarySystem != null ? controller.planetarySystem.speed : 1.0;
                    double pitch = conductor != null && conductor.song != null ? conductor.song.pitch : 1.0;

                    GameDifficulty.Invalidate();
                    int difficulty = GameDifficulty.Read();
                    if (writeLog)
                    {
                        TimingLogger.StartNewSession(scnGame.instance.levelPath, scnGame.instance.levelData.songFilename, bpm, speed, pitch, difficulty, ModContext.Settings.LogDirectory, ModContext.Settings.LogBufferSizeKB);
                    }
                    else
                    {
                        TimingLogger.CloseSession();
                        int livePlayers = Players.Count;
                        if (livePlayers < 1) livePlayers = 1;
                        Bridge.LiveHitServer.BeginSession(scnGame.instance.levelPath, scnGame.instance.levelData.songFilename, bpm, speed, pitch, ModContext.Settings.Logger_ShowAngle, difficulty, livePlayers);
                    }
                }
                catch (Exception e)
                {
                    ModContext.Logger.Error($"Failed to start timing session: {e.Message}");
                }
            }
        }
        
        //pause
        [HarmonyPatch(typeof(scrController), "TogglePauseGame")]
        public static class TogglePauseGamePatch
        {
            public static void Postfix()
            {
                SyncPauseState();
            }
        }

        // quit (editor)
        [HarmonyPatch(typeof(scnEditor), "SwitchToEditMode")]
        public static class scnEditor_SwitchToEditModePatch
        {
            public static void Prefix()
            {
                // Snapshot before EndSession() resets players and clears the samples.
                LevelEditor.EditorHitSnapshot.CaptureFromSession();
                CaptureSessionEndReport();
            }

            public static void Postfix()
            {
                // Another mod's prefix can cancel this method (YCH's escape guard does),
                // and every prefix still runs when that happens. Ending the session only
                // in the postfix keeps a blocked escape from looking like a real exit.
                EndSession(false);
            }
        }

        // quit (general)
        [HarmonyPatch(typeof(scrController), "QuitToMainMenu")]
        public static class QuitToMainMenu_Patch
        {
            public static void Prefix()
            {
                LevelEditor.EditorHitSnapshot.ClearPending();
                EndSession();
            }
        }

        [HarmonyPatch(typeof(scrMarginTracker), "Reset")]
        public static class MarginTrackerResetPatch
        {
            public static void Postfix(scrMarginTracker __instance)
            {
                if (!ModContext.IsEnabled || !ModContext.IsPlaying) return;
                int playerId = Players.ResolvePlayerId(__instance);
                Players.Get(playerId).ResetSession();
                ModContext.TrimXAccHistory(playerId, 0);
                ModContext.TrimTimingScatterSamplesForPlayer(playerId, 0);
                MarginTrackerAddHitPatch.SyncFromTracker(__instance);
                ModContext.UIDirty = true;
            }
        }

        // ckpoint
        [HarmonyPatch(typeof(scrMarginTracker), "RevertToLastCheckpoint")]
        public static class MarginTrackerRevertPatch
        {
            public static void Postfix(scrMarginTracker __instance)
            {
                if (!ModContext.IsEnabled || !ModContext.IsPlaying) return;
                int playerId = Players.ResolvePlayerId(__instance);
                PlayerSession player = Players.Get(playerId);
                int keptHits = (int)__instance.GetTotalHits();
                int xAccCount;
                int scatterCount;
                if (player.RestoreToHit(keptHits, out xAccCount, out scatterCount))
                {
                    ModContext.TrimXAccHistory(playerId, xAccCount);
                    ModContext.TrimTimingScatterSamplesForPlayer(playerId, scatterCount);
                }
                else
                {
                    ModContext.ClearTimingScatterSamples();
                }
                MarginTrackerAddHitPatch.SyncFromTracker(__instance);
                ModContext.UIDirty = true;
            }
        }

        [HarmonyPatch(typeof(scrMarginTracker), "RegisterDeadTiles")]
        public static class MarginTrackerDeadTilesPatch
        {
            public static void Postfix(scrMarginTracker __instance)
            {
                if (!ModContext.IsEnabled || !ModContext.IsPlaying) return;
                int playerId = Players.ResolvePlayerId(__instance);
                Players.Get(playerId).RecordHits(
                    (int)__instance.GetTotalHits(),
                    ModContext.FullXAccHistory[playerId].Count,
                    ModContext.CountTimingScatterSamplesForPlayer(playerId));
                MarginTrackerAddHitPatch.SyncFromTracker(__instance);
                ModContext.UIDirty = true;
            }
        }

        // fail
        [HarmonyPatch(typeof(scrController), "Fail2Action")]
        public static class FailPatch
        {
            public static void Prefix(scrController __instance, out bool __state)
            {
                __state = __instance != null && __instance.state == States.Fail;
            }

            public static void Postfix(scrController __instance, bool __state)
            {
                if (!__state || __instance == null || __instance.state != States.Fail2) return;
                if (!ModContext.IsPlaying || !IsPlayableScene() || ModContext.IsLevelFinished) return;

                ModContext.IsLevelFinished = true;
                ModContext.XAccVersion++;
                ModContext.TimingScatterVersion++;
                ModContext.UIDirty = true;
                try
                {
                    try
                    {
                        UIPatches.FailTextRenderer.Apply(__instance);
                    }
                    catch (Exception e)
                    {
                        if (!PatchGuard.Enabled) throw;
                        PatchGuard.Report("scrController.Fail2Action", e);
                    }
                    SessionReport.LastSessionReport.Capture("fail");
                }
                finally
                {
                    TimingLogger.CloseSession();
                    PerfStatsRecorder.EndSession("fail");
                }
            }
        }

        // land
        [HarmonyPatch(typeof(scrController), "OnLandOnPortal")]
        public static class OnLandOnPortalPatch
        {
            private static bool TryGetWinTime(scrController controller, out float winTime)
            {
                winTime = 0f;
                if (WinTimeField == null) return false;
                object value = WinTimeField.GetValue(controller);
                if (!(value is float)) return false;
                winTime = (float)value;
                return true;
            }

            public static void Prefix(scrController __instance, out bool __state)
            {
                __state = ModContext.IsPlaying && !ModContext.IsLevelFinished && __instance != null;
                if (__state && TryGetWinTime(__instance, out float winTime))
                    __state = winTime == 0f;
            }

            public static void Postfix(scrController __instance, bool __state)
            {
                if (!__state || __instance == null || !ModContext.IsPlaying || !IsPlayableScene() || ModContext.IsLevelFinished) return;
                if (TryGetWinTime(__instance, out float winTime) && winTime == 0f) return;

                ModContext.IsLevelFinished = true;
                ModContext.XAccVersion++;
                ModContext.TimingScatterVersion++;
                ModContext.UIDirty = true;
                try
                {
                    TimingLogger.MarkLevelCompleted(__instance.startedFromCheckpoint, GCS.practiceMode);
                    try
                    {
                        UIPatches.WinPageTextRenderer.Apply(__instance);
                    }
                    catch (Exception e)
                    {
                        if (!PatchGuard.Enabled) throw;
                        PatchGuard.Report("scrController.OnLandOnPortal", e);
                    }
                    SessionReport.LastSessionReport.Capture("complete");
                }
                finally
                {
                    TimingLogger.CloseSession();
                    PerfStatsRecorder.EndSession("complete");
                }
            }
        }
    }
}
