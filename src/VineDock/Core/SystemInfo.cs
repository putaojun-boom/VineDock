// System readings for the top bar and island, and the background notification feed.

using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace VineDock
{
    enum NetKind { None, Wifi, Ethernet }

    static class SystemInfo
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
            public int BatteryLifeTime, BatteryFullLifeTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
        [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr hProcess);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

        public static bool HasBattery;
        public static int BatteryPercent;
        public static bool OnAc;
        public static bool Charging;
        public static int BatterySecondsLeft = -1; // -1 when Windows can't estimate it
        public static int Cpu;
        public static int Ram;
        public static NetKind Net { get { return DesktopMeter.Current.Connection; } }
        public static int DiskPct { get { return DesktopMeter.Current.Used; } }
        static long lastIdle, lastKernel, lastUser;

        // Battery, CPU and memory: a few cheap kernel calls.
        public static void UpdateFast()
        {
            SYSTEM_POWER_STATUS p;
            if (GetSystemPowerStatus(out p))
            {
                HasBattery = (p.BatteryFlag & 128) == 0 && p.BatteryLifePercent <= 100;
                BatteryPercent = p.BatteryLifePercent <= 100 ? p.BatteryLifePercent : 0;
                OnAc = p.ACLineStatus == 1;
                Charging = (p.BatteryFlag & 8) != 0;
                BatterySecondsLeft = p.BatteryLifeTime;
            }

            long idle, kernel, user;
            if (GetSystemTimes(out idle, out kernel, out user))
            {
                long dIdle = idle - lastIdle, dKernel = kernel - lastKernel, dUser = user - lastUser;
                long total = dKernel + dUser; // kernel time already includes idle time
                if (lastKernel != 0 && total > 0) Cpu = (int)Math.Max(0, Math.Min(100, 100 - dIdle * 100 / total));
                lastIdle = idle; lastKernel = kernel; lastUser = user;
            }

            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            if (GlobalMemoryStatusEx(ref mem)) Ram = (int)mem.dwMemoryLoad;
        }

        public static void UpdateExtra(bool disk, bool net)
        {
            DesktopMeter.Request((disk ? DesktopMeter.Disk : 0) | (net ? DesktopMeter.Rates : 0));
        }
        // One-click memory trim: ask every process we can open to release its working set. The pages go to
        // Windows' standby list, so available memory usually jumps without touching any user data.
        public static int CleanMemoryMb()
        {
            long before = AvailableMb();
            try
            {
                foreach (uint pid in Proc.Pids())
                {
                    if (pid <= 4) continue;
                    IntPtr h = OpenProcess(0x0400 | 0x0100, false, (int)pid); // QUERY_INFORMATION | SET_QUOTA
                    if (h == IntPtr.Zero) continue;
                    try { EmptyWorkingSet(h); }
                    finally { CloseHandle(h); }
                }
            }
            catch { }
            long after = AvailableMb();
            return (int)Math.Max(0, after - before);
        }

        static long AvailableMb()
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            if (GlobalMemoryStatusEx(ref m)) return (long)(m.ullAvailPhys / 1048576UL);
            return 0;
        }

        public static string Speed(long bps)
        {
            return VineWidget.Metrics.FormatRate(bps).Replace(" ", "");
        }

        public static void UpdateNet()
        {
            DesktopMeter.Request(DesktopMeter.Link);
        }
    }

    // The notification worker never waits for audio devices or a media session.
    static class Feed
    {
        public static int Unread;
        public static event Action<NotificationInfo> Arrived;

        static SynchronizationContext ui;

        public static void Start()
        {
            ui = SynchronizationContext.Current;
            ThreadPool.QueueUserWorkItem(_ => { AppDirectory.Build(); MissionControl.Preload();
                DockForm d = DockForm.Instance; // icons built before the app list existed (Store apps) are rebuilt now
                try { if (d != null && d.IsHandleCreated) d.BeginInvoke((Action)d.RefreshIcons); } catch { } }); // friendly app names for notifications and search
            var thread = new Thread(Loop) { IsBackground = true, Name = "VineDock feed" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        internal static bool SwallowArrivals(bool silent,bool afterGame)
        {
            return silent && afterGame;
        }

        static void Loop()
        {
            bool afterGame = false;
            while (true)
            {
                if (GameMode.On)
                {
                    GameMode.DesktopReady.WaitOne();
                    afterGame = GameMode.Silent;
                }
                var added = NotificationFeed.Poll();
                bool swallow = SwallowArrivals(GameMode.Silent, afterGame);
                afterGame = false;
                if (added != null && added.Count > 0 && ui != null)
                {
                    if (swallow) Program.Log("GAME silent: held " + added.Count + " notification arrival(s)");
                    else ui.Post(_ =>
                    {
                        if (GameMode.On && GameMode.Silent) return;
                        foreach (NotificationInfo n in added)
                        {
                            Unread++;
                            if (Arrived != null) Arrived(n);
                        }
                    }, null);
                }
                Thread.Sleep(700); // each poll only compares file timestamps unless something changed
            }
        }
    }
}
