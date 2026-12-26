// Android mirroring, second tab of the mirror panel: the bundled scrcpy build (tools\AndroidMirror) is driven over
// USB. Nothing here runs on its own; the panel only asks for the device list and starts/stops the process.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace VineDock
{
    sealed class AndroidDevice
    {
        public string Serial;
        public string Model;
        public override string ToString() { return string.IsNullOrEmpty(Model) ? Serial : Model + "  (" + Serial + ")"; }
    }

    static class AndroidMirror
    {
        public static string Dir { get { return Path.Combine(Mirror.ToolsDir, "AndroidMirror"); } }
        public static string Scrcpy { get { return Path.Combine(Dir, "scrcpy.exe"); } }
        public static string Adb { get { return Path.Combine(Dir, "adb.exe"); } }
        public static bool Available { get { return File.Exists(Scrcpy) && File.Exists(Adb); } }

        static Process proc;

        public static bool Running
        {
            get { try { return proc != null && !proc.HasExited; } catch { return false; } }
        }

        static string Run(string exe, string args, int timeoutMs)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args);
                psi.WorkingDirectory = Dir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (var p = Process.Start(psi))
                {
                    var sb = new StringBuilder();
                    var th = new Thread(() => { try { string line; while ((line = p.StandardOutput.ReadLine()) != null) lock (sb) sb.AppendLine(line); } catch { } });
                    th.IsBackground = true; th.Start();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return sb.ToString(); }
                    th.Join(400);
                    return sb.ToString();
                }
            }
            catch (Exception ex) { return "!" + ex.Message; }
        }

        public static List<AndroidDevice> Devices(out string error)
        {
            var list = new List<AndroidDevice>();
            error = null;
            if (!Available) { error = Zh.F("Android engine not bundled ({0})", Dir); return list; }
            string output = Run(Adb, "devices -l", 6000);
            if (output.StartsWith("!")) { error = output.Substring(1); return list; }
            return ParseDevices(output);
        }

        public static List<AndroidDevice> ParseDevices(string output)
        {
            var list = new List<AndroidDevice>();
            if (string.IsNullOrEmpty(output)) return list;
            foreach (string raw in output.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("List of devices") || line.StartsWith("*")) continue;
                // adb normally separates the serial from the state with a tab, but some builds
                // (including the bundled one here) pad it with spaces. Accept either.
                int sep = line.IndexOfAny(new[] { '\t', ' ' });
                if (sep <= 0) continue;
                string serial = line.Substring(0, sep).Trim();
                string rest = line.Substring(sep + 1).Trim();
                if (!rest.StartsWith("device")) continue; // "unauthorized", "offline": not usable yet
                string model = "";
                int mi = rest.IndexOf("model:");
                if (mi >= 0) { model = rest.Substring(mi + 6).Trim(); int sp = model.IndexOf(' '); if (sp > 0) model = model.Substring(0, sp); }
                list.Add(new AndroidDevice { Serial = serial, Model = model });
            }
            return list;
        }

        // quality: sharp | balanced | fast  (120 Hz on the two higher steps)
        public static bool Start(AndroidDevice device, string quality, out string error)
        {
            return Start(device, quality, true, false, out error);
        }

        public static bool Start(AndroidDevice device, string quality, bool stayAwake, bool alwaysOnTop, out string error)
        {
            error = null;
            if (!Available) { error = Zh.F("Android engine not bundled ({0})", Dir); return false; }
            Stop();
            try
            {
                string rate = quality == "fast" ? "4M" : (quality == "sharp" ? "16M" : "8M");
                string fps = quality == "fast" ? "30" : "120";
                string size = quality == "fast" ? "1280" : "1920";
                string target = device == null ? "" : "-s " + device.Serial + " ";
                string args = target +
                              "--video-bit-rate=" + rate + " --max-fps=" + fps + " --max-size=" + size +
                              (stayAwake ? " --stay-awake" : "") +
                              (alwaysOnTop ? " --always-on-top" : "") +
                              " --window-title=\"" + Zh.T("Android mirror") + "\"";
                var psi = new ProcessStartInfo(Scrcpy, args);
                psi.WorkingDirectory = Dir;
                // scrcpy 5.x dropped the --adb command-line option; it reads the ADB environment
                // variable instead. Setting it keeps the bundled adb authoritative.
                psi.EnvironmentVariables["ADB"] = Adb;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                var p = new Process();
                p.StartInfo = psi;
                p.OutputDataReceived += (s, e) => { if (e.Data != null) Program.Log("SCRCPY " + e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) Program.Log("SCRCPY " + e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                proc = p;
                if (device == null)
                {
                    // scrcpy can auto-select the only attached device. If it exits immediately,
                    // no usable device was actually available.
                    if (p.WaitForExit(1400))
                    {
                        proc = null;
                        try { p.Dispose(); } catch { }
                        error = Zh.T("No Android phone connected");
                        return false;
                    }
                }
                Program.Log("ANDROID scrcpy started " + (device == null ? "auto" : device.Serial) + " " + rate + "/" + fps);
                return true;
            }
            catch (Exception ex) { error = ex.Message; Program.Log("ANDROID start: " + ex); return false; }
        }

        // Fallback used when adb's device list is empty: let scrcpy auto-select a single device.
        public static bool StartAuto(string quality, bool stayAwake, bool alwaysOnTop, out string error)
        {
            return Start(null, quality, stayAwake, alwaysOnTop, out error);
        }

        public static void Stop()
        {
            Process p = proc;
            proc = null;
            if (p == null) return;
            try { if (!p.HasExited) p.Kill(); } catch { }
            try { p.Dispose(); } catch { }
        }

        // ---- wireless debugging (Android 11+ / HarmonyOS with ADB) ----

        static string Address(string raw, int fallbackPort)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim().Replace(" ", "");
            int colon = s.LastIndexOf(':');
            if (colon > 0 && colon < s.Length - 1)
            {
                int port;
                if (int.TryParse(s.Substring(colon + 1), out port) && port > 0 && port < 65536) return s;
                return null;
            }
            return s + ":" + fallbackPort;
        }

        public static bool WirelessConnect(string ipPort, out string message)
        {
            message = "";
            if (!Available) { message = Zh.T("Android engine not bundled"); return false; }
            string address = Address(ipPort, 5555);
            if (address == null) { message = "请按 IP:端口 填写，例如 192.168.1.5:38421"; return false; }
            string output = Run(Adb, "connect " + address, 9000).Trim();
            message = string.IsNullOrEmpty(output) ? "adb connect 无输出" : output;
            return output.IndexOf("connected to", StringComparison.OrdinalIgnoreCase) >= 0
                || output.IndexOf("already connected", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool WirelessPair(string ipPort, string code, out string message)
        {
            message = "";
            if (!Available) { message = Zh.T("Android engine not bundled"); return false; }
            string address = Address(ipPort, 0);
            if (address == null || address.EndsWith(":0")) { message = "请填写手机上显示的配对 IP:端口"; return false; }
            code = (code ?? "").Trim();
            if (code.Length < 4) { message = "请填写手机上的 6 位配对码"; return false; }
            string output = Run(Adb, "pair " + address + " " + code, 12000).Trim();
            message = string.IsNullOrEmpty(output) ? "adb pair 无输出" : output;
            return output.IndexOf("Successfully paired", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Turns the currently attached USB phone into a wireless one: read its Wi-Fi address, switch adb to
        // tcpip, then connect to that address so the cable can be unplugged.
        public static bool UsbToWireless(out string message)
        {
            message = "";
            if (!Available) { message = Zh.T("Android engine not bundled"); return false; }
            string route = Run(Adb, "shell ip route", 6000);
            string ip = null;
            foreach (string raw in route.Split('\n'))
            {
                int at = raw.IndexOf("src ", StringComparison.OrdinalIgnoreCase);
                if (at < 0) continue;
                string rest = raw.Substring(at + 4).Trim();
                int sp = rest.IndexOf(' ');
                ip = (sp > 0 ? rest.Substring(0, sp) : rest).Trim();
                if (ip.Length > 0) break;
            }
            if (string.IsNullOrEmpty(ip)) { message = "读取不到手机 IP：请确认手机和电脑在同一 Wi-Fi"; return false; }
            string tcp = Run(Adb, "tcpip 5555", 8000).Trim();
            if (tcp.IndexOf("restarting", StringComparison.OrdinalIgnoreCase) < 0 && tcp.IndexOf("5555", StringComparison.OrdinalIgnoreCase) < 0)
            {
                message = string.IsNullOrEmpty(tcp) ? "adb tcpip 5555 无输出" : tcp;
                return false;
            }
            System.Threading.Thread.Sleep(1800);
            string output = Run(Adb, "connect " + ip + ":5555", 9000).Trim();
            message = string.IsNullOrEmpty(output) ? ("adb connect " + ip + ":5555 无输出") : output;
            return output.IndexOf("connected to", StringComparison.OrdinalIgnoreCase) >= 0
                || output.IndexOf("already connected", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
