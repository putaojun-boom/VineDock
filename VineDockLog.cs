using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace VineDock
{
	internal static class VineDockLog
	{
		static readonly object gate = new object();
		const long MaxBytes = 4L * 1024L * 1024L;

		// Keep diagnostic logs bounded: one live file plus one .old copy.
		static void Append(string file, string line)
		{
			lock (gate)
			{
				try
				{
					Directory.CreateDirectory(Path.GetDirectoryName(file));
					var fi = new FileInfo(file);
					if (fi.Exists && fi.Length > MaxBytes)
					{
						string old = file + ".old";
						try { if (File.Exists(old)) File.Delete(old); File.Move(file, old); } catch { }
					}
					File.AppendAllText(file, line, Encoding.UTF8);
				}
				catch { }
			}
		}

		public static void Write(Exception ex)
		{
			Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Brand.Slug, "dock.log"),
				string.Concat(DateTime.Now, " WindowTheme: ", ex, "\r\n"));
		}

		// URL without query/fragment: safe for diagnostics.
		internal static string SafeUrl(string url)
		{
			try
			{
				Uri u;
				if (Uri.TryCreate(url, UriKind.Absolute, out u)) return u.Scheme + "://" + u.Host + u.AbsolutePath;
			}
			catch { }
			return "<url>";
		}

		// Never log full media titles, search terms, lyric text or exception text that may echo them.
		internal static string SafeError(Exception ex)
		{
			if (ex == null) return "<error>";
			return ex.GetType().Name + " (details redacted)";
		}

		// Applied to log text before it is previewed/exported for sharing.
		internal static string SanitizeLog(string text)
		{
			if (string.IsNullOrEmpty(text)) return "";
			try
			{
				text = Regex.Replace(text, @"(?i)(https?://[^\s?]+)\?[^\s]*", "$1?<redacted>");
				text = Regex.Replace(text, @"(?i)\b(q|title|query|artist)=([^\s&]+)", "$1=<redacted>");
				text = Regex.Replace(text, @"(?i)\b[a-z]:\\[^\r\n\t""'<>|]+", "<path>");
				text = Regex.Replace(text, @"\\\\(?:[^\\\s]+\\[^\\\s]+)+", "<unc-path>");
				return text;
			}
			catch { return "<log sanitize failed>"; }
		}
	}
}