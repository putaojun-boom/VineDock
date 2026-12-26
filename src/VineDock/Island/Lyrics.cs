// Lyrics for the Now Playing card: NetEase's public search + lyric endpoints, LRC parsed to
// timestamped lines, fetched once per track on a worker thread and cached.
using System;
using System.Collections.Generic;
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

        static readonly Dictionary<string, Track> cache = new Dictionary<string, Track>();
        static readonly HashSet<string> busy = new HashSet<string>();

        static Lyrics()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { } // TLS 1.2: NetEase refuses 1.0
        }

        static string Key(string title, string artist) { return (title ?? "") + "\u0001" + (artist ?? ""); }

        public static Track Peek(string title, string artist)
        {
            lock (cache) { Track t; return cache.TryGetValue(Key(title, artist), out t) ? t : null; }
        }

        public static void Fetch(string title, string artist, Action done)
        {
            if (string.IsNullOrEmpty(title)) return;
            if (!SetCfg.GetBool("online-lyrics", true)) return;
            string key = Key(title, artist);
            lock (cache)
            {
                if (cache.ContainsKey(key) || busy.Contains(key)) return;
                busy.Add(key);
            }
            Task.Run(() =>
            {
                Track t = null;
                try { t = Download(title, artist); } catch { }
                lock (cache)
                {
                    if (cache.Count > 60) cache.Clear();
                    cache[key] = t;
                    busy.Remove(key);
                }
                try { done(); } catch { }
            });
        }

        static WebClient Client()
        {
            var c = new WebClient { Encoding = Encoding.UTF8 };
            c.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/120 Safari/537.36");
            c.Headers.Add("Referer", "https://music.163.com/");
            return c;
        }

        static Track Download(string title, string artist)
        {
            using (WebClient c = Client())
            {
                string q = Uri.EscapeDataString((title + " " + (artist ?? "")).Trim());
                string search = c.DownloadString("https://music.163.com/api/search/get/web?csrf_token=&s=" + q + "&type=1&offset=0&total=true&limit=3");
                Match id = Regex.Match(search, "\"id\":(\\d+),\"mark\":\\d+,\"status\":");
                if (!id.Success) return null;
                double dur = 0;
                Match dm = Regex.Match(search.Substring(id.Index), "\"duration\":(\\d+)");
                if (dm.Success) dur = int.Parse(dm.Groups[1].Value) / 1000.0;
                string lyric = c.DownloadString("https://music.163.com/api/song/lyric?id=" + id.Groups[1].Value + "&lv=1&kv=1&tv=-1");
                Match m = Regex.Match(lyric, "\"lyric\":\"((?:[^\"\\\\]|\\\\.)*)\"");
                if (!m.Success) return null;
                Track t = Parse(Unescape(m.Groups[1].Value));
                if (t != null) t.Duration = dur;
                return t;
            }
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
