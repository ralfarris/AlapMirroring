using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace AlapMirroring
{
    sealed class HotspotStatus
    {
        public bool Supported;
        public bool IsOn;
        public bool Is5Ghz;
        public bool Supports5Ghz;
        public string Ssid = "";
        public string Passphrase = "";
        public string Error;
        public List<string> ClientIps = new List<string>();
    }

    static class DirectHotspot
    {
        static MethodInfo asTaskAction;
        static MethodInfo asTaskGeneric;
        static bool initTried;

        static void EnsureWinRtBridge()
        {
            if (initTried) return;
            initTried = true;
            try
            {
                var asm = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
                var ext = asm.GetType("System.WindowsRuntimeSystemExtensions");
                if (ext == null) return;
                foreach (var m in ext.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (m.Name != "AsTask") continue;
                    var ps = m.GetParameters();
                    if (ps.Length != 1) continue;
                    if (!m.IsGenericMethod && ps[0].ParameterType.Name == "IAsyncAction")
                        asTaskAction = m;
                    else if (m.IsGenericMethodDefinition && ps[0].ParameterType.Name == "IAsyncOperation`1")
                        asTaskGeneric = m;
                }
            }
            catch { }
        }

        static object CreateManager()
        {
            EnsureWinRtBridge();
            var netInfo = Type.GetType("Windows.Networking.Connectivity.NetworkInformation, Windows.Networking, ContentType=WindowsRuntime");
            var mgrType = Type.GetType("Windows.Networking.NetworkOperators.NetworkOperatorTetheringManager, Windows.Networking, ContentType=WindowsRuntime");
            if (netInfo == null || mgrType == null) return null;

            var profile = netInfo.GetMethod("GetInternetConnectionProfile", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
            if (profile == null)
            {
                var profiles = netInfo.GetMethod("GetConnectionProfiles", BindingFlags.Public | BindingFlags.Static).Invoke(null, null) as IEnumerable;
                if (profiles != null)
                    foreach (var p in profiles) { profile = p; break; }
            }
            if (profile == null) return null;

            var create = mgrType.GetMethod("CreateFromConnectionProfile", new[] { profile.GetType().GetInterfaces()[0] })
                      ?? mgrType.GetMethod("CreateFromConnectionProfile", new[] { Type.GetType("Windows.Networking.Connectivity.ConnectionProfile, Windows.Networking, ContentType=WindowsRuntime") });
            return create != null ? create.Invoke(null, new[] { profile }) : null;
        }

        public static Task<HotspotStatus> QueryAsync()
        {
            return Task.Run(() => QueryInternal());
        }

        static HotspotStatus QueryInternal()
        {
            var st = new HotspotStatus();
            try
            {
                var tm = CreateManager();
                if (tm == null) return st;
                st.Supported = true;

                var t = tm.GetType();
                int opState = Convert.ToInt32(t.GetProperty("TetheringOperationalState").GetValue(tm, null));
                // Off = 0, On = 1, InTransition = 2
                st.IsOn = opState == 1;

                var ap = t.GetMethod("GetCurrentAccessPointConfiguration").Invoke(tm, null);
                if (ap != null)
                {
                    var apt = ap.GetType();
                    st.Ssid = Convert.ToString(apt.GetProperty("Ssid").GetValue(ap, null)) ?? "";
                    st.Passphrase = Convert.ToString(apt.GetProperty("Passphrase").GetValue(ap, null)) ?? "";
                    int band = Convert.ToInt32(apt.GetProperty("Band").GetValue(ap, null));
                    // Auto = 0, TwoPointFourGigahertz = 1, FiveGigahertz = 2
                    st.Is5Ghz = band == 2;

                    var bandEnum = Type.GetType("Windows.Networking.NetworkOperators.TetheringWiFiBand, Windows.Networking, ContentType=WindowsRuntime");
                    var isSup = apt.GetMethod("IsBandSupported");
                    if (bandEnum != null && isSup != null)
                        st.Supports5Ghz = Convert.ToBoolean(isSup.Invoke(ap, new[] { Enum.ToObject(bandEnum, 2) }));
                }

                if (st.IsOn)
                {
                    var clients = t.GetMethod("GetConnectedClients").Invoke(tm, null) as IEnumerable;
                    if (clients != null)
                    {
                        foreach (var c in clients)
                        {
                            var hosts = c.GetType().GetProperty("HostNames").GetValue(c, null) as IEnumerable;
                            if (hosts == null) continue;
                            foreach (var h in hosts)
                            {
                                string raw = Convert.ToString(h.GetType().GetProperty("RawName").GetValue(h, null)) ?? "";
                                if (Regex.IsMatch(raw, @"^\d{1,3}(\.\d{1,3}){3}$") && !raw.StartsWith("169.254."))
                                    if (!st.ClientIps.Contains(raw)) st.ClientIps.Add(raw);
                            }
                        }
                    }
                    DiscoverHotspotArpClients(st.ClientIps);
                }
            }
            catch (Exception ex)
            {
                st.Error = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
            }
            return st;
        }

        public static Task<HotspotStatus> SetEnabledAsync(bool enable)
        {
            return Task.Run(() =>
            {
                var st = new HotspotStatus();
                try
                {
                    var tm = CreateManager();
                    if (tm == null || asTaskGeneric == null)
                    {
                        st.Error = "Fitur Mobile Hotspot Windows tidak tersedia.";
                        return st;
                    }
                    var t = tm.GetType();
                    var resType = Type.GetType("Windows.Networking.NetworkOperators.NetworkOperatorTetheringOperationResult, Windows.Networking, ContentType=WindowsRuntime");

                    if (enable)
                    {
                        var ap = t.GetMethod("GetCurrentAccessPointConfiguration").Invoke(tm, null);
                        var apt = ap.GetType();
                        var bandEnum = Type.GetType("Windows.Networking.NetworkOperators.TetheringWiFiBand, Windows.Networking, ContentType=WindowsRuntime");
                        if (bandEnum != null && asTaskAction != null)
                        {
                            var fiveG = Enum.ToObject(bandEnum, 2);
                            bool sup5 = Convert.ToBoolean(apt.GetMethod("IsBandSupported").Invoke(ap, new[] { fiveG }));
                            int curBand = Convert.ToInt32(apt.GetProperty("Band").GetValue(ap, null));
                            if (sup5 && curBand != 2)
                            {
                                apt.GetProperty("Band").SetValue(ap, fiveG, null);
                                try
                                {
                                    var cfgOp = t.GetMethod("ConfigureAccessPointAsync").Invoke(tm, new[] { ap });
                                    ((Task)asTaskAction.Invoke(null, new[] { cfgOp })).Wait(6000);
                                }
                                catch { /* fallback to current band if regulatory domain temporarily blocks 5GHz */ }
                            }
                        }
                        var startOp = t.GetMethod("StartTetheringAsync").Invoke(tm, null);
                        var startTask = (Task)asTaskGeneric.MakeGenericMethod(resType).Invoke(null, new[] { startOp });
                        startTask.Wait(10000);
                    }
                    else
                    {
                        var stopOp = t.GetMethod("StopTetheringAsync").Invoke(tm, null);
                        var stopTask = (Task)asTaskGeneric.MakeGenericMethod(resType).Invoke(null, new[] { stopOp });
                        stopTask.Wait(8000);
                    }
                }
                catch (Exception ex)
                {
                    st.Error = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                }
                var updated = QueryInternal();
                if (st.Error != null) updated.Error = st.Error;
                return updated;
            });
        }

        public static string FindHotspotGatewayPrefix()
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                var desc = (ni.Description + " " + ni.Name).ToLowerInvariant();
                if (!desc.Contains("wi-fi direct") && !desc.Contains("local area connection*")) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                    {
                        var s = ua.Address.ToString();
                        int lastDot = s.LastIndexOf('.');
                        if (lastDot > 0) return s.Substring(0, lastDot + 1);
                    }
                }
            }
            return "192.168.137.";
        }

        static void DiscoverHotspotArpClients(List<string> list)
        {
            string prefix = FindHotspotGatewayPrefix();
            var r = ProcRunner.RunAsync("arp.exe", "-a", 2000, null).Result;
            if (!r.Ok) return;
            foreach (Match m in Regex.Matches(r.Output, @"(\d{1,3}(?:\.\d{1,3}){3})\s+[0-9a-fA-F-]{17}\s+dynamic"))
            {
                string ip = m.Groups[1].Value;
                if (ip.StartsWith(prefix) && !ip.EndsWith(".1") && !ip.EndsWith(".255") && !list.Contains(ip))
                    list.Add(ip);
            }
        }
    }

    sealed class WlanLowLatencySession : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WLAN_INTERFACE_INFO
        {
            public Guid InterfaceGuid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strInterfaceDescription;
            public int isState;
        }

        [DllImport("wlanapi.dll")]
        static extern uint WlanOpenHandle(uint clientVersion, IntPtr reserved, out uint negotiatedVersion, out IntPtr clientHandle);

        [DllImport("wlanapi.dll")]
        static extern uint WlanEnumInterfaces(IntPtr clientHandle, IntPtr reserved, out IntPtr ppInterfaceList);

        [DllImport("wlanapi.dll")]
        static extern uint WlanSetInterface(IntPtr clientHandle, ref Guid interfaceGuid, int opCode, uint dataSize, ref int data, IntPtr reserved);

        [DllImport("wlanapi.dll")]
        static extern void WlanFreeMemory(IntPtr memory);

        [DllImport("wlanapi.dll")]
        static extern uint WlanCloseHandle(IntPtr clientHandle, IntPtr reserved);

        [DllImport("winmm.dll")]
        static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        static extern uint timeEndPeriod(uint uPeriod);

        const int OPCODE_BG_SCAN = 2;
        const int OPCODE_MEDIA_STREAMING = 3;

        IntPtr wlanHandle;
        readonly List<Guid> lockedGuids = new List<Guid>();
        bool timerRaised;
        bool disposed;

        public string Summary = "";

        public static WlanLowLatencySession Acquire()
        {
            var s = new WlanLowLatencySession();
            s.Init();
            return s;
        }

        void Init()
        {
            try
            {
                if (timeBeginPeriod(1) == 0) timerRaised = true;
            }
            catch { }

            IntPtr listPtr = IntPtr.Zero;
            try
            {
                uint neg;
                if (WlanOpenHandle(2, IntPtr.Zero, out neg, out wlanHandle) != 0 || wlanHandle == IntPtr.Zero)
                    return;
                if (WlanEnumInterfaces(wlanHandle, IntPtr.Zero, out listPtr) != 0 || listPtr == IntPtr.Zero)
                    return;

                int count = Marshal.ReadInt32(listPtr, 0);
                int offset = 8;
                int itemSize = Marshal.SizeOf(typeof(WLAN_INTERFACE_INFO));
                int bgOff = 0, mediaOn = 1;
                bool okMedia = false, okBg = false;

                for (int i = 0; i < count; i++)
                {
                    var info = (WLAN_INTERFACE_INFO)Marshal.PtrToStructure(IntPtr.Add(listPtr, offset + i * itemSize), typeof(WLAN_INTERFACE_INFO));
                    var g = info.InterfaceGuid;
                    uint r1 = WlanSetInterface(wlanHandle, ref g, OPCODE_BG_SCAN, 4, ref bgOff, IntPtr.Zero);
                    uint r2 = WlanSetInterface(wlanHandle, ref g, OPCODE_MEDIA_STREAMING, 4, ref mediaOn, IntPtr.Zero);
                    if (r1 == 0 || r2 == 0)
                    {
                        lockedGuids.Add(g);
                        if (r1 == 0) okBg = true;
                        if (r2 == 0) okMedia = true;
                    }
                }
                var parts = new List<string>();
                if (okMedia) parts.Add("MediaStreaming=ON");
                if (okBg) parts.Add("BgScan=OFF");
                if (timerRaised) parts.Add("Timer=1ms");
                Summary = string.Join(", ", parts.ToArray());
            }
            catch { }
            finally
            {
                if (listPtr != IntPtr.Zero)
                {
                    try { WlanFreeMemory(listPtr); } catch { }
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            if (wlanHandle != IntPtr.Zero)
            {
                int bgOn = 1, mediaOff = 0;
                foreach (var guid in lockedGuids)
                {
                    var g = guid;
                    try { WlanSetInterface(wlanHandle, ref g, OPCODE_MEDIA_STREAMING, 4, ref mediaOff, IntPtr.Zero); } catch { }
                    try { WlanSetInterface(wlanHandle, ref g, OPCODE_BG_SCAN, 4, ref bgOn, IntPtr.Zero); } catch { }
                }
                lockedGuids.Clear();
                try { WlanCloseHandle(wlanHandle, IntPtr.Zero); } catch { }
                wlanHandle = IntPtr.Zero;
            }

            if (timerRaised)
            {
                try { timeEndPeriod(1); } catch { }
                timerRaised = false;
            }
        }
    }

    sealed class PhoneRadioOptimizer
    {
        readonly Adb adb;
        readonly string serial;
        bool restoreWifiScan;
        bool restoreBleScan;

        public PhoneRadioOptimizer(Adb adb, string serial)
        {
            this.adb = adb;
            this.serial = serial;
        }

        public async Task<string> ApplyAsync()
        {
            var applied = new List<string>();
            var r = await adb.RunOn(serial, "shell \"settings get global wifi_scan_always_enabled; settings get global ble_scan_always_enabled\"");
            if (!r.Ok) return "";
            var lines = r.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            bool wifiWasOn = lines.Length > 0 && lines[0].Trim() == "1";
            bool bleWasOn = lines.Length > 1 && lines[1].Trim() == "1";

            if (wifiWasOn)
            {
                var rw = await adb.RunOn(serial, "shell cmd wifi set-scan-always-available disabled");
                if (rw.Ok) { restoreWifiScan = true; applied.Add("PhoneWifiScan=OFF"); }
            }
            if (bleWasOn)
            {
                var rb = await adb.RunOn(serial, "shell settings put global ble_scan_always_enabled 0");
                if (rb.Ok) { restoreBleScan = true; applied.Add("PhoneBleScan=OFF"); }
            }
            return string.Join(", ", applied.ToArray());
        }

        public async Task RestoreAsync()
        {
            if (restoreWifiScan)
            {
                restoreWifiScan = false;
                await adb.RunOn(serial, "shell cmd wifi set-scan-always-available enabled");
            }
            if (restoreBleScan)
            {
                restoreBleScan = false;
                await adb.RunOn(serial, "shell settings put global ble_scan_always_enabled 1");
            }
        }
    }
}
