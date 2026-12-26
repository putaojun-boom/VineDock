using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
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
    static string TargetIsland { get { return Path.Combine(TargetDir, "VineIsland.exe"); } }
    static string TargetUninstall { get { return Path.Combine(TargetDir, "Uninstall.exe"); } }

    [STAThread]
    static int Main(string[] args)
    {
        Trace("args=" + string.Join(" ", args));
        bool silent = HasArg(args, "/S");
        bool selfTest = HasArg(args, "/T");

        if (selfTest) return RunSelfTest();

        string snapDir = ArgValue(args, "/SNAP=");
        if (!string.IsNullOrEmpty(snapDir)) { SetupForm.SnapAll(snapDir); return 0; }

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

    internal static void WithRollback(string folder, Action install)
    {
        var files=new List<string>{"VineDock.exe","VineIsland.exe","VineDockRecovery.exe","Uninstall.exe","settings.ico","mirror.ico","vinedock.ico","apps.ico","version.txt"};
        ForEachIcon(delegate(string name, ZipArchiveEntry entry) { files.Add(name); });
        ForEachMirrorFile(delegate(string name, ZipArchiveEntry entry) { files.Add(Path.Combine("tools",name)); });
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

        Report(status, "正在关闭旧版本…");
        InstallationProcesses.Stop(TargetDir);
        Thread.Sleep(350);

        WithRollback(TargetDir,delegate {
        Report(status, "正在写入主程序…");
        InstallPayload("VineDockPayload.exe", TargetExe, "主程序");
        Report(status, "正在写入灵动岛…");
        InstallPayload("VineIslandPayload.exe", TargetIsland, "独立灵动岛");
        Report(status, "正在写入卸载程序…");
        InstallPayload("RecoveryPayload.exe", Path.Combine(TargetDir,"VineDockRecovery.exe"), "恢复工具");
        InstallPayload("UninstallPayload.exe", TargetUninstall, "卸载程序");
        InstallPayload("SettingsIcon.ico", Path.Combine(TargetDir, "settings.ico"), "设置图标");
        InstallPayload("MirrorIcon.ico", Path.Combine(TargetDir, "mirror.ico"), "镜像图标");
        InstallPayload("BrandIcon.ico", Path.Combine(TargetDir, "vinedock.ico"), "品牌图标");
        InstallPayload("AppsIcon.ico", Path.Combine(TargetDir, "apps.ico"), "应用图标");
        Report(status, "正在写入应用图标…");
        InstallIconPack(TargetDir);
        Report(status, "正在写入手机镜像引擎…");
        InstallMirrorPack(TargetDir);
        WriteInstallInfo();
        });
        RefreshRoamingIconPack();

        Report(status, "正在创建快捷方式…");
        CreateShortcuts(desktopShortcut, startMenuShortcut);
        CreatePanelShortcuts();

        Report(status, "正在写入应用和功能卸载项…");
        WriteUninstallEntry();
        EnsureDefaultConfig();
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
    static void EnsureDefaultConfig()
    {
        try
        {
            if (!Directory.Exists(RoamingDir)) Directory.CreateDirectory(RoamingDir);
            string dockPath=Path.Combine(RoamingDir,"dock.txt");
            bool fresh=!File.Exists(dockPath) && !File.Exists(dockPath+".bak") && !File.Exists(Path.Combine(RoamingDir,"widgets.txt"));
            WriteDefaultIfMissing("DefaultDock.txt", dockPath, true);
            if(fresh)File.AppendAllText(dockPath,"\n@welcome-pending on\n",new UTF8Encoding(false));
            WriteDefaultIfMissing("DefaultWidgets.txt", Path.Combine(RoamingDir, "widgets.txt"), false);
            WriteDefaultIfMissing("DefaultIconMap.txt", Path.Combine(RoamingDir, "iconmap.txt"), false);
            WriteDefaultIfMissing("DefaultAvatar.png", Path.Combine(RoamingDir, "avatar.png"), false);
            WriteDefaultIfMissing("DefaultLaunchpadSort.txt", Path.Combine(RoamingDir, "launchpad-sort.txt"), false);
            WriteDefaultIfMissing("DefaultLaunchpadUsage.txt", Path.Combine(RoamingDir, "launchpad-usage.txt"), false);
        }
        catch (Exception ex) { Trace("default config failed: " + ex.Message); }
    }

    static void WriteDefaultIfMissing(string resource, string path, bool expandDock)
    {
        if (File.Exists(path)) return;
        byte[] data;
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        {
            if (s == null) throw new InvalidOperationException("安装器内缺少默认配置资源：" + resource);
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

    static void InstallPayload(string resource, string target, string label)
    {
        string temp = Path.Combine(Path.GetTempPath(), "VineDock-payload-" + Guid.NewGuid().ToString("N") + ".exe");
        using (Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        {
            if (res == null) throw new InvalidOperationException("安装器内缺少" + label + "资源。");
            using (FileStream fs = File.Create(temp)) res.CopyTo(fs);
        }

        try
        {
            bool copied = false;
            for (int i = 0; i < 10 && !copied; i++)
            {
                try { File.Copy(temp, target, true); copied = true; }
                catch (IOException) { Thread.Sleep(400); }
                catch (UnauthorizedAccessException) { Thread.Sleep(400); }
            }
            if (!copied) throw new IOException("无法写入 " + target + "，请关闭正在运行的 VineDock 后重试。");
        }
        finally
        {
            try { File.Delete(temp); } catch { }
        }
    }

    // Use the same validated list for both the rollback snapshot and extraction.
    static void ForEachIcon(Action<string, ZipArchiveEntry> visit)
    {
        using (Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream("IconPack.zip"))
        {
            if (res == null) throw new InvalidDataException("缺少内置图标包。");
            using (var zip = new ZipArchive(res, ZipArchiveMode.Read))
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in zip.Entries)
                {
                    string[] parts = entry.FullName.Replace('\\','/').Split('/');
                    if (parts.Length != 2 || (parts[0] != "icons" && parts[0] != "icons-dark") ||
                        parts[1].IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        !parts[1].EndsWith(".png",StringComparison.OrdinalIgnoreCase) ||
                        !names.Add(parts[0]+"/"+parts[1]))
                        throw new InvalidDataException("内置图标包目录异常。");
                    visit(Path.Combine(parts[0],parts[1]),entry);
                }
                if (names.Count == 0) throw new InvalidDataException("内置图标包为空。");
            }
        }
    }

    static void InstallIconPack(string dir)
    {
        ForEachIcon(delegate(string name, ZipArchiveEntry entry)
        {
            string path=Path.Combine(dir,name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            entry.ExtractToFile(path,true);
        });
    }

    static void ForEachMirrorFile(Action<string, ZipArchiveEntry> visit)
    {
        using (Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream("MirrorDockPayload.zip"))
        {
            if (res == null) throw new InvalidDataException("缺少内置手机镜像引擎包。");
            using (var zip = new ZipArchive(res, ZipArchiveMode.Read))
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool hasExe = false;
                foreach (var entry in zip.Entries)
                {
                    string raw = entry.FullName.Replace('\\','/');
                    if (raw.EndsWith("/")) continue;
                    string[] parts = raw.Split('/');
                    if (parts.Length < 2 || parts.Length > 3 || parts[0] != "MirrorDock")
                        throw new InvalidDataException("内置手机镜像引擎包目录异常。");
                    for (int i = 0; i < parts.Length; i++)
                    {
                        string p = parts[i];
                        if (p.Length == 0 || p == "." || p == ".." || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                            throw new InvalidDataException("内置手机镜像引擎包目录异常。");
                    }
                    string name = String.Join("\\", parts);
                    if (!names.Add(name)) throw new InvalidDataException("内置手机镜像引擎包存在重复文件。");
                    if (parts.Length == 2 && String.Equals(parts[1], "mirror_dock.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        if (entry.Length < 10000000) throw new InvalidDataException("内置手机镜像引擎文件过小。");
                        hasExe = true;
                    }
                    visit(name, entry);
                }
                if (!hasExe || names.Count == 0) throw new InvalidDataException("内置手机镜像引擎包缺少 mirror_dock.exe。");
            }
        }
    }

    static void InstallMirrorPack(string dir)
    {
        ForEachMirrorFile(delegate(string name, ZipArchiveEntry entry)
        {
            string path=Path.Combine(dir,"tools",name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            entry.ExtractToFile(path,true);
        });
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

    static void WriteInstallInfo()
    {
        {
            File.WriteAllText(Path.Combine(TargetDir, "version.txt"),
                AppName + " " + Version + "\r\nInstallLocation=" + TargetDir +
                "\r\nInstalledAt=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n",
                new UTF8Encoding(false));
        }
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
        try
        {
            long payload = ExtractResourceSize("VineDockPayload.exe", "VineDock-selftest-payload.exe");
            if (payload < 1000000) throw new Exception("payload too small: " + payload);
            long island = ExtractResourceSize("VineIslandPayload.exe", "VineIsland-selftest-payload.exe");
            if (island < 1000000) throw new Exception("island payload too small: " + island);
            long uninstall = ExtractResourceSize("UninstallPayload.exe", "VineUninstall-selftest-payload.exe");
            if (uninstall < 100000) throw new Exception("uninstall payload too small: " + uninstall);

            string uver = "";
            try { uver = FileVersionInfo.GetVersionInfo(Path.Combine(Path.GetTempPath(), "VineUninstall-selftest-payload.exe")).FileVersion; } catch { }

            long mirror = 0;
            using (Stream mres = Assembly.GetExecutingAssembly().GetManifestResourceStream("MirrorIcon.ico"))
            {
                if (mres == null) throw new Exception("mirror icon missing");
                mirror = mres.Length;
                if (mirror < 10000) throw new Exception("mirror icon too small: " + mirror);
            }

            long engine = 0;
            using (Stream eres = Assembly.GetExecutingAssembly().GetManifestResourceStream("MirrorDockPayload.zip"))
            {
                if (eres == null) throw new Exception("mirror engine payload missing");
                using (var ez = new ZipArchive(eres, ZipArchiveMode.Read))
                {
                    ZipArchiveEntry exe = null;
                    bool hasUsb = false;
                    foreach (ZipArchiveEntry entry in ez.Entries)
                    {
                        string n = entry.FullName.Replace('\\','/');
                        if (n == "MirrorDock/mirror_dock.exe") exe = entry;
                        else if (n == "MirrorDock/install_apple_usb_support.cmd") hasUsb = true;
                    }
                    if (exe == null) throw new Exception("mirror_dock.exe missing in payload");
                    engine = exe.Length;
                    if (engine < 10000000) throw new Exception("mirror_dock.exe too small: " + engine);
                    if (!hasUsb) throw new Exception("USB support script missing in payload");
                }
            }

            string lnk = Path.Combine(Path.GetTempPath(), "VineDock-selftest-" + Guid.NewGuid().ToString("N") + ".lnk");
            string target = Path.Combine(Path.GetTempPath(), "VineDock-selftest-payload.exe");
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

            string probe = Path.Combine(Path.GetTempPath(), "VineDock-selftest-dir");
            Directory.CreateDirectory(probe);
            string normalized = NormalizeDir(probe);
            bool pathOk = normalized.EndsWith("VineDock-selftest-dir", StringComparison.OrdinalIgnoreCase);
            try { Directory.Delete(probe, true); } catch { }

            string result = "ok payload=" + payload + " island=" + island + " uninstall=" + uninstall +
                " uver=" + uver + " mirror=" + mirror + " engine=" + engine + " shortcut=" + shortcut + " path=" + pathOk + " version=" + Version;
            File.WriteAllText(log, result);
            return (shortcut && pathOk && uver.StartsWith(Version) && engine > 0) ? 0 : 2;
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(log, "fail " + ex); } catch { }
            return 3;
        }
    }

    static long ExtractResourceSize(string resource, string tempName)
    {
        string temp = Path.Combine(Path.GetTempPath(), tempName);
        using (Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        {
            if (res == null) throw new Exception(resource + " missing");
            using (FileStream fs = File.Create(temp)) res.CopyTo(fs);
        }
        long len = new FileInfo(temp).Length;
        return len;
    }
}

// 2.1.4: 安装向导重做——标准 Windows 向导外观：白底、细分割线、原生按钮，
// 去掉彩色横幅、圆点步骤条和装饰性对勾，只保留必要的信息层级。
class SetupForm : Form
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

    static readonly string[] StepNames = new string[] { "欢迎", "许可协议", "安装位置", "完成" };

    readonly TextBox PathBox;
    readonly CheckBox DesktopBox;
    readonly CheckBox StartMenuBox;
    readonly CheckBox LaunchBox;
    readonly CheckBox AgreeBox;
    readonly Label FreeSpaceLabel;
    readonly Label ExistingLabel;
    readonly Label DonePathLabel;
    readonly Label FootLabel;
    readonly Label StepLabel;
    readonly Panel[] Pages;
    readonly Button BackButton;
    readonly Button NextButton;
    readonly Button CancelBtn;
    readonly ProgressBar Bar;
    readonly Label StatusLabel;
    readonly Label ProgressTitle;
    int page;
    bool installing;
    internal int ExitCode;

    internal SetupForm()
    {
        Ui = DetectScale();
        Text = "VineDock " + VineDockSetupVersion() + " 安装";
        ClientSize = Sz(640, 480);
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
            Text = "VineDock 安装",
            ForeColor = Ink,
            Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold),
            Bounds = R(68, 10, 320, 24),
            TextAlign = ContentAlignment.MiddleLeft
        });
        header.Controls.Add(new Label
        {
            Text = "版本 " + VineDockSetupVersion() + "  ·  macOS 风格桌面增强",
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            Bounds = R(70, 32, 400, 20),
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

        var content = new Panel { Bounds = R(0, 64, 640, 342), BackColor = PageBack };
        Controls.Add(content);

        // ---- 0 欢迎 ----
        var welcome = NewPage();
        welcome.Controls.Add(PageTitle("欢迎使用 VineDock 安装向导"));
        welcome.Controls.Add(Paragraph(
            "这个向导会把 VineDock 安装到你的电脑上：macOS 风格的程序坞、顶部菜单栏、启动台、控制中心、灵动岛，以及桌面小组件。",
            24, 58, 592, 46));
        welcome.Controls.Add(Paragraph("安装过程分为三步：阅读许可协议 → 选择安装位置 → 写入文件并创建快捷方式。", 24, 112, 592, 24));
        welcome.Controls.Add(Bullet("默认安装到 D:\\VineDock，也可以改到任意可写文件夹。", 24, 150));
        welcome.Controls.Add(Bullet("升级安装会保留 %APPDATA%\\VineDock 里的个人设置、主题和小组件布局。", 24, 178));
        welcome.Controls.Add(Bullet("整个安装过程不需要管理员权限。", 24, 206));
        content.Controls.Add(welcome);

        // ---- 1 许可协议 ----
        var license = NewPage();
        license.Controls.Add(PageTitle("许可协议"));
        var terms = new TextBox
        {
            Bounds = R(24, 54, 592, 178),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            Text = LicenseText()
        };
        license.Controls.Add(terms);
        AgreeBox = new CheckBox
        {
            Text = "我已阅读并接受上述许可协议",
            Bounds = R(24, 242, 420, 24),
            ForeColor = Ink,
            Font = new Font("Microsoft YaHei UI", 9f)
        };
        AgreeBox.CheckedChanged += delegate
        {
            if (page == 1) NextButton.Enabled = AgreeBox.Checked;
        };
        license.Controls.Add(AgreeBox);
        license.Controls.Add(new Label
        {
            Text = "接受协议后才能继续安装。",
            Bounds = R(24, 272, 592, 20),
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f)
        });
        content.Controls.Add(license);

        // ---- 2 安装位置 ----
        var options = NewPage();
        options.Controls.Add(PageTitle("选择安装位置"));
        options.Controls.Add(new Label
        {
            Text = "安装到：",
            Bounds = R(24, 58, 80, 22),
            ForeColor = InkSoft
        });
        PathBox = new TextBox
        {
            Bounds = R(24, 84, 476, 28),
            Text = VineDockSetupDefaultDir(),
            Font = new Font("Microsoft YaHei UI", 9.5f),
            BorderStyle = BorderStyle.FixedSingle
        };
        PathBox.TextChanged += delegate { UpdateFreeSpace(); };
        options.Controls.Add(PathBox);

        var browse = MakeButton("浏览…", false);
        browse.Bounds = R(510, 82, 106, 32);
        browse.Click += OnBrowse;
        options.Controls.Add(browse);

        FreeSpaceLabel = new Label
        {
            Bounds = R(24, 120, 592, 20),
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f)
        };
        options.Controls.Add(FreeSpaceLabel);

        options.Controls.Add(new Label
        {
            Text = "附加任务",
            Bounds = R(24, 156, 200, 22),
            ForeColor = Ink,
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold)
        });

        DesktopBox = new CheckBox
        {
            Text = "创建桌面快捷方式",
            Bounds = R(40, 186, 260, 24),
            Checked = true,
            ForeColor = Ink
        };
        options.Controls.Add(DesktopBox);

        StartMenuBox = new CheckBox
        {
            Text = "创建开始菜单快捷方式（含卸载入口）",
            Bounds = R(40, 214, 360, 24),
            Checked = true,
            ForeColor = Ink
        };
        options.Controls.Add(StartMenuBox);

        ExistingLabel = new Label
        {
            Bounds = R(24, 250, 592, 20),
            ForeColor = InkSoft,
            Font = new Font("Microsoft YaHei UI", 8.5f)
        };
        options.Controls.Add(ExistingLabel);
        content.Controls.Add(options);

        // ---- 3 正在安装 ----
        var progress = NewPage();
        ProgressTitle = PageTitle("正在安装 VineDock");
        progress.Controls.Add(ProgressTitle);
        StatusLabel = new Label
        {
            Text = "正在准备安装…",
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
            Text = "安装程序会先关闭正在运行的 VineDock，再写入程序文件。个人设置不会被覆盖。",
            Bounds = R(24, 130, 592, 22),
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f)
        });
        content.Controls.Add(progress);

        // ---- 4 完成 ----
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
            Text = "安装完成",
            Bounds = R(84, 26, 480, 30),
            ForeColor = Ink,
            Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        });
        DonePathLabel = new Label
        {
            Bounds = R(86, 58, 500, 22),
            ForeColor = InkSoft,
            Font = new Font("Microsoft YaHei UI", 9f),
            TextAlign = ContentAlignment.MiddleLeft
        };
        done.Controls.Add(DonePathLabel);
        done.Controls.Add(new Label
        {
            Text = "程序坞会出现在屏幕底部，顶部菜单栏不可见时移动鼠标到屏幕最上方即可呼出。",
            Bounds = R(24, 108, 592, 40),
            ForeColor = InkSoft
        });
        LaunchBox = new CheckBox
        {
            Text = "立即启动 VineDock",
            Bounds = R(26, 160, 300, 24),
            Checked = true,
            ForeColor = Ink
        };
        done.Controls.Add(LaunchBox);
        done.Controls.Add(new Label
        {
            Text = "以后可以从桌面快捷方式或开始菜单再次启动。",
            Bounds = R(24, 192, 592, 20),
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f)
        });
        content.Controls.Add(done);

        Pages = new Panel[] { welcome, license, options, progress, done };

        var footer = new Panel { Bounds = R(0, 406, 640, 74), BackColor = PageBack };
        Controls.Add(footer);
        footer.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Line)) e.Graphics.DrawLine(pen, 0, 0, W(640), 0);
        };

        FootLabel = new Label
        {
            Bounds = R(24, 52, 420, 18),
            ForeColor = Muted,
            Font = new Font("Microsoft YaHei UI", 8f)
        };
        footer.Controls.Add(FootLabel);

        CancelBtn = MakeButton("取消", false);
        CancelBtn.Bounds = R(24, 18, 92, 30);
        CancelBtn.Click += delegate { if (!installing) Close(); };
        footer.Controls.Add(CancelBtn);

        BackButton = MakeButton("上一步", false);
        BackButton.Bounds = R(424, 18, 96, 30);
        BackButton.Click += OnBack;
        footer.Controls.Add(BackButton);

        NextButton = MakeButton("下一步", true);
        NextButton.Bounds = R(528, 18, 88, 30);
        NextButton.Click += OnNext;
        footer.Controls.Add(NextButton);

        FormClosing += delegate(object s, FormClosingEventArgs e) { if (installing && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };

        UpdateFreeSpace();
        AcceptButton = NextButton;
        CancelButton = CancelBtn;
        ShowPage(0);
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
            "点击“我已阅读并接受上述许可协议”即表示你同意以上条款。";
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

    static Panel NewPage()
    {
        return new Panel
        {
            Bounds = R(0, 0, 640, 342),
            BackColor = PageBack,
            Visible = false
        };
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

    static Label Bullet(string text, int x, int y)
    {
        return new Label
        {
            Text = "·  " + text,
            Bounds = R(x, y, 592, 22),
            ForeColor = InkSoft,
            Font = new Font("Microsoft YaHei UI", 9f)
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

    internal static void SnapAll(string dir)
    {
        Directory.CreateDirectory(dir);
        using (var f = new SetupForm())
        {
            f.ShowInTaskbar = false;
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(-4000, -4000);
            f.Show();
            for (int i = 0; i < 5; i++)
            {
                f.ShowPage(i);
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
    void ShowPage(int index)
    {
        page = index;
        for (int i = 0; i < Pages.Length; i++) Pages[i].Visible = i == index;
        bool running = index == 3;
        BackButton.Visible = index == 1 || index == 2;
        BackButton.Enabled = !running;
        CancelBtn.Visible = index != 3 && index != 4;
        CancelBtn.Enabled = !running;
        NextButton.Text = index == 3 ? "安装中…" : index == 4 ? "完成" : index == 2 ? "安装" : "下一步";
        NextButton.Enabled = !running && !(index == 1 && !AgreeBox.Checked);
        int stepNo = index == 4 ? 4 : index == 3 ? 3 : index + 1;
        string stepName = index == 4 ? "完成" : index == 3 ? "正在安装" : StepNames[index];
        StepLabel.Text = "步骤 " + stepNo + " / 4 · " + stepName;
        try { FootLabel.Text = "安装到 " + Path.GetFullPath(PathBox.Text.Trim()) + "   ·   " + VineDockSetupVersion(); } catch { FootLabel.Text = VineDockSetupVersion(); }
        StepLabel.Invalidate();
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
            try { dlg.SelectedPath = PathBox.Text; } catch { }
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                PathBox.Text = dlg.SelectedPath;
                UpdateFreeSpace();
            }
        }
    }

    void UpdateFreeSpace()
    {
        try
        {
            string root = Path.GetPathRoot(Path.GetFullPath(PathBox.Text));
            var di = new DriveInfo(root);
            FreeSpaceLabel.Text = "当前用户安装，无需管理员权限   ·   磁盘可用 " + FormatSize(di.AvailableFreeSpace);
            string existing = VineDockSetupExistingDir();
            if (!string.IsNullOrEmpty(existing))
            {
                bool same = string.Equals(existing.TrimEnd('\\'), PathBox.Text.Trim().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                ExistingLabel.Text = same ? "检测到已安装的 VineDock，将覆盖升级，个人设置会保留。" : "检测到旧版本安装在：" + existing;
            }
            else ExistingLabel.Text = "";
        }
        catch
        {
            FreeSpaceLabel.Text = "当前用户安装，无需管理员权限";
            ExistingLabel.Text = "";
        }
        try { FootLabel.Text = "安装到 " + Path.GetFullPath(PathBox.Text.Trim()) + "   ·   " + VineDockSetupVersion(); } catch { }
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
        try { dir = Path.GetFullPath(PathBox.Text.Trim()).TrimEnd('\\'); }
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

        PathBox.Text = dir;
        return true;
    }

    void OnNext(object sender, EventArgs e)
    {
        if (page == 0) { ShowPage(1); return; }

        if (page == 1)
        {
            if (!AgreeBox.Checked) return;
            ShowPage(2);
            return;
        }

        if (page == 2)
        {
            string dir;
            if (!ValidatePath(out dir)) return;

            installing = true;
            ShowPage(3);
            Bar.Visible = true;
            Application.DoEvents();

            try
            {
                VineDockSetup.InstallFromUi(dir, DesktopBox.Checked, StartMenuBox.Checked, delegate(string s)
                {
                    StatusLabel.Text = s;
                    Application.DoEvents();
                });
                installing = false;
                Bar.Visible = false;
                DonePathLabel.Text = "已安装到 " + dir;
                ExitCode = 0;
                ShowPage(4);
            }
            catch (Exception ex)
            {
                installing = false;
                Bar.Visible = false;
                MessageBox.Show("安装失败：\n" + ex.Message, "VineDock 安装", MessageBoxButtons.OK, MessageBoxIcon.Error);
                ShowPage(2);
                ExitCode = 1;
            }
            return;
        }

        if (page == 4)
        {
            if (LaunchBox.Checked) VineDockSetup.LaunchFromUi();
            Close();
        }
    }
}
