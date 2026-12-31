using HarmonyLib;
using System;
using UnityEngine;
using TimingShow.Logging;
using TimingShow.Diagnostics;

namespace TimingShow.Patches
{

    public static class TimingCalcPatches
    {
        private const int TimingScatterHardLimit = 100000;
        internal const int SampleHardLimit = TimingScatterHardLimit;
        private static int TimingScatterWarningLimit
        {
            get
            {
                Settings settings = ModContext.Settings;
                return Mathf.Clamp(settings != null ? settings.Diag_ScatterWarningLimit : 5, 0, 100);
            }
        }
        private const float TimingScatterDedupeToleranceMs = 0.05f;

        private static int _pendingScatterSampleIndex = -1;
        private static int _pendingScatterSampleFrame = -1;
        private static int _scatterUnresolvedWarnings;
        private static int _scatterLimitWarnings;
        private static int _activePlayerId = -1;
        private static scrPlanet _activePlanet;
        private static int _activeFrame = -1;
        private static bool _activeHasTiming;
        private static double _activeTiming;
        private static double _activeAngle;

        private struct PendingHitContext
        {
            internal bool Valid;
            internal bool HasParams;
            internal bool HasDirection;
            internal bool Clockwise;
            internal bool Estimated;
            internal int FloorId;
            internal double Bpm;
            internal double Speed;
            internal double Pitch;
            internal double Cbpm;
            internal float MarginScale;
        }

        private static PendingHitContext _pendingHit;

        private static void ClearActiveHitContext()
        {
            _activePlayerId = -1;
            _activePlanet = null;
            _activeFrame = -1;
            _activeHasTiming = false;
            _activeTiming = 0.0;
            _activeAngle = 0.0;
        }

        internal static void InvalidatePendingScatterSample()
        {
            _pendingScatterSampleIndex = -1;
            _pendingScatterSampleFrame = -1;
            _pendingHit = default(PendingHitContext);
        }

        private static void CaptureHitContext(scrPlanet planet, double bpm, double speed, double pitch,
            bool hasParams, bool hasDirection, bool clockwise)
        {
            int floorId = -1;
            bool estimated = false;
            double cbpm = double.NaN;

            try
            {
                if (planet != null && planet.currfloor != null && planet.currfloor.nextfloor != null)
                {
                    scrFloor hitFloor = planet.currfloor.nextfloor;
                    floorId = hitFloor.seqID;
                    cbpm = CalculateCbpm(hitFloor, bpm, speed, pitch);
                }
            }
            catch (Exception)
            {
                floorId = -1;
                cbpm = double.NaN;
            }

            if (floorId < 0)
            {
                try
                {
                    scrController controller = scrController.instance;
                    if (controller != null && controller.currentSeqID >= 0)
                    {
                        floorId = controller.currentSeqID;
                        estimated = true;
                    }
                }
                catch (Exception)
                {
                    floorId = -1;
                }
            }

            _pendingHit.Valid = floorId >= 0;
            _pendingHit.HasParams = hasParams;
            _pendingHit.HasDirection = hasDirection;
            _pendingHit.Clockwise = clockwise;
            _pendingHit.Estimated = estimated;
            _pendingHit.FloorId = floorId;
            _pendingHit.Bpm = bpm;
            _pendingHit.Speed = speed;
            _pendingHit.Pitch = pitch;
            _pendingHit.Cbpm = cbpm;
            _pendingHit.MarginScale = HitWindowScale.ReadFloorScale(planet);
        }

        private static double CalculateCbpm(scrFloor hitFloor, double bpm, double speed, double pitch)
        {
            if (hitFloor.nextfloor != null)
            {
                double dt = hitFloor.nextfloor.entryTimePitchAdj - hitFloor.entryTimePitchAdj;
                return dt > 1e-6 ? 60.0 / dt : double.NaN;
            }

            double tbpm = bpm * speed * pitch;
            return tbpm > 0.0 ? tbpm : double.NaN;
        }

