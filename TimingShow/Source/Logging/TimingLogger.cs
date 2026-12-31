using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using TimingShow.Diagnostics;
using UnityEngine;

namespace TimingShow.Logging
{
    public static class TimingLogger
    {
        public const int FormatVersion = 11;
        public const int BinaryFormatVersion = 12;

        private static StreamWriter _writer;
        private static string _currentFilePath;
        private static int _playerCount = 1;
        private static StringBuilder[] _playerBuffers;
        private static int _hitCount;
        private static bool _isCurrentSessionBinary;
        private static bool _isCurrentSessionAngle;
        private static bool _writeErrorLogged;
        private static bool _sessionCompleted;
        private static bool _sessionCleanStart;
        private static readonly Stopwatch FlushClock = new Stopwatch();

        public static bool IsBinarySession
        {
            get { return _isCurrentSessionBinary; }
        }

        public static long PendingJsonChars
        {
            get
            {
                if (_playerBuffers == null) return 0;
                long total = 0;
                for (int i = 0; i < _playerBuffers.Length; i++)
                {
                    if (_playerBuffers[i] != null) total += _playerBuffers[i].Length;
                }
                return total;
            }
        }

        public static void GetWriteGauges(out long logicalBytes, out long compressedBytes, out long bufferedBytes, out double persistAgeSec)
        {
            if (_isCurrentSessionBinary)
            {
                TimingLoggerBinary.GetGauges(out logicalBytes, out compressedBytes, out bufferedBytes, out persistAgeSec);
                return;
            }

            bufferedBytes = PendingJsonChars;
            logicalBytes = bufferedBytes;
            compressedBytes = 0;
            persistAgeSec = LogWriteStats.LastFlushAgeSec;
        }

        public static void FlushForReport()
        {
            if (_isCurrentSessionBinary)
            {
                TimingLoggerBinary.FlushForReport();
                return;
            }

            if (_writer == null) return;

            FlushClock.Restart();
            _writer.Flush();
            FlushClock.Stop();
            LogWriteStats.RecordFlush(LogWriteStats.FlushReason.Report, FlushClock.Elapsed.TotalMilliseconds, PendingJsonChars);
        }

        public static bool IsFileBeingWritten(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return false;
            if (_isCurrentSessionBinary) return TimingLoggerBinary.IsFileBeingWritten(filePath);
            return _writer != null && string.Equals(_currentFilePath, filePath, StringComparison.OrdinalIgnoreCase);
        }

        public static void BeginLevelStart()
        {
            _sessionCompleted = false;
            _sessionCleanStart = false;
        }

        public static void MarkLevelCompleted(bool startedFromCheckpoint, bool practiceMode)
        {
            _sessionCompleted = true;
            _sessionCleanStart = !startedFromCheckpoint && !practiceMode;
        }

        internal static bool ShouldDiscardSession()
        {
            if (ModContext.Settings == null || !ModContext.Settings.LogFullClearOnly) return false;
            return !_sessionCompleted || !_sessionCleanStart;
        }

        internal static string GetDiscardReason()
        {
            if (_hitCount == 0) return "empty";
            if (!_sessionCompleted) return "incomplete";
            return _sessionCleanStart ? "discarded" : "started from checkpoint or practice mode";
        }

        public static void StartNewSession(string levelPath, string songName, double bpm, double speed, double pitch, int difficulty, string customDir, int bufferSize)
        {
            CloseSession();
            _writeErrorLogged = false;

            _isCurrentSessionBinary = !ModContext.Settings.UseJsonWriter;
            if (_isCurrentSessionBinary)
            {
                TimingLoggerBinary.StartNewSession(levelPath, songName, bpm, speed, pitch, difficulty, customDir, bufferSize);
            }
            else
            {
                StartJsonSession(levelPath, songName, bpm, speed, pitch, difficulty, customDir, bufferSize);
            }

            int livePlayers = Players.Count;
            if (livePlayers < 1) livePlayers = 1;
            Bridge.LiveHitServer.BeginSession(levelPath, songName, bpm, speed, pitch, ModContext.Settings.Logger_ShowAngle, difficulty, livePlayers);
        }

