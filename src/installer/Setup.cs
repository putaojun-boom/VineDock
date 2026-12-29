using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

class VineDockSetup
{
    const string AppName = "VineDock";
    internal const string Version = VineRelease.Version;
    const string Publisher = "葡萄君";
    const string Tagline = "macOS 风格的程序坞、顶栏、调度中心与桌面组件";

    static string TargetDir;

    static string DataDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName); } }
    static string RoamingDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName); } }
    static string TargetExe { get { return Path.Combine(TargetDir, AppName + ".exe"); } }
    static string TargetUninstall { get { return Path.Combine(TargetDir, "Uninstall.exe"); } }

    [STAThread]
    static int Main(string[] args)
    {
        Trace("args=" + string.Join(" ", args));
        bool silent = HasArg(args, "/S");
        bool selfTest = HasArg(args, "/T");

        if (selfTest) return RunSelfTest();

        string snapDir = ArgValue(args, "/SNAP=");
        if (!string.IsNullOrEmpty(snapDir))
        {
            float snapScale = 0f;
            float.TryParse(ArgValue(args, "/SNAPSCALE=") ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out snapScale);
            SetupForm.SnapAll(snapDir, snapScale);
            return 0;
        }

        if (silent)
        {
            TargetDir = NormalizeDir(ArgValue(args, "/D=") ?? DefaultInstallDir());
            bool desktop = !HasArg(args, "/NODESKTOP");
            bool startMenu = !HasArg(args, "/NOSTARTMENU");
            bool launch = HasArg(args, "/LAUNCH");
            bool noLaunch = HasArg(args, "/NOLAUNCH");
            bool existingInstall = File.Exists(TargetExe);
            try
            {
                Install(TargetDir, desktop, startMenu, null);
                if (launch || (existingInstall && !noLaunch)) LaunchApp();
                return 0;
            }
            catch (Exception ex)
            {
                Trace("FAIL " + ex);
                return 1;
            }
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var form = new SetupForm())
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

    internal static string DefaultInstallDir()
    {
        string existing = ExistingInstallDir();
        if (!string.IsNullOrEmpty(existing)) return existing;
        // 2.1.4: 官方安装位置改为 D:\VineDock；没有可用的 D 盘时退回当前用户程序目录。
        try
        {
            var d = new DriveInfo("D:");
            if (d.IsReady && d.AvailableFreeSpace > 200L * 1024 * 1024) return @"D:\VineDock";
        }
        catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);
    }

    static string ExistingInstallDir()
    {
        foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using (RegistryKey k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppName))
                {
                    string s = k == null ? null : k.GetValue("InstallLocation") as string;
                    if (!string.IsNullOrEmpty(s) && File.Exists(Path.Combine(s, AppName + ".exe"))) return s;
                }
            }
            catch { }
        }

        string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName, "bin");
        if (File.Exists(Path.Combine(legacy, AppName + ".exe"))) return legacy;
        return null;
    }

    static string NormalizeDir(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) throw new ArgumentException("请选择安装位置。");
        if (!Path.IsPathRooted(dir)) throw new ArgumentException("安装位置必须是完整路径。");
        string full = Path.GetFullPath(dir).TrimEnd('\\');
        if (full.Length <= 3) throw new ArgumentException("不能直接安装到磁盘根目录。");

        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
        if (string.Equals(full, windows, StringComparison.OrdinalIgnoreCase) ||
            full.StartsWith(windows + "\\System32", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("不能安装到 Windows 系统目录。");
        return full;
    }

    internal static void WithRollback(string folder, InstallerArchive archive, Action install)
    {
        var files=new List<string>{"VineDock.exe","VineIsland.exe","VineDockRecovery.exe","Uninstall.exe","settings.ico","mirror.ico","vinedock.ico","apps.ico","version.txt"};
        files.AddRange(archive.Icons.Keys);
        files.AddRange(archive.Mirror.Keys);
        var createdFolders=new List<string>();
        foreach (string sub in new[]{"icons","icons-dark"})
        {
            string path=Path.Combine(folder,sub);
            if (!Directory.Exists(path)) createdFolders.Add(path);
            else if ((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("图标目录是链接，无法安全更新 " + sub);
        }
        foreach (string sub in new[]{"tools\\MirrorDock\\licenses","tools\\MirrorDock","tools"})
        {
            string path=Path.Combine(folder,sub);
            if (!Directory.Exists(path)) createdFolders.Add(path);
            else if ((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("镜像引擎目录是链接，无法安全更新 " + sub);
        }
        string recovery=Path.Combine(Path.GetTempPath(),"VineDock-upgrade-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(recovery);
        bool keep=false;
        try {
            foreach(string name in files) {
                string target=Path.Combine(folder,name);
                if(File.Exists(target))
                {
                    if ((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)
                        throw new IOException("拒绝覆盖链接文件 " + name);
                    string copy=Path.Combine(recovery,name);
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    File.Copy(target,copy);
                }
            }
            try { install(); }
            catch(Exception ex) {
                foreach(string name in files) {
                    string backup=Path.Combine(recovery,name), target=Path.Combine(folder,name);
                    try {
                        if(File.Exists(backup)) File.Copy(backup,target,true);
                        else if(File.Exists(target)) File.Delete(target);
                    } catch (Exception rollback) {
                        keep=true;
                        Trace("rollback failed " + name + ": " + rollback.Message);
                    }
                }
                foreach(string path in createdFolders)
                {
                    try { if(Directory.Exists(path)) Directory.Delete(path,false); }
                    catch(IOException e) { Trace("rollback kept nonempty folder: "+e.Message); }
                    catch(UnauthorizedAccessException e) { Trace("rollback folder cleanup: "+e.Message); }
                }
                throw new IOException(ex.Message+Environment.NewLine+(keep?"请检查备份目录 "+recovery:"程序文件已回滚。"),ex);
            }
        } finally {
            if(!keep) {
                try {
                    foreach(string name in files)
                    {
                        string backup=Path.Combine(recovery,name);
                        if(File.Exists(backup)) File.Delete(backup);
                    }
                    foreach(string sub in new[]{"icons","icons-dark"}) {
                        string dir=Path.Combine(recovery,sub);
                        if(Directory.Exists(dir)) Directory.Delete(dir,false);
                    }
                    foreach(string sub in new[]{"tools\\MirrorDock\\licenses","tools\\MirrorDock","tools"}) {
                        string dir=Path.Combine(recovery,sub);
                        if(Directory.Exists(dir)) Directory.Delete(dir,false);
                    }
                    Directory.Delete(recovery,false);
                } catch(Exception cleanup) { Trace("backup cleanup: "+cleanup.Message); }
            }
        }
    }
    internal static void InstallFiles(string folder, InstallerArchive archive, Action<string> status)
    {
        WithRollback(folder, archive, delegate {
            Report(status, "正在写入主程序…");
            InstallPayload(archive, "VineDockPayload.exe", Path.Combine(folder, "VineDock.exe"));
            Report(status, "正在写入灵动岛…");
            InstallPayload(archive, "VineIslandPayload.exe", Path.Combine(folder, "VineIsland.exe"));
            Report(status, "正在写入卸载程序…");
            InstallPayload(archive, "RecoveryPayload.exe", Path.Combine(folder, "VineDockRecovery.exe"));
            InstallPayload(archive, "UninstallPayload.exe", Path.Combine(folder, "Uninstall.exe"));
            InstallPayload(archive, "SettingsIcon.ico", Path.Combine(folder, "settings.ico"));
            InstallPayload(archive, "MirrorIcon.ico", Path.Combine(folder, "mirror.ico"));
            InstallPayload(archive, "BrandIcon.ico", Path.Combine(folder, "vinedock.ico"));
            InstallPayload(archive, "AppsIcon.ico", Path.Combine(folder, "apps.ico"));
            Report(status, "正在写入应用图标…");
            ExtractFiles(folder, archive.Icons);
            Report(status, "正在写入手机镜像引擎…");
            ExtractFiles(folder, archive.Mirror);
            WriteInstallInfo(folder);
        });
    }

    static void Install(string dir, bool desktopShortcut, bool startMenuShortcut, Action<string> status)
    {
        TargetDir = NormalizeDir(dir);
        Report(status, "正在检查安装位置…");
        try { Directory.CreateDirectory(TargetDir); }
        catch (Exception ex) { throw new IOException("无法创建安装目录：\n" + TargetDir + "\n\n" + ex.Message, ex); }

        try
        {
            CheckWritable(TargetDir);
        }
        catch (Exception ex)
        {
            throw new IOException("没有写入权限：\n" + TargetDir + "\n\n请换一个当前用户可写的文件夹，或使用默认位置。\n\n" + ex.Message, ex);
        }

        Report(status, "正在校验安装包…");
        using (var archive = InstallerArchive.Open())
        {
            Report(status, "正在关闭旧版本…");
            InstallationProcesses.Stop(TargetDir);
            Thread.Sleep(350);

            InstallFiles(TargetDir, archive, status);
            RefreshRoamingIconPack();

            Report(status, "正在创建快捷方式…");
            CreateShortcuts(desktopShortcut, startMenuShortcut);
            CreatePanelShortcuts();

            Report(status, "正在写入应用和功能卸载项…");
            WriteUninstallEntry();
            EnsureDefaultConfig(archive);
        }
        CleanupLegacyLocalSend();
        EnsureAutostart();
        EnsureLightThemeDefault();
        Trace("installed " + TargetDir);
    }

    // 1.0.2: LocalSend was removed. Upgrades clean the legacy Explorer verb, SendTo shortcut and
    // LocalSend-only state files. Received files under Downloads\LocalSend are never touched.
    static void CleanupLegacyLocalSend()
    {
        try
        {
            string[] verbs = new string[]
            {
                @"Software\Classes\*\shell\VineDockLocalSend",
                @"Software\Classes\Directory\shell\VineDockLocalSend",
                @"Software\Classes\Directory\Background\shell\VineDockLocalSend"
            };
            foreach (string verb in verbs)
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(verb, false); } catch { }
                try { Registry.ClassesRoot.DeleteSubKeyTree(verb.Substring(@"Software\Classes\".Length), false); } catch { }
            }
        }
        catch { }
        try
        {
            string sendTo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\SendTo");
            TryDelete(Path.Combine(sendTo, "Send with LocalSend.lnk"));
            TryDelete(Path.Combine(sendTo, "AirDrop (VineDock).lnk"));
            TryDelete(Path.Combine(RoamingDir, "localsend.pfx"));
            TryDelete(Path.Combine(RoamingDir, "localsend-auto.txt"));
            TryDelete(Path.Combine(RoamingDir, "localsend-folder.txt"));
            TryDelete(Path.Combine(RoamingDir, "transfer-status.txt"));
        }
        catch { }
    }
// 1.0.0: a clean install starts with the signed-off 1.0.0 user setup — the exact dock.txt,
    // widgets.txt, iconmap.txt, avatar.png, launchpad-sort.txt and launchpad-usage.txt bytes
    // baked into assets\defaults and embedded in the installer. Existing files are never
    // overwritten, so an upgrade keeps every user config hash unchanged.
    static void EnsureDefaultConfig(InstallerArchive archive)
    {
        try
        {
            if (!Directory.Exists(RoamingDir)) Directory.CreateDirectory(RoamingDir);
            string dockPath=Path.Combine(RoamingDir,"dock.txt");
            bool fresh=!File.Exists(dockPath) && !File.Exists(dockPath+".bak") && !File.Exists(Path.Combine(RoamingDir,"widgets.txt"));
            WriteDefaultIfMissing(archive, "DefaultDock.txt", dockPath, true);
            if(fresh)File.AppendAllText(dockPath,"\n@welcome-pending on\n",new UTF8Encoding(false));
            WriteDefaultIfMissing(archive, "DefaultWidgets.txt", Path.Combine(RoamingDir, "widgets.txt"), false);
            WriteDefaultIfMissing(archive, "DefaultIconMap.txt", Path.Combine(RoamingDir, "iconmap.txt"), false);
            WriteDefaultIfMissing(archive, "DefaultAvatar.png", Path.Combine(RoamingDir, "avatar.png"), false);
            WriteDefaultIfMissing(archive, "DefaultLaunchpadSort.txt", Path.Combine(RoamingDir, "launchpad-sort.txt"), false);
            WriteDefaultIfMissing(archive, "DefaultLaunchpadUsage.txt", Path.Combine(RoamingDir, "launchpad-usage.txt"), false);
        }
        catch (Exception ex) { Trace("default config failed: " + ex.Message); }
    }

    static void WriteDefaultIfMissing(InstallerArchive archive, string resource, string path, bool expandDock)
    {
        if (File.Exists(path)) return;
        byte[] data;
        using (Stream s = archive.Entry(resource).Open())
        {
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                data = ms.ToArray();
            }
        }
        if (expandDock)
        {
            string text = ExpandDefaultDock(new UTF8Encoding(false).GetString(data));
            data = new UTF8Encoding(false).GetBytes(text);
        }
        File.WriteAllBytes(path, data);
    }

    // Profile paths are stored as tokens in the baked template so another Windows account gets
    // its own %APPDATA% / %LOCALAPPDATA%; entries whose absolute target does not exist on this
    // PC are dropped on a fresh install to avoid dead icons. On the build user's PC every
    // baked entry expands to the exact signed-off dock.txt bytes.
    static string ExpandDefaultDock(string template)
    {
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        string text = template
            .Replace("%APPDATA%", roaming)
            .Replace("%LOCALAPPDATA%", local)
            .Replace("%USERPROFILE%", profile)
            .Replace("%PROGRAMS%", programs);
        string[] lines = text.Split(new[] { "\r\n" }, StringSplitOptions.None);
        StringBuilder kept = new StringBuilder();
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (i == lines.Length - 1 && line.Length == 0) continue;
            string t = line.Trim();
            int bar = t.LastIndexOf('|');
            string target = bar > 0 ? t.Substring(bar + 1).Trim() : t;
            bool absolute = target.Length > 2 && target[1] == ':' && !target.StartsWith("shell:") && !target.StartsWith("ms-");
            if (absolute && !File.Exists(Environment.ExpandEnvironmentVariables(target))) continue;
            kept.Append(line).Append("\r\n");
        }
        return kept.ToString();
    }

    // Now that a clean install starts on the mist-night theme, an older config that never wrote a
    // @theme line is nudged to mist-night as well; an explicit choice (light/dark/system) is kept.
    static void EnsureLightThemeDefault()
    {
        try
        {
            string path = Path.Combine(RoamingDir, "dock.txt");
            if (!File.Exists(path)) return;
            string[] lines = File.ReadAllLines(path);
            foreach (string line in lines)
                if (line.TrimStart().StartsWith("@theme", StringComparison.OrdinalIgnoreCase)) return;
            var list = new System.Collections.Generic.List<string>(lines);
            list.Insert(0, "@theme mist-night");
            File.WriteAllLines(path, list.ToArray(), new UTF8Encoding(false));
        }
        catch { }
    }

    internal static void CheckWritable(string directory)
    {
        string probe = Path.Combine(directory, ".vinedock-write-test-" + Guid.NewGuid().ToString("N"));
        using (var file = new FileStream(probe, FileMode.CreateNew, FileAccess.Write,
            FileShare.None, 4096, FileOptions.DeleteOnClose))
            file.WriteByte(1);
    }

    static void InstallPayload(InstallerArchive archive, string resource, string target)
    {
        // The transaction already saved the previous file. Stream to the
        // destination once, retrying if the old process still has a file open.
        var entry = archive.Entry(resource);
        for (int i = 0; i < 10; i++)
        {
            try
            {
                using (var input = entry.Open())
                using (var file = File.Create(target)) input.CopyTo(file);
                return;
            }
            catch (IOException) { Thread.Sleep(400); }
            catch (UnauthorizedAccessException) { Thread.Sleep(400); }
        }
        throw new IOException("无法写入 " + target + "，请关闭正在运行的 VineDock 后重试。");
    }

    // Use the same validated paths for the rollback snapshot and extraction.
    static void ExtractFiles(string dir, Dictionary<string,ZipArchiveEntry> files)
    {
        foreach (var item in files)
        {
            string path = Path.Combine(dir, item.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            item.Value.ExtractToFile(path, true);
        }
    }

    internal static void SeedIcons(string from,string to)
    {
        Directory.CreateDirectory(to);
        foreach(string file in Directory.GetFiles(from,"*.png"))
        {
            string dest=Path.Combine(to,Path.GetFileName(file));
            if(!File.Exists(dest)) File.Copy(file,dest,false);
        }
    }

    static void RefreshRoamingIconPack()
    {
        try
        {
            string from = Path.Combine(TargetDir, "icons");
            if (!Directory.Exists(from)) return;
            string to = Path.Combine(RoamingDir, "icons");
            // Existing user artwork takes precedence over bundled defaults.
            SeedIcons(from,to);
        }
        catch (Exception ex)
        {
            Trace("roaming icon pack failed: " + ex.Message);
        }
    }

    static void CreateShortcuts(bool desktopShortcut, bool startMenuShortcut)
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        string menuFolder = Path.Combine(programs, AppName);

        TryDelete(Path.Combine(programs, AppName + ".lnk"));
        TryDelete(Path.Combine(programs, "卸载 " + AppName + ".lnk"));
        // Deleting the .lnk first makes Explorer assign a new grid cell on upgrade.
        string desktopLink = Path.Combine(desktop, AppName + ".lnk");
        if (desktopShortcut)
            CreateShortcut(desktopLink, TargetExe, TargetDir, AppName, TargetExe);
        else
            TryDelete(desktopLink);

        if (startMenuShortcut)
        {
            Directory.CreateDirectory(menuFolder);
            CreateShortcut(Path.Combine(menuFolder, AppName + ".lnk"), TargetExe, TargetDir, AppName, TargetExe);
            CreateShortcut(Path.Combine(menuFolder, "VineDock 安全模式.lnk"), TargetExe, TargetDir, "/safe", "恢复桌面并检查启动选项", TargetExe);
            CreateShortcut(Path.Combine(menuFolder, "恢复 Windows 任务栏.lnk"), TargetExe, TargetDir, "/restore", "恢复任务栏与桌面图标", TargetExe);
            CreateShortcut(Path.Combine(menuFolder, "卸载 " + AppName + ".lnk"), TargetUninstall, TargetDir, "卸载 " + AppName, TargetUninstall);
        }
        else
        {
            TryDeleteDir(menuFolder);
        }
    }

    static void CreateShortcut(string path, string target, string workingDir, string description, string icon)
    {
        CreateShortcut(path, target, workingDir, null, description, icon);
    }

    static void CreateShortcut(string path, string target, string workingDir, string arguments, string description, string icon)
    {
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        object link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
        Type t = link.GetType();
        t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { target });
        t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { workingDir });
        t.InvokeMember("Arguments", BindingFlags.SetProperty, null, link, new object[] { arguments ?? string.Empty });
        t.InvokeMember("IconLocation", BindingFlags.SetProperty, null, link, new object[] { icon + ",0" });
        t.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { description });
        t.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
    }

    // 1.6.30: the settings / mirror shortcuts used to be created only by the running dock on its
    // first start, so a PC where that never happened (WScript blocked, install aborted early, or
    // the user simply looked at the dock before start-up finished) had nothing for the pinned
    // items to point at and drew a blank page icon. They are written here, at install time.
    static void CreatePanelShortcuts()
    {
        try
        {
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string sett = Path.Combine(TargetDir, "settings.ico");
            string mirr = Path.Combine(TargetDir, "mirror.ico");
            CreateShortcut(Path.Combine(programs, AppName + " 设置.lnk"), TargetExe, TargetDir, "--settings",
                AppName + " 设置", File.Exists(sett) ? sett : TargetExe);
            CreateShortcut(Path.Combine(programs, AppName + " 镜像.lnk"), TargetExe, TargetDir, "--mirror",
                AppName + " 镜像", File.Exists(mirr) ? mirr : TargetExe);
        }
        catch { }
    }

    // Default on only when the user hasn't made a choice. Repair paths on upgrade.
    internal static bool StartupEnabled(object choice)
    {
        return choice == null || Convert.ToString(choice) == "1";
    }

    static void EnsureAutostart()
    {
        try
        {
            bool enabled;
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\" + AppName))
            {
                object choice = k.GetValue("AutostartChoice");
                enabled = StartupEnabled(choice);
                if (choice == null) k.SetValue("AutostartChoice", 1, RegistryValueKind.DWord);
            }
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                if (enabled) k.SetValue(AppName, "\"" + TargetExe + "\"");
                else k.DeleteValue(AppName, false);
            }
            RunHidden("schtasks.exe", "/Delete /TN VineDockGuard /F");
        }
        catch (Exception ex) { Trace("autostart failed: " + ex.Message); }
    }
    static void WriteUninstallEntry()
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppName))
        {
            k.SetValue("DisplayName", AppName);
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", Publisher);
            k.SetValue("Comments", Tagline);
            k.SetValue("InstallLocation", TargetDir);
            k.SetValue("DisplayIcon", TargetExe + ",0");
            k.SetValue("UninstallString", "\"" + TargetUninstall + "\"");
            k.SetValue("QuietUninstallString", "\"" + TargetUninstall + "\" /S");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            k.SetValue("Language", 2052, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", DirSizeKb(TargetDir), RegistryValueKind.DWord);
        }
    }

    static void WriteInstallInfo(string folder)
    {
        File.WriteAllText(Path.Combine(folder, "version.txt"),
            AppName + " " + Version + "\r\nInstallLocation=" + folder +
            "\r\nInstalledAt=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n",
            new UTF8Encoding(false));
    }

    static int DirSizeKb(string dir)
    {
        long total = 0;
        try
        {
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                try { total += new FileInfo(f).Length; } catch { }
            }
        }
        catch { }
        long kb = total / 1024;
        if (kb < 1) kb = 1;
        if (kb > Int32.MaxValue) kb = Int32.MaxValue;
        return (int)kb;
    }

    static void LaunchApp()
    {
        try { Process.Start(new ProcessStartInfo(TargetExe) { UseShellExecute = true, WorkingDirectory = TargetDir }); }
        catch { }
    }

    internal static void InstallFromUi(string dir, bool desktopShortcut, bool startMenuShortcut, Action<string> status)
    {
        Install(dir, desktopShortcut, startMenuShortcut, status);
    }

    internal static void LaunchFromUi()
    {
        LaunchApp();
    }

    static void Report(Action<string> status, string text)
    {
        try { if (status != null) status(text); } catch { }
        Trace(text);
    }

    static void Trace(string text)
    {
        try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "VineDock-setup-trace.txt"), DateTime.Now + " " + text + "\r\n"); }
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

    static int RunSelfTest()
    {
        string log = Path.Combine(Path.GetTempPath(), "VineDock-setup-selftest.txt");
        string probe = Path.Combine(Path.GetTempPath(), "VineDock-test-" + Guid.NewGuid().ToString("N"));
        string target = Path.Combine(probe, "VineDock.exe");
        string islandFile = Path.Combine(probe, "VineIsland.exe");
        string uninstallFile = Path.Combine(probe, "Uninstall.exe");
        try
        {
            using (var archive = InstallerArchive.Open())
            {
                Directory.CreateDirectory(probe);
                long payload = ExtractResourceSize(archive, "VineDockPayload.exe", target);
                if (payload < 1000000) throw new Exception("payload too small: " + payload);
                long island = ExtractResourceSize(archive, "VineIslandPayload.exe", islandFile);
                if (island < 1000000) throw new Exception("island payload too small: " + island);
                long uninstall = ExtractResourceSize(archive, "UninstallPayload.exe", uninstallFile);
                if (uninstall < 100000) throw new Exception("uninstall payload too small: " + uninstall);

                string uver = "";
                try { uver = FileVersionInfo.GetVersionInfo(uninstallFile).FileVersion; } catch { }

                long mirror = archive.Entry("MirrorIcon.ico").Length;
                if (mirror < 10000) throw new Exception("mirror icon too small: " + mirror);
                long engine = archive.Entry("MirrorDock/mirror_dock.exe").Length;

                string lnk = Path.Combine(Path.GetTempPath(), "VineDock-selftest-" + Guid.NewGuid().ToString("N") + ".lnk");
                bool shortcut;
                try
                {
                    CreateShortcut(lnk, target, Path.GetTempPath(), "/safe", "old", target);
                    CreateShortcut(lnk, target, Path.GetTempPath(), "updated", target);
                    object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    object link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                    Type t = link.GetType();
                    shortcut = File.Exists(lnk)
                        && string.IsNullOrEmpty((string)t.InvokeMember("Arguments", BindingFlags.GetProperty, null, link, null))
                        && (string)t.InvokeMember("Description", BindingFlags.GetProperty, null, link, null) == "updated";
                }
                finally { try { File.Delete(lnk); } catch { } }

                bool pathOk = String.Equals(NormalizeDir(probe), probe, StringComparison.OrdinalIgnoreCase);
                string result = "ok payload=" + payload + " island=" + island + " uninstall=" + uninstall +
                    " uver=" + uver + " mirror=" + mirror + " engine=" + engine + " shortcut=" + shortcut + " path=" + pathOk + " version=" + Version;
                File.WriteAllText(log, result);
                return (shortcut && pathOk && uver.StartsWith(Version) && engine > 0) ? 0 : 2;
            }
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(log, "fail " + ex); } catch { }
            return 3;
        }
        finally
        {
            TryDelete(target);
            TryDelete(islandFile);
            TryDelete(uninstallFile);
            try { Directory.Delete(probe, false); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    static long ExtractResourceSize(InstallerArchive archive, string resource, string path)
    {
        InstallPayload(archive, resource, path);
        return new FileInfo(path).Length;
    }
}

// 1.0.43: 安装向导重做——克制的 macOS 风格卡片布局与精简文案，保留 Windows 标题栏、
// Esc/Enter、Tab 顺序、滚轮滚动和原生选择文件夹对话框。所有尺寸与字体按当前显示器
// DPI 缩放，跨显示器时重新排版。
static class SetupLook
{
    internal static float Ui = 1f;
    internal static readonly Color PageBack = Color.FromArgb(245, 245, 247);
    internal static readonly Color Ink = Color.FromArgb(29, 29, 31);
    internal static readonly Color InkSoft = Color.FromArgb(78, 78, 84);
    internal static readonly Color Muted = Color.FromArgb(110, 110, 117);
    internal static readonly Color Line = Color.FromArgb(229, 229, 234);
    internal static readonly Color CardLine = Color.FromArgb(226, 226, 231);
    internal static readonly Color BoxLine = Color.FromArgb(210, 210, 215);
    internal static readonly Color Accent = Color.FromArgb(10, 132, 255);
    internal static readonly Color AccentHover = Color.FromArgb(64, 156, 255);
    internal static readonly Color AccentPressed = Color.FromArgb(0, 110, 220);
    internal static readonly Color Good = Color.FromArgb(48, 209, 88);

    static string family;
    internal static string Family
    {
        get
        {
            if (family != null) return family;
            foreach (string name in new string[] { "Noto Sans SC", "Microsoft YaHei UI", "Microsoft YaHei" })
            {
                try { using (FontFamily ff = new FontFamily(name)) { family = name; return family; } }
                catch { }
            }
            try { family = SystemFonts.MessageBoxFont.FontFamily.Name; } catch { family = "Microsoft YaHei UI"; }
            return family;
        }
    }

    internal static int Px(float v) { return (int)Math.Round(v * Ui); }
    internal static Font Font(float px, FontStyle style)
    {
        return new Font(Family, px * Ui, style, GraphicsUnit.Pixel);
    }
    internal static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Max(1f, radius * 2f);
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

sealed class UiButton : Button
{
    readonly bool primary;
    bool hover, down;

    internal UiButton(string text, bool primary)
    {
        Text = text;
        this.primary = primary;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        float k = SetupLook.Ui;
        g.Clear(Parent != null ? Parent.BackColor : SetupLook.PageBack);
        var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        Color fill, edge, ink;
        if (!Enabled)
        {
            fill = primary ? Color.FromArgb(188, 214, 243) : Color.FromArgb(246, 246, 248);
            edge = primary ? fill : Color.FromArgb(228, 228, 232);
            ink = primary ? Color.White : Color.FromArgb(168, 168, 174);
        }
        else if (primary)
        {
            fill = down ? SetupLook.AccentPressed : hover ? SetupLook.AccentHover : SetupLook.Accent;
            edge = fill;
            ink = Color.White;
        }
        else
        {
            fill = down ? Color.FromArgb(229, 229, 234) : hover ? Color.FromArgb(238, 238, 242) : Color.White;
            edge = SetupLook.BoxLine;
            ink = SetupLook.Ink;
        }
        using (GraphicsPath path = SetupLook.Round(r, 10f * k))
        {
            using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            if (!primary || !Enabled)
                using (var p = new Pen(edge, Math.Max(1f, k))) g.DrawPath(p, path);
        }
        using (Font font = SetupLook.Font(13f, primary ? FontStyle.Bold : FontStyle.Regular))
        {
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, Text, font, ClientRectangle, ink, flags);
        }
        if (Focused && ShowFocusCues && Enabled)
        {
            var ring = new RectangleF(3.5f * k, 3.5f * k, Width - 7f * k, Height - 7f * k);
            using (GraphicsPath path = SetupLook.Round(ring, 8f * k))
            using (var p = new Pen(primary ? Color.White : SetupLook.Accent, 2f * k))
                g.DrawPath(p, path);
        }
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; down = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); hover = false; down = false; Invalidate(); }
}

