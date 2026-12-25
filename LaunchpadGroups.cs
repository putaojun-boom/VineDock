using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VineDock
{
    // Per-app override for the Launchpad's two tabs (我的软件 / 系统自带). The automatic split still
    // guesses from the install path and package name; this file remembers the user's own choice after
    // a tile was dragged onto the other tab. Format: "<group>\t<target>".
    internal static class LaunchpadGroups
    {
        public const string Mine = "我的软件";
        public const string System = "系统自带";

        static readonly Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static bool loaded;

        static string FilePath { get { return ConfigFile.DataPath("launchpad-groups.txt"); } }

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
                    if (tab > 0 && tab < line.Length - 1) map[line.Substring(tab + 1)] = line.Substring(0, tab);
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        static void Save()
        {
            try { ConfigFile.Save(FilePath, map.Select(kv => kv.Value + "\t" + kv.Key).ToArray()); }
            catch (Exception ex) { Program.Log(ex); }
        }

        public static string Of(string target)
        {
            Load();
            string value;
            return target != null && map.TryGetValue(target, out value) ? value : null;
        }

        public static void Set(string target, string group)
        {
            Load();
            if (target == null) return;
            if (group == null)
            {
                if (!map.Remove(target)) return;
            }
            else map[target] = group;
            Save();
        }

        public static void Clear()
        {
            Load();
            if (map.Count == 0) return;
            map.Clear();
            Save();
        }
    }
}
