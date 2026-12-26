// Window previews are memory-only. A saved frame belongs to one window and process/thread.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    static class MinimizedDock
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr hwnd, out uint affinity);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Win32.RECT rect, int bytes);
        static readonly uint self = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        static IntPtr lastFg;
        static int lastAt;
        static long clock;
        static int generation;
        const int MaxFrames = 24, MaxBytes = 12 * 1024 * 1024;
        sealed class Frame
        {
            public Bitmap Image;
            public long Owner, Used;
            public int Bytes;
        }
        static readonly Dictionary<IntPtr, Frame> shots = new Dictionary<IntPtr, Frame>();
        static readonly HashSet<IntPtr> pending = new HashSet<IntPtr>();
        static int bytes;
        public static bool On { get { return SetCfg.GetBool("minimize-to-dock", true); } }

        internal static long Owner(IntPtr h)
        {
            uint pid;
            uint tid = GetWindowThreadProcessId(h, out pid);
            return tid == 0 || pid == 0 ? 0L : ((long)pid << 32) | tid;
        }

        internal static bool Protected(IntPtr h)
        {
            uint affinity;
            return GetWindowDisplayAffinity(h, out affinity) && affinity != 0;
        }

        static void Remove(IntPtr h)
        {
            Frame old;
            if (!shots.TryGetValue(h, out old)) return;
            shots.Remove(h);
            bytes -= old.Bytes;
            old.Image.Dispose();
        }

        // Called under the cache lock. Only the cache owns the frame, consumers use copies.
        static void Save(IntPtr h, long owner, Bitmap image)
        {
            Remove(h);
            int size = checked(image.Width * image.Height * 4);
            if (size > MaxBytes) { image.Dispose(); return; }
            while (shots.Count >= MaxFrames || bytes + size > MaxBytes)
            {
                long stamp = long.MaxValue;
                IntPtr victim = IntPtr.Zero;
                foreach (var p in shots)
                    if (p.Value.Used < stamp) { stamp = p.Value.Used; victim = p.Key; }
                Remove(victim);
            }
            shots.Add(h, new Frame { Owner = owner, Image = image, Bytes = size, Used = ++clock });
            bytes += size;
        }

        static Frame Find(IntPtr h)
        {
            Frame frame;
            if (!shots.TryGetValue(h, out frame)) return null;
            if (frame.Owner != Owner(h) || Protected(h)) { Remove(h); return null; }
            frame.Used = ++clock;
            return frame;
        }

        public static void Prune()
        {
            bool enabled = On;
            lock (shots)
            {
                if (!enabled) { generation++; lastFg = IntPtr.Zero; }
                foreach (IntPtr h in new List<IntPtr>(shots.Keys))
                    if (!enabled || shots[h].Owner != Owner(h) || Protected(h)) Remove(h);
            }
        }

        static bool Area(IntPtr h, long owner, out Rectangle box)
        {
            box = Rectangle.Empty;
            if (GameMode.On || owner == 0 || Owner(h) != owner || Protected(h) ||
                NativeMethods.IsIconic(h) || !NativeMethods.IsWindowVisible(h)) return false;
            Win32.RECT r;
            if (DwmGetWindowAttribute(h, 9, out r, 16) != 0 && !NativeMethods.GetWindowRect(h, out r)) return false;
            box = Rectangle.Intersect(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), Screen.FromHandle(h).Bounds);
            if (box.Width < 40 || box.Height < 40 || box.Width > 10000 || box.Height > 10000) return false;
            // Avoid saving the desktop or a foreground popup in place of the app.
            int dx = box.Width / 4, dy = box.Height / 4;
            for (int i = 1; i <= 3; i++)
                for (int j = 1; j <= 3; j++)
                    if (GetAncestor(WindowFromPoint(new Point(box.Left + dx * i, box.Top + dy * j)), 2) != h) return false;
            return true;
        }

        internal static Bitmap VisibleFrame(IntPtr h, long owner, bool foregroundOnly)
        {
            Rectangle before, after;
            if ((foregroundOnly && h != GetForegroundWindow()) || GameMode.SkipWindowRepair(h) || !Area(h, owner, out before)) return null;
            Bitmap image = ScreenGrab.Grab(before.Left, before.Top, before.Width, before.Height, 480, 480);
            if (image == null) return null;
            try
            {
                if ((foregroundOnly && h != GetForegroundWindow()) || !Area(h, owner, out after) ||
                    after != before || !WindowPreview.Usable(image)) return null;
                Bitmap result = image;
                image = null;
                return result;
            }
            finally { if (image != null) image.Dispose(); }
        }

        // 1.0.0: capture the preview synchronously while a window still owns the foreground, just before
        // DockForm hands the foreground to the desktop so a minimize cannot activate a game behind it.
        internal static void CaptureForMinimize(IntPtr hwnd)
        {
            try
            {
                if (GameMode.On || !On || hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd) ||
                    NativeMethods.IsIconic(hwnd) || !NativeMethods.IsWindowVisible(hwnd)) return;
                long owner = Owner(hwnd);
                if (owner == 0 || (uint)(owner >> 32) == self || Protected(hwnd)) return;
                Bitmap image = VisibleFrame(hwnd, owner, false);
                if (image == null) return;
                try
                {
                    lock (shots)
                    {
                        if (GameMode.On || Owner(hwnd) != owner || Protected(hwnd)) return;
                        Save(hwnd, owner, image);
                        image = null;
                    }
                }
                finally { if (image != null) image.Dispose(); }
            }
            catch { }
        }

        public static void Capture(IntPtr hwnd) { Capture(hwnd, false); }
        static void Capture(IntPtr hwnd, bool quiet)
        {
            if (GameMode.On || hwnd == IntPtr.Zero || hwnd != GetForegroundWindow()) return;
            long owner = Owner(hwnd);
            if (owner == 0 || (uint)(owner >> 32) == self) return;
            int token;
            lock (shots)
            {
                if (pending.Count >= 2 || !pending.Add(hwnd)) return;
                token = generation;
            }
            bool queued = false;
            try
            {
                queued = ThreadPool.QueueUserWorkItem(_ =>
                {
                    Bitmap image = null;
                    try
                    {
                        if (ShelfPanel.Busy || !On) return;
                        image = VisibleFrame(hwnd, owner, true);
                        if (image == null || !On) return;
                        lock (shots)
                        {
                            if (token != generation || GameMode.On || Owner(hwnd) != owner || Protected(hwnd)) return;
                            Save(hwnd, owner, image);
                            image = null;
                        }
                        if (!quiet || NativeMethods.IsIconic(hwnd))
                        {
                            var dock = DockForm.Instance;
                            if (dock != null && dock.IsHandleCreated) dock.BeginInvoke((Action)dock.RebuildSoon);
                        }
                    }
                    catch { }
                    finally
                    {
                        if (image != null) image.Dispose();
                        lock (shots) pending.Remove(hwnd);
                    }
                });
            }
            finally { if (!queued) lock (shots) pending.Remove(hwnd); }
        }

        public static void Track()
        {
            try
            {
                if (GameMode.On || !On) return;
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || NativeMethods.IsIconic(fg) || !NativeMethods.IsWindowVisible(fg)) return;
                int now = Environment.TickCount;
                if (fg == lastFg && unchecked((uint)(now - lastAt)) < 6000) return;
                lastFg = fg; lastAt = now;
                Capture(fg, true);
            }
            catch { }
        }

        public static Bitmap Snap(IntPtr hwnd)
        {
            if (!On || GameMode.SkipWindowRepair(hwnd)) return null;
            lock (shots)
            {
                Frame frame = Find(hwnd);
                return frame == null ? null : (Bitmap)frame.Image.Clone();
            }
        }

        // The UI owns this rendered tile, even if the worker replaces the underlying frame.
        public static Bitmap Tile(IntPtr hwnd, Bitmap appIcon)
        {
            using (Bitmap shot = Snap(hwnd))
            {
                if (shot == null) return appIcon;
                const int S = 96;
                Bitmap c = new Bitmap(S, S, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(c))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    float sc = Math.Min((S - 8f) / shot.Width, (S - 8f) / shot.Height);
                    var r = new RectangleF((S - shot.Width * sc) / 2, (S - shot.Height * sc) / 2, shot.Width * sc, shot.Height * sc);
                    using (var path = new GraphicsPath())
                    {
                        float d = 12;
                        path.AddArc(r.Left, r.Top, d, d, 180, 90); path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); path.CloseFigure();
                        g.SetClip(path); g.DrawImage(shot, r); g.ResetClip();
                    }
                    if (appIcon != null) g.DrawImage(appIcon, S - 40, S - 40, 38, 38);
                }
                return c;
            }
        }
    }
}
