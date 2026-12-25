using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DolphinAutoPause
{
    public static class UiTheme
    {
        public static readonly Color BgCanvas = Color.FromArgb(11, 13, 18);
        public static readonly Color BgSidebar = Color.FromArgb(16, 19, 26);
        public static readonly Color BgCard = Color.FromArgb(20, 24, 34);
        public static readonly Color BgCardSelected = Color.FromArgb(18, 33, 52);
        public static readonly Color BgElevated = Color.FromArgb(27, 32, 48);
        public static readonly Color BgElevatedHover = Color.FromArgb(35, 42, 62);
        public static readonly Color BgInput = Color.FromArgb(14, 17, 24);
        public static readonly Color BorderSubtle = Color.FromArgb(34, 40, 58);
        public static readonly Color BorderHairline = Color.FromArgb(29, 35, 51);
        public static readonly Color BorderFocus = Color.FromArgb(56, 189, 248);

        public static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        public static readonly Color TextSecondary = Color.FromArgb(148, 163, 184);
        public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);

        public static readonly Color AccentCyan = Color.FromArgb(56, 189, 248);
        public static readonly Color AccentGreen = Color.FromArgb(52, 211, 153);
        public static readonly Color AccentAmber = Color.FromArgb(251, 191, 36);
        public static readonly Color AccentCoral = Color.FromArgb(244, 63, 94);
        public static readonly Color AccentCoralHover = Color.FromArgb(251, 113, 133);

        public static readonly Color RowNormalA = Color.FromArgb(14, 17, 24);
        public static readonly Color RowNormalB = Color.FromArgb(17, 21, 32);
        public static readonly Color RowHover = Color.FromArgb(22, 28, 43);
        public static readonly Color RowSelected = Color.FromArgb(25, 39, 61);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string pszSubAppName, string pszSubIdList);

        public static void ApplyDarkScrollbar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }
            try
            {
                SetWindowTheme(hwnd, "DarkMode_Explorer", null);
            }
            catch
            {
            }
        }

        public static void ApplyModernTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }
            Win32.EnableDarkTitleBar(hwnd);
            try
            {
                // DWMWA_CAPTION_COLOR = 35 (COLORREF = 0x00BBGGRR for #0B0D12 -> 0x00120D0B)
                int captionColor = 0x00120D0B;
                Win32.DwmSetWindowAttribute(hwnd, 35, ref captionColor, sizeof(int));
            }
            catch
            {
            }
            try
            {
                // DWMWA_TEXT_COLOR = 36 (COLORREF = 0x00BBGGRR for #F1F5F9 -> 0x00F9F5F1)
                int textColor = 0x00F9F5F1;
                Win32.DwmSetWindowAttribute(hwnd, 36, ref textColor, sizeof(int));
            }
            catch
            {
            }
            try
            {
                // DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2
                int cornerPref = 2;
                Win32.DwmSetWindowAttribute(hwnd, 33, ref cornerPref, sizeof(int));
            }
            catch
            {
            }
            try
            {
                // DWMWA_BORDER_COLOR = 34 (COLORREF for #22283A -> 0x003A2822)
                int borderColor = 0x003A2822;
                Win32.DwmSetWindowAttribute(hwnd, 34, ref borderColor, sizeof(int));
            }
            catch
            {
            }
        }

        public static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (rect.Width <= 0f || rect.Height <= 0f)
            {
                return path;
            }
            float maxR = Math.Min(rect.Width, rect.Height) * 0.5f;
            float r = Math.Max(0f, Math.Min(radius, maxR));
            if (r < 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static void DrawBrandLogo(Graphics g, RectangleF bounds)
        {
            SmoothingMode oldSm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            try
            {
                float pad = bounds.Width * 0.06f;
                RectangleF circle = new RectangleF(bounds.X + pad, bounds.Y + pad, bounds.Width - pad * 2f, bounds.Height - pad * 2f);
                using (LinearGradientBrush bg = new LinearGradientBrush(circle, Color.FromArgb(26, 36, 56), Color.FromArgb(14, 19, 30), 45f))
                {
                    g.FillEllipse(bg, circle);
                }
                using (LinearGradientBrush ringBrush = new LinearGradientBrush(circle, AccentCyan, Color.FromArgb(14, 165, 233), 45f))
                using (Pen ring = new Pen(ringBrush, Math.Max(1.6f, bounds.Width * 0.085f)))
                {
                    g.DrawEllipse(ring, circle);
                }

                float barW = bounds.Width * 0.135f;
                float barH = bounds.Height * 0.36f;
                float gap = bounds.Width * 0.11f;
                float cy = bounds.Y + bounds.Height * 0.5f;
                float cx = bounds.X + bounds.Width * 0.5f;
                RectangleF leftBar = new RectangleF(cx - gap * 0.5f - barW, cy - barH * 0.5f, barW, barH);
                RectangleF rightBar = new RectangleF(cx + gap * 0.5f, cy - barH * 0.5f, barW, barH);

                using (GraphicsPath lp = CreateRoundedRect(leftBar, barW * 0.45f))
                using (GraphicsPath rp = CreateRoundedRect(rightBar, barW * 0.45f))
                using (LinearGradientBrush barBr = new LinearGradientBrush(new RectangleF(leftBar.X, leftBar.Y, rightBar.Right - leftBar.X, barH), AccentCoralHover, AccentCoral, 90f))
                {
                    g.FillPath(barBr, lp);
                    g.FillPath(barBr, rp);
                }
            }
            finally
            {
                g.SmoothingMode = oldSm;
            }
        }

        public static void FillParentBackground(Graphics g, Control ctrl)
        {
            Color bg = ctrl.Parent != null ? ctrl.Parent.BackColor : BgCanvas;
            using (SolidBrush br = new SolidBrush(bg))
            {
                g.FillRectangle(br, ctrl.ClientRectangle);
            }
        }
    }

    public class RoundedCardPanel : Panel
    {
        private int _cornerRadius;
        private Color _fillColor;
        private Color _borderColor;
        private bool _topHighlight;

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set { _fillColor = value; BackColor = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        public bool TopHighlight
        {
            get { return _topHighlight; }
            set { _topHighlight = value; Invalidate(); }
        }

        public RoundedCardPanel()
        {
            _cornerRadius = 12;
            _fillColor = UiTheme.BgCard;
            _borderColor = UiTheme.BorderSubtle;
            _topHighlight = true;
            BackColor = UiTheme.BgCard;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            DoubleBuffered = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiTheme.FillParentBackground(e.Graphics, this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float w = Math.Max(1f, Width - 1.5f);
            float h = Math.Max(1f, Height - 1.5f);
            RectangleF rect = new RectangleF(0.5f, 0.5f, w, h);

            using (GraphicsPath path = UiTheme.CreateRoundedRect(rect, _cornerRadius))
            {
                using (SolidBrush fill = new SolidBrush(_fillColor))
                {
                    g.FillPath(fill, path);
                }
                if (_topHighlight && Width > 24 && Height > 24)
                {
                    float inset = Math.Max(4f, _cornerRadius * 0.75f);
                    using (Pen hi = new Pen(Color.FromArgb(14, 255, 255, 255), 1f))
                    {
                        g.DrawLine(hi, rect.X + inset, rect.Y + 1f, rect.Right - inset, rect.Y + 1f);
                    }
                }
                using (Pen border = new Pen(_borderColor, 1f))
                {
                    g.DrawPath(border, path);
                }
            }
        }
    }

    public class StatusPill : Control
    {
        private Color _pillBg;
        private Color _pillBorder;
        private Color _pillText;
        private Color _dotColor;
        private bool _showDot;
        private float _scale;

        public Color PillBg
        {
            get { return _pillBg; }
            set { _pillBg = value; Invalidate(); }
        }

        public Color PillBorder
        {
            get { return _pillBorder; }
            set { _pillBorder = value; Invalidate(); }
        }

        public Color PillText
        {
            get { return _pillText; }
            set { _pillText = value; Invalidate(); }
        }

        public Color DotColor
        {
            get { return _dotColor; }
            set { _dotColor = value; Invalidate(); }
        }

        public bool ShowDot
        {
            get { return _showDot; }
            set { _showDot = value; ResizeToContent(); Invalidate(); }
        }

        public StatusPill(float scale)
        {
            _scale = scale;
            _pillBg = Color.FromArgb(20, 48, 66);
            _pillBorder = Color.FromArgb(40, 56, 189, 248);
            _pillText = UiTheme.AccentCyan;
            _dotColor = UiTheme.AccentCyan;
            _showDot = true;
            Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Size = new Size(S(96), S(26));
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        public void SetColors(Color bg, Color border, Color fg, Color dot)
        {
            _pillBg = bg;
            _pillBorder = border;
            _pillText = fg;
            _dotColor = dot;
            Invalidate();
        }

        public void ResizeToContent()
        {
            Size measured = TextRenderer.MeasureText(Text ?? string.Empty, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int dotSpace = _showDot ? S(14) : 0;
            Width = Math.Max(S(36), measured.Width + S(20) + dotSpace);
            Height = Math.Max(S(24), measured.Height + S(8));
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            ResizeToContent();
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiTheme.FillParentBackground(e.Graphics, this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));
            using (GraphicsPath path = UiTheme.CreateRoundedRect(rect, rect.Height * 0.5f))
            {
                using (SolidBrush br = new SolidBrush(_pillBg))
                {
                    g.FillPath(br, path);
                }
                using (Pen pen = new Pen(_pillBorder, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }

            int textX = S(10);
            if (_showDot)
            {
                float d = S(7);
                float dy = (Height - d) * 0.5f;
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(60, _dotColor)))
                {
                    g.FillEllipse(glow, textX - S(2), dy - S(2), d + S(4), d + S(4));
                }
                using (SolidBrush dot = new SolidBrush(_dotColor))
                {
                    g.FillEllipse(dot, textX, dy, d, d);
                }
                textX += S(14);
            }

            Rectangle textRect = new Rectangle(textX, 0, Math.Max(1, Width - textX - S(8)), Height);
            TextRenderer.DrawText(g, Text ?? string.Empty, Font, textRect, _pillText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    public enum PillButtonVariant
    {
        PrimaryCoral,
        PrimaryCyan,
        Secondary,
        Ghost,
        PresetChip
    }

    public class PillButton : Control
    {
        private PillButtonVariant _variant;
        private int _cornerRadius;
        private bool _selected;
        private bool _hovered;
        private bool _pressed;

        public PillButtonVariant Variant
        {
            get { return _variant; }
            set { _variant = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; Invalidate(); }
        }

        public PillButton()
        {
            _variant = PillButtonVariant.Secondary;
            _cornerRadius = 8;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9F);
            ForeColor = UiTheme.TextPrimary;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.StandardClick | ControlStyles.Selectable, true);
            DoubleBuffered = true;
            Size = new Size(100, 34);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_pressed)
            {
                _pressed = false;
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiTheme.FillParentBackground(e.Graphics, this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill = UiTheme.BgElevated;
            Color border = UiTheme.BorderSubtle;
            Color fg = UiTheme.TextPrimary;
            bool drawBorder = true;

            if (!Enabled)
            {
                fill = Color.FromArgb(24, 29, 41);
                border = Color.FromArgb(36, 43, 60);
                fg = Color.FromArgb(82, 94, 117);
            }
            else
            {
                switch (_variant)
                {
                    case PillButtonVariant.PrimaryCoral:
                        fill = _pressed ? Color.FromArgb(215, 48, 78) : (_hovered ? UiTheme.AccentCoralHover : UiTheme.AccentCoral);
                        drawBorder = false;
                        fg = Color.White;
                        break;
                    case PillButtonVariant.PrimaryCyan:
                        fill = _pressed ? Color.FromArgb(14, 165, 233) : (_hovered ? Color.FromArgb(103, 207, 255) : UiTheme.AccentCyan);
                        drawBorder = false;
                        fg = Color.FromArgb(8, 15, 26);
                        break;
                    case PillButtonVariant.Secondary:
                        fill = _pressed ? Color.FromArgb(22, 27, 40) : (_hovered ? UiTheme.BgElevatedHover : UiTheme.BgElevated);
                        border = _hovered ? Color.FromArgb(62, 74, 102) : UiTheme.BorderSubtle;
                        fg = UiTheme.TextPrimary;
                        break;
                    case PillButtonVariant.Ghost:
                        fill = _pressed ? Color.FromArgb(26, 33, 48) : (_hovered ? Color.FromArgb(24, 30, 44) : Color.Transparent);
                        border = _hovered ? UiTheme.BorderSubtle : Color.FromArgb(0, 0, 0, 0);
                        drawBorder = _hovered;
                        fg = _hovered ? UiTheme.TextPrimary : UiTheme.TextSecondary;
                        break;
                    case PillButtonVariant.PresetChip:
                        if (_selected)
                        {
                            fill = Color.FromArgb(20, 46, 68);
                            border = UiTheme.AccentCyan;
                            fg = UiTheme.AccentCyan;
                        }
                        else
                        {
                            fill = _pressed ? Color.FromArgb(22, 27, 40) : (_hovered ? UiTheme.BgElevatedHover : UiTheme.BgInput);
                            border = _hovered ? Color.FromArgb(62, 74, 102) : UiTheme.BorderSubtle;
                            fg = _hovered ? UiTheme.TextPrimary : UiTheme.TextSecondary;
                        }
                        break;
                }
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, Math.Max(1f, Width - 1.5f), Math.Max(1f, Height - 1.5f));
            using (GraphicsPath path = UiTheme.CreateRoundedRect(rect, _cornerRadius))
            {
                if (fill.A > 0)
                {
                    using (SolidBrush br = new SolidBrush(fill))
                    {
                        g.FillPath(br, path);
                    }
                }
                if (drawBorder && border.A > 0)
                {
                    using (Pen pen = new Pen(border, 1f))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            TextRenderer.DrawText(g, Text ?? string.Empty, Font, ClientRectangle, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    public class ToggleSwitch : Control
    {
        private bool _checked;
        private bool _hovered;
        private float _scale;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    EventHandler handler = CheckedChanged;
                    if (handler != null)
                    {
                        handler(this, EventArgs.Empty);
                    }
                }
            }
        }

        public ToggleSwitch(float scale)
        {
            _scale = scale;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            DoubleBuffered = true;
            Size = new Size(S(44), S(24));
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled)
            {
                Checked = !Checked;
            }
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                Checked = !Checked;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiTheme.FillParentBackground(e.Graphics, this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float pad = 1f;
            RectangleF track = new RectangleF(pad, pad, Width - pad * 2f, Height - pad * 2f);
            float r = track.Height * 0.5f;

            Color trackColor;
            Color thumbColor = Color.FromArgb(248, 250, 252);
            if (!Enabled)
            {
                trackColor = _checked ? Color.FromArgb(28, 72, 98) : Color.FromArgb(28, 34, 48);
                thumbColor = Color.FromArgb(148, 163, 184);
            }
            else if (_checked)
            {
                trackColor = _hovered ? Color.FromArgb(103, 207, 255) : UiTheme.AccentCyan;
            }
            else
            {
                trackColor = _hovered ? Color.FromArgb(52, 62, 86) : Color.FromArgb(38, 46, 66);
            }

            using (GraphicsPath tp = UiTheme.CreateRoundedRect(track, r))
            {
                using (SolidBrush br = new SolidBrush(trackColor))
                {
                    g.FillPath(br, tp);
                }
                if (!_checked && Enabled)
                {
                    using (Pen pen = new Pen(Color.FromArgb(58, 70, 96), 1f))
                    {
                        g.DrawPath(pen, tp);
                    }
                }
            }

            float inset = Math.Max(2.5f, S(3));
            float thumbSize = track.Height - inset * 2f;
            float thumbX = _checked ? (track.Right - inset - thumbSize) : (track.X + inset);
            float thumbY = track.Y + inset;

            if (Enabled && _hovered)
            {
                using (SolidBrush ring = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
                {
                    g.FillEllipse(ring, thumbX - 2f, thumbY - 2f, thumbSize + 4f, thumbSize + 4f);
                }
            }
            using (SolidBrush tb = new SolidBrush(thumbColor))
            {
                g.FillEllipse(tb, thumbX, thumbY, thumbSize, thumbSize);
            }
        }
    }

    public class DarkStepper : Control
    {
        private int _minimum = 0;
        private int _maximum = 100;
        private int _value = 0;
        private int _step = 1;
        private string _unitText = string.Empty;
        private bool _hovered;
        private int _hoverZone; // -1 = minus, 0 = none, 1 = plus
        private float _scale;

        public event EventHandler ValueChanged;

        public int Minimum
        {
            get { return _minimum; }
            set { _minimum = value; Value = _value; }
        }

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = value; Value = _value; }
        }

        public int Step
        {
            get { return _step; }
            set { _step = Math.Max(1, value); }
        }

        public string UnitText
        {
            get { return _unitText; }
            set { _unitText = value ?? string.Empty; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(_minimum, Math.Min(_maximum, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    Invalidate();
                    EventHandler handler = ValueChanged;
                    if (handler != null)
                    {
                        handler(this, EventArgs.Empty);
                    }
                }
            }
        }

        public DarkStepper(float scale)
        {
            _scale = scale;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            DoubleBuffered = true;
            Size = new Size(S(112), S(30));
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        private int ZoneWidth()
        {
            return Math.Min(S(30), Math.Max(S(24), Width / 3));
        }

        private int HitZone(int x)
        {
            int zw = ZoneWidth();
            if (x < zw) return -1;
            if (x > Width - zw) return 1;
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            _hovered = true;
            int z = HitZone(e.X);
            if (z != _hoverZone)
            {
                _hoverZone = z;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _hoverZone = 0;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                Focus();
                int z = HitZone(e.X);
                if (z < 0)
                {
                    Value = _value - _step;
                }
                else if (z > 0)
                {
                    Value = _value + _step;
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Enabled)
            {
                if (e.Delta > 0)
                {
                    Value = _value + _step;
                }
                else if (e.Delta < 0)
                {
                    Value = _value - _step;
                }
            }
            base.OnMouseWheel(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiTheme.FillParentBackground(e.Graphics, this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color borderColor = Enabled && _hovered ? UiTheme.BorderFocus : UiTheme.BorderSubtle;
            Color bg = Enabled ? UiTheme.BgInput : Color.FromArgb(18, 22, 32);

            using (GraphicsPath path = UiTheme.CreateRoundedRect(rect, S(8)))
            {
                using (SolidBrush br = new SolidBrush(bg))
                {
                    g.FillPath(br, path);
                }

                int zw = ZoneWidth();
                if (Enabled && _hoverZone != 0)
                {
                    g.SetClip(path);
                    RectangleF zRect = _hoverZone < 0
                        ? new RectangleF(0f, 0f, zw, Height)
                        : new RectangleF(Width - zw, 0f, zw, Height);
                    using (SolidBrush hb = new SolidBrush(Color.FromArgb(30, 56, 189, 248)))
                    {
                        g.FillRectangle(hb, zRect);
                    }
                    g.ResetClip();
                }

                using (Pen div = new Pen(Color.FromArgb(30, 36, 52), 1f))
                {
                    g.DrawLine(div, zw, S(6), zw, Height - S(6));
                    g.DrawLine(div, Width - zw, S(6), Width - zw, Height - S(6));
                }

                using (Pen pen = new Pen(borderColor, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }

            int zw2 = ZoneWidth();
            Color minusColor = (Enabled && _value > _minimum) ? (_hoverZone < 0 ? UiTheme.AccentCyan : UiTheme.TextSecondary) : UiTheme.TextMuted;
            Color plusColor = (Enabled && _value < _maximum) ? (_hoverZone > 0 ? UiTheme.AccentCyan : UiTheme.TextSecondary) : UiTheme.TextMuted;
            Color valColor = Enabled ? UiTheme.TextPrimary : UiTheme.TextMuted;

            // Crisp vector minus & plus signs
            float midY = Height * 0.5f;
            float halfSym = Math.Max(3.5f, S(4));
            float mCx = zw2 * 0.5f;
            float pCx = Width - zw2 * 0.5f;
            float stroke = Math.Max(1.4f, S(2) * 0.75f);

            using (Pen mp = new Pen(minusColor, stroke))
            {
                mp.StartCap = LineCap.Round;
                mp.EndCap = LineCap.Round;
                g.DrawLine(mp, mCx - halfSym, midY, mCx + halfSym, midY);
            }
            using (Pen pp = new Pen(plusColor, stroke))
            {
                pp.StartCap = LineCap.Round;
                pp.EndCap = LineCap.Round;
                g.DrawLine(pp, pCx - halfSym, midY, pCx + halfSym, midY);
                g.DrawLine(pp, pCx, midY - halfSym, pCx, midY + halfSym);
            }

            string label = string.IsNullOrEmpty(_unitText) ? _value.ToString() : string.Format("{0} {1}", _value, _unitText);
            Rectangle textRect = new Rectangle(zw2, 0, Math.Max(1, Width - zw2 * 2), Height);
            TextRenderer.DrawText(g, label, Font, textRect, valColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }

    public class ModeSelectCard : Control
    {
        private string _title = string.Empty;
        private string _badgeText = string.Empty;
        private string _description = string.Empty;
        private bool _selected;
        private bool _hovered;
        private float _scale;
        private Font _titleFont;
        private Font _badgeFont;
        private Font _descFont;

        public string Title
        {
            get { return _title; }
            set { _title = value ?? string.Empty; Invalidate(); }
        }

        public string BadgeText
        {
            get { return _badgeText; }
            set { _badgeText = value ?? string.Empty; Invalidate(); }
        }

        public string Description
        {
            get { return _description; }
            set { _description = value ?? string.Empty; Invalidate(); }
        }

        public bool Selected
        {
            get { return _selected; }
            set { if (_selected != value) { _selected = value; Invalidate(); } }
        }

        public ModeSelectCard(float scale)
        {
            _scale = scale;
            Cursor = Cursors.Hand;
            _titleFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            _badgeFont = new Font("Microsoft YaHei UI", 7.5F, FontStyle.Bold);
            _descFont = new Font("Microsoft YaHei UI", 8.2F);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.StandardClick, true);
            DoubleBuffered = true;
            Size = new Size(S(320), S(86));
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_titleFont != null) _titleFont.Dispose();
                if (_badgeFont != null) _badgeFont.Dispose();
                if (_descFont != null) _descFont.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiTheme.FillParentBackground(e.Graphics, this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float inset = _selected ? 1f : 0.5f;
            RectangleF rect = new RectangleF(inset, inset, Math.Max(1f, Width - inset * 2f - 0.5f), Math.Max(1f, Height - inset * 2f - 0.5f));
            Color fill = _selected
                ? UiTheme.BgCardSelected
                : (_hovered ? Color.FromArgb(24, 30, 44) : UiTheme.BgInput);
            Color border = _selected
                ? UiTheme.AccentCyan
                : (_hovered ? Color.FromArgb(58, 70, 98) : UiTheme.BorderSubtle);

            using (GraphicsPath path = UiTheme.CreateRoundedRect(rect, S(10)))
            {
                using (SolidBrush br = new SolidBrush(fill))
                {
                    g.FillPath(br, path);
                }
                using (Pen pen = new Pen(border, _selected ? 1.5f : 1f))
                {
                    g.DrawPath(pen, path);
                }
            }

            bool hasDesc = !string.IsNullOrEmpty(_description);

            // Radio ring
            float rx = S(14);
            float rd = S(16);
            float ry = hasDesc ? S(13) : (Height - rd) * 0.5f;
            RectangleF radioRect = new RectangleF(rx, ry, rd, rd);
            using (Pen rp = new Pen(_selected ? UiTheme.AccentCyan : Color.FromArgb(72, 84, 112), 1.6f))
            {
                g.DrawEllipse(rp, radioRect);
            }
            if (_selected)
            {
                float dotD = S(8);
                using (SolidBrush db = new SolidBrush(UiTheme.AccentCyan))
                {
                    g.FillEllipse(db, rx + (rd - dotD) * 0.5f, ry + (rd - dotD) * 0.5f, dotD, dotD);
                }
            }

            // Title + optional badge
            int textLeft = S(38);
            Size titleSize = TextRenderer.MeasureText(_title, _titleFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Rectangle titleRect = hasDesc
                ? new Rectangle(textLeft, S(10), Math.Max(1, Width - textLeft - S(12)), titleSize.Height + S(4))
                : new Rectangle(textLeft, 0, Math.Max(1, Width - textLeft - S(12)), Height);
            TextRenderer.DrawText(g, _title, _titleFont, titleRect, _selected ? UiTheme.TextPrimary : Color.FromArgb(216, 224, 236),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

            if (!string.IsNullOrEmpty(_badgeText))
            {
                Size bSize = TextRenderer.MeasureText(_badgeText, _badgeFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int bx = textLeft + titleSize.Width + S(8);
                int bw = bSize.Width + S(12);
                int bh = S(18);
                int by = hasDesc ? S(12) : (Height - bh) / 2;
                if (bx + bw < Width - S(10))
                {
                    RectangleF bRect = new RectangleF(bx, by, bw, bh);
                    using (GraphicsPath bp = UiTheme.CreateRoundedRect(bRect, bh * 0.5f))
                    using (SolidBrush bb = new SolidBrush(_selected ? Color.FromArgb(26, 68, 96) : Color.FromArgb(28, 38, 56)))
                    using (Pen bpen = new Pen(Color.FromArgb(80, 56, 189, 248), 1f))
                    {
                        g.FillPath(bb, bp);
                        g.DrawPath(bpen, bp);
                    }
                    TextRenderer.DrawText(g, _badgeText, _badgeFont, new Rectangle(bx, by, bw, bh), UiTheme.AccentCyan,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                }
            }

            if (hasDesc)
            {
                // Description
                Rectangle descRect = new Rectangle(textLeft, S(36), Math.Max(1, Width - textLeft - S(14)), Math.Max(1, Height - S(42)));
                TextRenderer.DrawText(g, _description, _descFont, descRect, _selected ? Color.FromArgb(176, 192, 212) : UiTheme.TextSecondary,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            }
        }
    }

    public enum NavIconKind
    {
        Overview,
        Games,
        Logs
    }

    public class NavButton : Control
    {
        private NavIconKind _iconKind;
        private string _title = string.Empty;
        private string _countText = string.Empty;
        private bool _active;
        private bool _hovered;
        private float _scale;
        private Font _badgeFont;

        public NavIconKind IconKind
        {
            get { return _iconKind; }
            set { _iconKind = value; Invalidate(); }
        }

        public string Title
        {
            get { return _title; }
            set { _title = value ?? string.Empty; Invalidate(); }
        }

        public string CountText
        {
            get { return _countText; }
            set { _countText = value ?? string.Empty; Invalidate(); }
        }

        public bool Active
        {
            get { return _active; }
            set { if (_active != value) { _active = value; Invalidate(); } }
        }

        public NavButton(float scale)
        {
            _scale = scale;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.2F);
            _badgeFont = new Font("Microsoft YaHei UI", 7.8F, FontStyle.Bold);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.StandardClick, true);
            DoubleBuffered = true;
            Size = new Size(S(180), S(40));
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _badgeFont != null)
            {
                _badgeFont.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiTheme.FillParentBackground(e.Graphics, this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_active || _hovered)
            {
                Color bg = _active ? Color.FromArgb(24, 34, 52) : Color.FromArgb(20, 25, 38);
                RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                using (GraphicsPath path = UiTheme.CreateRoundedRect(rect, S(9)))
                using (SolidBrush br = new SolidBrush(bg))
                {
                    g.FillPath(br, path);
                }
            }

            if (_active)
            {
                RectangleF pill = new RectangleF(S(2), S(10), Math.Max(2.5f, S(3)), Height - S(20));
                using (GraphicsPath pp = UiTheme.CreateRoundedRect(pill, pill.Width * 0.5f))
                using (SolidBrush pb = new SolidBrush(UiTheme.AccentCyan))
                {
                    g.FillPath(pb, pp);
                }
            }

            Color iconColor = _active ? UiTheme.AccentCyan : (_hovered ? UiTheme.TextPrimary : UiTheme.TextSecondary);
            Color fg = _active ? UiTheme.TextPrimary : (_hovered ? UiTheme.TextPrimary : UiTheme.TextSecondary);

            DrawNavIcon(g, new RectangleF(S(14), (Height - S(16)) * 0.5f, S(16), S(16)), _iconKind, iconColor);

            using (Font useFont = _active ? new Font(Font, FontStyle.Bold) : new Font(Font, FontStyle.Regular))
            {
                Rectangle textRect = new Rectangle(S(38), 0, Math.Max(1, Width - S(76)), Height);
                TextRenderer.DrawText(g, _title, useFont, textRect, fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }

            if (!string.IsNullOrEmpty(_countText))
            {
                Size bs = TextRenderer.MeasureText(_countText, _badgeFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int bw = Math.Max(S(24), bs.Width + S(10));
                int bh = S(18);
                int bx = Width - bw - S(10);
                int by = (Height - bh) / 2;
                RectangleF bRect = new RectangleF(bx, by, bw, bh);
                using (GraphicsPath bp = UiTheme.CreateRoundedRect(bRect, bh * 0.5f))
                using (SolidBrush bb = new SolidBrush(_active ? Color.FromArgb(26, 62, 88) : Color.FromArgb(24, 30, 44)))
                {
                    g.FillPath(bb, bp);
                }
                TextRenderer.DrawText(g, _countText, _badgeFont, new Rectangle(bx, by, bw, bh),
                    _active ? UiTheme.AccentCyan : UiTheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }

        private static void DrawNavIcon(Graphics g, RectangleF r, NavIconKind kind, Color color)
        {
            float penW = Math.Max(1.3f, r.Width * 0.1f);
            using (Pen p = new Pen(color, penW))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                if (kind == NavIconKind.Overview)
                {
                    // Clean shield/gauge icon
                    PointF[] pts = new PointF[]
                    {
                        new PointF(r.X + r.Width * 0.5f, r.Y + r.Height * 0.08f),
                        new PointF(r.Right - r.Width * 0.1f, r.Y + r.Height * 0.24f),
                        new PointF(r.Right - r.Width * 0.12f, r.Y + r.Height * 0.56f),
                        new PointF(r.X + r.Width * 0.5f, r.Bottom - r.Height * 0.06f),
                        new PointF(r.X + r.Width * 0.12f, r.Y + r.Height * 0.56f),
                        new PointF(r.X + r.Width * 0.1f, r.Y + r.Height * 0.24f)
                    };
                    g.DrawPolygon(p, pts);
                    g.DrawLine(p, r.X + r.Width * 0.42f, r.Y + r.Height * 0.38f, r.X + r.Width * 0.42f, r.Y + r.Height * 0.64f);
                    g.DrawLine(p, r.X + r.Width * 0.58f, r.Y + r.Height * 0.38f, r.X + r.Width * 0.58f, r.Y + r.Height * 0.64f);
                }
                else if (kind == NavIconKind.Games)
                {
                    // Rounded grid icon (2x2)
                    float gap = r.Width * 0.16f;
                    float cell = (r.Width - gap) * 0.5f;
                    using (GraphicsPath tl = UiTheme.CreateRoundedRect(new RectangleF(r.X, r.Y, cell, cell), 2.5f))
                    using (GraphicsPath tr = UiTheme.CreateRoundedRect(new RectangleF(r.X + cell + gap, r.Y, cell, cell), 2.5f))
                    using (GraphicsPath bl = UiTheme.CreateRoundedRect(new RectangleF(r.X, r.Y + cell + gap, cell, cell), 2.5f))
                    using (GraphicsPath br = UiTheme.CreateRoundedRect(new RectangleF(r.X + cell + gap, r.Y + cell + gap, cell, cell), 2.5f))
                    {
                        g.DrawPath(p, tl);
                        g.DrawPath(p, tr);
                        g.DrawPath(p, bl);
                        g.DrawPath(p, br);
                    }
                }
                else
                {
                    // Terminal / logs lines icon
                    using (GraphicsPath box = UiTheme.CreateRoundedRect(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f), 3f))
                    {
                        g.DrawPath(p, box);
                    }
                    g.DrawLine(p, r.X + r.Width * 0.24f, r.Y + r.Height * 0.36f, r.Right - r.Width * 0.24f, r.Y + r.Height * 0.36f);
                    g.DrawLine(p, r.X + r.Width * 0.24f, r.Y + r.Height * 0.62f, r.Right - r.Width * 0.4f, r.Y + r.Height * 0.62f);
                }
            }
        }
    }

    public class DarkProgressBar : Control
    {
        private int _minimum = 0;
        private int _maximum = 100;
        private int _value = 0;

        public int Minimum
        {
            get { return _minimum; }
            set { _minimum = value; Invalidate(); }
        }

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = Math.Max(_minimum + 1, value); Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set { _value = Math.Max(_minimum, Math.Min(_maximum, value)); Invalidate(); }
        }

        public DarkProgressBar()
        {
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            DoubleBuffered = true;
            Height = 8;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiTheme.FillParentBackground(e.Graphics, this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF track = new RectangleF(0f, 0f, Width, Height);
            float r = Height * 0.5f;
            using (GraphicsPath tp = UiTheme.CreateRoundedRect(track, r))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(28, 35, 51)))
            {
                g.FillPath(tb, tp);
            }

            double ratio = (double)(_value - _minimum) / Math.Max(1, _maximum - _minimum);
            float fillW = (float)(Width * Math.Max(0.0, Math.Min(1.0, ratio)));
            if (fillW > 2f)
            {
                RectangleF fillRect = new RectangleF(0f, 0f, Math.Max(Height, fillW), Height);
                using (GraphicsPath fp = UiTheme.CreateRoundedRect(fillRect, r))
                using (LinearGradientBrush fb = new LinearGradientBrush(track, UiTheme.AccentAmber, UiTheme.AccentCoral, 0f))
                {
                    g.FillPath(fb, fp);
                }
            }
        }
    }

    public class DarkSearchBox : Panel
    {
        private readonly TextBox _inner;
        private readonly Label _placeholder;
        private bool _focused;
        private float _scale;

        public event EventHandler SearchTextChanged;

        public string SearchText
        {
            get { return _inner.Text; }
            set { _inner.Text = value ?? string.Empty; UpdatePlaceholder(); }
        }

        public string PlaceholderText
        {
            get { return _placeholder.Text; }
            set { _placeholder.Text = value ?? string.Empty; }
        }

        public DarkSearchBox(float scale, string placeholder)
        {
            _scale = scale;
            Height = S(34);
            BackColor = UiTheme.BgInput;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            DoubleBuffered = true;

            _inner = new TextBox();
            _inner.BorderStyle = BorderStyle.None;
            _inner.BackColor = UiTheme.BgInput;
            _inner.ForeColor = UiTheme.TextPrimary;
            _inner.Font = new Font("Microsoft YaHei UI", 9F);
            _inner.TextChanged += delegate(object s, EventArgs e)
            {
                UpdatePlaceholder();
                EventHandler h = SearchTextChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            _inner.GotFocus += delegate(object s, EventArgs e) { _focused = true; Invalidate(); };
            _inner.LostFocus += delegate(object s, EventArgs e) { _focused = false; Invalidate(); };

            _placeholder = new Label();
            _placeholder.Text = placeholder ?? "搜索...";
            _placeholder.ForeColor = UiTheme.TextMuted;
            _placeholder.BackColor = UiTheme.BgInput;
            _placeholder.Font = _inner.Font;
            _placeholder.AutoSize = false;
            _placeholder.TextAlign = ContentAlignment.MiddleLeft;
            _placeholder.Cursor = Cursors.IBeam;
            _placeholder.Click += delegate(object s, EventArgs e) { _inner.Focus(); };

            Controls.Add(_inner);
            Controls.Add(_placeholder);
            _placeholder.BringToFront();
            LayoutInner();
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutInner();
        }

        protected override void OnClick(EventArgs e)
        {
            _inner.Focus();
            base.OnClick(e);
        }

        private void LayoutInner()
        {
            if (_inner == null || _placeholder == null)
            {
                return;
            }
            int left = S(34);
            int right = S(12);
            int innerH = _inner.PreferredHeight;
            int y = (Height - innerH) / 2;
            int w = Math.Max(40, Width - left - right);
            _inner.SetBounds(left, y, w, innerH);
            _placeholder.SetBounds(left, y, w, innerH);
        }

        private void UpdatePlaceholder()
        {
            _placeholder.Visible = string.IsNullOrEmpty(_inner.Text);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiTheme.FillParentBackground(e.Graphics, this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = UiTheme.CreateRoundedRect(rect, S(8)))
            {
                using (SolidBrush br = new SolidBrush(UiTheme.BgInput))
                {
                    g.FillPath(br, path);
                }
                using (Pen pen = new Pen(_focused ? UiTheme.BorderFocus : UiTheme.BorderSubtle, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }

            // Magnifying glass vector icon
            float cx = S(16);
            float cy = Height * 0.5f - S(1);
            float r = S(5);
            using (Pen mp = new Pen(_focused ? UiTheme.AccentCyan : UiTheme.TextMuted, Math.Max(1.4f, S(1) * 1.4f)))
            {
                mp.StartCap = LineCap.Round;
                mp.EndCap = LineCap.Round;
                g.DrawEllipse(mp, cx - r, cy - r, r * 2f, r * 2f);
                g.DrawLine(mp, cx + r * 0.72f, cy + r * 0.72f, cx + r * 1.38f, cy + r * 1.38f);
            }
        }
    }

    public class DarkListView : ListView
    {
        private const int LVM_GETHEADER = 0x101F;
        private const int WM_ERASEBKGND = 0x0014;
        private const int WM_PAINT = 0x000F;

        private sealed class DarkHeaderSubclass : NativeWindow
        {
            [DllImport("user32.dll")]
            private static extern bool GetClientRect(IntPtr hWnd, out Win32.RECT lpRect);

            [DllImport("user32.dll")]
            private static extern IntPtr GetDC(IntPtr hWnd);

            [DllImport("user32.dll")]
            private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

            [DllImport("user32.dll")]
            private static extern int FillRect(IntPtr hDC, ref Win32.RECT lprc, IntPtr hbr);

            [DllImport("gdi32.dll")]
            private static extern IntPtr CreateSolidBrush(int crColor);

            [DllImport("gdi32.dll")]
            private static extern bool DeleteObject(IntPtr hObject);

            private readonly int _bgColorRef;
            private readonly int _lineColorRef;

            public DarkHeaderSubclass(Color bg, Color lineColor)
            {
                _bgColorRef = ColorTranslator.ToWin32(bg);
                _lineColorRef = ColorTranslator.ToWin32(lineColor);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_ERASEBKGND)
                {
                    Win32.RECT rc;
                    if (GetClientRect(Handle, out rc))
                    {
                        PaintStrip(m.WParam, rc);
                        m.Result = new IntPtr(1);
                        return;
                    }
                }
                base.WndProc(ref m);
                if (m.Msg == WM_PAINT)
                {
                    Win32.RECT rc;
                    if (GetClientRect(Handle, out rc) && rc.Right > 8)
                    {
                        IntPtr hdc = GetDC(Handle);
                        if (hdc != IntPtr.Zero)
                        {
                            try
                            {
                                Win32.RECT edge = rc;
                                edge.Left = Math.Max(0, rc.Right - 6);
                                PaintStrip(hdc, edge);
                            }
                            finally
                            {
                                ReleaseDC(Handle, hdc);
                            }
                        }
                    }
                }
            }

            private void PaintStrip(IntPtr hdc, Win32.RECT rc)
            {
                IntPtr hbr = CreateSolidBrush(_bgColorRef);
                if (hbr != IntPtr.Zero)
                {
                    FillRect(hdc, ref rc, hbr);
                    DeleteObject(hbr);
                }
                Win32.RECT bot = rc;
                bot.Top = Math.Max(0, rc.Bottom - 1);
                IntPtr hLine = CreateSolidBrush(_lineColorRef);
                if (hLine != IntPtr.Zero)
                {
                    FillRect(hdc, ref bot, hLine);
                    DeleteObject(hLine);
                }
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private DarkHeaderSubclass _headerSubclass;
        private bool _useCustomCheckBoxes;
        private int _pillColumnIndex = -1;
        private int _tagColumnIndex = -1;
        private int _monoColumnIndex = -1;
        private int _hoverIndex = -1;
        private float _scale;
        private ImageList _rowSizer;
        private Font _headerFont;
        private Font _monoFont;
        private Font _pillFont;

        public event Action<ListViewItem> CustomCheckToggled;

        public bool UseCustomCheckBoxes
        {
            get { return _useCustomCheckBoxes; }
            set { _useCustomCheckBoxes = value; Invalidate(); }
        }

        public int PillColumnIndex
        {
            get { return _pillColumnIndex; }
            set { _pillColumnIndex = value; Invalidate(); }
        }

        public int TagColumnIndex
        {
            get { return _tagColumnIndex; }
            set { _tagColumnIndex = value; Invalidate(); }
        }

        public int MonoColumnIndex
        {
            get { return _monoColumnIndex; }
            set { _monoColumnIndex = value; Invalidate(); }
        }

        public DarkListView(float scale, int rowHeightPx)
        {
            _scale = scale;
            DoubleBuffered = true;
            OwnerDraw = true;
            View = View.Details;
            FullRowSelect = true;
            MultiSelect = false;
            HideSelection = false;
            GridLines = false;
            BorderStyle = BorderStyle.None;
            HeaderStyle = ColumnHeaderStyle.Nonclickable;
            BackColor = UiTheme.BgInput;
            ForeColor = UiTheme.TextPrimary;
            Font = new Font("Microsoft YaHei UI", 8.8F);
            _headerFont = new Font("Microsoft YaHei UI", 8.3F, FontStyle.Bold);
            _monoFont = new Font("Consolas", 8.7F);
            _pillFont = new Font("Microsoft YaHei UI", 7.8F, FontStyle.Bold);

            _rowSizer = new ImageList();
            _rowSizer.ImageSize = new Size(1, Math.Max(18, rowHeightPx));
            SmallImageList = _rowSizer;
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_rowSizer != null) _rowSizer.Dispose();
                if (_headerFont != null) _headerFont.Dispose();
                if (_monoFont != null) _monoFont.Dispose();
                if (_pillFont != null) _pillFont.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiTheme.ApplyDarkScrollbar(Handle);
            AttachDarkHeader();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_headerSubclass != null)
            {
                _headerSubclass.ReleaseHandle();
                _headerSubclass = null;
            }
            base.OnHandleDestroyed(e);
        }

        private void AttachDarkHeader()
        {
            try
            {
                IntPtr hdr = SendMessage(Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
                if (hdr != IntPtr.Zero)
                {
                    if (_headerSubclass != null)
                    {
                        _headerSubclass.ReleaseHandle();
                    }
                    _headerSubclass = new DarkHeaderSubclass(UiTheme.BgCard, UiTheme.BorderSubtle);
                    _headerSubclass.AssignHandle(hdr);
                }
            }
            catch
            {
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            ListViewItem item = GetItemAt(e.X, e.Y);
            int nextIdx = item != null ? item.Index : -1;
            if (nextIdx != _hoverIndex)
            {
                int prev = _hoverIndex;
                _hoverIndex = nextIdx;
                if (prev >= 0 && prev < Items.Count)
                {
                    Invalidate(Items[prev].Bounds);
                }
                if (_hoverIndex >= 0 && _hoverIndex < Items.Count)
                {
                    Invalidate(Items[_hoverIndex].Bounds);
                }
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverIndex >= 0 && _hoverIndex < Items.Count)
            {
                int prev = _hoverIndex;
                _hoverIndex = -1;
                Invalidate(Items[prev].Bounds);
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (_useCustomCheckBoxes && e.Button == MouseButtons.Left)
            {
                ListViewItem item = GetItemAt(e.X, e.Y);
                if (item != null && e.X <= S(38))
                {
                    item.Checked = !item.Checked;
                    item.Selected = true;
                    Invalidate(item.Bounds);
                    Action<ListViewItem> handler = CustomCheckToggled;
                    if (handler != null)
                    {
                        handler(item);
                    }
                    return;
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush br = new SolidBrush(UiTheme.BgCard))
            {
                g.FillRectangle(br, e.Bounds);
            }
            using (Pen bot = new Pen(UiTheme.BorderSubtle, 1f))
            {
                g.DrawLine(bot, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }
            int leftPad = (e.ColumnIndex == 0 && _useCustomCheckBoxes) ? S(36) : S(12);
            Rectangle textRect = new Rectangle(e.Bounds.X + leftPad, e.Bounds.Y, Math.Max(1, e.Bounds.Width - leftPad - S(6)), e.Bounds.Height);
            TextRenderer.DrawText(g, e.Header.Text, _headerFont, textRect, UiTheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        protected override void OnDrawItem(DrawListViewItemEventArgs e)
        {
            // SubItems paint full row backgrounds and content cleanly.
        }

        protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool isSelected = e.Item.Selected;
            bool isHovered = (e.ItemIndex == _hoverIndex);
            Color rowBg = isSelected
                ? UiTheme.RowSelected
                : (isHovered ? UiTheme.RowHover : ((e.ItemIndex % 2 == 0) ? UiTheme.RowNormalA : UiTheme.RowNormalB));

            using (SolidBrush br = new SolidBrush(rowBg))
            {
                g.FillRectangle(br, e.Bounds);
            }

            if (isSelected && e.ColumnIndex == 0)
            {
                using (SolidBrush bar = new SolidBrush(UiTheme.AccentCyan))
                {
                    g.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + S(4), Math.Max(2, S(3)), Math.Max(4, e.Bounds.Height - S(8)));
                }
            }

            using (Pen line = new Pen(Color.FromArgb(20, 25, 38), 1f))
            {
                g.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }

            string text = e.SubItem.Text ?? string.Empty;

            // Column 0 custom checkbox
            int textLeft = e.Bounds.X + S(12);
            if (e.ColumnIndex == 0 && _useCustomCheckBoxes)
            {
                int boxSz = S(16);
                int bx = e.Bounds.X + S(12);
                int by = e.Bounds.Y + (e.Bounds.Height - boxSz) / 2;
                RectangleF boxRect = new RectangleF(bx, by, boxSz, boxSz);
                using (GraphicsPath bp = UiTheme.CreateRoundedRect(boxRect, S(4)))
                {
                    if (e.Item.Checked)
                    {
                        using (SolidBrush fill = new SolidBrush(UiTheme.AccentCyan))
                        {
                            g.FillPath(fill, bp);
                        }
                        using (Pen ck = new Pen(Color.FromArgb(8, 16, 28), Math.Max(1.8f, S(2))))
                        {
                            ck.StartCap = LineCap.Round;
                            ck.EndCap = LineCap.Round;
                            ck.LineJoin = LineJoin.Round;
                            g.DrawLines(ck, new PointF[]
                            {
                                new PointF(bx + boxSz * 0.24f, by + boxSz * 0.52f),
                                new PointF(bx + boxSz * 0.44f, by + boxSz * 0.72f),
                                new PointF(bx + boxSz * 0.78f, by + boxSz * 0.30f)
                            });
                        }
                    }
                    else
                    {
                        using (SolidBrush fill = new SolidBrush(Color.FromArgb(16, 20, 30)))
                        {
                            g.FillPath(fill, bp);
                        }
                        using (Pen border = new Pen(Color.FromArgb(62, 74, 102), 1.2f))
                        {
                            g.DrawPath(border, bp);
                        }
                    }
                }
                textLeft = e.Bounds.X + S(36);
            }

            if (e.ColumnIndex == _pillColumnIndex)
            {
                if (string.IsNullOrEmpty(text) || text == "-")
                {
                    Rectangle mRect = new Rectangle(e.Bounds.X + S(12), e.Bounds.Y, Math.Max(1, e.Bounds.Width - S(20)), e.Bounds.Height);
                    TextRenderer.DrawText(g, "—", Font, mRect, UiTheme.TextMuted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    return;
                }

                bool positive = (text == "运行中" || text == "成功");
                Color pBg = positive ? Color.FromArgb(16, 54, 42) : Color.FromArgb(58, 22, 34);
                Color pBd = positive ? Color.FromArgb(64, 52, 211, 153) : Color.FromArgb(72, 244, 63, 94);
                Color pFg = positive ? UiTheme.AccentGreen : UiTheme.AccentCoralHover;

                Size ts = TextRenderer.MeasureText(text, _pillFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int pw = Math.Min(e.Bounds.Width - S(16), ts.Width + S(18));
                int ph = S(20);
                int px = e.Bounds.X + S(10);
                int py = e.Bounds.Y + (e.Bounds.Height - ph) / 2;
                RectangleF pr = new RectangleF(px, py, Math.Max(10, pw), ph);
                using (GraphicsPath pp = UiTheme.CreateRoundedRect(pr, ph * 0.5f))
                using (SolidBrush pb = new SolidBrush(pBg))
                using (Pen ppen = new Pen(pBd, 1f))
                {
                    g.FillPath(pb, pp);
                    g.DrawPath(ppen, pp);
                }
                TextRenderer.DrawText(g, text, _pillFont, new Rectangle(px, py, Math.Max(10, pw), ph), pFg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                return;
            }

            if (e.ColumnIndex == _tagColumnIndex && !string.IsNullOrEmpty(text))
            {
                Size ts = TextRenderer.MeasureText(text, _pillFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int pw = Math.Min(e.Bounds.Width - S(16), ts.Width + S(16));
                int ph = S(20);
                int px = e.Bounds.X + S(10);
                int py = e.Bounds.Y + (e.Bounds.Height - ph) / 2;
                RectangleF pr = new RectangleF(px, py, Math.Max(10, pw), ph);
                using (GraphicsPath pp = UiTheme.CreateRoundedRect(pr, S(6)))
                using (SolidBrush pb = new SolidBrush(Color.FromArgb(26, 33, 50)))
                using (Pen ppen = new Pen(Color.FromArgb(42, 52, 74), 1f))
                {
                    g.FillPath(pb, pp);
                    g.DrawPath(ppen, pp);
                }
                TextRenderer.DrawText(g, text, _pillFont, new Rectangle(px, py, Math.Max(10, pw), ph), UiTheme.TextSecondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                return;
            }

            Font useFont = (e.ColumnIndex == _monoColumnIndex) ? _monoFont : Font;
            Color fg = (e.ColumnIndex == _monoColumnIndex)
                ? (isSelected ? Color.FromArgb(200, 224, 248) : UiTheme.TextSecondary)
                : (e.Item.ForeColor != Color.Empty && e.Item.ForeColor != BackColor ? e.Item.ForeColor : UiTheme.TextPrimary);
            if (_useCustomCheckBoxes && e.ColumnIndex == 0 && !e.Item.Checked)
            {
                fg = UiTheme.TextMuted;
            }
            else if (e.ColumnIndex == 0 && fg != UiTheme.AccentGreen && fg != UiTheme.AccentCoral)
            {
                fg = UiTheme.TextPrimary;
            }

            Rectangle textRect = new Rectangle(textLeft, e.Bounds.Y, Math.Max(1, e.Bounds.Right - textLeft - S(8)), e.Bounds.Height);
            TextRenderer.DrawText(g, text, useFont, textRect, fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    public class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color MenuBorder { get { return UiTheme.BorderSubtle; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return Color.FromArgb(28, 37, 56); } }
        public override Color MenuItemSelectedGradientBegin { get { return Color.FromArgb(28, 37, 56); } }
        public override Color MenuItemSelectedGradientEnd { get { return Color.FromArgb(28, 37, 56); } }
        public override Color ToolStripDropDownBackground { get { return UiTheme.BgCard; } }
        public override Color ImageMarginGradientBegin { get { return UiTheme.BgCard; } }
        public override Color ImageMarginGradientMiddle { get { return UiTheme.BgCard; } }
        public override Color ImageMarginGradientEnd { get { return UiTheme.BgCard; } }
        public override Color SeparatorDark { get { return UiTheme.BorderSubtle; } }
        public override Color SeparatorLight { get { return UiTheme.BgCard; } }
        public override Color CheckBackground { get { return Color.FromArgb(20, 48, 68); } }
        public override Color CheckSelectedBackground { get { return Color.FromArgb(28, 66, 94); } }
        public override Color CheckPressedBackground { get { return Color.FromArgb(28, 66, 94); } }
    }

    public class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer()
            : base(new DarkMenuColorTable())
        {
            RoundedEdges = true;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? UiTheme.TextPrimary : UiTheme.TextMuted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = UiTheme.TextSecondary;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = e.ImageRectangle;
            using (Pen pen = new Pen(UiTheme.AccentCyan, 2f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(r.Left + r.Width * 0.22f, r.Top + r.Height * 0.52f),
                    new PointF(r.Left + r.Width * 0.43f, r.Top + r.Height * 0.74f),
                    new PointF(r.Left + r.Width * 0.80f, r.Top + r.Height * 0.28f)
                });
            }
        }
    }

    public static class GameCoverCache
    {
        private static readonly object Sync = new object();
        private static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        public static Bitmap GetCoverThumbnail(string path, int targetW, int targetH)
        {
            if (string.IsNullOrEmpty(path) || targetW <= 8 || targetH <= 8)
            {
                return null;
            }
            string key = path + "|" + targetW + "x" + targetH;
            lock (Sync)
            {
                Bitmap existing;
                if (Cache.TryGetValue(key, out existing))
                {
                    return existing;
                }
                if (!File.Exists(path))
                {
                    return null;
                }
                try
                {
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (Image src = Image.FromStream(fs, false, true))
                    {
                        Bitmap thumb = new Bitmap(targetW, targetH);
                        using (Graphics g = Graphics.FromImage(thumb))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.SmoothingMode = SmoothingMode.HighQuality;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                            float srcRatio = (float)src.Width / Math.Max(1, src.Height);
                            float dstRatio = (float)targetW / Math.Max(1, targetH);
                            RectangleF srcRect;
                            if (srcRatio > dstRatio)
                            {
                                float cropW = src.Height * dstRatio;
                                float cropX = (src.Width - cropW) * 0.5f;
                                srcRect = new RectangleF(cropX, 0f, cropW, src.Height);
                            }
                            else
                            {
                                float cropH = src.Width / dstRatio;
                                float cropY = (src.Height - cropH) * 0.5f;
                                srcRect = new RectangleF(0f, cropY, src.Width, cropH);
                            }
                            g.DrawImage(src, new RectangleF(0f, 0f, targetW, targetH), srcRect, GraphicsUnit.Pixel);
                        }
                        Cache[key] = thumb;
                        return thumb;
                    }
                }
                catch
                {
                    return null;
                }
            }
        }

        public static void Clear()
        {
            lock (Sync)
            {
                foreach (KeyValuePair<string, Bitmap> kv in Cache)
                {
                    if (kv.Value != null)
                    {
                        try { kv.Value.Dispose(); } catch { }
                    }
                }
                Cache.Clear();
            }
        }
    }

    public class GameCoverCard : Control
    {
        private static readonly Color[] PaletteA = new Color[]
        {
            Color.FromArgb(26, 46, 78),
            Color.FromArgb(46, 30, 68),
            Color.FromArgb(22, 56, 56),
            Color.FromArgb(62, 34, 42),
            Color.FromArgb(44, 48, 72),
            Color.FromArgb(62, 46, 26)
        };

        private static readonly Color[] PaletteB = new Color[]
        {
            Color.FromArgb(14, 20, 34),
            Color.FromArgb(22, 16, 34),
            Color.FromArgb(12, 24, 28),
            Color.FromArgb(28, 16, 22),
            Color.FromArgb(18, 22, 34),
            Color.FromArgb(26, 20, 14)
        };

        private readonly float _scale;
        private readonly Font _titleFont;
        private readonly Font _procFont;
        private readonly Font _badgeFont;
        private readonly Font _monogramFont;
        private WatchedGameItem _gameItem;
        private bool _isRunning;
        private bool _hovered;
        private bool _removeHovered;
        private ContextMenuStrip _menu;

        public event Action<GameCoverCard> ToggleRequested;
        public event Action<GameCoverCard> RenameRequested;
        public event Action<GameCoverCard> RemoveRequested;

        public WatchedGameItem GameItem
        {
            get { return _gameItem; }
            set { _gameItem = value; Invalidate(); }
        }

        public bool IsRunning
        {
            get { return _isRunning; }
            set
            {
                if (_isRunning != value)
                {
                    _isRunning = value;
                    Invalidate();
                }
            }
        }

        public GameCoverCard(float scale, WatchedGameItem item)
        {
            _scale = scale;
            _gameItem = item;
            Cursor = Cursors.Hand;
            _titleFont = new Font("Microsoft YaHei UI", 8.8F, FontStyle.Bold);
            _procFont = new Font("Consolas", 7.4F);
            _badgeFont = new Font("Microsoft YaHei UI", 7.2F, FontStyle.Bold);
            _monogramFont = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            DoubleBuffered = true;
            Size = new Size(S(154), S(248));
            BuildContextMenu();
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        private void BuildContextMenu()
        {
            _menu = new ContextMenuStrip();
            _menu.Renderer = new DarkMenuRenderer();
            _menu.BackColor = UiTheme.BgCard;
            _menu.ForeColor = UiTheme.TextPrimary;

            ToolStripMenuItem miToggle = new ToolStripMenuItem("切换监测");
            miToggle.Click += delegate(object s, EventArgs e)
            {
                DoToggle();
            };

            ToolStripMenuItem miRename = new ToolStripMenuItem("重命名");
            miRename.Click += delegate(object s, EventArgs e)
            {
                DoRename();
            };

            ToolStripMenuItem miRemove = new ToolStripMenuItem("移除游戏");
            miRemove.Click += delegate(object s, EventArgs e)
            {
                DoRemove();
            };

            _menu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                bool en = _gameItem != null && _gameItem.Enabled;
                miToggle.Text = en ? "停用监测" : "启用监测";
            };
            _menu.Items.Add(miToggle);
            _menu.Items.Add(miRename);
            _menu.Items.Add(miRemove);
            ContextMenuStrip = _menu;
        }

        private RectangleF GetRemoveRect()
        {
            int footerH = S(46);
            int posterH = Math.Max(S(60), Height - footerH);
            int sz = S(22);
            return new RectangleF(Width - sz - S(8), posterH - sz - S(8), sz, sz);
        }

        private void DoToggle()
        {
            if (_gameItem == null)
            {
                return;
            }
            _gameItem.Enabled = !_gameItem.Enabled;
            Invalidate();
            Action<GameCoverCard> handler = ToggleRequested;
            if (handler != null)
            {
                handler(this);
            }
        }

        private void DoRename()
        {
            Action<GameCoverCard> handler = RenameRequested;
            if (handler != null)
            {
                handler(this);
            }
        }

        private void DoRemove()
        {
            Action<GameCoverCard> handler = RemoveRequested;
            if (handler != null)
            {
                handler(this);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_titleFont != null) _titleFont.Dispose();
                if (_procFont != null) _procFont.Dispose();
                if (_badgeFont != null) _badgeFont.Dispose();
                if (_monogramFont != null) _monogramFont.Dispose();
                if (_menu != null) _menu.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _removeHovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool overRm = GetRemoveRect().Contains(e.X, e.Y);
            if (overRm != _removeHovered)
            {
                _removeHovered = overRm;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_hovered && GetRemoveRect().Contains(e.X, e.Y))
                {
                    DoRemove();
                    return;
                }
                DoToggle();
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UiTheme.FillParentBackground(e.Graphics, this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_gameItem == null)
            {
                return;
            }

            int footerH = S(46);
            int posterH = Math.Max(S(60), Height - footerH);
            float r = S(10);
            RectangleF cardRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            using (GraphicsPath cardPath = UiTheme.CreateRoundedRect(cardRect, r))
            {
                using (SolidBrush bg = new SolidBrush(UiTheme.BgCard))
                {
                    g.FillPath(bg, cardPath);
                }

                Region oldClip = g.Clip;
                g.SetClip(cardPath);

                Rectangle posterRect = new Rectangle(0, 0, Width, posterH);
                Bitmap thumb = GameCoverCache.GetCoverThumbnail(_gameItem.CoverPath, Width, posterH);
                if (thumb != null)
                {
                    g.DrawImage(thumb, posterRect);
                }
                else
                {
                    DrawFallbackPoster(g, posterRect);
                }

                // Bottom fade melting poster into card footer
                int fadeH = Math.Min(posterH, S(34));
                Rectangle fadeRect = new Rectangle(0, posterH - fadeH, Width, fadeH + 2);
                using (LinearGradientBrush fade = new LinearGradientBrush(
                    fadeRect, Color.FromArgb(0, 20, 24, 34), Color.FromArgb(245, 20, 24, 34), 90f))
                {
                    g.FillRectangle(fade, fadeRect);
                }

                // Disabled dimming overlay
                if (!_gameItem.Enabled)
                {
                    using (SolidBrush dim = new SolidBrush(Color.FromArgb(145, 11, 13, 18)))
                    {
                        g.FillRectangle(dim, posterRect);
                    }
                }

                // Subtle hover brightening
                if (_hovered)
                {
                    using (SolidBrush sheen = new SolidBrush(Color.FromArgb(18, 255, 255, 255)))
                    {
                        g.FillRectangle(sheen, posterRect);
                    }
                }

                // Footer background fill
                using (SolidBrush fb = new SolidBrush(UiTheme.BgCard))
                {
                    g.FillRectangle(fb, new Rectangle(0, posterH, Width, footerH + 2));
                }

                g.Clip = oldClip;

                // Top-left badge: Running or Source
                if (_isRunning)
                {
                    DrawBadge(g, S(8), S(8), "运行中", Color.FromArgb(215, 14, 58, 44), UiTheme.AccentGreen, true);
                }
                else if (!string.IsNullOrEmpty(_gameItem.Source))
                {
                    string src = _gameItem.Source == "热门网游预设" ? "预设" : _gameItem.Source;
                    DrawBadge(g, S(8), S(8), src, Color.FromArgb(180, 11, 14, 22), Color.FromArgb(212, 222, 236), false);
                }

                // Top-right enabled check circle
                int ckSz = S(20);
                int ckX = Width - ckSz - S(8);
                int ckY = S(8);
                RectangleF ckRect = new RectangleF(ckX, ckY, ckSz, ckSz);
                using (GraphicsPath ckPath = UiTheme.CreateRoundedRect(ckRect, ckSz * 0.5f))
                {
                    if (_gameItem.Enabled)
                    {
                        using (SolidBrush cb = new SolidBrush(UiTheme.AccentCyan))
                        {
                            g.FillPath(cb, ckPath);
                        }
                        using (Pen mark = new Pen(Color.FromArgb(8, 16, 28), Math.Max(1.8f, S(2))))
                        {
                            mark.StartCap = LineCap.Round;
                            mark.EndCap = LineCap.Round;
                            mark.LineJoin = LineJoin.Round;
                            g.DrawLines(mark, new PointF[]
                            {
                                new PointF(ckX + ckSz * 0.27f, ckY + ckSz * 0.52f),
                                new PointF(ckX + ckSz * 0.44f, ckY + ckSz * 0.70f),
                                new PointF(ckX + ckSz * 0.75f, ckY + ckSz * 0.34f)
                            });
                        }
                    }
                    else
                    {
                        using (SolidBrush cb = new SolidBrush(Color.FromArgb(165, 14, 17, 24)))
                        {
                            g.FillPath(cb, ckPath);
                        }
                        using (Pen border = new Pen(Color.FromArgb(130, 148, 163, 184), 1.3f))
                        {
                            g.DrawPath(border, ckPath);
                        }
                    }
                }

                // Hover-only remove button (bottom-right of poster)
                if (_hovered)
                {
                    RectangleF rm = GetRemoveRect();
                    using (SolidBrush rb = new SolidBrush(_removeHovered ? Color.FromArgb(230, 244, 63, 94) : Color.FromArgb(180, 15, 19, 28)))
                    {
                        g.FillEllipse(rb, rm);
                    }
                    float pad = rm.Width * 0.31f;
                    using (Pen xp = new Pen(Color.FromArgb(241, 245, 249), Math.Max(1.4f, S(1) * 1.5f)))
                    {
                        xp.StartCap = LineCap.Round;
                        xp.EndCap = LineCap.Round;
                        g.DrawLine(xp, rm.X + pad, rm.Y + pad, rm.Right - pad, rm.Bottom - pad);
                        g.DrawLine(xp, rm.Right - pad, rm.Y + pad, rm.X + pad, rm.Bottom - pad);
                    }
                }

                // Footer text: Chinese DisplayName + monospace process name
                string display = string.IsNullOrEmpty(_gameItem.DisplayName) ? _gameItem.ProcessName : _gameItem.DisplayName;
                Rectangle titleRect = new Rectangle(S(10), posterH + S(4), Width - S(20), S(21));
                Rectangle procRect = new Rectangle(S(10), posterH + S(25), Width - S(20), S(16));
                TextRenderer.DrawText(g, display, _titleFont, titleRect,
                    _gameItem.Enabled ? UiTheme.TextPrimary : UiTheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, _gameItem.ProcessName, _procFont, procRect,
                    UiTheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

                // Crisp outer border
                Color borderColor = _isRunning
                    ? UiTheme.AccentGreen
                    : (_hovered ? UiTheme.AccentCyan : UiTheme.BorderSubtle);
                float borderW = (_isRunning || _hovered) ? 1.5f : 1f;
                using (Pen borderPen = new Pen(borderColor, borderW))
                {
                    g.DrawPath(borderPen, cardPath);
                }
            }
        }

        private void DrawFallbackPoster(Graphics g, Rectangle rect)
        {
            string key = _gameItem.ProcessName ?? _gameItem.DisplayName ?? "G";
            int idx = Math.Abs(key.GetHashCode()) % PaletteA.Length;
            using (LinearGradientBrush br = new LinearGradientBrush(rect, PaletteA[idx], PaletteB[idx], 135f))
            {
                g.FillRectangle(br, rect);
            }

            // Subtle diagonal highlight band
            using (GraphicsPath band = new GraphicsPath())
            {
                band.AddPolygon(new PointF[]
                {
                    new PointF(rect.Width * 0.1f, 0f),
                    new PointF(rect.Width * 0.65f, 0f),
                    new PointF(rect.Width * 0.25f, rect.Height),
                    new PointF(-rect.Width * 0.2f, rect.Height)
                });
                using (SolidBrush gl = new SolidBrush(Color.FromArgb(14, 255, 255, 255)))
                {
                    g.FillPath(gl, band);
                }
            }

            string display = string.IsNullOrEmpty(_gameItem.DisplayName) ? key : _gameItem.DisplayName;
            string emblem = display.Length <= 4 ? display : display.Substring(0, 2);
            if (!GameScanner.ContainsCjk(emblem))
            {
                emblem = emblem.ToUpperInvariant();
            }
            Rectangle emRect = new Rectangle(S(10), S(16), rect.Width - S(20), rect.Height - S(34));
            TextRenderer.DrawText(g, emblem, _monogramFont, emRect, Color.FromArgb(200, 241, 245, 249),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        private void DrawBadge(Graphics g, int x, int y, string text, Color bg, Color fg, bool withDot)
        {
            Size ts = TextRenderer.MeasureText(text, _badgeFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int dotW = withDot ? S(9) : 0;
            int w = Math.Min(Width - S(42), ts.Width + S(12) + dotW);
            int h = S(18);
            RectangleF rect = new RectangleF(x, y, w, h);
            using (GraphicsPath path = UiTheme.CreateRoundedRect(rect, h * 0.5f))
            using (SolidBrush br = new SolidBrush(bg))
            {
                g.FillPath(br, path);
            }
            int tx = x + S(6);
            if (withDot)
            {
                float d = S(5);
                using (SolidBrush dot = new SolidBrush(fg))
                {
                    g.FillEllipse(dot, tx, y + (h - d) * 0.5f, d, d);
                }
                tx += S(9);
            }
            TextRenderer.DrawText(g, text, _badgeFont, new Rectangle(tx, y, Math.Max(1, w - (tx - x) - S(4)), h), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }
}
