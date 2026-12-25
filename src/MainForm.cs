using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DolphinAutoPause
{
    public class MainForm : Form
    {
        private readonly float _scale;
        private readonly AppConfig _config;
        private readonly DolphinStateMonitor _monitor;
        private readonly AutoPauseEngine _engine;
        private bool _allowClose = false;
        private bool _suppressUiEvents = false;

        // Shell navigation
        private Panel _sidebar;
        private NavButton _navOverview;
        private NavButton _navGames;
        private NavButton _navLogs;
        private Label _lblSidebarState;
        private Panel _sidebarDot;
        private Color _sidebarDotColor = UiTheme.TextMuted;

        // Pages
        private Panel _contentHost;
        private Panel _pageOverview;
        private Panel _pageGames;
        private Panel _pageLogs;

        // Overview cards (dynamically laid out)
        private RoundedCardPanel _heroCard;
        private StatusPill _statusPill;
        private Label _lblPauseMeta;
        private Label _lblEngineMsg;
        private PillButton _btnManualStop;
        private PillButton _btnCancelCountdown;
        private DarkProgressBar _countdownBar;

        private RoundedCardPanel _modeCard;
        private ModeSelectCard _cardModeSilent;
        private ModeSelectCard _cardModeKeep;
        private Panel _panelKeepClickOpts;
        private DarkStepper _stepWaitIdle;
        private ToggleSwitch _togRestoreWindow;

        private RoundedCardPanel _rulesCard;
        private ToggleSwitch _togAutoPause;
        private PillButton _chip5s;
        private PillButton _chip15s;
        private PillButton _chip30s;
        private DarkStepper _stepGrace;
        private DarkStepper _stepPoll;
        private DarkStepper _stepIdleMin;
        private ToggleSwitch _togIdleFailsafe;

        private RoundedCardPanel _companionCard;
        private StatusPill _shortcutPill;
        private PillButton _btnBindShortcuts;
        private PillButton _btnUnbindShortcuts;
        private ToggleSwitch _togExitWithDolphin;
        private ToggleSwitch _togNotify;
        private ToggleSwitch _togAutoStart;

        // Games page
        private StatusPill _gamesCountPill;
        private DarkSearchBox _gameSearchBox;
        private PillButton _tabInstalled;
        private PillButton _tabAll;
        private PillButton _tabPresets;
        private FlowLayoutPanel _gamesGrid;
        private int _gameFilterMode = 0; // 0 = Installed, 1 = All, 2 = Presets
        private readonly List<GameCoverCard> _gameCards = new List<GameCoverCard>();
        private bool _layingOutGameCards = false;

        // Logs page
        private RoundedCardPanel _historyCard;
        private DarkListView _lvHistory;
        private RoundedCardPanel _logsCard;
        private TextBox _txtLogs;
        private SplitContainer _logSplit;

        private bool _layingOutOverview = false;
        private string _gameFilter = string.Empty;

        public MainForm(AppConfig config, DolphinStateMonitor monitor, AutoPauseEngine engine)
        {
            _config = config;
            _monitor = monitor;
            _engine = engine;
            _scale = Win32.GetSystemDpiScale();

            Text = "海豚自动暂停守护";
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = true;
            MaximizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            BackColor = UiTheme.BgCanvas;
            ForeColor = UiTheme.TextPrimary;
            Font = new Font("Microsoft YaHei UI", 9F);

            Rectangle workArea = Screen.PrimaryScreen != null
                ? Screen.PrimaryScreen.WorkingArea
                : new Rectangle(0, 0, S(1440), S(900));
            int targetW = Math.Min(S(940), (int)(workArea.Width * 0.92));
            int targetH = Math.Min(S(652), (int)(workArea.Height * 0.92));
            int minW = Math.Min(S(820), targetW);
            int minH = Math.Min(S(540), targetH);
            ClientSize = new Size(targetW, targetH);
            MinimumSize = new Size(minW, minH);

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }

            SuspendLayout();
            BuildShell();
            ResumeLayout(true);

            LoadConfigToUi();
            RefreshGamesList(new List<string>());
            RefreshHistoryList();
            LoadExistingLogs();
            SwitchPage(0);

            Shown += delegate(object s, EventArgs e)
            {
                LayoutOverviewCards();
                ResizeListColumns();
                ApplySafeSplitterDistance();
            };
            Resize += delegate(object s, EventArgs e)
            {
                LayoutOverviewCards();
                ResizeListColumns();
            };

            _engine.StatusChanged += OnEngineStatusChanged;
            Logger.LineAdded += OnLogLineAdded;
            UpdateStatus(_engine.GetSnapshot());
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiTheme.ApplyModernTitleBar(Handle);
        }

        public void AllowRealClose()
        {
            _allowClose = true;
        }

        public void ShowAndFocus()
        {
            if (!Visible)
            {
                Show();
            }
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
            BringToFront();
        }

        public void SelectPageForTest(int pageIndex)
        {
            SwitchPage(pageIndex);
            if (pageIndex == 0)
            {
                LayoutOverviewCards();
            }
            else
            {
                ResizeListColumns();
                if (pageIndex == 2)
                {
                    ApplySafeSplitterDistance();
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose && e.CloseReason == CloseReason.UserClosing && !_config.ShownMinimizeTip)
            {
                _config.ShownMinimizeTip = true;
                _config.Save();
                TrayApp.ShowGlobalTip("海豚自动暂停", "控制面板已释放内存，托盘后台低占用守护中；右键托盘图标可退出。");
            }

            _engine.StatusChanged -= OnEngineStatusChanged;
            Logger.LineAdded -= OnLogLineAdded;
            GameCoverCache.Clear();
            base.OnFormClosing(e);
        }

        private void BuildShell()
        {
            _sidebar = BuildSidebar();
            _sidebar.Dock = DockStyle.Left;

            _contentHost = new Panel();
            _contentHost.Dock = DockStyle.Fill;
            _contentHost.BackColor = UiTheme.BgCanvas;
            _contentHost.Padding = new Padding(S(20), S(16), S(20), S(16));

            _pageOverview = BuildOverviewPage();
            _pageOverview.Dock = DockStyle.Fill;

            _pageGames = BuildGamesPage();
            _pageGames.Dock = DockStyle.Fill;

            _pageLogs = BuildLogsPage();
            _pageLogs.Dock = DockStyle.Fill;

            _contentHost.Controls.Add(_pageLogs);
            _contentHost.Controls.Add(_pageGames);
            _contentHost.Controls.Add(_pageOverview);

            // Dock order: Fill first, Left second
            Controls.Add(_contentHost);
            Controls.Add(_sidebar);
        }

        private Panel BuildSidebar()
        {
            Panel sb = new Panel();
            sb.Width = S(196);
            sb.BackColor = UiTheme.BgSidebar;
            sb.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen border = new Pen(UiTheme.BorderHairline, 1f))
                {
                    e.Graphics.DrawLine(border, sb.Width - 1, 0, sb.Width - 1, sb.Height);
                }
            };

            // Brand header
            Panel brand = new Panel();
            brand.Dock = DockStyle.Top;
            brand.Height = S(66);
            brand.BackColor = UiTheme.BgSidebar;

            Panel logoBox = new Panel();
            logoBox.Size = new Size(S(32), S(32));
            logoBox.Location = new Point(S(18), S(17));
            logoBox.BackColor = UiTheme.BgSidebar;
            logoBox.Paint += delegate(object s, PaintEventArgs e)
            {
                UiTheme.DrawBrandLogo(e.Graphics, new RectangleF(0f, 0f, logoBox.Width, logoBox.Height));
            };

            Label lblBrand = new Label();
            lblBrand.Text = "海豚守护";
            lblBrand.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            lblBrand.ForeColor = UiTheme.TextPrimary;
            lblBrand.AutoSize = true;
            lblBrand.Location = new Point(S(58), S(23));

            brand.Controls.Add(logoBox);
            brand.Controls.Add(lblBrand);

            // Hairline divider under brand
            Panel divTop = new Panel();
            divTop.Dock = DockStyle.Top;
            divTop.Height = 1;
            divTop.BackColor = UiTheme.BorderHairline;

            // Nav stack
            Panel navHost = new Panel();
            navHost.Dock = DockStyle.Top;
            navHost.Height = S(170);
            navHost.BackColor = UiTheme.BgSidebar;
            navHost.Padding = new Padding(S(12), S(14), S(12), S(8));

            _navOverview = new NavButton(_scale);
            _navOverview.IconKind = NavIconKind.Overview;
            _navOverview.Title = "总览";
            _navOverview.SetBounds(S(12), S(14), S(172), S(40));
            _navOverview.Click += delegate(object s, EventArgs e) { SwitchPage(0); };

            _navGames = new NavButton(_scale);
            _navGames.IconKind = NavIconKind.Games;
            _navGames.Title = "监测游戏";
            _navGames.CountText = _config.WatchedGames.Count.ToString();
            _navGames.SetBounds(S(12), S(62), S(172), S(40));
            _navGames.Click += delegate(object s, EventArgs e) { SwitchPage(1); };

            _navLogs = new NavButton(_scale);
            _navLogs.IconKind = NavIconKind.Logs;
            _navLogs.Title = "记录与日志";
            _navLogs.CountText = _config.History.Count.ToString();
            _navLogs.SetBounds(S(12), S(110), S(172), S(40));
            _navLogs.Click += delegate(object s, EventArgs e) { SwitchPage(2); };

            navHost.Controls.Add(_navOverview);
            navHost.Controls.Add(_navGames);
            navHost.Controls.Add(_navLogs);

            // Bottom compact status footer
            Panel footerWrap = new Panel();
            footerWrap.Dock = DockStyle.Bottom;
            footerWrap.Height = S(64);
            footerWrap.BackColor = UiTheme.BgSidebar;
            footerWrap.Padding = new Padding(S(12), S(6), S(12), S(14));

            RoundedCardPanel miniCard = new RoundedCardPanel();
            miniCard.Dock = DockStyle.Fill;
            miniCard.CornerRadius = S(10);
            miniCard.FillColor = UiTheme.BgCard;
            miniCard.BorderColor = UiTheme.BorderSubtle;

            _sidebarDot = new Panel();
            _sidebarDot.Size = new Size(S(12), S(12));
            _sidebarDot.Location = new Point(S(12), S(16));
            _sidebarDot.BackColor = UiTheme.BgCard;
            _sidebarDot.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(65, _sidebarDotColor)))
                {
                    e.Graphics.FillEllipse(glow, 0, 0, _sidebarDot.Width - 1, _sidebarDot.Height - 1);
                }
                using (SolidBrush core = new SolidBrush(_sidebarDotColor))
                {
                    e.Graphics.FillEllipse(core, S(3), S(3), _sidebarDot.Width - S(6) - 1, _sidebarDot.Height - S(6) - 1);
                }
            };

            _lblSidebarState = new Label();
            _lblSidebarState.Text = "检测中...";
            _lblSidebarState.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            _lblSidebarState.ForeColor = UiTheme.TextPrimary;
            _lblSidebarState.AutoSize = false;
            _lblSidebarState.TextAlign = ContentAlignment.MiddleLeft;
            _lblSidebarState.SetBounds(S(28), S(12), S(132), S(20));

            miniCard.Controls.Add(_sidebarDot);
            miniCard.Controls.Add(_lblSidebarState);
            footerWrap.Controls.Add(miniCard);

            sb.Controls.Add(footerWrap);
            sb.Controls.Add(navHost);
            sb.Controls.Add(divTop);
            sb.Controls.Add(brand);
            return sb;
        }

        private Panel BuildOverviewPage()
        {
            Panel page = new Panel();
            page.BackColor = UiTheme.BgCanvas;
            page.AutoScroll = true;
            page.HandleCreated += delegate(object s, EventArgs e)
            {
                UiTheme.ApplyDarkScrollbar(page.Handle);
            };
            page.Resize += delegate(object s, EventArgs e)
            {
                LayoutOverviewCards();
            };

            // 1. Hero status card
            _heroCard = new RoundedCardPanel();
            _heroCard.CornerRadius = S(12);

            _statusPill = new StatusPill(_scale);
            _statusPill.Text = "检测中...";
            _statusPill.Location = new Point(S(20), S(16));

            _lblPauseMeta = new Label();
            _lblPauseMeta.Text = "累计暂停 0 次";
            _lblPauseMeta.Font = new Font("Microsoft YaHei UI", 8.3F);
            _lblPauseMeta.ForeColor = UiTheme.TextMuted;
            _lblPauseMeta.AutoSize = true;

            _lblEngineMsg = new Label();
            _lblEngineMsg.Text = "";
            _lblEngineMsg.Font = new Font("Microsoft YaHei UI", 9.0F);
            _lblEngineMsg.ForeColor = UiTheme.TextSecondary;
            _lblEngineMsg.AutoSize = false;
            _lblEngineMsg.AutoEllipsis = true;

            _btnManualStop = new PillButton();
            _btnManualStop.Text = "立即暂停";
            _btnManualStop.Variant = PillButtonVariant.PrimaryCoral;
            _btnManualStop.CornerRadius = S(8);
            _btnManualStop.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            _btnManualStop.Size = new Size(S(104), S(34));
            _btnManualStop.Click += delegate(object s, EventArgs e)
            {
                _engine.TriggerManualStop();
            };

            _btnCancelCountdown = new PillButton();
            _btnCancelCountdown.Text = "取消";
            _btnCancelCountdown.Variant = PillButtonVariant.Secondary;
            _btnCancelCountdown.CornerRadius = S(8);
            _btnCancelCountdown.Font = new Font("Microsoft YaHei UI", 8.8F);
            _btnCancelCountdown.Size = new Size(S(72), S(34));
            _btnCancelCountdown.Visible = false;
            _btnCancelCountdown.Click += delegate(object s, EventArgs e)
            {
                _engine.CancelCountdown();
            };

            _countdownBar = new DarkProgressBar();
            _countdownBar.Height = S(6);
            _countdownBar.Visible = false;

            _heroCard.Controls.Add(_statusPill);
            _heroCard.Controls.Add(_lblPauseMeta);
            _heroCard.Controls.Add(_lblEngineMsg);
            _heroCard.Controls.Add(_btnManualStop);
            _heroCard.Controls.Add(_btnCancelCountdown);
            _heroCard.Controls.Add(_countdownBar);

            // 2. Pause mode card
            _modeCard = new RoundedCardPanel();
            _modeCard.CornerRadius = S(12);

            Label lblModeHeader = CreateSectionTitle("暂停方式");
            lblModeHeader.Location = new Point(S(20), S(14));

            _cardModeSilent = new ModeSelectCard(_scale);
            _cardModeSilent.Title = "直接关闭海豚";
            _cardModeSilent.BadgeText = "推荐";
            _cardModeSilent.Description = string.Empty;
            _cardModeSilent.Click += delegate(object s, EventArgs e)
            {
                SelectStopMode(AppConfig.StopModeSilentExit);
            };

            _cardModeKeep = new ModeSelectCard(_scale);
            _cardModeKeep.Title = "仅停止加速";
            _cardModeKeep.BadgeText = "";
            _cardModeKeep.Description = string.Empty;
            _cardModeKeep.Click += delegate(object s, EventArgs e)
            {
                SelectStopMode(AppConfig.StopModeKeepWindowClick);
            };

            _panelKeepClickOpts = new Panel();
            _panelKeepClickOpts.BackColor = UiTheme.BgCard;
            _panelKeepClickOpts.Height = S(38);
            _panelKeepClickOpts.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen top = new Pen(UiTheme.BorderHairline, 1f))
                {
                    e.Graphics.DrawLine(top, 0, 0, _panelKeepClickOpts.Width, 0);
                }
            };

            Label lblIdlePre = new Label();
            lblIdlePre.Name = "lblIdlePre";
            lblIdlePre.Text = "键鼠静止";
            lblIdlePre.Font = new Font("Microsoft YaHei UI", 8.8F);
            lblIdlePre.ForeColor = UiTheme.TextSecondary;
            lblIdlePre.AutoSize = true;

            _stepWaitIdle = new DarkStepper(_scale);
            _stepWaitIdle.Minimum = 0;
            _stepWaitIdle.Maximum = 30;
            _stepWaitIdle.UnitText = "秒";
            _stepWaitIdle.Size = new Size(S(100), S(28));
            _stepWaitIdle.ValueChanged += OnSettingChanged;

            Label lblIdlePost = new Label();
            lblIdlePost.Name = "lblIdlePost";
            lblIdlePost.Text = "后点击";
            lblIdlePost.Font = new Font("Microsoft YaHei UI", 8.8F);
            lblIdlePost.ForeColor = UiTheme.TextSecondary;
            lblIdlePost.AutoSize = true;

            Label lblRestore = new Label();
            lblRestore.Name = "lblRestore";
            lblRestore.Text = "最小化海豚";
            lblRestore.Font = new Font("Microsoft YaHei UI", 8.8F);
            lblRestore.ForeColor = UiTheme.TextSecondary;
            lblRestore.AutoSize = true;

            _togRestoreWindow = new ToggleSwitch(_scale);
            _togRestoreWindow.CheckedChanged += OnSettingChanged;

            _panelKeepClickOpts.Controls.Add(lblIdlePre);
            _panelKeepClickOpts.Controls.Add(_stepWaitIdle);
            _panelKeepClickOpts.Controls.Add(lblIdlePost);
            _panelKeepClickOpts.Controls.Add(lblRestore);
            _panelKeepClickOpts.Controls.Add(_togRestoreWindow);

            _modeCard.Controls.Add(lblModeHeader);
            _modeCard.Controls.Add(_cardModeSilent);
            _modeCard.Controls.Add(_cardModeKeep);
            _modeCard.Controls.Add(_panelKeepClickOpts);

            // 3. Core rules card
            _rulesCard = new RoundedCardPanel();
            _rulesCard.CornerRadius = S(12);

            Label lblRulesHeader = CreateSectionTitle("守护策略");
            lblRulesHeader.Location = new Point(S(20), S(14));
            _rulesCard.Controls.Add(lblRulesHeader);

            _togAutoPause = new ToggleSwitch(_scale);
            _togAutoPause.CheckedChanged += OnSettingChanged;
            Panel rowAuto = CreateSettingRowPanel("rowAuto", "游戏结束自动暂停", false);
            rowAuto.Controls.Add(_togAutoPause);

            _chip5s = CreatePresetChip("5s", 5);
            _chip15s = CreatePresetChip("15s", 15);
            _chip30s = CreatePresetChip("30s", 30);
            _stepGrace = new DarkStepper(_scale);
            _stepGrace.Minimum = 1;
            _stepGrace.Maximum = 600;
            _stepGrace.UnitText = "秒";
            _stepGrace.Size = new Size(S(106), S(28));
            _stepGrace.ValueChanged += OnSettingChanged;
            Panel rowGrace = CreateSettingRowPanel("rowGrace", "退出后延迟", true);
            rowGrace.Controls.Add(_chip5s);
            rowGrace.Controls.Add(_chip15s);
            rowGrace.Controls.Add(_chip30s);
            rowGrace.Controls.Add(_stepGrace);

            _stepPoll = new DarkStepper(_scale);
            _stepPoll.Minimum = 5;
            _stepPoll.Maximum = 60;
            _stepPoll.UnitText = "秒";
            _stepPoll.Size = new Size(S(106), S(28));
            _stepPoll.ValueChanged += OnSettingChanged;
            Panel rowPoll = CreateSettingRowPanel("rowPoll", "检测间隔", true);
            rowPoll.Controls.Add(_stepPoll);

            _stepIdleMin = new DarkStepper(_scale);
            _stepIdleMin.Minimum = 1;
            _stepIdleMin.Maximum = 240;
            _stepIdleMin.UnitText = "分";
            _stepIdleMin.Size = new Size(S(100), S(28));
            _stepIdleMin.ValueChanged += OnSettingChanged;
            _togIdleFailsafe = new ToggleSwitch(_scale);
            _togIdleFailsafe.CheckedChanged += OnSettingChanged;
            Panel rowIdle = CreateSettingRowPanel("rowIdle", "空跑超时暂停", true);
            rowIdle.Controls.Add(_stepIdleMin);
            rowIdle.Controls.Add(_togIdleFailsafe);

            _rulesCard.Controls.Add(rowAuto);
            _rulesCard.Controls.Add(rowGrace);
            _rulesCard.Controls.Add(rowPoll);
            _rulesCard.Controls.Add(rowIdle);

            // 4. System card
            _companionCard = new RoundedCardPanel();
            _companionCard.CornerRadius = S(12);

            Label lblCompHeader = CreateSectionTitle("系统");
            lblCompHeader.Location = new Point(S(20), S(14));
            _companionCard.Controls.Add(lblCompHeader);

            _shortcutPill = new StatusPill(_scale);
            _shortcutPill.ShowDot = true;
            _shortcutPill.Text = "检测中...";

            _btnBindShortcuts = new PillButton();
            _btnBindShortcuts.Text = "绑定";
            _btnBindShortcuts.Variant = PillButtonVariant.Secondary;
            _btnBindShortcuts.CornerRadius = S(7);
            _btnBindShortcuts.Font = new Font("Microsoft YaHei UI", 8.5F);
            _btnBindShortcuts.Size = new Size(S(66), S(28));
            _btnBindShortcuts.Click += OnBindShortcutsClick;

            _btnUnbindShortcuts = new PillButton();
            _btnUnbindShortcuts.Text = "还原";
            _btnUnbindShortcuts.Variant = PillButtonVariant.Ghost;
            _btnUnbindShortcuts.CornerRadius = S(7);
            _btnUnbindShortcuts.Font = new Font("Microsoft YaHei UI", 8.5F);
            _btnUnbindShortcuts.Size = new Size(S(56), S(28));
            _btnUnbindShortcuts.Click += OnUnbindShortcutsClick;

            Panel rowShortcut = CreateSettingRowPanel("rowShortcut", "海豚快捷方式", false);
            rowShortcut.Controls.Add(_shortcutPill);
            rowShortcut.Controls.Add(_btnBindShortcuts);
            rowShortcut.Controls.Add(_btnUnbindShortcuts);

            _togExitWithDolphin = new ToggleSwitch(_scale);
            _togExitWithDolphin.CheckedChanged += OnSettingChanged;
            Panel rowExit = CreateSettingRowPanel("rowExit", "随海豚自动退出", true);
            rowExit.Controls.Add(_togExitWithDolphin);

            Panel rowBottomToggles = new Panel();
            rowBottomToggles.Name = "rowBottomToggles";
            rowBottomToggles.BackColor = UiTheme.BgCard;
            rowBottomToggles.Height = S(42);
            rowBottomToggles.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen top = new Pen(UiTheme.BorderHairline, 1f))
                {
                    e.Graphics.DrawLine(top, 0, 0, rowBottomToggles.Width, 0);
                }
            };

            Label lblNotify = new Label();
            lblNotify.Name = "lblNotify";
            lblNotify.Text = "托盘通知";
            lblNotify.Font = new Font("Microsoft YaHei UI", 9F);
            lblNotify.ForeColor = UiTheme.TextPrimary;
            lblNotify.AutoSize = true;

            _togNotify = new ToggleSwitch(_scale);
            _togNotify.CheckedChanged += OnSettingChanged;

            Label lblAutoStart = new Label();
            lblAutoStart.Name = "lblAutoStart";
            lblAutoStart.Text = "开机自启";
            lblAutoStart.Font = new Font("Microsoft YaHei UI", 9F);
            lblAutoStart.ForeColor = UiTheme.TextPrimary;
            lblAutoStart.AutoSize = true;

            _togAutoStart = new ToggleSwitch(_scale);
            _togAutoStart.CheckedChanged += OnAutoStartChanged;

            rowBottomToggles.Controls.Add(lblNotify);
            rowBottomToggles.Controls.Add(_togNotify);
            rowBottomToggles.Controls.Add(lblAutoStart);
            rowBottomToggles.Controls.Add(_togAutoStart);

            _companionCard.Controls.Add(rowShortcut);
            _companionCard.Controls.Add(rowExit);
            _companionCard.Controls.Add(rowBottomToggles);

            page.Controls.Add(_heroCard);
            page.Controls.Add(_modeCard);
            page.Controls.Add(_rulesCard);
            page.Controls.Add(_companionCard);
            return page;
        }

        private Panel BuildGamesPage()
        {
            Panel page = new Panel();
            page.BackColor = UiTheme.BgCanvas;

            // Header bar
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = S(46);
            header.BackColor = UiTheme.BgCanvas;

            Label title = new Label();
            title.Text = "监测游戏";
            title.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold);
            title.ForeColor = UiTheme.TextPrimary;
            title.AutoSize = true;
            title.Location = new Point(0, S(6));

            _gamesCountPill = new StatusPill(_scale);
            _gamesCountPill.ShowDot = false;
            _gamesCountPill.SetColors(Color.FromArgb(22, 34, 52), Color.FromArgb(46, 62, 90), UiTheme.AccentCyan, UiTheme.AccentCyan);
            _gamesCountPill.Text = _config.WatchedGames.Count.ToString();
            _gamesCountPill.Location = new Point(S(100), S(8));
            header.Layout += delegate(object s, LayoutEventArgs e)
            {
                _gamesCountPill.Location = new Point(title.Right + S(12), title.Top + Math.Max(0, (title.Height - _gamesCountPill.Height) / 2));
            };

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Right;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.AutoSize = true;
            actions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            actions.WrapContents = false;
            actions.Padding = new Padding(0, S(4), 0, 0);

            PillButton btnAddExe = CreateToolbarButton("添加 .exe", PillButtonVariant.Secondary, 86);
            btnAddExe.Margin = new Padding(S(6), 0, 0, 0);
            btnAddExe.Click += OnAddExeFile;

            PillButton btnAddRunning = CreateToolbarButton("添加进程", PillButtonVariant.Secondary, 84);
            btnAddRunning.Margin = new Padding(S(6), 0, 0, 0);
            btnAddRunning.Click += OnAddRunningProcess;

            PillButton btnRescan = CreateToolbarButton("重新扫描", PillButtonVariant.PrimaryCyan, 84);
            btnRescan.Font = new Font("Microsoft YaHei UI", 8.6F, FontStyle.Bold);
            btnRescan.Margin = new Padding(0);
            btnRescan.Click += delegate(object s, EventArgs e)
            {
                _engine.ForceRescan();
                RefreshGamesList(_engine.GetSnapshot().RunningGameNames);
            };

            actions.Controls.Add(btnAddExe);
            actions.Controls.Add(btnAddRunning);
            actions.Controls.Add(btnRescan);

            header.Controls.Add(actions);
            header.Controls.Add(title);
            header.Controls.Add(_gamesCountPill);

            // Search + filter bar
            Panel searchWrap = new Panel();
            searchWrap.Dock = DockStyle.Top;
            searchWrap.Height = S(46);
            searchWrap.Padding = new Padding(0, S(4), 0, S(10));
            searchWrap.BackColor = UiTheme.BgCanvas;

            Panel filterGap = new Panel();
            filterGap.Dock = DockStyle.Right;
            filterGap.Width = S(12);
            filterGap.BackColor = UiTheme.BgCanvas;

            FlowLayoutPanel filterTabs = new FlowLayoutPanel();
            filterTabs.Dock = DockStyle.Right;
            filterTabs.FlowDirection = FlowDirection.LeftToRight;
            filterTabs.AutoSize = true;
            filterTabs.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            filterTabs.WrapContents = false;
            filterTabs.Padding = new Padding(0, S(2), 0, 0);

            _tabInstalled = CreateFilterChip("已安装", 0, 62);
            _tabAll = CreateFilterChip("全部", 1, 52);
            _tabPresets = CreateFilterChip("预设", 2, 52);
            _tabInstalled.Selected = true;

            filterTabs.Controls.Add(_tabInstalled);
            filterTabs.Controls.Add(_tabAll);
            filterTabs.Controls.Add(_tabPresets);

            _gameSearchBox = new DarkSearchBox(_scale, "搜索游戏名或进程...");
            _gameSearchBox.Dock = DockStyle.Fill;
            _gameSearchBox.SearchTextChanged += delegate(object s, EventArgs e)
            {
                _gameFilter = _gameSearchBox.SearchText.Trim().ToLowerInvariant();
                RefreshGamesList(_engine.GetSnapshot().RunningGameNames);
            };

            searchWrap.Controls.Add(_gameSearchBox);
            searchWrap.Controls.Add(filterGap);
            searchWrap.Controls.Add(filterTabs);

            // Dolphin-style poster card grid
            _gamesGrid = new FlowLayoutPanel();
            _gamesGrid.Dock = DockStyle.Fill;
            _gamesGrid.AutoScroll = true;
            _gamesGrid.WrapContents = true;
            _gamesGrid.FlowDirection = FlowDirection.LeftToRight;
            _gamesGrid.BackColor = UiTheme.BgCanvas;
            _gamesGrid.Padding = new Padding(0, S(2), 0, S(8));
            _gamesGrid.HandleCreated += delegate(object s, EventArgs e)
            {
                UiTheme.ApplyDarkScrollbar(_gamesGrid.Handle);
            };
            _gamesGrid.Resize += delegate(object s, EventArgs e)
            {
                LayoutGameCards();
            };

            page.Controls.Add(_gamesGrid);
            page.Controls.Add(searchWrap);
            page.Controls.Add(header);
            return page;
        }

        private Panel BuildLogsPage()
        {
            Panel page = new Panel();
            page.BackColor = UiTheme.BgCanvas;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = S(48);
            header.BackColor = UiTheme.BgCanvas;

            Label title = new Label();
            title.Text = "记录与日志";
            title.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold);
            title.ForeColor = UiTheme.TextPrimary;
            title.AutoSize = true;
            title.Location = new Point(0, S(6));

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Right;
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.AutoSize = true;
            actions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            actions.WrapContents = false;
            actions.Padding = new Padding(0, S(4), 0, 0);

            PillButton btnOpenLog = CreateToolbarButton("打开目录", PillButtonVariant.Secondary, 84);
            btnOpenLog.Margin = new Padding(S(6), 0, 0, 0);
            btnOpenLog.Click += delegate(object s, EventArgs e)
            {
                try
                {
                    Process.Start("explorer.exe", AppDomain.CurrentDomain.BaseDirectory);
                }
                catch
                {
                }
            };

            PillButton btnDiag = CreateToolbarButton("诊断", PillButtonVariant.PrimaryCyan, 68);
            btnDiag.Font = new Font("Microsoft YaHei UI", 8.6F, FontStyle.Bold);
            btnDiag.Margin = new Padding(0);
            btnDiag.Click += OnRunDiagnosticsClick;

            actions.Controls.Add(btnOpenLog);
            actions.Controls.Add(btnDiag);

            header.Controls.Add(actions);
            header.Controls.Add(title);

            _logSplit = new SplitContainer();
            _logSplit.Dock = DockStyle.Fill;
            _logSplit.Orientation = Orientation.Horizontal;
            _logSplit.SplitterWidth = S(10);
            _logSplit.Panel1MinSize = 0;
            _logSplit.Panel2MinSize = 0;
            _logSplit.BackColor = UiTheme.BgCanvas;

            _historyCard = new RoundedCardPanel();
            _historyCard.Dock = DockStyle.Fill;
            _historyCard.CornerRadius = S(12);
            _historyCard.FillColor = UiTheme.BgInput;
            _historyCard.Padding = new Padding(S(2), S(2), S(2), S(2));

            _lvHistory = new DarkListView(_scale, S(34));
            _lvHistory.Dock = DockStyle.Fill;
            _lvHistory.PillColumnIndex = 3;
            _lvHistory.Columns.Add("时间", S(156));
            _lvHistory.Columns.Add("游戏", S(130));
            _lvHistory.Columns.Add("触发原因", S(126));
            _lvHistory.Columns.Add("结果", S(74));
            _lvHistory.Columns.Add("详情", S(240));
            _historyCard.Controls.Add(_lvHistory);
            _logSplit.Panel1.Controls.Add(_historyCard);

            _logsCard = new RoundedCardPanel();
            _logsCard.Dock = DockStyle.Fill;
            _logsCard.CornerRadius = S(12);
            _logsCard.FillColor = UiTheme.BgInput;
            _logsCard.Padding = new Padding(S(10), S(8), S(8), S(8));

            Label lblLogTitle = new Label();
            lblLogTitle.Dock = DockStyle.Top;
            lblLogTitle.Height = S(24);
            lblLogTitle.Text = "运行日志";
            lblLogTitle.Font = new Font("Microsoft YaHei UI", 8.3F, FontStyle.Bold);
            lblLogTitle.ForeColor = UiTheme.TextMuted;

            _txtLogs = new TextBox();
            _txtLogs.Dock = DockStyle.Fill;
            _txtLogs.Multiline = true;
            _txtLogs.ReadOnly = true;
            _txtLogs.ScrollBars = ScrollBars.Vertical;
            _txtLogs.BorderStyle = BorderStyle.None;
            _txtLogs.BackColor = UiTheme.BgInput;
            _txtLogs.ForeColor = Color.FromArgb(196, 208, 226);
            _txtLogs.Font = new Font("Consolas", 8.5F);
            _txtLogs.HandleCreated += delegate(object s, EventArgs e)
            {
                UiTheme.ApplyDarkScrollbar(_txtLogs.Handle);
            };

            _logsCard.Controls.Add(_txtLogs);
            _logsCard.Controls.Add(lblLogTitle);
            _logSplit.Panel2.Controls.Add(_logsCard);

            page.Controls.Add(_logSplit);
            page.Controls.Add(header);
            return page;
        }

        private Label CreateSectionTitle(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = new Font("Microsoft YaHei UI", 9.6F, FontStyle.Bold);
            lbl.ForeColor = UiTheme.TextPrimary;
            lbl.AutoSize = true;
            return lbl;
        }

        private Panel CreateSettingRowPanel(string name, string title, bool topDivider)
        {
            Panel row = new Panel();
            row.Name = name;
            row.BackColor = UiTheme.BgCard;
            row.Height = S(42);
            if (topDivider)
            {
                row.Paint += delegate(object s, PaintEventArgs e)
                {
                    using (Pen pen = new Pen(UiTheme.BorderHairline, 1f))
                    {
                        e.Graphics.DrawLine(pen, 0, 0, row.Width, 0);
                    }
                };
            }

            Label lblTitle = new Label();
            lblTitle.Name = "title";
            lblTitle.Text = title;
            lblTitle.Font = new Font("Microsoft YaHei UI", 9.0F);
            lblTitle.ForeColor = UiTheme.TextPrimary;
            lblTitle.AutoSize = true;
            row.Layout += delegate(object s, LayoutEventArgs e)
            {
                lblTitle.Location = new Point(0, Math.Max(0, (row.Height - lblTitle.Height) / 2));
            };

            row.Controls.Add(lblTitle);
            return row;
        }

        private PillButton CreatePresetChip(string label, int seconds)
        {
            PillButton btn = new PillButton();
            btn.Text = label;
            btn.Variant = PillButtonVariant.PresetChip;
            btn.CornerRadius = S(6);
            btn.Font = new Font("Microsoft YaHei UI", 8.2F, FontStyle.Bold);
            btn.Size = new Size(S(46), S(28));
            btn.Click += delegate(object s, EventArgs e)
            {
                _stepGrace.Value = seconds;
            };
            return btn;
        }

        private PillButton CreateToolbarButton(string text, PillButtonVariant variant, int logicalWidth)
        {
            PillButton btn = new PillButton();
            btn.Text = text;
            btn.Variant = variant;
            btn.CornerRadius = S(8);
            btn.Font = new Font("Microsoft YaHei UI", 8.6F);
            btn.Size = new Size(S(logicalWidth), S(32));
            return btn;
        }

        private PillButton CreateFilterChip(string label, int mode, int logicalWidth)
        {
            PillButton btn = new PillButton();
            btn.Text = label;
            btn.Variant = PillButtonVariant.PresetChip;
            btn.CornerRadius = S(7);
            btn.Font = new Font("Microsoft YaHei UI", 8.2F, FontStyle.Bold);
            btn.Size = new Size(S(logicalWidth), S(28));
            btn.Margin = new Padding(S(5), 0, 0, 0);
            btn.Click += delegate(object s, EventArgs e)
            {
                _gameFilterMode = mode;
                _tabInstalled.Selected = (mode == 0);
                _tabAll.Selected = (mode == 1);
                _tabPresets.Selected = (mode == 2);
                RefreshGamesList(_engine.GetSnapshot().RunningGameNames);
            };
            return btn;
        }

        private void SwitchPage(int index)
        {
            _pageOverview.Visible = (index == 0);
            _pageGames.Visible = (index == 1);
            _pageLogs.Visible = (index == 2);

            _navOverview.Active = (index == 0);
            _navGames.Active = (index == 1);
            _navLogs.Active = (index == 2);

            if (index == 0)
            {
                LayoutOverviewCards();
            }
            else if (index == 1)
            {
                LayoutGameCards();
            }
            else if (index == 2)
            {
                ApplySafeSplitterDistance();
                ResizeListColumns();
            }
        }

        private void LayoutOverviewCards()
        {
            if (_layingOutOverview || IsDisposed || _pageOverview == null || _heroCard == null)
            {
                return;
            }
            _layingOutOverview = true;
            try
            {
                int scrollBarReserve = _pageOverview.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0;
                int availW = Math.Max(S(500), _pageOverview.ClientSize.Width - scrollBarReserve);
                int gap = S(10);
                int y = 0;

                // --- 1. Hero Card ---
                int heroPadX = S(20);
                int rightBtnSpace = _btnManualStop.Width + (_btnCancelCountdown.Visible ? (_btnCancelCountdown.Width + S(8)) : 0) + S(20);
                int leftTextW = Math.Max(S(200), availW - heroPadX * 2 - rightBtnSpace);

                _statusPill.Location = new Point(heroPadX, S(16));
                _lblPauseMeta.Location = new Point(_statusPill.Right + S(12), _statusPill.Top + Math.Max(0, (_statusPill.Height - _lblPauseMeta.Height) / 2));

                bool hasMsg = !string.IsNullOrEmpty(_lblEngineMsg.Text);
                _lblEngineMsg.Visible = hasMsg;
                int heroH;
                if (hasMsg)
                {
                    _lblEngineMsg.SetBounds(heroPadX, S(48), leftTextW, S(22));
                    heroH = S(80);
                }
                else
                {
                    heroH = S(58);
                    _statusPill.Location = new Point(heroPadX, (heroH - _statusPill.Height) / 2);
                    _lblPauseMeta.Location = new Point(_statusPill.Right + S(12), _statusPill.Top + Math.Max(0, (_statusPill.Height - _lblPauseMeta.Height) / 2));
                }

                int btnYHero = (heroH - _btnManualStop.Height) / 2;
                _btnManualStop.Location = new Point(availW - heroPadX - _btnManualStop.Width, btnYHero);
                _btnCancelCountdown.Location = new Point(_btnManualStop.Left - S(8) - _btnCancelCountdown.Width, btnYHero);

                if (_countdownBar.Visible)
                {
                    _countdownBar.SetBounds(heroPadX, heroH - S(4), availW - heroPadX * 2, S(6));
                    heroH += S(14);
                }
                _heroCard.SetBounds(0, y, availW, heroH);
                y += heroH + gap;

                // --- 2. Pause Mode Card ---
                int modeInnerW = availW - S(40);
                int cardGap = S(12);
                int halfW = Math.Max(S(180), (modeInnerW - cardGap) / 2);
                int modeCardH = S(44);
                _cardModeSilent.SetBounds(S(20), S(38), halfW, modeCardH);
                _cardModeKeep.SetBounds(S(20) + halfW + cardGap, S(38), modeInnerW - halfW - cardGap, modeCardH);

                int mH = S(38) + modeCardH + S(14);
                bool showKeepOpts = _cardModeKeep.Selected;
                _panelKeepClickOpts.Visible = showKeepOpts;
                if (showKeepOpts)
                {
                    _panelKeepClickOpts.SetBounds(S(20), S(38) + modeCardH + S(10), modeInnerW, S(38));
                    Control lblIdlePre = _panelKeepClickOpts.Controls["lblIdlePre"];
                    Control lblIdlePost = _panelKeepClickOpts.Controls["lblIdlePost"];
                    Control lblRestore = _panelKeepClickOpts.Controls["lblRestore"];
                    int ix = 0;
                    int midOptY = _panelKeepClickOpts.Height / 2;
                    if (lblIdlePre != null)
                    {
                        lblIdlePre.Location = new Point(ix, midOptY - lblIdlePre.Height / 2 + S(2));
                        ix += lblIdlePre.Width + S(8);
                    }
                    _stepWaitIdle.Location = new Point(ix, midOptY - _stepWaitIdle.Height / 2 + S(2));
                    ix += _stepWaitIdle.Width + S(8);
                    if (lblIdlePost != null)
                    {
                        lblIdlePost.Location = new Point(ix, midOptY - lblIdlePost.Height / 2 + S(2));
                    }

                    _togRestoreWindow.Location = new Point(modeInnerW - _togRestoreWindow.Width, midOptY - _togRestoreWindow.Height / 2 + S(2));
                    if (lblRestore != null)
                    {
                        lblRestore.Location = new Point(_togRestoreWindow.Left - S(10) - lblRestore.Width, midOptY - lblRestore.Height / 2 + S(2));
                    }
                    mH = _panelKeepClickOpts.Bottom + S(6);
                }
                _modeCard.SetBounds(0, y, availW, mH);
                y += mH + gap;

                // --- 3. Core Rules Card ---
                int rx = S(20);
                int rW = availW - S(40);
                int ry = S(38);

                Panel rowAuto = _rulesCard.Controls["rowAuto"] as Panel;
                if (rowAuto != null)
                {
                    rowAuto.SetBounds(rx, ry, rW, S(42));
                    _togAutoPause.Location = new Point(rW - _togAutoPause.Width, (rowAuto.Height - _togAutoPause.Height) / 2);
                    ry += rowAuto.Height;
                }

                Panel rowGrace = _rulesCard.Controls["rowGrace"] as Panel;
                if (rowGrace != null)
                {
                    rowGrace.SetBounds(rx, ry, rW, S(42));
                    int cy = (rowGrace.Height - _stepGrace.Height) / 2;
                    _stepGrace.Location = new Point(rW - _stepGrace.Width, cy);
                    _chip30s.Location = new Point(_stepGrace.Left - S(8) - _chip30s.Width, cy);
                    _chip15s.Location = new Point(_chip30s.Left - S(5) - _chip15s.Width, cy);
                    _chip5s.Location = new Point(_chip15s.Left - S(5) - _chip5s.Width, cy);
                    ry += rowGrace.Height;
                }

                Panel rowPoll = _rulesCard.Controls["rowPoll"] as Panel;
                if (rowPoll != null)
                {
                    rowPoll.SetBounds(rx, ry, rW, S(42));
                    _stepPoll.Location = new Point(rW - _stepPoll.Width, (rowPoll.Height - _stepPoll.Height) / 2);
                    ry += rowPoll.Height;
                }

                Panel rowIdle = _rulesCard.Controls["rowIdle"] as Panel;
                if (rowIdle != null)
                {
                    rowIdle.SetBounds(rx, ry, rW, S(42));
                    _togIdleFailsafe.Location = new Point(rW - _togIdleFailsafe.Width, (rowIdle.Height - _togIdleFailsafe.Height) / 2);
                    _stepIdleMin.Location = new Point(_togIdleFailsafe.Left - S(12) - _stepIdleMin.Width, (rowIdle.Height - _stepIdleMin.Height) / 2);
                    ry += rowIdle.Height;
                }

                _rulesCard.SetBounds(0, y, availW, ry + S(6));
                y += _rulesCard.Height + gap;

                // --- 4. System Card ---
                int cyStart = S(38);
                Panel rowShortcut = _companionCard.Controls["rowShortcut"] as Panel;
                if (rowShortcut != null)
                {
                    rowShortcut.SetBounds(rx, cyStart, rW, S(42));
                    int btnY = (rowShortcut.Height - _btnBindShortcuts.Height) / 2;
                    _btnUnbindShortcuts.Location = new Point(rW - _btnUnbindShortcuts.Width, btnY);
                    _btnBindShortcuts.Location = new Point(_btnUnbindShortcuts.Left - S(6) - _btnBindShortcuts.Width, btnY);
                    _shortcutPill.Location = new Point(_btnBindShortcuts.Left - S(10) - _shortcutPill.Width, (rowShortcut.Height - _shortcutPill.Height) / 2);
                    cyStart += rowShortcut.Height;
                }

                Panel rowExit = _companionCard.Controls["rowExit"] as Panel;
                if (rowExit != null)
                {
                    rowExit.SetBounds(rx, cyStart, rW, S(42));
                    _togExitWithDolphin.Location = new Point(rW - _togExitWithDolphin.Width, (rowExit.Height - _togExitWithDolphin.Height) / 2);
                    cyStart += rowExit.Height;
                }

                Panel rowBot = _companionCard.Controls["rowBottomToggles"] as Panel;
                if (rowBot != null)
                {
                    rowBot.SetBounds(rx, cyStart, rW, S(42));
                    Control lblNotify = rowBot.Controls["lblNotify"];
                    Control lblAutoStart = rowBot.Controls["lblAutoStart"];
                    int midY = rowBot.Height / 2;
                    if (lblNotify != null)
                    {
                        lblNotify.Location = new Point(0, midY - lblNotify.Height / 2);
                        _togNotify.Location = new Point(lblNotify.Right + S(12), midY - _togNotify.Height / 2);
                    }
                    _togAutoStart.Location = new Point(rW - _togAutoStart.Width, midY - _togAutoStart.Height / 2);
                    if (lblAutoStart != null)
                    {
                        lblAutoStart.Location = new Point(_togAutoStart.Left - S(12) - lblAutoStart.Width, midY - lblAutoStart.Height / 2);
                    }
                    cyStart += rowBot.Height;
                }

                _companionCard.SetBounds(0, y, availW, cyStart + S(6));
            }
            finally
            {
                _layingOutOverview = false;
            }
        }

        private void ApplySafeSplitterDistance()
        {
            if (_logSplit == null || _logSplit.IsDisposed)
            {
                return;
            }
            int minTarget = S(120);
            int available = _logSplit.Height - _logSplit.SplitterWidth;
            if (available > minTarget * 2)
            {
                try
                {
                    _logSplit.Panel1MinSize = minTarget;
                    _logSplit.Panel2MinSize = minTarget;
                    int desired = (int)(available * 0.45);
                    _logSplit.SplitterDistance = Math.Max(minTarget, Math.Min(available - minTarget, desired));
                }
                catch
                {
                }
            }
        }

        private void LayoutGameCards()
        {
            if (_layingOutGameCards || IsDisposed || _gamesGrid == null || _gameCards.Count == 0)
            {
                return;
            }
            _layingOutGameCards = true;
            try
            {
                int sbReserve = SystemInformation.VerticalScrollBarWidth + S(4);
                int availW = Math.Max(S(320), _gamesGrid.ClientSize.Width - sbReserve);
                int gap = S(12);
                int cols = availW >= S(820) ? 5 : 4;
                int cardW = Math.Max(S(120), (availW - gap * (cols - 1)) / cols);
                int cardH = (int)Math.Round(cardW * 1.32) + S(46);

                _gamesGrid.SuspendLayout();
                for (int i = 0; i < _gameCards.Count; i++)
                {
                    GameCoverCard card = _gameCards[i];
                    if (card.Width != cardW || card.Height != cardH)
                    {
                        card.Size = new Size(cardW, cardH);
                    }
                    int rightMargin = ((i % cols) == (cols - 1)) ? 0 : gap;
                    card.Margin = new Padding(0, 0, rightMargin, gap);
                }
                _gamesGrid.ResumeLayout(true);
            }
            finally
            {
                _layingOutGameCards = false;
            }
        }

        private void ResizeListColumns()
        {
            int sbPad = S(2);
            if (_lvHistory != null && _lvHistory.Columns.Count == 5 && _lvHistory.ClientSize.Width > S(300))
            {
                int usable = _lvHistory.ClientSize.Width - sbPad;
                int c0 = S(156);
                int c1 = S(124);
                int c2 = S(126);
                int c3 = S(74);
                int c4 = Math.Max(S(140), usable - c0 - c1 - c2 - c3);
                _lvHistory.Columns[0].Width = c0;
                _lvHistory.Columns[1].Width = c1;
                _lvHistory.Columns[2].Width = c2;
                _lvHistory.Columns[3].Width = c3;
                _lvHistory.Columns[4].Width = c4;
            }
            LayoutGameCards();
        }

        private void SelectStopMode(string mode)
        {
            bool isKeep = string.Equals(mode, AppConfig.StopModeKeepWindowClick, StringComparison.OrdinalIgnoreCase);
            _cardModeSilent.Selected = !isKeep;
            _cardModeKeep.Selected = isKeep;
            _togRestoreWindow.Enabled = isKeep;
            _stepWaitIdle.Enabled = isKeep;
            LayoutOverviewCards();
            if (!_suppressUiEvents)
            {
                _config.StopMode = isKeep ? AppConfig.StopModeKeepWindowClick : AppConfig.StopModeSilentExit;
                _config.Save();
            }
        }

        private void UpdatePresetChips()
        {
            int g = _stepGrace.Value;
            _chip5s.Selected = (g == 5);
            _chip15s.Selected = (g == 15);
            _chip30s.Selected = (g == 30);
        }

        private void LoadConfigToUi()
        {
            _suppressUiEvents = true;
            try
            {
                _togAutoPause.Checked = _config.AutoPauseEnabled;
                _stepGrace.Value = Math.Max(1, Math.Min(600, _config.GracePeriodSeconds));
                _stepPoll.Value = Math.Max(5, Math.Min(60, _config.PollIntervalSeconds));
                _stepWaitIdle.Value = Math.Max(0, Math.Min(30, _config.ClickWaitIdleSeconds));
                _togExitWithDolphin.Checked = _config.ExitWithDolphin;
                _togRestoreWindow.Checked = _config.RestoreWindowStateAfterStop;
                _togNotify.Checked = _config.NotifyOnEvents;
                _togIdleFailsafe.Checked = _config.IdleFailsafeEnabled;
                _stepIdleMin.Value = Math.Max(1, Math.Min(240, _config.IdleFailsafeMinutes));
                _stepIdleMin.Enabled = _config.IdleFailsafeEnabled;
                _togAutoStart.Checked = AutoStartManager.IsEnabled();

                bool isKeep = string.Equals(_config.StopMode, AppConfig.StopModeKeepWindowClick, StringComparison.OrdinalIgnoreCase);
                _cardModeSilent.Selected = !isKeep;
                _cardModeKeep.Selected = isKeep;
                _togRestoreWindow.Enabled = isKeep;
                _stepWaitIdle.Enabled = isKeep;
                UpdatePresetChips();
            }
            finally
            {
                _suppressUiEvents = false;
            }
            RefreshShortcutStatus();
        }

        private void RefreshShortcutStatus()
        {
            string dolphinExe = DolphinStateMonitor.FindInstalledDolphinExe(_config.DolphinInstallDir);
            ShortcutLinkStatus st = ShortcutLinker.GetStatus(Application.ExecutablePath, dolphinExe);
            if (st.TotalFound == 0)
            {
                _shortcutPill.Text = "未发现快捷方式";
                _shortcutPill.SetColors(Color.FromArgb(26, 32, 44), Color.FromArgb(44, 52, 72), UiTheme.TextMuted, UiTheme.TextMuted);
            }
            else if (st.LinkedCount == st.TotalFound)
            {
                _shortcutPill.Text = string.Format("已绑定 {0}/{1}", st.LinkedCount, st.TotalFound);
                _shortcutPill.SetColors(Color.FromArgb(16, 52, 40), Color.FromArgb(64, 52, 211, 153), UiTheme.AccentGreen, UiTheme.AccentGreen);
            }
            else
            {
                _shortcutPill.Text = string.Format("已绑定 {0}/{1}", st.LinkedCount, st.TotalFound);
                _shortcutPill.SetColors(Color.FromArgb(56, 42, 16), Color.FromArgb(72, 251, 191, 36), UiTheme.AccentAmber, UiTheme.AccentAmber);
            }
            LayoutOverviewCards();
        }

        private void OnBindShortcutsClick(object sender, EventArgs e)
        {
            string dolphinExe = DolphinStateMonitor.FindInstalledDolphinExe(_config.DolphinInstallDir);
            string summary;
            bool ok = ShortcutLinker.BindAll(Application.ExecutablePath, dolphinExe, out summary);
            Logger.Info(summary);
            RefreshShortcutStatus();
            MessageBox.Show(this, summary, ok ? "绑定成功" : "绑定提示",
                MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private void OnUnbindShortcutsClick(object sender, EventArgs e)
        {
            string dolphinExe = DolphinStateMonitor.FindInstalledDolphinExe(_config.DolphinInstallDir);
            string summary;
            bool ok = ShortcutLinker.UnbindAll(Application.ExecutablePath, dolphinExe, out summary);
            Logger.Info(summary);
            RefreshShortcutStatus();
            MessageBox.Show(this, summary, ok ? "还原成功" : "还原提示",
                MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private void OnSettingChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents)
            {
                return;
            }
            _config.AutoPauseEnabled = _togAutoPause.Checked;
            _config.GracePeriodSeconds = _stepGrace.Value;
            _config.PollIntervalSeconds = _stepPoll.Value;
            _config.StopMode = _cardModeKeep.Selected ? AppConfig.StopModeKeepWindowClick : AppConfig.StopModeSilentExit;
            _config.ClickWaitIdleSeconds = _stepWaitIdle.Value;
            _config.ExitWithDolphin = _togExitWithDolphin.Checked;
            _config.RestoreWindowStateAfterStop = _togRestoreWindow.Checked;
            _config.NotifyOnEvents = _togNotify.Checked;
            _config.IdleFailsafeEnabled = _togIdleFailsafe.Checked;
            _config.IdleFailsafeMinutes = _stepIdleMin.Value;
            _stepIdleMin.Enabled = _togIdleFailsafe.Checked;
            UpdatePresetChips();
            _config.Save();
        }

        private void OnAutoStartChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents)
            {
                return;
            }
            bool target = _togAutoStart.Checked;
            string err;
            if (!AutoStartManager.SetEnabled(target, Application.ExecutablePath, out err))
            {
                MessageBox.Show(this, "设置开机自启失败:\n" + err, "错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _suppressUiEvents = true;
                _togAutoStart.Checked = AutoStartManager.IsEnabled();
                _suppressUiEvents = false;
            }
            else
            {
                Logger.Info(target ? "已开启开机自启动 (计划任务 DolphinAutoPause)" : "已关闭开机自启动");
            }
        }

        private void OnGameCardToggled(GameCoverCard card)
        {
            if (card != null && card.GameItem != null)
            {
                _config.Save();
            }
        }

        private void OnGameCardRenamed(GameCoverCard card)
        {
            if (card == null || card.GameItem == null)
            {
                return;
            }
            WatchedGameItem item = card.GameItem;
            string current = string.IsNullOrEmpty(item.DisplayName) ? item.ProcessName : item.DisplayName;
            string updated = PromptDarkRename(current, item.ProcessName);
            if (!string.IsNullOrEmpty(updated) && !string.Equals(updated, current, StringComparison.Ordinal))
            {
                item.DisplayName = updated;
                _config.Save();
                card.Invalidate();
            }
        }

        private string PromptDarkRename(string currentName, string procName)
        {
            using (Form dlg = new Form())
            {
                dlg.Text = "重命名游戏";
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.AutoScaleMode = AutoScaleMode.None;
                dlg.MinimizeBox = false;
                dlg.MaximizeBox = false;
                dlg.ShowInTaskbar = false;
                dlg.ClientSize = new Size(S(380), S(156));
                dlg.BackColor = UiTheme.BgCanvas;
                dlg.ForeColor = UiTheme.TextPrimary;
                dlg.Font = new Font("Microsoft YaHei UI", 9F);
                dlg.HandleCreated += delegate(object s, EventArgs e)
                {
                    UiTheme.ApplyModernTitleBar(dlg.Handle);
                };

                Label lbl = new Label();
                lbl.Text = "进程：" + procName;
                lbl.Font = new Font("Consolas", 8.5F);
                lbl.ForeColor = UiTheme.TextMuted;
                lbl.AutoSize = false;
                lbl.SetBounds(S(20), S(16), S(340), S(20));

                RoundedCardPanel inputWrap = new RoundedCardPanel();
                inputWrap.CornerRadius = S(8);
                inputWrap.FillColor = UiTheme.BgInput;
                inputWrap.BorderColor = UiTheme.BorderSubtle;
                inputWrap.TopHighlight = false;
                inputWrap.SetBounds(S(20), S(44), S(340), S(38));

                TextBox tb = new TextBox();
                tb.BorderStyle = BorderStyle.None;
                tb.BackColor = UiTheme.BgInput;
                tb.ForeColor = UiTheme.TextPrimary;
                tb.Font = new Font("Microsoft YaHei UI", 9.5F);
                tb.Text = currentName;
                tb.SetBounds(S(12), S(9), S(316), S(22));
                inputWrap.Controls.Add(tb);

                PillButton btnCancel = new PillButton();
                btnCancel.Text = "取消";
                btnCancel.Variant = PillButtonVariant.Secondary;
                btnCancel.CornerRadius = S(8);
                btnCancel.SetBounds(S(202), S(102), S(74), S(34));
                btnCancel.Click += delegate(object s, EventArgs e)
                {
                    dlg.DialogResult = DialogResult.Cancel;
                    dlg.Close();
                };

                PillButton btnSave = new PillButton();
                btnSave.Text = "保存";
                btnSave.Variant = PillButtonVariant.PrimaryCyan;
                btnSave.CornerRadius = S(8);
                btnSave.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
                btnSave.SetBounds(S(284), S(102), S(76), S(34));
                btnSave.Click += delegate(object s, EventArgs e)
                {
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                };

                tb.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Enter)
                    {
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                    else if (e.KeyCode == Keys.Escape)
                    {
                        dlg.DialogResult = DialogResult.Cancel;
                        dlg.Close();
                    }
                };

                dlg.Controls.Add(lbl);
                dlg.Controls.Add(inputWrap);
                dlg.Controls.Add(btnCancel);
                dlg.Controls.Add(btnSave);
                dlg.Shown += delegate(object s, EventArgs e)
                {
                    tb.Focus();
                    tb.SelectAll();
                };

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    return tb.Text.Trim();
                }
                return null;
            }
        }

        private void OnGameCardRemoved(GameCoverCard card)
        {
            if (card == null || card.GameItem == null)
            {
                return;
            }
            WatchedGameItem item = card.GameItem;
            _config.WatchedGames.Remove(item);
            if (!string.IsNullOrEmpty(item.ProcessName) &&
                !_config.ExcludedProcesses.Exists(delegate(string s)
                {
                    return string.Equals(s, item.ProcessName, StringComparison.OrdinalIgnoreCase);
                }))
            {
                _config.ExcludedProcesses.Add(item.ProcessName);
            }
            _config.Save();
            RefreshGamesList(_engine.GetSnapshot().RunningGameNames);
        }

        private void OnAddRunningProcess(object sender, EventArgs e)
        {
            using (ProcessPickerDialog dlg = new ProcessPickerDialog())
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedProcess != null)
                {
                    string procName = GameScanner.NormalizeProcessName(dlg.SelectedProcess.ProcessName);
                    string display = string.IsNullOrEmpty(dlg.SelectedProcess.WindowTitle)
                        ? procName
                        : dlg.SelectedProcess.WindowTitle;
                    AddCustomGame(procName, display);
                }
            }
        }

        private void OnAddExeFile(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "可执行文件 (*.exe)|*.exe";
                ofd.Title = "选择游戏主程序 (.exe)";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    string procName = GameScanner.NormalizeProcessName(ofd.FileName);
                    AddCustomGame(procName, procName);
                }
            }
        }

        private void AddCustomGame(string procName, string displayName)
        {
            if (string.IsNullOrEmpty(procName))
            {
                return;
            }
            for (int i = 0; i < _config.WatchedGames.Count; i++)
            {
                if (string.Equals(_config.WatchedGames[i].ProcessName, procName, StringComparison.OrdinalIgnoreCase))
                {
                    _config.WatchedGames[i].Enabled = true;
                    _config.Save();
                    RefreshGamesList(_engine.GetSnapshot().RunningGameNames);
                    return;
                }
            }
            _config.ExcludedProcesses.RemoveAll(delegate(string s)
            {
                return string.Equals(s, procName, StringComparison.OrdinalIgnoreCase);
            });
            _config.WatchedGames.Insert(0, new WatchedGameItem(procName, displayName, "自定义", true));
            _config.Save();
            Logger.Info(string.Format("已添加监测游戏: {0} ({1})", displayName, procName));
            RefreshGamesList(_engine.GetSnapshot().RunningGameNames);
        }

        private void OnRunDiagnosticsClick(object sender, EventArgs e)
        {
            ThreadPool.QueueUserWorkItem(delegate(object unused)
            {
                string report = SelfTest.RunLiveDiagnostics(_config, _monitor);
                Logger.Info("已执行实时诊断自检");
                BeginInvoke(new Action(delegate()
                {
                    MessageBox.Show(this, report, "诊断自检结果", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }));
            });
        }

        private static bool IsPresetSource(string source)
        {
            return string.Equals(source, "预设", StringComparison.OrdinalIgnoreCase)
                || string.Equals(source, "热门网游预设", StringComparison.OrdinalIgnoreCase);
        }

        private void RefreshGamesList(List<string> runningNames)
        {
            HashSet<string> runningSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (runningNames != null)
            {
                for (int i = 0; i < runningNames.Count; i++)
                {
                    runningSet.Add(runningNames[i]);
                }
            }

            List<WatchedGameItem> filtered = new List<WatchedGameItem>();
            for (int i = 0; i < _config.WatchedGames.Count; i++)
            {
                WatchedGameItem item = _config.WatchedGames[i];
                if (item == null)
                {
                    continue;
                }
                bool isPreset = IsPresetSource(item.Source);
                if (_gameFilterMode == 0 && isPreset)
                {
                    continue;
                }
                if (_gameFilterMode == 2 && !isPreset)
                {
                    continue;
                }

                string display = string.IsNullOrEmpty(item.DisplayName) ? item.ProcessName : item.DisplayName;
                if (!string.IsNullOrEmpty(_gameFilter))
                {
                    bool match = display.ToLowerInvariant().Contains(_gameFilter)
                              || item.ProcessName.ToLowerInvariant().Contains(_gameFilter)
                              || (item.Source ?? string.Empty).ToLowerInvariant().Contains(_gameFilter);
                    if (!match)
                    {
                        continue;
                    }
                }
                filtered.Add(item);
            }

            // Sort: running first, then items with local cover art, then installed over presets.
            filtered.Sort(delegate(WatchedGameItem a, WatchedGameItem b)
            {
                string da = string.IsNullOrEmpty(a.DisplayName) ? a.ProcessName : a.DisplayName;
                string db = string.IsNullOrEmpty(b.DisplayName) ? b.ProcessName : b.DisplayName;
                bool ra = runningSet.Contains(da) || runningSet.Contains(a.ProcessName);
                bool rb = runningSet.Contains(db) || runningSet.Contains(b.ProcessName);
                if (ra != rb) return ra ? -1 : 1;

                bool pa = IsPresetSource(a.Source);
                bool pb = IsPresetSource(b.Source);
                if (pa != pb) return pa ? 1 : -1;

                bool ca = !string.IsNullOrEmpty(a.CoverPath);
                bool cb = !string.IsNullOrEmpty(b.CoverPath);
                if (ca != cb) return ca ? -1 : 1;

                return string.Compare(da, db, StringComparison.CurrentCultureIgnoreCase);
            });

            _gamesGrid.SuspendLayout();
            try
            {
                for (int i = 0; i < _gameCards.Count; i++)
                {
                    _gameCards[i].Dispose();
                }
                _gameCards.Clear();
                _gamesGrid.Controls.Clear();

                for (int i = 0; i < filtered.Count; i++)
                {
                    WatchedGameItem item = filtered[i];
                    string display = string.IsNullOrEmpty(item.DisplayName) ? item.ProcessName : item.DisplayName;
                    bool isRunning = runningSet.Contains(display) || runningSet.Contains(item.ProcessName);

                    GameCoverCard card = new GameCoverCard(_scale, item);
                    card.IsRunning = isRunning;
                    card.ToggleRequested += OnGameCardToggled;
                    card.RenameRequested += OnGameCardRenamed;
                    card.RemoveRequested += OnGameCardRemoved;
                    _gameCards.Add(card);
                    _gamesGrid.Controls.Add(card);
                }
            }
            finally
            {
                _gamesGrid.ResumeLayout(true);
            }

            LayoutGameCards();

            _navGames.CountText = _config.WatchedGames.Count.ToString();
            _navGames.Invalidate();
            _gamesCountPill.Text = filtered.Count == _config.WatchedGames.Count
                ? _config.WatchedGames.Count.ToString()
                : string.Format("{0}/{1}", filtered.Count, _config.WatchedGames.Count);
        }

        private void RefreshHistoryList()
        {
            _lvHistory.BeginUpdate();
            try
            {
                _lvHistory.Items.Clear();
                for (int i = 0; i < _config.History.Count; i++)
                {
                    PauseHistoryEntry h = _config.History[i];
                    ListViewItem lvi = new ListViewItem(h.Timestamp);
                    lvi.SubItems.Add(h.GameName);
                    lvi.SubItems.Add(h.TriggerReason);
                    lvi.SubItems.Add(h.Success ? "成功" : "失败");
                    lvi.SubItems.Add(h.Message);
                    lvi.ForeColor = h.Success ? UiTheme.TextPrimary : UiTheme.AccentCoralHover;
                    _lvHistory.Items.Add(lvi);
                }
            }
            finally
            {
                _lvHistory.EndUpdate();
            }
            _navLogs.CountText = _config.History.Count.ToString();
            _navLogs.Invalidate();
        }

        private void LoadExistingLogs()
        {
            string[] lines = Logger.GetRecentLines();
            if (lines.Length == 0)
            {
                return;
            }
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                sb.AppendLine(lines[i]);
            }
            _txtLogs.Text = sb.ToString();
            _txtLogs.SelectionStart = _txtLogs.TextLength;
            _txtLogs.ScrollToCaret();
        }

        private void OnLogLineAdded(string line)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            try
            {
                BeginInvoke(new Action(delegate()
                {
                    if (_txtLogs.TextLength > 60000)
                    {
                        _txtLogs.Text = _txtLogs.Text.Substring(_txtLogs.TextLength - 30000);
                    }
                    _txtLogs.AppendText(line + Environment.NewLine);
                    _txtLogs.SelectionStart = _txtLogs.TextLength;
                    _txtLogs.ScrollToCaret();
                }));
            }
            catch
            {
            }
        }

        private void OnEngineStatusChanged(EngineStatusSnapshot snap)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            try
            {
                BeginInvoke(new Action(delegate()
                {
                    UpdateStatus(snap);
                }));
            }
            catch
            {
            }
        }

        private void UpdateStatus(EngineStatusSnapshot snap)
        {
            if (snap == null)
            {
                return;
            }

            string stateText = snap.Dolphin.GetStateDisplayText();
            _statusPill.Text = stateText;
            _lblSidebarState.Text = stateText;

            switch (snap.Dolphin.State)
            {
                case DolphinState.NotRunning:
                    _statusPill.SetColors(Color.FromArgb(30, 35, 48), Color.FromArgb(50, 58, 76), UiTheme.TextSecondary, UiTheme.TextMuted);
                    _sidebarDotColor = UiTheme.TextMuted;
                    break;
                case DolphinState.Idle:
                    _statusPill.SetColors(Color.FromArgb(16, 44, 62), Color.FromArgb(56, 56, 189, 248), UiTheme.AccentCyan, UiTheme.AccentCyan);
                    _sidebarDotColor = UiTheme.AccentCyan;
                    break;
                case DolphinState.Connecting:
                    _statusPill.SetColors(Color.FromArgb(58, 44, 16), Color.FromArgb(72, 251, 191, 36), UiTheme.AccentAmber, UiTheme.AccentAmber);
                    _sidebarDotColor = UiTheme.AccentAmber;
                    break;
                case DolphinState.Accelerating:
                    _statusPill.SetColors(Color.FromArgb(14, 52, 40), Color.FromArgb(72, 52, 211, 153), UiTheme.AccentGreen, UiTheme.AccentGreen);
                    _sidebarDotColor = UiTheme.AccentGreen;
                    break;
                case DolphinState.Stopping:
                    _statusPill.SetColors(Color.FromArgb(58, 22, 34), Color.FromArgb(72, 244, 63, 94), UiTheme.AccentCoralHover, UiTheme.AccentCoral);
                    _sidebarDotColor = UiTheme.AccentCoral;
                    break;
            }
            _sidebarDot.Invalidate();

            _lblPauseMeta.Text = string.Format("累计暂停 {0} 次", _config.TotalAutoPauseCount);

            string detailMsg = string.Empty;
            Color detailColor = UiTheme.TextSecondary;
            if (snap.State == EngineState.InGame && snap.RunningGameNames.Count > 0)
            {
                detailMsg = "运行中 · " + string.Join(", ", snap.RunningGameNames.ToArray());
                detailColor = UiTheme.AccentGreen;
            }
            else if (snap.State == EngineState.Countdown
                || snap.State == EngineState.Stopping
                || snap.State == EngineState.WaitingForGame
                || snap.State == EngineState.BlockedOrError)
            {
                detailMsg = snap.LastMessage;
                detailColor = snap.State == EngineState.BlockedOrError ? UiTheme.AccentAmber : UiTheme.TextPrimary;
            }
            else if (snap.State == EngineState.Disabled)
            {
                detailMsg = "自动暂停已关闭";
            }

            bool msgChanged = (_lblEngineMsg.Text != detailMsg);
            _lblEngineMsg.Text = detailMsg;
            _lblEngineMsg.ForeColor = detailColor;

            bool isCountdown = snap.State == EngineState.Countdown && snap.CountdownTotal > 0;
            bool countdownVisibilityChanged = _countdownBar.Visible != isCountdown;
            _countdownBar.Visible = isCountdown;
            _btnCancelCountdown.Visible = isCountdown;
            if (isCountdown)
            {
                _countdownBar.Maximum = snap.CountdownTotal;
                _countdownBar.Value = Math.Max(0, Math.Min(snap.CountdownTotal, snap.CountdownRemaining));
            }
            if (countdownVisibilityChanged || msgChanged)
            {
                LayoutOverviewCards();
            }

            _btnManualStop.Enabled = !_engine.StopInProgress && snap.Dolphin.IsRunning &&
                (snap.Dolphin.State == DolphinState.Accelerating || snap.Dolphin.State == DolphinState.Connecting);

            UpdateRunningBadgesInList(snap.RunningGameNames);
            if (_lvHistory.Items.Count != _config.History.Count)
            {
                RefreshHistoryList();
            }

            bool isKeep = string.Equals(_config.StopMode, AppConfig.StopModeKeepWindowClick, StringComparison.OrdinalIgnoreCase);
            if (_togAutoPause.Checked != _config.AutoPauseEnabled
                || _togExitWithDolphin.Checked != _config.ExitWithDolphin
                || _cardModeKeep.Selected != isKeep)
            {
                bool modeChanged = _cardModeKeep.Selected != isKeep;
                _suppressUiEvents = true;
                _togAutoPause.Checked = _config.AutoPauseEnabled;
                _togExitWithDolphin.Checked = _config.ExitWithDolphin;
                _cardModeSilent.Selected = !isKeep;
                _cardModeKeep.Selected = isKeep;
                _togRestoreWindow.Enabled = isKeep;
                _stepWaitIdle.Enabled = isKeep;
                _suppressUiEvents = false;
                if (modeChanged)
                {
                    LayoutOverviewCards();
                }
            }
        }

        private void UpdateRunningBadgesInList(List<string> runningNames)
        {
            HashSet<string> runningSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (runningNames != null)
            {
                for (int i = 0; i < runningNames.Count; i++)
                {
                    runningSet.Add(runningNames[i]);
                }
            }

            for (int i = 0; i < _gameCards.Count; i++)
            {
                GameCoverCard card = _gameCards[i];
                WatchedGameItem item = card.GameItem;
                if (item == null)
                {
                    continue;
                }
                string display = string.IsNullOrEmpty(item.DisplayName) ? item.ProcessName : item.DisplayName;
                bool isRunning = runningSet.Contains(display) || runningSet.Contains(item.ProcessName);
                card.IsRunning = isRunning;
            }
        }
    }
}
