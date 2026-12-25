// Self-healing for app windows that keep a black or white client area.
//
// Chromium/CEF and Qt Quick apps (Douyin, WeChat 4, UU Remote, Electron apps) occasionally stop repainting their
// surface after a restore, a resize or a capture: the window stays black or white until it is resized by hand.
// This watches the front window, spots a client area that went from "has content" to a flat black or white surface,
// and requests a redraw at the existing size. A late repair must never overwrite the user's new window bounds.
//
// It runs on its own thread and samples with ONE StretchBlt into a 48x32 buffer: GetPixel per point on the screen DC
// costs ~7 ms each, and doing that on the dock's UI thread stalls the global mouse hook (the cursor stutters).

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VineDock
{
    static class WindowHealth
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Win32.RECT r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

        const int DWMWA_CLOAKED = 14;
        static readonly uint self = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        sealed class History
        {
            public long Owner, Seen;
            public bool Content;
            public int Attempts, Last;
        }
        static long serial;
        static readonly Dictionary<IntPtr, History> history = new Dictionary<IntPtr, History>();

        // Only the monitoring thread touches history. Bound it even when every window is healthy.
        static History Observe(IntPtr h, long owner)
        {
            History state;
            if (!history.TryGetValue(h, out state) || state.Owner != owner)
            {
                if (state == null && history.Count >= 64)
                {
                    long oldest = long.MaxValue;
                    IntPtr victim = IntPtr.Zero;
                    foreach (var p in history)
                        if (p.Value.Seen < oldest) { oldest = p.Value.Seen; victim = p.Key; }
                    history.Remove(victim);
                }
                history[h] = state = new History { Owner = owner };
            }
            state.Seen = ++serial;
            return state;
        }

        static bool MayRepair(IntPtr h, long owner)
        {
            return !parked && owner != 0 && h == GetForegroundWindow() && MinimizedDock.Owner(h) == owner &&
                !IsIconic(h) && IsWindowVisible(h) && !MinimizedDock.Protected(h) && !GameMode.SkipWindowRepair(h);
        }
        static Thread worker;

        public static void Start()
        {
            if (worker != null) return;
            worker = new Thread(Loop) { IsBackground = true, Name = "winhealth", Priority = ThreadPriority.BelowNormal };
            worker.Start();
        }

        static volatile bool parked; // a game owns the screen: nothing to sample
        internal static void SetParked(bool value) { parked = value; }

        static void Loop()
        {
            while (true)
            {
                try { Thread.Sleep(parked ? 10000 : 3000); if (!parked) Check(); } // a worker's own pace: the UI thread never waits for a screen read
                catch { }
            }
        }

        // Samples the middle of a window's client area. Returns false when it cannot tell (small dialog, cloaked,
        // sampling failure); flat=true means the client area is one solid white or black surface.
        internal static bool Sample(IntPtr h, out bool flat, out bool black)
        {
            flat = false; black = false;
            if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) return false;
            int cloaked;
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) return false;

            Win32.RECT cr;
            if (!GetClientRect(h, out cr)) return false;
            int cw = cr.Right - cr.Left, ch = cr.Bottom - cr.Top;
            if (cw < 360 || ch < 240) return false; // dialogs and popups: leave them alone

            var origin = new POINT();
            if (!ClientToScreen(h, ref origin)) return false;
            int l = origin.X + cw * 15 / 100, t = origin.Y + ch * 12 / 100;
            int w = cw * 70 / 100, ht = ch * 76 / 100;

            bool blank;
            if (!ScreenGrab.FlatSample(l, t, w, ht, out blank, out black)) return false;
            flat = blank;
            return true;
        }

        static void Check()
        {
            IntPtr h = GetForegroundWindow();
            if (parked || h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) return;
            long owner = MinimizedDock.Owner(h);
            if ((uint)(owner >> 32) == self || !MayRepair(h, owner)) return;

            bool flat, black;
            if (!Sample(h, out flat, out black)) return;
            History state = Observe(h, owner);
            if (!flat) { state.Content = true; state.Attempts = 0; return; }
            if (!state.Content && !WinUtil.RepaintNeeded(h)) return;
            int now = Environment.TickCount;
            if (state.Attempts >= 4 || (state.Last != 0 && unchecked((uint)(now - state.Last)) < 8000)) return;
            if (!MayRepair(h, owner)) return;
            state.Attempts++;
            state.Last = now;
            state.Content = false;
            Program.Log("WH repaint h=" + h + " " + (black ? "black" : "white"));
            WinUtil.NudgeRepaint(h);
        }

        // After a restore, give the app time to rebuild its swap chain. Stop if the user switches away.
        internal static void RepairActivated(IntPtr h)
        {
            if (parked||h == IntPtr.Zero) return;
            long owner = MinimizedDock.Owner(h);
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Thread.Sleep(i == 0 ? 650 : 900);
                        if (parked || h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) return;
                        if (!MayRepair(h, owner) || !WinUtil.RepaintNeeded(h)) return;
                        bool flat, black;
                        if (!Sample(h, out flat, out black) || !flat) return;
                        Program.Log("WH activate repair h=" + h + " " + (black ? "black" : "white") + " try=" + i);
                        if (!MayRepair(h, owner)) return;
                        WinUtil.NudgeRepaint(h);
                    }
                }
                catch { }
            });
        }
    }
}
