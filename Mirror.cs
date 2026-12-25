// iPhone screen mirroring: a real AirPlay receiver (MirrorDock / UxPlay engine) shipped in tools\MirrorDock.
//
// The engine is a separate process: it advertises "VineDock AirPlay" over mDNS, decodes H.264/H.265 on the GPU and
// opens its own video window when an iPhone connects. This class owns that process (start/stop, log, state), the
// settings that feed its command line and the two Windows-side switches the panel offers (firewall, USB driver).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    static class Mirror
    {
        // The engine ships next to the exe. A copy of the dock started from somewhere else (the desktop
        // shortcut, for instance) still finds the live install's tools instead of claiming they are missing.
        public static string ToolsDir
        {
            get
            {
                string own = Path.Combine(AppPaths.ExeDir, "tools");
                if (File.Exists(Path.Combine(own, "MirrorDock", "mirror_dock.exe"))) return own;
                string live = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Brand.Slug, "tools");
                if (File.Exists(Path.Combine(live, "MirrorDock", "mirror_dock.exe"))) return live;
                return own;
            }
        }
        public static string Root { get { return Path.Combine(ToolsDir, "MirrorDock"); } }
        public static string ExePath { get { return Path.Combine(Root, "mirror_dock.exe"); } }
        public static string UsbScript { get { return Path.Combine(Root, "install_apple_usb_support.cmd"); } }
        public static string LogPath { get { return Path.Combine(AppPaths.DataDir, "mirror.log"); } }
        public static bool Available { get { return File.Exists(ExePath); } }

        public static volatile bool Running;    // engine process alive
        public static volatile bool Listening;  // AirPlay server advertised
        public static volatile bool Connected;  // the engine has its video window up (a phone is mirroring)
        public static string LastLine = "";
        public static string LastError = "";

        static readonly object gate = new object();
        static readonly object logGate = new object();
        static Process proc;
        static int pid;
        static bool watchStarted;
        static IntPtr hwndCache;
        static DateTime startedAt = DateTime.MinValue;

        static Mirror()
        {
            try { AppDomain.CurrentDomain.ProcessExit += (s, e) => Stop(); } catch { }
        }

        // ---- settings (dock.txt) ----

        public static string DeviceName
        {
            get
            {
                string v = SetCfg.Get("mirror-name");
                return string.IsNullOrWhiteSpace(v) ? Brand.Name + " AirPlay" : v.Trim();
            }
        }

        public static void SetDeviceName(string name)
        {
            name = (name ?? "").Trim();
            SetCfg.Set("mirror-name", name.Length == 0 ? null : name, false);
            if (Running) Restart();
        }

        // sharpest | balanced | performance  (the engine's -mode names)
        public static string Quality
        {
            get
            {
                string v = (SetCfg.Get("mirror-quality") ?? "").Trim().ToLowerInvariant();
                return v == "sharpest" || v == "performance" ? v : "balanced";
            }
        }

        public static void SetQuality(string q)
        {
            if (q != "sharpest" && q != "performance") q = "balanced";
            if (q == Quality) return;
            SetCfg.Set("mirror-quality", q, false);
            if (Running) Restart();
        }

        public static string QualityName(string q)
        {
            if (q == "sharpest") return Zh.T("Sharpest");
            if (q == "performance") return Zh.T("Lowest latency");
            return Zh.T("Balanced quality");
        }

        public static string Ip()
        {
            try
            {
                string fallback = null;
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(ua.Address)) continue;
                        bool wifi = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet;
                        if (wifi) return ua.Address.ToString();
                        if (fallback == null) fallback = ua.Address.ToString();
                    }
                }
                if (fallback != null) return fallback;
            }
            catch { }
            return "127.0.0.1";
        }

        // ---- process ----

        static string Args()
        {
            var sb = new StringBuilder();
            sb.Append("-n \"").Append(DeviceName.Replace("\"", "")).Append("\" ");
            sb.Append("-nh ");                       // no "@computername" suffix: the phone list shows the exact name
            sb.Append("-ui zh-CN ");
            // the UI calls the top tier "sharpest"; this engine build only knows quality/balanced/performance
            string mode = Quality == "sharpest" ? "quality" : Quality;
            sb.Append("-mode ").Append(mode).Append(" ");
            sb.Append("-crop auto ");                // window hugs the phone picture, no black bars
            sb.Append("-reset 15");
            return sb.ToString();
        }

        // ---- diagnostics ----

        // "--mirror-engine-test": boots the receiver exactly like the panel does and reports what happened.
        public static int SelfTest()
        {
            try
            {
                Start();
                int t = 0;
                while (t < 12000 && !Listening) { System.Threading.Thread.Sleep(200); t += 200; }
                Program.Log("MIRROR selftest listening=" + Listening + " running=" + Running + " name=" + DeviceName + " ip=" + Ip() + " after=" + t + "ms");
                int code = Listening ? 0 : 2;
                Stop();
                System.Threading.Thread.Sleep(700);
                Program.Log("MIRROR selftest stopped running=" + Running);
                return code;
            }
            catch (Exception ex) { Program.Log("MIRROR selftest: " + ex); return 1; }
        }

        public static bool Start()
        {
            lock (gate)
            {
                if (proc != null && !proc.HasExited) return true;
                if (!Available) { LastError = Zh.F("Mirror engine not found: {0}", ExePath); return false; }
                KillStrays(); // an engine left behind by a previous dock/app instance holds the AirPlay ports
                try
                {
                    if (File.Exists(LogPath))
                    {
                        try { if (new FileInfo(LogPath).Length > 1500000) File.Delete(LogPath); } catch { }
                    }
                    var psi = new ProcessStartInfo(ExePath, Args());
                    psi.WorkingDirectory = Root;
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;

                    var p = new Process();
                    p.StartInfo = psi;
                    p.OutputDataReceived += (s, e) => OnLine(e.Data);
                    p.ErrorDataReceived += (s, e) => OnLine(e.Data);
                    p.EnableRaisingEvents = true;
                    p.Exited += (s, e) =>
                    {
                        Running = false; Listening = false; Connected = false;
                        Program.Log("MIRROR engine exited");
                    };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    proc = p; pid = p.Id; hwndCache = IntPtr.Zero;
                    Running = true; Listening = false; Connected = false; LastError = "";
                    startedAt = DateTime.Now;
                    Program.Log("MIRROR start pid=" + pid + " args=" + psi.Arguments);
                    StartWatch();
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    Program.Log("MIRROR start failed: " + ex);
                    return false;
                }
            }
        }

        static void KillStrays()
        {
            try
            {
                foreach (Process p in Process.GetProcessesByName("mirror_dock"))
                {
                    try { p.Kill(); p.WaitForExit(1500); } catch { }
                    try { p.Dispose(); } catch { }
                }
            }
            catch { }
        }

        public static void Stop()
        {
            Process p;
            lock (gate) { p = proc; proc = null; }
            Running = false; Listening = false; Connected = false; hwndCache = IntPtr.Zero;
            if (p == null) return;
            try { if (!p.HasExited) { p.Kill(); Program.Log("MIRROR stop pid=" + p.Id); } } catch (Exception ex) { Program.Log("MIRROR stop: " + ex.Message); }
            try { p.Dispose(); } catch { }
        }

        public static void Restart()
        {
            Stop();
            Start();
        }

        public static bool Toggle()
        {
            if (Running) { Stop(); return false; }
            return Start();
        }


        static void OnLine(string line)
        {
            if (line == null) return;
            line = line.Trim();
            if (line.Length == 0) return;
            LastLine = line;
            if (line.IndexOf("is advertised and ready", StringComparison.OrdinalIgnoreCase) >= 0) Listening = true;
            if (line.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 && line.IndexOf("no error", StringComparison.OrdinalIgnoreCase) < 0)
                LastError = line;
            try
            {
                lock (logGate)
                    File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff ") + line + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        // One light background thread: the panel asks these flags every second, so they stay fresh without polling
        // the engine itself. Window presence is the reliable "phone connected" signal (the video window appears then).
        static void StartWatch()
        {
            lock (gate) { if (watchStarted) return; watchStarted = true; }
            var t = new Thread(() =>
            {
                while (true)
                {
                    Thread.Sleep(900);
                    try
                    {
                        Process p = proc;
                        if (p == null) { Running = false; Listening = false; Connected = false; continue; }
                        bool alive;
                        try { alive = !p.HasExited; } catch { alive = false; }
                        Running = alive;
                        if (!alive) { Connected = false; continue; }
                        Connected = HasVideoWindow(p.Id);
                    }
                    catch { }
                }
            });
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Name = "mirrorwatch";
            t.Start();
        }

        delegate bool EnumProc(IntPtr h, IntPtr l);

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        const int GWL_STYLE = -16;
        const int WS_CHILD = 0x40000000;

        static bool HasVideoWindow(int processId)
        {
            if (hwndCache != IntPtr.Zero && IsWindowVisible(hwndCache)) return true;
            IntPtr found = IntPtr.Zero;
            try
            {
                EnumWindows((h, l) =>
                {
                    uint wp;
                    GetWindowThreadProcessId(h, out wp);
                    if (wp != (uint)processId) return true;
                    if (!IsWindowVisible(h)) return true;
                    if ((GetWindowLong(h, GWL_STYLE) & WS_CHILD) != 0) return true;
                    RECT r;
                    if (!GetClientRect(h, out r)) return true;
                    if (r.Right - r.Left < 120 || r.Bottom - r.Top < 90) return true;
                    found = h;
                    return false;
                }, IntPtr.Zero);
            }
            catch { }
            hwndCache = found;
            return found != IntPtr.Zero;
        }

        // ---- Windows side switches ----

        public static bool RunElevated(string file, string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo(file, arguments);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
                return true;
            }
            catch (Exception ex) { LastError = ex.Message; Program.Log("MIRROR elevate: " + ex.Message); return false; }
        }

        // One UAC prompt; the rules are replaced so repeated clicks do not stack duplicates.
        public static bool AllowFirewall()
        {
            try
            {
                string rule = Brand.Name + " AirPlay";
                string cmd = Path.Combine(Path.GetTempPath(), Brand.Slug + "-airplay-firewall.cmd");
                var sb = new StringBuilder();
                sb.AppendLine("@echo off");
                sb.AppendLine("chcp 65001 >nul");
                sb.AppendLine("netsh advfirewall firewall delete rule name=\"" + rule + "\" >nul 2>&1");
                sb.AppendLine("netsh advfirewall firewall delete rule name=\"" + rule + " Ports\" >nul 2>&1");
                sb.AppendLine("netsh advfirewall firewall add rule name=\"" + rule + "\" dir=in action=allow program=\"" + ExePath + "\" enable=yes profile=any");
                sb.AppendLine("netsh advfirewall firewall add rule name=\"" + rule + " Ports\" dir=in action=allow protocol=UDP localport=5353,6000-6010,7000-7010 enable=yes profile=any");
                sb.AppendLine("netsh advfirewall firewall add rule name=\"" + rule + " TCP\" dir=in action=allow protocol=TCP localport=7000,7001,7100 enable=yes profile=any");
                File.WriteAllText(cmd, sb.ToString(), Encoding.Default);
                Program.Log("MIRROR firewall rules requested");
                return RunElevated(cmd, "");
            }
            catch (Exception ex) { LastError = ex.Message; return false; }
        }

        public static bool InstallUsbDriver()
        {
            try
            {
                if (!File.Exists(UsbScript)) { LastError = Zh.F("USB driver script not found: {0}", UsbScript); return false; }
                Program.Log("MIRROR usb driver requested");
                return RunElevated("cmd.exe", "/c \"" + UsbScript + "\"");
            }
            catch (Exception ex) { LastError = ex.Message; return false; }
        }

        // Started from Program.Main when "@mirror-auto on" is set: the receiver is available right after login.
        public static void AutoStartIfWanted()
        {
            try
            {
                if (!SetCfg.GetBool("mirror-auto", false)) return;
                var t = new Thread(() =>
                {
                    Thread.Sleep(2500);
                    try { if (!Running) Start(); } catch (Exception ex) { Program.Log(ex); }
                });
                t.IsBackground = true;
                t.Start();
            }
            catch { }
        }
    }
}
