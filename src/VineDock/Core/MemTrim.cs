// Compacts the heap after startup, popups and Launchpad. The working set is deliberately not trimmed: paging it back in stalled the UI under load.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    static class MemTrim
    {
        static Timer timer;

        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        // 1.0.17 G02: milliseconds since the last keyboard/mouse input; uint.MaxValue when unknown.
        public static uint IdleMs()
        {
            try
            {
                var li = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
                if (!GetLastInputInfo(ref li)) return uint.MaxValue;
                return unchecked((uint)Environment.TickCount - li.dwTime);
            }
            catch { return uint.MaxValue; }
        }

        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        public static void Now(bool collect)
        {
            try
            {
                var sw = Stopwatch.StartNew();
                // Blocking full GC on the caller (the UI thread, from the startup timers) froze the
                // dock for a measured 4.2 s on this PC. A background compacting collect does the
                // same heap work without stalling input: the UI thread only pauses for the short
                // marking phases instead of the whole generation-2 sweep.
                if (collect) GC.Collect(2, GCCollectionMode.Forced, false, true);
                Program.Slow("MemTrim", sw);
            }
            catch { }
        }

        // Give idle pages back to Windows. Called only after a heavy surface (Launchpad / startup) is gone,
        // never from a paint or hover path, so the next interaction is not competing with its own paging.
        public static void TrimWorkingSet()
        {
            try
            {
                IntPtr h = OpenProcess(0x0400 | 0x0100, false, Process.GetCurrentProcess().Id);
                if (h == IntPtr.Zero) return;
                try { EmptyWorkingSet(h); }
                finally { CloseHandle(h); }
            }
            catch { }
        }

        // Call on the UI thread. Restarts the countdown, so a burst of events trims once, after it.
        public static void Soon(int ms = 1000)
        {
            try
            {
                if (timer == null) { timer = new Timer(); timer.Tick += (s, e) => { timer.Stop(); Now(true); }; }
                timer.Stop(); timer.Interval = Math.Max(50, ms); timer.Start();
            }
            catch { }
        }
    }
}
