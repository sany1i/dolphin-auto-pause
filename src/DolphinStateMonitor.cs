using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace DolphinAutoPause
{
    public enum DolphinState
    {
        NotRunning,
        Idle,
        Connecting,
        Accelerating,
        Stopping
    }

    public class DolphinSnapshot
    {
        public DolphinState State { get; set; }
        public int ProcessId { get; set; }
        public string InstallDir { get; set; }
        public string ActiveGameId { get; set; }
        public DateTime? BoostStartedAt { get; set; }
        public DateTime? LastEventTime { get; set; }
        public IntPtr MainWindowHandle { get; set; }
        public string BlockingPopupTitle { get; set; }
        public bool IsRunning { get; set; }
        public DateTime? ProcessStartTime { get; set; }
        public string LogPath { get; set; }
        public bool LogAccessible { get; set; }
        public string LogError { get; set; }

        public DolphinSnapshot()
        {
            State = DolphinState.NotRunning;
            InstallDir = string.Empty;
            ActiveGameId = string.Empty;
            BlockingPopupTitle = string.Empty;
            LogPath = string.Empty;
            LogError = string.Empty;
        }

        public DolphinSnapshot Clone()
        {
            DolphinSnapshot copy = new DolphinSnapshot();
            copy.State = State;
            copy.ProcessId = ProcessId;
            copy.InstallDir = InstallDir;
            copy.ActiveGameId = ActiveGameId;
            copy.BoostStartedAt = BoostStartedAt;
            copy.LastEventTime = LastEventTime;
            copy.MainWindowHandle = MainWindowHandle;
            copy.BlockingPopupTitle = BlockingPopupTitle;
            copy.IsRunning = IsRunning;
            copy.ProcessStartTime = ProcessStartTime;
            copy.LogPath = LogPath;
            copy.LogAccessible = LogAccessible;
            copy.LogError = LogError;
            return copy;
        }

        public string GetStateDisplayText()
        {
            switch (State)
            {
                case DolphinState.NotRunning:
                    return "未运行";
                case DolphinState.Idle:
                    return "已暂停 / 待机";
                case DolphinState.Connecting:
                    return "连接加速中...";
                case DolphinState.Accelerating:
                    return "加速中 (计时中)";
                case DolphinState.Stopping:
                    return "正在停止...";
                default:
                    return "未知";
            }
        }
    }

    public class DolphinStateMonitor
    {
        private static readonly Regex TimestampRegex = new Regex(
            @"^\[(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3})\]",
            RegexOptions.Compiled);

        private static readonly Regex ProxyStartIdRegex = new Regex(
            @"proxy start,.*?\bid:(\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex GameIdRegex = new Regex(
            @"\bgameid:(\d+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly object _sync = new object();
        private string _configuredInstallDir;
        private string _cachedLogPath = string.Empty;
        private long _logOffset = 0;
        private DateTime _lastLogWriteUtc = DateTime.MinValue;
        private int _cachedDolphinPid = 0;
        private DateTime? _cachedDolphinStartTime = null;
        private string _cachedInstallDir = string.Empty;
        private DolphinState _parsedState = DolphinState.Idle;
        private string _parsedGameId = string.Empty;
        private DateTime? _parsedBoostStartedAt = null;
        private DateTime? _parsedLastEventTime = null;
        private DateTime? _lastAddRoutedTime = null;
        private DolphinSnapshot _lastSnapshot = new DolphinSnapshot();

        public DolphinStateMonitor(string configuredInstallDir)
        {
            _configuredInstallDir = configuredInstallDir ?? string.Empty;
        }

        public void SetConfiguredInstallDir(string dir)
        {
            lock (_sync)
            {
                _configuredInstallDir = dir ?? string.Empty;
            }
        }

        public DolphinSnapshot Refresh()
        {
            return Refresh(true);
        }

        public DolphinSnapshot Refresh(bool includeWindowScan)
        {
            lock (_sync)
            {
                DolphinSnapshot snap = new DolphinSnapshot();
                if (_cachedDolphinPid > 0 && Win32.IsProcessAlive(_cachedDolphinPid))
                {
                    snap.IsRunning = true;
                    snap.ProcessId = _cachedDolphinPid;
                    snap.ProcessStartTime = _cachedDolphinStartTime;
                    snap.InstallDir = _cachedInstallDir;
                }
                else
                {
                    _cachedDolphinPid = 0;
                    _cachedDolphinStartTime = null;
                    _cachedInstallDir = string.Empty;

                    Process proc = FindDolphinProcess();
                    if (proc != null)
                    {
                        try
                        {
                            snap.IsRunning = true;
                            snap.ProcessId = proc.Id;
                            try
                            {
                                snap.ProcessStartTime = proc.StartTime;
                            }
                            catch
                            {
                            }
                            string exePath = TryGetProcessPath(proc);
                            if (!string.IsNullOrEmpty(exePath))
                            {
                                snap.InstallDir = Path.GetDirectoryName(exePath);
                            }

                            _cachedDolphinPid = snap.ProcessId;
                            _cachedDolphinStartTime = snap.ProcessStartTime;
                            _cachedInstallDir = snap.InstallDir;
                        }
                        finally
                        {
                            proc.Dispose();
                        }
                    }
                }

                if (string.IsNullOrEmpty(snap.InstallDir))
                {
                    if (!string.IsNullOrEmpty(_configuredInstallDir) && Directory.Exists(_configuredInstallDir))
                    {
                        snap.InstallDir = _configuredInstallDir;
                    }
                    else if (Directory.Exists(@"D:\Dolphin"))
                    {
                        snap.InstallDir = @"D:\Dolphin";
                    }
                }

                if (!string.IsNullOrEmpty(snap.InstallDir))
                {
                    snap.LogPath = Path.Combine(snap.InstallDir, @"log\accelerator.log");
                    ReadLogIncremental(snap);
                }

                if (!snap.IsRunning)
                {
                    snap.State = DolphinState.NotRunning;
                    snap.ActiveGameId = string.Empty;
                    snap.BoostStartedAt = null;
                    snap.LastEventTime = _parsedLastEventTime;
                }
                else
                {
                    DolphinState state = _parsedState;
                    // Cross-check process start time: if DolphinQ was restarted after the last ADDROUTED event, treat as Idle.
                    if ((state == DolphinState.Accelerating || state == DolphinState.Connecting || state == DolphinState.Stopping)
                        && snap.ProcessStartTime.HasValue)
                    {
                        DateTime? refTime = _lastAddRoutedTime.HasValue ? _lastAddRoutedTime : _parsedLastEventTime;
                        if (refTime.HasValue && (snap.ProcessStartTime.Value - refTime.Value).TotalSeconds > 5.0)
                        {
                            state = DolphinState.Idle;
                            _parsedState = DolphinState.Idle;
                            _parsedGameId = string.Empty;
                            _parsedBoostStartedAt = null;
                        }
                    }

                    snap.State = state;
                    snap.ActiveGameId = (state == DolphinState.Idle) ? string.Empty : _parsedGameId;
                    snap.BoostStartedAt = (state == DolphinState.Accelerating) ? _parsedBoostStartedAt : null;
                    snap.LastEventTime = _parsedLastEventTime;

                    if (includeWindowScan)
                    {
                        DolphinWindowInfo winInfo = DolphinStopper.FindDolphinWindows(snap.ProcessId);
                        snap.MainWindowHandle = winInfo.MainHwnd;
                        snap.BlockingPopupTitle = winInfo.BlockingPopupTitle;
                    }
                }

                _lastSnapshot = snap.Clone();
                return snap;
            }
        }

        public DolphinSnapshot GetLastSnapshot()
        {
            lock (_sync)
            {
                return _lastSnapshot.Clone();
            }
        }

        public static string FindInstalledDolphinExe(string configuredDir)
        {
            Process proc = FindDolphinProcess();
            if (proc != null)
            {
                try
                {
                    string runningPath = TryGetProcessPath(proc);
                    if (!string.IsNullOrEmpty(runningPath) && File.Exists(runningPath))
                    {
                        return runningPath;
                    }
                }
                finally
                {
                    proc.Dispose();
                }
            }

            if (!string.IsNullOrEmpty(configuredDir))
            {
                string p = Path.Combine(configuredDir, "DolphinQ.exe");
                if (File.Exists(p))
                {
                    return p;
                }
            }

            string[] candidates = new string[]
            {
                @"D:\Dolphin\DolphinQ.exe",
                @"C:\Program Files (x86)\Dolphin\DolphinQ.exe",
                @"C:\Program Files\Dolphin\DolphinQ.exe"
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                {
                    return candidates[i];
                }
            }
            return string.Empty;
        }

        public static Process FindDolphinProcess()
        {
            Process[] list = Process.GetProcessesByName("DolphinQ");
            if (list == null || list.Length == 0)
            {
                return null;
            }

            Process selected = list[0];
            for (int i = 1; i < list.Length; i++)
            {
                // Prefer the process with a main window handle if multiple exist.
                if (selected.MainWindowHandle == IntPtr.Zero && list[i].MainWindowHandle != IntPtr.Zero)
                {
                    selected.Dispose();
                    selected = list[i];
                }
                else
                {
                    list[i].Dispose();
                }
            }
            return selected;
        }

        private static string TryGetProcessPath(Process proc)
        {
            try
            {
                return proc.MainModule != null ? proc.MainModule.FileName : string.Empty;
            }
            catch
            {
                try
                {
                    return Win32.QueryProcessImagePath(proc.Id);
                }
                catch
                {
                    return string.Empty;
                }
            }
        }

        private void ReadLogIncremental(DolphinSnapshot snap)
        {
            string logPath = snap.LogPath;
            if (string.IsNullOrEmpty(logPath))
            {
                snap.LogAccessible = false;
                snap.LogError = "未找到 accelerator.log";
                return;
            }

            FileInfo fi;
            try
            {
                fi = new FileInfo(logPath);
                if (!fi.Exists)
                {
                    snap.LogAccessible = false;
                    snap.LogError = "未找到 accelerator.log";
                    return;
                }
            }
            catch (Exception ex)
            {
                snap.LogAccessible = false;
                snap.LogError = ex.Message;
                return;
            }

            bool samePath = string.Equals(_cachedLogPath, logPath, StringComparison.OrdinalIgnoreCase);
            if (!samePath)
            {
                _cachedLogPath = logPath;
                _logOffset = 0;
                _lastLogWriteUtc = DateTime.MinValue;
                ResetParsedState();
            }
            else if (fi.Length == _logOffset && fi.LastWriteTimeUtc == _lastLogWriteUtc)
            {
                snap.LogAccessible = true;
                return;
            }

            try
            {
                using (FileStream fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    snap.LogAccessible = true;
                    long length = fs.Length;
                    if (length < _logOffset)
                    {
                        // Log truncated or rotated.
                        _logOffset = 0;
                        ResetParsedState();
                    }

                    if (length == _logOffset)
                    {
                        _lastLogWriteUtc = fi.LastWriteTimeUtc;
                        return;
                    }

                    fs.Seek(_logOffset, SeekOrigin.Begin);
                    int toRead = (int)Math.Min(length - _logOffset, 4 * 1024 * 1024);
                    byte[] buffer = new byte[toRead];
                    int totalRead = 0;
                    while (totalRead < toRead)
                    {
                        int n = fs.Read(buffer, totalRead, toRead - totalRead);
                        if (n <= 0)
                        {
                            break;
                        }
                        totalRead += n;
                    }

                    // Advance only through complete lines so partial writes are retried next tick.
                    int lastNewline = -1;
                    for (int i = totalRead - 1; i >= 0; i--)
                    {
                        if (buffer[i] == (byte)'\n')
                        {
                            lastNewline = i;
                            break;
                        }
                    }

                    if (lastNewline < 0)
                    {
                        return;
                    }

                    string text = Encoding.UTF8.GetString(buffer, 0, lastNewline + 1);
                    _logOffset += lastNewline + 1;
                    _lastLogWriteUtc = fi.LastWriteTimeUtc;

                    string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        ApplyLogLine(lines[i], ref _parsedState, ref _parsedGameId, ref _parsedBoostStartedAt, ref _parsedLastEventTime, ref _lastAddRoutedTime);
                    }
                }
            }
            catch (Exception ex)
            {
                snap.LogAccessible = false;
                snap.LogError = ex.Message;
            }
        }

        private void ResetParsedState()
        {
            _parsedState = DolphinState.Idle;
            _parsedGameId = string.Empty;
            _parsedBoostStartedAt = null;
            _parsedLastEventTime = null;
            _lastAddRoutedTime = null;
        }

        public static DolphinSnapshot ParseLogLinesForTest(IEnumerable<string> lines)
        {
            DolphinState state = DolphinState.Idle;
            string gameId = string.Empty;
            DateTime? boostStart = null;
            DateTime? lastEvent = null;
            DateTime? lastAddRouted = null;

            if (lines != null)
            {
                foreach (string line in lines)
                {
                    if (!string.IsNullOrEmpty(line))
                    {
                        ApplyLogLine(line, ref state, ref gameId, ref boostStart, ref lastEvent, ref lastAddRouted);
                    }
                }
            }

            DolphinSnapshot snap = new DolphinSnapshot();
            snap.IsRunning = true;
            snap.State = state;
            snap.ActiveGameId = gameId;
            snap.BoostStartedAt = boostStart;
            snap.LastEventTime = lastEvent;
            snap.LogAccessible = true;
            return snap;
        }

        private static void ApplyLogLine(
            string line,
            ref DolphinState state,
            ref string gameId,
            ref DateTime? boostStartedAt,
            ref DateTime? lastEventTime,
            ref DateTime? lastAddRoutedTime)
        {
            DateTime ts = DateTime.MinValue;
            bool hasTs = TryParseTimestamp(line, out ts);

            // Capture game ID whenever proxy start or gameid appears.
            Match pm = ProxyStartIdRegex.Match(line);
            if (pm.Success)
            {
                gameId = pm.Groups[1].Value;
            }
            else if (string.IsNullOrEmpty(gameId))
            {
                Match gm = GameIdRegex.Match(line);
                if (gm.Success)
                {
                    gameId = gm.Groups[1].Value;
                }
            }

            if (line.IndexOf("execute accelerate mode", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                state = DolphinState.Connecting;
                if (hasTs)
                {
                    lastEventTime = ts;
                }
                return;
            }

            if (line.IndexOf("event ADDROUTED", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                state = DolphinState.Accelerating;
                if (hasTs)
                {
                    boostStartedAt = ts;
                    lastAddRoutedTime = ts;
                    lastEventTime = ts;
                }
                return;
            }

            if (line.IndexOf("receive user stop action", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("event DISCONNECTING", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (state == DolphinState.Accelerating || state == DolphinState.Connecting)
                {
                    state = DolphinState.Stopping;
                }
                if (hasTs)
                {
                    lastEventTime = ts;
                }
                return;
            }

            if (line.IndexOf("event ACTIVEDISCONNECTED", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("event PASSIVEDISCONNECTED", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("event DISCONNECTED", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("ilde 0", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                state = DolphinState.Idle;
                gameId = string.Empty;
                boostStartedAt = null;
                if (hasTs)
                {
                    lastEventTime = ts;
                }
            }
        }

        private static bool TryParseTimestamp(string line, out DateTime result)
        {
            result = DateTime.MinValue;
            Match m = TimestampRegex.Match(line);
            if (!m.Success)
            {
                return false;
            }
            return DateTime.TryParseExact(
                m.Groups[1].Value,
                "yyyy-MM-dd HH:mm:ss.fff",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out result);
        }
    }
}
