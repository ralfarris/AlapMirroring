using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace AlapMirroring
{
    sealed class AdbDevice
    {
        public string Serial;
        public string State;
        public string Model = "";
        public bool IsWifi;
        public bool IsDirectHotspot;
        public string WifiBand = "";

        public string BadgeText
        {
            get
            {
                if (!IsWifi) return "USB";
                if (IsDirectHotspot) return WifiBand == "5G" ? "Hotspot 5G" : "Hotspot PC";
                return string.IsNullOrEmpty(WifiBand) ? "Wi-Fi" : "Wi-Fi " + WifiBand;
            }
        }
    }

    sealed class Adb
    {
        public const int TimeoutMs = 10000;
        // Private ADB daemon port so AlapMirroring never shares state or wireless devices
        // with guiscrcpy / Android Studio / system adb on default port 5037.
        public const string IsolatedServerPort = "5047";

        public readonly string BinDir;
        public readonly string AdbPath;
        public readonly string ScrcpyPath;

        public Adb(string binDir)
        {
            BinDir = binDir;
            AdbPath = Path.Combine(binDir, "adb.exe");
            ScrcpyPath = Path.Combine(binDir, "scrcpy.exe");
        }

        public Dictionary<string, string> Env()
        {
            return new Dictionary<string, string>
            {
                { "ADB", AdbPath },
                { "ANDROID_ADB_SERVER_PORT", IsolatedServerPort }
            };
        }

        public Task<ProcResult> Run(string args)
        {
            return ProcRunner.RunAsync(AdbPath, args, TimeoutMs, Env());
        }

        public Task<ProcResult> RunOn(string serial, string args)
        {
            return Run("-s " + ProcRunner.Quote(serial) + " " + args);
        }

        public static List<AdbDevice> ParseDevices(string output)
        {
            var list = new List<AdbDevice>();
            foreach (var raw in output.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("List of devices") || line.StartsWith("*") || line.StartsWith("adb "))
                    continue;

                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;

                var dev = new AdbDevice { Serial = parts[0], State = parts[1] };
                dev.IsWifi = dev.Serial.Contains(":") || dev.Serial.Contains("._adb-tls-connect.");
                for (int i = 2; i < parts.Length; i++)
                {
                    if (parts[i].StartsWith("model:"))
                        dev.Model = parts[i].Substring(6).Replace('_', ' ');
                }
                list.Add(dev);
            }
            return list;
        }

        public static string ParseWlanIp(string output)
        {
            var m = Regex.Match(output, @"inet\s+(\d{1,3}(?:\.\d{1,3}){3})/");
            return m.Success ? m.Groups[1].Value : null;
        }

        public static string ParseRouteSrcIp(string output)
        {
            foreach (var line in output.Split('\n'))
            {
                if (!line.Contains("wlan")) continue;
                var m = Regex.Match(line, @"src\s+(\d{1,3}(?:\.\d{1,3}){3})");
                if (m.Success) return m.Groups[1].Value;
            }
            return null;
        }

        // adb connect returns exit code 0 even on failure, so inspect the text.
        public static bool ConnectSucceeded(ProcResult r)
        {
            if (r.TimedOut || r.StartError != null) return false;
            var o = r.Output.ToLowerInvariant();
            if (o.Contains("failed") || o.Contains("cannot") || o.Contains("unable")) return false;
            return o.Contains("connected to");
        }

        public static bool PairSucceeded(ProcResult r)
        {
            return !r.TimedOut && r.StartError == null && r.Output.ToLowerInvariant().Contains("successfully paired");
        }

        public static List<string> ParseCameraSizes(string output)
        {
            var sizes = new List<string>();
            foreach (Match m in Regex.Matches(output, @"^\s*-\s*(\d{2,5}x\d{2,5})\s*$", RegexOptions.Multiline))
            {
                var s = m.Groups[1].Value;
                if (!sizes.Contains(s)) sizes.Add(s);
            }
            return sizes;
        }

        public static string ParseWifiBand(string output)
        {
            var m = Regex.Match(output ?? "", @"Frequency:\s*(\d{4})\s*MHz", RegexOptions.IgnoreCase);
            if (!m.Success) return "";
            int freq;
            if (!int.TryParse(m.Groups[1].Value, out freq)) return "";
            if (freq >= 4900) return "5G";
            if (freq >= 2400 && freq < 2500) return "2.4G";
            return "";
        }
    }
}
