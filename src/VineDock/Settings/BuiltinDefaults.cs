// 1.0.0: the shipped defaults are the signed-off 1.0.0 user configuration, baked into the
// executable and installer (assets\defaults). Fresh installs, a missing config file and every
// "reset to defaults" action all produce these exact bytes. User-specific profile paths are
// stored as %APPDATA% / %LOCALAPPDATA% / %USERPROFILE% tokens so another Windows account gets
// its own paths instead of a hard-coded profile from the build machine.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace VineDock
{
    internal static class BuiltinDefaults
    {
        internal static readonly string[] Names =
        {
            "dock.txt", "widgets.txt", "iconmap.txt", "avatar.png", "launchpad-sort.txt", "launchpad-usage.txt"
        };

        internal static string DataDir
        {
            get { return AppPaths.DataDir; }
        }

        static byte[] Raw(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Defaults." + name))
            {
                if (s == null) return null;
                using (var ms = new MemoryStream())
                {
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
        }

        // Exact bytes written by a fresh install / reset for the current Windows account.
        public static byte[] FileBytes(string name)
        {
            byte[] raw = Raw(name);
            if (raw == null) return null;
            if (string.Equals(name, "dock.txt", StringComparison.OrdinalIgnoreCase))
            {
                string template = new UTF8Encoding(false).GetString(raw);
                return new UTF8Encoding(false).GetBytes(ExpandDock(template));
            }
            return raw;
        }

        // Expands only the profile tokens we baked. %windir% and %ProgramFiles(x86)% stay
        // literal in dock.txt, exactly as the running app has always stored them.
        public static string ExpandDock(string template)
        {
            if (template == null) return null;
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            return template
                .Replace("%APPDATA%", roaming)
                .Replace("%LOCALAPPDATA%", local)
                .Replace("%USERPROFILE%", profile)
                .Replace("%PROGRAMS%", programs);
        }

        // First launch / fresh account: create only files that do not exist yet. An upgrading
        // user's files are never touched, so their hashes stay identical across the upgrade.
        public static void EnsureMissing() { EnsureMissingTo(DataDir); }

        public static void EnsureMissingTo(string dir)
        {
            Directory.CreateDirectory(dir);
            foreach (string name in Names)
            {
                string path = Path.Combine(dir, name);
                if (File.Exists(path)) continue;
                byte[] bytes = FileBytes(name);
                if (bytes != null) WriteAtomic(path, bytes);
            }
        }

        // Explicit reset: write every baked default file byte-for-byte.
        public static void RestoreAll() { RestoreAllTo(DataDir); }

        public static void RestoreAllTo(string dir)
        {
            Directory.CreateDirectory(dir);
            foreach (string name in Names) RestoreFileTo(dir, name);
        }

        public static void RestoreFile(string name) { RestoreFileTo(DataDir, name); }

        public static void RestoreFileTo(string dir, string name)
        {
            bool known = false;
            foreach (string n in Names) if (string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) { known = true; break; }
            if (!known) throw new ArgumentException("unknown default file: " + name);
            byte[] bytes = FileBytes(name);
            if (bytes == null) throw new InvalidOperationException("missing built-in default: " + name);
            Directory.CreateDirectory(dir);
            WriteAtomic(Path.Combine(dir, name), bytes);
        }

        public static void WriteAtomic(string path, byte[] bytes)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(tmp, bytes);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }
    }
}