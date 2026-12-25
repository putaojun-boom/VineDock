// DockForm — Icons part.
// Split out of VineDockMain.cs. Same class, same members, no logic changes.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VineDock
{
    sealed partial class DockForm : Form
    {
        readonly Dictionary<string, KeyValuePair<long, DateTime>> iconStamp = new Dictionary<string, KeyValuePair<long, DateTime>>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> prevKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // A pinned target's timestamp only changes when the file behind it is replaced, so the scan does not
        // need to stat every target on every pass: the answer is reused for ten seconds. Keyed by path, so a
        // replaced executable is still noticed within one scan after the entry expires.
        static readonly Dictionary<string, KeyValuePair<long, long>> stampCache = new Dictionary<string, KeyValuePair<long, long>>(StringComparer.OrdinalIgnoreCase);
        static readonly object stampGate = new object();
        const int StampTtl = 10000;
        const int StampLimit = 512;

        internal static long FileStamp(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length <= 2 || path[1] != ':') return 0;
            long now = Environment.TickCount;
            lock (stampGate)
            {
                KeyValuePair<long, long> hit;
                if (stampCache.TryGetValue(path, out hit) && now - hit.Key >= 0 && now - hit.Key < StampTtl) return hit.Value;
            }
            long stamp = 0;
            try { if (File.Exists(path)) stamp = File.GetLastWriteTimeUtc(path).Ticks; } catch { }
            lock (stampGate)
            {
                // 2.3.1: bound the path table so it cannot grow with every file the dock ever showed.
                if (stampCache.Count >= StampLimit)
                {
                    foreach (string k in stampCache.Keys.ToArray())
                    {
                        KeyValuePair<long, long> e = stampCache[k];
                        if (now - e.Key >= StampTtl || now - e.Key < 0) stampCache.Remove(k);
                    }
                    if (stampCache.Count >= StampLimit) stampCache.Clear();
                }
                stampCache[path] = new KeyValuePair<long, long>(now, stamp);
            }
            return stamp;
        }

        // These fixed slots own their artwork: the island and widget tiles load an embedded PNG and the
        // power button uses PowerDockArt.png. They are not shell shortcuts, so sending them through the
        // generic IconWorker falls back to Logo() and overwrites the real tile with the placeholder. That
        // made the adjacent island and power slots show the same brand logo after a theme refresh.
        static bool IsManagedIconTarget(string target)
        {
            return string.Equals(target, "@system", StringComparison.OrdinalIgnoreCase)
                || string.Equals(target, "@island", StringComparison.OrdinalIgnoreCase)
                || string.Equals(target, "@power", StringComparison.OrdinalIgnoreCase)
                || string.Equals(target, "@widgets", StringComparison.OrdinalIgnoreCase);
        }

        static string IconKey(Item it)
        {
            bool shared = (it.Kind == Kind.Url && !it.Target.StartsWith("http", StringComparison.OrdinalIgnoreCase)) || it.Kind == Kind.Start || it.Kind == Kind.Mission || it.Kind == Kind.Launchpad;
            return shared ? "@" + it.Kind : it.Kind == Kind.Trash ? "@Trash" + DockScan.TrashFull() : it.Target;
        }

        readonly Stopwatch iconBatch=new Stopwatch();
        bool iconPaintPosted;
        Bitmap GetIcon(Item it, bool force = false)
        {
            Program.Mark = "GetIcon " + it.Target;
            // Built-in fixed slots keep the bitmap their factory supplied; never ask the shell worker for them.
            if (IsManagedIconTarget(it.Target)) return it.Icon ?? Logo();
            string key = IconKey(it);
            bool shared = key.StartsWith("@");
            // Disk cache for stable icons (not http site icons, which start as a globe, nor the changing Trash / coloured folders).
            bool disk = it.Kind != Kind.Trash && it.Kind != Kind.Folder && !(it.Kind == Kind.Url && it.Target.StartsWith("http", StringComparison.OrdinalIgnoreCase));
            Bitmap bmp;
            if (iconCache.TryGetValue(key, out bmp))
            {
                // Refresh: the exe changed on disk, the entry is 10 minutes old, or a new window just appeared.
                // The refresh runs in the background; the current icon keeps showing until the new one is ready.
                if (!shared && it.Kind != Kind.Trash && it.Kind != Kind.Folder)
                {
                    KeyValuePair<long, DateTime> st; long stamp = DockScan.Stamp(it.Target);
                    if (force || !iconStamp.TryGetValue(key, out st) || st.Key != stamp || DateTime.UtcNow - st.Value > TimeSpan.FromMinutes(10))
                    {
                        iconStamp[key] = new KeyValuePair<long, DateTime>(stamp, DateTime.UtcNow);
                        IconWorker.Request(this, key, it, disk, true, 0);
                    }
                }
                return bmp;
            }
            // New icon: the worker loads it (disk cache first) or builds it. Wait a moment so it usually appears at once;
            // otherwise a placeholder shows and the real icon is swapped in when ready (IconReady).
            int wait=items.Count==0?Math.Max(0,24-(int)iconBatch.ElapsedMilliseconds):0;
            bmp = IconWorker.Request(this, key, it, disk, force, wait);
            if (bmp != null)
            {
                iconCache[key] = bmp;
                iconStamp[key] = new KeyValuePair<long, DateTime>(DockScan.Stamp(it.Target), DateTime.UtcNow);
                return bmp;
            }
            return placeholder ?? (placeholder = Tile(Logo()));
        }
        static Bitmap placeholder;

        // 2.3.1: replaced or evicted bitmaps are released one generation later, after the on-screen pass that
        // could still be drawing them has finished. Deterministic GDI+ release instead of waiting for the GC.
        readonly List<Bitmap> retiredIcons = new List<Bitmap>();
        void RetireIcon(Bitmap b)
        {
            if (b == null || b == placeholder) return;
            retiredIcons.Add(b);
        }
        void FlushRetired()
        {
            foreach (Bitmap b in retiredIcons) { try { b.Dispose(); } catch { } }
            retiredIcons.Clear();
        }

        void IconReady(string key, Bitmap bmp)
        {
            // A late or stale worker result must never replace the island / power / widget artwork.
            if (IsManagedIconTarget(key)) { if (bmp != null && bmp != placeholder) bmp.Dispose(); return; }
            Bitmap old;
            if (iconCache.TryGetValue(key, out old) && !ReferenceEquals(old, bmp)) RetireIcon(old);
            iconCache[key] = bmp;
            iconStamp[key] = new KeyValuePair<long, DateTime>(DockScan.Stamp(key.StartsWith("@") ? null : key), DateTime.UtcNow);
            // Patch the icon in place. Rebuilding the whole dock for every icon that finishes made
            // startup do several full entry/icon passes; the icon slot is enough to repaint.
            bool hit = false;
            foreach (Item it in items)
            {
                if (IsManagedIconTarget(it.Target)) continue;
                if (it.Kind == Kind.Bundle && it.Members != null && it.Members.Count > 0)
                {
                    bool memberHit = false;
                    foreach (Item member in it.Members)
                    {
                        if (!string.Equals(IconKey(member), key, StringComparison.OrdinalIgnoreCase)) continue;
                        member.ReleaseSizes();
                        member.Icon = bmp;
                        memberHit = true;
                    }
                    if (memberHit)
                    {
                        // A bundle tile is composed from its first four member icons, so refresh it too.
                        Bitmap composed = SnapGroups.ComposeBundle(it.Members.Take(4).Select(m => m.Icon ?? Logo()).ToList(),
                            VineWidget.Themes.Get(VineWidgetTheme.ToWidget(Theme.Current)).Light);
                        if (composed != null)
                        {
                            if (it.OwnedSnapshotTile != null && !ReferenceEquals(it.OwnedSnapshotTile, composed)) RetireIcon(it.OwnedSnapshotTile);
                            it.ReleaseSizes();
                            it.OwnedSnapshotTile = composed;
                            it.Icon = composed;
                        }
                        hit = true;
                    }
                    continue;
                }
                if (string.Equals(IconKey(it), key, StringComparison.OrdinalIgnoreCase)) { it.ReleaseSizes(); it.Icon = bmp; hit = true; }
            }
            if(hit && !iconPaintPosted && IsHandleCreated && !IsDisposed){
                iconPaintPosted=true;
                BeginInvoke((Action)delegate{
                    iconPaintPosted=false;
                    if(!IsDisposed)Redraw();
                });
            }
        }

        static bool IsWebFallback(Item it)
        {
            // A web app with no icon found yet shows the logo for now: don't let that stick on disk.
            return it.Kind == Kind.App && it.WinIcon == null && Pwa.IsWebAppId(Pwa.IdOfTarget(it.Target)) && Pwa.IconForId(Pwa.IdOfTarget(it.Target), it.Label) == null;
        }

        static Bitmap BuildIcon(Item it)
        {
            // Built-in fixed slots have no shell target to resolve; returning null makes the worker drop
            // them instead of caching Logo() under @island/@power/@widgets.
            if (IsManagedIconTarget(it.Target)) return null;
            if (it.Target == UacTarget) { try { return Tile(SystemIcons.Shield.ToBitmap()); } catch { } }
            // Load the built-in feature artwork straight off disk. The shell's icon cache (SHGetFileInfo) keeps
            // handing back the previous picture for a shortcut whose .ico was replaced in place, which is why a
            // new settings/mirror icon never showed up on the dock after an upgrade.
            string featureIco = IsSettingsTarget(it.Target) ? "settings.ico"
                : IsMirrorTarget(it.Target) ? "mirror.ico" : null;
            if (featureIco != null)
            {
                Bitmap own = LoadIcoDirect(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, featureIco), IconSource);
                if (own != null) return Tile(own);
            }
            if (it.Kind == Kind.App)
            {
                Bitmap cust = IconChoice.Custom(it.Target, it.Label);
                if (cust != null) return Tile(cust);
            }
            // An installed icon pack wins when it has a macOS counterpart for this app.
            Bitmap packed = IconPack.ForItem(it.Kind, it.Target, it.Label);
            if (packed != null) return packed;

            switch (it.Kind)
            {
                case Kind.Start:
                    return StartIcon();
                case Kind.Mission:
                    return MissionIcon();
                case Kind.Launchpad:
                    return LaunchpadIcon();
                case Kind.Trash:
                    return TrashIcon(RecycleBin.IsFull());
                case Kind.Folder:
                    // Folders keep their own artwork, like the folder stacks in the macOS dock.
                    return FolderColor.Apply(it.Target, LoadShellIcon(it.Target, 0, 0) ?? Logo());
                case Kind.Url:
                    // Drawn here instead of asking Windows for the ".url" icon: that lookup runs the browser's icon
                    // handler, which tries to write to the Favorites folder and trips Controlled Folder Access.
                    if (it.Target.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)) return GearIcon();
                    Bitmap site = SiteIcons.Get(it.Target); // the site's own icon once fetched; globe until then
                    return site != null ? Tile(ScaleIcon(site)) : WebIcon();
                default:
                    if (ShellIcons.IsAppsFolderItem(it.Target))
                    {
                        bool isWeb = Pwa.IsWebAppId(Pwa.IdOfTarget(it.Target));
                        Bitmap webIcon = isWeb ? Pwa.IconForId(Pwa.IdOfTarget(it.Target), it.Label) : null; // web apps keep their own icon
                        if (webIcon == null && it.WinIcon != null) webIcon = it.WinIcon; // else the icon the app's own window carries
                        if (isWeb && webIcon == null) return Tile(Logo()); // never fall back to the browser's icon
                        return AppTile(it, webIcon ?? ShellIcons.Load(it.Target, IconSource) ?? Logo());
                    }

                    Bitmap icon = null;
                    // 1) the Start-menu entry of the window's own app id; 2) one whose name matches (Store exes)
                    string aumid = it.Aumid;
                    if (aumid == null && it.Target.IndexOf("WindowsApps", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var listed = AppDirectory.Match(it.Label);
                        if (listed != null) aumid = listed.Value.Value;
                    }
                    if (aumid != null)
                    {
                        icon = ShellIcons.Load(ShellIcons.AppsFolderPrefix + aumid, IconSource);
                        if (icon != null && IsBlank(icon)) { icon.Dispose(); icon = null; }
                        if (icon != null) return AppTile(it, icon);
                    }
                    // 3) a sibling <exe>AppIcon.ico (e.g. Codex helper Skydive.exe ships SkydiveAppIcon.ico
                    // next to an exe with no embedded icon); 4) the exe's shell icon, unless it came back
                    // empty; 5) the associated icon; 6) the generic app icon
                    string siblingIco = SiblingAppIconPath(it.Target);
                    if (siblingIco != null)
                    {
                        Bitmap own = LoadIcoDirect(siblingIco, IconSource);
                        if (own != null) return AppTile(it, ScaleIcon(own));
                    }
                    icon = LoadShellIcon(it.Target, 0, 0);
                    if (icon != null && IsBlank(icon)) { icon.Dispose(); icon = null; }
                    if (icon == null)
                    {
                        try { using (Icon i = Icon.ExtractAssociatedIcon(it.Target)) icon = ScaleIcon(i.ToBitmap()); if (IsBlank(icon)) { icon.Dispose(); icon = Logo(); } }
                        catch { icon = Logo(); }
                    }
                    return AppTile(it, icon);
            }
        }

        // Pulls the 256px shell icon so it stays sharp when zoomed.
        // The icon a program ships with, straight from its own executable. The tray's IconSnapshot is what that
        // app last painted (a badge, a dark-mode variant, a status glyph), which differs between machines -- so
        // every panel row uses this instead, and a fresh install looks the same as the machine it came from.
        static string SiblingAppIconPath(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
                string dir = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(dir)) return null;
                string ico = Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + "AppIcon.ico");
                return File.Exists(ico) ? ico : null;
            }
            catch { return null; }
        }

        internal static Bitmap AppIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            string appIco = SiblingAppIconPath(path);
            if (appIco != null)
            {
                Bitmap own = LoadIcoDirect(appIco, IconSource);
                if (own != null) return ScaleIcon(own);
            }
            try { if (!File.Exists(path)) return null; } catch { return null; }
            try { Bitmap b = LoadShellIcon(path, 0, 0); if (b != null) return b; } catch { }
            try
            {
                using (Icon i = Icon.ExtractAssociatedIcon(path))
                    if (i != null) return ScaleIcon(i.ToBitmap());
            }
            catch { }
            return null;
        }

        internal static Bitmap LoadShellIcon(string path, uint extraFlags, uint attrs)
        {
            try
            {
                var info = new NativeMethods.SHFILEINFO();
                IntPtr ok = NativeMethods.SHGetFileInfo(path, attrs, ref info, (uint)Marshal.SizeOf(info), SHGFI_SYSICONINDEX | extraFlags);
                Guid iid = typeof(NativeMethods.IImageList).GUID;
                NativeMethods.IImageList list;
                if (ok != IntPtr.Zero && NativeMethods.SHGetImageList(SHIL_JUMBO, ref iid, out list) == 0)
                {
                    IntPtr hIcon = IntPtr.Zero;
                    list.GetIcon(info.iIcon, ILD_TRANSPARENT, ref hIcon);
                    Marshal.ReleaseComObject(list);
                    if (hIcon != IntPtr.Zero)
                    {
                        Bitmap big;
                        big = ShellIcons.FromHIcon(hIcon);
                        if (big == null) using (Icon icon = Icon.FromHandle(hIcon)) big = icon.ToBitmap();
                        NativeMethods.DestroyIcon(hIcon);
                        return ScaleIcon(big);
                    }
                }
            }
            catch { }
            return null;
        }

        // macOS-style trash: a tapered wire-mesh can with a rim; crumpled paper peeks out when it is full.
        static Bitmap TrashIcon(bool full)
        {
            try
            {
                int S = IconSource;
                var bmp = new Bitmap(S, S);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float cx = S / 2f, top = S * 0.20f, bot = S * 0.90f, tw = S * 0.31f, bw = S * 0.235f;
                    float rimH = S * 0.075f;
                    if (full)
                    {
                        using (var paper = new SolidBrush(Color.FromArgb(235, 244, 246, 250)))
                        using (var pen = new Pen(Color.FromArgb(120, 150, 156, 170), 1.5f))
                        {
                            g.FillPolygon(paper, new[] { new PointF(cx - tw * 0.8f, top + rimH), new PointF(cx - tw * 0.45f, top - S * 0.07f), new PointF(cx - tw * 0.05f, top - S * 0.02f), new PointF(cx + tw * 0.35f, top - S * 0.09f), new PointF(cx + tw * 0.8f, top + rimH) });
                            g.DrawLines(pen, new[] { new PointF(cx - tw * 0.45f, top - S * 0.07f), new PointF(cx - tw * 0.05f, top - S * 0.02f), new PointF(cx + tw * 0.35f, top - S * 0.09f) });
                        }
                    }
                    var body = new[] { new PointF(cx - tw, top), new PointF(cx + tw, top), new PointF(cx + bw, bot), new PointF(cx - bw, bot) };
                    using (var bodyBrush = new LinearGradientBrush(new RectangleF(cx - tw, top, tw * 2, bot - top), Color.FromArgb(215, 214, 220, 230), Color.FromArgb(215, 150, 158, 172), 90f))
                    using (var edge = new Pen(Color.FromArgb(235, 255, 255, 255), 2.2f))
                    using (var mesh = new Pen(Color.FromArgb(130, 110, 118, 134), 1.6f))
                    {
                        g.FillPolygon(bodyBrush, body);
                        for (int i = -2; i <= 2; i++)
                        {
                            float k = i / 3f;
                            g.DrawLine(mesh, cx + tw * k * 0.95f, top + rimH, cx + bw * k * 0.95f, bot - S * 0.03f);
                        }
                        for (int j = 1; j <= 3; j++)
                        {
                            float y = top + rimH + (bot - top - rimH) * j / 4.2f;
                            float w = tw + (bw - tw) * (y - top) / (bot - top);
                            g.DrawLine(mesh, cx - w * 0.97f, y, cx + w * 0.97f, y);
                        }
                        g.DrawPolygon(edge, body);
                    }
                    using (var rimBrush = new SolidBrush(Color.FromArgb(240, 232, 236, 244)))
                    using (var rimPen = new Pen(Color.FromArgb(200, 120, 128, 144), 1.2f))
                    using (GraphicsPath rim = RoundedRect(new RectangleF(cx - tw - S * 0.03f, top - rimH * 0.5f, (tw + S * 0.03f) * 2, rimH), rimH / 2f))
                    {
                        g.FillPath(rimBrush, rim);
                        g.DrawPath(rimPen, rim);
                    }
                }
                return bmp;
            }
            catch { }
            try
            {
                int idx = RecycleBin.IconIndex(full);
                Guid iid = typeof(NativeMethods.IImageList).GUID;
                NativeMethods.IImageList list;
                if (idx >= 0 && NativeMethods.SHGetImageList(SHIL_JUMBO, ref iid, out list) == 0)
                {
                    IntPtr hIcon = IntPtr.Zero;
                    list.GetIcon(idx, ILD_TRANSPARENT, ref hIcon);
                    Marshal.ReleaseComObject(list);
                    if (hIcon != IntPtr.Zero)
                    {
                        Bitmap big = ShellIcons.FromHIcon(hIcon);
                        if (big == null) using (Icon icon = Icon.FromHandle(hIcon)) big = icon.ToBitmap();
                        NativeMethods.DestroyIcon(hIcon);
                        return ScaleIcon(big);
                    }
                }
            }
            catch { }
            return Logo();
        }

        static Bitmap ScaleIcon(Bitmap src)
        {
            var dst = new Bitmap(IconSource, IconSource);
            using (src)
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.Transparent);
                g.DrawImage(src, 0, 0, IconSource, IconSource);
            }
            return dst;
        }

        // Normalised app icon. Apps without a matching icon in the pack get the same soft
        // rounded-square plate macOS uses, with the original artwork inset, so Launchpad and
        // the dock no longer mix flat Windows glyphs with the Apple set. Built-in VineDock
        // entries (settings, mirror, island) keep their own finished tiles.
        static Bitmap AppTile(Item it, Bitmap icon)
        {
            if (it == null || it.Kind != Kind.App) return Tile(icon);
            if (IconChoice.Mode(it.Target, it.Label) == "orig") return Tile(icon);
            return AppTileFor(it.Target, icon);
        }

        internal static Bitmap AppTileFor(string target, Bitmap icon)
        {
            if (IsFeatureShortcut(target) || IsIslandTarget(target) ||
                string.Equals(target, "@island", StringComparison.OrdinalIgnoreCase) ||
                // The power tile draws its own dark rounded square edge to edge; wrapping it in
                // ApplePlate left a white rim around it, which is what set it apart from the fixed row.
                string.Equals(target, "@power", StringComparison.OrdinalIgnoreCase) ||
                VineWidgetApp.IsTarget(target))
                return Tile(icon);
            return ApplePlate(Tile(icon));
        }

        static Bitmap ApplePlate(Bitmap inner)
        {
            int S = IconSource;
            var dst = new Bitmap(S, S);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                var plate = new RectangleF(S * 0.035f, S * 0.035f, S * 0.93f, S * 0.93f);
                float radius = S * 0.225f;
                // A barely-there drop shadow keeps light plates readable on the dock glass.
                using (GraphicsPath sh = RoundedRect(new RectangleF(plate.X, plate.Y + S * 0.012f, plate.Width, plate.Height), radius))
                using (var shb = new SolidBrush(Color.FromArgb(38, 0, 0, 0)))
                    g.FillPath(shb, sh);
                using (GraphicsPath path = RoundedRect(plate, radius))
                using (var fill = new LinearGradientBrush(plate, Color.FromArgb(255, 250, 250, 252), Color.FromArgb(255, 224, 224, 231), 90f))
                using (var edge = new Pen(Color.FromArgb(45, 70, 70, 82), Math.Max(1f, S / 128f)))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(edge, path);
                }
                int size = Math.Max(1, (int)Math.Round(S * 0.72));
                int x = (S - size) / 2, y = (S - size) / 2;
                using (var ia = new System.Drawing.Imaging.ImageAttributes())
                {
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(inner, new Rectangle(x, y, size, size), 0, 0, inner.Width, inner.Height, GraphicsUnit.Pixel, ia);
                }
            }
            inner.Dispose();
            return dst;
        }

        // Normalises an icon onto a transparent square canvas. No plate is drawn behind it any more: the
        // reference dock shows the raw artwork, so a light icon no longer sits on a dark tile and a dark icon
        // no longer sits on a white one (that plate is what read as a black or white edge around the icons).
        internal static Bitmap Tile(Bitmap icon)
        {
            int S = IconSource;
            // Icons that already are a full rounded-square tile (macOS-style, transparent corners) keep their own shape:
            // scaled so the tile fills the slot.
            Rectangle full;
            var tile = new Bitmap(S, S);
            using (Graphics g = Graphics.FromImage(tile))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                if (IsFullTile(icon, out full))
                {
                    // Bounds were sampled on a coarse grid with A>100, which clips the soft anti-aliased rim: grow the crop so the edge stays smooth.
                    int pad = Math.Max(2, full.Width / 40);
                    var crop = Rectangle.Intersect(new Rectangle(full.X - pad, full.Y - pad, full.Width + 2 * pad, full.Height + 2 * pad), new Rectangle(0, 0, icon.Width, icon.Height));
                    using (var ia = new System.Drawing.Imaging.ImageAttributes())
                    {
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(icon, new Rectangle(1, 1, S - 2, S - 2), crop.X, crop.Y, crop.Width, crop.Height, GraphicsUnit.Pixel, ia);
                    }
                }
                else
                {
                    // Everything else keeps its own silhouette: contain-fit, centred, transparent around it.
                    float k = Math.Min((float)(S - 2) / icon.Width, (float)(S - 2) / icon.Height);
                    int w = Math.Max(1, (int)Math.Round(icon.Width * k)), h = Math.Max(1, (int)Math.Round(icon.Height * k));
                    using (var ia = new System.Drawing.Imaging.ImageAttributes())
                    {
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(icon, new Rectangle((S - w) / 2, (S - h) / 2, w, h), 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel, ia);
                    }
                }
            }
            icon.Dispose();
            return tile;
        }

        // A "full tile" icon: transparent corners, and a large, almost solid, roughly square body (bounds filled > 85%).
        static bool IsFullTile(Bitmap icon, out Rectangle bounds)
        {
            bounds = Rectangle.Empty;
            try
            {
                int w = icon.Width, h = icon.Height, minX = w, minY = h, maxX = -1, maxY = -1;
                for (int y = 0; y < h; y += 2)
                    for (int x = 0; x < w; x += 2)
                        if (icon.GetPixel(x, y).A > 100)
                        {
                            if (x < minX) minX = x; if (x > maxX) maxX = x;
                            if (y < minY) minY = y; if (y > maxY) maxY = y;
                        }
                if (maxX < 0) return false;
                int bw = maxX - minX + 2, bh = maxY - minY + 2;
                if (bw < w * 0.6 || bh < h * 0.6 || Math.Abs(bw - bh) > Math.Max(bw, bh) * 0.06) return false;
                if (icon.GetPixel(minX, minY).A > 100) return false; // top-left corner of the body must be rounded away
                int solid = 0, total = 0;
                for (int y = minY; y <= maxY; y += 2)
                    for (int x = minX; x <= maxX; x += 2) { total++; if (icon.GetPixel(x, y).A > 200) solid++; }
                if (total == 0 || solid < total * 0.85) return false;
                bounds = new Rectangle(minX, minY, bw, bh);
                return true;
            }
            catch { return false; }
        }

        // The VineDock logo (embedded exe icon): used for every window and as the fallback so no icon is ever empty.
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, IntPtr[] icons, uint[] ids, uint n, uint flags);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        // The embedded logo at an exact size (crisp: picks the matching frame from the exe's icon group instead of upscaling 32 px).
        static Icon LogoSized(int px)
        {
            try
            {
                var h = new IntPtr[1]; var id = new uint[1];
                if (PrivateExtractIcons(Application.ExecutablePath, 0, px, px, h, id, 1, 0) == 1 && h[0] != IntPtr.Zero)
                    using (Icon tmp = Icon.FromHandle(h[0])) { Icon c = (Icon)tmp.Clone(); DestroyIcon(h[0]); return c; }
            }
            catch { }
            return null;
        }
        internal static Icon LogoIcon()
        {
            Icon i = LogoSized(48); if (i != null) return i;
            try { i = Icon.ExtractAssociatedIcon(Application.ExecutablePath); if (i != null) return i; } catch { }
            return SystemIcons.Application;
        }
        internal static Bitmap Logo()
        {
            using (Icon i = LogoSized(256) ?? LogoIcon()) return ScaleIcon(i.ToBitmap());
        }
        // True when (nearly) every pixel is transparent: the shell returns that for some Store exes.
        static bool IsBlank(Bitmap icon)
        {
            try
            {
                for (int y = 0; y < icon.Height; y += 4)
                    for (int x = 0; x < icon.Width; x += 4)
                        if (icon.GetPixel(x, y).A > 16) return false;
            }
            catch { return false; }
            return true;
        }


        // A gear on a graphite plate: the Settings icon when no icon pack is installed.
        static Bitmap GearIcon()
        {
            int S = IconSource;
            var bmp = new Bitmap(S, S);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new RectangleF(1.5f, 1.5f, S - 3, S - 3);
                using (GraphicsPath plate = RoundedRect(rect, S * 0.225f))
                using (var fill = new LinearGradientBrush(rect, Color.FromArgb(172, 178, 190), Color.FromArgb(98, 103, 116), 90f))
                using (var rim = new Pen(Color.FromArgb(120, 255, 255, 255), 1.5f))
                {
                    g.FillPath(fill, plate);
                    g.DrawPath(rim, plate);
                }

                // Eight teeth around a ring, with a hole in the middle.
                float c = S / 2f, outer = S * 0.33f, inner = S * 0.255f;
                const int teeth = 8;
                var points = new List<PointF>();
                for (int i = 0; i < teeth; i++)
                {
                    double a0 = Math.PI * 2 * i / teeth;
                    double step = Math.PI * 2 / teeth;
                    foreach (double[] p in new[] { new[] { 0.0, inner }, new[] { 0.16, outer }, new[] { 0.34, outer }, new[] { 0.5, inner } })
                    {
                        double a = a0 + step * p[0];
                        points.Add(new PointF(c + (float)(Math.Cos(a) * p[1]), c + (float)(Math.Sin(a) * p[1])));
                    }
                }
                using (var gear = new GraphicsPath())
                {
                    gear.AddPolygon(points.ToArray());
                    gear.AddEllipse(c - S * 0.1f, c - S * 0.1f, S * 0.2f, S * 0.2f); // hole (even-odd fill)
                    using (var body = new LinearGradientBrush(rect, Color.FromArgb(250, 250, 252), Color.FromArgb(214, 218, 226), 90f))
                        g.FillPath(body, gear);
                }
            }
            return bmp;
        }

        // A globe on a blue plate for websites and other links.
        static Bitmap WebIcon()
        {
            int S = IconSource;
            var bmp = new Bitmap(S, S);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new RectangleF(1.5f, 1.5f, S - 3, S - 3);
                using (GraphicsPath plate = RoundedRect(rect, S * 0.225f))
                using (var fill = new LinearGradientBrush(rect, Color.FromArgb(90, 190, 255), Color.FromArgb(10, 110, 230), 90f))
                using (var rim = new Pen(Color.FromArgb(120, 255, 255, 255), 1.5f))
                {
                    g.FillPath(fill, plate);
                    g.DrawPath(rim, plate);
                }

                float c = S / 2f, r = S * 0.30f;
                using (var pen = new Pen(Color.FromArgb(240, 255, 255, 255), 2.6f))
                {
                    g.DrawEllipse(pen, c - r, c - r, r * 2, r * 2);
                    g.DrawEllipse(pen, c - r * 0.45f, c - r, r * 0.9f, r * 2);   // meridian
                    g.DrawLine(pen, c - r, c, c + r, c);                         // equator
                    g.DrawArc(pen, c - r, c - r * 0.55f, r * 2, r * 1.1f, 0, 180); // parallels
                    g.DrawArc(pen, c - r, c - r * 0.55f, r * 2, r * 1.1f, 180, 180);
                }
            }
            return bmp;
        }

        // Three overlapping windows on a dark plate, like the Mission Control icon.
        static Bitmap MissionIcon()
        {
            int S = IconSource;
            var bmp = new Bitmap(S, S);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new RectangleF(1.5f, 1.5f, S - 3, S - 3);
                using (GraphicsPath plate = RoundedRect(rect, S * 0.225f))
                using (var fill = new LinearGradientBrush(rect, Color.FromArgb(70, 74, 96), Color.FromArgb(28, 30, 42), 90f))
                using (var rim = new Pen(Color.FromArgb(110, 255, 255, 255), 1.5f))
                {
                    g.FillPath(fill, plate);
                    g.DrawPath(rim, plate);
                }

                float w = S * 0.30f, h = S * 0.22f;
                DrawWindowGlyph(g, S * 0.14f, S * 0.22f, w, h);
                DrawWindowGlyph(g, S * 0.56f, S * 0.22f, w, h);
                DrawWindowGlyph(g, S * 0.35f, S * 0.54f, w, h);
            }
            return bmp;
        }

        static void DrawWindowGlyph(Graphics g, float x, float y, float w, float h)
        {
            var r = new RectangleF(x, y, w, h);
            using (GraphicsPath p = RoundedRect(r, 4))
            using (var fill = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
            using (var pen = new Pen(Color.FromArgb(230, 255, 255, 255), 2f))
            using (var bar = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
            {
                g.FillPath(fill, p);
                g.DrawPath(pen, p);
                g.FillRectangle(bar, x + 3, y + 3, w - 6, 3);
            }
        }

        // A grid of colored squares, like Launchpad.
        static Bitmap LaunchpadIcon()
        {
            // The app-grid artwork is its own file: the brand .ico is what the window, the shortcut and
            // the taskbar show, and it must not be overwritten by the launchpad tile.
            Bitmap own = LoadIcoDirect(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "apps.ico"), IconSource);
            if (own != null) return Tile(own);

            int S = IconSource;
            var bmp = new Bitmap(S, S);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new RectangleF(1.5f, 1.5f, S - 3, S - 3);
                using (GraphicsPath plate = RoundedRect(rect, S * 0.225f))
                using (var fill = new LinearGradientBrush(rect, Color.FromArgb(250, 250, 252), Color.FromArgb(206, 210, 222), 90f))
                using (var rim = new Pen(Color.FromArgb(120, 255, 255, 255), 1.5f))
                {
                    g.FillPath(fill, plate);
                    g.DrawPath(rim, plate);
                }

                Color[] colors =
                {
                    Palette.Danger, Palette.Warning, Color.FromArgb(255, 214, 10),
                    Palette.Success, Palette.Accent, Color.FromArgb(94, 92, 230),
                    Color.FromArgb(191, 90, 242), Color.FromArgb(255, 55, 95), Color.FromArgb(100, 210, 255)
                };
                float cell = S * 0.19f, gap = S * 0.06f, start = (S - (3 * cell + 2 * gap)) / 2f;
                for (int i = 0; i < 9; i++)
                {
                    using (GraphicsPath p = RoundedRect(new RectangleF(start + (i % 3) * (cell + gap), start + (i / 3) * (cell + gap), cell, cell), 5))
                    using (var b = new SolidBrush(colors[i]))
                        g.FillPath(b, p);
                }
            }
            return bmp;
        }

        // The Start item replaces the hidden taskbar's Start button.
        static Bitmap StartIcon()
        {
            int S = IconSource;
            var bmp = new Bitmap(S, S);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new RectangleF(1.5f, 1.5f, S - 3, S - 3);
                using (GraphicsPath path = RoundedRect(rect, S * 0.225f))
                using (var fill = new LinearGradientBrush(rect, Color.FromArgb(70, 160, 255), Color.FromArgb(0, 84, 190), 90f))
                using (var rim = new Pen(Color.FromArgb(120, 255, 255, 255), 1.5f))
                using (var white = new SolidBrush(Color.White))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(rim, path);

                    float pane = S * 0.2f, gap = S * 0.04f, start = (S - (2 * pane + gap)) / 2f;
                    for (int row = 0; row < 2; row++)
                        for (int col = 0; col < 2; col++)
                            g.FillRectangle(white, start + col * (pane + gap), start + row * (pane + gap), pane, pane);
                }
            }
            return bmp;
        }

        // ---------- running windows ----------

    }
}
