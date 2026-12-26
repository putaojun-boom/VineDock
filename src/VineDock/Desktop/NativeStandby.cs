using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    // Manual game mode runs in a fresh process. Exiting the old desktop releases its
    // input hooks, AppBars, device listeners and timers, including third-party controls.
    internal sealed class NativeStandby : NativeWindow, IDisposable
    {
        const string Enter = @"Local\VineDock.Native.Enter";
        const string Resume = @"Local\VineDock.Native.Resume";
        const string Settings = @"Local\VineDock.Native.Settings";
        const string Action = @"Local\VineDock.Native.Action";
        const string Ready = @"Local\VineDock.Native.Ready";
        const int Hotkey = 0x3451, WmHotkey = 0x0312, Finish = 0x8000 + 0x332;
        [DllImport("user32.dll", SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        bool registered, closing;
        int result;
        NotifyIcon tray;
        ContextMenuStrip menu;
        Icon logo;
        static string resumeSwitch = "";
        internal static bool Requested { get; private set; }

        internal static uint SystemMods(int mods)
        {
            return 0x4000u | // MOD_NOREPEAT
                ((mods & HotkeyHook.ModCtrl) != 0 ? 2u : 0u) |
                ((mods & HotkeyHook.ModAlt) != 0 ? 1u : 0u) |
                ((mods & HotkeyHook.ModShift) != 0 ? 4u : 0u) |
                ((mods & HotkeyHook.ModWin) != 0 ? 8u : 0u);
        }

        // Called only by the installed dock, never by a settings preview or test assembly.
        internal static void Attach(Form dock)
        {
            var enter = new EventWaitHandle(false, EventResetMode.AutoReset, Enter);
            var waiter = ThreadPool.RegisterWaitForSingleObject(enter, delegate {
                try { dock.BeginInvoke((Action)delegate {
                    if (Program.QuitRequested) return;
                    // An explicit manual entry during a timed focus session takes over:
                    // cancel the deadline first so it can never restore the desktop later.
                    if (GameMode.FocusActive) GameMode.PromoteFocusToManual();
                    else if (!GameMode.Manual) GameMode.SetManual(true);
                }); } catch (InvalidOperationException) { }
            }, null, Timeout.Infinite, false);
            Action transition = delegate {
                if (!GameMode.Manual || Requested || Program.QuitRequested) return;
                dock.BeginInvoke((Action)delegate {
                    if (!GameMode.Manual || Requested || Program.QuitRequested) return;
                    Requested = true;
                    // Use the existing orderly shutdown path, never disable login tasks.
                    if (!Signal(Brand.Slug+"QuitEvent"))
                    {
                        Requested = false;
                        GameMode.SetManual(false);
                        Program.Log("Unable to request native desktop handoff");
                    }
                });
            };
            GameMode.Changed += transition;
            dock.Disposed += delegate {
                GameMode.Changed -= transition;
                waiter.Unregister(null);
                enter.Dispose();
            };
        }

        static bool Signal(string name)
        {
            EventWaitHandle ev;
            if (!EventWaitHandle.TryOpenExisting(name, out ev)) return false;
            using (ev) return ev.Set();
        }
        static bool HasEvent(string name)
        {
            try { using (var ev = EventWaitHandle.OpenExisting(name)) return true; }
            catch { return false; }
        }
        static void Start(string arguments)
        {
            using (Process child = Process.Start(new ProcessStartInfo(Application.ExecutablePath, arguments)
            {
                WorkingDirectory = Application.StartupPath, UseShellExecute = false, CreateNoWindow = true
            })) { }
        }
        internal static void Handoff()
        {
            if (!Requested || !Program.QuitRequested) return;
            try
            {
                using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, Ready))
                {
                    ready.Reset();
                    using (var self = Process.GetCurrentProcess()) Start("--standby-after " + self.Id);
                    // The child acknowledges as soon as it accepts the handoff. The old
                    // desktop process is still exiting, so this is an acceptance receipt;
                    // the child reports a second receipt once its tray/hotkey host is live.
                    if (ready.WaitOne(5000))
                    {
                        Program.Log("STANDBY handoff accepted by new process");
                    }
                    else
                    {
                        Program.Log("STANDBY handoff was not acknowledged; restoring full desktop");
                        Start("--detached --wait --standby-recovered");
                    }
                }
            }
            catch (Exception ex)
            {
                Program.Log(ex); // Explorer is already restored; keep a normal desktop path alive.
                try { Start("--detached --wait --standby-recovered"); } catch { }
            }
        }

        static string RequestPath { get { return Path.Combine(AppPaths.DataDir, "standby-request.txt"); } }
        static bool WriteRequest(string[] args)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                string payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\n", args)));
                File.WriteAllText(RequestPath, payload, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex) { Program.Log("standby request write: " + ex.Message); return false; }
        }
        static string[] TakeRequest()
        {
            try
            {
                if (!File.Exists(RequestPath)) return null;
                string payload = File.ReadAllText(RequestPath, Encoding.UTF8).Trim();
                File.Delete(RequestPath);
                if (payload.Length == 0) return null;
                string text = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
                return text.Length == 0 ? null : text.Split('\n');
            }
            catch (Exception ex) { Program.Log("standby request read: " + ex.Message); return null; }
        }

        internal static bool Dispatch(string[] args)
        {
            if (args.Length == 0) return false;
            string cmd = args[0].ToLowerInvariant();
            if (cmd == "--resume") { Signal(Resume); return true; }
            if (cmd == "--settings") { if (Signal(Settings)) return true; return false; }
            if (cmd == "--mirror")
            {
                // While native standby is active, never silently start the full desktop:
                // hand the action to the idle host so the user can confirm or cancel.
                if (HasEvent(Action)) { if (WriteRequest(args)) Signal(Action); return true; }
                return false;
            }
            if (cmd == "--enter-game")
            {
                if (Signal(Enter)) return true;
            }
            else if (cmd == "--standby-after")
            {
                int pid;
                if (args.Length != 2 || !int.TryParse(args[1], out pid) || pid <= 0) return true;
                try { using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, Ready)) ready.Set(); }
                catch { }
                try {
                    using (Process previous = Process.GetProcessById(pid))
                        if (!previous.WaitForExit(10000)) return true;
                } catch (ArgumentException) { } // Already gone.
            }
            else return false;
            if (cmd == "--standby-after") { resumeSwitch = ""; }

            bool created;
            int action;
            using (var guard = new Mutex(true, Brand.Slug+"SingleInstance", out created))
            {
                if (!created) return true;
                using (var self = Process.GetCurrentProcess())
                    try { self.PriorityClass = ProcessPriorityClass.Idle; } catch { }
                try
                {
                    using (var host = new NativeStandby()) action = host.Run();
                }
                catch (Exception ex)
                {
                    Program.Log("STANDBY host failed: " + ex);
                    try { Start("--detached --wait --standby-recovered"); } catch { }
                    return true;
                }
            }
            if (action == 1 || action == 2 || action == 3)
            {
                string launch = "--detached --wait";
                if (!string.IsNullOrEmpty(resumeSwitch)) launch += " " + resumeSwitch;
                Start(launch);
            }
            resumeSwitch = "";
            return true;
        }

        void AskThenResume(int kind)
        {
            string[] request = kind == 3 ? TakeRequest() : null;
            if (kind == 3 && (request == null || request.Length < 1 || !request[0].Equals("--mirror", StringComparison.OrdinalIgnoreCase)))
            {
                TopMostBox.Show("待处理的请求已失效，已保持原生桌面。", "VineDock 原生模式", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string text = kind == 2
                ? "VineDock 当前处于原生待机（游戏/原生桌面）。\r\n\r\n打开设置需要临时恢复完整桌面、灵动岛与后台服务。\r\n选择“否”将保持原生桌面，不改变任务栏或桌面。"
                : "收到投屏请求。\r\n\r\n投屏需要恢复完整桌面并打开镜像面板。\r\n选择“否”将取消本次请求并保持原生桌面。";
            if (TopMostBox.Show(text, "VineDock 原生模式", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                resumeSwitch = "";
                return;
            }
            if (kind == 2) resumeSwitch = "--show-after-resume";
            else resumeSwitch = "--show-mirror";
            End(kind == 2 ? 2 : 3);
        }

        int Run()
        {
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
            string chord = SetCfg.Get("hotkey-gamemode") ?? HotkeyHook.DefaultGameMode;
            int mods, key;
            if (!HotkeyHook.TryParse(chord, out mods, out key))
            {
                chord = HotkeyHook.DefaultGameMode;
                HotkeyHook.TryParse(chord, out mods, out key);
            }
            if (mods != 0 && key != 0)
                registered = RegisterHotKey(Handle, Hotkey, SystemMods(mods), (uint)key);

            menu = new ContextMenuStrip();
            menu.Items.Add("恢复 VineDock", null, delegate { End(1); });
            menu.Items.Add("完全退出 VineDock", null, delegate {
                if (TopMostBox.Show("完全退出后将移除托盘与恢复快捷键，任务栏保持原生状态。\r\n双击 VineDock 图标可随时重新打开，配置与自启动设置保留。\r\n\r\n确定完全退出？", "VineDock 原生模式", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes) End(0);
            });
            logo = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            string text = registered ? "原生桌面 · " + chord + " 恢复 VineDock" : "恢复快捷键不可用 · 双击恢复 VineDock";
            tray = new NotifyIcon { Icon = logo ?? SystemIcons.Application, ContextMenuStrip = menu,
                Text = text.Length > 63 ? text.Substring(0,63) : text };
            tray.DoubleClick += delegate { End(1); };
            tray.Visible = true;
            // 1.0.17 A08: first time entering native standby, explain once how to get back or quit.
            // The tray tooltip and context menu already carry the same information, so this is a hint, not a gate.
            try
            {
                if (SetCfg.Get("standby-hint-shown") != "1")
                {
                    tray.ShowBalloonTip(6000, "VineDock 已进入原生待机",
                        registered ? "双击托盘图标或按 " + chord + " 恢复 VineDock；右键托盘可完全退出。"
                                   : "恢复快捷键不可用：双击托盘图标即可恢复 VineDock；右键托盘可完全退出。",
                        ToolTipIcon.Info);
                    SetCfg.Set("standby-hint-shown", "1", false);
                }
            }
            catch { }
            using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, Brand.Slug+"QuitEvent"))
            using (var resume = new EventWaitHandle(false, EventResetMode.AutoReset, Resume))
            using (var settings = new EventWaitHandle(false, EventResetMode.AutoReset, Settings))
            using (var action = new EventWaitHandle(false, EventResetMode.AutoReset, Action))
            using (var stop = new ManualResetEvent(false))
            using (var mode = new EventWaitHandle(true, EventResetMode.ManualReset, GameMode.Channel))
            using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, Ready))
            {
                mode.Set();
                IntPtr hwnd = Handle;
                var waits = new WaitHandle[]{quit,resume,settings,action,stop};
                var listener = new Thread(delegate() {
                    while (!stop.WaitOne(0))
                    {
                        int request = WaitHandle.WaitAny(waits);
                        if (request == 4) break;
                        Win32.PostMessage(hwnd, Finish, new IntPtr(request), IntPtr.Zero);
                    }
                }) { IsBackground = true, Name = "Native standby commands" };
                listener.Start();
                ready.Set();
                Program.Log("Native standby ready. System hotkey=" + registered);
                Application.Run();
                stop.Set();
                listener.Join(1000);
                mode.Reset();
            }
            return result;
        }
        void End(int action)
        {
            if (closing) return;
            closing = true;
            result = action;
            Application.ExitThread();
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey && m.WParam.ToInt32() == Hotkey) { End(1); return; }
            if (m.Msg == Finish)
            {
                int request = m.WParam.ToInt32();
                if (request == 0) { End(0); return; }
                if (request == 1) { End(1); return; }
                if (request == 2 || request == 3) { AskThenResume(request); return; }
                return;
            }
            base.WndProc(ref m);
        }
        public void Dispose()
        {
            if (registered) UnregisterHotKey(Handle, Hotkey);
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            if (menu != null) menu.Dispose();
            if (logo != null) logo.Dispose();
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
