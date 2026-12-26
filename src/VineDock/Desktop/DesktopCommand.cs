using System;
using System.Runtime.InteropServices;
using System.Text;

namespace VineDock
{
    // Explorer records which windows were minimized. Don't restore unrelated windows,
    // synthesize keystrokes, or enumerate processes on a timer.
    internal static class DesktopCommand
    {
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        static extern int GetWindowLong(IntPtr window, int index);
        const int ExStyle = -20, ToolWindow = 0x80, NoActivate = 0x08000000;
        static bool pendingRestore;

        internal static bool ShouldRestore(bool pending, string foregroundClass, bool passive)
        {
            if (!pending) return false;
            return passive || string.IsNullOrEmpty(foregroundClass) ||
                foregroundClass == "Progman" || foregroundClass == "WorkerW" ||
                foregroundClass == "Shell_TrayWnd" || foregroundClass == "Shell_SecondaryTrayWnd";
        }

        internal static void Toggle()
        {
            var foreground = Win32.GetForegroundWindow();
            var name = new StringBuilder(128);
            NativeMethods.GetClassName(foreground, name, name.Capacity);
            // Desktop widgets, menu popups and no-activate dock surfaces can keep focus
            // even while every regular window has been minimized.
            bool passive = NativeMethods.IsIconic(foreground) ||
                (GetWindowLong(foreground, ExStyle) & (ToolWindow | NoActivate)) != 0;
            bool restore = ShouldRestore(pendingRestore, name.ToString(), passive);
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
            try
            {
                if (restore) ((dynamic)shell).UndoMinimizeAll();
                else ((dynamic)shell).MinimizeAll();
                pendingRestore = !restore;
            }
            finally { if (Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell); }
        }
    }
}
