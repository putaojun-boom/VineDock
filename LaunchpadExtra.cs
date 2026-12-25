using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VineDock
{
    // Programs the user dropped into the Launchpad that are not in the Start Menu (portable exes,
    // shortcuts on the desktop, …). Format: "<group>\t<full path>", one per line.
    internal static class LaunchpadExtra
    {
        static readonly List<string[]> items = new List<string[]>();
        static bool loaded;

        static string FilePath { get { return ConfigFile.DataPath("launchpad-extra.txt"); } }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int tab = line.IndexOf('\t');
                    if (tab > 0 && tab < line.Length - 1)
                        items.Add(new[] { line.Substring(0, tab), line.Substring(tab + 1) });
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        static void Save()
        {
            try { ConfigFile.Save(FilePath, items.Select(p => p[0] + "\t" + p[1]).ToArray()); }
            catch (Exception ex) { Program.Log(ex); }
        }

        public static List<string[]> Items()
        {
            Load();
            return items.Where(p => p.Length == 2 && File.Exists(p[1])).ToList();
        }

        public static string GroupOf(string path)
        {
            Load();
            foreach (string[] p in items)
                if (string.Equals(p[1], path, StringComparison.OrdinalIgnoreCase)) return p[0];
            return null;
        }

        public static bool Has(string path)
        {
            Load();
            return path != null && items.Any(p => string.Equals(p[1], path, StringComparison.OrdinalIgnoreCase));
        }

        public static bool Add(string group, string path)
        {
            Load();
            if (string.IsNullOrEmpty(path)) return false;
            if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == false
                && path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) == false
                && path.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) == false
                && path.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) == false)
                return false;
            if (Has(path)) return false;
            items.Add(new[] { group, path });
            Save();
            return true;
        }

        public static void Remove(string path)
        {
            Load();
            int n = items.RemoveAll(p => string.Equals(p[1], path, StringComparison.OrdinalIgnoreCase));
            if (n > 0) Save();
        }
    }
}
