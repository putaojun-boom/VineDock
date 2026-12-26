// VineDock - a lightweight macOS-style dock for Windows.
//
// dock.txt (in %APPDATA%\VineDock) controls what is pinned:
//   - apps (.exe / .lnk), folders, files, websites (https://...), shell:/ms-settings: links, and [start]
//   - "Label | target" gives an item a custom name
//   - a line with --- starts the right-hand section (folders and other things, like the Downloads stack)
//   - "@hide-taskbar off" keeps the Windows taskbar visible
// You can also drag files/folders onto the dock or use the right-click menu to add things.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VineDock
{
    static class Program
    {
        static readonly System.Collections.Generic.List<Timer> startupTrims = new System.Collections.Generic.List<Timer>();
        internal static bool QuitRequested; // set only by the deliberate "Quit VineDock" menu item

        [DllImport("user32.dll")] static extern void DisableProcessWindowsGhosting();

        static int restartOnce;
        internal static int RecentFailures(string[] history, long now)
        {
            int hits=0;
            foreach(string line in history) {
                long ticks;
                if(long.TryParse(line,out ticks) && ticks <= now && ticks > now-TimeSpan.TicksPerMinute*3) hits++;
            }
            return hits;
        }
        static bool AllowRestart()
        {
            try {
                string file=Path.Combine(AppPaths.DataDir,"restart-history.txt");
                long now=DateTime.UtcNow.Ticks;
                var prior=File.Exists(file)?File.ReadAllLines(file):new string[0];
                int hits=RecentFailures(prior,now);
                File.WriteAllLines(file,prior.Concat(new[]{now.ToString()}).Reverse().Take(3).Reverse().ToArray());
                return hits < 2;
            } catch { return false; }
        }
        static void Relaunch()
        {
            if (System.Threading.Interlocked.Exchange(ref restartOnce,1)!=0) return;
            if (!AllowRestart()) {
                QuitRequested=true;
                TaskbarControl.Handoff=false;
                Log("Restart paused after repeated faults or an unavailable restart history.");
                return;
            }
            // Parent the new process to explorer.exe so it is outside the caller's process tree / job object.
            // Via the VineDockGuard task (real path, outside any job); never explorer.exe with a path (packaged-shell popups). Without the task (start at login off) the exe is started directly.
            TaskbarControl.Handoff = true;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c timeout /t 3 /nobreak >nul & schtasks /Run /TN VineDockGuard || start \"\" \"" + Application.ExecutablePath + "\" --detached") { UseShellExecute = false, CreateNoWindow = true }); }
            catch (Exception ex) { Program.Log(ex); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCENTRY32W { public uint dwSize, cntUsage, th32ProcessID; public IntPtr th32DefaultHeapID; public uint th32ModuleID, cntThreads, th32ParentProcessID; public int pcPriClassBase; public uint dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile; }
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint f, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref PROCENTRY32W e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref PROCENTRY32W e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(IntPtr h, uint code);

        // All process introspection goes through Proc: a Toolhelp snapshot needs no handle on the
        // target, so protected apps (UU and friends) still report a name, a path and liveness.
        internal static HashSet<uint> SnapshotPids()
        {
            return Proc.Pids();
        }



        // Lower-cased parent process name ("" if unknown). The dock must never stay a child of Claude / a terminal / its job object.
        static string ParentName()
        {
            IntPtr snap = CreateToolhelp32Snapshot(2, 0);
            if (snap == IntPtr.Zero || snap == (IntPtr)(-1)) return "";
            try
            {
                var e = new PROCENTRY32W { dwSize = (uint)Marshal.SizeOf(typeof(PROCENTRY32W)) };
                uint me = (uint)Process.GetCurrentProcess().Id, ppid = 0;
                var names = new Dictionary<uint, string>();
                for (bool ok = Process32FirstW(snap, ref e); ok; ok = Process32NextW(snap, ref e))
                {
                    names[e.th32ProcessID] = e.szExeFile;
                    if (e.th32ProcessID == me) ppid = e.th32ParentProcessID;
                }
                string n; return names.TryGetValue(ppid, out n) ? n.ToLowerInvariant() : "";
            }
            finally { CloseHandle(snap); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct STARTUPINFO { public int cb; public string r, d, t; public int x, y, xs, ys, xc, yc, fa, fl; public short sw, cr2; public IntPtr r2, i, o, e; }
        [StructLayout(LayoutKind.Sequential)]
        struct PROCINFO { public IntPtr hP, hT; public int pid, tid; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateProcessW(string app, string cmd, IntPtr pa, IntPtr ta, bool inh, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCINFO pi);

        // CREATE_BREAKAWAY_FROM_JOB | CREATE_NEW_PROCESS_GROUP | DETACHED_PROCESS | CREATE_NO_WINDOW-free; fails harmlessly if the job forbids breakaway.
        static bool SpawnDetached(string exe)
        {
            try
            {
                var si = new STARTUPINFO(); si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
                PROCINFO pi;
                if (!CreateProcessW(null, "\"" + exe + "\" --detached", IntPtr.Zero, IntPtr.Zero, false, 0x01000000 | 0x200 | 0x8, IntPtr.Zero, Path.GetDirectoryName(exe), ref si, out pi)) return false;
                CloseHandle(pi.hP); CloseHandle(pi.hT);
                return true;
            }
            catch { return false; }
        }

        // True once another instance holds the single-instance mutex (waits up to 5 s).
        static bool DetachedUp()
        {
            for (int i = 0; i < 25; i++)
            {
                try { System.Threading.Mutex.OpenExisting(Brand.Slug + "SingleInstance").Dispose(); return true; } catch { }
                System.Threading.Thread.Sleep(200);
            }
            return false;
        }

        // "--wait": the previous copy still holds the single-instance mutex. Wait for the lock
        // to go away instead of guessing how long that copy takes to exit.
        static void WaitLockReleased()
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 8000)
            {
                bool busy;
                try { using (System.Threading.Mutex.OpenExisting(Brand.Slug + "SingleInstance")) { busy = true; } }
                catch { busy = false; }
                if (!busy) return;
                System.Threading.Thread.Sleep(100);
            }
        }

        // A copy from another folder belongs to a separate installation/test and must not
        // be killed. Same-folder duplicates are already excluded by the single-instance
        // mutex. Keep the scan diagnostic-only so switching versions never terminates a
        // user's or tester's other instance.
        static void StopOtherDockCopies()
        {
            uint me = (uint)Process.GetCurrentProcess().Id;
            uint session = (uint)Process.GetCurrentProcess().SessionId;
            string selfPath = Proc.Path(me);
            foreach (uint pid in Proc.ByName(Brand.Slug))
            {
                if (pid == me) continue;
                if (Proc.Session(pid) != session) continue;
                string otherPath = Proc.Path(pid);
                if (otherPath != null && selfPath != null && string.Equals(otherPath, selfPath, StringComparison.OrdinalIgnoreCase)) continue;
                Log("SKIP separate dock instance pid=" + pid + " path=" + (otherPath ?? "unknown"));
            }
        }

        // Wakes the running dock when a Start Menu shortcut asks for one of the built-in panels.
        // If the dock is not running yet, start it first, then deliver the request.
        static void Signal(string name)
        {
            if (Ping(name)) return;
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--detached --wait") { UseShellExecute = false });
                for (int i = 0; i < 60; i++)
                {
                    System.Threading.Thread.Sleep(500);
                    if (Ping(name)) return;
                }
            }
            catch { }
        }

        static bool Ping(string name)
        {
            try { using (var ev = System.Threading.EventWaitHandle.OpenExisting(name)) { ev.Set(); return true; } }
            catch { return false; }
        }

        [STAThread]
        static void Main(string[] args)
        {
            if (NativeStandby.Dispatch(args)) return;
            if(args.Any(a=>a.Equals("/safe",StringComparison.OrdinalIgnoreCase))) {
                Application.EnableVisualStyles();
                bool own;
                using(var guard=new System.Threading.Mutex(true,Brand.Slug+"SingleInstance",out own)) {
                    if(!own) {MessageBox.Show("请先退出正在运行的 VineDock，再打开安全模式。","VineDock"); return;}
                    TaskbarControl.ForceRestore();
                    try{DesktopIcons.Show();}catch{}
                    if(MessageBox.Show("已请求恢复 Windows 任务栏和桌面图标。是否下次使用轻量设置启动？将保留固定应用，关闭灵动岛、组件和任务栏隐藏，使用浅色主题并限制到 30 帧。","VineDock 安全模式",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes) {
                        try {
                            SetCfg.StoreOptions(new Dictionary<string,string>{{"theme","light"},{"hide-taskbar","off"},{"island-enabled","off"},{"widgets","off"},{"quality","0"},{"auto-accent","off"},{"theme-color",null},{"game-apps",null}});
                            MessageBox.Show("已保存。正常打开 VineDock 即可。可在备份与恢复页面找回上次配置。","VineDock");
                        }catch(Exception ex){MessageBox.Show(ex.Message,"设置未保存");}
                    }
                }
                return;
            }
            // Safety net: "VineDock.exe /restore" brings the Windows taskbar back if the dock was killed while it was hidden.
            if (args.Any(a => a.Equals("/restore", StringComparison.OrdinalIgnoreCase)))
            {
                TaskbarControl.ForceRestore();
                try { DesktopIcons.Show(); } catch { }
                return;
            }

            // Diagnostic path for the widget's one-click desktop icon arrangement.
            int arrange = Array.FindIndex(args, a => a.Equals("/arrange-icons", StringComparison.OrdinalIgnoreCase));
            if (arrange >= 0)
            {
                try
                {
                    int n = DesktopIcons.ArrangeNow();
                    if (arrange + 1 < args.Length) File.WriteAllText(args[arrange + 1], "arranged=" + n + " " + DesktopIcons.LastArrangeInfo);
                }
                catch (Exception ex)
                {
                    if (arrange + 1 < args.Length) File.WriteAllText(args[arrange + 1], "failed=" + ex.Message);
                }
                return;
            }

            int test = Array.FindIndex(args, a => a.Equals("/wt-selftest", StringComparison.OrdinalIgnoreCase));
            if (test >= 0 && test + 1 < args.Length) { Environment.ExitCode = WindowThemeTest.Run(args[test + 1]); return; }

            if (args.Any(a => a.Equals("--audio-volume-test", StringComparison.OrdinalIgnoreCase)))
            {
                float before = Audio.Volume;
                bool ok = Audio.SetVolume(0.50f);
                float after = Audio.Volume;
                if (before >= 0f) Audio.SetVolume(before);
                string report = "before=" + before.ToString("0.000") + " ok=" + ok + " after=" + after.ToString("0.000");
                try { Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch")); File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch", "audio-volume-test.txt"), report); } catch { }
                Environment.ExitCode = ok ? 0 : 1;
                return;
            }

            if (args.Length >= 3 && args[0].Equals("--preview-shot", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = WindowPreview.ShotImage(args[1], args[2]); return; }
            if (args.Length >= 3 && args[0].Equals("--preview-live", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = WindowPreview.ShotLive(args[1], args[2]); return; }
            if (args.Length >= 2 && args[0].Equals("--mirror-shot", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = MirrorForm.Shot(args[1], args.Length >= 3 ? args[2] : "iphone"); return; }
            if (args.Length >= 2 && args[0].Equals("--cc-shot", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = ControlCenterPanel.Shot(args[1], args.Length >= 3 ? args[2] : null); return; }
            if (args.Length >= 2 && args[0].Equals("--shot-selftest", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = ScreenshotTool.SelfTest(args[1]); return; }
            if (args.Length >= 2 && args[0].Equals("--audio-list", StringComparison.OrdinalIgnoreCase)) { File.WriteAllText(args[1], AudioOut.Dump()); return; }
            if (args.Length >= 3 && args[0].Equals("--audio-set", StringComparison.OrdinalIgnoreCase)) { File.WriteAllText(args[2], AudioOut.ReportSet(args[1])); return; }
            if (args.Length >= 2 && args[0].Equals("--shelf-shot", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = ShelfPanel.Shot(args[1]); return; }
            if (args.Length >= 2 && args[0].Equals("--widgets-shot", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = VineWidgetApp.Shot(args[1]); return; }
            if (args.Length >= 3 && args[0].Equals("--clock-shot", StringComparison.OrdinalIgnoreCase))
            {
                int cw = 360, ch = 310;
                if (args.Length >= 5) { int.TryParse(args[3], out cw); int.TryParse(args[4], out ch); }
                Environment.ExitCode = VineWidgetApp.ClockShot(args[1], args[2], cw, ch);
                return;
            }
            if (args.Length >= 2 && args[0].Equals("--arrange-widgets", StringComparison.OrdinalIgnoreCase))
            {
                int n = 0;
                using (var board = new VineWidget.WidgetBoard())
                {
                    VineWidget.Program.Board = board;
                    board.Show();
                    Application.DoEvents();
                    n = DesktopIcons.ArrangeNow();
                }
                File.WriteAllText(args[1], "arranged=" + n + " " + DesktopIcons.LastArrangeInfo);
                return;
            }
            if (args.Length >= 3 && args[0].Equals("--panel-shot", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = Panels.Shot(args[1], args[2]); return; }
            if (args.Length >= 1 && args[0].Equals("--mirror-engine-test", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = Mirror.SelfTest(); return; }
            if (args.Length >= 2 && args[0].Equals("--mirror-open-test", StringComparison.OrdinalIgnoreCase)) { Environment.ExitCode = MirrorForm.OpenTest(args[1]); return; }
            { int sb = Array.FindIndex(args, a => a.Equals("--scroll-bench", StringComparison.OrdinalIgnoreCase)); if (sb >= 0 && sb + 1 < args.Length) { Environment.ExitCode = SettingsForm.ScrollBench(args[sb + 1]); return; } }
            if (args.Length >= 2 && args[0].Equals("--settings-shot", StringComparison.OrdinalIgnoreCase)) { int shotW = 0; if (args.Length >= 4) int.TryParse(args[3], out shotW); Environment.ExitCode = SettingsForm.Shot(args[1], args.Length >= 3 ? args[2] : null, shotW); return; }


            // "VineDock.exe --quit" asks the running instance to exit for good (used for rebuilds).
            if (args.Any(a => a.Equals("--quit", StringComparison.OrdinalIgnoreCase) || a.Equals("/quit", StringComparison.OrdinalIgnoreCase)))
            {
                try { System.Threading.EventWaitHandle.OpenExisting(Brand.Slug + "QuitEvent").Set(); } catch { }
                return;
            }

            // Start Menu shortcuts ("VineDock 设置" / "VineDock 镜像"): open the panel in the running dock.
            if (args.Any(a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase))) { Signal(Brand.Slug + "OpenSettings"); return; }
            if (args.Any(a => a.Equals("--mirror", StringComparison.OrdinalIgnoreCase))) { Signal(Brand.Slug + "OpenMirror"); return; }

            if (args.Any(a => a == "--typo-bench")) { var sw0 = Stopwatch.StartNew(); var lines = new List<string>(); Typography.Configure(AppPaths.Config); lines.Add("configure " + sw0.ElapsedMilliseconds); sw0.Restart(); Typography.Text(10f); lines.Add("text " + sw0.ElapsedMilliseconds); sw0.Restart(); Typography.Text(10f, Weight.Semibold); lines.Add("semibold " + sw0.ElapsedMilliseconds); sw0.Restart(); Typography.Text(10f, Weight.Medium); lines.Add("medium " + sw0.ElapsedMilliseconds); sw0.Restart(); var dd = new DockForm(); lines.Add("dockctor " + sw0.ElapsedMilliseconds); File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch", "typobench.txt"), lines); return; }
            { int fb = Array.FindIndex(args, a => a.Equals("--fan-bench", StringComparison.OrdinalIgnoreCase)); if (fb >= 0 && fb + 1 < args.Length) { Environment.ExitCode = DownloadsFan.Bench(args[fb + 1]); return; } }
            if (args.Any(a => a.Equals("--airdrop-probe", StringComparison.OrdinalIgnoreCase))) { Environment.ExitCode = AirDropProbe.Run(); return; }

            // "--wait" (used by Restart): give the previous instance a moment to exit before taking the single-instance lock.
            if (args.Any(a => a.Equals("--wait", StringComparison.OrdinalIgnoreCase))) WaitLockReleased();

            // Self-detach: if launched by anything but explorer/services/Task Scheduler (e.g. a Claude session, whose job object is
            // killed when Claude closes), re-launch through explorer.exe and exit, so the dock is never in Claude's process tree.
            if (!args.Any(a => a.Equals("--detached", StringComparison.OrdinalIgnoreCase)))
            {
                string par = ParentName();
                if (par != "" && par != "explorer.exe" && par != "svchost.exe" && par != "taskeng.exe" && par != "taskhostw.exe" && par != "services.exe" && par != "winlogon.exe" && par != "userinit.exe")
                {
                    // Only exit once a detached copy is really up (it takes the single-instance mutex); otherwise keep running here.
                    string self = Application.ExecutablePath;
                    if (File.Exists(self))
                    {
                        if (SpawnDetached(self) && DetachedUp()) { Log("DETACH ok via CreateProcess breakaway"); return; }
                        try
                        {
                            // No explorer.exe launch here: from a packaged (Claude) context the per-user AppData path is virtualised, and explorer shows "path does not exist" popups. Ask the existing VineDockGuard task (real path, outside any job) instead.
                            Process.Start(new ProcessStartInfo("schtasks.exe", "/Run /TN VineDockGuard") { UseShellExecute = false, CreateNoWindow = true });
                            if (DetachedUp()) { Log("DETACH ok via VineDockGuard task"); return; }
                        }
                        catch (Exception ex) { Program.Log(ex); }
                        Log("DETACH failed; running in place");
                    }
                }
            }

            bool created;
            using (new System.Threading.Mutex(true, Brand.Slug + "SingleInstance", out created))
            {
                if (!created) return;
                StopOtherDockCopies();
                try {
                    string watcher = Path.Combine(Application.StartupPath, "VineDockRecovery.exe");
                    if (File.Exists(watcher))
                        using (Process self = Process.GetCurrentProcess())
                        using (Process monitor = Process.Start(new ProcessStartInfo(watcher, self.Id.ToString()) { UseShellExecute = false })) {}
                } catch (Exception ex) { Log("Recovery: " + ex.Message); }
                try { DisableProcessWindowsGhosting(); } catch { } // a busy UI thread must never get a "Not responding" ghost that Windows (or a click) can end
                Application.EnableVisualStyles();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Log(e.Exception);
                Log("START pid=" + Process.GetCurrentProcess().Id + " parent=" + ParentName() + " argc=" + args.Length + " (arguments redacted)");
                AppDomain.CurrentDomain.ProcessExit += (s, e) => { Log("EXIT (ProcessExit) QuitRequested=" + QuitRequested + " " + Environment.StackTrace); if (QuitRequested) { try { IslandApp.Stop(); } catch { } } if (QuitRequested && !TaskbarControl.Handoff) TaskbarControl.RestoreForQuit(); else TaskbarControl.Restore(); if (QuitRequested) { try { DesktopIcons.Show(); } catch { } } };
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log("UNHANDLED (terminating=" + e.IsTerminating + ") " + e.ExceptionObject);
                System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) => Log("UNOBSERVED " + e.Exception);
                Microsoft.Win32.SystemEvents.SessionEnding += (s, e) => Log("SessionEnding reason=" + e.Reason);
                try
                {
                    string result = ConfigFile.RecoverIfBroken(AppPaths.Config);
                    if (result != null) Log("config: " + result);
                }
                catch (Exception exr) { Log("config recovery deferred: " + exr.Message); }
Welcome.ShowIfNeeded();
                System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { var sw = Stopwatch.StartNew(); var df = Control.DefaultFont; Log("DefaultFont warmed in " + sw.ElapsedMilliseconds + " ms"); } catch (Exception ex) { Log(ex); } }); Program.T("main-enter"); GameMode.LoadOptions(); Theme.Refresh(); Program.T("theme");
                Motion.Refresh();
try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal; } catch { } // stay responsive while builds load the PC
            SetUi.EnsureAutostart(); Program.T("autostart"); // only applies the choice made in the installer or Settings
Typography.Configure(AppPaths.Config); Program.T("typo");
if (!File.Exists(FeatureShortcuts.SettingsLnk) || !File.Exists(FeatureShortcuts.MirrorLnk)) FeatureShortcuts.Ensure(); Program.T("feature-shortcuts");

 T("pre-dock"); var dock = new DockForm(); T("dock-ctor"); try { dock.BeginTaskbarHide(); } catch { } try { dock.Show(); Application.DoEvents(); } catch (Exception exs) { Log(exs); } T("dock-shown");
                try { if (SetCfg.Get("deskicons-hide") == "1") DesktopIcons.Hide(); } catch (Exception exd) { Log(exd); } // only when the user chose a clean desktop
                // Visibility also changes after every game. Log readiness once, outside the resume path.
                if(dock.Visible) T("dock-visible");
                var quitEvt = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, Brand.Slug + "QuitEvent");                new System.Threading.Thread(() =>
                {
                    quitEvt.WaitOne();
                    QuitRequested = true;
                    try { VineWidget.Program.Exiting = true; } catch { }
                    try { IslandApp.Stop(); } catch { }
                    try { dock.BeginInvoke((Action)(() => Application.Exit())); } catch { }
                }) { IsBackground = true }.Start();
                FeatureShortcuts.Listen(dock);
                var bar = new TopBar();
                TopBar.Current = bar;
                VineWidgetTheme.Attach();
                var widgets = new VineWidget.WidgetBoard();
                VineWidget.Program.Board = widgets;
                var spotlight = new Spotlight();
                try { Icon logo = DockForm.LogoIcon(); dock.Icon = logo; bar.Icon = logo; widgets.Icon = logo; } catch { }

                bar.BellClicked += () => { try { WinUtil.Combo(WinUtil.VK_LWIN, (byte)'N'); } catch { } };
                bar.SearchClicked += delegate {
                    if(SetCfg.GetBool("flash-bar",true))FlashPanel.Toggle();
                    else spotlight.Toggle();
                };
                GameMode.StartRelay();
                NativeStandby.Attach(dock);
                if (args.Contains("--show-after-resume")) Signal(Brand.Slug + "OpenSettings");
                if (args.Contains("--show-mirror")) Signal(Brand.Slug + "OpenMirror");
                HotkeyHook.WinDigitSlot = slot =>
                {
                    try { if (!dock.IsDisposed && dock.IsHandleCreated) dock.BeginInvoke((Action)(() => dock.ActivateSlot(slot))); }
                    catch (Exception ex) { Program.Log(ex); }
                };
                HotkeyHook.Install(spotlight.Toggle, null);
                // Ctrl+Alt+S: open the same frozen-screen selection overlay as the dock/menu screenshot button.
                HotkeyHook.Screenshot = () =>
                {
                    try { ScreenCapture.Screenshot(); }
                    catch (Exception ex) { Program.Log(ex); }
                };
                // Ctrl+Alt+F: fullscreen for whatever has focus, and the same hotkey restores it.
                // All Win32 work is queued inside ToggleForeground so the low-level keyboard hook never blocks.
                HotkeyHook.FullscreenToggle = () =>
                {
                    try
                    {
                        // Make sure TopBar's Esc hook exists even when game mode already suspended it
                        // (manual game mode). Queued on the UI thread, which owns the keyboard hook;
                        // the toggle itself stays non-blocking on the hook thread.
                        if (bar != null && !bar.IsDisposed && bar.IsHandleCreated)
                        {
                            try
                            {
                                bar.BeginInvoke(new Action(() =>
                                {
                                    if (bar != null && !bar.IsDisposed) bar.EnsureForcedFullscreenHook();
                                }));
                            }
                            catch { }
                        }
                        WindowFullscreen.ToggleForeground();
                    }
                    catch (Exception ex) { Program.Log(ex); }
                };
                // Ctrl+Alt+G: the only control that still works while game mode has every surface off screen.
                HotkeyHook.GameModeToggle = () =>
                {
                    try { if(!dock.IsDisposed && dock.IsHandleCreated)dock.BeginInvoke((Action)Fullscreen.ToggleGame); }
                    catch (Exception ex) { Program.Log(ex); }
                };
                try { Mirror.AutoStartIfWanted(); } catch (Exception exm) { Log(exm); } // "@mirror-auto on": receiver up after login

                // Windows can drop topmost state and move windows around across sleep, unlock and display changes.
                Action reassert = dock.RequestLayoutRefresh;
                Microsoft.Win32.PowerModeChangedEventHandler onPower = (s, e) => { if (e.Mode == Microsoft.Win32.PowerModes.Resume) reassert(); };
                Microsoft.Win32.SessionSwitchEventHandler onSession = (s, e) =>
                {
                    if(e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock || e.Reason==Microsoft.Win32.SessionSwitchReason.SessionUnlock){
                        if(dock.IsHandleCreated && !dock.IsDisposed)dock.BeginInvoke((Action)delegate {
                            dock.SessionPaused(e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock);
                        });
                    }
                    if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock || e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLogon || e.Reason == Microsoft.Win32.SessionSwitchReason.ConsoleConnect || e.Reason == Microsoft.Win32.SessionSwitchReason.RemoteConnect) reassert();
                };
                EventHandler onDisplay = (s, e) => { Fullscreen.NotifyDisplayChange(); reassert(); };
                Microsoft.Win32.SystemEvents.PowerModeChanged += onPower;
                Microsoft.Win32.SystemEvents.SessionSwitch += onSession;
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += onDisplay;

                try
                {
                    T("pre-bar"); bar.Show(); T("bar-shown");
                    if (args.Contains("--standby-recovered")) try { dock.ShowActionToast("原生待机未响应，已恢复完整桌面"); } catch { }
                    if (WidgetCfg.AnyVisible) { widgets.Show(); T("widgets-shown"); }
                    Feed.Start(); T("feed-started");
                    try
                    {
                        if (IslandCfg.Enabled)
                        {
                            IslandApp.CleanupDuplicates();
                            // A VineIsland.exe from another/older install still owns a pill.
                            // Never add the in-process copy on top of it.
                            if (IslandApp.AnyRunning) IslandForm.SuppressBuiltIn = true;
                            else if (IslandApp.Standalone && IslandApp.Available) IslandApp.Start();
                            else { IslandForm.Start(); T("island-started"); }
                        }
                        else
                        {
                            // Off means off: stop a leftover island from a previous session
                            // instead of letting CleanupDuplicates keep one alive.
                            IslandApp.Stop();
                        }
                    }
                    catch (Exception exi) { Log(exi); }
                    Panels.WarmControlCenter();
                    var watchdog = new Timer { Interval = 2000 };
                    watchdog.Tick += (s, e) =>
                    {
                        if(dock.sessionPaused)return;
                        try
                        {
                            if (QuitRequested || dock.IsDisposed) return;
                            // A game owns the screen: keep every surface that this watchdog could revive off it,
                            // and skip the window enumeration below — the tick already watches the game window.
                            if (GameMode.On)
                            {
                                Beat.Set("idle");
                                if (widgets.Visible) widgets.Hide();
                                if (IslandForm.Instance != null && !IslandForm.Instance.IsDisposed && IslandForm.Instance.Visible) IslandForm.Instance.Hide();
                                return;
                            }
                            dock.RetryConfig();
                            if (VineWidget.Config.RetryLoad()) widgets.Rebuild();
                            string notice = VineWidget.Config.TakeSaveNotice();
                            if (notice != null) ScreenCapture.Toast(notice);
                            SceneEditor.SampleIfChanged(dock);
                            Beat.Set("wd.fullscreen");
                            Fullscreen.Update();
                            if(GameMode.On){Beat.Set("idle");return;}
                            // Off must stay off even if another older autostart task or a
                            // settings reload starts VineIsland behind this window.
                            if (!IslandCfg.Enabled)
                            {
                                if (IslandApp.Running) IslandApp.Stop();
                                if (IslandForm.Instance != null && !IslandForm.Instance.IsDisposed && IslandForm.Instance.Visible)
                                    IslandForm.Instance.Hide();
                            }
                            // A standalone island can appear after this dock started (old
                            // autostart task, manual launch, upgrade). Keep the in-process
                            // pill suppressed so there is never a second music capsule.
                            else if (IslandApp.AnyRunning)
                            {
                                IslandForm.SuppressBuiltIn = true;
                                if (IslandForm.Instance != null && !IslandForm.Instance.IsDisposed && IslandForm.Instance.Visible)
                                    IslandForm.Instance.Hide();
                            }
                            else if (!IslandApp.Standalone && !IslandApp.AnyRunning)
                            {
                                IslandForm.SuppressBuiltIn = false;
                            }
                            Beat.Set("wd.keep");
                            // Managed fullscreen (Ctrl+Alt+F) does not enter game mode, so the watchdog
                            // must honor the same step-aside rule or it resurrects the dock every 2 s.
                            bool away = Fullscreen.StepAside;
                            if (DockForm.ShowDockOn && !dock.Visible && !away) { dock.Show(); dock.Reassert(); }
                            else if (dock.Visible && !away){
                                DockForm.KeepOnTop(dock);
                                // Repair a lost work area through Explorer. Resizing a
                                // maximized app directly can corrupt its restored bounds.
                                if(DockForm.ShowDockOn && !GameMode.On)dock.CheckReservation();
                            }
                            // Do not Show() the bar from the watchdog: TopBar owns its desktop auto-hide
                            // state and the unconditional call made the strip blink once per watchdog tick.
                            if (!away) DockForm.KeepOnTop(bar);
                            if (WidgetCfg.AnyVisible && !widgets.Visible && !away) widgets.Show();
                            Beat.Set("idle");
                        }
                        catch (Exception ex) { Program.Log(ex); }
                    };
                    watchdog.Start();
                    SceneEditor.Attach(dock);
                    StartStallWatch(dock);
                    // WinForms' Control.DefaultFont looks "Microsoft Sans Serif" up by name: ~5 s on this PC's ~3,600 fonts. The first
                    // TextBox (Settings search) would pay that on the UI thread and freeze the bar, so resolve it once in the background.
                    // (DefaultFont warm-up now starts at main-enter so it overlaps startup work, esp. cold after wake/boot)
                    // Launchpad is built lazily on first open; keeping a spare full-screen copy resident cost far more
                    // memory than the few hundred milliseconds it saved.
                    // One late compact, and no working-set trim. The old rounds at 2.5 s / 8 s / 20 s ran a
                    // forced compacting GC while the dock was still building its surfaces: it froze the UI
                    // thread for a measured 4.2 s right after startup, and Explorer showed its "app starting"
                    // cursor for that whole time (the spinning pointer after an install). The EmptyWorkingSet
                    // calls at 8 s / 20 s then paged the very bitmaps the next paint needed straight back in,
                    // which is the 21k-page-fault stall in the log. Trimming stays where a heavy surface is
                    // genuinely gone (panel close, settings close).
                    {
                        // 1.0.17 G02: only run the late compact when the user has been idle for 10 s and is
                        // neither recording nor in game standby. If busy, retry up to 4 more times (15 s apart)
                        // and otherwise skip it: never trade an interaction pause for a smaller working-set number.
                        int trimTries = 0;
                        var st = new Timer { Interval = 20000 };
                        st.Tick += (s2, e2) =>
                        {
                            var t = (Timer)s2;
                            bool idleOk = false;
                            try { idleOk = !GameMode.On && !ScreenCapture.Recording && MemTrim.IdleMs() >= 10000; } catch { idleOk = false; }
                            if (!idleOk && trimTries++ < 4) { t.Interval = 15000; return; }
                            t.Stop(); startupTrims.Remove(t); t.Dispose();
                            if (!idleOk) return;
                            MemTrim.Now(true);
                        };
                        st.Start(); startupTrims.Add(st);
                    }
                    AppDomain.CurrentDomain.UnhandledException += (s, e) => { if (!QuitRequested) Relaunch(); };
                    try { NightLight.ApplySaved(); } catch { }
 T("run-loop"); Beat.Start(); Beat.Set("idle"); Application.Run(dock);
                }
                catch (Exception ex) { Program.Log(ex); }
                finally
                {
                    try { NightLight.Restore(); } catch { }
                    try { WindowFullscreen.RestoreAll(); } catch { }
                    Microsoft.Win32.SystemEvents.PowerModeChanged -= onPower;
                    Microsoft.Win32.SystemEvents.SessionSwitch -= onSession;
                    Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= onDisplay;
                    HotkeyHook.Uninstall();
                    try { if (IslandForm.Instance != null) IslandForm.Instance.Dispose(); } catch { }
                    bar.Dispose();
                    widgets.Dispose();
        
                    if (!QuitRequested) Relaunch(); // closed or crashed without a deliberate Quit (sets the taskbar handoff)
                    if (QuitRequested) TaskbarControl.RestoreForQuit(); else TaskbarControl.Restore();
                    if (QuitRequested) { try { DesktopIcons.Show(); } catch { } }
                    NativeStandby.Handoff();
                }
            }
        }

        // Errors go to %LOCALAPPDATA%\VineDock\dock.log instead of a modal dialog.
        // UI-thread stall detector: a background thread posts a ping to the UI thread every 500 ms; if the answer takes >1.2 s it logs "UI STALL" with the duration and the hottest threads' CPU.
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        static Dictionary<int, double> ThreadCpu() { var d = new Dictionary<int, double>(); try { foreach (ProcessThread t in Process.GetCurrentProcess().Threads) try { d[t.Id] = t.TotalProcessorTime.TotalMilliseconds; } catch { } } catch { } return d; }
        static string ThreadDelta(Dictionary<int, double> a, int uiId)
        {
            var b = ThreadCpu(); var l = new List<string>();
            foreach (var kv in b) { double was; a.TryGetValue(kv.Key, out was); double dlt = kv.Value - was; if (dlt >= 200 || kv.Key == uiId) l.Add((kv.Key == uiId ? "UI" : "t" + kv.Key) + "=" + (int)dlt + "ms"); }
            return string.Join(" ", l.ToArray());
        }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct MemCounters { public uint cb, PageFaultCount; public UIntPtr a, b, c, d, e, f, g, h; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr process, out MemCounters c, uint cb);
        static uint PageFaults() { MemCounters m; return K32GetProcessMemoryInfo((IntPtr)(-1), out m, (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MemCounters))) ? m.PageFaultCount : 0; }
        static uint faults0;
        internal static void StartStallWatch(Form ui)
        {
            int uiId = (int)GetCurrentThreadId(); Dictionary<int, double> cpu0 = null;
            var t = new System.Threading.Thread(() =>
            {
                long lastPong = Environment.TickCount, lastLoop = Environment.TickCount; bool logged = false; long stallStart = 0;
                var seen = new Dictionary<string, int>(); // breadcrumbs sampled every 500 ms while the UI thread is stuck
                while (true)
                {
                    bool parked=GameMode.On;
                    System.Threading.Thread.Sleep(parked ? 2500 : 500);
                    try
                    {
                        if (ui.IsDisposed) return;
                        long sent = Environment.TickCount;
                        if (GameMode.On || parked) {
                            lastLoop=lastPong=sent; logged=false; seen.Clear(); continue;
                        }
                        // Sleep/hibernate pauses this thread too, so a loop gap >5 s means the PC was suspended: that is not a UI hang. Reset instead of killing the dock on wake.
                        if (sent - lastLoop > 5000) { if (logged) { logged = false; seen.Clear(); } lastPong = sent; Log("StallWatch: system resume gap " + (sent - lastLoop) + " ms, ignored"); }
                        lastLoop = sent;
                        long pong = lastPong;
                        if (sent - pong > 1200)
                        {
                            if (!logged) { logged = true; stallStart = pong; cpu0 = ThreadCpu(); seen.Clear(); faults0 = PageFaults(); Log("UI STALL begin (no response for " + (sent - pong) + " ms) last mark=" + Mark + "; DockScan running " + DockScan.RunningMs + " ms"); }
                            string mk = Mark ?? ""; int c; seen.TryGetValue(mk, out c); seen[mk] = c + 1;
                            // Frozen for a full minute: restart cleanly instead of leaving a dead dock and bar on screen.
                            if (sent - pong > 60000 && !QuitRequested) { Log("UI HUNG 60 s at mark=" + mk + ": restarting via VineDockGuard"); Relaunch(); try { TaskbarControl.Restore(); } catch { } Process.GetCurrentProcess().Kill(); } if (c == 0 && seen.Count > 1) Log("UI STALL still stuck, now at mark=" + mk);
                        }
                        else if (logged) { logged = false; Log("UI STALL end after ~" + (sent - stallStart) + " ms; page faults " + unchecked(PageFaults() - faults0) + "; cpu: " + ThreadDelta(cpu0, uiId) + "; where: " + string.Join(", ", seen.OrderByDescending(k => k.Value).Take(4).Select(k => k.Key + " x" + k.Value).ToArray())); }
                        ui.BeginInvoke((Action)(() => { long now = Environment.TickCount; if (logged && now - lastPong > 0) { } lastPong = now; }));
                    }
                    catch { }
                }
            });
            t.IsBackground = true; t.Name = "StallWatch"; t.Priority = System.Threading.ThreadPriority.AboveNormal; t.Start();
        }

        internal static volatile string Mark = ""; // breadcrumb: where the UI thread last announced itself; the stall detector prints it
        internal static void Slow(string what, Stopwatch sw) { if (sw.ElapsedMilliseconds >= 150) Log("SLOW " + what + " " + sw.ElapsedMilliseconds + " ms"); }
        internal static void T(string what) { try { var p = Process.GetCurrentProcess(); Log("T " + what + " wall=" + (int)(DateTime.Now - p.StartTime).TotalMilliseconds + " cpu=" + (int)p.TotalProcessorTime.TotalMilliseconds); } catch { } }
        internal static void Log(string message)
        {
            Log(new Exception(message));
        }

        internal static void Log(Exception ex)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Brand.Slug);
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "dock.log");
                try
                {
                    var fi = new FileInfo(file);
                    if (fi.Exists && fi.Length > 4 * 1024 * 1024)
                    {
                        string old = file + ".old";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(file, old);
                    }
                }
                catch { }
                File.AppendAllText(file, DateTime.Now + " " + ex + Environment.NewLine);
            }
            catch { }
        }
    }

    // Hides the Windows taskbar while the dock runs: turns on auto-hide (so the work area is released)
    // and hides the taskbar windows so hovering the screen edge can't bring it back. Restore() undoes both.
    static class TaskbarControl
    {
        const uint ABM_GETSTATE = 4, ABM_SETSTATE = 10;
        const uint ABS_AUTOHIDE = 1, ABS_ALWAYSONTOP = 2;
        const int SW_HIDE = 0, SW_SHOWNA = 8;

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
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);

        static bool hidden;
        static uint previousState = ABS_ALWAYSONTOP;

        public static bool IsHidden { get { return hidden; } }

        // Set when a replacement dock instance is about to start (update / guard relaunch): Restore() then leaves the
        // taskbar hidden so it doesn't flash back for the seconds until the new instance hides it again.
        public static bool Handoff;

        public static void Hide()
        {
            // Arm the shell watch before the early return: if Explorer is already gone when the
            // dock starts, this is exactly the case that used to leave a black screen.
            EnsureShellWatch();
            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            if (tray == IntPtr.Zero) return;

            if (!hidden)
            {
                APPBARDATA get = NewData(tray);
                previousState = (uint)(ulong)SHAppBarMessage(ABM_GETSTATE, ref get);
                // A previous instance handed the hidden taskbar over: its saved state is the user's real one (the live one is our auto-hide).
                try { uint sv; if (File.Exists(StatePath()) && uint.TryParse(File.ReadAllText(StatePath()).Trim(), out sv)) previousState = sv; } catch { }
                try { File.WriteAllText(StatePath(), previousState.ToString()); } catch { } // survives a kill, so the uninstaller restores exactly this state
                // Hide the taskbar visually by emptying its window region. Do NOT ShowWindow(SW_HIDE)
                // and do NOT write the AppBar state: either makes Explorer recompute the work area,
                // and a work-area change reflows every desktop icon. An empty region leaves the
                // window (and therefore the work area) exactly where it is.
                hidden = true;
            }
            HideWindows();
            EnsureStartWatch();
        }

        // Explorer can bring the taskbar back (e.g. after a restart), so this is called on every refresh.
        public static void EnsureHidden()
        {
            // startShown: Start is on screen and we deliberately handed the taskbar back, so the
            // refresh loop must not empty it again until Start closes.
            if (hidden && !startShown) HideWindows();
            EnsureStartWatch();
            EnsureShellWatch();
        }

        // ---- Explorer shell watchdog ----
        // 2.1.8: Force Close on a File Explorer item could kill the explorer.exe that hosts the
        // taskbar and desktop, leaving a black screen until Explorer was started by hand. The
        // item path is now protected, and this timer is the second line of defence: if the shell
        // disappears while VineDock is still hiding the taskbar, bring Explorer back.
        static System.Threading.Timer shellWatch;
        static int shellMisses;

        static void EnsureShellWatch()
        {
            if (shellWatch != null) return;
            shellWatch = new System.Threading.Timer(_ => WatchShell(), null, 1000, 1000);
            Program.Log("SHELL watch armed");
        }

        static void StopShellWatch()
        {
            if (shellWatch == null) return;
            shellWatch.Dispose();
            shellWatch = null;
            shellMisses = 0;
        }

        static void WatchShell()
        {
            try
            {
                if (!hidden || Handoff || Environment.HasShutdownStarted) { shellMisses = 0; return; }
                if (ShellOpen.ShellRunning()) { shellMisses = 0; return; }
                if (++shellMisses < 3) return; // 3 s: Explorer restart / logoff takes a moment
                shellMisses = 0;
                Program.Log("SHELLGUARD shell missing 3 s, restarting explorer.exe");
                ShellOpen.EnsureShell();
            }
            catch (Exception ex) { try { Program.Log(ex); } catch { } }
        }



        // ---- Start menu release ----
        // The Windows Start menu is hosted by StartMenuExperienceHost and anchors itself to the
        // taskbar. While VineDock keeps that taskbar's window region empty, pressing Win can open
        // Start and then leave it half painted, with the whole desktop sitting on the shell's
        // "app starting" cursor: the pointer spins, clicks go nowhere and only killing the Start
        // host recovers it. Hand the taskbar back for as long as Start is on screen, then empty
        // the region again once it closes. Nothing about the AppBar state or the work area changes,
        // so desktop icons never reflow.
        delegate bool EnumProc(IntPtr h, IntPtr l);

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr rgn);

        static System.Threading.Timer startWatch;
        static volatile bool startShown;
        static bool startWasOpen;

        static void EnsureStartWatch()
        {
            if (startWatch != null) return;
            startWatch = new System.Threading.Timer(_ => WatchStartMenu(), null, 400, 400);
            Program.Log("START watch armed");
        }

        static void StopStartWatch()
        {
            if (startWatch == null) return;
            startWatch.Dispose();
            startWatch = null;
            startWasOpen = false;
            startShown = false;
        }

        static void WatchStartMenu()
        {
            bool open;
            try { open = StartMenuOpen(); } catch { return; }
            if (open == startWasOpen) return;
            startWasOpen = open;
            if (open)
            {
                if (startShown) return;
                startShown = true;
                // Judge by the taskbar's real window region, not by the `hidden` flag: a previous
                // instance can leave the region empty while this instance never set the flag.
                wasEmpty = TrayRegionEmpty();
                ShowWindows();
                Program.Log("START open: taskbar handed back while Start is up");
            }
            else if (startShown)
            {
                startShown = false;
                if (hidden || wasEmpty) HideWindows();
                Program.Log("START closed: taskbar hidden again");
            }
        }

        static bool wasEmpty;

        static bool TrayRegionEmpty()
        {
            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            if (tray == IntPtr.Zero) return false;
            IntPtr rgn = CreateRectRgn(0, 0, 1, 1);
            try { return GetWindowRgn(tray, rgn) == 1; } // 1 = NULLREGION, i.e. we emptied it
            finally { DeleteObject(rgn); }
        }

        static bool StartMenuOpen()
        {
            // Identify Start by its owner process, not by window class: Win11 ships several
            // class names for the same surface (Windows.UI.Core.CoreWindow,
            // XamlExplorerHostIslandWindow, ..._WASDK) and they change between builds.
            bool open = false;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h)) return true;
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == 0) return true;
                string name;
                if (!procNames.TryGetValue(pid, out name))
                {
                    name = Proc.Name(pid);
                    if (procNames.Count > 256) procNames.Clear();
                    procNames[pid] = name;
                }
                if (!string.Equals(name, "StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase)) return true;
                open = true;
                return false;
            }, IntPtr.Zero);
            return open;
        }

        static readonly Dictionary<uint, string> procNames = new Dictionary<uint, string>();

        // Explorer restarted (TaskbarCreated): the new taskbar is visible again. Hide its window;
        // leave the AppBar state and work area untouched so desktop icons never reflow.
        public static void Reapply()
        {
            if (!hidden) return;
            HideWindows();
        }

        public static void Restore()
        {
            if (!hidden) return;
            if (Handoff) return; // a new instance takes over; keep it hidden and keep the state file
            hidden = false;
            StopStartWatch();
            StopShellWatch();

            ShowWindows();
            // Never write the AppBar state or broadcast WM_SETTINGCHANGE here: both make Explorer
            // recompute the work area, which reflows desktop icons. Clearing the empty region is a
            // complete restore because the taskbar window was never hidden.
            try { File.Delete(StatePath()); } catch { }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint t, out IntPtr r);
        static string StatePath() { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "taskbar-state.txt"); }

        public static void ForceRestore()
        {
            previousState = ABS_ALWAYSONTOP;
            try { uint v; if (uint.TryParse(File.ReadAllText(StatePath()).Trim(), out v)) previousState = v; } catch { }
            hidden = true;
            Restore();
        }

        // Quit path. Restore() trusts the in-process `hidden` flag, but the taskbar may have been hidden by an
        // earlier instance (update / guard restart) and merely inherited: in that case quitting used to leave the
        // desktop with no taskbar and no way back. This ignores both flags, puts the saved state back and always
        // re-shows the tray windows.
        public static void RestoreForQuit()
        {
            Handoff = false;
            previousState = ABS_ALWAYSONTOP;
            try { uint v; if (uint.TryParse(File.ReadAllText(StatePath()).Trim(), out v)) previousState = v; } catch { }
            hidden = true;
            Restore();
            ShowWindows();
            try { File.Delete(StatePath()); } catch { }
        }

        static APPBARDATA NewData(IntPtr hwnd)
        {
            var d = new APPBARDATA();
            d.cbSize = Marshal.SizeOf(typeof(APPBARDATA));
            d.hWnd = hwnd;
            return d;
        }

        static void HideWindows()
        {
            foreach (IntPtr h in TrayWindows())
            {
                IntPtr rgn = CreateRectRgn(0, 0, 0, 0);
                if (rgn == IntPtr.Zero) continue;
                if (SetWindowRgn(h, rgn, true) == 0) DeleteObject(rgn); // system owns it on success
            }
        }

        static void ShowWindows()
        {
            foreach (IntPtr h in TrayWindows())
            {
                SetWindowRgn(h, IntPtr.Zero, true);
                // Clearing the region is enough for the new hide path. ShowWindowAsync is only
                // a safety net for a taskbar that an older build left SW_HIDE'd; on a normal
                // visible bar it is a no-op and does not touch the work area.
                NativeMethods.ShowWindowAsync(h, SW_SHOWNA);
            }
        }

        static List<IntPtr> TrayWindows()
        {
            var list = new List<IntPtr>();
            IntPtr main = FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero) list.Add(main);
            IntPtr h = IntPtr.Zero;
            while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) list.Add(h);
            return list;
        }
    }

    static class NativeMethods
    {
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int cx; public int cy; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }

        // Only GetIcon is used. The void members fill the vtable slots before it.
        [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IImageList
        {
            void Add();
            void ReplaceIcon();
            void SetOverlayImage();
            void Replace();
            void AddMasked();
            void Draw();
            void Remove();
            [PreserveSig] int GetIcon(int i, int flags, ref IntPtr picon);
        }

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr h);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool EnumThreadWindows(uint threadId, EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Win32.RECT r);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        public delegate bool EnumChildProc(IntPtr h, IntPtr lp);
        [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumChildProc p, IntPtr lp);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int InternalGetWindowText(IntPtr h, StringBuilder s, int n);
        // Reads the cached title without sending WM_GETTEXTLENGTH, so a frozen app can never freeze the dock. Callers only test for 0.
        public static int GetWindowTextLength(IntPtr h) { var sb = new StringBuilder(2); return InternalGetWindowText(h, sb, 2); }
        [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll", EntryPoint = "keybd_event")] static extern void keybd_event_raw(byte vk, byte scan, uint flags, UIntPtr extra);
        // 1.0.0: every synthetic key goes through this audited wrapper. User-triggered shortcuts still work;
        // automated checks can assert that Alt+Tab / Win+D / minimize paths add zero injections.
        public static void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra)
        {
            InputAudit.Key(vk);
            keybd_event_raw(vk, scan, flags, extra);
        }
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder name, ref int size);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SHGetFileInfo(string path, uint attrs, ref SHFILEINFO info, uint size, uint flags);
        [DllImport("shell32.dll")] public static extern int SHGetImageList(int listType, ref Guid iid, out IImageList list);
    }

    enum Kind { App, Folder, File, Url, Start, Mission, Launchpad, Trash, Split, Minimized, Bundle }

    // One line of dock.txt.
    sealed class Entry
    {
        public int Section;     // -1 = fixed dock, 0 = normal apps, 2 = right-hand section (after ---)
        public string Label;    // optional custom name
        public string Target;
        public string Raw;      // the original line, used to remove it again
        public bool SepBefore;  // a user separator (=== line in dock.txt) sits just before this entry
    }

    sealed class Item
    {
        public Kind Kind;
        public string Target;
        public string Label;
        public Bitmap WinIcon;  // a running web app window's own icon (fallback when no Start-menu icon is found)
        public string Aumid;    // AppUserModelID of the app's window, when running (Store apps, web apps...)
        public Entry Entry;     // null for running apps that are not pinned
        public int Section;     // -1 fixed dock, 0 pinned apps, 2 right-hand section, 3 minimized/trash, 4 running-only
        public bool SepBefore;
        public bool Fixed;      // in the fixed dock: reorder inside it, never drag out or remove here
        public Bitmap Icon;
        public Bitmap OwnedSnapshotTile;
        // Icon pre-scaled to whole pixel sizes, so a frame blits 1:1 instead of re-filtering the 96px source.
        public readonly Dictionary<int, Bitmap> Scaled = new Dictionary<int, Bitmap>();
        public Bitmap ScaledFrom;
        public void ReleaseSizes(){
            foreach(var b in Scaled.Values)b.Dispose();
            Scaled.Clear();ScaledFrom=null;
        }
        public void RememberSize(int size,Bitmap b){
            if(Scaled.Count>=24){
                int farthest=Scaled.Keys.First(),gap=Math.Abs(farthest-size);
                foreach(int k in Scaled.Keys)if(Math.Abs(k-size)>gap){farthest=k;gap=Math.Abs(k-size);}
                Scaled[farthest].Dispose();Scaled.Remove(farthest);
            }
            Scaled[size]=b;
        }
        public string ToolArtId;
        public List<IntPtr> Handles = new List<IntPtr>();
        public bool BackgroundOnly; // alive, but every window was destroyed; no handle to focus
        // A launcher for something inside VineDock itself (Settings, Mirror). Its target resolves to
        // our own exe, which is always running, so "process is alive" would light a false dot under it.
        public bool NoDot;
        public List<Item> Members; // Split: the app items in the group
        public Spring ScaleSpring = new Spring(1);
        public double Goal = 1;
        public double BounceHeight, BounceVelocity;      // launch bounce: a ball bouncing on the dock
        public DateTime LaunchStart = DateTime.MinValue; // set while an app is launching
        public DateTime RestUntil = DateTime.MinValue;   // short pause between rounds of bounces
        public Spring Shift = new Spring(0);             // horizontal glide when icons trade places
        public RectangleF Rect;
        // Dock slot width in icon units. 1 is a normal square icon; the system strip is a wider
        // slot that holds a ring, two rate rows and four tiles side by side.
        public float WidthUnits = 1f;
        public bool HasDesktopTile, CompactStrip;

        public double Scale { get { return ScaleSpring.Value; } }
        public bool Bouncing { get { return BounceHeight > 0.01 || BounceVelocity > 0.01; } }

        public string Key { get { return Kind + "|" + Target; } }
    }

    sealed partial class DockForm : Form
    {
        static int BaseSize = 48;       // icon size at rest (px); see docksize.txt
        static double MaxScale = 1.75;  // magnification under the cursor; 1 = off
        // Layout constants in 96-dpi units; Sc is the dock monitor scale (Dpi.Of), so these properties are device pixels.
        internal static float Sc = 1f;
        static int Px(int v) { return (int)Math.Round(v * Sc); }
        static int Gap { get { return Px(Tokens.Space2); } }              // space between icons
        static int BasePx { get { return Px(BaseSize); } }    // icon size at rest in device pixels
        static int GroupGap { get { return Px(Tokens.Space4); } }        // extra space between sections
        static int PadX { get { return Px(Tokens.Space3); } }            // inner padding of the dock pill
        static int PadY { get { return Px(Tokens.Space2); } }
        static int BottomMargin { get { return Px(Tokens.Space2); } }     // space between dock and the bottom of the screen
        static int FormHeight { get { return (int)Math.Ceiling(BasePx * Math.Max(1.0, MaxScale)) + Px(66); } }
        static int IconSource = 96;     // icon source bucket: 96/@1x, 120/@1.25x, 144/@1.5x, 192/@2x
        // Pick the smallest source bucket that covers the largest drawn size at this
        // monitor DPI. Buckets are the conventional 1x/1.25x/1.5x/2x set, so a 150%
        // monitor gets the @1.5x bitmap instead of a resampled 96px icon.
        static bool FitIconSource()
        {
            int need = (int)Math.Ceiling(BaseSize * Sc * Math.Max(1.0, MaxScale));
            int bucket = need <= 96 ? 96 : need <= 120 ? 120 : need <= 144 ? 144 : 192;
            if (bucket == IconSource) return false;
            IconSource = bucket;
            return true;
        }

        // Motion. Magnification is a nearly critically damped spring: quick, no wobble. The launch bounce is
        // a ball under gravity that keeps ~55% of its speed on each landing (about three bounces per round).
        const double MagnifyOmega = 26, MagnifyZeta = 0.9;
        const double Gravity = 2600, Restitution = 0.55, MinBounceSpeed = 50;
        const double BounceLaunchSpeed = 322;   // = sqrt(2 * Gravity * 20 px)
        static double LaunchSpeed { get { return Motion.Reduced ? 0 : BounceLaunchSpeed; } } // Reduce Motion: no bounce
        const double LaunchTimeout = 8;         // seconds to keep bouncing if the app never shows a window
        static int PillRadius { get { return Math.Max(Px(10), PillHeightConst * Appearance.Roundness / 100); } }  // ~1/4 of bar height (reference)      // rounded-rectangle corners, like the macOS dock
        static int CanvasSlack { get { return Px(260); } }    // extra width so magnified icons never clip

        const int GWL_EXSTYLE = -20;
        const int WS_EX_TOOLWINDOW = 0x80;
        const int WS_EX_APPWINDOW = 0x40000;
        const int WS_EX_NOACTIVATE = 0x08000000;
        const int WS_EX_LAYERED = 0x80000;
        const int DWMWA_CLOAKED = 14;
        const int SW_RESTORE = 9, SW_MINIMIZE = 6;
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        const uint SHGFI_SYSICONINDEX = 0x4000;
        const uint SHGFI_USEFILEATTRIBUTES = 0x10;
        const int SHIL_JUMBO = 4;
        const int ILD_TRANSPARENT = 1;
        const byte VK_MENU = 0x12;
        const byte VK_LWIN = 0x5B;
        const uint KEYEVENTF_KEYUP = 0x2;

        static readonly Color LabelFill = Palette.Alpha(Palette.TextPrimary, 190);

        static readonly string[] DefaultConfig =
        {
            "# " + Brand.Name + " pins. One item per line. Lines starting with # are ignored.",
            "# Items: apps (.exe/.lnk), folders, files, websites (https://...), ms-settings:, shell: links, [start]",
            "# [fixed] starts the fixed Dock; [main] returns to the normal Dock; --- starts the right-hand section.",
            "# Use \"Label | target\" to give an item a custom name.",
            "# @hide-taskbar on   hides the Windows taskbar while the dock runs (use off to keep it).",
            "@hide-taskbar on",
            "# @theme light | dark | system   light is the default; system follows Windows.",
            "@theme mist-night",
            "@dock-motion 2",
            "@quality 2",
            "@battery-saver off",
            "# @font = Inter   sets the typeface (default: Inter, then Segoe UI Variable). SF Pro isn't licensed for Windows.",
            "",
            "[fixed]",
            "[apps]",
            "[widgets]",
            "VineDock设置 | %APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\" + Brand.Slug + " 设置.lnk",
            "Airplay镜像 | %APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\" + Brand.Slug + " 镜像.lnk",
            "[island]",
            "设置 | ms-settings:",
            "[main]",
            "[start]",
            "%windir%\\explorer.exe",
            "%ProgramFiles(x86)%\\Microsoft\\Edge\\Application\\msedge.exe",
            "%windir%\\system32\\notepad.exe"
        };

        readonly Timer animTimer = new Timer();
        readonly Timer refreshTimer = new Timer();
        int lastItemBuild;
        DockScan.Snap rebuiltSnap; // the snapshot the current item list was built from
        Timer cursorGuard;
        MenuPopup popup; // the open right-click menu, if any
        Item previewItem;
        DateTime lastPreviewClose = DateTime.MinValue;
        int dropIndex = -1;                      // dock item under a file drag in progress (-1 = none)
        DateTime dropSince = DateTime.MaxValue;  // when the drag started resting on dropIndex
        Item dropHot;                            // item highlighted as a valid drop target
        Form preview; // window thumbnails shown while hovering an app with several windows
        DateTime hoverSince = DateTime.UtcNow;
        Point speedPt; DateTime speedAt = DateTime.UtcNow;
        Item hoverTarget;
        bool warmPreview,folderPrefetched;
        internal static bool PreviewReady(double dwell,double still,bool warm,bool folder){
            if(dwell<(warm?90:folder?120:230))return false;
            return still>=65 || dwell>=420;
        }
        static bool SamePreviewItem(Item a,Item b){
            return ReferenceEquals(a,b) || (a!=null && b!=null && a.Kind==b.Kind && a.Target==b.Target);
        }
        readonly bool tFields0 = TF0(); static bool TF0() { Program.T("fields-before-font"); return true; }
        Font labelFont = Typography.Text(9.5f, Weight.Medium);
        Font countFont = Typography.Text(10.5f, Weight.Semibold);
        readonly bool tFields = TF();
        static bool TF() { Program.T("fields-after-font"); return true; }
        readonly Dictionary<string, Bitmap> iconCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        readonly string configPath = AppPaths.Config;
        static int pillHeight { get { return BasePx + 2 * PadY; } }

        List<Entry> entries = new List<Entry>();
        bool hideTaskbar = true;
        DateTime configStamp = DateTime.MinValue;
        List<Item> items = new List<Item>();
        RectangleF pillRect;
        int hoverIndex = -1;
        int labelIndex = -1; // nearest icon for the hover name bubble, even when the pointer sits between two icons
        // The system strip is not magnified, so it needs its own hover bookkeeping: which of its five zones the
        // pointer is over (0 = memory ring, 1..4 = the four buttons) and a short-lived line for the clean result.
        int stripZone = -1;
        string stripToast;
        DateTime stripToastUntil = DateTime.MinValue;
        Surface surface;
        readonly FrameClock clock = new FrameClock();
        VsyncDriver vsync;
        bool wasBusy;
        double priorPointerX;
        internal static double TrackPointer(double start,double target,double icon,double elapsed){
            double d=target-start;
            double ratio=Math.Min(1,Math.Abs(d)/Math.Max(1,icon));
            double tau=SmoothTau/(1+ratio*2.0);
            return start+d*(1-Math.Exp(-Math.Max(0,elapsed)/tau));
        }
        double smoothX = double.NaN; long smoothTk; const double SmoothTau = 0.014;

        // Long press to rearrange: hold still on a pinned icon to pick it up, drag it sideways, release to drop it.
        const int HoldMs = 380, HoldTolerance = 4;
        const double DragScale = 1.15, ShiftOmega = 30, ShiftZeta = 0.85;
        Item pressItem, dragItem;
        Point pressPoint;
        DateTime pressTime;
        string lastActKey = "";
        DateTime lastActAt = DateTime.MinValue;
        double dragX;

        // Slides down out of sight while a fullscreen app is in front (0 = shown, 1 = hidden).
        Spring hideSpring = new Spring(0);
        int fullscreenTick, taskbarTick, gmPoll;
        bool hideForApp;
        string[] hideApps = new string[0]; DateTime hideAppsRead = DateTime.MinValue;

        // Per-app hidden mode: @hide-dock-apps=chrome.exe,code.exe in dock.txt auto-hides the dock while one of those apps is in front.
        bool HideForFrontApp()
        {
            try
            {
                if ((DateTime.Now - hideAppsRead).TotalSeconds > 5)
                {
                    hideAppsRead = DateTime.Now;
                    string v = SetCfg.Get("hide-dock-apps");
                    hideApps = string.IsNullOrWhiteSpace(v) ? new string[0] : v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
                }
                if (hideApps.Length == 0) return false;
                uint pid; NativeMethods.GetWindowThreadProcessId(Win32.GetForegroundWindow(), out pid);
                string exe = Proc.Path(pid);
                if (exe == null) return false;
                string name = System.IO.Path.GetFileName(exe);
                foreach (string a in hideApps) if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }
        const double HideOmega = 22, HideZeta = 1.0;
        static float HideDistance { get { return PillHeightConst + BottomMargin + Px(14); } }
        static int PillHeightConst { get { return BasePx + 2 * PadY; } }

        public static DockForm Instance { get; private set; }

        // Dock visibility is manual: @show-dock on/off. The old @auto-hide-dock value is ignored
        // so the dock can never slide out of its fixed strip on its own.
        internal static bool ShowDockOn = true;
        // Smart auto-hide: keep the pill out of sight until the pointer touches the dock edge (or the
        // dock is busy with a popup/drag), and never hold an AppBar strip while enabled so maximized
        // windows use the full screen and Explorer does not reflow on every hide/reveal.
        internal static bool AutoHideDock;
        internal static int AutoHideDelayMs = 600;
        DateTime autoHideSince = DateTime.MinValue;
        bool autoHideHidden;
        bool dockReserved;
        int dockReservedHeight;

        static void ReadDockSwitches()
        {
            ShowDockOn = SetCfg.GetBool("show-dock", true);
            AutoHideDock = SetCfg.GetBool("auto-hide-dock", false);
            int delay;
            if (!int.TryParse(SetCfg.Get("auto-hide-delay"), out delay)) delay = 600;
            AutoHideDelayMs = Math.Max(150, Math.Min(2500, delay));
        }

        internal void SetAutoHide(bool on)
        {
            SetCfg.SetBool("auto-hide-dock", on);
            ReadDockSwitches();
            autoHideSince = DateTime.MinValue;
            autoHideHidden = false;
            hideSpring.Snap(on ? 0 : 0);
            UpdateReservation();
            FitCanvas();
            Redraw();
            Program.Log("AUTOHIDE " + (on ? "on" : "off"));
        }

        internal void SetAutoHideDelay(int ms)
        {
            AutoHideDelayMs = Math.Max(150, Math.Min(2500, ms));
            SetCfg.Set("auto-hide-delay", AutoHideDelayMs.ToString(), false);
            autoHideSince = DateTime.MinValue;
        }

        // Moves the dock to whichever display currently holds the pointer, then persists that choice
        // through ChangeMonitor (including per-monitor size/magnify and AppBar re-registration).
        internal bool MoveToCursorScreen()
        {
            try
            {
                Screen target = Screen.FromPoint(Cursor.Position);
                ChangeMonitor(target.Primary ? "" : target.DeviceName);
                Program.Log("MONITOR move to cursor -> " + target.DeviceName);
                return true;
            }
            catch (Exception ex) { Program.Log(ex); return false; }
        }

        // The centre of the dock icon that belongs to this window's app (screen coordinates), for the genie effect.

        // A switch changed (Settings, the top bar menu or an edit of dock.txt): apply it now.
        internal void ApplyDockMode()
        {
            ReadDockSwitches(); Program.T("switches");
            if (ShowDockOn) VineWidget.Metrics.Sample();
            animTimer.Interval = 50;
            if (!animTimer.Enabled) animTimer.Start();
            if (!ShowDockOn)
            {
                if (Visible) Hide();
                return;
            }
            UpdateReservation();
        }

        // Hide Dock / Show Dock is the only thing that changes dock visibility. The dock is
        // never auto-hidden, never slides and never repositions itself on its own.
        internal void SetDockVisible(bool on)
        {
            ShowDockOn = on;
            try { SetCfg.SetBool("show-dock", on); } catch { }
            if (on)
            {
                try
                {
                    Show();
                    FitCanvas();
                    KeepOnTop(this);
                    // The surface is kept while the dock is hidden, so showing it again is a blit instead of a full
                    // glass repaint. Only a changed canvas size forces the expensive path.
                    if (surface != null && surface.Width == Width && surface.Height == Height)
                        surface.Present(Handle, Left, Top);
                    else
                        Redraw();
                    if (!animTimer.Enabled) animTimer.Start();
                }
                catch { }
            }
            else
            {
                try { if (popup != null) popup.Close(); } catch { }
                try { if (preview != null) preview.Close(); } catch { }
                // Hiding is visibility only. Releasing the bottom strip here would send SHAppBarMessage to Explorer
                // on every click, and Explorer answers by reflowing every window and desktop icon - that is the
                // stutter people see when they toggle Show/Hide Dock a few times. The reservation now follows the
                // dock's existence, not its visibility.
                try { Hide(); } catch { }
            }
        }

        // With the dock shown and not auto-hiding, its strip is reserved as a bottom appbar so maximized windows stop at
        // its top edge (the top bar does the same at the top). Otherwise the reservation is dropped.
        internal void CheckReservation(){
            if(AutoHideDock){if(dockReserved||DockReserve.Attached)ReleaseBottom();return;}
            if(GameMode.On || !ShowDockOn || !IsHandleCreated || !Visible)return;
            if(!dockReserved || !DockReserve.Attached)UpdateReservation();
            else DockReserve.Recheck();
        }

        void UpdateReservation()
        {
            if(GameMode.On)return;
            if(AutoHideDock){ReleaseBottom();return;}
            if (ShowDockOn && IsHandleCreated)
            {
                // Set() re-registers the appbar and makes Explorer reflow the whole desktop; a reservation that
                // is already in place does not need asking again.
                if (!dockReserved || !DockReserve.Attached || !DockReserve.Positioned) ReserveBottom();
            }
            else ReleaseBottom();
        }

        // Reserve the bottom edge once per display/height change. This keeps
        // maximized windows clear of the dock without constantly reflowing Explorer.
        void ReserveBottom()
        {
            if(AutoHideDock){ReleaseBottom();return;}
            try
            {
                Rectangle screen = DockScreen.Bounds;
                int h = PillHeightConst + BottomMargin + 2;
                DockClamp.Top = screen.Bottom - h;
                DockClamp.Monitor = screen;
                DockClamp.Start();
                // A real bottom appbar is what makes a maximized window stop at the dock's top
                // edge. Without it the window runs underneath the translucent pill and the glass
                // picks up the app's white content instead of the wallpaper.
                if (IsHandleCreated)
                {
                    DockReserve.Set(Handle, screen, h);
                    dockReserved = DockReserve.Attached;
                    dockReservedHeight = h;
                }
            }
            catch { }
        }

        void ReleaseBottom()
        {
            dockReserved = false;
            dockReservedHeight = 0;
            try { DockReserve.Detach(IsHandleCreated ? Handle : IntPtr.Zero); } catch { }
            DockClamp.Top = 0;
        }


        // Dock size / magnification, kept next to the exe in docksize.txt ("size=48" / "magnify=1.75").
        static string SizeFile { get { return Path.Combine(AppPaths.DataDir,"docksize.txt"); } }
        static string MonitorKey(string name) {
            return "display-"+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(name??"")).TrimEnd('=');
        }
        static void SaveLayout()
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            string key=MonitorKey(DockMonitor);
            var lines=new List<string>();
            if(File.Exists(SizeFile))
                foreach(string line in File.ReadAllLines(SizeFile))
                    if(line.StartsWith("display-")&&!line.StartsWith(key+"="))lines.Add(line);
            string mag=MaxScale.ToString(System.Globalization.CultureInfo.InvariantCulture);
            lines.Add("monitor="+DockMonitor);
            lines.Add("size="+BaseSize);
            lines.Add("magnify="+mag);
            lines.Add(key+"="+BaseSize+","+mag);
            string tmp=SizeFile+"."+Guid.NewGuid().ToString("N");
            try {
                File.WriteAllLines(tmp,lines);
                if(File.Exists(SizeFile))File.Replace(tmp,SizeFile,SizeFile+".bak");
                else File.Move(tmp,SizeFile);
            } finally {if(File.Exists(tmp))File.Delete(tmp);}
        }
        public void ChangeMonitor(string name)
        {
            SaveLayout();
            int size=BaseSize;
            double mag=MaxScale;
            string prefix=MonitorKey(name)+"=";
            foreach(string line in File.ReadAllLines(SizeFile)) {
                if(!line.StartsWith(prefix))continue;
                var pair=line.Substring(prefix.Length).Split(',');
                int sz; double zoom;
                if(pair.Length==2 && int.TryParse(pair[0],out sz) && double.TryParse(pair[1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out zoom) && zoom>=1 && zoom<=2.2){ size=sz; mag=zoom; }
            }
            ReleaseBottom();
            string previousMonitor=DockMonitor;
            DockMonitor=name;
            try{SetDockSize(size,mag);}
            catch(IOException){
                DockMonitor=previousMonitor;
                if(ShowDockOn && IsHandleCreated)ReserveBottom();
                throw;
            }
        }
        static void LoadSize()
        {
            try
            {
                foreach (string line in File.ReadAllLines(File.Exists(SizeFile)?SizeFile:Path.Combine(AppPaths.ExeDir,"docksize.txt")))
                {
                    string[] kv = line.Split('=');
                    if (kv.Length == 2 && kv[0].Trim() == "monitor") { DockMonitor = kv[1].Trim(); continue; }
                    double v;
                    if (kv.Length != 2 || !double.TryParse(kv[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) || double.IsNaN(v) || double.IsInfinity(v)) continue;
                    if (kv[0].Trim() == "size") BaseSize = (int)Math.Max(28, Math.Min(88, v));
                    else if (kv[0].Trim() == "magnify") MaxScale = Math.Max(1.0, Math.Min(2.2, v));
                }
            }
            catch { }
        }

        // The display the dock lives on: docksize.txt "monitor=<Screen.DeviceName>" (e.g. \.\DISPLAY2), else the primary one.
        // Dock, its bottom reservation, Mission Control and genie targets all use it.
        internal static string DockMonitor;
        internal static Screen DockScreen
        {
            get
            {
                try
                {
                    if (!string.IsNullOrEmpty(DockMonitor))
                        foreach (Screen s in Screen.AllScreens) if (string.Equals(s.DeviceName, DockMonitor, StringComparison.OrdinalIgnoreCase)) return s;
                }
                catch { }
                return Screen.PrimaryScreen;
            }
        }

        public static int CurrentSize { get { return BaseSize; } }
        public static double CurrentMagnify { get { return MaxScale; } }
        public const int MinSize = 28, MaxSize = 88;
        public const double MinMagnify = 1.0, MaxMagnify = 2.2;
        public void ApplyDockSize(int size, double magnify) { SetDockSize(size, magnify); }

        void SetDockSize(int size, double magnify)
        {
            int oldSize=BaseSize;
            double oldScale=MaxScale;
            BaseSize = Math.Max(28, Math.Min(88, size));
            MaxScale = Math.Max(1.0, Math.Min(2.2, magnify));
            try { SaveLayout(); } catch(Exception ex) {
                BaseSize=oldSize;MaxScale=oldScale;
                Program.Log("Dock layout save failed "+VineDockLog.SafeError(ex));
                throw new IOException("无法保存程序坞尺寸，已恢复原设置。请检查配置文件权限。",ex);
            }
            Program.Mark = "Activate:closing-preview"; if (preview != null) preview.Close(); Program.Mark = "Activate:preview-closed";
            bool bigger = FitIconSource();
            FitCanvas();
            if (ShowDockOn && IsHandleCreated) ReserveBottom();
            if (bigger && IsHandleCreated) BeginInvoke(new Action(RefreshIcons));
            Invalidate();
        }

        public DockForm()
        {
            Program.T("ctor-enter"); Instance = this;
            LoadSize(); Program.T("loadsize");
            // A light/dark flip has to reach every surface, not just this window: panels, popups, the shelf
            // card and the in-process widgets all paint from Theme.Light and each one has its own paint path.
            Theme.Changed += OnThemeChanged;
            FormClosed += delegate { Theme.Changed -= OnThemeChanged; };
            ReadDockSwitches(); Program.T("switches");
            if (ShowDockOn) VineWidget.Metrics.Sample();
            Genie.Install(); Program.T("genie"); // the minimize / restore effect watches for windows being minimized and restored
            FormBorderStyle = FormBorderStyle.None;
            UseWaitCursor = false;
            Cursor = Cursors.Default; // never inherit a system wait cursor during startup
            ShowInTaskbar = false;
            TopMost = true;
            ZOrder.Assign(this, ZOrder.LayerDock);
            AllowDrop = true;
            HandleCreated += delegate { try { DragAcceptFiles(Handle, true); } catch { } };
            StartPosition = FormStartPosition.Manual;

            // Polls the cursor; idles at 50 ms and speeds up to ~60 fps only while animating.
            animTimer.Interval = 50;
            animTimer.Tick += (s, e) => Step();
            focusTimer.Tick += CheckFocus;
            layoutTimer.Tick += RefreshDesktopLayout;
            vsync = new VsyncDriver(this, Step); Program.T("vsync");

            refreshTimer.Interval = 2000;
            refreshTimer.Tick += (s, e) =>
            {
                if (SetCfg.Get("theme")=="schedule" && Theme.Current != SetUi.ThemeSetting())
                {
                    VineWidgetTheme.ApplyDockChoice(SetUi.ThemeSetting());
                    SettingsForm.ReapplyTheme();
                }
                if (ShelfPanel.Busy) return;
                // The fixed strip reads memory and network; sampling here keeps its numbers live
                // now that the desktop actions card is gone.
                try { if (ShowDockOn) VineWidget.Metrics.Sample(); } catch (Exception ex) { Program.Log(ex); }
                MinimizedDock.Track();
                // The dock list is rebuilt by DockScan the moment its snapshot changes (window opened or
                // closed, a pinned file replaced, dock.txt edited). Rebuilding again on the timer produced
                // an identical list every two seconds; the tick now only runs for a snapshot the UI has not
                // consumed yet, or while a launch/focus animation still needs the fresh handles.
                if (items.Any(i => i.LaunchStart != DateTime.MinValue)
                    || !ReferenceEquals(DockScan.Latest, rebuiltSnap)
                    // Periodically recheck titles and icons which may change without a new HWND.
                    || Fullscreen.Due(Environment.TickCount,lastItemBuild,30000)) RebuildItems();
                else Redraw();
            };
            // 1.4.31: no startup Warm() here. It built a DownloadsFan form on the UI thread four seconds after
            // launch, freezing the dock for 3.5-4.2 s (Windows showed the wait cursor). Folder prefetch already
            // runs on a background thread when the pointer nears a folder tile.
#if DEBUG
            // Test hook: a line in mac-dock\scratch\click.trigger names a dock item (part of its target); the dock clicks it, like the user would.
            { var trig = new Timer { Interval = 400 }; trig.Tick += (s, e) => { try { string tf = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch", "click.trigger"); if (!File.Exists(tf)) return; string want = File.ReadAllText(tf).Trim(); File.Delete(tf); if (want == "@settings-close") { SettingsForm.CloseForTest(); return; } if (want.StartsWith("@bright:")) { int bv = int.Parse(want.Substring(8)); Program.Log("TRIGGER bright " + bv); Brightness.SetLatest(bv); return; } if (want == "@night-on") { Program.Log("TRIGGER night on"); NightLight.Set(true); return; } if (want == "@night-off") { Program.Log("TRIGGER night off"); NightLight.Set(false); return; } if (want == "@game") { Program.Log("TRIGGER game mode"); Fullscreen.ToggleGame(); return; } if (want == "@audio") { Program.Log("TRIGGER audio"); try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch", "audio.txt"), AudioOut.Dump()); } catch { } return; } if (want == "@quit") { Program.Log("TRIGGER quit"); SetUi.ForceStop(); return; } if (want == "@shelf") { Program.Log("TRIGGER shelf"); ShelfPanel.Toggle(); return; } if (want == "@shelf-menu") { Program.Log("TRIGGER shelf-menu"); ShelfPanel.ShowMenuForTest(); return; }
                        if (want == "@launchpad") { Program.Log("TRIGGER launchpad"); MissionControl.ShowApps(); return; } if (want.StartsWith("@shelf-preset:")) { string pi = want.Substring(14); Program.Log("TRIGGER shelf-preset " + pi); ShelfPanel.SetPresetForTest(int.Parse(pi)); return; } if (want == "@dump") { foreach (Item di in items) { string hs = ""; foreach (IntPtr dh in di.Handles) if (NativeMethods.IsWindow(dh)) hs += dh + (NativeMethods.IsIconic(dh) ? "(min) " : "(vis) "); Program.Log("DUMP " + di.Kind + " | " + di.Target + " | " + di.Label + " | " + hs + " | sec=" + di.Section + " | rect=" + di.Rect.Left.ToString("0") + "," + di.Rect.Top.ToString("0") + "," + di.Rect.Width.ToString("0") + " | icon=" + (di.Icon != null)); } return; } if (want == "@snap") { try { if (surface != null) { string sp = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch", "dock-snap.png"); using (var sb2 = new Bitmap(surface.Bitmap)) sb2.Save(sp, System.Drawing.Imaging.ImageFormat.Png); Program.Log("TRIGGER snap " + sp); } } catch (Exception ex2) { Program.Log(ex2); } return; } if (want.StartsWith("@timer:")) { int tm = int.Parse(want.Substring(7)); VineWidget.SystemActions.ApplyTimerMinutes(tm); Program.Log("TRIGGER timer " + tm + "m -> " + VineWidget.SystemActions.TimerText); return; } if (want.StartsWith("@shutdown:")) { int sm = int.Parse(want.Substring(10)); VineWidget.SystemActions.ApplyShutdownForMinutes(sm); Program.Log("TRIGGER shutdown " + sm + "m -> " + VineWidget.SystemActions.ShutdownFieldText); return; } if (want == "@timer-stop") { VineWidget.SystemActions.StopTimer(); Program.Log("TRIGGER timer stop"); return; } if (want == "@shutdown-cancel") { VineWidget.SystemActions.CancelShutdown(null); Program.Log("TRIGGER shutdown cancel"); return; } if (want == "@barsnap") { try { if (TopBar.Current != null) TopBar.Current.SaveSnapshot(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scratch", "bar-snap.png")); Program.Log("TRIGGER barsnap"); } catch (Exception exb) { Program.Log(exb); } return; } if (want == "@keys") { foreach (var kv in DockScan.RunningCopy()) { string hs = ""; foreach (IntPtr dh in kv.Value) hs += dh + " "; Program.Log("KEY " + kv.Key + " | " + hs); } return; } if (want.StartsWith("@settings:")) { Program.Log("TRIGGER settings page " + want.Substring(10)); SettingsForm.ShowSettings(want.Substring(10)); return; } if (want.StartsWith("@panel-preview:")) { string pid = want.Substring(15); Program.Log("TRIGGER preview " + pid); var pv = Panels.Create(pid, new Point(Screen.PrimaryScreen.WorkingArea.Width / 2, 60), 30, null); pv.Show(); var pvt = new Timer { Interval = 25000 }; pvt.Tick += (s2, e2) => { pvt.Stop(); pvt.Dispose(); try { pv.Close(); } catch { } }; pvt.Start(); return; } if (want.StartsWith("@panel:")) { Program.Log("TRIGGER panel " + want.Substring(7)); TopBar.ShowPanel(want.Substring(7)); return; } if (want == "@settings") { Program.Log("TRIGGER settings"); SettingsForm.ShowSettings(); Program.Log("TRIGGER settings done"); return; } Item hit = items.FirstOrDefault(x => x.Target != null && x.Target.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0); Program.Log("TRIGGER click " + want + " -> " + (hit == null ? "none" : hit.Target)); if (hit != null) { var tsw = Stopwatch.StartNew(); Activate(hit); Program.Log("TRIGGER activate took " + tsw.ElapsedMilliseconds + " ms"); } } catch (Exception ex) { Program.Log(ex); } }; trig.Start(); }
