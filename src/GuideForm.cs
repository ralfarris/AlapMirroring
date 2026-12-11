using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AlapMirroring
{
    sealed class GuideForm : Form
    {
        static readonly Color SurfaceDark = ColorTranslator.FromHtml("#14171D");
        readonly GuideCanvas canvas;
        readonly SlimPillScrollbar scrollbar;

        static int S(int px) { return Theme.S(px); }

        public GuideForm()
        {
            Text = "Panduan Pemakaian — AlapMirroring";
            Icon = Theme.MakeAppIcon();
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            KeyPreview = true;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            ForeColor = Theme.Fg;
            Font = Theme.FontRegular;

            int winW = S(500), winH = S(530);
            ClientSize = new Size(winW, winH);

            int padX = S(20);
            int innerW = winW - padX * 2;

            var lblTitle = new Label
            {
                Text = "Panduan Cara Pakai",
                Font = Theme.FontTitle,
                ForeColor = Theme.Fg,
                AutoSize = true,
                Location = new Point(padX, S(16))
            };
            var lblSub = new Label
            {
                Text = "Ikuti langkah berurutan dari persiapan HP sampai tampil di OBS.",
                Font = Theme.FontSmall,
                ForeColor = Theme.Muted,
                AutoSize = true,
                Location = new Point(padX, S(41))
            };
            Controls.Add(lblTitle);
            Controls.Add(lblSub);

            int cardTop = S(68);
            int cardH = winH - cardTop - S(62);
            var card = new CardPanel
            {
                Location = new Point(padX, cardTop),
                Size = new Size(innerW, cardH),
                FillColor = SurfaceDark,
                BorderColor = Theme.CardBorder,
                Radius = S(10)
            };

            int sbW = S(14);
            scrollbar = new SlimPillScrollbar
            {
                Location = new Point(innerW - sbW - S(2), S(4)),
                Size = new Size(sbW, cardH - S(8))
            };
            canvas = new GuideCanvas(BuildEntries())
            {
                Location = new Point(S(16), S(8)),
                Size = new Size(innerW - S(16) - sbW - S(8), cardH - S(16)),
                BackColor = SurfaceDark
            };

            scrollbar.ValueChanged += (s, e) => canvas.ScrollOffset = scrollbar.Value;
            scrollbar.SetMetrics(canvas.Height, canvas.TotalHeight);

            card.Controls.Add(canvas);
            card.Controls.Add(scrollbar);
            Controls.Add(card);

            var btnClose = new ModernButton("Mengerti", BtnKind.Primary)
            {
                Size = new Size(S(104), S(34)),
                Location = new Point(winW - padX - S(104), card.Bottom + S(14))
            };
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnClose);

            var lblHint = new Label
            {
                Text = "Gunakan scroll mouse di kanan untuk membaca sampai bawah.",
                Font = Theme.FontSmall,
                ForeColor = Theme.Subtle,
                AutoSize = true,
                Location = new Point(padX, card.Bottom + S(21))
            };
            Controls.Add(lblHint);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkWindow(Handle);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            scrollbar.Value -= e.Delta * S(46) / 120;
            base.OnMouseWheel(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { scrollbar.Value += S(36); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { scrollbar.Value -= S(36); e.Handled = true; }
            else if (e.KeyCode == Keys.PageDown) { scrollbar.Value += canvas.Height - S(40); e.Handled = true; }
            else if (e.KeyCode == Keys.PageUp) { scrollbar.Value -= canvas.Height - S(40); e.Handled = true; }
            else if (e.KeyCode == Keys.Home) { scrollbar.Value = 0; e.Handled = true; }
            else if (e.KeyCode == Keys.End) { scrollbar.Value = scrollbar.MaxScroll; e.Handled = true; }
            base.OnKeyDown(e);
        }

        static List<GuideEntry> BuildEntries()
        {
            return new List<GuideEntry>
            {
                GuideEntry.Heading("1. Persiapan Pertama di HP (Cukup Sekali)"),
                GuideEntry.Step("1", "Buka Pengaturan HP > Tentang Ponsel, lalu ketuk Nomor Versi (Build Number) 7 kali cepat sampai muncul pesan Opsi Pengembang aktif."),
                GuideEntry.Step("2", "Buka menu Opsi Pengembang (Developer Options), lalu aktifkan Wireless Debugging (Proses Debug Nirkabel). Pastikan HP dan PC berada di Wi-Fi yang sama."),
                GuideEntry.Note("Khusus Xiaomi / POCO / Redmi: aktifkan juga menu \"USB Debugging (Setelan Keamanan)\" agar layar HP bisa diklik menggunakan mouse PC."),

                GuideEntry.Heading("2. Sambung Tanpa Kabel (Android 11+)"),
                GuideEntry.Step("1", "Klik tulisan \"HP baru? Pair kode 6 digit\" di halaman utama aplikasi ini."),
                GuideEntry.Step("2", "Di halaman Wireless Debugging HP, ketuk \"Pair device with pairing code\" (Sambungkan dengan kode). Layar HP akan menampilkan IP:Port Pair dan 6 angka."),
                GuideEntry.Step("3", "Ketik IP:Port Pair beserta 6 angka tersebut ke aplikasi, lalu klik Pair. Langkah Pair ini hanya perlu dilakukan sekali untuk PC ini."),
                GuideEntry.Step("4", "Lihat kembali halaman utama Wireless Debugging di HP. Masukkan angka IP:Port utama yang tampil di sana ke kotak atas aplikasi, lalu klik Sambungkan."),
                GuideEntry.Step("5", "Setelah nama HP muncul bertanda hijau, klik tombol Mulai Mirroring."),

                GuideEntry.Heading("3. Sambung Lewat Kabel USB (Semua Android)"),
                GuideEntry.Step("1", "Nyalakan USB Debugging di Opsi Pengembang HP, lalu colok kabel data USB dari HP ke PC."),
                GuideEntry.Step("2", "Saat muncul jendela izin di layar HP, centang \"Selalu izinkan\" lalu ketuk Izinkan (Allow), kemudian klik Refresh di aplikasi."),
                GuideEntry.Step("3", "Ingin cabut kabel setelah tersambung? Klik tombol \"USB ke Wi-Fi\". Tunggu status berubah hijau, lalu kabel USB aman dicabut."),

                GuideEntry.Heading("4. Memasukkan ke Streamlabs / OBS Studio"),
                GuideEntry.Step("1", "Pilih mode \"Layar HP\" (untuk live game) atau \"Kamera Webcam\" (HP jadi facecam jernih tanpa garis menu kamera), lalu klik Mulai Mirroring."),
                GuideEntry.Step("2", "Di Streamlabs atau OBS, tambahkan Source baru > pilih Window Capture."),
                GuideEntry.Step("3", "Pada daftar Window, pilih \"[scrcpy.exe]: PhoneStream\". Jika tampilan hitam, ubah Capture Method menjadi \"Windows 10 (1903 and up)\"."),

                GuideEntry.Heading("5. Tips Biar Lancar & Minim Delay"),
                GuideEntry.Tip("Gunakan Wi-Fi 5 GHz", "Sinyal Wi-Fi 5 GHz jauh lebih stabil dan responsif dibanding Wi-Fi 2.4 GHz saat live streaming."),
                GuideEntry.Tip("Gambar Patah-patah?", "Buka menu \"Pengaturan Stream & Log\", ubah Buffer Wi-Fi ke 30 ms atau turunkan Bitrate ke 4M."),
                GuideEntry.Tip("Biar HP Tidak Panas", "Nyalakan \"Matikan layar fisik HP\". Layar HP akan mati dan dingin, tetapi tampilan di PC tetap menyala normal.")
            };
        }
    }

    enum GuideKind { Heading, Step, Tip, Note }

    sealed class GuideEntry
    {
        public GuideKind Kind;
        public string Badge;
        public string Body;

        public static GuideEntry Heading(string title) { return new GuideEntry { Kind = GuideKind.Heading, Body = title }; }
        public static GuideEntry Step(string num, string body) { return new GuideEntry { Kind = GuideKind.Step, Badge = num, Body = body }; }
        public static GuideEntry Tip(string title, string body) { return new GuideEntry { Kind = GuideKind.Tip, Badge = title, Body = body }; }
        public static GuideEntry Note(string body) { return new GuideEntry { Kind = GuideKind.Note, Body = body }; }
    }

    sealed class GuideCanvas : Control
    {
        const TextFormatFlags WrapFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top;
        static readonly Font HeadingFont = new Font("Segoe UI", 10f, FontStyle.Bold);
        static readonly Color NoteBg = ColorTranslator.FromHtml("#1B212B");

        readonly List<GuideEntry> entries;
        int scrollOffset;
        int cachedWidth = -1;
        int totalHeight;

        public int TotalHeight
        {
            get { EnsureMeasured(); return totalHeight; }
        }

        public int ScrollOffset
        {
            get { return scrollOffset; }
            set { if (scrollOffset != value) { scrollOffset = value; Invalidate(); } }
        }

        static int S(int px) { return Theme.S(px); }

        public GuideCanvas(List<GuideEntry> list)
        {
            entries = list;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnResize(EventArgs e)
        {
            cachedWidth = -1;
            base.OnResize(e);
        }

        void EnsureMeasured()
        {
            if (cachedWidth == Width && Width > 0) return;
            cachedWidth = Width;
            totalHeight = RenderOrMeasure(null);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(BackColor);
            EnsureMeasured();
            RenderOrMeasure(e.Graphics);
        }

        int RenderOrMeasure(Graphics g)
        {
            int w = Math.Max(100, Width - S(4));
            int y = S(6);

            for (int i = 0; i < entries.Count; i++)
            {
                var it = entries[i];
                if (it.Kind == GuideKind.Heading)
                {
                    if (i > 0) y += S(12);
                    int tx = S(10);
                    int h = Measure(it.Body, HeadingFont, w - tx) + S(2);
                    if (g != null)
                    {
                        int dy = y - scrollOffset;
                        var bar = new Rectangle(0, dy + S(3), S(3), Math.Max(S(12), h - S(6)));
                        using (var path = Theme.RoundRect(bar, 2))
                        using (var b = new SolidBrush(Theme.Accent))
                            g.FillPath(b, path);
                        TextRenderer.DrawText(g, it.Body, HeadingFont, new Rectangle(tx, dy, w - tx, h), Theme.Fg, WrapFlags);
                    }
                    y += h + S(8);
                }
                else if (it.Kind == GuideKind.Step)
                {
                    int badgeD = S(20);
                    int tx = badgeD + S(10);
                    int tw = w - tx;
                    int h = Math.Max(badgeD, Measure(it.Body, Theme.FontRegular, tw) + S(2));
                    if (g != null)
                    {
                        int dy = y - scrollOffset;
                        var circle = new Rectangle(0, dy + S(1), badgeD, badgeD);
                        using (var b = new SolidBrush(Theme.AccentSoft))
                            g.FillEllipse(b, circle);
                        using (var p = new Pen(Theme.Accent, 1f))
                            g.DrawEllipse(p, circle);
                        TextRenderer.DrawText(g, it.Badge, Theme.FontSmallBold, circle, Theme.AccentHover,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        TextRenderer.DrawText(g, it.Body, Theme.FontRegular, new Rectangle(tx, dy, tw, h), Theme.Muted, WrapFlags);
                    }
                    y += h + S(8);
                }
                else if (it.Kind == GuideKind.Note)
                {
                    int pad = S(10);
                    int tw = w - pad * 2;
                    int th = Measure(it.Body, Theme.FontSmall, tw) + S(2);
                    int boxH = th + pad * 2;
                    if (g != null)
                    {
                        int dy = y - scrollOffset;
                        var box = new Rectangle(0, dy, w - 1, boxH - 1);
                        using (var path = Theme.RoundRect(box, S(7)))
                        using (var b = new SolidBrush(NoteBg))
                        using (var p = new Pen(Theme.CardBorder))
                        {
                            g.FillPath(b, path);
                            g.DrawPath(p, path);
                        }
                        TextRenderer.DrawText(g, it.Body, Theme.FontSmall, new Rectangle(pad, dy + pad, tw, th), Theme.Fg, WrapFlags);
                    }
                    y += boxH + S(8);
                }
                else if (it.Kind == GuideKind.Tip)
                {
                    int th1 = Measure(it.Badge, Theme.FontBold, w) + S(1);
                    int th2 = Measure(it.Body, Theme.FontRegular, w) + S(2);
                    if (g != null)
                    {
                        int dy = y - scrollOffset;
                        TextRenderer.DrawText(g, it.Badge, Theme.FontBold, new Rectangle(0, dy, w, th1), Theme.AccentHover, WrapFlags);
                        TextRenderer.DrawText(g, it.Body, Theme.FontRegular, new Rectangle(0, dy + th1 + S(2), w, th2), Theme.Muted, WrapFlags);
                    }
                    y += th1 + th2 + S(10);
                }
            }
            return y + S(6);
        }

        static int Measure(string text, Font font, int maxW)
        {
            return TextRenderer.MeasureText(text, font, new Size(Math.Max(40, maxW), 0), WrapFlags).Height;
        }
    }
}