        private static void AppendTimingScatterSample(double timing, double angle, int playerId)
        {
            PendingHitContext context = _pendingHit;
            _pendingHit = default(PendingHitContext);

            if (_pendingScatterSampleIndex >= 0 && _pendingScatterSampleIndex < ModContext.TimingScatterSamples.Count)
            {
                TimingScatterSample pending = ModContext.TimingScatterSamples[_pendingScatterSampleIndex];
                bool sameFrame = _pendingScatterSampleFrame == Time.frameCount;
                bool sameTiming = Mathf.Abs(pending.OffsetMs - (float)timing) <= TimingScatterDedupeToleranceMs;

                if (sameFrame && sameTiming)
                {
                    return;
                }

                if (_scatterUnresolvedWarnings < TimingScatterWarningLimit)
                {
                    _scatterUnresolvedWarnings++;
                    ModLog.UnityLog($"scatter sample superseded before resolve ({_scatterUnresolvedWarnings}/{TimingScatterWarningLimit})");
                }
            }

            if (ModContext.TimingScatterSamples.Count >= TimingScatterHardLimit)
            {
                InvalidatePendingScatterSample();
                if (_scatterLimitWarnings < TimingScatterWarningLimit)
                {
                    _scatterLimitWarnings++;
                    ModLog.UnityLog($"scatter sample limit {TimingScatterHardLimit} reached, further hits dropped ({_scatterLimitWarnings}/{TimingScatterWarningLimit})");
                }
                return;
            }

            ModContext.TimingScatterSamples.Add(new TimingScatterSample
            {
                TimeMs = (float)PlayStatePatches.GetSessionTimeMs(),
                OffsetMs = (float)timing,
                AngleDeg = (float)angle,
                Bpm = (float)context.Bpm,
                Speed = (float)context.Speed,
                Pitch = (float)context.Pitch,
                MarginScale = context.MarginScale,
                FloorId = context.Valid ? context.FloorId : -1,
                HasAngle = !double.IsNaN(angle) && !double.IsInfinity(angle),
                HasFloorId = context.Valid,
                FloorIdEstimated = context.Estimated,
                HasHitParams = context.HasParams,
                OrbitClockwise = context.Clockwise,
                HasOrbitDirection = context.HasDirection,
                RawMargin = -1,
                Judge = HitMan.Unknown,
                IsXPerfect = false,
                HasJudge = false,
                PlayerId = playerId
            });

            _pendingScatterSampleIndex = ModContext.TimingScatterSamples.Count - 1;
            _pendingScatterSampleFrame = Time.frameCount;
        }

        private static void MarkPendingTimingScatterSample(HitMan judge, bool isXPerfect, int rawMargin)
        {
            int index = _pendingScatterSampleIndex;
            InvalidatePendingScatterSample();
            if (index < 0 || index >= ModContext.TimingScatterSamples.Count) return;

            TimingScatterSample sample = ModContext.TimingScatterSamples[index];
            if (sample.HasJudge) return;

            sample.Judge = judge;
            sample.IsXPerfect = isXPerfect;
            sample.RawMargin = rawMargin;
            sample.HasJudge = true;
            ModContext.TimingScatterSamples[index] = sample;
            ModContext.TimingScatterVersion++;
        }

        // timing calc
        [HarmonyPatch(typeof(scrPlanet), "SwitchChosen")]
        public static class PlanetSwitchPatch
        {
            public static void Prefix(scrPlanet __instance)
            {
                if (!ModContext.IsEnabled || !ModContext.IsPlaying || scrController.instance == null) return;
                if (!PlayStatePatches.IsPlayableScene()) return;

                int playerId = Players.ResolvePlayerId(__instance);
                _activePlayerId = playerId;
                _activePlanet = __instance;
                _activeFrame = Time.frameCount;
                _activeHasTiming = false;
                _activeTiming = 0.0;
                _activeAngle = 0.0;

                PlanetarySystem system = __instance.planetarySystem;
                bool hasParams = __instance.conductor != null
                    && __instance.conductor.song != null
                    && system != null;

                double bpm = hasParams ? __instance.conductor.bpm : 0.0;
                double speed = hasParams ? system.speed : 1.0;
                double pitch = hasParams ? __instance.conductor.song.pitch : 1.0;

                bool hasDirection = system != null;
                CaptureHitContext(__instance, bpm, speed, pitch,
                    hasParams && bpm > 0.0 && speed > 0.0 && pitch > 0.0,
                    hasDirection, hasDirection && system.isCW);

                PlayerSession player = Players.Get(playerId);
                player.LastFloorId = _pendingHit.FloorId;
                player.LastBpm = bpm;
                player.LastSpeed = speed;
                player.LastPitch = pitch;
                player.LastCbpm = _pendingHit.Cbpm;
                player.LastMarginScale = _pendingHit.MarginScale;

                if (!hasParams) return;

                bool isCW = system.isCW;

                if (bpm * speed * pitch == 0) return;
                double diff = (__instance.angle - __instance.targetExitAngle) * (isCW ? 1.0 : -1.0) * 60000.0 / (Math.PI * bpm * speed * pitch);
                double angle = (__instance.angle - __instance.targetExitAngle) * (isCW ? 1.0 : -1.0) * 180.0 / Math.PI;

                player.HasHit = true;
                player.LastTiming = diff;
                player.LastSongTimeMs = PlayStatePatches.GetSessionTimeMs();
                player.LastAngle = angle;
                ModContext.UIDirty = true;
                _activeHasTiming = true;
                _activeTiming = diff;
                _activeAngle = angle;

                if (!HitMarginCompat.IsR150)
                {
                    player.LastIsXP = Calc.IsLegacyXPerfect(diff, bpm, speed, pitch);
                }
            }

