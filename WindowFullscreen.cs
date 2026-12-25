// Borderless full-screen toggle for whatever window the user is working in.
//
// Design rules (3.3.6):
// - Native Windows, Electron, Chromium, Qt and custom-framed windows are all treated the same:
//   the exact pre-full-screen style, extended style, placement and outer rect are saved once.
// - While full screen is active the user may move or resize the window. The guard NEVER calls
//   SetWindowPos to pull a window back; it only follows top-level HWND recreation (Electron/Chromium),
//   re-applies the borderless style to a replacement HWND once, and releases tracking if the app
//   itself restores its frame. This removes the "moving/resizing snaps back" fight and all flicker.
// - The tracked window is reported through IsForced so Fullscreen.Update does not mistake our
//   borderless window for a native full-screen game (which used to start game mode, disable the
//   Ctrl+Alt+F hotkey and uninstall the Esc hook — leaving the user stuck).
// - Every entry point (Ctrl+Alt+F, top-bar menu, Esc) queues the Win32 work off the low-level
//   keyboard hook and restores all tracked windows regardless of which app currently has focus.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    static class WindowFullscreen
    {
        const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        const int WS_OVERLAPPEDWINDOW = 0x00CF0000; // caption | thick frame | minimize | maximize | system menu
        const int WS_BORDER = 0x00800000;
        const int WS_CAPTION = 0x00C00000;
        const int WS_THICKFRAME = 0x00040000;
        const int WS_SYSMENU = 0x00080000;
        const int WS_POPUP = unchecked((int)0x80000000);
        const int WS_MAXIMIZE = 0x01000000;
        const int WS_MINIMIZE = 0x20000000;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const int SW_SHOWMAXIMIZED = 3, SW_MAXIMIZE = 3;
        const int SW_SHOWMINIMIZE = 6, SW_RESTORE = 9;
        const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004,
                   SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020,
                   SWP_NOOWNERZORDER = 0x0200, SWP_NOSENDCHANGING = 0x0400;
        const uint GA_ROOT = 2, MONITOR_DEFAULTTONEAREST = 2;
        const int LOST_WINDOW_GRACE_MS = 2500;
        const int STYLE_LOST_GRACE_MS = 700;

        delegate bool EnumWindowsProc(IntPtr h, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern int SetWindowLong(IntPtr h, int index, int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
        [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO
        {
            public int cbSize;
            public RECT monitor, work;
            public uint flags;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct WINDOWPLACEMENT
        {
            public int length, flags, showCmd;
            public POINT min, max;
            public RECT normal;
        }

        sealed class Saved
        {
            public IntPtr Hwnd;
            public uint Pid;
            public string ClassName;
            public WINDOWPLACEMENT Placement;
            public int Style, ExStyle;
            public RECT Bounds, Rect;
            public bool WasMaximized, WasMinimized, FallbackMaximize, Ready, Reapply;
            public int LostSince, StyleLostSince;
        }

        // gate protects only the tracked list; opGate serializes slow cross-process Win32 work.
        static readonly object gate = new object();
        static readonly object opGate = new object();
        static readonly List<Saved> saved = new List<Saved>();
        static System.Threading.Timer guard;

        static IntPtr Root(IntPtr h)
        {
            if (h == IntPtr.Zero) return IntPtr.Zero;
            IntPtr root = GetAncestor(h, GA_ROOT);
            return root != IntPtr.Zero ? root : h;
        }

        static uint PidOf(IntPtr h)
        {
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            return pid;
        }

        static string ClassOf(IntPtr h)
        {
            var sb = new StringBuilder(128);
            GetClassNameW(h, sb, sb.Capacity);
            return sb.ToString();
        }

        static long Area(RECT r)
        {
            long w = r.Right - r.Left, h = r.Bottom - r.Top;
            return w > 0 && h > 0 ? w * h : 0;
        }

        static RECT MonitorBounds(IntPtr h)
        {
            IntPtr mon = MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST);
            if (mon != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(mon, ref mi)) return mi.monitor;
            }
            Rectangle b = Screen.FromHandle(h).Bounds;
            return new RECT { Left = b.Left, Top = b.Top, Right = b.Right, Bottom = b.Bottom };
        }

        static bool Covers(RECT r, RECT b)
        {
            return r.Left <= b.Left + 2 && r.Top <= b.Top + 2 && r.Right >= b.Right - 2 && r.Bottom >= b.Bottom - 2;
        }

        static bool SameRect(RECT a, RECT b)
        {
            return a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;
        }

        // 1.0.3: a window that already covers its whole monitor and has lost the normal caption and
        // resize/sysmenu frame is in its own native full screen (video players such as Kazimi, games,
        // F11 browsers). Taking it over used to force a borderless Pin around the media surface and
        // leave the player's own return bar/controls in a broken half-fullscreen state. Maximized
        // Chrome/Edge/Explorer keep WS_CAPTION + WS_THICKFRAME + WS_SYSMENU, so they are not matched.
        //
        // 1.0.4: Kazimi (Flutter) keeps a normal-looking style 0x14CA0000 (WS_CAPTION + WS_SYSMENU)
        // while in its own full screen, and its window fills the *work area* shifted down by the
        // 33px VineDock top bar: rect (0,33)-(2560,1473), 2560x1440 on a 2560x1440 monitor,
        // IsZoomed=false. So also match: not maximized, covers the monitor work area (2px tolerance),
        // and its width/height reach the full monitor size (4px tolerance). Maximized Chrome/Edge/
        // Explorer are rejected by IsZoomed=true (and their height is reduced by the top bar/taskbar).
        static bool CoversWithTolerance(RECT r, RECT b, int tol)
        {
            return r.Left <= b.Left + tol && r.Top <= b.Top + tol && r.Right >= b.Right - tol && r.Bottom >= b.Bottom - tol;
        }

        static bool IsNativeFullscreenGeometry(RECT wr, RECT mon, RECT work, bool zoomed,
            bool hasCaption, bool hasThickFrame, bool hasSysMenu, RECT visual, bool hasVisual)
        {
            int monW = mon.Right - mon.Left, monH = mon.Bottom - mon.Top;
            int ww = wr.Right - wr.Left, wh = wr.Bottom - wr.Top;
            // a) classic borderless full screen that covers the entire monitor.
            if (CoversWithTolerance(wr, mon, 2) && !hasCaption && !hasThickFrame && !hasSysMenu) return true;
            // b) Kazimi-style full screen: fills the monitor's work area with full-monitor dimensions
            //    and is not a maximized window, even if it retains caption/sysmenu style bits.
            if (!zoomed && monW > 0 && monH > 0 && CoversWithTolerance(wr, work, 2) &&
                ww >= monW - 4 && wh >= monH - 4) return true;
            // c) optional DWM visible bounds: some players hide the frame so only the extended frame
            //    reaches the full size. Never used to reject (b); only an additional positive signal.
            if (!zoomed && hasVisual && monW > 0 && monH > 0 && CoversWithTolerance(visual, work, 2))
            {
                int vw = visual.Right - visual.Left, vh = visual.Bottom - visual.Top;
                if (vw >= monW - 4 && vh >= monH - 4) return true;
            }
            return false;
        }

        static RECT MonitorWorkArea(IntPtr h)
        {
            IntPtr mon = MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST);
            if (mon != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(mon, ref mi)) return mi.work;
            }
            Rectangle b = Screen.FromHandle(h).WorkingArea;
            return new RECT { Left = b.Left, Top = b.Top, Right = b.Right, Bottom = b.Bottom };
        }

        internal static bool IsNativeFullscreenWindow(IntPtr h)
        {
            RECT wr;
            if (!GetWindowRect(h, out wr)) return false;
            RECT mon = MonitorBounds(h);
            RECT work = MonitorWorkArea(h);
            bool zoomed = IsZoomed(h);
            int st = GetWindowLong(h, GWL_STYLE);
            bool hasCaption = (st & WS_CAPTION) == WS_CAPTION;
            bool hasThick = (st & WS_THICKFRAME) != 0;
            bool hasSysMenu = (st & WS_SYSMENU) != 0;
            RECT visual = new RECT();
            bool hasVisual = DwmGetWindowAttribute(h, 9, out visual, Marshal.SizeOf(typeof(RECT))) == 0;
            return IsNativeFullscreenGeometry(wr, mon, work, zoomed, hasCaption, hasThick, hasSysMenu, visual, hasVisual);
        }

        static bool SameApp(Saved s, IntPtr h)
        {
            if (h == IntPtr.Zero || !IsWindow(h)) return false;
            return PidOf(h) == s.Pid && string.Equals(ClassOf(h), s.ClassName, StringComparison.Ordinal);
        }

        static bool ProcessAlive(uint pid)
        {
            try { using (Process p = Process.GetProcessById((int)pid)) return !p.HasExited; }
            catch { return false; }
        }

        // Finds the live window that represents a saved full-screen app. Chromium/Electron can destroy
        // and recreate its top-level window after a style change; follow the same process + class and
        // prefer the current foreground window of that app, otherwise the largest visible top-level.
        static IntPtr FindLive(Saved s, IntPtr preferred)
        {
            if (IsWindow(s.Hwnd) && IsWindowVisible(s.Hwnd) && SameApp(s, s.Hwnd)) return s.Hwnd;
            if (preferred != IntPtr.Zero && preferred != s.Hwnd && SameApp(s, preferred) &&
                IsWindowVisible(preferred) && !IsIconic(preferred)) return preferred;
            IntPtr best = IntPtr.Zero;
            long bestArea = 0;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (h == s.Hwnd || !IsWindowVisible(h) || IsIconic(h)) return true;
                if (PidOf(h) != s.Pid) return true;
                if ((s.ExStyle & WS_EX_TOOLWINDOW) == 0 && (GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0) return true;
                if (!string.Equals(ClassOf(h), s.ClassName, StringComparison.Ordinal)) return true;
                RECT r;
                if (!GetWindowRect(h, out r)) return true;
                long area = Area(r);
                if (area > bestArea) { bestArea = area; best = h; }
                return true;
            }, IntPtr.Zero);
            return best;
        }

        static bool Reconcile(Saved s, IntPtr preferred, bool pruneDead)
        {
            IntPtr live = FindLive(s, preferred);
            if (live != IntPtr.Zero)
            {
                if (live != s.Hwnd) { s.Hwnd = live; s.Reapply = true; } // app recreated its top-level HWND
                s.LostSince = 0;
                return true;
            }
            if (!ProcessAlive(s.Pid)) return false;
            int now = Environment.TickCount;
            if (s.LostSince == 0) s.LostSince = now;
            if (pruneDead && unchecked(now - s.LostSince) > LOST_WINDOW_GRACE_MS) return false;
            return true;
        }

        static bool ReconcileAllLocked(IntPtr preferred)
        {
            IntPtr fg = Root(GetForegroundWindow());
            bool any = false;
            for (int i = saved.Count - 1; i >= 0; i--)
            {
                Saved s = saved[i];
                IntPtr pref = preferred;
                if (pref == IntPtr.Zero && fg != IntPtr.Zero && SameApp(s, fg)) pref = fg;
                if (!Reconcile(s, pref, true)) saved.RemoveAt(i);
                else any = true;
            }
            if (!any) StopGuardIfEmptyLocked();
            return any;
        }

        // Used only for the one-shot apply on entry and for reapplying after an Electron/Chromium
        // top-level HWND recreation. The timer guard never calls this on a stable window.
        static void Pin(IntPtr h, RECT b, bool frameChanged)
        {
            uint flags = SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOSENDCHANGING | SWP_NOACTIVATE;
            if (frameChanged) flags |= SWP_FRAMECHANGED;
            SetWindowPos(h, IntPtr.Zero, b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top, flags);
        }

        static void StartGuardLocked()
        {
            if (guard == null) guard = new System.Threading.Timer(GuardTick, null, 100, 160);
        }

        static void StopGuardIfEmptyLocked()
        {
            if (saved.Count == 0 && guard != null)
            {
                try { guard.Dispose(); } catch { }
                guard = null;
            }
        }

        // Lightweight watcher: follows HWND recreation, re-applies the borderless style once to a
        // replacement window, and releases tracking if the app itself restored its frame. It never
        // repositions or resizes a stable window, so the user can move and resize freely.
        static void GuardTick(object state)
        {
            if (!Monitor.TryEnter(gate)) return;
            try
            {
                if (saved.Count == 0) { StopGuardIfEmptyLocked(); return; }
                int now = Environment.TickCount;
                IntPtr fg = Root(GetForegroundWindow());
                for (int i = saved.Count - 1; i >= 0; i--)
                {
                    Saved s = saved[i];
                    IntPtr preferred = (fg != IntPtr.Zero && SameApp(s, fg)) ? fg : IntPtr.Zero;
                    if (!Reconcile(s, preferred, true)) { saved.RemoveAt(i); continue; }
                    if (!s.Ready) continue; // Enter/Restore worker is mid-flight
                    IntPtr h = s.Hwnd;
                    if (h == IntPtr.Zero || !IsWindow(h) || !IsWindowVisible(h)) continue;

                    if (s.Reapply)
                    {
                        if (IsIconic(h)) continue; // wait until the recreated window is restored
                        // 1.0.0: reapply style/bounds WITHOUT any activation. When the user Alt+Tabs to the desktop
                        // or another app while the app recreates its HWND, the non-activating path below leaves
                        // foreground, Z-order and cursor untouched; fallback SW_MAXIMIZE is only used if that
                        // exact window already owns the foreground. The guard must never pull a game back.
                        if (s.FallbackMaximize)
                        {
                            // SW_MAXIMIZE activates; only when this exact window is already foreground, otherwise
                            // cover the monitor with a non-activating SetWindowPos.
                            if (fg == h) ShowWindowAsync(h, SW_MAXIMIZE);
                            else Pin(h, s.Bounds, false);
                        }
                        else
                        {
                            int style = (s.Style & ~(WS_OVERLAPPEDWINDOW | WS_BORDER | WS_POPUP | WS_MAXIMIZE | WS_MINIMIZE)) | WS_POPUP;
                            SetWindowLong(h, GWL_STYLE, style);
                            Pin(h, s.Bounds, true);
                            // No foreground activation here: an HWND recreation after Alt+Tab used to force the
                            // game back to the foreground. Pin uses SWP_NOZORDER|SWP_NOACTIVATE.
                        }
                        s.Reapply = false;
                        s.StyleLostSince = 0;
                        Program.Log("Full screen reapplied without activation h=" + h + " pid=" + s.Pid + " class=" + s.ClassName);
                        continue;
                    }

                    if (s.FallbackMaximize)
                    {
                        RECT fr;
                        if (GetWindowRect(h, out fr) && !IsZoomed(h) && !Covers(fr, s.Bounds))
                        {
                            saved.RemoveAt(i);
                            Program.Log("Full screen released: fallback window restored h=" + h + " pid=" + s.Pid);
                        }
                        continue;
                    }

                    int curStyle = GetWindowLong(h, GWL_STYLE);
                    bool styleLost = (curStyle & WS_POPUP) == 0 ||
                        ((s.Style & WS_CAPTION) == WS_CAPTION && (curStyle & WS_CAPTION) == WS_CAPTION);
                    if (styleLost)
                    {
                        // Apps may briefly rewrite style during a drag/snap/recreate. Only release after
                        // the app has kept its own frame for a sustained interval; never release on a
                        // transient flicker (that used to lose restore info and make the next hotkey
                        // enter full screen again instead of restoring).
                        if (s.StyleLostSince == 0) s.StyleLostSince = now;
                        else if (unchecked(now - s.StyleLostSince) > STYLE_LOST_GRACE_MS)
                        {
                            saved.RemoveAt(i);
                            Program.Log("Full screen released: app restored frame h=" + h + " pid=" + s.Pid +
                                        " class=" + s.ClassName + " style=0x" + curStyle.ToString("X8"));
                        }
                        continue;
                    }
                    s.StyleLostSince = 0;
                    // Deliberately no bounds check / SetWindowPos here: a user move or resize must stick,
                    // and the saved pre-full-screen placement remains valid for the next hotkey/Esc.
                }
                StopGuardIfEmptyLocked();
            }
            finally { Monitor.Exit(gate); }
        }

        public static bool IsOn(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            IntPtr root = Root(h);
            uint pid = PidOf(root);
            string cls = ClassOf(root);
            lock (gate)
            {
                foreach (Saved s in saved)
                    if (s.Ready && (s.Hwnd == root || (s.Pid == pid && string.Equals(s.ClassName, cls, StringComparison.Ordinal))))
                        return true;
                return false;
            }
        }

        // Lightweight check used by Fullscreen.Update: our own borderless full-screen window is not a
        // native full-screen game and must not trigger game mode (which disabled the hotkey and Esc).
        // Includes entries still being entered (Ready=false) so no sample can slip through mid-toggle.
        internal static bool IsForced(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            IntPtr root = Root(h);
            uint pid = PidOf(root);
            string cls = ClassOf(root);
            lock (gate)
            {
                foreach (Saved s in saved)
                    if (s.Hwnd == root || (s.Pid == pid && string.Equals(s.ClassName, cls, StringComparison.Ordinal)))
                        return true;
                return false;
            }
        }

        public static bool AnyOn()
        {
            lock (gate)
            {
                if (saved.Count == 0) return false;
                bool any = ReconcileAllLocked(IntPtr.Zero);
                StopGuardIfEmptyLocked();
                return any;
            }
        }

        // Restores every window we put in full screen. Synchronous, for shutdown only; keyboard hooks and
        // UI paths must use ToggleForeground/Toggle/RestoreAsync so the caller never blocks on the target app.
        public static void RestoreAll()
        {
            lock (opGate)
            {
                lock (gate) { if (saved.Count == 0) return; }
                RestoreAllQueued();
            }
        }

        // Non-blocking restore for the Esc hook / menu paths.
        public static void RestoreAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    lock (opGate)
                    {
                        lock (gate)
                        {
                            if (saved.Count == 0) return;
                            ReconcileAllLocked(IntPtr.Zero);
                        }
                        RestoreAllQueued();
                    }
                }
                catch (Exception ex) { Program.Log("Full screen restore failed: " + ex); }
            });
        }

        static bool Ours(IntPtr h)
        {
            return PidOf(h) == (uint)Process.GetCurrentProcess().Id;
        }

        // Global hotkey entry point. Captures the foreground root immediately (cheap), then queues the
        // actual toggle so the keyboard hook returns in microseconds. If anything we put full screen is
        // still tracked, the next press restores it — regardless of which app currently has focus.
        public static void ToggleForeground()
        {
            IntPtr root = Root(GetForegroundWindow());
            QueueToggle(root, true);
        }

        public static void Toggle(IntPtr h)
        {
            if (h == IntPtr.Zero) h = GetForegroundWindow();
            if (h == IntPtr.Zero || !IsWindow(h)) return;
            IntPtr root = Root(h);
            if (root == IntPtr.Zero || Ours(root)) return;
            QueueToggle(root, false);
        }

        static void QueueToggle(IntPtr root, bool globalToggle)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    lock (opGate)
                    {
                        bool restoreAll = false;
                        Saved match = null;
                        lock (gate)
                        {
                            ReconcileAllLocked(root);
                            if (globalToggle)
                            {
                                restoreAll = saved.Count > 0;
                            }
                            else if (saved.Count > 0)
                            {
                                foreach (Saved s in saved)
                                    if (s.Hwnd == root || SameApp(s, root)) { match = s; break; }
                                // Menu action on another app: first put the previous full-screen window back.
                                restoreAll = match == null;
                            }
                        }
                        if (restoreAll) { RestoreAllQueued(); if (globalToggle) return; }
                        if (match != null) { RestoreOneQueued(match); return; }
                        lock (gate) { if (saved.Count > 0) return; } // another worker already took over
                        IntPtr target = root != IntPtr.Zero ? root : Root(GetForegroundWindow());
                        if (target == IntPtr.Zero || !IsWindow(target) || Ours(target)) return;
                        EnterLocked(target);
                    }
                }
                catch (Exception ex) { Program.Log("Full screen failed: " + ex); }
            });
        }

        // Caller holds opGate.
        static void RestoreAllQueued()
        {
            while (true)
            {
                Saved s = null;
                lock (gate)
                {
                    if (saved.Count == 0) break;
                    s = saved[saved.Count - 1];
                }
                RestoreLocked(s);
            }
            lock (gate) StopGuardIfEmptyLocked();
        }

        static void RestoreOneQueued(Saved s)
        {
            RestoreLocked(s);
            lock (gate) StopGuardIfEmptyLocked();
        }

        static void EnterLocked(IntPtr h)
        {
            h = Root(h);
            if (h == IntPtr.Zero || !IsWindow(h) || Ours(h)) return;

            // 1.0.3: leave an app that is already in its own native full screen completely untouched.
            // A window we forced is restored by the ToggleForeground branch above before reaching here.
            if (IsNativeFullscreenWindow(h))
            {
                Program.Log("Full screen skipped: already native full screen h=" + h + " pid=" + PidOf(h) + " class=" + ClassOf(h));
                return;
            }

            bool wasIconic = IsIconic(h);
            bool wasZoomed = IsZoomed(h);
            var wp = new WINDOWPLACEMENT { length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)) };
            if (!GetWindowPlacement(h, ref wp)) return;

            if (wasIconic)
            {
                ShowWindowAsync(h, SW_RESTORE);
                int waited = 0;
                while (IsIconic(h) && waited < 500) { Thread.Sleep(15); waited += 15; }
                if (IsIconic(h)) { Program.Log("Full screen skipped: window stayed minimized h=" + h); return; }
                // Keep the pre-restore placement (showCmd = SW_SHOWMINIMIZED) so Restore returns straight
                // to minimized without flashing the window at its normal rect first.
            }
            RECT wr;
            if (!GetWindowRect(h, out wr) || Area(wr) <= 0) return;
            RECT b = MonitorBounds(h);
            int origStyle = GetWindowLong(h, GWL_STYLE);
            var s = new Saved
            {
                Hwnd = h,
                Pid = PidOf(h),
                ClassName = ClassOf(h),
                Placement = wp,
                Style = origStyle & ~(WS_MAXIMIZE | WS_MINIMIZE),
                ExStyle = GetWindowLong(h, GWL_EXSTYLE),
                Bounds = b,
                Rect = wr,
                WasMaximized = wasZoomed,
                WasMinimized = wasIconic
            };

            // Remove frame AND maximize/minimize state bits: keeping WS_MAXIMIZE on a Chromium/Electron
            // window makes the app re-maximize itself to the work area and fight SetWindowPos.
            // 1.0.4: leave the maximized state BEFORE stripping the frame style. Chromium/Electron
            // caches its custom-frame top inset during the style transition; changing style directly
            // on a maximized window made its tab strip/address bar creep upward by a few pixels on
            // every full-screen cycle even though the HWND rect and client rect stayed identical.
            if (wasZoomed)
            {
                ShowWindowAsync(h, SW_RESTORE);
                int rz = 0;
                while (IsZoomed(h) && rz < 400) { Thread.Sleep(10); rz += 10; }
            }
            int style = (s.Style & ~(WS_OVERLAPPEDWINDOW | WS_BORDER | WS_POPUP | WS_MAXIMIZE | WS_MINIMIZE)) | WS_POPUP;
            lock (gate) { saved.Add(s); s.Ready = false; }
            SetWindowLong(h, GWL_STYLE, style);
            int afterStyle = GetWindowLong(h, GWL_STYLE);
            bool styled = (afterStyle & WS_POPUP) != 0 && (afterStyle & WS_CAPTION) == 0;
            if (styled)
            {
                Pin(h, b, true);
                Thread.Sleep(40);
                // Some Chromium/Electron builds recreate their top-level HWND asynchronously right after
                // the style change. Rebind before verifying, otherwise the dead old handle would look
                // like a refused style change and fall back/lose tracking.
                IntPtr live = FindLive(s, IntPtr.Zero);
                if (live != IntPtr.Zero && live != h)
                {
                    h = live; s.Hwnd = h;
                    SetWindowLong(h, GWL_STYLE, style);
                    Pin(h, b, true);
                    Thread.Sleep(40);
                }
                RECT nr;
                if (!GetWindowRect(h, out nr) || !Covers(nr, b))
                {
                    Pin(h, b, false);
                    Thread.Sleep(55);
                    GetWindowRect(h, out nr);
                }
                live = FindLive(s, IntPtr.Zero);
                if (live != IntPtr.Zero && live != h) { h = live; s.Hwnd = h; }
                afterStyle = GetWindowLong(h, GWL_STYLE);
                styled = Covers(nr, b) && (afterStyle & WS_POPUP) != 0 && (afterStyle & WS_CAPTION) == 0;
            }

            if (!styled)
            {
                // UWP shells and a few custom-framed apps reject the style change (or UIPI blocks it).
                // Put the original style/placement back first, then fall back to a plain maximize so the
                // hotkey still does something visible and the same hotkey can undo it later.
                SetWindowLong(h, GWL_STYLE, s.Style);
                SetWindowLong(h, GWL_EXSTYLE, s.ExStyle);
                Pin(h, s.Rect, true);
                var reset = s.Placement;
                SetWindowPlacement(h, ref reset);
                ShowWindowAsync(h, SW_MAXIMIZE);
                int fallbackWait = 0;
                while (!IsZoomed(h) && fallbackWait < 350) { Thread.Sleep(20); fallbackWait += 20; }
                s.FallbackMaximize = true;
                Program.Log("Fullscreen fallback maximize h=" + h + " pid=" + s.Pid + " class=" + s.ClassName);
                RECT fr;
                if (!IsZoomed(h) && !(GetWindowRect(h, out fr) && Covers(fr, b)))
                {
                    lock (gate) { saved.Remove(s); StopGuardIfEmptyLocked(); }
                    Program.Log("Full screen failed: window refused style and maximize h=" + h + " pid=" + s.Pid);
                    return;
                }
            }
            else
            {
                // Entering is an explicit hotkey/menu action, but do not yank the app back if the user switched
                // away while the style work was queued.
                IntPtr curFg = Root(GetForegroundWindow());
                if (curFg == h || SameApp(s, curFg)) SetForegroundWindow(h);
                Program.Log("Full screen on h=" + h + " pid=" + s.Pid + " class=" + s.ClassName +
                            " wasMax=" + s.WasMaximized + " wasMin=" + s.WasMinimized);
            }
            lock (gate) { s.Ready = true; StartGuardLocked(); }
            QueueRepaint(h, true);
        }

        static bool WaitZoomed(IntPtr h, int ms)
        {
            int waited = 0;
            while (!IsZoomed(h) && waited < ms) { Thread.Sleep(20); waited += 20; }
            return IsZoomed(h);
        }

        static void RestoreLocked(Saved s)
        {
            lock (gate) saved.Remove(s);
            IntPtr h = FindLive(s, IntPtr.Zero);
            if (h == IntPtr.Zero || !IsWindow(h))
            {
                Program.Log("Full screen restore skipped: window gone pid=" + s.Pid + " class=" + s.ClassName);
                lock (gate) StopGuardIfEmptyLocked();
                return;
            }

            // 1. Put the exact original frame style back and recalculate the non-client frame once.
            int cleanStyle = s.Style & ~(WS_MAXIMIZE | WS_MINIMIZE);
            SetWindowLong(h, GWL_STYLE, cleanStyle);
            SetWindowLong(h, GWL_EXSTYLE, s.ExStyle);
            SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_NOSENDCHANGING);
            Thread.Sleep(20);

            // 2. Restore the exact placement saved before entering full screen.
            var wp = s.Placement;
            if (wp.length == 0) wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
            if (s.WasMaximized) wp.showCmd = SW_SHOWMAXIMIZED;
            else if (s.WasMinimized) wp.showCmd = SW_SHOWMINIMIZE;
            else wp.showCmd = 1; // SW_SHOWNORMAL
            SetWindowPlacement(h, ref wp);

            // 1.0.0: only activate on restore when the user is actually on this app's window. Restoring a background
            // tracked window (global hotkey pressed elsewhere, shutdown, Esc on another app) must not pull focus.
            IntPtr restoreFg = Root(GetForegroundWindow());
            bool restoreForeground = restoreFg == h || SameApp(s, restoreFg);
            if (s.WasMaximized)
            {
                if (!IsZoomed(h)) { ShowWindowAsync(h, SW_MAXIMIZE); WaitZoomed(h, 500); }
                else if (restoreForeground) WaitZoomed(h, 500);
            }
            else if (s.WasMinimized)
            {
                ShowWindowAsync(h, SW_SHOWMINIMIZE);
            }
            else
            {
                Pin(h, s.Rect, false);
                Thread.Sleep(35);
                RECT rr;
                // A few custom-framed windows ignore SetWindowPlacement for a moment after leaving;
                // force the exact saved rect once more without frame flags.
                if (GetWindowRect(h, out rr) && !SameRect(rr, s.Rect))
                {
                    if (IsZoomed(h)) ShowWindowAsync(h, SW_RESTORE);
                    Pin(h, s.Rect, false);
                    Thread.Sleep(35);
                    Pin(h, s.Rect, false);
                }
            }

            if (!s.WasMinimized && restoreForeground) SetForegroundWindow(h);
            lock (gate) StopGuardIfEmptyLocked();
            RECT ar; GetWindowRect(h, out ar);
            int ast = GetWindowLong(h, GWL_STYLE);
            Program.Log("Full screen off h=" + h + " pid=" + s.Pid + " class=" + s.ClassName +
                        " wasMax=" + s.WasMaximized + " wasMin=" + s.WasMinimized +
                        " rect=" + ar.Left + "," + ar.Top + "," + ar.Right + "," + ar.Bottom +
                        " zoomed=" + IsZoomed(h) + " style=0x" + ast.ToString("X8"));
            QueueRepaint(h, false);
            try
            {
                // 1.0.0: the restored window is no longer managed fullscreen; refresh the native fullscreen
                // sampler immediately so StepAside cannot stay stale for one more 40 ms tick even when the
                // restored window was not foreground.
                Fullscreen.ReleaseRestored(h);
                Fullscreen.NotifyEscape();
                Fullscreen.Update();
            }
            catch { }
        }

        // Chromium/CEF/Qt windows sometimes keep a stale swap chain after a style+bounds round trip. One
        // delayed WM_SIZE+DWM nudge repairs flat/black surfaces; skip it if the state already changed.
        static void QueueRepaint(IntPtr h, bool entering)
        {
            if (!WinUtil.RepaintNeeded(h)) return;
            long identity = MinimizedDock.Owner(h);
            if (identity == 0) return;
            IntPtr hh = h;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Thread.Sleep(90);
                    if (MinimizedDock.Owner(hh) != identity) return;
                    if (!IsWindow(hh) || !IsWindowVisible(hh) || IsIconic(hh)) return;
                    if (entering != IsOn(hh)) return; // user already toggled back while we waited
                    WinUtil.NudgeRepaint(hh);
                }
                catch { }
            });
        }
    }
}