sealed class UiCheckBox : CheckBox
{
    bool hover;

    internal UiCheckBox(string text)
    {
        Text = text;
        AutoSize = false;
        BackColor = SetupLook.PageBack;
        ForeColor = SetupLook.Ink;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        float k = SetupLook.Ui;
        g.Clear(BackColor);
        float box = 16f * k;
        float x = 1f * k, y = (Height - box) / 2f;
        var r = new RectangleF(x, y, box, box);
        if (Checked)
        {
            using (GraphicsPath path = SetupLook.Round(r, 4.5f * k))
            using (var b = new SolidBrush(Enabled ? SetupLook.Accent : Color.FromArgb(188, 214, 243)))
                g.FillPath(b, path);
            using (var pen = new Pen(Color.White, Math.Max(1.6f, 2f * k)))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(x + box * 0.27f, y + box * 0.53f),
                    new PointF(x + box * 0.44f, y + box * 0.70f),
                    new PointF(x + box * 0.75f, y + box * 0.32f)
                });
            }
        }
        else
        {
            using (GraphicsPath path = SetupLook.Round(r, 4.5f * k))
            {
                using (var b = new SolidBrush(hover ? Color.FromArgb(246, 246, 249) : Color.White)) g.FillPath(b, path);
                using (var p = new Pen(SetupLook.BoxLine, Math.Max(1f, 1.2f * k))) g.DrawPath(p, path);
            }
        }
        if (Focused && ShowFocusCues)
        {
            using (GraphicsPath path = SetupLook.Round(new RectangleF(x - 2.5f * k, y - 2.5f * k, box + 5f * k, box + 5f * k), 6.5f * k))
            using (var p = new Pen(SetupLook.Accent, 1.5f * k))
                g.DrawPath(p, path);
        }
        using (Font font = SetupLook.Font(13f, FontStyle.Regular))
        {
            var textRect = new Rectangle((int)Math.Round(24f * k), 0, Math.Max(0, Width - (int)Math.Round(24f * k)), Height);
            var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g, Text, font, textRect, Enabled ? SetupLook.Ink : SetupLook.Muted, flags);
        }
    }

    protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
}

