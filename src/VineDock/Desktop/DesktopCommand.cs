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
        [DllImport("user32.dll")]
        static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")]
        static extern bool IsWindow(IntPtr window);
        const int ExStyle = -20, ToolWindow = 0x80, NoActivate = 0x08000000;

        [ComImport, Guid("a5cd92ff-29be-454c-8d04-d82879fb3f1b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVirtualDesktopManager
        {
            [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr topLevelWindow, out bool onCurrentDesktop);
            [PreserveSig] int GetWindowDesktopId(IntPtr topLevelWindow, out Guid desktopId);
            [PreserveSig] int MoveWindowToDesktop(IntPtr topLevelWindow, ref Guid desktopId);
        }
        [ComImport, Guid("aa509086-5ca9-4c25-8f95-589d3c07b48a")]
        class VirtualDesktopManager { }

        static bool pendingRestore;
        static IntPtr pendingShell;
        static IntPtr pendingForeground;
        static Guid pendingDesktop;
        static bool pendingDesktopValid;

        internal static bool ShouldRestore(bool pending, string foregroundClass, bool passive)
        {
            if (!pending) return false;
            return passive || string.IsNullOrEmpty(foregroundClass) ||
                foregroundClass == "Progman" || foregroundClass == "WorkerW" ||
                foregroundClass == "Shell_TrayWnd" || foregroundClass == "Shell_SecondaryTrayWnd";
        }

        // 只有外壳（Explorer）、记录窗口和虚拟桌面都没变时，上次的“恢复”意图才仍然有效。
        // 用户切虚拟桌面、关闭记录窗口或 Explorer 重启后，旧意图失效，下一次点击按“显示桌面”处理。
        internal static bool IntentStillValid(IntPtr currentShell, IntPtr recordedShell, bool windowStillExists,
            bool desktopComparable, Guid recordedDesktop, Guid currentDesktop)
        {
            if (currentShell != recordedShell) return false;
            if (!windowStillExists) return false;
            if (desktopComparable && !recordedDesktop.Equals(currentDesktop)) return false;
            return true;
        }

        static bool TryDesktopId(IntPtr window, out Guid desktop)
        {
            desktop = Guid.Empty;
            if (window == IntPtr.Zero) return false;
            try
            {
                var manager = (IVirtualDesktopManager)new VirtualDesktopManager();
                try
                {
                    return manager.GetWindowDesktopId(window, out desktop) == 0 && desktop != Guid.Empty;
                }
                finally { if (Marshal.IsComObject(manager)) Marshal.ReleaseComObject(manager); }
            }
            catch { return false; }
        }

        internal static void ResetRestore()
        {
            pendingRestore = false;
            pendingShell = pendingForeground = IntPtr.Zero;
            pendingDesktopValid = false;
        }

        // A passive tool window may not have a usable desktop ID. Ask the shell
        // whether the original window is still on the current desktop as well.
        static bool HasLeftDesktop(IntPtr original)
        {
            if (original == IntPtr.Zero) return false;
            try
            {
                var manager = (IVirtualDesktopManager)new VirtualDesktopManager();
                try
                {
                    bool here;
                    return manager.IsWindowOnCurrentVirtualDesktop(original, out here) == 0 && !here;
                }
                finally { if (Marshal.IsComObject(manager)) Marshal.ReleaseComObject(manager); }
            }
            catch (COMException) { return false; }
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
            IntPtr shellWindow = IntPtr.Zero;
            try { shellWindow = GetShellWindow(); } catch { }
            Guid currentDesktop;
            bool haveDesktop = TryDesktopId(foreground, out currentDesktop);
            if (pendingRestore)
            {
                bool alive = pendingForeground == IntPtr.Zero || IsWindow(pendingForeground);
                bool comparable = pendingDesktopValid && haveDesktop;
                if (!IntentStillValid(shellWindow, pendingShell, alive, comparable, pendingDesktop, currentDesktop) ||
                    HasLeftDesktop(pendingForeground)) ResetRestore();
            }
            bool restore = ShouldRestore(pendingRestore, name.ToString(), passive);
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
            try
            {
                if (restore) ((dynamic)shell).UndoMinimizeAll();
                else ((dynamic)shell).MinimizeAll();
                pendingRestore = !restore;
                if (pendingRestore)
                {
                    pendingShell = shellWindow;
                    pendingForeground = foreground;
                    pendingDesktop = currentDesktop;
                    pendingDesktopValid = haveDesktop;
                }
                else
                {
                    pendingForeground = IntPtr.Zero;
                    pendingDesktopValid = false;
                }
            }
            finally { if (Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell); }
        }
    }
}