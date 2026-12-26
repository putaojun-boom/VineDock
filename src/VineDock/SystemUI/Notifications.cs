// Feeds for the top bar: Windows notifications and the current media session.
//
// Notifications are read from Windows' own notification database with the SQLite that ships in
// System32 (winsqlite3.dll). The WinRT listener API takes ~12 seconds per call on this kind of
// setup, which is far too slow for a live island; reading the database takes a few milliseconds.
// Media uses the WinRT media-session API through reflection, so the build needs no Windows SDK.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace VineDock
{
    sealed class NotificationInfo
    {
        public long Id;
        public string App;
        public string AppId;
        public string Title;
        public string Body;
        public string Launch;          // the toast's launch string (a chat id, a protocol link, ...), if it has one
        public string ActivationType;  // the toast's activationType ("protocol" for a link), if it says
        public DateTime Time;
    }

    [Flags]
    enum MusicAction { None=0, Play=1, Pause=2, Previous=4, Next=8, All=15 }

    sealed class MediaInfo
    {
        public string Title;
        public string Artist;
        public bool Playing;
        public System.Drawing.Bitmap Art;   // SMTC thumbnail, or null
        public double Position;             // seconds into the track (0 when the player only publishes a title)
        public double Duration;             // seconds, 0 when unknown
        public object Session;
        public int SkipStamp = Environment.TickCount;
        public object SkipSession;          // retained SMTC session used for Previous/Next while a window-title fallback is shown
        public bool CanSeek, HasTimeline;
        public MusicAction Actions=MusicAction.All;
        public bool Supports(MusicAction action)
        {
            if(CloudPid!=0) return true;
            if(Session!=null) return (Actions & action)!=0;
            // A window-title snapshot taken while the player transitions between tracks has no
            // session of its own, but it can still borrow the recent live SMTC session for skips.
            if(SkipSession!=null && MediaFeed.RecentSkip(Environment.TickCount,SkipStamp) && (action==MusicAction.Previous || action==MusicAction.Next))
                return (Actions & action)!=0;
            // A window title alone has no target for a global skip command.
            return PlayerWindow!=IntPtr.Zero && (action==MusicAction.Play || action==MusicAction.Pause);
        }
        public long SampleTicks, TimelineTicks, SongId;
        public uint CloudPid;
        public double Rate = 1;
        public IntPtr PlayerWindow;
        public string WindowCaption;
        public bool IsEstimate { get { return !HasTimeline && !CanSeek && Session == null && !string.IsNullOrEmpty(Source); } }
        public string TrackId { get { return Source + "\u0001" + Title + "\u0001" + Artist + "\u0001" + SongId; } }
        public string Source;               // SMTC app id or the player name we fell back to
        public string PlayerInstance
        {
            get
            {
                if (CloudPid != 0) return "cloud:" + CloudPid;
                if (Session != null) return "smtc:" + (Source ?? "");
                if (PlayerWindow != IntPtr.Zero) return "window:" + (Source ?? "");
                return "source:" + (Source ?? "");
            }
        }
    }

    // Minimal reflection helpers for WinRT objects.
    static class Rt
    {
        static readonly Type Extensions = Type.GetType(
            "System.WindowsRuntimeSystemExtensions, System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");

        public static Type Winrt(string name)
        {
            return Type.GetType(name + ", Windows, ContentType=WindowsRuntime");
        }

        public static object Get(object o, string prop)
        {
            return o.GetType().GetProperty(prop).GetValue(o, null);
        }

        public static object GetStatic(Type t, string prop)
        {
            return t.GetProperty(prop, BindingFlags.Public | BindingFlags.Static).GetValue(null, null);
        }

        // Picks the overload whose parameter types accept the given arguments.
        static MethodInfo Find(Type t, BindingFlags flags, string name, object[] args)
        {
            return t.GetMethods(BindingFlags.Public | flags).First(x =>
            {
                if (x.Name != name) return false;
                ParameterInfo[] ps = x.GetParameters();
                if (ps.Length != args.Length) return false;
                for (int i = 0; i < ps.Length; i++)
                    if (args[i] != null && !ps[i].ParameterType.IsInstanceOfType(args[i])) return false;
                return true;
            });
        }

        public static object Call(object o, string method, params object[] args)
        {
            return Find(o.GetType(), BindingFlags.Instance, method, args).Invoke(o, args);
        }

        public static object CallStatic(Type t, string method, params object[] args)
        {
            return Find(t, BindingFlags.Static, method, args).Invoke(null, args);
        }

        // Calls a method that returns IAsyncOperation<T>, blocks until it finishes, and returns T.
        public static object CallAsync(object o, string method, params object[] args)
        {
            MethodInfo m = Find(o.GetType(), BindingFlags.Instance, method, args);
            return Await(m.Invoke(o, args), m.ReturnType);
        }

        public static object CallStaticAsync(Type t, string method, params object[] args)
        {
            MethodInfo m = Find(t, BindingFlags.Static, method, args);
            return Await(m.Invoke(null, args), m.ReturnType);
        }

        public static object CallTimed(object o, string method, int timeout, params object[] args)
        {
            MethodInfo m = Find(o.GetType(), BindingFlags.Instance, method, args);
            return Await(m.Invoke(o, args), m.ReturnType, timeout);
        }

        static object Await(object operation, Type operationType, int timeout = 0)
        {
            Type result = operationType.GetGenericArguments()[0];

            MethodInfo asTask = Extensions.GetMethods().First(m =>
                m.Name == "AsTask" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1 &&
                m.GetParameters()[0].ParameterType.Name.StartsWith("IAsyncOperation") &&
                !m.GetParameters()[0].ParameterType.Name.Contains("Progress"));

            object task = asTask.MakeGenericMethod(result).Invoke(null, new[] { operation });
            if (timeout > 0 && !((Task)task).Wait(timeout)) throw new TimeoutException("Media operation timed out");
            return task.GetType().GetProperty("Result").GetValue(task, null);
        }
    }

    // Friendly app names, keyed by the id Windows uses for an app (its AppUserModelID).
    static class AppDirectory
    {
        public static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static readonly List<KeyValuePair<string, string>> Apps = new List<KeyValuePair<string, string>>();
        static bool built;

        // Enumerates the "AppsFolder" through the Shell COM object: every app Windows lists in Start,
        // including Store apps. Slow-ish, so call it from a worker thread.
        public static void Build()
        {
            if (built) return;
            built = true;
            lastBuild = DateTime.Now;
            Watch();
            Apply(Enumerate());
        }

        static DateTime lastBuild = DateTime.MinValue;
        static volatile bool startMenuChanged;
        static readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        static readonly Dictionary<string, string> shortcutIcons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // A shortcut added or removed in the Start Menu forces the next Refresh, whatever the throttle says.
        static void Watch()
        {
            foreach (string dir in StartMenuDirs())
            {
                try
                {
                    var w = new FileSystemWatcher(dir) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite };
                    FileSystemEventHandler h = (o, e) => { startMenuChanged = true; lock (shortcutIcons) shortcutIcons.Clear(); };
                    w.Created += h; w.Deleted += h; w.Changed += h; w.Renamed += (o, e) => { startMenuChanged = true; lock (shortcutIcons) shortcutIcons.Clear(); };
                    w.EnableRaisingEvents = true;
                    watchers.Add(w);
                }
                catch { }
            }
        }

        static IEnumerable<string> StartMenuDirs()
        {
            string[] dirs = {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Start Menu\Programs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows\Start Menu\Programs") };
            foreach (string d in dirs) if (Directory.Exists(d)) yield return d;
        }

        // Start Menu shortcut name -> its resolved targets. Several shortcuts can share a name.
        static Dictionary<string, List<string>> ShortcutTargets()
        {
            var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                foreach (string dir in StartMenuDirs())
                    foreach (string lnk in Directory.GetFiles(dir, "*.lnk", SearchOption.AllDirectories))
                    {
                        string target = null;
                        try
                        {
                            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                            target = sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null) as string;
                            if (!string.IsNullOrEmpty(target)) target = Environment.ExpandEnvironmentVariables(target);
                        }
                        catch { }
                        string name = Path.GetFileNameWithoutExtension(lnk);
                        List<string> l;
                        if (!map.TryGetValue(name, out l)) map[name] = l = new List<string>();
                        l.Add(target);
                    }
            }
            catch (Exception ex) { Program.Log(ex); }
            return map;
        }

        // The icon a Start-menu shortcut actually shows. Launchpad normally asks the shell for the
        // AppsFolder item, which returns the target exe's icon and loses per-shortcut artwork such
        // as VineDock 镜像's blue mirror. Read the shortcut's IconLocation and load that file instead.
        public static string ShortcutIcon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            lock (shortcutIcons)
            {
                string cached;
                if (shortcutIcons.TryGetValue(name, out cached)) return cached;
            }
            string found = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                foreach (string dir in StartMenuDirs())
                {
                    string lnk = Path.Combine(dir, name + ".lnk");
                    if (!File.Exists(lnk))
                    {
                        try { lnk = Directory.GetFiles(dir, name + ".lnk", SearchOption.AllDirectories).FirstOrDefault(); }
                        catch { lnk = null; }
                    }
                    if (string.IsNullOrEmpty(lnk) || !File.Exists(lnk)) continue;
                    object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                    string loc = sc.GetType().InvokeMember("IconLocation", BindingFlags.GetProperty, null, sc, null) as string;
                    if (string.IsNullOrWhiteSpace(loc)) continue;
                    loc = loc.Trim();
                    int comma = loc.LastIndexOf(',');
                    if (comma > 1)
                    {
                        int index;
                        if (int.TryParse(loc.Substring(comma + 1).Trim(), out index)) loc = loc.Substring(0, comma);
                    }
                    loc = Environment.ExpandEnvironmentVariables(loc.Trim().Trim('"'));
                    if (File.Exists(loc)) { found = loc; break; }
                }
            }
            catch { }
            lock (shortcutIcons) shortcutIcons[name] = found;
            return found;
        }

        // A target on a local drive that no longer exists (an uninstalled program). Empty, URL, shell: and Store targets are never "missing".
        static bool TargetMissing(string target)
        {
            if (string.IsNullOrEmpty(target) || target.Length < 3 || target[1] != ':' || target[2] != '\\') return false;
            if (target.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0) return false; // Store folder: not listable, so absence proves nothing
            return !File.Exists(target) && !Directory.Exists(target);
        }

        // The existing shortcut targets the Start Menu holds for an app name, for matching it to an uninstall entry.
        public static List<string> TargetsFor(string name)
        {
            List<string> l;
            return ShortcutTargets().TryGetValue(name, out l) ? l.Where(x => !string.IsNullOrEmpty(x)).ToList() : new List<string>();
        }

        // Reads the AppsFolder again, so apps installed since (a Brave or Edge web app, a new program) show up without
        // restarting VineDock. At most every ten seconds. Returns true when the list changed.
        public static bool Refresh()
        {
            if (!built || ((DateTime.Now - lastBuild).TotalSeconds < 10 && !startMenuChanged)) return false;
            startMenuChanged = false;
            lastBuild = DateTime.Now;
            List<KeyValuePair<string, string>> fresh = Enumerate();
            if (fresh.Count == 0) return false;
            lock (Names)
            {
                bool same = fresh.Count == Apps.Count;
                for (int i = 0; same && i < fresh.Count; i++)
                    same = Apps[i].Value == fresh[i].Value && Apps[i].Key == fresh[i].Key;
                if (same) return false;
            }
            Apply(fresh);
            return true;
        }

        static void Apply(List<KeyValuePair<string, string>> list)
        {
            lock (Names)
            {
                Names.Clear();
                Apps.Clear();
                foreach (KeyValuePair<string, string> app in list)
                {
                    Names[app.Value] = app.Key;
                    Apps.Add(app);
                }
            }
        }

        static List<KeyValuePair<string, string>> Enumerate()
        {
            var list = new List<KeyValuePair<string, string>>();
            try
            {
                Type shellType = Type.GetTypeFromProgID("Shell.Application");
                object shell = Activator.CreateInstance(shellType);
                object folder = shellType.InvokeMember("NameSpace", BindingFlags.InvokeMethod, null, shell, new object[] { "shell:AppsFolder" });
                object items = folder.GetType().InvokeMember("Items", BindingFlags.InvokeMethod, null, folder, null);
                Dictionary<string, List<string>> links = ShortcutTargets();
                foreach (object item in (IEnumerable)items)
                {
                    string name = (string)item.GetType().InvokeMember("Name", BindingFlags.GetProperty, null, item, null);
                    string id = (string)item.GetType().InvokeMember("Path", BindingFlags.GetProperty, null, item, null);
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrEmpty(id)) continue;
                    if (!LooksLikeApplication(name, id, links)) continue; // a document, URL, uninstaller or settings page is not a Launchpad app
                    // Leftovers of uninstalled programs: an id that is a missing path, or a name whose every Start Menu shortcut points at a missing file.
                    if (id.IndexOf('!') < 0)
                    {
                        List<string> l;
                        if (TargetMissing(id)) continue;
                        if (links.TryGetValue(name, out l) && l.Count > 0 && l.All(TargetMissing)) continue;
                    }
                    list.Add(new KeyValuePair<string, string>(name, id));
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            return list;
        }

        // Launchpad is an app grid, not a file browser. Windows' AppsFolder also contains help files, websites, uninstallers,
        // Control Panel .msc pages and folders; those read as clutter, so they never become tiles.
        static bool LooksLikeApplication(string name, string id, Dictionary<string, List<string>> links)
        {
            string n = (name ?? "").Trim();
            string p = (id ?? "").Trim();
            if (n.Length == 0 || p.Length == 0) return false;
            if (n.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("卸载", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("卸載", StringComparison.OrdinalIgnoreCase) >= 0) return false;

            // A web page or a documentation/help shortcut.
            if (p.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || p.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return false;
            if (p.StartsWith("::{", StringComparison.Ordinal)) return false;
            string ext = Path.GetExtension(p).ToLowerInvariant();
            switch (ext)
            {
                case ".url": case ".html": case ".htm": case ".txt": case ".pdf": case ".doc": case ".docx":
                case ".rtf": case ".md": case ".chm": case ".msc": case ".cpl": case ".ico": case ".bmp":
                case ".png": case ".jpg": case ".jpeg": case ".gif": case ".xml":
                    return false;
            }
            try { if (Directory.Exists(p)) return false; } catch { }

            // A shortcut generated by Windows: only keep it when at least one of its real targets is executable.
            if (p.StartsWith("Microsoft.AutoGenerated.", StringComparison.OrdinalIgnoreCase))
            {
                // "设置" / "设置向导" style shortcuts open a vendor's config page, not a standalone app; they read as
                // duplicate Settings tiles with unrelated icons.
                if (n == "Settings" || n.IndexOf("设置", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                List<string> targets;
                if (links != null && links.TryGetValue(n, out targets))
                {
                    if (targets.Count == 0) return false;
                    if (targets.All(t => string.IsNullOrEmpty(t) || !IsExecutableTarget(t))) return false;
                }
            }

            // Names that are pages/help rather than programs, even when Windows wraps them in an AutoGenerated shortcut.
            string[] docWords = { "manuals", "manual", "documentation", "readme", "release notes", "help", "website", "官网", "首页", "官方网站",
                "使用问题", "意见反馈", "帮助", "打字入门", "皮肤下载", "细胞词库", "教程", "更新日志", "文档", "module docs",
                "配置工具", "设置向导", "安装中心", "检查更新", "桌面应用程序", "桌面应用", "修复器", "我的产品",
                "系统配置", "附着数字签名", "参照管理器", "标准批处理检查器" };
            foreach (string w in docWords)
                if (n.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            // "输入 AutoCAD 设置", "Toolbox 设置" and similar are configuration pages, not launchable apps.
            // Keep the real Settings app, whose name is exactly 设置 / Settings.
            if (n.IndexOf("设置", StringComparison.OrdinalIgnoreCase) >= 0 && n != "设置" && n != "Settings") return false;
            if (n == "Windows 工具") return false;
            if (IsAuxiliaryApp(n, p)) return false;
            return true;
        }

        // Window's AppsFolder also lists installers, updaters, license managers, benchmark tools and suite add-ins
        // such as the twenty-odd SOLIDWORKS helpers. Those are part of a program, not the program itself, so the
        // Launchpad keeps only the main application. Names and paths are checked because the same helper is shipped
        // with different versions and display languages.
        static bool IsAuxiliaryApp(string name, string id)
        {
            string n = (name ?? "").Trim();
            string nl = n.ToLowerInvariant();
            string p = (id ?? "").Trim();
            if (p.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
                p = p.Substring("shell:AppsFolder\\".Length);
            string pl = p.ToLowerInvariant();

            // Real main applications are kept even when a helper word appears in their name or suite directory.
            if (n == "SOLIDWORKS 2018" || n == "设置" || n == "文件资源管理器") return false;
            if (nl.StartsWith("autocad 2024")) return false;
            if (n == "Visual Studio Code") return false;

            string[] exactBad = { "运行", "Family", "Windows Media Player Legacy", "入门" };
            foreach (string w in exactBad)
                if (string.Equals(n, w, StringComparison.OrdinalIgnoreCase)) return true;

            string[] nameWords = {
                "uninstall", "卸载", "卸載", "installer", "installation", "安装中心", "安装程序", "setup",
                "更新程序", "升级程序", "检查更新", "updater", "repair", "修复", "troubleshoot", "诊断", "diagnostic",
                "readme", "release notes", "what's new", "documentation", "manual", "帮助", "教程", "官网", "首页",
                "使用问题", "意见反馈", "license manager", "许可管理", "worker", "agent", "scheduler", "计划程序",
                "network monitor", "network monitor", "performance analyzer", "performance recorder", "性能测试",
                "gpuview", "queue", "template editor", "模板编辑", "property tab", "属性标签", "costing",
                "edrawings", "inspection", "visualize", "composer", "autodesk access", "语言首选项",
                "sticky notes (new)", "idle (python", "virtual assistant", "aura creator", "glidex", "屏幕专家",
                "rog应用商店", "nvidia control panel", "rapid storage", "sql server", "内存诊断", "odbc 数据源",
                "字符映射表", "磁盘清理", "碎片整理", "iscsi", "讲述人", "屏幕键盘", "步骤记录器", "恢复驱动器",
                "语音访问", "注册表编辑器", "事件查看器", "任务管理器", "性能监视器", "任务计划程序", "资源监视器",
                "计算机管理", "控制面板", "powershell", "命令提示符", "快速助手", "反馈中心", "单击以执行",
                "windows 备份", "game bar", "后台下载", "从早期版本进行移植", "皮肤盒子", "输入法管理器",
                "实时字幕", "放大镜", "系统信息", "flash中心"
            };
            foreach (string w in nameWords)
                if (nl.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;

            string[] pathParts = {
                "\\windows kits\\", "\\windows performance toolkit\\", "\\sql server\\", "\\sqlserver2014\\",
                "\\setup bootstrap\\", "\\solidworks composer\\", "\\solidworks visualize\\", "\\solidworks inspection\\",
                "\\solidworks explorer\\", "\\common files\\solidworks shared\\", "\\solidworks simulation worker",
                "\\solidworks\\swscheduler\\", "\\solidworks\\sldrx\\", "\\solidworks\\setup\\",
                "\\solidworks\\treehouse\\", "\\solidworks\\sldpropertytabbuilder\\", "\\solidworks\\rtlibrarymanager",
                "\\solidworks\\swspmanager.exe"
            };
            foreach (string w in pathParts)
                if (pl.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;

            if (pl.IndexOf("\\autodesk\\autocad", StringComparison.OrdinalIgnoreCase) >= 0
                && !pl.EndsWith("\\acad.exe", StringComparison.OrdinalIgnoreCase)) return true;
            if (pl.IndexOf("\\sw2018\\", StringComparison.OrdinalIgnoreCase) >= 0
                && !pl.EndsWith("\\sldworks.exe", StringComparison.OrdinalIgnoreCase)) return true;
            if (pl.IndexOf("\\visual studio", StringComparison.OrdinalIgnoreCase) >= 0
                && (pl.IndexOf("installer", StringComparison.OrdinalIgnoreCase) >= 0
                    || pl.IndexOf("\\tools\\", StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            return false;
        }

        static bool IsExecutableTarget(string target)
        {
            if (string.IsNullOrEmpty(target)) return false;
            if (target.StartsWith("steam://", StringComparison.OrdinalIgnoreCase)) return true;
            string e = Path.GetExtension(target).ToLowerInvariant();
            return e == ".exe" || e == ".com" || e == ".bat" || e == ".cmd";
        }

        static string Squash(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        // An id Windows doesn't list (a toast sender like "WhatsApp.Root") matched to the AppsFolder app whose name it contains.
        public static KeyValuePair<string, string>? Match(string id)
        {
            string flat = Squash(id);
            lock (Names)
            {
                if (Names.ContainsKey(id)) return null;
                KeyValuePair<string, string>? best = null;
                foreach (var app in Apps)
                {
                    string n = Squash(app.Key);
                    if (n.Length < 4 || flat.IndexOf(n, StringComparison.Ordinal) < 0) continue;
                    if (best == null || n.Length > Squash(best.Value.Key).Length) best = app;
                }
                return best;
            }
        }

        public static string NameFor(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            string name;
            lock (Names) if (Names.TryGetValue(id, out name)) return name;
            var match = Match(id);
            if (match != null) return match.Value.Key;

            // Fall back to something readable from the id itself.
            string tail = id;
            int bang = tail.IndexOf('!');
            if (bang > 0) tail = tail.Substring(0, bang);
            int backslash = tail.LastIndexOf('\\');
            if (backslash >= 0) tail = Path.GetFileNameWithoutExtension(tail.Substring(backslash + 1));
            int underscore = tail.IndexOf('_');
            if (underscore > 0) tail = tail.Substring(0, underscore);
            int dot = tail.LastIndexOf('.');
            if (dot >= 0 && dot < tail.Length - 1) tail = tail.Substring(dot + 1);
            return tail;
        }
    }

    static class NotificationFeed
    {
        const int HistorySize = 20;

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPStr)] string file, out IntPtr db, int flags, IntPtr vfs);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_close(IntPtr db);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_prepare_v2(IntPtr db, [MarshalAs(UnmanagedType.LPStr)] string sql, int length, out IntPtr stmt, IntPtr tail);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_step(IntPtr stmt);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr sqlite3_column_blob(IntPtr stmt, int column);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern int sqlite3_column_bytes(IntPtr stmt, int column);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        static extern long sqlite3_column_int64(IntPtr stmt, int column);

        static readonly string SourceDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications");
        static readonly string CopyDir = Path.Combine(Path.GetTempPath(), Brand.Slug + "Notifications");
        // The -shm index file is skipped: SQLite rebuilds it from the -wal file, and Windows keeps part of it locked.
        static readonly string[] Files = { "wpndatabase.db", "wpndatabase.db-wal" };

        static bool primed;
        static DateTime lastStamp = DateTime.MinValue;

        // What the user dismissed here. Windows' own list may keep (or fail to clear) these, and the poll re-reads
        // its database, so dismissed notifications are filtered out locally: by id, or everything up to a "Clear" time.
        static readonly HashSet<long> dismissed = new HashSet<long>();
        static DateTime clearedUpTo = DateTime.MinValue;
        static readonly object dismissLock = new object();

        // Remembered across restarts (Windows may not let us clear its own list): "all <ticks>" and "id <n>" lines.
        static readonly string DismissFile = Path.Combine(
            AppPaths.DataDir, "dismissed.txt");

        static void LoadDismissed()
        {
            try
            {
                if (!File.Exists(DismissFile)) return;
                foreach (string line in File.ReadAllLines(DismissFile))
                {
                    string[] p = line.Split(' ');
                    long v;
                    if (p.Length != 2 || !long.TryParse(p[1], out v)) continue;
                    if (p[0] == "all") { DateTime t = new DateTime(v); if (t > clearedUpTo) clearedUpTo = t; }
                    else if (p[0] == "id") dismissed.Add(v);
                }
            }
            catch { }
        }

        static void SaveDismissed(string line)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(DismissFile)); File.AppendAllText(DismissFile, line + "\r\n"); }
            catch { }
        }

        static NotificationFeed() { LoadDismissed(); }

        public static bool IsDismissed(NotificationInfo n)
        {
            lock (dismissLock) return n.Time <= clearedUpTo || dismissed.Contains(n.Id);
        }

        public static void Dismiss(long id)
        {
            lock (dismissLock) { if (dismissed.Add(id)) SaveDismissed("id " + id); }
        }

        // Nothing that has arrived so far may come back.
        public static void DismissAll()
        {
            lock (dismissLock) { clearedUpTo = DateTime.Now; SaveDismissed("all " + clearedUpTo.Ticks); }
        }
        static readonly HashSet<long> seen = new HashSet<long>();
        static List<NotificationInfo> history = new List<NotificationInfo>();

        // Returns the notifications Windows currently holds (newest first). Notifications that appeared since
        // the previous call are returned in "added". The first call only records what already exists, so old
        // notifications don't pop up at startup. Cheap when nothing changed: it only checks file timestamps.
        public static List<NotificationInfo> Poll(out List<NotificationInfo> added)
        {
            added = new List<NotificationInfo>();
            try
            {
                DateTime stamp = DateTime.MinValue;
                foreach (string f in Files)
                {
                    string path = Path.Combine(SourceDir, f);
                    if (File.Exists(path)) stamp = stamp > File.GetLastWriteTimeUtc(path) ? stamp : File.GetLastWriteTimeUtc(path);
                }
                if (stamp == lastStamp && primed) return history;
                lastStamp = stamp;

                List<NotificationInfo> rows = ReadDatabase();
                if (rows == null) { lastStamp = DateTime.MinValue; return history; }

                foreach (NotificationInfo n in rows)
                {
                    if (seen.Add(n.Id) && primed) added.Add(n);
                }
                history = rows;
                primed = true;
            }
            catch (Exception ex) { Program.Log(ex); lastStamp = DateTime.MinValue; }
            return history;
        }

        // Copies the database (plus its write-ahead log) so Windows' lock never matters, then reads the newest toasts.
        static List<NotificationInfo> ReadDatabase()
        {
            Directory.CreateDirectory(CopyDir);
            string staleIndex = Path.Combine(CopyDir, "wpndatabase.db-shm");
            if (File.Exists(staleIndex)) File.Delete(staleIndex);

            foreach (string f in Files)
            {
                string source = Path.Combine(SourceDir, f), target = Path.Combine(CopyDir, f);
                if (!File.Exists(source)) { if (File.Exists(target)) File.Delete(target); continue; }

                // Windows may hold a byte-range lock for a moment; retry briefly.
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        using (var output = new FileStream(target, FileMode.Create, FileAccess.Write))
                            input.CopyTo(output);
                        break;
                    }
                    catch (IOException)
                    {
                        if (attempt >= 4) { lastStamp = DateTime.MinValue; return null; } // try again on the next poll
                        System.Threading.Thread.Sleep(40);
                    }
                }
            }

            var result = new List<NotificationInfo>();
            IntPtr db;
            // Read-write on our private copy so SQLite can rebuild the -shm index; the original is never touched.
            if (sqlite3_open_v2(Path.Combine(CopyDir, "wpndatabase.db"), out db, 2 /* SQLITE_OPEN_READWRITE */, IntPtr.Zero) != 0) return null;
            try
            {
                string sql = "SELECT n.Id, h.PrimaryId, n.ArrivalTime, n.Payload FROM Notification n " +
                             "JOIN NotificationHandler h ON n.HandlerId = h.RecordId WHERE n.Type = 'toast' " +
                             "ORDER BY n.ArrivalTime DESC LIMIT " + HistorySize * 3; // extra rows: some may be dismissed
                IntPtr stmt;
                if (sqlite3_prepare_v2(db, sql, -1, out stmt, IntPtr.Zero) != 0) return null;
                try
                {
                    while (sqlite3_step(stmt) == 100 /* SQLITE_ROW */)
                    {
                        NotificationInfo info = Parse(
                            sqlite3_column_int64(stmt, 0), Text(stmt, 1), sqlite3_column_int64(stmt, 2), Text(stmt, 3));
                        if (info != null && !IsDismissed(info) && result.Count < HistorySize) result.Add(info);
                    }
                }
                finally { sqlite3_finalize(stmt); }
            }
            finally { sqlite3_close(db); }
            return result;
        }

        static string Text(IntPtr stmt, int column)
        {
            IntPtr p = sqlite3_column_blob(stmt, column);
            int length = sqlite3_column_bytes(stmt, column);
            if (p == IntPtr.Zero || length <= 0) return null;
            var bytes = new byte[length];
            Marshal.Copy(p, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
        }

        static NotificationInfo Parse(long id, string appId, long arrival, string payload)
        {
            if (payload == null) return null;

            var texts = new List<string>();
            foreach (Match m in Regex.Matches(payload, @"<text[^>]*>(.*?)</text>", RegexOptions.Singleline))
            {
                string t = WebUtility.HtmlDecode(m.Groups[1].Value).Trim();
                if (t.Length > 0) texts.Add(t);
            }
            if (texts.Count == 0) return null;

            DateTime time;
            try { time = DateTime.FromFileTime(arrival); } catch { time = DateTime.Now; }

            // What a click should pass to the app: the toast's own launch string and activation type.
            string launch = null, activation = null;
            Match toast = Regex.Match(payload, @"<toast\b([^>]*)>", RegexOptions.Singleline);
            if (toast.Success)
            {
                Match l = Regex.Match(toast.Groups[1].Value, @"\blaunch\s*=\s*""([^""]*)""");
                Match a = Regex.Match(toast.Groups[1].Value, @"\bactivationType\s*=\s*""([^""]*)""");
                if (l.Success) launch = WebUtility.HtmlDecode(l.Groups[1].Value);
                if (a.Success) activation = a.Groups[1].Value;
            }

            return new NotificationInfo
            {
                Id = id,
                App = AppDirectory.NameFor(appId),
                AppId = AppDirectory.Match(appId) != null ? AppDirectory.Match(appId).Value.Value : appId,
                Title = texts[0],
                Body = texts.Count > 1 ? string.Join(" ", texts.Skip(1)) : "",
                Launch = launch,
                ActivationType = activation,
                Time = time
            };
        }

        // Asks Windows to clear its notification list. This call is quick; only the fetch API is slow.
        public static void ClearAll()
        {
            try
            {
                Type type = Rt.Winrt("Windows.UI.Notifications.Management.UserNotificationListener");
                object listener = Rt.GetStatic(type, "Current");
                if (Rt.Call(listener, "GetAccessStatus").ToString() == "Allowed") Rt.Call(listener, "ClearNotifications");
            }
            catch (Exception ex) { Program.Log(ex); }
            lastStamp = DateTime.MinValue; // re-read on the next poll
        }
    }

    static partial class MediaFeed
    {
        static object manager;
        static object session;
        static bool? optimisticPlaying;
        static int optimisticAt;
        static string displayKey;
        static volatile string pinnedSource = "";

        // Once the user operates a player from the island, keep showing that player while it
        // is alive. A browser video or another app's notification sound must not steal the card.
        internal static string PinnedSource { get { return pinnedSource; } }
        internal static void ClearPlayerPin() { pinnedSource = ""; }
        internal static void PinPlayer(MediaInfo card)
        {
            if (card == null) return;
            string source = card.CloudPid != 0 ? "cloudmusic" : (card.Source ?? "").Trim();
            if (source.Length > 0 && !IsDouyinSource(source)) pinnedSource = source;
        }
        static bool AnyProcess(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            try
            {
                foreach (var p in System.Diagnostics.Process.GetProcessesByName(name))
                {
                    using (p) { if (!p.HasExited) return true; }
                }
            }
            catch { }
            return false;
        }
        static bool PlayerAlive(string source)
        {
            if (string.IsNullOrEmpty(source)) return false;
            if (source.Equals("cloudmusic", StringComparison.OrdinalIgnoreCase)) return AnyProcess("cloudmusic");
            foreach (string proc in PlayerProcesses)
                if (source.IndexOf(proc, StringComparison.OrdinalIgnoreCase) >= 0) return AnyProcess(proc);
            foreach (string name in PlayerNames)
                if (source.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    return PlayerProcesses.Any(p => AnyProcess(p));
            int bang = source.IndexOf('!');
            if (bang >= 0 && bang + 1 < source.Length) return AnyProcess(source.Substring(bang + 1));
            int slash = Math.Max(source.LastIndexOf('\\'), source.LastIndexOf('/'));
            string stem = slash >= 0 ? source.Substring(slash + 1) : source;
            if (stem.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) stem = stem.Substring(0, stem.Length - 4);
            return AnyProcess(stem);
        }

        // NetEase's window title occasionally goes blank while the CEF surface repaints or the
        // user opens a page. Keep the last real song for a short grace period so the island does
        // not collapse and lose its cover/progress for one poll.
        static MediaInfo lastWindowInfo;
        static string lastWindowProcess;
        static DateTime lastWindowAt;
        static readonly object windowInfoLock = new object();

        static int toggleTarget = -1; // 0 = pause, 1 = play, -1 = no command in flight
        static string toggleSource;
        static int toggleSentAt;
        static int lastToggleAt;
        static string lastToggleSource;
        static readonly object toggleLock = new object();

        // The island's play/pause button must react on the click, even when the player only exposes its song
        // through the window title (no SMTC session). The next real poll clears this once it agrees.
        public static bool DisplayPlaying { get { return DisplayPlayingFor(Feed.Media); } }

        public static bool DisplayPlayingFor(MediaInfo m)
        {
            if (optimisticPlaying.HasValue)
            {
                if (toggleTarget >= 0 || unchecked(Environment.TickCount - optimisticAt) < 900)
                    return optimisticPlaying.Value;
                optimisticPlaying = null;
            }
            return m != null && m.Playing;
        }

        static void TrackKey(string title, string artist)
        {
            string key = (title ?? "") + "\n" + (artist ?? "");
            if (key == displayKey) return;
            displayKey = key;
            optimisticPlaying = null;
            optimisticAt = 0;
        }

        // Not every Windows player publishes a System Media Transport Controls session. NetEase CloudMusic and
        // several domestic players only put the song in their window title, so when Windows reports no session
        // the title of a known player is used instead of leaving the island at "Nothing playing".
        static readonly string[] PlayerProcesses = { "cloudmusic", "QQMusic", "KuGou", "Kugou", "kwmusic", "Spotify", "foobar2000", "AIMP" };
        static readonly string[] PlayerNames = { "网易云音乐", "NetEase CloudMusic", "QQ音乐", "酷狗音乐", "酷我音乐", "Spotify", "咪咕音乐", "汽水音乐" };

        // True when at least one app is producing sound right now. The feed uses it to poll at full
        // rate while music plays and to back off when the machine is quiet.
        public static bool AudioActive { get; private set; }

        static readonly object pollLock = new object();
        public static MediaInfo Poll()
        {
            lock (pollLock) return ReadMedia();
        }

        static readonly CloudPlayback cloud = new CloudPlayback();
        static MediaInfo lastCloud;

        static void FillCloudIdentity(MediaInfo song)
        {
            // The playback clock in cloudmusic.elog is reliable even when the track metadata
            // event has scrolled out of the initial tail window. Borrow title/artist from the
            // player window instead of discarding the real position.
            IntPtr hwnd = song.PlayerWindow;
            string raw = hwnd != IntPtr.Zero ? Proc.WindowTitle(hwnd) : null;
            MediaInfo parsed = ParseTitle(raw);
            if (parsed == null && song.CloudPid != 0)
            {
                foreach (string title in WindowTitlesForProcess((int)song.CloudPid))
                {
                    parsed = ParseTitle(title);
                    if (parsed != null) { raw = title; break; }
                }
            }
            if (parsed != null)
            {
                song.Title = parsed.Title;
                song.Artist = parsed.Artist;
                song.WindowCaption = raw ?? "";
            }
        }

        static MediaInfo ReadCloud()
        {
            MediaInfo song = cloud.Poll();
            if (song != null)
            {
                if (string.IsNullOrWhiteSpace(song.Title)) FillCloudIdentity(song);
                if (!string.IsNullOrWhiteSpace(song.Title))
                {
                    song.Art = WindowArt(song.Title, song.Artist, song.SongId);
                    lastCloud = song;
                    return song;
                }
            }
            // During a track transition NetEase briefly has no complete log snapshot. Continue
            // the last real timeline for a short grace period instead of falling back to a
            // window-title estimate that restarts at 0:00 with a different TrackId.
            MediaInfo cached = lastCloud;
            if (cached != null && cached.SampleTicks > 0 && cached.PlayerWindow != IntPtr.Zero && IsWindow(cached.PlayerWindow))
            {
                long now = DateTime.UtcNow.Ticks;
                double age = (now - cached.SampleTicks) / (double)TimeSpan.TicksPerSecond;
                if (age >= 0 && age <= 2.5)
                    return new MediaInfo
                    {
                        Title = cached.Title, Artist = cached.Artist, Source = cached.Source,
                        CloudPid = cached.CloudPid, SongId = cached.SongId,
                        PlayerWindow = cached.PlayerWindow, WindowCaption = cached.WindowCaption,
                        Playing = cached.Playing,
                        Position = ProjectPosition(cached.Position, cached.Duration, cached.SampleTicks, now, cached.Playing, cached.Rate),
                        Duration = cached.Duration, Rate = cached.Rate, HasTimeline = true,
                        TimelineTicks = cached.TimelineTicks, CanSeek = false,
                        SampleTicks = now, Art = cached.Art, Actions = cached.Actions
                    };
            }
            return null;
        }

        // Cached last live SMTC session. During a track switch NetEase can briefly stop
        // publishing SMTC metadata and ReadMedia falls back to the window title; keeping the
        // session lets that fallback snapshot keep the previous/next controls alive.
        static object retainedSkipSession;
        static string retainedSkipSource = "";
        static int retainedSkipTick;

        static MediaInfo ReadMedia()
        {
            MediaInfo m = ReadMediaCore();
            if (m == null || m.CloudPid != 0 || !SameMusicPlayerSource(retainedSkipSource,m.Source)) {
                retainedSkipSession=null;
                retainedSkipSource="";
            }
            if(m==null) return null;
            if (m.Session != null && m.CloudPid == 0)
            {
                retainedSkipSession = m.Session;
                retainedSkipSource = m.Source ?? "";
                retainedSkipTick = Environment.TickCount;
                return m;
            }
            if (m.Session == null && m.CloudPid == 0 && retainedSkipSession != null &&
                IsKnownMusicPlayerSource(m.Source) && SameMusicPlayerSource(retainedSkipSource, m.Source) &&
                RecentSkip(Environment.TickCount,retainedSkipTick))
            {
                m.SkipStamp = retainedSkipTick;
                m.SkipSession = retainedSkipSession;
                m.Actions |= SkipActions;
            }
            return m;
        }

        static MediaInfo ReadMediaCore()
        {
            MediaInfo native = ReadCloud();
            try
            {
                if (manager == null)
                {
                    Type type = Rt.Winrt("Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager");
                    manager = Rt.CallStaticAsync(type, "RequestAsync");
                }

                // The island is for music players only, exactly like 岛仔. Douyin is not an SMTC
                // player, so it is deliberately left out instead of being faked with focus + Space.
                List<AppSession> active = ActiveAudio();
                AudioActive = active.Count > 0 && active.Exists(a => a.Audible);

                object explicitSession=RefreshChoices(native);
                if(activeChoice=="cloudmusic" && native!=null)return native;
                string pin = pinnedSource;
                if (pin.Length > 0 && !PlayerAlive(pin)) { pinnedSource = ""; pin = ""; }
                if (pin.Equals("cloudmusic", StringComparison.OrdinalIgnoreCase) && native != null) return native;
                // NetEase's SMTC session often lacks a timeline (and its title can lag behind
                // the client log during a switch). When the local playback log proves NetEase
                // is the audible player, trust its real position/duration and controls.
                if (explicitSession==null && pin.Length == 0 && native != null && native.Playing && !string.IsNullOrWhiteSpace(native.Title) &&
                    (active.Count == 0 || HasAudio(active, "cloudmusic"))) return native;

                // Pick a session that is really producing audio, not merely the last one to publish
                // metadata. This keeps the card and the transport buttons on the same source.
                session = null;
                object pinnedSession = pin.Length > 0 && !pin.Equals("cloudmusic", StringComparison.OrdinalIgnoreCase)
                    ? SessionMatchingSource(pin) : null;
                if(explicitSession!=null)session=explicitSession;
                else if (pinnedSession != null) session = pinnedSession;
                else
                {
                    if (pin.Length > 0) pinnedSource = "";
                    if (active.Count > 0)
                    {
                        object current = Rt.Call(manager, "GetCurrentSession");
                        if (current != null && SourceActive(active, SourceOf(current)) && SessionPlaying(current))
                            session = current;
                        if (session == null)
                        {
                            foreach (AppSession a in active)
                            {
                                object s = SessionForProcess(a.Name);
                                if (s != null && SessionPlaying(s)) { session = s; break; }
                            }
                        }
                    }
                }
                if (session == null)
                {
                    object fallback = Rt.Call(manager, "GetCurrentSession");
                    if (native != null && native.Playing && (fallback == null || !SessionPlaying(fallback))) return native;
                    if (fallback != null && !SessionPlaying(fallback))
                    {
                        foreach (string player in PlayerProcesses)
                        {
                            if (!HasAudio(active, player) || SourceOf(fallback).IndexOf(player, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            MediaInfo audible = FromPlayerWindow(active);
                            if (audible != null && audible.Playing) return audible;
                            break;
                        }
                    }
                    session = fallback;
                }
                // Douyin also publishes an SMTC session ("抖音-记录美好生活"), but it is a video
                // feed, not a music player. 岛仔 ignores it; so do we.
                if (session != null && IsDouyinSource(SourceOf(session))) session = null;
                object selected = session;
                if (selected == null) return native ?? FromPlayerWindow(active);
                object props = Rt.CallAsync(selected, "TryGetMediaPropertiesAsync");
                string title = props == null ? null : (string)Rt.Get(props, "Title");
                if (string.IsNullOrEmpty(title)) return explicitSession!=null?null:native ?? FromPlayerWindow(active);

                string artist = (string)Rt.Get(props, "Artist") ?? "";
                TrackKey(title, artist);
                string key = title + "\n" + artist;
                string src = "";
                src = SourceOf(selected);
                key=src+"\n"+key;
                bool netease = IsNeteaseSource(src);
                // NetEase's SMTC thumbnail is often its own logo (the same bitmap for every song).
                // Search its public catalogue first so the card shows the real current cover.
                if (key != artKey)
                {
                    artKey = key;
                    art = netease ? null : LoadArt(props);
                    artTryAt = Environment.TickCount;
                }
                if (netease)
                {
                    art = WindowArt(title, artist);
                }
                else if (art == null && unchecked(Environment.TickCount - artTryAt) > 1200)
                {
                    artTryAt = Environment.TickCount;
                    art = LoadArt(props);
                }
                // Some players (notably NetEase CloudMusic without BetterNCM) publish title/artist
                // but no SMTC thumbnail. Look the cover up by song name instead of leaving the
                // island on the note placeholder.
                if (art == null && !string.IsNullOrWhiteSpace(title)) art = WindowArt(title, artist);

                object playback = Rt.Call(selected, "GetPlaybackInfo");
                bool playing = Rt.Get(playback, "PlaybackStatus").ToString() == "Playing";
                double rate = 1;
                try { object r = Rt.Get(playback, "PlaybackRate"); if (r is double && (double)r > 0 && (double)r <= 8) rate = (double)r; } catch { }
                long stamp = 0;
                double pos = 0, dur = 0;
                try
                {
                    object tl = Rt.Call(selected, "GetTimelineProperties");
                    if (tl != null)
                    {
                        object p = Rt.Get(tl, "Position");
                        if (p is TimeSpan) pos = ((TimeSpan)p).TotalSeconds;
                        object st = Rt.Get(tl, "StartTime");
                        object en = Rt.Get(tl, "EndTime");
                        double start = st is TimeSpan ? ((TimeSpan)st).TotalSeconds : 0;
                        if (en is TimeSpan) dur = ((TimeSpan)en).TotalSeconds - start;
                        pos = Math.Max(0, pos - start);
                        object updated = Rt.Get(tl, "LastUpdatedTime");
                        if (updated is DateTimeOffset) stamp = ((DateTimeOffset)updated).UtcDateTime.Ticks;
                    }
                }
                catch { }
                // Without a timeline the island used to freeze at 0:00: lyrics never advanced and
                // the seek bar could not be dragged. Keep a local playhead from the moment the
                // title changes and take the duration from NetEase's catalogue.
                bool timeline = dur > 0;
                if (!timeline) dur = EstimatedDuration(title, artist);
                long sampled = DateTime.UtcNow.Ticks;
                if (!timeline) pos = EstimatedPosition(title, artist, playing, dur);
                else pos = ProjectPosition(pos, dur, stamp, sampled, playing, rate);
                long songId = 0;
                if (netease && native != null && !string.IsNullOrWhiteSpace(native.Title) &&
                    string.Equals(native.Title.Trim(),title.Trim(),StringComparison.OrdinalIgnoreCase))
                {
                    songId = native.SongId;
                    // A real local timeline is strictly better than an SMTC timeline-less
                    // estimate, and also avoids mixing two clocks when both exist.
                    if (!timeline || (native.HasTimeline && native.Duration > 0))
                    {
                        pos = native.Position; dur = native.Duration;
                        playing = native.Playing; stamp = native.TimelineTicks;
                        rate = native.Rate > 0 ? native.Rate : rate;
                        timeline = native.HasTimeline && native.Duration > 0;
                    }
                }
                if (optimisticPlaying.HasValue &&
                    (optimisticPlaying.Value == playing || unchecked(Environment.TickCount - optimisticAt) > 900))
                    optimisticPlaying = null;
                if (title != lastLogged || lastLoggedPlaying != playing)
                {
                    lastLogged = title;
                    lastLoggedPlaying = playing;
                    Program.Log("MEDIA " + title + " pos=" + pos.ToString("0.0") + " dur=" + dur.ToString("0.0") + " src=" + src + " playing=" + playing);
                }

                return new MediaInfo
                {
                    Title = title,
                    Artist = artist,
                    Art = art,
                    Playing = playing,
                    Position = pos,
                    Duration = dur,
                    SampleTicks = sampled, TimelineTicks = stamp, Rate = rate, Session = selected, HasTimeline = timeline, SongId = songId,
                    CanSeek = dur > 0 && AllowsSeek(playback), Actions=KeepSkipActions(src, ReadActions(playback)),
                    Source = src
                };
            }
            catch { manager = null; session = null; return activeChoice.Length>0?null:native ?? FromPlayerWindow(null); }
        }

        static List<AppSession> ActiveAudio()
        {
            try { return AppVolume.List(); } catch { return new List<AppSession>(); }
        }

        static bool HasAudio(List<AppSession> active, string process)
        {
            foreach (AppSession a in active)
                if (string.Equals(a.Name, process, StringComparison.OrdinalIgnoreCase) && a.Audible) return true;
            return false;
        }

        static bool IsDouyinSource(string source)
        {
            if (string.IsNullOrEmpty(source)) return false;
            return source.Equals("抖音", StringComparison.OrdinalIgnoreCase) ||
                   source.IndexOf("douyin", StringComparison.OrdinalIgnoreCase) >= 0;
        }


        static bool SessionPlaying(object s)
        {
            try { return Rt.Get(Rt.Call(s, "GetPlaybackInfo"), "PlaybackStatus").ToString() == "Playing"; }
            catch { return false; }
        }


        // 1.0.0: a quick double click must not make a background timer synthesize Space again. One explicit
        // click sends at most one Space; Reconcile only clears the optimistic state so the UI re-reads truth.
        public static bool Reconcile()
        {
            lock (toggleLock)
            {
                if (toggleTarget < 0 || !string.Equals(toggleSource, "抖音", StringComparison.OrdinalIgnoreCase)) return false;
                int now = Environment.TickCount;
                bool inFlight = toggleSentAt != 0 && unchecked(now - toggleSentAt) < 2500;
                if (inFlight) return false;
                bool changed = optimisticPlaying.HasValue;
                optimisticPlaying = null;
                toggleTarget = -1;
                toggleSource = null;
                return changed;
            }
        }

        static string ForegroundProcess()
        {
            try
            {
                IntPtr h = GetForegroundWindow();
                if (h == IntPtr.Zero) return null;
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == 0) return null;
                string name = Proc.Name(pid);
                return name.Length == 0 ? null : name;
            }
            catch { return null; }
        }

        static string SourceOf(object s)
        {
            try { return (string)Rt.Get(s, "SourceAppUserModelId") ?? ""; } catch { return ""; }
        }

        static bool SourceActive(List<AppSession> active, string source)
        {
            if (string.IsNullOrEmpty(source)) return true;
            foreach (AppSession a in active)
            {
                if (string.IsNullOrEmpty(a.Name)) continue;
                if (source.IndexOf(a.Name, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (a.Name.IndexOf(source, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        // Finds the media session belonging to that process, preferring one that is actually playing.
        static object SessionForProcess(string process)
        {
            try
            {
                object list = Rt.Call(manager, "GetSessions");
                object paused = null;
                foreach (object s in (IEnumerable)list)
                {
                    string src = "";
                    try { src = (string)Rt.Get(s, "SourceAppUserModelId") ?? ""; } catch { }
                    if (src.IndexOf(process, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    bool playing = false;
                    try { playing = Rt.Get(Rt.Call(s, "GetPlaybackInfo"), "PlaybackStatus").ToString() == "Playing"; } catch { }
                    if (playing) return s;
                    if (paused == null) paused = s;
                }
                return paused;
            }
            catch { return null; }
        }

        // Finds the exact SMTC session the card is showing, so the button cannot toggle a different player
        // that happens to be Windows' "current" session.
        static object SessionMatchingSource(string source)
        {
            if (manager == null || string.IsNullOrEmpty(source)) return null;
            try
            {
                object list = Rt.Call(manager, "GetSessions");
                object paused = null;
                foreach (object s in (IEnumerable)list)
                {
                    string src = SourceOf(s);
                    if (string.IsNullOrEmpty(src)) continue;
                    bool match = src.IndexOf(source, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 source.IndexOf(src, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!match) continue;
                    if (SessionPlaying(s)) return s;
                    if (paused == null) paused = s;
                }
                return paused;
            }
            catch { return null; }
        }

        static List<string> WindowTitlesForProcess(int pid)
        {
            // Collect every song-looking top-level title, visible windows first. NetEase keeps
            // the real song on its main CEF window but also creates a hidden desktop-lyrics and
            // mini-player window; using one arbitrary window made the title flicker or vanish.
            var visible = new List<string>();
            var hidden = new List<string>();
            try
            {
                EnumWindows(delegate (IntPtr h, IntPtr l)
                {
                    uint id;
                    GetWindowThreadProcessId(h, out id);
                    if ((int)id != pid) return true;
                    var sb = new StringBuilder(512);
                    if (GetWindowText(h, sb, sb.Capacity) <= 0) return true;
                    string text = sb.ToString().Trim();
                    if (text.Length < 3 || text.IndexOf(" - ", StringComparison.Ordinal) <= 0) return true;
                    // Skip Chromium helper surfaces and the desktop-lyrics / mini-player shells.
                    if (text.IndexOf("桌面歌词", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    if (text.IndexOf("迷你播放器", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    foreach (string player in PlayerNames)
                        if (text.Equals(player, StringComparison.OrdinalIgnoreCase)) return true;
                    List<string> bucket = IsWindowVisible(h) ? visible : hidden;
                    if (!bucket.Contains(text)) bucket.Add(text);
                    return visible.Count + hidden.Count < 10;
                }, IntPtr.Zero);
            }
            catch { }
            foreach (string text in hidden)
                if (!visible.Contains(text)) visible.Add(text);
            return visible;
        }

        static void RememberWindowInfo(MediaInfo m, string process)
        {
            if (m == null || string.IsNullOrWhiteSpace(m.Title)) return;
            lock (windowInfoLock)
            {
                lastWindowInfo = new MediaInfo
                {
                    Title = m.Title,
                    Artist = m.Artist,
                    Playing = m.Playing,
                    Art = m.Art,
                    Position = m.Position,
                    Duration = m.Duration,
                    Source = m.Source
                };
                lastWindowProcess = process;
                lastWindowAt = DateTime.Now;
            }
        }

        static MediaInfo WindowFallback(string process, bool playing)
        {
            lock (windowInfoLock)
            {
                if (lastWindowInfo == null || !string.Equals(lastWindowProcess, process, StringComparison.OrdinalIgnoreCase))
                    return null;
                // A three-minute grace period covers CEF repaint/page-transition gaps and a
                // minimized paused track, without keeping a stopped song on screen indefinitely.
                double grace = 180;
                if ((DateTime.Now - lastWindowAt).TotalSeconds > grace) return null;
                return new MediaInfo
                {
                    Title = lastWindowInfo.Title,
                    Artist = lastWindowInfo.Artist,
                    Playing = playing,
                    Art = lastWindowInfo.Art,
                    Position = lastWindowInfo.Position,
                    Duration = lastWindowInfo.Duration,
                    Source = process
                };
            }
        }

        [DllImport("user32.dll")]
        static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);
        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);
        [DllImport("user32.dll")]
        static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr hWnd);

        // A player's main window title is "song - artist" (sometimes with "- NetEase CloudMusic" appended).
        static MediaInfo FromPlayerWindow(List<AppSession> active)
        {
            if (active == null) active = ActiveAudio();
            // One process snapshot for all player names, not one per name: this path runs on every
            // poll while nothing is playing, and the per-name lookup was costing ~80 ms each round.
            Dictionary<string, List<uint>> byName = Proc.ByNameSet(PlayerProcesses);
            foreach (string name in PlayerProcesses.OrderByDescending(p => HasAudio(active, p)))
            {
                List<uint> list = byName.ContainsKey(name) ? byName[name] : new List<uint>();
                bool anyProcess = false;
                foreach (uint pid in list)
                {
                    anyProcess = true;
                    bool playing = WindowPlaying(active, name);
                    var candidates = new List<string>();
                    IntPtr window = Proc.MainWindow(pid);
                    string mainTitle = Proc.WindowTitle(window);
                    if (!string.IsNullOrWhiteSpace(mainTitle) && !candidates.Contains(mainTitle))
                        candidates.Add(mainTitle);

                    // The window title is the cheap path. NetEase can hand back an empty or
                    // generic title while its CEF surface repaints, so enumerate its windows
                    // and prefer the visible one carrying "song - artist".
                    MediaInfo m = null;
                    foreach (string raw in candidates)
                    {
                        m = ParseTitle(raw);
                        if (m != null) break;
                    }
                    if (m == null)
                    {
                        foreach (string raw in WindowTitlesForProcess((int)pid))
                        {
                            m = ParseTitle(raw);
                            if (m != null) break;
                        }
                    }
                    if (m != null)
                    {
                        // NetEase without an SMTC session still has an audio session while it
                        // is actually playing. Use that for the play/pause state instead of
                        // assuming every title means "playing", otherwise the local playhead
                        // keeps advancing after the user pauses the song.
                        m.Playing = playing;
                        m.Source = name;
                        m.SampleTicks = DateTime.UtcNow.Ticks;
                        if (!string.IsNullOrEmpty(mainTitle) && mainTitle.Contains(m.Title))
                        {
                            m.PlayerWindow = window;
                            m.WindowCaption = mainTitle;
                        }
                        // If cloudmusic.elog temporarily lacks a complete snapshot, keep using
                        // the last real NetEase clock for the same song instead of restarting
                        // the local estimate at 0:00 mid-track.
                        bool seeded = false;
                        MediaInfo seed = lastCloud;
                        if (IsNeteaseSource(name) && seed != null && !string.IsNullOrWhiteSpace(seed.Title) &&
                            seed.SampleTicks > 0 && seed.PlayerWindow != IntPtr.Zero && IsWindow(seed.PlayerWindow) &&
                            string.Equals(seed.Title.Trim(), m.Title.Trim(), StringComparison.OrdinalIgnoreCase) &&
                            string.Equals((seed.Artist ?? "").Trim(), (m.Artist ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            long nowTicks = DateTime.UtcNow.Ticks;
                            double seedAge = (nowTicks - seed.SampleTicks) / (double)TimeSpan.TicksPerSecond;
                            if (seedAge >= 0 && seedAge <= 30)
                            {
                                m.SongId = seed.SongId; m.CloudPid = seed.CloudPid;
                                m.PlayerWindow = seed.PlayerWindow; m.WindowCaption = seed.WindowCaption;
                                m.Duration = seed.Duration > 0 ? seed.Duration : m.Duration;
                                m.Position = ProjectPosition(seed.Position, m.Duration, seed.SampleTicks, nowTicks, playing, seed.Rate);
                                m.Rate = seed.Rate; m.TimelineTicks = seed.TimelineTicks;
                                m.HasTimeline = true; m.CanSeek = false; m.Actions = seed.Actions;
                                seeded = true;
                            }
                        }
                        if (!seeded)
                        {
                            m.Position = EstimatedPosition(m.Title, m.Artist, playing, m.Duration);
                            if (m.Duration <= 0) m.Duration = EstimatedDuration(m.Title, m.Artist);
                        }
                        RememberWindowInfo(m, name);
                        return m;
                    }
                }

                if (anyProcess)
                {
                    // The title can disappear for one poll while the client is switching tracks.
                    // Keep the previous song alive briefly instead of blanking the island and
                    // rebuilding the cover on the next poll. This runs after every PID of this
                    // player has been checked so a hidden helper window cannot mask the real song.
                    MediaInfo cached = WindowFallback(name, WindowPlaying(active, name));
                    if (cached != null)
                    {
                        if (cached.Duration <= 0) cached.Duration = EstimatedDuration(cached.Title, cached.Artist);
                        cached.Position = EstimatedPosition(cached.Title, cached.Artist, cached.Playing, cached.Duration);
                        cached.SampleTicks = DateTime.UtcNow.Ticks;
                        return cached;
                    }
                }
            }
            return null;
        }

        static MediaInfo ParseTitle(string raw)
        {
            raw = raw.Trim();
            if (raw.Length == 0) return null;
            foreach (string player in PlayerNames)
            {
                string suffix = " - " + player;
                if (raw.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    raw = raw.Substring(0, raw.Length - suffix.Length).Trim();
            }
            if (raw.Length == 0) return null;
            foreach (string player in PlayerNames)
                if (raw.Equals(player, StringComparison.OrdinalIgnoreCase)) return null;

            string title = raw, artist = "";
            // Some song names contain " - "; the artist is the last segment, not the first.
            int dash = raw.LastIndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0)
            {
                title = raw.Substring(0, dash).Trim();
                artist = raw.Substring(dash + 3).Trim();
            }
            if (title.Length == 0) return null;
            // Pages, radio, helper windows and app chrome, not a song.
            string[] generic = { "私人FM", "每日推荐", "发现音乐", "音乐", "推荐", "正在播放", "迷你播放器", "桌面歌词", "GDI+ Window", "我的音乐", "我喜欢的音乐", "云村", "本地音乐", "播放列表", "Default IME", "MSCTFIME UI", "MSCTFIME", "D3D Window", "Mini Player", "Desktop Lyrics", "cloudmusic" };
            foreach (string g in generic)
                if (title.Equals(g, StringComparison.OrdinalIgnoreCase)) return null;
            foreach (string player in PlayerNames)
                if (title.Equals(player, StringComparison.OrdinalIgnoreCase)) return null;
            if (title.StartsWith("GDI+ Window", StringComparison.OrdinalIgnoreCase)) return null;

            TrackKey(title, artist);
            return new MediaInfo
            {
                Title = title,
                Artist = artist,
                Art = WindowArt(title, artist),
                Playing = true,
                Duration = EstimatedDuration(title, artist)
            };
        }

        // NetEase CloudMusic publishes nothing to Windows without BetterNCM, so the island falls back
        // to its window title. The cover is then looked up by song name on NetEase's own public API,
        // cached on disk, and reused instantly the next time the song plays.
        static readonly Dictionary<string, System.Drawing.Bitmap> windowArt = new Dictionary<string, System.Drawing.Bitmap>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, int> windowArtFailed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> windowArtBusy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly object windowArtLock = new object();

        static readonly Dictionary<string, double> songDurations = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> durationBusy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly object durationLock = new object();
        static string estimateKey;
        static readonly PlaybackClock estimate = new PlaybackClock();
        static double estimateDuration;

        static bool IsNeteaseSource(string source)
        {
            if (string.IsNullOrEmpty(source)) return false;
            return source.IndexOf("cloudmusic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   source.IndexOf("netease", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   source.IndexOf("网易云", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string EstimateKey(string title, string artist)
        {
            return (title ?? "").Trim() + "\t" + (artist ?? "").Trim();
        }

        // Only integrate intervals in which this player was running. TickCount wraps safely.
        internal sealed class PlaybackClock
        {
            int at;
            bool running;
            double seconds;
            public void Reset(double position, bool playing, int now)
            {
                seconds = Math.Max(0, position);
                running = playing;
                at = now;
            }
            public double Read(bool playing, int now, double duration)
            {
                if (running) seconds += unchecked((uint)(now - at)) / 1000.0;
                if (duration > 0 && seconds >= duration)
                {
                    if (playing && running && seconds >= duration + .4) seconds %= duration;
                    else if (!playing) seconds = duration;
                }
                running = playing;
                at = now;
                return duration > 0 ? Math.Min(seconds, duration) : seconds;
            }
        }

        static double EstimatedPosition(string title, string artist, bool playing, double duration)
        {
            string key = EstimateKey(title, artist);
            lock (durationLock)
            {
                int now = Environment.TickCount;
                if (!string.Equals(key, estimateKey, StringComparison.OrdinalIgnoreCase))
                {
                    estimateKey = key;
                    estimate.Reset(0, playing, now);
                    estimateDuration = 0;
                }
                return estimate.Read(playing, now, duration);
            }
        }

        internal static double ProjectPosition(double value, double duration, long stamp, long sampled, bool playing, double rate)
        {
            double age = (sampled - stamp) / (double)TimeSpan.TicksPerSecond;
            if (playing && stamp > 0 && age > 0 && age < 30) value += age * rate;
            value = Math.Max(0, value);
            return duration > 0 ? Math.Min(value, duration) : value;
        }

        static readonly Dictionary<string,int> lastSound = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        static bool WindowPlaying(List<AppSession> active, string source)
        {
            int now = Environment.TickCount, last;
            foreach (AppSession item in active)
            {
                if (!string.Equals(item.Name, source, StringComparison.OrdinalIgnoreCase)) continue;
                if (item.Audible) { lastSound[source] = now; return true; }
                // Silence inside a live stream is not an immediate pause.
                return lastSound.TryGetValue(source, out last) && unchecked((uint)(now-last)) < 850;
            }
            lastSound.Remove(source);
            return false;
        }

        // Between full refreshes check the existing window and audio state only.
        // No process scan, artwork fetch or lyric search on the fast path.
        public static MediaInfo PollPlayback(MediaInfo prior)
        {
            lock (pollLock)
            {
                if (prior != null && prior.CloudPid != 0) return ReadCloud() ?? ReadMedia();
                if (prior == null || prior.Session != null || prior.PlayerWindow == IntPtr.Zero ||
                    Proc.WindowTitle(prior.PlayerWindow) != prior.WindowCaption) return ReadMedia();
                bool playing = WindowPlaying(ActiveAudio(), prior.Source);
                return new MediaInfo {
                    Title = prior.Title, Artist = prior.Artist, Source = prior.Source, Art = prior.Art,
                    Duration = prior.Duration, Playing = playing, PlayerWindow = prior.PlayerWindow,
                    WindowCaption = prior.WindowCaption, SampleTicks = DateTime.UtcNow.Ticks,
                    Actions = prior.Actions, SkipSession = prior.SkipSession, SkipStamp = prior.SkipStamp,
                    Position = EstimatedPosition(prior.Title, prior.Artist, playing, prior.Duration)
                };
            }
        }

        internal static bool Calibrate(MediaInfo card, double seconds)
        {
            if (!card.IsEstimate || !(card.Duration > 0) || double.IsNaN(seconds) || seconds < 0 || seconds > card.Duration) return false;
            PinPlayer(card);
            lock (durationLock)
            {
                if (!string.Equals(EstimateKey(card.Title, card.Artist), estimateKey, StringComparison.OrdinalIgnoreCase)) return false;
                estimate.Reset(seconds, card.Playing, Environment.TickCount);
                return true;
            }
        }

        static void SetEstimatedPosition(MediaInfo card, double seconds)
        {
            lock (durationLock)
            {
                if (string.Equals(EstimateKey(card.Title, card.Artist), estimateKey, StringComparison.OrdinalIgnoreCase))
                    estimate.Reset(seconds, card.Playing, Environment.TickCount);
            }
        }

        static double EstimatedDuration(string title, string artist)
        {
            string key = EstimateKey(title, artist);
            lock (durationLock)
            {
                double d;
                if (songDurations.TryGetValue(key, out d)) return d;
                if (string.Equals(key, estimateKey, StringComparison.OrdinalIgnoreCase) && estimateDuration > 0)
                    return estimateDuration;
            }
            EnsureDuration(title, artist);
            return 0;
        }

        static void RememberDuration(string title, string artist, double seconds)
        {
            if (seconds <= 0) return;
            string key = EstimateKey(title, artist);
            lock (durationLock)
            {
                songDurations[key] = seconds;
                if (string.Equals(key, estimateKey, StringComparison.OrdinalIgnoreCase)) estimateDuration = seconds;
            }
        }

        static void EnsureDuration(string title, string artist)
        {
            string key = EstimateKey(title, artist);
            if (key.Trim().Length == 0) return;
            lock (durationLock)
            {
                if (songDurations.ContainsKey(key) || !durationBusy.Add(key)) return;
            }
            Task.Run(delegate
            {
                try
                {
                    var ser = new System.Web.Script.Serialization.JavaScriptSerializer();
                    string q = (title + " " + (artist ?? "")).Trim();
                    string body = "s=" + Uri.EscapeDataString(q) + "&type=1&limit=5&offset=0";
                    foreach (string endpoint in new[]
                    {
                        "https://music.163.com/api/search/get/web",
                        "https://music.163.com/api/cloudsearch/pc",
                        "https://music.163.com/api/search/get/"
                    })
                    {
                        string json = HttpText(endpoint + (endpoint.Contains("?") ? "&" : "?") + body);
                        List<object> songs = ParseSongs(json, ser);
                        if (songs == null || songs.Count == 0) continue;
                        foreach (object item in songs)
                        {
                            var song = item as Dictionary<string, object>;
                            if (song == null || !song.ContainsKey("id")) continue;
                            string name = song.ContainsKey("name") ? Convert.ToString(song["name"]) : "";
                            if (!string.Equals((name ?? "").Trim(), (title ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                                continue;
                            object dv;
                            long ms = 0;
                            if (song.TryGetValue("duration", out dv) || song.TryGetValue("dt", out dv))
                            {
                                try { ms = Convert.ToInt64(dv, System.Globalization.CultureInfo.InvariantCulture); } catch { }
                            }
                            if (ms > 0)
                            {
                                RememberDuration(title, artist, ms / 1000.0);
                                Program.Log("DURATION " + title + " = " + (ms / 1000.0).ToString("0.0"));
                                return;
                            }
                        }
                    }
                }
                catch (Exception ex) { Program.Log("DURATION miss " + title + " " + ex.Message); }
                finally { lock (durationLock) durationBusy.Remove(key); }
            });
        }

        internal static System.Drawing.Bitmap WindowArt(string title, string artist, long songId = 0)
        {
            string key = songId>0 ? "netease:" + songId : title + "\t" + artist;
            lock (windowArtLock)
            {
                System.Drawing.Bitmap hit;
                if (windowArt.TryGetValue(key, out hit)) return hit;
                int failedAt;
                if (windowArtFailed.TryGetValue(key, out failedAt) && unchecked(Environment.TickCount - failedAt) < 30000) return null;
                if(windowArtBusy.Count>=8 || !windowArtBusy.Add(key))return null;
            }
            int epoch=MediaCache.Version;
            Task.Run(async delegate{
                await MediaCache.Workers.WaitAsync().ConfigureAwait(false);
                try{
                    if(epoch!=MediaCache.Version)return;
                    var bytes=MediaCache.Read(key,".jpg");
                    if(bytes!=null)try{StoreCover(epoch,key,bytes,false);return;}catch{}
                    FetchWindowArt(key,title,artist,songId,epoch);
                }finally{MediaCache.Workers.Release();}
            });
            return null;
        }

        internal static void RetryCover(string title,string artist,long songId)
        {
            lock(windowArtLock){
                windowArtFailed.Remove(title+"\t"+artist);
                windowArtFailed.Remove("netease:"+songId);
            }
            WindowArt(title,artist,songId);
        }
        internal static void ClearCovers()
        {
            lock(windowArtLock){windowArt.Clear();windowArtFailed.Clear();windowArtBusy.Clear();artKey=null;art=null;}
        }
        static void StoreCover(int epoch,string key,byte[] bytes,bool save)
        {
            using(var ms=new MemoryStream(bytes))
            using(var img=System.Drawing.Image.FromStream(ms)){
                if((long)img.Width*img.Height>16000000)throw new InvalidDataException();
                double scale=Math.Min(1,600d/Math.Max(img.Width,img.Height));
                var bmp=new System.Drawing.Bitmap(img,Math.Max(1,(int)(img.Width*scale)),Math.Max(1,(int)(img.Height*scale)));
                lock(windowArtLock){
                    if(epoch!=MediaCache.Version){bmp.Dispose();return;}
                    // Displayed cards may still reference a replaced image.
                    if(windowArt.Count>=60)windowArt.Remove(windowArt.Keys.First());
                    windowArt[key]=bmp;
                    windowArtBusy.Remove(key);
                }
                if(save)MediaCache.Write(epoch,key,".jpg",bytes);
            }
        }

        static string HttpText(string url)
        {
            var bytes=HttpBytes(url,1048576);
            return bytes==null?null:Encoding.UTF8.GetString(bytes);
        }
        static byte[] HttpBytes(string url,int limit=4194304)
        {
            if(!SetCfg.GetBool("online-covers",SetCfg.GetBool("online-lyrics",true)))return null;
            try{
                if(url.StartsWith("http://",StringComparison.OrdinalIgnoreCase))url="https://"+url.Substring(7);
                if(!url.StartsWith("https://",StringComparison.OrdinalIgnoreCase))return null;
                var req=(HttpWebRequest)WebRequest.Create(url);
                req.UserAgent="VineDock/"+OnlineUpdate.CurrentVersion();
                req.Referer="https://music.163.com/";
                req.Timeout=req.ReadWriteTimeout=6000;
                req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
                using(var res=req.GetResponse())
                using(var input=res.GetResponseStream())
                using(var output=new MemoryStream()){
                    OnlineUpdate.CopyBounded(input,output,limit,null);
                    return output.ToArray();
                }
            }catch(Exception ex){Program.Log("Cover request: "+ex.GetType().Name);return null;}
        }

        static string CoverNorm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return Regex.Replace(s, "[\\s\\p{P}\\p{S}]", "").ToLowerInvariant();
        }

        static string ItunesCover(string title, string artist)
        {
            try
            {
                string q = (title + " " + (artist ?? "")).Trim();
                string json = HttpText("https://itunes.apple.com/search?term=" + Uri.EscapeDataString(q) + "&entity=song&limit=5&country=CN");
                if (string.IsNullOrEmpty(json)) return null;
                var ser = new System.Web.Script.Serialization.JavaScriptSerializer();
                var root = ser.Deserialize<Dictionary<string, object>>(json);
                object rObj;
                if (root == null || !root.TryGetValue("results", out rObj)) return null;
                var rows = rObj as object[];
                if (rows == null) return null;
                foreach (object row in rows)
                {
                    var d = row as Dictionary<string, object>;
                    if (d == null || !d.ContainsKey("artworkUrl100")) continue;
                    string art = Convert.ToString(d["artworkUrl100"]);
                    if (string.IsNullOrEmpty(art)) continue;
                    string track = d.ContainsKey("trackName") ? Convert.ToString(d["trackName"]) : "";
                    string singer = d.ContainsKey("artistName") ? Convert.ToString(d["artistName"]) : "";
                    // Blindly taking the first result produced a fixed, unrelated cover for
                    // Chinese songs. Only accept a result that actually matches this track.
                    string nt = CoverNorm(title), na = CoverNorm(artist);
                    string tt = CoverNorm(track), ta = CoverNorm(singer);
                    if (nt.Length == 0 || tt.Length == 0) continue;
                    bool titleOk = tt == nt || tt.Contains(nt) || nt.Contains(tt);
                    bool artistOk = na.Length == 0 || ta.Length == 0 || ta.Contains(na) || na.Contains(ta);
                    if (!titleOk || !artistOk) continue;
                    return art.Replace("100x100bb", "600x600bb");
                }
            }
            catch (Exception ex) { Program.Log("ART itunes " + ex.Message); }
            return null;
        }

        static void FetchWindowArt(string key, string title, string artist, long songId,int epoch)
        {
            try
            {
                string q = (title + " " + (artist ?? "")).Trim();
                var ser = new System.Web.Script.Serialization.JavaScriptSerializer();
                List<object> songs = null;
                // Try both the old and the cloudsearch endpoints, with and without the artist.
                // A known native song ID selects the exact edition without a title search.
                if (songId <= 0) foreach (string query in new[] { q, title })
                {
                    if (string.IsNullOrWhiteSpace(query)) continue;
                    string body = "s=" + Uri.EscapeDataString(query) + "&type=1&limit=5&offset=0";
                    foreach (string endpoint in new[]
                    {
                        "https://music.163.com/api/search/get/",
                        "https://music.163.com/api/search/get/web",
                        "https://music.163.com/api/cloudsearch/pc"
                    })
                    {
                        string json = HttpText(endpoint + (endpoint.Contains("?") ? "&" : "?") + body);
                        songs = ParseSongs(json, ser);
                        if (songs != null && songs.Count > 0) break;
                    }
                    if (songs != null && songs.Count > 0) break;
                }

                long id = songId, albumId = 0;
                string cover = null, best = null;
                int bestScore = -1;
                string wantTitle = CoverNorm(title), wantArtist = CoverNorm(artist);
                if (songs != null)
                {
                    foreach (object item in songs)
                    {
                        var song = item as Dictionary<string, object>;
                        if (song == null || !song.ContainsKey("id")) continue;
                        string name = song.ContainsKey("name") ? Convert.ToString(song["name"]) : "";
                        string albumPic = "";
                        var album = (song.ContainsKey("album") ? song["album"] as Dictionary<string, object> : null)
                            ?? (song.ContainsKey("al") ? song["al"] as Dictionary<string, object> : null);
                        if (album != null)
                        {
                            // The search endpoint often returns only picId/blurPicUrl; the detail
                            // endpoint below has the real album.picUrl. Accept either so the cover
                            // is not dropped before the detail lookup runs.
                            if (album.ContainsKey("picUrl")) albumPic = Convert.ToString(album["picUrl"]);
                            else if (album.ContainsKey("blurPicUrl")) albumPic = Convert.ToString(album["blurPicUrl"]);
                        }

                        // Prefer the real track over the first search hit (e.g. "泪桥（钢琴版）"
                        // comes before 伍佰's "泪桥"). Score title and artist instead of taking
                        // whichever result the search API happened to put first.
                        int score = 0;
                        string gotTitle = CoverNorm(name);
                        if (gotTitle.Length > 0 && wantTitle.Length > 0)
                        {
                            if (gotTitle == wantTitle) score += 100;
                            else if (gotTitle.Contains(wantTitle) || wantTitle.Contains(gotTitle)) score += 40;
                        }
                        bool artistOk = false;
                        var artistList = (song.ContainsKey("artists") ? song["artists"] as IEnumerable : null)
                            ?? (song.ContainsKey("ar") ? song["ar"] as IEnumerable : null);
                        if (artistList != null && wantArtist.Length > 0)
                        {
                            foreach (object artistObj in artistList)
                            {
                                var ar = artistObj as Dictionary<string, object>;
                                string gotArtist = ar == null || !ar.ContainsKey("name") ? "" : Convert.ToString(ar["name"]);
                                string norm = CoverNorm(gotArtist);
                                if (norm.Length > 0 && (norm == wantArtist || norm.Contains(wantArtist) || wantArtist.Contains(norm)))
                                {
                                    artistOk = true;
                                    break;
                                }
                            }
                        }
                        if (artistOk) score += 60;

                        if (score > bestScore)
                        {
                            long candidateId;
                            try { candidateId = Convert.ToInt64(song["id"]); } catch { continue; }
                            bestScore = score;
                            best = name;
                            id = candidateId;
                            cover = albumPic;
                            if (album != null && album.ContainsKey("id"))
                            {
                                try { albumId = Convert.ToInt64(album["id"]); } catch { }
                            }
                            object dv;
                            long ms = 0;
                            if (song.TryGetValue("duration", out dv) || song.TryGetValue("dt", out dv))
                            {
                                try { ms = Convert.ToInt64(dv, System.Globalization.CultureInfo.InvariantCulture); } catch { }
                            }
                            if (ms > 0) RememberDuration(title, artist, ms / 1000.0);
                        }
                    }
                }

                if (id > 0)
                {
                    // Always take the album object from the song-detail response. The search
                    // endpoints sometimes expose a generic artist silhouette as album.picUrl;
                    // the detail endpoint has the real album.picUrl. Parsing JSON also avoids
                    // matching the nested album.artist.picUrl by accident.
                    string detail = HttpText("https://music.163.com/api/song/detail/?id=" + id + "&ids=[" + id + "]");
                    if (!string.IsNullOrEmpty(detail))
                    {
                        try
                        {
                            var root = ser.Deserialize<Dictionary<string, object>>(detail);
                            object songsObj;
                            if (root != null && root.TryGetValue("songs", out songsObj))
                            {
                                var rows = songsObj as object[];
                                if (rows == null && songsObj is IEnumerable)
                                {
                                    var list = new List<object>();
                                    foreach (object o in (IEnumerable)songsObj) list.Add(o);
                                    rows = list.ToArray();
                                }
                                if (rows != null && rows.Length > 0)
                                {
                                    var song = rows[0] as Dictionary<string, object>;
                                    var album = song == null ? null :
                                        (song.ContainsKey("album") ? song["album"] as Dictionary<string, object> : null)
                                        ?? (song.ContainsKey("al") ? song["al"] as Dictionary<string, object> : null);
                                    if (album != null)
                                    {
                                        if (album.ContainsKey("picUrl")) cover = Convert.ToString(album["picUrl"]);
                                        else if (album.ContainsKey("blurPicUrl")) cover = Convert.ToString(album["blurPicUrl"]);
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                }
                if (string.IsNullOrEmpty(cover) && albumId > 0)
                {
                    string albumJson = HttpText("https://music.163.com/api/album/" + albumId);
                    if (!string.IsNullOrEmpty(albumJson))
                    {
                        var am = Regex.Match(albumJson, "\"album\"\\s*:\\s*\\{.*?\"(?:picUrl|blurPicUrl)\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Singleline);
                        if (am.Success) cover = am.Groups[1].Value;
                    }
                }
                if (string.IsNullOrEmpty(cover))
                {
                    cover = ItunesCover(title, artist);
                    best = "iTunes";
                }
                if (string.IsNullOrEmpty(cover)) throw new Exception("no cover");
                if (cover.StartsWith("//", StringComparison.Ordinal)) cover = "https:" + cover;

                string url = cover;
                if (cover.IndexOf("music.126.net", StringComparison.OrdinalIgnoreCase) >= 0)
                    url = cover + (cover.Contains("?") ? "&" : "?") + "param=300y300";
                byte[] bytes = HttpBytes(url);
                if (bytes == null || bytes.Length == 0) throw new Exception("cover download failed");
                StoreCover(epoch,key,bytes,true);
            }
            catch (Exception ex)
            {
                lock (windowArtLock)
                {
                    if(epoch!=MediaCache.Version)return;
                    if(windowArtFailed.Count>=128)windowArtFailed.Remove(windowArtFailed.Keys.First());
                    windowArtBusy.Remove(key);
                    windowArtFailed[key] = Environment.TickCount;
                }
                Program.Log("ART miss " + title + " (" + ex.Message + ")");
            }
        }

        static List<object> ParseSongs(string json, System.Web.Script.Serialization.JavaScriptSerializer ser)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var root = ser.Deserialize<Dictionary<string, object>>(json);
                object rObj;
                var r = root != null && root.TryGetValue("result", out rObj) ? rObj as Dictionary<string, object> : null;
                object sObj;
                if (r == null || !r.TryGetValue("songs", out sObj) || sObj == null) return null;
                var arr = sObj as object[];
                if (arr != null) return new List<object>(arr);
                var seq = sObj as System.Collections.IEnumerable;
                if (seq == null) return null;
                var list = new List<object>();
                foreach (object o in seq) list.Add(o);
                return list;
            }
            catch { return null; }
        }


        static string artKey;
        static int artTryAt;
        static string lastLogged;
        static bool? lastLoggedPlaying;
        static System.Drawing.Bitmap art;

        static System.Drawing.Bitmap LoadArt(object props)
        {
            try
            {
                object thumb = Rt.Get(props, "Thumbnail");
                if (thumb == null) return null;
                object ras = Rt.CallAsync(thumb, "OpenReadAsync");
                if (ras == null) return null;
                Type ext = Type.GetType("System.IO.WindowsRuntimeStreamExtensions, System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
                var m = ext.GetMethods().First(x => x.Name == "AsStreamForRead" && x.GetParameters().Length == 1);
                using (var st = (Stream)m.Invoke(null, new[] { ras }))
                using (var ms = new MemoryStream())
                {
                    st.CopyTo(ms);
                    if (ms.Length == 0) return null;
                    ms.Position = 0;
                    using (var img = System.Drawing.Image.FromStream(ms))
                        return new System.Drawing.Bitmap(img);
                }
            }
            catch { return null; }
        }

        static readonly object playbackLock = new object();
        static int playbackSerial;
        public static void SetIslandPlayback(MediaInfo card, bool play)
        {
            if (!AllowsCard(card)) return;
            PinPlayer(card);
            if (card.Session == null)
            {
                if (card.CloudPid != 0)
                {
                    if (!CloudPlayback.Command(card, "play")) Program.Log("Music: local play command unavailable");
                    return;
                }
                if (IsNeteaseSource(card.Source)) SendMediaPlayPauseKey();
                else TogglePlayPause(card.Source, !play);
                return;
            }
            int serial = System.Threading.Interlocked.Increment(ref playbackSerial);
            Task.Run(delegate
            {
                lock (playbackLock)
                {
                    if (serial != playbackSerial || !AllowsCard(card)) return;
                    try
                    {
                        object s = card.Session;
                        if (SourceOf(s) != card.Source) return;
                        object playback = Rt.Call(s, "GetPlaybackInfo");
                        object controls = Rt.Get(playback, "Controls");
                        string method = play ? "TryPlayAsync" : "TryPauseAsync";
                        if (!(bool)Rt.Get(controls, play ? "IsPlayEnabled" : "IsPauseEnabled"))
                        {
                            if (!(bool)Rt.Get(controls, "IsPlayPauseToggleEnabled") || SessionPlaying(s) == play) return;
                            method = "TryTogglePlayPauseAsync";
                        }
                        if (serial == playbackSerial) Rt.CallTimed(s, method, 900);
                    }
                    catch (Exception ex) { Program.Log(ex); }
                }
            });
        }

        public static void TogglePlayPause() { TogglePlayPause(null, DisplayPlaying); }

        public static void TogglePlayPause(string source) { TogglePlayPause(source, DisplayPlaying); }

        public static void TogglePlayPause(string source, bool shownPlaying)
        {
            if(activeChoice.Length>0){
                var current=Feed.Media;
                if(AllowsCard(current) && (source==null || current.Source==source))SetIslandPlayback(current,!shownPlaying);
                return;
            }
            bool target = !shownPlaying;
            // The button follows whatever source is on the card. Resolve that exact session; using the
            // system-wide "current" session is what made the island pause a background song instead.
            string src = source ?? (Feed.Media == null ? null : Feed.Media.Source);
            int now = Environment.TickCount;
            lastToggleSource = src;
            lastToggleAt = now;
            optimisticPlaying = target;
            optimisticAt = now;
            if (!IsDouyinSource(src))
            {
                // Never fall back to Windows' "current" session for a player we could not match:
                // that session may belong to another app, which is what made NetEase's button do
                // nothing while another background player was toggled.
                object targetSession = SessionMatchingSource(src);
                if (targetSession == null && !IsNeteaseSource(src)) targetSession = session;
                if (targetSession != null)
                {
                    Task.Run(() => { try { Rt.Call(targetSession, "TryTogglePlayPauseAsync"); } catch { } });
                    return;
                }
                // NetEase without an SMTC session has no callable session. Sending its own
                // Ctrl+Alt+P default did not reach the player on this machine, so use the
                // Windows media key: the shell routes it to the active media app.
                if (IsNeteaseSource(src))
                {
                    SendMediaPlayPauseKey();
                    return;
                }
                Fire("TryTogglePlayPauseAsync");
                return;
            }

            // One click sends exactly one Space. Retrying after the player had already reacted was
            // what made fast clicking leave the icon and the video in opposite states.
            lock (toggleLock)
            {
                toggleTarget = -1;
                toggleSource = src;
                toggleSentAt = now;
            }
            if (!SendSpaceToDouyin())
            {
                optimisticPlaying = null;
                optimisticAt = 0;
            }
        }

        static void SendMediaPlayPauseKey()
        {
            Task.Run(delegate
            {
                try
                {
                    NativeMethods.keybd_event(0xB3, 0, 0, UIntPtr.Zero); // VK_MEDIA_PLAY_PAUSE (user click only)
                    System.Threading.Thread.Sleep(40);
                    NativeMethods.keybd_event(0xB3, 0, 2, UIntPtr.Zero); // KEYEVENTF_KEYUP
                }
                catch { }
            });
        }

        // 1.0.0: never steal the foreground, attach input queues or switch Z-order for a background player.
        // Foreground Douyin gets one explicit Space; a background Douyin gets a window message with no focus
        // change and no OS input queue injection, so the user's desktop/game front stays untouched.
        static bool SendSpaceToDouyin()
        {
            try
            {
                IntPtr previous = GetForegroundWindow();
                if (string.Equals(ForegroundProcess(), "douyin", StringComparison.OrdinalIgnoreCase))
                {
                    NativeMethods.keybd_event(0x20, 0, 0, UIntPtr.Zero);
                    NativeMethods.keybd_event(0x20, 0, 2, UIntPtr.Zero); // KEYEVENTF_KEYUP
                    return true;
                }
                foreach (uint dpid in Proc.ByName("douyin"))
                {
                    IntPtr h = Proc.MainWindow(dpid);
                    if (h == IntPtr.Zero) continue;
                    PostMessage(h, 0x0100, new IntPtr(0x20), new IntPtr(1)); // WM_KEYDOWN VK_SPACE
                    PostMessage(h, 0x0101, new IntPtr(0x20), new IntPtr(unchecked((int)0xC0000001))); // WM_KEYUP
                    Program.Log("DOUYIN background space posted target=" + h + " foreground=" + previous);
                    return true;
                }
            }
            catch { }
            return false;
        }
        internal static bool RecentSkip(int now,int stamp) { return unchecked((uint)(now-stamp)) < 2000u; }

        public static void SkipIsland(MediaInfo card, bool next, Action<bool> completed = null)
        {
            PinPlayer(card);
            Task.Run(delegate {
                bool ok = false;
                try {
                    if(!AllowsCard(card)) return;
                    if(card.CloudPid!=0) { ok=CloudPlayback.Command(card,next?"next":"prev"); return; }
                    MusicAction action=next?MusicAction.Next:MusicAction.Previous;
                    if(!card.Supports(action)) return;
                    object target=SkipTarget(card);
                    if(target==null || manager==null) return;
                    // Never send a stale transport request to a replacement process or tab.
                    foreach(object current in (IEnumerable)Rt.Call(manager,"GetSessions")) {
                        if(!object.ReferenceEquals(target,current) || !SameMusicPlayerSource(SourceOf(current),card.Source)) continue;
                        if((ReadActions(Rt.Call(current,"GetPlaybackInfo")) & action)==0) return;
                        ok=object.Equals(true,Rt.CallTimed(current,next?"TrySkipNextAsync":"TrySkipPreviousAsync",1000));
                        return;
                    }
                } catch(Exception e) { Program.Log(e); }
                finally { if(completed!=null) completed(ok); }
            });
        }

        internal static object SkipTarget(MediaInfo card)
        {
            return card == null ? null : (card.Session ?? (RecentSkip(Environment.TickCount,card.SkipStamp) ? card.SkipSession : null));
        }
        public static void Next() { FireForCard("TrySkipNextAsync"); }
        public static void Previous() { FireForCard("TrySkipPreviousAsync"); }

        static MusicAction ReadActions(object playback)
        {
            // Read once per session sample off the UI thread. Play/Pause false is respected as-is;
            // Previous/Next go through KeepSkipActions because players briefly disable them while a
            // newly skipped track is still loading (which made those two buttons vanish on screen).
            try
            {
                object c=Rt.Get(playback,"Controls");
                if(c==null) return MusicAction.None;
                MusicAction actions=MusicAction.None;
                bool toggle=(bool)Rt.Get(c,"IsPlayPauseToggleEnabled");
                if(toggle || (bool)Rt.Get(c,"IsPlayEnabled")) actions|=MusicAction.Play;
                if(toggle || (bool)Rt.Get(c,"IsPauseEnabled")) actions|=MusicAction.Pause;
                if((bool)Rt.Get(c,"IsPreviousEnabled")) actions|=MusicAction.Previous;
                if((bool)Rt.Get(c,"IsNextEnabled")) actions|=MusicAction.Next;
                return actions;
            }
            catch { return MusicAction.None; }
        }

        const MusicAction SkipActions = MusicAction.Previous | MusicAction.Next;
        static readonly object skipCacheGate = new object();
        static readonly Dictionary<string, MusicAction> skipCapability = new Dictionary<string, MusicAction>(StringComparer.OrdinalIgnoreCase);

        static bool IsKnownMusicPlayerSource(string source)
        {
            if (string.IsNullOrEmpty(source)) return false;
            string[] names = { "cloudmusic", "netease", "网易云", "qqmusic", "qq音乐", "kugou", "酷狗", "kuwo", "酷我",
                               "spotify", "migu", "咪咕", "qishui", "汽水音乐", "itunes", "applemusic", "zunemusic" };
            foreach (string name in names)
                if (source.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        internal static bool SameMusicPlayerSource(string liveSource, string fallbackSource)
        {
            if (string.IsNullOrEmpty(liveSource) || string.IsNullOrEmpty(fallbackSource)) return false;
            if (string.Equals(liveSource, fallbackSource, StringComparison.OrdinalIgnoreCase)) return true;
            if (IsNeteaseSource(liveSource) && IsNeteaseSource(fallbackSource)) return true;
            return liveSource.IndexOf(fallbackSource, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   fallbackSource.IndexOf(liveSource, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Keep the layout stable only during brief gaps in player capabilities.
        static readonly Dictionary<string,int> skipSeen = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        internal static MusicAction KeepSkipActions(string source,MusicAction actions)
        {
            if(string.IsNullOrWhiteSpace(source)) return actions;
            lock(skipCacheGate) {
                int stamp,now=Environment.TickCount;
                MusicAction actual=actions & SkipActions;
                if(skipSeen.Count>=64 && !skipSeen.ContainsKey(source)) { skipSeen.Clear(); skipCapability.Clear(); }
                if(actual!=MusicAction.None) {
                    skipSeen[source]=now;
                    skipCapability[source]=actual;
                    return actions;
                }
                if(!skipSeen.TryGetValue(source,out stamp) && IsKnownMusicPlayerSource(source)) {
                    skipSeen[source]=stamp=now;
                    skipCapability[source]=SkipActions;
                }
                MusicAction prior;
                if(skipCapability.TryGetValue(source,out prior) && RecentSkip(now,stamp)) return actions|prior;
                return actions;
            }
        }

        static bool AllowsSeek(object playback)
        {
            try { return (bool)Rt.Get(Rt.Get(playback, "Controls"), "IsPlaybackPositionEnabled"); }
            catch { return false; }
        }

        internal static long SeekTicks(double seconds, double duration, TimeSpan start, TimeSpan min, TimeSpan max)
        {
            long value = checked(start.Ticks + (long)Math.Round(Math.Max(0, Math.Min(seconds, duration)) * TimeSpan.TicksPerSecond));
            return max > min ? Math.Max(min.Ticks, Math.Min(max.Ticks, value)) : value;
        }

        static readonly object seekLock = new object();
        static int seekVersion;

        // Keep the command bound to the session displayed when the gesture began.
        public static void Seek(MediaInfo card, double seconds, Action<double?> finished)
        {
            if (!AllowsCard(card) || !card.CanSeek || card.Session == null || !(card.Duration > 0) ||
                IsDouyinSource(card.Source) || double.IsNaN(seconds) || double.IsInfinity(seconds))
            {
                if (finished != null) finished(null);
                return;
            }
            PinPlayer(card);
            int version = System.Threading.Interlocked.Increment(ref seekVersion);
            Task.Run(delegate
            {
                double? result = null;
                try
                {
                    lock (seekLock)
                    {
                        if (version == seekVersion) result = SeekSession(card, seconds, version);
                    }
                }
                catch { }
                if (finished != null) finished(result);
            });
        }

        static double? SeekSession(MediaInfo card, double seconds, int version)
        {
            object s = card.Session;
            if (SourceOf(s) != card.Source || !AllowsSeek(Rt.Call(s, "GetPlaybackInfo"))) return null;
            object props = Rt.CallTimed(s, "TryGetMediaPropertiesAsync", 800);
            if (props == null || (string)Rt.Get(props, "Title") != card.Title ||
                ((string)Rt.Get(props, "Artist") ?? "") != (card.Artist ?? "")) return null;

            object timeline = Rt.Call(s, "GetTimelineProperties");
            TimeSpan start = (TimeSpan)Rt.Get(timeline, "StartTime");
            TimeSpan end = (TimeSpan)Rt.Get(timeline, "EndTime");
            double duration = end > start ? (end - start).TotalSeconds : card.Duration;
            long ticks = SeekTicks(seconds, duration, start, (TimeSpan)Rt.Get(timeline, "MinSeekTime"),
                                  (TimeSpan)Rt.Get(timeline, "MaxSeekTime"));
            if (version != seekVersion || !(bool)Rt.CallTimed(s, "TryChangePlaybackPositionAsync", 1500, ticks))
                return null;
            double actual = (ticks - start.Ticks) / (double)TimeSpan.TicksPerSecond;
            if (!card.HasTimeline) SetEstimatedPosition(card, actual);
            return actual;
        }

        static void FireForCard(string method)
        {
            if(activeChoice.Length>0){
                if(AllowsCard(Feed.Media))SkipIsland(Feed.Media,method=="TrySkipNextAsync");
                return;
            }
            string src = Feed.Media == null ? null : Feed.Media.Source;
            object s = IsDouyinSource(src) ? null : (SessionMatchingSource(src) ?? session);
            if (s != null) { Task.Run(() => { try { Rt.Call(s, method); } catch { } }); return; }
            Fire(method);
        }

        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        static void Fire(string method)
        {
            object s = session;
            if (s != null) { Task.Run(() => { try { Rt.Call(s, method); } catch { } }); return; }

            // No SMTC session (the player only exposes its window title): use the system-wide media keys.
            byte key = method == "TrySkipNextAsync" ? (byte)0xB0 : method == "TrySkipPreviousAsync" ? (byte)0xB1 : (byte)0xB3;
            try
            {
                NativeMethods.keybd_event(key, 0, 0, UIntPtr.Zero);
                NativeMethods.keybd_event(key, 0, 2, UIntPtr.Zero); // KEYEVENTF_KEYUP
            }
            catch { }
        }
    }
}
