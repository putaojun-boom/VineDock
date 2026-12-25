using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VineDock
{
	internal static class LaunchpadPins
	{
		private static bool loaded;

		private static readonly object gate = new object();

		private static List<string> keys = new List<string>();

		private static string FilePath
		{
			get
			{
				return ConfigFile.DataPath("launchpad-pins.txt");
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
				if (File.Exists(FilePath))
				{
					keys = (from l in File.ReadAllLines(FilePath)
						where l.Length > 0
						select l).ToList();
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
				ConfigFile.Save(FilePath, keys.ToArray());
			}
			catch (Exception ex)
			{
				Program.Log(ex);
			}
		}

		private static int IndexOf(string key)
		{
			return keys.FindIndex((string k) => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
		}

		public static List<string> Keys()
		{
			lock (gate) { Load(); return keys.ToList(); }
		}

		public static bool Contains(string key)
		{
			lock (gate)
			{
				Load();
				if (key != null) return IndexOf(key) >= 0;
				return false;
			}
		}

		public static void Add(string key)
		{
			lock (gate)
			{
				Load();
				if (key != null && IndexOf(key) < 0) { keys.Add(key); Save(); }
			}
		}

		public static void Remove(string key)
		{
			lock (gate)
			{
				Load();
				int num = key == null ? -1 : IndexOf(key);
				if (num >= 0) { keys.RemoveAt(num); Save(); }
			}
		}

		public static void Insert(string key, string anchor, bool after)
		{
			lock (gate)
			{
				Load();
				if (key != null)
				{
					int num = IndexOf(key);
					if (num >= 0) keys.RemoveAt(num);
					int num2 = anchor == null ? -1 : IndexOf(anchor);
					if (num2 < 0) keys.Add(key);
					else keys.Insert(after ? num2 + 1 : num2, key);
					Save();
				}
			}
		}

		public static void Rename(string from, string to)
		{
			lock (gate)
			{
				Load();
				int num = IndexOf(from);
				if (num >= 0) { keys[num] = to; Save(); }
			}
		}
	}
}
