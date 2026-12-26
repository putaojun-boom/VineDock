using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VineDock
{
	internal static class LaunchpadFolders
	{
		public const string DrawerName = "不常用";

		private static readonly Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		private static bool loaded;

		private static string FilePath
		{
			get
			{
				return ConfigFile.DataPath("launchpad-folders.txt");
			}
		}

		private static void Load()
		{
			if (loaded)
			{
				return;
			}
			loaded = true;
			try
			{
				if (!File.Exists(FilePath))
				{
					return;
				}
				string[] array = File.ReadAllLines(FilePath);
				foreach (string text in array)
				{
					int num = text.IndexOf('\t');
					if (num > 0 && num < text.Length - 1)
					{
						map[text.Substring(num + 1)] = text.Substring(0, num);
					}
				}
			}
			catch (Exception ex)
			{
				Program.Log(ex);
			}
		}

		private static void Save()
		{
			try
			{
				ConfigFile.Save(FilePath, map.Select((KeyValuePair<string, string> kv) => kv.Value + "\t" + kv.Key).ToArray());
			}
			catch (Exception ex)
			{
				Program.Log(ex);
			}
		}

		public static string Of(string target)
		{
			Load();
			string value;
			if (target == null || !map.TryGetValue(target, out value))
			{
				return null;
			}
			return value;
		}

		public static void Set(string target, string folder)
		{
			Load();
			if (target == null)
			{
				return;
			}
			string value;
			if (map.TryGetValue(target, out value) && string.Equals(value, "不常用", StringComparison.OrdinalIgnoreCase) && !string.Equals(folder, "不常用", StringComparison.OrdinalIgnoreCase))
			{
				LaunchpadUsage.Keep(target);
			}
			if (folder == null)
			{
				if (!map.Remove(target))
				{
					return;
				}
			}
			else
			{
				map[target] = folder;
			}
			Save();
		}


		public static List<string> Names()
		{
			Load();
			return map.Values.Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy((string n) => n, StringComparer.CurrentCultureIgnoreCase).ToList();
		}

		public static string NewName()
		{
			List<string> source = Names();
			string text = Zh.T("New Folder");
			int num = 2;
			while (source.Contains(text, StringComparer.CurrentCultureIgnoreCase))
			{
				text = Zh.T("New Folder") + " " + num;
				num++;
			}
			return text;
		}

		public static void Rename(string from, string to)
		{
			Load();
			foreach (string item in (from kv in map
				where string.Equals(kv.Value, @from, StringComparison.OrdinalIgnoreCase)
				select kv.Key).ToList())
			{
				map[item] = to;
			}
			Save();
		}
	}
}