sealed class UiProgress : Control
{
    int value;

    internal UiProgress()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = SetupLook.PageBack;
    }

    internal int Value
    {
        get { return value; }
        set
        {
            int v = Math.Max(0, Math.Min(100, value));
            if (v != this.value) { this.value = v; Invalidate(); }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        var track = new RectangleF(0f, 0f, Width, Height);
        using (GraphicsPath path = SetupLook.Round(track, Height / 2f))
        using (var b = new SolidBrush(Color.FromArgb(228, 228, 233)))
            g.FillPath(b, path);
        if (value <= 0) return;
        float fillW = Math.Max(Height, Width * value / 100f);
        using (GraphicsPath path = SetupLook.Round(new RectangleF(0f, 0f, fillW, Height), Height / 2f))
        using (var b = new SolidBrush(SetupLook.Accent))
            g.FillPath(b, path);
    }
}

sealed class UiCard : Panel
{
    readonly float radius;

    internal UiCard(float radius)
    {
        this.radius = radius;
        BackColor = SetupLook.PageBack;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        float k = SetupLook.Ui;
        var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using (GraphicsPath path = SetupLook.Round(r, radius * k))
        {
            using (var b = new SolidBrush(Color.White)) g.FillPath(b, path);
            using (var p = new Pen(SetupLook.CardLine, Math.Max(1f, k))) g.DrawPath(p, path);
        }
    }
}

