// Shared Win32 helpers for the top bar, island and Spotlight.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace VineDock
{
    // 1.0.0: one audited gate for every synthetic key and every programmatic activation. User gestures
    // are allowed to use these; timers, window events, hooks and retries must leave the counters alone.
    static class InputAudit
    {
        static int syntheticKeys, activationAttempts, focusRequests;
        internal static int SyntheticKeys { get { return System.Threading.Volatile.Read(ref syntheticKeys); } }
        internal static int ActivationAttempts { get { return System.Threading.Volatile.Read(ref activationAttempts); } }
        internal static int FocusRequests { get { return System.Threading.Volatile.Read(ref focusRequests); } }
        internal static void Reset() { syntheticKeys = activationAttempts = focusRequests = 0; }
        internal static void Key(byte vk) { System.Threading.Interlocked.Increment(ref syntheticKeys); }
        internal static void Activation(string source) { System.Threading.Interlocked.Increment(ref activationAttempts); }
        internal static void Focus() { System.Threading.Interlocked.Increment(ref focusRequests); }
    }

    static class Win32
    {

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
        [DllImport("shell32.dll")] public static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        public delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    }

    static class WinUtil
    {
        public const byte VK_CONTROL = 0x11, VK_SHIFT = 0x10, VK_MENU = 0x12, VK_LWIN = 0x5B;
        public const uint WM_CLOSE = 0x10;

        // Brings a window to the foreground, restoring it first if minimized.
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Win32.RECT r);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr rect, IntPtr rgn, uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();

        // 1.0.0: a focus request is valid only while it is fresh, still the newest request, and the user has
        // not moved to another window since it was made. Once the user switches away (Alt+Tab / Win+D /
        // minimizing another app) a queued request is dropped instead of forcing the old game back.
        internal const int FocusMaxAgeMs = 1500;
        static long focusEpoch;
        internal static bool FocusStillAllowed(long token, long currentToken, IntPtr target, IntPtr requestedFrom,
            int requestedAt, int now, IntPtr currentFg)
        {
            if (token != currentToken) return false;
            if (unchecked((uint)(now - requestedAt)) > (uint)FocusMaxAgeMs) return false;
            if (currentFg == target) return true;
            return currentFg == requestedFrom;
        }

        // User-gesture activation only: restore asynchronously when needed, then a single SetForegroundWindow.
        // No SwitchToThisWindow, BringWindowToTop or AttachThreadInput: sharing another thread's input queue
        // or forcing Z-order is what used to drag a game back to the foreground after the user left it.
        public static void Focus(params IntPtr[] windows)
        {
            if (windows == null || windows.Length == 0) return;
            InputAudit.Focus();
            long token = System.Threading.Interlocked.Increment(ref focusEpoch);
            IntPtr requestedFrom = Win32.GetForegroundWindow();
            int requestedAt = Environment.TickCount;
            if (windows.Length == 1 && IsOurs(windows[0])) { FocusNow(windows[0], token, requestedFrom, requestedAt, true); return; } // our own window: on the calling (UI) thread
            var t = new System.Threading.Thread(() =>
            {
                try
                {
                    MSG m; PeekMessage(out m, IntPtr.Zero, 0, 0, 0);
                    foreach (IntPtr h in windows)
                    {
                        if (!FocusStillAllowed(token, System.Threading.Volatile.Read(ref focusEpoch), h, requestedFrom,
                                requestedAt, Environment.TickCount, Win32.GetForegroundWindow())) break;
                        FocusNow(h, token, requestedFrom, requestedAt, false);
                    }
                }
                catch (Exception ex) { Program.Log(ex); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.AboveNormal };
            t.Start();
        }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }
        [DllImport("user32.dll")] static extern bool PeekMessage(out MSG m, IntPtr h, uint min, uint max, uint remove);
        static bool IsOurs(IntPtr h) { uint pid; GetWindowThreadProcessId(h, out pid); return pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id; }

        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Win32.RECT r);
        internal static bool Tiny(Win32.RECT r)
        {
            int w = r.Right - r.Left, height = r.Bottom - r.Top;
            return w > 0 && w <= 2 && height > 0 && height <= 2;
        }

        // The old game-list "collapsed to a 1x1 window" special case is gone.
        // Tiny helper windows stay ordinary windows and are never resized by the shell.
        internal static bool Collapsed(IntPtr h)
        {
            return false;
        }

        static void FocusNow(IntPtr h, long token, IntPtr requestedFrom, int requestedAt, bool own)
        {
            if (!NativeMethods.IsWindow(h)) return;
            if (!FocusStillAllowed(token, System.Threading.Volatile.Read(ref focusEpoch), h, requestedFrom,
                    requestedAt, Environment.TickCount, Win32.GetForegroundWindow())) return;
            // A frozen app must never freeze the dock: restore it asynchronously, never touch its input queue.
            if (NativeMethods.IsIconic(h)) NativeMethods.ShowWindowAsync(h, 9);
            // Re-check after the async restore was queued; if the user switched away in between, do nothing.
            if (!FocusStillAllowed(token, System.Threading.Volatile.Read(ref focusEpoch), h, requestedFrom,
                    requestedAt, Environment.TickCount, Win32.GetForegroundWindow())) return;
            NativeMethods.SetForegroundWindow(h);
        }

        // True for the window classes that composite through Chromium or Qt Quick (CEF / Electron / Qt): Chrome_WidgetWin_0/1
        // covers Douyin, UU Remote (older builds), QQ NT, Feishu, VS Code and every Electron app; Qt5/Qt6 QWindowIcon covers
        // WeChat 4.x and UU Remote, whose OpenGL surfaces go blank in the same way.
        internal static bool RepaintNeeded(IntPtr h)
        {
            if (TitleOf(h).IndexOf("网易UU远程", StringComparison.Ordinal) >= 0) return true; // older CEF builds without a Chrome class
            var sb = new StringBuilder(128);
            GetClassNameW(h, sb, sb.Capacity);
            string cls = sb.ToString();
            if (cls.StartsWith("Chrome_WidgetWin", StringComparison.Ordinal)) return true;
            if (cls.StartsWith("CefBrowserWindow", StringComparison.Ordinal)) return true;
            if (cls.StartsWith("Chromium", StringComparison.Ordinal)) return true;
            if (cls == "Tauri Window") return true; // WebView2 (Chromium) hosts the whole UI
            if (cls.StartsWith("Qt5", StringComparison.Ordinal) || cls.StartsWith("Qt6", StringComparison.Ordinal)) return true;
            if (cls == "Windows.UI.Core.CoreWindow") return true;
            return false;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder sb, int max);

        // A gentler repaint for windows that ignore a 1px resize (Qt Quick / CEF surfaces): send WM_SIZE with the
        // current client size, invalidate the whole window and flush DWM. Geometry never changes, so apps do not
        // recreate or lose their window.
        internal static void NudgeRepaint(IntPtr h)
        {
            try
            {
                long owner = MinimizedDock.Owner(h);
                if (owner == 0 || GameMode.SkipWindowRepair(h) || NativeMethods.IsIconic(h) ||
                    !NativeMethods.IsWindowVisible(h) || MinimizedDock.Protected(h)) return;
                Win32.RECT cr;
                if (!GetClientRect(h, out cr)) return;
                int w = cr.Right - cr.Left, ht = cr.Bottom - cr.Top;
                if (w <= 0 || ht <= 0) return;
                IntPtr lparam = (IntPtr)((ht << 16) | (w & 0xFFFF));
                IntPtr result;
                SendMessageTimeout(h, 0x0005 /*WM_SIZE*/, Win32.IsZoomed(h) ? new IntPtr(2) : IntPtr.Zero, lparam, 0x0002 /*ABORTIFHUNG*/, 500, out result);
                if (owner != MinimizedDock.Owner(h) || GameMode.SkipWindowRepair(h) || NativeMethods.IsIconic(h)) return;
                RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, 0x0001 | 0x0080 | 0x0100 | 0x0400); // invalidate/all children/now/frame
                DwmFlush();
            }
            catch { }
        }

        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        public static string TitleOf(IntPtr h)
        {
            var sb = new StringBuilder(256);
            Win32.GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        // Presses the keys in order and releases them in reverse, e.g. Combo(VK_CONTROL, 'C').
        public static void Combo(params byte[] keys)
        {
            foreach (byte k in keys) NativeMethods.keybd_event(k, 0, 0, UIntPtr.Zero);
            for (int i = keys.Length - 1; i >= 0; i--) NativeMethods.keybd_event(keys[i], 0, 2, UIntPtr.Zero);
        }
    }

    static class Layered
    {
        // Hands an ARGB bitmap to Windows as the content of a layered window.
        // Fully transparent pixels let clicks fall through to whatever is underneath.
        public static void Present(IntPtr hwnd, Bitmap bmp, int x, int y)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);
            try
            {
                var size = new NativeMethods.SIZE { cx = bmp.Width, cy = bmp.Height };
                var src = new NativeMethods.POINT();
                var dst = new NativeMethods.POINT { X = x, Y = y };
                var blend = new NativeMethods.BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                NativeMethods.UpdateLayeredWindow(hwnd, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
            }
            finally
            {
                NativeMethods.SelectObject(memDc, oldBitmap);
                NativeMethods.DeleteObject(hBitmap);
                NativeMethods.DeleteDC(memDc);
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            radius = Math.Max(0.5f, Math.Min(radius, Math.Min(r.Width, r.Height) / 2f));
            float d = radius * 2;
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // Games may leave the system cursor clipped to their window rectangle when they exit or crash.
    // Clear ClipCursor on every fullscreen/game-mode exit and keep watching for ~3.5 s while the game
    // tears down, releasing only when the current clip is narrower than the virtual desktop.
    static class CursorClip
    {
        [DllImport("user32.dll")] static extern bool ClipCursor(IntPtr rect);
        [DllImport("user32.dll")] static extern bool GetClipCursor(out Win32.RECT rect);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        static readonly object gate = new object();
        static System.Threading.Timer timer;
        static int remaining;
        const int WatchTicks = 10;
        static IntPtr exitForeground;
        internal static bool AllowWatch(IntPtr start,IntPtr current,bool active)
        {
            return !active && start!=IntPtr.Zero && start==current;
        }

        internal static void Release()
        {
            try { ClipCursor(IntPtr.Zero); } catch { }
        }

        internal static bool Restricted(bool got, int left, int top, int right, int bottom,
            int virtualLeft, int virtualTop, int virtualWidth, int virtualHeight)
        {
            if (!got) return true;
            return left > virtualLeft || top > virtualTop ||
                right < virtualLeft + virtualWidth || bottom < virtualTop + virtualHeight;
        }

        static bool CurrentlyRestricted()
        {
            try
            {
                Win32.RECT r;
                bool got = GetClipCursor(out r);
                return Restricted(got, r.Left, r.Top, r.Right, r.Bottom,
                    GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79));
            }
            catch { return true; }
        }

        internal static bool UnrestrictedNow()
        {
            return !CurrentlyRestricted();
        }

        internal static void ReleaseAfterExit()
        {
            lock (gate)
            {
                if (GameMode.On || Fullscreen.Active) return;
                exitForeground = Win32.GetForegroundWindow();
                if (!CurrentlyRestricted()) return;
                Release();
                remaining = WatchTicks;
                if (timer == null) timer = new System.Threading.Timer(Tick, null, 350, System.Threading.Timeout.Infinite);
                else timer.Change(350, System.Threading.Timeout.Infinite);
            }
        }

        static void Tick(object state)
        {
            lock(gate)
            {
                if(!AllowWatch(exitForeground,Win32.GetForegroundWindow(),GameMode.On || Fullscreen.Active) || !CurrentlyRestricted()) {
                    remaining=0;
                    if(timer!=null){timer.Dispose();timer=null;}
                    return;
                }
                Release();
                remaining--;
                if (remaining > 0) { if (timer != null) timer.Change(350, System.Threading.Timeout.Infinite); }
                else if (timer != null) { timer.Dispose(); timer = null; }
            }
        }
    }

    // Detects a fullscreen app (video, game, F11 in a browser) so the dock and bar can step aside.
// Native fullscreen tracking for the dock and top bar only.
    //
    // This class used to be the entry point of automatic game mode: game-list matching, League log
    // probes, delay timers, suppression after Alt+Tab and performance monitoring all lived here.
    // None of that exists anymore — game mode is manual-only (see GameMode). What remains is the
    // visual rule the shell still needs: when a normal app enters native fullscreen (video, F11,
    // presentation), the dock and menu bar step aside, and return as soon as it is windowed.
    static class Fullscreen
    {
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Win32.RECT r);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Win32.RECT r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO
        {
            public int cbSize;
            public Win32.RECT Monitor;
            public Win32.RECT Work;
            public uint Flags;
        }

        // The monitor rect must come from Win32, not Screen.Bounds: on a DPI-aware process the window rect and monitor
        // rect are physical pixels, while Screen.Bounds can be logical pixels on a scaled display.
        internal static bool MonitorRect(IntPtr h, out Rectangle monitor, out Rectangle work, out bool primary)
        {
            monitor = Rectangle.Empty; work = Rectangle.Empty; primary = false;
            try
            {
                IntPtr mon = MonitorFromWindow(h, 2); // MONITOR_DEFAULTTONEAREST
                if (mon != IntPtr.Zero)
                {
                    var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                    if (GetMonitorInfo(mon, ref mi))
                    {
                        monitor = Rectangle.FromLTRB(mi.Monitor.Left, mi.Monitor.Top, mi.Monitor.Right, mi.Monitor.Bottom);
                        work = Rectangle.FromLTRB(mi.Work.Left, mi.Work.Top, mi.Work.Right, mi.Work.Bottom);
                        primary = (mi.Flags & 1) != 0; // MONITORINFOF_PRIMARY
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        // True while a native fullscreen app owns the foreground. It never changes game mode.
        static volatile bool active;
        public static bool Active { get { return active; } private set { active = value; } }
        // Guard the very first frame too, before the two-sample fullscreen detector settles.
        internal static bool CoversDisplay(IntPtr h)
        {
            Win32.RECT r;
            Rectangle screen, work;
            bool primary;
            return h != IntPtr.Zero && GetWindowRect(h, out r) && MonitorRect(h, out screen, out work, out primary)
                && Covers(r, screen);
        }

        // Native fullscreen and our own Ctrl+Alt+F both make the shell step aside visually.
        public static bool StepAside { get { return Active || WindowFullscreen.AnyOn(); } }

        // A normal app window is in front (not the desktop, the shell or an empty foreground): drives the dock's auto-hide.
        public static bool AppInFront { get; private set; }

        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);

        [StructLayout(LayoutKind.Sequential)]
        struct WINDOWPLACEMENT { public int length, flags, showCmd; public POINT min, max; public Win32.RECT normal; }
        const int SW_SHOWMAXIMIZED = 3;

        // Windows' own verdict on "this window is maximized". A borderless app maximized by its own code still
        // ends up monitor-sized, and geometry alone could not tell it apart from F11: that misread pulled the
        // dock and the menu bar off screen every time such a window was maximized.
        static bool WasMaximized(IntPtr h)
        {
            var wp = new WINDOWPLACEMENT { length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)) };
            return GetWindowPlacement(h, ref wp) && wp.showCmd == SW_SHOWMAXIMIZED;
        }

        static readonly uint self = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        static int lastTick = Environment.TickCount - 1000;
        static int streak; // consecutive samples that agree on entering native fullscreen
        static IntPtr activeHwnd; // foreground window that owns the current native fullscreen state
        // A hint for the shell hook only. VerifyStillActive revalidates under the state lock.
        internal static IntPtr ActiveWindow { get { return Active ? activeHwnd : IntPtr.Zero; } }
        static IntPtr candidate;
        const int CoverTolerance = 2;

        internal static void NotifyDisplayChange()
        {
            lock (sync) { lastTick = Environment.TickCount - 1000; streak = 0; }
        }

        // Manual-only shortcut/button. Fullscreen state is independent and is never consulted here.
        internal static void ToggleGame()
        {
            if (GameMode.FocusActive)
            {
                GameMode.StopFocus();
                GameMode.SetManual(false);
                return;
            }
            GameMode.SetManual(!GameMode.On);
        }

        internal static bool Due(int now, int start, int delay)
        {
            return unchecked((uint)(now - start)) >= (uint)delay;
        }

        static readonly object sync = new object(); // Update is called from the watchdog, TopBar timer and island thread

        static IntPtr RootForeground()
        {
            IntPtr fg = Win32.GetForegroundWindow();
            if (fg == IntPtr.Zero) return IntPtr.Zero;
            IntPtr root = GetAncestor(fg, 2); // GA_ROOT: a popup/child shouldn't hide the top bar on its own
            if (root == IntPtr.Zero) root = fg;
            if (Cloaked(root)) return IntPtr.Zero;
            return root;
        }

        // DWM hides windows that still report their old bounds: other virtual desktops, suspended UWP
        // frames, windows sliding out of view. They are not in front of the user.
        static bool Cloaked(IntPtr h)
        {
            int hidden;
            return DwmGetWindowAttribute(h, 14, out hidden, 4) == 0 && hidden != 0; // DWMWA_CLOAKED
        }

        // The single exit from native fullscreen: restore cursor clip and remember the timestamp.
        // A renderer can leave a tiny input window in front while switching display modes.
        // Treat it as a visual exclusion only. Never switch the desktop or write to the HWND.
        internal static bool NativeRenderer(string windowClass)
        {
            return string.Equals(windowClass, "RiotWindowClass", StringComparison.Ordinal);
        }
        static int? shellSince;
        internal static bool ShellSettled(int now, ref int? start)
        {
            if (!start.HasValue) start = now;
            return Due(now, start.Value, 450);
        }
        static void Release(string why)
        {
            shellSince = null;
            Active = false;
            streak = 0;
            activeHwnd = IntPtr.Zero;
            candidate = IntPtr.Zero;
            GameMode.PublishImmersive(false);
            Program.Log(why);
        }

        public static void VerifyStillActive()
        {
            lock (sync)
            {
                if (Active && RootForeground() == activeHwnd && IsWindowVisible(activeHwnd) && !NativeMethods.IsIconic(activeHwnd))
                    return;
            }
            Update();
        }

        // Windows' own verdict while a Direct3D exclusive fullscreen app owns the display.
        internal static bool ExclusiveD3D()
        {
            return NotificationState() == 3; // QUNS_RUNNING_D3D_FULL_SCREEN
        }

        // Browsers entering HTML5/video fullscreen from a maximized window keep SW_SHOWMAXIMIZED even after
        // their frame is gone and the window fills the monitor. The shell reports QUNS_BUSY (2) for that
        // foreground fullscreen app, which lets StillCovers accept the geometry without treating an
        // ordinary maximized window as fullscreen.
        static bool ShellFullscreenForeground()
        {
            return NotificationState() == 2; // QUNS_BUSY
        }

        // Some third-party Chromium shells may not mark their video fullscreen window with
        // ITaskbarList2::MarkFullscreenWindow, so Windows does not always report QUNS_BUSY for them.
        internal static bool IsBrowserName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            switch (name.ToLowerInvariant())
            {
                case "chrome": case "msedge": case "firefox": case "brave": case "opera":
                case "vivaldi": case "chromium": case "quark": case "360se": case "360chrome":
                case "360chromex": case "qqbrowser": case "qqbrowserx": case "sogouexplorer":
                case "sogouexplorerx": case "ucbrowser": case "2345explorer": case "liebao":
                case "maxthon": case "waterfox": case "librewolf": case "zen": case "arc":
                case "arcx": case "yandex": case "yandexbrowser": case "whale": case "thorium":
                case "mercury": case "naverwhale":
                    return true;
                default:
                    return false;
            }
        }

        internal static bool IsBrowserWindowClass(string c)
        {
            return c == "Chrome_WidgetWin_1" || c == "MozillaWindowClass";
        }

        static bool BrowserHost(IntPtr h, uint pid)
        {
            try
            {
                if (!IsBrowserWindowClass(WindowClass(h))) return false;
                return IsBrowserName(Proc.Name(pid));
            }
            catch { return false; }
        }

        static int NotificationState()
        {
            try { int state; return SHQueryUserNotificationState(out state) == 0 ? state : 0; }
            catch { return 0; }
        }

        // A borderless or exclusive window can sit a pixel or two inside the monitor after a display-mode or
        // DPI change. Treat a two-pixel inset as covering the screen.
        internal static bool Covers(Win32.RECT r, Rectangle bounds)
        {
            return r.Left <= bounds.Left + CoverTolerance && r.Top <= bounds.Top + CoverTolerance
                && r.Right >= bounds.Right - CoverTolerance && r.Bottom >= bounds.Bottom - CoverTolerance;
        }

        internal static bool StillCovers(IntPtr h)
        {
            if (WindowFullscreen.IsForced(h)) return false;
            Win32.RECT r;
            if (!GetWindowRect(h, out r)) return false;
            Rectangle bounds, work;
            bool primary;
            if (!MonitorRect(h, out bounds, out work, out primary))
            {
                System.Windows.Forms.Screen scr = System.Windows.Forms.Screen.FromHandle(h);
                bounds = scr.Bounds;
            }
            uint pid;
            NativeMethods.GetWindowThreadProcessId(h, out pid);
            bool zoomedFullscreen = ShellFullscreenForeground() || BrowserHost(h, pid);
            return IsTrueFullscreen(r, GetWindowLong(h, -16), GetWindowLong(h, -20), IsZoomed(h), WasMaximized(h),
                ExclusiveD3D(), zoomedFullscreen, bounds);
        }

        // 1.0.0: broad "would Windows pull this window back as a fullscreen game" check used before
        // minimizing another window. It must also recognise a fullscreen game that was minimized into
        // the taskbar (rect is -32000 while iconic; the restored placement still covers the monitor)
        // and the Riot renderer window class.
        internal static bool IsFullscreenThreat(IntPtr h)
        {
            if (h == IntPtr.Zero || !IsWindow(h)) return false;
            if (WindowFullscreen.IsForced(h)) return true;
            if (Active && activeHwnd != IntPtr.Zero && (activeHwnd == h || GetAncestor(activeHwnd, 2) == GetAncestor(h, 2))) return true;
            if (IsShellSurface(h)) return false;
            string c = WindowClass(h);
            if (NativeRenderer(c)) return true;
            if (!NativeMethods.IsIconic(h))
                return IsWindowVisible(h) && StillCovers(h);
            var wp = new WINDOWPLACEMENT { length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)) };
            if (!GetWindowPlacement(h, ref wp)) return false;
            Rectangle bounds, work;
            bool primary;
            if (!MonitorRect(h, out bounds, out work, out primary)) return false;
            int style = GetWindowLong(h, -16), ex = GetWindowLong(h, -20);
            if ((style & 0x00C00000) != 0) return false; // a normal window with a caption
            if ((ex & 0x00000020) != 0) return false; // click-through overlay
            // With a top-anchored app bar/taskbar (work.Top > monitor.Top), Windows stores a minimized
            // borderless window's restored rect shifted up by that inset (same height, bottom short by
            // the inset). Undo the shift before comparing against the full monitor bounds.
            Win32.RECT normal = wp.normal;
            int topInset = work.Top - bounds.Top;
            if (topInset > 0 && topInset <= 64)
            {
                normal.Top += topInset;
                normal.Bottom += topInset;
            }
            return Covers(normal, bounds);
        }

        // Style and geometry rule for "a real fullscreen app window".
        internal static bool IsTrueFullscreen(Win32.RECT r, int style, int exStyle, bool zoomed, bool maximized, bool exclusive, bool zoomedFullscreen, Rectangle bounds)
        {
            if ((style & 0x00C00000) != 0) return false; // WS_CAPTION
            if ((exStyle & 0x00000020) != 0) return false; // WS_EX_TRANSPARENT click-through layer
            if (!Covers(r, bounds)) return false;
            if (exclusive) return true;
            if ((style & 0x00040000) != 0) return false; // WS_THICKFRAME resizable desktop window
            if (zoomed || maximized)
            {
                if (!zoomedFullscreen) return false;
                if (r.Left < bounds.Left || r.Top < bounds.Top || r.Right > bounds.Right || r.Bottom > bounds.Bottom) return false;
            }
            if (r.Left <= bounds.Left - 4 && r.Top <= bounds.Top - 4 && r.Right >= bounds.Right + 4) return false;
            if ((exStyle & 0x00000080) != 0 && (exStyle & 0x00040000) == 0) return false; // WS_EX_TOOLWINDOW without WS_EX_APPWINDOW
            return true;
        }

        // Windows Snipping Tool / Screen Sketch / Game Bar and in-app screenshot overlays cover the
        // whole display for a moment. That is capture UI, not a fullscreen app.
        static bool IsCaptureOverlay(IntPtr h)
        {
            try
            {
                int ex = GetWindowLong(h, -20); // GWL_EXSTYLE
                bool layered = (ex & 0x00080000) != 0; // WS_EX_LAYERED
                bool through = (ex & 0x00000020) != 0; // WS_EX_TRANSPARENT
                if (!layered || !through) return false;
                Win32.RECT r;
                if (!GetWindowRect(h, out r)) return false;
                Rectangle bounds, work;
                bool primary;
                if (!MonitorRect(h, out bounds, out work, out primary)) return false;
                return r.Left <= bounds.Left && r.Top <= bounds.Top && r.Right >= bounds.Right && r.Bottom >= bounds.Bottom;
            }
            catch { return false; }
        }

        static bool IsScreenshotOverlay(IntPtr h, string name)
        {
            if (name == "screensketch" || name == "screenclipper" || name == "screenclip" ||
                name == "gamebar" || name.Contains("snip") || name.Contains("screenshot")) return true;
            if ((GetWindowLong(h, -16) & 0x00C00000) != 0 && (GetWindowLong(h, -20) & 0x000800A8) == 0) return false;
            string title = WinUtil.TitleOf(h) ?? "";
            return title.Contains("截图") || title.IndexOf("screenshot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("screen capture", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("snip", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // The Windows 11 notification centre / calendar flyout is a shell surface, not an app.
        internal static bool IsShellSurface(IntPtr h)
        {
            try
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(h, out pid);
                return ShellOwner(Proc.Name(pid).ToLowerInvariant(), WindowClass(h));
            }
            catch { return false; }
        }

        static string WindowClass(IntPtr h)
        {
            var cls = new StringBuilder(64);
            NativeMethods.GetClassName(h, cls, cls.Capacity);
            return cls.ToString();
        }

        static bool ShellOwner(string name, string c)
        {
            return name == "shellexperiencehost" || name == "shellhost" || name == "startmenuexperiencehost"
                || name == "searchhost" || name == "textinputhost" || name == "widgets" || name == "widgetservice"
                || c == "XamlExplorerHostIslandWindow" || c == "MultitaskingViewFrame"
                || c == "TaskSwitcherWnd" || c == "ForegroundStaging";
        }

        // Native fullscreen detection for the dock/top-bar step-aside only. Manual and focus modes
        // short-circuit this sampler because the shell is already parked by GameMode.
        public static void Update()
        {
            lock (sync)
            {
                int now = Environment.TickCount;
                if (!Due(now, lastTick, 40)) return;
                lastTick = now;
                if (GameMode.UserHeld) return;

                IntPtr fg = RootForeground();
                if (fg == IntPtr.Zero)
                {
                    AppInFront = false;
                    if (Active && ShellSettled(now, ref shellSince)) Release("FS off (desktop)");
                    streak = 0; candidate = IntPtr.Zero;
                    return;
                }
                uint pid;
                NativeMethods.GetWindowThreadProcessId(fg, out pid);
                string owner = Proc.WindowName(pid).ToLowerInvariant();
                string c = WindowClass(fg);
                if (WindowFullscreen.IsForced(fg))
                {
                    AppInFront = true;
                    if (Active) Release("FS off (managed fullscreen)");
                    streak = 0; candidate = IntPtr.Zero;
                    return;
                }
                // Shell flyouts and capture overlays leave the state untouched: a video behind the
                // Alt+Tab switcher or Snipping Tool must not make the dock flash back in.
                if (ShellOwner(owner, c) || IsCaptureOverlay(fg) || IsScreenshotOverlay(fg, owner)) return;
                if (pid == self) return; // our own popup/menu never changes the fullscreen state

                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd")
                {
                    AppInFront = false;
                    if (Active && ShellSettled(now, ref shellSince)) Release("FS off (desktop)");
                    streak = 0; candidate = IntPtr.Zero;
                    return;
                }
                shellSince = null;
                if (!NativeMethods.IsWindowVisible(fg) || NativeMethods.IsIconic(fg))
                {
                    AppInFront = false;
                    if (Active) Release("FS off (hidden)");
                    streak = 0; candidate = IntPtr.Zero;
                    return;
                }
                AppInFront = true;

                // 1.0.5: also adopt the native-fullscreen rule WindowFullscreen already uses for Ctrl+Alt+F
                // (work-area full screen such as Kazumi/Flutter: style keeps caption/sysmenu, window is
                // monitor-sized but anchored at the work-area origin shifted down by the reserved top bar).
                bool fs = NativeRenderer(c) || StillCovers(fg) || ExclusiveD3D() || WindowFullscreen.IsNativeFullscreenWindow(fg);
                if (!fs)
                {
                    if (Active) Release("FS off (windowed)");
                    streak = 0; candidate = IntPtr.Zero;
                    return;
                }
                if (Active)
                {
                    if (fg == activeHwnd) return;
                    // Alt+Tab directly between two fullscreen apps: adopt the new owner without a dock flash.
                    activeHwnd = fg; streak = 0; candidate = IntPtr.Zero;
                    Program.Log("FS owner switched");
                    return;
                }
                if (candidate != fg) { candidate = fg; streak = 0; }
                if (++streak < 2 && !NativeRenderer(c)) return;
                Active = true;
                activeHwnd = fg;
                GameMode.PublishImmersive(true);
                streak = 0; candidate = IntPtr.Zero;
                AlignWorkAreaFullscreen(fg);
                HideStrays();
                Program.Log("FS on (fullscreen)");
            }
        }

        internal static void NotifyEscape()
        {
            lock (sync) { lastTick = Environment.TickCount - 1000; streak = 0; }
        }

        // A managed fullscreen window was restored by the user (hotkey/Esc). Any native-fullscreen state sampled
        // for that exact window is stale now; clear it immediately even if focus fell to the desktop, where the
        // normal ShellSettled grace would otherwise keep StepAside on for 450 ms.
        internal static void ReleaseRestored(IntPtr h)
        {
            lock (sync)
            {
                if (Active && activeHwnd == h)
                    Release("FS off (managed restored)");
            }
        }

        // 1.0.5: Kazumi/Flutter-style native full screen anchors a monitor-sized window at the work-area
        // origin (shifted down by the reserved top bar) instead of the monitor origin. Once the bar and
        // dock step aside, slide that window up to the monitor origin so the full screen has no uncovered
        // strip and its bottom playback controls are not cut off below the screen edge. One move when the
        // full-screen state is adopted; the app keeps its own bounds and restores them itself on exit.
        static void AlignWorkAreaFullscreen(IntPtr h)
        {
            try
            {
                Win32.RECT r;
                if (!GetWindowRect(h, out r)) return;
                Rectangle bounds, work;
                bool primary;
                if (!MonitorRect(h, out bounds, out work, out primary)) return;
                if (bounds.Width <= 0 || bounds.Height <= 0) return;
                int w = r.Right - r.Left, hgt = r.Bottom - r.Top;
                if (w < bounds.Width - 4 || hgt < bounds.Height - 4) return;
                if (!(r.Left <= work.Left + CoverTolerance && r.Top <= work.Top + CoverTolerance
                    && r.Right >= work.Right - CoverTolerance && r.Bottom >= work.Bottom - CoverTolerance)) return;
                if (r.Left == bounds.Left && r.Top == bounds.Top) return;
                if (IsZoomed(h) || WasMaximized(h)) return;
                SetWindowPos(h, IntPtr.Zero, bounds.Left, bounds.Top, 0, 0, 0x0001 | 0x0004 | 0x0010 | 0x4000); // NOSIZE | NOZORDER | NOACTIVATE | NOSENDCHANGING
                Program.Log("FS align work-area fullscreen to monitor origin");
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        static void HideStrays()
        {
            try
            {
                foreach (System.Windows.Forms.Form f in new System.Collections.ArrayList(System.Windows.Forms.Application.OpenForms))
                {
                    string n = f.GetType().Name;
                    if (f.Visible && (n == "GlassPanel" || n == "MenuPopup" || n == "WindowPreview" || n == "DownloadsFan")) f.Hide();
                }
            }
            catch { }
        }
    }

    // Follows the Windows light/dark app theme for the menu popups.
    static class Theme
    {
        public static bool Light;
        public static string Current = "mist-night";

        // Raised only when Refresh() actually flips Light. Every surface -- dock, widgets, shelf, panels --
        // repaints from this one signal, so nothing can be left on the old palette just because it never
        // watched the registry itself.
        public static event Action Changed;

        public static void Refresh()
        {
            bool was = Light;
            string previous = Current;
            try
            {
                string mode = (SetCfg.Get("theme") ?? "mist-night").Trim().ToLowerInvariant();
                mode = Appearance.Resolve(mode);
                Current = mode;
                if (VineWidget.Themes.Get(mode).Id == mode) Light = VineWidget.Themes.Get(mode).Light;
                else if (mode == "light") Light = true;
                else if (mode == "dark" || mode == "aurora") Light = false;
                else
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    {
                        object v = key == null ? null : key.GetValue("AppsUseLightTheme");
                        Light = v is int && (int)v == 1;
                    }
                }
            }
            catch { Light = true; }
            if (was == Light && previous == Current) return;
            Action handler = Changed;
            if (handler != null) { try { handler(); } catch { } }
        }
    }
}
