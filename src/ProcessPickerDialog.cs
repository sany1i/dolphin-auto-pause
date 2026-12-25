using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DolphinAutoPause
{
    public class ProcessPickerDialog : Form
    {
        private readonly float _scale;
        private DarkSearchBox _searchBox;
        private RoundedCardPanel _listCard;
        private DarkListView _listView;
        private List<CandidateProcessInfo> _allProcesses = new List<CandidateProcessInfo>();
        public CandidateProcessInfo SelectedProcess { get; private set; }

        public ProcessPickerDialog()
        {
            _scale = Win32.GetSystemDpiScale();

            Text = "从当前运行进程添加游戏";
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(800), S(520));
            MinimumSize = new Size(S(600), S(380));
            BackColor = UiTheme.BgCanvas;
            ForeColor = UiTheme.TextPrimary;
            Font = new Font("Microsoft YaHei UI", 9F);
            MinimizeBox = false;
            MaximizeBox = true;
            ShowInTaskbar = false;

            BuildLayout();
            LoadProcesses();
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

        private void BuildLayout()
        {
            Panel root = new Panel();
            root.Dock = DockStyle.Fill;
            root.BackColor = UiTheme.BgCanvas;
            root.Padding = new Padding(S(16), S(14), S(16), S(14));

            // Top search row
            Panel topBar = new Panel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = S(44);
            topBar.Padding = new Padding(0, 0, 0, S(10));
            topBar.BackColor = UiTheme.BgCanvas;

            _searchBox = new DarkSearchBox(_scale, "搜索进程名、窗口标题或路径...");
            _searchBox.Dock = DockStyle.Fill;
            _searchBox.SearchTextChanged += delegate(object s, EventArgs e) { ApplyFilter(); };

            Panel gap = new Panel();
            gap.Dock = DockStyle.Right;
            gap.Width = S(8);
            gap.BackColor = UiTheme.BgCanvas;

            PillButton btnRefresh = new PillButton();
            btnRefresh.Text = "刷新列表";
            btnRefresh.Variant = PillButtonVariant.Secondary;
            btnRefresh.CornerRadius = S(8);
            btnRefresh.Font = new Font("Microsoft YaHei UI", 8.6F);
            btnRefresh.Dock = DockStyle.Right;
            btnRefresh.Width = S(86);
            btnRefresh.Click += delegate(object s, EventArgs e) { LoadProcesses(); };

            topBar.Controls.Add(_searchBox);
            topBar.Controls.Add(gap);
            topBar.Controls.Add(btnRefresh);

            // Bottom button row
            Panel bottomBar = new Panel();
            bottomBar.Dock = DockStyle.Bottom;
            bottomBar.Height = S(48);
            bottomBar.Padding = new Padding(0, S(12), 0, 0);
            bottomBar.BackColor = UiTheme.BgCanvas;

            FlowLayoutPanel btnFlow = new FlowLayoutPanel();
            btnFlow.Dock = DockStyle.Right;
            btnFlow.FlowDirection = FlowDirection.RightToLeft;
            btnFlow.AutoSize = true;
            btnFlow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnFlow.WrapContents = false;

            PillButton btnAdd = new PillButton();
            btnAdd.Text = "添加选中";
            btnAdd.Variant = PillButtonVariant.PrimaryCyan;
            btnAdd.CornerRadius = S(8);
            btnAdd.Font = new Font("Microsoft YaHei UI", 8.8F, FontStyle.Bold);
            btnAdd.Size = new Size(S(98), S(34));
            btnAdd.Margin = new Padding(S(8), 0, 0, 0);
            btnAdd.Click += delegate(object s, EventArgs e) { ConfirmSelection(); };

            PillButton btnCancel = new PillButton();
            btnCancel.Text = "取消";
            btnCancel.Variant = PillButtonVariant.Secondary;
            btnCancel.CornerRadius = S(8);
            btnCancel.Font = new Font("Microsoft YaHei UI", 8.8F);
            btnCancel.Size = new Size(S(82), S(34));
            btnCancel.Margin = new Padding(0);
            btnCancel.Click += delegate(object s, EventArgs e)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            btnFlow.Controls.Add(btnAdd);
            btnFlow.Controls.Add(btnCancel);
            bottomBar.Controls.Add(btnFlow);

            // List card
            _listCard = new RoundedCardPanel();
            _listCard.Dock = DockStyle.Fill;
            _listCard.CornerRadius = S(12);
            _listCard.FillColor = UiTheme.BgInput;
            _listCard.Padding = new Padding(S(2), S(2), S(2), S(2));

            _listView = new DarkListView(_scale, S(34));
            _listView.Dock = DockStyle.Fill;
            _listView.MonoColumnIndex = 0;
            _listView.Columns.Add("进程名", S(190));
            _listView.Columns.Add("窗口标题", S(230));
            _listView.Columns.Add("路径", S(340));
            _listView.DoubleClick += delegate(object s, EventArgs e) { ConfirmSelection(); };
            _listCard.Controls.Add(_listView);

            root.Controls.Add(_listCard);
            root.Controls.Add(topBar);
            root.Controls.Add(bottomBar);
            Controls.Add(root);
        }

        private void LoadProcesses()
        {
            _allProcesses = GameScanner.GetCandidateProcesses();
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string kw = _searchBox != null ? _searchBox.SearchText.Trim().ToLowerInvariant() : string.Empty;
            _listView.BeginUpdate();
            try
            {
                _listView.Items.Clear();
                for (int i = 0; i < _allProcesses.Count; i++)
                {
                    CandidateProcessInfo p = _allProcesses[i];
                    if (!string.IsNullOrEmpty(kw))
                    {
                        bool match = p.ProcessName.ToLowerInvariant().Contains(kw)
                                  || p.WindowTitle.ToLowerInvariant().Contains(kw)
                                  || p.FilePath.ToLowerInvariant().Contains(kw);
                        if (!match)
                        {
                            continue;
                        }
                    }
                    ListViewItem lvi = new ListViewItem(p.ProcessName);
                    lvi.SubItems.Add(p.WindowTitle);
                    lvi.SubItems.Add(p.FilePath);
                    lvi.Tag = p;
                    _listView.Items.Add(lvi);
                }
            }
            finally
            {
                _listView.EndUpdate();
            }
        }

        private void ConfirmSelection()
        {
            if (_listView.SelectedItems.Count == 0)
            {
                MessageBox.Show(this, "请先选择一个进程。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SelectedProcess = _listView.SelectedItems[0].Tag as CandidateProcessInfo;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
