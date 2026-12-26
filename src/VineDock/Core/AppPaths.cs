// Where the dock keeps the files it reads and writes (pins, icon map, icon pack).
//
// These live in %APPDATA%\GrapeDock rather than next to the exe: Windows' Controlled Folder Access can block an
// unsigned exe from writing into protected folders, which would make "add to Dock" and icon downloads fail
// silently. Files found next to the exe from earlier versions are copied over once, and the whole data folder
// from the pre-rename build (%APPDATA%\VineDock) is carried over the first time this build starts.

using System;
using System.IO;
using Microsoft.Win32;

namespace VineDock
{
    static class AppPaths
    {
        public static readonly string ExeDir = AppDomain.CurrentDomain.BaseDirectory;
        #if VINE_TESTS
        public static readonly string DataDir = Path.Combine(Path.GetDirectoryName(typeof(AppPaths).Assembly.Location),"VineTests-"+Guid.NewGuid().ToString("N"));
#else
        public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Brand.DataFolder);
#endif
        public static readonly string Config = Path.Combine(DataDir, "dock.txt");
        public static readonly string IconMap = Path.Combine(DataDir, "iconmap.txt");
        public static readonly string IconsDir = Path.Combine(DataDir, "icons");

        static AppPaths()
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                CopyIfMissing(Path.Combine(ExeDir, "dock.txt"), Config);
                CopyIfMissing(Path.Combine(ExeDir, "iconmap.txt"), IconMap);

                // Icons that were placed next to the exe.
                string oldIcons = Path.Combine(ExeDir, "icons");
                if (Directory.Exists(oldIcons) && !Directory.Exists(IconsDir))
                {
                    Directory.CreateDirectory(IconsDir);
                    foreach (string file in Directory.GetFiles(oldIcons))
                        CopyIfMissing(file, Path.Combine(IconsDir, Path.GetFileName(file)));
                }

                // 1.0.0: a fresh account (or a deleted config file) gets the shipped 1.0.0
                // defaults — the same bytes the installer writes. Existing files are kept.
                bool fresh=!File.Exists(Config) && !File.Exists(Config+".bak") && !File.Exists(Path.Combine(DataDir,"widgets.txt"));
                BuiltinDefaults.EnsureMissing();
                if(fresh && File.Exists(Config))File.AppendAllText(Config,"\n@welcome-pending on\n",new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        // One-time carry-over from the pre-rename data folder is gone: the old folder name is no longer part of
        // this program, and a fresh install always starts from %APPDATA%\VineDock.

        static void CopyIfMissing(string from, string to)
        {
            try { if (File.Exists(from) && !File.Exists(to)) File.Copy(from, to); }
            catch { }
        }

        // Windows ships forwarding stubs in System32 for apps that are really packaged: notepad.exe,
        // mspaint.exe, snippingtool.exe and friends. Starting the stub itself fails with "系统找不到
        // 指定的路径" (its AppExecutionAlias lives elsewhere). App Paths is the documented indirection
        // and the entry Explorer uses, so a pinned stub resolves to the real image before it is ever
        // launched, compared against a running window, or asked for its icon.
        public static string RealExe(string target)
        {
            if (string.IsNullOrEmpty(target)) return target;
            if (target.IndexOf('\\') < 0 && target.IndexOf('/') < 0) return target; // ms-settings:, shell:..., names
            if (!target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return target;

            string full;
            try { full = Path.GetFullPath(target); } catch { return target; }
            string dir;
            try { dir = Path.GetDirectoryName(full); } catch { return target; }
            if (string.IsNullOrEmpty(dir)) return target;

            string sys32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string sysWow = Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);
            bool inSystem = string.Equals(dir.TrimEnd('\\'), sys32.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                || string.Equals(dir.TrimEnd('\\'), sysWow.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            if (!inSystem) return target;

            string name = Path.GetFileName(full);
            RegistryKey[] roots = { Registry.CurrentUser, Registry.LocalMachine };
            foreach (RegistryKey root in roots)
            {
                try
                {
                    using (RegistryKey key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + name))
                    {
                        if (key == null) continue;
                        string real = key.GetValue(null) as string;
                        if (string.IsNullOrEmpty(real)) continue;
                        real = Environment.ExpandEnvironmentVariables(real.Trim().Trim('"'));
                        if (!File.Exists(real)) continue;
                        if (string.Equals(Path.GetFullPath(real), full, StringComparison.OrdinalIgnoreCase)) continue;
                        return real;
                    }
                }
                catch { }
            }
            return target;
        }
    }
}
