// Chromium web apps ("Install as app" in Brave, Edge or Chrome). Each one is its own app in Windows: it has an AppUserModelID
// like "Brave._crx_<id>" (its Start-menu / AppsFolder entry) and its windows carry that same id, so a running web app can be
// told apart from the browser and from other web apps even though they all run in brave.exe or msedge.exe.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace VineDock
{
    static class Pwa
    {
        internal const string AppsFolder = @"shell:AppsFolder\";

        // True for the AppsFolder id of a Chromium web app.
        public static bool IsWebAppId(string id)
        {
            if (id == null) return false;
            if (id.IndexOf("._crx_", StringComparison.OrdinalIgnoreCase) > 0) return true;
            // Chromium --app=URL windows and other web-app flavours: "<Browser>._<app name>" (e.g. "Chrome._https_www.youtube.com")
            // Also "<Browser>.<host>_<path>" (e.g. "Brave.www.youtube.com_/"): the browser's own window id is just "<Browser>".
            if (id.IndexOfAny(new[] { '!', '\\' }) >= 0) return false;
            int dot = id.IndexOf('.');
            if (dot <= 0 || dot >= id.Length - 1) return false;
            if (id.StartsWith("Microsoft.Edge.", StringComparison.OrdinalIgnoreCase)) return true;
            string b = id.Substring(0, dot);
            return b.StartsWith("Brave", StringComparison.OrdinalIgnoreCase) || b.StartsWith("Chrome", StringComparison.OrdinalIgnoreCase)
                || b.StartsWith("MSEdge", StringComparison.OrdinalIgnoreCase) || b.StartsWith("Chromium", StringComparison.OrdinalIgnoreCase) || b.Equals("Safari", StringComparison.OrdinalIgnoreCase)
                || b.StartsWith("Vivaldi", StringComparison.OrdinalIgnoreCase) || b.StartsWith("Opera", StringComparison.OrdinalIgnoreCase);
        }

        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] static extern IntPtr GetClassLongPtr(IntPtr hwnd, int index);

        // The icon the window itself carries (Chromium sets the web app's icon on its window), as a bitmap, or null.
        public static Bitmap WindowIcon(IntPtr hwnd)
        {
            try
            {
                IntPtr h = IntPtr.Zero;
                foreach (IntPtr which in new[] { (IntPtr)1, (IntPtr)2 }) // ICON_BIG, ICON_SMALL
                {
                    SendMessageTimeout(hwnd, 0x7F, which, IntPtr.Zero, 2, 200, out h); // WM_GETICON
                    if (h != IntPtr.Zero) break;
                }
                if (h == IntPtr.Zero) h = GetClassLongPtr(hwnd, -14); // GCL_HICON
                if (h == IntPtr.Zero) return null;
                using (Icon ico = Icon.FromHandle(h)) return new Bitmap(ico.ToBitmap());
            }
            catch { return null; }
        }

        public static string TargetFor(string aumid) { return AppsFolder + aumid; }

        // The same web app: equal ids, or one is the other plus a ".<profile>" style suffix.
        public static bool SameApp(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
            return a.StartsWith(b + ".", StringComparison.OrdinalIgnoreCase) || b.StartsWith(a + ".", StringComparison.OrdinalIgnoreCase);
        }

        // The id inside "shell:AppsFolder\<id>", or null for any other target.
        public static string IdOfTarget(string target)
        {
            if (target == null || !target.StartsWith(AppsFolder, StringComparison.OrdinalIgnoreCase)) return null;
            return target.Substring(AppsFolder.Length);
        }

        // ---------- the AppUserModelID a window carries ----------

        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey { public Guid fmtid; public uint pid; }

        [StructLayout(LayoutKind.Sequential)]
        struct PropVariant { public ushort vt, r1, r2, r3; public IntPtr p1, p2; }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
            [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
            [PreserveSig] int Commit();
        }

        [DllImport("shell32.dll")]
        static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid, out IPropertyStore store);
        [DllImport("propsys.dll")]
        static extern int PropVariantToStringAlloc(ref PropVariant pv, out IntPtr str);
        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PropVariant pv);

        static readonly Guid IPropertyStoreId = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
        static PropertyKey AppUserModelId = new PropertyKey { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };

        public static string AumidOfWindow(IntPtr hwnd)
        {
            try
            {
                Guid iid = IPropertyStoreId;
                IPropertyStore store;
                if (SHGetPropertyStoreForWindow(hwnd, ref iid, out store) != 0 || store == null) return null;
                try
                {
                    PropVariant pv;
                    if (store.GetValue(ref AppUserModelId, out pv) != 0) return null;
                    try
                    {
                        IntPtr ptr;
                        if (pv.vt == 0 || PropVariantToStringAlloc(ref pv, out ptr) != 0) return null;
                        string s = Marshal.PtrToStringUni(ptr);
                        Marshal.FreeCoTaskMem(ptr);
                        return string.IsNullOrEmpty(s) ? null : s;
                    }
                    finally { PropVariantClear(ref pv); }
                }
                finally { Marshal.ReleaseComObject(store); }
            }
            catch { return null; }
        }

        // ---------- finding and raising a running web app ----------

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
        delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int GetClassName(IntPtr hwnd, StringBuilder text, int count);
        static int GetWindowTextLength(IntPtr hwnd) { return NativeMethods.GetWindowTextLength(hwnd); } // no message: safe with frozen apps

        // The visible window of the app with this AppUserModelID, or Zero. By default only Brave / Edge / Chrome windows are
        // looked at (the web apps); anyWindow also checks every other titled top-level window (Store apps and so on).
        public static IntPtr FindWindow(string aumid, bool anyWindow = false)
        {
            IntPtr found = IntPtr.Zero;
            var cls = new StringBuilder(64);
            EnumWindows((h, l) =>
            {
                if (!IsWindowVisible(h) || GetWindowTextLength(h) == 0) return true;
                cls.Clear();
                GetClassName(h, cls, cls.Capacity);
                if (!anyWindow && cls.ToString() != "Chrome_WidgetWin_1") return true; // Brave, Edge and Chrome windows
                if (!SameApp(AumidOfWindow(h), aumid)) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        // Starts an AppsFolder target. A web app that is already open is brought forward (restored if minimized) instead
        // of starting it again, which would open a second window.
        public static bool Launch(string target)
        {
            // 程序坞的资源管理器图标走专用路径：外壳被杀后 ShellExecute 打不开窗口，
            // 这里直接恢复外壳并在“文档”目录开一个真实窗口。
            if (ShellOpen.IsExplorerTarget(target))
                return ShellOpen.OpenExplorer(target);

            string id = IdOfTarget(target);
            if (IsWebAppId(id))
            {
                IntPtr w = FindWindow(id);
                if (w != IntPtr.Zero) { WinUtil.Focus(w); return true; }
            }
            // ShellExecute can block the calling thread for a second or more (folder handlers, shell extensions), so it never runs on the UI thread.
            // An .exe launched from the dock must inherit its own folder as the working directory, not VineDock's. Apps such as
            // 网易UU远程 load their embedded browser/resources relative to the current directory; starting them from VineDock's
            // folder can leave the first window stuck on a blank skeleton page.
            var th = new System.Threading.Thread(() =>
            {
                try
                {
                    // 外壳不在时先恢复它，否则文件夹/文档会静默地打不开。
                    if (!ShellOpen.ShellRunning()) ShellOpen.EnsureShell();
                    var psi = new ProcessStartInfo(target) { UseShellExecute = true };
                    if (File.Exists(target) && string.Equals(Path.GetExtension(target), ".exe", StringComparison.OrdinalIgnoreCase))
                        psi.WorkingDirectory = Path.GetDirectoryName(target);
                    Process.Start(psi);
                }
                catch (Exception ex)
                {
                    try { Program.Log("PWA launch " + target + ": " + ex.Message); } catch { }
                    // 最后一道兜底：用不依赖外壳的 explorer.exe 打开文件夹。
                    try
                    {
                        if (Directory.Exists(target))
                            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + target + "\"") { UseShellExecute = false });
                    }
                    catch { }
                }
            }) { IsBackground = true };
            th.SetApartmentState(System.Threading.ApartmentState.STA);
            th.Start();
            return true;
        }

        // ---------- opening what a notification points at ----------

        [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IApplicationActivationManager
        {
            [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId, [MarshalAs(UnmanagedType.LPWStr)] string arguments, int options, out uint processId);
            [PreserveSig] int ActivateForFile([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId, IntPtr itemArray, [MarshalAs(UnmanagedType.LPWStr)] string verb, out uint processId);
            [PreserveSig] int ActivateForProtocol([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId, IntPtr itemArray, out uint processId);
        }

        [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
        class ApplicationActivationManager { }


        static readonly string[] BlockedSchemes = { "file", "javascript", "vbscript", "data", "ms-msdt", "search-ms", "search", "ms-officecmd", "ms-appinstaller", "ms-cxh", "ms-cxh-full", "shell", "cmd" };


        // ---------- the web app's own icon ----------

        // The icon of a web app's Start-menu shortcut (it points at the .ico Chromium wrote for the app), looked up by name.
        // Aero Browser ("Safari") shortcuts launch with --app=URL (no --app-id) and are named "<n> <Site>"; its running ids are
        // "Safari._app_<host>", so those are matched by the host inside the shortcut's URL.
        public static Bitmap IconForId(string id, string name)
        {
            string host = null;
            int i = id == null ? -1 : id.IndexOf("._app_", StringComparison.OrdinalIgnoreCase);
            if (i > 0) host = id.Substring(i + 6);
            return IconFor(name, host);
        }

        public static Bitmap IconFor(string name, string host = null)
        {
            try
            {
                string[] roots =
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Start Menu\Programs"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows\Start Menu\Programs")
                };
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return null;
                object shell = Activator.CreateInstance(shellType);
                string wanted = Normalize(name);
                foreach (string root in roots)
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string lnk in Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories))
                    {
                        bool byName = Normalize(Path.GetFileNameWithoutExtension(lnk)) == wanted;
                        if (!byName && host == null) continue;
                        object link = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                        string args = (string)link.GetType().InvokeMember("Arguments", System.Reflection.BindingFlags.GetProperty, null, link, null);
                        string icon = (string)link.GetType().InvokeMember("IconLocation", System.Reflection.BindingFlags.GetProperty, null, link, null);
                        if (args == null || string.IsNullOrEmpty(icon)) continue;
                        bool appUrl = args.IndexOf("--app=", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (args.IndexOf("--app-id", StringComparison.OrdinalIgnoreCase) < 0 && !appUrl) continue;
                        if (!byName && args.IndexOf(host, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        string file = icon;
                        int comma = file.LastIndexOf(',');
                        if (comma > 0) file = file.Substring(0, comma);
                        if (!file.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) continue;
                        using (var ico = new Icon(file, new Size(256, 256))) return ico.ToBitmap();
                    }
                }
            }
            catch { }
            return null;
        }

        static string Normalize(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "") if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }
    }
}
