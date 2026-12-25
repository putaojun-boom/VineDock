using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace VineDock
{
    // Explorer 外壳和"打开文档/文件夹"的统一入口。
    //
    // 2.1.8 的根因：程序坞右键"强制关闭"会把承载任务栏与桌面的 explorer.exe
    // 一起结束，桌面瞬间变成纯黑；之后再用 ShellExecute 打开文件夹也会失败。
    // 这里把三件事集中起来：判断外壳是否还活着、必要时先把外壳拉起来、
    // 再用不依赖外壳的 explorer.exe 命令行打开目标。所有失败都写日志，不再静默。
    static class ShellOpen
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindow(string cls, string title);

        static void Log(string text)
        {
            try { Program.Log("SHELLOPEN " + text); } catch { }
        }

        static void Log(Exception ex)
        {
            try { Program.Log(ex); } catch { }
        }

        // 任务栏和桌面窗口都属于外壳。任何一个是活的，ShellExecute 就还能用。
        public static bool ShellRunning()
        {
            try
            {
                return FindWindow("Shell_TrayWnd", null) != IntPtr.Zero
                    || FindWindow("Progman", null) != IntPtr.Zero;
            }
            catch { return false; }
        }

        // 只认 explorer.exe 本身，不把 shell: 链接和普通文件夹误判成外壳。
        public static bool IsExplorerTarget(string target)
        {
            if (string.IsNullOrEmpty(target)) return false;
            string t = target.Trim().Trim('"');
            if (t.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) return false;
            string name = Path.GetFileNameWithoutExtension(t);
            return string.Equals(name, "explorer", StringComparison.OrdinalIgnoreCase);
        }

        static string ExplorerExe()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        }

        static bool StartExplorer(string arguments)
        {
            try
            {
                ProcessStartInfo psi = arguments == null
                    ? new ProcessStartInfo(ExplorerExe())
                    : new ProcessStartInfo(ExplorerExe(), arguments);
                // 关键：不要 UseShellExecute。外壳已经死掉时，ShellExecute 本身就是坏的，
                // 直接 CreateProcess 才能把 explorer.exe 重新拉起来。
                psi.UseShellExecute = false;
                psi.WorkingDirectory = Path.GetDirectoryName(ExplorerExe());
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                Log("start explorer args=" + (arguments ?? "<none>") + " failed: " + ex.Message);
                return false;
            }
        }

        // 外壳不在时把它拉起来，最多等 3 秒。恢复任务栏/桌面之后再打开目标，
        // 这样右键"在文件夹中显示"、程序坞资源管理器图标都不会石沉大海。
        public static bool EnsureShell()
        {
            if (ShellRunning()) return true;
            Log("shell missing, restarting explorer.exe");
            if (!StartExplorer(null)) return false;
            for (int i = 0; i < 30; i++)
            {
                Thread.Sleep(100);
                if (ShellRunning()) return true;
            }
            return ShellRunning();
        }

        // 修复中心：完整重启外壳，确保任务栏、桌面和托盘重新挂载。会关闭当前资源管理器窗口。
        public static bool RestartExplorer()
        {
            try
            {
                Log("restart explorer requested");
                foreach (Process p in Process.GetProcessesByName("explorer"))
                {
                    try { if (!p.HasExited) p.Kill(); } catch { }
                    try { p.Dispose(); } catch { }
                }
                Thread.Sleep(500);
                if (!ShellRunning()) StartExplorer(null);
                for (int i = 0; i < 80; i++)
                {
                    Thread.Sleep(100);
                    if (ShellRunning())
                    {
                        Log("explorer restarted");
                        return true;
                    }
                    if (i == 15 && !ShellRunning()) StartExplorer(null);
                }
                Log("explorer restart timed out");
                return ShellRunning();
            }
            catch (Exception ex)
            {
                Log(ex);
                return false;
            }
        }

        // 程序坞里的“文件资源管理器”按钮：外壳在不在都要打开一个真实的文件夹窗口。
        // 旧实现只 Process.Start(explorer.exe)，外壳被杀后这个调用没有窗口可显示，
        // 用户看到的就是“点了程序坞按钮，文档页面打不开”。
        public static bool OpenExplorer(string target)
        {
            bool wasRunning = ShellRunning();
            if (!wasRunning) EnsureShell();

            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string arguments = Directory.Exists(documents) ? "\"" + documents + "\"" : "shell:Documents";
            bool ok = StartExplorer(arguments);
            if (!ok)
            {
                Thread.Sleep(300);
                ok = StartExplorer(arguments);
            }
            Log("open explorer target=" + (target ?? "<null>") + " shellWasRunning=" + wasRunning + " ok=" + ok);
            return ok;
        }

        // 打开文件或文件夹。优先让关联程序处理；外壳不在时先恢复外壳，再退回 explorer.exe。
        public static bool Open(string target)
        {
            if (string.IsNullOrEmpty(target)) return false;
            if (IsExplorerTarget(target)) return OpenExplorer(target);
            if (!ShellRunning()) EnsureShell();

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(target) { UseShellExecute = true };
                if (File.Exists(target)) psi.WorkingDirectory = Path.GetDirectoryName(target);
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                Log("open " + target + " failed: " + ex.Message);
                try
                {
                    if (Directory.Exists(target) || File.Exists(target))
                    {
                        ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "\"" + target + "\"") { UseShellExecute = false };
                        Process.Start(psi);
                        return true;
                    }
                }
                catch (Exception ex2) { Log(ex2); }
                return false;
            }
        }

        // 在文件夹中显示某个文件。
        public static bool Locate(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (!ShellRunning()) EnsureShell();
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = false };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                Log("locate " + path + " failed: " + ex.Message);
                return false;
            }
        }
    }
}
