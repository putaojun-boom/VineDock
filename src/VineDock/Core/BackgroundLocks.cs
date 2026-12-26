using System;
using System.Collections.Generic;
using System.IO;

namespace VineDock
{
    // Apps the user pinned in the "All background apps" panel. A locked app ignores its ✕ so it
    // cannot be ended by a stray click. Stored as one row key per line.
    internal static class BackgroundLocks
    {
        static HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static bool loaded;

        static string FilePath { get { return ConfigFile.DataPath("background-locks.txt"); } }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    string s = line.Trim();
                    if (s.Length > 0) set.Add(s);
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        static void Save()
        {
            try { ConfigFile.Save(FilePath, new List<string>(set).ToArray()); }
            catch (Exception ex) { Program.Log(ex); }
        }

        public static bool Contains(string key)
        {
            Load();
            return key != null && set.Contains(key);
        }

        public static bool Toggle(string key)
        {
            Load();
            if (key == null) return false;
            bool on;
            if (set.Contains(key)) { set.Remove(key); on = false; }
            else { set.Add(key); on = true; }
            Save();
            return on;
        }
    }
}
