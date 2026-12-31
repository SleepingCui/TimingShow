using System;
using System.Collections.Generic;

namespace TimingShow
{
    public sealed class UrStats
    {
        private int _count;
        private double _mean;
        private double _s;

        public void Add(double x)
        {
            int n = ++_count;
            double d = x - _mean;
            _mean += d / n;
            _s += d * (x - _mean);
        }

        public void Reset()
        {
            _count = 0;
            _mean = 0.0;
            _s = 0.0;
        }

        public double Mean()
        {
            return _count == 0 ? 0.0 : _mean;
        }

        public double StdDev()
        {
            if (_count == 0) return 0.0;
            return Math.Sqrt(_s / _count) * 10.0;
        }
    }

    public sealed class RecentStats
    {
        public const int WindowSize = 1000;

        private readonly Queue<double> _samples = new Queue<double>(WindowSize);
        private double _sum;

        public void Add(double x)
        {
            _samples.Enqueue(x);
            _sum += x;
            if (_samples.Count > WindowSize) _sum -= _samples.Dequeue();
        }

        public void Reset()
        {
            _samples.Clear();
            _sum = 0.0;
        }

        public double Mean()
        {
            return _samples.Count == 0 ? 0.0 : _sum / _samples.Count;
        }
    }

    public sealed class PlayerSession
    {
        public readonly int PlayerId;

        public bool HasHit;

        public double LastTiming;
        public double LastAngle;
        public double LastSongTimeMs = -1.0;
        public HitMan LastJudge = HitMan.Unknown;
        public int LastRawMargin = -1;
        public bool LastIsXP;
        public double LastBpm;
        public double LastSpeed = 1.0;
        public double LastPitch = 1.0;
        public double LastCbpm;
        public float LastMarginScale = 1f;
        public int LastFloorId = -1;

        public readonly List<double> Offsets = new List<double>();

        public readonly UrStats Ur = new UrStats();

        public readonly RecentStats Recent = new RecentStats();

        public int NormalPerfectCount;
        public int PerfectFamilyCount;
        public int XPerfectCount;
        public int TotalHitsCount;

        private struct HitSnapshot
        {
            public int OffsetCount;
            public int XAccCount;
            public int ScatterCount;
            public bool HasHit;
            public double LastTiming;
            public double LastAngle;
            public double LastSongTimeMs;
            public HitMan LastJudge;
            public int LastRawMargin;
            public bool LastIsXP;
            public double LastBpm;
            public double LastSpeed;
            public double LastPitch;
            public double LastCbpm;
            public float LastMarginScale;
            public int LastFloorId;
            public int NormalPerfectCount;
            public int PerfectFamilyCount;
            public int XPerfectCount;
            public int TotalHitsCount;
        }

        private readonly List<HitSnapshot> _hitHistory = new List<HitSnapshot>();

        public PlayerSession(int playerId)
        {
            PlayerId = playerId;
        }

        public bool IsXPerfect(HitMan judge)
        {
            if (HitMarginCompat.IsR150) return judge == HitMan.XPerfect;
            return LastIsXP;
        }

        public void ResetLastHit()
        {
            HasHit = false;
            LastTiming = 0.0;
            LastAngle = 0.0;
            LastSongTimeMs = -1.0;
            LastJudge = HitMan.Unknown;
            LastRawMargin = -1;
            LastIsXP = false;
            LastBpm = 0.0;
            LastSpeed = 1.0;
            LastPitch = 1.0;
            LastCbpm = 0.0;
            LastMarginScale = 1f;
            LastFloorId = -1;
        }

        public void ResetCounters()
        {
            NormalPerfectCount = 0;
            PerfectFamilyCount = 0;
            XPerfectCount = 0;
            TotalHitsCount = 0;
        }

        public void AddSample(double timing)
        {
            Offsets.Add(timing);
            Ur.Add(timing);
            Recent.Add(timing);
        }

        public void RecordHit(int xAccCount, int scatterCount)
        {
            _hitHistory.Add(CaptureHit(xAccCount, scatterCount));
        }

        public void RecordHits(int totalHitCount, int xAccCount, int scatterCount)
        {
            while (_hitHistory.Count < totalHitCount)
                _hitHistory.Add(CaptureHit(xAccCount, scatterCount));
        }

        private HitSnapshot CaptureHit(int xAccCount, int scatterCount)
        {
            return new HitSnapshot
            {
                OffsetCount = Offsets.Count,
                XAccCount = xAccCount,
                ScatterCount = scatterCount,
                HasHit = HasHit,
                LastTiming = LastTiming,
                LastAngle = LastAngle,
                LastSongTimeMs = LastSongTimeMs,
                LastJudge = LastJudge,
                LastRawMargin = LastRawMargin,
                LastIsXP = LastIsXP,
                LastBpm = LastBpm,
                LastSpeed = LastSpeed,
                LastPitch = LastPitch,
                LastCbpm = LastCbpm,
                LastMarginScale = LastMarginScale,
                LastFloorId = LastFloorId,
                NormalPerfectCount = NormalPerfectCount,
                PerfectFamilyCount = PerfectFamilyCount,
                XPerfectCount = XPerfectCount,
                TotalHitsCount = TotalHitsCount
            };
        }

