// Cheap system readings for the top bar and island, plus the background feed for notifications and media.

using System;
using System.Collections.Generic;
using System.Linq;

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

        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEM_BATTERY_STATE
        {
            public byte AcOnLine, BatteryPresent, Charging, Discharging;
            public byte Spare1, Spare2, Spare3, Spare4;
            public uint MaxCapacity, RemainingCapacity, Rate, EstimatedTime, DefaultAlert1, DefaultAlert2;
        }

        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
        [DllImport("powrprof.dll")] static extern int CallNtPowerInformation(int level, IntPtr inBuf, int inSize, IntPtr outBuf, int outSize);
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

    // Polls notifications and media on a worker thread and raises events on the UI thread.
    static class Feed
    {
        public static List<NotificationInfo> History = new List<NotificationInfo>();
        public static MediaInfo Media;
        public static int Unread;
        public static event Action<NotificationInfo> Arrived;
        public static event Action Changed;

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

        public static void ClearAll()
        {
            NotificationFeed.DismissAll(); // before the poll can re-read Windows' database and bring them back
            History = new List<NotificationInfo>();
            Unread = 0;
            ThreadPool.QueueUserWorkItem(_ => NotificationFeed.ClearAll());
            if (Changed != null) Changed();
        }

        // Dismisses one notification (swipe). Windows' own copy is left alone: its ids differ from the listener's.
        public static void Remove(NotificationInfo n)
        {
            NotificationFeed.Dismiss(n.Id);
            var next = new List<NotificationInfo>(History);
            next.RemoveAll(x => x.Id == n.Id);
            History = next;
            if (Changed != null) Changed();
        }

        internal static bool SwallowArrivals(bool silent,bool afterGame)
        {
            return silent && afterGame;
        }

        static void Loop()
        {
            int mediaSkip = 0;
            bool afterGame = false;
            while (true)
            {
                if(GameMode.On){GameMode.DesktopReady.WaitOne();mediaSkip=0;afterGame=GameMode.Silent;}
                List<NotificationInfo> added;
                List<NotificationInfo> all = NotificationFeed.Poll(out added);
                bool swallow = SwallowArrivals(GameMode.Silent, afterGame);
                afterGame = false;
                // Nothing playing means nothing to advance: poll the media stack every third beat
                // (~2.1 s) instead of every beat, and go back to 700 ms the moment audio appears.
                MediaInfo media;
                if (mediaSkip > 0) { mediaSkip--; media = Media; }
                else
                {
                    media = MediaFeed.Poll();
                    mediaSkip = (Media != null || MediaFeed.AudioActive) ? 0 : 2;
                }

                // Only wake the UI thread when something actually changed.
                bool changed = added.Count > 0
                    || all.Count != History.Count
                    || (all.Count > 0 && History.Count > 0 && all[0].Id != History[0].Id)
                    || (media == null) != (Media == null)
                    || (media != null && Media != null && (media.Title != Media.Title || media.Artist != Media.Artist || media.Playing != Media.Playing
                        || Math.Abs(media.Position - Media.Position) > 0.25 || Math.Abs(media.Duration - Media.Duration) > 0.5));

                if (ui != null && changed)
                {
                    if (swallow && added.Count > 0) Program.Log("GAME silent: held " + added.Count + " notification arrival(s)");
                    ui.Post(_ =>
                    {
                        History = all.Where(x => !NotificationFeed.IsDismissed(x)).ToList(); // a poll in flight may predate a dismissal
                        Media = media;
                        foreach (NotificationInfo n in added)
                        {
                            // Complete silence during game/focus: keep rows in the notification center,
                            // but do not raise unread dots or toast callbacks when the mode ends.
                            if (swallow) continue;
                            Unread++;
                            if (Arrived != null) Arrived(n);
                        }
                        if (Changed != null) Changed();
                    }, null);
                }
                Thread.Sleep(700); // each poll only compares file timestamps unless something changed
            }
        }
    }
}
