using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace VineWidget
{
    // Small, synchronous thumbnail provider for the shelf cards. It deliberately
    // avoids a background queue: a stale async result was what made 1.4.24 show
    // empty tiles for a moment. Decoding a file or asking the shell for its icon
    // here is bounded and runs on the UI thread only when a card is painted.
    static class ShellThumb
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes,
            ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr hIcon);

        const uint SHGFI_ICON = 0x000000100;
        const uint SHGFI_LARGEICON = 0x000000000;

        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        // Links that resolve to no icon at all are remembered too: without this the paint
        // path would re-run the shell lookup on every frame for a dead shortcut.
        static readonly HashSet<string> misses = new HashSet<string>();
        static readonly object gate = new object();

        public static Bitmap Get(string path, int width, int height)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            if (width < 8 || height < 8) return null;
            string key;
            try
            {
                key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks + "|" + width + "x" + height;
            }
            catch { return null; }

            lock (gate)
            {
                Bitmap cached;
                if (cache.TryGetValue(key, out cached) && cached != null) return cached;
                if (misses.Contains(key)) return null;
            }

            Bitmap bitmap = LoadImage(path, width, height);
            if (bitmap == null) bitmap = LoadIcon(path);

            lock (gate)
            {
                if (bitmap != null)
                {
                    if (cache.Count >= 96)
                    {
                        foreach (Bitmap old in cache.Values)
                            if (old != null) old.Dispose();
                        cache.Clear();
                    }
                    cache[key] = bitmap;
                }
                else
                {
                    if (misses.Count >= 300) misses.Clear();
                    misses.Add(key);
                }
            }
            return bitmap;
        }

        static bool IsImage(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" ||
                ext == ".gif" || ext == ".tif" || ext == ".tiff" || ext == ".webp";
        }

        static Bitmap LoadImage(string path, int width, int height)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image source = Image.FromStream(stream, false, false))
                {
                    Bitmap target = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(target))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        float scale = Math.Min((float)width / source.Width, (float)height / source.Height);
                        int w = Math.Max(1, (int)Math.Round(source.Width * scale));
                        int h = Math.Max(1, (int)Math.Round(source.Height * scale));
                        g.DrawImage(source, (width - w) / 2, (height - h) / 2, w, h);
                    }
                    return target;
                }
            }
            catch
            {
                return null;
            }
        }

        // Reading the icon straight from a .lnk keeps the shell's shortcut badge (the blue
        // arrow Windows 11 stamps on every link). The shelf should show the app's own icon,
        // so resolve the link first: its IconLocation, then its target. Only UWP links fall
        // back to the link itself — they point at explorer.exe and carry their identity in
        // the arguments, so the target icon would be Explorer's.
        static string IconSource(string path)
        {
            if (!string.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase)) return path;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return "";
                object shell = Activator.CreateInstance(shellType);
                object link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
                if (link == null) return "";
                Type linkType = link.GetType();
                string icon = linkType.InvokeMember("IconLocation", BindingFlags.GetProperty, null, link, null) as string;
                string target = linkType.InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null) as string;
                if (!string.IsNullOrEmpty(icon))
                {
                    string file = icon.Trim();
                    int comma = file.LastIndexOf(',');
                    if (comma > 1) file = file.Substring(0, comma);
                    if (file.Length > 0 && File.Exists(file)) return file;
                }
                if (!string.IsNullOrEmpty(target) && File.Exists(target)) return target;
                // A packaged (UWP/MSIX) link has no target file; its identity lives in the
                // AppUserModelID, so ask the shell for that package's icon instead.
                string aumid = PackagedId(path);
                if (aumid != null) return "shell:AppsFolder\\" + aumid;
            }
            catch { }
            // Nothing usable: report no icon at all. Falling back to the link file would
            // paint the shortcut badge again, which is exactly what this lookup avoids.
            return "";
        }

        static string PackagedId(string lnk)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(lnk);
                // The AUMID lives in the link's IDList as single-byte ANSI. Decoding the whole
                // file as UTF-16 (the old attempt) paired "flutter" into CJK glyphs, so the
                // pattern never matched and every packaged app fell back to a folder glyph.
                // Scan byte-per-char first, then UTF-16 as a second chance.
                Match m = Regex.Match(ByteWide(bytes), @"[A-Za-z0-9_.\-]{3,}![A-Za-z0-9_.\-]{2,}");
                if (!m.Success)
                    m = Regex.Match(Encoding.Unicode.GetString(bytes), @"[A-Za-z0-9_.\-]{3,}![A-Za-z0-9_.\-]{2,}");
                return m.Success ? m.Value : null;
            }
            catch { return null; }
        }

        static string ByteWide(byte[] bytes)
        {
            char[] chars = new char[bytes.Length];
            for (int i = 0; i < bytes.Length; i++) chars[i] = (char)bytes[i];
            return new string(chars);
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SIZE
        {
            public int cx;
            public int cy;
            public SIZE(int x, int y) { cx = x; cy = y; }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHCreateItemFromParsingName(string name, IntPtr bind, ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out object ppv);

        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr handle);

        // SHGetFileInfo cannot open a "shell:AppsFolder\…" string, so a packaged (MSIX/UWP)
        // app needs the shell item factory: it renders the package logo exactly as Explorer
        // does, without the shortcut badge a .lnk would carry.
        static Bitmap LoadShellItem(string parseName, int size)
        {
            object item = null;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                if (SHCreateItemFromParsingName(parseName, IntPtr.Zero, ref iid, out item) != 0) return null;
                IShellItemImageFactory factory = item as IShellItemImageFactory;
                if (factory == null) return null;
                IntPtr hbm;
                if (factory.GetImage(new SIZE(size, size), 0x1, out hbm) != 0 || hbm == IntPtr.Zero) return null;
                try
                {
                    using (Image source = Image.FromHbitmap(hbm))
                    {
                        Bitmap target = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(target))
                        {
                            g.Clear(Color.Transparent);
                            g.DrawImage(source, 0, 0, target.Width, target.Height);
                        }
                        return target;
                    }
                }
                finally { DeleteObject(hbm); }
            }
            catch { return null; }
            finally
            {
                if (item != null) Marshal.ReleaseComObject(item);
            }
        }

        // File-type icon only: never decodes the file, so a photo shows the same generic picture
        // icon as Explorer's list view instead of a preview. 「常用文档」 lists names, and a 20 px
        // preview is unreadable while costing a full image decode per repaint.
        public static Bitmap GetIcon(string path, int px)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            if (px < 8) return null;
            string key;
            try { key = path + "|type-icon|" + File.GetLastWriteTimeUtc(path).Ticks + "|" + px; }
            catch { return null; }

            lock (gate)
            {
                Bitmap cached;
                if (cache.TryGetValue(key, out cached) && cached != null) return cached;
                if (misses.Contains(key)) return null;
            }

            Bitmap scaled = null;
            Bitmap source = LoadIcon(path);
            if (source != null)
            {
                try
                {
                    scaled = new Bitmap(px, px, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(scaled))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        float scale = Math.Min((float)px / source.Width, (float)px / source.Height);
                        float w = Math.Max(1f, source.Width * scale), h = Math.Max(1f, source.Height * scale);
                        g.DrawImage(source, (px - w) / 2f, (px - h) / 2f, w, h);
                    }
                }
                catch { scaled = null; }
                source.Dispose();
            }

            lock (gate)
            {
                if (scaled != null)
                {
                    if (cache.Count >= 96)
                    {
                        foreach (Bitmap old in cache.Values)
                            if (old != null) old.Dispose();
                        cache.Clear();
                    }
                    cache[key] = scaled;
                }
                else
                {
                    if (misses.Count >= 300) misses.Clear();
                    misses.Add(key);
                }
            }
            return scaled;
        }

        static Bitmap LoadShellIcon(string iconPath)
        {
            SHFILEINFO info = new SHFILEINFO();
            try
            {
                IntPtr result = SHGetFileInfo(iconPath, 0, ref info, (uint)Marshal.SizeOf(info), SHGFI_ICON | SHGFI_LARGEICON);
                if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
                using (Icon icon = Icon.FromHandle(info.hIcon))
                {
                    Bitmap source = icon.ToBitmap();
                    Bitmap target = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(target))
                    {
                        g.Clear(Color.Transparent);
                        g.DrawImage(source, 0, 0, target.Width, target.Height);
                    }
                    source.Dispose();
                    return target;
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                if (info.hIcon != IntPtr.Zero) DestroyIcon(info.hIcon);
            }
        }

        static Bitmap LoadIcon(string path)
        {
            string iconPath = IconSource(path);
            Bitmap bitmap = null;
            if (iconPath.Length > 0)
            {
                if (iconPath.StartsWith("shell:AppsFolder", StringComparison.OrdinalIgnoreCase))
                    bitmap = LoadShellItem(iconPath, 96);
                if (bitmap == null) bitmap = LoadShellIcon(iconPath);
            }
            // Still nothing: the resolver could not read this shortcut (empty TargetPath, a
            // relative target, a link only the shell can follow). Ask the shell to render the
            // link itself. That may add the shortcut badge, but a real app icon beats a folder.
            if (bitmap == null &&
                string.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(iconPath, path, StringComparison.OrdinalIgnoreCase))
                bitmap = LoadShellIcon(path);
            return bitmap;
        }
    }
}
