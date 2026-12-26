// Sleep action used by the top menu, the island power menu and settings.
// Application.SetSuspendState can fail silently on Windows 11 modern standby,
// so enable SeShutdownPrivilege and call the native API; when the native call
// returns immediately without actually suspending, turn the monitor off to
// enter S0 low-power idle.

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    static class PowerActions
    {
        [DllImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool LookupPrivilegeValue(string systemName, string name, out LUID luid);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool AdjustTokenPrivileges(IntPtr tokenHandle, bool disableAllPrivileges,
            ref TokenPrivileges newState, uint bufferLength, IntPtr previousState, IntPtr returnLength);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);

        const uint TokenAdjustPrivileges = 0x0020;
        const uint TokenQuery = 0x0008;
        const uint SePrivilegeEnabled = 0x0002;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct LUID { public uint LowPart; public int HighPart; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct LuidAndAttributes { public LUID Luid; public uint Attributes; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct TokenPrivileges { public uint PrivilegeCount; public LuidAndAttributes Privilege; }

        static bool EnableShutdownPrivilege()
        {
            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), TokenAdjustPrivileges | TokenQuery, out token)) return false;
                LUID luid;
                if (!LookupPrivilegeValue(null, "SeShutdownPrivilege", out luid)) return false;
                var privileges = new TokenPrivileges
                {
                    PrivilegeCount = 1,
                    Privilege = new LuidAndAttributes { Luid = luid, Attributes = SePrivilegeEnabled }
                };
                return AdjustTokenPrivileges(token, false, ref privileges, 0, IntPtr.Zero, IntPtr.Zero);
            }
            catch { return false; }
            finally { if (token != IntPtr.Zero) CloseHandle(token); }
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam,
            uint flags, uint timeout, out IntPtr result);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        const uint WmSysCommand = 0x0112;
        const int ScMonitorPower = 0xF170;
        const uint SmtoAbortIfHung = 0x0002;

        static void TurnOffMonitor()
        {
            try
            {
                IntPtr result;
                bool sent = SendMessageTimeout(new IntPtr(0xffff), WmSysCommand,
                    new IntPtr(ScMonitorPower), new IntPtr(2), SmtoAbortIfHung, 1000, out result) != IntPtr.Zero;
                if (!sent)
                {
                    // A hung top-level window can make the synchronous broadcast time out;
                    // post it asynchronously as a second attempt.
                    PostMessage(new IntPtr(0xffff), WmSysCommand, new IntPtr(ScMonitorPower), new IntPtr(2));
                }
                Program.Log("SLEEP: monitor off message sent=" + sent);
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        public static void Sleep()
        {
            Program.Log("SLEEP: requested");
            try
            {
                EnableShutdownPrivilege();
                var sw = Stopwatch.StartNew();
                bool ok = SetSuspendState(false, true, false);
                sw.Stop();
                if (ok)
                {
                    Program.Log("SLEEP: native SetSuspendState accepted in " + sw.ElapsedMilliseconds + " ms");
                    // On Modern Standby (S0) this API can return TRUE immediately without
                    // suspending anything, so a fast return must still fall through to
                    // the monitor-off path. A real S3 suspend blocks until wake.
                    if (sw.ElapsedMilliseconds >= 1000) return;
                    Program.Log("SLEEP: native returned immediately; treating as Modern Standby no-op");
                }
                else
                {
                    Program.Log("SLEEP: native SetSuspendState failed, error " + Marshal.GetLastWin32Error());
                }
            }
            catch (Exception ex) { Program.Log(ex); }

            // Modern Standby (S0) does not support SetSuspendState; turning the
            // display off is the documented way to enter S0 low-power idle.
            Program.Log("SLEEP: falling back to monitor off");
            TurnOffMonitor();
        }
    }
}
