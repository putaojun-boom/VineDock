// Shares the resting top edge of the dock pill (physical pixels) with the music island.
// The built-in island reads the in-process snapshot; the standalone VineIsland.exe reads the
// same snapshot from a small atomically-replaced file in AppPaths.DataDir. Coordinates are
// physical pixels from the dock's own laid-out window, so 100%-250% DPI and mixed-DPI
// multi-monitor layouts use the exact edge the dock actually occupies.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace VineDock
{
    internal static class DockAnchor
    {
        sealed class Snapshot
        {
            public int Left, Top, Right, Bottom;
            public int PillTop;
            public int Pid;
            public long StartTicks;
        }

        static readonly object gate = new object();
        static Snapshot live;
        static string FilePath { get { return Path.Combine(AppPaths.DataDir, "dock-anchor.txt"); } }

        // Called by DockForm after layout and whenever its visibility changes.
        internal static void Publish(Rectangle monitor, int pillTop)
        {
            int pid = 0;
            long ticks = 0;
            try
            {
                using (Process p = Process.GetCurrentProcess())
                {
                    pid = p.Id;
                    ticks = p.StartTime.ToUniversalTime().Ticks;
                }
            }
            catch { }
            var s = new Snapshot
            {
                Left = monitor.Left, Top = monitor.Top, Right = monitor.Right, Bottom = monitor.Bottom,
                PillTop = pillTop, Pid = pid, StartTicks = ticks
            };
            Snapshot prior;
            lock (gate) { prior = live; live = s; }
            if (prior != null && prior.Left == s.Left && prior.Top == s.Top && prior.Right == s.Right &&
                prior.Bottom == s.Bottom && prior.PillTop == s.PillTop && prior.Pid == s.Pid &&
                prior.StartTicks == s.StartTicks) return;
            WriteFile(s);
        }

        internal static void Clear()
        {
            lock (gate) live = null;
            try
            {
                string path = FilePath;
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        // Physical screen-space Y of the dock pill's top edge, or false when the dock is not on
        // this monitor / not currently shown.
        internal static bool TryGet(Rectangle monitor, out int pillTop)
        {
            pillTop = 0;
            Snapshot s;
            lock (gate) s = live;
            if (s == null) s = ReadFile();
            if (s == null) return false;
            if (s.Left != monitor.Left || s.Top != monitor.Top || s.Right != monitor.Right || s.Bottom != monitor.Bottom) return false;
            if (s.PillTop <= s.Top || s.PillTop > s.Bottom) return false;
            pillTop = s.PillTop;
            return true;
        }

        // Bottom edge for a screen-bottom docked island. When the dock shares this monitor the
        // island rests above the dock pill with a gap scaled from 96-dpi design units by the
        // island's own physical scale S (= monitor DPI * island size%). Otherwise the screen
        // bottom remains the fallback. A reading in the upper half is rejected so a stale or
        // malformed value can never push the island to the top of the screen.
        internal static int BottomEdge(Rectangle monitor, bool hasDock, int dockPillTop, float islandScale, float gapDesign)
        {
            if (!hasDock || dockPillTop <= monitor.Top + monitor.Height / 2 || dockPillTop > monitor.Bottom)
                return monitor.Bottom;
            float scale = islandScale > 0f ? islandScale : 1f;
            int gap = (int)Math.Round(Math.Max(0f, gapDesign) * scale);
            int above = dockPillTop - gap;
            return Math.Max(monitor.Top, Math.Min(monitor.Bottom, above));
        }

        static void WriteFile(Snapshot s)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                string path = FilePath;
                string tmp = path + "." + s.Pid.ToString(CultureInfo.InvariantCulture) + ".tmp";
                var sb = new StringBuilder();
                sb.AppendLine("pid=" + s.Pid.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("start=" + s.StartTicks.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("left=" + s.Left.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("top=" + s.Top.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("right=" + s.Right.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("bottom=" + s.Bottom.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("pill=" + s.PillTop.ToString(CultureInfo.InvariantCulture));
                File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    try
                    {
                        if (File.Exists(path)) File.Replace(tmp, path, null);
                        else File.Move(tmp, path);
                        return;
                    }
                    catch (IOException) { }
                }
                try { File.Copy(tmp, path, true); } catch { }
                try { File.Delete(tmp); } catch { }
            }
            catch { }
        }

        static Snapshot ReadFile()
        {
            try
            {
                string path = FilePath;
                if (!File.Exists(path)) return null;
                var s = new Snapshot();
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    int n;
                    long ticks;
                    if (key == "pid" && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) s.Pid = n;
                    else if (key == "start" && long.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks)) s.StartTicks = ticks;
                    else if (key == "left" && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) s.Left = n;
                    else if (key == "top" && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) s.Top = n;
                    else if (key == "right" && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) s.Right = n;
                    else if (key == "bottom" && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) s.Bottom = n;
                    else if (key == "pill" && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) s.PillTop = n;
                }
                if (s.Right <= s.Left || s.Bottom <= s.Top) return null;
                if (!ProcessMatches(s.Pid, s.StartTicks)) return null;
                return s;
            }
            catch { return null; }
        }

        static bool ProcessMatches(int pid, long startTicks)
        {
            if (pid <= 0) return false;
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    if (p.HasExited) return false;
                    return startTicks <= 0 || p.StartTime.ToUniversalTime().Ticks == startTicks;
                }
            }
            catch { return false; }
        }
    }
}