sealed class UiBadge : Control
{
    internal UiBadge()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = SetupLook.PageBack;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        float k = Height / 48f;
        var r = new RectangleF(2f * k, 2f * k, 44f * k, 44f * k);
        using (var b = new SolidBrush(SetupLook.Good)) g.FillEllipse(b, r);
        using (var pen = new Pen(Color.White, Math.Max(2.4f, 3.2f * k)))
        {
            pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
            g.DrawLines(pen, new PointF[]
            {
                new PointF(14.5f * k, 24.5f * k),
                new PointF(21f * k, 31f * k),
                new PointF(34f * k, 17f * k)
            });
        }
    }
}

class SetupForm : Form
{
    static float Ui = 1f;
    const int LogicalW = 560, LogicalH = 366;

    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int GetDpiForSystem();

    static float DetectScale()
    {
        try { int dpi = GetDpiForSystem(); if (dpi >= 96) return Math.Max(1f, dpi / 96f); } catch { }
        try { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f); } catch { }
        return 1f;
    }

    float WindowScale()
    {
        try { uint dpi = GetDpiForWindow(Handle); if (dpi >= 96) return Math.Max(1f, dpi / 96f); } catch { }
        return DetectScale();
    }

    static float FitScale(float desired, Screen screen)
    {
        try
        {
            Rectangle wa = screen.WorkingArea;
            float fit = Math.Min((wa.Width - 24f) / LogicalW, (wa.Height - 24f) / LogicalH);
            if (fit >= 0.85f && fit < desired) return fit;
        }
        catch { }
        return desired;
    }

    int W(float v) { return (int)Math.Round(v * Ui); }
    Rectangle R(float x, float y, float w, float h) { return new Rectangle(W(x), W(y), W(w), W(h)); }

    readonly List<Font> fonts = new List<Font>();
    readonly Panel content, footer;
    readonly Label welcomeTitle, welcomeSub, infoLine1, infoLine2;
    readonly UiCard infoCard;
    readonly Label licenseTitle;
    readonly UiCard termsPanel;
    readonly TextBox termsBox;
    readonly UiCheckBox agreeBox;
    readonly Label optionsTitle, pathLabel, metaLabel, existingLabel, optionsSection;
    readonly UiCard pathPanel;
    readonly TextBox pathBox;
    readonly UiButton browseButton;
    readonly UiCheckBox desktopBox, startMenuBox;
    readonly Label progressTitle, statusLabel, progressHint;
    readonly UiProgress progressBar;
    readonly UiBadge doneBadge;
    readonly Label doneTitle, donePathLabel, doneInfo;
    readonly UiCheckBox launchBox;
    readonly UiButton backButton, nextButton, cancelButton;
    readonly Panel[] pages;
    readonly float forcedScale;
    int page;
    bool installing;
    int statusCount;
    internal int ExitCode;

    static Label LabelOf(string text, Color color)
    {
        return new Label
        {
            Text = text,
            AutoSize = false,
            ForeColor = color,
            BackColor = SetupLook.PageBack,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };
    }

    static Panel NewPage()
    {
        return new Panel { BackColor = SetupLook.PageBack, Visible = false };
    }

    internal SetupForm() : this(0f) { }

    internal SetupForm(float forcedScale)
    {
        this.forcedScale = forcedScale;
        Ui = forcedScale > 0f ? forcedScale : DetectScale();
        SetupLook.Ui = Ui;
        Text = "VineDock " + VineDockSetupVersion() + " 安装";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = SetupLook.PageBack;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;
        AccessibleName = "VineDock 安装";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        content = new Panel { BackColor = SetupLook.PageBack };
        Controls.Add(content);

        // ---- 欢迎 ----
        welcomeTitle = LabelOf("欢迎使用 VineDock", SetupLook.Ink);
        welcomeSub = LabelOf("程序坞、菜单栏、灵动岛与桌面小组件", SetupLook.Muted);
        infoCard = new UiCard(14f);
        infoLine1 = LabelOf("无需管理员权限，默认安装到 D:\\VineDock", SetupLook.InkSoft);
        infoLine1.BackColor = Color.White;
        infoLine2 = LabelOf("升级安装会保留个人设置与桌面布局", SetupLook.InkSoft);
        infoLine2.BackColor = Color.White;
        infoCard.Controls.Add(infoLine1);
        infoCard.Controls.Add(infoLine2);
        var welcome = NewPage();
        welcome.Controls.Add(welcomeTitle);
        welcome.Controls.Add(welcomeSub);
        welcome.Controls.Add(infoCard);
        content.Controls.Add(welcome);

        // ---- 许可协议 ----
        licenseTitle = LabelOf("许可协议", SetupLook.Ink);
        termsPanel = new UiCard(12f);
        termsBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            ForeColor = SetupLook.InkSoft,
            WordWrap = true,
            ShortcutsEnabled = true,
            Text = LicenseText()
        };
        termsPanel.Controls.Add(termsBox);
        agreeBox = new UiCheckBox("我已阅读并同意《VineDock 最终用户许可协议》");
        agreeBox.Checked = true;
        agreeBox.CheckedChanged += delegate { if (page == 1) nextButton.Enabled = agreeBox.Checked; };
        var license = NewPage();
        license.Controls.Add(licenseTitle);
        license.Controls.Add(termsPanel);
        license.Controls.Add(agreeBox);
        content.Controls.Add(license);

        // ---- 安装位置 ----
        optionsTitle = LabelOf("选择安装位置", SetupLook.Ink);
        pathLabel = LabelOf("安装到", SetupLook.Muted);
        pathPanel = new UiCard(10f);
        pathBox = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            ForeColor = SetupLook.Ink,
            AutoSize = false,
            Text = VineDockSetupDefaultDir()
        };
        pathBox.TextChanged += delegate { UpdateFreeSpace(); };
        pathPanel.Controls.Add(pathBox);
        browseButton = new UiButton("浏览…", false);
        browseButton.Click += OnBrowse;
        metaLabel = LabelOf("", SetupLook.Muted);
        existingLabel = LabelOf("", SetupLook.Muted);
        optionsSection = LabelOf("安装选项", SetupLook.Ink);
        desktopBox = new UiCheckBox("创建桌面快捷方式");
        desktopBox.Checked = true;
        startMenuBox = new UiCheckBox("创建开始菜单快捷方式（含卸载入口）");
        startMenuBox.Checked = true;
        var options = NewPage();
        options.Controls.Add(optionsTitle);
        options.Controls.Add(pathLabel);
        options.Controls.Add(pathPanel);
        options.Controls.Add(browseButton);
        options.Controls.Add(metaLabel);
        options.Controls.Add(existingLabel);
        options.Controls.Add(optionsSection);
        options.Controls.Add(desktopBox);
        options.Controls.Add(startMenuBox);
        content.Controls.Add(options);

        // ---- 正在安装 ----
        progressTitle = LabelOf("正在安装", SetupLook.Ink);
        statusLabel = LabelOf("正在准备安装…", SetupLook.Ink);
        progressBar = new UiProgress();
        progressHint = LabelOf("安装过程中会短暂关闭正在运行的 VineDock。", SetupLook.Muted);
        var progress = NewPage();
        progress.Controls.Add(progressTitle);
        progress.Controls.Add(statusLabel);
        progress.Controls.Add(progressBar);
        progress.Controls.Add(progressHint);
        content.Controls.Add(progress);

        // ---- 完成 ----
        doneBadge = new UiBadge();
        doneTitle = LabelOf("安装完成", SetupLook.Ink);
        donePathLabel = LabelOf("", SetupLook.Muted);
        doneInfo = LabelOf("程序坞已就绪，可从桌面或开始菜单再次启动。", SetupLook.InkSoft);
        launchBox = new UiCheckBox("立即启动 VineDock");
        launchBox.Checked = true;
        var done = NewPage();
        done.Controls.Add(doneBadge);
        done.Controls.Add(doneTitle);
        done.Controls.Add(donePathLabel);
        done.Controls.Add(doneInfo);
        done.Controls.Add(launchBox);
        content.Controls.Add(done);

        pages = new Panel[] { welcome, license, options, progress, done };

        // ---- 底部按钮栏 ----
        footer = new Panel { BackColor = SetupLook.PageBack };
        footer.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(SetupLook.Line, 1f)) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        };
        Controls.Add(footer);

        cancelButton = new UiButton("取消", false);
        cancelButton.Click += delegate { if (!installing) Close(); };
        backButton = new UiButton("上一步", false);
        backButton.Click += OnBack;
        nextButton = new UiButton("下一步", true);
        nextButton.Click += OnNext;
        footer.Controls.Add(cancelButton);
        footer.Controls.Add(backButton);
        footer.Controls.Add(nextButton);

        termsBox.TabIndex = 0;
        agreeBox.TabIndex = 1;
        pathBox.TabIndex = 2;
        browseButton.TabIndex = 3;
        desktopBox.TabIndex = 4;
        startMenuBox.TabIndex = 5;
        cancelButton.TabIndex = 6;
        backButton.TabIndex = 7;
        nextButton.TabIndex = 8;

        FormClosing += delegate(object s, FormClosingEventArgs e)
        {
            if (installing && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
        };

        AcceptButton = nextButton;
        CancelButton = cancelButton;
        UpdateFreeSpace();
        ApplyLayout();
        ShowPage(0);
    }

    void SetFont(Control c, float px, FontStyle style)
    {
        Font f = SetupLook.Font(px, style);
        c.Font = f;
        fonts.Add(f);
    }

    void ApplyLayout()
    {
        SuspendLayout();
        List<Font> old = new List<Font>(fonts);
        fonts.Clear();
        try
        {
            ClientSize = new Size(W(LogicalW), W(LogicalH));
            MinimumSize = Size.Empty;
            MaximumSize = Size.Empty;

            content.Bounds = R(0, 0, 560, 300);
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].Bounds = R(0, 0, 560, 300);
                pages[i].BackColor = SetupLook.PageBack;
            }

            // 欢迎
            SetFont(welcomeTitle, 24f, FontStyle.Bold);
            welcomeTitle.Bounds = R(28, 26, 480, 36);
            SetFont(welcomeSub, 13f, FontStyle.Regular);
            welcomeSub.Bounds = R(30, 66, 480, 20);
            infoCard.Bounds = R(28, 126, 504, 104);
            SetFont(infoLine1, 13f, FontStyle.Regular);
            infoLine1.Bounds = R(40, 24, 448, 24);
            SetFont(infoLine2, 13f, FontStyle.Regular);
            infoLine2.Bounds = R(40, 60, 448, 24);

            // 许可协议
            SetFont(licenseTitle, 20f, FontStyle.Bold);
            licenseTitle.Bounds = R(28, 24, 320, 30);
            termsPanel.Bounds = R(28, 64, 504, 184);
            SetFont(termsBox, 12f, FontStyle.Regular);
            termsBox.Bounds = R(14, 12, 476, 160);
            SetFont(agreeBox, 13f, FontStyle.Regular);
            agreeBox.Bounds = R(28, 260, 504, 24);

            // 安装位置
            SetFont(optionsTitle, 20f, FontStyle.Bold);
            optionsTitle.Bounds = R(28, 24, 320, 30);
            SetFont(pathLabel, 12f, FontStyle.Regular);
            pathLabel.Bounds = R(28, 66, 160, 18);
            pathPanel.Bounds = R(28, 88, 380, 34);
            SetFont(pathBox, 13f, FontStyle.Regular);
            pathBox.Bounds = R(12, 7, 356, 20);
            browseButton.Bounds = R(420, 88, 112, 34);
            SetFont(metaLabel, 12f, FontStyle.Regular);
            metaLabel.Bounds = R(28, 130, 504, 18);
            SetFont(existingLabel, 12f, FontStyle.Regular);
            existingLabel.Bounds = R(28, 154, 504, 18);
            SetFont(optionsSection, 13f, FontStyle.Bold);
            optionsSection.Bounds = R(28, 188, 220, 20);
            SetFont(desktopBox, 13f, FontStyle.Regular);
            desktopBox.Bounds = R(28, 216, 320, 24);
            SetFont(startMenuBox, 13f, FontStyle.Regular);
            startMenuBox.Bounds = R(28, 246, 440, 24);

            // 正在安装
            SetFont(progressTitle, 20f, FontStyle.Bold);
            progressTitle.Bounds = R(28, 24, 320, 30);
            SetFont(statusLabel, 13f, FontStyle.Regular);
            statusLabel.Bounds = R(28, 76, 504, 22);
            progressBar.Bounds = R(28, 112, 504, 8);
            SetFont(progressHint, 12f, FontStyle.Regular);
            progressHint.Bounds = R(28, 136, 504, 18);

            // 完成
            doneBadge.Bounds = R(28, 36, 52, 52);
            SetFont(doneTitle, 24f, FontStyle.Bold);
            doneTitle.Bounds = R(94, 35, 380, 34);
            SetFont(donePathLabel, 12f, FontStyle.Regular);
            donePathLabel.Bounds = R(96, 72, 420, 18);
            SetFont(doneInfo, 13f, FontStyle.Regular);
            doneInfo.Bounds = R(28, 120, 504, 20);
            SetFont(launchBox, 13f, FontStyle.Regular);
            launchBox.Bounds = R(28, 160, 320, 24);

            // 底部
            footer.Bounds = R(0, 300, 560, 66);
            cancelButton.Bounds = R(28, 15, 84, 36);
            backButton.Bounds = R(324, 15, 92, 36);
            nextButton.Bounds = R(428, 15, 104, 36);
        }
        finally
        {
            ResumeLayout(true);
            foreach (Font f in old) { try { f.Dispose(); } catch { } }
        }
        Invalidate(true);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (forcedScale > 0f) return;
        float desired = WindowScale();
        float fitted = FitScale(desired, Screen.PrimaryScreen);
        if (Math.Abs(fitted - Ui) > 0.005f)
        {
            Ui = fitted;
            SetupLook.Ui = Ui;
            ApplyLayout();
        }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (forcedScale > 0f) return;
        float desired = Math.Max(1f, e.DeviceDpiNew / 96f);
        Screen screen = null;
        try { screen = Screen.FromControl(this); } catch { }
        Ui = screen != null ? FitScale(desired, screen) : desired;
        SetupLook.Ui = Ui;
        ApplyLayout();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        foreach (Font f in fonts) { try { f.Dispose(); } catch { } }
        fonts.Clear();
        base.OnFormClosed(e);
    }

    void ShowPage(int index)
    {
        page = index;
        for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
        bool running = index == 3;
        cancelButton.Visible = index <= 2;
        backButton.Visible = index == 1 || index == 2;
        backButton.Enabled = !running;
        nextButton.Visible = !running;
        nextButton.Text = index == 4 ? "完成" : index == 2 ? "安装" : "下一步";
        nextButton.Enabled = index != 1 || agreeBox.Checked;
        if (running) ActiveControl = null;
        else ActiveControl = nextButton;
    }

    void OnBack(object sender, EventArgs e)
    {
        if (page == 1) ShowPage(0);
        else if (page == 2) ShowPage(1);
    }

    void OnBrowse(object sender, EventArgs e)
    {
        using (var dlg = new FolderBrowserDialog())
        {
            dlg.Description = "选择 VineDock 安装文件夹";
            dlg.ShowNewFolderButton = true;
            try { dlg.SelectedPath = pathBox.Text; } catch { }
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                pathBox.Text = dlg.SelectedPath;
                UpdateFreeSpace();
            }
        }
    }

    void UpdateFreeSpace()
    {
        try
        {
            string root = Path.GetPathRoot(Path.GetFullPath(pathBox.Text));
            var di = new DriveInfo(root);
            metaLabel.Text = "可用空间 " + FormatSize(di.AvailableFreeSpace) + " · 无需管理员权限";
            string existing = VineDockSetupExistingDir();
            if (!string.IsNullOrEmpty(existing))
            {
                bool same = string.Equals(existing.TrimEnd('\\'), pathBox.Text.Trim().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                existingLabel.Text = same ? "检测到已安装版本，将覆盖升级并保留个人设置。" : "旧版本位于 " + existing;
            }
            else existingLabel.Text = "";
        }
        catch
        {
            metaLabel.Text = "无需管理员权限";
            existingLabel.Text = "";
        }
    }

    static string FormatSize(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return (bytes / 1024.0 / 1024 / 1024).ToString("0.0") + " GB";
        if (bytes >= 1024L * 1024) return (bytes / 1024.0 / 1024).ToString("0") + " MB";
        return (bytes / 1024).ToString("0") + " KB";
    }

    bool ValidatePath(out string dir)
    {
        dir = null;
        try { dir = Path.GetFullPath(pathBox.Text.Trim()).TrimEnd('\\'); }
        catch { MessageBox.Show("安装路径格式不正确。", "VineDock 安装", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }

        if (dir.Length <= 3)
        {
            MessageBox.Show("不能直接安装到磁盘根目录，请选择一个文件夹。", "VineDock 安装", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
        if (string.Equals(dir, windows, StringComparison.OrdinalIgnoreCase) || dir.StartsWith(windows + "\\System32", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("不能安装到 Windows 系统目录。", "VineDock 安装", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        try
        {
            Directory.CreateDirectory(dir);
            VineDockSetup.CheckWritable(dir);
        }
        catch (Exception ex)
        {
            MessageBox.Show("无法写入该安装位置：\n" + dir + "\n\n请换一个当前用户可写的文件夹。\n\n" + ex.Message,
                "VineDock 安装", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        try
        {
            var di = new DriveInfo(Path.GetPathRoot(dir));
            if (di.AvailableFreeSpace < 80L * 1024 * 1024)
            {
                MessageBox.Show("磁盘可用空间不足 80 MB，请清理后重试。", "VineDock 安装", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }
        catch { }

        bool hasApp = File.Exists(Path.Combine(dir, "VineDock.exe")) || File.Exists(Path.Combine(dir, "VineIsland.exe"));
        if (!hasApp && Directory.Exists(dir))
        {
            try
            {
                if (Directory.GetFileSystemEntries(dir).Length > 0)
                {
                    if (MessageBox.Show("所选文件夹不是空的，仍要安装到这里吗？\n\n" + dir,
                        "VineDock 安装", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        return false;
                }
            }
            catch { }
        }

        pathBox.Text = dir;
        return true;
    }

    void OnNext(object sender, EventArgs e)
    {
        if (page == 0) { ShowPage(1); return; }

        if (page == 1)
        {
            if (!agreeBox.Checked) return;
            ShowPage(2);
            return;
        }

        if (page == 2)
        {
            string dir;
            if (!ValidatePath(out dir)) return;

            installing = true;
            statusCount = 0;
            progressBar.Value = 0;
            statusLabel.Text = "正在准备安装…";
            ShowPage(3);
            Application.DoEvents();

            try
            {
                VineDockSetup.InstallFromUi(dir, desktopBox.Checked, startMenuBox.Checked, delegate(string s)
                {
                    statusCount++;
                    statusLabel.Text = s;
                    progressBar.Value = Math.Min(92, 8 + statusCount * 8);
                    Application.DoEvents();
                });
                progressBar.Value = 100;
                statusLabel.Text = "正在完成安装…";
                Application.DoEvents();
                installing = false;
                donePathLabel.Text = "已安装到 " + dir;
                ExitCode = 0;
                ShowPage(4);
            }
            catch (Exception ex)
            {
                installing = false;
                MessageBox.Show("安装失败：\n" + ex.Message, "VineDock 安装", MessageBoxButtons.OK, MessageBoxIcon.Error);
                ShowPage(2);
                ExitCode = 1;
            }
            return;
        }

        if (page == 4)
        {
            if (launchBox.Checked) VineDockSetup.LaunchFromUi();
            Close();
        }
    }

    internal static void SnapAll(string dir)
    {
        SnapAll(dir, 0f);
    }

    internal static void SnapAll(string dir, float forcedScale)
    {
        Directory.CreateDirectory(dir);
        using (var f = new SetupForm(forcedScale))
        {
            f.ShowInTaskbar = false;
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-4000, -4000);
            f.Show();
            for (int i = 0; i < 5; i++)
            {
                f.ShowPage(i);
                if (i == 3)
                {
                    f.statusLabel.Text = "正在写入应用图标…";
                    f.progressBar.Value = 64;
                }
                if (i == 4) f.donePathLabel.Text = "已安装到 D:\\VineDock";
                Application.DoEvents();
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                    bmp.Save(Path.Combine(dir, "setup-" + i + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            f.Close();
        }
    }

    internal const string DaozaiLicense = @"MIT License

Copyright (c) 2026 小唐的Token and Daozai contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the ""Software""), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED ""AS IS"", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.";
    static string LicenseText()
    {
        string line = "\r\n";
        return
            "VineDock 最终用户许可协议" + line + line +
            "1. 授权范围" + line +
            "本程序可免费安装并用于个人或商业电脑，安装数量不限。你可以把安装包原样转交给他人。" + line + line +
            "2. 允许与不允许" + line +
            "允许：原样分发安装包、在自有电脑上安装使用、备份安装包。" + line +
            "不允许：反编译、修改后以自有名义发布、把本程序或其组件单独出售、移除版权标识后二次发行。" + line + line +
            "3. 第三方组件" + line +
            "程序内包含的第三方库与字体遵循各自的许可。网易云播放事件适配参考岛仔 0.6.77，相关代码适用以下许可。" + line + line + DaozaiLicense + line + line +
            "4. 数据与隐私" + line +
            "程序在本地读写 %APPDATA%\\VineDock 下的配置文件（程序坞条目、小组件布局、主题、日志）。音乐组件从本机读取当前播放器的播放事件。获取歌词与封面时会向音乐服务请求歌曲 ID 或曲目信息，不上传播放器日志。" + line + line +
            "5. 免责声明" + line +
            "本程序按“现状”提供。作者不对因使用本程序造成的任何直接或间接损失承担责任。使用前请自行备份重要数据。" + line + line +
            "6. 协议变更" + line +
            "后续版本可能更新本协议，更新后的协议随新版本安装包一同提供。" + line + line +
            "点击“我已阅读并同意《VineDock 最终用户许可协议》”即表示你同意以上条款。";
    }

    static string VineDockSetupVersion() { return VineDockSetup.Version; }
    static string VineDockSetupDefaultDir() { return VineDockSetupDefaultDirInternal(); }

    static string VineDockSetupDefaultDirInternal()
    {
        return VineDockSetup.DefaultInstallDir();
    }

    static string VineDockSetupExistingDir()
    {
        foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using (RegistryKey k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\VineDock"))
                {
                    string s = k == null ? null : k.GetValue("InstallLocation") as string;
                    if (!string.IsNullOrEmpty(s) && File.Exists(Path.Combine(s, "VineDock.exe"))) return s;
                }
            }
            catch { }
        }
        string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VineDock", "bin");
        if (File.Exists(Path.Combine(legacy, "VineDock.exe"))) return legacy;
        return null;
    }
}
