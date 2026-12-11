using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AlapMirroring
{
    static class Theme
    {
        public static readonly Color Bg = ColorTranslator.FromHtml("#121417");
        public static readonly Color Card = ColorTranslator.FromHtml("#1A1D24");
        public static readonly Color CardBorder = ColorTranslator.FromHtml("#262B35");
        public static readonly Color Input = ColorTranslator.FromHtml("#222630");
        public static readonly Color InputHover = ColorTranslator.FromHtml("#282D39");
        public static readonly Color InputBorder = ColorTranslator.FromHtml("#323846");
        public static readonly Color Fg = ColorTranslator.FromHtml("#F3F4F6");
        public static readonly Color Muted = ColorTranslator.FromHtml("#9CA3AF");
        public static readonly Color Subtle = ColorTranslator.FromHtml("#6B7280");

        public static readonly Color Accent = ColorTranslator.FromHtml("#10B981");
        public static readonly Color AccentHover = ColorTranslator.FromHtml("#34D399");
        public static readonly Color AccentText = ColorTranslator.FromHtml("#052014");
        public static readonly Color AccentSoft = ColorTranslator.FromHtml("#162C26");

        public static readonly Color Danger = ColorTranslator.FromHtml("#EF4444");
        public static readonly Color DangerHover = ColorTranslator.FromHtml("#F87171");
        public static readonly Color Warn = ColorTranslator.FromHtml("#F59E0B");

        public static readonly float Scale = DetectScale();
        public static readonly Font FontRegular = new Font("Segoe UI", 9.25f, FontStyle.Regular);
        public static readonly Font FontBold = new Font("Segoe UI", 9.25f, FontStyle.Bold);
        public static readonly Font FontSmall = new Font("Segoe UI", 8.25f, FontStyle.Regular);
        public static readonly Font FontSmallBold = new Font("Segoe UI", 8.25f, FontStyle.Bold);
        public static readonly Font FontTitle = new Font("Segoe UI", 12.5f, FontStyle.Bold);
        public static readonly Font FontCta = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        public static readonly Font FontMono = new Font("Consolas", 8.5f, FontStyle.Regular);

        static float DetectScale()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
                return g.DpiX / 96f;
        }

        public static int S(int px) { return (int)Math.Round(px * Scale); }

        public static Color ParentBg(Control c)
        {
            var card = c.Parent as CardPanel;
            if (card != null) return card.FillColor;
            return c.Parent != null ? c.Parent.BackColor : Bg;
        }

        public static Icon MakeAppIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var bg = RoundRect(new Rectangle(2, 2, 28, 28), 7))
                using (var b = new SolidBrush(Accent))
                    g.FillPath(b, bg);
                using (var phone = RoundRect(new Rectangle(10, 6, 12, 20), 3))
                using (var p = new Pen(AccentText, 2.2f))
                    g.DrawPath(p, phone);
                using (var b = new SolidBrush(AccentText))
                    g.FillEllipse(b, 14.5f, 21.5f, 3f, 3f);
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 1)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        public static void ApplyDarkWindow(IntPtr hwnd)
        {
            try
            {
                int dark = 1;
                if (DwmSetWindowAttribute(hwnd, 20, ref dark, 4) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref dark, 4);
                int caption = ColorTranslator.ToWin32(Bg);
                DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }
    }

    sealed class CardPanel : Panel
    {
        public Color FillColor = Theme.Card;
        public Color BorderColor = Theme.CardBorder;
        public int Radius = Theme.S(10);

        public CardPanel()
        {
            BackColor = Theme.Card;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Theme.ParentBg(this));
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.RoundRect(r, Radius))
            using (var b = new SolidBrush(FillColor))
            using (var p = new Pen(BorderColor, 1f))
            {
                e.Graphics.FillPath(b, path);
                e.Graphics.DrawPath(p, path);
            }
            base.OnPaint(e);
        }
    }

    enum BtnKind { Primary, Secondary, Ghost, Danger }

    sealed class ModernButton : Control
    {
        public BtnKind Kind = BtnKind.Secondary;
        bool hover;
        bool pressed;

        public ModernButton(string text, BtnKind kind = BtnKind.Secondary)
        {
            Text = text;
            Kind = kind;
            Font = kind == BtnKind.Primary || kind == BtnKind.Danger ? Theme.FontCta : Theme.FontBold;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Height = Theme.S(34);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color pbg = Theme.ParentBg(this);
            e.Graphics.Clear(pbg);

            Color fill, border, fg;
            if (!Enabled)
            {
                fill = Theme.Input;
                border = Theme.CardBorder;
                fg = Theme.Subtle;
            }
            else if (Kind == BtnKind.Primary)
            {
                fill = hover && !pressed ? Theme.AccentHover : Theme.Accent;
                border = fill;
                fg = Theme.AccentText;
            }
            else if (Kind == BtnKind.Danger)
            {
                fill = hover && !pressed ? Theme.DangerHover : Theme.Danger;
                border = fill;
                fg = Color.White;
            }
            else if (Kind == BtnKind.Ghost)
            {
                fill = hover ? Theme.Input : pbg;
                border = hover ? Theme.InputBorder : fill;
                fg = hover ? Theme.Fg : Theme.Muted;
            }
            else
            {
                fill = hover && !pressed ? Theme.InputHover : Theme.Input;
                border = hover ? Theme.Muted : Theme.InputBorder;
                fg = Theme.Fg;
            }

            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.RoundRect(r, Theme.S(7)))
            using (var b = new SolidBrush(fill))
            using (var p = new Pen(border, 1f))
            {
                e.Graphics.FillPath(b, path);
                e.Graphics.DrawPath(p, path);
            }

            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    sealed class HelpButton : Control
    {
        bool hover;

        public HelpButton(string text = "Panduan")
        {
            Text = text;
            Font = Theme.FontSmallBold;
            Cursor = Cursors.Hand;
            Height = Theme.S(28);
            Width = Theme.S(92);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.ParentBg(this));

            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = hover ? Theme.InputHover : Theme.Card;
            Color border = hover ? Theme.Accent : Theme.CardBorder;
            using (var path = Theme.RoundRect(r, Height / 2))
            using (var b = new SolidBrush(fill))
            using (var p = new Pen(border, 1f))
            {
                g.FillPath(b, path);
                g.DrawPath(p, path);
            }

            int iconD = Theme.S(15);
            int ix = Theme.S(9);
            int iy = (Height - iconD) / 2;
            Color ringColor = hover ? Theme.AccentHover : Theme.Muted;
            using (var p = new Pen(ringColor, 1.3f))
                g.DrawEllipse(p, ix, iy, iconD, iconD);

            TextRenderer.DrawText(g, "?", Theme.FontSmallBold, new Rectangle(ix, iy, iconD + 1, iconD),
                hover ? Theme.AccentHover : Theme.Fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            var textRect = new Rectangle(ix + iconD + Theme.S(5), 0, Width - (ix + iconD + Theme.S(10)), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, hover ? Theme.Fg : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    sealed class SlimPillScrollbar : Control
    {
        static readonly Color ThumbIdle = ColorTranslator.FromHtml("#3B404C");
        static readonly Color ThumbActive = ColorTranslator.FromHtml("#5B6375");

        int contentHeight = 1;
        int viewHeight = 1;
        int value;
        bool hover;
        bool dragging;
        int dragGrabOffset;

        public event EventHandler ValueChanged;

        public int Value
        {
            get { return value; }
            set
            {
                int max = Math.Max(0, contentHeight - viewHeight);
                int clamped = Math.Max(0, Math.Min(max, value));
                if (this.value != clamped)
                {
                    this.value = clamped;
                    Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
        }

        public int MaxScroll { get { return Math.Max(0, contentHeight - viewHeight); } }

        public SlimPillScrollbar()
        {
            Width = Theme.S(13);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetMetrics(int viewH, int contentH)
        {
            viewHeight = Math.Max(1, viewH);
            contentHeight = Math.Max(1, contentH);
            int max = MaxScroll;
            if (value > max) value = max;
            Invalidate();
        }

        Rectangle ThumbRect()
        {
            int padV = Theme.S(6);
            int trackH = Math.Max(1, Height - padV * 2);
            int pillW = Math.Max(4, Theme.S(5));
            int x = Width - pillW - Theme.S(4);

            if (contentHeight <= viewHeight)
                return Rectangle.Empty;

            int minThumb = Theme.S(28);
            int thumbH = Math.Max(minThumb, (int)Math.Round((double)viewHeight / contentHeight * trackH));
            thumbH = Math.Min(trackH, thumbH);

            int travel = Math.Max(1, trackH - thumbH);
            int max = MaxScroll;
            int y = padV + (max > 0 ? (int)Math.Round((double)value / max * travel) : 0);
            return new Rectangle(x, y, pillW, thumbH);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || contentHeight <= viewHeight) return;
            var tr = ThumbRect();
            if (tr.Contains(e.Location) || (e.Y >= tr.Top && e.Y <= tr.Bottom))
            {
                dragging = true;
                dragGrabOffset = e.Y - tr.Top;
                Capture = true;
                Invalidate();
            }
            else
            {
                JumpToY(e.Y - tr.Height / 2);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) JumpToY(e.Y - dragGrabOffset);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging) { dragging = false; Capture = false; Invalidate(); }
            base.OnMouseUp(e);
        }

        void JumpToY(int desiredTop)
        {
            int padV = Theme.S(6);
            var tr = ThumbRect();
            int trackH = Math.Max(1, Height - padV * 2);
            int travel = Math.Max(1, trackH - tr.Height);
            double ratio = Math.Max(0.0, Math.Min(1.0, (double)(desiredTop - padV) / travel));
            Value = (int)Math.Round(ratio * MaxScroll);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.ParentBg(this));

            var tr = ThumbRect();
            if (tr.IsEmpty) return;

            using (var path = Theme.RoundRect(tr, tr.Width / 2))
            using (var b = new SolidBrush(hover || dragging ? ThumbActive : ThumbIdle))
                g.FillPath(b, path);
        }
    }

    sealed class LogView : Control
    {
        const TextFormatFlags LineFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top;
        readonly List<string> lines = new List<string>();
        readonly SlimPillScrollbar bar;
        int totalH;

        public LogView(SlimPillScrollbar scrollbar)
        {
            bar = scrollbar;
            BackColor = Theme.Bg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            bar.ValueChanged += (s, e) => Invalidate();
        }

        public void Append(string line)
        {
            if (lines.Count >= 400) lines.RemoveRange(0, 100);
            lines.Add(line);
            Recalc(true);
            Invalidate();
        }

        public string GetAllText()
        {
            return string.Join(Environment.NewLine, lines.ToArray());
        }

        public void ScrollToBottom()
        {
            Recalc(true);
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Recalc(false);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            bar.Value -= e.Delta * Theme.S(32) / 120;
            base.OnMouseWheel(e);
        }

        void Recalc(bool stickBottom)
        {
            int w = Math.Max(60, Width - Theme.S(4));
            int y = Theme.S(4);
            for (int i = 0; i < lines.Count; i++)
                y += MeasureLine(lines[i], w) + Theme.S(2);
            totalH = y + Theme.S(4);
            bar.SetMetrics(Height, totalH);
            if (stickBottom) bar.Value = bar.MaxScroll;
        }

        static int MeasureLine(string text, int w)
        {
            return TextRenderer.MeasureText(text, Theme.FontMono, new Size(w, 0), LineFlags).Height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            int w = Math.Max(60, Width - Theme.S(4));
            int y = Theme.S(4) - bar.Value;
            for (int i = 0; i < lines.Count; i++)
            {
                string s = lines[i];
                int h = MeasureLine(s, w);
                if (y + h >= 0 && y <= Height)
                {
                    Color c = Theme.Muted;
                    var low = s.ToLowerInvariant();
                    if (low.Contains("error") || low.Contains("gagal") || low.Contains("timeout") || low.Contains("refused"))
                        c = Theme.DangerHover;
                    else if (low.Contains("warn") || low.Contains("disconnected") || low.Contains("allow") || low.Contains("izinkan"))
                        c = Theme.Warn;
                    else if (low.Contains("berhasil") || low.Contains("tersambung") || low.Contains("aktif") || low.Contains("stabil"))
                        c = Theme.AccentHover;
                    TextRenderer.DrawText(g, s, Theme.FontMono, new Rectangle(0, y, w, h + 2), c, LineFlags);
                }
                y += h + Theme.S(2);
            }
        }
    }

    sealed class SegmentedTabs : Control
    {
        readonly string[] labels;
        int selected;
        int hoverIdx = -1;
        public event EventHandler SelectedChanged;

        public int SelectedIndex
        {
            get { return selected; }
            set { if (selected != value) { selected = value; Invalidate(); if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty); } }
        }

        public SegmentedTabs(params string[] items)
        {
            labels = items;
            Font = Theme.FontBold;
            Cursor = Cursors.Hand;
            Height = Theme.S(36);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = labels.Length > 0 ? Math.Min(labels.Length - 1, Math.Max(0, e.X * labels.Length / Math.Max(1, Width))) : -1;
            if (idx != hoverIdx) { hoverIdx = idx; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hoverIdx = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && labels.Length > 0)
                SelectedIndex = Math.Min(labels.Length - 1, Math.Max(0, e.X * labels.Length / Math.Max(1, Width)));
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Theme.Card);

            var outer = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.RoundRect(outer, Theme.S(8)))
            using (var b = new SolidBrush(Theme.Bg))
            using (var p = new Pen(Theme.CardBorder))
            {
                e.Graphics.FillPath(b, path);
                e.Graphics.DrawPath(p, path);
            }

            if (labels.Length == 0) return;
            int pad = Theme.S(3);
            int segW = (Width - pad * 2) / labels.Length;
            for (int i = 0; i < labels.Length; i++)
            {
                int x = pad + i * segW;
                int w = (i == labels.Length - 1) ? (Width - pad - x) : segW;
                var seg = new Rectangle(x, pad, w - 1, Height - pad * 2 - 1);
                if (i == selected)
                {
                    using (var path = Theme.RoundRect(seg, Theme.S(6)))
                    using (var b = new SolidBrush(Theme.InputHover))
                    using (var p = new Pen(Theme.Accent, 1f))
                    {
                        e.Graphics.FillPath(b, path);
                        e.Graphics.DrawPath(p, path);
                    }
                }
                var fg = i == selected ? Theme.Fg : (i == hoverIdx ? Theme.Fg : Theme.Muted);
                TextRenderer.DrawText(e.Graphics, labels[i], Font, seg, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }
    }

    sealed class ToggleRow : Control
    {
        bool isChecked;
        bool hover;
        readonly string subtitle;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return isChecked; }
            set { if (isChecked != value) { isChecked = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); } }
        }

        public ToggleRow(string title, string sub = null)
        {
            Text = title;
            subtitle = sub;
            Cursor = Cursors.Hand;
            Height = Theme.S(sub == null ? 30 : 42);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Checked = !Checked; base.OnMouseClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Theme.ParentBg(this));

            int swW = Theme.S(38), swH = Theme.S(20);
            var swRect = new Rectangle(Width - swW - 2, (Height - swH) / 2, swW, swH);

            int textW = swRect.Left - Theme.S(10);
            if (subtitle == null)
            {
                TextRenderer.DrawText(e.Graphics, Text, Theme.FontRegular, new Rectangle(0, 0, textW, Height),
                    Theme.Fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(e.Graphics, Text, Theme.FontRegular, new Rectangle(0, Theme.S(2), textW, Theme.S(20)),
                    Theme.Fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(e.Graphics, subtitle, Theme.FontSmall, new Rectangle(0, Theme.S(21), textW, Theme.S(18)),
                    Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            Color track = isChecked ? Theme.Accent : (hover ? Theme.InputHover : Theme.Input);
            using (var path = Theme.RoundRect(swRect, swH / 2))
            using (var b = new SolidBrush(track))
            using (var p = new Pen(isChecked ? Theme.Accent : Theme.InputBorder))
            {
                e.Graphics.FillPath(b, path);
                e.Graphics.DrawPath(p, path);
            }

            int pad = Theme.S(3);
            int knob = swH - pad * 2;
            int kx = isChecked ? (swRect.Right - pad - knob) : (swRect.Left + pad);
            using (var b = new SolidBrush(isChecked ? Theme.AccentText : Theme.Fg))
                e.Graphics.FillEllipse(b, kx, swRect.Top + pad, knob, knob);
        }
    }

    sealed class DarkCombo : ComboBox
    {
        const int WM_PAINT = 0x000F;
        bool hover;

        public DarkCombo()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            Font = Theme.FontRegular;
            BackColor = Theme.Input;
            ForeColor = Theme.Fg;
            ItemHeight = Theme.S(24);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (var b = new SolidBrush(sel ? Theme.AccentSoft : Theme.Card))
                e.Graphics.FillRectangle(b, e.Bounds);
            var rect = new Rectangle(e.Bounds.X + Theme.S(8), e.Bounds.Y, e.Bounds.Width - Theme.S(12), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, rect,
                sel ? Theme.AccentHover : Theme.Fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_PAINT)
            {
                using (var g = Graphics.FromHwnd(Handle))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Theme.ParentBg(this));
                    var r = new Rectangle(0, 0, Width - 1, Height - 1);
                    using (var path = Theme.RoundRect(r, Theme.S(6)))
                    using (var b = new SolidBrush(hover ? Theme.InputHover : Theme.Input))
                    using (var p = new Pen(Focused ? Theme.Accent : (hover ? Theme.Muted : Theme.InputBorder)))
                    {
                        g.FillPath(b, path);
                        g.DrawPath(p, path);
                    }

                    string text = SelectedIndex >= 0 ? Items[SelectedIndex].ToString() : "";
                    var tr = new Rectangle(Theme.S(10), 0, Width - Theme.S(30), Height);
                    TextRenderer.DrawText(g, text, Font, tr, Theme.Fg,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    int cx = Width - Theme.S(16), cy = Height / 2;
                    int aw = Theme.S(4);
                    using (var pen = new Pen(Theme.Muted, 1.6f))
                    {
                        g.DrawLine(pen, cx - aw, cy - aw / 2, cx, cy + aw / 2);
                        g.DrawLine(pen, cx, cy + aw / 2, cx + aw, cy - aw / 2);
                    }
                }
            }
        }
    }

    sealed class DarkInput : Panel
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        const int EM_SETCUEBANNER = 0x1501;

        public readonly TextBox Inner;
        readonly ModernButton dropBtn;
        readonly string placeholder;
        bool hasDrop;
        public event EventHandler DropClicked;

        public override string Text
        {
            get { return Inner.Text; }
            set { Inner.Text = value ?? ""; }
        }

        public bool ShowDropButton
        {
            get { return hasDrop; }
            set
            {
                if (hasDrop != value)
                {
                    hasDrop = value;
                    dropBtn.Visible = value;
                    LayoutInner();
                    Invalidate();
                }
            }
        }

        public DarkInput(string cue = "", int maxLen = 0)
        {
            placeholder = cue;
            BackColor = Theme.Input;
            Cursor = Cursors.IBeam;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            Inner = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Input,
                ForeColor = Theme.Fg,
                Font = Theme.FontRegular
            };
            if (maxLen > 0) Inner.MaxLength = maxLen;
            Inner.GotFocus += (s, e) => Invalidate();
            Inner.LostFocus += (s, e) => Invalidate();
            Inner.HandleCreated += (s, e) =>
            {
                if (!string.IsNullOrEmpty(placeholder))
                    SendMessage(Inner.Handle, EM_SETCUEBANNER, (IntPtr)1, placeholder);
            };

            dropBtn = new ModernButton("▾", BtnKind.Ghost) { Visible = false, Width = Theme.S(26), Height = Theme.S(26) };
            dropBtn.Click += (s, e) => { if (DropClicked != null) DropClicked(this, EventArgs.Empty); };

            Controls.Add(Inner);
            Controls.Add(dropBtn);
            Height = Theme.S(34);
            LayoutInner();
            Click += (s, e) => Inner.Focus();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInner();
        }

        void LayoutInner()
        {
            if (Inner == null || dropBtn == null) return;
            int padX = Theme.S(10);
            int rightReserve = hasDrop ? Theme.S(30) : padX;
            Inner.Width = Math.Max(20, Width - padX - rightReserve);
            Inner.Location = new Point(padX, (Height - Inner.Height) / 2);
            if (hasDrop)
                dropBtn.Location = new Point(Width - dropBtn.Width - Theme.S(4), (Height - dropBtn.Height) / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Theme.ParentBg(this));
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.RoundRect(r, Theme.S(6)))
            using (var b = new SolidBrush(Theme.Input))
            using (var p = new Pen(Inner.Focused ? Theme.Accent : Theme.InputBorder))
            {
                e.Graphics.FillPath(b, path);
                e.Graphics.DrawPath(p, path);
            }
        }
    }

    sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable()) { }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? Theme.AccentHover : Theme.Fg;
            base.OnRenderItemText(e);
        }
    }

    sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
        public override Color MenuBorder { get { return Theme.InputBorder; } }
        public override Color MenuItemBorder { get { return Theme.AccentSoft; } }
        public override Color MenuItemSelected { get { return Theme.AccentSoft; } }
        public override Color SeparatorDark { get { return Theme.CardBorder; } }
    }

    sealed class DeviceListControl : Control
    {
        List<AdbDevice> items = new List<AdbDevice>();
        string selectedSerial;
        int hoverDisconnect = -1;
        public bool WifiMode = true;
        public event EventHandler SelectionChanged;
        public event Action<AdbDevice> DisconnectRequested;

        public AdbDevice SelectedDevice
        {
            get { return items.Find(d => d.Serial == selectedSerial); }
        }

        public DeviceListControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        public void SetDevices(List<AdbDevice> list, string preferredSerial)
        {
            items = list ?? new List<AdbDevice>();
            if (items.Exists(d => d.Serial == preferredSerial))
                selectedSerial = preferredSerial;
            else
            {
                var ready = items.Find(d => d.State == "device");
                selectedSerial = ready != null ? ready.Serial : (items.Count > 0 ? items[0].Serial : null);
            }
            Height = items.Count == 0 ? Theme.S(54) : items.Count * Theme.S(50) + (items.Count - 1) * Theme.S(6);
            Cursor = items.Count > 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        Rectangle RowRect(int i)
        {
            int h = Theme.S(50), gap = Theme.S(6);
            return new Rectangle(0, i * (h + gap), Width - 1, h - 1);
        }

        Rectangle DisconnectRect(Rectangle row)
        {
            int w = Theme.S(72), h = Theme.S(26);
            return new Rectangle(row.Right - w - Theme.S(10), row.Top + (row.Height - h) / 2, w, h);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hd = -1;
            for (int i = 0; i < items.Count; i++)
                if (items[i].IsWifi && DisconnectRect(RowRect(i)).Contains(e.Location)) hd = i;
            if (hd != hoverDisconnect) { hoverDisconnect = hd; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hoverDisconnect = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < items.Count; i++)
            {
                var row = RowRect(i);
                if (!row.Contains(e.Location)) continue;
                if (items[i].IsWifi && DisconnectRect(row).Contains(e.Location))
                {
                    if (DisconnectRequested != null) DisconnectRequested(items[i]);
                    return;
                }
                if (selectedSerial != items[i].Serial)
                {
                    selectedSerial = items[i].Serial;
                    Invalidate();
                    if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
                }
                return;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Card);

            if (items.Count == 0)
            {
                var box = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var path = Theme.RoundRect(box, Theme.S(8)))
                using (var b = new SolidBrush(Theme.Bg))
                using (var p = new Pen(Theme.CardBorder))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }
                int dot = Theme.S(8);
                using (var b = new SolidBrush(Theme.Subtle))
                    g.FillEllipse(b, Theme.S(14), Theme.S(14), dot, dot);
                string emptyTitle = WifiMode ? "Belum tersambung lewat Wi-Fi" : "Belum tersambung lewat Kabel USB";
                string emptySub = WifiMode
                    ? "Masukkan IP:Port HP di bawah, lalu klik Sambungkan."
                    : "Colok kabel data USB ke PC & aktifkan Debugging USB di HP.";
                TextRenderer.DrawText(g, emptyTitle, Theme.FontBold,
                    new Rectangle(Theme.S(28), Theme.S(8), Width - Theme.S(36), Theme.S(20)), Theme.Fg, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, emptySub, Theme.FontSmall,
                    new Rectangle(Theme.S(28), Theme.S(28), Width - Theme.S(36), Theme.S(18)), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                return;
            }

            for (int i = 0; i < items.Count; i++)
            {
                var d = items[i];
                var row = RowRect(i);
                bool sel = d.Serial == selectedSerial;
                bool ready = d.State == "device";

                using (var path = Theme.RoundRect(row, Theme.S(8)))
                using (var b = new SolidBrush(sel ? Theme.AccentSoft : Theme.Input))
                using (var p = new Pen(sel ? Theme.Accent : Theme.InputBorder))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }

                int dot = Theme.S(9);
                using (var b = new SolidBrush(ready ? Theme.Accent : Theme.Warn))
                    g.FillEllipse(b, row.X + Theme.S(12), row.Y + (row.Height - dot) / 2, dot, dot);

                string name = string.IsNullOrEmpty(d.Model) ? d.Serial : d.Model;
                string badge = d.BadgeText;
                string sub = ready
                    ? (string.IsNullOrEmpty(d.Model) ? "Tersambung  ·  Siap" : d.Serial + "  ·  Tersambung")
                    : (d.State == "unauthorized" ? "Lihat layar HP, lalu ketuk Izinkan" : d.Serial + "  ·  " + d.State);

                int badgeW = Math.Max(Theme.S(42), TextRenderer.MeasureText(g, badge, Theme.FontSmallBold).Width + Theme.S(12));
                int rightMax = d.IsWifi ? DisconnectRect(row).Left - Theme.S(8) : row.Right - Theme.S(12);
                int tx = row.X + Theme.S(28);
                var nameSize = TextRenderer.MeasureText(g, name, Theme.FontBold);
                TextRenderer.DrawText(g, name, Theme.FontBold,
                    new Rectangle(tx, row.Y + Theme.S(7), Math.Max(40, rightMax - tx - badgeW - Theme.S(8)), Theme.S(20)),
                    Theme.Fg, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                int bx = Math.Min(rightMax - badgeW, tx + nameSize.Width + Theme.S(4));
                var badgeRect = new Rectangle(bx, row.Y + Theme.S(8), badgeW, Theme.S(17));
                using (var bp = Theme.RoundRect(badgeRect, Theme.S(4)))
                using (var bb = new SolidBrush(Theme.Bg))
                    g.FillPath(bb, bp);
                Color badgeFg = !d.IsWifi ? Theme.Muted : (d.WifiBand == "2.4G" ? Theme.Warn : Theme.AccentHover);
                TextRenderer.DrawText(g, badge, Theme.FontSmallBold, badgeRect,
                    badgeFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(g, sub, Theme.FontSmall,
                    new Rectangle(tx, row.Y + Theme.S(26), Math.Max(40, rightMax - tx), Theme.S(18)),
                    ready ? Theme.Muted : Theme.Warn, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                if (d.IsWifi)
                {
                    var dr = DisconnectRect(row);
                    using (var dp = Theme.RoundRect(dr, Theme.S(5)))
                    using (var db = new SolidBrush(hoverDisconnect == i ? Theme.InputHover : Theme.Bg))
                    using (var pen = new Pen(hoverDisconnect == i ? Theme.Danger : Theme.InputBorder))
                    {
                        g.FillPath(db, dp);
                        g.DrawPath(pen, dp);
                    }
                    TextRenderer.DrawText(g, "Putuskan", Theme.FontSmallBold, dr,
                        hoverDisconnect == i ? Theme.DangerHover : Theme.Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
        }
    }
}
