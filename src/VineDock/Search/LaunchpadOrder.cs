using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VineDock
{
	internal static class LaunchpadOrder
	{
		private static bool loaded;

		private static string mode = "name-asc";

		private static List<string> order = new List<string>();

		private static string OrderPath
		{
			get
			{
				return ConfigFile.DataPath("launchpad-order.txt");
			}
		}

		private static string SortPath
		{
			get
			{
				return ConfigFile.DataPath("launchpad-sort.txt");
			}
		}

		public static string Mode
		{
			get
			{
				Load();
				return mode;
			}
			set
			{
				Load();
				mode = value;
				try
				{
					ConfigFile.SaveText(SortPath, mode);
				}
				catch (Exception ex)
				{
					Program.Log(ex);
				}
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
				if (File.Exists(SortPath))
				{
					string text = File.ReadAllText(SortPath).Trim();
					switch (text)
					{
					case "name-asc":
					case "name-desc":
					case "date-new":
					case "date-old":
					case "custom":
						mode = text;
						break;
					}
				}
				if (File.Exists(OrderPath))
				{
					order = (from l in File.ReadAllLines(OrderPath)
						where l.Length > 0
						select l).ToList();
				}
			}
			catch (Exception ex)
			{
				Program.Log(ex);
			}
		}

		public static Dictionary<string, int> IndexMap()
		{
			Load();
			Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < order.Count; i++)
			{
				dictionary[order[i]] = i;
			}
			return dictionary;
		}

		public static void SetOrder(List<string> newOrder)
		{
			Load();
			order = newOrder;
			try
			{
				ConfigFile.Save(OrderPath, order.ToArray());
			}
			catch (Exception ex)
			{
				Program.Log(ex);
			}
		}
	}
}
