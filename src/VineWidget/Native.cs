using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace VineWidget
{
    static class Native
    {
        public const int GWL_HWNDPARENT = -8;
        public const int WS_EX_LAYERED = 0x80000;
        public const int WS_EX_TOOLWINDOW = 0x80;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll")]
        static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        [StructLayout(LayoutKind.Sequential)]
        struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        static extern IntPtr WindowFromPoint(POINT point);

        public static IntPtr WindowAt(Point point)
        {
            POINT native;
            native.X = point.X;
            native.Y = point.Y;
            try { return WindowFromPoint(native); }
            catch { return IntPtr.Zero; }
        }

        [DllImport("user32.dll")]
        static extern uint GetDpiForWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr hWnd, int flags);

        // 1.6.14: monitor-level DPI, unaffected by the calling process' DPI awareness.
        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

        public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr value)
        {
            if (IntPtr.Size == 8) return SetWindowLongPtr64(hWnd, nIndex, value);
            return new IntPtr(SetWindowLong32(hWnd, nIndex, value.ToInt32()));
        }

        public static void SetOwnerDesktop(IntPtr hWnd)
        {
            try
            {
                SetWindowLongPtr(hWnd, GWL_HWNDPARENT, GetDesktopWindow());
            }
            catch { }
        }

        public static void LowerToBottom(IntPtr hWnd)
        {
            try
            {
                SetWindowPos(hWnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            catch { }
        }

        public static float GetDpiScale(IntPtr hWnd)
        {
            // 1.6.14: GetDpiForWindow follows the *window's* awareness context, so a window
            // that was created before a display change can report 96 while the monitor really
            // runs at 144. That halved the logical canvas and was one half of the "overlapping
            // after a resolution change" report. Ask the monitor directly first; it reports the
            // effective DPI regardless of process awareness.
            try
            {
                IntPtr monitor = hWnd != IntPtr.Zero
                    ? MonitorFromWindow(hWnd, 2 /* MONITOR_DEFAULTTONEAREST */)
                    : IntPtr.Zero;
                if (monitor != IntPtr.Zero)
                {
                    uint mx, my;
                    if (GetDpiForMonitor(monitor, 0 /* MDT_EFFECTIVE_DPI */, out mx, out my) == 0 &&
                        mx >= 72 && mx <= 480)
                        return mx / 96f;
                }
            }
            catch { }
            try
            {
                uint dpi = GetDpiForWindow(hWnd);
                if (dpi >= 72 && dpi <= 480) return dpi / 96f;
            }
            catch { }
            return 1f;
        }
    }
}
