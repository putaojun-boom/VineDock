using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace VineDock
{
    // Local, privacy-safe log: only manual/focus mode transitions and restore timings.
    internal static class GameModeLog
    {
        static readonly object gate = new object();
        static readonly List<string> memory = new List<string>();
        static double lastRestoreMs;

        internal static double LastRestoreMs { get { lock (gate) return lastRestoreMs; } }
        internal static int Count { get { lock (gate) return memory.Count; } }
        internal static string[] Recent(int max)
        {
            lock (gate)
            {
                int take = Math.Max(0, Math.Min(max, memory.Count));
                return memory.Skip(memory.Count - take).ToArray();
            }
        }
        internal static void ClearForTest() { lock (gate) { memory.Clear(); lastRestoreMs = 0; } }

        internal static void Write(string kind, string reason, double restoreMs = 0)
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + "\t" + kind + "\t" + (reason ?? "") +
                (restoreMs > 0 ? "\trestoreMs=" + restoreMs.ToString("0.0", CultureInfo.InvariantCulture) : "");
            lock (gate)
            {
                if (restoreMs > 0) lastRestoreMs = restoreMs;
                if (memory.Count >= 200) memory.RemoveAt(0);
                memory.Add(line);
                try
                {
                    Directory.CreateDirectory(AppPaths.DataDir);
                    string file = Path.Combine(AppPaths.DataDir, "game-mode-log.txt");
                    File.AppendAllText(file, line + Environment.NewLine, Encoding.UTF8);
                    if (new FileInfo(file).Length > 64 * 1024)
                    {
                        string[] tail = File.ReadAllLines(file);
                        File.WriteAllLines(file, tail.Skip(Math.Max(0, tail.Length - 200)).ToArray(), Encoding.UTF8);
                    }
                }
                catch { }
            }
            Program.Log("GAME mode " + kind + " " + reason + (restoreMs > 0 ? " restoreMs=" + restoreMs.ToString("0.0", CultureInfo.InvariantCulture) : ""));
        }
    }
}