            public static void Postfix()
            {
                ClearActiveHitContext();
                InvalidatePendingScatterSample();
            }
        }

        // r150
        internal static bool HasMiscMethod(string name, int parameterCount)
        {
            System.Reflection.MethodInfo[] methods = typeof(scrMisc).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name == name && methods[i].GetParameters().Length == parameterCount) return true;
            }
            return false;
        }

        [HarmonyPatch(typeof(scrMisc), "GetHitMarginInDeg")]
        public static class ScrMiscGetHitMarginInDegPatch
        {
            public static bool Prepare()
            {
                return HasMiscMethod("GetHitMarginInDeg", 7);
            }

            public static void Postfix(float hitAngle, float refAngle, bool clockwise, float floorBpm, float conductorPitch)
            {
                if (!ModContext.IsEnabled || !ModContext.IsPlaying || !HitMarginCompat.IsR150) return;
                if (floorBpm == 0f || conductorPitch == 0f) return;

                double deg = (hitAngle - refAngle) * (clockwise ? 1.0 : -1.0) * 57.29578;
                double timing = deg / 180.0 / floorBpm / conductorPitch * 60000.0;
                OnR150Timing(timing, deg);
            }
        }

        [HarmonyPatch(typeof(scrMisc), "GetHitMarginInSec")]
        public static class ScrMiscGetHitMarginInSecPatch
        {
            public static bool Prepare()
            {
                return HasMiscMethod("GetHitMarginInSec", 5);
            }

            public static void Postfix(double timeDiff, float floorBpm, float conductorPitch)
            {
                if (!ModContext.IsEnabled || !ModContext.IsPlaying || !HitMarginCompat.IsR150) return;
                if (floorBpm == 0f || conductorPitch == 0f) return;

                double timing = timeDiff * 1000.0;
                double deg = timeDiff * 3.0 * floorBpm * conductorPitch;
                OnR150Timing(timing, deg);
            }
        }


        private static void OnR150Timing(double timing, double angle)
        {
            if (_activePlayerId < 0 || _activePlanet == null || _activeFrame != Time.frameCount || !_activeHasTiming) return;

            PlayerSession player = Players.Get(_activePlayerId);
            player.HasHit = true;
            player.LastTiming = timing;
            player.LastAngle = angle;
            ModContext.UIDirty = true;
            _activeTiming = timing;
            _activeAngle = angle;
        }

        private static bool IsAutoFloor(scrPlanet planet)
        {
            if (planet == null)
            {
                try
                {
                    scrController controller = scrController.instance;
                    planet = controller != null ? controller.chosenPlanet : null;
                }
                catch (Exception)
                {
                    planet = null;
                }
            }

            if (planet == null) return false;

            scrFloor current = planet.currfloor;
            scrFloor next = current != null ? current.nextfloor : null;
            return next != null && next.auto;
        }

        private static bool TryGetPercentXAcc(int playerId, out float percentXAcc)
        {
            percentXAcc = 0f;
            try
            {
                if (scrController.instance == null) return false;

                scrMarginTracker[] trackers = scrMistakesManager.marginTrackers;
                if (trackers == null || trackers.Length == 0) return false;
                if (playerId < 0 || playerId >= trackers.Length) playerId = 0;

                scrMarginTracker tracker = trackers[playerId];
                if (tracker == null) return false;

                percentXAcc = tracker.percentXAcc * 100f;
                return true;
            }
            catch
            {
                return false;
            }
        }

        // hit
        [HarmonyPatch(typeof(scrMarginTracker), "AddHit")]
        public static class MarginTrackerAddHitPatch
        {
            public static void Postfix(HitMargin hit, scrMarginTracker __instance)
            {
                if (!ModContext.IsEnabled || !ModContext.IsPlaying) return;

                int playerId = Players.ResolvePlayerId(__instance);
                int raw = HitMarginCompat.ToRawCode(hit);

                PerfStatsRecorder.HitBegin();
                try
                {
                    bool hasHitContext = _activePlayerId == playerId
                        && _activeFrame == Time.frameCount
                        && _activeHasTiming;
                    ApplyHit(Players.Get(playerId), playerId, raw, hasHitContext);
                    Players.Get(playerId).RecordHit(
                        ModContext.FullXAccHistory[playerId].Count,
                        ModContext.CountTimingScatterSamplesForPlayer(playerId));
                }
                finally
                {
                    PerfStatsRecorder.HitEnd();
                }
            }

            private static void ApplyHit(PlayerSession player, int playerId, int rawMargin, bool hasHitContext)
            {
                HitMan judge = HitMarginCompat.ToJudgeKind(rawMargin);

                player.HasHit = true;
                player.LastRawMargin = rawMargin;
                player.LastJudge = judge;
                player.LastIsXP = DetermineIsXPerfect(judge, player);

                player.TotalHitsCount++;
                if (HitMarginCompat.IsPerfectFamily(judge)) player.PerfectFamilyCount++;
                if (HitMarginCompat.IsNormalPerfect(judge)) player.NormalPerfectCount++;
                if (player.LastIsXP) player.XPerfectCount++;

                if (!hasHitContext)
                {
                    if (!RDC.auto)
                        TimingLogger.LogHit(player.LastTiming, player.LastAngle, rawMargin, judge, player.LastIsXP,
                            player.LastFloorId, player.LastBpm * player.LastSpeed * player.LastPitch, player.LastCbpm,
                            player.LastSpeed, player.LastPitch, player.LastMarginScale, playerId);
                    return;
                }

                _activeHasTiming = false;
                bool isAuto = RDC.auto;
                int recordedRaw = isAuto ? HitMarginCompat.RawAutoCode : rawMargin;
                HitMan recordedJudge = isAuto ? HitMarginCompat.ToJudgeKind(recordedRaw) : judge;
                bool recordedIsXP = !isAuto && player.LastIsXP;

                AppendTimingScatterSample(_activeTiming, _activeAngle, playerId);
                MarkPendingTimingScatterSample(recordedJudge, recordedIsXP, recordedRaw);

                if (!isAuto && !IsAutoFloor(_activePlanet))
                    player.AddSample(_activeTiming);

                if (TryGetPercentXAcc(playerId, out float curXAcc))
                {
                    ModContext.FullXAccHistory[playerId].Add(curXAcc);
                    ModContext.XAccVersion++;
                }

                bool allowLog = !isAuto
                    || (ModContext.Settings != null && ModContext.Settings.EnableLogging)
                    || Bridge.LiveHitServer.IsRunning;
                if (allowLog)
                {
                    TimingLogger.LogHit(_activeTiming, _activeAngle, recordedRaw, recordedJudge, recordedIsXP,
                        player.LastFloorId, player.LastBpm * player.LastSpeed * player.LastPitch, player.LastCbpm,
                        player.LastSpeed, player.LastPitch, player.LastMarginScale, playerId);
                }
            }

            private static bool DetermineIsXPerfect(HitMan judge, PlayerSession player)
            {

                if (!HitMarginCompat.IsPerfectFamily(judge)) return false;

                if (HitMarginCompat.IsR150) return judge == HitMan.XPerfect;
                if (HitMarginCompat.IsLegacy) return Calc.IsLegacyXPerfect(player.LastTiming, player.LastBpm, player.LastSpeed, player.LastPitch);
                return false;
            }


            public static void SyncFromTracker(scrMarginTracker tracker)
            {
                if (tracker == null || !HitMarginCompat.IsInitialized) return;

                PlayerSession player = Players.Get(Players.ResolvePlayerId(tracker));

                try
                {
                    int[] rawValues = HitMarginCompat.AllRawValues;
                    int normalPerfect = 0;
                    int perfectFamily = 0;

                    for (int i = 0; i < rawValues.Length; i++)
                    {
                        int raw = rawValues[i];
                        int count = tracker.GetHits(HitMarginCompat.FromRawCode(raw));
                        if (count <= 0) continue;

                        HitMan judge = HitMarginCompat.ToJudgeKind(raw);
                        if (HitMarginCompat.IsPerfectFamily(judge)) perfectFamily += count;
                        if (HitMarginCompat.IsNormalPerfect(judge)) normalPerfect += count;
                    }

                    player.NormalPerfectCount = normalPerfect;
                    player.PerfectFamilyCount = perfectFamily;
                    player.TotalHitsCount = (int)tracker.GetTotalHits();

                    if (HitMarginCompat.IsR150 && HitMarginCompat.RawXPerfectCode >= 0)
                        player.XPerfectCount = tracker.GetHits(HitMarginCompat.FromRawCode(HitMarginCompat.RawXPerfectCode));
                }
                catch (Exception e)
                {
                    ModLog.UnityLog($"SyncFromTracker: {e.Message}");
                }
            }
        }
    }
}
