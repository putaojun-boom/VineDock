// VineDock 4.0-style "Now Playing" card: artwork, title, progress, two lyric lines,
// transport, volume and the current output device, on the same light glass as Control Center.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    sealed class NowPlayingPanel : Form
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public struct POINT { public int X, Y; }

        const int DW = 372, DH = 286;
        static readonly Color Ink = Palette.TextPrimary;
        static readonly Color Sub = Palette.TextSecondary;
        static readonly Color Pink = Color.FromArgb(255, 58, 92);
        static readonly Color Accent = Palette.Accent;

        readonly float s;
        readonly Dictionary<string, Rectangle> hits = new Dictionary<string, Rectangle>();
        readonly Rectangle rVol;

        Bitmap backdrop;
        Timer tick;
        int openedAt, beat;
        bool closing, downWas, escWas, primed;
        bool draggingVol;
        string hover = "";

        MediaInfo media;
        string shownKey = "";
        int lyricGeneration = Lyrics.Generation;
        double posAt;
        int posTick;
        bool posPlaying;
        double volume = -1;
        string device = "";
        Lyrics.Track lyrics;
        int lyricRepaint;
        double fallbackPos;
        int lastHeartTick;
        bool witnessedStart, firstPoll = true;

        Font fTitle, fSub, fLyr1, fLyr2, fDev, fLink;

        public NowPlayingPanel(Point anchor)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            try { AutoScaleMode = AutoScaleMode.None; } catch { }

            s = Math.Max(1f, Dpi.Of(new Rectangle(anchor, new Size(1, 1))));
            Size = new Size(V(DW), V(DH));

            Rectangle area = Screen.FromPoint(anchor).WorkingArea;
            int x = anchor.X - Width / 2;
            if (x < area.Left) x = area.Left;
            if (x + Width > area.Right) x = area.Right - Width;
            int y = anchor.Y + V(6);
            if (y + Height > area.Bottom - V(4)) y = Math.Max(area.Top, area.Bottom - Height - V(4));
            Location = new Point(x, y);

            fTitle = Typography.Text(15f, Weight.Semibold);
            fSub = Typography.Text(9.6f);
            fLyr1 = Typography.Text(10.4f, Weight.Medium);
            fLyr2 = Typography.Text(9.4f);
            fDev = Typography.Text(9.4f);
            fLink = Typography.Text(9.4f, Weight.Medium);

            hits["play"] = R(172, 196, 52, 52);
            hits["prev"] = R(136, 210, 28, 28);
            hits["next"] = R(232, 210, 28, 28);
            rVol = R(300, 212, 58, 20);
            hits["vol"] = rVol;
            hits["device"] = R(18, 252, 336, 30);

            CaptureBackdrop();
            openedAt = Environment.TickCount;
            tick = new Timer { Interval = 33 };
            tick.Tick += (o, e) => Heartbeat();
            tick.Start();
            Shown+=delegate{PollMedia(true);PollSlow();};
        }

        int V(float px) { return (int)Math.Round(px * s); }
        Rectangle R(float x, float y, float w, float h) { return new Rectangle(V(x), V(y), V(w), V(h)); }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x80; return cp; }
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }

        void CaptureBackdrop()
        {
            try
            {
                Rectangle b = Bounds;
                if (b.Width <= 0 || b.Height <= 0) return;
                Rectangle cap = Rectangle.Intersect(Rectangle.Inflate(b, 60, 60), SystemInformation.VirtualScreen);
                if (cap.Width <= 0 || cap.Height <= 0) return;
                using (var shot = new Bitmap(cap.Width, cap.Height, PixelFormat.Format32bppPArgb))
                {
                    using (Graphics g = Graphics.FromImage(shot)) g.CopyFromScreen(cap.Location, Point.Empty, cap.Size);
                    using (Bitmap blur = GlassPanel.BlurBitmap(shot, 26))
                    {
                        if (backdrop != null) backdrop.Dispose();
                        backdrop = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(backdrop))
                            g.DrawImage(blur, new Rectangle(0, 0, b.Width, b.Height), new Rectangle(b.Left - cap.Left, b.Top - cap.Top, b.Width, b.Height), GraphicsUnit.Pixel);
                    }
                }
            }
            catch { }
        }

        bool mediaBusy,deviceBusy;
        async void PollMedia(bool force)
        {
            if (lyricGeneration != Lyrics.Generation)
            {
                lyricGeneration = Lyrics.Generation;
                lyrics = null; lyricRepaint = 1; Invalidate();
            }
            if(mediaBusy || !IsHandleCreated || closing)return;
            mediaBusy=true;
            MediaInfo m=null;
            Lyrics.Track cached=null;
            try {
                await System.Threading.Tasks.Task.Run(delegate {
                    m=MediaFeed.Poll();
                    if(m!=null)cached=Lyrics.Peek(m.Title,m.Artist);
                });
            } catch {return;}finally{mediaBusy=false;}
            if(IsDisposed || closing || !IsHandleCreated || !MediaFeed.AllowsCard(m))return;
            if (m != null)
            {
                string key = (m.Source??"")+"\u0001"+LyricsService.Key(m.Title,m.Artist,m.SongId);
                if (force || key != shownKey || m.Playing != posPlaying || Math.Abs(m.Position - posAt) > 1.2)
                {
                    media = m;
                    posAt = m.Position;
                    posTick = Environment.TickCount;
                    posPlaying = m.Playing;
                    if (key != shownKey)
                    {
                        shownKey = key;
                        witnessedStart = !firstPoll;
                        fallbackPos = 0;
                        lastHeartTick = Environment.TickCount;
                        lyrics = cached;
                        int requestGeneration = lyricGeneration;
                        if (lyrics == null) Lyrics.Fetch(m.Title, m.Artist, () => { try { BeginInvoke(new Action(() => { if (requestGeneration != Lyrics.Generation || shownKey != key) return; if (media != null) lyrics = Lyrics.Peek(media.Title, media.Artist); lyricRepaint = 1; Invalidate(); })); } catch { } });
                    }
                    firstPoll = false;
                    Invalidate();
                }
                else if (m.Art != null && media != null && media.Art == null) { media = m; Invalidate(); }
            }
        }

        async void PollSlow()
        {
            if(deviceBusy || !IsHandleCreated || closing)return;
            deviceBusy=true;
            double v=-1;
            string d=null;
            try{
                await System.Threading.Tasks.Task.Run(delegate {
                    try{v=Audio.Volume;}catch{}
                    try{DeviceFeed.AudioOutputs(out d);}catch{}
                });
            }finally{deviceBusy=false;}
            if(IsDisposed || closing)return;
            if(v>=0 && !draggingVol)volume=v;
            device=d??"";
            Invalidate();
        }

        double EffectivePos()
        {
            double d = media != null ? media.Duration : 0;
            if (d > 0)
            {
                double p = posAt + (posPlaying ? unchecked(Environment.TickCount - posTick) / 1000.0 : 0);
                return Math.Min(p, d);
            }
            double fd = lyrics != null ? lyrics.Duration : 0;
            return fd > 0 && witnessedStart ? Math.Min(fallbackPos, fd) : 0;
        }

        void Heartbeat()
        {
            beat++;
            int now = Environment.TickCount;
            if (posPlaying && (media == null || media.Duration <= 0)) fallbackPos += Math.Max(0, unchecked(now - lastHeartTick)) / 1000.0;
            lastHeartTick = now;
            if (closing) return;
            PollInput();
            if (beat % 3 == 0 && MediaFeed.Reconcile()) Invalidate();
            if (beat % 8 == 0) PollMedia(false);
            if (beat % 48 == 1) PollSlow();
            if (lyricRepaint > 0 && --lyricRepaint == 0) Invalidate();
            if (posPlaying) Invalidate();
        }

        bool CanPrev() { return media != null && media.Supports(MusicAction.Previous); }
        bool CanNext() { return media != null && media.Supports(MusicAction.Next); }
        bool CanPlay() { return media != null && (media.Supports(MusicAction.Play) || media.Supports(MusicAction.Pause)); }

        void PollInput()
        {
            POINT pt; GetCursorPos(out pt);
            Point screen = new Point(pt.X, pt.Y);
            bool esc = (GetAsyncKeyState(0x1B) & 0x8000) != 0;
            if (esc && !escWas) { ClosePanel(); return; }
            escWas = esc;

            bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0;
            // Same edge rule as the display sheet: keeping the previous frame's state stops one press from
            // toggling play/pause on every 33 ms tick.
            bool edge = down && !downWas;
            if (!primed) { primed = true; edge = false; escWas = esc; }
            downWas = down;
            if (edge && unchecked(Environment.TickCount - openedAt) > 320)
            {
                if (!Bounds.Contains(screen)) { ClosePanel(); return; }
                Point p = PointToClient(screen);
                if (hits["play"].Contains(p))
                {
                    if (!CanPlay()) return;
                    bool shown = MediaFeed.DisplayPlayingFor(media);
                    try { MediaFeed.TogglePlayPause(media == null ? null : media.Source, shown); } catch { }
                    posTick = Environment.TickCount;
                    posPlaying = MediaFeed.DisplayPlayingFor(media);
                    Invalidate();
                }
                else if (hits["prev"].Contains(p)) { if (CanPrev()) { try { MediaFeed.Previous(); } catch { } } }
                else if (hits["next"].Contains(p)) { if (CanNext()) { try { MediaFeed.Next(); } catch { } } }
                else if (hits["device"].Contains(p)) { ClosePanel(); TopBar.ShowPanel("sound"); return; }
                else if (rVol.Contains(p)) { draggingVol = true; SetVol(p.X); }
            }
            if (!down) draggingVol = false;
            else if (draggingVol) SetVol(PointToClient(screen).X);

            string old = hover;
            hover = "";
            if (Bounds.Contains(screen))
            {
                Point p = PointToClient(screen);
                foreach (var kv in hits)
                {
                    if (kv.Key == "prev" && !CanPrev()) continue;
                    if (kv.Key == "next" && !CanNext()) continue;
                    if (kv.Key == "play" && !CanPlay()) continue;
                    if (kv.Value.Contains(p)) { hover = kv.Key; break; }
                }
            }
            if (hover != old) Invalidate();
        }

        void SetVol(int x)
        {
            double v = (x - rVol.Left) / (double)Math.Max(1, rVol.Width);
            v = Math.Max(0, Math.Min(1, v));
            try { Audio.Volume = (float)v; if (Audio.Muted) Audio.Muted = false; } catch { }
            volume = v;
            Invalidate();
        }

        public void ClosePanel()
        {
            if (closing) return;
            closing = true;
            try { tick.Stop(); tick.Dispose(); } catch { }
            Close();
        }

        // ------------------------------------------------------------------ paint

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            PaintGlass(g);
            PaintHead(g);
            PaintProgress(g);
            PaintLyrics(g);
            PaintTransport(g);
            PaintDevice(g);
        }

        void PaintGlass(Graphics g)
        {
            RectangleF full = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (GraphicsPath outer = SetUi.Round(full, V(24)))
            {
                GraphicsState st = g.Save();
                g.SetClip(outer, CombineMode.Replace);
                using (var b = new SolidBrush(Palette.Alpha(Palette.SurfaceLight, 238))) g.FillRectangle(b, ClientRectangle);
                if (backdrop != null) g.DrawImage(backdrop, ClientRectangle);
                using (var t = new SolidBrush(Palette.Alpha(Palette.SurfaceLight, 212))) g.FillRectangle(t, ClientRectangle);
                using (var sheen = new LinearGradientBrush(new Rectangle(0, 0, Width, Math.Max(1, V(120))), Color.FromArgb(54, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    g.FillRectangle(sheen, 0, 0, Width, V(120));
                g.Restore(st);
                using (var pen = new Pen(Color.FromArgb(135, 255, 255, 255), 1f)) g.DrawPath(pen, outer);
            }
        }

        void Txt(Graphics g, string text, Font f, Rectangle rc, Color c, int align)
        {
            TextFormatFlags fl = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (align == 1) fl |= TextFormatFlags.HorizontalCenter;
            else if (align == 2) fl |= TextFormatFlags.Right;
            TextRenderer.DrawText(g, text, f, rc, c, fl);
        }

        internal static string AppName(string src)
        {
            string s = (src ?? "").ToLowerInvariant();
            if (s.Contains("cloudmusic") || s.Contains("netease") || s.Contains("网易云")) return "网易云音乐";
            if (s.Contains("qqmusic")) return "QQ音乐";
            if (s.Contains("kugou")) return "酷狗音乐";
            if (s.Contains("kwmusic") || s.Contains("kuwo")) return "酷我音乐";
            if (s.Contains("spotify")) return "Spotify";
            if (s.Contains("douyin") || s.Contains("aweme")) return "抖音";
            if (s.Contains("foobar")) return "foobar2000";
            if (s.Contains("aimp")) return "AIMP";
            return src ?? "";
        }

        void DrawNote(Graphics g, Rectangle art)
        {
            float u = art.Width / 86f;
            float cx = art.X + art.Width / 2f, cy = art.Y + art.Height / 2f;
            using (var pen = new Pen(Color.FromArgb(240, 255, 255, 255), Math.Max(1.8f, 2.6f * u)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, cx - 8 * u, cy - 20 * u, cx - 8 * u, cy + 8 * u);
                g.DrawLine(pen, cx + 12 * u, cy - 24 * u, cx + 12 * u, cy + 4 * u);
                g.DrawLine(pen, cx - 8 * u, cy - 20 * u, cx + 12 * u, cy - 24 * u);
            }
            using (var b = new SolidBrush(Color.FromArgb(240, 255, 255, 255)))
            {
                g.FillEllipse(b, cx - 14 * u, cy + 4 * u, 12 * u, 9 * u);
                g.FillEllipse(b, cx + 6 * u, cy, 12 * u, 9 * u);
            }
        }

        void PaintHead(Graphics g)
        {
            Rectangle art = R(18, 18, 86, 86);
            using (GraphicsPath ap = SetUi.Round(art, V(14)))
            {
                GraphicsState st = g.Save();
                g.SetClip(ap, CombineMode.Replace);
                if (media != null && media.Art != null) g.DrawImage(media.Art, art);
                else
                {
                    using (var b = new LinearGradientBrush(art, Color.FromArgb(245, 69, 92), Color.FromArgb(206, 30, 58), 55f)) g.FillRectangle(b, art);
                    DrawNote(g, art);
                }
                g.Restore(st);
            }

            string title = media != null && !string.IsNullOrEmpty(media.Title) ? media.Title : "未在播放";
            string artist = media != null ? (media.Artist ?? "") : "";
            string src = media != null ? AppName(media.Source) : "";
            string sub = string.IsNullOrEmpty(artist) ? src : (string.IsNullOrEmpty(src) ? artist : artist + " · " + src);
            Txt(g, title, fTitle, R(118, 22, 238, 26), Ink, 0);
            Txt(g, sub, fSub, R(118, 50, 238, 18), Sub, 0);
        }

        void PaintProgress(Graphics g)
        {
            Rectangle track = R(18, 118, 336, 5);
            using (var bg = new SolidBrush(Color.FromArgb(34, 0, 0, 0))) g.FillPath(bg, SetUi.Round(track, V(3)));
            double dur = media != null && media.Duration > 0 ? media.Duration : (witnessedStart && lyrics != null ? lyrics.Duration : 0);
            double pos = EffectivePos();
            double frac = dur > 0 ? Math.Max(0, Math.Min(1, pos / dur)) : 0;
            if (frac <= 0) return;
            int w = Math.Max(V(6), (int)Math.Round(track.Width * frac));
            using (var fg = new SolidBrush(Pink)) g.FillPath(fg, SetUi.Round(new Rectangle(track.X, track.Y, w, track.Height), V(3)));
        }

        void PaintLyrics(Graphics g)
        {
            if (lyrics == null || lyrics.Line == null || lyrics.Line.Length == 0) return;
            Rectangle card = R(18, 134, 336, 54);
            using (GraphicsPath p = SetUi.Round(card, V(12)))
            {
                using (var b = new SolidBrush(Color.FromArgb(116, 255, 255, 255))) g.FillPath(b, p);
            }
            int i = lyrics.IndexAt(EffectivePos());
            if (i < 0) i = 0;
            if (media != null && media.Duration <= 0 && !witnessedStart) i = 0; // opened mid-song with no clock: show the opening lines
            Txt(g, lyrics.Line[i], fLyr1, new Rectangle(card.X + V(14), card.Y + V(4), card.Width - V(28), V(24)), Pink, 0);
            if (i + 1 < lyrics.Line.Length)
                Txt(g, lyrics.Line[i + 1], fLyr2, new Rectangle(card.X + V(14), card.Y + V(27), card.Width - V(28), V(22)), Color.FromArgb(160, 70, 72, 80), 0);
        }

        void PaintTransport(Graphics g)
        {
            Color grey = Color.FromArgb(92, 94, 102);
            CcGlyphs.Draw(g, "backward", V(150), V(224), V(20) / 24f, CanPrev() ? grey : Color.FromArgb(50, 94, 102));
            Rectangle pb = hits["play"];
            using (var b = new SolidBrush(CanPlay() ? Pink : grey)) g.FillEllipse(b, pb);
            CcGlyphs.Draw(g, MediaFeed.DisplayPlayingFor(media) ? "pause" : "play", pb.X + pb.Width / 2f, pb.Y + pb.Height / 2f, V(20) / 24f, Color.White);
            CcGlyphs.Draw(g, "forward", V(246), V(224), V(20) / 24f, CanNext() ? grey : Color.FromArgb(50, 94, 102));

            CcGlyphs.Draw(g, "speaker", V(284), V(222), V(14) / 24f, Color.FromArgb(110, 112, 120));
            Rectangle vt = new Rectangle(rVol.X, rVol.Y + rVol.Height / 2 - V(2), rVol.Width, V(4));
            using (var b = new SolidBrush(Color.FromArgb(36, 0, 0, 0))) g.FillPath(b, SetUi.Round(vt, V(2)));
            double v = volume < 0 ? 0.5 : volume;
            int vw = Math.Max(V(4), (int)Math.Round(vt.Width * v));
            using (var b = new SolidBrush(Accent)) g.FillPath(b, SetUi.Round(new Rectangle(vt.X, vt.Y, vw, vt.Height), V(2)));
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, vt.X + vw - V(5), vt.Y - V(3), V(10), V(10));
            using (var pen = new Pen(Color.FromArgb(60, 0, 0, 0))) g.DrawEllipse(pen, vt.X + vw - V(5), vt.Y - V(3), V(10), V(10));
        }

        void PaintDevice(Graphics g)
        {
            Rectangle row = hits["device"];
            bool hot = hover == "device";
            using (GraphicsPath p = SetUi.Round(new RectangleF(row.X + 0.5f, row.Y + 0.5f, row.Width - 1, row.Height - 1), V(10)))
            {
                using (var b = new SolidBrush(Color.FromArgb(hot ? 220 : 150, 255, 255, 255))) g.FillPath(b, p);
            }
            CcGlyphs.Draw(g, "speaker", row.X + V(18), row.Y + row.Height / 2f, V(13) / 24f, Color.FromArgb(90, 92, 100));
            string name = string.IsNullOrEmpty(device) ? "扬声器" : device;
            Txt(g, name, fDev, new Rectangle(row.X + V(30), row.Y, row.Width - V(120), row.Height), Color.FromArgb(215, 40, 42, 50), 0);
            Txt(g, "切换设备 ›", fLink, new Rectangle(row.Right - V(96), row.Y, V(84), row.Height), Accent, 2);
        }
    }
}
