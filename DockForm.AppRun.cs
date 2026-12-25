// DockForm — AppRun part.
// Split out of VineDockMain.cs. Same class, same members, no logic changes.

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
    sealed partial class DockForm : Form
    {
        // One row of the "All background apps" panel.
        internal sealed class AppRun
        {
            public string Name;
            public string Target;
            public Bitmap Icon;
            public bool Resident;
            public ExitTicket Remaining;
            public bool MultipleOwners;
            public string ReadOnlyReason;
            public int Minimized;
            public AppUsage Usage;
            public readonly Dictionary<IntPtr,uint> Owners=new Dictionary<IntPtr,uint>();
            // Observation only. These handles never enter the activation or exit paths.
            public readonly Dictionary<IntPtr,uint> ResidentSamples=new Dictionary<IntPtr,uint>();
            public readonly List<IntPtr> Handles = new List<IntPtr>();
        }

        // Use the actual HWND owner. A shortcut, a stale notification record, or a
        // process with the same basename is not proof of a user-controllable app.
        static string PanelOwner(IntPtr h){
            if(WinUtil.Collapsed(h))return null;
            if(!NativeMethods.IsWindowVisible(h) || (!NativeMethods.IsIconic(h) && !IsUsableAppWindow(h)))return null;
            int ex=NativeMethods.GetWindowLong(h,-20),hidden;
            if((ex & 0x08000000)!=0 || ((ex&0x40000)==0 && ((ex&0x80)!=0 || NativeMethods.GetWindow(h,4)!=IntPtr.Zero)))return null;
            if(NativeMethods.DwmGetWindowAttribute(h,14,out hidden,4)==0 && hidden!=0)return null;
            uint pid;NativeMethods.GetWindowThreadProcessId(h,out pid);
            if(pid==0)return null;
            string path=Proc.Path(pid);
            if(string.IsNullOrEmpty(path) || string.Equals(path,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return null;
            string stem=Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if(ProtectedClose(stem)||IsSystemPickerSurface(path)||stem.StartsWith("vinedock")||stem=="vineisland"||
                stem=="vinemirror" || (stem!="msedge" && stem!="wxwork" && IsRuntimeExe(path)))return null;
            return path;
        }
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        static readonly Dictionary<string,string> KnownDesktopApps=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            {"weixin","微信"},{"wechat","微信"},{"wxwork","企业微信"},{"qq","QQ"},{"clash-verge","Clash Verge"},
            {"wegame","WeGame"},{"kazumi","Kazumi"},{"gameviewer","网易 UU 远程"},{"douyin","抖音"},
            {"arke","Arke"},{"chatgpt","ChatGPT"},{"codex","Codex"},{"telegram","Telegram"},{"discord","Discord"},
            {"steam","Steam"},{"cloudmusic","网易云音乐"},{"qqmusic","QQ 音乐"}
        };
        static string ForegroundPath(){
            uint pid;
            NativeMethods.GetWindowThreadProcessId(Win32.GetForegroundWindow(),out pid);
            return pid==0?null:Proc.Path(pid);
        }
        // Hidden windows are weak evidence. Only recognize known desktop clients
        // with a main-sized top-level window. Never keep their HWNDs as actions.
        internal static bool AmbiguousOwners(AppRun row){
            // Count every candidate, including windows whose process refused inspection.
            return row.ResidentSamples.Values.Distinct().Skip(1).Any();
        }
        static string ResidentPath(IntPtr h,uint pid){
            if(NativeMethods.GetWindow(h,4)!=IntPtr.Zero || (NativeMethods.GetWindowLong(h,-20)&0x08000080)!=0)return null;
            Win32.RECT r;
            if(!NativeMethods.GetWindowRect(h,out r)||r.Right-r.Left<320||r.Bottom-r.Top<220)return null;
            string path=Proc.Path(pid);
            return !string.IsNullOrEmpty(path)&&KnownDesktopApps.ContainsKey(Path.GetFileNameWithoutExtension(path))?path:null;
        }
        internal static List<AppRun> RunningAppsSnapshot(){
            var byPath=new Dictionary<string,AppRun>(StringComparer.OrdinalIgnoreCase);
            string foreground=ForegroundPath();
            NativeMethods.EnumWindows(delegate(IntPtr h,IntPtr unused){
                try{
                    bool visible=NativeMethods.IsWindowVisible(h);
                    uint pid;NativeMethods.GetWindowThreadProcessId(h,out pid);
                    if(pid==0)return true;
                    string path=visible?PanelOwner(h):ResidentPath(h,pid);
                    if(path==null || string.Equals(path,foreground,StringComparison.OrdinalIgnoreCase))return true;
                    AppRun row;
                    if(!byPath.TryGetValue(path,out row)){
                        string stem=Path.GetFileNameWithoutExtension(path),name;
                        if(!KnownDesktopApps.TryGetValue(stem,out name))name=TopBar.DisplayAppName(path,stem);
                        row=new AppRun{Name=name,Target=path,Resident=true};
                        byPath.Add(path,row);
                    }
                    if(!visible && row.Resident)row.ResidentSamples[h]=pid;
                    if(!visible && row.Resident && !row.MultipleOwners){
                        if(row.Remaining!=null && row.Remaining.Id!=pid){row.MultipleOwners=true;row.Remaining=null;}
                        else if(row.Remaining==null)row.Remaining=Identify(row,pid,h);
                    }
                    if(visible && IsWindowEnabled(h)){
                        row.Resident=false;
                        row.Handles.Add(h);
                        row.Owners[h]=pid;
                        if(NativeMethods.IsIconic(h))row.Minimized++;
                    }
                }catch(ArgumentException){ /* window disappeared */ }
                return true;
            },IntPtr.Zero);
            var result=byPath.Values.OrderBy(a=>a.Resident).ThenBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach(var row in result){
                if(row.Resident){
                    row.MultipleOwners|=AmbiguousOwners(row);
                    row.ReadOnlyReason=row.MultipleOwners?"有多个进程，无法确定应结束哪一个":
                        row.ResidentSamples.Count==0?"窗口暂不可用，请检查保存提示或对话框":StopBlock(row.Remaining,true);
                }
                if(!row.Resident || row.ReadOnlyReason!=null)row.Remaining=null;
                row.Icon=AppIcon(row.Target);
            }
            return result;
        }

        // Processes that live beside an app instead of being one: crash reporters, GPU/overlay helpers, updater
        // shims, browser sub-hosts and the shell's own plumbing. They own a window like any app does, so they
        // would otherwise pad the panel with rows nobody can act on.
        static readonly string[] RuntimeExes = new string[]
        {
            "crashpad_handler", "crashreporter", "bugreport", "werfault",
            "nvcontainer", "nvsphelper64", "nvtelemetry", "nvidia web helper",
            "msedgewebview2", "msedge", "chrome_proxy", "promecefpluginhost", "browser",
            "wpscloudsvr", "wpscenter", "wechatAppEx", "wxwork",
            "uu_ball", "wegame_env", "tcls_core", "qqliveservice", "qyKernel",
            "armourysocketserver", "armourycrate.usersessionhelper", "asusSurvey", "asusOSD",
            "mspcmanager", "mspcmanagercore", "pallas", "rail", "acpowernotification",
            "sogoucloud", "sogousmartassistant", "wetype_update", "wetype_server", "wetype_renderer", "mgdsksystem", "tabtip",
            "phoneexperiencehost", "shellexperiencehost", "textinputhost", "searchhost",
            "sgtool", "microsoftstartfeedprovider", "nvidia overlay", "aha_doctor", "qqlivelservice", "qqlivelccservice",
            "asus_framework", "asussmartdisplaycontrol", "ashotplugctrl", "asmonitorcontrol",
            // Desktop pets and wallpaper toys draw on the desktop instead of owning a window; they are scenery,
            // not something the panel can open or close.
            "kurocat",
            // The shell itself: always running, never something the user opened.
            "explorer"
        };

        static bool IsRuntimeExe(string path)
        {
            // Shortcut labels and exe names differ only by spacing and case ("ASUS Smart Display Control" vs
            // ASUSSmartDisplayControl), so both sides are compared with spaces stripped.
            string file = Path.GetFileNameWithoutExtension(path ?? "");
            if (file.Length == 0) return false;
            file = file.Replace(" ", "");
            // Naming conventions carry most of the signal: a service, helper, host, agent or updater never
            // stands in for an app the user can act on.
            foreach (string tail in new string[] { "Service", "Helper", "Host", "Agent", "Daemon", "Updater", "Update" })
                if (file.EndsWith(tail, StringComparison.OrdinalIgnoreCase)) return true;
            if (file.IndexOf("_helper", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            foreach (string bad in RuntimeExes)
                if (string.Equals(file, bad.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static bool ContainsCjk(string text)
        {
            foreach (char c in text) if (c >= '\u4E00' && c <= '\u9FFF') return true;
            return false;
        }

        // Shortcut names are the names Windows itself shows: douyin.exe is "抖音" on the Start menu and on the
        // desktop, while its own version resource only says "douyin". Cached, because each lookup walks the
        // Start menu.
        static readonly Dictionary<string, string> ShortcutNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static string ShortcutName(string path)
        {
            string cached;
            if (ShortcutNames.TryGetValue(path, out cached)) return cached;
            string found = null;
            object sh = null;
            try { sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); } catch { }
            if (sh != null)
            {
                string[] roots = new string[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                    Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
                };
                foreach (string root in roots)
                {
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    List<string> lnks = new List<string>();
                    try
                    {
                        lnks.AddRange(Directory.GetFiles(root, "*.lnk", SearchOption.TopDirectoryOnly));
                        foreach (string sub in Directory.GetDirectories(root))
                        {
                            try { lnks.AddRange(Directory.GetFiles(sub, "*.lnk", SearchOption.TopDirectoryOnly)); } catch { }
                        }
                    }
                    catch { }
                    foreach (string lnk in lnks)
                        try
                        {
                            dynamic sc = sh.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                            string target = sc.TargetPath;
                            if (!string.IsNullOrEmpty(target) && string.Equals(target, path, StringComparison.OrdinalIgnoreCase))
                            {
                                found = Path.GetFileNameWithoutExtension(lnk);
                                break;
                            }
                        }
                        catch { }
                    if (found != null) break;
                }
            }
            ShortcutNames[path] = found;
            return found;
        }

        // "uu", "douyin", "wps" are file names, not program names. A lower-case technical name is replaced by
        // the product description the exe carries ("UU加速器"), or failing that the shortcut name Windows
        // shows ("抖音"); names that already read like a brand (KuroCat, Clash Verge) are left alone.
        static string FriendlyName(string path, string current)
        {
            if (string.IsNullOrWhiteSpace(current)) return current;
            foreach (char c in current)
                if (c > 127 || (c >= 'A' && c <= 'Z')) return current;
            try
            {
                string desc = FileVersionInfo.GetVersionInfo(path).FileDescription;
                if (!string.IsNullOrWhiteSpace(desc) && desc.Length >= 2 &&
                    !string.Equals(desc, current, StringComparison.OrdinalIgnoreCase) &&
                    desc.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) < 0 &&
                    desc.IndexOf("Windows", StringComparison.OrdinalIgnoreCase) < 0) return desc;
            }
            catch { }
            string lnk = ShortcutName(path);
            if (!string.IsNullOrEmpty(lnk) && !string.Equals(lnk, current, StringComparison.OrdinalIgnoreCase)) return lnk;
            return current;
        }

        // Window titles that describe a helper surface rather than the app (MFC socket pumps, GDI+ hooks,
        // GUID-named overlay windows). The row then falls back to the exe name.
        static bool IsPlaceholderTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return true;
            string[] shapes = new string[]
            {
                "GDI+ Window", "CAsyncSocketEx Helper Window", "BroadcastEventWindow", "BroadcastListenerWindow",
                "Hidden Window", "RECORDER_NOTIFY_WND", "WISPTIS", "DesktopWindowXamlSource", "MSCTFIME UI",
                "Default IME", "_TCLS_", "SystemResourceNotifyWindow", "KAccountWnd", "ATKOSD2",
                "Hotkey User Hidden Wnd", "ClassName"
            };
            foreach (string shape in shapes)
                if (title.IndexOf(shape, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (title.Length > 2 && title[0] == '{' && title[title.Length - 1] == '}') return true;
            if (title.StartsWith("C:\\", StringComparison.OrdinalIgnoreCase) && title.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return true;
            if (title.StartsWith("RAIL-", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static bool StillOwned(AppRun a,IntPtr h){
            if(a==null || a.Resident || string.IsNullOrEmpty(a.Target) || !IsWindowEnabled(h))return false;
            uint expected,actual;
            NativeMethods.GetWindowThreadProcessId(h,out actual);
            return actual!=0 && a.Owners.TryGetValue(h,out expected) && expected==actual &&
                string.Equals(PanelOwner(h),a.Target,StringComparison.OrdinalIgnoreCase);
        }
        internal static bool CanEndApp(AppRun a){
            return a!=null && !a.Resident && !BackgroundLocks.Contains("app#"+a.Target) &&
                !string.Equals(ForegroundPath(),a.Target,StringComparison.OrdinalIgnoreCase) && a.Handles.Exists(h=>StillOwned(a,h));
        }
        internal static bool ActivateApp(AppRun a){
            foreach(IntPtr h in a.Handles)if(StillOwned(a,h)){
                if(NativeMethods.IsIconic(h))NativeMethods.ShowWindowAsync(h,9);
                WinUtil.Focus(h);return true;
            }
            return false;
        }
        internal static int CloseApp(AppRun a){
            return RequestExit(a).Count;
        }

        static bool ProtectedClose(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            string n = name.ToLowerInvariant();
            return n == "explorer" || n == "dwm" || n == "winlogon" || n == "csrss"
                || n == "vineDock".ToLowerInvariant() || n == "VineDock"
                || n == "shellexperiencehost" || n == "startmenuexperiencehost"
                || n == "searchhost" || n == "textinputhost";
        }

        // OpenWith / PickerHost are system dialogs, not apps. Windows puts them in the taskbar while
        // the user picks a program, but the dock should not grow a permanent "选取应用" tile that
        // looks like an app the user has to close.
        static bool IsSystemPickerSurface(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return false;
            string n = Path.GetFileName(exe);
            return string.Equals(n, "OpenWith.exe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "PickerHost.exe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
        }

        static readonly Dictionary<uint, string> PathCache = new Dictionary<uint, string>();
        static readonly Dictionary<IntPtr, uint> FramePid = new Dictionary<IntPtr, uint>(); // UWP frame window -> real app pid

        [StructLayout(LayoutKind.Sequential)]
        struct WINPLACE { public int length, flags, showCmd; public Point min, max; public Win32.RECT normal; }
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref WINPLACE p);

        static bool PlacementRect(IntPtr h, out Win32.RECT r)
        {
            r = new Win32.RECT();
            try
            {
                var wp = new WINPLACE { length = Marshal.SizeOf(typeof(WINPLACE)) };
                if (!GetWindowPlacement(h, ref wp)) return false;
                r = wp.normal;
                return true;
            }
            catch { return false; }
        }

        // A real app window is at least this large when restored. Tauri/Electron warm-up windows are 1x1 or a 158x26
        // minimized bar; restoring one produces an empty white/black frame. Minimized windows are measured by their
        // restored bounds, because GetWindowRect reports only the 160x28 icon slot.
        internal static bool HasUsableWindowSize(IntPtr h)
        {
            Win32.RECT r;
            if (NativeMethods.IsIconic(h))
            {
                if (!PlacementRect(h, out r)) return true;
                int nw = r.Right - r.Left, nh = r.Bottom - r.Top;
                if (nw <= 0 || nh <= 0) return true; // unknown minimum size: keep it rather than hide a real app
                return nw >= 200 && nh >= 120;
            }
            if (!NativeMethods.GetWindowRect(h, out r)) return false;
            return (r.Right - r.Left >= 200 && r.Bottom - r.Top >= 120) ||
                (WinUtil.Tiny(r) && WinUtil.Collapsed(h));
        }

        internal static bool IsUsableAppWindow(IntPtr h)
        {
            return NativeMethods.IsWindow(h) && HasUsableWindowSize(h) && !IsTransientDialogWindow(h);
        }

        [StructLayout(LayoutKind.Sequential)] struct AppPoint { public int X, Y; }
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(AppPoint p);

        // An app counts as open when one of its windows is on screen: minimised, or visible with some part not
        // covered by another window. Douyin keeps a full-size "visible" window parked behind whatever is in
        // front of it while it runs from the tray -- that is not something the user opened. Our own panels are
        // ignored as cover, since this runs while one of them is up.
        internal static bool IsAppOnScreen(IntPtr h)
        {
            if (!NativeMethods.IsWindow(h)) return false;
            if (NativeMethods.IsIconic(h) || WinUtil.Collapsed(h)) return true;
            if (!NativeMethods.IsWindowVisible(h) || !IsUsableAppWindow(h)) return false;

            Win32.RECT r;
            if (!NativeMethods.GetWindowRect(h, out r)) return true;
            int w = r.Right - r.Left, ht = r.Bottom - r.Top;
            int[] xs = new int[] { (r.Left + r.Right) / 2, r.Left + w / 4, r.Right - w / 4 };
            int[] ys = new int[] { (r.Top + r.Bottom) / 2, r.Top + ht / 4, r.Bottom - ht / 4 };
            IntPtr root = GetAncestor(h, 2 /*GA_ROOT*/);
            uint self = (uint)Process.GetCurrentProcess().Id;
            bool coveredByOurself = false, free = false;
            for (int i = 0; i < xs.Length; i++)
            {
                IntPtr top = GetAncestor(WindowFromPoint(new AppPoint { X = xs[i], Y = ys[i] }), 2);
                if (top == root) { free = true; break; }
                // A click-through desktop widget (KuroCat's cat) or a window painted straight onto the desktop
                // exposes the shell underneath; the desktop covering it means it is still in view.
                if (IsDesktopWindow(top)) { free = true; break; }
                uint pid;
                NativeMethods.GetWindowThreadProcessId(top, out pid);
                if (pid == self) coveredByOurself = true;
            }
            if (free) return true;
            return coveredByOurself;
        }

        static bool IsDesktopWindow(IntPtr h)
        {
            if (h == IntPtr.Zero) return true;
            var cls = new StringBuilder(128);
            NativeMethods.GetClassName(h, cls, cls.Capacity);
            string c = cls.ToString();
            return c == "Progman" || c == "WorkerW" || c == "SHELLDLL_DefView" || c == "SysListView32" ||
                   c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" || c == "DesktopWindowXamlSource";
        }

        // A browser can keep a single minimized "share link" / "send link" dialog alive after its real window is gone
        // (Quark does this). Restoring that zombie gives a titled but completely blank window that still accepts clicks.
        // Such a dialog must never stand in for the app's main window; the dock then relaunches the app instead.
        internal static bool IsTransientDialogWindow(IntPtr h)
        {
            if (!NativeMethods.IsWindow(h)) return false;
            var cls = new StringBuilder(128);
            NativeMethods.GetClassName(h, cls, cls.Capacity);
            string c = cls.ToString();
            if (!(c.StartsWith("Chrome_WidgetWin", StringComparison.Ordinal)
                || c.StartsWith("Chromium", StringComparison.Ordinal)
                || c == "Tauri Window")) return false;
            string t = WinUtil.TitleOf(h).Trim();
            if (t.Length == 0) return false;
            string[] exact = { "分享链接", "分享文件", "分享到", "发送链接", "复制链接", "分享", "Share Link", "Share", "Send Link", "Copy Link" };
            foreach (string d in exact)
                if (string.Equals(t, d, StringComparison.OrdinalIgnoreCase)) return true;
            return t.IndexOf("分享链接", StringComparison.Ordinal) >= 0
                || t.IndexOf("Share Link", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Returns visible, titled app windows grouped by their exe path. When pinnedTargets is supplied, an app that
        // has closed its window but still keeps a hidden main window (WeChat/UU-style tray apps) is kept as a background
        // entry instead of disappearing from the dock. fallbackExes are exes seen with a real window recently: if their
        // process is still alive after the window is gone, they stay on the dock too (no handles, no duplicate launch).
        internal static Dictionary<string, List<IntPtr>> EnumerateRunningWindows(IEnumerable<string> pinnedTargets = null,
            IEnumerable<string> fallbackExes = null)
        {
            var result = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
            var pathByPid = PathCache; // persists across refreshes; MainModule lookups are the expensive part
            uint self;
            using (Process me = Process.GetCurrentProcess()) self = (uint)me.Id;
            var className = new StringBuilder(256);

            NativeMethods.EnumWindows((hWnd, lParam) =>
            {
                if (!NativeMethods.IsWindowVisible(hWnd)) return true;

                int ex = NativeMethods.GetWindowLong(hWnd, GWL_EXSTYLE);
                int sty = NativeMethods.GetWindowLong(hWnd, -16); // GWL_STYLE
                bool appWin = (ex & WS_EX_APPWINDOW) != 0, captioned = (sty & 0xC00000) == 0xC00000;
                // Some apps (UU, Delphi/custom frames) drop WS_CAPTION while minimized, and their title is not readable
                // through UIPI, so both the "captioned" and title tests miss the real main window. A resizable window with
                // a system menu is still a taskbar candidate, not a tooltip/popup.
                bool resizable = (sty & 0x00040000) != 0 && (sty & 0x00080000) != 0;
                if ((ex & WS_EX_TOOLWINDOW) != 0 && !appWin) return true;
                // Untitled windows still count when they look like a real app window (captioned or asking for a taskbar button).
                if (NativeMethods.GetWindowTextLength(hWnd) == 0 && (!(appWin || captioned || resizable) || (ex & 0x08000000) != 0)) return true; // WS_EX_NOACTIVATE

                int cloaked;
                if (NativeMethods.DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) return true;

                className.Clear();
                NativeMethods.GetClassName(hWnd, className, className.Capacity);
                string cls = className.ToString();
                if (cls == "ApplicationFrameWindow" && NativeMethods.GetWindowTextLength(hWnd) == 0) return true; // blank UWP shell frames
                // Windows 11's own shell surfaces (the Widgets panel, search, the input flyout) are not
                // apps: the Widgets process stays alive in the background, so listing it put a grid icon
                // in the dock with a dot under it that never went away.
                if (Fullscreen.IsShellSurface(hWnd)) return true;
                if (cls == "Chrome_WidgetWin_0" && NativeMethods.GetWindowTextLength(hWnd) == 0) return true; // Electron/CEF warm-up skeletons (e.g. Douyin)
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return true;
                // WeChat 4.x keeps a visible, completely blank "WxTrayIconMessageWindow" alive for tray
                // notifications. The real "微信" window can be hidden behind it; treating the tray helper as
                // the app window makes a dock click raise an empty white page. Ignore the helper and let the
                // hidden-main-window pass below find the real chat window.
                if (cls.IndexOf("WxTrayIconMessageWindow", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (!HasUsableWindowSize(hWnd)) return true;

                uint pid;
                NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                if ((cls.StartsWith("Chrome_WidgetWin", StringComparison.Ordinal) || cls.StartsWith("Chromium", StringComparison.Ordinal)
                    || cls == "Tauri Window") && IsHelperProcess(pid)) return true;
                if (IsTransientDialogWindow(hWnd)) return true;
                // The fixed settings button restores the settings window even when minimized.
                if(pid==self)return true;

                // Owned windows (dialogs, pop-ups) are not taskbar buttons unless they ask for one, like the native taskbar.
                // Exception: a captioned window whose owner is hidden is the app's real main window (Delphi / Java / Qt style apps).
                if (!appWin)
                {
                    IntPtr owner = NativeMethods.GetWindow(hWnd, 4); // GW_OWNER
                    if (owner != IntPtr.Zero && (NativeMethods.IsWindowVisible(owner) || !captioned)) return true;
                }

                string exe;
                if (cls == "ApplicationFrameWindow")
                {
                    // A UWP / Settings window is hosted by ApplicationFrameHost.exe; the real app owns a CoreWindow child.
                    uint childPid = 0, hostPid = pid;
                    NativeMethods.EnumChildWindows(hWnd, (c, lp) =>
                    {
                        uint cp; NativeMethods.GetWindowThreadProcessId(c, out cp);
                        if (cp != 0 && cp != hostPid) { childPid = cp; return false; }
                        return true;
                    }, IntPtr.Zero);
                    // A minimized / suspended UWP window drops its CoreWindow child: reuse the pid seen while it was open,
                    // otherwise the window groups under ApplicationFrameHost and the dock shows the fallback logo.
                    lock (FramePid)
                    {
                        if (childPid != 0) FramePid[hWnd] = childPid;
                        else if (FramePid.TryGetValue(hWnd, out childPid)) { }
                    }
                    if (childPid != 0) pid = childPid;
                }
                if (!pathByPid.TryGetValue(pid, out exe) || exe == null)
                {
                    exe = Proc.Path(pid);
                    if (exe != null) pathByPid[pid] = exe; // a failed lookup (elevated / protected process) is retried next refresh
                }
                if (exe == null) exe = "elevated:" + cls; // access denied: still list the window, grouped by class
                if (IsSystemPickerSurface(exe)) return true;
                // A pending UAC prompt waits as this minimized window until its taskbar button is clicked. The dock hides the
                // taskbar, so it must surface (and show) it itself, or the prompt stays invisible.
                if (cls.StartsWith("$$$Secure UAP Dummy Window", StringComparison.Ordinal)) exe = UacTarget;

                // A Brave / Edge / Chrome web app is its own app: group its windows under its AppsFolder id, not under
                // the browser's exe, so it neither merges into the browser nor into other web apps.
                if (cls == "Chrome_WidgetWin_1")
                {
                    string aumid = Pwa.AumidOfWindow(hWnd);
                    if (Pwa.IsWebAppId(aumid)) exe = Pwa.TargetFor(aumid);
                }

                // Safari (Aero Browser): a web app ("--app=URL" process) is its own app, not part of the browser's windows.
                if (exe.EndsWith("AeroBrowser.exe", StringComparison.OrdinalIgnoreCase))
                {
                    string cmd = CmdLineOf(pid);
                    int ai = cmd.IndexOf("--app=", StringComparison.OrdinalIgnoreCase);
                    if (ai >= 0)
                    {
                        string url = cmd.Substring(ai + 6).TrimStart('"');
                        int e1 = url.IndexOfAny(new[] { '"', ' ' }); if (e1 >= 0) url = url.Substring(0, e1);
                        int sc = url.IndexOf("://", StringComparison.Ordinal); if (sc >= 0) url = url.Substring(sc + 3);
                        int sl = url.IndexOf('/'); if (sl >= 0) url = url.Substring(0, sl);
                        if (url.Length > 0) exe = Pwa.TargetFor("Safari._app_" + url);
                    }
                }

                List<IntPtr> handles;
                if (!result.TryGetValue(exe, out handles))
                {
                    handles = new List<IntPtr>();
                    result[exe] = handles;
                }
                handles.Add(hWnd);
                return true;
            }, IntPtr.Zero);

            // A tray app that closed its main window is still alive. Hidden main windows are not taskbar buttons, but
            // keeping one for each pinned app lets the icon (and its dot) stay put and lets a click reveal the app again.
            if (pinnedTargets != null)
            {
                foreach (var kv in EnumerateHiddenMainWindows(pinnedTargets))
                    if (!result.ContainsKey(kv.Key)) result[kv.Key] = new List<IntPtr> { kv.Value };

                // Some apps destroy their window on X instead of hiding it. We do not want to launch a second copy when
                // the icon is clicked, and the dot should not flicker off just because the window handle is gone. Keep
                // an entry for any pinned app whose process is still alive after it was seen with a real window.
                if (fallbackExes != null)
                {
                    var fallback = fallbackExes.ToArray();
                    foreach (string exe in PinnedExes(pinnedTargets))
                    {
                        if (result.ContainsKey(exe) || !fallback.Any(f => SameExecutableFamily(f, exe))) continue;
                        if (IsProcessRunning(exe)) result[exe] = new List<IntPtr>();
                    }
                }
            }
            return result;
        }

        internal static bool IsProcessRunning(string exe)
        {
            if (string.IsNullOrEmpty(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
            string name = Path.GetFileNameWithoutExtension(exe);
            string alt = name.EndsWith("_launcher", StringComparison.OrdinalIgnoreCase)
                ? name.Substring(0, name.Length - "_launcher".Length) : name;
            var running = Proc.ByNameSet(new[] { name, alt });
            foreach (string n in running.Keys)
            {
                if (string.IsNullOrEmpty(n)) continue;
                try
                {
                    foreach (uint pid in running[n])
                    {
                        // Douyin's --service_warm_up process owns a visible but title-less/skeleton window. It is not a
                        // usable UI; hiding it keeps the dock dot honest and lets the icon launch the app.
                        if (n.Equals("douyin", StringComparison.OrdinalIgnoreCase))
                        {
                            string cmd = CmdLineNow(pid);
                            if (cmd.IndexOf("--service_warm_up", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        }
                        string path = Proc.Path(pid);
                        if (path != null && (string.Equals(NormPath(path), NormPath(exe), StringComparison.OrdinalIgnoreCase)
                            || SameExecutableFamily(path, exe))) return true;
                    }
                }
                catch { }
            }
            return false;
        }

        static List<string> PinnedExes(IEnumerable<string> pinnedTargets)
        {
            var allowed = new List<string>();
            foreach (string target in pinnedTargets)
            {
                if (string.IsNullOrEmpty(target)) continue;
                string exe = target;
                if (target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) exe = ResolveLnk(target);
                if (exe != null && exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) allowed.Add(exe);
            }
            return allowed;
        }

        // Hidden top-level windows that still look like an app's main window. One per exe (largest), and only for the
        // pinned apps the caller asked about, so background helpers do not add random icons to the dock.
        static Dictionary<string, IntPtr> EnumerateHiddenMainWindows(IEnumerable<string> pinnedTargets)
        {
            var allowed = PinnedExes(pinnedTargets);
            var best = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);
            var bestArea = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            if (allowed.Count == 0) return best;
            uint self;
            using (Process me = Process.GetCurrentProcess()) self = (uint)me.Id;
            var cls = new StringBuilder(256);

            NativeMethods.EnumWindows((hWnd, lParam) =>
            {
                if (NativeMethods.IsWindowVisible(hWnd)) return true;
                int ex = NativeMethods.GetWindowLong(hWnd, -20); // GWL_EXSTYLE
                int sty = NativeMethods.GetWindowLong(hWnd, -16); // GWL_STYLE
                bool appWin = (ex & 0x00040000) != 0, captioned = (sty & 0x00C00000) == 0x00C00000;
                bool resizable = (sty & 0x00040000) != 0 && (sty & 0x00080000) != 0;
                if ((ex & 0x00000080) != 0 && !appWin) return true; // WS_EX_TOOLWINDOW
                if ((ex & 0x08000000) != 0) return true; // WS_EX_NOACTIVATE
                if (!appWin && !captioned && !resizable) return true;
                int cloaked;
                if (NativeMethods.DwmGetWindowAttribute(hWnd, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                cls.Clear();
                NativeMethods.GetClassName(hWnd, cls, cls.Capacity);
                string name = cls.ToString();
                if (name == "Progman" || name == "WorkerW" || name == "Shell_TrayWnd" || name == "Shell_SecondaryTrayWnd") return true;
                if (name.IndexOf("WxTrayIconMessageWindow", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (name == "ApplicationFrameWindow" && NativeMethods.GetWindowTextLength(hWnd) == 0) return true;
                if (name == "tooltips_class32" || name == "#32768") return true;
                // Chromium/Electron and WebView warm-up shells stay hidden and blank; forcing one visible gives a white page.
                if (name.StartsWith("Chrome_WidgetWin_0", StringComparison.Ordinal) || name.StartsWith("EVO_WidgetWin_0", StringComparison.Ordinal)) return true;
                // A hidden main window always carries the app's title. Untitled hidden windows are helper/notification
                // surfaces (WPS, WebView2, NVIDIA/ASUS services) and must never be raised by a dock click.
                if (NativeMethods.GetWindowTextLength(hWnd) == 0) return true;
                string htitle = WinUtil.TitleOf(hWnd);
                if (htitle.IndexOf("Hidden", StringComparison.OrdinalIgnoreCase) >= 0
                    || htitle.IndexOf("Invisible", StringComparison.OrdinalIgnoreCase) >= 0
                    || htitle.IndexOf("Dummy", StringComparison.OrdinalIgnoreCase) >= 0
                    || htitle.IndexOf("Background Manager", StringComparison.OrdinalIgnoreCase) >= 0
                    || htitle.IndexOf("Listener", StringComparison.OrdinalIgnoreCase) >= 0
                    || htitle.IndexOf("Notify", StringComparison.OrdinalIgnoreCase) >= 0) return true;

                uint pid;
                NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                if (pid == 0 || pid == self) return true;
                if (!HasUsableWindowSize(hWnd)) return true;
                if (name.StartsWith("Chrome_WidgetWin", StringComparison.Ordinal) && IsHelperProcess(pid)) return true;
                if (IsTransientDialogWindow(hWnd)) return true;
                Win32.RECT r;
                if (!NativeMethods.GetWindowRect(hWnd, out r)) return true;
                long area = (long)(r.Right - r.Left) * (r.Bottom - r.Top);

                string exe = Proc.Path(pid);
                if (string.IsNullOrEmpty(exe) || exe.StartsWith("elevated:")) return true;
                bool matched = false;
                foreach (string a in allowed)
                    if (string.Equals(NormPath(exe), NormPath(a), StringComparison.OrdinalIgnoreCase) || SameExecutableFamily(exe, a))
                    { matched = true; break; }
                if (!matched) return true;

                IntPtr old = IntPtr.Zero;
                if (old == IntPtr.Zero || !best.TryGetValue(exe, out old) || area > (bestArea.ContainsKey(exe) ? bestArea[exe] : 0))
                {
                    best[exe] = hWnd;
                    bestArea[exe] = area;
                }
                return true;
            }, IntPtr.Zero);
            return best;
        }

        internal const string UacTarget = "uac:pending";
        static readonly HashSet<IntPtr> UacSurfaced = new HashSet<IntPtr>();

        // Restores each pending UAC prompt when the user explicitly clicks its dock item. Rebuilding the
        // dock (which happens after every minimize/restore) must never call SwitchToThisWindow: an automatic
        // activation retry here used to pull a minimized/background window back over the desktop.
        internal static bool ShouldSurfaceUac(bool userRequested) { return userRequested; }

        internal static void SurfaceUac(Dictionary<string, List<IntPtr>> running, bool userRequested)
        {
            List<IntPtr> w;
            if (!running.TryGetValue(UacTarget, out w)) { if (userRequested) UacSurfaced.Clear(); return; }
            foreach (IntPtr h in w)
            {
                if (h == IntPtr.Zero || !NativeMethods.IsWindow(h)) continue;
                if (!ShouldSurfaceUac(userRequested)) continue; // automatic rebuild: never touch focus
                if (!NativeMethods.IsIconic(h)) { UacSurfaced.Add(h); continue; }
                try
                {
                    InputAudit.Activation("uac-explicit");
                    SwitchToThisWindow(h, true);
                }
                catch (Exception ex) { Program.Log(ex); }
            }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void SwitchToThisWindow(IntPtr h, bool altTab);
    }
}
