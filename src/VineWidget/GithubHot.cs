using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace VineWidget
{
    class GithubRepo
    {
        public string Repo;
        public string Language;
        public string Description;
        public string Url;
        public int Stars;
    }

    class GithubView
    {
        public List<GithubRepo> Items;
        public bool Loading;
        public bool Failed;
        public DateTime Updated;
        public string Error;
    }

    // GitHub 热榜 data layer for the desktop card.
    // Top list uses the high-star search; the fresh list is a rolling 30-day window
    // (never a hard-coded date). Results are cached for 30 minutes in the widget data
    // directory and a failed request keeps the last cached list readable.
    static class GithubHot
    {
        const int RefreshMinutes = 30;

        class RankState
        {
            public readonly object Sync = new object();
            public List<GithubRepo> Items = new List<GithubRepo>();
            public DateTime Updated = DateTime.MinValue;
            public DateTime LastAttempt = DateTime.MinValue;
            public bool Loading;
            public bool Failed;
            public string Error = "";
        }

        static readonly object gate = new object();
        static readonly Dictionary<string, RankState> states =
            new Dictionary<string, RankState>(StringComparer.OrdinalIgnoreCase);
        static bool loaded;
        static int revision = 1;

        public static int Revision
        {
            get { return Thread.VolatileRead(ref revision); }
        }

        internal static string RankOf(string raw)
        {
            string value = (raw ?? "").Trim().ToLowerInvariant();
            return value == "new" ? "new" : "top";
        }

        internal static string FormatStars(int stars)
        {
            int value = Math.Max(0, stars);
            if (value >= 999500) return (value / 1000000.0).ToString("0.0", CultureInfo.InvariantCulture) + "m";
            if (value >= 100000) return Math.Round(value / 1000.0).ToString("0", CultureInfo.InvariantCulture) + "k";
            if (value >= 1000) return (value / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "k";
            return value.ToString(CultureInfo.InvariantCulture);
        }

        // Responsive card metrics. The card fills its frame instead of scaling the
        // 340x312 design as one centred block, so widening or heightening it changes
        // how many rows fit without leaving empty bands around the content.
        internal static float CardScale(float width, float height)
        {
            return CardMetrics.CardScale(width, height, 340f, 312f);
        }

        internal static int LayoutRows(float bodyHeight, int itemCount, out float rowHeight)
        {
            rowHeight = 30f;
            if (itemCount <= 0) return 0;
            float available = Math.Max(28f, bodyHeight - 105f);
            int fit = Math.Max(1, (int)Math.Floor(available / 28f));
            int rows = Math.Min(Math.Min(10, fit), itemCount);
            rowHeight = Math.Min(52f, available / rows);
            return rows;
        }

        internal static string QueryFor(string rank, DateTime today)
        {
            if (RankOf(rank) == "new")
                return "stars:>50 created:>" + today.AddDays(-30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return "stars:>30000";
        }

        class ApiRepo
        {
            public string full_name { get; set; }
            public string description { get; set; }
            public string language { get; set; }
            public int stargazers_count { get; set; }
        }

        class ApiSearch
        {
            public List<ApiRepo> items { get; set; }
        }

        internal static List<GithubRepo> ParseSearchJson(string json)
        {
            List<GithubRepo> result = new List<GithubRepo>();
            if (string.IsNullOrEmpty(json)) return result;
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 1024 * 1024;
            ApiSearch search = serializer.Deserialize<ApiSearch>(json);
            if (search == null || search.items == null) return result;
            for (int i = 0; i < search.items.Count; i++)
            {
                ApiRepo row = search.items[i];
                if (row == null) continue;
                string full = (row.full_name ?? "").Trim();
                if (full.Length == 0 || full.IndexOf('/') <= 0) continue;
                string desc = CleanDescription(row.description);
                result.Add(new GithubRepo
                {
                    Repo = full,
                    Language = (row.language ?? "").Trim(),
                    Description = desc,
                    Stars = Math.Max(0, row.stargazers_count),
                    Url = "https://github.com/" + full
                });
            }
            return result;
        }

        internal static string CleanDescription(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            StringBuilder sb = new StringBuilder(value.Length);
            bool lastSpace = true;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsSurrogate(c) || c == '\uFE0E' || c == '\uFE0F' ||
                    c == '\u200D' || c == '\u20E3') continue;
                if (c == '\r' || c == '\n' || c == '\t' || c == ' ')
                {
                    if (!lastSpace) { sb.Append(' '); lastSpace = true; }
                    continue;
                }
                sb.Append(c);
                lastSpace = false;
            }
            return sb.ToString().Trim();
        }

        static string Encode(string value)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));
        }

        static string Decode(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(value)); }
            catch { return ""; }
        }

        internal static string SerializeCache(DateTime updated, IEnumerable<GithubRepo> items)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("v1");
            sb.AppendLine("updated=" + updated.ToString("o", CultureInfo.InvariantCulture));
            if (items != null)
            {
                foreach (GithubRepo item in items)
                {
                    if (item == null) continue;
                    sb.Append(item.Stars.ToString(CultureInfo.InvariantCulture)).Append('\t')
                        .Append(Encode(item.Repo)).Append('\t')
                        .Append(Encode(item.Language)).Append('\t')
                        .Append(Encode(item.Description)).Append('\n');
                }
            }
            return sb.ToString();
        }

        internal static List<GithubRepo> ParseCache(string text, out DateTime updated)
        {
            updated = DateTime.MinValue;
            List<GithubRepo> result = new List<GithubRepo>();
            if (string.IsNullOrEmpty(text)) return result;
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int start = 0;
            if (lines.Length > 0 && lines[0].Trim() == "v1") start = 1;
            if (start < lines.Length && lines[start].StartsWith("updated=", StringComparison.OrdinalIgnoreCase))
            {
                DateTime parsed;
                if (DateTime.TryParse(lines[start].Substring(8).Trim(), CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out parsed)) updated = parsed;
                start++;
            }
            for (int i = start; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                string[] parts = line.Split('\t');
                if (parts.Length < 4) continue;
                int stars;
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out stars);
                string repo = Decode(parts[1]).Trim();
                if (repo.Length == 0) continue;
                result.Add(new GithubRepo
                {
                    Repo = repo,
                    Stars = Math.Max(0, stars),
                    Language = Decode(parts[2]).Trim(),
                    Description = Decode(parts[3]).Trim(),
                    Url = "https://github.com/" + repo
                });
            }
            return result;
        }

        static string CachePath(string rank)
        {
            return Path.Combine(Config.DataDir, "github-hot-" + rank + ".cache");
        }

        static void ReadCache(string rank, RankState state)
        {
            try
            {
                string path = CachePath(rank);
                if (!File.Exists(path)) return;
                DateTime updated;
                List<GithubRepo> items = ParseCache(File.ReadAllText(path, Encoding.UTF8), out updated);
                if (items.Count == 0) return;
                state.Items = items;
                state.Updated = updated == DateTime.MinValue ? DateTime.Now : updated;
            }
            catch (Exception ex)
            {
                Config.Log("GITHUB cache read " + rank + ": " + ex.Message);
            }
        }

        static void WriteCache(string rank, RankState state)
        {
            try
            {
                Directory.CreateDirectory(Config.DataDir);
                File.WriteAllText(CachePath(rank), SerializeCache(state.Updated, state.Items),
                    new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Config.Log("GITHUB cache write " + rank + ": " + ex.Message);
            }
        }

        static RankState State(string rank)
        {
            string key = RankOf(rank);
            lock (gate)
            {
                if (!loaded)
                {
                    loaded = true;
                    string[] ranks = { "top", "new" };
                    for (int i = 0; i < ranks.Length; i++)
                    {
                        RankState state = new RankState();
                        states[ranks[i]] = state;
                        string cacheRank=ranks[i];
                        state.Loading=true;
                        ThreadPool.QueueUserWorkItem(delegate {
                            var cached=new RankState();
                            ReadCache(cacheRank,cached);
                            lock(state.Sync) {
                                state.Items=cached.Items;
                                state.Updated=cached.Updated;
                                state.Loading=false;
                            }
                            Interlocked.Increment(ref revision);
                        });
                    }
                }
                return states[key];
            }
        }

        public static void Ensure(string rank)
        {
            if (VineDock.GameMode.On) return;
            string key = RankOf(rank);
            RankState state = State(key);
            bool start = false;
            lock (state.Sync)
            {
                if (state.Loading) return;
                DateTime now = DateTime.Now;
                bool fresh = state.Items.Count > 0 && state.Updated != DateTime.MinValue &&
                    (now - state.Updated).TotalMinutes < RefreshMinutes;
                if (fresh) return;
                if (state.LastAttempt != DateTime.MinValue &&
                    (now - state.LastAttempt).TotalSeconds < 60) return;
                state.Loading = true;
                start = true;
            }
            if (start)
            {
                Interlocked.Increment(ref revision);
                ThreadPool.QueueUserWorkItem(delegate { FetchWorker(key); });
            }
        }

        public static void Refresh(string rank)
        {
            if (VineDock.GameMode.On) return;
            string key = RankOf(rank);
            RankState state = State(key);
            lock (state.Sync)
            {
                if (state.Loading || Cooldown(state,DateTime.Now)>0) return;
                state.Loading = true;
                state.Failed = false;
                state.Error = "";
                state.LastAttempt = DateTime.MinValue;
            }
            Interlocked.Increment(ref revision);
            ThreadPool.QueueUserWorkItem(delegate { FetchWorker(key); });
        }

        static int Cooldown(RankState state,DateTime now)
        {
            if(state.LastAttempt==DateTime.MinValue || now<state.LastAttempt) return 0;
            return Math.Max(0,(int)Math.Ceiling((state.Failed?60:10)-(now-state.LastAttempt).TotalSeconds));
        }
        public static int WaitSeconds(string rank)
        {
            var state=State(rank);
            lock(state.Sync) return Cooldown(state,DateTime.Now);
        }

        public static bool IsLoading(string rank)
        {
            RankState state = State(rank);
            lock (state.Sync) return state.Loading;
        }

        public static GithubView View(string rank)
        {
            RankState state = State(rank);
            lock (state.Sync)
            {
                return new GithubView
                {
                    Items = new List<GithubRepo>(state.Items),
                    Loading = state.Loading,
                    Failed = state.Failed,
                    Updated = state.Updated,
                    Error = state.Error
                };
            }
        }

        public static List<GithubRepo> Snapshot(string rank)
        {
            RankState state = State(rank);
            lock (state.Sync) return new List<GithubRepo>(state.Items);
        }

        static void FetchWorker(string rank)
        {
            List<GithubRepo> items = null;
            string error = null;
            try
            {
                string query = QueryFor(rank, DateTime.Now);
                string url = "https://api.github.com/search/repositories?q=" + Uri.EscapeDataString(query) +
                    "&sort=stars&order=desc&per_page=10";
                VineDock.RuntimeStats.Network();
                Config.Log("GITHUB fetch " + rank + " " + url);
                string json = FetchUrl(url);
                items = ParseSearchJson(json);
                if (items.Count == 0) throw new Exception("empty result");
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Config.Log("GITHUB fetch " + rank + " failed: " + ex.Message);
            }
            RankState state = State(rank);
            lock (state.Sync)
            {
                state.Loading = false;
                state.LastAttempt = DateTime.Now;
                if (items != null && items.Count > 0)
                {
                    state.Items = items;
                    state.Updated = DateTime.Now;
                    state.Failed = false;
                    state.Error = "";

                }
                else
                {
                    state.Failed = true;
                    state.Error = error ?? "网络不可用";
                }
            }
            Interlocked.Increment(ref revision);
            if(items!=null && items.Count>0) WriteCache(rank,state);
        }

        static string FetchUrl(string url)
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(ServicePointManager.SecurityProtocol | (SecurityProtocolType)3072); }
            catch { }
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "VineDock-GitHubHotWidget/2.6.0";
            request.Accept = "application/vnd.github+json";
            request.Timeout = 9000;
            request.ReadWriteTimeout = 9000;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }
    }

    partial class WidgetBoard
    {
        internal const int GithubItemBase = 8600;
        internal const int GithubTabTop = 8700;
        internal const int GithubTabNew = 8701;
        internal const int GithubRefresh = 8702;

        List<GithubRepo> githubPainted = new List<GithubRepo>();
        int githubOffset, githubPage;
        string githubRank="";
        internal static int LimitOffset(int offset,int total,int page)
        {
            return Math.Max(0,Math.Min(offset,total-Math.Max(1,page)));
        }
        internal void ScrollGithub(int delta)
        {
            githubOffset=LimitOffset(githubOffset+delta,githubPainted.Count,githubPage);
        }
        internal GithubRepo PaintedRepo(int id)
        {
            int idx=id-GithubItemBase;
            return idx>=0 && idx<githubPainted.Count ? githubPainted[idx] : null;
        }
        internal static void OpenGithub(GithubRepo repo)
        {
            if(repo==null || string.IsNullOrWhiteSpace(repo.Repo) ||
                !System.Text.RegularExpressions.Regex.IsMatch(repo.Repo,@"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$")) return;
            try { VineDock.ShellOpen.Open("https://github.com/"+repo.Repo); }
            catch(Exception ex) { Config.Log("GITHUB open failed: "+ex.Message); }
        }
        static string GithubStatus(GithubView view)
        {
            if (view.Loading && view.Items.Count == 0) return "更新中…";
            if (view.Failed && view.Items.Count > 0)
                return "离线 · " + view.Updated.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (view.Items.Count > 0)
                return (view.Loading ? "更新中 · " : "") + view.Updated.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (view.Failed) return "获取失败";
            return "加载中…";
        }

        static Color GithubLanguageColor(string language)
        {
            switch ((language ?? "").ToLowerInvariant())
            {
                case "c#": return Color.FromArgb(23, 134, 0);
                case "c++": return Color.FromArgb(243, 75, 125);
                case "c": return Color.FromArgb(85, 85, 85);
                case "python": return Color.FromArgb(53, 114, 165);
                case "javascript": return Color.FromArgb(241, 224, 90);
                case "typescript": return Color.FromArgb(49, 120, 198);
                case "rust": return Color.FromArgb(222, 165, 132);
                case "go": return Color.FromArgb(0, 173, 216);
                case "java": return Color.FromArgb(176, 114, 25);
                case "kotlin": return Color.FromArgb(169, 123, 255);
                case "swift": return Color.FromArgb(240, 81, 56);
                case "php": return Color.FromArgb(79, 93, 149);
                case "ruby": return Color.FromArgb(112, 21, 22);
                case "vue": return Color.FromArgb(65, 184, 131);
                case "html": return Color.FromArgb(227, 76, 38);
                case "css": return Color.FromArgb(86, 61, 124);
                case "shell": return Color.FromArgb(137, 224, 81);
                default: return Color.FromArgb(150, 156, 166);
            }
        }

        static void GithubRefreshGlyph(Graphics g, RectangleF box, Color color)
        {
            float size = Math.Min(box.Width, box.Height) * 0.52f;
            float x = box.X + (box.Width - size) / 2f;
            float y = box.Y + (box.Height - size) / 2f;
            using (Pen pen = new Pen(color, 1.5f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawArc(pen, x, y, size, size, -55f, 295f);
                float cx = x + size / 2f, cy = y + size / 2f;
                double rad = -55.0 * Math.PI / 180.0;
                float ex = cx + (float)Math.Cos(rad) * size / 2f;
                float ey = cy + (float)Math.Sin(rad) * size / 2f;
                g.DrawLine(pen, ex, ey, ex - 3.6f, ey - 0.6f);
                g.DrawLine(pen, ex, ey, ex - 0.2f, ey + 3.6f);
            }
        }

        void DrawGithubHot(Graphics g, RectangleF r, ThemePalette theme)
        {
            string rank = Config.GithubRank;
            GithubHot.Ensure(rank);
            GithubView view = GithubHot.View(rank);
            float inset = 18f;
            float tabsTop = 64f;
            float tabsW = 152f;
            float tabsH = 24f;
            RectangleF bar = new RectangleF(inset, tabsTop, tabsW, tabsH);
            using (SolidBrush track = new SolidBrush(Color.FromArgb(theme.Light ? 26 : 34, theme.Text)))
                Ink.FillRound(g, track, bar, tabsH / 2f);
            float half = (bar.Width - 4f) / 2f;
            RectangleF left = new RectangleF(bar.X + 2f, bar.Y + 2f, half, tabsH - 4f);
            RectangleF right = new RectangleF(bar.X + 2f + half, bar.Y + 2f, half, tabsH - 4f);
            bool topSelected = rank == "top";
            RectangleF selected = topSelected ? left : right;
            Color selFill = theme.Id == "invisible"
                ? Color.FromArgb(215, 255, 255, 255)
                : Color.FromArgb(theme.Light ? 238 : 58, theme.Accent);
            using (SolidBrush fill = new SolidBrush(selFill)) Ink.FillRound(g, fill, selected, (tabsH - 4f) / 2f);
            Color selInk = theme.Id == "invisible" ? Color.FromArgb(20, 35, 45) : theme.Text;
            Ink.Text(g, "总榜", Typo.UI(9.2f, topSelected ? FontStyle.Bold : FontStyle.Regular),
                topSelected ? selInk : theme.Muted, left, StringAlignment.Center, StringAlignment.Center);
            Ink.Text(g, "30天新项目", Typo.UI(9.2f, topSelected ? FontStyle.Regular : FontStyle.Bold),
                topSelected ? theme.Muted : selInk, right, StringAlignment.Center, StringAlignment.Center);
            actionHits.Add(new ActionHit { Id = GithubTabTop, Rect = new RectangleF(bar.X, bar.Y, bar.Width / 2f, bar.Height) });
            actionHits.Add(new ActionHit { Id = GithubTabNew, Rect = new RectangleF(bar.X + bar.Width / 2f, bar.Y, bar.Width / 2f, bar.Height) });

            float refreshX = r.Width - inset - 22f;
            RectangleF refreshRect = new RectangleF(refreshX, tabsTop + 1f, 22f, 22f);
            if (hoverAction == GithubRefresh)
                using (SolidBrush hover = new SolidBrush(theme.Track)) Ink.FillRound(g, hover, refreshRect, 11f);
            GithubRefreshGlyph(g, refreshRect, view.Loading ? theme.Accent : theme.Muted);
            actionHits.Add(new ActionHit { Id = GithubRefresh, Rect = refreshRect });

            int wait=GithubHot.WaitSeconds(rank);
            string status = wait>0 && !view.Loading ? (view.Failed?"重试 ":"刷新 ")+wait+"s" : GithubStatus(view);
            float statusX = bar.Right + 6f;
            float statusW = Math.Max(0f, refreshRect.X - statusX - 4f);
            if (status.Length > 0 && statusW > 24f)
                Ink.Text(g, status, Typo.UI(8.2f, FontStyle.Regular), theme.Muted,
                    new RectangleF(statusX, tabsTop, statusW, tabsH),
                    StringAlignment.Far, StringAlignment.Center);

            float listTop = 95f;
            float rowH = 30f;
            int maxRows = view.Items.Count > 0 ? GithubHot.LayoutRows(r.Height, view.Items.Count, out rowH) : 1;
            if(githubRank!=rank) { githubRank=rank; githubOffset=0; }
            githubPainted=view.Items;
            githubPage=maxRows;
            githubOffset=LimitOffset(githubOffset,view.Items.Count,maxRows);
            int count = Math.Min(maxRows, view.Items.Count);
            if(view.Items.Count>count) {
                float track=count*rowH, thumb=Math.Max(8f,track*count/view.Items.Count);
                using(var brush=new SolidBrush(Color.FromArgb(145,theme.Muted)))
                    Ink.FillRound(g,brush,new RectangleF(r.Width-8f,listTop+track*githubOffset/view.Items.Count,3f,thumb),1.5f);
            }
            if (count == 0)
            {
                string message = view.Loading ? "正在获取 GitHub 热榜…" :
                    (view.Failed ? "获取失败 · 点右上角刷新重试" : "正在加载…");
                Ink.Text(g, message, Typo.UI(10f, FontStyle.Regular), theme.Muted,
                    new RectangleF(inset, listTop + 42f, r.Width - inset * 2f, 26f),
                    StringAlignment.Center, StringAlignment.Center);
                return;
            }

            Font repoFont = Typo.UI(10f, FontStyle.Bold);
            Font descFont = Typo.UI(8.5f, FontStyle.Regular);
            Font starFont = Typo.UI(8.6f, FontStyle.Regular);
            Font rankFont = Typo.UI(9f, FontStyle.Bold);
            Font rankPlain = Typo.UI(9f, FontStyle.Regular);
            float textX = inset + 22f;
            // Size the star column from the widest visible label so 3-digit k values and
            // larger theme fonts never get ellipsized at the right edge.
            float starW = 46f;
            for (int i = 0; i < count; i++)
            {
                string label = "★ " + GithubHot.FormatStars(view.Items[githubOffset + i].Stars);
                float need = MeasureLogical(label, starFont) + 8f;
                if (need > starW) starW = need;
            }
            if (starW > 84f) starW = 84f;
            float starX = r.Width - inset - starW - 2f;
            for (int i = 0; i < count; i++)
            {
                int index=githubOffset+i;
                GithubRepo item = view.Items[index];
                int actionId = GithubItemBase + index;
                RectangleF row = new RectangleF(10f, listTop + i * rowH, r.Width - 20f, rowH - 1.5f);
                if (hoverAction == actionId)
                    using (SolidBrush hover = new SolidBrush(Color.FromArgb(theme.Light ? 18 : 26, theme.Text)))
                        Ink.FillRound(g, hover, row, 8f);
                float lineTop = row.Y + (rowH - 27f) / 2f;
                Ink.Text(g, (index + 1).ToString(CultureInfo.InvariantCulture),
                    index == 0 ? rankFont : rankPlain, index == 0 ? theme.Green : theme.Muted,
                    new RectangleF(inset, row.Y, 18f, rowH),
                    StringAlignment.Near, StringAlignment.Center);
                string repoText = FitText(item.Repo, repoFont, Math.Max(40f, starX - textX - 8f));
                Ink.Text(g, repoText, repoFont, theme.Text,
                    new RectangleF(textX, lineTop - 2f, Math.Max(20f, starX - textX - 6f), 18f),
                    StringAlignment.Near, StringAlignment.Center);
                Ink.Text(g, "★ " + GithubHot.FormatStars(item.Stars), starFont, theme.Muted,
                    new RectangleF(starX, lineTop - 2f, starW, 18f),
                    StringAlignment.Far, StringAlignment.Center);
                string language = item.Language ?? "";
                float descX = textX;
                if (language.Length > 0)
                {
                    using (SolidBrush dot = new SolidBrush(GithubLanguageColor(language)))
                        g.FillEllipse(dot, textX, lineTop + 17f, 5f, 5f);
                    descX = textX + 9f;
                }
                string desc = GithubHot.CleanDescription(item.Description ?? "");
                string line = language.Length > 0
                    ? (desc.Length > 0 ? language + " · " + desc : language)
                    : (desc.Length > 0 ? desc : "暂无简介");
                string shortLine = FitText(line, descFont, Math.Max(40f, r.Width - inset - descX));
                Ink.Text(g, shortLine, descFont, theme.Muted,
                    new RectangleF(descX, lineTop + 12f, Math.Max(20f, r.Width - inset - descX), 15f),
                    StringAlignment.Near, StringAlignment.Center);
                actionHits.Add(new ActionHit { Id = actionId, Rect = new RectangleF(row.X, row.Y, row.Width, rowH) });
            }
        }
    }
}