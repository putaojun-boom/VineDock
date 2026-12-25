using System;
using System.Collections.Generic;
using System.IO;

namespace VineDock
{
	internal static class InstallDates
	{
		private static Dictionary<string, DateTime> byName = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

		private static DateTime built = DateTime.MinValue;

		private static readonly Dictionary<string, DateTime> byTarget = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

		private static void Build()
		{
			if ((DateTime.Now - built).TotalSeconds < 60.0 && byName.Count > 0)
			{
				return;
			}
			built = DateTime.Now;
			Dictionary<string, DateTime> dictionary = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
			string[] array = new string[2]
			{
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft\\Windows\\Start Menu\\Programs"),
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft\\Windows\\Start Menu\\Programs")
			};
			string[] array2 = array;
			foreach (string path in array2)
			{
				try
				{
					if (!Directory.Exists(path))
					{
						continue;
					}
					string[] files = Directory.GetFiles(path, "*.lnk", SearchOption.AllDirectories);
					foreach (string path2 in files)
					{
						try
						{
							DateTime creationTime = File.GetCreationTime(path2);
							string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(path2);
							DateTime value;
							if (!dictionary.TryGetValue(fileNameWithoutExtension, out value) || creationTime < value)
							{
								dictionary[fileNameWithoutExtension] = creationTime;
							}
						}
						catch
						{
						}
					}
				}
				catch (Exception ex)
				{
					Program.Log(ex);
				}
			}
			byName = dictionary;
		}

		public static DateTime For(string name, string target)
		{
			lock (byTarget)
			{
				Build();
				DateTime value;
				if (name != null && byName.TryGetValue(name, out value))
				{
					return value;
				}
				if (target != null && byTarget.TryGetValue(target, out value))
				{
					return value;
				}
				value = Fallback(target);
				if (target != null)
				{
					byTarget[target] = value;
				}
				return value;
			}
		}

		private static DateTime Fallback(string target)
		{
			try
			{
				if (target == null)
				{
					return DateTime.MinValue;
				}
				string text = target.Substring(target.IndexOf('\\') + 1);
				int num = text.IndexOf('!');
				if (num > 0)
				{
					string text2 = text.Substring(0, num);
					string text3 = (text2.Contains("_") ? text2.Substring(0, text2.LastIndexOf('_')) : text2);
					string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
					string[] directories = Directory.GetDirectories(path, text3 + "_*");
					int num2 = 0;
					if (num2 < directories.Length)
					{
						string path2 = directories[num2];
						return Directory.GetCreationTime(path2);
					}
				}
				else if (text.Length > 3 && text[1] == ':' && File.Exists(text))
				{
					return File.GetCreationTime(text);
				}
			}
			catch
			{
			}
			return DateTime.MinValue;
		}
	}
}
