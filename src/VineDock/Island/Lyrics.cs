// Lyrics for the Now Playing card: NetEase's public search + lyric endpoints, LRC parsed to
// timestamped lines, fetched once per track on a worker thread and cached.
// Successful tracks are also kept in %APPDATA%\VineDock\lyrics-cache.dat (at most MaxTracks,
// newest last) so a track heard yesterday still shows lyrics when offline.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace VineDock
{
    static class Lyrics
    {
        public sealed class Track
        {
            public double[] Time;
            public string[] Line;
            public double Duration; // seconds, 0 when the search result did not carry one
            public int IndexAt(double sec)
            {
                if (Time == null || Time.Length == 0) return -1;
                int i = Array.BinarySearch(Time, sec);
                if (i < 0) i = ~i - 1;
                return i < 0 ? -1 : Math.Min(i, Line.Length - 1);
            }
        }

        const int MaxTracks = 60;
        const string CacheHeader = "VDLYR1";
        static readonly Dictionary<string, Track> cache = new Dictionary<string, Track>();
        static readonly List<string> order = new List<string>(); // oldest first, newest last
        static readonly HashSet<string> busy = new HashSet<string>();
        static bool loaded;
        static int generation;
        internal static int Generation { get { return System.Threading.Volatile.Read(ref generation); } }
        internal const string ClearSignal = "VineDockIslandClearLyrics";
        static bool stampKnown;
        static long stampTicks, stampLen;

        static Lyrics()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { } // TLS 1.2: NetEase refuses 1.0
        }

        static string Key(string title, string artist) { return (title ?? "") + "\u0001" + (artist ?? ""); }

        static string CacheFile { get { return Path.Combine(AppPaths.DataDir, "lyrics-cache.dat"); } }

        // Memory and disk share one cache: whenever the file was replaced or removed elsewhere
        // (settings "clear lyrics cache", or another island process), drop memory and read it again.
        static void SyncFromDiskLocked()
        {
            string path = CacheFile;
            long ticks = 0, len = 0;
            try
            {
                var fi = new FileInfo(path);
                if (fi.Exists) { ticks = fi.LastWriteTimeUtc.Ticks; len = fi.Length; }
            }
            catch { }
            if (stampKnown && ticks == stampTicks && len == stampLen) return;
            stampKnown = true; stampTicks = ticks; stampLen = len;
            if (loaded) { cache.Clear(); order.Clear(); } else loaded = true;
            if (ticks == 0) return;
            LoadLocked(path);
        }

        static void LoadLocked(string path)
        {
            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                if (lines.Length == 0 || lines[0] != CacheHeader) return;
                string title = null, artist = null;
                double duration = 0;
                List<double> times = null;
                List<string> texts = null;
                for (int i = 1; i < lines.Length; i++)
                {
                    string[] p = lines[i].Split('\t');
                    if (p.Length >= 4 && p[0] == "T")
                    {
                        FlushLoaded(title, artist, duration, times, texts);
                        try
                        {
                            title = Encoding.UTF8.GetString(Convert.FromBase64String(p[1]));
                            artist = Encoding.UTF8.GetString(Convert.FromBase64String(p[2]));
                        }
                        catch { title = null; artist = null; }
                        duration = 0;
                        double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out duration);
                        times = new List<double>();
                        texts = new List<string>();
                    }
                    else if (p.Length >= 3 && p[0] == "L" && title != null && times != null)
                    {
                        double at;
                        if (!double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out at) || double.IsNaN(at) || at < 0) continue;
                        string text;
                        try { text = Encoding.UTF8.GetString(Convert.FromBase64String(p[2])); } catch { continue; }
                        if (text.Length == 0) continue;
                        times.Add(at);
                        texts.Add(text);
                    }
                }
                FlushLoaded(title, artist, duration, times, texts);
            }
            catch { }
        }

        static void FlushLoaded(string title, string artist, double duration, List<double> times, List<string> texts)
        {
            if (title == null || times == null || texts == null || texts.Count == 0) return;
            string key = Key(title, artist);
            if (cache.ContainsKey(key)) return;
            cache[key] = new Track { Time = times.ToArray(), Line = texts.ToArray(), Duration = duration };
            order.Add(key);
            while (order.Count > MaxTracks) { cache.Remove(order[0]); order.RemoveAt(0); }
        }

        // Rewrites the file from memory. Caller holds the cache lock on a worker thread.
        static void SaveLocked()
        {
            string path = CacheFile;
            string tmp = path + ".tmp";
            try
            {
                var sb = new StringBuilder();
                sb.Append(CacheHeader).Append('\n');
                int written = 0;
                for (int i = order.Count - 1; i >= 0 && written < MaxTracks; i--)
                {
                    string k = order[i];
                    Track t;
                    if (!cache.TryGetValue(k, out t) || t == null || t.Time == null || t.Line == null || t.Time.Length == 0) continue;
                    int sep = k.IndexOf('\u0001');
                    string title = sep >= 0 ? k.Substring(0, sep) : k;
                    string artist = sep >= 0 ? k.Substring(sep + 1) : "";
                    sb.Append("T\t").Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(title)))
                      .Append('\t').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(artist)))
                      .Append('\t').Append(t.Duration.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
                    int n = Math.Min(t.Time.Length, t.Line.Length);
                    for (int j = 0; j < n; j++)
                    {
                        sb.Append("L\t").Append(t.Time[j].ToString("R", CultureInfo.InvariantCulture))
                          .Append('\t').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(t.Line[j] ?? ""))).Append('\n');
                    }
                    written++;
                }
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                bool moved = false;
                try { if (File.Exists(path)) { File.Replace(tmp, path, null); moved = true; } } catch { }
                if (!moved) { try { if (File.Exists(path)) File.Delete(path); File.Move(tmp, path); moved = true; } catch { } }
                if (!moved) { try { File.Copy(tmp, path, true); } catch { } }
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                try
                {
                    var fi = new FileInfo(path);
                    if (fi.Exists) { stampKnown = true; stampTicks = fi.LastWriteTimeUtc.Ticks; stampLen = fi.Length; }
                }
                catch { }
            }
            catch { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }

        public static Track Peek(string title, string artist)
        {
            lock (cache)
            {
                SyncFromDiskLocked();
                Track t;
                return cache.TryGetValue(Key(title, artist), out t) ? t : null;
            }
        }

        // Drops every cached lyric line (hits, misses and the disk copy). The next Now Playing
        // card fetches again on demand; a running island drops its copy on the next peek.
        public static bool ClearCache()
        {
            bool removed;
            lock (cache)
            {
                System.Threading.Interlocked.Increment(ref generation);
                cache.Clear();
                order.Clear();
                busy.Clear();
                loaded = true;
                stampKnown = true; stampTicks = 0; stampLen = 0;
                try { File.Delete(CacheFile); removed = !File.Exists(CacheFile); }
                catch (Exception) { removed = false; }
            }
            // The floating island can run either in this process or in its own Forms loop.
            var island = IslandForm.Instance;
            if (island != null && !island.IsDisposed) island.ClearLyricDisplay();
            else LyricsService.ClearCache();
            try { using (var signal = System.Threading.EventWaitHandle.OpenExisting(ClearSignal)) signal.Set(); }
            catch (System.Threading.WaitHandleCannotBeOpenedException) { } // no separate island
            catch (Exception) { return false; }
            return removed;
        }

        public static void Fetch(string title, string artist, Action done)
        {
            if (string.IsNullOrEmpty(title)) return;
            if (!SetCfg.GetBool("online-lyrics", true)) return;
            int requestGeneration;
            string key = Key(title, artist);
            lock (cache)
            {
                SyncFromDiskLocked();
                if (cache.ContainsKey(key) || busy.Contains(key)) return;
                requestGeneration = generation;
                busy.Add(key);
            }
            Task.Run(() =>
            {
                Track t = null;
                try { t = Download(title, artist); } catch { }
                lock (cache)
                {
                    if (requestGeneration != generation) return;
                    SyncFromDiskLocked();
                    if (!cache.ContainsKey(key)) order.Add(key);
                    cache[key] = t;
                    while (order.Count > MaxTracks)
                    {
                        string old = order[0];
                        order.RemoveAt(0);
                        if (old != key) cache.Remove(old);
                    }
                    busy.Remove(key);
                    if (t != null) SaveLocked(); // misses stay in memory only; the next play retries them
                }
                try { done(); } catch { }
            });
        }

        // Every request has a hard deadline and a size cap. WebClient had neither, so an
        // unreachable or stalled endpoint could pin the worker thread for minutes and a huge
        // body was read whole. A slow network now just misses (the next play retries) instead
        // of hanging the fetch queue.
        const int RequestTimeoutMs = 8000;
        const int MaxResponseBytes = 1024 * 1024;

        static string GetText(string url)
        {
            if(!SetCfg.GetBool("online-lyrics",true))return null;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = RequestTimeoutMs;
            req.ReadWriteTimeout = RequestTimeoutMs;
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/120 Safari/537.36";
            req.Referer = "https://music.163.com/";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (WebResponse resp = req.GetResponse())
            using (Stream stream = resp.GetResponseStream())
            return ReadLimited(stream);
        }

        internal static string ReadLimited(Stream stream)
        {
            using (var buffer = new MemoryStream())
            {
                OnlineUpdate.CopyBounded(stream, buffer, MaxResponseBytes, null);
                return Encoding.UTF8.GetString(buffer.ToArray()).TrimStart('\uFEFF');
            }
        }

        static Track Download(string title, string artist)
        {
            string q = Uri.EscapeDataString((title + " " + (artist ?? "")).Trim());
            string search = GetText("https://music.163.com/api/search/get/web?csrf_token=&s=" + q + "&type=1&offset=0&total=true&limit=3");
            Match id = Regex.Match(search, "\"id\":(\\d+),\"mark\":\\d+,\"status\":");
            if (!id.Success) return null;
            double dur = 0;
            Match dm = Regex.Match(search.Substring(id.Index), "\"duration\":(\\d+)");
            if (dm.Success) dur = int.Parse(dm.Groups[1].Value) / 1000.0;
            string lyric = GetText("https://music.163.com/api/song/lyric?id=" + id.Groups[1].Value + "&lv=1&kv=1&tv=-1");
            Match m = Regex.Match(lyric, "\"lyric\":\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (!m.Success) return null;
            Track t = Parse(Unescape(m.Groups[1].Value));
            if (t != null) t.Duration = dur;
            return t;
        }

        static string Unescape(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                if (ch != '\\' || i + 1 >= s.Length) { sb.Append(ch); continue; }
                char n = s[++i];
                if (n == 'n') sb.Append('\n');
                else if (n == 'r') { }
                else if (n == 't') sb.Append('\t');
                else sb.Append(n);
            }
            return sb.ToString();
        }

        static Track Parse(string lrc)
        {
            var times = new List<double>();
            var lines = new List<string>();
            foreach (string raw in lrc.Split('\n'))
            {
                Match m = Regex.Match(raw, "^\\[(\\d{1,2}):(\\d{2})(?:[.:](\\d{2,3}))?\\](.*)$");
                if (!m.Success) continue;
                string text = m.Groups[4].Value.Trim();
                if (text.Length == 0) continue;
                if (Regex.IsMatch(text, "^(作词|作曲|编曲|制作人|制作|吉他|贝斯|鼓|和声|录音|混音|母带|发行|出品|监制|统筹|企划|OP|SP)\\s*[:：]")) continue;
                if (Regex.IsMatch(text, "(?i)\\b(arranged|conducted|recorded|produced|composed|written by|mixed|mastered|studio|guitar|bass|drums|piano|strings|programming|coordination|producer|lyricist|composer|engineer\\w*|vocal\\w*|chorus|harmony|orchestra\\w*|conductor|manager|publisher|director|stylist|makeup|artwork|photograph\\w*|design\\w*|video|mv)\\b")) continue;
                double ms = 0;
                if (m.Groups[3].Success) { string f = m.Groups[3].Value; ms = f.Length == 2 ? int.Parse(f) * 10 : int.Parse(f); }
                times.Add(int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value) + ms / 1000.0);
                lines.Add(text);
            }
            if (lines.Count == 0) return null;
            double[] t2 = times.ToArray();
            string[] l2 = lines.ToArray();
            Array.Sort(t2, l2);
            return new Track { Time = t2, Line = l2 };
        }
    }
}