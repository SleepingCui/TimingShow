using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using TimingShow.HUD;

namespace TimingShow
{

    public struct TimingScatterSample
    {
        public float TimeMs;
        public float OffsetMs;
        public HitMan Judge;
        public bool IsXPerfect;
        public bool HasJudge;
        public int PlayerId;
        public int FloorId;
        public float AngleDeg;
        public float Bpm;
        public float Speed;
        public float Pitch;
        public float Cbpm;
        public float MarginScale;
        public int RawMargin;
        public bool HasAngle;
        public bool HasFloorId;
        public bool FloorIdEstimated;
        public bool HasHitParams;
        public bool OrbitClockwise;
        public bool HasOrbitDirection;
    }

    public static class ModContext
    {
        public static IModLogger Logger;
        public static string ModPath;
        public static string LoaderPath;
        public static string DataPath;
        public static Harmony HarmonyInstance;
        public static bool IsEnabled;
        public static bool IsMelon;
        public static Settings Settings;
        public static Action<Exception> RuntimeErrorReporter;
        public static Action<Exception> UiRuntimeErrorReporter;
        // Set once the exception-object hook is installed; loaders can then skip their text-based crash watcher.
        public static bool PreciseFailureDetection;

        public static void ReportRuntimeError(Exception e)
        {
            Action<Exception> reporter = RuntimeErrorReporter;
            if (reporter == null) return;
            try
            {
                reporter(e);
            }
            catch (Exception)
            {
            }
        }

        public static void ReportUiRuntimeError(Exception e)
        {
            Action<Exception> reporter = UiRuntimeErrorReporter;
            if (reporter == null) return;
            try
            {
                reporter(e);
            }
            catch (Exception)
            {
            }
        }

        public static string DataDirectory
        {
            get { return string.IsNullOrEmpty(DataPath) ? ModPath : DataPath; }
        }

        internal static string FontCacheDirectory()
        {
            if (IsMelon && !string.IsNullOrEmpty(DataDirectory))
                return Path.Combine(DataDirectory, "Cache");

            string root = null;
            try
            {
                root = Application.temporaryCachePath;
            }
            catch (Exception)
            {
            }

            if (string.IsNullOrEmpty(root)) root = Path.GetTempPath();
            return Path.Combine(root, "TimingShow");
        }

        public static double LastTiming
        {
            get { return Players.Current.LastTiming; }
            set { Players.Current.LastTiming = value; }
        }

        public static double LastAngle
        {
            get { return Players.Current.LastAngle; }
            set { Players.Current.LastAngle = value; }
        }

        public static double LastSongTimeMs
        {
            get { return Players.Current.LastSongTimeMs; }
            set { Players.Current.LastSongTimeMs = value; }
        }

        public static HitMan LastJudge
        {
            get { return Players.Current.LastJudge; }
            set { Players.Current.LastJudge = value; }
        }

        public static int LastRawMargin
        {
            get { return Players.Current.LastRawMargin; }
            set { Players.Current.LastRawMargin = value; }
        }

        public static bool LastIsXP
        {
            get { return Players.Current.LastIsXP; }
            set { Players.Current.LastIsXP = value; }
        }

        public static double LastBpm
        {
            get { return Players.Current.LastBpm; }
            set { Players.Current.LastBpm = value; }
        }

        public static double LastSpeed
        {
            get { return Players.Current.LastSpeed; }
            set { Players.Current.LastSpeed = value; }
        }

        public static double LastPitch
        {
            get { return Players.Current.LastPitch; }
            set { Players.Current.LastPitch = value; }
        }

        public static readonly List<float>[] FullXAccHistory = CreateXAccHistories();

        private static List<float>[] CreateXAccHistories()
        {
            List<float>[] all = new List<float>[Players.MaxPlayers];
            for (int i = 0; i < all.Length; i++)
                all[i] = new List<float>();
            return all;
        }

        public static void ClearXAccHistory()
        {
            for (int i = 0; i < FullXAccHistory.Length; i++)
                FullXAccHistory[i].Clear();
        }

        public static void TrimXAccHistory(int playerId, int keepCount)
        {
            if (playerId < 0 || playerId >= FullXAccHistory.Length) return;
            List<float> history = FullXAccHistory[playerId];
            if (keepCount < 0) keepCount = 0;
            if (history.Count > keepCount) history.RemoveRange(keepCount, history.Count - keepCount);
            XAccVersion++;
        }

        public static bool IsLevelFinished = false;
        public static bool IsPlaying { get; set; } = false;

        public static bool UIDirty = true;
        public static int XAccVersion;

        public static readonly List<TimingScatterSample> TimingScatterSamples = new List<TimingScatterSample>(1024);

        public static int TimingScatterVersion;

        public static void ClearTimingScatterSamples()
        {
            TimingScatterSamples.Clear();
            Patches.TimingCalcPatches.InvalidatePendingScatterSample();
            TimingScatterVersion++;
        }

        public static int CountTimingScatterSamplesForPlayer(int playerId)
        {
            int count = 0;
            for (int i = 0; i < TimingScatterSamples.Count; i++)
            {
                if (TimingScatterSamples[i].PlayerId == playerId) count++;
            }
            return count;
        }

        public static void TrimTimingScatterSamplesForPlayer(int playerId, int keepCount)
        {
            if (keepCount < 0) keepCount = 0;
            int kept = 0;
            int write = 0;
            int count = TimingScatterSamples.Count;
            for (int read = 0; read < count; read++)
            {
                TimingScatterSample sample = TimingScatterSamples[read];
                if (sample.PlayerId == playerId)
                {
                    if (kept >= keepCount) continue;
                    kept++;
                }
                TimingScatterSamples[write++] = sample;
            }
            if (write < count) TimingScatterSamples.RemoveRange(write, count - write);
            Patches.TimingCalcPatches.InvalidatePendingScatterSample();
            TimingScatterVersion++;
        }

        public static int LastConfigGuiFrame = -1;
        public static bool IsConfigOpen => LastConfigGuiFrame >= 0 && Time.frameCount - LastConfigGuiFrame <= 1;

        public static string Format(double val, int precision)
        {
            return $"{val.ToString("F" + precision)}ms";
        }

        public static string FormatAngle(double val, int precision)
        {
            return $"{val.ToString("F" + precision)}°";
        }
    }
}
