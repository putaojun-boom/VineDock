using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace VineDock
{
    // UWP apps have no .lnk with an IconLocation. shell:AppsFolder can return a generic blue
    // placeholder on machines where the shell image cache has not been primed. Resolve the real
    // package logo from AppxManifest.xml so the launchpad looks the same on every PC.
    static class UwpIcons
    {
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        static readonly object gate = new object();

        public static Bitmap Load(string aumid, int size)
        {
            if (string.IsNullOrWhiteSpace(aumid)) return null;
            aumid = aumid.Trim();
            const string prefix = "shell:AppsFolder\\";
            if (aumid.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                aumid = aumid.Substring(prefix.Length);
            if (aumid.IndexOf('!') < 0) return null;

            string key = aumid + "|" + size;
            lock (gate)
            {
                Bitmap hit;
                if (cache.TryGetValue(key, out hit)) return hit;
            }

            Bitmap bmp = null;
            try { bmp = Resolve(aumid, size); }
            catch { bmp = null; }
            lock (gate) cache[key] = bmp;
            return bmp;
        }

        static Bitmap Resolve(string aumid, int size)
        {
            int bang = aumid.IndexOf('!');
            string pfn = aumid.Substring(0, bang).Trim();
            string appId = aumid.Substring(bang + 1).Trim();
            string root = PackageRoot(pfn);
            if (string.IsNullOrEmpty(root))
            {
                // Settings is a system package without a normal repository root.
                if (pfn.StartsWith("windows.immersivecontrolpanel", StringComparison.OrdinalIgnoreCase))
                {
                    string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "ImmersiveControlPanel", "SystemSettings.exe");
                    if (File.Exists(exe))
                    {
                        using (Icon ico = Icon.ExtractAssociatedIcon(exe))
                        {
                            if (ico != null) return Scale(ico.ToBitmap(), size);
                        }
                    }
                }
                return null;
            }
            string manifest = Path.Combine(root, "AppxManifest.xml");
            if (!File.Exists(manifest)) return null;

            string xml;
            try { xml = File.ReadAllText(manifest); }
            catch { return null; }

            string rel = VisualLogo(xml, appId);
            if (string.IsNullOrEmpty(rel)) return null;
            rel = rel.Trim();
            if (rel.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase)) return null;
            rel = rel.Replace('/', '\\');
            if (Path.IsPathRooted(rel)) return LoadScaled(rel, size);

            string file = Path.Combine(root, rel);
            if (!File.Exists(file)) file = ResolveQualified(root, rel);
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return null;
            return LoadScaled(file, size);
        }

        static string PackageRoot(string pfn)
        {
            string[] bases =
            {
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages",
                @"Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"
            };
            RegistryKey[] roots = { Registry.CurrentUser, Registry.LocalMachine };
            foreach (RegistryKey root in roots)
            {
                foreach (string path in bases)
                {
                    try
                    {
                        using (RegistryKey packages = root.OpenSubKey(path))
                        {
                            if (packages == null) continue;
                            string best = null;
                            int us = pfn.LastIndexOf('_');
                            string baseName = us > 0 ? pfn.Substring(0, us) : pfn;
                            string publisher = us > 0 ? pfn.Substring(us + 1) : "";
                            foreach (string sub in packages.GetSubKeyNames())
                            {
                                bool match;
                                if (publisher.Length > 0)
                                    match = sub.StartsWith(baseName + "_", StringComparison.OrdinalIgnoreCase) &&
                                            sub.EndsWith("__" + publisher, StringComparison.OrdinalIgnoreCase);
                                else
                                    match = sub.StartsWith(pfn + "_", StringComparison.OrdinalIgnoreCase) ||
                                            sub.Equals(pfn, StringComparison.OrdinalIgnoreCase);
                                if (!match) continue;
                                // Prefer the newest version; the repository key name contains version.
                                if (best == null || string.CompareOrdinal(sub, best) > 0) best = sub;
                            }
                            if (best == null) continue;
                            using (RegistryKey pk = packages.OpenSubKey(best))
                            {
                                if (pk == null) continue;
                                object v = pk.GetValue("PackageRootFolder");
                                if (v != null)
                                {
                                    string s = Convert.ToString(v);
                                    if (!string.IsNullOrWhiteSpace(s)) return Environment.ExpandEnvironmentVariables(s);
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            return null;
        }

        static string VisualLogo(string xml, string appId)
        {
            // Restrict to the requested application block first; fall back to the first VisualElements.
            string block = null;
            if (!string.IsNullOrEmpty(appId))
            {
                Match app = Regex.Match(xml,
                    "<Application\\b[^>]*\\bId\\s*=\\s*\"" + Regex.Escape(appId) + "\"[^>]*>(.*?)</Application>",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (app.Success) block = app.Groups[1].Value;
            }
            if (block == null) block = xml;

            string[] names = { "Square44x44Logo", "Square150x150Logo", "Logo", "SmallLogo" };
            foreach (string name in names)
            {
                Match m = Regex.Match(block, "\\b" + name + "\\s*=\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                if (m.Success) return m.Groups[1].Value;
            }
            return null;
        }

        static string ResolveQualified(string root, string rel)
        {
            try
            {
                string dir = Path.GetDirectoryName(Path.Combine(root, rel));
                string name = Path.GetFileNameWithoutExtension(rel);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
                string best = null;
                long bestArea = -1;
                foreach (string f in Directory.GetFiles(dir, name + "*.png"))
                {
                    string fn = Path.GetFileName(f);
                    if (!fn.StartsWith(name + ".", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        using (var b = new Bitmap(f))
                        {
                            long area = (long)b.Width * b.Height;
                            if (area > bestArea) { bestArea = area; best = f; }
                        }
                    }
                    catch { }
                }
                return best;
            }
            catch { return null; }
        }

        static Bitmap LoadScaled(string file, int size)
        {
            using (var src = new Bitmap(file))
                return Scale(src, size);
        }

        static Bitmap Scale(Bitmap src, int size)
        {
            if (src == null) return null;
            var dst = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;
                float scale = Math.Min(size / (float)src.Width, size / (float)src.Height);
                int w = Math.Max(1, (int)Math.Round(src.Width * scale));
                int h = Math.Max(1, (int)Math.Round(src.Height * scale));
                g.DrawImage(src, new Rectangle((size - w) / 2, (size - h) / 2, w, h));
            }
            return dst;
        }
    }
}
