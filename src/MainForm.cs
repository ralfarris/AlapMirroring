using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AlapMirroring
{
    sealed class MainForm : Form
    {
        static readonly Color Bg = ColorTranslator.FromHtml("#181A1F");
        static readonly Color Surface = ColorTranslator.FromHtml("#22252C");
        static readonly Color ButtonBg = ColorTranslator.FromHtml("#2B2F38");
        static readonly Color Border = ColorTranslator.FromHtml("#3A3F4A");
        static readonly Color Fg = ColorTranslator.FromHtml("#E6E8EB");
        static readonly Color Muted = ColorTranslator.FromHtml("#9AA0AA");
        static readonly Color Accent = ColorTranslator.FromHtml("#2F81F7");

        static readonly string[] DefaultCamSizes = { "1920x1080", "1280x720" };
        static readonly int[] BufferValues = { 0, 30, 50 };

        readonly Adb adb;
        readonly string cfgPath;
        readonly AppConfig cfg;
        List<AdbDevice> devices = new List<AdbDevice>();
        Process scrcpyProc;
        bool loading;

        ListView lvDevices;
        Button btnRefresh, btnDisconnect, btnTcpip, btnPair, btnConnect, btnListCam, btnStart, btnStop;
        TextBox txtPairAddr, txtPairCode, txtTitle, txtCmd, txtLog;
        ComboBox cbConnect, cbMaxSize, cbFps, cbBitrate, cbCodec, cbFacing, cbCamSize, cbCamFps, cbBuffer;
        CheckBox chkAudio, chkScreenOff, chkFlip, chkMuteMic, chkOnTop, chkFullscreen, chkPriority, chkAutoClose;
        RadioButton rbScreen, rbCamera;
        Control grpScreen, grpCamera;
        Label lblStatus;

        public MainForm(string baseDir)
        {
            adb = new Adb(Path.Combine(baseDir, "bin"));
            cfgPath = Path.Combine(baseDir, "config.json");
            string warn;
            cfg = AppConfig.Load(cfgPath, out warn);

            BuildUi();
            ApplyTheme(this);
            ApplyConfigToUi();

            if (warn != null) Log(warn);
            if (!File.Exists(adb.AdbPath) || !File.Exists(adb.ScrcpyPath))
                Log("ERROR: adb.exe / scrcpy.exe tidak ditemukan di " + adb.BinDir);

            Shown += async (s, e) => await Busy(btnRefresh, RefreshDevices);
            FormClosing += OnFormClosing;
        }

        // ---------------------------------------------------------------- UI construction

        void BuildUi()
        {
            SuspendLayout();
            Text = "AlapMirroring";
            Font = new Font("Segoe UI", 9F);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1060, 800);
            MinimumSize = new Size(920, 720);
            StartPosition = FormStartPosition.CenterScreen;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(8) };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var left = Stack();
            left.Controls.Add(BuildDeviceGroup());
            left.Controls.Add(BuildPairGroup());
            left.Controls.Add(BuildConnectGroup());
            root.Controls.Add(left, 0, 0);

            var right = Stack();
            right.Controls.Add(BuildModeRow());
            grpScreen = BuildScreenGroup();
            grpCamera = BuildCameraGroup();
            right.Controls.Add(grpScreen);
            right.Controls.Add(grpCamera);
            right.Controls.Add(BuildStreamGroup());
            root.Controls.Add(right, 1, 0);

            var cmdBar = BuildCommandBar();
            root.Controls.Add(cmdBar, 0, 1);
            root.SetColumnSpan(cmdBar, 2);

            txtLog = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
                Font = new Font("Consolas", 9F), Margin = new Padding(3, 6, 3, 3)
            };
            root.Controls.Add(txtLog, 0, 2);
            root.SetColumnSpan(txtLog, 2);

            lblStatus = new Label { AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 0), Text = "Siap." };
            root.Controls.Add(lblStatus, 0, 3);
            root.SetColumnSpan(lblStatus, 2);

            Controls.Add(root);
            ResumeLayout(false);
            PerformLayout();
        }

        Control BuildDeviceGroup()
        {
            var g = Grid(1);
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            lvDevices = new ListView
            {
                View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable, Dock = DockStyle.Fill, Height = 130
            };
            lvDevices.Columns.Add("Serial / IP:Port", 180);
            lvDevices.Columns.Add("Model", 130);
            lvDevices.Columns.Add("Tipe", 55);
            lvDevices.Columns.Add("Status", 85);
            lvDevices.SelectedIndexChanged += (s, e) => UpdatePreview();
            g.Controls.Add(lvDevices);

            btnRefresh = Btn("Refresh");
            btnDisconnect = Btn("Disconnect");
            btnTcpip = Btn("USB ke Wireless (TCP/IP 5555)");
            btnRefresh.Click += async (s, e) => await Busy(btnRefresh, RefreshDevices);
            btnDisconnect.Click += async (s, e) => await Busy(btnDisconnect, DoDisconnect);
            btnTcpip.Click += async (s, e) => await Busy(btnTcpip, DoUsbToWireless);
            g.Controls.Add(Flow(btnRefresh, btnDisconnect, btnTcpip));

            return Group("Device", g);
        }

        Control BuildPairGroup()
        {
            var g = FormGrid();
            txtPairAddr = new TextBox();
            txtPairCode = new TextBox { MaxLength = 6 };
            AddRow(g, "IP:Port Pairing", txtPairAddr);
            AddRow(g, "Kode 6 digit", txtPairCode);
            btnPair = Btn("Pair");
            btnPair.Click += async (s, e) => await Busy(btnPair, DoPair);
            AddRow(g, "", btnPair);
            AddSpan(g, Hint("HP: Opsi Developer > Wireless debugging > Pair device with pairing code."));
            return Group("Pair Baru (Android 11+, kode 6 digit)", g);
        }

        Control BuildConnectGroup()
        {
            var g = FormGrid();
            cbConnect = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
            AddRow(g, "IP:Port Connect", cbConnect);
            btnConnect = Btn("Connect");
            btnConnect.Click += async (s, e) => await Busy(btnConnect, DoConnect);
            AddRow(g, "", btnConnect);
            AddSpan(g, Hint("Port connect = port di layar Wireless debugging (beda dengan port pairing). Tanpa port = :5555."));
            return Group("Connect Wireless", g);
        }

        Control BuildModeRow()
        {
            rbScreen = new RadioButton { Text = "Screen Mirror (layar HP)", AutoSize = true, Margin = new Padding(3, 3, 16, 3) };
            rbCamera = new RadioButton { Text = "Kamera HP (Webcam)", AutoSize = true };
            Watch(rbScreen, rbCamera);
            return Group("Mode", Flow(rbScreen, rbCamera));
        }

        Control BuildScreenGroup()
        {
            var g = FormGrid();
            cbMaxSize = Combo("Asli / Default", "720", "1080", "1280", "1600");
            cbFps = Combo("30", "60", "90", "120");
            chkAudio = Check("Forward audio HP (uncheck = --no-audio)");
            chkScreenOff = Check("Matikan layar fisik HP (--turn-screen-off --stay-awake)");
            AddRow(g, "Resolusi maks", cbMaxSize);
            AddRow(g, "Max FPS", cbFps);
            AddSpan(g, chkAudio);
            AddSpan(g, chkScreenOff);
            Watch(cbMaxSize, cbFps, chkAudio, chkScreenOff);
            return Group("Screen Mirror", g);
        }

        Control BuildCameraGroup()
        {
            var g = FormGrid();
            cbFacing = Combo("Back (Belakang)", "Front (Depan)");
            cbCamSize = Combo(DefaultCamSizes);
            cbCamFps = Combo("30", "60");
            chkFlip = Check("Mirror / flip horizontal (--display-orientation=flip0)");
            chkMuteMic = Check("Mute mic HP (--no-audio)");
            btnListCam = Btn("Cek Daftar Kamera & Resolusi");
            btnListCam.Click += async (s, e) => await Busy(btnListCam, DoListCameras);
            AddRow(g, "Kamera", cbFacing);
            AddRow(g, "Resolusi", cbCamSize);
            AddRow(g, "FPS", cbCamFps);
            AddSpan(g, chkFlip);
            AddSpan(g, chkMuteMic);
            AddSpan(g, btnListCam);
            Watch(cbFacing, cbCamSize, cbCamFps, chkFlip, chkMuteMic);
            return Group("Kamera HP (--video-source=camera, Android 12+)", g);
        }

        Control BuildStreamGroup()
        {
            var g = FormGrid();
            cbCodec = Combo("h264", "h265");
            cbBitrate = Combo("4M", "8M", "12M", "16M", "20M");
            cbBuffer = Combo("0 ms (Real-time / Zero Delay)", "30 ms (Stabilizer Wi-Fi)", "50 ms (Stabilizer Wi-Fi)");
            txtTitle = new TextBox();
            chkOnTop = Check("Always on top");
            chkFullscreen = Check("Fullscreen");
            chkPriority = Check("CPU priority scrcpy AboveNormal");
            chkAutoClose = Check("Tutup launcher otomatis setelah Start (0 MB RAM overhead)");
            AddRow(g, "Video codec", cbCodec);
            AddRow(g, "Video bitrate", cbBitrate);
            AddRow(g, "Buffer video", cbBuffer);
            AddRow(g, "Window title", txtTitle);
            AddSpan(g, Flow(chkOnTop, chkFullscreen));
            AddSpan(g, chkPriority);
            AddSpan(g, chkAutoClose);
            Watch(cbCodec, cbBitrate, cbBuffer, txtTitle, chkOnTop, chkFullscreen, chkPriority, chkAutoClose);
            return Group("Encoder && Streaming", g);
        }

        Control BuildCommandBar()
        {
            var g = Grid(3);
            g.Dock = DockStyle.Fill;
            g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            btnStart = Btn("Start");
            btnStop = Btn("Stop");
            btnStop.Enabled = false;
            btnStart.Click += async (s, e) => await DoStart();
            btnStop.Click += async (s, e) => await DoStop();
            txtCmd = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, Font = new Font("Consolas", 9F), Margin = new Padding(6, 5, 3, 3) };
            g.Controls.Add(btnStart);
            g.Controls.Add(btnStop);
            g.Controls.Add(txtCmd);
            return g;
        }

        static TableLayoutPanel Stack()
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, GrowStyle = TableLayoutPanelGrowStyle.AddRows };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return t;
        }

        static TableLayoutPanel Grid(int cols)
        {
            return new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = cols, GrowStyle = TableLayoutPanelGrowStyle.AddRows
            };
        }

        static TableLayoutPanel FormGrid()
        {
            var g = Grid(2);
            g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return g;
        }

        static void AddRow(TableLayoutPanel g, string label, Control c)
        {
            g.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 10, 3) });
            if (c is Button) c.Anchor = AnchorStyles.Left;
            else c.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            g.Controls.Add(c);
        }

        static void AddSpan(TableLayoutPanel g, Control c)
        {
            g.Controls.Add(c);
            g.SetColumnSpan(c, 2);
        }

        static GroupBox Group(string title, Control content)
        {
            var box = new GroupBox
            {
                Text = title, Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 6, 8, 8), Margin = new Padding(3, 3, 3, 6)
            };
            content.Dock = DockStyle.Top;
            box.Controls.Add(content);
            return box;
        }

        static FlowLayoutPanel Flow(params Control[] items)
        {
            var f = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, WrapContents = true };
            f.Controls.AddRange(items);
            return f;
        }

        static Button Btn(string text)
        {
            return new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 2, 8, 2) };
        }

        static ComboBox Combo(params string[] items)
        {
            var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cb.Items.AddRange(items);
            return cb;
        }

        static CheckBox Check(string text)
        {
            return new CheckBox { Text = text, AutoSize = true };
        }

        static Label Hint(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Muted, MaximumSize = new Size(460, 0), Margin = new Padding(3, 4, 3, 0) };
        }

        void Watch(params Control[] controls)
        {
            foreach (var c in controls)
            {
                var cb = c as ComboBox;
                var chk = c as CheckBox;
                var rb = c as RadioButton;
                if (cb != null) cb.SelectedIndexChanged += (s, e) => OnOptionChanged();
                else if (chk != null) chk.CheckedChanged += (s, e) => OnOptionChanged();
                else if (rb != null) rb.CheckedChanged += (s, e) => OnOptionChanged();
                else c.TextChanged += (s, e) => OnOptionChanged();
            }
        }

        void ApplyTheme(Control c)
        {
            if (c is TextBox || c is ComboBox || c is ListView)
            {
                c.BackColor = Surface;
                c.ForeColor = Fg;
                var tb = c as TextBox;
                var cb = c as ComboBox;
                var lv = c as ListView;
                if (tb != null) tb.BorderStyle = BorderStyle.FixedSingle;
                if (cb != null) cb.FlatStyle = FlatStyle.Flat;
                if (lv != null) lv.BorderStyle = BorderStyle.FixedSingle;
            }
            else if (c is Button)
            {
                var b = (Button)c;
                b.FlatStyle = FlatStyle.Flat;
                b.UseVisualStyleBackColor = false;
                b.BackColor = ButtonBg;
                b.ForeColor = Fg;
                b.FlatAppearance.BorderColor = Border;
            }
            else if (c is Form || c is GroupBox)
            {
                c.BackColor = Bg;
                c.ForeColor = Fg;
            }
            foreach (Control child in c.Controls) ApplyTheme(child);

            if (c == btnStart)
            {
                btnStart.BackColor = Accent;
                btnStart.ForeColor = Color.White;
                btnStart.FlatAppearance.BorderColor = Accent;
            }
        }

        // ---------------------------------------------------------------- config <-> UI

        void ApplyConfigToUi()
        {
            loading = true;
            RefreshHistory();
            txtPairAddr.Text = cfg.LastPairAddress;
            rbCamera.Checked = cfg.Mode == "camera";
            rbScreen.Checked = !rbCamera.Checked;

            SelectItem(cbMaxSize, cfg.MaxSize);
            SelectItem(cbFps, cfg.MaxFps);
            SelectItem(cbBitrate, cfg.BitRate);
            SelectItem(cbCodec, cfg.Codec);
            chkAudio.Checked = cfg.ForwardAudio;
            chkScreenOff.Checked = cfg.TurnScreenOff;

            cbFacing.SelectedIndex = cfg.CameraFacing == "front" ? 1 : 0;
            SelectItem(cbCamSize, cfg.CameraSize);
            SelectItem(cbCamFps, cfg.CameraFps);
            chkFlip.Checked = cfg.CameraFlip;
            chkMuteMic.Checked = cfg.CameraMuteMic;

            chkOnTop.Checked = cfg.AlwaysOnTop;
            chkFullscreen.Checked = cfg.Fullscreen;
            txtTitle.Text = cfg.WindowTitle;
            int bi = Array.IndexOf(BufferValues, cfg.DisplayBufferMs);
            cbBuffer.SelectedIndex = bi < 0 ? 0 : bi;
            chkPriority.Checked = cfg.AboveNormalPriority;
            chkAutoClose.Checked = cfg.AutoCloseLauncher;
            loading = false;

            UpdateModeVisibility();
            UpdatePreview();
        }

        void SyncConfigFromUi()
        {
            cfg.Mode = rbCamera.Checked ? "camera" : "screen";
            cfg.MaxSize = Selected(cbMaxSize, cfg.MaxSize);
            cfg.MaxFps = Selected(cbFps, cfg.MaxFps);
            cfg.BitRate = Selected(cbBitrate, cfg.BitRate);
            cfg.Codec = Selected(cbCodec, cfg.Codec);
            cfg.ForwardAudio = chkAudio.Checked;
            cfg.TurnScreenOff = chkScreenOff.Checked;

            cfg.CameraFacing = cbFacing.SelectedIndex == 1 ? "front" : "back";
            cfg.CameraSize = Selected(cbCamSize, cfg.CameraSize);
            cfg.CameraFps = Selected(cbCamFps, cfg.CameraFps);
            cfg.CameraFlip = chkFlip.Checked;
            cfg.CameraMuteMic = chkMuteMic.Checked;

            cfg.AlwaysOnTop = chkOnTop.Checked;
            cfg.Fullscreen = chkFullscreen.Checked;
            cfg.WindowTitle = txtTitle.Text.Trim();
            cfg.DisplayBufferMs = cbBuffer.SelectedIndex >= 0 ? BufferValues[cbBuffer.SelectedIndex] : 0;
            cfg.AboveNormalPriority = chkPriority.Checked;
            cfg.AutoCloseLauncher = chkAutoClose.Checked;
        }

        static void SelectItem(ComboBox cb, string value)
        {
            if (string.IsNullOrEmpty(value)) { if (cb.Items.Count > 0) cb.SelectedIndex = 0; return; }
            int i = cb.Items.IndexOf(value);
            if (i < 0) i = cb.Items.Add(value);
            cb.SelectedIndex = i;
        }

        static string Selected(ComboBox cb, string fallback)
        {
            var s = cb.SelectedItem as string;
            return s ?? fallback;
        }

        void OnOptionChanged()
        {
            if (loading) return;
            SyncConfigFromUi();
            UpdateModeVisibility();
            UpdatePreview();
        }

        void UpdateModeVisibility()
        {
            grpScreen.Visible = !rbCamera.Checked;
            grpCamera.Visible = rbCamera.Checked;
        }

        void UpdatePreview()
        {
            var dev = SelectedDevice();
            txtCmd.Text = "scrcpy.exe " + ProcRunner.JoinArgs(ScrcpyCommand.Build(cfg, dev != null ? dev.Serial : null));
        }

        void RefreshHistory()
        {
            var text = cbConnect.Text;
            cbConnect.Items.Clear();
            foreach (var a in cfg.ConnectHistory) cbConnect.Items.Add(a);
            cbConnect.Text = text.Length > 0 ? text : (cfg.ConnectHistory.Count > 0 ? cfg.ConnectHistory[0] : "");
        }

        void SaveConfig()
        {
            try
            {
                cfg.Save(cfgPath);
            }
            catch (IOException ex)
            {
                Log("Gagal simpan config.json: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Log("Gagal simpan config.json: " + ex.Message);
            }
        }

        // ---------------------------------------------------------------- logging / helpers

        void Log(string msg)
        {
            if (txtLog.TextLength > 200000) txtLog.Clear();
            txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + msg + Environment.NewLine);
        }

        void LogResult(string label, ProcResult r)
        {
            if (r.StartError != null) { Log(label + ": gagal menjalankan proses: " + r.StartError); return; }
            if (r.TimedOut) Log(label + ": TIMEOUT " + (Adb.TimeoutMs / 1000) + " detik (IP tidak terjangkau / Wi-Fi beda jaringan / port salah?)");
            foreach (var line in r.Output.Split('\n'))
            {
                var l = line.TrimEnd('\r');
                if (l.Length > 0) Log("  " + l);
            }
        }

        void SetStatus(string msg)
        {
            lblStatus.Text = msg;
            Log(msg);
        }

        void Ui(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); }
            catch (InvalidOperationException) { /* handle destroyed while closing; message is irrelevant then */ }
        }

        static async Task Busy(Button b, Func<Task> work)
        {
            b.Enabled = false;
            try { await work(); }
            finally { b.Enabled = true; }
        }

        AdbDevice SelectedDevice()
        {
            return lvDevices.SelectedItems.Count > 0 ? (AdbDevice)lvDevices.SelectedItems[0].Tag : null;
        }

        bool ResolveSerial(out string serial)
        {
            serial = null;
            var dev = SelectedDevice();
            if (dev != null)
            {
                if (dev.State != "device")
                {
                    Log("Device " + dev.Serial + " status '" + dev.State + "'. " + StateHint(dev.State));
                    return false;
                }
                serial = dev.Serial;
                return true;
            }
            var ready = devices.FindAll(d => d.State == "device");
            if (ready.Count == 1) { serial = ready[0].Serial; return true; }
            Log(ready.Count == 0 ? "Tidak ada device siap. Colok USB atau Connect wireless, lalu Refresh." : "Ada beberapa device, pilih satu di daftar.");
            return false;
        }

        static string StateHint(string state)
        {
            if (state == "unauthorized") return "Buka HP, klik Allow pada dialog USB/Wireless debugging.";
            if (state == "offline") return "Coba Disconnect lalu Connect ulang, atau cabut-colok kabel.";
            return "";
        }

        // ---------------------------------------------------------------- adb actions

        async Task RefreshDevices()
        {
            var r = await adb.Run("devices -l");
            if (!r.Ok) { LogResult("adb devices", r); return; }

            var prev = SelectedDevice();
            string keep = prev != null ? prev.Serial : cfg.LastSerial;
            devices = Adb.ParseDevices(r.Output);

            lvDevices.BeginUpdate();
            lvDevices.Items.Clear();
            foreach (var d in devices)
            {
                var item = new ListViewItem(new[] { d.Serial, d.Model, d.ConnType, d.State }) { Tag = d };
                lvDevices.Items.Add(item);
                if (d.Serial == keep) item.Selected = true;
            }
            if (lvDevices.SelectedItems.Count == 0)
            {
                foreach (ListViewItem item in lvDevices.Items)
                    if (((AdbDevice)item.Tag).State == "device") { item.Selected = true; break; }
            }
            lvDevices.EndUpdate();

            Log("adb devices: " + devices.Count + " device.");
            foreach (var d in devices)
                if (d.State != "device") Log("  " + d.Serial + " = " + d.State + ". " + StateHint(d.State));
            UpdatePreview();
        }

        async Task DoPair()
        {
            var addr = txtPairAddr.Text.Trim();
            var code = txtPairCode.Text.Trim();
            if (!Regex.IsMatch(addr, @"^[^\s:]+:\d+$")) { Log("Format IP:Port pairing salah. Contoh: 192.168.1.5:37123"); return; }
            if (!Regex.IsMatch(code, @"^\d{6}$")) { Log("Kode pairing harus 6 digit angka."); return; }

            cfg.LastPairAddress = addr;
            SaveConfig();
            Log("adb pair " + addr + " ******");
            var r = await adb.Run("pair " + addr + " " + code);
            LogResult("adb pair", r);
            if (Adb.PairSucceeded(r))
            {
                txtPairCode.Clear();
                if (cbConnect.Text.Trim().Length == 0) cbConnect.Text = addr.Substring(0, addr.IndexOf(':')) + ":";
                SetStatus("Pair sukses. Lanjut Connect pakai IP:Port dari layar Wireless debugging (bukan port pairing).");
            }
            else
            {
                SetStatus("Pair gagal. Cek kode/port (kode kadaluarsa jika dialog pairing di HP ditutup) dan Wi-Fi yang sama.");
            }
        }

        async Task DoConnect()
        {
            var addr = cbConnect.Text.Trim();
            if (addr.Length == 0) { Log("Isi IP:Port dulu."); return; }
            if (addr.EndsWith(":")) addr = addr.TrimEnd(':');
            if (!addr.Contains(":")) addr += ":5555";
            if (!Regex.IsMatch(addr, @"^[^\s:]+:\d+$")) { Log("Format IP:Port salah. Contoh: 192.168.1.5:41234"); return; }

            Log("adb connect " + addr);
            var r = await adb.Run("connect " + addr);
            LogResult("adb connect", r);
            if (Adb.ConnectSucceeded(r))
            {
                cfg.RememberAddress(addr);
                cfg.LastSerial = addr;
                SaveConfig();
                cbConnect.Text = addr;
                RefreshHistory();
                SetStatus("Terhubung wireless: " + addr);
                await RefreshDevices();
            }
            else
            {
                SetStatus("Connect gagal: cek IP/port, Wireless debugging aktif, dan PC-HP di Wi-Fi yang sama.");
            }
        }

        async Task DoDisconnect()
        {
            var dev = SelectedDevice();
            ProcResult r;
            if (dev == null)
            {
                Log("adb disconnect (semua wireless)");
                r = await adb.Run("disconnect");
            }
            else if (dev.IsWifi)
            {
                Log("adb disconnect " + dev.Serial);
                r = await adb.Run("disconnect " + ProcRunner.Quote(dev.Serial));
            }
            else
            {
                Log("Device USB tidak bisa di-disconnect lewat adb. Cabut kabelnya.");
                return;
            }
            LogResult("adb disconnect", r);
            SaveConfig();
            await RefreshDevices();
        }

        async Task DoUsbToWireless()
        {
            var dev = SelectedDevice();
            if (dev == null || dev.IsWifi || dev.State != "device")
                dev = devices.Find(d => !d.IsWifi && d.State == "device");
            if (dev == null) { Log("Tidak ada device USB siap. Colok kabel, Allow USB debugging, lalu Refresh."); return; }

            SetStatus("Deteksi IP Wi-Fi " + dev.Serial + "...");
            var r = await adb.RunOn(dev.Serial, "shell ip -f inet addr show wlan0");
            var ip = r.Ok ? Adb.ParseWlanIp(r.Output) : null;
            if (ip == null)
            {
                var route = await adb.RunOn(dev.Serial, "shell ip route");
                ip = route.Ok ? Adb.ParseRouteSrcIp(route.Output) : null;
            }
            if (ip == null)
            {
                LogResult("ip addr wlan0", r);
                SetStatus("IP Wi-Fi HP tidak ditemukan. Pastikan Wi-Fi HP aktif dan satu jaringan dengan PC.");
                return;
            }
            Log("IP Wi-Fi HP: " + ip);

            r = await adb.RunOn(dev.Serial, "tcpip 5555");
            LogResult("adb tcpip 5555", r);
            if (!r.Ok) { SetStatus("adb tcpip 5555 gagal."); return; }

            var target = ip + ":5555";
            await Task.Delay(2000);
            bool ok = false;
            for (int attempt = 1; attempt <= 3 && !ok; attempt++)
            {
                Log("adb connect " + target + " (percobaan " + attempt + ")");
                r = await adb.Run("connect " + target);
                LogResult("adb connect", r);
                ok = Adb.ConnectSucceeded(r);
                if (!ok) await Task.Delay(1500);
            }
            if (!ok) { SetStatus("Connect ke " + target + " gagal. Cek Wi-Fi HP & PC satu jaringan."); return; }

            cfg.RememberAddress(target);
            cfg.LastSerial = target;
            SaveConfig();
            cbConnect.Text = target;
            RefreshHistory();
            await RefreshDevices();
            SetStatus("Wireless aktif di " + target + ". Kabel USB sudah AMAN dicabut.");
        }

        async Task DoListCameras()
        {
            string serial;
            if (!ResolveSerial(out serial)) return;
            Log("scrcpy --list-camera-sizes (" + serial + ")...");
            var r = await ProcRunner.RunAsync(adb.ScrcpyPath,
                ProcRunner.JoinArgs(new[] { "--serial=" + serial, "--list-camera-sizes" }), Adb.TimeoutMs, adb.Env());
            LogResult("list-camera-sizes", r);

            var sizes = Adb.ParseCameraSizes(r.Output);
            if (sizes.Count == 0) { Log("Tidak ada ukuran kamera terbaca (mode kamera butuh Android 12+)."); return; }

            var current = Selected(cbCamSize, cfg.CameraSize);
            loading = true;
            cbCamSize.Items.Clear();
            cbCamSize.Items.AddRange(DefaultCamSizes);
            foreach (var s in sizes)
                if (!cbCamSize.Items.Contains(s)) cbCamSize.Items.Add(s);
            SelectItem(cbCamSize, current);
            loading = false;
            Log(sizes.Count + " ukuran kamera dimasukkan ke dropdown Resolusi.");
        }

        // ---------------------------------------------------------------- scrcpy lifecycle

        async Task DoStart()
        {
            if (scrcpyProc != null) { Log("scrcpy sudah berjalan."); return; }
            SyncConfigFromUi();
            string serial;
            if (!ResolveSerial(out serial)) return;
            cfg.LastSerial = serial;
            SaveConfig();

            var args = ProcRunner.JoinArgs(ScrcpyCommand.Build(cfg, serial));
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
            psi.EnvironmentVariables["ADB"] = adb.AdbPath;

            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            DataReceivedEventHandler onData = (s, e) =>
            {
                if (e.Data != null) { var line = e.Data; Ui(() => Log("[scrcpy] " + line)); }
            };
            p.OutputDataReceived += onData;
            p.ErrorDataReceived += onData;
            p.Exited += (s, e) => Ui(() => OnScrcpyExited(p));

            Log("Start: scrcpy.exe " + args);
            try
            {
                p.Start();
            }
            catch (Win32Exception ex)
            {
                Log("Gagal menjalankan scrcpy.exe: " + ex.Message);
                p.Dispose();
                return;
            }
            scrcpyProc = p;
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            btnStart.Enabled = false;
            btnStop.Enabled = true;

            if (cfg.AboveNormalPriority)
            {
                try
                {
                    p.PriorityClass = ProcessPriorityClass.AboveNormal;
                    Log("CPU priority scrcpy: AboveNormal");
                }
                catch (Win32Exception ex) { Log("Gagal set priority: " + ex.Message); }
                catch (InvalidOperationException) { Log("scrcpy keluar sebelum priority di-set."); }
            }

            SetStatus("Menunggu window scrcpy...");
            bool shown = await Task.Run(() => WaitForWindow(p, 20000));
            if (!shown)
            {
                if (scrcpyProc == p) SetStatus("Window scrcpy belum muncul setelah 20 detik. Cek log.");
                return;
            }

            SetStatus("Window \"" + cfg.WindowTitle + "\" aktif. Streamlabs: Window Capture > [scrcpy.exe]: " + cfg.WindowTitle);
            if (cfg.AutoCloseLauncher) Close();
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
            catch (InvalidOperationException)
            {
                return false; // process object no longer tracks a running process
            }
            return false;
        }

        void OnScrcpyExited(Process p)
        {
            if (scrcpyProc != p) return;
            int code;
            try { code = p.ExitCode; }
            catch (InvalidOperationException) { code = -1; }
            scrcpyProc = null;
            btnStart.Enabled = true;
            btnStop.Enabled = false;
            if (code == 0) SetStatus("scrcpy ditutup.");
            else SetStatus("scrcpy berhenti dengan exit code " + code + ". Lihat pesan [scrcpy] di log.");
        }

        async Task DoStop()
        {
            var p = scrcpyProc;
            if (p == null) return;
            btnStop.Enabled = false;
            await Task.Run(() =>
            {
                try
                {
                    if (!p.CloseMainWindow() || !p.WaitForExit(3000)) p.Kill();
                }
                catch (InvalidOperationException) { /* already exited */ }
                catch (Win32Exception) { /* exiting or access denied; Exited event reports final state */ }
            });
        }

        void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            SyncConfigFromUi();
            SaveConfig();
            var p = scrcpyProc;
            if (p == null) return;
            // Leave scrcpy running detached; stop forwarding its output to a dying form.
            try
            {
                p.EnableRaisingEvents = false;
                p.CancelOutputRead();
                p.CancelErrorRead();
            }
            catch (InvalidOperationException) { /* already exited */ }
        }
    }
}
