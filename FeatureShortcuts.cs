// Start Menu shortcuts for the built-in panels (settings / iPhone mirroring).
// The dock and the launchpad both read Start Menu shortcuts, so creating these two once
// makes the panels real apps: pinnable, searchable and launchable from either surface.
using System;
using System.IO;
using System.Windows.Forms;

namespace VineDock
{
    static class FeatureShortcuts
    {
        static string Programs
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Start Menu\Programs"); }
        }

        public static string MainLnk { get { return Path.Combine(Programs, Brand.Name + ".lnk"); } }
        public static string SettingsLnk { get { return Path.Combine(Programs, Brand.Name + " 设置.lnk"); } }
        public static string MirrorLnk { get { return Path.Combine(Programs, Brand.Name + " 镜像.lnk"); } }

        // Canonical install: %LOCALAPPDATA%\VineDock\bin\VineDock.exe (what the scheduled task starts).
        // 1.6.28: the running exe wins. The old order asked for %LOCALAPPDATA%\VineDock\bin
        // first — the pre-1.5 install folder — so on a machine that still had a stale copy
        // there the shortcuts got re-pointed at a file that no longer existed, and the dock
        // fell back to a blank page icon for the settings / mirror pins.
        static string InstallExe
        {
            get
            {
                try
                {
                    string self = Application.ExecutablePath;
                    if (!String.IsNullOrEmpty(self) && File.Exists(self)) return self;
                }
                catch { }
                try
                {
                    string bin = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Brand.Slug, "bin", Brand.Slug + ".exe");
                    if (File.Exists(bin)) return bin;
                }
                catch { }
                return Application.ExecutablePath;
            }
        }

        public static void Ensure()
        {
            try
            {
                string exe = InstallExe;
                string dir = Path.GetDirectoryName(exe);
                string sett = Path.Combine(dir, "settings.ico");
                string mirr = Path.Combine(dir, "mirror.ico");
                Directory.CreateDirectory(Programs);
                Make(SettingsLnk, exe, "--settings", File.Exists(sett) ? sett : exe, Brand.Name + " 设置");
                Make(MirrorLnk, exe, "--mirror", File.Exists(mirr) ? mirr : exe, Brand.Name + " 镜像");
            }
            catch (Exception ex) { Program.Log("feature shortcuts: " + ex.Message); }
        }

        static void Make(string lnk, string exe, string args, string icon, string desc)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            dynamic sh = Activator.CreateInstance(t);
            string want = icon + ",0";
            if (File.Exists(lnk))
            {
                try
                {
                    dynamic cur = sh.CreateShortcut(lnk);
                    // A shortcut whose target file is gone is worse than no shortcut: the dock
                    // paints a blank page for it. Treat it as unusable and rewrite it.
                    string curTarget = (string)cur.TargetPath;
                    if (File.Exists(curTarget)
                        && string.Equals(curTarget, exe, StringComparison.OrdinalIgnoreCase)
                        && string.Equals((string)cur.Arguments, args, StringComparison.OrdinalIgnoreCase)
                        && string.Equals((string)cur.IconLocation, want, StringComparison.OrdinalIgnoreCase)) return;
                }
                catch { }
            }
            dynamic s = sh.CreateShortcut(lnk);
            s.TargetPath = exe;
            s.Arguments = args;
            s.IconLocation = want;
            s.Description = desc;
            s.Save();
        }

        // The shortcuts start a second process; it pings the running dock through a named event,
        // so the panel opens in the existing instance instead of a duplicate shell.
        public static void Listen(DockForm dock)
        {
            Watch(Brand.Slug + "OpenSettings", dock, () => SettingsForm.ShowSettings());
            Watch(Brand.Slug + "OpenMirror", dock, () => MirrorForm.Open());
        }

        static void Watch(string name, DockForm dock, Action act)
        {
            try
            {
                var ev = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, name);
                new System.Threading.Thread(() =>
                {
                    while (true)
                    {
                        ev.WaitOne();
                        try { dock.BeginInvoke(act); } catch { }
                    }
                }) { IsBackground = true }.Start();
            }
            catch (Exception ex) { Program.Log("feature event " + name + ": " + ex.Message); }
        }
    }
}