        private static void StartJsonSession(string levelPath, string songName, double bpm, double speed, double pitch, int difficulty, string customDir, int bufferSize)
        {
            _hitCount = 0;
            _isCurrentSessionAngle = ModContext.Settings.Logger_ShowAngle;
            _playerCount = Players.Count;
            if (_playerCount < 1) _playerCount = 1;
            _playerBuffers = new StringBuilder[_playerCount];
            for (int p = 0; p < _playerCount; p++) _playerBuffers[p] = new StringBuilder(4096);

            FileStream fs = null;
            StreamWriter writer = null;
            string filePath = null;
            try
            {
                string dir = string.IsNullOrWhiteSpace(customDir) ? Settings.DefaultLogDirectory() : Path.GetFullPath(Path.Combine(Application.dataPath, "..", customDir));

                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string safeSongName;
                long timestamp;
                filePath = BuildLogFilePath(dir, songName, ".json", out safeSongName, out timestamp);
                fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
                try { ModLog.UnityLog($"created {filePath}"); }
                catch (Exception) { }

                int bufferSizeBytes = Math.Max(4, bufferSize) * 1024;
                writer = new StreamWriter(fs, new UTF8Encoding(false), bufferSizeBytes);
                writer.WriteLine("{");
                writer.WriteLine($"  \"songName\": \"{JsonEscape(safeSongName)}\",");
                writer.WriteLine($"  \"levelPath\": \"{JsonEscape(levelPath ?? "")}\",");
                writer.WriteLine($"  \"timestamp\": {timestamp},");
                writer.WriteLine($"  \"bpm\": {bpm.ToString("R", CultureInfo.InvariantCulture)},");
                writer.WriteLine($"  \"speed\": {speed.ToString("R", CultureInfo.InvariantCulture)},");
                writer.WriteLine($"  \"pitch\": {pitch.ToString("R", CultureInfo.InvariantCulture)},");
                writer.WriteLine($"  \"isAngle\": {(_isCurrentSessionAngle ? "true" : "false")},");
                writer.WriteLine($"  \"formatVersion\": {FormatVersion},");
                writer.WriteLine($"  \"hitMarginVersion\": \"{HitMarginCompat.Version}\",");
                writer.WriteLine($"  \"judgeCodeVersion\": {HitMarginCompat.JudgeCodeVersion},");
                writer.WriteLine($"  \"difficulty\": {(difficulty < 0 ? GameDifficulty.Unknown : difficulty)},");
                writer.Flush();

                _currentFilePath = filePath;
                _writer = writer;
                writer = null;
                fs = null;
            }
            catch (Exception ex)
            {
                if (writer != null) { try { writer.Dispose(); } catch (Exception) { } }
                else if (fs != null) { try { fs.Dispose(); } catch (Exception) { } }
                if (!string.IsNullOrEmpty(filePath)) { try { File.Delete(filePath); } catch (Exception) { } }
                _writer = null;
                _currentFilePath = null;
                _playerBuffers = null;
                _writeErrorLogged = false;
                ModContext.Logger?.Error($"unable to create log file: {ex.Message}");
            }
        }
        
        public static void LogHit(double timing, double angle, int rawMarginCode, HitMan judge, bool isXP,
            int floorId, double tbpm, double cbpm, double speed, double pitch, float marginScale, int playerId)
        {
            int judgeCode = (int)judge;

            bool logXP = isXP && (HitMarginCompat.IsR150 || ModContext.Settings.Logger_EnableXPerfect);

            PlayerSession player = Players.Get(playerId);
            playerId = player.PlayerId;

            Bridge.LiveHitServer.PublishHit(playerId, timing, angle, rawMarginCode, judgeCode, isXP, floorId, tbpm, cbpm, speed, pitch, marginScale);

            if (_isCurrentSessionBinary)
            {
                TimingLoggerBinary.LogHit(timing, angle, rawMarginCode, judgeCode, logXP, playerId,
                    floorId, tbpm, cbpm, speed, pitch, marginScale);
                return;
            }

            if (_writer == null || _playerBuffers == null) return;

            long mark = PerfPhases.Mark();
            try
            {
                _hitCount++;

                if (playerId >= _playerCount)
                {
                    playerId = 0;
                    player = Players.Get(0);
                }

                string fmt = "F" + Math.Max(0, ModContext.Settings.PercLog);
                string formattedTiming = (_isCurrentSessionAngle ? angle : timing).ToString(fmt);
                double songTimeMs = player.LastSongTimeMs;
                string formattedSongTime = double.IsNaN(songTimeMs) || double.IsInfinity(songTimeMs) || songTimeMs < 0
                    ? "null"
                    : songTimeMs.ToString("F3", CultureInfo.InvariantCulture);

                StringBuilder buffer = _playerBuffers[playerId];
                if (buffer.Length > 0) buffer.Append(',');
                buffer.Append('[');
                buffer.Append(formattedSongTime);
                buffer.Append(',');
                buffer.Append(formattedTiming);
                buffer.Append(',');
                buffer.Append(rawMarginCode);
                buffer.Append(',');
                buffer.Append(judgeCode);
                buffer.Append(',');
                buffer.Append(logXP ? 1 : 0);

                bool hasHitParams = tbpm > 0.0 && speed > 0.0 && pitch > 0.0;
                bool hasAngle = hasHitParams && !double.IsNaN(angle) && !double.IsInfinity(angle);

                buffer.Append(',');
                buffer.Append(hasAngle ? angle.ToString("F4", CultureInfo.InvariantCulture) : "null");
                buffer.Append(',');
                buffer.Append(hasHitParams ? speed.ToString("R", CultureInfo.InvariantCulture) : "null");
                buffer.Append(',');
                buffer.Append(hasHitParams ? pitch.ToString("R", CultureInfo.InvariantCulture) : "null");
                buffer.Append(',');
                buffer.Append(floorId >= 0 ? floorId.ToString(CultureInfo.InvariantCulture) : "-1");
                buffer.Append(',');
                buffer.Append(marginScale > 0f && !float.IsInfinity(marginScale)
                    ? marginScale.ToString("R", CultureInfo.InvariantCulture)
                    : "1");
                buffer.Append(',');
                buffer.Append(hasHitParams ? tbpm.ToString("R", CultureInfo.InvariantCulture) : "null");
                buffer.Append(',');
                buffer.Append(cbpm > 0.0 && !double.IsInfinity(cbpm) ? cbpm.ToString("R", CultureInfo.InvariantCulture) : "null");
                buffer.Append(']');
            }
            catch (Exception ex)
            {
                LogWriteStats.WriteErrors++;
                if (!_writeErrorLogged)
                {
                    _writeErrorLogged = true;
                    ModContext.Logger.Error($"Failed to write log: {ex.Message}");
                }
            }

            if (mark >= 0L) LogWriteStats.RecordHit(PerfPhases.Since(mark) * 1000.0, 0);
        }