#endif

            Program.T("ctor-a"); LoadConfig(); Program.T("ctor-config");

            if (!configReadDeferred) MigrateDockConfig();
            // Hide-taskbar can take ~400ms inside SHAppBarMessage; run it off the UI thread while
            // the first frame is being prepared, instead of blocking the dock's first paint.
            Program.T("ctor-taskbar-deferred");
            IconWorker.Build = BuildIcon; IconWorker.WebFallback = IsWebFallback; IconWorker.Ready = IconReady;
            DockScan.SetConfig(configPath);
            DockScan.Want(entries.Select(x => x.Target)); Program.T("ctor-scan-deferred"); // first scan runs in the background, after the dock is on screen
            RebuildItems(); Program.T("ctor-rebuild");
            DockScan.Start(this, () => {
                if(!GameMode.On && !ReferenceEquals(DockScan.Latest,rebuiltSnap))RebuildItems();
            }); // later scans run in the background and rebuild only when something changed
            animTimer.Start();
            refreshTimer.Start();
            // A game in front stops the two UI-thread timers that have nothing to update while the dock and the
            // bar are off screen; they restart the moment the game releases the display. The animation timer's
            // pace belongs to this switch alone: game mode keeps a 500 ms fallback poll, and leaving
            // the mode puts it back to the 50 ms resting pace, where Step hands over to the display-refresh driver
            // as soon as the cursor moves.
            GameMode.Changed += delegate { PostGameModeSwitch(); };
            // 1.4.31: a dedicated cursor guard, independent of the animation/vsync path. If a stale wait cursor
            // is left by Explorer or another process, the dock re-asserts its own cursor instead of showing a spinner.
            cursorGuard = new Timer { Interval = 100 };
            cursorGuard.Tick += (s, e) =>
            {
                try
                {
                    NativeMethods.POINT cp; NativeMethods.GetCursorPos(out cp);
                    Point lp = PointToClient(new Point(cp.X, cp.Y));
                    cursorGuard.Interval=ClientRectangle.Contains(lp)?100:400;
                    if (ClientRectangle.Contains(lp))
                    {
                        UseWaitCursor = false;
                        Cursor.Current = Cursors.Default;
                        NativeMethods.SetCursor(Cursors.Default.Handle);
                    }
                }
                catch { }
            };
            cursorGuard.Start();
            // 1.3.116: the two shelf cards are part of the desktop widget grid now.
            // Do not open the old standalone ShelfPanel windows here; the board owns
            // their placement and visibility.
        }

        // ---------- keyboard, accessibility, live settings ----------

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        const int HK_TOGGLE = 0xDC01, HK_LEFT = 0xDC02, HK_RIGHT = 0xDC03, HK_ENTER = 0xDC04, HK_ESC = 0xDC05, HK_HOME = 0xDC06, HK_END = 0xDC07, HK_MENU = 0xDC08;
        int kbIndex = -1, kbSlot;
        const int HK_SPACE=0xDC0A,HK_TAB=0xDC0B,HK_BACKTAB=0xDC0C,HK_CONTEXT=0xDC0D;
        static int FirstSlot(Item it) { return it.CompactStrip?1:0; }
        static int LastSlot(Item it) { return it.Target=="@system"?TileCount(it):0; }
        int KeyboardSlot(Item it) { return Math.Max(FirstSlot(it),Math.Min(kbSlot,LastSlot(it))); }
        int ChildIndex(int index){
            int total=0;
            for(int i=0;i<index && i<items.Count;i++)total+=1+LastSlot(items[i])-FirstSlot(items[i]);
            return total;
        }
        void AnnounceFocus(){
            if(kbIndex<0 || kbIndex>=items.Count)return;
            Item it=items[kbIndex];
            AccessibilityNotifyClients(AccessibleEvents.Focus,ChildIndex(kbIndex)+KeyboardSlot(it)-FirstSlot(it));
        }
        Point kbCursor;

        // Ctrl+Alt+Shift+D puts the keyboard on the dock: Left/Right/Home/End move, Enter opens, Menu key opens the context menu, Esc leaves.
        const int HK_FLASH=0xDC09;
        internal bool FlashRegistered {get;private set;}
        internal void BindFlash(){
            if(!IsHandleCreated || IsDisposed)return;
            if(InvokeRequired){BeginInvoke((Action)BindFlash);return;}
            if(FlashRegistered)UnregisterHotKey(Handle,HK_FLASH);
            FlashRegistered=SetCfg.GetBool("flash-key",true) && RegisterHotKey(Handle,HK_FLASH,0x4003,0x20);
        }
        void RegisterToggleKey() { try { RegisterHotKey(Handle, HK_TOGGLE, 0x2 | 0x1 | 0x4 | 0x4000, 0x44); } catch { } } // MOD_CONTROL|MOD_ALT|MOD_NOREPEAT, D

        void KbEnter()
        {
            if (items.Count == 0 || !Visible) return;
            NativeMethods.POINT p; NativeMethods.GetCursorPos(out p);
            kbCursor = new Point(p.X, p.Y);
            // Keyboard mode starts on the icon under the cursor — that is the one the user is pointing at,
            // so the highlight cannot jump to a distant icon and the pointer stays where it already is.
            // Pressing the hotkey with the cursor off the pill starts at the first icon.
            Point lp = PointToClient(kbCursor);
            int at = IndexAt(lp.X, lp.Y);
            kbIndex = at >= 0 ? at : 0;
            kbSlot=FirstSlot(items[kbIndex]);
            if(items[kbIndex].Target=="@system")
                for(int i=kbSlot;i<=LastSlot(items[kbIndex]);i++)if(ToolBounds(items[kbIndex],i).Contains(lp))kbSlot=i;
            AnnounceFocus();
            // A cursor parked off every icon (in a gap, on the tray strip) is the one case worth a trace:
            // it falls back to the first icon, and these coordinates are what explain the fallback.
            if (at < 0) Program.Log("KB enter missed cur=" + kbCursor.X + "," + kbCursor.Y + " client=" + lp.X + "," + lp.Y
                + " n=" + items.Count + " sc=" + Sc);
            uint[] keys = { 0x25, 0x27, 0x0D, 0x1B, 0x24, 0x23, 0x5D, 0x20, 0x09, 0x09, 0x79 };
            int[] ids = { HK_LEFT, HK_RIGHT, HK_ENTER, HK_ESC, HK_HOME, HK_END, HK_MENU, HK_SPACE, HK_TAB, HK_BACKTAB, HK_CONTEXT };
            for (int i = 0; i < keys.Length; i++) try { RegisterHotKey(Handle, ids[i], ids[i]==HK_BACKTAB || ids[i]==HK_CONTEXT?0x4004u:0x4000u, keys[i]); } catch { }
            if (!animTimer.Enabled) animTimer.Start();
            animTimer.Interval = 16;
        }

        void KbExit()
        {
            if (kbIndex < 0) return;
            kbIndex = -1;
            foreach (int id in new[] { HK_LEFT, HK_RIGHT, HK_ENTER, HK_ESC, HK_HOME, HK_END, HK_MENU, HK_SPACE, HK_TAB, HK_BACKTAB, HK_CONTEXT }) try { UnregisterHotKey(Handle, id); } catch { }
        }

        void KbKey(int id)
        {
            int n = items.Count;
            if (kbIndex < 0 || kbIndex>=n) { KbExit();return; }
            NativeMethods.POINT p; NativeMethods.GetCursorPos(out p); kbCursor = new Point(p.X, p.Y);
            Item selected=items[kbIndex];
            kbSlot=KeyboardSlot(selected);
            if(id==HK_LEFT || id==HK_BACKTAB){
                if(--kbSlot<FirstSlot(selected)){kbIndex=(kbIndex+n-1)%n;kbSlot=LastSlot(items[kbIndex]);}
            }
            else if(id==HK_RIGHT || id==HK_TAB){
                if(++kbSlot>LastSlot(selected)){kbIndex=(kbIndex+1)%n;kbSlot=FirstSlot(items[kbIndex]);}
            }
            else if(id==HK_HOME){kbIndex=0;kbSlot=FirstSlot(items[0]);}
            else if(id==HK_END){kbIndex=n-1;kbSlot=LastSlot(items[n-1]);}
            else if (id == HK_ESC) KbExit();
            else if(id==HK_ENTER || id==HK_SPACE){
                KbExit();
                if(selected.Target=="@system")ActivateTool(selected,ZoneFor(selected,kbSlot));
                else Activate(selected);
            }
            else if (id == HK_MENU || id==HK_CONTEXT)
            {
                Item it = items[Math.Min(kbIndex, n - 1)];
                KbExit();
                if(it.Target=="@system"){
                    if(ZoneFor(it,kbSlot)==3)ShowArrangeModeMenu(it,(int)it.Rect.Left,(int)it.Rect.Top);
                    else ShowToolMenu(it);
                }else ShowMenu(it, new Point((int)(it.Rect.Left + it.Rect.Width / 2), (int)it.Rect.Top));
            }
            AnnounceFocus();
            if (!animTimer.Enabled) animTimer.Start();
            animTimer.Interval = 16;
        }

        // Windows colour mode or the animation-effects switch changed: re-read both and repaint everything that is open.
        bool settingsQueued;
        void OnSystemSettingChanged()
        {
            settingsQueued=false;
            if(IsDisposed||Program.QuitRequested)return;
            Motion.Refresh();
            // Theme.Refresh raises Theme.Changed, and OnThemeChanged already repaints every open form and the
            // widgets, so nothing is repeated here.
            Theme.Refresh();
            Redraw();
        }

        // One signal, every surface. Widgets run in this process but paint from their own theme id, so they
        // need Program.Apply rather than a plain Invalidate. The theme switch writes the registry on a worker
        // thread, so hop to the UI thread before touching forms.
        void OnThemeChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(OnThemeChanged)); } catch { } return; }
            foreach (Form f in Application.OpenForms) { try { f.Invalidate(true); } catch { } }
            try { VineWidget.Program.Apply(); } catch { }
            Redraw();
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new DockAccessible(this); }

        sealed class DockAccessible : Control.ControlAccessibleObject
        {
            readonly DockForm dock;
            public DockAccessible(DockForm d) : base(d) { dock = d; }
            public override string Name { get { return "Dock"; } set { } }
            public override AccessibleRole Role { get { return AccessibleRole.ToolBar; } }
            public override int GetChildCount() { return dock.ChildIndex(dock.items.Count); }
            public override AccessibleObject GetChild(int i) {
                for(int k=0;i>=0 && k<dock.items.Count;k++){
                    Item it=dock.items[k];
                    int n=LastSlot(it)-FirstSlot(it)+1;
                    if(i<n)return new ItemAccessible(this,dock,k,FirstSlot(it)+i);
                    i-=n;
                }
                return null;
            }
            public override AccessibleObject GetFocused(){
                int i=dock.kbIndex;
                return i<0 || i>=dock.items.Count?null:new ItemAccessible(this,dock,i,dock.KeyboardSlot(dock.items[i]));
            }
        }

        sealed class ItemAccessible : AccessibleObject
        {
            readonly DockAccessible parent; readonly DockForm dock; readonly int index;
            readonly int slot;
            public ItemAccessible(DockAccessible p, DockForm d, int i,int s) { slot=s;parent = p; dock = d; index = i; }
            Item It { get { return index < dock.items.Count ? dock.items[index] : null; } }
            public override string Name
            {
                get
                {
                    Item it = It;
                    if (it == null) return "";
                    if(it.Target=="@system")return ToolName(ZoneFor(it,slot));
                    string n = ItemNames.Display(it.Target, it.Label);
                    int wc = LiveWindowCount(it);
                    if (wc > 0) n += "，运行中，" + wc + " 个窗口";
                    int mc = MinimizedWindowCount(it);
                    if (mc > 0) n += "，" + mc + " 个最小化";
                    return n;
                }
                set { }
            }
            public override AccessibleRole Role { get { return AccessibleRole.PushButton; } }
            public override AccessibleObject Parent { get { return parent; } }
            public override string DefaultAction { get { return "执行"; } }
            public override AccessibleStates State {get{
                if(It==null)return AccessibleStates.Unavailable;
                var state=AccessibleStates.Focusable;
                if(index==dock.kbIndex && dock.KeyboardSlot(It)==slot)state|=AccessibleStates.Focused;
                if(It.Target=="@system" && ZoneFor(It,slot)==2 && ScreenCapture.Recording)state|=AccessibleStates.Pressed;
                return state;
            }}
            public override void DoDefaultAction() { Item it = It; if (it != null) dock.BeginInvoke((Action)delegate {
                if(It!=it || slot<FirstSlot(it) || slot>LastSlot(it))return;
                if(it.Target=="@system")dock.ActivateTool(it,ZoneFor(it,slot));else dock.Activate(it);
            }); }
            public override Rectangle Bounds
            {
                get
                {
                    Item it = It; if (it == null) return Rectangle.Empty;
                    RectangleF r = it.Target=="@system"?ToolBounds(it,slot):it.Rect;
                    Point tl = dock.PointToScreen(new Point((int)r.Left, (int)r.Top));
                    return new Rectangle(tl.X, tl.Y, (int)r.Width, (int)r.Height);
                }
            }
        }

        // Follows the dock monitor's DPI: layout constants and the label font are rebuilt when it changes.
        void UpdateScale(Rectangle area)
        {
            float s = Dpi.Of(area);
            if (Math.Abs(s - Sc) < 0.001f) return;
            Sc = s;
            if (FitIconSource()) { if (IsHandleCreated) BeginInvoke(new Action(RefreshIcons)); else RefreshIcons(); }
            labelFont = Typography.Text(9.5f * Sc, Weight.Medium);
            countFont = Typography.Text(10.5f * Sc, Weight.Semibold);
            // 1.9.16: Typography.Text returns a Font owned by the global typography cache, not a
            // private copy. Disposing the previous one here freed the cache entry while the cache
            // kept handing it out: switching 150% -> 100% -> 150% left a dead Font in the cache,
            // every dock repaint then threw "参数无效" out of MeasureString, and the exception
            // logging plus GDI churn is what made the dock stutter. The cache reuses one instance
            // per (family, size, weight), so there is nothing to free here — dropping the reference
            // is enough.
            if (dockReserved) UpdateReservation();
        }

        [DllImport("shell32.dll")] static extern void DragAcceptFiles(IntPtr hwnd, bool accept);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint DragQueryFile(IntPtr hDrop, uint iFile, StringBuilder file, uint cch);
        [DllImport("shell32.dll")] static extern void DragFinish(IntPtr hDrop);
        [StructLayout(LayoutKind.Sequential)] struct DropPoint { public int X; public int Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out DropPoint pt);

        // 1.6.29: files dragged from the desktop never reached OnDragDrop on some machines — the
        // window is layered + no-activate, and Explorer's OLE drag simply refuses it there, so the
        // bin looked like it could not take a file at all. WM_DROPFILES is the plain Win32 channel
        // and does not care about the window style, so the dock accepts files through it as well.
        void DropFilesFromShell(IntPtr hDrop)
        {
            try
            {
                List<string> list = new List<string>();
                uint count = DragQueryFile(hDrop, 0xFFFFFFFF, null, 0);
                for (uint i = 0; i < count; i++)
                {
                    uint len = DragQueryFile(hDrop, i, null, 0);
                    StringBuilder sb = new StringBuilder((int)len + 2);
                    if (DragQueryFile(hDrop, i, sb, (uint)sb.Capacity) > 0) list.Add(sb.ToString());
                }
                DragFinish(hDrop);
                if (list.Count == 0) return;
                DropPoint pt;
                GetCursorPos(out pt);
                Point c = PointToClient(new Point(pt.X, pt.Y));
                int idx = IndexAt(c.X, c.Y);
                if (idx < 0) idx = TrashLooseHit(c.X, c.Y);
                Program.Log("WM_DROPFILES " + list.Count + " item(s) at " + c.X + "," + c.Y + " -> " + (idx >= 0 ? items[idx].Kind.ToString() : "none"));
                if (idx >= 0 && items[idx].Kind == Kind.Trash)
                {
                    string[] files = list.ToArray();
                    BeginInvoke((Action)(() => { RecycleBin.Delete(files); RebuildItems(); }));
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        protected override void WndProc(ref Message m)
        {
            if(shellNotice!=0 && m.Msg==(int)shellNotice){
                int code=unchecked((int)m.WParam.ToInt64());
                if(InterestingShellEvent(code,Fullscreen.Active,GameMode.UserHeld))QueueFocusCheck(code,m.LParam);
                return;
            }
            if (m.Msg == 0x0233) { DropFilesFromShell(m.WParam); return; }
            if (m.Msg == 0x02E0) // WM_DPICHANGED: the window is laid out by FitCanvas, not by the suggested rectangle
            {
                RequestLayoutRefresh();
                return;
            }
            if (m.Msg == 0x0312) { int id = m.WParam.ToInt32(); if(id==HK_FLASH){FlashPanel.Toggle();return;} if (id == HK_TOGGLE) { if (kbIndex >= 0) KbExit(); else KbEnter(); } else KbKey(id); return; }
            if (m.Msg == (int)DockReserve.Message) { DockReserve.HandleCallback((int)m.WParam); return; }
            if (dockReserved && m.Msg == (int)Win32.RegisterWindowMessage(Brand.Slug + "DockBar") && IsHandleCreated) { BeginInvoke(new Action(UpdateReservation)); }
            // SPI_SETWORKAREA is generated by our own appbar too. It changes
            // geometry, not motion or theme. Keep normal WinForms message handling.
            if (m.Msg == 0x001A && m.WParam != new IntPtr(0x002F) && !settingsQueued) {
                settingsQueued=true;
                BeginInvoke(new Action(OnSystemSettingChanged));
            }
            if (m.Msg == (int)TaskbarCreatedMsg && IsHandleCreated) { BeginInvoke(new Action(OnExplorerRestarted)); }
            base.WndProc(ref m);
        }

        static readonly uint TaskbarCreatedMsg = Win32.RegisterWindowMessage("TaskbarCreated");

        // Explorer restarted: appbar registrations and the taskbar's auto-hide died with it. Register the dock strip again
        // and hide the taskbar again; a second pass 2 s later covers an Explorer that is still settling.
        void OnExplorerRestarted()
        {
            DesktopCommand.ResetRestore();
            Program.Log("TaskbarCreated: Explorer restarted, refreshing desktop strips");
            DockReserve.Forget();TopBarReserve.Forget();dockReserved=false;
            ReassertAfterExplorer();
            var again = new Timer { Interval = 2000 };
            again.Tick += (s, e) => { again.Stop(); again.Dispose(); ReassertAfterExplorer(); };
            again.Start();
        }

        void ReassertAfterExplorer()
        {
            try
            {
                if(IsDisposed||!IsHandleCreated||Program.QuitRequested||GameMode.On)return;
                if (ShowDockOn) ReserveBottom();
                TopBar.ReserveNow();
                if (hideTaskbar) TaskbarControl.Reapply();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // Layered = per-pixel alpha (real glass); tool window = hidden from Alt+Tab; no-activate = never steals focus.
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        // @show-dock off must stay off even when Application.Run(dock) forces the main form visible.
        // Show Dock sets ShowDockOn=true first, so the explicit command still works.
        protected override void SetVisibleCore(bool value)
        {
            if (value && !ShowDockOn) { base.SetVisibleCore(false); return; }
            base.SetVisibleCore(value);
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int bytes);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // VineDock animates its own layered window. Do not also ask the
            // compositor to animate a show/hide around the first game-return frame.
            const int DWMWA_TRANSITIONS_FORCEDISABLED=3;
            int disabled=1;
            try { DwmSetWindowAttribute(Handle,DWMWA_TRANSITIONS_FORCEDISABLED,ref disabled,sizeof(int)); }
            catch(DllNotFoundException){} catch(EntryPointNotFoundException){}
            ListenForTransitions();
            IconWorker.Schedule(this);
            RegisterToggleKey();
            BindFlash();
            if (ShowDockOn) UpdateReservation();
            Redraw();
        }

        // ---------- drawing ----------

        // Draws the dock into an ARGB bitmap and hands it to Windows as a layered window.
    }

    // A flat dark menu, so the power popup matches the dock instead of showing up as a white
    // system block. Only the four visible pieces are overridden; the native metrics keep the
    // Windows hit targets and the keyboard behaviour (arrow keys, Enter, Esc) untouched.
    sealed class PowerMenuRenderer : ToolStripProfessionalRenderer
    {
        static readonly Color Back = Color.FromArgb(32, 38, 48);
        static readonly Color Hover = Color.FromArgb(58, 66, 80);
        static readonly Color Fore = Color.FromArgb(238, 242, 248);
        static readonly Color Dim = Color.FromArgb(120, 130, 142);
        static readonly Color Line = Color.FromArgb(48, 255, 255, 255);

        public PowerMenuRenderer() { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Back)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            using (SolidBrush b = new SolidBrush(Hover))
                e.Graphics.FillRectangle(b, new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2));
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Fore : Dim;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen p = new Pen(Line, 1f))
                e.Graphics.DrawLine(p, 10, y, e.Item.Width - 10, y);
        }
    }
}
