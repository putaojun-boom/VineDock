// VineDock island hosts media, focus sessions, tools and notifications.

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
    // Shared type scale for the island so every music surface uses the same three roles:
    // primary title / active lyric, body text (artist, time), and captions / status hints.
    static class IslandType
    {
        internal const float Title = 13f;
        internal const float Body = 10.5f;
        internal const float Meta = 9.5f;
    }

    // ---------------------------------------------------------------------------------------------
    // Appearance model (saved as @island-* lines in dock.txt, same file the rest of VineDock uses)
    // ---------------------------------------------------------------------------------------------
    static class IslandCfg
    {
        // Older dock.txt files used "@island off" before the split into island-enabled / island-standalone.
        // Without this migration an upgrade silently reads "island-enabled" as missing and turns the island
        // back on, even though the user had switched it off.
        static bool LegacyOff(string v)
        {
            if (string.IsNullOrWhiteSpace(v)) return false;
            v = v.Trim().ToLowerInvariant();
            return v == "off" || v == "false" || v == "0" || v == "no" || v == "hidden" || v == "hide" || v == "关" || v == "关闭";
        }

        public static bool Enabled
        {
            get
            {
                string v = SetCfg.Get("island-enabled");
                if (string.IsNullOrEmpty(v))
                {
                    string legacy = SetCfg.Get("island");
                    if (!string.IsNullOrEmpty(legacy))
                    {
                        bool on = !LegacyOff(legacy);
                        SetCfg.SetBool("island-enabled", on);
                        return on;
                    }
                }
                return SetCfg.GetBool("island-enabled", true);
            }
        }
        public static bool WordLyrics { get { return SetCfg.GetBool("island-word-lyrics", true); } }
        public static bool PanelLyrics { get { return SetCfg.GetBool("island-panel-lyrics", true); } }
        public static bool CollapsedLyrics { get { return SetCfg.GetBool("island-collapsed-lyrics", true); } }

        public static string Shape
        {
            get
            {
                string v = (SetCfg.Get("island-shape") ?? "notch").Trim().ToLowerInvariant();
                return v == "pill" ? "pill" : "notch";
            }
        }

        public static string Dock
        {
            get
            {
                string v = (SetCfg.Get("island-dock") ?? "top").Trim().ToLowerInvariant();
                // "taskbar" was removed in 3.2.2; legacy configs fall back to the top dock.
                if (v == "bottom" || v == "left" || v == "right") return v;
                return "top";
            }
        }

        public static int OffsetPct
        {
            get
            {
                int n;
                if (!int.TryParse(SetCfg.Get("island-offset"), out n) || n < -100 || n > 100) n = 0;
                return n;
            }
        }

        public static float LyricOffset
        {
            get
            {
                float f;
                string s = SetCfg.Get("island-lyric-offset");
                if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f) || f < -3f || f > 3f) f = 0.35f;
                return f;
            }
        }

        public static bool TopBarFit { get { return SetCfg.GetBool("island-topbar-fit", true); } }
        public static bool UserPinned { get { return SetCfg.GetBool("island-pin", false); } }
        public static string Material
        {
            get
            {
                string v = (SetCfg.Get("island-material") ?? "none").Trim().ToLowerInvariant();
                return v == "matte" || v == "acrylic" ? v : "none";
            }
        }

        public static int SizePct
        {
            get
            {
                int n;
                if (!int.TryParse(SetCfg.Get("island-size"), out n) || n < 80 || n > 140) n = 120;
                return n;
            }
        }

        public static float Scale { get { return SizePct / 100f; } }

        public static void Reset()
        {
            SetCfg.Set("island-skin", null, false);
            SetCfg.Set("island-shape", null, false);
            SetCfg.Set("island-size", null, false);
            SetCfg.Set("island-dock", null, false);
            SetCfg.Set("island-offset", null, false);
            SetCfg.Set("island-topbar-fit", null, false);
            SetCfg.Set("island-material", null, false);
            SetCfg.Set("island-panel-lyrics", null, false);
            SetCfg.Set("island-word-lyrics", null, false);
            SetCfg.Set("island-collapsed-lyrics", null, false);
            SetCfg.Set("island-enabled", null, false);
        }
    }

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

        public static void Request(string title, string artist, long songId)
        {
            if (string.IsNullOrWhiteSpace(title)) return;
            if (!SetCfg.GetBool("online-lyrics", true)) return;
            int requestGeneration;
            string key = Key(title, artist, songId);
            lock (gate)
            {
                if (cache.ContainsKey(key) || pending.Contains(key)) return;
                int failed;
                if (failedAt.TryGetValue(key, out failed) && unchecked(Environment.TickCount - failed) < 120000) return;
                failedAt.Remove(key);
                requestGeneration = generation;
                pending.Add(key);
            }

            Task.Factory.StartNew(delegate
            {
                List<Line> lines = null;
                try
                {
                    if (songId > 0)
                    {
                        try { lines = ById(songId, new JavaScriptSerializer()); }
                        catch { lines = null; }
                    }
                    if (songId == 0) lines = Fetch(title, artist);
                    Program.Log("LYRICS lines=" + (lines == null ? "null" : lines.Count.ToString()));
                }
                catch (Exception ex) { lines = null; Program.Log("LYRICS failed " + ex.GetType().Name); }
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

    // ---------------------------------------------------------------------------------------------
    // The island window
    // ---------------------------------------------------------------------------------------------
    sealed partial class IslandForm : Form
    {
        public static IslandForm Instance;

        // A standalone VineIsland.exe owns the island. The dock's in-process copy must stay
        // hidden (and not be re-shown by the media-feed timer) while that process is alive.
        public static bool SuppressBuiltIn;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        // Event-driven only. The bar maintains the pair's relative order across processes.
        void ForceTopMost()
        {
            try
            {
                if (!IsHandleCreated || !Visible) return;
                ZOrder.Need(this);
                ZOrder.Settle();
            }
            catch { }
        }

        // DAOZAI's music card geometry: 419 x 140 expanded, 143 x 30 collapsed.
        // Left/right collapsed pills swap the two axes (30 x 143) before opening.
        const float PanelW = 419f;
        const float PanelH = 148f;
        const float CollapsedW = 143f;
        float compactRoom = 300f;
        const float SideW = MusicIslandLayout.SideWidth;
        const float SideH = MusicIslandLayout.SideHeight;
        bool SideDock { get { string d = IslandCfg.Dock; return d == "left" || d == "right"; } }
        // Side vertical dual-column lyrics are used for music; tool pages and the focus desk keep
        // their existing horizontal 419x148 layout anchored to the same screen edge.
        bool SidePanelMode { get { return SideDock && toolPage == 0 && !DeskMode; } }
        bool SingleLyric { get { return HasMedia && Playing && !DeskMode && toolPage == 0 && IslandCfg.CollapsedLyrics &&
            (IslandCfg.Dock == "top" || IslandCfg.Dock == "bottom"); } }
        float MusicWidth { get { return SingleLyric ? compactRoom : CollapsedW; } }
        const float CollapsedLyricW = 300f;
        const float CollapsedH = 30f;
        const float PillGap = 0f;
        const float ShadowPad = 0f;
        // 1.0.4: the bottom-docked island (pill and expanded panel alike) sits flush on the dock
        // container's top edge with no gap. The top/left/right anchors keep their own geometry.
        const float DockGap = 0f;
        // Hover is the primary way into the island, so opening must be visibly faster
        // than the old 15/s ease while keeping the same shape animation. Closing stays
        // a little softer so brushing past the edge does not slam the panel shut.
        const float HoverOpenRate = 26f;
        const float HoverCloseRate = 18f;
        const int HoverCloseDelayMs = 300;
        const int WH_KEYBOARD_LL = 13;
        const int WM_KEYDOWN = 0x100;
        const int WM_SYSKEYDOWN = 0x104;
        const int WM_KEYUP = 0x101;
        const int WM_SYSKEYUP = 0x105;
        const int VK_CAPITAL = 0x14;

        sealed class Hit
        {
            public string Id;
            public RectangleF Rect;
            public Action Action;
        }

        struct Palette
        {
            public Color Paper, Paper2, Ink, Muted, Track, Button, Outline, Accent;
            public bool Dark;
            public int Alpha;
        }

        Surface surface;
        float compactScale;
        // 3.2.9: untransformed island scale for the current frame. The top-bar-fitting pill
        // shrinks geometry to bar height but music lyrics must keep this full font scale.
        float fullScale = 1f;
        int barHeight;
        int underBar;
        DateTime nextLayoutCheck;
        Timer timer;
        DateTime lastPollAt;
        DateTime lastReconcileAt;
        readonly List<Hit> hits = new List<Hit>();
        readonly Dictionary<string, Bitmap> artCache = new Dictionary<string, Bitmap>();

        float dpi = 1f;
        float S = 1f;
        float openT;
        bool expanded;
        bool pinned;
        bool userPinned;
        // Set when the user unpins: keeps the hover-open rule from immediately reopening the panel
        // while the pointer is still sitting on the chip. Cleared once the pointer leaves.
        bool hoverLock;
        bool seeking;
        float seekFrac;
        bool volumeOpen;
        bool volumeDrag;
        int previewSecond=-1;
        float volumeLevel = 0.5f;
        bool mutedNow;
        DateTime seekPreviewUntil = DateTime.MinValue;
        DateTime localSeekAt = DateTime.MinValue;
        MediaInfo dragCard;
        int seekSerial;
        DateTime seekFailedUntil;
        string localSeekKey = "";
        DateTime lastInside = DateTime.MinValue;
        bool mouseInside;

        string hoverId = "";
        bool lyricsUnavailable;
        bool PanelHasLyrics { get { return IslandCfg.PanelLyrics && !lyricsUnavailable; } }
        MediaInfo media;
        List<LyricsService.Line> lyrics;
        float lyricPos = -1f;
        string lyricKey = "";
        RectangleF panelRect;
        int frame;
        int? lastStatusTick,lastDeviceTick,lastMediaTick;
        bool batchingPaint,paintRequested;
        internal static bool TimerDue(int now,int? last,int ms){
            return !last.HasValue || unchecked((uint)(now-last.Value))>=(uint)ms;
        }
        internal static int PanelInterval(bool moving,bool interactive,bool playing,bool open){
            if(moving)return 15;
            if(interactive)return 33;
            if(playing)return open?70:80;
            return 120;
        }
        bool polling;
        double clockPos;
        long clockStamp = System.Diagnostics.Stopwatch.GetTimestamp();
        MediaInfo frameMedia;
        MediaSnapshot frameSnapshot;
        int frameDepth;
        internal MediaSnapshot CurrentFrame
        {
            get
            {
                if (frameSnapshot != null) return frameSnapshot;
                if (!HasMedia) return MediaSnapshot.Capture(null, 0, 0, false, 1);
                return MediaSnapshot.Capture(media, RawPosition(media), media.Duration, RawPlaying(media), clockRate);
            }
        }
        double PredictedClock()
        {
            double seconds = (System.Diagnostics.Stopwatch.GetTimestamp()-clockStamp)/(double)System.Diagnostics.Stopwatch.Frequency;
            return clockPos + (clockPlaying ? Math.Max(0,seconds)*clockRate : 0);
        }
        DateTime skipFailedUntil;
        int skipSerial;
        void RequestSkip(bool next)
        {
            var song=media;
            int serial=++skipSerial;
            skipFailedUntil=DateTime.MinValue;
            MediaFeed.SkipIsland(song,next,delegate(bool ok) {
                try { if(IsHandleCreated && !IsDisposed) BeginInvoke((Action)delegate {
                    if(IsDisposed || serial!=skipSerial || media==null || media.TrackId!=song.TrackId) return;
                    if(!ok) skipFailedUntil=DateTime.Now.AddSeconds(2);
                    lastPollAt=nextFullPoll=DateTime.MinValue;
                    Redraw();
                }); } catch(InvalidOperationException) { }
            });
        }
        string clockTrackKey = "";
        bool clockPlaying;
        bool playShown;
        bool playShownReady;
        DateTime nextFullPoll, calibrateUntil, calibratedUntil;
        bool calibrating;
        long ignoreSamplesThrough, lastTimelineStamp;
        double clockRate = 1;
        int lyricMotionStart, lyricRow = -1;
        float lyricFrom;
        bool lyricMoving;
        DateTime playCommandAt = DateTime.MinValue;
        bool capsState;
        bool capsKeyDown;
        string noticeTitle,noticeDetail,noticeIcon;
        int previousVolume=-1,previousPower=-1,previousBattery=-1;
        int emptyReads;
        long focusEnd;
        sealed class IslandNotice
        {
            public string Icon,Title,Detail;
            public int Priority;
            public DateTime Until;
        }
        readonly List<IslandNotice> pendingNotices=new List<IslandNotice>();
        DateTime nextBt;
        Task<List<string>> btRead;
        List<string> lastBt;
        DateTime noticeStart,levelStart;
        float levelFrom,levelTarget;
        float NoticeLevel(){
            float t=Motion.Reduced?1:Smooth((float)((DateTime.UtcNow-levelStart).TotalMilliseconds/135));
            return Lerp(levelFrom,levelTarget,t);
        }
        void AnimateLevel(string detail,bool first){
            int n;
            if(!int.TryParse((detail??"").TrimEnd('%'),out n))n=0;
            levelFrom=first?0:NoticeLevel();
            levelTarget=Math.Max(0,Math.Min(100,n))*.01f;
            levelStart=DateTime.UtcNow;
        }
        FileSystemWatcher downloadWatch,shotWatch;
        DateTime downloadRetry,shotRetry;
        static bool PartialName(string name) {
            string ext=Path.GetExtension(name??"").ToLowerInvariant();
            return ext==".crdownload" || ext==".partial" || ext==".part";
        }
        internal static bool CompletedDownload(string before,string after)
        {
            return PartialName(before) && !string.IsNullOrEmpty(after) && !PartialName(after) &&
                   !after.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase);
        }
        void QueueFileAlert(FileSystemWatcher watcher,bool shot,string path)
        {
            if(GamePaused || GameMode.On || !IsHandleCreated || IsDisposed)return;
            try { BeginInvoke((Action)delegate {
                if(GamePaused || GameMode.On || IsDisposed || (shot?shotWatch:downloadWatch)!=watcher)return;
                NotifyState("✓",shot?"截图已保存":"下载已完成",Path.GetFileName(path));
            }); } catch(InvalidOperationException){}
        }
        static void StopWatch(ref FileSystemWatcher watch)
        {
            var old=watch;watch=null;
            if(old!=null)old.Dispose();
        }
        void WatchFolder(ref FileSystemWatcher watch,ref DateTime watchRetry,bool shot,bool enabled)
        {
            if(!enabled){ StopWatch(ref watch); return; }
            if(watch!=null || DateTime.UtcNow<watchRetry)return;
            try{
                string folder=shot?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"Screenshots"):DownloadsPath();
                if(!Path.IsPathRooted(folder)||!Directory.Exists(folder)){watchRetry=DateTime.UtcNow.AddSeconds(45);return;}
                var listener=new FileSystemWatcher(folder){NotifyFilter=NotifyFilters.FileName,IncludeSubdirectories=false};
                watch=listener;
                if(shot)listener.Created+=delegate(object o,FileSystemEventArgs e){
                    if(Regex.IsMatch(e.Name,@"\.(png|jpe?g|webp)$",RegexOptions.IgnoreCase))QueueFileAlert(listener,true,e.FullPath);
                };
                listener.Renamed+=delegate(object o,RenamedEventArgs e){
                    if(shot ? Regex.IsMatch(e.Name,@"\.(png|jpe?g|webp)$",RegexOptions.IgnoreCase) : CompletedDownload(e.OldName,e.Name))
                        QueueFileAlert(listener,shot,e.FullPath);
                };
                listener.EnableRaisingEvents=true;
            } catch(Exception ex){StopWatch(ref watch);watchRetry=DateTime.UtcNow.AddMinutes(1);Program.Log("File notice unavailable: "+ex.GetType().Name);}
        }

        void NotifyState(string icon,string title,string detail)
        {
            var n=new IslandNotice {Icon=icon,Title=title,Detail=detail,
                Priority=icon=="!"||icon=="✓"?3:icon=="♪"?1:2,
                Until=DateTime.UtcNow.AddSeconds(icon=="♪"?3:25)};
            if(capsShown && noticeTitle==title && DateTime.Now<capsNoticeUntil){
                if(noticeDetail!=detail){
                    if(icon=="♪")AnimateLevel(detail,false);
                    noticeDetail=detail;Redraw();
                }
                capsNoticeUntil=DateTime.Now.AddMilliseconds(n.Priority==1?1150:2100);
                return;
            }
            pendingNotices.RemoveAll(x=>x.Title==title || (x.Icon==icon && (icon=="↯"||icon=="♪")));
            pendingNotices.Add(n);
            if(pendingNotices.Count>8)pendingNotices.RemoveAt(pendingNotices.FindIndex(x=>x.Priority==pendingNotices.Min(y=>y.Priority)));
        }
        void ShowNextNotice()
        {
            if(expanded||openT>.001f||volumeOpen||seeking||volumeDrag||pendingNotices.Count==0)return;
            DateTime now=DateTime.UtcNow;
            pendingNotices.RemoveAll(x=>x.Until<now);
            IslandNotice next=null;
            foreach(var n in pendingNotices)if(next==null||n.Priority>next.Priority)next=n;
            if(next==null)return;
            if(DateTime.Now<capsNoticeUntil && next.Title!=noticeTitle &&
               (next.Priority<3 || noticeIcon=="!" || noticeIcon=="✓"))return;
            pendingNotices.Remove(next);
            noticeTitle=next.Title;noticeIcon=next.Icon;noticeDetail=next.Detail;
            noticeStart=DateTime.UtcNow;
            if(noticeIcon=="♪")AnimateLevel(noticeDetail,true);
            capsNoticeUntil=DateTime.Now.AddMilliseconds(next.Priority==1?1150:2100);
            capsShown=true;Redraw();
        }
        void PollDevices()
        {
            if(!SetCfg.GetBool("island-bt",false)){lastBt=null;return;}
            if(btRead!=null && btRead.IsCompleted){
                if(btRead.Status==TaskStatus.RanToCompletion){
                    var devices=btRead.Result;
                    if(lastBt!=null){
                        foreach(string name in devices)if(!lastBt.Contains(name))NotifyState("＋","蓝牙已连接",name);
                        foreach(string name in lastBt)if(!devices.Contains(name))NotifyState("−","蓝牙已断开",name);
                    }
                    lastBt=devices;
                }
                btRead=null;
            }
            if(btRead==null && DateTime.UtcNow>=nextBt){
                nextBt=DateTime.UtcNow.AddSeconds(Appearance.FrameLimit==30?30:10);
                btRead=Task.Run(()=>DeviceFeed.ConnectedBluetooth());
            }
        }
        void ObserveStatus()
        {
            ShowNextNotice();
            int tick=Environment.TickCount;
            bool status=TimerDue(tick,lastStatusTick,expanded?450:900);
            bool devices=TimerDue(tick,lastDeviceTick,3000);
            if(!status && !devices)return;
            if(status)lastStatusTick=tick;
            if(devices){
                lastDeviceTick=tick;PollDevices();
                WatchFolder(ref downloadWatch,ref downloadRetry,false,SetCfg.GetBool("island-download-alert",false));
                WatchFolder(ref shotWatch,ref shotRetry,true,SetCfg.GetBool("island-shot-alert",false));
            }
            if(status && SetCfg.GetBool("island-sound-alert",true))
            {
                float level=Audio.Volume;
                if(level>=0)
                {
                    int v=Audio.Muted ? 101 : (int)Math.Round(level*100);
                    if(previousVolume>=0 && previousVolume!=v)
                        NotifyState("♪","系统音量",v==101?"已静音":v+"%");
                    previousVolume=v;
                }
            }
            if(!devices)return;
            if(SetCfg.GetBool("island-power-alert",true))
            {
                var ps=SystemInformation.PowerStatus;
                int percent=(int)Math.Round(ps.BatteryLifePercent*100);
                int power=(int)ps.PowerLineStatus;
                if(percent>=0 && percent<=100 && power<=1 && (ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery)==0)
                {
                    if(previousPower>=0 && previousPower!=power)
                        NotifyState("↯",power==1?"已接通电源":"使用电池",percent+"%");
                    else if(power==0 && previousBattery>20 && percent<=20)
                        NotifyState("!","电量偏低",percent+"%");
                    previousPower=power;previousBattery=percent;
                }
            }
        }
        bool capsShown;
        DateTime capsNoticeUntil = DateTime.MinValue;
        IntPtr capsHook = IntPtr.Zero;
        Win32.HookProc capsProc;

        void AdoptMedia(MediaInfo m)
        {
            if (m == null) return;
            string oldTitle = media == null ? null : media.Title;
            string oldArtist = media == null ? null : media.Artist;
            if (media != null && m.SampleTicks > 0 && media.SampleTicks >= m.SampleTicks) return;
            // A cloud log snapshot and a window-title fallback for the same song can briefly
            // differ only by SongId (0 on the fallback). That is not a new track: resetting the
            // card/clock here is what made the island restart mid-song at 0:00.
            bool sameTrack = media != null && oldTitle == m.Title && oldArtist == m.Artist && media.Source == m.Source &&
                !(media.SongId != 0 && m.SongId != 0 && media.SongId != m.SongId);
            bool trackChanged = !sameTrack;
            if (sameTrack && m.SongId == 0 && media.SongId != 0) m.SongId = media.SongId;
            if (sameTrack && !m.HasTimeline && media.HasTimeline && media.CloudPid != 0)
            {
                // Never downgrade a live NetEase log timeline to a weaker window estimate for
                // the same song. Keep cloud identity so controls and the playhead stay stable.
                long nowTicks = DateTime.UtcNow.Ticks;
                m.CloudPid = media.CloudPid;
                m.PlayerWindow = media.PlayerWindow;
                m.WindowCaption = media.WindowCaption;
                m.Duration = media.Duration > 0 ? media.Duration : m.Duration;
                m.Position = MediaFeed.ProjectPosition(media.Position, m.Duration, media.SampleTicks, nowTicks, m.Playing, media.Rate);
                m.Rate = media.Rate; m.TimelineTicks = media.TimelineTicks; m.HasTimeline = true;
                m.SampleTicks = nowTicks;
                if (m.Actions == MusicAction.None) m.Actions = media.Actions;
            }
            if (m.SampleTicks > 0 && m.SampleTicks <= ignoreSamplesThrough) return;
            if (trackChanged || (seeking && (calibrating ? !m.IsEstimate : !m.CanSeek))) CancelSeek();
            if (trackChanged) { previewSecond=-1;hoverId=""; BeginTrack(HasMedia && !string.IsNullOrEmpty(m.Title)); ResetPlayerVolume(); pauseSince = DateTime.MinValue; nextLayoutCheck = DateTime.MinValue; }
            bool wasPlaying = Playing;
            bool refresh = trackChanged || !playShownReady || m.Playing != wasPlaying ||
                           m.Actions != media.Actions || m.CanSeek != media.CanSeek || m.Duration != media.Duration || (m.Art != null && media.Art == null);
            if (!trackChanged && playCommandAt != DateTime.MinValue && m.Playing != playShown &&
                (DateTime.Now - playCommandAt).TotalMilliseconds < 480) return;
            playCommandAt = DateTime.MinValue;
            playShown = m.Playing;
            playShownReady = true;
            // Keep the last cover/duration when a poll returns the same song without artwork
            // or before the duration/cover lookup has filled them in. This stops the card from
            // flashing a note placeholder or a zero-length bar between polls.
            if (!trackChanged)
            {
                if (m.Art == null) m.Art = media.Art;
                if (m.Duration <= 0) m.Duration = media.Duration;
            }
            media = m;
            bool jumped = SyncClock(m, playShown);
            if (trackChanged || lyrics == null) UpdateLyrics();
            if (refresh || jumped) Redraw();
        }

        public IslandForm():this(false){}
        // Isolated rendering checks must not install hooks or start a media poller.
        internal IslandForm(bool renderOnly)
        {
            if(renderOnly)return;
            Instance = this;
            Text=ZOrder.IslandCaption;
            AllowDrop=true;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            ZOrder.Assign(this, ZOrder.LayerIsland);
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Feed.Changed += OnFeedChanged;
            LyricsService.Changed += OnLyricsChanged;
            AdoptMedia(Feed.Media);
            userPinned = IslandCfg.UserPinned;
            if (userPinned) { expanded = true; openT = 1f; }
            try { capsState = (Win32.GetAsyncKeyState(VK_CAPITAL) & 1) != 0; } catch { }
            capsProc = CapsCallback;
            capsHook = Win32.SetWindowsHookEx(WH_KEYBOARD_LL, capsProc, Win32.GetModuleHandle(null), 0);
            timer = new Timer { Interval = 33 };
            timer.Tick += delegate { Step(); };
            timer.Start();
        }

        public static void Start()
        {
            if (!IslandCfg.Enabled) return;
            if (!IslandApp.IsIslandProcess && IslandApp.AnyRunning) { SuppressBuiltIn = true; return; }
            if (Instance != null && !Instance.IsDisposed) return;
            var f = new IslandForm();
            f.Show();
            f.ForceTopMost();
            f.Reposition();
            f.Redraw();
        }

        public static void SyncAppearance()
        {
            if(!IslandCfg.Enabled)return;
            if(IslandApp.Standalone && IslandApp.Available && !IslandApp.IsIslandProcess){
                IslandApp.Reload();
                return;
            }
            if(Instance!=null && !Instance.IsDisposed)Instance.ReloadSettings();
        }

        public static void ApplySettings()
        {
            // When the separate island app is installed and selected, it owns the window.
            // Settings and the dock tile talk to that process instead of opening a second island.
            if (IslandApp.Standalone && IslandApp.Available)
            {
                IslandApp.ApplySettings();
                return;
            }
            if (!IslandApp.IsIslandProcess && IslandApp.AnyRunning)
            {
                SuppressBuiltIn = true;
                if (Instance != null && !Instance.IsDisposed) Instance.Hide();
                return;
            }
            if (Instance == null || Instance.IsDisposed)
            {
                if (IslandCfg.Enabled) Start();
                return;
            }
            if (!IslandCfg.Enabled) { Instance.Hide(); return; }
            SuppressBuiltIn = false;
            if (!Instance.Visible && !Instance.GamePaused && !Instance.FullscreenHidden && !Fullscreen.Active) Instance.Show();
            Instance.ForceTopMost();
            Instance.ReloadSettings();
        }

        // Called by VineIsland.exe when shared settings change. The standalone process
        // owns its own window, so it must re-read the switches and reposition itself.
        public void ReloadSettings()
        {
            SetCfg.ForgetMemo();
            Appearance.Load();
            if(IslandApp.IsIslandProcess) Theme.Refresh();
            if (!IslandCfg.Enabled) { Close(); return; }
            userPinned = IslandCfg.UserPinned;
            if (userPinned) { expanded = true; openT = 1f; }
            else if (!mouseInside) { expanded = false; openT = 0f; }
            Reposition();
            Redraw();
            ForceTopMost();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80 | 0x08000000 | 0x8; // layered, tool window, no activate, topmost
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ZOrder.TagIsland(Handle,true);
            Reposition();
            Redraw();
            ForceTopMost();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if(IsHandleCreated)ZOrder.TagIsland(Handle,false);
            base.OnHandleDestroyed(e);
        }
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) ForceTopMost();
        }

        // Game mode takes the island off the desk completely. The 33 ms tick still woke the UI thread thirty
        // times a second just to return, and its low-level hook woke the same thread on every keystroke; the
        // Caps notice also has no business landing on top of a game. All three stop here and come back together
        // with the rest of the shell.
        internal volatile bool GamePaused;
        internal volatile bool FullscreenHidden;
        internal void SetFullscreenHidden(bool hidden)
        {
            bool wasHidden = FullscreenHidden;
            FullscreenHidden = hidden;
            if (hidden)
            {
                // An immersive window covers the island: stop the frame timer instead of letting it
                // tick behind the fullscreen app. The relay calls back with hidden=false when the
                // fullscreen window goes away; that restarts the timer.
                if (timer != null && timer.Enabled) timer.Stop();
                if (Visible) Hide();
            }
            else if (wasHidden && !GamePaused && timer != null && !timer.Enabled)
            {
                timer.Interval = 15;
                timer.Start();
            }
        }
        internal void SuspendForGame()
        {
            if(GamePaused)return;
            GamePaused=true;
            StopWatch(ref downloadWatch);StopWatch(ref shotWatch);
            BeginTrack(false);
            timer.Stop();
            CancelSeek();
            ResetPlayerVolume();
            mouseInside=false;
            pinned=false;hoverId="";
            if(Capture)Capture=false;
            if (Visible) Hide();
            if (capsHook == IntPtr.Zero) return;
            try { Win32.UnhookWindowsHookEx(capsHook); } catch { }
            capsHook = IntPtr.Zero;
        }

        internal void ResumeForGame()
        {
            if (IsDisposed || !IsHandleCreated) return;
            GamePaused=false;
            nextDeskSync=DateTime.MinValue;
            expanded=userPinned;openT=userPinned?1f:0f;motionStamp=0;
            capsNoticeUntil=DateTime.MinValue;
            pendingNotices.Clear();
            capsState=(Win32.GetAsyncKeyState(VK_CAPITAL)&1)!=0;
            lastStatusTick=lastDeviceTick=lastMediaTick=null;
            timer.Interval=15;
            if (!FullscreenHidden && !timer.Enabled) timer.Start();
            if (capsHook != IntPtr.Zero) return;
            try
            {
                if (capsProc == null) capsProc = CapsCallback;
                capsHook = Win32.SetWindowsHookEx(WH_KEYBOARD_LL, capsProc, Win32.GetModuleHandle(null), 0);
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Redraw();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // The layered surface is the only thing the window presents.
        }

        protected override void Dispose(bool disposing)
        {
            ZOrder.Forget(this);
            Feed.Changed -= OnFeedChanged;
            LyricsService.Changed -= OnLyricsChanged;
            if (disposing)
            {
                StopWatch(ref downloadWatch);StopWatch(ref shotWatch);
                if (capsHook != IntPtr.Zero) { try { Win32.UnhookWindowsHookEx(capsHook); } catch { } capsHook = IntPtr.Zero; }
                if (timer != null) timer.Dispose();
                if (surface != null) surface.Dispose();
                if (facePath!=null) { facePath.Dispose();facePath=null; }
                smallCover.Clear();largeCover.Clear();
                foreach (Bitmap b in artCache.Values) { try { b.Dispose(); } catch { } }
                artCache.Clear();
            }
            base.Dispose(disposing);
            if (Instance == this) Instance = null;
        }

        void Reposition()
        {
            try
            {
                Screen screen = TopBar.BarScreen();
                dpi = Math.Max(1f, Dpi.Of(screen));
                S = dpi * IslandCfg.Scale;
                // The notch outline flares sideways at the screen edge (17.6pt wings). With only the
                // shadow margin the wings fell outside the surface and the top corners looked cut.
                string dock = IslandCfg.Dock;
                bool sideDock = dock == "left" || dock == "right";
                // Work out the widest/tallest layout the window must be able to hold. Side docks
                // need 419x356 because the music view is a 188x356 vertical card while tool pages
                // and the focus desk keep the horizontal 419x148 panel.
                float targetW = PanelW;
                float targetH = sideDock ? Math.Max(SideH, PanelH) : PanelH;
                bool notchShape = IslandCfg.Shape == "notch";
                float wPad = notchShape ? Math.Max(ShadowPad, 19f) : ShadowPad;
                int cw = (int)Math.Ceiling((targetW + wPad * 2f) * S);
                int ch = (int)Math.Ceiling((targetH + PillGap + ShadowPad * 2f) * S);
                // PerMonitorV2: Screen.Bounds and Form.Bounds are both physical pixels, exactly
                // like TopBar. Dividing by dpi here pushed the island 1.5x too far left/up.
                int hostLeft = screen.Bounds.Left;
                int hostRight = screen.Bounds.Right;
                int hostTop = screen.Bounds.Top;
                int hostBottom = screen.Bounds.Bottom;
                int hostWidth = hostRight - hostLeft;
                int hostHeight = hostBottom - hostTop;
                compactRoom = 300f;
                bool fitTop=IslandCfg.Dock=="top" && IslandCfg.TopBarFit;
                barHeight=fitTop?TopBar.BarHeight:0;
                compactScale=fitTop?Math.Min(S,barHeight/CollapsedH):S;
                int pad = (int)Math.Round(ShadowPad * S);
                int priorUnder=underBar;
                underBar=0;
                int offset = (int)Math.Round(IslandCfg.OffsetPct / 100f * 90f * S);
                bool notch = notchShape;
                int left = hostLeft + (hostWidth - cw) / 2;
                int top = dock == "top" && notch ? hostTop : hostTop - pad;
                if (dock == "bottom")
                {
                    // Sit flush on the dock pill's top edge when both share this monitor; otherwise
                    // keep the original screen-bottom anchor. 1.0.4 sets DockGap to 0 so the
                    // expanded bottom edge touches the dock container with no visible gap.
                    int bottomEdge = hostBottom;
                    int dockTop;
                    if (DockAnchor.TryGet(screen.Bounds, out dockTop))
                        bottomEdge = DockAnchor.BottomEdge(screen.Bounds, true, dockTop, S, DockGap);
                    top = bottomEdge - ch + pad - offset;
                }
                else if (sideDock)
                {
                    left = dock == "left" ? hostLeft : hostRight - cw;
                    top = hostTop + (hostHeight - ch) / 2 + offset;
                }
                else
                {
                    if(fitTop){
                        // Keep the compact pill inside the bar. Offset slides along the bar.
                        left+=(int)Math.Round(IslandCfg.OffsetPct/100f*Math.Max(0,hostWidth-cw)/2f);
                        int lo,hi;
                        if(IslandLayout.Read(out lo,out hi)){
                            compactRoom=Math.Max(CollapsedW,Math.Min(300f,(hi-lo)/Math.Max(.1f,compactScale)-(notch?14:2)));
                            int narrow=(int)Math.Ceiling((MusicWidth+(notch?12:0))*compactScale);
                            var pos=IslandLayout.Place(hostWidth,cw,narrow,left-hostLeft,lo,hi,barHeight);
                            left=hostLeft+pos.X;
                            top+=pos.Y;
                            if(pos.Y==0 && (pos.X<lo || pos.X+cw>hi)){
                                underBar=barHeight;
                                ch+=underBar;
                            }
                        }
                    }else top+=offset;
                }
                if (dock == "top" || dock == "bottom")
                    left = Math.Max(hostLeft, Math.Min(left, hostRight - cw));
                int minTop = hostTop - (dock == "top" && notch ? 0 : pad);
                int maxTop = hostBottom - ch + (dock == "bottom" || sideDock ? pad : 0);
                top = Math.Max(minTop, Math.Min(top, maxTop));
                Rectangle nb = new Rectangle(left, top, cw, ch);
                bool moved=Bounds!=nb || priorUnder!=underBar;
                if(Bounds!=nb)Bounds=nb;
                if (surface == null || surface.Width != cw || surface.Height != ch)
                {
                    if (surface != null) surface.Dispose();
                    surface = new Surface(cw, ch);
                    Program.Log("ISLAND bounds=" + nb.Left + "," + nb.Top + "," + nb.Right + "," + nb.Bottom +
                                " screen=" + screen.Bounds.Left + "," + screen.Bounds.Top + "," + screen.Bounds.Right + "," + screen.Bounds.Bottom +
                                " dpi=" + dpi.ToString("0.00") + " S=" + S.ToString("0.00") + " surface=" + surface.Width + "x" + surface.Height);
                }
                if(moved && Visible)Redraw();
            }
            catch { }
        }

        void ApplyRegion(RectangleF r, float radius)
        {
            // Intentionally empty. The surface is already exactly the pill (ShadowPad/PillGap = 0),
            // and UpdateLayeredWindow supplies per-pixel alpha. Calling SetWindowRgn while the open
            // animation changes the rect every frame caused the island to flicker on some GPUs.
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

        void OnFeedChanged()
        {
            if(GamePaused)return;
            try
            {
                if (!IsHandleCreated || IsDisposed) return;
                BeginInvoke((Action)delegate
                {
                    AdoptMedia(Feed.Media);
                });
            }
            catch { }
        }

        void OnLyricsChanged()
        {
            if(GamePaused)return;
            try
            {
                if (!IsHandleCreated || IsDisposed) return;
                BeginInvoke((Action)delegate
                {
                    if(GamePaused || IsDisposed || !HasMedia) return;
                    var old=lyrics;
                    UpdateLyrics();
                    if(old!=lyrics || lyricsUnavailable) Redraw();
                });
            }
            catch { }
        }

        string clearedLyricKey;
        internal void ClearLyricDisplay()
        {
            if (InvokeRequired) { BeginInvoke((Action)ClearLyricDisplay); return; }
            LyricsService.ClearCache();
            clearedLyricKey = lyricKey;
            lyrics = null;
            lyricRow = -1;
            wordAnimating = lyricMoving = false;
            lyricsUnavailable = false;
            if (!GamePaused && Visible) Redraw();
        }

        void UpdateLyrics()
        {
            string key = media == null ? "" : LyricsService.Key(media.Title, media.Artist, media.SongId);
            if (key == clearedLyricKey) return;
            clearedLyricKey = null;
            if (key != lyricKey)
            {
                lyricRow=-1;
                wordAnimating=lyricMoving=false;
            }
            lyricKey = key;
            lyrics = key.Length == 0 ? null : LyricsService.Get(key);
            lyricsUnavailable=lyrics!=null ? lyrics.Count==0 : LyricsService.IsFailed(key);
            if (lyrics == null && key.Length > 0)
                LyricsService.Request(media.Title, media.Artist, media.SongId);
        }

        bool HasMedia { get { return media != null && !string.IsNullOrEmpty(media.Title); } }

        bool RawPlaying(MediaInfo m) { return m != null && (playShownReady ? playShown : MediaFeed.DisplayPlayingFor(m)); }
        bool Playing { get { return frameSnapshot != null && frameDepth > 0 ? frameSnapshot.Playing : RawPlaying(media); } }

        double RawPosition(MediaInfo m)
        {
            if (m == null) return 0;
            // Local playhead: NetEase Cloud Music only refreshes the SMTC timeline every ~2 s, so
            // showing media.Position directly made the clock tick 2 s at a time. Run our own
            // clock and re-sync it only when the track, the play state or the drift changes.
            double p = PredictedClock();
            if ((seeking || seekPreviewUntil > DateTime.Now) && m.Duration > 0) p = seekFrac * m.Duration;
            if (p < 0) p = 0;
            if (m.Duration > 0 && p > m.Duration) p = m.Duration;
            return p;
        }

        double Position
        {
            get
            {
                if (frameSnapshot != null && frameDepth > 0) return frameSnapshot.Position;
                return RawPosition(media);
            }
        }

        void BeginFrame()
        {
            if (frameDepth++ > 0) return;
            frameMedia = media;
            frameSnapshot = MediaSnapshot.Capture(frameMedia, RawPosition(frameMedia), frameMedia == null ? 0 : frameMedia.Duration,
                RawPlaying(frameMedia), clockRate);
        }

        void EndFrame()
        {
            if (frameDepth <= 0) return;
            if (--frameDepth == 0) { frameSnapshot = null; frameMedia = null; }
        }

        bool SyncClock(MediaInfo m, bool playingNow)
        {
            string key = m.TrackId;
            DateTime now = DateTime.Now;
            double predicted = PredictedClock();
            bool changed = key != clockTrackKey;
            bool stateChanged = playingNow != clockPlaying || clockRate != m.Rate;
            double live = m.Position;
            if (playingNow && m.SampleTicks > 0)
                live += Math.Max(0, Math.Min(1, (DateTime.UtcNow.Ticks - m.SampleTicks) / (double)TimeSpan.TicksPerSecond)) * m.Rate;
            double drift = live - predicted;
            bool fresh = m.TimelineTicks > 0 && m.TimelineTicks != lastTimelineStamp;
            if (!changed && localSeekKey == key)
            {
                if ((now - localSeekAt).TotalSeconds < 1.2 && Math.Abs(drift) > 1.0)
                {
                    clockPos = predicted;
                    clockStamp = System.Diagnostics.Stopwatch.GetTimestamp();
                    clockPlaying = playingNow;
                    return false;
                }
                localSeekKey = "";
                fresh = true;
            }
            // Repeated timestamps describe the same sample. Keep extrapolating while it plays.
            bool correct = fresh || !playingNow || !m.HasTimeline
                ? Math.Abs(drift) > (playingNow ? .085 : .025)
                : m.TimelineTicks == 0 && (drift > .2 || drift < -2.5);
            if (!changed && !stateChanged && !correct) return false;
            clockPos = live;
            clockStamp = System.Diagnostics.Stopwatch.GetTimestamp();
            clockTrackKey = key;
            clockPlaying = playingNow;
            clockRate = m.Rate;
            lastTimelineStamp = m.TimelineTicks;
            if (changed) {skipFailedUntil=DateTime.MinValue;localSeekKey="";}
            if (changed || Math.Abs(drift) > .75) lyricRow = -1;
            return changed || stateChanged || Math.Abs(drift) > .5;
        }

        // Low-level hook: Caps Lock's own toggle state is not exposed reliably to a background
        // process, so flip our copy on the key-down edge and show the toast for 1.6 s.
        IntPtr CapsCallback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                int msg = wParam.ToInt32();
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    if (System.Runtime.InteropServices.Marshal.ReadInt32(lParam) == VK_CAPITAL && !capsKeyDown)
                    {
                        capsKeyDown = true;
                        capsState=!capsState;
                        if(expanded || openT>.001f || volumeOpen || seeking || volumeDrag ||
                            (DateTime.Now<capsNoticeUntil && noticeIcon=="!")){
                            NotifyState("A","大写锁定",capsState?"已开启":"已关闭");
                            return Win32.CallNextHookEx(capsHook,code,wParam,lParam);
                        }
                        noticeTitle=null;noticeIcon=null;
                        capsNoticeUntil = DateTime.Now.AddMilliseconds(1600);
                        capsShown = true;
                        Redraw();
                    }
                }
                else if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
                {
                    if (System.Runtime.InteropServices.Marshal.ReadInt32(lParam) == VK_CAPITAL) capsKeyDown = false;
                }
            }
            return Win32.CallNextHookEx(capsHook, code, wParam, lParam);
        }

        long motionStamp;
        float motionTarget=-1;
        bool AdvancePanel(float target){
            if(Math.Abs(target-openT)<.001f){motionStamp=0;return false;}
            long now=System.Diagnostics.Stopwatch.GetTimestamp();
            double dt=motionStamp==0 || target!=motionTarget?16.0:
                Math.Max(0,(now-motionStamp)*1000.0/System.Diagnostics.Stopwatch.Frequency);
            motionStamp=now;motionTarget=target;
            float delta=(float)(dt/(target>openT?160.0:180.0));
            openT=Motion.Reduced?target:target>openT?Math.Min(target,openT+delta):Math.Max(target,openT-delta);
            if(Math.Abs(target-openT)<.001f){openT=target;motionStamp=0;}
            Redraw();
            return true;
        }

        // Status, reminders, media and motion can all change on the same tick.
        // Submit their final state once, keeping direct mouse feedback synchronous.
        void Step()
        {
            if(batchingPaint)return;
            try {
                batchingPaint=true;
                try { UpdatePanel(); }
                finally { batchingPaint=false; }
                if(paintRequested && Visible && !IsDisposed && !GamePaused)Redraw();
            }catch(Exception ex){Program.Log(ex);}
            finally{paintRequested=false;}
        }

        void UpdatePanel()
        {
                frame++;
                if (!IsHandleCreated || IsDisposed) return;
                if (SuppressBuiltIn)
                {
                    if (Visible) Hide();
                    return;
                }
                if (!IslandCfg.Enabled)
                {
                    if (Visible) Hide();
                    return;
                }
                if (GamePaused || GameMode.On)
                {
                    if (Visible) Hide();
                    return;
                }
                DeskTick();
                ToolsTick(DateTime.UtcNow);
                ObserveStatus();
                bool capsVisible = DateTime.Now < capsNoticeUntil;
                bool noticeMoving=capsVisible && !Motion.Reduced && ((DateTime.UtcNow-noticeStart).TotalMilliseconds<340 ||
                    (DateTime.UtcNow-levelStart).TotalMilliseconds<190);
                if(noticeMoving)Redraw();
                if (capsVisible != capsShown)
                {
                    capsShown = capsVisible;
                    Redraw();
                }
                // Only hide the surface. Native fullscreen never starts or stops game mode.
                if (FullscreenHidden || Fullscreen.Active) { if (Visible) Hide(); return; }
                if (!Visible && IslandCfg.Enabled) Show();
                PollPlayerVolume();
                if (volumeDrag && !LeftHeld())
                {
                    volumeDrag = false;
                    try { Capture = false; } catch { }
                }
                else if (volumeDrag && frame % 3 == 0)
                {
                    // A no-activate layered window does not always deliver WM_MOUSEMOVE once the
                    // pointer leaves the small popup; follow the physical cursor so the drag works
                    // across the whole island and beyond.
                    SetVolumeAt(PointToClient(Control.MousePosition));
                }
                if (!mouseInside && volumeOpen && !volumeDrag && !seeking)
                {
                    volumeOpen = false;
                    volumeDrag = false;
                }
                // A standalone island owns its clock. Sample state more often than artwork or process lists.
                int pollGap = media == null ? 1450 : media.CloudPid != 0 ? 105 : playCommandAt != DateTime.MinValue ? 125 :
                    (media.PlayerWindow != IntPtr.Zero ? 230 : 350);
                DateTime pollNow = DateTime.UtcNow;
                if (!polling && (pollNow - lastPollAt).TotalMilliseconds >= pollGap)
                {
                    lastPollAt = pollNow;
                    MediaInfo prior = media;
                    bool full = prior == null || pollNow >= nextFullPoll;
                    if (full) nextFullPoll = pollNow.AddMilliseconds(1200);
                    polling = true;
                    Task.Run(delegate
                    {
                        MediaInfo m = null;
                        try { m = full ? MediaFeed.Poll() : MediaFeed.PollPlayback(prior); } catch { }
                        try
                        {
                            if (IsHandleCreated && !IsDisposed)
                                BeginInvoke((Action)delegate
                                {
                                    polling = false;
                                    if (GamePaused || IsDisposed) return;
                                    if (m == null)
                                    {
                                        if (media != null && ++emptyReads >= 2)
                                        {
                                            CancelSeek(); ResetPlayerVolume(); BeginTrack(false); media = null; lyrics=null; lyricKey="";
                                            paintedCard=null; paintedOriginal=paintedThumb=null;
                                            clockTrackKey = ""; playShownReady = false; Redraw();
                                        }
                                    }
                                    else { emptyReads = 0; AdoptMedia(m); }
                                });
                            else polling = false;
                        }
                        catch { polling = false; }
                    });
                }
                if(DateTime.UtcNow>=nextLayoutCheck){
                    nextLayoutCheck=DateTime.UtcNow.AddMilliseconds(650);
                    if(!volumeDrag && !seeking)Reposition();
                }
                Point cursorClient = PointToClient(Cursor.Position);
                // A layered no-activate window can miss WM_MOUSEENTER/MOUSEMOVE on some
                // compositor states, which used to leave the pill waiting for a click even
                // when the pointer was already on it. Poll the painted pill as a fallback so
                // opening starts on the next 33 ms tick instead of an arbitrary later event.
                if (!mouseInside && !hoverLock && CursorOnPill(cursorClient))
                {
                    mouseInside = true;
                    lastInside = DateTime.Now;
                }
                // When the panel shrinks under a stationary pointer no WM_MOUSELEAVE arrives, so
                // mouseInside would stay true and re-expand on the next tick. Re-check the real
                // cursor position each tick instead of trusting the last enter/leave event.
                if (mouseInside && !ClientRectangle.Contains(cursorClient))
                {
                    mouseInside = false;
                    lastInside = DateTime.Now;
                    hoverLock = false;
                }
                if(!expanded && mouseInside && !hoverLock){expanded=true;lastInside=DateTime.Now;}
                if(!expanded && userPinned)expanded=true;
                if (expanded && !seeking && !volumeDrag && !toolDialogOpen && !pinned && !userPinned && !mouseInside && (DateTime.Now - lastInside).TotalMilliseconds > HoverCloseDelayMs) expanded = false;
                if (seeking)
                {
                    // A layered window can lose capture before the pointer is released.
                    seekFrac = SeekFracAt(cursorClient);
                    if (!LeftHeld()) CommitSeek();
                }
                float target = expanded ? 1f : 0f;
                bool transitioning=AdvancePanel(target);
                bool playing=Playing;
                bool animatingLyrics=expanded && playing && lyricMoving && toolPage==0 && IslandCfg.PanelLyrics;
                bool changingSong=trackStart.HasValue && toolPage==0 && !DeskMode;
                bool animatingWords=wordAnimating && playing && toolPage==0 && !DeskMode;
                if(!transitioning && toolPage==0 && !DeskMode && (playing || expanded || changingSong)){
                    int now=Environment.TickCount;
                    if(seeking || animatingLyrics || changingSong || animatingWords || TimerDue(now,lastMediaTick,playing?(expanded?65:145):1000)){
                        lastMediaTick=now;
                        Redraw();
                    }
                }
                if ((DateTime.Now - lastReconcileAt).TotalMilliseconds >= 4000)
                {
                    lastReconcileAt = DateTime.Now;
                    MediaFeed.Reconcile();
                }

                bool closingSoon=expanded && !mouseInside && !userPinned && !pinned && !toolDialogOpen;
                bool activeDownload=toolPage==2 && downloads!=null && downloads.Rate>0 &&
                    !Motion.Reduced && (DateTime.UtcNow-downloads.Time).TotalMilliseconds<380;
                int wanted=PanelInterval(Math.Abs(target-openT)>.001f || noticeMoving || animatingLyrics || changingSong || seeking,
                    animatingWords || seeking || volumeDrag || volumeOpen || closingSoon || activeDownload,playing && toolPage==0,expanded);
                if (timer.Interval != wanted) timer.Interval = wanted;
        }

        bool CursorOnPill(Point clientPoint)
        {
            if (panelRect.Width <= 0 || panelRect.Height <= 0) return false;
            // A few pixels of tolerance make the thin collapsed pill forgiving to enter.
            var r = new RectangleF(panelRect.Left - 4f * S, panelRect.Top - 4f * S,
                panelRect.Width + 8f * S, panelRect.Height + 8f * S);
            return r.Contains(clientPoint);
        }


        // ---------------- interaction ----------------

        // Physical left button straight from the OS. The island is a no-activate layered window:
        // when a WM_LBUTTONUP is missed, Control.MouseButtons keeps reporting "held" and a drag
        // stays armed for ever, following a pointer that is no longer pressed.
        static bool LeftHeld()
        {
            return (Win32.GetAsyncKeyState(0x01) & 0x8000) != 0;
        }

        internal static double WheelTarget(double position,double length,int delta,bool fine)
        {
            return Math.Max(0,Math.Min(length,position+Math.Sign(delta)*(fine?1:5)));
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if(e.Delta==0)return;
            if(expanded && toolPage==0 && !DeskMode &&
                (HitAt(e.Location)=="volume" || (volumeOpen && VolumePanel().Contains(HitPoint(e.Location)))))
            {
                ChangePlayerVolume(volumeLevel + e.Delta / 120f * .04f);
                return;
            }
            if(volumeOpen)return;
            if(expanded && toolPage==0 && !DeskMode && !seeking && CanSeek && HitAt(e.Location)=="seek" && media.Duration>0) {
                double target=WheelTarget(Position,media.Duration,e.Delta,(ModifierKeys&Keys.Shift)!=0);
                previewSecond=-1;seekSerial++;dragCard=media;seeking=true;calibrating=false;
                seekFrac=(float)(target/media.Duration);
                CommitSeek();return;
            }
            if(toolPage==4 && expanded){AdjustCountdown(e.Delta>0?5:-5);return;}
            if(e.Delta>0 && focusEnd>DateTime.UtcNow.Ticks){
                expanded=false;
                NotifyState("◷","专注剩余",TimeSpan.FromTicks(focusEnd-DateTime.UtcNow.Ticks).ToString(@"hh\:mm\:ss"));
                capsNoticeUntil=DateTime.MinValue;
                ShowNextNotice();
            } else if(e.Delta<0){
                capsNoticeUntil=DateTime.MinValue;expanded=true;Redraw();
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            mouseInside = true;
            lastInside = DateTime.Now;
            if (volumeDrag)
            {
                // Only a held left button may move the island's volume rail. Control.MouseButtons
                // is fed by this window's message queue; a no-activate layered island can miss the
                // WM_LBUTTONUP, keeps reporting "held", and the rail then followed the bare pointer
                // every few frames — which sounded like the speakers turning themselves down.
                if (!LeftHeld())
                {
                    volumeDrag = false;
                    try { Capture = false; } catch { }
                }
                else
                {
                    SetVolumeAt(e.Location);
                    return;
                }
            }
            if(!expanded && !hoverLock){
                expanded=true;
                if(timer!=null)timer.Interval=15;
                AdvancePanel(1f);
            }
            if (seeking)
            {
                seekFrac = SeekFracAt(e.Location);
                return;
            }
            string id = HitAt(e.Location);
            int second=id=="seek" && CanSeek ? (int)(SeekFracAt(e.Location)*media.Duration) : -1;
            if(id!=hoverId || second!=previewSecond)
            {
                hoverId=id;
                previewSecond=second;
                Cursor=id.Length>0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            mouseInside = true;
            if(!expanded && !hoverLock){
                expanded=true;lastInside=DateTime.Now;
                if(timer!=null)timer.Interval=15;
                AdvancePanel(1f);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(e.Button==MouseButtons.Right){
                if(volumeOpen){volumeOpen=false;volumeDrag=false;Capture=false;Redraw();return;}
                if(seeking)CancelSeek();
                ShowTool(toolPage!=0?0:reminderDue?3:1);return;
            }
            if (e.Button != MouseButtons.Left) return;
            string id=HitAt(e.Location);
            if(volumeOpen && id!="volume" && id!="volmute" && id!="volslide")
            {
                volumeOpen=false;
                hoverId="";
                Redraw();
                return;
            }
            if(id=="volslide")
            {
                volumeDrag = true;
                try { Capture = true; } catch { }
                SetVolumeAt(e.Location);
                return;
            }
            if (id == "seek")
            {
                previewSecond=-1;
                ++seekSerial;
                calibrating = CalibrationActive;
                dragCard = media;
                seeking = true;
                seekPreviewUntil = seekFailedUntil = DateTime.MinValue;
                seekFrac = SeekFracAt(e.Location);
                lastInside = DateTime.Now;
                try { Capture = true; } catch { }
                if (timer != null) timer.Interval = 15;
                Redraw();
                return;
            }
            // Keep immediate activation on this no-activate window. A focused
            // player may take the matching mouse-up after a playback command.
            if(id.Length==0) return;
            lastInside=DateTime.Now;
            Action action=null;
            for(int i=hits.Count-1;i>=0;i--)
                if(hits[i].Id==id) { action=hits[i].Action; break; }
            if(action==null) return;
            try { action(); }
            catch(Exception ex) { Program.Log(ex); }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (volumeDrag)
            {
                if (e.Button==MouseButtons.Left) SetVolumeAt(e.Location);
                volumeDrag = false;
                try { Capture = false; } catch { }
                return;
            }
            if (seeking && e.Button == MouseButtons.Left)
            {
                seekFrac = SeekFracAt(e.Location);
                CommitSeek();
                return;
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            // A refused capture must not end a drag that is genuinely still holding the button:
            // the island drives its drags from the pointer poll, so it keeps working without
            // capture. Only a real release ends them here.
            if (LeftHeld()) return;
            // Losing capture is a normal end of a drag on a layered window. Commit instead
            // of leaving "seeking" latched, which made the whole island look frozen.
            if (seeking) { seekFrac = SeekFracAt(PointToClient(Control.MousePosition)); CommitSeek(); }
            if (volumeDrag) volumeDrag = false;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if(expanded && !userPinned && timer!=null && timer.Enabled && timer.Interval>33)timer.Interval=33;
            mouseInside = false;
            lastInside = DateTime.Now;
            hoverLock = false;
            if (!seeking && !volumeDrag) { pinned = false; volumeOpen = false; }
            if (!seeking) { hoverId = ""; previewSecond=-1; Cursor = Cursors.Default; Invalidate(); }
        }

        RectangleF VolumePanel() { return Rect(342f,6f,50f,102f); }

        RectangleF VolumeTrack()
        {
            return Rect(355f, 28f, 24f, 56f);
        }

        void SetVolumeAt(Point p)
        {
            p = HitPoint(p);
            // Match the drawn rail exactly: 32..80 in panel units. The old 30..75 rectangle left
            // the bottom of the knob outside the drag target.
            float top = panelRect.Top + 32f * S;
            float bottom = panelRect.Top + 80f * S;
            float frac = bottom <= top ? 0.5f : (p.Y - top) / (bottom - top);
            ChangePlayerVolume(1f-frac);
        }

        bool CanSeek
        {
            get { return HasMedia && media.CanSeek && media.Duration > 0 && media.Session != null && !IsDouyin(media.Source); }
        }

        bool CanCalibrate { get { return HasMedia && media.IsEstimate && media.Duration > 0; } }
        bool CalibrationActive { get { return CanCalibrate && (calibrating || DateTime.Now < calibrateUntil); } }

        void CancelSeek()
        {
            ++seekSerial;
            bool release = seeking;
            calibrating = false;
            calibrateUntil = calibratedUntil = DateTime.MinValue;
            seeking = false;
            dragCard = null;
            localSeekKey = "";
            seekPreviewUntil = seekFailedUntil = DateTime.MinValue;
            if (release && Capture) Capture = false;
        }

        void CommitSeek()
        {
            if (!seeking) return;
            MediaInfo card = dragCard;
            if (!(calibrating ? CanCalibrate : CanSeek) || card == null || card.TrackId != media.TrackId) { CancelSeek(); return; }
            int serial = seekSerial;
            seeking = false;
            dragCard = null;
            lastInside = DateTime.Now;
            mediaUntil = DateTime.UtcNow.AddSeconds(12);
            if (!mouseInside) { pinned = volumeOpen = false; hoverId = ""; Cursor = Cursors.Default; }
            if (Capture) Capture = false;
            if (calibrating)
            {
                calibrating = false;
                calibrateUntil = DateTime.MinValue;
                double seconds = media.Duration * seekFrac;
                if (MediaFeed.Calibrate(media, seconds))
                {
                    ignoreSamplesThrough = DateTime.UtcNow.Ticks;
                    clockPos = seconds;
                    clockStamp = System.Diagnostics.Stopwatch.GetTimestamp();
                    clockPlaying = Playing;
                    lyricRow = -1;
                    calibratedUntil = DateTime.Now.AddSeconds(1.5);
                }
                Redraw();
                return;
            }
            seekPreviewUntil = DateTime.Now.AddSeconds(2.5);
            string seekPlayer = card.PlayerInstance;
            double prePos = clockPos; long preStamp = clockStamp; bool prePlaying = clockPlaying; string preKey = clockTrackKey;
            MediaFeed.Seek(card, seekFrac * card.Duration, delegate(double? position)
            {
                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke((Action)delegate
                    {
                        // Same serial + track + player instance: a restarted/replaced player
                        // with the same track id must not overwrite the live clock.
                        if (IsDisposed || serial != seekSerial || !HasMedia || card.TrackId != media.TrackId || media.PlayerInstance != seekPlayer) return;
                        seekPreviewUntil = DateTime.MinValue;
                        if (position.HasValue)
                        {
                            ignoreSamplesThrough = DateTime.UtcNow.Ticks;
                            clockPos = position.Value;
                            lyricRow=-1;lyricMoving=wordAnimating=false;
                            clockStamp=System.Diagnostics.Stopwatch.GetTimestamp(); localSeekAt = DateTime.Now;
                            clockTrackKey = localSeekKey = card.TrackId;
                            clockPlaying = Playing;
                        }
                        else
                        {
                            // No authoritative position came back: put the preview clock back
                            // where it was instead of leaving a fake progress bar.
                            clockPos = prePos; clockStamp = preStamp; clockPlaying = prePlaying; clockTrackKey = preKey;
                            seekFailedUntil = DateTime.Now.AddSeconds(2);
                        }
                        lastPollAt = DateTime.MinValue;
                        Redraw();
                    });
                }
                catch (InvalidOperationException) { }
            });
            Redraw();
        }

        Point HitPoint(Point p)
        {
            // MouseEventArgs and the layered surface are normally both physical pixels. A few
            // remote-desktop/DPI combinations still hand WinForms logical coordinates while the
            // DIB stays physical; scale only when the two sizes actually differ.
            if (surface != null && ClientSize.Width > 0 && ClientSize.Height > 0 &&
                (surface.Width != ClientSize.Width || surface.Height != ClientSize.Height))
            {
                return new Point(
                    (int)Math.Round(p.X * (double)surface.Width / ClientSize.Width),
                    (int)Math.Round(p.Y * (double)surface.Height / ClientSize.Height));
            }
            return p;
        }

        RectangleF SeekTrack()
        {
            if (SidePanelMode) return Rect(20f, 296f, SideW - 40f, 3.5f);
            return PanelHasLyrics ? Rect(44f, 80.25f, 176f, 3.5f)
                : Rect(96f, 90.85f, volumeOpen ? 186f : 221f, 3.5f);
        }

        float SeekFracAt(Point p)
        {
            p = HitPoint(p);
            RectangleF bar = SeekTrack();
            return Math.Max(0f, Math.Min(1f, (p.X - bar.Left) / Math.Max(1, bar.Width)));
        }

        string HitAt(Point p)
        {
            p = HitPoint(p);
            if(expanded && openT<.87f) return "";
            if(!expanded && openT>.01f) return "";
            if(volumeOpen && VolumePanel().Contains(p))
            {
                if(!volumeReady) return "";
                if(VolumeTrack().Contains(p)) return "volslide";
                foreach(var h in hits) if(h.Id=="volmute" && h.Rect.Contains(p)) return "volmute";
                return "";
            }
            if(volumeOpen) return Rect(352,108,30,26).Contains(p) ? "volume" : "";
            if (expanded && openT > .95f && toolPage == 0 && !DeskMode && (CanSeek || CalibrationActive))
            {
                RectangleF target = SeekTrack();
                target.Inflate(6 * S, 7 * S);
                if (CalibrationActive) target.Height -= 3 * S;
                if (target.Contains(p)) return "seek";
            }
            for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Rect.Contains(p)) return hits[i].Id;
            return "";
        }

        static bool IsDouyin(string source)
        {
            if (string.IsNullOrEmpty(source)) return false;
            return source.Equals("抖音", StringComparison.OrdinalIgnoreCase) ||
                   source.IndexOf("douyin", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ---------------- painting ----------------

        void Redraw()
        {
            if (GamePaused || !IsHandleCreated) return;
            if (batchingPaint){paintRequested=true;return;}
            if (surface == null) Reposition();
            if (surface == null) return;
            hits.Clear();
            using (Graphics g = surface.Begin())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                PaintIsland(g);
            }
            try
            {
                RECT wr;
                if (GetWindowRect(Handle, out wr))
                    surface.Present(Handle, wr.Left, wr.Top);
                else
                    surface.PresentHere(Handle);
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        void PaintIsland(Graphics g)
        {
            lyricMoving = wordAnimating = false;
            trackPhase=TrackProgress(Environment.TickCount);
            float full=S;
            fullScale=full;
            BeginFrame();
            try{
                if(compactScale>0 && DateTime.Now>=capsNoticeUntil)S=Lerp(compactScale,full,Smooth(openT));
                PaintFace(g);
            }finally{EndFrame();S=full;}
        }
        void PaintFace(Graphics g)
        {
            float open = Smooth(openT);
            bool capsNotice = DateTime.Now < capsNoticeUntil;
            string dock = IslandCfg.Dock;
            bool sideDock = dock == "left" || dock == "right";
            bool sideLayout = SidePanelMode;
            float collapsedW = sideDock ? CollapsedH : MusicWidth;
            float collapsedH = sideDock ? CollapsedW : CollapsedH;
            float targetW = sideLayout ? SideW : PanelW;
            float targetH = sideLayout ? SideH : PanelH;
            float w = capsNotice ? 300f : Lerp(collapsedW, targetW, open);
            float h = capsNotice ? 64f : Lerp(collapsedH, targetH, open);
            bool notch = IslandCfg.Shape == "notch";
            float gap = notch ? 0f : PillGap * S;
            float x = (surface.Width - w * S) / 2f;
            float y = notch && dock == "top" ? 0f : ShadowPad * S + gap;
            if (dock == "right") { x = surface.Width - w * S - gap; y = (surface.Height - h * S) / 2f; }
            else if (dock == "left") { x = gap; y = (surface.Height - h * S) / 2f; }
            else if (dock == "bottom") { x = (surface.Width - w * S) / 2f; y = surface.Height - h * S - ShadowPad * S - gap; }
            if(!capsNotice && !notch && dock=="top" && IslandCfg.TopBarFit)
                y=Math.Max(y,(barHeight-h*S)*.5f);
            if(underBar>0 && (capsNotice || open>0)) y+=underBar*(capsNotice?1f:Math.Min(1f,open*3));
            panelRect = new RectangleF(x, y, w * S, h * S);

            string themeId=VineWidgetTheme.CurrentWidgetTheme();
            Palette pal=PaletteFor(themeId);
            float radius = capsNotice
                ? Math.Min(18f * S, panelRect.Height / 2f)
                : (notch
                    ? Lerp(12.5f, 33f, open) * S
                    : Math.Min(Lerp(CollapsedH * 0.5f, 26f, open) * S, Math.Min(panelRect.Width, panelRect.Height) / 2f));

            bool transparent=themeId=="invisible";
            if(transparent && openT<.01f && !capsNotice){
                pal.Alpha=1;
                bool bright=dock=="bottom"?SceneEditor.BrightBottom:sideDock?SceneEditor.BrightMiddle:SceneEditor.BrightTop;
                var tone=WallpaperTone.Current;
                if(tone!=null && IsHandleCreated){
                    var screenRect=panelRect;screenRect.Offset(Left,Top);
                    int local=tone.Tone(tone.Monitor(Screen.FromControl(this).Bounds),screenRect);
                    if(local!=0)bright=local>0;
                }
                pal.Ink=bright?Color.FromArgb(17,30,45):Color.White;
                pal.Muted=pal.Ink;pal.Dark=!bright;
            }
            if(!capsNotice && toolPage==0 && !DeskMode && HasMedia) pal.Accent=MusicAccent(pal);
            bool attachTop=notch && dock=="top" && underBar>0 && (capsNotice || open>0);
            GraphicsPath body=FaceOutline(panelRect,radius,attachTop);
            using (var brush = PaperBrush(panelRect, pal))
                g.FillPath(brush, body);
            if(!transparent)
                using (var pen = new Pen(pal.Outline, Math.Max(1f, 1f * S)))
                    g.DrawPath(pen, body);

            var state = g.Save();
            g.SetClip(body, CombineMode.Intersect);

            if (capsNotice)
            {
                DrawCapsNotice(g, pal);
                g.Restore(state);
                ApplyRegion(panelRect, radius);
                return;
            }

            if (openT < 0.72f)
            {
                int alpha = (int)Math.Round(255 * Math.Min(1f, (0.72f - openT) / 0.35f));
                if (alpha > 0) {if(DeskMode)DrawDeskCompact(g,pal,alpha);else DrawCollapsed(g, pal, alpha);}
            }
            if (openT > 0.28f)
            {
                int alpha = (int)Math.Round(255 * Math.Min(1f, (openT - 0.28f) / 0.45f));
                if (alpha > 0) {if(toolPage!=0)DrawTools(g,pal,alpha);else if(DeskMode)DrawDesk(g,pal,alpha);else if(sideLayout)DrawSideExpanded(g,pal,alpha);else DrawExpanded(g, pal, alpha);}
            }
            g.Restore(state);
            ApplyRegion(panelRect, radius);
        }

        // Brief toast shown in place of the collapsed pill when Caps Lock flips. The keycap
        // carries the state; no permanent label is added anywhere else in the island.
        void DrawCapsNotice(Graphics g, Palette pal)
        {
            float pad = 9f * S;
            float key = 46f * S;
            RectangleF keyRect = new RectangleF(panelRect.Left + pad, panelRect.Top + (panelRect.Height - key) / 2f, key, key);
            using (GraphicsPath p = Rounded(keyRect, 10f * S))
            using (SolidBrush fill = new SolidBrush(pal.Button))
            using (Pen edge = new Pen(pal.Outline, Math.Max(1f, 1f * S)))
            {
                g.FillPath(fill, p);
                g.DrawPath(edge, p);
            }
            DrawText(g, noticeTitle==null?"A":noticeIcon, keyRect.Left, keyRect.Top - 1f * S, keyRect.Width, keyRect.Height,
                20f, FontStyle.Bold, pal.Ink, StringAlignment.Center);

            float tx = keyRect.Right + 12f * S;
            DrawText(g, noticeTitle??"大写锁定", tx, panelRect.Top + 11f * S, 190f * S, 20f * S,
                IslandType.Title, FontStyle.Bold, pal.Ink, StringAlignment.Near);
            DrawText(g, noticeTitle==null?(capsState ? "已开启" : "已关闭"):noticeDetail, tx, panelRect.Top + 31f * S, 190f * S, 18f * S,
                IslandType.Meta, FontStyle.Regular, pal.Muted, StringAlignment.Near);

            if(noticeIcon=="♪"){
                float total=203*S,level=NoticeLevel(),bottom=panelRect.Bottom-9*S;
                using(var track=new Pen(A(pal.Muted,90),3*S))
                using(var accent=new Pen(pal.Accent,3*S)){
                    g.DrawLine(track,tx,bottom,tx+total,bottom);
                    if(level>0)g.DrawLine(accent,tx,bottom,tx+total*level,bottom);
                }
                return;
            }
            if(noticeIcon=="＋" || noticeIcon=="−"){
                float t=Motion.Reduced?1:Smooth((float)((DateTime.UtcNow-noticeStart).TotalMilliseconds/280));
                using(var pen=new Pen(noticeIcon=="＋"?pal.Accent:pal.Muted,2*S)){
                    for(int i=0;i<3;i++){
                        float radius=(5+i*5)*S;
                        g.DrawArc(pen,panelRect.Right-38*S-radius,panelRect.Top+32*S-radius,radius*2,radius*2,-50,Math.Max(1,100*Math.Min(1,Math.Max(0,t*3-i))));
                    }
                }
                return;
            }
            float dot = 5.5f * S;
            using (SolidBrush b = new SolidBrush(capsState ? pal.Ink : pal.Muted))
                g.FillEllipse(b, panelRect.Right - 22f * S - dot, panelRect.Top + panelRect.Height / 2f - dot / 2f, dot, dot);
        }

        static float Smooth(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return t * t * (3f - 2f * t);
        }

        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }


        static GraphicsPath Rounded(RectangleF r, float radius)
        {
            radius = Math.Max(0.5f, Math.Min(radius, Math.Min(r.Width, r.Height) / 2f));
            var p = new GraphicsPath();
            float d = radius * 2;
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        GraphicsPath facePath;
        RectangleF faceRect;
        string faceDock,faceShape; bool faceAttach;
        float faceScale,faceOpen,faceRadius;
        GraphicsPath FaceOutline(RectangleF r,float radius,bool attachTop=false)
        {
            string dock=IslandCfg.Dock,shape=IslandCfg.Shape;
            if(facePath!=null && faceRect==r && faceRadius==radius && faceScale==S &&
                faceOpen==openT && faceDock==dock && faceShape==shape && faceAttach==attachTop) return facePath;
            var next=ShapePath(r,radius,dock,shape,attachTop);
            if(facePath!=null) facePath.Dispose();
            faceRect=r;faceRadius=radius;faceScale=S;faceOpen=openT;faceDock=dock;faceShape=shape;faceAttach=attachTop;
            return facePath=next;
        }

        static PointF MapDockPoint(RectangleF r, float x, float y,string dock)
        {
            // Canonical space: x runs along the hugged screen edge, y grows inward.
            // DAOZAI's EdgeMap rotates/mirrors this one outline onto all four edges.
            if (dock == "right") return new PointF(r.Right - y, r.Top + x);
            if (dock == "left") return new PointF(r.Left + y, r.Top + x);
            if (dock == "bottom") return new PointF(r.Left + x, r.Bottom - y);
            return new PointF(r.Left + x, r.Top + y);
        }

        GraphicsPath ShapePath(RectangleF r, float radius,string dock,string shape,bool attachTop=false)
        {
            if (shape != "notch") return Rounded(r, radius);
            // 1.0.3: bottom-docked notch mirrors the top notch. MapDockPoint places canonical
            // y=0 at the panel bottom (the side facing the Dock), so the two wings flare
            // outward along the bottom edge, taper upward to the body width, and the top
            // keeps rounded corners. The DockAnchor gap keeps the anchor above the Dock pill.
            bool side = dock == "left" || dock == "right";
            float W = side ? r.Height : r.Width;   // along the screen edge
            float H = side ? r.Width : r.Height;   // inward from the edge
            float open = Smooth(openT);
            float flare = Math.Min(Lerp(5f, 17.6f, open) * S, W * 0.22f);
            float flareH = Math.Max(0.5f, Math.Min(Lerp(8f, 16f, open) * S, H * 0.45f));
            radius = Math.Max(0.5f, Math.Min(radius, Math.Min(W, H) * 0.5f));
            var rows = new List<float[]>();
            const int flareSteps = 14;
            float bottom = attachTop && dock == "top" ? r.Bottom : r.Height;
            if (attachTop && dock == "top")
            {
                // Top dock with underBar: keep the flared notch shoulders anchored at the screen
                // edge (y=0) and continue the body straight down to the panel bottom. This fills
                // the top-bar avoidance band with the same paper/outline instead of leaving a
                // transparent gap that made the notch look suspended.
                flareH = Math.Max(0.5f, Math.Min(flareH, Math.Max(0.5f, bottom - radius - 0.5f)));
                for (int i = 0; i <= flareSteps; i++)
                {
                    float t = i / (float)flareSteps;
                    float wing = flare * (float)Math.Pow(1f - t, 2.4);
                    rows.Add(new float[] { flareH * t, -wing, W + wing });
                }
                if (bottom - radius > flareH + 0.25f)
                    rows.Add(new float[] { bottom - radius, 0f, W });
                const int cornerSteps = 20;
                for (int i = 1; i <= cornerSteps; i++)
                {
                    float a = i / (float)cornerSteps * (float)(Math.PI / 2.0);
                    rows.Add(new float[] {
                        bottom - radius + radius * (float)Math.Sin(a),
                        radius - radius * (float)Math.Cos(a),
                        W - radius + radius * (float)Math.Cos(a) });
                }
                var anchored = new List<PointF>(rows.Count * 2);
                var space = new RectangleF(r.Left, 0f, r.Width, bottom);
                for (int i = 0; i < rows.Count; i++)
                    anchored.Add(MapDockPoint(space, rows[i][2], rows[i][0], dock));
                for (int i = rows.Count - 1; i >= 0; i--)
                    anchored.Add(MapDockPoint(space, rows[i][1], rows[i][0], dock));
                var ap = new GraphicsPath();
                ap.AddPolygon(anchored.ToArray());
                return ap;
            }
            for (int i = 0; i <= flareSteps; i++)
            {
                float t = i / (float)flareSteps;
                float wing = flare * (float)Math.Pow(1f - t, 2.4);
                rows.Add(new float[] { flareH * t, -wing, W + wing });
            }
            if (H - radius > flareH)
                rows.Add(new float[] { H - radius, 0f, W });
            const int cornerSteps2 = 20;
            for (int i = 1; i <= cornerSteps2; i++)
            {
                float a = i / (float)cornerSteps2 * (float)(Math.PI / 2.0);
                rows.Add(new float[] {
                    H - radius + radius * (float)Math.Sin(a),
                    radius - radius * (float)Math.Cos(a),
                    W - radius + radius * (float)Math.Cos(a) });
            }
            var points = new List<PointF>(rows.Count * 2);
            for (int i = 0; i < rows.Count; i++)
                points.Add(MapDockPoint(r, rows[i][2], rows[i][0],dock));
            for (int i = rows.Count - 1; i >= 0; i--)
                points.Add(MapDockPoint(r, rows[i][1], rows[i][0],dock));
            var p = new GraphicsPath();
            p.AddPolygon(points.ToArray());
            return p;
        }


        Brush PaperBrush(RectangleF r, Palette pal)
        {
            int alpha = pal.Alpha;
            if (IslandCfg.Material == "matte") alpha = Math.Min(alpha, 238);
            else if (IslandCfg.Material == "acrylic") alpha = Math.Min(alpha, 214);
            if (IslandCfg.Material == "acrylic")
                return new LinearGradientBrush(r, Color.FromArgb(alpha, pal.Paper), Color.FromArgb(alpha, pal.Paper2), 35f);
            return new SolidBrush(Color.FromArgb(alpha, pal.Paper));
        }

        Palette PaletteFor(string themeId)
        {
            var theme=VineWidget.Themes.Get(themeId);
            Color accent=Appearance.Accent(theme.Accent);
            var p=new Palette();
            p.Dark=!theme.Light;
            p.Accent=accent;
            p.Paper=Mix(theme.Window,accent,.035f);
            p.Paper2=Mix(theme.Surface,accent,.08f);
            p.Ink=theme.Text;
            p.Muted=Mix(p.Ink,p.Paper,.25f);
            p.Track=Mix(p.Paper,p.Ink,.25f);
            p.Button=Mix(p.Paper,accent,.2f);
            p.Outline=theme.Id=="invisible"?Color.Transparent:Color.FromArgb(38,accent);
            p.Alpha=(theme.Id=="glass" || theme.Id=="midnight")?236:250;
            return p;
        }

        static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        // 3.2.9: the top-bar-fitting collapsed pill scales its geometry down to the 30px bar
        // (compactScale), which used to shrink the lyric font from 120% to 100% as well and made
        // the top island look lighter/smaller than bottom/left/right. Music lyrics now keep the
        // full island type scale everywhere; geometry, artwork and wave remain bar-fitted.
        float TypeScale
        {
            get
            {
                if (compactScale > 0f && compactScale < fullScale &&
                    IslandCfg.Dock == "top" && IslandCfg.TopBarFit && SingleLyric)
                    return fullScale;
                return S;
            }
        }

        Font F(float px, FontStyle style)
        {
            float scale = TypeScale;
            Weight weight = style == FontStyle.Bold ? Weight.Semibold : Weight.Regular;
            return Typography.PixelWeighted(Math.Max(7f, px * scale), weight);
        }

        void DrawText(Graphics g, string s, float x, float y, float w, float h, float px, FontStyle style, Color c, StringAlignment align)
        {
            if (string.IsNullOrEmpty(s)) return;
            using (var fmt = new StringFormat(StringFormat.GenericTypographic))
            {
                fmt.Alignment = align;
                fmt.LineAlignment = StringAlignment.Center;
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                fmt.FormatFlags |= StringFormatFlags.NoWrap;
                using (var b = new SolidBrush(c))
                    g.DrawString(s, Typography.FontFor(F(px, style), s), b, new RectangleF(x, y, w, h), fmt);
            }
        }


        sealed class LyricSegment
        {
            public string Text;
            public double End;
        }
        List<LyricSegment> segments;
        string segmentText;
        float segmentWidth, segmentScale;
        List<LyricSegment> SplitLyric(Graphics g, string text, float width)
        {
            if (segments!=null && segmentText==text && segmentWidth==width && segmentScale==S) return segments;
            segmentText=text; segmentWidth=width; segmentScale=S;
            segments=new List<LyricSegment>();
            int[] offsets=StringInfo.ParseCombiningCharacters(text);
            Func<int,int> at=i=>i==offsets.Length ? text.Length : offsets[i];
            using (var format=StringFormat.GenericTypographic)
            {
                format.FormatFlags|=StringFormatFlags.NoWrap;
                var font=F(IslandType.Title,FontStyle.Bold);
                for (int begin=0;begin<offsets.Length;)
                {
                    int fit=begin+1,end=Math.Min(offsets.Length,begin+128);
                    while (fit<end)
                    {
                        int mid=(fit+end+1)/2;
                        string probe=text.Substring(at(begin),at(mid)-at(begin));
                        if (g.MeasureString(probe,font,PointF.Empty,format).Width<=width-2*S) fit=mid;
                        else end=mid-1;
                    }
                    if (fit<offsets.Length)
                        for (int k=fit;k>begin+(fit-begin)/2;k--)
                            if (char.IsWhiteSpace(text[at(k-1)])) { fit=k;break; }
                    string value=text.Substring(at(begin),at(fit)-at(begin)).Trim();
                    if (value.Length>0) segments.Add(new LyricSegment { Text=value, End=fit/(double)offsets.Length });
                    begin=fit;
                }
            }
            return segments;
        }
        string CompactLyric(Graphics g, double position, float width)
        {
            if (lyrics==null || lyrics.Count==0) return media.Title;
            int row=LyricsService.IndexAt(lyrics,position);
            if (row<0) return "前奏";
            var line=lyrics[row];
            if (string.IsNullOrWhiteSpace(line.Text)) return "间奏";
            double end=row+1<lyrics.Count ? lyrics[row+1].At : media.Duration;
            double progress=end>line.At ? (position-line.At)/(end-line.At) : 0;
            var parts=SplitLyric(g,line.Text,width);
            foreach (var part in parts) if (progress<part.End) return part.Text;
            return parts.Count==0 ? media.Title : parts[parts.Count-1].Text;
        }

        void DrawCollapsed(Graphics g, Palette pal, int alpha)
        {
            Color ink = A(pal.Ink, alpha);
            Color muted = A(pal.Muted, alpha);
            float w = panelRect.Width / S;
            float h = panelRect.Height / S;
            bool has = HasMedia;
            if (SideDock)
            {
                // Side-docked collapsed music island: a vertical lyric strip when playing with
                // timed lyrics, with the animated spectrum at the bottom; falls back to the
                // spectrum-only pill when there is no lyric to show.
                bool drewLine = false;
                if (has && Playing && IslandCfg.CollapsedLyrics && lyrics != null && lyrics.Count > 0)
                {
                    double clock = Position + IslandCfg.LyricOffset;
                    int row = LyricsService.IndexAt(lyrics, clock);
                    if (row >= 0)
                    {
                        string sideText = (lyrics[row].Text ?? "").Trim();
                        if (sideText.Length > 0)
                        {
                            double nextAt = row + 1 < lyrics.Count ? lyrics[row + 1].At : (media.Duration > 0 ? media.Duration : clock + 4);
                            int sideLen = StringInfo.ParseCombiningCharacters(sideText).Length;
                            double sideProgress = MusicIslandLayout.LineProgress(lyrics[row], nextAt, clock, sideLen);
                            string[] sideCol = MusicIslandLayout.VerticalPrefix(sideText, 7);
                            DrawVerticalColumn(g, pal, alpha, sideCol, sideProgress, 0,
                                panelRect.Left + panelRect.Width / 2f, panelRect.Top + 9f * S, panelRect.Bottom - 15f * S,
                                IslandType.Title, 15f * S);
                            drewLine = true;
                        }
                    }
                }
                if (drewLine)
                    DrawWave(g, panelRect.Left + panelRect.Width / 2f, panelRect.Bottom - 9f * S, 8f * S, ink, alpha);
                else
                    DrawWave(g, panelRect.Left + panelRect.Width / 2f,
                        panelRect.Top + panelRect.Height / 2f, 17f * S, ink, alpha);
                if (!expanded && openT < 0.72f)
                    AddHit("island", panelRect, delegate
                    {
                        expanded = true;
                        pinned = true;
                        lastInside = DateTime.Now;
                    });
                return;
            }
            float artSize = 20f;
            float artX = 10f;
            float artY = (h - artSize) / 2f;
            if (w >= 280f) { artX = 12f; artSize = 21f; artY = (h - artSize) / 2f; }
            DrawArt(g, Rect(artX, artY, artSize, artSize), 6.5f, pal, alpha);

            if (SingleLyric)
            {
                float left = artX + artSize + 8f;
                float width=(w-left-34)*S;
                double clock=Position+IslandCfg.LyricOffset;
                int current=LyricsService.IndexAt(lyrics,clock);
                if(current<0 || !DrawWords(g,lyrics[current],clock,panelRect.Left+left*S,panelRect.Top+h*S/2,width,true,pal,alpha))
                {
                    string label=CompactLyric(g,clock,width);
                    DrawText(g,label,panelRect.Left+left*S,panelRect.Top,width,h*S,IslandType.Title,FontStyle.Bold,
                        label=="前奏" || label=="间奏" ? muted : ink,StringAlignment.Center);
                }
                DrawWave(g, panelRect.Right - 19*S, panelRect.Top + panelRect.Height/2, 13*S, ink, alpha);
                if (!expanded && openT < 0.72f)
                    AddHit("island", panelRect, delegate
                    {
                        expanded = true;
                        pinned = true;
                        lastInside = DateTime.Now;
                    });
                return;
            }
            string text;
            if (!has) text = "暂无音乐";
            else text = media.Title;
            if (string.IsNullOrEmpty(text)) text = has ? media.Title : "暂无音乐";
            float tx = artX + artSize + 8f;
            float tw = w - tx - 32f;
            if (!has)
            {
                DrawText(g, text, panelRect.Left + tx * S, panelRect.Top + 2f * S, tw * S, 15f * S, IslandType.Title, FontStyle.Bold, ink, StringAlignment.Near);
                DrawText(g, "打开音乐或视频", panelRect.Left + tx * S, panelRect.Top + 15.5f * S, tw * S, 13f * S, IslandType.Body, FontStyle.Regular, muted, StringAlignment.Near);
            }
            else
            {
                DrawText(g, text, panelRect.Left + tx * S, panelRect.Top + (2f+TrackShift*.45f) * S, tw * S, 15f * S, IslandType.Title, FontStyle.Bold, ink, StringAlignment.Near);
                DrawText(g, string.IsNullOrEmpty(media.Artist) ? "未知歌手" : media.Artist,
                    panelRect.Left + tx * S, panelRect.Top + (15.5f+TrackShift*.45f) * S, tw * S, 13f * S, IslandType.Body, FontStyle.Regular, muted, StringAlignment.Near);
            }

            if(has && media.Duration>0 && !double.IsInfinity(media.Duration)){
                float played=(float)Math.Max(0,Math.Min(1,Position/media.Duration));
                float y=panelRect.Bottom-2*S;
                float x=panelRect.Left+tx*S;
                using(var track=new Pen(A(pal.Muted,alpha/3),Math.Max(1f,S)))
                using(var fill=new Pen(A(pal.Accent,alpha),Math.Max(1f,1.45f*S))){
                    g.DrawLine(track,x,y,x+tw*S,y);
                    if(played>0)g.DrawLine(fill,x,y,x+tw*played*S,y);
                }
            }
            DrawWave(g, panelRect.Right - 25f * S, panelRect.Top + panelRect.Height / 2f, 12f * S, ink, alpha);
            if (!expanded && openT < 0.72f)
            {
                // The whole pill is the click target; clicking pins the card open.
                AddHit("island", panelRect, delegate
                {
                    expanded = true;
                    pinned = true;
                    lastInside = DateTime.Now;
                });
            }
        }


        void DrawVerticalColumn(Graphics g, Palette pal, int alpha, string[] col, double progress, int progressOffset,
            float cx, float top, float bottom, float px, float step)
        {
            if (col == null || col.Length == 0) return;
            Color future = A(Mix(pal.Ink, pal.Paper, .32f), alpha);
            Color active = A(Mix(pal.Accent, pal.Ink, pal.Dark ? .12f : .38f), alpha);
            float total = col.Length * step;
            float start = top + (bottom - top - total) / 2f + step / 2f;
            float boxH = Math.Max(step, px * S * 1.5f);
            for (int i = 0; i < col.Length; i++)
            {
                double reach = progress - (progressOffset + i);
                Color c = reach <= 0 ? future : reach >= 1 ? active : Mix(future, active, (float)reach);
                float cy = start + i * step;
                DrawText(g, col[i], cx - 16f * S, cy - boxH / 2f, 32f * S, boxH, px, FontStyle.Bold, c, StringAlignment.Center);
            }
        }

        // Side-docked expanded music card: 188x356 vertical layout with two columns of upright
        // lyric characters, a compact progress row and three transport controls. Tool pages and
        // the focus desk keep using the horizontal panel, so this view is music-only.
        void DrawSideExpanded(Graphics g, Palette pal, int alpha)
        {
            volumeOpen = false;
            bool has = HasMedia;
            Color ink = A(pal.Ink, alpha);
            Color muted = A(pal.Muted, alpha);
            if (has)
            {
                DrawArt(g, Rect(16f, 16f, 48f, 48f), 14f, pal, alpha);
                DrawText(g, string.IsNullOrEmpty(media.Title) ? "未知曲目" : media.Title,
                    panelRect.Left + 74f * S, panelRect.Top + 18f * S, 102f * S, 21f * S, IslandType.Title, FontStyle.Bold, ink, StringAlignment.Near);
                DrawText(g, string.IsNullOrEmpty(media.Artist) ? "未知歌手" : media.Artist,
                    panelRect.Left + 74f * S, panelRect.Top + 40f * S, 102f * S, 17f * S, IslandType.Body, FontStyle.Regular, muted, StringAlignment.Near);
            }
            else
            {
                DrawNote(g, panelRect.Left + 40f * S, panelRect.Top + 40f * S, 24f * S, muted);
                DrawText(g, "暂无音乐", panelRect.Left + 74f * S, panelRect.Top + 21f * S, 102f * S, 21f * S, IslandType.Title, FontStyle.Bold, ink, StringAlignment.Near);
                DrawText(g, "打开音乐或视频", panelRect.Left + 74f * S, panelRect.Top + 42f * S, 102f * S, 17f * S, IslandType.Body, FontStyle.Regular, muted, StringAlignment.Near);
            }
            using (var pen = new Pen(A(pal.Outline, Math.Max(30, alpha / 3)), Math.Max(1f, S)))
                g.DrawLine(pen, panelRect.Left + 16f * S, panelRect.Top + 74f * S, panelRect.Right - 16f * S, panelRect.Top + 74f * S);

            RectangleF clip = Rect(12f, 84f, SideW - 24f, 198f);
            var state = g.Save();
            g.SetClip(clip, CombineMode.Intersect);
            float cx = panelRect.Left + SideW * 0.5f * S;
            if (!has || lyrics == null || lyrics.Count == 0)
            {
                string status = !has ? "等待播放" : (lyricsUnavailable ? "暂无歌词" : "正在获取歌词…");
                DrawText(g, status, clip.X, clip.Y + 78f * S, clip.Width, 24f * S, IslandType.Body, FontStyle.Regular, muted, StringAlignment.Center);
                DrawWave(g, cx, panelRect.Top + 126f * S, 20f * S, ink, alpha);
            }
            else
            {
                double clock = Position + IslandCfg.LyricOffset;
                int row = LyricsService.IndexAt(lyrics, clock);
                float top = panelRect.Top + 90f * S;
                float bottom = panelRect.Top + 276f * S;
                if (row < 0)
                {
                    DrawVerticalColumn(g, pal, alpha, new string[] { "前", "奏" }, 0, 99, cx, top, bottom, IslandType.Title, 20.5f * S);
                }
                else
                {
                    string text = (lyrics[row].Text ?? "").Trim();
                    bool interlude = text.Length == 0;
                    if (interlude) text = "间奏";
                    double nextAt = row + 1 < lyrics.Count ? lyrics[row + 1].At : (media.Duration > 0 ? media.Duration : clock + 4);
                    int len = StringInfo.ParseCombiningCharacters(text).Length;
                    double progress = interlude ? 0 : MusicIslandLayout.LineProgress(lyrics[row], nextAt, clock, len);
                    string[][] cols = MusicIslandLayout.VerticalColumns(text, MusicIslandLayout.SideLyricRows);
                    int total = cols[0].Length + cols[1].Length;
                    float gap = 20f * S;
                    if (total <= 1)
                    {
                        DrawVerticalColumn(g, pal, alpha, cols[0], progress, 0, cx, top, bottom, IslandType.Title, 20.5f * S);
                    }
                    else
                    {
                        DrawVerticalColumn(g, pal, alpha, cols[0], progress, 0, cx - gap, top, bottom, IslandType.Title, 20.5f * S);
                        DrawVerticalColumn(g, pal, alpha, cols[1], progress, cols[0].Length, cx + gap, top, bottom, IslandType.Title, 20.5f * S);
                    }
                }
            }
            g.Restore(state);

            if (has)
            {
                DrawSideProgress(g, pal, alpha);
                DrawSideControls(g, pal, alpha);
            }
        }

        void DrawSideProgress(Graphics g, Palette pal, int alpha)
        {
            RectangleF bar = SeekTrack();
            bool known = media.Duration > 0;
            double pos = Position;
            float y = bar.Top + bar.Height / 2f;
            float x = bar.Left + (known ? (float)(pos / media.Duration) * bar.Width : 0);
            bool enabled = CanSeek || CalibrationActive;
            bool active = enabled && (seeking || hoverId == "seek");
            Color ink = A(pal.Ink, alpha);
            using (var line = new Pen(A(pal.Ink, alpha / 4), active ? 5f * S : bar.Height))
            {
                line.StartCap = line.EndCap = LineCap.Round;
                g.DrawLine(line, bar.Left, y, bar.Right, y);
                if (x > bar.Left)
                {
                    line.Color = A(Mix(pal.Accent, pal.Ink, .18f), alpha);
                    g.DrawLine(line, bar.Left, y, x, y);
                }
            }
            if (active)
            {
                float r = 4.5f * S;
                using (var b = new SolidBrush(ink)) g.FillEllipse(b, x - r, y - r, 2f * r, 2f * r);
            }
            bool preview = CanSeek && !seeking && hoverId == "seek" && previewSecond >= 0;
            if (preview)
            {
                float target = bar.Left + Math.Min(1f, (float)(previewSecond / media.Duration)) * bar.Width;
                if (Math.Abs(x - target) > 5f * S)
                {
                    using (var edge = new Pen(A(pal.Paper, alpha), 4f * S))
                        g.DrawLine(edge, target, y - 4f * S, target, y + 4f * S);
                    using (var tick = new Pen(ink, 2f * S))
                        g.DrawLine(tick, target, y - 4f * S, target, y + 4f * S);
                }
            }
            float row = bar.Bottom + 5f * S;
            DrawText(g, (known || media.IsEstimate) ? Mmss(pos) : "--:--", bar.Left - 1f * S, row, 52f * S, 16f * S, IslandType.Meta, FontStyle.Regular, ink, StringAlignment.Near);
            DrawText(g, known ? "-" + Mmss(Math.Ceiling(media.Duration - pos)) : "--:--", bar.Right - 52f * S, row, 52f * S, 16f * S, IslandType.Meta, FontStyle.Regular, ink, StringAlignment.Far);
            if (CanCalibrate)
            {
                RectangleF hit = new RectangleF(bar.Left + (bar.Width - 60f * S) / 2f, row, 60f * S, 16f * S);
                DrawText(g, CalibrationActive ? "校时中" : "校准", hit.X, hit.Y, hit.Width, hit.Height, IslandType.Meta, FontStyle.Bold, A(pal.Accent, alpha), StringAlignment.Center);
                AddHit("calibrate", hit, delegate
                {
                    calibrateUntil = CalibrationActive ? DateTime.MinValue : DateTime.Now.AddSeconds(12);
                    mediaUntil = DateTime.UtcNow.AddSeconds(15);
                    Redraw();
                });
            }
        }

        void DrawSideControls(Graphics g, Palette pal, int alpha)
        {
            Color ink = A(pal.Ink, alpha);
            const float y = 334f;
            if (media.Supports(MusicAction.Previous))
            {
                ButtonDisc(g, "prev", 58f, y, 15f, pal, alpha);
                DrawSkip(g, 58f, y, 14f, -1f, ink);
                AddHit("prev", CircleRect(58f, y, 16f), delegate { RequestSkip(false); });
            }
            if (media.Supports(Playing ? MusicAction.Pause : MusicAction.Play))
            {
                const float cx = 94f;
                using (var b = new SolidBrush(A(pal.Ink, hoverId == "play" ? alpha / 5 : alpha / 10)))
                    g.FillEllipse(b, CircleRect(cx, y, 16.5f));
                DrawPlay(g, cx, y, 15f, Playing, ink);
                AddHit("play", CircleRect(cx, y, 16.5f), delegate
                {
                    if (!HasMedia || !media.Supports(Playing ? MusicAction.Pause : MusicAction.Play)) return;
                    bool shown = Playing;
                    clockPos = Position;
                    clockStamp = System.Diagnostics.Stopwatch.GetTimestamp(); playCommandAt = DateTime.Now;
                    clockPlaying = playShown = !shown;
                    playShownReady = true;
                    ignoreSamplesThrough = DateTime.UtcNow.Ticks;
                    lastPollAt = DateTime.MinValue;
                    mediaUntil = DateTime.UtcNow.AddSeconds(12);
                    Redraw();
                    MediaFeed.SetIslandPlayback(media, !shown);
                });
            }
            else
            {
                DrawText(g, Playing ? "播放中" : "已暂停", panelRect.Left + 70f * S, panelRect.Top + (y - 9f) * S,
                    48f * S, 18f * S, IslandType.Body, FontStyle.Regular, A(pal.Muted, alpha), StringAlignment.Center);
            }
            if (media.Supports(MusicAction.Next))
            {
                ButtonDisc(g, "next", 130f, y, 15f, pal, alpha);
                DrawSkip(g, 130f, y, 14f, 1f, ink);
                AddHit("next", CircleRect(130f, y, 16f), delegate { RequestSkip(true); });
            }
            if (Playing) DrawWave(g, panelRect.Left + 164f * S, panelRect.Top + y * S, 8f * S, ink, alpha);
        }

        void DrawProgress(Graphics g, Palette pal, int alpha)
        {
            RectangleF bar = SeekTrack();
            bool known = media.Duration > 0;
            double pos = CurrentFrame.Position;
            float y = bar.Top + bar.Height / 2;
            float x = bar.Left + (known ? (float)(pos / media.Duration) * bar.Width : 0);
            bool enabled = CanSeek || CalibrationActive;
            bool active = enabled && (seeking || hoverId == "seek");
            Color ink = A(pal.Ink, alpha);
            Color muted = A(pal.Muted, alpha);
            using (var line = new Pen(A(pal.Ink, alpha / 4), active ? 5*S : bar.Height))
            {
                line.StartCap = line.EndCap = LineCap.Round;
                g.DrawLine(line, bar.Left, y, bar.Right, y);
                if (x > bar.Left)
                {
                    line.Color=A(Mix(pal.Accent,pal.Ink,.18f),alpha);
                    g.DrawLine(line, bar.Left, y, x, y);
                }
            }
            if (active)
            {
                float r = 4.5f * S;
                using (var b = new SolidBrush(ink)) g.FillEllipse(b, x-r, y-r, 2*r, 2*r);
            }
            bool preview=CanSeek && !seeking && hoverId=="seek" && previewSecond>=0;
            if(preview)
            {
                float target=bar.Left+Math.Min(1f,(float)(previewSecond/media.Duration))*bar.Width;
                if(Math.Abs(x-target)>5*S)
                {
                    using(var edge=new Pen(A(pal.Paper,alpha),4*S))
                        g.DrawLine(edge,target,y-4*S,target,y+4*S);
                    using(var tick=new Pen(ink,2*S))
                        g.DrawLine(tick,target,y-4*S,target,y+4*S);
                }
            }
            bool wide = !PanelHasLyrics;
            float row = wide ? bar.Top-6*S : bar.Bottom + 4 * S;
            float left = wide ? panelRect.Left+43*S : bar.Left-2*S;
            float right = wide ? panelRect.Left+(volumeOpen?339:375)*S : bar.Right+2*S;
            float size = IslandType.Body;
            DrawText(g, (known || media.IsEstimate) ? Mmss(pos) : "--:--", left, row, wide ? 51*S : 65*S, 16*S, size, FontStyle.Regular, ink, StringAlignment.Near);
            DrawText(g, known ? "-" + Mmss(Math.Ceiling(media.Duration - pos)) : "--:--", right - (wide?56:65)*S, row, (wide?56:65)*S, 16*S, size, FontStyle.Regular, ink, StringAlignment.Far);
            if (wide) row = bar.Top - 19*S;
            if (CanCalibrate)
            {
                RectangleF hit = new RectangleF(bar.Left + (bar.Width - 68*S)/2, row, 68*S, 15*S);
                AddHit("calibrate", hit, delegate
                {
                    calibrateUntil = CalibrationActive ? DateTime.MinValue : DateTime.Now.AddSeconds(12);
                    mediaUntil = DateTime.UtcNow.AddSeconds(15);
                    Redraw();
                });
            }
            string state = Playing ? "播放中" : "已暂停";
            string hint = CalibrationActive ? "歌词校准" : CanCalibrate ? (DateTime.Now < calibratedUntil ? "歌词校准 · 已校时" : state + " · 估算 · 歌词校准") :
                skipFailedUntil > DateTime.Now ? "切歌未响应" : seekFailedUntil > DateTime.Now ? "跳转失败" : media.CloudPid != 0 ? (Playing ? "" : "已暂停") : !CanSeek ? "只读" :
                seeking ? "松开跳转" : seekPreviewUntil > DateTime.Now ? "跳转中" : "";
            if(preview && (hint.Length==0 || hint=="已暂停")) {
                int line=LyricsService.IndexAt(lyrics,previewSecond+IslandCfg.LyricOffset);
                string excerpt=line<0?"":lyrics[line].Text??"";
                hint=Mmss(previewSecond);
                if(excerpt.Length>0) {
                    var info=new StringInfo(excerpt);
                    hint=Mmss(previewSecond)+"  "+info.SubstringByTextElements(0,Math.Min(info.LengthInTextElements,8));
                }
            }
            if (hint.Length > 0)
                DrawText(g, hint, bar.Left + 54*S, row, bar.Width - 108*S, 15*S, IslandType.Meta, preview ? FontStyle.Bold : FontStyle.Regular, preview ? A(pal.Accent,alpha) : (CanCalibrate ? ink : muted), StringAlignment.Center);
        }

        void DrawExpanded(Graphics g, Palette pal, int alpha)
        {
            bool has = HasMedia;
            bool showLyrics = PanelHasLyrics && has;
            Color ink = A(pal.Ink, alpha);
            Color muted = A(pal.Muted, alpha);
            DrawTopRow(g, pal, alpha);

            float artSize = showLyrics ? 44f : 62f;
            float artX = 44f;
            float artY = showLyrics ? 23f : 13f;
            DrawArt(g, Rect(artX, artY, artSize, artSize), 12f, pal, alpha);

            if (!has)
            {
                DrawText(g, "暂无音乐", panelRect.Left + 121f * S, panelRect.Top + 47f * S, 220f * S, 22f * S, IslandType.Title, FontStyle.Bold, ink, StringAlignment.Near);
                DrawText(g, "播放音乐后这里会自动显示", panelRect.Left + 121f * S, panelRect.Top + 67f * S, 220f * S, 18f * S, IslandType.Body, FontStyle.Regular, muted, StringAlignment.Near);
            }
            else
            {
                float textX = showLyrics ? 99f : 121f;
                float textW = showLyrics ? 123f : 220f;
                float titleY = (showLyrics ? 30f : 35f) + TrackShift;
                float titlePx = IslandType.Title;
                DrawText(g, media.Title, panelRect.Left + textX * S, panelRect.Top + titleY * S, textW * S, 20f * S, titlePx, FontStyle.Bold, ink, StringAlignment.Near);
                DrawText(g, string.IsNullOrEmpty(media.Artist) ? "未知歌手" : media.Artist,
                    panelRect.Left + textX * S, panelRect.Top + ((showLyrics ? 46f : 51f)+TrackShift) * S, textW * S, 18f * S, IslandType.Body, FontStyle.Regular, muted, StringAlignment.Near);
                if (showLyrics) DrawLyrics(g, pal, alpha);
            }

            if (has) DrawProgress(g, pal, alpha);
            if(has) DrawControls(g,pal,alpha);
        }

        // --- grid: every element sits on this 4-unit module (panel units, 419x140) ---
        // rows (centre y): 24 top bar | 41 title | 57 artist | 84 progress | 102 time | 120 controls
        // cols (x): 44 album/text | 99 title (with lyrics) | 162/210.5/258 transport | 233 divider | 243 lyrics | 367 volume
        long headerMinute=-1;
        string headerLabel;
        void DrawTopRow(Graphics g, Palette pal, int alpha)
        {
            Color ink = A(pal.Ink, alpha);
            DateTime now = DateTime.Now;
            long minute=now.Ticks/TimeSpan.TicksPerMinute;
            if(minute!=headerMinute)
            {
                headerMinute=minute;
                headerLabel=now.Month+"月"+now.Day+"日 周"+"日一二三四五六"[(int)now.DayOfWeek]+"  "+now.ToString("HH:mm");
            }
            DrawText(g,headerLabel,panelRect.Left+128*S,panelRect.Top+14*S,163*S,20*S,
                IslandType.Body,FontStyle.Bold,ink,StringAlignment.Center);
            if(volumeOpen) return;
            DrawPin(g,354,24,6.5f,userPinned ? ink : A(pal.Ink,Math.Min(alpha,195)),pal.Paper,userPinned);
            DrawGear(g,389,24,7.5f,ink,pal.Paper);
            AddHit("pin",CircleRect(354,24,13),TogglePin);
            AddHit("gear",CircleRect(389,24,13),delegate{SettingsForm.ShowSettings("island");});
        }

        void TogglePin()
        {
                userPinned = !userPinned;
                SetCfg.SetBool("island-pin", userPinned);
                if (userPinned)
                {
                    expanded = true; pinned = true; lastInside = DateTime.Now;
                }
                else
                {
                    // Unpin collapses at once instead of waiting for the pointer to leave.
                    hoverLock = true; expanded = false; pinned = false;
                    volumeOpen = false; volumeDrag = false;
                }
                Redraw();
        }

        // Thumbtack on a chip. An unfilled glyph floating in the header read as decoration, so the
        // pin sits on a 17pt rounded chip: faint tint when off, solid ink + paper glyph when on.
        void DrawPin(Graphics g, float cx, float cy, float r, Color c, Color paper, bool on)
        {
            float x = panelRect.Left + cx * S;
            float y = panelRect.Top + cy * S;
            float rr = r * S;
            float chipR = rr * 1.30f;
            RectangleF chip = new RectangleF(x - chipR, y - chipR, chipR * 2f, chipR * 2f);
            Color glyph = on ? A(paper, c.A) : c;
            using (var cb = new SolidBrush(on ? c : A(c, Math.Max(20, c.A * 9 / 100))))
                FillRound(g, chip, rr * 0.85f, cb);
            using (var b = new SolidBrush(glyph))
            {
                g.FillRectangle(b, x - rr * 0.60f, y - rr * 0.86f, rr * 1.20f, rr * 0.26f);
                PointF[] body =
                {
                    new PointF(x - rr * 0.34f, y - rr * 0.54f), new PointF(x + rr * 0.34f, y - rr * 0.54f),
                    new PointF(x + rr * 0.12f, y + rr * 0.26f), new PointF(x - rr * 0.12f, y + rr * 0.26f)
                };
                g.FillPolygon(b, body);
            }
            using (var pen = new Pen(glyph, Math.Max(1.1f, 1.5f * S)))
                g.DrawLine(pen, x, y + rr * 0.20f, x, y + rr * 0.96f);
        }

        void DrawGear(Graphics g, float cx, float cy, float r, Color c, Color paper)
        {
            float x = panelRect.Left + cx * S;
            float y = panelRect.Top + cy * S;
            float rr = r * S;
            // Apple-style cog: a solid ring body with short trapezoid teeth reads as a gear even at
            // 10 px. Long thin rays were what made it look like a sun.
            float bodyR = rr * 0.80f;
            float toothOut = rr * 1.02f;
            float toothIn = rr * 0.74f;
            using (var tb = new SolidBrush(c))
            {
                for (int i = 0; i < 8; i++)
                {
                    float a0 = (i * 45f - 90f) * (float)Math.PI / 180f;
                    float halfIn = 0.30f;
                    float halfOut = 0.20f;
                    PointF[] tp =
                    {
                        new PointF(x + toothIn * (float)Math.Cos(a0 - halfIn), y + toothIn * (float)Math.Sin(a0 - halfIn)),
                        new PointF(x + toothOut * (float)Math.Cos(a0 - halfOut), y + toothOut * (float)Math.Sin(a0 - halfOut)),
                        new PointF(x + toothOut * (float)Math.Cos(a0 + halfOut), y + toothOut * (float)Math.Sin(a0 + halfOut)),
                        new PointF(x + toothIn * (float)Math.Cos(a0 + halfIn), y + toothIn * (float)Math.Sin(a0 + halfIn))
                    };
                    g.FillPolygon(tb, tp);
                }
                g.FillEllipse(tb, x - bodyR, y - bodyR, bodyR * 2f, bodyR * 2f);
            }
            using (var hole = new SolidBrush(paper)) g.FillEllipse(hole, x - rr * 0.30f, y - rr * 0.30f, rr * 0.60f, rr * 0.60f);
        }

        void DrawControls(Graphics g, Palette pal, int alpha)
        {
            if (!HasMedia) return;
            Color ink=A(pal.Ink,alpha);
            const float y=119f;
            if(!lyricsUnavailable)
            {
                bool on=IslandCfg.PanelLyrics;
                if(on) using(var b=new SolidBrush(A(pal.Accent,alpha/6)))
                    FillRound(g,Rect(40,y-11,24,22),7*S,b);
                ButtonDisc(g,"lyr",52,y,13,pal,alpha);
                DrawText(g,"词",panelRect.Left+39*S,panelRect.Top+(y-12)*S,26*S,24*S,IslandType.Title,
                    FontStyle.Bold,on ? A(Mix(pal.Accent,pal.Ink,pal.Dark ? .16f : .36f),alpha) : A(pal.Muted,alpha),StringAlignment.Center);
                AddHit("lyr",CircleRect(52,y,15),delegate {
                    SetCfg.SetBool("island-panel-lyrics",!IslandCfg.PanelLyrics);
                    lyricRow=-1;
                    Redraw();
                });
            }

            if(media.Supports(MusicAction.Previous))
            {
                ButtonDisc(g,"prev",156,y,15,pal,alpha);
                DrawSkip(g,156,y,15,-1f,ink);
                AddHit("prev",CircleRect(156,y,16),delegate{RequestSkip(false);});
            }
            if(media.Supports(Playing ? MusicAction.Pause : MusicAction.Play))
            {
                const float cx=209.5f;
                using(var b=new SolidBrush(A(pal.Ink,hoverId=="play"?alpha/5:alpha/10)))
                    g.FillEllipse(b,CircleRect(cx,y,16.5f));
                DrawPlay(g,cx,y,16,Playing,ink);
                AddHit("play",CircleRect(cx,y,16.5f),delegate {
                    if(!HasMedia || !media.Supports(Playing ? MusicAction.Pause : MusicAction.Play)) return;
                    bool shown=Playing;
                    clockPos=Position;
                    clockStamp=System.Diagnostics.Stopwatch.GetTimestamp(); playCommandAt=DateTime.Now;
                    clockPlaying=playShown=!shown;
                    playShownReady=true;
                    ignoreSamplesThrough=DateTime.UtcNow.Ticks;
                    lastPollAt=DateTime.MinValue;
                    mediaUntil=DateTime.UtcNow.AddSeconds(12);
                    Redraw();
                    MediaFeed.SetIslandPlayback(media,!shown);
                });
            }
            if(media.Supports(MusicAction.Next))
            {
                ButtonDisc(g,"next",263,y,15,pal,alpha);
                DrawSkip(g,263,y,15,1f,ink);
                AddHit("next",CircleRect(263,y,16),delegate{RequestSkip(true);});
            }
            if(!media.Supports(Playing ? MusicAction.Pause : MusicAction.Play))
                DrawText(g,Playing ? "播放中" : "已暂停",panelRect.Left+180*S,panelRect.Top+(y-9)*S,
                    59*S,18*S,IslandType.Body,FontStyle.Regular,A(pal.Muted,alpha),StringAlignment.Center);
            if(!volumeReady) return;
            ButtonDisc(g,"volume",367,y,15,pal,alpha);
            DrawSpeaker(g,367,y,15,ink,mutedNow);
            AddHit("volume",Rect(352,108,30,26),delegate {
                volumeReadTick=null;
                volumeOpen=!volumeOpen;
                Redraw();
            });
            if(volumeOpen) DrawVolumePopup(g,pal,alpha);
        }

        void DrawVolumePopup(Graphics g, Palette pal, int alpha)
        {
            Color ink = A(pal.Ink, alpha);
            Color muted = A(pal.Muted, alpha);
            RectangleF panel = VolumePanel();
            using (var b = new SolidBrush(A(pal.Paper, Math.Min(alpha, 248)))) FillRound(g, panel, 12f * S, b);
            using (var pen = new Pen(A(pal.Outline, Math.Min(alpha, 170)), Math.Max(1f, 1f * S)))
            using (var p = Rounded(panel, 12f * S)) g.DrawPath(pen, p);

            float level = Math.Max(0f, Math.Min(1f, volumeLevel));
            DrawText(g, ((int)Math.Round(level * 100f)) + "%", panelRect.Left + 345f * S, panelRect.Top + 12f * S,
                44f * S, 16f * S, IslandType.Meta, FontStyle.Bold, ink, StringAlignment.Center);
            float tx = panelRect.Left + 367f * S;
            float ty0 = panelRect.Top + 32f * S;
            float ty1 = panelRect.Top + 80f * S;
            using (var b = new SolidBrush(A(pal.Track, alpha)))
                g.FillRectangle(b, tx - 1.6f * S, ty0, 3.2f * S, ty1 - ty0);
            float vy = ty1 - (ty1 - ty0) * level;
            if (level > 0.005f)
                using (var b = new SolidBrush(ink)) g.FillRectangle(b, tx - 1.6f * S, vy, 3.2f * S, ty1 - vy);
            using (var b = new SolidBrush(ink))
                g.FillEllipse(b, tx - 4f * S, vy - 4f * S, 8f * S, 8f * S);

            RectangleF chip = Rect(346f, 86f, 42f, 19f);
            // The chip used to print muted grey on a dark fill: unreadable. Use a paper-tinted chip
            // with the full-strength ink colour, and deepen it on hover like every other button.
            bool chipHot = hoverId == "volmute";
            float tone = (chipHot || mutedNow) ? (pal.Dark ? 0.30f : 0.17f) : (pal.Dark ? 0.18f : 0.09f);
            using (var b = new SolidBrush(A(Mix(pal.Paper, pal.Ink, tone), alpha))) FillRound(g, chip, 6f * S, b);
            DrawText(g, mutedNow ? "取消静音" : "静音", chip.X, chip.Y, chip.Width, chip.Height,
                IslandType.Meta, FontStyle.Bold, ink, StringAlignment.Center);
            AddHit("volmute", chip, delegate { ToggleMute(); });
        }

        void ButtonDisc(Graphics g, string id, float cx, float cy, float r, Palette pal, int alpha)
        {
            if (hoverId != id) return;
            float rr = r * S;
            using (var b = new SolidBrush(A(pal.Ink, 22)))
                g.FillEllipse(b, panelRect.Left + cx * S - rr, panelRect.Top + cy * S - rr, rr * 2, rr * 2);
        }

        RectangleF CircleRect(float cx, float cy, float r)
        {
            return new RectangleF(panelRect.Left + (cx - r) * S, panelRect.Top + (cy - r) * S, r * 2 * S, r * 2 * S);
        }

        void AddHit(string id, RectangleF r, Action a)
        {
            hits.Add(new Hit { Id = id, Rect = r, Action = a });
        }

        RectangleF Rect(float x, float y, float w, float h)
        {
            return new RectangleF(panelRect.Left + x * S, panelRect.Top + y * S, w * S, h * S);
        }

        static void FillRound(Graphics g, RectangleF r, float rad, Brush b)
        {
            using (GraphicsPath p = Rounded(r, rad)) g.FillPath(b, p);
        }

        void DrawLyricLine(Graphics g, string s, float x, float cy, float w, float px, FontStyle style, Color c, bool wrap)
        {
            if (string.IsNullOrEmpty(s)) return;
            Font font = Typography.FontFor(F(px, style), s);
            using (var fmt = new StringFormat(StringFormat.GenericTypographic))
            {
                fmt.Alignment = StringAlignment.Near;
                fmt.LineAlignment = StringAlignment.Center;
                using (var b = new SolidBrush(c))
                {
                    if (wrap)
                    {
                        fmt.FormatFlags &= ~StringFormatFlags.NoWrap;
                        fmt.Trimming = StringTrimming.EllipsisCharacter;
                        fmt.FormatFlags |= StringFormatFlags.LineLimit;
                        float rowH = px * S * 1.50f;
                        var box = new RectangleF(x, cy - rowH, w, rowH * 2f);
                        g.DrawString(s, font, b, box, fmt);
                    }
                    else
                    {
                        fmt.FormatFlags |= StringFormatFlags.NoWrap;
                        fmt.Trimming = StringTrimming.EllipsisCharacter;
                        g.DrawString(s, font, b, new RectangleF(x, cy - 11f * S, w, 22f * S), fmt);
                    }
                }
            }
        }

        void DrawLyrics(Graphics g, Palette pal, int alpha)
        {
            float x = panelRect.Left + 243f * S;
            float y = panelRect.Top + 32f * S;
            float w = (volumeOpen ? 96f : 151f) * S;
            float h = 76f * S;
            Color ink = A(pal.Ink, alpha);
            Color muted = A(pal.Muted, alpha);
            using (var pen = new Pen(A(pal.Outline, Math.Min(alpha, 150)), Math.Max(1f, 0.8f * S)))
                g.DrawLine(pen, panelRect.Left + 233f * S, panelRect.Top + 34f * S, panelRect.Left + 233f * S, panelRect.Top + 106f * S);

            var state = g.Save();
            g.SetClip(new RectangleF(x, y, w, h));
            if (!HasMedia || lyrics == null || lyrics.Count == 0)
            {
                string status = !HasMedia ? "暂无歌词"
                    : lyrics == null ? (LyricsService.IsFailed(lyricKey) ? "暂无歌词" : "正在获取歌词…") : "暂无歌词";
                DrawText(g, status, x + 2f * S, y + 22f * S, w - 4f * S, 22f * S, IslandType.Body, FontStyle.Regular, muted, StringAlignment.Near);
            }
            else
            {
                double clock=Position+IslandCfg.LyricOffset;
                int i = LyricsService.IndexAt(lyrics,clock);
                if (i < 0)
                {
                    lyricRow=-1;
                    lyricMoving=false;
                    DrawLyricLine(g,"前奏",x+2*S,panelRect.Top+70*S,w-4*S,IslandType.Title,FontStyle.Bold,muted,true);
                    DrawLyricLine(g,lyrics[0].Text,x+2*S,panelRect.Top+99*S,w-4*S,IslandType.Body,FontStyle.Regular,muted,false);
                    g.Restore(state);
                    return;
                }
                int tick = Environment.TickCount;
                if (i != lyricRow)
                {
                    lyricFrom = lyricRow < 0 || Math.Abs(i - lyricRow) > 1 || seeking || !Playing ? i : lyricPos;
                    lyricMotionStart = tick;
                    lyricRow = i;
                }
                float t = Math.Min(1f, unchecked((uint)(tick - lyricMotionStart)) / 145f);
                lyricMoving = !Motion.Reduced && !seeking && Playing && t < 1f && lyricFrom != i;
                lyricPos = lyricMoving ? i + (lyricFrom - i) * (1-t) * (1-t) * (1-t) : i;
                float shift = (i-lyricPos)*8f;
                for (int k=Math.Max(0,i-1); k<=Math.Min(lyrics.Count-1,i+1); ++k)
                {
                    bool current=k==i;
                    float cy=70f+(k-i)*29f+shift;
                    if (cy<38 || cy>104) continue;
                    if(current && DrawWords(g,lyrics[k],clock,x+2*S,panelRect.Top+cy*S,w-4*S,false,pal,alpha)) continue;
                    DrawLyricLine(g, current && lyrics[k].Text.Length==0 ? "间奏" : lyrics[k].Text, x+2*S, panelRect.Top+cy*S, w-4*S,
                        current ? IslandType.Title : IslandType.Body, current ? FontStyle.Bold : FontStyle.Regular,
                        current ? ink : A(pal.Muted,alpha*3/4),current);
                }
            }
            g.Restore(state);
        }

        // Daozai pages.rs cover_colors (MIT, see LICENSE-Daozai.txt).
        static readonly int[] CoverPairs={0xff5e62,0xff9966,0x56ccf2,0x2f80ed,0xa855f7,0xec4899,0x34d399,0x1078c8,0xfbbf24,0xef4444};
        string fallbackTitle;
        Color fallbackLight, fallbackDark;
        void CoverGradient(string title)
        {
            if (title==fallbackTitle) return;
            ulong h=1469598103934665603UL;
            foreach (byte b in Encoding.UTF8.GetBytes(title)) h=unchecked((h^b)*1099511628211UL);
            int i=(int)(h%5)*2;
            fallbackLight=Color.FromArgb(255,Color.FromArgb(CoverPairs[i]));
            fallbackDark=Color.FromArgb(255,Color.FromArgb(CoverPairs[i+1]));
            fallbackTitle=title;
        }

        Bitmap sampledCover;
        Color darkAlbumTone,lightAlbumTone;
        string tintTitle;
        MediaInfo paintedCard;
        Bitmap paintedOriginal,paintedThumb;
        // Sample the existing thumbnail only once, independently of the per-frame draw path.
        static Color SampleTone(Bitmap image)
        {
            if(image==null) return Color.Empty;
            long r=0,g=0,b=0,total=0;
            for(int row=0;row<7;row++)
                for(int col=0;col<7;col++)
                {
                    Color pixel=image.GetPixel((col*2+1)*image.Width/14,(row*2+1)*image.Height/14);
                    int chroma=Math.Max(pixel.R,Math.Max(pixel.G,pixel.B))-Math.Min(pixel.R,Math.Min(pixel.G,pixel.B));
                    if(pixel.A<160 || chroma<30) continue;
                    int weight=chroma*chroma;
                    total+=weight;
                    r+=pixel.R*weight;g+=pixel.G*weight;b+=pixel.B*weight;
                }
            if(total==0) return Color.Empty;
            var tone=Color.FromArgb((int)(r/total),(int)(g/total),(int)(b/total));
            return tone.GetSaturation()<.15f ? Color.Empty : tone;
        }

        Color MusicAccent(Palette pal)
        {
            if(!Appearance.Custom.IsEmpty) return Appearance.Custom;
            if(!HasMedia || pal.Alpha==1) return pal.Accent;
            var art=MediaArt();
            if(sampledCover!=art || tintTitle!=media.Title)
            {
                var tone=SampleTone(art);
                if(art==null)
                {
                    CoverGradient(media.Title);
                    tone=Mix(fallbackLight,fallbackDark,.45f);
                }
                if(tone.IsEmpty) darkAlbumTone=lightAlbumTone=Color.Empty;
                else
                {
                    float luma=(tone.R*299+tone.G*587+tone.B*114)/1000f;
                    darkAlbumTone=Mix(tone,Color.White,Math.Max(.15f,(172f-luma)/Math.Max(1f,255f-luma)));
                    lightAlbumTone=Mix(tone,Color.Black,Math.Max(.18f,(luma-95f)/Math.Max(1f,luma)));
                }
                sampledCover=art;tintTitle=media.Title;
            }
            var color=pal.Dark ? darkAlbumTone : lightAlbumTone;
            return color.IsEmpty ? pal.Accent : color;
        }

        void DrawArt(Graphics g, RectangleF r, float radius, Palette pal, int alpha)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            if(trackPhase<1)
            {
                float inset=r.Width*.085f*(1-trackPhase);
                r.Inflate(-inset,-inset);
            }
            using (GraphicsPath p = Rounded(r, radius * S))
            {
                var state = g.Save();
                g.SetClip(p, CombineMode.Intersect);
                Bitmap art = MediaArt();
                if (art!=null && trackPhase>=1 && (openT<=0 || openT>=1) && r.Width<=512)
                {
                    int left=(int)Math.Floor(r.Left),top=(int)Math.Floor(r.Top);
                    int edge=(int)Math.Ceiling(Math.Max(r.Right-left,r.Bottom-top));
                    var scaled=(openT<=0 ? smallCover : largeCover).Get(art,edge);
                    g.DrawImageUnscaled(scaled,left,top);
                }
                else if (art != null)
                {
                    float scale = Math.Max(r.Width / art.Width, r.Height / art.Height);
                    float w = art.Width * scale, h = art.Height * scale;
                    g.DrawImage(art, r.Left + (r.Width - w) / 2f, r.Top + (r.Height - h) / 2f, w, h);
                }
                else
                {
                    Color a = Mix(pal.Paper, pal.Ink, 0.16f);
                    Color b = Mix(pal.Paper, pal.Ink, 0.35f);
                    if (HasMedia && !string.IsNullOrEmpty(media.Title))
                    {
                        CoverGradient(media.Title);
                        a=A(fallbackLight,alpha); b=A(fallbackDark,alpha);
                    }
                    using (var br = new LinearGradientBrush(r, a, b, 60f)) g.FillRectangle(br, r);
                    DrawNote(g, r.Left + r.Width / 2f, r.Top + r.Height / 2f, r.Width * 0.36f, A(Color.White, Math.Min(alpha, 235)));
                }
                g.Restore(state);
            }
        }

        // The two resting sizes need one resample per cover or DPI change.
        sealed class CoverSize
        {
            Bitmap source,scaled;
            public void Clear()
            {
                if(scaled!=null) scaled.Dispose();
                source=scaled=null;
            }
            public Bitmap Get(Bitmap art,int edge)
            {
                if(source==art && scaled!=null && scaled.Width==edge) return scaled;
                Clear();
                scaled=new Bitmap(edge,edge,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(scaled))
                {
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                    float scale=edge/(float)Math.Min(art.Width,art.Height);
                    float w=art.Width*scale,h=art.Height*scale;
                    g.DrawImage(art,(edge-w)*.5f,(edge-h)*.5f,w,h);
                }
                source=art;
                return scaled;
            }
        }
        readonly CoverSize smallCover=new CoverSize(),largeCover=new CoverSize();

        Bitmap MediaArt()
        {
            if (media == null || string.IsNullOrWhiteSpace(media.Title)) return null;
            if (paintedCard==media && paintedOriginal==media.Art) return paintedThumb;
            paintedCard=media;
            paintedOriginal=media.Art;
            paintedThumb=FindThumbnail();
            return paintedThumb;
        }

        Bitmap FindThumbnail()
        {
            string key = media.TrackId;
            Bitmap b;
            if (!artCache.TryGetValue(key, out b))
            {
                // SMTC normally carries the cover. Without BetterNCM/NetEase plugin it is null,
                // so fall back to the same title lookup the lock screen uses.
                Bitmap source = media.Art;
                if (source == null) return null;
                try
                {
                    int edge = Math.Max(source.Width, source.Height);
                    float ratio = Math.Min(1f, 192f / Math.Max(1, edge));
                    b = new Bitmap(source, Math.Max(1, (int)(source.Width * ratio)), Math.Max(1, (int)(source.Height * ratio)));
                }
                catch { b = null; }
                if (b == null) return null;
                if (artCache.Count >= 9)
                {
                    string expired=artCache.Keys.First();
                    artCache[expired].Dispose();
                    artCache.Remove(expired);
                }
                artCache[key] = b;
            }
            return b;
        }

        void DrawPlay(Graphics g, float cx, float cy, float size, bool playing, Color c)
        {
            using (var b = new SolidBrush(c))
            {
                if (playing)
                {
                    float w = size * 0.19f * S, h = size * 1.0f * S;
                    float gap = size * 0.16f * S;
                    using (GraphicsPath p1 = Rounded(new RectangleF(panelRect.Left + cx * S - gap - w, panelRect.Top + cy * S - h / 2f, w, h), w / 2f))
                    using (GraphicsPath p2 = Rounded(new RectangleF(panelRect.Left + cx * S + gap, panelRect.Top + cy * S - h / 2f, w, h), w / 2f))
                    { g.FillPath(b, p1); g.FillPath(b, p2); }
                }
                else
                {
                    float s = size * S;
                    PointF[] pts = {
                        new PointF(panelRect.Left + cx * S - s * 0.32f, panelRect.Top + cy * S - s * 0.50f),
                        new PointF(panelRect.Left + cx * S - s * 0.32f, panelRect.Top + cy * S + s * 0.50f),
                        new PointF(panelRect.Left + cx * S + s * 0.56f, panelRect.Top + cy * S)
                    };
                    g.FillPolygon(b, pts);
                }
            }
        }

        void DrawSkip(Graphics g, float cx, float cy, float size, float dir, Color c)
        {
            using (var b = new SolidBrush(c))
            {
                float s = size * S;
                for (int i = -1; i <= 1; i += 2)
                {
                    float off = i * s * 0.22f * dir;
                    PointF[] pts = {
                        new PointF(panelRect.Left + cx * S + off - s * 0.30f * dir, panelRect.Top + cy * S - s * 0.50f),
                        new PointF(panelRect.Left + cx * S + off - s * 0.30f * dir, panelRect.Top + cy * S + s * 0.50f),
                        new PointF(panelRect.Left + cx * S + off + s * 0.18f * dir, panelRect.Top + cy * S)
                    };
                    g.FillPolygon(b, pts);
                }
                float barW = s * 0.16f;
                float barX = panelRect.Left + cx * S + dir * s * 0.38f - barW / 2f;
                g.FillRectangle(b, barX, panelRect.Top + cy * S - s * 0.42f, barW, s * 0.84f);
            }
        }

        void DrawSpeaker(Graphics g, float cx, float cy, float size, Color c, bool muted)
        {
            using (var b = new SolidBrush(c))
            using (var pen = new Pen(c, Math.Max(1.2f, 1.6f * S)))
            {
                float s = size * S;
                float x = panelRect.Left + cx * S - s * 0.46f;
                float y = panelRect.Top + cy * S;
                PointF[] body = {
                    new PointF(x, y - s * 0.21f), new PointF(x + s * 0.24f, y - s * 0.21f),
                    new PointF(x + s * 0.56f, y - s * 0.54f), new PointF(x + s * 0.56f, y + s * 0.54f),
                    new PointF(x + s * 0.24f, y + s * 0.22f), new PointF(x, y + s * 0.22f)
                };
                g.FillPolygon(b, body);
                if (!muted)
                {
                    // One wave only: at this size two nested arcs collapsed into a pair of chevrons.
                    using (var pen2 = new Pen(c, Math.Max(1.1f, 1.35f * S)))
                        g.DrawArc(pen2, x + s * 0.36f, y - s * 0.34f, s * 0.56f, s * 0.68f, -46f, 92f);
                }
                else
                {
                    g.DrawLine(pen, x + s * 0.60f, y - s * 0.22f, x + s * 0.95f, y + s * 0.22f);
                    g.DrawLine(pen, x + s * 0.95f, y - s * 0.22f, x + s * 0.60f, y + s * 0.22f);
                }
            }
        }

        void DrawNote(Graphics g, float cx, float cy, float size, Color c)
        {
            using (var b = new SolidBrush(c))
            using (var pen = new Pen(c, Math.Max(1.2f, size * 0.09f)))
            {
                float r = size * 0.28f;
                g.FillEllipse(b, cx - r, cy + size * 0.10f, r * 2f, r * 1.55f);
                g.DrawLine(pen, cx + r * 0.95f, cy + size * 0.10f, cx + r * 0.95f, cy - size * 0.42f);
                g.DrawLine(pen, cx + r * 0.95f, cy - size * 0.42f, cx + r * 2.05f, cy - size * 0.55f);
                g.DrawLine(pen, cx + r * 0.95f, cy - size * 0.22f, cx + r * 2.05f, cy - size * 0.35f);
            }
        }


        readonly float[] waveHistory=new float[4];
        int waveTick;
        static readonly float[] idleBars={.34f,.54f,.42f,.27f};
        volatile float lastPeak = -1;
        int readingPeak;
        void DrawWave(Graphics g, float cx, float cy, float size, Color c, int alpha)
        {
            using (var b = new SolidBrush(c))
            {
                double t = Environment.TickCount / 95.0;
                if(Playing && !Motion.Reduced && unchecked((uint)(Environment.TickCount-waveTick))>=60){
                    waveTick=Environment.TickCount;
                    float peak=lastPeak;
                    if (System.Threading.Interlocked.CompareExchange(ref readingPeak, 1, 0) == 0)
                        Task.Run(delegate
                        {
                            try { lastPeak = MasterVol.OutputPeak(); }
                            finally { System.Threading.Interlocked.Exchange(ref readingPeak, 0); }
                        });
                    for(int index=3;index>0;index--)waveHistory[index]=waveHistory[index-1];
                    waveHistory[0]=peak<0 ? (float)Math.Abs(Math.Sin(t)) : (float)Math.Sqrt(peak);
                }
                
                for (int i = 0; i < 4; i++)
                {
                    float h = Playing && !Motion.Reduced ? size * (0.18f + 0.75f * waveHistory[i]) : size * idleBars[i];
                    float w = Math.Max(1.5f, size * 0.105f);
                    float x = cx + (i - 1.5f) * size * 0.20f - w / 2f;
                    using (GraphicsPath p = Rounded(new RectangleF(x, cy - h / 2f, w, h), w / 2f)) g.FillPath(b, p);
                }
            }
        }

        static Color A(Color c, int a)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c);
        }

        static string Mmss(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) seconds = 0;
            int total = (int)Math.Floor(seconds);
            return (total / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (total % 60).ToString("00", CultureInfo.InvariantCulture);
        }

    }
}
