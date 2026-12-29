// Control Center helpers: brightness (WMI, laptop panels) and dark mode (registry + broadcast).
// Wi-Fi and Bluetooth radios live in DeviceFeed (Devices.cs).

using System;
using System.Collections.Generic;
using System.Management;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VineDock
{
    // Laptop panels answer WMI, but the display this PC is actually using may be an external monitor that only
    // exposes brightness through DDC/CI. Try the primary physical monitor first, then fall back to WMI.
    static class MonitorBrightness
    {
        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        }

        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr h, out uint count);
        [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr h, uint count, [Out] PHYSICAL_MONITOR[] monitors);
        [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint current, out uint max);
        [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint value);
        [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitor(IntPtr h);

        static PHYSICAL_MONITOR[] Open(out IntPtr monitor)
        {
            monitor = IntPtr.Zero;
            try
            {
                Screen screen = Screen.PrimaryScreen;
                Rectangle b = screen == null ? new Rectangle(0, 0, 1, 1) : screen.Bounds;
                monitor = MonitorFromPoint(new POINT { X = b.Left + 1, Y = b.Top + 1 }, 1); // MONITOR_DEFAULTTOPRIMARY
                uint count;
                if (monitor == IntPtr.Zero || !GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out count) || count == 0) return null;
                var list = new PHYSICAL_MONITOR[count];
                if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, list)) return null;
                return list;
            }
            catch { return null; }
        }

        static void Close(PHYSICAL_MONITOR[] list)
        {
            if (list == null) return;
            foreach (PHYSICAL_MONITOR p in list) try { if (p.hPhysicalMonitor != IntPtr.Zero) DestroyPhysicalMonitor(p.hPhysicalMonitor); } catch { }
        }

        public static bool TryGet(out int percent)
        {
            percent = -1;
            IntPtr monitor;
            PHYSICAL_MONITOR[] list = Open(out monitor);
            if (list == null) return false;
            try
            {
                foreach (PHYSICAL_MONITOR p in list)
                {
                    uint min, current, max;
                    if (!GetMonitorBrightness(p.hPhysicalMonitor, out min, out current, out max) || max <= min) continue;
                    percent = (int)Math.Round((current - min) * 100.0 / (max - min));
                    return percent >= 0;
                }
            }
            catch { }
            finally { Close(list); }
            return false;
        }

        public static bool TrySet(int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));
            IntPtr monitor;
            PHYSICAL_MONITOR[] list = Open(out monitor);
            if (list == null) return false;
            try
            {
                foreach (PHYSICAL_MONITOR p in list)
                {
                    uint min, current, max;
                    if (!GetMonitorBrightness(p.hPhysicalMonitor, out min, out current, out max) || max <= min) continue;
                    uint value = min + (uint)Math.Round((max - min) * percent / 100.0);
                    if (SetMonitorBrightness(p.hPhysicalMonitor, value)) return true;
                }
            }
            catch { }
            finally { Close(list); }
            return false;
        }
    }

    // Night Light uses the display gamma ramp. It applies to every monitor in one call, is restored exactly by
    // writing the identity ramp, and does not depend on the undocumented Windows Night Light blob.
    static class WarmDisplay
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateDC(string driver, string device, string port, IntPtr initData);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr hdc, ushort[] ramp);

        static readonly object gate = new object();
        static bool applied;
        static int appliedPercent = -1;

        public static bool IsApplied { get { lock (gate) return applied; } }

        static ushort[] Ramp(int percent)
        {
            double k = Math.Max(0, Math.Min(100, percent)) / 100.0;
            double green = 1.0 - 0.18 * k;
            double blue = 1.0 - 0.35 * k;
            var ramp = new ushort[768];
            for (int i = 0; i < 256; i++)
            {
                int v = i * 257;
                ramp[i] = (ushort)v;
                ramp[256 + i] = (ushort)Math.Min(65535, Math.Round(v * green));
                ramp[512 + i] = (ushort)Math.Min(65535, Math.Round(v * blue));
            }
            return ramp;
        }

        static bool ApplyRamp(ushort[] ramp)
        {
            bool any = false;
            var devices = new List<string>();
            try
            {
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr dc, ref RECT r, IntPtr d) =>
                {
                    var info = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
                    if (GetMonitorInfo(h, ref info) && !string.IsNullOrEmpty(info.szDevice) && !devices.Contains(info.szDevice))
                        devices.Add(info.szDevice);
                    return true;
                }, IntPtr.Zero);
            }
            catch { }

            foreach (string device in devices)
            {
                IntPtr dc = IntPtr.Zero;
                try
                {
                    dc = CreateDC("DISPLAY", device, null, IntPtr.Zero);
                    if (dc != IntPtr.Zero) any |= SetDeviceGammaRamp(dc, ramp);
                }
                catch { }
                finally { if (dc != IntPtr.Zero) DeleteDC(dc); }
            }

            if (!any)
            {
                IntPtr dc = GetDC(IntPtr.Zero);
                try { if (dc != IntPtr.Zero) any = SetDeviceGammaRamp(dc, ramp); }
                finally { if (dc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, dc); }
            }
            return any;
        }

        public static void Apply(int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));
            lock (gate)
            {
                if (percent == 0) { RestoreLocked(); return; }
                bool ok = ApplyRamp(Ramp(percent));
                applied = ok;
                appliedPercent = percent;
                Log("warm " + percent + "% effect=" + ok);
            }
        }

        public static void Restore()
        {
            lock (gate) RestoreLocked();
        }

        static void RestoreLocked()
        {
            bool ok = ApplyRamp(Ramp(0));
            applied = false;
            appliedPercent = 0;
            Log("warm off effect=" + ok);
        }

        static void Log(string message)
        {
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "nightlight.log"), DateTime.Now.ToString("HH:mm:ss ") + message + "\r\n"); } catch { }
        }
    }

    static class Brightness
    {
        static readonly object gate = new object();
        static int wanted = -1;
        static bool running;

        public static event Action<int> Changed;

        // Current panel brightness 0..100, or -1 when Windows exposes no adjustable display.
        // DDC/CI covers external monitors; WMI is kept for laptop panels where DDC often is not exposed.
        public static int Get()
        {
            if (DisplayTint.Brightness >= 0) return DisplayTint.Brightness;
            int ddc;
            if (MonitorBrightness.TryGet(out ddc) && ddc > 0) return ddc;
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                foreach (ManagementObject o in s.Get())
                {
                    int wmi = Convert.ToInt32(o["CurrentBrightness"]);
                    if (wmi > 0) return wmi;
                }
            }
            catch { }
            // A failed DDC read sometimes reports 0 while the panel is clearly lit. Keep the software
            // dimmer usable instead of pinning the control centre at 0% and making the slider look dead.
            return 70;
        }

        static void Set(int percent)
        {
            if (MonitorBrightness.TrySet(percent)) return;
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                foreach (ManagementObject o in s.Get())
                    o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)percent });
            }
            catch { }
        }

        // Drags arrive faster than WMI answers, so only the newest value is kept and sent.
        public static void SetLatest(int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));
            DisplayTint.SetBrightness(percent);
            Action<int> changed = Changed;
            if (changed != null) { try { changed(percent); } catch { } }
            lock (gate)
            {
                wanted = percent;
                if (running) return;
                running = true;
            }
            Task.Run(() =>
            {
                while (true)
                {
                    int v;
                    lock (gate)
                    {
                        v = wanted;
                        wanted = -1;
                        if (v < 0) { running = false; return; }
                    }
                    Set(v);
                }
            });
        }
    }

    // Night Light has no public API. Windows keeps its switch in an undocumented registry value: a 43-byte blob with
    // byte 18 = 0x15 when on, a 41-byte blob with byte 18 = 0x13 when off. Writing the blob flips the switch, but a
    // Windows update could change that format; IsOn() then returns null and the tile falls back to opening Settings.
    static class NightLight
    {
        const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";

        static byte[] Read()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
                    return k == null ? null : k.GetValue("Data") as byte[];
            }
            catch { return null; }
        }

        const string LocalOnKey = "nightlight-on";
        const string LocalStrengthKey = "nightlight-strength";

        static bool LocalOn()
        {
            string v = SetCfg.Get(LocalOnKey);
            return v != null && (v == "on" || v == "true" || v == "1");
        }

        public static bool? IsOn()
        {
            // VineDock's own switch drives the gamma filter; it must not depend on the undocumented Windows blob,
            // which is what made the old tile look alive while the screen never changed.
            string local = SetCfg.Get(LocalOnKey);
            if (local != null)
            {
                bool on = LocalOn();
                if (on)
                {
                    int pct = Strength();
                    if (pct < 0) pct = 50;
                    WarmDisplay.Apply(pct);
                }
                else if (WarmDisplay.IsApplied) WarmDisplay.Restore();
                return on;
            }

            byte[] d = Read();
            if (d == null || d.Length < 41) return null;
            if (d[18] == 0x15 && d.Length >= 43) return true;
            if (d[18] == 0x13) return false;
            return null;
        }

        // Strength lives in the settings blob as a varint-like colour temperature after the 0xCF 0x28 marker:
        // kelvin = (b0 - 0x80) / 2 + b1 * 64. Returns 0..100 (6500 K = 0, 1200 K = 100) or -1 when the blob isn't recognised.
        const string CurrentKey = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\";
        // Fallback for display only: the Strength slider writes the default copy; the per-device copy can lag behind.
        static readonly string[] SettingsPaths =
        {
            CurrentKey + @"default$windows.data.bluelightreduction.settings\windows.data.bluelightreduction.settings",
            CurrentKey + @"{31b4860e-ad92-48c8-929d-2808e44c7525}$windows.data.bluelightreduction.settingsperdevice\windows.data.bluelightreduction.settingsperdevice"
        };

        static int TempIndex(byte[] d)
        {
            if (d == null) return -1;
            for (int i = 0; i + 3 < d.Length; i++)
                if (d[i] == 0xCF && d[i + 1] == 0x28 && (d[i + 2] & 0x80) != 0 && d[i + 3] < 0x80) return i + 2;
            return -1;
        }

        public static int Strength()
        {
            string local = SetCfg.Get(LocalStrengthKey);
            int saved;
            if (local != null && int.TryParse(local, out saved))
                return Math.Max(0, Math.Min(100, saved));
            return lastSet >= 0 ? lastSet : StrengthFromRegistry();
        }

        // Nothing to read while a read is already running, once Windows has been read, or when the user
        // has their own saved value (that one wins). Before this, sRunning was never set, so NeedsRead
        // stayed true and every panel open queued another registry read.
        public static bool NeedsRead
        {
            get
            {
                if (SetCfg.Get(LocalStrengthKey) != null) return false;
                if (lastSet >= 0) return false;
                lock (sGate) return !sRunning;
            }
        }

        public static void ReadActual()
        {
            if (SetCfg.Get(LocalStrengthKey) != null) return; // local value already known
            lock (sGate)
            {
                if (sRunning) return;
                sRunning = true;
            }
            try
            {
                lock (hGate)
                {
                    try
                    {
                        int v = SettingHandler.Get();
                        lock (sGate) lastSet = v;
                    }
                    catch (Exception e) { Log("read: " + e.Message); SettingHandler.Reset(); }
                }
            }
            finally
            {
                lock (sGate) sRunning = false;
            }
        }

        static int StrengthFromRegistry()
        {
            try
            {
                byte[] d;
                d = null;
                int i = -1;
                foreach (string path in SettingsPaths)
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(path)) d = k == null ? null : k.GetValue("Data") as byte[];
                    i = TempIndex(d);
                    if (i >= 0) break;
                }
                if (i < 0) return -1;
                int kelvin = (d[i] - 0x80) / 2 + d[i + 1] * 64;
                kelvin = Math.Max(1200, Math.Min(6500, kelvin));
                return (int)Math.Round((6500 - kelvin) * 100.0 / 5300);
            }
            catch { return -1; }
        }

        static readonly object sGate = new object();
        static readonly object hGate = new object();
        static bool sRunning;
        static int lastSet = -1;

        static int lastSaveTick;

        // Drags are collapsed to the newest value. The visible effect is the gamma tint, so apply it immediately;
        // dock.txt is written at most about once a second to avoid hammering the disk while dragging.
        public static void SetStrengthLatest(int pct)
        {
            pct = Math.Max(0, Math.Min(100, pct));
            lock (sGate) lastSet = pct;
            if (unchecked(Environment.TickCount - lastSaveTick) > 800)
            {
                lastSaveTick = Environment.TickCount;
                SetCfg.Set(LocalStrengthKey, pct.ToString(), false);
            }
            if (LocalOn()) WarmDisplay.Apply(pct);
        }

        static void Log(string m)
        {
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "nightlight.log"), DateTime.Now.ToString("HH:mm:ss ") + m + "\r\n"); } catch { }
        }

        public static bool Set(bool on)
        {
            // Keep the state in VineDock's own config. The old Windows blob write often reverted, which made the
            // switch look broken; the gamma tint below is the part that actually changes what the user sees.
            SetCfg.SetBool(LocalOnKey, on);
            SetCfg.Set(LocalStrengthKey, (Strength() < 0 ? 50 : Strength()).ToString(), false);
            if (on) WarmDisplay.Apply(Strength());
            else WarmDisplay.Restore();
            Log("toggle " + (on ? "on" : "off"));
            return true;
        }

        // Applied once at startup so a saved warm filter survives a VineDock restart.
        public static void ApplySaved()
        {
            string local = SetCfg.Get(LocalOnKey);
            if (local == null) return;
            if (LocalOn())
            {
                int pct = Strength();
                if (pct < 0) pct = 50;
                WarmDisplay.Apply(pct);
            }
            else WarmDisplay.Restore();
        }

        // Restore the untouched gamma ramp when VineDock quits; also persist the last slider value.
        public static void Restore()
        {
            if (lastSet >= 0) SetCfg.Set(LocalStrengthKey, lastSet.ToString(), false);
            WarmDisplay.Restore();
        }
    }

    // Do Not Disturb: Windows 11 stores it as NOC_GLOBAL_SETTING_TOASTS_ENABLED (0 = notification banners off).
    static class DoNotDisturb
    {
        const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
        const string Name = "NOC_GLOBAL_SETTING_TOASTS_ENABLED";

        public static bool IsOn()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    object v = k == null ? null : k.GetValue(Name);
                    return v is int && (int)v == 0;
                }
            }
            catch { return false; }
        }

        public static void Set(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
                    k.SetValue(Name, on ? 0 : 1, RegistryValueKind.DWord);
            }
            catch { }
        }
    }

    static class DarkMode
    {
        const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        public static bool IsOn()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 0;
                }
            }
            catch { return false; }
        }

        // Writes the app and system theme values, then tells running apps the colour set changed.
        public static void Set(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    k.SetValue("AppsUseLightTheme", on ? 0 : 1, RegistryValueKind.DWord);
                    k.SetValue("SystemUsesLightTheme", on ? 0 : 1, RegistryValueKind.DWord);
                }
                // Go through Refresh instead of assigning Light: Refresh is what raises Theme.Changed, and that
                // is what repaints the dock, the shelf, the panels and the widgets. Assigning the field left
                // everything except this window on the old palette.
                Theme.Refresh();
                UIntPtr ignored;
                SendMessageTimeout((IntPtr)0xffff, 0x001A, UIntPtr.Zero, "ImmersiveColorSet", 0x0002, 1000, out ignored);

                // Reload the dock and Mission Control icons so any icons\dark\ variants swap in (or back out).
                Form dock = DockForm.Instance;
                if (dock != null && dock.IsHandleCreated)
                    dock.BeginInvoke(new Action(() => { IconPack.Reset(); MissionControl.IconsChanged(); DockForm.Instance.RefreshIcons(); }));
            }
            catch { }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, UIntPtr wParam, string lParam, uint flags, uint timeout, out UIntPtr result);
    }
}