        public bool RestoreToHit(int hitCount, out int xAccCount, out int scatterCount)
        {
            xAccCount = 0;
            scatterCount = 0;
            if (hitCount < 0) return false;
            if (hitCount == 0)
            {
                ResetSession();
                return true;
            }
            if (hitCount > _hitHistory.Count) return false;

            HitSnapshot snapshot = _hitHistory[hitCount - 1];
            _hitHistory.RemoveRange(hitCount, _hitHistory.Count - hitCount);

            if (Offsets.Count > snapshot.OffsetCount)
                Offsets.RemoveRange(snapshot.OffsetCount, Offsets.Count - snapshot.OffsetCount);
            Ur.Reset();
            Recent.Reset();
            for (int i = 0; i < Offsets.Count; i++)
            {
                Ur.Add(Offsets[i]);
                Recent.Add(Offsets[i]);
            }

            HasHit = snapshot.HasHit;
            LastTiming = snapshot.LastTiming;
            LastAngle = snapshot.LastAngle;
            LastSongTimeMs = snapshot.LastSongTimeMs;
            LastJudge = snapshot.LastJudge;
            LastRawMargin = snapshot.LastRawMargin;
            LastIsXP = snapshot.LastIsXP;
            LastBpm = snapshot.LastBpm;
            LastSpeed = snapshot.LastSpeed;
            LastPitch = snapshot.LastPitch;
            LastCbpm = snapshot.LastCbpm;
            LastMarginScale = snapshot.LastMarginScale;
            LastFloorId = snapshot.LastFloorId;
            NormalPerfectCount = snapshot.NormalPerfectCount;
            PerfectFamilyCount = snapshot.PerfectFamilyCount;
            XPerfectCount = snapshot.XPerfectCount;
            TotalHitsCount = snapshot.TotalHitsCount;
            xAccCount = snapshot.XAccCount;
            scatterCount = snapshot.ScatterCount;
            return true;
        }

        public void ResetSession()
        {
            _hitHistory.Clear();
            ResetLastHit();
            ResetCounters();
            Offsets.Clear();
            Ur.Reset();
            Recent.Reset();
        }
    }

    public static class Players
    {
        public const int MaxPlayers = 4;

        public const int Unset = -1;

        private static readonly PlayerSession[] _all = CreateAll();

        public static int Count
        {
            get
            {
                int count;
                try
                {
                    count = scrPlayerManager.playerCount;
                }
                catch
                {
                    return 1;
                }

                if (count < 1) return 1;
                if (count > MaxPlayers) return MaxPlayers;
                return count;
            }
        }

        public static bool IsCoop
        {
            get { return Count > 1; }
        }

        public static int CurrentId { get; set; } = Unset;

        public static PlayerSession Current
        {
            get { return Get(CurrentId); }
        }

        private static PlayerSession[] CreateAll()
        {
            PlayerSession[] all = new PlayerSession[MaxPlayers];
            for (int i = 0; i < MaxPlayers; i++)
                all[i] = new PlayerSession(i);
            return all;
        }

        public static PlayerSession Get(int playerId)
        {
            if (playerId < 0 || playerId >= MaxPlayers) playerId = 0;
            return _all[playerId];
        }

        public static void ResetAll()
        {
            for (int i = 0; i < MaxPlayers; i++)
                _all[i].ResetSession();
            CurrentId = Unset;
        }

        public static int ResolvePlayerId(scrPlanet planet)
        {
            if (planet == null) return 0;
            if (Count <= 1) return 0;

            scrPlayer owner = planet.player;
            if (owner != null) return ClampId(owner.playerID);

            return ResolveByPlanetarySystem(planet);
        }

        private static int ResolveByPlanetarySystem(scrPlanet planet)
        {
            try
            {
                PlanetarySystem system = planet.planetarySystem;
                if (system == null) return 0;

                scrPlayerManager manager = ADOBase.playerManager;
                if (manager == null) return 0;

                scrPlayer[] players = manager.players;
                if (players == null) return 0;

                for (int i = 0; i < players.Length; i++)
                {
                    scrPlayer player = players[i];
                    if (player != null && player.planetarySystem == system) return ClampId(i);
                }
            }
            catch (Exception e)
            {
                ModLog.UnityLog("Players.ResolvePlayerId(planet) fallback failed: " + e.Message);
            }

            return 0;
        }

        public static int ResolvePlayerId(scrMarginTracker tracker)
        {
            if (tracker == null) return 0;

            try
            {
                scrMarginTracker[] trackers = scrMistakesManager.marginTrackers;
                if (trackers != null)
                {
                    for (int i = 0; i < trackers.Length; i++)
                    {
                        if (ReferenceEquals(trackers[i], tracker)) return ClampId(i);
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.UnityLog("Players.ResolvePlayerId(tracker) failed: " + e.Message);
            }

            return 0;
        }

        private static int ClampId(int playerId)
        {
            if (playerId < 0) return 0;
            if (playerId >= MaxPlayers) return MaxPlayers - 1;
            return playerId;
        }
    }
}
