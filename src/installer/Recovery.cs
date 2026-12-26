// VineDock 崩溃恢复工具（RC5 重写）
//
// 旧实现：等父进程退出后，用 Mutex.OpenExisting 判断"是否已有新实例"，
// 拿不到锁就执行 /restore。RC5 实测：父进程被 TerminateProcess 杀掉后，
// 这里直接以 1 退出，任务栏和桌面图标都留在隐藏状态（05B 复现）。
// 判定绑在一个易受异常影响的具名互斥体上，任何非 WaitHandleCannotBeOpenedException
// 的异常都会冲到外层 catch，恢复动作根本没执行。
//
// 现在：改为枚举同名进程判断新实例（relaunch / 更新交接时跳过恢复），
// /restore 重试 3 次，全过程写 %LOCALAPPDATA%\VineDock\recovery.log。

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

class Recovery
{
    static string LogPath()
    {
        try
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VineDock", "recovery.log");
        }
        catch { return null; }
    }

    static void Log(string text)
    {
        try
        {
            string path = LogPath();
            if (path == null) return;
            string dir = Path.GetDirectoryName(path);
            if (dir != null && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + text + "\r\n");
        }
        catch { }
    }

    // 同一会话里还有别的 VineDock 进程。更新或守卫重启会在 1 秒内拉起新的实例，
    // 新实例自己会恢复外壳，监视器不能插手。
    static bool SameDock(string image, int session, string expected, int currentSession)
    {
        return session == currentSession && !String.IsNullOrEmpty(image) &&
            String.Equals(image, expected, StringComparison.OrdinalIgnoreCase);
    }

    static bool OtherDockRunning()
    {
        string expected = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VineDock.exe");
        int session;
        using (var self = Process.GetCurrentProcess()) session = self.SessionId;
        Process[] docks = Process.GetProcessesByName("VineDock");
        try
        {
            foreach (Process p in docks)
            {
                try
                {
                    if (p.SessionId == session && !p.HasExited &&
                        SameDock(p.MainModule.FileName, p.SessionId, expected, session)) return true;
                }
                catch (InvalidOperationException) { continue; }
                catch (System.ComponentModel.Win32Exception ex) { Log("replacement check: " + ex.Message); }
            }
            return false;
        }
        finally { foreach (Process p in docks) p.Dispose(); }
    }

    // ---- "外壳是否还处于隐藏状态" -------------------------------------
    // VineDock 隐藏任务栏/桌面图标用的是把窗口区域裁成空矩形，退出时清掉区域并删除
    // taskbar-state.txt。所以"状态文件还在"或"窗口区域仍是 NULLREGION"就是真没恢复。
    // 正常退出已经自己恢复干净，监视器再跑一次 /restore 只会多一次无谓的闪烁。

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr FindWindow(string cls, string title);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool EnumWindows(EnumProc cb, IntPtr param);

    delegate bool EnumProc(IntPtr hWnd, IntPtr param);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern int GetWindowRgn(IntPtr hWnd, IntPtr hRgn);

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);

    static bool ClippedAway(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        IntPtr rgn = CreateRectRgn(0, 0, 0, 0);
        if (rgn == IntPtr.Zero) return false;
        int type = GetWindowRgn(hwnd, rgn);
        DeleteObject(rgn);
        return type == 1; // NULLREGION: 整块被裁掉
    }

    static bool DesktopIconsClipped()
    {
        bool clipped = false;
        try
        {
            EnumWindows(delegate(IntPtr top, IntPtr p)
            {
                IntPtr view = FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (view != IntPtr.Zero)
                {
                    IntPtr list = FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
                    if (ClippedAway(list)) { clipped = true; return false; }
                }
                return true;
            }, IntPtr.Zero);
        }
        catch { }
        return clipped;
    }

    static bool ShellStillHidden()
    {
        try
        {
            string state = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "taskbar-state.txt");
            if (File.Exists(state)) return true;
            if (ClippedAway(FindWindow("Shell_TrayWnd", null))) return true;
            if (DesktopIconsClipped()) return true;
        }
        catch { }
        return false;
    }

    // 2.1.8: 如果 VineDock 崩溃时 explorer.exe 外壳也已经被结束，先把它拉起来，
    // 否则 /restore 只能恢复一个不存在的任务栏，桌面会一直是黑的。
    static void EnsureExplorerShell()
    {
        try
        {
            if (FindWindow("Shell_TrayWnd", null) != IntPtr.Zero || FindWindow("Progman", null) != IntPtr.Zero) return;
            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            Log("explorer shell missing; restarting " + exe);
            var psi = new ProcessStartInfo(exe) { UseShellExecute = false };
            psi.WorkingDirectory = Path.GetDirectoryName(exe);
            Process.Start(psi);
            for (int i = 0; i < 20; i++)
            {
                Thread.Sleep(100);
                if (FindWindow("Shell_TrayWnd", null) != IntPtr.Zero || FindWindow("Progman", null) != IntPtr.Zero) return;
            }
        }
        catch (Exception ex) { Log("restart explorer failed: " + ex.Message); }
    }

    [STAThread]
    static int Main(string[] args)
    {
        string dock = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VineDock.exe");
        Log("start args=" + string.Join(" ", args));

        try
        {
            if (args.Length != 0)
            {
                int pid;
                if (!int.TryParse(args[0], out pid)) { Log("bad pid argument"); return 1; }

                int exit;
                try
                {
                    using (Process parent = Process.GetProcessById(pid))
                    {
                        int session;
                        using (var self = Process.GetCurrentProcess()) session = self.SessionId;
                        if (!SameDock(parent.MainModule.FileName, parent.SessionId, dock, session))
                        {
                            Log("watched process belongs to another image or session");
                            return 1;
                        }
                        parent.WaitForExit();
                        exit = parent.ExitCode;
                    }
                }
                catch (Exception ex)
                {
                    // 还没拿到句柄进程就已经没了：同样按崩溃处理。
                    Log("parent handle unavailable: " + ex.Message);
                    exit = -1;
                }

                Log("parent exit=" + exit);
                if (exit == 0) { Log("clean exit; nothing to restore"); return 0; }

                // 崩溃。给重新拉起的副本 2 秒接管窗口，再恢复外壳。
                for (int i = 0; i < 5; i++)
                {
                    if (OtherDockRunning()) { Log("replacement instance running; skip restore"); return 0; }
                    Thread.Sleep(400);
                }

                EnsureExplorerShell();
                if (!ShellStillHidden()) { Log("shell already restored by the exiting instance; skip restore"); return 0; }

                Log("no replacement and shell still hidden; restoring");
                for (int attempt = 1; attempt <= 3; attempt++)
                {
                    try
                    {
                        if (OtherDockRunning()) { Log("replacement took over during recovery"); return 0; }
                        Log("restore attempt " + attempt);
                        var psi = new ProcessStartInfo(dock, "/restore");
                        psi.UseShellExecute = false;
                        psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                        using (Process p = Process.Start(psi))
                        {
                            if (!p.WaitForExit(10000))
                            {
                                Log("restore timed out; no parallel restore started");
                                return 1;
                            }
                            Log("restore exit=" + p.ExitCode);
                            if (p.ExitCode == 0)
                            {
                                Thread.Sleep(150);
                                if (OtherDockRunning() || !ShellStillHidden()) return 0;
                                Log("shell still hidden after restore");
                            }
                        }
                    }
                    catch (Exception ex) { Log("restore failed: " + ex.Message); }
                    Thread.Sleep(1000);
                }
                return 1;
            }

            // 交互式使用（用户直接双击恢复工具）。
            using (Process p = Process.Start(new ProcessStartInfo(dock, "/restore") { UseShellExecute = false }))
            {
                p.WaitForExit();
                return p.ExitCode;
            }
        }
        catch (Exception ex)
        {
            Log("fatal " + ex);
            if (args.Length == 0) MessageBox.Show("请确认 VineDock.exe 与恢复工具在同一目录。\n" + ex.Message, "VineDock");
            return 1;
        }
    }
}
