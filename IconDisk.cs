// On-disk cache of finished dock icons (%APPDATA%\VineDock\iconcache\*.png), so a cold start (e.g. right after login,
// when the machine is busy) does not rebuild every icon from the shell. The file name carries a stamp of everything the
// icon depends on (this exe, light/dark mode, icon-pack folders, the target's own file time), so stale entries are just ignored.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace VineDock
{
    static class IconDisk
    {
        static readonly string Dir = Path.Combine(AppPaths.DataDir, "iconcache");
        // Accessed only by the single icon worker. Recompute once per theme refresh.
        static int stampEpoch;
        static string baseStamp;
        // 2.3.1: the folder is capped so a long-lived install cannot keep every icon it ever drew.
        internal const int MaxFiles = 256;
        static int saves;

        // Keeps the cache bounded: drop entries older than 60 days, then the least recently used ones above maxFiles.
        internal static int Prune(string dir, int maxFiles, DateTime now)
        {
            int deleted = 0;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return 0;
            var alive = new List<FileInfo>();
            foreach (string f in Directory.GetFiles(dir, "*.png"))
            {
                try
                {
                    var fi = new FileInfo(f);
                    if (fi.LastWriteTimeUtc < now.AddDays(-60) && fi.LastAccessTimeUtc < now.AddDays(-60)) { fi.Delete(); deleted++; }
                    else alive.Add(fi);
                }
                catch { }
            }
            if (maxFiles > 0 && alive.Count > maxFiles)
            {
                alive.Sort((a, b) => Math.Min(a.LastAccessTimeUtc.Ticks, a.LastWriteTimeUtc.Ticks).CompareTo(Math.Min(b.LastAccessTimeUtc.Ticks, b.LastWriteTimeUtc.Ticks)));
                for (int i = 0; i < alive.Count - maxFiles; i++)
                {
                    try { alive[i].Delete(); deleted++; } catch { }
                }
            }
            return deleted;
        }

        static string BaseStamp(int epoch)
        {
            if (baseStamp != null && stampEpoch == epoch) return baseStamp;
            stampEpoch = epoch;
            var sb = new StringBuilder("v1|");
            try { sb.Append(File.GetLastWriteTimeUtc(System.Windows.Forms.Application.ExecutablePath).Ticks).Append('|'); } catch { }
            sb.Append(Theme.Light).Append('|');
            try { sb.Append(IconPack.Enabled).Append('|'); } catch { }
            try
            {
                foreach (string d in new[] { AppPaths.IconsDir, IconPack.CustomDir, Path.Combine(AppPaths.IconsDir, "dark"), Path.GetFullPath(Path.Combine(AppPaths.ExeDir, "..", "icons")), Path.GetFullPath(Path.Combine(AppPaths.ExeDir, "..", "dark-icons")), Path.Combine(AppPaths.ExeDir, "icons-theme") })
                    if (Directory.Exists(d)) sb.Append(d).Append(Directory.GetLastWriteTimeUtc(d).Ticks).Append('|');
                if (File.Exists(AppPaths.IconMap)) sb.Append(File.GetLastWriteTimeUtc(AppPaths.IconMap).Ticks);
            }
            catch { }
            return baseStamp = sb.ToString();
        }

        internal static string PathFor(string key, string target, int epoch)
        {
            string stamp = BaseStamp(epoch) + "|ic" + IconChoice.Version + IconChoice.GlobalOriginal + "|" + key;
            try { if (!string.IsNullOrEmpty(target) && File.Exists(target)) stamp += "|" + File.GetLastWriteTimeUtc(target).Ticks; } catch { }
            using (var sha = SHA1.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(stamp));
                return Path.Combine(Dir, BitConverter.ToString(h).Replace("-", "").ToLowerInvariant() + ".png");
            }
        }

        public static Bitmap TryLoad(string p)
        {
            try
            {
                if (!File.Exists(p) || File.GetLastWriteTimeUtc(p) < DateTime.UtcNow.AddDays(-1)) return null; // daily refresh, so a one-off fallback icon doesn't stick
                using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var img = Image.FromStream(fs, false, false))
                    return new Bitmap(img); // detached copy: no file lock, no stream dependency
            }
            catch { return null; }
        }

        public static void Save(string p, Bitmap bmp)
        {
            if (bmp == null) return;
            try
            {
                Directory.CreateDirectory(Dir);
                string tmp = p + "." + Environment.TickCount + ".tmp";
                using (var copy = new Bitmap(bmp)) copy.Save(tmp, System.Drawing.Imaging.ImageFormat.Png);
                try {
                    if (File.Exists(p)) File.Replace(tmp, p, null);
                    else File.Move(tmp, p);
                } finally { if (File.Exists(tmp)) File.Delete(tmp); }
                // keep the folder from growing forever: every eighth save sweeps old files and trims to MaxFiles entries
                if ((++saves & 7) == 0) Prune(Dir, MaxFiles, DateTime.UtcNow);
            }
            catch { }
        }
    }
}