        public static void CloseSession()
        {
            Bridge.LiveHitServer.EndSession("close");

            if (_isCurrentSessionBinary)
            {
                TimingLoggerBinary.CloseSession();
                _isCurrentSessionBinary = false;
                LogRetention.RequestCleanup();
                return;
            }

            if (_writer == null)
            {
                LogRetention.RequestCleanup();
                return;
            }

            try
            {
                if (_hitCount == 0 || ShouldDiscardSession())
                {
                    _writer.Dispose();
                    _writer = null;
                    if (!string.IsNullOrEmpty(_currentFilePath) && File.Exists(_currentFilePath))
                        File.Delete(_currentFilePath);
                    ModLog.UnityLog($"Discarded session ({GetDiscardReason()}): {_currentFilePath}");
                    _currentFilePath = null;
                    return;
                }

                FlushClock.Restart();
                for (int i = 0; i < _playerCount; i++)
                {
                    _writer.Write($"  \"offsets_{i + 1}\": [");
                    if (_playerBuffers != null && i < _playerBuffers.Length && _playerBuffers[i] != null)
                        _writer.Write(_playerBuffers[i].ToString());
                    _writer.Write("]");
                    if (i < _playerCount - 1) _writer.Write(",");
                    _writer.WriteLine();
                }
                _writer.Write("}");
                _writer.Flush();
                FlushClock.Stop();

                double closeMs = FlushClock.Elapsed.TotalMilliseconds;
                LogWriteStats.RecordFlush(LogWriteStats.FlushReason.Close, closeMs, PendingJsonChars);
                LogWriteStats.RecordClose(closeMs, 0.0);

                ModLog.UnityLog($"Successfully closed session: {_currentFilePath}");
            }
            catch (Exception e)
            {
                ModContext.Logger.Log($"Err closing log session: {e.Message}");
            }
            finally
            {
                _writer?.Dispose();
                _writer = null;
                _currentFilePath = null;
                _playerBuffers = null;
                _isCurrentSessionAngle = false;
                _writeErrorLogged = false;
                LogRetention.RequestCleanup();
            }
        }

        private static string JsonEscape(string str)
        {
            if (string.IsNullOrEmpty(str)) return "";
            return str.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        internal static string BuildLogFilePath(string directory, string songName, string extension, out string safeSongName, out long timestamp)
        {
            safeSongName = "Unknown";
            if (!string.IsNullOrEmpty(songName))
            {
                safeSongName = Path.GetFileNameWithoutExtension(songName);
                foreach (char c in Path.GetInvalidFileNameChars()) safeSongName = safeSongName.Replace(c, '_');
                safeSongName = safeSongName.Replace(' ', '_');
            }

            DateTimeOffset now = DateTimeOffset.Now;
            timestamp = now.ToUnixTimeSeconds();
            string stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            return Path.Combine(directory, $"{stamp}_{safeSongName}{extension}");
        }

        internal static long TimestampFromLogFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return -1;

            int end = fileName.IndexOf('_');
            if (end <= 0) end = fileName.IndexOf('.');
            if (end <= 0) return -1;

            string stamp = fileName.Substring(0, end);
            long value;
            if (long.TryParse(stamp, NumberStyles.None, CultureInfo.InvariantCulture, out value)) return value;
            if (stamp.Length != 15) return -1;

            DateTime localTime;
            if (!DateTime.TryParseExact(stamp, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out localTime)) return -1;

            try { return new DateTimeOffset(localTime).ToUnixTimeSeconds(); }
            catch (ArgumentOutOfRangeException) { return -1; }
        }
    }
}
