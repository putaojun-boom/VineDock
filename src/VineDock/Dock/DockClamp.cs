// Keeps app windows above the dock's reserved strip. The appbar reservation already moves the work area, but some
// apps ignore it (custom frames, restored-to-full-screen sizes, windows opened before the reservation). Every ~350 ms
// a monitor-sized framed window on the dock's display that reaches below the strip is shortened to end at it.
// Maximized windows are left alone: SetWindowPos cannot resize them (only their restored rect changes) yet they still
// get WM_SIZE, which leaves Chromium/CEF apps with black or white content. Elevated windows can't be resized from here.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VineDock
{
    static class DockClamp
    {
        // Publish monitor and edge together to the WinEvent/repair thread. Screen
        // coordinates can be zero or negative on monitors above the primary.
        internal sealed class Edge
        {
            internal readonly Rectangle Screen;
            internal readonly int Y;
            internal Edge(Rectangle screen, int y) { Screen=screen; Y=y; }
            internal bool Owns(Win32.RECT r)
            {
                return OnTargetDisplay(Screen,r.Left,r.Top,r.Right,r.Bottom);
            }
        }
        static volatile Edge dock, bar;
        internal static void SetDock(Rectangle screen,int y)
        {
            dock = screen.IsEmpty ? null : new Edge(screen,y);
            scanDue = true;
        }
        internal static void SetBar(Rectangle screen,int y)
        {
            bar = screen.IsEmpty ? null : new Edge(screen,y);
            scanDue = true;
        }
        static readonly List<IntPtr> lower = new List<IntPtr>();

        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Win32.RECT r);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Win32.RECT r, int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);

        static readonly uint self = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        static readonly Dictionary<IntPtr, int> tries = new Dictionary<IntPtr, int>();
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
        static Timer timer;

        // Runs on its own thread with its own message loop: the window scan and the all-process location hook make cross-process
        // calls (DWM, other apps' windows) that block while those processes are busy. On the UI thread that froze hover and clicks.
        static System.Threading.Thread worker;

        static volatile bool parked; // a game owns the screen: nothing may be moved or measured
        static volatile bool scanDue=true;
        static int lastScan;
        static IntPtr hook;
        internal static void SetParked(bool value) { parked=value; if(!value)scanDue=true; }
        internal static bool ShouldScan(bool hooked,bool dirty,int now,int prior){
            return !hooked || dirty || unchecked((uint)(now-prior))>=2000u;
        }
        internal static bool OnTargetDisplay(Rectangle screen,int left,int top,int right,int bottom){
            return right>left && bottom>top && screen.Contains(left+(right-left)/2,top+(bottom-top)/2);
        }
        internal static void Start()
        {
            if (worker != null) return;
            worker = new System.Threading.Thread(() =>
            {
                try
                {
                    HookStart();
                    timer = new Timer { Interval = 350 };
                    timer.Tick += delegate { try { Tick(); } catch { } };
                    timer.Start();
                    Application.Run();
                }
                catch { }
            });
            worker.IsBackground = true; worker.Name = "DockClamp"; worker.Start();
        }

        // Mid-drag clamp: a location-change hook fires for every move step, so a window can't be dragged over the top bar at all.
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObj, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc cb, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
        static WinEventProc hookProc;
        static bool clamping;

        static void HookStart()
        {
            if (hookProc != null) return;
            hookProc = OnMove;
            hook=SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, hookProc, 0, 0, 0x0000 | 0x0002); // EVENT_OBJECT_LOCATIONCHANGE, OUTOFCONTEXT | SKIPOWNPROCESS
        }

        static void OnMove(IntPtr hook, uint ev, IntPtr h, int idObj, int idChild, uint thread, uint time)
        {
            if (idObj != 0 || clamping || h == IntPtr.Zero || parked) return;
            if (GameMode.On) return; // the mode was asked for silence: no window is moved while it holds
            // The app that currently owns the whole display is not a window to tidy up: moving it would tear the
            // player out of a game that just took the screen.
            if (Fullscreen.Active || Fullscreen.CoversDisplay(h)) return;
            try
            {
                clamping = true;
                if (GetAncestor(h, 2) != h || !IsWindowVisible(h) || IsIconic(h) || IsZoomed(h)) return;
                int ex = GetWindowLong(h, -20), st = GetWindowLong(h, -16);
                if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return;
                if ((ex & 0x8) != 0) return; // topmost popups/toasts
                if ((st & 0x00C00000) == 0 && (st & 0x00040000) == 0) return;
                Win32.RECT w, vis;
                if (!GetWindowRect(h, out w)) return;
                if (DwmGetWindowAttribute(h, 9, out vis, 16) != 0) vis = w;
                Edge menu = bar, bottom = dock;
                bool onBar = menu != null && menu.Owns(vis);
                if (!onBar && (bottom == null || !bottom.Owns(vis))) return;
                scanDue = true;
                if (!onBar || vis.Top >= menu.Y || vis.Bottom <= menu.Y + 40) return;
                var cls = new StringBuilder(64); GetClassName(h, cls, 64);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return;
                if(menu != bar || GameMode.SkipWindowRepair(h) || IsZoomed(h) || IsIconic(h))return;
                SetWindowPos(h, IntPtr.Zero, w.Left, w.Top + (menu.Y - vis.Top), 0, 0, 0x0001 | 0x0004 | 0x0010 | 0x4000);
            }
            catch { }
            finally { clamping = false; }
        }

        static void Tick()
        {
            if (parked) return; // a game owns the screen: no window may be measured, moved or shrunk
            int now=Environment.TickCount;
            if(!ShouldScan(hook!=IntPtr.Zero,scanDue,now,lastScan))return;
            scanDue=false;lastScan=now;
            Edge bottom = dock, menu = bar;
            if (bottom == null && menu == null) return;
            IntPtr fg = Win32.GetForegroundWindow();
            if (tries.Count != 0)
                foreach (IntPtr old in new List<IntPtr>(tries.Keys))
                    if (!NativeMethods.IsWindow(old)) tries.Remove(old);
            var fix = new List<IntPtr>();
            lower.Clear();
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h) || IsIconic(h) || IsZoomed(h)) return true;
                int ex = GetWindowLong(h, -20), st = GetWindowLong(h, -16);
                if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return true;       // tool window (not app window)
                if ((st & 0x00C00000) == 0 && (st & 0x00040000) == 0) return true; // no caption and no sizing frame: fullscreen/borderless, leave it
                int cloaked; DwmGetWindowAttribute(h, 14, out cloaked, 4);
                if (cloaked != 0) return true;
                if ((ex & 0x8) != 0) return true; // topmost popups/toasts (Drive notifications etc.): never move or resize
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == self) return true;
                var cls = new StringBuilder(64); GetClassName(h, cls, 64);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return true;
                Win32.RECT r;
                if (DwmGetWindowAttribute(h, 9, out r, 16) != 0 && !GetWindowRect(h, out r)) return true; // visible frame
                bool onDock = bottom != null && bottom.Owns(r);
                bool onBar = menu != null && menu.Owns(r);
                if (!onDock && !onBar) return true;
                Rectangle mon = onDock ? bottom.Screen : menu.Screen;
                Win32.RECT wr; GetWindowRect(h, out wr); // outer rect includes the invisible resize border
                bool tall = wr.Top <= mon.Top + 2 && wr.Bottom >= mon.Bottom - 2;
                // The window the user is actually using while it fills the screen keeps every pixel: a game or a
                // video in borderless-windowed mode is not something to be slid down or shrunk by 20 px.
                if (h == fg && tall) return true;
                if (onBar && r.Top < menu.Y && r.Bottom > menu.Y + 40) lower.Add(h);
                // Never resize a maximized window: Windows keeps it maximized and only changes its restored rect, but the
                // app still receives WM_SIZE for the smaller client area. Chromium/CEF apps (Douyin, WeChat, UU Remote)
                // resize their swap chain to it and the visible window is left with stale black or white areas.
                if (onDock && r.Bottom > bottom.Y + 1 && tall) fix.Add(h); // only monitor-sized windows; ordinary windows may sit over the dock without being shoved every 350 ms
                else tries.Remove(h);
                return true;
            }, IntPtr.Zero);

            if (lower.Count > 0 && (GetAsyncKeyState(0x01) & 0x8000) == 0) // not mid-drag
                foreach (IntPtr h in lower)
                {
                    Win32.RECT w, vis;
                    if (!GetWindowRect(h, out w)) continue;
                    if (DwmGetWindowAttribute(h, 9, out vis, 16) != 0) vis = w;
                    if (menu != bar || !menu.Owns(vis)) continue;
                    int down = menu.Y - vis.Top;
                    if (down > 0 && !GameMode.SkipWindowRepair(h) && !IsZoomed(h) && !IsIconic(h)) SetWindowPos(h, IntPtr.Zero, w.Left, w.Top + down, 0, 0, 0x0001 | 0x0004 | 0x0010 | 0x4000); // NOSIZE | NOZORDER | NOACTIVATE
                }

            foreach (IntPtr h in fix)
            {
                if(GameMode.SkipWindowRepair(h) || IsZoomed(h) || IsIconic(h))continue;
                int n; tries.TryGetValue(h, out n);
                if (n >= 4) continue; // the app keeps resizing itself back (or it is elevated): stop fighting
                tries[h] = n + 1;
                Win32.RECT w, vis;
                if (!GetWindowRect(h, out w)) continue;
                if (DwmGetWindowAttribute(h, 9, out vis, 16) != 0) vis = w;
                if (bottom != dock || !bottom.Owns(vis)) continue;
                Rectangle mon = bottom.Screen;
                int over = vis.Bottom - bottom.Y;
                if (over <= 0) continue;
                if (IsZoomed(h) || IsIconic(h) || h==Win32.GetForegroundWindow())continue;
                if (!(w.Top <= mon.Top + 2 && w.Bottom >= mon.Bottom - 2))
                {
                    // ordinary resized/moved window: don't fight a drag; first slide it up, shrink only if it still doesn't fit
                    if ((GetAsyncKeyState(0x01) & 0x8000) != 0) { tries[h] = n; continue; }
                    int workTop = Screen.FromRectangle(mon).WorkingArea.Top;
                    int up = Math.Min(over, Math.Max(0, vis.Top - workTop));
                    int rest = over - up;
                    if (rest > 0 && (w.Bottom - w.Top) < mon.Height * 2 / 3) rest = 0; // small windows/popups: slide only, never shrink (clipped bottom)
                    SetWindowPos(h, IntPtr.Zero, w.Left, w.Top - up, w.Right - w.Left, (w.Bottom - w.Top) - rest, 0x0004 | 0x0010 | 0x4000);
                    tries.Remove(h);
                    continue;
                }
                // NOMOVE | NOZORDER | NOACTIVATE
                SetWindowPos(h, IntPtr.Zero, 0, 0, w.Right - w.Left, (w.Bottom - w.Top) - over, 0x0002 | 0x0004 | 0x0010 | 0x4000); // 0x4000 ASYNCWINDOWPOS: a busy app can't stall the dock
            }
        }
    }
}
