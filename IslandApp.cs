using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;

namespace VineDock
{
    // The island is also shipped as its own tiny app. The dock keeps one normal dock.txt
    // entry for it ([island]), so it can live in the fixed dock and be moved like any pin.
    static class IslandApp
    {
        public const string FileName = "VineIsland.exe";
        public const string ConfigTarget = "[island]";
        const string MutexName = "VineDockIsland";
        const string QuitEventName = "VineDockIslandQuit";
        const string ReloadEventName = "VineDockIslandReload";
        static Bitmap icon;

        public static string ExePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FileName); }
        }

        public static bool Available
        {
            get { try { return File.Exists(ExePath); } catch { return false; } }
        }

        public static bool Standalone
        {
            get { return SetCfg.GetBool("island-standalone", false); }
            set { SetCfg.SetBool("island-standalone", value); }
        }

        const string ExeName = "VineIsland";

        public static bool Running
        {
            get
            {
                foreach (uint pid in Proc.ByName(ExeName))
                {
                    // A pid from the snapshot is alive; if its path is unreadable it is still an
                    // island we cannot rule out, so treat it as running (previous behaviour).
                    string path = Proc.Path(pid);
                    if (path == null || string.Equals(NormPath(path), NormPath(ExePath), StringComparison.OrdinalIgnoreCase)) return true;
                }
                return false;
            }
        }

        // Any VineIsland process in this Windows session, including an older install path.
        // The dock uses this to avoid opening its built-in island next to a standalone one.
        public static bool AnyRunning
        {
            get
            {
                uint session = (uint)Process.GetCurrentProcess().SessionId;
                foreach (uint pid in Proc.ByName(ExeName))
                    if (Proc.Session(pid) == session) return true;
                return false;
            }
        }

        static string NormPath(string path)
        {
            try { return string.IsNullOrEmpty(path) ? path : Path.GetFullPath(path).TrimEnd('\\'); }
            catch { return path; }
        }

        // True while this process is the standalone VineIsland.exe. Its own mutex/window
        // must not be mistaken for a second island by IslandForm.Start().
        public static bool IsIslandProcess
        {
            get { return string.Equals(Proc.Name((uint)Process.GetCurrentProcess().Id), ExeName, StringComparison.OrdinalIgnoreCase); }
        }

        // An upgrade can leave an older VineIsland.exe running from another folder, and an
        // older build may not share this build's mutex. Keep at most one island in this
        // session: the copy that belongs to the dock we are starting.
        public static void CleanupDuplicates()
        {
            uint session = (uint)Process.GetCurrentProcess().SessionId;
            bool kept = false;
            foreach (uint pid in Proc.ByName(ExeName))
            {
                if (Proc.Session(pid) != session) continue;
                bool current = string.Equals(NormPath(Proc.Path(pid)), NormPath(ExePath), StringComparison.OrdinalIgnoreCase);
                if (current && !kept) { kept = true; continue; }
                int err;
                if (!Proc.Kill(pid, out err)) Program.Log("ISLAND cleanup denied pid=" + pid + " err=" + err);
            }
        }

        public static Item DockItem(Entry entry)
        {
            bool running = Running;
            return new Item
            {
                Kind = Kind.App,
                Target = "@island",
                Entry = entry,
                Section = entry != null ? entry.Section : 0,
                Label = entry != null && !string.IsNullOrEmpty(entry.Label) ? entry.Label : (running ? "灵动岛 · 开" : "灵动岛"),
                Icon = Icon(),
                BackgroundOnly = running,
                Fixed = entry != null && entry.Section < 0
            };
        }

        public static void Toggle()
        {
            if (Running)
            {
                SetCfg.SetBool("island-enabled", false);
                Stop();
            }
            else
            {
                SetCfg.SetBool("island-enabled", true);
                Standalone = true;
                Start();
            }
        }

        public static void Start()
        {
            // The master switch always wins. A stale autostart task or a settings reload
            // must never bring the island back after the user turned it off.
            if (!IslandCfg.Enabled) return;
            SetCfg.SetBool("island-standalone", true);
            CleanupDuplicates();
            // No separate copy on disk: the built-in island keeps working, so nothing is
            // suppressed and the user still has a pill.
            if (!Available) return;
            if (Running) { IslandForm.SuppressBuiltIn = true; return; }
            // The separate copy is about to own the pill. Suppress the built-in one only from
            // here on, and undo it if the process cannot start: a suppressed built-in island
            // plus a missing process means no pill at all.
            IslandForm.SuppressBuiltIn = true;
            try
            {
                if (IslandForm.Instance != null && !IslandForm.Instance.IsDisposed)
                    IslandForm.Instance.Hide();
            }
            catch { }
            try
            {
                var psi = new ProcessStartInfo(ExePath, "--detached");
                psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex) { Program.Log(ex); IslandForm.SuppressBuiltIn = false; }
        }

        // Stops the separate process. This is deliberately process-only: visibility is owned by
        // "island-enabled" and mode by "island-standalone", so turning one off cannot rewrite the other.
        public static void Stop()
        {
            Signal(QuitEventName);
            for (int i = 0; i < 20 && Running; i++) Thread.Sleep(100);
            uint session = (uint)Process.GetCurrentProcess().SessionId;
            foreach (uint pid in Proc.ByName(ExeName))
            {
                if (Proc.Session(pid) != session) continue;
                int err;
                Proc.Kill(pid, out err);
            }
            IslandForm.SuppressBuiltIn = false;
        }

        public static void Reload()
        {
            Signal(ReloadEventName);
        }

        // Called from the settings page: keep a standalone island in sync with the same switches.
        public static void ApplySettings()
        {
            if (!IslandCfg.Enabled)
            {
                Stop();
                try
                {
                    if (IslandForm.Instance != null && !IslandForm.Instance.IsDisposed && IslandForm.Instance.Visible)
                        IslandForm.Instance.Hide();
                }
                catch { }
                return;
            }
            if (!Standalone) { Stop(); return; }
            if(Signal(ReloadEventName))return;
            Start();
            Reload();
        }

        static bool Signal(string name)
        {
            try
            {
                using (var e = EventWaitHandle.OpenExisting(name)) return e.Set();
            }
            catch { return false; }
        }

        static Bitmap ScaleIcon96(Bitmap src)
        {
            var bmp = new Bitmap(96, 96);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                g.DrawImage(src, new Rectangle(0, 0, 96, 96));
            }
            return bmp;
        }

        public static Bitmap Icon()
        {
            if (icon != null) return icon;
            // Show the standalone island's own icon on the dock tile, so the two apps stay
            // visually distinct: VineDock = grape V, VineIsland = bright island pill.
            try
            {
                using (var s = typeof(IslandApp).Assembly.GetManifestResourceStream("IslandIcon.png"))
                using (var src = s == null ? null : new Bitmap(s))
                {
                    if (src != null)
                    {
                        icon = ScaleIcon96(src);
                        return icon;
                    }
                }
            }
            catch { }
            try
            {
                if (File.Exists(ExePath))
                {
                    using (var appIcon = System.Drawing.Icon.ExtractAssociatedIcon(ExePath))
                    using (var src = appIcon == null ? null : appIcon.ToBitmap())
                    {
                        if (src != null)
                        {
                            icon = ScaleIcon96(src);
                            return icon;
                        }
                    }
                }
            }
            catch { }
            var b = new Bitmap(96, 96);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                var body = new RectangleF(8, 30, 80, 36);
                using (var glow = new GraphicsPath())
                {
                    glow.AddEllipse(4, 22, 88, 52);
                    using (var gb = new PathGradientBrush(glow))
                    {
                        gb.CenterColor = Color.FromArgb(70, 120, 92, 255);
                        gb.SurroundColors = new[] { Color.FromArgb(0, 120, 92, 255) };
                        g.FillPath(gb, glow);
                    }
                }
                using (var path = Layered.RoundedRect(body, 18))
                using (var fill = new LinearGradientBrush(body, Color.FromArgb(118, 92, 255), Color.FromArgb(52, 44, 120), LinearGradientMode.Vertical))
                using (var rim = new Pen(Color.FromArgb(110, 255, 255, 255), 1.2f))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(rim, path);
                }
                using (var dot = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
                {
                    g.FillEllipse(dot, 22, 45, 6, 6);
                    g.FillEllipse(dot, 33, 43, 8, 10);
                    g.FillEllipse(dot, 46, 41, 10, 14);
                }
            }
            icon = b;
            return icon;
        }
    }
}
