using HarmonyLib;
using System;
using System.Diagnostics;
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
                bool shouldLogAuto = isAuto && ModContext.Settings.LogAutoplay;
                bool shouldLogPlayer = !isAuto;

                bool writeLog = ModContext.Settings.EnableLogging;
                bool liveOnly = !writeLog && Bridge.LiveHitServer.IsRunning;
                if (!ModContext.IsEnabled || scrController.instance == null || (!writeLog && !liveOnly) || (!shouldLogAuto && !shouldLogPlayer))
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

        // ckpoint
        [HarmonyPatch(typeof(scrMarginTracker), "RevertToLastCheckpoint")]
        public static class MarginTrackerRevertPatch
        {
            public static void Postfix(scrMarginTracker __instance)
            {
                ModContext.ClearTimingScatterSamples();
                MarginTrackerAddHitPatch.SyncFromTracker(__instance);
            }
        }

        // fail
        [HarmonyPatch(typeof(scrController), "Fail2Action")]
        public static class FailPatch
        {
            public static void Postfix()
            {
                if (!ModContext.IsPlaying || !IsPlayableScene()) return;

                ModContext.IsLevelFinished = true;
                ModContext.XAccVersion++;
                ModContext.TimingScatterVersion++;
                ModContext.UIDirty = true;
                SessionReport.LastSessionReport.Capture("fail");
                PerfStatsRecorder.EndSession("fail");
            }
        }

        // land
        [HarmonyPatch(typeof(scrController), "OnLandOnPortal")]
        public static class OnLandOnPortalPatch
        {
            public static void Postfix()
            {
                if (!ModContext.IsPlaying || !IsPlayableScene()) return;

                ModContext.IsLevelFinished = true;
                ModContext.XAccVersion++;
                ModContext.TimingScatterVersion++;
                ModContext.UIDirty = true;
                scrController completedController = scrController.instance;
                TimingLogger.MarkLevelCompleted(completedController != null && completedController.startedFromCheckpoint, GCS.practiceMode);
                SessionReport.LastSessionReport.Capture("complete");
                PerfStatsRecorder.EndSession("complete");
            }
        }
    }
}
