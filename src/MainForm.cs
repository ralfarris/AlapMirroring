using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AlapMirroring
{
    enum StatusTone { Idle, Ok, Busy, Warn, Error }

    sealed class MainForm : Form
    {
        static readonly string[] MaxSizeKeys = { "Asli / Default", "1080", "720", "1280", "1600" };
        static readonly string[] MaxSizeLabels = { "Asli (Penuh)", "1080p (Tajam)", "720p (Ringan)", "1280p", "1600p" };
        static readonly string[] FpsKeys = { "60", "30", "90", "120" };
        static readonly string[] FpsLabels = { "60 FPS", "30 FPS", "90 FPS", "120 FPS" };
        static readonly string[] CamFpsKeys = { "30", "60" };
        static readonly string[] CamFpsLabels = { "30 FPS", "60 FPS" };
        static readonly string[] DefaultCamSizes = { "1920x1080", "1280x720" };
        static readonly int[] BufferValues = { -1, 0, 20, 50, 100 };
        static readonly string[] BufferLabels = { "Otomatis (Pintar)", "0 ms (Kabel USB)", "20 ms (Hotspot 5G)", "50 ms (Wi-Fi 5G)", "100 ms (Anti Patah 2.4G)" };

        readonly Adb adb;
        readonly string cfgPath;
        readonly AppConfig cfg;
        List<AdbDevice> devices = new List<AdbDevice>();
        Process scrcpyProc;
        bool loading;
        bool pairOpen;
        bool advOpen;

        Panel scrollHost, scrollContent;
        SlimPillScrollbar mainScroll;
        GuideForm guideWindow;
        HelpButton btnGuide;
        ModernButton btnRefresh, btnHotspot, btnTcpip, btnConnect, btnTogglePair, btnPair, btnListCam, btnToggleAdv, btnShowLog, btnMain;
        CardPanel cardConn, cardHotspot, cardMode, cardAdv;
        Panel pnlPair, pnlScreen, pnlCamera, pnlStatus;
        DeviceListControl devList;
        DarkInput inConnect, inPairAddr, inPairCode, inTitle, inCmd;
        ContextMenuStrip menuHistory;
        SegmentedTabs tabsConn, tabsMode;
        DarkCombo cbMaxSize, cbFps, cbFacing, cbCamSize, cbCamFps, cbBitrate, cbCodec, cbBuffer;
        ToggleRow tgAudio, tgControl, tgScreenOff, tgFlip, tgMuteMic, tgOnTop, tgFullscreen, tgPriority, tgLock5555, tgAutoClose;
        LogView logView;
        string lastScrcpyIssue;
        HotspotStatus hotspot = new HotspotStatus();
        WlanLowLatencySession wlanSession;
        PhoneRadioOptimizer phoneOpt;

        StatusTone statusTone = StatusTone.Idle;
        string statusText = "Siap.";

        static int S(int px) { return Theme.S(px); }

        public MainForm(string baseDir)
        {
            adb = new Adb(Path.Combine(baseDir, "bin"));
            cfgPath = Path.Combine(baseDir, "config.json");
            string warn;
            cfg = AppConfig.Load(cfgPath, out warn);

            BuildUi();
            ApplyConfigToUi();
            Relayout();

            if (warn != null) Log(warn);
            if (!File.Exists(adb.AdbPath) || !File.Exists(adb.ScrcpyPath))
                SetStatus(StatusTone.Error, "File bin\\scrcpy.exe atau adb.exe tidak ditemukan.");

            Shown += async (s, e) => await Busy(btnRefresh, RefreshDevices);
            FormClosing += OnFormClosing;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyDarkWindow(Handle);
        }

        void BuildUi()
        {
            SuspendLayout();
            Text = "AlapMirroring";
            Icon = Theme.MakeAppIcon();
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Fg;
            Font = Theme.FontRegular;

            int formW = S(464);
            ClientSize = new Size(formW, S(580));

            scrollHost = new Panel { Location = Point.Empty, Width = formW, BackColor = Theme.Bg };
            scrollContent = new Panel { Location = Point.Empty, Width = formW, BackColor = Theme.Bg };
            mainScroll = new SlimPillScrollbar { Width = S(13), Visible = false };
            mainScroll.ValueChanged += (s, e) => scrollContent.Top = -mainScroll.Value;
            scrollHost.Controls.Add(mainScroll);
            scrollHost.Controls.Add(scrollContent);
            Controls.Add(scrollHost);

            int padX = S(18);
            int contentW = formW - padX * 2;

            var lblTitle = new Label
            {
                Text = "AlapMirroring", Font = Theme.FontTitle, ForeColor = Theme.Fg,
                AutoSize = true, Location = new Point(padX, S(14))
            };
            btnGuide = new HelpButton("Panduan") { Width = S(96), Height = S(28) };
            btnGuide.Location = new Point(formW - padX - btnGuide.Width, S(13));
            btnGuide.Click += (s, e) => OpenGuide();
            scrollContent.Controls.Add(lblTitle);
            scrollContent.Controls.Add(btnGuide);

            cardConn = BuildConnectionCard(contentW);
            scrollContent.Controls.Add(cardConn);

            cardMode = BuildModeCard(contentW);
            scrollContent.Controls.Add(cardMode);

            btnToggleAdv = new ModernButton("Pengaturan Siaran & Log  ▾", BtnKind.Ghost) { Width = contentW, Height = S(30) };
            btnToggleAdv.Click += (s, e) =>
            {
                advOpen = !advOpen;
                btnToggleAdv.Text = advOpen ? "Pengaturan Siaran & Log  ▴" : "Pengaturan Siaran & Log  ▾";
                if (advOpen) { btnShowLog.Visible = false; logView.ScrollToBottom(); }
                Relayout();
            };
            scrollContent.Controls.Add(btnToggleAdv);

            cardAdv = BuildAdvancedCard(contentW);
            scrollContent.Controls.Add(cardAdv);

            pnlStatus = BuildStatusBar(contentW);
            scrollContent.Controls.Add(pnlStatus);

            btnMain = new ModernButton("Mulai Mirroring", BtnKind.Primary) { Width = contentW, Height = S(46) };
            btnMain.Click += async (s, e) =>
            {
                if (scrcpyProc == null) await DoStart();
                else await DoStop();
            };
            scrollContent.Controls.Add(btnMain);

            ResumeLayout(false);
        }

        void OpenGuide()
        {
            if (guideWindow != null && !guideWindow.IsDisposed)
            {
                guideWindow.BringToFront();
                guideWindow.Focus();
                return;
            }
            guideWindow = new GuideForm();
            guideWindow.Show(this);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (mainScroll != null && mainScroll.Visible)
                mainScroll.Value -= e.Delta * S(44) / 120;
            base.OnMouseWheel(e);
        }

        bool IsWifiTab { get { return tabsConn == null || tabsConn.SelectedIndex == 0; } }

        List<AdbDevice> FilteredDevices()
        {
            bool wantWifi = IsWifiTab;
            return devices.FindAll(d => d.IsWifi == wantWifi);
        }

        void ApplyFilteredDevices(string preferredSerial)
        {
            devList.WifiMode = IsWifiTab;
            devList.SetDevices(FilteredDevices(), preferredSerial);
        }

        CardPanel BuildConnectionCard(int w)
        {
            var card = new CardPanel { Width = w };
            int pad = S(14);
            int innerW = w - pad * 2;

            var lblConn = new Label
            {
                Text = "Koneksi Perangkat", Font = Theme.FontSmallBold, ForeColor = Theme.Muted,
                BackColor = Theme.Card, UseMnemonic = false, AutoSize = true, Location = new Point(pad, S(13))
            };
            btnRefresh = new ModernButton("Muat Ulang", BtnKind.Ghost) { Width = S(84), Height = S(24), Font = Theme.FontSmallBold };
            btnRefresh.Location = new Point(w - pad - btnRefresh.Width, S(10));
            btnRefresh.Click += async (s, e) => await Busy(btnRefresh, RefreshDevices);
            card.Controls.Add(lblConn);
            card.Controls.Add(btnRefresh);

            tabsConn = new SegmentedTabs("Tanpa Kabel (Wi-Fi)", "Kabel USB") { Location = new Point(pad, S(38)), Width = innerW };
            tabsConn.SelectedChanged += (s, e) =>
            {
                if (loading) return;
                SyncConfigFromUi();
                SaveConfig();
                ApplyFilteredDevices(cfg.LastSerial);
                UpdateConnectionStatusQuiet();
                UpdatePreview();
                Relayout();
            };
            card.Controls.Add(tabsConn);

            cardHotspot = BuildHotspotStrip(innerW);
            cardHotspot.Location = new Point(pad, tabsConn.Bottom + S(8));
            card.Controls.Add(cardHotspot);

            devList = new DeviceListControl { Location = new Point(pad, cardHotspot.Bottom + S(8)), Width = innerW };
            devList.SetDevices(devices, null);
            devList.SelectionChanged += (s, e) => UpdatePreview();
            devList.DisconnectRequested += async d => await DoDisconnect(d);
            card.Controls.Add(devList);

            btnTcpip = new ModernButton("Pindah ke Tanpa Kabel (Port 5555)", BtnKind.Ghost)
            {
                Width = innerW, Height = S(28), Font = Theme.FontSmallBold, Visible = false
            };
            btnTcpip.Click += async (s, e) => await Busy(btnTcpip, DoUsbToWireless);
            card.Controls.Add(btnTcpip);

            int btnW = S(108);
            inConnect = new DarkInput("IP:Port HP (contoh 192.168.1.5:41234)") { Width = innerW - btnW - S(8), Height = S(34) };
            btnConnect = new ModernButton("Sambungkan", BtnKind.Secondary) { Width = btnW, Height = S(34) };
            btnConnect.Click += async (s, e) => await Busy(btnConnect, DoConnect);
            inConnect.Inner.KeyDown += async (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await Busy(btnConnect, DoConnect); }
            };
            menuHistory = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false, Font = Theme.FontRegular };
            inConnect.DropClicked += (s, e) => ShowHistoryMenu();
            card.Controls.Add(inConnect);
            card.Controls.Add(btnConnect);

            btnTogglePair = new ModernButton("HP baru? Sandingkan kode 6 angka  ▾", BtnKind.Ghost) { Width = innerW, Height = S(26) };
            btnTogglePair.Font = Theme.FontSmallBold;
            btnTogglePair.Click += (s, e) =>
            {
                pairOpen = !pairOpen;
                btnTogglePair.Text = pairOpen ? "Tutup menu Sandingkan  ▴" : "HP baru? Sandingkan kode 6 angka  ▾";
                Relayout();
                if (pairOpen) inPairAddr.Inner.Focus();
            };
            card.Controls.Add(btnTogglePair);

            pnlPair = new Panel { Width = innerW, BackColor = Theme.Card, Visible = false };
            var hint = MakeCaption("Di HP: Opsi Pengembang > Proses debug nirkabel > Sandingkan dengan kode", innerW);
            hint.Location = new Point(0, S(2));
            int pairBtnW = S(92), codeW = S(76), addrW = innerW - codeW - pairBtnW - S(12);
            inPairAddr = new DarkInput("IP:Port Sanding") { Location = new Point(0, S(22)), Width = addrW, Height = S(34) };
            inPairCode = new DarkInput("6 Angka", 6) { Location = new Point(addrW + S(6), S(22)), Width = codeW, Height = S(34) };
            btnPair = new ModernButton("Sandingkan", BtnKind.Secondary) { Location = new Point(addrW + codeW + S(12), S(22)), Width = pairBtnW, Height = S(34) };
            btnPair.Click += async (s, e) => await Busy(btnPair, DoPair);
            inPairCode.Inner.KeyDown += async (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await Busy(btnPair, DoPair); }
            };
            pnlPair.Controls.Add(hint);
            pnlPair.Controls.Add(inPairAddr);
            pnlPair.Controls.Add(inPairCode);
            pnlPair.Controls.Add(btnPair);
            pnlPair.Height = S(60);
            card.Controls.Add(pnlPair);

            return card;
        }

        CardPanel BuildHotspotStrip(int w)
        {
            var box = new CardPanel
            {
                Width = w, Height = S(48),
                FillColor = Theme.Bg, BorderColor = Theme.CardBorder, Radius = S(8)
            };
            btnHotspot = new ModernButton("Aktifkan", BtnKind.Secondary)
            {
                Width = S(84), Height = S(28), Font = Theme.FontSmallBold,
                Location = new Point(w - S(94), S(10))
            };
            btnHotspot.Click += async (s, e) => await Busy(btnHotspot, DoToggleHotspot);
            box.Controls.Add(btnHotspot);

            box.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int dot = S(8);
                Color dotCol = hotspot.IsOn ? (hotspot.Is5Ghz ? Theme.Accent : Theme.Warn) : Theme.Subtle;
                using (var b = new SolidBrush(dotCol))
                    g.FillEllipse(b, S(12), S(12), dot, dot);

                int textW = btnHotspot.Left - S(32);
                string title = hotspot.IsOn
                    ? (hotspot.Is5Ghz ? "Hotspot PC 5 GHz Aktif (Setara Kabel)" : "Hotspot PC Aktif (2.4 GHz)")
                    : "Hotspot Langsung PC 5 GHz (Setara Kabel)";
                string sub = hotspot.IsOn
                    ? "Sambung Wi-Fi HP ke: " + hotspot.Ssid + "   ·   Sandi: " + hotspot.Passphrase
                    : "Nyalakan agar HP nyambung langsung ke PC tanpa lewat router";

                TextRenderer.DrawText(g, title, Theme.FontSmallBold, new Rectangle(S(26), S(6), textW, S(18)),
                    hotspot.IsOn ? Theme.AccentHover : Theme.Fg, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, sub, Theme.FontSmall, new Rectangle(S(26), S(24), textW, S(18)),
                    Theme.Muted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            return box;
        }

        async Task DoToggleHotspot()
        {
            bool targetOn = !hotspot.IsOn;
            SetStatus(StatusTone.Busy, targetOn ? "Menyalakan Hotspot PC 5 GHz..." : "Mematikan Hotspot PC...");
            hotspot = await DirectHotspot.SetEnabledAsync(targetOn);
            UpdateHotspotStripVisual();
            if (hotspot.Error != null)
            {
                SetStatus(StatusTone.Error, "Hotspot gagal: " + hotspot.Error);
                return;
            }
            if (hotspot.IsOn)
            {
                SetStatus(StatusTone.Ok, "Hotspot 5 GHz '" + hotspot.Ssid + "' aktif! Sambungkan Wi-Fi HP ke '" + hotspot.Ssid + "', lalu klik Muat Ulang.");
                await RefreshDevices();
            }
            else
            {
                SetStatus(StatusTone.Idle, "Hotspot PC dimatikan.");
                await RefreshDevices();
            }
        }

        void UpdateHotspotStripVisual()
        {
            if (cardHotspot == null) return;
            bool shouldShow = hotspot.Supported && IsWifiTab;
            bool visChanged = cardHotspot.Visible != shouldShow;
            cardHotspot.Visible = shouldShow;
            cardHotspot.BorderColor = hotspot.IsOn ? Theme.Accent : Theme.CardBorder;
            btnHotspot.Text = hotspot.IsOn ? "Matikan" : "Aktifkan";
            btnHotspot.Kind = hotspot.IsOn ? BtnKind.Ghost : BtnKind.Secondary;
            btnHotspot.Invalidate();
            cardHotspot.Invalidate();
            if (visChanged) Relayout();
        }

        CardPanel BuildModeCard(int w)
        {
            var card = new CardPanel { Width = w };
            int pad = S(14);
            int innerW = w - pad * 2;
            int halfW = (innerW - S(10)) / 2;

            tabsMode = new SegmentedTabs("Layar HP", "Kamera HP") { Location = new Point(pad, pad), Width = innerW };
            tabsMode.SelectedChanged += (s, e) => OnOptionChanged();
            card.Controls.Add(tabsMode);

            pnlScreen = new Panel { Location = new Point(pad, tabsMode.Bottom + S(12)), Width = innerW, BackColor = Theme.Card };
            pnlScreen.Controls.Add(MakeFieldLabel("Kualitas Gambar", 0, 0));
            pnlScreen.Controls.Add(MakeFieldLabel("Kelancaran", halfW + S(10), 0));
            cbMaxSize = MakeCombo(MaxSizeLabels, 0, S(19), halfW);
            cbFps = MakeCombo(FpsLabels, halfW + S(10), S(19), innerW - halfW - S(10));
            pnlScreen.Controls.Add(cbMaxSize);
            pnlScreen.Controls.Add(cbFps);

            int ty = cbMaxSize.Bottom + S(10);
            tgAudio = new ToggleRow("Kirim suara HP ke PC") { Location = new Point(0, ty), Width = innerW };
            tgControl = new ToggleRow("Kendalikan HP dari PC (Mouse & Keyboard)") { Location = new Point(0, tgAudio.Bottom + S(4)), Width = innerW };
            tgScreenOff = new ToggleRow("Matikan layar fisik HP", "HP tetap dingin & hemat baterai saat siaran")
            { Location = new Point(0, tgControl.Bottom + S(4)), Width = innerW };
            pnlScreen.Controls.Add(tgAudio);
            pnlScreen.Controls.Add(tgControl);
            pnlScreen.Controls.Add(tgScreenOff);
            pnlScreen.Height = tgScreenOff.Bottom;
            card.Controls.Add(pnlScreen);

            pnlCamera = new Panel { Location = pnlScreen.Location, Width = innerW, BackColor = Theme.Card, Visible = false };
            pnlCamera.Controls.Add(MakeFieldLabel("Posisi Kamera", 0, 0));
            pnlCamera.Controls.Add(MakeFieldLabel("Kelancaran", halfW + S(10), 0));
            cbFacing = MakeCombo(new[] { "Belakang", "Depan" }, 0, S(19), halfW);
            cbCamFps = MakeCombo(CamFpsLabels, halfW + S(10), S(19), innerW - halfW - S(10));
            pnlCamera.Controls.Add(cbFacing);
            pnlCamera.Controls.Add(cbCamFps);

            int ry = cbFacing.Bottom + S(8);
            pnlCamera.Controls.Add(MakeFieldLabel("Resolusi Kamera", 0, ry));
            int cekW = S(108);
            cbCamSize = MakeCombo(DefaultCamSizes, 0, ry + S(19), innerW - cekW - S(8));
            btnListCam = new ModernButton("Cek Kamera", BtnKind.Secondary)
            { Location = new Point(cbCamSize.Right + S(8), ry + S(19)), Width = cekW, Height = cbCamSize.Height };
            btnListCam.Click += async (s, e) => await Busy(btnListCam, DoListCameras);
            pnlCamera.Controls.Add(cbCamSize);
            pnlCamera.Controls.Add(btnListCam);

            int cty = cbCamSize.Bottom + S(10);
            tgFlip = new ToggleRow("Cerminkan gambar horizontal") { Location = new Point(0, cty), Width = innerW };
            tgMuteMic = new ToggleRow("Bisukan mikrofon HP", "Supaya tidak bentrok dengan mikrofon utama PC")
            { Location = new Point(0, tgFlip.Bottom + S(6)), Width = innerW };
            pnlCamera.Controls.Add(tgFlip);
            pnlCamera.Controls.Add(tgMuteMic);
            pnlCamera.Height = tgMuteMic.Bottom;
            card.Controls.Add(pnlCamera);

            Watch(cbMaxSize, cbFps, cbFacing, cbCamFps, cbCamSize);
            WatchToggles(tgAudio, tgControl, tgScreenOff, tgFlip, tgMuteMic);
            return card;
        }

        CardPanel BuildAdvancedCard(int w)
        {
            var card = new CardPanel { Width = w, Visible = false };
            int pad = S(14);
            int innerW = w - pad * 2;
            int colGap = S(8);
            int c1W = S(90), c2W = S(86), c3W = innerW - c1W - c2W - colGap * 2;

            card.Controls.Add(MakeFieldLabel("Bitrate", pad, pad));
            card.Controls.Add(MakeFieldLabel("Codec", pad + c1W + colGap, pad));
            card.Controls.Add(MakeFieldLabel("Buffer Wi-Fi", pad + c1W + c2W + colGap * 2, pad));

            cbBitrate = MakeCombo(new[] { "2M", "3M", "4M", "6M", "8M", "12M", "16M" }, pad, pad + S(19), c1W);
            cbCodec = MakeCombo(new[] { "h264", "h265" }, pad + c1W + colGap, pad + S(19), c2W);
            cbBuffer = MakeCombo(BufferLabels, pad + c1W + c2W + colGap * 2, pad + S(19), c3W);
            card.Controls.Add(cbBitrate);
            card.Controls.Add(cbCodec);
            card.Controls.Add(cbBuffer);

            int wy = cbBitrate.Bottom + S(8);
            card.Controls.Add(MakeFieldLabel("Judul Jendela (untuk Window Capture Streamlabs / OBS)", pad, wy));
            inTitle = new DarkInput("AlapMirroring") { Location = new Point(pad, wy + S(19)), Width = innerW, Height = S(32) };
            inTitle.Inner.TextChanged += (s, e) => OnOptionChanged();
            card.Controls.Add(inTitle);

            int ty = inTitle.Bottom + S(8);
            int halfW = (innerW - S(12)) / 2;
            tgOnTop = new ToggleRow("Selalu di Atas") { Location = new Point(pad, ty), Width = halfW };
            tgFullscreen = new ToggleRow("Layar Penuh") { Location = new Point(pad + halfW + S(12), ty), Width = innerW - halfW - S(12) };
            tgPriority = new ToggleRow("Prioritas CPU tinggi (anti patah saat main gim)") { Location = new Point(pad, tgOnTop.Bottom + S(4)), Width = innerW };
            tgLock5555 = new ToggleRow("Kunci otomatis ke Port 5555 (anti putus saat ke Beranda)") { Location = new Point(pad, tgPriority.Bottom + S(4)), Width = innerW };
            tgAutoClose = new ToggleRow("Tutup peluncur otomatis setelah mulai") { Location = new Point(pad, tgLock5555.Bottom + S(4)), Width = innerW };
            card.Controls.Add(tgOnTop);
            card.Controls.Add(tgFullscreen);
            card.Controls.Add(tgPriority);
            card.Controls.Add(tgLock5555);
            card.Controls.Add(tgAutoClose);

            int cy = tgAutoClose.Bottom + S(8);
            inCmd = new DarkInput() { Location = new Point(pad, cy), Width = innerW, Height = S(28) };
            inCmd.Inner.ReadOnly = true;
            inCmd.Inner.Font = Theme.FontMono;
            inCmd.Inner.ForeColor = Theme.Muted;
            card.Controls.Add(inCmd);

            int logLabelY = inCmd.Bottom + S(6);
            card.Controls.Add(MakeFieldLabel("Log Aktivitas", pad, logLabelY + S(2)));
            var btnCopyLog = new ModernButton("Salin Log", BtnKind.Ghost)
            {
                Width = S(68), Height = S(20), Font = Theme.FontSmallBold,
                Location = new Point(w - pad - S(68), logLabelY)
            };
            btnCopyLog.Click += (s, e) =>
            {
                var text = logView.GetAllText();
                if (text.Length > 0) Clipboard.SetText(text);
                UpdateStatusQuiet(StatusTone.Ok, "Log disalin ke clipboard.");
            };
            card.Controls.Add(btnCopyLog);

            var logWrap = new CardPanel
            {
                Location = new Point(pad, logLabelY + S(22)), Width = innerW, Height = S(108),
                FillColor = Theme.Bg, BorderColor = Theme.CardBorder, Radius = S(6)
            };
            int sbW = S(13);
            var logBar = new SlimPillScrollbar { Location = new Point(innerW - sbW - S(1), S(4)), Size = new Size(sbW, S(100)) };
            logView = new LogView(logBar) { Location = new Point(S(8), S(5)), Size = new Size(innerW - S(12) - sbW, S(98)) };
            logWrap.Controls.Add(logView);
            logWrap.Controls.Add(logBar);
            card.Controls.Add(logWrap);

            card.Height = logWrap.Bottom + pad;
            Watch(cbBitrate, cbCodec, cbBuffer);
            WatchToggles(tgOnTop, tgFullscreen, tgPriority, tgLock5555, tgAutoClose);
            return card;
        }

        Panel BuildStatusBar(int w)
        {
            var p = new Panel { Width = w, Height = S(24), BackColor = Theme.Bg };
            btnShowLog = new ModernButton("Lihat Log", BtnKind.Ghost)
            {
                Width = S(70), Height = S(22), Location = new Point(w - S(70), S(1)),
                Font = Theme.FontSmallBold, Visible = false
            };
            btnShowLog.Click += (s, e) =>
            {
                advOpen = true;
                btnToggleAdv.Text = "Pengaturan Siaran & Log  ▴";
                btnShowLog.Visible = false;
                logView.ScrollToBottom();
                Relayout();
            };
            p.Controls.Add(btnShowLog);
            p.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Color dot = statusTone == StatusTone.Ok ? Theme.Accent
                    : statusTone == StatusTone.Error ? Theme.Danger
                    : (statusTone == StatusTone.Warn || statusTone == StatusTone.Busy) ? Theme.Warn
                    : Theme.Subtle;
                int d = S(8);
                using (var b = new SolidBrush(dot))
                    e.Graphics.FillEllipse(b, S(2), (p.Height - d) / 2, d, d);
                int maxW = (btnShowLog.Visible ? btnShowLog.Left - S(6) : p.Width) - S(16);
                Color fg = statusTone == StatusTone.Error ? Theme.DangerHover
                    : statusTone == StatusTone.Warn ? Theme.Warn
                    : Theme.Muted;
                TextRenderer.DrawText(e.Graphics, statusText, Theme.FontSmall,
                    new Rectangle(S(16), 0, maxW, p.Height), fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            return p;
        }

        void Relayout()
        {
            SuspendLayout();

            int padX = S(18);
            int padCard = S(14);

            bool wifiTab = IsWifiTab;
            bool showHs = wifiTab && hotspot.Supported;
            cardHotspot.Visible = showHs;
            if (showHs)
            {
                cardHotspot.Location = new Point(padCard, tabsConn.Bottom + S(8));
                devList.Location = new Point(padCard, cardHotspot.Bottom + S(8));
            }
            else
            {
                devList.Location = new Point(padCard, tabsConn.Bottom + S(10));
            }

            int cy = devList.Bottom + S(10);
            inConnect.Visible = wifiTab;
            btnConnect.Visible = wifiTab;
            btnTogglePair.Visible = wifiTab;
            pnlPair.Visible = wifiTab && pairOpen;
            btnTcpip.Visible = !wifiTab;

            if (wifiTab)
            {
                inConnect.Location = new Point(padCard, cy);
                btnConnect.Location = new Point(inConnect.Right + S(8), cy);
                btnTogglePair.Location = new Point(padCard, inConnect.Bottom + S(6));
                if (pairOpen)
                {
                    pnlPair.Location = new Point(padCard, btnTogglePair.Bottom + S(4));
                    cardConn.Height = pnlPair.Bottom + padCard;
                }
                else
                {
                    cardConn.Height = btnTogglePair.Bottom + S(10);
                }
            }
            else
            {
                btnTcpip.Location = new Point(padCard, cy - S(2));
                cardConn.Height = btnTcpip.Bottom + S(10);
            }

            bool isCam = tabsMode.SelectedIndex == 1;
            pnlScreen.Visible = !isCam;
            pnlCamera.Visible = isCam;
            cardMode.Height = (isCam ? pnlCamera.Bottom : pnlScreen.Bottom) + padCard;

            int y = S(50);
            cardConn.Location = new Point(padX, y);
            y = cardConn.Bottom + S(10);

            cardMode.Location = new Point(padX, y);
            y = cardMode.Bottom + S(8);

            btnToggleAdv.Location = new Point(padX, y);
            y = btnToggleAdv.Bottom + S(6);

            cardAdv.Visible = advOpen;
            if (advOpen)
            {
                cardAdv.Location = new Point(padX, y);
                y = cardAdv.Bottom + S(10);
            }

            pnlStatus.Location = new Point(padX, y);
            y = pnlStatus.Bottom + S(6);

            btnMain.Location = new Point(padX, y);
            int totalH = btnMain.Bottom + S(16);

            int maxH = Screen.FromControl(this).WorkingArea.Height - S(48);
            bool needScroll = totalH > maxH;
            int winW = S(464) + (needScroll ? S(10) : 0);
            int winH = Math.Min(totalH, maxH);

            scrollContent.Size = new Size(S(464), totalH);
            scrollHost.Size = new Size(winW, winH);
            if (needScroll)
            {
                mainScroll.Location = new Point(winW - mainScroll.Width - S(1), S(4));
                mainScroll.Height = winH - S(8);
                mainScroll.SetMetrics(winH, totalH);
                mainScroll.Visible = true;
                mainScroll.BringToFront();
                scrollContent.Top = -mainScroll.Value;
            }
            else
            {
                mainScroll.Visible = false;
                mainScroll.Value = 0;
                scrollContent.Top = 0;
            }

            ClientSize = new Size(winW, winH);
            ResumeLayout(true);
            scrollContent.Invalidate(true);
        }

        static Label MakeFieldLabel(string text, int x, int y)
        {
            return new Label { Text = text, Font = Theme.FontSmall, ForeColor = Theme.Muted, BackColor = Theme.Card, UseMnemonic = false, AutoSize = true, Location = new Point(x, y) };
        }

        static Label MakeCaption(string text, int maxW)
        {
            return new Label { Text = text, Font = Theme.FontSmall, ForeColor = Theme.Muted, BackColor = Theme.Card, UseMnemonic = false, AutoSize = true, MaximumSize = new Size(maxW, 0) };
        }

        static DarkCombo MakeCombo(string[] items, int x, int y, int w)
        {
            var cb = new DarkCombo { Location = new Point(x, y), Width = w, ItemHeight = S(26) };
            cb.Items.AddRange(items);
            if (items.Length > 0) cb.SelectedIndex = 0;
            return cb;
        }

        void Watch(params DarkCombo[] combos)
        {
            foreach (var c in combos) c.SelectedIndexChanged += (s, e) => OnOptionChanged();
        }

        void WatchToggles(params ToggleRow[] toggles)
        {
            foreach (var t in toggles) t.CheckedChanged += (s, e) => OnOptionChanged();
        }

        void ShowHistoryMenu()
        {
            if (cfg.ConnectHistory.Count == 0) return;
            menuHistory.Items.Clear();
            foreach (var addr in cfg.ConnectHistory)
            {
                var a = addr;
                var item = menuHistory.Items.Add(a);
                item.Click += (s, e) => { inConnect.Text = a; inConnect.Inner.Focus(); };
            }
            menuHistory.Show(inConnect, new Point(0, inConnect.Height + S(2)));
        }

        void ApplyConfigToUi()
        {
            loading = true;
            RefreshHistoryState();
            inPairAddr.Text = cfg.LastPairAddress;
            tabsConn.SelectedIndex = cfg.ConnectionType == "usb" ? 1 : 0;
            devList.WifiMode = IsWifiTab;
            tabsMode.SelectedIndex = cfg.Mode == "camera" ? 1 : 0;

            SelectMapped(cbMaxSize, MaxSizeKeys, cfg.MaxSize);
            SelectMapped(cbFps, FpsKeys, cfg.MaxFps);
            SelectRaw(cbBitrate, cfg.BitRate);
            SelectRaw(cbCodec, cfg.Codec);
            tgAudio.Checked = cfg.ForwardAudio;
            tgControl.Checked = cfg.ControlFromPc;
            tgScreenOff.Checked = cfg.TurnScreenOff;

            cbFacing.SelectedIndex = cfg.CameraFacing == "front" ? 1 : 0;
            SelectRaw(cbCamSize, cfg.CameraSize);
            SelectMapped(cbCamFps, CamFpsKeys, cfg.CameraFps);
            tgFlip.Checked = cfg.CameraFlip;
            tgMuteMic.Checked = cfg.CameraMuteMic;

            tgOnTop.Checked = cfg.AlwaysOnTop;
            tgFullscreen.Checked = cfg.Fullscreen;
            inTitle.Text = cfg.WindowTitle;
            int bi = Array.IndexOf(BufferValues, cfg.DisplayBufferMs);
            cbBuffer.SelectedIndex = bi < 0 ? 0 : bi;
            tgPriority.Checked = cfg.AboveNormalPriority;
            tgLock5555.Checked = cfg.LockPort5555;
            tgAutoClose.Checked = cfg.AutoCloseLauncher;
            loading = false;

            UpdatePreview();
        }

        void SyncConfigFromUi()
        {
            cfg.ConnectionType = IsWifiTab ? "wifi" : "usb";
            cfg.Mode = tabsMode.SelectedIndex == 1 ? "camera" : "screen";
            cfg.MaxSize = ReadMapped(cbMaxSize, MaxSizeKeys, cfg.MaxSize);
            cfg.MaxFps = ReadMapped(cbFps, FpsKeys, cfg.MaxFps);
            cfg.BitRate = ReadRaw(cbBitrate, cfg.BitRate);
            cfg.Codec = ReadRaw(cbCodec, cfg.Codec);
            cfg.ForwardAudio = tgAudio.Checked;
            cfg.ControlFromPc = tgControl.Checked;
            if (!cfg.ControlFromPc && tgScreenOff.Checked)
            {
                loading = true;
                tgScreenOff.Checked = false;
                loading = false;
            }
            cfg.TurnScreenOff = tgScreenOff.Checked;

            cfg.CameraFacing = cbFacing.SelectedIndex == 1 ? "front" : "back";
            cfg.CameraSize = ReadRaw(cbCamSize, cfg.CameraSize);
            cfg.CameraFps = ReadMapped(cbCamFps, CamFpsKeys, cfg.CameraFps);
            cfg.CameraFlip = tgFlip.Checked;
            cfg.CameraMuteMic = tgMuteMic.Checked;

            cfg.AlwaysOnTop = tgOnTop.Checked;
            cfg.Fullscreen = tgFullscreen.Checked;
            cfg.WindowTitle = inTitle.Text.Trim();
            cfg.DisplayBufferMs = cbBuffer.SelectedIndex >= 0 ? BufferValues[cbBuffer.SelectedIndex] : 0;
            cfg.AboveNormalPriority = tgPriority.Checked;
            cfg.LockPort5555 = tgLock5555.Checked;
            cfg.AutoCloseLauncher = tgAutoClose.Checked;
        }

        static void SelectMapped(DarkCombo cb, string[] keys, string val)
        {
            int idx = Array.IndexOf(keys, val);
            cb.SelectedIndex = idx >= 0 ? idx : 0;
        }

        static string ReadMapped(DarkCombo cb, string[] keys, string fallback)
        {
            return cb.SelectedIndex >= 0 && cb.SelectedIndex < keys.Length ? keys[cb.SelectedIndex] : fallback;
        }

        static void SelectRaw(DarkCombo cb, string value)
        {
            if (string.IsNullOrEmpty(value)) { if (cb.Items.Count > 0) cb.SelectedIndex = 0; return; }
            int i = cb.Items.IndexOf(value);
            if (i < 0) i = cb.Items.Add(value);
            cb.SelectedIndex = i;
        }

        static string ReadRaw(DarkCombo cb, string fallback)
        {
            var s = cb.SelectedItem as string;
            return s ?? fallback;
        }

        void OnOptionChanged()
        {
            if (loading) return;
            SyncConfigFromUi();
            UpdatePreview();
            Relayout();
        }

        void UpdatePreview()
        {
            var dev = devList.SelectedDevice;
            inCmd.Text = "scrcpy.exe " + ProcRunner.JoinArgs(ScrcpyCommand.Build(cfg, dev != null ? dev.Serial : null, dev));
        }

        void RefreshHistoryState()
        {
            inConnect.ShowDropButton = cfg.ConnectHistory.Count > 0;
            if (inConnect.Text.Trim().Length == 0 && cfg.ConnectHistory.Count > 0)
                inConnect.Text = cfg.ConnectHistory[0];
        }

        void SaveConfig()
        {
            try { cfg.Save(cfgPath); }
            catch (IOException ex) { Log("Gagal simpan config.json: " + ex.Message); }
            catch (UnauthorizedAccessException ex) { Log("Gagal simpan config.json: " + ex.Message); }
        }

        void Log(string msg)
        {
            logView.Append(DateTime.Now.ToString("HH:mm:ss") + "  " + msg);
        }

        void LogResult(string label, ProcResult r)
        {
            if (r.StartError != null) { Log(label + ": gagal menjalankan proses: " + r.StartError); return; }
            if (r.TimedOut) Log(label + ": TIMEOUT " + (Adb.TimeoutMs / 1000) + " detik (IP tidak terjangkau / beda Wi-Fi / port salah)");
            foreach (var line in r.Output.Split('\n'))
            {
                var l = line.TrimEnd('\r');
                if (l.Length > 0) Log("  " + l);
            }
        }

        void SetStatus(StatusTone tone, string msg)
        {
            statusTone = tone;
            statusText = msg;
            btnShowLog.Visible = (tone == StatusTone.Error || tone == StatusTone.Warn) && !advOpen;
            pnlStatus.Invalidate();
            Log(msg);
        }

        void Ui(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); }
            catch (InvalidOperationException) { }
        }

        static async Task Busy(Control b, Func<Task> work)
        {
            b.Enabled = false;
            try { await work(); }
            finally { b.Enabled = true; }
        }

        bool ResolveSerial(out string serial)
        {
            serial = null;
            var dev = devList.SelectedDevice;
            if (dev != null)
            {
                if (dev.State != "device")
                {
                    SetStatus(StatusTone.Warn, dev.State == "unauthorized"
                        ? "Lihat layar HP, lalu ketuk Izinkan pada jendela debugging."
                        : "HP belum siap (" + dev.State + "). Coba sambungkan ulang.");
                    return false;
                }
                serial = dev.Serial;
                return true;
            }
            var ready = FilteredDevices().FindAll(d => d.State == "device");
            if (ready.Count == 1) { serial = ready[0].Serial; return true; }
            if (ready.Count == 0)
            {
                SetStatus(StatusTone.Warn, IsWifiTab
                    ? "Belum tersambung lewat Wi-Fi. Masukkan IP:Port lalu klik Sambungkan."
                    : "Belum ada HP dicolok lewat Kabel USB.");
            }
            else
            {
                SetStatus(StatusTone.Warn, "Pilih salah satu HP pada daftar di atas.");
            }
            return false;
        }

        async Task RefreshDevices()
        {
            hotspot = await DirectHotspot.QueryAsync();
            UpdateHotspotStripVisual();
            string hsPrefix = DirectHotspot.FindHotspotGatewayPrefix();

            var r = await adb.Run("devices -l");
            if (!r.Ok) { LogResult("adb devices", r); SetStatus(StatusTone.Error, "Gagal mengecek daftar HP."); return; }

            var parsed = Adb.ParseDevices(r.Output);

            // Auto-connect phone on PC 5GHz Hotspot if it joined 'Alapos' and isn't connected on Wi-Fi yet
            if (hotspot.IsOn && hotspot.ClientIps.Count > 0)
            {
                foreach (var clientIp in hotspot.ClientIps)
                {
                    bool alreadyActive = parsed.Exists(d => d.IsWifi && d.State == "device" && d.Serial.StartsWith(clientIp + ":"));
                    if (alreadyActive) continue;

                    string target5555 = clientIp + ":5555";
                    var cr = await adb.Run("connect " + target5555);
                    if (!Adb.ConnectSucceeded(cr))
                    {
                        var usbDev = parsed.Find(d => !d.IsWifi && d.State == "device");
                        if (usbDev != null)
                        {
                            var wr = await adb.RunOn(usbDev.Serial, "shell ip -f inet addr show wlan0");
                            if (wr.Ok && Adb.ParseWlanIp(wr.Output) == clientIp)
                            {
                                await adb.RunOn(usbDev.Serial, "tcpip 5555");
                                await Task.Delay(1200);
                                cr = await adb.Run("connect " + target5555);
                            }
                        }
                    }
                    if (Adb.ConnectSucceeded(cr))
                    {
                        cfg.RememberAddress(target5555);
                        cfg.LastSerial = target5555;
                        SaveConfig();
                        inConnect.Text = target5555;
                        RefreshHistoryState();
                        r = await adb.Run("devices -l");
                        if (r.Ok) parsed = Adb.ParseDevices(r.Output);
                    }
                    else if (!inConnect.Text.StartsWith(clientIp + ":"))
                    {
                        inConnect.Text = clientIp + ":";
                    }
                }
            }

            var activeIps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in parsed)
            {
                if (d.IsWifi && d.State == "device" && d.Serial.Contains(":"))
                    activeIps.Add(d.Serial.Substring(0, d.Serial.IndexOf(':')));
            }
            for (int i = parsed.Count - 1; i >= 0; i--)
            {
                var d = parsed[i];
                if (d.IsWifi && d.State == "offline" && d.Serial.Contains(":"))
                {
                    string ip = d.Serial.Substring(0, d.Serial.IndexOf(':'));
                    if (activeIps.Contains(ip))
                    {
                        await adb.Run("disconnect " + ProcRunner.Quote(d.Serial));
                        parsed.RemoveAt(i);
                    }
                }
            }

            foreach (var d in parsed)
            {
                if (d.IsWifi && d.State == "device")
                {
                    d.IsDirectHotspot = d.Serial.StartsWith(hsPrefix);
                    var wr = await adb.RunOn(d.Serial, "shell cmd wifi status");
                    if (wr.Ok) d.WifiBand = Adb.ParseWifiBand(wr.Output);
                }
            }

            var prev = devList.SelectedDevice;
            string keep = prev != null ? prev.Serial : cfg.LastSerial;
            devices = parsed;
            ApplyFilteredDevices(keep);
            Relayout();
            UpdatePreview();

            Log("adb devices: " + devices.Count + " perangkat terdeteksi.");
            if (scrcpyProc == null) UpdateConnectionStatusQuiet();
        }

        void UpdateConnectionStatusQuiet()
        {
            var active = devList.SelectedDevice;
            if (active == null)
            {
                if (IsWifiTab && hotspot.IsOn)
                    UpdateStatusQuiet(StatusTone.Ok, "Sambungkan Wi-Fi HP ke '" + hotspot.Ssid + "', lalu klik Muat Ulang / Sambungkan.");
                else
                    UpdateStatusQuiet(StatusTone.Idle, IsWifiTab
                        ? "Mode Tanpa Kabel (Wi-Fi). Nyalakan Hotspot PC 5 GHz di atas agar setara kabel."
                        : "Mode Kabel USB. Colok kabel data USB ke HP untuk mulai.");
            }
            else if (active.State == "device")
            {
                string label = string.IsNullOrEmpty(active.Model) ? active.Serial : active.Model;
                if (active.IsDirectHotspot && active.WifiBand != "2.4G")
                    UpdateStatusQuiet(StatusTone.Ok, label + " di Hotspot PC 5 GHz — Mode Setara Kabel siap!");
                else if (active.IsWifi && active.WifiBand == "2.4G")
                    UpdateStatusQuiet(StatusTone.Warn, label + " di Wi-Fi 2.4 GHz (pindah Wi-Fi HP ke Hotspot '" + (hotspot.Ssid.Length > 0 ? hotspot.Ssid : "PC 5G") + "' agar setara kabel).");
                else
                    UpdateStatusQuiet(StatusTone.Ok, label + (active.IsWifi ? " tersambung via Wi-Fi." : " tersambung via Kabel USB."));
            }
            else if (active.State == "unauthorized")
                UpdateStatusQuiet(StatusTone.Warn, "Lihat layar HP, centang Selalu izinkan lalu ketuk Izinkan.");
            else
                UpdateStatusQuiet(StatusTone.Warn, "Status HP: " + active.State);
        }

        void UpdateStatusQuiet(StatusTone tone, string msg)
        {
            statusTone = tone;
            statusText = msg;
            btnShowLog.Visible = tone == StatusTone.Error && !advOpen;
            pnlStatus.Invalidate();
        }

        async Task DoPair()
        {
            var addr = inPairAddr.Text.Trim();
            var code = inPairCode.Text.Trim();
            if (!Regex.IsMatch(addr, @"^[^\s:]+:\d+$"))
            {
                SetStatus(StatusTone.Warn, "Isi IP:Port Sanding lengkap, contoh 192.168.1.5:37123");
                return;
            }
            if (!Regex.IsMatch(code, @"^\d{6}$"))
            {
                SetStatus(StatusTone.Warn, "Kode penyandingan harus 6 angka.");
                return;
            }

            cfg.LastPairAddress = addr;
            SaveConfig();
            SetStatus(StatusTone.Busy, "Menyandingkan kode ke " + addr + "...");
            var r = await adb.Run("pair " + addr + " " + code);
            LogResult("adb pair", r);
            if (Adb.PairSucceeded(r))
            {
                inPairCode.Text = "";
                pairOpen = false;
                btnTogglePair.Text = "HP baru? Sandingkan kode 6 angka  ▾";
                string ipPrefix = addr.Substring(0, addr.IndexOf(':') + 1);
                if (!inConnect.Text.Trim().StartsWith(ipPrefix, StringComparison.OrdinalIgnoreCase))
                    inConnect.Text = ipPrefix;
                Relayout();
                inConnect.Inner.Focus();
                inConnect.Inner.SelectionStart = inConnect.Text.Length;
                SetStatus(StatusTone.Ok, "Penyandingan berhasil! Isi port utama di kotak atas lalu klik Sambungkan.");
            }
            else
            {
                SetStatus(StatusTone.Error, "Penyandingan gagal. Cek ulang kode/port di layar HP & pastikan satu Wi-Fi.");
            }
        }

        async Task DoConnect()
        {
            var addr = inConnect.Text.Trim();
            if (addr.Length == 0) { SetStatus(StatusTone.Warn, "Masukkan IP:Port HP terlebih dahulu."); return; }
            if (addr.EndsWith(":")) addr = addr.TrimEnd(':');
            if (!addr.Contains(":")) addr += ":5555";
            if (!Regex.IsMatch(addr, @"^[^\s:]+:\d+$"))
            {
                SetStatus(StatusTone.Warn, "Format IP:Port belum benar (contoh 192.168.1.5:41234).");
                return;
            }

            string hostIp = addr.Substring(0, addr.IndexOf(':'));
            string port = addr.Substring(addr.IndexOf(':') + 1);

            foreach (var stale in devices)
            {
                if (stale.IsWifi && stale.State != "device" && stale.Serial.StartsWith(hostIp + ":"))
                    await adb.Run("disconnect " + ProcRunner.Quote(stale.Serial));
            }

            SetStatus(StatusTone.Busy, "Menyambungkan ke " + addr + "...");
            var r = await adb.Run("connect " + addr);
            LogResult("adb connect", r);
            if (!Adb.ConnectSucceeded(r))
            {
                SetStatus(StatusTone.Error, "Gagal tersambung. Nyalakan ulang Proses Debug Nirkabel di HP & cek port terbarunya.");
                await RefreshDevices();
                return;
            }

            string finalAddr = addr;
            if (cfg.LockPort5555 && port != "5555")
            {
                string locked = await TryLockPort5555(addr, hostIp);
                if (locked != null) finalAddr = locked;
            }

            cfg.RememberAddress(finalAddr);
            cfg.LastSerial = finalAddr;
            SaveConfig();
            inConnect.Text = finalAddr;
            RefreshHistoryState();
            await RefreshDevices();

            var dev = devices.Find(d => d.Serial == finalAddr);
            if (dev != null && dev.State == "unauthorized")
            {
                await WaitForAuthorization(finalAddr);
            }
            else
            {
                string suffix = finalAddr.EndsWith(":5555") ? " (Port 5555 stabil)" : "";
                SetStatus(StatusTone.Ok, "Tersambung lewat Wi-Fi ke " + finalAddr + suffix);
            }
        }

        async Task<string> TryLockPort5555(string currentSerial, string ip)
        {
            SetStatus(StatusTone.Busy, "Mengunci ke port 5555 stabil agar tidak putus saat ke Beranda...");
            var r = await adb.RunOn(currentSerial, "tcpip 5555");
            LogResult("adb tcpip 5555", r);
            if (!r.Ok) return null;

            string target = ip + ":5555";
            await Task.Delay(1500);
            await adb.Run("disconnect " + ProcRunner.Quote(currentSerial));

            for (int attempt = 1; attempt <= 3; attempt++)
            {
                var cr = await adb.Run("connect " + target);
                LogResult("adb connect 5555", cr);
                if (Adb.ConnectSucceeded(cr)) return target;
                await Task.Delay(1200);
            }

            Log("Port 5555 tidak merespons, kembali ke " + currentSerial);
            await adb.Run("connect " + currentSerial);
            return null;
        }

        async Task WaitForAuthorization(string serial)
        {
            SetStatus(StatusTone.Warn, "Lihat layar HP! Centang 'Selalu izinkan' lalu ketuk Izinkan...");
            for (int i = 0; i < 12; i++)
            {
                await Task.Delay(1500);
                var r = await adb.Run("devices -l");
                if (!r.Ok) continue;
                devices = Adb.ParseDevices(r.Output);
                ApplyFilteredDevices(serial);
                Relayout();
                var d = devices.Find(x => x.Serial == serial);
                if (d != null && d.State == "device")
                {
                    SetStatus(StatusTone.Ok, "Diizinkan! " + (string.IsNullOrEmpty(d.Model) ? serial : d.Model) + " siap digunakan (Port 5555 stabil).");
                    return;
                }
            }
        }

        async Task DoDisconnect(AdbDevice dev)
        {
            if (dev == null || !dev.IsWifi) return;
            SetStatus(StatusTone.Busy, "Memutuskan " + dev.Serial + "...");
            var r = await adb.Run("disconnect " + ProcRunner.Quote(dev.Serial));
            LogResult("adb disconnect", r);
            await RefreshDevices();
            SetStatus(StatusTone.Idle, "Koneksi Wi-Fi diputus.");
        }

        async Task DoUsbToWireless()
        {
            var dev = devices.Find(d => !d.IsWifi && d.State == "device");
            if (dev == null)
            {
                SetStatus(StatusTone.Warn, "Colok kabel data USB ke HP & ketuk Izinkan terlebih dahulu.");
                return;
            }

            SetStatus(StatusTone.Busy, "Mendeteksi alamat IP Wi-Fi HP...");
            var rIp = await adb.RunOn(dev.Serial, "shell ip -f inet addr show wlan0");
            string ip = rIp.Ok ? Adb.ParseWlanIp(rIp.Output) : null;
            if (ip == null)
            {
                var route = await adb.RunOn(dev.Serial, "shell ip route");
                ip = route.Ok ? Adb.ParseRouteSrcIp(route.Output) : null;
            }
            if (ip == null)
            {
                LogResult("ip addr wlan0", rIp);
                SetStatus(StatusTone.Error, "IP Wi-Fi HP tidak terbaca. Pastikan Wi-Fi HP menyala.");
                return;
            }

            string locked = await TryLockPort5555(dev.Serial, ip);
            if (locked == null)
            {
                SetStatus(StatusTone.Error, "Gagal beralih ke Wi-Fi. Pastikan HP dan PC berada di Wi-Fi yang sama.");
                return;
            }

            cfg.RememberAddress(locked);
            cfg.LastSerial = locked;
            cfg.ConnectionType = "wifi";
            loading = true;
            tabsConn.SelectedIndex = 0;
            loading = false;
            SaveConfig();
            inConnect.Text = locked;
            RefreshHistoryState();
            await RefreshDevices();
            var lockedDev = devices.Find(x => x.Serial == locked);
            if (lockedDev != null && lockedDev.State == "unauthorized")
                await WaitForAuthorization(locked);
            else
                SetStatus(StatusTone.Ok, "Berhasil pindah ke Wi-Fi (" + locked + "). Kabel USB aman dicabut.");
        }

        async Task DoListCameras()
        {
            string serial;
            if (!ResolveSerial(out serial)) return;
            SetStatus(StatusTone.Busy, "Membaca daftar resolusi kamera HP...");
            var r = await ProcRunner.RunAsync(adb.ScrcpyPath,
                ProcRunner.JoinArgs(new[] { "--serial=" + serial, "--list-camera-sizes" }), Adb.TimeoutMs, adb.Env());
            LogResult("list-camera-sizes", r);

            var sizes = Adb.ParseCameraSizes(r.Output);
            if (sizes.Count == 0)
            {
                SetStatus(StatusTone.Warn, "Resolusi kamera tidak terbaca (butuh Android 12+).");
                return;
            }

            var current = ReadRaw(cbCamSize, cfg.CameraSize);
            loading = true;
            cbCamSize.Items.Clear();
            cbCamSize.Items.AddRange(DefaultCamSizes);
            foreach (var s in sizes)
                if (!cbCamSize.Items.Contains(s)) cbCamSize.Items.Add(s);
            SelectRaw(cbCamSize, current);
            loading = false;
            SetStatus(StatusTone.Ok, sizes.Count + " pilihan resolusi kamera dimuat.");
        }

        async Task DoStart()
        {
            if (scrcpyProc != null) return;
            SyncConfigFromUi();
            string serial;
            if (!ResolveSerial(out serial)) return;
            var targetDev = devices.Find(d => d.Serial == serial);
            cfg.LastSerial = serial;
            SaveConfig();

            if (targetDev != null && targetDev.IsWifi)
            {
                ReleaseWirelessBoostSync();
                wlanSession = WlanLowLatencySession.Acquire();
                if (wlanSession.Summary.Length > 0) Log("Optimasi Wi-Fi PC: " + wlanSession.Summary);
                phoneOpt = new PhoneRadioOptimizer(adb, serial);
                string phoneSummary = await phoneOpt.ApplyAsync();
                if (phoneSummary.Length > 0) Log("Optimasi Radio HP: " + phoneSummary);
            }

            var args = ProcRunner.JoinArgs(ScrcpyCommand.Build(cfg, serial, targetDev));
            var psi = new ProcessStartInfo(adb.ScrcpyPath, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = adb.BinDir
            };
            foreach (var kv in adb.Env())
                psi.EnvironmentVariables[kv.Key] = kv.Value;

            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            lastScrcpyIssue = null;
            DataReceivedEventHandler onData = (s, e) =>
            {
                if (e.Data == null) return;
                var line = e.Data;
                Ui(() =>
                {
                    Log("[scrcpy] " + line);
                    var low = line.ToLowerInvariant();
                    if (low.Contains("inject_events") || low.Contains("securityexception"))
                    {
                        lastScrcpyIssue = "Kontrol PC ditolak HP Xiaomi/POCO. Aktifkan 'USB Debugging (Setelan Keamanan)' di HP, atau matikan 'Kontrol HP dari PC'.";
                        UpdateStatusQuiet(StatusTone.Warn, lastScrcpyIssue);
                    }
                    else if (low.Contains("error:") || low.Contains("device disconnected"))
                    {
                        lastScrcpyIssue = line.Trim();
                    }
                });
            };
            p.OutputDataReceived += onData;
            p.ErrorDataReceived += onData;
            p.Exited += (s, e) => Ui(() => OnScrcpyExited(p));

            Log("Start: scrcpy.exe " + args);
            try { p.Start(); }
            catch (Win32Exception ex)
            {
                SetStatus(StatusTone.Error, "Gagal menjalankan scrcpy.exe: " + ex.Message);
                p.Dispose();
                return;
            }

            scrcpyProc = p;
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            UpdateMainButton(true);

            if (cfg.AboveNormalPriority)
            {
                try { p.PriorityClass = ProcessPriorityClass.AboveNormal; }
                catch (Win32Exception) { }
                catch (InvalidOperationException) { }
            }

            SetStatus(StatusTone.Busy, "Membuka layar " + cfg.WindowTitle + "...");
            bool shown = await Task.Run(() => WaitForWindow(p, 20000));
            if (!shown)
            {
                if (scrcpyProc == p) SetStatus(StatusTone.Warn, "Layar belum muncul setelah 20 detik. Cek Log.");
                return;
            }

            SetStatus(StatusTone.Ok, "Aktif (\"" + cfg.WindowTitle + "\") — siap di-capture di Streamlabs / OBS.");
            if (cfg.AutoCloseLauncher)
            {
                if (wlanSession != null || phoneOpt != null)
                {
                    ShowInTaskbar = false;
                    Hide();
                }
                else
                {
                    Close();
                }
            }
        }

        void ReleaseWirelessBoostSync()
        {
            if (wlanSession != null)
            {
                wlanSession.Dispose();
                wlanSession = null;
            }
        }

        async Task ReleaseWirelessBoostAsync()
        {
            ReleaseWirelessBoostSync();
            if (phoneOpt != null)
            {
                var opt = phoneOpt;
                phoneOpt = null;
                await opt.RestoreAsync();
            }
        }

        void UpdateMainButton(bool running)
        {
            btnMain.Kind = running ? BtnKind.Danger : BtnKind.Primary;
            btnMain.Text = running ? "Hentikan Mirroring" : "Mulai Mirroring";
            btnMain.Invalidate();
        }

        static bool WaitForWindow(Process p, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                while (sw.ElapsedMilliseconds < timeoutMs)
                {
                    if (p.HasExited) return false;
                    p.Refresh();
                    if (p.MainWindowHandle != IntPtr.Zero) return true;
                    Thread.Sleep(200);
                }
            }
            catch (InvalidOperationException) { return false; }
            return false;
        }

        async void OnScrcpyExited(Process p)
        {
            if (scrcpyProc != p) return;
            int code;
            try { code = p.ExitCode; }
            catch (InvalidOperationException) { code = -1; }
            scrcpyProc = null;
            await ReleaseWirelessBoostAsync();
            if (!Visible && cfg.AutoCloseLauncher)
            {
                Close();
                return;
            }
            UpdateMainButton(false);
            btnMain.Enabled = true;
            if (code == 0)
            {
                SetStatus(StatusTone.Idle, "Mirroring selesai.");
                return;
            }
            await RefreshDevices();
            if (code == 2)
            {
                var dev = devList.SelectedDevice;
                bool dead = dev == null || dev.State != "device";
                SetStatus(StatusTone.Error, dead
                    ? "Koneksi Wi-Fi HP terputus dari sisi HP (kode 2). Sambungkan ulang agar dikunci ke Port 5555."
                    : "Mirroring terputus (kode 2): " + (lastScrcpyIssue ?? "klik Lihat Log."));
            }
            else
            {
                SetStatus(StatusTone.Error, "Mirroring berhenti (kode " + code + "): " + (lastScrcpyIssue ?? "klik Lihat Log."));
            }
        }

        async Task DoStop()
        {
            var p = scrcpyProc;
            if (p == null)
            {
                // Stop only AlapMirroring's private daemon (port 5047); never touches default port 5037.
                try { ProcRunner.RunAsync(adb.AdbPath, "kill-server", 1500, adb.Env()).Wait(1200); } catch { }
                return;
            }
            btnMain.Enabled = false;
            await Task.Run(() =>
            {
                try { if (!p.CloseMainWindow() || !p.WaitForExit(3000)) p.Kill(); }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { }
            });
        }

        void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            SyncConfigFromUi();
            SaveConfig();
            ReleaseWirelessBoostSync();
            if (phoneOpt != null)
            {
                var opt = phoneOpt;
                phoneOpt = null;
                try { opt.RestoreAsync().Wait(2000); } catch { }
            }
            var p = scrcpyProc;
            if (p == null)
            {
                // Stop only AlapMirroring's private daemon (port 5047); never touches default port 5037.
                try { ProcRunner.RunAsync(adb.AdbPath, "kill-server", 1500, adb.Env()).Wait(1200); } catch { }
                return;
            }
            try
            {
                p.EnableRaisingEvents = false;
                p.CancelOutputRead();
                p.CancelErrorRead();
            }
            catch (InvalidOperationException) { }
        }
    }
}
