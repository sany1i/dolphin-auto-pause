using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace DolphinAutoPause
{
    public enum EngineState
    {
        Disabled,
        DolphinNotRunning,
        Idle,
        WaitingForGame,
        InGame,
        Countdown,
        Stopping,
        BlockedOrError
    }

    public class EngineStatusSnapshot
    {
        public EngineState State { get; set; }
        public DolphinSnapshot Dolphin { get; set; }
        public List<string> RunningGameNames { get; set; }
        public string LastGameDisplayName { get; set; }
        public int CountdownRemaining { get; set; }
        public int CountdownTotal { get; set; }
        public int WaitingSeconds { get; set; }
        public string LastMessage { get; set; }
        public string TriggerReason { get; set; }

        public EngineStatusSnapshot()
        {
            State = EngineState.Idle;
            Dolphin = new DolphinSnapshot();
            RunningGameNames = new List<string>();
            LastGameDisplayName = string.Empty;
            LastMessage = string.Empty;
            TriggerReason = string.Empty;
        }
    }

    public class AutoPauseEngine
    {
        private const int MaxRetries = 2;
        private const int RetryCooldownSeconds = 60;

        private readonly AppConfig _config;
        private readonly DolphinStateMonitor _monitor;
        private readonly bool _launchedWithDolphin;
        private EngineState _state = EngineState.Idle;
        private DolphinSnapshot _lastDolphin = new DolphinSnapshot();
        private List<string> _runningGames = new List<string>();
        private string _lastGameDisplayName = string.Empty;
        private int _countdownRemaining = 0;
        private int _countdownTotal = 0;
        private int _waitingSeconds = 0;
        private int _retryCount = 0;
        private int _retryCooldownRemaining = 0;
        private bool _suppressedForSession = false;
        private bool _stopInProgress = false;
        private bool _sawInGameThisSession = false;
        private bool _sawDolphinRunning = false;
        private int _dolphinGoneSeconds = 0;
        private bool _autoExitTriggered = false;
        private int _trackedGamePid = 0;
        private WatchedGameItem _trackedGameItem = null;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _lastTickMs = 0;
        private string _triggerReason = string.Empty;
        private string _lastMessage = "就绪";

        public event Action<EngineStatusSnapshot> StatusChanged;
        public event Action<string, string, bool> NotifyRequested;
        public event Action AutoExitRequested;

        public bool StopInProgress
        {
            get { return _stopInProgress; }
        }

        public AutoPauseEngine(AppConfig config, DolphinStateMonitor monitor)
            : this(config, monitor, false)
        {
        }

        public AutoPauseEngine(AppConfig config, DolphinStateMonitor monitor, bool launchedWithDolphin)
        {
            _config = config;
            _monitor = monitor;
            _launchedWithDolphin = launchedWithDolphin;
        }

        public EngineStatusSnapshot GetSnapshot()
        {
            EngineStatusSnapshot snap = new EngineStatusSnapshot();
            snap.State = _state;
            snap.Dolphin = _lastDolphin.Clone();
            snap.RunningGameNames = new List<string>(_runningGames);
            snap.LastGameDisplayName = _lastGameDisplayName;
            snap.CountdownRemaining = _countdownRemaining;
            snap.CountdownTotal = _countdownTotal;
            snap.WaitingSeconds = _waitingSeconds;
            snap.LastMessage = _lastMessage;
            snap.TriggerReason = _triggerReason;
            return snap;
        }

        public void Tick()
        {
            Tick(false);
        }

        public void Tick(bool uiVisible)
        {
            long nowMs = _clock.ElapsedMilliseconds;
            int deltaSeconds = 1;
            if (_lastTickMs > 0)
            {
                long elapsedMs = nowMs - _lastTickMs;
                deltaSeconds = (int)Math.Max(1, Math.Min(60, Math.Round(elapsedMs / 1000.0)));
            }
            _lastTickMs = nowMs;

            // Avoid EnumWindows on background ticks; DolphinStopper scans windows only when actually stopping.
            DolphinSnapshot dolphin = _monitor.Refresh(false);
            List<WatchedGameItem> running = new List<WatchedGameItem>();

            if (!dolphin.IsRunning || dolphin.State == DolphinState.NotRunning)
            {
                _trackedGamePid = 0;
                _trackedGameItem = null;
            }
            else if ((dolphin.State == DolphinState.Idle || dolphin.State == DolphinState.Stopping || !_config.AutoPauseEnabled) && !uiVisible)
            {
                // Skip process enumeration completely when Dolphin is idle or auto-pause is disabled.
                _trackedGamePid = 0;
                _trackedGameItem = null;
            }
            else if (_state == EngineState.InGame && _trackedGamePid > 0 && _trackedGameItem != null && !uiVisible && Win32.IsProcessAlive(_trackedGamePid))
            {
                // Single-PID fast path: 1 OpenProcess/GetExitCodeProcess call, zero snapshot allocations.
                running.Add(_trackedGameItem);
            }
            else
            {
                List<RunningGameMatch> matches = GameScanner.FindRunningWatchedGames(_config);
                if (matches.Count > 0)
                {
                    _trackedGamePid = matches[0].Pid;
                    _trackedGameItem = matches[0].Item;
                    for (int i = 0; i < matches.Count; i++)
                    {
                        running.Add(matches[i].Item);
                    }
                }
                else
                {
                    _trackedGamePid = 0;
                    _trackedGameItem = null;
                }
            }

            bool shouldTriggerStop = StepStateMachine(dolphin, running, true, deltaSeconds);
            RaiseStatusChanged();

            if (shouldTriggerStop)
            {
                StartStopAsync(_triggerReason, _lastGameDisplayName, dolphin.ActiveGameId, false);
            }
        }

        public int GetRecommendedPollIntervalMs(bool uiVisible)
        {
            int baseSec = Math.Max(5, Math.Min(60, _config.PollIntervalSeconds));
            switch (_state)
            {
                case EngineState.Countdown:
                case EngineState.Stopping:
                    return 1000;
                case EngineState.DolphinNotRunning:
                    if (_sawDolphinRunning || _launchedWithDolphin)
                    {
                        return 2000;
                    }
                    return uiVisible ? 3000 : Math.Max(15, baseSec) * 1000;
                case EngineState.Idle:
                case EngineState.Disabled:
                    return uiVisible ? 3000 : Math.Max(15, baseSec) * 1000;
                case EngineState.InGame:
                case EngineState.WaitingForGame:
                    return uiVisible ? 3000 : baseSec * 1000;
                case EngineState.BlockedOrError:
                default:
                    return uiVisible ? 3000 : Math.Max(10, baseSec) * 1000;
            }
        }

        // Pure state-machine transition method for deterministic unit/self testing.
        public bool StepStateMachine(DolphinSnapshot dolphin, List<WatchedGameItem> runningGames, bool realTime)
        {
            return StepStateMachine(dolphin, runningGames, realTime, 1);
        }

        public bool StepStateMachine(DolphinSnapshot dolphin, List<WatchedGameItem> runningGames, bool realTime, int deltaSeconds)
        {
            if (deltaSeconds < 1)
            {
                deltaSeconds = 1;
            }
            _lastDolphin = dolphin ?? new DolphinSnapshot();
            _runningGames = new List<string>();
            if (runningGames != null)
            {
                for (int i = 0; i < runningGames.Count; i++)
                {
                    string label = string.IsNullOrEmpty(runningGames[i].DisplayName)
                        ? runningGames[i].ProcessName
                        : runningGames[i].DisplayName;
                    _runningGames.Add(label);
                }
            }

            if (_stopInProgress)
            {
                _state = EngineState.Stopping;
                return false;
            }

            if (_lastDolphin.IsRunning && _lastDolphin.State != DolphinState.NotRunning)
            {
                _sawDolphinRunning = true;
                _dolphinGoneSeconds = 0;
            }
            else
            {
                ResetSessionFlags();
                _state = EngineState.DolphinNotRunning;
                if (_config.ExitWithDolphin && !_autoExitTriggered)
                {
                    if (_sawDolphinRunning)
                    {
                        _dolphinGoneSeconds += deltaSeconds;
                        int remaining = _config.ExitDelaySeconds - _dolphinGoneSeconds;
                        if (remaining <= 0)
                        {
                            _autoExitTriggered = true;
                            _lastMessage = "海豚加速器已关闭，正在自动退出...";
                            RaiseAutoExitRequested();
                        }
                        else
                        {
                            _lastMessage = string.Format("海豚已关闭，{0}s 后自动退出...", remaining);
                        }
                        return false;
                    }
                    else if (_launchedWithDolphin)
                    {
                        _dolphinGoneSeconds += deltaSeconds;
                        if (_dolphinGoneSeconds >= 25)
                        {
                            _autoExitTriggered = true;
                            _lastMessage = "未检测到海豚加速器启动，正在自动退出...";
                            RaiseAutoExitRequested();
                        }
                        else
                        {
                            _lastMessage = "正在等待海豚加速器启动...";
                        }
                        return false;
                    }
                }
                _lastMessage = _config.AutoPauseEnabled ? "海豚加速器未运行" : "自动暂停已关闭";
                return false;
            }

            if (!_config.AutoPauseEnabled)
            {
                ResetSessionFlags();
                _state = EngineState.Disabled;
                _lastMessage = "自动暂停已关闭";
                return false;
            }

            if (_lastDolphin.State == DolphinState.Idle || _lastDolphin.State == DolphinState.Stopping)
            {
                ResetSessionFlags();
                _state = EngineState.Idle;
                _lastMessage = _lastDolphin.State == DolphinState.Stopping ? "海豚加速器正在停止..." : "已暂停 / 待机";
                return false;
            }

            // Dolphin is Accelerating or Connecting.
            bool hasGame = _runningGames.Count > 0;
            if (hasGame)
            {
                if (_state == EngineState.Countdown && realTime)
                {
                    Logger.Info("检测到游戏重新运行，已取消自动暂停倒计时");
                }
                _state = EngineState.InGame;
                _sawInGameThisSession = true;
                _lastGameDisplayName = _runningGames[0];
                _countdownRemaining = 0;
                _countdownTotal = 0;
                _waitingSeconds = 0;
                _suppressedForSession = false;
                _retryCount = 0;
                _retryCooldownRemaining = 0;
                _triggerReason = string.Empty;
                _lastMessage = string.Format("正在游戏中: {0}", string.Join(", ", _runningGames.ToArray()));
                return false;
            }

            if (_suppressedForSession)
            {
                _state = EngineState.BlockedOrError;
                return false;
            }

            if (_retryCooldownRemaining > 0)
            {
                _retryCooldownRemaining = Math.Max(0, _retryCooldownRemaining - deltaSeconds);
                _state = EngineState.BlockedOrError;
                _lastMessage = string.Format("暂停重试冷却中 ({0}s)...", _retryCooldownRemaining);
                if (_retryCooldownRemaining == 0 && _retryCount < MaxRetries)
                {
                    _state = EngineState.Stopping;
                    return true;
                }
                return false;
            }

            if (_state == EngineState.InGame || (_sawInGameThisSession && _state == EngineState.WaitingForGame))
            {
                _state = EngineState.Countdown;
                _countdownTotal = _config.GracePeriodSeconds;
                _countdownRemaining = _config.GracePeriodSeconds;
                _triggerReason = "游戏已退出";
                _lastMessage = string.Format("检测到「{0}」已退出，{1}s 后自动暂停", _lastGameDisplayName, _countdownRemaining);
                if (realTime)
                {
                    Logger.Info(_lastMessage);
                    RaiseNotify("海豚自动暂停", _lastMessage, false);
                }
                return false;
            }

            if (_state == EngineState.Countdown)
            {
                _countdownRemaining -= deltaSeconds;
                if (_countdownRemaining <= 0)
                {
                    _countdownRemaining = 0;
                    _state = EngineState.Stopping;
                    _lastMessage = "正在自动停止海豚加速...";
                    return true;
                }
                _lastMessage = string.Format("将于 {0}s 后自动暂停 ({1})", _countdownRemaining, _triggerReason);
                return false;
            }

            // Waiting for game launch.
            _state = EngineState.WaitingForGame;
            _waitingSeconds += deltaSeconds;
            if (_config.IdleFailsafeEnabled && _waitingSeconds >= _config.IdleFailsafeMinutes * 60)
            {
                _state = EngineState.Countdown;
                _countdownTotal = _config.GracePeriodSeconds;
                _countdownRemaining = _config.GracePeriodSeconds;
                _triggerReason = "未启动游戏超时兜底";
                _lastMessage = string.Format("加速已空跑 {0} 分钟，{1}s 后自动暂停", _config.IdleFailsafeMinutes, _countdownRemaining);
                if (realTime)
                {
                    Logger.Info(_lastMessage);
                    RaiseNotify("海豚自动暂停", _lastMessage, false);
                }
                return false;
            }

            _lastMessage = string.Format("加速中，等待游戏启动... (已等待 {0})", FormatDuration(_waitingSeconds));
            return false;
        }

        public void CancelCountdown()
        {
            if (_state == EngineState.Countdown)
            {
                _suppressedForSession = true;
                _countdownRemaining = 0;
                _countdownTotal = 0;
                _state = EngineState.BlockedOrError;
                _lastMessage = "已取消本次自动暂停 (下次重新加速恢复)";
                Logger.Info(_lastMessage);
                RaiseStatusChanged();
            }
        }

        public void TriggerManualStop()
        {
            if (_stopInProgress)
            {
                return;
            }
            DolphinSnapshot snap = _monitor.Refresh();
            if (!snap.IsRunning || snap.State == DolphinState.Idle)
            {
                _lastMessage = snap.IsRunning ? "海豚加速器当前未在加速" : "海豚加速器未运行";
                RaiseStatusChanged();
                return;
            }
            string gameName = string.IsNullOrEmpty(_lastGameDisplayName) ? "手动触发" : _lastGameDisplayName;
            StartStopAsync("手动点击立即暂停", gameName, snap.ActiveGameId, true);
        }

        public void ForceRescan()
        {
            int added;
            bool modified = GameScanner.EnrichAndMergeGames(_config, out added);
            if (modified)
            {
                _config.Save();
            }
            Logger.Info(string.Format("已重新扫描游戏库，新增 {0} 项 (当前共 {1} 项)", added, _config.WatchedGames.Count));
            _lastMessage = string.Format("扫描完成，新增 {0} 项", added);
            RaiseStatusChanged();
        }

        private void StartStopAsync(string reason, string gameName, string dolphinGameId, bool isManual)
        {
            if (_stopInProgress)
            {
                return;
            }
            _stopInProgress = true;
            _state = EngineState.Stopping;
            string stopMode = _config.StopMode;
            int waitIdleSec = isManual ? 0 : _config.ClickWaitIdleSeconds;
            if (string.Equals(stopMode, AppConfig.StopModeSilentExit, StringComparison.OrdinalIgnoreCase))
            {
                _lastMessage = isManual ? "正在手动无感退出海豚..." : "正在无感退出海豚以暂停加速...";
            }
            else
            {
                _lastMessage = isManual ? "正在手动暂停海豚加速..." : "正在自动暂停海豚加速...";
            }
            RaiseStatusChanged();

            bool restoreWindow = _config.RestoreWindowStateAfterStop;
            ThreadPool.QueueUserWorkItem(delegate(object unused)
            {
                StopResult result;
                try
                {
                    result = DolphinStopper.StopAcceleration(_monitor, restoreWindow, stopMode, waitIdleSec);
                }
                catch (Exception ex)
                {
                    result = new StopResult(false, StopStatus.Error, ex.Message);
                }

                OnStopCompleted(result, reason, gameName, dolphinGameId, isManual);
            });
        }

        private void OnStopCompleted(StopResult result, string reason, string gameName, string dolphinGameId, bool isManual)
        {
            _stopInProgress = false;

            PauseHistoryEntry entry = new PauseHistoryEntry();
            entry.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            entry.GameName = string.IsNullOrEmpty(gameName) ? "-" : gameName;
            entry.DolphinGameId = string.IsNullOrEmpty(dolphinGameId) ? "-" : dolphinGameId;
            entry.TriggerReason = reason;
            entry.Success = result.Success;
            entry.Message = result.Message;

            if (result.Success)
            {
                if (!isManual && result.Status == StopStatus.Success)
                {
                    _config.TotalAutoPauseCount++;
                }
                _config.AddHistory(entry);
                _config.Save();
                ResetSessionFlags();
                _state = EngineState.Idle;
                _lastMessage = string.IsNullOrEmpty(result.Message) ? "已成功暂停加速" : result.Message;
                Logger.Info(string.Format("停止加速成功 ({0}): {1}", reason, result.Message));
                RaiseNotify("海豚已自动暂停", string.Format("{0}：{1}", reason, result.Message), false);
            }
            else
            {
                _config.AddHistory(entry);
                _config.Save();
                Logger.Warn(string.Format("停止加速未成功 ({0}): [{1}] {2}", reason, result.Status, result.Message));

                if (isManual)
                {
                    _lastMessage = "手动暂停失败: " + result.Message;
                    RaiseNotify("暂停未成功", result.Message, true);
                }
                else
                {
                    _retryCount++;
                    if (_retryCount < MaxRetries && result.Status != StopStatus.BlockedByPopup && result.Status != StopStatus.DesktopLocked)
                    {
                        _retryCooldownRemaining = RetryCooldownSeconds;
                        _state = EngineState.BlockedOrError;
                        _lastMessage = string.Format("暂停失败，{0}s 后重试 ({1}/{2}): {3}", RetryCooldownSeconds, _retryCount, MaxRetries, result.Message);
                    }
                    else
                    {
                        _suppressedForSession = true;
                        _state = EngineState.BlockedOrError;
                        _lastMessage = "自动暂停受阻: " + result.Message;
                        RaiseNotify("自动暂停失败", result.Message, true);
                    }
                }
            }

            RaiseStatusChanged();
        }

        private void ResetSessionFlags()
        {
            _countdownRemaining = 0;
            _countdownTotal = 0;
            _waitingSeconds = 0;
            _retryCount = 0;
            _retryCooldownRemaining = 0;
            _suppressedForSession = false;
            _sawInGameThisSession = false;
            _trackedGamePid = 0;
            _trackedGameItem = null;
            _triggerReason = string.Empty;
        }

        private void RaiseStatusChanged()
        {
            Action<EngineStatusSnapshot> handler = StatusChanged;
            if (handler != null)
            {
                try
                {
                    handler(GetSnapshot());
                }
                catch
                {
                }
            }
        }

        private void RaiseNotify(string title, string body, bool isWarning)
        {
            Action<string, string, bool> handler = NotifyRequested;
            if (handler != null)
            {
                try
                {
                    handler(title, body, isWarning);
                }
                catch
                {
                }
            }
        }

        private void RaiseAutoExitRequested()
        {
            Action handler = AutoExitRequested;
            if (handler != null)
            {
                try
                {
                    handler();
                }
                catch
                {
                }
            }
        }

        private static string FormatDuration(int seconds)
        {
            if (seconds < 60)
            {
                return string.Format("{0}s", seconds);
            }
            int m = seconds / 60;
            int s = seconds % 60;
            return string.Format("{0}m{1:00}s", m, s);
        }
    }
}
