using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VineDockUninstaller
{
    static class Program
    {
        const string AppName = "VineDock";
        internal const string Version = VineRelease.Version;

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                File.AppendAllText(Path.Combine(Path.GetTempPath(), "VineDock-uninstall-trace.txt"),
                    DateTime.Now + " args=" + string.Join(" ", args) + "\r\n");
            }
            catch { }

            bool silent = HasArg(args, "/S");
            bool purge = HasArg(args, "/PURGE");
            bool fromTemp = HasArg(args, "/FROMTEMP");

            string snapDir = ArgValue(args, "/SNAP=");
            if (!string.IsNullOrEmpty(snapDir)) { UninstallForm.SnapAll(snapDir); return 0; }

            string dir = ArgValue(args, "/D=");
            if (string.IsNullOrEmpty(dir)) dir = ReadInstallDir();
            if (string.IsNullOrEmpty(dir)) dir = Path.GetDirectoryName(Application.ExecutablePath);
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VineDock", "bin");
            dir = Path.GetFullPath(dir).TrimEnd('\\');

            // An uninstaller cannot delete the folder that contains itself.  Copy it to
            // TEMP, then let that copy remove the real installation directory.
            if (!fromTemp && IsInside(dir, Application.ExecutablePath))
            {
                try
                {
                    string temp = Path.Combine(Path.GetTempPath(), "VineDock-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
                    File.Copy(Application.ExecutablePath, temp, true);
                    string extra = " /FROMTEMP /D=\"" + dir + "\"";
                    if (silent) extra += " /S";
                    if (purge) extra += " /PURGE";
                    Process.Start(new ProcessStartInfo(temp, extra) { UseShellExecute = false });
                    return 0;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("无法启动卸载程序：\n" + ex.Message, AppName + " 卸载", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (silent)
            {
                try
                {
                    DoUninstall(dir, purge, null);
                    SelfDelete();
                    return 0;
                }
                catch (Exception ex)
                {
                    try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "VineDock-uninstall.log"), DateTime.Now + " FAIL " + ex + "\r\n"); } catch { }
                    return 1;
                }
            }

            using (var form = new UninstallForm(dir))
            {
                Application.Run(form);
                return form.ExitCode;
            }
        }

        static bool HasArg(string[] args, string name)
        {
            foreach (string a in args) if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static string ArgValue(string[] args, string prefix)
        {
            foreach (string a in args)
                if (a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return a.Substring(prefix.Length).Trim('"', ' ');
            return null;
        }

        static bool IsInside(string dir, string file)
        {
            try
            {
                string d = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
                return Path.GetFullPath(file).StartsWith(d, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        internal static string ReadInstallDir()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppName))
                {
                    string s = k == null ? null : k.GetValue("InstallLocation") as string;
                    if (!string.IsNullOrEmpty(s)) return s;
                }
            }
            catch { }
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppName))
                {
                    string s = k == null ? null : k.GetValue("InstallLocation") as string;
                    if (!string.IsNullOrEmpty(s)) return s;
                }
            }
            catch { }
            return null;
        }

        internal static void SelfDelete()
        {
            try
            {
                string exe = Path.GetFullPath(Application.ExecutablePath);
                string temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\') + "\\";
                if (!exe.StartsWith(temp, StringComparison.OrdinalIgnoreCase)) return;
                string args = "/c ping 127.0.0.1 -n 3 >nul & del /f /q \"" + exe + "\"";
                Process.Start(new ProcessStartInfo("cmd.exe", args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
            catch { }
        }

        internal static void DoUninstall(string dir, bool purge, Action<string> status)
        {
            string marker=Path.Combine(dir,"version.txt");
            if(!Directory.Exists(dir) || (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0 ||
               !File.Exists(marker) || !File.ReadAllText(marker).StartsWith("VineDock ",StringComparison.Ordinal) ||
               (!File.Exists(Path.Combine(dir,"VineDock.exe")) && !File.Exists(Path.Combine(dir,"VineIsland.exe"))))
                throw new IOException("未找到有效的 VineDock 安装目录。请从已安装的程序目录运行卸载程序。");
            Report(status, "正在关闭 VineDock…");
            InstallationProcesses.Stop(dir);

            // Remove autostart before restoring the shell: a guard task must not relaunch
            // VineDock while the uninstaller is putting the taskbar back.
            Report(status, "正在清理开机启动…");
            RemoveStartup();
            Thread.Sleep(450);

            Report(status, "正在恢复任务栏和桌面图标…");
            RestoreShell(dir);

            Report(status, "正在删除快捷方式…");
            RemoveShortcuts();

            Report(status, "正在删除安装文件…");
            DeleteInstallDir(dir);

            // Legacy LocalSend entries live in the shell context menu and SendTo. They are not undone by deleting the install
            // folder, so every uninstall cleans them without touching already received files.
            Report(status, "正在清理右键菜单与旧版局域网传输残留…");
            RemoveShellVerbs();

            Report(status, "正在清理托盘残留…");
            RemoveTrayRecords();

            Report(status, "正在清理卸载信息…");
            RemoveRegistry();

            if (purge)
            {
                Report(status, "正在删除个人设置和缓存…");
                DeleteAppData();
            }

            Report(status, "卸载完成");
        }

        static void Report(Action<string> status, string text)
        {
            try { if (status != null) status(text); } catch { }
        }

        // The app hides the Windows taskbar and may hide the Explorer desktop icon list.
        // Killing it does not undo either, so every uninstall restores both before
        // deleting the install folder (which also holds taskbar-state.txt).
        const uint ABM_SETSTATE = 10, ABS_ALWAYSONTOP = 2;
        const int SW_SHOW = 5, SW_SHOWNA = 8;
        const uint WM_SETTINGCHANGE = 0x1A, SMTO_ABORTIFHUNG = 2;
        const int RestoreTimeoutMs = 1000;

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int L, T, R, B; }

        [StructLayout(LayoutKind.Sequential)]
        struct APPBARDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);

        static void RestoreShell(string dir)
        {
            try
            {
                // VineDock never changes the Windows AppBar state; it only hides the taskbar
                // window. Restoring therefore only re-shows the same window. Writing the AppBar
                // state or sending WM_SETTINGCHANGE here makes Explorer recompute the work area
                // and reflow every desktop icon.
                ShowTaskbarWindows();
                ShowDesktopIcons();
                Thread.Sleep(250);
                ShowTaskbarWindows(); // Explorer repaints the bar asynchronously
            }
            catch { }
        }


        static void ShowTaskbarWindows()
        {
            IntPtr main = FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero)
            {
                // The app hides the bar by emptying its window region; clear it first, then make
                // sure the window itself is visible (old builds used SW_HIDE).
                SetWindowRgn(main, IntPtr.Zero, true);
                ShowWindowAsync(main, SW_SHOW);
            }
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            {
                SetWindowRgn(h, IntPtr.Zero, true);
                ShowWindowAsync(h, SW_SHOW);
            }
        }

        static void ShowDesktopIcons()
        {
            IntPtr defView = FindWindow("Progman", null);
            defView = defView == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(defView, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView == IntPtr.Zero)
            {
                IntPtr w = IntPtr.Zero;
                while ((w = FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero)
                {
                    IntPtr x = FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (x != IntPtr.Zero) { defView = x; break; }
                }
            }
            // Newer builds hide the icon list with an empty window region, not SW_HIDE.
            // Clearing the region restores painting without making Explorer rebuild/reflow
            // the desktop icon layout. Only an old build that really hid the window needs ShowWindow.
            if (defView != IntPtr.Zero && !IsWindowVisible(defView)) ShowWindow(defView, SW_SHOW);
            IntPtr list = defView == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
            if (list != IntPtr.Zero)
            {
                if (!IsWindowVisible(list)) ShowWindow(list, SW_SHOW);
                SetWindowRgn(list, IntPtr.Zero, true);
            }
        }

        static void RemoveShortcuts()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);

            TryDelete(Path.Combine(desktop, AppName + ".lnk"));
            TryDelete(Path.Combine(programs, AppName + ".lnk"));
            TryDelete(Path.Combine(programs, "卸载 " + AppName + ".lnk"));
            TryDelete(Path.Combine(startup, AppName + ".lnk"));
            string group=Path.Combine(programs,AppName);
            if(Directory.Exists(group) && (File.GetAttributes(group)&FileAttributes.ReparsePoint)==0) {
                foreach(string link in new[]{"VineDock","卸载 VineDock","恢复 Windows 任务栏","VineDock 安全模式","VineDock 设置","VineDock 镜像"})
                    TryDelete(Path.Combine(group,link+".lnk"));
                try { Directory.Delete(group,false); } catch {}
            }

            // "VineDock 设置" / "VineDock 镜像" are created by the installer straight into Programs, not into the
            // VineDock folder, so deleting the folder never removed them and they survived as dead links.
            foreach (string suffix in new string[] { " 设置", " 镜像", " 卸载" })
            {
                TryDelete(Path.Combine(programs, AppName + suffix + ".lnk"));
                TryDelete(Path.Combine(desktop, AppName + suffix + ".lnk"));
            }
        }

        static void RemoveStartup()
        {
            TryDeleteRunValue("VineDock");

            foreach (string task in new[] { "VineDockGuard", "VineDockAutoStart" })
                RunHidden("schtasks.exe", "/Delete /TN " + task + " /F");
        }

        static void TryDeleteRunValue(string name)
        {
            try
            {
                using (RegistryKey run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                    if (run != null) run.DeleteValue(name, false);
            }
            catch { }
        }


        // Legacy LocalSend shell verbs and per-user state are always removed on uninstall, including
        // non-purge uninstalls. Files already received under Downloads\LocalSend are left untouched.
        static void RemoveShellVerbs()
        {
            string[] verbs = new string[]
            {
                @"Software\Classes\*\shell\VineDockLocalSend",
                @"Software\Classes\Directory\shell\VineDockLocalSend",
                @"Software\Classes\Directory\Background\shell\VineDockLocalSend"
            };
            foreach (string verb in verbs)
            {
                TryDeleteKey(Registry.CurrentUser, verb);
                try { TryDeleteKey(Registry.ClassesRoot, verb.Substring(@"Software\Classes\".Length)); } catch { }
            }
            string roaming = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName);
            string sendTo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\SendTo");
            TryDelete(Path.Combine(sendTo, "Send with LocalSend.lnk"));
            TryDelete(Path.Combine(sendTo, "AirDrop (VineDock).lnk"));
            TryDelete(Path.Combine(roaming, "localsend.pfx"));
            TryDelete(Path.Combine(roaming, "localsend-auto.txt"));
            TryDelete(Path.Combine(roaming, "localsend-folder.txt"));
            TryDelete(Path.Combine(roaming, "transfer-status.txt"));
        }

        // Windows keeps one record per tray icon it has ever displayed. Once the exe is gone those records
        // survive as ghost entries in the "hidden icons" list, so drop the ones that point at us and no longer
        // resolve. A path that still exists (a copy installed elsewhere) is left untouched.
        static void RemoveTrayRecords()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings", true))
                {
                    if (k == null) return;
                    foreach (string name in k.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey sub = k.OpenSubKey(name, true))
                            {
                                if (sub == null) continue;
                                object v = sub.GetValue("ExecutablePath");
                                string exe = v == null ? "" : v.ToString();
                                if (exe.IndexOf("VineDock", StringComparison.OrdinalIgnoreCase) < 0 &&
                                    exe.IndexOf("VineWidget", StringComparison.OrdinalIgnoreCase) < 0) continue;
                                if (File.Exists(exe)) continue;
                                k.DeleteSubKeyTree(name, false);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        static void RemoveRegistry()
        {
            TryDeleteKey(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppName);
            try { TryDeleteKey(Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppName); } catch { }
        }

        static void TryDeleteKey(RegistryKey root, string path)
        {
            try { root.DeleteSubKeyTree(path, false); } catch { }
        }

        static void DeleteInstallDir(string dir)
        {
            if (!Directory.Exists(dir)) return;

            if ((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0) return;
            string version=Path.Combine(dir,"version.txt");
            if (!File.Exists(version) || !File.ReadAllText(version).StartsWith("VineDock ",StringComparison.Ordinal)) return;
            if (!File.Exists(Path.Combine(dir,"VineDock.exe")) && !File.Exists(Path.Combine(dir,"VineIsland.exe"))) return;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("installed-icons.txt"))
            using(var reader=new StreamReader(stream))
            using(var hash=System.Security.Cryptography.SHA256.Create()) {
                string line;
                while((line=reader.ReadLine())!=null) {
                    string[] parts=line.Split('|');
                    if(parts.Length!=3 || (parts[0]!="icons" && parts[0]!="icons-dark") || Path.GetFileName(parts[1])!=parts[1]) continue;
                    string folder=Path.Combine(dir,parts[0]);
                    string file=Path.Combine(folder,parts[1]);
                    try {
                        if(!File.Exists(file) || (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0) continue;
                        using(var input=File.OpenRead(file))
                            if(BitConverter.ToString(hash.ComputeHash(input)).Replace("-","")!=parts[2]) continue;
                        TryDelete(file);
                    } catch(IOException) {} catch(UnauthorizedAccessException) {}
                }
            }
            foreach(string folder in new[]{"icons","icons-dark"}) {
                string sub=Path.Combine(dir,folder);
                try { if(Directory.Exists(sub) && (File.GetAttributes(sub)&FileAttributes.ReparsePoint)==0) Directory.Delete(sub,false); } catch {}
            }
            foreach(string name in new[]{"VineIsland.exe","VineDockRecovery.exe","VineDock.exe","settings.ico","mirror.ico","apps.ico","vinedock.ico","Uninstall.exe","launchpad-usage.txt","launchpad-sort.txt","taskbar-state.txt","nightlight.log"}) {
                string file=Path.Combine(dir,name);
                for(int i=0;i<6 && File.Exists(file);i++) { TryDelete(file); if(File.Exists(file)) Thread.Sleep(250); }
                if(File.Exists(file)) throw new IOException("请关闭占用该文件的程序后重试："+file);
            }
            DeleteMirrorFiles(dir);
            TryDelete(version);
            try { Directory.Delete(dir,false); } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        static void DeleteMirrorFiles(string dir)
        {
            try
            {
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("installed-mirror.txt"))
                {
                    if(stream==null) return;
                    using(var reader=new StreamReader(stream))
                    using(var hash=System.Security.Cryptography.SHA256.Create())
                    {
                        string line;
                        while((line=reader.ReadLine())!=null)
                        {
                            string[] parts=line.Split('|');
                            if(parts.Length!=2) continue;
                            string rel=parts[0].Replace('/','\\');
                            if(!rel.StartsWith("MirrorDock\\",StringComparison.OrdinalIgnoreCase) || rel.IndexOf("..",StringComparison.Ordinal)>=0) continue;
                            string file=Path.Combine(dir,"tools",rel);
                            try
                            {
                                if(!File.Exists(file) || (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) continue;
                                using(var input=File.OpenRead(file))
                                    if(BitConverter.ToString(hash.ComputeHash(input)).Replace("-","")!=parts[1]) continue;
                                TryDelete(file);
                            }
                            catch(IOException) {} catch(UnauthorizedAccessException) {}
                        }
                    }
                }
            }
            catch {}
            foreach(string sub in new[]{"tools\\MirrorDock\\licenses","tools\\MirrorDock","tools"})
            {
                string path=Path.Combine(dir,sub);
                try { if(Directory.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0) Directory.Delete(path,false); } catch {}
            }
        }
        static void ClearReadOnly(string dir)
        {
            try
            {
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try { File.SetAttributes(f, FileAttributes.Normal); } catch { }
                }
            }
            catch { }
        }

        static void DeleteAppData()
        {
            string roaming = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName);
            string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName);
            DeleteNamedFolder(roaming);
            DeleteNamedFolder(local);
            TryDeleteKey(Registry.CurrentUser, @"Software\VineDock");
        }

        static void DeleteNamedFolder(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                if (!string.Equals(Path.GetFileName(folder.TrimEnd('\\')), AppName, StringComparison.OrdinalIgnoreCase)) return;
                for (int i = 0; i < 5; i++)
                {
                    try { Directory.Delete(folder, true); return; }
                    catch { Thread.Sleep(300); }
                }
            }
            catch { }
        }

        static void TryDelete(string file)
        {
            try { if (File.Exists(file)) File.Delete(file); } catch { }
        }

        static void TryDeleteDir(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }

        static void RunHidden(string file, string args)
        {
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(file, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                }))
                {
                    if (p == null) return;
                    try { p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); } catch { }
                    p.WaitForExit(5000);
                }
            }
            catch { }
        }
    }

    // 2.1.4: 卸载界面改为与安装向导一致的标准 Windows 向导：白底、细分割线、
