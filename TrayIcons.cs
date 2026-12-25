// Windows notification-area (system tray) icons in the menu bar.
//
// Windows 11's tray is XAML, so the old ToolbarWindow32 buttons no longer exist. Instead the tray buttons
// (SystemTray.NormalButton) are read through UI Automation: the visible ones from the taskbar, the hidden ones from
// the overflow flyout (TopLevelWindowForOverflowXamlIsland), which Scan() opens with Win+B, reads and closes again.
// Each icon's name and a snapshot of its image are kept in %APPDATA%\VineDock\tray. The bar only reads and shows
// them: VineDock never synthesises clicks into the notification area, so it moves neither the mouse nor focus.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace VineDock
{
    sealed class TrayItem
    {
        public string Key;      // stable id saved in config (first words of the tooltip, lower case)
        public string Title;    // readable name
        public bool Hidden;     // lives in the overflow flyout
        public Bitmap Icon;
    }

    static class TrayIcons
    {
        static readonly object gate = new object();
        static readonly object busy = new object();
        static List<TrayItem> cache;
        static string Dir { get { return Path.Combine(AppPaths.DataDir, "tray"); } }
        static string Marker { get { return Path.Combine(Dir, "v2-sharp"); } }
        static string IndexFile { get { return Path.Combine(Dir, "index.txt"); } }

        // ---------- key / persistence ----------

        static string Clean(string name)
        {
            if (name == null) return "";
            name = name.Replace("\r", "").Split('\n')[0].Trim();
            int i = name.IndexOf(':'); if (i > 0) name = name.Substring(0, i);
            i = name.IndexOf(" - "); if (i > 0) name = name.Substring(0, i);
            var words = name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(w => !w.Any(char.IsDigit)).Take(2);
            return string.Join(" ", words).Trim();
        }

        static string Key(string clean) { return clean.ToLowerInvariant(); }
        static string FileFor(string key) { return Path.Combine(Dir, new string(key.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray()) + ".png"); }

        public static List<TrayItem> Cached
        {
            get
            {
                lock (gate)
                {
                    if (cache == null) cache = LoadIndex();
                    return cache;
                }
            }
        }

        static List<TrayItem> LoadIndex()
        {
            var list = new List<TrayItem>();
            try
            {
                if (!File.Exists(IndexFile)) return list;
                foreach (string line in File.ReadAllLines(IndexFile))
                {
                    string[] p = line.Split('|');
                    if (p.Length < 3 || p[0].Length == 0) continue;
                    Bitmap bmp = null;
                    try
                    {
                        string f = FileFor(p[0]);
                        if (File.Exists(f)) using (var raw = new Bitmap(f)) bmp = new Bitmap(raw);
                    }
                    catch { }
                    list.Add(new TrayItem { Key = p[0], Title = p[1], Hidden = p[2] == "1", Icon = bmp });
                }
            }
            catch { }
            return list;
        }

        // ---------- selection (config: @tray-bar on/off, @tray-icons key|key|...) ----------

        public static bool Arrow { get { return SetCfg.GetBool("tray-arrow", true); } set { SetCfg.SetBool("tray-arrow", value); } }

        static bool? collapsible, collapsed;
        static DateTime cfgAt = DateTime.MinValue;
        static void Fresh() { if ((DateTime.UtcNow - cfgAt).TotalMilliseconds > 1000) { collapsible = null; collapsed = null; cfgAt = DateTime.UtcNow; } }
        public static bool Collapsible
        {
            get { Fresh(); if (collapsible == null) collapsible = SetCfg.GetBool("tray-collapsible", false); return collapsible.Value; }
            set { collapsible = value; SetCfg.SetBool("tray-collapsible", value); }
        }
        public static bool Collapsed
        {
            get { Fresh(); if (collapsed == null) collapsed = SetCfg.GetBool("tray-collapsed", true); return collapsed.Value; }
            set { collapsed = value; SetCfg.SetBool("tray-collapsed", value); }
        }

        public static bool BarOn        {
            get { return SetCfg.GetBool("tray-bar", false); }
            set
            {
                SetCfg.SetBool("tray-bar", value);
                if (value && Cached.Count == 0) Scan(null);
            }
        }

        public static HashSet<string> Selected()
        {
            var set = new HashSet<string>();
            string v = SetCfg.Get("tray-icons");
            if (!string.IsNullOrEmpty(v)) foreach (string k in v.Split('|')) if (k.Trim().Length > 0) set.Add(k.Trim());
            return set;
        }


        // ---------- UI Automation helpers ----------

        static void Press(byte k) { NativeMethods.keybd_event(k, 0, 0, UIntPtr.Zero); NativeMethods.keybd_event(k, 0, 2, UIntPtr.Zero); }

        static AutomationElement Top(string cls)
        {
            try { return AutomationElement.RootElement.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ClassNameProperty, cls)); }
            catch { return null; }
        }

        static List<AutomationElement> Buttons(AutomationElement top)
        {
            var list = new List<AutomationElement>();
            if (top == null) return list;
            try
            {
                foreach (AutomationElement e in top.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalButton")))
                    list.Add(e);
            }
            catch { }
            return list;
        }

        // Opens the overflow flyout (Win+B, Enter, like clicking the ^) and returns it, or null.
        static AutomationElement OpenFlyout()
        {
            AutomationElement fly = Top("TopLevelWindowForOverflowXamlIsland");
            if (fly != null && Buttons(fly).Count > 0) return fly;
            NativeMethods.keybd_event(0x5B, 0, 0, UIntPtr.Zero); NativeMethods.keybd_event((byte)'B', 0, 0, UIntPtr.Zero);
            NativeMethods.keybd_event((byte)'B', 0, 2, UIntPtr.Zero); NativeMethods.keybd_event(0x5B, 0, 2, UIntPtr.Zero);
            Thread.Sleep(250);
            Press(0x0D);
            for (int i = 0; i < 20; i++)
            {
                Thread.Sleep(100);
                fly = Top("TopLevelWindowForOverflowXamlIsland");
                if (fly != null && Buttons(fly).Count > 0) return fly;
            }
            return null;
        }

        static Bitmap Snapshot(AutomationElement button, AutomationElement host)
        {
            try
            {
                var r = button.Current.BoundingRectangle;
                if (r.IsEmpty || r.Width < 8) return null;
                Point c = Center(button, host);
                float sc = Dpi.Of(new Rectangle(c.X, c.Y, 1, 1)); // capture exactly the icon's physical pixels (16 DIP), centred, no padding
                int size = Math.Max(16, (int)Math.Round(16 * sc)), x = c.X - size / 2, y = c.Y - size / 2;
                var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp)) g.CopyFromScreen(x, y, 0, 0, new Size(size, size));
                return bmp;
            }
            catch { return null; }
        }

        // Scans the taskbar tray and the overflow flyout, then stores names and image snapshots.
        // Opens the flyout briefly, so run it on request (when the option is turned on or Rescan is pressed).
        public static void Scan(Action done)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                lock (busy)
                {
                    try
                    {
                        Directory.CreateDirectory(Dir);
                        var found = new List<KeyValuePair<AutomationElement, bool>>();
                        AutomationElement bar = Top("Shell_TrayWnd"); foreach (AutomationElement b in Buttons(bar)) found.Add(new KeyValuePair<AutomationElement, bool>(b, false));
                        AutomationElement fly = OpenFlyout();
                        bool opened = fly != null;
                        if (opened) foreach (AutomationElement b in Buttons(fly)) found.Add(new KeyValuePair<AutomationElement, bool>(b, true));

                        var lines = new List<string>();
                        var seen = new HashSet<string>();
                        foreach (var kv in found)
                        {
                            string title = Clean(kv.Key.Current.Name);
                            if (title.Length == 0) continue;
                            string key = Key(title);
                            if (!seen.Add(key)) continue;
                            Bitmap bmp = Snapshot(kv.Key, kv.Value ? fly : bar);
                            if (bmp != null) { try { bmp.Save(FileFor(key), System.Drawing.Imaging.ImageFormat.Png); } catch { } bmp.Dispose(); }
                            lines.Add(key + "|" + title + "|" + (kv.Value ? "1" : "0"));
                        }
                        if (opened) Press(0x1B);
                        if (lines.Count > 0)
                        {
                            File.WriteAllLines(IndexFile, lines.ToArray()); File.WriteAllText(Marker, "2");
                        }
                        lock (gate) cache = null;
                    }
                    catch { }
                }
                if (done != null) done();
            });
        }

        // Centre of the button. Some buttons report an oversized rectangle (Monitorian: 222x172) overlapping the
        // neighbouring cells; then only the top-left cell, sized like the sibling buttons, is the real icon.
        static Point Center(AutomationElement b, AutomationElement host)
        {
            var r = b.Current.BoundingRectangle;
            if (r.IsEmpty || double.IsInfinity(r.X)) return new Point(0, 0);
            double w = r.Width, h = r.Height, cell = 0;
            foreach (AutomationElement o in Buttons(host))
            {
                try { var q = o.Current.BoundingRectangle; if (!q.IsEmpty && q.Width >= 8 && q.Width <= 80 && (cell == 0 || q.Width < cell)) cell = q.Width; }
                catch { }
            }
            if (cell == 0) cell = 40;
            if (w > cell * 1.5 || h > cell * 1.5) { w = cell; h = cell; }
            return new Point((int)(r.X + w / 2), (int)(r.Y + h / 2));
        }

    }
}
