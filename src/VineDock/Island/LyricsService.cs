using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace VineDock
{
    // ---------------------------------------------------------------------------------------------
    // Synced lyrics, fetched once per track from NetEase's public search/lyric endpoints.
    // The island never blocks on the network: while a lookup is in flight it shows "正在获取歌词…".
    // ---------------------------------------------------------------------------------------------
    static partial class LyricsService
    {
        public sealed class Line
        {
            public double At;
            public string Text;
            public Word[] Words;
        }

        static readonly object gate = new object();
        static readonly Dictionary<string, List<Line>> cache = new Dictionary<string, List<Line>>(StringComparer.Ordinal);
        static readonly HashSet<string> pending = new HashSet<string>(StringComparer.Ordinal);
        static readonly Dictionary<string, int> failedAt = new Dictionary<string, int>(StringComparer.Ordinal);
        public static event Action Changed;
        static int generation;

        internal static void ClearCache()
        {
            lock (gate)
            {
                generation++;
                cache.Clear();
                pending.Clear();
                failedAt.Clear();
            }
        }

        public static string Key(string title, string artist, long songId)
        {
            if (songId > 0) return "netease:" + songId.ToString(CultureInfo.InvariantCulture);
            return (title ?? "").Trim() + "\u0001" + (artist ?? "").Trim();
        }

        public static List<Line> Get(string key)
        {
            lock (gate)
            {
                List<Line> lines;
                return cache.TryGetValue(key ?? "", out lines) ? lines : null;
            }
        }


        public static bool IsFailed(string key)
        {
            lock (gate)
            {
                int at;
                return failedAt.TryGetValue(key ?? "", out at) && unchecked(Environment.TickCount - at) < 120000;
            }
        }

        internal static void Retry(string title,string artist,long songId)
        {
            string key=Key(title,artist,songId);
            lock(gate){
                failedAt.Remove(key);
                List<Line> lines;
                if(cache.TryGetValue(key,out lines) && lines.Count==0)cache.Remove(key);
            }
            Request(title,artist,songId);
        }

        public static void Request(string title, string artist, long songId)
        {
            if (string.IsNullOrWhiteSpace(title)) return;
            int epoch=MediaCache.Version;
            int requestGeneration;
            string key = Key(title, artist, songId);
            lock (gate)
            {
                if (cache.ContainsKey(key) || pending.Contains(key) || pending.Count>=8) return;
                int failed;
                if (failedAt.TryGetValue(key, out failed) && unchecked(Environment.TickCount - failed) < 120000) return;
                failedAt.Remove(key);
                requestGeneration = generation;
                pending.Add(key);
            }

            Task.Run(async delegate
            {
                await MediaCache.Workers.WaitAsync().ConfigureAwait(false);
                List<Line> lines = null;
                try
                {
                    if(epoch!=MediaCache.Version)return;
                    var ser=new JavaScriptSerializer();
                    var bytes=MediaCache.Read(key,".json");
                    if(bytes!=null)try{
                        lines=ser.Deserialize<List<Line>>(Encoding.UTF8.GetString(bytes));
                        if(lines==null || lines.Count==0 || lines.Any(l=>l==null || l.Text==null || double.IsNaN(l.At)))lines=null;
                    }catch{lines=null;}
                    if(lines==null && SetCfg.GetBool("online-lyrics",true)){
                        lines=songId>0?ById(songId,ser):Fetch(title,artist);
                        if(lines!=null && lines.Count>0)try{
                            MediaCache.Write(epoch,key,".json",Encoding.UTF8.GetBytes(ser.Serialize(lines)));
                        }catch{}
                    }
                    Program.Log("LYRICS lines=" + (lines == null ? "null" : lines.Count.ToString()));
                }
                catch (Exception ex) { lines = null; Program.Log("LYRICS failed " + ex.GetType().Name); }
                finally {MediaCache.Workers.Release();}
                lock (gate)
                {
                    if (requestGeneration != generation) return;
                    pending.Remove(key);
                    if (lines == null)
                    {
                        if(failedAt.Count>=128) failedAt.Remove(failedAt.Keys.First());
                        failedAt[key] = Environment.TickCount;
                    }
                    else
                    {
                        failedAt.Remove(key);
                        if (cache.Count>=64) cache.Remove(cache.Keys.First());
                        cache[key] = lines;
                    }
                }
                try { Action h = Changed; if (h != null) h(); } catch { }
            });
        }

        static List<Line> Fetch(string title, string artist)
        {
            string cleanArtist = CleanArtist(artist);
            string q1 = (title + " " + cleanArtist).Trim();
            string q2 = (title ?? "").Trim();
            string[] queries = q1.Length == 0 ? new[] { q2 } : (q1 == q2 ? new[] { q1 } : new[] { q1, q2 });
            List<object> songs = null;
            var ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 16 * 1024 * 1024;

            foreach (string query in queries)
            {
                if (string.IsNullOrWhiteSpace(query)) continue;
                string body = "s=" + Uri.EscapeDataString(query) + "&type=1&offset=0&total=true&limit=5";
                foreach (string endpoint in new[]
                {
                    "https://music.163.com/api/search/get/web",
                    "https://music.163.com/api/cloudsearch/pc",
                    "https://music.163.com/api/search/get/"
                })
                {
                    string json = Download(endpoint, body);
                    // Some networks reject the POST form; the GET endpoint is the same public search.
                    if (string.IsNullOrEmpty(json))
                        json = Download(endpoint + (endpoint.Contains("?") ? "&" : "?") + body);
                    Program.Log("LYRICS search " + VineDockLog.SafeUrl(endpoint) + " q=<redacted> json=" + (json == null ? "null" : json.Length.ToString()));
                    songs = ParseSongs(json, ser);
                    if (songs != null && songs.Count > 0) break;
                }
                if (songs != null && songs.Count > 0) break;
            }

            // Offline / API-blocked networks: LRCLIB is a public, plugin-free synced-lyrics database.
            if (songs == null || songs.Count == 0)
            {
                List<Line> fallback = FetchLrclib(title, artist, ser);
                if (fallback != null && fallback.Count > 0) return fallback;
                return null;
            }

            long bestId = 0;
            int bestScore = -1;
            string nt = Normalize(title);
            string na = Normalize(artist);
            foreach (object so in songs)
            {
                var song = so as Dictionary<string, object>;
                if (song == null || !song.ContainsKey("id")) continue;
                long id;
                try { id = Convert.ToInt64(song["id"], CultureInfo.InvariantCulture); } catch { continue; }
                string sn = song.ContainsKey("name") ? Convert.ToString(song["name"], CultureInfo.InvariantCulture) : "";
                string sa = "";
                try
                {
                    var arr = (song.ContainsKey("artists") ? song["artists"] as System.Collections.IEnumerable : null)
                        ?? (song.ContainsKey("ar") ? song["ar"] as System.Collections.IEnumerable : null);
                    if (arr != null)
                    {
                        var names = new List<string>();
                        foreach (object a in arr)
                        {
                            var ad = a as Dictionary<string, object>;
                            if (ad != null && ad.ContainsKey("name")) names.Add(Convert.ToString(ad["name"], CultureInfo.InvariantCulture));
                        }
                        sa = string.Join(" / ", names.ToArray());
                    }
                }
                catch { }
                int score = 0;
                string nsn = Normalize(sn), nsa = Normalize(sa);
                if (nsn == nt) score += 80;
                else if (nsn.Length > 0 && (nsn.Contains(nt) || nt.Contains(nsn))) score += 35;
                if (na.Length > 0 && nsa.Length > 0)
                {
                    bool artistOk = nsa == na || nsa.Contains(na) || na.Contains(nsa);
                    if (artistOk) score += 60;
                    // Same title by a different singer is the usual cause of lyrics that look
                    // "wrong" or drift out of sync. Keep it only as a last resort.
                    else score -= 45;
                }
                if (score > bestScore) { bestScore = score; bestId = id; }
            }
            if (bestId <= 0) return null;

            return ById(bestId,ser);
        }

        static List<Line> ById(long bestId, JavaScriptSerializer ser)
        {
            string query="?id="+bestId.ToString(CultureInfo.InvariantCulture)+"&lv=-1&kv=-1&tv=-1";
            const string endpoint="https://music.163.com/api/song/lyric";
            try
            {
                var words=ReadLyrics(Download(endpoint+"/v1"+query+"&yv=-1&ytv=-1&yrv=-1&rv=-1&cp=false"),ser);
                if(words!=null) return words;
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            return ReadLyrics(Download(endpoint+query),ser);
        }

        static List<object> ParseSongs(string json, JavaScriptSerializer ser)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var root = ser.Deserialize<Dictionary<string, object>>(json);
                if (root == null || !root.ContainsKey("result") || root["result"] == null) return null;
                var result = root["result"] as Dictionary<string, object>;
                if (result == null || !result.ContainsKey("songs") || result["songs"] == null) return null;
                var arr = result["songs"] as object[];
                if (arr != null) return new List<object>(arr);
                var seq = result["songs"] as System.Collections.IEnumerable;
                if (seq == null) return null;
                var list = new List<object>();
                foreach (object o in seq) list.Add(o);
                return list;
            }
            catch { return null; }
        }

        // Public fallback used when music.163.com is unreachable or the song is not in its search
        // index. LRCLIB returns the same LRC timestamp format, so no extra parser is needed.
        static List<Line> FetchLrclib(string title, string artist, JavaScriptSerializer ser)
        {
            try
            {
                string cleanArtist = CleanArtist(artist);
                string q = (title + " " + cleanArtist).Trim();
                string json = Download("https://lrclib.net/api/search?q=" + Uri.EscapeDataString(q));
                if (string.IsNullOrEmpty(json)) return null;
                var rows = ser.Deserialize<object[]>(json);
                if (rows == null) return null;
                foreach (object row in rows)
                {
                    var d = row as Dictionary<string, object>;
                    if (d == null) continue;
                    string synced = d.ContainsKey("syncedLyrics") ? Convert.ToString(d["syncedLyrics"], CultureInfo.InvariantCulture) : null;
                    if (string.IsNullOrWhiteSpace(synced)) continue;
                    List<Line> lines = ParseLrc(synced);
                    if (lines != null && lines.Count > 0)
                    {
                        Program.Log("LYRICS lrclib title=<redacted> lines=" + lines.Count);
                        return lines;
                    }
                }
            }
            catch (Exception ex) { Program.Log("LYRICS lrclib failed " + VineDockLog.SafeError(ex)); }
            return null;
        }

        static string Download(string url) { return Download(url, null); }

        static string Download(string url, string form)
        {
            try
            {
                if(!SetCfg.GetBool("online-lyrics",true))return null;
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = req.ReadWriteTimeout = 4000;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                req.UserAgent = "VineDock/" + OnlineUpdate.CurrentVersion();
                req.Referer = "https://music.163.com/";
                req.Accept = "application/json, text/plain, */*";
                if (form != null)
                {
                    byte[] data = Encoding.UTF8.GetBytes(form);
                    req.Method = "POST";
                    req.ContentType = "application/x-www-form-urlencoded";
                    req.ContentLength = data.Length;
                    using (var output = req.GetRequestStream()) output.Write(data, 0, data.Length);
                }
                using (var response = req.GetResponse())
                using (var input = response.GetResponseStream()) return Lyrics.ReadLimited(input);
            }
            catch (Exception ex) { Program.Log("LYRICS http " + VineDockLog.SafeError(ex)); return null; }
        }

        static string CleanArtist(string artist)
        {
            if (string.IsNullOrWhiteSpace(artist)) return "";
            string a = artist.Trim();
            string low = a.ToLowerInvariant();
            if (low == "unknown artist" || low == "unknown" || low == "various artists" || low == "未知艺术家" || low == "未知")
                return "";
            return a;
        }

        static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s.ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            }
            return sb.ToString();
        }

        static readonly Regex Stamp = new Regex(@"\G\[([0-9]{1,3}):([0-9]{1,2})(?:[.,:]([0-9]{1,3}))?\]",RegexOptions.Compiled);
        static readonly Regex FileShift = new Regex(@"^\[offset:\s*([+-]?\d+)\s*\]$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

        static List<Line> ParseLrc(string raw)
        {
            var lines = new List<Line>();
            if (string.IsNullOrEmpty(raw) || raw.Length>1024*1024) return lines;
            var rows = raw.TrimStart('\ufeff').Replace("\r","").Split('\n');
            double shift=0;
            foreach (string row in rows)
            {
                Match offset=FileShift.Match(row.Trim());
                int ms;
                if (offset.Success && int.TryParse(offset.Groups[1].Value,out ms) && ms>=-60000 && ms<=60000)
                {
                    shift=ms/1000d;
                    break;
                }
            }
            foreach (string row in rows)
            {
                string source=row.Trim();
                if (source.Length>8192) continue;
                var times=Stamp.Matches(source);
                if (times.Count==0 || times.Count>128) continue;
                Match last=times[times.Count-1];
                string text=source.Substring(last.Index+last.Length).Trim();
                foreach (Match stamp in times)
                {
                    int minutes=int.Parse(stamp.Groups[1].Value,CultureInfo.InvariantCulture);
                    int seconds=int.Parse(stamp.Groups[2].Value,CultureInfo.InvariantCulture);
                    if (seconds>=60) continue;
                    int milli=int.Parse(stamp.Groups[3].Value.PadRight(3,'0'),CultureInfo.InvariantCulture);
                    lines.Add(new Line { At=Math.Max(0,(minutes*60+seconds)+milli/1000d-shift),Text=text });
                    if (lines.Count>=12000) break;
                }
                if (lines.Count>=12000) break;
            }
            if (!lines.Exists(x=>x.Text.Length!=0)) return new List<Line>();
            // Keep explicit instrumental gaps. At equal timestamps prefer actual words.
            return lines.OrderBy(x=>x.At).ThenBy(x=>x.Text.Length==0?0:1).ToList();
        }

        public static int IndexAt(List<Line> lines, double position)
        {
            if (lines == null || lines.Count == 0) return -1;
            int lo = 0, hi = lines.Count - 1, found = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (lines[mid].At <= position) { found = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            return found;
        }
    }
}