// 原生按钮，去掉彩色横幅、圆点步骤条与装饰性对勾。
class UninstallForm : Form
{
    static float Ui = 1f;

    [DllImport("user32.dll")]
    static extern int GetDpiForSystem();

    static readonly Color PageBack = Color.White;
    static readonly Color Ink = Color.FromArgb(30, 30, 30);
    static readonly Color InkSoft = Color.FromArgb(74, 74, 74);
    static readonly Color Muted = Color.FromArgb(118, 118, 118);
    static readonly Color Line = Color.FromArgb(226, 226, 226);
    static readonly Color Good = Color.FromArgb(16, 124, 65);
    static readonly Color Warn = Color.FromArgb(155, 74, 24);

    static readonly string[] StepNames = new string[] { "确认卸载", "正在卸载", "完成" };

    static float DetectScale()
    {
        try
        {
            int dpi = GetDpiForSystem();
            if (dpi >= 96) return Math.Max(1f, dpi / 96f);
        }
        catch { }
        try
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f);
        }
        catch { }
        return 1f;
    }

    static int W(int v) { return (int)Math.Round(v * Ui); }
    static Rectangle R(int x, int y, int w, int h) { return new Rectangle(W(x), W(y), W(w), W(h)); }
    static Size Sz(int w, int h) { return new Size(W(w), W(h)); }

    readonly string TargetDir;
    readonly CheckBox PurgeBox;
    readonly Label StatusLabel;
    readonly Label DoneNote;
    readonly Label DoneFooterNote;
    readonly ProgressBar Bar;
    readonly Button MainButton;
    readonly Button CancelBtn;
    readonly Label FootLabel;
    readonly Label StepLabel;
    readonly Panel[] Pages;
    int page;
    bool busy;
    bool purged;
    internal int ExitCode;

    internal UninstallForm(string dir)
    {
        Ui = DetectScale();
        TargetDir = dir;
        Text = "VineDock " + ProgramVersion() + " 卸载";
        ClientSize = Sz(640, 440);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = PageBack;
        Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
        AutoScaleMode = AutoScaleMode.None;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var header = new Panel { Bounds = R(0, 0, 640, 64), BackColor = PageBack };
        Controls.Add(header);
        try
        {
            var pic = new PictureBox
            {
                Image = Icon.ExtractAssociatedIcon(Application.ExecutablePath).ToBitmap(),
                Bounds = R(24, 16, 32, 32),
                SizeMode = PictureBoxSizeMode.StretchImage,
                BackColor = Color.Transparent
            };
            header.Controls.Add(pic);
        }
        catch { }
        header.Controls.Add(new Label
        {
            Text = "卸载 VineDock",
            ForeColor = Ink,
            Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold),
            Bounds = R(68, 10, 320, 24),
            TextAlign = ContentAlignment.MiddleLeft
        });
        header.Controls.Add(new Label
        {
            Text = "版本 " + ProgramVersion() + "  ·  移除程序坞、菜单栏、小组件与快捷方式",
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            Bounds = R(70, 32, 420, 20),
            TextAlign = ContentAlignment.MiddleLeft
        });
        StepLabel = new Label
        {
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            Bounds = R(380, 20, 236, 24),
            TextAlign = ContentAlignment.MiddleRight
        };
        header.Controls.Add(StepLabel);
        header.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Line)) e.Graphics.DrawLine(pen, 0, W(63), W(640), W(63));
        };

        var content = new Panel { Bounds = R(0, 64, 640, 302), BackColor = PageBack };
        Controls.Add(content);

        // ---- 0 确认卸载 ----
        var confirm = NewPage();
        confirm.Controls.Add(PageTitle("将移除 VineDock"));
        confirm.Controls.Add(Paragraph("卸载会删除程序文件、桌面与开始菜单快捷方式、开机自启项，以及“应用和功能”里的卸载登记。", 24, 58, 592, 38));

        var pathPanel = new Panel { Bounds = R(24, 104, 592, 30), BackColor = Color.White };
        pathPanel.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Line)) e.Graphics.DrawRectangle(pen, 0, 0, pathPanel.Width - 1, pathPanel.Height - 1);
        };
        var pathLabel = new Label
        {
            Text = dir,
            Bounds = R(8, 2, 576, 26),
            ForeColor = Ink,
            Font = new Font("Microsoft YaHei UI", 9.5f),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        pathPanel.Controls.Add(pathLabel);
        confirm.Controls.Add(pathPanel);

        PurgeBox = new CheckBox
        {
            Text = "同时删除个人设置、歌词缓存和日志",
            Bounds = R(24, 150, 460, 24),
            Checked = false,
            ForeColor = Ink
        };
        PurgeBox.CheckedChanged += delegate { UpdatePurgeNote(); };
        confirm.Controls.Add(PurgeBox);

        DoneNote = new Label
        {
            Bounds = R(42, 180, 574, 40),
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f)
        };
        confirm.Controls.Add(DoneNote);

        confirm.Controls.Add(new Label
        {
            Text = "建议卸载前关闭正在运行的 VineDock，否则部分文件可能被占用。",
            Bounds = R(24, 230, 592, 20),
            ForeColor = Warn,
            Font = new Font("Microsoft YaHei UI", 8.5f)
        });
        content.Controls.Add(confirm);

        // ---- 1 正在卸载 ----
        var progress = NewPage();
        progress.Controls.Add(PageTitle("正在卸载 VineDock"));
        StatusLabel = new Label
        {
            Text = "正在准备卸载…",
            Bounds = R(24, 66, 592, 24),
            ForeColor = Ink
        };
        progress.Controls.Add(StatusLabel);
        Bar = new ProgressBar
        {
            Bounds = R(24, 100, 592, 16),
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 28
        };
        progress.Controls.Add(Bar);
        progress.Controls.Add(new Label
        {
            Text = "卸载会自动关闭正在运行的 VineDock 及其面板窗口，请不要在此期间关闭本窗口。",
            Bounds = R(24, 130, 592, 22),
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f)
        });
        content.Controls.Add(progress);

        // ---- 2 完成 ----
        var done = NewPage();
        var badge = new Panel { Bounds = R(24, 24, 48, 48), BackColor = PageBack };
        badge.Paint += delegate(object s, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(Good)) e.Graphics.FillEllipse(brush, 0, 0, W(48), W(48));
            using (var pen = new Pen(Color.White, Math.Max(2f, W(3))))
            {
                pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                e.Graphics.DrawLines(pen, new Point[]
                {
                    new Point(W(13), W(25)),
                    new Point(W(21), W(33)),
                    new Point(W(35), W(16))
                });
            }
        };
        done.Controls.Add(badge);
        done.Controls.Add(new Label
        {
            Text = "卸载完成",
            Bounds = R(84, 26, 480, 30),
            ForeColor = Ink,
            Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        });
        var donePath = new Label
        {
            Text = "已从 " + dir + " 移除",
            Bounds = R(86, 58, 500, 22),
            ForeColor = InkSoft,
            Font = new Font("Microsoft YaHei UI", 9f),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        done.Controls.Add(donePath);
        done.Controls.Add(new Label
        {
            Text = "程序坞、顶部菜单栏和桌面小组件已移除。崩溃日志与临时文件一并清理。",
            Bounds = R(24, 108, 592, 40),
            ForeColor = InkSoft
        });
        DoneFooterNote = new Label
        {
            Text = "",
            Bounds = R(24, 170, 592, 22),
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f)
        };
        done.Controls.Add(DoneFooterNote);
        content.Controls.Add(done);

        Pages = new Panel[] { confirm, progress, done };

        var footer = new Panel { Bounds = R(0, 366, 640, 74), BackColor = PageBack };
        Controls.Add(footer);
        footer.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Line)) e.Graphics.DrawLine(pen, 0, 0, W(640), 0);
        };

        FootLabel = new Label
        {
            Bounds = R(24, 52, 420, 18),
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8f),
            Text = "VineDock " + ProgramVersion() + "   ·   卸载程序"
        };
        footer.Controls.Add(FootLabel);

        CancelBtn = MakeButton("取消", false);
        CancelBtn.Bounds = R(24, 18, 92, 30);
        CancelBtn.Click += delegate { if (!busy) Close(); };
        footer.Controls.Add(CancelBtn);

        MainButton = MakeButton("卸载", true);
        MainButton.Bounds = R(528, 18, 88, 30);
        MainButton.Click += OnUninstall;
        footer.Controls.Add(MainButton);

        FormClosing += delegate(object s, FormClosingEventArgs e) { if (busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };

        UpdatePurgeNote();
        AcceptButton = MainButton;
        CancelButton = CancelBtn;
        ShowPage(0);
    }

    static string ProgramVersion() { return VineDockUninstaller.Program.Version; }

    static Panel NewPage()
    {
        return new Panel { Bounds = R(0, 0, 640, 302), BackColor = PageBack, Visible = false };
    }

    static Label PageTitle(string text)
    {
        return new Label
        {
            Text = text,
            Bounds = R(24, 18, 592, 30),
            ForeColor = Ink,
            Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
    }

    static Label Paragraph(string text, int x, int y, int w, int h)
    {
        return new Label
        {
            Text = text,
            Bounds = R(x, y, w, h),
            ForeColor = InkSoft,
            Font = new Font("Microsoft YaHei UI", 9.5f),
            TextAlign = ContentAlignment.TopLeft
        };
    }

    static Button MakeButton(string text, bool primary)
    {
        var b = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.System,
            Font = new Font("Microsoft YaHei UI", 9f),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = true
        };
        return b;
    }

    void UpdatePurgeNote()
    {
        if (PurgeBox.Checked)
        {
            DoneNote.Text = "个人设置、小组件布局、主题、歌词缓存与日志都会被删除，卸载后无法恢复。";
            DoneNote.ForeColor = Warn;
        }
        else
        {
            DoneNote.Text = "不勾选时只删除程序，保留 %APPDATA%\\VineDock 中的设置，重新安装会回到当前配置。";
            DoneNote.ForeColor = Muted;
        }
    }

    void ShowPage(int index)
    {
        page = index;
        for (int i = 0; i < Pages.Length; i++) Pages[i].Visible = i == index;
        CancelBtn.Visible = index == 0;
        MainButton.Text = index == 0 ? "卸载" : index == 1 ? "卸载中…" : "关闭";
        MainButton.Enabled = index != 1;
        MainButton.Visible = true;
        StepLabel.Text = "步骤 " + (index + 1) + " / 3 · " + StepNames[index];
        StepLabel.Invalidate();
    }

    void OnUninstall(object sender, EventArgs e)
    {
        if (page == 2)
        {
            try { Program.SelfDelete(); } catch { }
            Close();
            return;
        }

        if (MessageBox.Show(
            "确定要卸载 VineDock 吗？\n\n" + TargetDir +
            (PurgeBox.Checked ? "\n\n个人设置和缓存也会被删除。" : "\n\n个人设置会被保留。"),
            "卸载 VineDock", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        busy = true;
        purged = PurgeBox.Checked;
        ShowPage(1);
        StatusLabel.Text = "正在准备卸载…";
        Application.DoEvents();

        try
        {
            Program.DoUninstall(TargetDir, purged, delegate(string s)
            {
                StatusLabel.Text = s;
                Application.DoEvents();
            });
            busy = false;
            ExitCode = 0;
            ShowPage(2);
            DoneFooterNote.Text = purged ? "个人设置与缓存已删除，重新安装会是全新配置。" : "个人设置仍保留在 %APPDATA%\\VineDock，重新安装会回到当前配置。";
        }
        catch (Exception ex)
        {
            busy = false;
            ShowPage(0);
            CancelBtn.Visible = true;
            MessageBox.Show("卸载失败：\n" + ex.Message, "卸载 VineDock", MessageBoxButtons.OK, MessageBoxIcon.Error);
            ExitCode = 1;
        }
    }

    // 无头快照：把每一步画到 PNG，用于界面回归，不需要把窗口摆到用户面前。
    internal static void SnapAll(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var f = new UninstallForm(@"D:\VineDock"))
        {
            f.ShowInTaskbar = false;
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-4000, -4000);
            f.Show();
            for (int i = 0; i < 3; i++)
            {
                f.ShowPage(i);
                Application.DoEvents();
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                    bmp.Save(Path.Combine(dir, "uninstall-" + i + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            f.Close();
        }
    }
}}
