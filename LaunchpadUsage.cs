using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace VineDock
{
	internal static class LaunchpadUsage
	{
		private sealed class Rec
		{
			public int Count;

			public long LastTicks;

			public long FirstTicks;

			public bool Keep;
		}

		private const int UnusedDays = 30;

		private const int RecentDays = 45;

		private static readonly Dictionary<string, Rec> records = new Dictionary<string, Rec>(StringComparer.OrdinalIgnoreCase);

		private static bool loaded;

		private static readonly object sync = new object();

		private static Dictionary<string, int> windowsCounts;

		private static Dictionary<string, long> windowsRecent;

		private static string FilePath
		{
			get
			{
				return ConfigFile.DataPath("launchpad-usage.txt");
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
					string[] array2 = text.Split('\t');
					if (array2.Length >= 2 && array2[0].Length != 0)
					{
						bool keep = array2.Length >= 5 && array2[4] == "1";
						int result;
						if (int.TryParse(array2[1], out result))
						{
							long result2;
							long.TryParse((array2.Length > 2) ? array2[2] : "0", out result2);
							long result3;
							long.TryParse((array2.Length > 3) ? array2[3] : "0", out result3);
							records[array2[0]] = new Rec
							{
								Count = Math.Max(0, result),
								LastTicks = result2,
								FirstTicks = result3,
								Keep = keep
							};
						}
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
				List<string> list = new List<string>();
				foreach (KeyValuePair<string, Rec> record in records)
				{
					list.Add(record.Key + "\t" + record.Value.Count + "\t" + record.Value.LastTicks + "\t" + record.Value.FirstTicks + "\t" + (record.Value.Keep ? "1" : "0"));
				}
				Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
				ConfigFile.Save(FilePath, list.ToArray());
			}
			catch (Exception ex)
			{
				Program.Log(ex);
			}
		}

		private static Rec Get(string target)
		{
			Load();
			Rec value;
			if (!records.TryGetValue(target, out value))
			{
				return null;
			}
			return value;
		}

		private static Rec Make(string target)
		{
			Load();
			Rec value;
			if (!records.TryGetValue(target, out value))
			{
				long ticks = DateTime.Now.Ticks;
				value = (records[target] = new Rec
				{
					FirstTicks = ticks
				});
			}
			if (value.FirstTicks == 0)
			{
				value.FirstTicks = DateTime.Now.Ticks;
			}
			return value;
		}

		public static void Touch(string target)
		{
			if (string.IsNullOrEmpty(target))
			{
				return;
			}
			lock (sync)
			{
				Rec rec = Make(target);
				rec.Count++;
				rec.LastTicks = DateTime.Now.Ticks;
				Save();
			}
		}

		public static void Keep(string target)
		{
			if (string.IsNullOrEmpty(target))
			{
				return;
			}
			lock (sync)
			{
				Rec rec = Make(target);
				rec.Keep = true;
				Save();
			}
		}


		public static long RecentTicks(string target, string name)
		{
			if (string.IsNullOrEmpty(target))
			{
				return 0L;
			}
			lock (sync)
			{
				Load();
				long num = 0L;
				Rec rec;
				if (records.TryGetValue(target, out rec) && rec.LastTicks > num)
				{
					num = rec.LastTicks;
				}
				long num2 = WindowsLastTicks(target, name);
				return Math.Max(num, num2);
			}
		}

		public static long Score(string target, string name)
		{
			if (string.IsNullOrEmpty(target))
			{
				return 0L;
			}
			lock (sync)
			{
				Load();
				long num = 0L;
				Rec rec;
				if (records.TryGetValue(target, out rec))
				{
					num += (long)Math.Min(rec.Count, 10000) * 10000L;
					if (rec.Keep)
					{
						num += 500000L;
					}
					if (rec.LastTicks > 0 && rec.LastTicks >= DateTime.Now.AddDays(-30.0).Ticks)
					{
						num += 50000L;
					}
				}
				int num2 = WindowsUseCount(target, name);
				if (num2 > 0)
				{
					num += (long)Math.Min(num2, 5000) * 100L;
				}
				if (IsCoreApp(name))
				{
					num += 10L;
				}
				return num;
			}
		}

		private static bool IsCoreApp(string name)
		{
			string text = (name ?? "").Trim().ToLowerInvariant();
			string[] array = new string[63]
			{
				"word", "excel", "powerpoint", "onenote", "outlook", "wps office", "microsoft teams", "microsoft to do", "便笺", "sticky notes",
				"notepad", "记事本", "paint", "画图", "calculator", "计算器", "settings", "设置", "microsoft store", "照片",
				"photos", "相机", "camera", "截图工具", "snipping tool", "phone link", "terminal", "windows terminal", "文件资源管理器", "file explorer",
				"solidworks 2018", "autodesk access", "google chrome", "microsoft edge", "qq", "telegram", "微信", "wechat", "weixin", "豆包",
				"doubao", "抖音", "douyin", "哔哩哔哩", "bilibili", "爱奇艺", "iqiyi", "百度网盘", "baidunetdisk", "steam",
				"wegame", "kurocat", "localsend", "moonlight", "zerotier", "clash verge", "ikuuuvpn", "visual studio code", "vinedock", "win解压缩+",
				"uu加速器", "uu远程", "armoury crate"
			};
			string[] array2 = array;
			foreach (string text2 in array2)
			{
				if (text == text2)
				{
					return true;
				}
			}
			string[] array3 = new string[4] { "edrawings", "autocad 2024", "python 3.12", "chrome.localhost" };
			string[] array4 = array3;
			foreach (string value in array4)
			{
				if (text.StartsWith(value, StringComparison.Ordinal))
				{
					return true;
				}
			}
			return false;
		}

		private static bool HasWindowsUse(string target, string name)
		{
			return WindowsUseCount(target, name) > 0;
		}

		private static long WindowsLastTicks(string target, string name)
		{
			BuildWindowsCounts();
			string text = (target.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase) ? target.Substring("shell:AppsFolder\\".Length) : target);
			string text2 = null;
			try
			{
				text2 = Path.GetFileName(text);
			}
			catch
			{
			}
			long num = 0L;
			long value;
			if (windowsRecent.TryGetValue(text, out value) && value > num)
			{
				num = value;
			}
			if (!string.IsNullOrEmpty(text2) && windowsRecent.TryGetValue(text2, out value) && value > num)
			{
				num = value;
			}
			if (!string.IsNullOrEmpty(name) && windowsRecent.TryGetValue(name, out value) && value > num)
			{
				num = value;
			}
			int num2 = text.IndexOf('!');
			if (num2 > 0 && windowsRecent.TryGetValue(text.Substring(0, num2), out value) && value > num)
			{
				num = value;
			}
			return num;
		}

		private static int WindowsUseCount(string target, string name)
		{
			BuildWindowsCounts();
			string text = (target.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase) ? target.Substring("shell:AppsFolder\\".Length) : target);
			string text2 = null;
			try
			{
				text2 = Path.GetFileName(text);
			}
			catch
			{
			}
			int value;
			if (windowsCounts.TryGetValue(text, out value) && value > 0)
			{
				return value;
			}
			if (!string.IsNullOrEmpty(text2) && windowsCounts.TryGetValue(text2, out value) && value > 0)
			{
				return value;
			}
			if (!string.IsNullOrEmpty(name) && windowsCounts.TryGetValue(name, out value) && value > 0)
			{
				return value;
			}
			int num = text.IndexOf('!');
			if (num > 0 && windowsCounts.TryGetValue(text.Substring(0, num), out value) && value > 0)
			{
				return value;
			}
			return 0;
		}

		private static void BuildWindowsCounts()
		{
			lock (sync)
			{
				if (windowsCounts != null)
				{
					return;
				}
				windowsCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
				windowsRecent = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
				try
				{
					using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\UserAssist"))
					{
						if (registryKey == null)
						{
							return;
						}
						string[] subKeyNames = registryKey.GetSubKeyNames();
						foreach (string text in subKeyNames)
						{
							using (RegistryKey registryKey2 = registryKey.OpenSubKey(text + "\\Count"))
							{
								if (registryKey2 == null)
								{
									continue;
								}
								string[] valueNames = registryKey2.GetValueNames();
								foreach (string text2 in valueNames)
								{
									byte[] array = registryKey2.GetValue(text2) as byte[];
									if (array == null || array.Length < 8)
									{
										continue;
									}
									int num = BitConverter.ToInt32(array, 4);
									if (num <= 0 || num > 100000)
									{
										continue;
									}
									string text3 = Rot13(text2);
									if (text3.Length < 3)
									{
										continue;
									}
									Put(text3, num);
									long lastTicks = 0L;
									try
									{
										long fileTime = 0L;
										if (array.Length >= 68)
										{
											fileTime = BitConverter.ToInt64(array, 60);
										}
										else if (array.Length >= 16)
										{
											fileTime = BitConverter.ToInt64(array, 8);
										}
										if (fileTime > 0L)
										{
											long ticks = DateTime.FromFileTime(fileTime).Ticks;
											if (ticks >= 631152000000000000L && ticks <= DateTime.Now.AddDays(1.0).Ticks)
											{
												lastTicks = ticks;
											}
										}
									}
									catch
									{
									}
									if (lastTicks > 0L)
									{
										PutTicks(text3, lastTicks);
									}
									try
									{
										string fileName = Path.GetFileName(text3);
										if (!string.IsNullOrEmpty(fileName))
										{
											Put(fileName, num);
											if (lastTicks > 0L)
											{
												PutTicks(fileName, lastTicks);
											}
										}
									}
									catch
									{
									}
								}
							}
						}
					}
				}
				catch (Exception ex)
				{
					Program.Log(ex);
				}
			}
		}

		private static void Put(string key, int count)
		{
			int value;
			if (windowsCounts.TryGetValue(key, out value))
			{
				if (count > value)
				{
					windowsCounts[key] = count;
				}
			}
			else
			{
				windowsCounts[key] = count;
			}
		}

		private static void PutTicks(string key, long ticks)
		{
			long value;
			if (windowsRecent.TryGetValue(key, out value))
			{
				if (ticks > value)
				{
					windowsRecent[key] = ticks;
				}
			}
			else
			{
				windowsRecent[key] = ticks;
			}
		}

		private static string Rot13(string s)
		{
			StringBuilder stringBuilder = new StringBuilder(s.Length);
			foreach (char c in s)
			{
				if (c >= 'a' && c <= 'z')
				{
					stringBuilder.Append((char)(97 + (c - 97 + 13) % 26));
				}
				else if (c >= 'A' && c <= 'Z')
				{
					stringBuilder.Append((char)(65 + (c - 65 + 13) % 26));
				}
				else
				{
					stringBuilder.Append(c);
				}
			}
			return stringBuilder.ToString();
		}
	}
}
