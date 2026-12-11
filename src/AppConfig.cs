using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AlapMirroring
{
    public class AppConfig
    {
        public List<string> ConnectHistory = new List<string>();
        public string LastPairAddress = "";
        public string LastSerial = "";
        public string ConnectionType = "wifi"; // "wifi" | "usb"

        public string Mode = "screen"; // "screen" | "camera"

        public string MaxSize = "1080";
        public string MaxFps = "60";
        public string BitRate = "4M";
        public string Codec = "h264";
        public bool ForwardAudio = true;
        public bool TurnScreenOff = false;
        public bool ControlFromPc = true;
        public bool LockPort5555 = true;

        public string CameraFacing = "back";
        public string CameraSize = "1920x1080";
        public string CameraFps = "30";
        public bool CameraFlip = false;
        public bool CameraMuteMic = true;

        public bool AlwaysOnTop = false;
        public bool Fullscreen = false;
        public string WindowTitle = "AlapMirroring";
        public int DisplayBufferMs = 50;
        public bool AboveNormalPriority = true;
        public bool AutoCloseLauncher = false;

        public void RememberAddress(string addr)
        {
            addr = (addr ?? "").Trim();
            if (addr.Length == 0) return;
            ConnectHistory.RemoveAll(a => string.Equals(a, addr, StringComparison.OrdinalIgnoreCase));
            ConnectHistory.Insert(0, addr);
            if (ConnectHistory.Count > 10) ConnectHistory.RemoveRange(10, ConnectHistory.Count - 10);
        }

        public static AppConfig Load(string path, out string warning)
        {
            warning = null;
            if (!File.Exists(path)) return new AppConfig();
            try
            {
                var cfg = new JavaScriptSerializer().Deserialize<AppConfig>(File.ReadAllText(path, Encoding.UTF8));
                if (cfg == null) return new AppConfig();
                if (cfg.ConnectHistory == null) cfg.ConnectHistory = new List<string>();
                if (string.IsNullOrEmpty(cfg.WindowTitle) || cfg.WindowTitle == "PhoneStream")
                    cfg.WindowTitle = "AlapMirroring";
                return cfg;
            }
            catch (ArgumentException ex)
            {
                warning = "config.json rusak, pakai default: " + ex.Message;
            }
            catch (InvalidOperationException ex)
            {
                warning = "config.json rusak, pakai default: " + ex.Message;
            }
            return new AppConfig();
        }

        public void Save(string path)
        {
            File.WriteAllText(path, new JavaScriptSerializer().Serialize(this), Encoding.UTF8);
        }
    }

    static class ScrcpyCommand
    {
        public static List<string> Build(AppConfig c, string serial)
        {
            var a = new List<string>();
            if (!string.IsNullOrEmpty(serial)) a.Add("--serial=" + serial);

            a.Add("--video-codec=" + c.Codec);
            a.Add("--video-bit-rate=" + c.BitRate);
            a.Add("--render-driver=direct3d");

            if (c.Mode == "camera")
            {
                a.Add("--video-source=camera");
                a.Add("--camera-facing=" + c.CameraFacing);
                a.Add("--camera-size=" + c.CameraSize);
                a.Add("--camera-fps=" + c.CameraFps);
                if (c.CameraFlip) a.Add("--display-orientation=flip0");
                if (c.CameraMuteMic) a.Add("--no-audio");
                else a.Add("--audio-source=mic");
            }
            else
            {
                int maxSize;
                if (int.TryParse(c.MaxSize, out maxSize) && maxSize > 0) a.Add("--max-size=" + maxSize);
                a.Add("--max-fps=" + c.MaxFps);
                if (!c.ForwardAudio) a.Add("--no-audio");
                if (!c.ControlFromPc)
                {
                    a.Add("--no-control");
                }
                else
                {
                    a.Add("--stay-awake");
                    if (c.TurnScreenOff) a.Add("--turn-screen-off");
                }
            }

            bool audioEnabled = c.Mode == "camera" ? !c.CameraMuteMic : c.ForwardAudio;
            if (c.DisplayBufferMs > 0)
            {
                a.Add("--display-buffer=" + c.DisplayBufferMs);
                if (audioEnabled)
                {
                    int audioBuf = c.DisplayBufferMs >= 100 ? 220 : 140;
                    string audioBr = c.DisplayBufferMs >= 100 ? "64K" : "96K";
                    a.Add("--audio-buffer=" + audioBuf);
                    a.Add("--audio-bit-rate=" + audioBr);
                }
            }
            if (c.AlwaysOnTop) a.Add("--always-on-top");
            if (c.Fullscreen) a.Add("--fullscreen");

            var title = (c.WindowTitle ?? "").Replace("\"", "").Trim();
            if (title.Length > 0) a.Add("--window-title=" + title);
            return a;
        }
    }
}
