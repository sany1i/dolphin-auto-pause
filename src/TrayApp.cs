using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DolphinAutoPause
{
    public class TrayApp : ApplicationContext
    {
        public static readonly uint WM_SHOWME = Win32.RegisterWindowMessage("DolphinAutoPause_ShowMainWindow");
        private static TrayApp _instance;

        private readonly AppConfig _config;
        private readonly DolphinStateMonitor _monitor;
        private readonly AutoPauseEngine _engine;
        private readonly Control _uiInvoker;
        private readonly MessageWindow _msgWindow;
        private readonly NotifyIcon _notifyIcon;
        private readonly System.Windows.Forms.Timer _tickTimer;

        private MainForm _mainForm;
        private System.Windows.Forms.Timer _trimTimer;
        private ToolStripMenuItem _miStatus;
        private ToolStripMenuItem _miCancelCountdown;
        private ToolStripMenuItem _miToggleAuto;
        private ToolStripMenuItem _miModeSilentExit;
        private ToolStripMenuItem _miModeKeepClick;
        private ToolStripMenuItem _miExitWithDolphin;
        private ToolStripMenuItem _miAutoStart;
        private EngineState _lastIconState = (EngineState)(-1);
        private Icon _currentDynamicIcon;
        private bool _exiting = false;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private class MessageWindow : NativeWindow
        {
            private readonly Action _onShow;

            public MessageWindow(Action onShow)
            {
                _onShow = onShow;
                CreateParams cp = new CreateParams();
                cp.Caption = "DolphinAutoPauseMsgWnd";
                CreateHandle(cp);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_SHOWME && _onShow != null)
                {
                    _onShow();
                    return;
                }
                base.WndProc(ref m);
            }
        }

        public TrayApp(AppConfig config, DolphinStateMonitor monitor, AutoPauseEngine engine, bool startMinimized)
        {
            _instance = this;
            _config = config;
            _monitor = monitor;
            _engine = engine;

            // Lightweight UI-thread dispatcher so MainForm can stay null in tray mode.
            _uiInvoker = new Control();
            IntPtr invokerHandle = _uiInvoker.Handle;
            if (invokerHandle == IntPtr.Zero)
            {
                // Keep reference alive; handle is now created on UI thread.
            }

            _msgWindow = new MessageWindow(delegate()
            {
                OpenMainForm();
            });

            ContextMenuStrip menu = BuildTrayMenu();
            _notifyIcon = new NotifyIcon();
            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.Text = "海豚加速器自动暂停守护";
            _notifyIcon.Icon = CreateStateIcon(Color.FromArgb(78, 214, 255));
            _currentDynamicIcon = _notifyIcon.Icon;
            _notifyIcon.Visible = true;
            _notifyIcon.DoubleClick += delegate(object s, EventArgs e)
            {
                OpenMainForm();
            };

            _engine.StatusChanged += OnStatusChanged;
            _engine.NotifyRequested += OnNotifyRequested;
            _engine.AutoExitRequested += OnAutoExitRequested;

            _tickTimer = new System.Windows.Forms.Timer();
            _tickTimer.Interval = 2000;
            _tickTimer.Tick += delegate(object s, EventArgs e)
            {
                bool uiVisible = IsMainFormVisible();
                _engine.Tick(uiVisible);
                UpdateTimerInterval(uiVisible);
            };
            _tickTimer.Start();

            // Run initial tick immediately.
            _engine.Tick(!startMinimized);
            UpdateTimerInterval(!startMinimized);

            if (!startMinimized)
            {
                OpenMainForm();
            }
            else
            {
                Logger.Info("已按 --minimized 模式启动至系统托盘 (延迟创建 UI，低占用模式)");
                ScheduleOneShotTrim(1500);
            }
        }

        public static void ShowGlobalTip(string title, string body)
        {
            if (_instance != null && _instance._notifyIcon != null)
            {
                _instance._notifyIcon.ShowBalloonTip(3500, title, body, ToolTipIcon.Info);
            }
        }

        private bool IsMainFormVisible()
        {
            return _mainForm != null && !_mainForm.IsDisposed && _mainForm.Visible;
        }

        private void OpenMainForm()
        {
            if (_exiting)
            {
                return;
            }
            if (_mainForm == null || _mainForm.IsDisposed)
            {
                _mainForm = new MainForm(_config, _monitor, _engine);
                _mainForm.FormClosed += delegate(object s, FormClosedEventArgs e)
                {
                    _mainForm = null;
                    if (!_exiting)
                    {
                        UpdateTimerInterval(false);
                        ScheduleOneShotTrim(800);
                    }
                };
            }
            _mainForm.ShowAndFocus();
            _engine.Tick(true);
            UpdateTimerInterval(true);
        }

        private void UpdateTimerInterval(bool uiVisible)
        {
            if (_exiting || _tickTimer == null)
            {
                return;
            }
            int nextMs = _engine.GetRecommendedPollIntervalMs(uiVisible);
            if (_tickTimer.Interval != nextMs)
            {
                _tickTimer.Interval = nextMs;
            }
        }

        private void ScheduleOneShotTrim(int delayMs)
        {
            if (_trimTimer != null)
            {
                _trimTimer.Stop();
                _trimTimer.Dispose();
                _trimTimer = null;
            }
            _trimTimer = new System.Windows.Forms.Timer();
            _trimTimer.Interval = Math.Max(200, delayMs);
            _trimTimer.Tick += delegate(object s, EventArgs e)
            {
                _trimTimer.Stop();
                _trimTimer.Dispose();
                _trimTimer = null;
                if (!IsMainFormVisible() && !_exiting)
                {
                    Win32.TrimWorkingSet();
                }
            };
            _trimTimer.Start();
        }

        private ContextMenuStrip BuildTrayMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new DarkMenuRenderer();
            menu.BackColor = UiTheme.BgCard;
            menu.ForeColor = UiTheme.TextPrimary;
            menu.ShowImageMargin = true;
            menu.ShowCheckMargin = true;

            _miStatus = new ToolStripMenuItem("状态: 初始化中...");
            _miStatus.Enabled = false;

            ToolStripMenuItem miOpen = new ToolStripMenuItem("打开控制面板");
            miOpen.Font = new Font(miOpen.Font, FontStyle.Bold);
            miOpen.Click += delegate(object s, EventArgs e) { OpenMainForm(); };

            ToolStripMenuItem miManualStop = new ToolStripMenuItem("立即暂停海豚加速");
            miManualStop.Click += delegate(object s, EventArgs e) { _engine.TriggerManualStop(); };

            _miCancelCountdown = new ToolStripMenuItem("取消本次倒计时");
            _miCancelCountdown.Visible = false;
            _miCancelCountdown.Click += delegate(object s, EventArgs e) { _engine.CancelCountdown(); };

            _miToggleAuto = new ToolStripMenuItem("启用自动暂停");
            _miToggleAuto.CheckOnClick = false;
            _miToggleAuto.Checked = _config.AutoPauseEnabled;
            _miToggleAuto.Click += delegate(object s, EventArgs e)
            {
                _config.AutoPauseEnabled = !_config.AutoPauseEnabled;
                _config.Save();
                _miToggleAuto.Checked = _config.AutoPauseEnabled;
                Logger.Info(_config.AutoPauseEnabled ? "托盘开启自动暂停" : "托盘关闭自动暂停");
                _engine.Tick(IsMainFormVisible());
                UpdateTimerInterval(IsMainFormVisible());
            };

            ToolStripMenuItem miStopMode = new ToolStripMenuItem("暂停方式");

            _miModeSilentExit = new ToolStripMenuItem("直接关闭海豚 (不抢鼠标，推荐)");
            _miModeSilentExit.CheckOnClick = false;
            _miModeSilentExit.Checked = !string.Equals(_config.StopMode, AppConfig.StopModeKeepWindowClick, StringComparison.OrdinalIgnoreCase);
            _miModeSilentExit.Click += delegate(object s, EventArgs e)
            {
                _config.StopMode = AppConfig.StopModeSilentExit;
                _config.Save();
                _miModeSilentExit.Checked = true;
                _miModeKeepClick.Checked = false;
                Logger.Info("托盘切换暂停方式: 直接关闭海豚");
                _engine.Tick(IsMainFormVisible());
                UpdateTimerInterval(IsMainFormVisible());
            };

            _miModeKeepClick = new ToolStripMenuItem("仅停止加速 (保留海豚)");
            _miModeKeepClick.CheckOnClick = false;
            _miModeKeepClick.Checked = string.Equals(_config.StopMode, AppConfig.StopModeKeepWindowClick, StringComparison.OrdinalIgnoreCase);
            _miModeKeepClick.Click += delegate(object s, EventArgs e)
            {
                _config.StopMode = AppConfig.StopModeKeepWindowClick;
                _config.Save();
                _miModeSilentExit.Checked = false;
                _miModeKeepClick.Checked = true;
                Logger.Info("托盘切换暂停方式: 仅停止加速");
                _engine.Tick(IsMainFormVisible());
                UpdateTimerInterval(IsMainFormVisible());
            };

            miStopMode.DropDownItems.Add(_miModeSilentExit);
            miStopMode.DropDownItems.Add(_miModeKeepClick);

            _miExitWithDolphin = new ToolStripMenuItem("随海豚关闭自动退出");
            _miExitWithDolphin.CheckOnClick = false;
            _miExitWithDolphin.Checked = _config.ExitWithDolphin;
            _miExitWithDolphin.Click += delegate(object s, EventArgs e)
            {
                _config.ExitWithDolphin = !_config.ExitWithDolphin;
                _config.Save();
                _miExitWithDolphin.Checked = _config.ExitWithDolphin;
                Logger.Info(_config.ExitWithDolphin ? "托盘开启随海豚关闭自动退出" : "托盘关闭随海豚关闭自动退出");
                _engine.Tick(IsMainFormVisible());
                UpdateTimerInterval(IsMainFormVisible());
            };

            _miAutoStart = new ToolStripMenuItem("开机自启动");
            _miAutoStart.CheckOnClick = false;
            _miAutoStart.Checked = AutoStartManager.IsEnabled();
            _miAutoStart.Click += delegate(object s, EventArgs e)
            {
                bool target = !_miAutoStart.Checked;
                string err;
                if (AutoStartManager.SetEnabled(target, Application.ExecutablePath, out err))
                {
                    _miAutoStart.Checked = target;
                    Logger.Info(target ? "托盘开启开机自启动" : "托盘关闭开机自启动");
                }
                else
                {
                    OnNotifyRequested("开机自启动设置失败", err, true);
                }
            };

            ToolStripMenuItem miExit = new ToolStripMenuItem("退出");
            miExit.Click += delegate(object s, EventArgs e) { ExitApplication(); };

            menu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                bool isKeep = string.Equals(_config.StopMode, AppConfig.StopModeKeepWindowClick, StringComparison.OrdinalIgnoreCase);
                _miToggleAuto.Checked = _config.AutoPauseEnabled;
                _miModeSilentExit.Checked = !isKeep;
                _miModeKeepClick.Checked = isKeep;
                _miExitWithDolphin.Checked = _config.ExitWithDolphin;
                _miAutoStart.Checked = AutoStartManager.IsEnabled();
            };

            menu.Items.Add(_miStatus);
            menu.Items.Add(miOpen);
            menu.Items.Add(miManualStop);
            menu.Items.Add(_miCancelCountdown);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_miToggleAuto);
            menu.Items.Add(miStopMode);
            menu.Items.Add(_miExitWithDolphin);
            menu.Items.Add(_miAutoStart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miExit);
            return menu;
        }

        private void OnStatusChanged(EngineStatusSnapshot snap)
        {
            if (_exiting || _uiInvoker.IsDisposed)
            {
                return;
            }
            if (_uiInvoker.InvokeRequired)
            {
                try
                {
                    _uiInvoker.BeginInvoke(new Action(delegate()
                    {
                        ApplyTrayStatus(snap);
                        UpdateTimerInterval(IsMainFormVisible());
                    }));
                }
                catch
                {
                }
                return;
            }
            ApplyTrayStatus(snap);
            UpdateTimerInterval(IsMainFormVisible());
        }

        private void ApplyTrayStatus(EngineStatusSnapshot snap)
        {
            if (snap == null || _exiting)
            {
                return;
            }

            string tip = string.Format("海豚自动暂停 - {0}", snap.LastMessage);
            if (tip.Length > 63)
            {
                tip = tip.Substring(0, 63);
            }
            _notifyIcon.Text = tip;
            _miStatus.Text = string.Format("海豚: {0}", snap.Dolphin.GetStateDisplayText());
            _miCancelCountdown.Visible = snap.State == EngineState.Countdown;

            if (snap.State != _lastIconState)
            {
                _lastIconState = snap.State;
                Color dotColor = Color.FromArgb(140, 150, 170);
                switch (snap.State)
                {
                    case EngineState.Idle:
                        dotColor = Color.FromArgb(78, 214, 255);
                        break;
                    case EngineState.WaitingForGame:
                        dotColor = Color.FromArgb(90, 210, 180);
                        break;
                    case EngineState.InGame:
                        dotColor = Color.FromArgb(77, 232, 138);
                        break;
                    case EngineState.Countdown:
                        dotColor = Color.FromArgb(255, 190, 70);
                        break;
                    case EngineState.Stopping:
                    case EngineState.BlockedOrError:
                        dotColor = Color.FromArgb(255, 106, 85);
                        break;
                }

                Icon oldIcon = _currentDynamicIcon;
                _currentDynamicIcon = CreateStateIcon(dotColor);
                _notifyIcon.Icon = _currentDynamicIcon;
                if (oldIcon != null)
                {
                    oldIcon.Dispose();
                }
            }
        }

        private void OnNotifyRequested(string title, string body, bool isWarning)
        {
            if (!_config.NotifyOnEvents || _exiting || _uiInvoker.IsDisposed)
            {
                return;
            }
            ToolTipIcon icon = isWarning ? ToolTipIcon.Warning : ToolTipIcon.Info;
            try
            {
                if (_uiInvoker.InvokeRequired)
                {
                    _uiInvoker.BeginInvoke(new Action(delegate()
                    {
                        if (!_exiting)
                        {
                            _notifyIcon.ShowBalloonTip(4000, title, body, icon);
                        }
                    }));
                }
                else
                {
                    _notifyIcon.ShowBalloonTip(4000, title, body, icon);
                }
            }
            catch
            {
            }
        }

        private static Icon CreateStateIcon(Color accent)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (SolidBrush bg = new SolidBrush(Color.FromArgb(24, 28, 42)))
                {
                    g.FillEllipse(bg, 1, 1, 30, 30);
                }
                using (Pen ring = new Pen(accent, 3.0f))
                {
                    g.DrawArc(ring, 4, 4, 24, 24, 0, 360);
                }
                using (SolidBrush bar = new SolidBrush(Color.FromArgb(255, 106, 85)))
                {
                    g.FillRectangle(bar, 11, 10, 4, 12);
                    g.FillRectangle(bar, 17, 10, 4, 12);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)tmp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        private void OnAutoExitRequested()
        {
            if (_exiting || _uiInvoker.IsDisposed)
            {
                return;
            }
            if (_uiInvoker.InvokeRequired)
            {
                try
                {
                    _uiInvoker.BeginInvoke(new Action(delegate()
                    {
                        Logger.Info("海豚加速器已关闭，伴随自动退出");
                        ExitApplication();
                    }));
                }
                catch
                {
                }
                return;
            }
            Logger.Info("海豚加速器已关闭，伴随自动退出");
            ExitApplication();
        }

        private void ExitApplication()
        {
            if (_exiting)
            {
                return;
            }
            _exiting = true;
            _engine.AutoExitRequested -= OnAutoExitRequested;
            _engine.StatusChanged -= OnStatusChanged;
            _engine.NotifyRequested -= OnNotifyRequested;
            _tickTimer.Stop();
            _tickTimer.Dispose();
            if (_trimTimer != null)
            {
                _trimTimer.Stop();
                _trimTimer.Dispose();
                _trimTimer = null;
            }
            _notifyIcon.Visible = false;
            if (_mainForm != null && !_mainForm.IsDisposed)
            {
                _mainForm.AllowRealClose();
                _mainForm.Close();
                _mainForm = null;
            }
            _msgWindow.DestroyHandle();
            _uiInvoker.Dispose();
            if (_currentDynamicIcon != null)
            {
                _currentDynamicIcon.Dispose();
                _currentDynamicIcon = null;
            }
            _notifyIcon.Dispose();
            ExitThread();
        }
    }
}
