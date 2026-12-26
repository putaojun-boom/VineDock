// Floating glass panels for the status icons (Wi-Fi, Bluetooth, Sound, Battery, Control Center, Profile).
// One GlassPanel class draws every panel from a list of rows, so they all share material, radius and motion.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace VineDock
{
    enum RowKind { Title, Big, Info, Header, Item, Button, Slider, Separator, Tile, Chip, Media, Round, AppRow, AppDetail, GlassTitle }

    sealed class PanelRow
    {
        public static float Scale = 1f; // DPI factor: fonts are in points, so text rows grow with it
        static int Sc(int v) { return (int)Math.Round(v * Scale); }
        public RowKind Kind;
        public string Text;
        public string Sub;
        internal DockForm.AppRun App;
        public bool Checked;
        public bool KeepOpen;            // item/button keeps the panel open after a click
        public bool? Toggle;             // non-null = draws a switch at the right edge
        public bool Spin;                // item row: animated spinner at the right edge
        public double Value;             // slider position, 0..1
        public Action Click;
        public Action<bool> Toggled;
        public Action<double> ValueChanged;
        public Action<double> Committed;   // slider: released; the verified write settles the level
        public string Glyph;             // Tile icon: wifi, bluetooth, airplane, airdrop, dark, moon, warm
        public bool Active, Half, WhiteWhenOn, Sun, Card;
        public Bitmap Img;               // AppRow: the running app's icon
        public double Anim;              // 0..1 eased toward Active, drives the tile colours

        public string Key;               // glass layout: identity across rebuilds, so a row glides from its old place
        public string DragId;            // glass layout, edit mode: dragging this row onto another with a DragId reorders them
        public Action<int, int, bool> Resize; // edit mode resize grip: (dx, dy since press, released); (0,0,false) marks the start
        public Action<string> Drop;      // called with the DragId of the row it was dropped on
        public RectangleF Shown;         // animated position (eases toward Fixed)
        public bool HasShown;

        public Rectangle Rect;
        public Rectangle ToggleRect;
        public Rectangle Fixed;          // glass layout: position inside the panel (Rect = Fixed + gutter)
        public Rectangle ExtraRect;      // slider card: round button at the end
        public Action Extra;
        public Rectangle PinRect;        // AppRow: lock pin at the right edge
        public bool Locked;              // AppRow: locked apps ignore the quit item
        public Action RightClick;        // AppRow: right-click opens the row's menu
        public Action LockClick, Details;
        public readonly List<KeyValuePair<Rectangle, Action>> Hits = new List<KeyValuePair<Rectangle, Action>>();

        public int Height
        {
            get
            {
                switch (Kind)
                {
                    case RowKind.Title: return Sc(38);
                    case RowKind.Big: return Sc(66);
                    case RowKind.Info: return Sc(24);
                    case RowKind.Header: return Sc(26);
                    case RowKind.Item: return Sc(38);
                    case RowKind.Button: return Sc(32);
                    case RowKind.Slider: return Card ? 64 : 40;
                    case RowKind.Tile: return 64;
                    case RowKind.Chip: return 30;
                    case RowKind.Media: return 138;
                    case RowKind.Round: return 64;
                    case RowKind.AppRow: return 52;
                    case RowKind.GlassTitle: return 32;
                    default: return 12;
                }
            }
        }

        public bool Interactive
        {
            get { return Details!=null || Click != null || ValueChanged != null || Toggle.HasValue || Kind == RowKind.Media; }
        }

        public static PanelRow Title(string text, bool? toggle = null, Action<bool> toggled = null)
        {
            return new PanelRow { Kind = RowKind.Title, Text = text, Toggle = toggle, Toggled = toggled };
        }
        public static PanelRow Big(string text, string sub) { return new PanelRow { Kind = RowKind.Big, Text = text, Sub = sub }; }
        public static PanelRow Info(string label, string value) { return new PanelRow { Kind = RowKind.Info, Text = label, Sub = value }; }
        public static PanelRow Header(string text) { return new PanelRow { Kind = RowKind.Header, Text = text }; }
        public static PanelRow Item(string text, string sub, bool isChecked, Action click)
        {
            return new PanelRow { Kind = RowKind.Item, Text = text, Sub = sub, Checked = isChecked, Click = click };
        }
        public static PanelRow Button(string text, Action click) { return new PanelRow { Kind = RowKind.Button, Text = text, Click = click }; }
        public static PanelRow Slider(double value, Action<double> changed)
        {
            return new PanelRow { Kind = RowKind.Slider, Value = value, ValueChanged = changed };
        }
        public static PanelRow Slider(double value, Action<double> changed, Action<double> committed)
        {
            return new PanelRow { Kind = RowKind.Slider, Value = value, ValueChanged = changed, Committed = committed };
        }
        public static PanelRow At(PanelRow r, int x, int y, int w, int h) { r.Fixed = new Rectangle(x, y, w, h); return r; }
        public static PanelRow Separator() { return new PanelRow { Kind = RowKind.Separator }; }
        public static PanelRow Tile(string title, string sub, string glyph, bool active, bool half, Action click)
        {
            return new PanelRow { Kind = RowKind.Tile, Text = title, Sub = sub, Glyph = glyph, Active = active, Anim = active ? 1 : 0, Half = half, Click = click };
        }
    }

    sealed class GlassPanel : Form
    {
        const int Gutter = 20, Radius = 18, PadX = 16, PadY = 12;

        int panelWidth;                   // 1.6.20: re-derived when the sheet shrinks to fit
        readonly int barHeight;
        readonly Point anchor;
        readonly Action closed;
        readonly Timer timer = new Timer();
        VsyncDriver vd;
        // Opening is a slightly under-damped spring (a hint of overshoot); closing is critically damped so the
        // panel never swings back past zero.
        const double OpenOmega = 24, OpenZeta = 0.72, CloseOmega = 30, CloseZeta = 1.0;

        readonly Font body = Typography.Secondary();
        readonly Font semibold = Typography.Text(12.5f, Weight.Semibold);
        readonly Font header = Typography.Text(8.25f, Weight.Semibold);
        readonly Font big = Typography.Display(26f, Weight.Semibold);
        readonly Font small = Typography.Caption();
        readonly Font tileTitle = Typography.Heading();
        readonly ImageAttributes fade = new ImageAttributes();
        readonly FrameClock clock = new FrameClock();
        readonly Stopwatch fadeWatch = Stopwatch.StartNew(); // times the menu-style fade; no blur window, the panel is opaque
        double fadeStart;

        List<PanelRow> rows;
        bool glass;                       // Control Center: transparent window, every tile is its own glass
        internal List<DockForm.AppRun> Apps=new List<DockForm.AppRun>();
        internal int AppsPage,ScanGeneration,AppsFilter;
        internal string UsageOrder="";
        internal int UsageWaits;
        internal int? LastAutomaticScan;
        internal DockForm.AppRun DetailApp;
        internal bool SamplingApps {get{return !closing && !IsDisposed && !GameMode.On;}}
        internal void RefreshUsage(){if(!closing && !IsDisposed && GlassCard){RenderContent();Compose();}}
        internal bool Scanning;
        internal int ConfirmationTick;
        internal string PendingApp,AppsMessage;
        internal List<DockForm.ExitTicket> ExitWatch=new List<DockForm.ExitTicket>();
        internal bool BatchExit;
        internal int BatchTick;
        internal CancellationTokenSource ExitWatchCts;
        internal static void ReleaseApps(List<DockForm.AppRun> list){
            foreach(var a in list)if(a.Icon!=null){a.Icon.Dispose();a.Icon=null;}
        }
        internal bool GlassCard;          // All apps: one frosted card behind the rows (Control Center has no body)
        Bitmap backdrop;                  // blurred desktop snapshot behind the glass tiles
        Bitmap backdropSharp;             // unblurred crop: the lens ring bends this, not the blur
        Rectangle backdropRect;
        Bitmap content;
        Surface surface;
        int panelHeight;
        // 1.6.20: a panel is one block. When its natural height does not fit the desktop
        // (short screen, long Control Center), the whole sheet shrinks by a single factor --
        // tiles, type, gaps, sliders -- instead of spilling past the bottom edge.
        // The factor is baked into PanelRow.Scale and the rows are rebuilt, so glyphs stay
        // vector-crisp; layoutFit is only a last-resort net for one-pixel rounding.
        float layoutFit = 1f;
        public Action RebuildRows;        // rebuilds the rows at the current PanelRow.Scale
        internal float BaseScale = 1f;    // display scale before any shrinking
        int baseWidth;                    // logical width before PanelRow.Scale is applied
        bool shrinkingRows;
        Point InPanel(Point p)
        {
            if (layoutFit > 0.999f && layoutFit < 1.001f) return p;
            return new Point((int)Math.Round(p.X / layoutFit), (int)Math.Round(p.Y / layoutFit));
        }
        Point InPanel(MouseEventArgs ev) { return InPanel(ev.Location); }
        int hover = -1;
        int lastLiquidMove;
        PanelRow dragging;
        PanelRow dragRow;                 // edit mode: tile being dragged to a new place
        Point dragFrom, dragNow;
        bool dragActive;
        PanelRow resizeRow;               // edit mode: grip being dragged to resize its tile
        Point resizeFrom;

        // Spring state for open/close: runs 0 -> 1.
        Spring open = new Spring(0);
        bool closing;
        int ticks;
        bool settledLast;
        int perfVersion;
        bool wasDown, wasLeftDown, wasEscape, primed;
        int shownAt;

        public GlassPanel(int width, List<PanelRow> rows, Point anchor, int barHeight, Action closed, bool appsPanel=false)
        {
            PanelRow.Scale = Math.Max(1f, Dpi.Of(new Rectangle(anchor, new Size(1, 1))));
            string fdpi = Environment.GetEnvironmentVariable("VD_FORCE_DPI");
            float forceDpi;
            if (!string.IsNullOrEmpty(fdpi) && float.TryParse(fdpi, out forceDpi) && forceDpi > 0.1f) PanelRow.Scale = forceDpi;
            this.panelWidth = width;
            // 1.6.20: the logical width, so a rebuild at a smaller PanelRow.Scale can re-derive it.
            this.baseWidth = (int)Math.Round(width / Math.Max(0.2f, PanelRow.Scale));
            this.rows = rows;
            this.anchor = anchor;
            this.barHeight = barHeight;
            this.closed = closed;
            shownAt = Environment.TickCount;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;

            if(!appsPanel)CaptureBackdrop();
            Relayout(true);

            vd = new VsyncDriver(this, Step);
            timer.Interval = 16;
            timer.Tick += (s, e) => Step();
            timer.Start();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80 | 0x08000000; // layered, tool window, no-activate
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            fadeStart = fadeWatch.Elapsed.TotalMilliseconds;
            Compose();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { if (ExitWatchCts != null) ExitWatchCts.Cancel(); } catch { }
            timer.Stop();
            if (vd != null) vd.Dispose();
            LiquidGlass.ClearCaches();
            base.OnFormClosed(e);
            MemTrim.Soon(400);
            if (closed != null) closed();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ReleaseApps(Apps);
                timer.Dispose();
                fade.Dispose();
                if (content != null) content.Dispose();
                if (surface != null) surface.Dispose();
                if (backdrop != null) backdrop.Dispose();
                if (backdropSharp != null) backdropSharp.Dispose();
            }
            base.Dispose(disposing);
        }

        // Replaces the rows (used when async data such as networks arrives).
        public void SetRows(List<PanelRow> newRows)
        {
            if (IsDisposed || closing) return;
            if (glass)
            {
                var old = new Dictionary<string, RectangleF>();
                foreach (PanelRow o in rows) if (!GlassCard && o.Key != null && o.HasShown) old[o.Key] = o.Shown;
                foreach (PanelRow n in newRows)
                {
                    RectangleF s;
                    n.Shown = n.Key != null && old.TryGetValue(n.Key, out s) ? s : (RectangleF)n.Fixed;
                    n.HasShown = true;
                }
            }
            rows = newRows;
            hover = -1;
            Relayout(false);
            Compose();
        }

        // Headless preview for layout checks; returns the composed bitmap, not the live layered window.
        internal Bitmap Snapshot()
        {
            return content == null ? null : (Bitmap)content.Clone();
        }

        // Control Center look: no panel body. Grabs the desktop behind where the panel will sit and blurs it once;
        // each tile then shows its own slice of that blur (the window is per-pixel alpha, so DWM can't blur it).
        public void EnableGlass()
        {
            glass = true;
            Relayout(false);
        }

        void CaptureBackdrop()
        {
            try
            {
                Rectangle area = Screen.FromPoint(anchor).Bounds;
                int w = panelWidth + Gutter * 2, h = (int)(980 * Math.Max(1f, PanelRow.Scale)) + Gutter * 2;
                int x = Math.Max(area.Left, Math.Min(anchor.X - w / 2, area.Right - w));
                int y = anchor.Y - Gutter + 6;
                backdropRect = new Rectangle(x, y, w, Math.Min(h, area.Bottom - y));
                // Same as MenuPopup: capture a 64 px margin so the blur has real neighbours at the edges, then crop.
                Rectangle cap = Rectangle.Intersect(Rectangle.Inflate(backdropRect, 64, 64), SystemInformation.VirtualScreen);
                using (var shot = new Bitmap(cap.Width, cap.Height, PixelFormat.Format32bppPArgb))
                {
                    using (Graphics g = Graphics.FromImage(shot))
                        g.CopyFromScreen(cap.Location, Point.Empty, cap.Size);
                    using (Bitmap big = BlurBitmap(shot))
                    {
                        var crop = new Bitmap(backdropRect.Width, backdropRect.Height, PixelFormat.Format32bppPArgb);
                        using (Graphics cg = Graphics.FromImage(crop))
                            cg.DrawImage(big, new Rectangle(0, 0, crop.Width, crop.Height), new Rectangle(backdropRect.Left - cap.Left, backdropRect.Top - cap.Top, crop.Width, crop.Height), GraphicsUnit.Pixel);
                        backdrop = crop;
                    }
                    // Keep a sharp crop too. The blurred bitmap carries the colour and the
                    // frost; the sharp one is what the lens ring magnifies, so edges in the
                    // wallpaper visibly bend instead of just darkening.
                    if (backdropSharp != null) { backdropSharp.Dispose(); backdropSharp = null; }
                    var sharp = new Bitmap(backdropRect.Width, backdropRect.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics sg = Graphics.FromImage(sharp))
                        sg.DrawImage(shot, new Rectangle(0, 0, sharp.Width, sharp.Height),
                            new Rectangle(backdropRect.Left - cap.Left, backdropRect.Top - cap.Top, sharp.Width, sharp.Height), GraphicsUnit.Pixel);
                    backdropSharp = sharp;
                }
            }
            catch { backdrop = null; }
        }

        internal static Bitmap BlurBitmap(Bitmap src, int divisor = 20, Rectangle? region = null)
        {
            // One pass: downscale in two steps (smooth), then a single bicubic upscale to full size.
            divisor = Math.Max(2, divisor * Appearance.Blur / 100);
            int sw = Math.Max(1, src.Width / divisor), sh = Math.Max(1, src.Height / divisor);
            int mw = Math.Max(sw, src.Width / 8), mh = Math.Max(sh, src.Height / 8);
            Bitmap cur = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppPArgb);
            using (var mid = new Bitmap(mw, mh, PixelFormat.Format32bppPArgb))
            using (var small = new Bitmap(sw, sh, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(mid)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(src, new Rectangle(0, 0, mw, mh)); }
                using (Graphics g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(mid, new Rectangle(0, 0, sw, sh)); }
                using (Graphics g = Graphics.FromImage(cur))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    if (region == null) g.DrawImage(small, new Rectangle(0, 0, src.Width, src.Height));
                    else
                    {   // only the part that will be seen: the glass panel
                        Rectangle rg = Rectangle.Intersect(region.Value, new Rectangle(0, 0, src.Width, src.Height));
                        float fx = (float)sw / src.Width, fy = (float)sh / src.Height;
                        g.SetClip(rg);
                        g.DrawImage(small, new Rectangle(0, 0, src.Width, src.Height), 0, 0, sw, sh, GraphicsUnit.Pixel);
                    }
                }
            }
            AcrylicFinish(cur, region);
            return cur;
        }

        // Windows acrylic's last steps after the blur: a saturation boost (~1.25) and a faint noise layer.
        static unsafe void AcrylicFinish(Bitmap bmp, Rectangle? region = null)
        {
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            try
            {
                IntPtr scan0 = d.Scan0; int stride = d.Stride, w = d.Width, h = d.Height;
                Rectangle rr = region.HasValue ? Rectangle.Intersect(region.Value, new Rectangle(0, 0, w, h)) : new Rectangle(0, 0, w, h);
                int fx0 = rr.Left, fx1 = rr.Right;
                System.Threading.Tasks.Parallel.For(rr.Top, rr.Bottom, y =>
                {
                    byte* p = (byte*)scan0 + (long)y * stride + fx0 * 4L;
                    uint seed = 2463534242u ^ ((uint)(y + 1) * 2654435761u); if (seed == 0) seed = 1;
                    for (int x = fx0; x < fx1; x++, p += 4)
                    {
                        if (p[3] != 255) continue;
                        seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                        int n = (int)(seed & 7) - 3; // +-3 of 255: about 1% grain
                        int b = p[0], g = p[1], r = p[2];
                        int luma = (r * 54 + g * 183 + b * 19) >> 8;
                        int nr = luma + ((r - luma) * 5 >> 2) + n, ng = luma + ((g - luma) * 5 >> 2) + n, nb = luma + ((b - luma) * 5 >> 2) + n;
                        p[2] = (byte)(nr < 0 ? 0 : nr > 255 ? 255 : nr);
                        p[1] = (byte)(ng < 0 ? 0 : ng > 255 ? 255 : ng);
                        p[0] = (byte)(nb < 0 ? 0 : nb > 255 ? 255 : nb);
                    }
                });
            }
            finally { bmp.UnlockBits(d); }
        }

        public void BeginClose()
        {
            if (closing) return;
            closing = true;
            // A press that never delivered WM_LBUTTONUP (layered no-activate panels lose the capture)
            // used to survive into the next open and let the slider follow a bare pointer move.
            dragging = null;
            resizeRow = null;
            dragRow = null;
            dragActive = false;
            Capture = false;
            fadeStart = fadeWatch.Elapsed.TotalMilliseconds;
            clock.Reset();
            if (!vd.Active) { timer.Stop(); vd.Wake(); }
        }

        // ---------- layout ----------

        void Relayout(bool initial)
        {
            // Half-width tiles sit in pairs (two in a row); everything else is full width.
            // Reference spacing: tiles and cards are 64 tall with a 12 gap between them, in both directions.
            const int TileGap = 12;
            if (glass)
            {
                int bottom = 0;
                foreach (PanelRow r in rows)
                {
                    if (r.Fixed.IsEmpty) continue;
                    if (r.HasShown) r.Rect = new Rectangle(Gutter + (int)Math.Round(r.Shown.X), Gutter + (int)Math.Round(r.Shown.Y), (int)Math.Round(r.Shown.Width), (int)Math.Round(r.Shown.Height));
                    else r.Rect = new Rectangle(Gutter + r.Fixed.X, Gutter + r.Fixed.Y, r.Fixed.Width, r.Fixed.Height);
                    bottom = Math.Max(bottom, r.Fixed.Bottom);
                }
                panelHeight = bottom;
                LayoutFinish();
                return;
            }
            int y = PadY;
            int half = (panelWidth - PadX - TileGap) / 2;
            for (int i = 0; i < rows.Count; i++)
            {
                PanelRow r = rows[i];
                int colX = Gutter + PadX / 2;
                if (r.Kind == RowKind.Tile && r.Half)
                {
                    r.Rect = new Rectangle(colX, Gutter + y, half, r.Height);
                    if (i + 1 < rows.Count && rows[i + 1].Kind == RowKind.Tile && rows[i + 1].Half)
                    {
                        i++;
                        rows[i].Rect = new Rectangle(colX + half + TileGap, Gutter + y, half, rows[i].Height);
                    }
                    y += r.Height + TileGap;
                    continue;
                }
                r.Rect = new Rectangle(colX, Gutter + y, panelWidth - PadX, r.Height);
                y += r.Height + (r.Kind == RowKind.Tile || (r.Kind == RowKind.Slider && r.Card) ? TileGap : 0);
            }
            panelHeight = y + PadY;
            LayoutFinish();
        }

        void LayoutFinish()
        {
            int width = panelWidth + Gutter * 2, height = panelHeight + Gutter * 2;
            Rectangle area = Screen.FromPoint(anchor).Bounds;
            int x = Math.Max(area.Left, Math.Min(anchor.X - width / 2, area.Right - width));
            int top = anchor.Y - Gutter + 6;

            // One block, one factor: if the natural sheet is taller than the desktop, shrink
            // everything (type, tiles, gaps) instead of letting the bottom rows fall off screen.
            // Preferred path: bake the factor into PanelRow.Scale and rebuild the rows, so every
            // glyph is drawn at its real size (crisp) and nothing is clipped.
            layoutFit = 1f;
            if (glass)
            {
                int avail = area.Bottom - top - 8;
                if (height > avail && avail > 120)
                {
                    if (RebuildRows != null && !shrinkingRows)
                    {
                        float fit = Math.Max(0.4f, (avail - 6) / (float)height);
                        if (fit < 0.995f)
                        {
                            int before = panelHeight;
                            PanelRow.Scale = Math.Max(0.5f, BaseScale * fit);
                            panelWidth = (int)Math.Round(baseWidth * PanelRow.Scale);
                            shrinkingRows = true;
                            try { RebuildRows(); }
                            finally { shrinkingRows = false; }
                            if (panelHeight < before / 3)
                            {
                                // The rebuild came back nearly empty: undo and let the net below decide.
                                PanelRow.Scale = BaseScale;
                                panelWidth = (int)Math.Round(baseWidth * BaseScale);
                                shrinkingRows = true;
                                try { RebuildRows(); }
                                finally { shrinkingRows = false; }
                            }
                            return; // RebuildRows -> SetRows -> Relayout -> LayoutFinish
                        }
                    }
                    // Safety net only (e.g. rounding left us a couple of pixels over).
                    layoutFit = avail / (float)height;
                    if (layoutFit < 0.3f) layoutFit = 0.3f;
                }
            }
            int w = (int)Math.Round(width * layoutFit), h = (int)Math.Round(height * layoutFit);

            if (content != null) content.Dispose();
            content = null;
            if (surface != null && (surface.Width != w || surface.Height != h)) { surface.Dispose(); surface = null; }

            Bounds = new Rectangle(x, top, w, h);
            RenderContent();
        }

        // ---------- drawing ----------

        // ---------- liquid-glass Control Center ----------

        static readonly Color Blue = Palette.Accent;

        Rectangle Track(PanelRow r)
        {
            if (!glass) return SliderTrack(r.Rect);
            int right = r.Extra != null ? Sx(78) : Sx(38);
            int h = Sx(6);
            return new Rectangle(r.Rect.Left + Sx(44), r.Rect.Top + (r.Rect.Height - h) / 2, r.Rect.Width - Sx(44) - right, h);
        }

        void GlassBase(Graphics g, Rectangle rc, float radius, bool hot, int boost = 0)
        {
            DrawGlass(g, rc, radius, hot, boost, backdrop, new Point(backdropRect.X - Left, backdropRect.Y - Top),
                Palette.Alpha(Palette.SurfaceDarkRaised, 228), new Point(Left, Top), backdropSharp);
            if (LiquidGlass.Active) return;
            // A very soft top light keeps the dark glass from reading as a flat black pill.
            using (var path = Layered.RoundedRect(rc, radius))
            using (var sheen = new LinearGradientBrush(new Rectangle(rc.Left, rc.Top, rc.Width, Math.Max(1, rc.Height / 2)),
                Color.FromArgb(18, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                g.FillPath(sheen, path);
        }

        // Launchpad / All Apps glass: blurred backdrop, fixed dark tint (alpha 96), thin white rim. No sheen.
        internal static readonly Color LaunchpadTint = Palette.Alpha(Palette.SurfaceDark, 96);
        // Status pop-ups (Wi-Fi, Bluetooth, Sound, Battery, Profile) need a near-solid body: at the Launchpad
        // alpha the wallpaper shows straight through the text. Kept separate so Launchpad/Control Center stay airy.
        internal static readonly Color PanelTint = Palette.Alpha(Palette.SurfaceDark, 216);
        internal static void DrawLaunchpadGlass(Graphics g, Rectangle rc, float radius, Bitmap backdrop, Point backdropOrigin)
        { var swG = System.Diagnostics.Stopwatch.StartNew(); DrawLaunchpadGlass0(g, rc, radius, backdrop, backdropOrigin); Program.Slow("glass fill", swG); }
        static void DrawLaunchpadGlass0(Graphics g, Rectangle rc, float radius, Bitmap backdrop, Point backdropOrigin)
        {
            using (GraphicsPath pp = Layered.RoundedRect(rc, radius))
            {
                if (backdrop != null)
                    using (var tex = new TextureBrush(backdrop, WrapMode.Clamp))
                    {
                        tex.TranslateTransform(backdropOrigin.X, backdropOrigin.Y);
                        g.FillPath(tex, pp);
                    }
                using (var tint = new SolidBrush(backdrop != null ? LaunchpadTint : Palette.Alpha(Palette.SurfaceDark, 235))) g.FillPath(tint, pp);
                using (var rim = new Pen(Palette.White(46))) g.DrawPath(rim, pp);
            }
        }

        // Pop-up menus: same glass as Launchpad, but far denser. At alpha 96 the wallpaper shows straight
        // through and white menu text disappears on bright wallpapers.
        internal static void DrawMenuGlass(Graphics g, Rectangle rc, float radius, Bitmap backdrop, Point backdropOrigin, bool light)
        {
            using (GraphicsPath pp = Layered.RoundedRect(rc, radius))
            {
                if (backdrop != null)
                    using (var tex = new TextureBrush(backdrop, WrapMode.Clamp))
                    {
                        tex.TranslateTransform(backdropOrigin.X, backdropOrigin.Y);
                        g.FillPath(tex, pp);
                    }
                Color tint = backdrop != null
                    ? (light ? Palette.Alpha(Palette.CardLight, 216) : Palette.Alpha(Palette.SurfaceDark, 214))
                    : (light ? Palette.Alpha(Palette.CardLight, 250) : Palette.Alpha(Palette.SurfaceDark, 248));
                using (var b = new SolidBrush(tint)) g.FillPath(b, pp);
                using (var rim = new Pen(Palette.White(58))) g.DrawPath(rim, pp);
            }
        }

        // Shared glass material (blurred backdrop, tint, sheen, rim); Spotlight uses it too.
        internal static void DrawGlass(Graphics g, Rectangle rc, float radius, bool hot, int boost, Bitmap backdrop, Point backdropOrigin, Color? tintOverride = null, Point screenOrigin = default(Point), Bitmap sharp = null)
        {
            if (LiquidGlass.Active)
            {
                RectangleF lr = new RectangleF(rc.Left + 0.5f, rc.Top + 0.5f, rc.Width - 1, rc.Height - 1);
                PointF pointer = LiquidGlass.PointerIn(new Rectangle(screenOrigin, new Size(1, 1)));
                pointer = new PointF(pointer.X, pointer.Y);
                LiquidGlass.Draw(g, lr, radius, backdrop, backdropOrigin, Theme.Light, hot, pointer, 1f, sharp,
                    tintOverride);
                return;
            }
            bool light = Theme.Light;
            // Inset half a pixel so the rim stays fully inside the tile and edges anti-alias cleanly.
            var rf = new RectangleF(rc.Left + 0.5f, rc.Top + 0.5f, rc.Width - 1, rc.Height - 1);
            using (GraphicsPath path = Layered.RoundedRect(rf, radius))
            {
                // Shadow only outside the tile (so it never muddies the glass), built from faint widening rings.
                GraphicsState st = g.Save();
                g.ExcludeClip(Rectangle.Inflate(rc, -2, -2) == rc ? rc : new Rectangle(rc.Left + (int)(radius * 0.3f), rc.Top + (int)(radius * 0.3f), rc.Width - (int)(radius * 0.6f), rc.Height - (int)(radius * 0.6f)));
                for (int i = 6; i >= 1; i--)
                {
                    RectangleF s = rf; s.Inflate(i * 1.2f, i * 1.2f); s.Offset(0, i * 1.1f);
                    using (GraphicsPath sp = Layered.RoundedRect(s, radius + i * 1.2f))
                    using (var sb = new SolidBrush(Color.FromArgb(4, 0, 0, 0)))
                        g.FillPath(sb, sp);
                }
                g.Restore(st);

                // Blurred wallpaper through an anti-aliased texture fill (a clip region would leave jagged edges).
                if (backdrop != null)
                    using (var tex = new TextureBrush(backdrop, WrapMode.Clamp))
                    {
                        tex.TranslateTransform(backdropOrigin.X, backdropOrigin.Y);
                        g.FillPath(tex, path);
                    }
                using (var tint = new SolidBrush(tintOverride ?? (backdrop != null ? Palette.Alpha(Palette.SurfaceDark, Math.Min(255, 205 + boost)) : Palette.Alpha(Palette.SurfaceDark, 235))))
                    g.FillPath(tint, path);
                if (hot)
                    using (var hl = new SolidBrush(Palette.White(22)))
                        g.FillPath(hl, path);
                using (var rim = new Pen(Palette.White(46), 1f))
                    g.DrawPath(rim, path);
            }
        }

        Font AppCaption {get{return GlassCard?Typography.PixelWeighted(Sx(13),Weight.Regular):small;}}
        void DrawGlassChip(Graphics g, PanelRow r)
        {
            if(GlassCard)FillRound(g,r.Rect,Sx(12),r.Active?Color.FromArgb(76,74,206,181):Color.FromArgb(26,Color.White));
            else GlassBase(g, r.Rect, r.Rect.Height / 2f, false);
            using (var b = new SolidBrush(Color.White))
            using (var f = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                Gfx.DrawString(g, r.Text ?? "", AppCaption, b, r.Rect, f);
        }

        // One-line hint under the app grid: muted, no glass, so it reads as help text.
        void DrawGlassHint(Graphics g, PanelRow r)
        {
            using (var b = new SolidBrush(Color.FromArgb(196, 232, 238, 248)))
            using (var f = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                Gfx.DrawString(g, Zh.T(r.Text ?? ""), AppCaption, b, new Rectangle(r.Rect.Left + Sx(4), r.Rect.Top, r.Rect.Width - Sx(8), r.Rect.Height), f);
        }

        // Panel heading inside the glass (the shared Title row only exists for the solid pop-ups).
        void DrawGlassTitle(Graphics g, PanelRow r)
        {
            using (var b = new SolidBrush(Color.White))
            using (var f = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                Gfx.DrawString(g, Zh.T(r.Text ?? ""), Typography.PixelWeighted(Sx(18),Weight.Semibold), b, new Rectangle(r.Rect.Left + Sx(8), r.Rect.Top, r.Rect.Width - Sx(8), r.Rect.Height), f);
        }

        // Background apps have explicit actions. Hidden clients have no action hit boxes.
        void DrawAppDetail(Graphics g,PanelRow r){
            var app=r.App;
            var data=app.Usage;
            var rc=r.Rect;
            int left=rc.Left+Sx(14),width=rc.Width-Sx(28);
            Color mint=Color.FromArgb(146,231,207),muted=Color.FromArgb(190,201,215);
            using(var b=new SolidBrush(Color.White))
            using(var fmt=new StringFormat(StringFormat.GenericTypographic){LineAlignment=StringAlignment.Center,
                Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
                Action<string,int,int,int,Color> line=(text,x,y,size,ink)=>{
                    b.Color=ink;
                    DrawSafe(g,text,Typography.PixelWeighted(Sx(size),size>=15?Weight.Semibold:Weight.Regular),b,
                        new Rectangle(left+Sx(x),rc.Top+Sx(y),width-Sx(x),Sx(23)),fmt);
                };
                FillRound(g,new Rectangle(rc.Left,rc.Top,rc.Width,Sx(153)),Sx(12),Color.FromArgb(16,Color.White));
                if(app.Icon!=null)g.DrawImage(app.Icon,new Rectangle(left,rc.Top+Sx(13),Sx(37),Sx(37)));
                line(app.Name,49,8,16,Color.White);
                line(System.IO.Path.GetFileName(app.Target),49,31,12,muted);
                line(data==null?"正在采样…":data.Label(),0,63,15,mint);
                line(data==null?"正在核实进程…":data.OwnerLabel(),0,93,13,Color.White);
                line("仅统计已核实的窗口进程，不含其他辅助进程",0,119,12,muted);
                line(r.Text,0,171,15,r.Active?Color.FromArgb(255,190,163):mint);
                line(r.Sub,0,198,13,Color.White);
                line(r.Glyph,0,222,13,muted);
                line("程序位置",0,261,13,muted);
                fmt.FormatFlags=StringFormatFlags.LineLimit;
                fmt.LineAlignment=StringAlignment.Near;
                fmt.Trimming=StringTrimming.EllipsisPath;
                DrawSafe(g,app.Target,Typography.PixelWeighted(Sx(12),Weight.Regular),b,
                    new Rectangle(left,rc.Top+Sx(290),width,Sx(61)),fmt);
            }
        }

        void DrawGlassApp(Graphics g, PanelRow r, bool hot)
        {
            Rectangle rc=r.Rect;
            bool resident=r.LockClick==null,confirm=r.Checked;
            Color mint=Color.FromArgb(146,231,207), muted=Color.FromArgb(180,192,206);
            FillRound(g,rc,Sx(12),confirm?Color.FromArgb(58,44,45):Color.FromArgb(hot?30:resident?10:18,Color.White));
            int cy=rc.Top+rc.Height/2;
            var icon=new Rectangle(rc.Left+Sx(12),cy-Sx(15),Sx(30),Sx(30));
            if(r.Img!=null)g.DrawImage(r.Img,icon);
            else FillRound(g,icon,Sx(8),Color.FromArgb(46,Color.White));
            var action=new Rectangle(rc.Right-Sx(72),cy-Sx(28),Sx(61),Sx(29));
            var pin=new Rectangle(action.Left-Sx(64),action.Y,Sx(60),action.Height);
            int x=rc.Left+Sx(54),w=(resident?action.Left:pin.Left)-x-Sx(4);
            using(var fmt=new StringFormat(StringFormat.GenericTypographic){LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
            using(var brush=new SolidBrush(Color.White)){
                DrawSafe(g,r.Text,Typography.PixelWeighted(Sx(15),Weight.Semibold),brush,new Rectangle(x,cy-Sx(31),w,Sx(22)),fmt);
                brush.Color=muted;
                DrawSafe(g,r.Sub,AppCaption,brush,new Rectangle(x,cy-Sx(9),w,Sx(19)),fmt);
                brush.Color=r.Checked?Color.FromArgb(255,189,168):Color.FromArgb(151,207,202);
                string metric=r.App==null || r.App.Usage==null?"正在采样…":r.App.Usage.Label();
                DrawSafe(g,metric,Typography.PixelWeighted(Sx(12),Weight.Regular),brush,new Rectangle(x,cy+Sx(11),w,Sx(19)),fmt);
                brush.Color=muted;
                fmt.Alignment=StringAlignment.Center;
                r.Hits.Clear();
                if(r.Details!=null){
                    var link=new Rectangle(action.Left,cy+Sx(4),action.Width,Sx(27));
                    r.Hits.Add(new KeyValuePair<Rectangle,Action>(link,r.Details));
                    brush.Color=hot?mint:muted;
                    DrawSafe(g,"详情 ›",AppCaption,brush,link,fmt);
                    brush.Color=muted;
                }
                if(resident){
                    DrawSafe(g,"仅查看",AppCaption,brush,action,fmt);
                    return;
                }
                r.PinRect=pin;
                brush.Color=r.Locked?mint:Color.FromArgb(221,228,237);
                DrawSafe(g,confirm?"取消":r.Locked?"已保护":"保护",AppCaption,brush,pin,fmt);
                if(r.Locked)return;
                r.ExtraRect=action;
                FillRound(g,action,Sx(9),confirm?Color.FromArgb(255,183,164):Color.FromArgb(28,mint));
                brush.Color=confirm?Color.FromArgb(60,27,19):r.Active?Color.FromArgb(255,187,163):mint;
                DrawSafe(g,confirm?(r.Active?"强制结束":"确认"):r.Active?"强退…":"退出…",AppCaption,brush,action,fmt);
            }
        }

        static int Sx(int v) { return (int)Math.Round(v * PanelRow.Scale); }

        // DrawString that first shrinks the font (min 60%) so the whole text fits the rectangle's width.
        static void DrawFit(Graphics g, string s, Font f, Brush b, Rectangle rc, StringFormat fmt)
        {
            s = Zh.T(s);
            if (string.IsNullOrEmpty(s)) return;
            float w = g.MeasureString(s, f, new PointF(0, 0), StringFormat.GenericTypographic).Width;
            if (w <= rc.Width || rc.Width <= 0) { Gfx.DrawString(g, s, f, b, rc, fmt); return; }
            float size = Math.Max(f.Size * 0.6f, f.Size * rc.Width / w * 0.97f);
            using (var sf = new Font(f.FontFamily, size, f.Style, f.Unit))
                Gfx.DrawString(g, s, sf, b, rc, fmt);
        }

        void DrawGlassTile(Graphics g, PanelRow r, bool hot)
        {
            Rectangle rc = r.Rect;
            bool light = false; // the Control Center glass tint is fixed dark, so keep text/icons white in both Windows themes
            double t = Math.Max(0, Math.Min(1, r.Anim));
            float rad = Math.Min(rc.Height / 2f, Sx(14));
            GlassBase(g, rc, rad, hot);
            // A faint accent wash makes an enabled module read at a glance without turning the whole panel blue.
            if (t > 0 && !r.WhiteWhenOn)
                using (var path = Layered.RoundedRect(rc, rad))
                using (var wash = new SolidBrush(Color.FromArgb((int)(32 * t), CcGlyphs.Accent(r.Glyph))))
                    g.FillPath(wash, path);

            Color fg = Color.White;
            int icS = Sx(36), pad = Sx(14), tx0 = Sx(58);
            Rectangle ic = new Rectangle(rc.Left + pad, rc.Top + (rc.Height - icS) / 2, icS, icS);
            Color iconOff = Color.FromArgb(72, 255, 255, 255);
            // As in macOS: an active toggle is an accent-coloured circle with a white glyph, an inactive one a grey circle.
            Color iconFill = Lerp(iconOff, CcGlyphs.Accent(r.Glyph), t);
            using (var b = new SolidBrush(iconFill)) g.FillEllipse(b, ic);
            DrawGlyph(g, r.Glyph, ic, Color.White);

            var left = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            bool noSub = string.IsNullOrEmpty(r.Sub);
            int textW = rc.Width - tx0 - Sx(10) - (r.Extra != null ? Sx(20) : 0);
            // Titles/subtitles shrink (down to 75%) before they would be cut with an ellipsis; layout scales with DPI.
            int th = Sx(20), sh = Sx(18);
            int ty = noSub ? rc.Top + (rc.Height - th) / 2 : rc.Top + Sx(12);
            using (var tb = new SolidBrush(fg))
                DrawFit(g, r.Text, tileTitle, tb, new Rectangle(rc.Left + tx0, ty, textW, th), left);
            using (var sb = new SolidBrush(Color.FromArgb(light ? 150 : 168, fg)))
                DrawFit(g, r.Sub ?? "", small, sb, new Rectangle(rc.Left + tx0, rc.Top + Sx(33), textW, sh), left);
            if (r.Extra != null)
            {
                // chevron at the right edge: opens this tile's own panel (networks / devices)
                r.ExtraRect = new Rectangle(rc.Right - Sx(40), rc.Top, Sx(40), rc.Height);
                float cx = rc.Right - Sx(20), cy = rc.Top + rc.Height / 2f;
                using (var pen = new Pen(Color.FromArgb(light ? 150 : 190, fg), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                { g.DrawLine(pen, cx - 2.5f, cy - 5, cx + 2.5f, cy); g.DrawLine(pen, cx + 2.5f, cy, cx - 2.5f, cy + 5); }
            }
        }

        void DrawGlassRound(Graphics g, PanelRow r, bool hot)
        {
            Rectangle rc = r.Rect;
            float rad = Math.Min(rc.Height / 2f, Sx(14));
            GlassBase(g, rc, rad, hot, 20);
            Color fg = Color.White;
            int iconS = Sx(28);
            bool hasLabel = !string.IsNullOrWhiteSpace(r.Text);
            int top = hasLabel ? Sx(7) : (rc.Height - iconS) / 2;
            Rectangle ic = new Rectangle(rc.Left + (rc.Width - iconS) / 2, rc.Top + top, iconS, iconS);
            using (var b = new SolidBrush(Color.FromArgb(58, 255, 255, 255))) g.FillEllipse(b, ic);
            DrawGlyph(g, r.Glyph, ic, fg);
            if (hasLabel)
            {
                var centered = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                using (var lb = new SolidBrush(Color.FromArgb(238, fg)))
                    DrawFit(g, r.Text, small, lb, new Rectangle(rc.Left + Sx(4), rc.Top + Sx(40), rc.Width - Sx(8), Sx(16)), centered);
            }
        }

        void DrawGlassMedia(Graphics g, PanelRow r, bool hot)
        {
            Rectangle rc = r.Rect;
            float rad = Math.Min(rc.Height / 2f, Sx(16));
            GlassBase(g, rc, rad, hot);
            Color fg = Color.White;
            MediaInfo m = Feed.Media;
            int pad = Sx(16), art = Sx(48);
            Rectangle ar = new Rectangle(rc.Left + pad, rc.Top + (rc.Height - art) / 2, art, art);

            FillRound(g, ar, Sx(10), Color.FromArgb(52, 255, 255, 255));
            if (m != null && m.Art != null)
            {
                using (var gp = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    gp.AddArc(ar.X, ar.Y, Sx(20), Sx(20), 180, 90); gp.AddArc(ar.Right - Sx(20), ar.Y, Sx(20), Sx(20), 270, 90);
                    gp.AddArc(ar.Right - Sx(20), ar.Bottom - Sx(20), Sx(20), Sx(20), 0, 90); gp.AddArc(ar.X, ar.Bottom - Sx(20), Sx(20), Sx(20), 90, 90);
                    gp.CloseFigure();
                    var oldClip = g.Clip; var oi = g.InterpolationMode;
                    g.SetClip(gp, System.Drawing.Drawing2D.CombineMode.Intersect);
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    int sz = Math.Min(m.Art.Width, m.Art.Height);
                    g.DrawImage(m.Art, ar, (m.Art.Width - sz) / 2, (m.Art.Height - sz) / 2, sz, sz, GraphicsUnit.Pixel);
                    g.InterpolationMode = oi; g.Clip = oldClip;
                }
            }
            else DrawGlyph(g, "play", ar, Color.FromArgb(150, 255, 255, 255));

            bool hasArtist = m != null && !string.IsNullOrEmpty(m.Artist);
            var left = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            int tx = ar.Right + Sx(12);
            int tw = Math.Max(Sx(50), rc.Right - Sx(108) - tx);
            using (var tb = new SolidBrush(fg))
                DrawFit(g, m != null && !string.IsNullOrEmpty(m.Title) ? m.Title : "Not Playing", tileTitle, tb,
                    new Rectangle(tx, rc.Top + (hasArtist ? Sx(14) : (rc.Height - Sx(22)) / 2), tw, Sx(22)), left);
            if (hasArtist)
                using (var ab = new SolidBrush(Color.FromArgb(160, fg)))
                    DrawFit(g, m.Artist, small, ab, new Rectangle(tx, rc.Top + Sx(38), tw, Sx(18)), left);

            r.Hits.Clear();
            float cy = rc.Top + rc.Height / 2f;
            float[] bx = { rc.Right - Sx(83), rc.Right - Sx(51), rc.Right - Sx(19) };
            bool playing = m != null && MediaFeed.DisplayPlaying;
            for (int i = 0; i < 3; i++)
            {
                using (var b = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
                    g.FillEllipse(b, bx[i] - Sx(13), cy - Sx(13), Sx(26), Sx(26));
                CcGlyphs.Draw(g, i == 0 ? "backward" : i == 2 ? "forward" : (playing ? "pause" : "play"), bx[i], cy, PanelRow.Scale * 0.86f, fg);
            }
            r.Hits.Add(new KeyValuePair<Rectangle, Action>(new Rectangle((int)bx[0] - Sx(16), (int)cy - Sx(22), Sx(32), Sx(44)), () => MediaFeed.Previous()));
            r.Hits.Add(new KeyValuePair<Rectangle, Action>(new Rectangle((int)bx[1] - Sx(16), (int)cy - Sx(22), Sx(32), Sx(44)), () => MediaFeed.TogglePlayPause(m == null ? null : m.Source, MediaFeed.DisplayPlayingFor(m))));
            r.Hits.Add(new KeyValuePair<Rectangle, Action>(new Rectangle((int)bx[2] - Sx(16), (int)cy - Sx(22), Sx(32), Sx(44)), () => MediaFeed.Next()));
        }

        void DrawGlassSlider(Graphics g, PanelRow r, bool hot)
        {
            Rectangle rc = r.Rect;
            float rad = Math.Min(rc.Height / 2f, Sx(14));
            GlassBase(g, rc, rad, false);
            Color fg = Color.White;
            Rectangle tr = Track(r);
            FillRound(g, tr, tr.Height / 2f, Color.FromArgb(60, 255, 255, 255));
            int filled = (int)Math.Round(tr.Width * Math.Max(0, Math.Min(1, r.Value)));
            if (filled > 0)
                FillRound(g, new Rectangle(tr.Left, tr.Top, Math.Max(tr.Height, filled), tr.Height), tr.Height / 2f, Color.White);

            float cy = tr.Top + tr.Height / 2f;
            float gs = PanelRow.Scale * 0.72f;
            CcGlyphs.Draw(g, r.Sun ? "sunmin" : "speaker", tr.Left - Sx(14), cy, gs, fg);
            CcGlyphs.Draw(g, r.Sun ? "warm" : "speakerwave", tr.Right + Sx(14), cy, gs * 1.08f, fg);
            if (r.Extra != null)
            {
                int bs = Sx(28);
                r.ExtraRect = new Rectangle(rc.Right - Sx(14) - bs, (int)cy - bs / 2, bs, bs);
                using (var eb = new SolidBrush(Color.FromArgb(62, 255, 255, 255)))
                    g.FillEllipse(eb, r.ExtraRect);
                CcGlyphs.Draw(g, "airplay", r.ExtraRect.Left + bs / 2f, r.ExtraRect.Top + bs / 2f, PanelRow.Scale * 0.7f, fg);
            }
        }

        void RenderGlass()
        {
            using (Graphics g = Graphics.FromImage(content))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                Typography.Prepare(g);
                // 1.6.20: the sheet is drawn in its natural coordinate space and then shrunk as
                // one block, so every row keeps the exact proportions it has at 100%.
                if (layoutFit > 0.999f && layoutFit < 1.001f) { }
                else g.ScaleTransform(layoutFit, layoutFit);
                // All apps: one frosted card under everything, so the hint text and the shortcut buttons read as a group.
                if (GlassCard)
                    FillRound(g,new Rectangle(Gutter-6,Gutter-6,panelWidth+12,panelHeight+12),Sx(18),Color.FromArgb(245,24,30,39));
                for (int i = 0; i < rows.Count; i++)
                {
                    PanelRow r = rows[i];
                    bool hot = i == hover && r.Interactive;
                    switch (r.Kind)
                    {
                        case RowKind.Chip: DrawGlassChip(g, r); break;
                        case RowKind.Tile: DrawGlassTile(g, r, hot); break;
                        case RowKind.Round: DrawGlassRound(g, r, hot); break;
                        case RowKind.Media: DrawGlassMedia(g, r, hot); break;
                        case RowKind.Slider: DrawGlassSlider(g, r, hot); break;
                        case RowKind.GlassTitle: DrawGlassTitle(g, r); break;
                        case RowKind.AppRow: DrawGlassApp(g, r, hot); break;
                        case RowKind.AppDetail: DrawAppDetail(g,r);break;
                    case RowKind.Header: DrawGlassHint(g, r); break;
                    }
                }
            }
        }

        static void DrawSafe(Graphics g, string s, Font f, Brush b, Rectangle rc, StringFormat fmt)
        {
            s = Zh.T(s); s = Typography.Safe(s);
            Gfx.DrawString(g, s, Typography.FontFor(f, s), b, rc, fmt);
        }

        static int TextWidth(Graphics g, string s, Font f, int max)
        {
            s = Typography.Safe(s);
            if (string.IsNullOrEmpty(s)) return 0;
            return Math.Min(max, (int)Math.Ceiling(g.MeasureString(s, Typography.FontFor(f, s), new PointF(0, 0), StringFormat.GenericTypographic).Width) + 2);
        }

        void RenderContent()
        {
            float oldReveal = LiquidGlass.Reveal;
            LiquidGlass.Reveal = (float)Math.Max(0, Math.Min(1, open.Value));
            var sw = Stopwatch.StartNew();
            try { RenderContentCore(); }
            finally
            {
                LiquidGlass.Reveal = oldReveal;
                GlassPerf.ReportFrame(sw.Elapsed.TotalMilliseconds);
            }
        }

        void RenderContentCore()
        {
            if (content == null || content.Width != Width || content.Height != Height)
            {
                if (content != null) content.Dispose();
                content = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb); // premultiplied = fastest to blit
            }
            else
            {
                // Reuse the surface while a panel is animating/hovering: allocating a
                // new full-size bitmap every frame was the main GC spike in the old
                // panel loop.
                using (Graphics cg = Graphics.FromImage(content)) cg.Clear(Color.Transparent);
            }
            if (glass) { RenderGlass(); return; }

            bool light = Theme.Light; // white in light mode, dark grey in dark mode
            Color text = light ? Palette.TextPrimary : Palette.TextPrimaryDark;
            Color muted = light ? Palette.TextSecondary : Palette.TextSecondaryDark;
            Color accent = Palette.Accent;
            Color hoverFill = light ? Palette.MenuHoverLight : Palette.MenuHoverDark; // same grey as the menus, no blue

            using (Graphics g = Graphics.FromImage(content))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Typography.Prepare(g);

                var panel = new RectangleF(Gutter, Gutter, panelWidth, panelHeight);

                // Soft, short shadow: a few widening, very faint rounded rects.
                for (int i = 6; i >= 1; i--)
                {
                    RectangleF s = panel;
                    s.Inflate(i * 1.5f, i * 1.5f);
                    s.Offset(0, i * 0.8f);
                    using (GraphicsPath sp = Layered.RoundedRect(s, Radius + i * 1.5f))
                    using (var sb = new SolidBrush(Color.FromArgb(5, 0, 0, 0)))
                        g.FillPath(sb, sp);
                }

                // Glass body: tinted fill, a soft sheen that fades from the top, and a thin rim that is brightest
                // along the top edge. The same recipe is used by the bar and the dock.
                // Panel body: follows the system theme so text always has contrast; in dark mode it is a
                // near-solid deep grey, in light mode a near-solid milky white.
                if (LiquidGlass.Active)
                {
                    Color scrim = light ? Palette.Alpha(Palette.CardLight, 150) : Palette.Alpha(Palette.SurfaceDark, 118);
                    DrawGlass(g, Rectangle.Round(panel), Radius, false, 0, backdrop,
                        new Point(backdropRect.X - Left, backdropRect.Y - Top), scrim,
                        new Point(Left, Top), backdropSharp);
                }
                else
                {
                    Color panelFill = light ? Color.FromArgb(234, 246, 246, 249) : PanelTint;
                    using (GraphicsPath path = Layered.RoundedRect(panel, Radius))
                    using (var fill = new SolidBrush(panelFill)) // near-solid status panel over the blurred desktop snapshot
                    using (var rim = new Pen(light ? Color.FromArgb(34, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255), 1f))
                    {
                        if (backdrop != null)
                            using (var tex = new TextureBrush(backdrop, WrapMode.Clamp))
                            {
                                tex.TranslateTransform(backdropRect.X - Left, backdropRect.Y - Top);
                                g.FillPath(tex, path);
                            }
                        g.FillPath(fill, path);
                        g.DrawPath(rim, path);
                    }
                }

                var left = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                var right = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisCharacter };

                using (var textBrush = new SolidBrush(text))
                using (var mutedBrush = new SolidBrush(muted))
                using (var accentBrush = new SolidBrush(accent))
                {
                    for (int i = 0; i < rows.Count; i++)
                    {
                        PanelRow r = rows[i];
                        Rectangle rc = r.Rect;
                        bool hot = i == hover && r.Interactive;

                        switch (r.Kind)
                        {
                            case RowKind.Title:
                                Gfx.DrawString(g, r.Text, semibold, textBrush, new Rectangle(rc.Left + 6, rc.Top, rc.Width - 70, rc.Height), left);
                                if (r.Toggle.HasValue)
                                {
                                    r.ToggleRect = new Rectangle(rc.Right - 50, rc.Top + (rc.Height - 24) / 2, 42, 24);
                                    DrawSwitch(g, r.ToggleRect, r.Toggle.Value, light);
                                }
                                break;

                            case RowKind.Big:
                                Gfx.DrawString(g, r.Text, big, textBrush, new Rectangle(rc.Left + 6, rc.Top, rc.Width - 12, rc.Height * 46 / 66), left);
                                Gfx.DrawString(g, r.Sub, small, mutedBrush, new Rectangle(rc.Left + 8, rc.Top + rc.Height * 46 / 66, rc.Width - 16, rc.Height * 20 / 66), left);
                                break;

                            case RowKind.Info:
                                int labelW = TextWidth(g, r.Text, body, rc.Width / 2);
                                DrawSafe(g, r.Text, body, mutedBrush, new Rectangle(rc.Left + 6, rc.Top, labelW, rc.Height), left);
                                DrawSafe(g, r.Sub, body, textBrush, new Rectangle(rc.Left + 14 + labelW, rc.Top, rc.Width - 20 - labelW, rc.Height), right);
                                break;

                            case RowKind.Header:
                                // Translate first: the old order upper-cased the English label, so Zh.T never matched.
                                Gfx.DrawString(g, Zh.T(r.Text ?? "").ToUpperInvariant(), header, mutedBrush, new Rectangle(rc.Left + 6, rc.Top + 4, rc.Width - 12, rc.Height - 4), left);
                                break;

                            case RowKind.Item:
                                if (hot) FillRound(g, rc, 9, hoverFill);
                                if (r.Checked) Gfx.DrawString(g, "✓", body, textBrush, new Rectangle(rc.Left + 8, rc.Top, 20, rc.Height), left);
                                // The right-hand text takes the width it needs (up to 55%); the name gets the rest.
                                int subW = TextWidth(g, r.Sub, small, (rc.Width - 30) * 55 / 100);
                                DrawSafe(g, r.Text, body, textBrush, new Rectangle(rc.Left + 30, rc.Top, rc.Width - 38 - (subW == 0 ? 0 : subW + 8), rc.Height), left);
                                if (subW > 0) DrawSafe(g, r.Sub, small, mutedBrush, new Rectangle(rc.Right - 8 - subW, rc.Top, subW, rc.Height), right);
                                if (r.Spin) DrawSpinner(g, rc.Right - 18, rc.Top + rc.Height / 2f, muted);
                                break;

                            case RowKind.Button:
                                if (hot) FillRound(g, rc, 9, hoverFill);
                                Gfx.DrawString(g, r.Text, body, textBrush, new Rectangle(rc.Left + 30, rc.Top, rc.Width - 40, rc.Height), left);
                                break;

                            case RowKind.Slider:
                                DrawSlider(g, r, accent, light);
                                break;

                            case RowKind.Tile:
                                DrawTile(g, r, light);
                                break;

                            default:
                                using (var pen = new Pen(light ? Color.FromArgb(34, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255)))
                                    g.DrawLine(pen, rc.Left + 8, rc.Top + rc.Height / 2, rc.Right - 8, rc.Top + rc.Height / 2);
                                break;
                        }
                    }
                }
            }
        }

        static void FillRound(Graphics g, Rectangle r, float radius, Color c)
        {
            using (GraphicsPath p = Layered.RoundedRect(r, radius))
            using (var b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        // macOS activity indicator: eight spokes, the bright one stepping round every 90 ms.
        static int SpinFrame { get { return (int)(Stopwatch.GetTimestamp() / (Stopwatch.Frequency * 9 / 100) % 8); } }
        int spinShown = -1;

        static void DrawSpinner(Graphics g, float cx, float cy, Color c)
        {
            int frame = SpinFrame;
            float k = PanelRow.Scale;
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                float dx = (float)Math.Cos(a) * k, dy = (float)Math.Sin(a) * k;
                using (var pen = new Pen(Color.FromArgb(255 - ((frame - i + 8) % 8) * 28, c), 2f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(pen, cx + dx * 3.5f, cy + dy * 3.5f, cx + dx * 7f, cy + dy * 7f);
            }
        }

        static void DrawSwitch(Graphics g, Rectangle r, bool on, bool light)
        {
            Color track = on ? Palette.Success : (light ? Color.FromArgb(70, 120, 120, 128) : Color.FromArgb(90, 120, 120, 128));
            FillRound(g, r, r.Height / 2f, track);
            int knob = r.Height - 4;
            int kx = on ? r.Right - knob - 2 : r.Left + 2;
            using (var shadow = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
                g.FillEllipse(shadow, kx, r.Top + 3, knob, knob);
            g.FillEllipse(Brushes.White, kx, r.Top + 2, knob, knob);
        }

        // Track runs between the two speaker glyphs.
        static Rectangle SliderTrack(Rectangle row)
        {
            return new Rectangle(row.Left + 34, row.Top + (row.Height - 8) / 2, row.Width - 68, 8);
        }

        void DrawSlider(Graphics g, PanelRow r, Color accent, bool light)
        {
            Rectangle track = SliderTrack(r.Rect);
            Color fillColor = accent;
            if (r.Card)
            {
                // Display / Sound card: rounded glass, label on top, thin white track underneath, no knob.
                FillRound(g, r.Rect, 24, light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255));
                using (var lb = new SolidBrush(light ? Color.FromArgb(255, 28, 28, 30) : Color.FromArgb(255, 245, 245, 250)))
                using (var lf = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center })
                    Gfx.DrawString(g, r.Text ?? "", tileTitle, lb, new Rectangle(r.Rect.Left + 18, r.Rect.Top + 8, r.Rect.Width - 36, 20), lf);
                track = new Rectangle(track.Left, r.Rect.Top + 40, track.Width, 6);
                if (!light) fillColor = Color.White;
            }
            float rad = track.Height / 2f;
            FillRound(g, track, rad, light ? Color.FromArgb(50, 0, 0, 0) : Color.FromArgb(60, 255, 255, 255));

            int filled = (int)Math.Round(track.Width * Math.Max(0, Math.Min(1, r.Value)));
            if (filled > 0) FillRound(g, new Rectangle(track.Left, track.Top, Math.Max(track.Height, filled), track.Height), rad, fillColor);

            if (!r.Card)
            {
                int kx = track.Left + filled - 8;
                using (var shadow = new SolidBrush(Color.FromArgb(50, 0, 0, 0)))
                    g.FillEllipse(shadow, kx, track.Top - 3, 17, 17);
                g.FillEllipse(Brushes.White, kx, track.Top - 4, 17, 17);
            }

            float cy = track.Top + track.Height / 2f;
            Color glyph = light ? Color.FromArgb(120, 60, 60, 67) : Color.FromArgb(170, 235, 235, 245);
            using (var b = new SolidBrush(glyph))
            {
                if (r.Sun)
                {
                    // Brightness: small sun on the left, large sun on the right.
                    g.FillEllipse(b, r.Rect.Left + 10, cy - 3.5f, 7, 7);
                    g.FillEllipse(b, r.Rect.Right - 26, cy - 8, 16, 16);
                }
                else
                {
                    var speaker = new[] { new PointF(0, 4), new PointF(3.5f, 4), new PointF(7, 0.5f), new PointF(7, 11.5f), new PointF(3.5f, 8), new PointF(0, 8) };
                    DrawPolygon(g, b, speaker, r.Rect.Left + 8, cy - 6);
                    DrawPolygon(g, b, speaker, r.Rect.Right - 25, cy - 7, 1.35f);
                }
            }
        }

        static void DrawPolygon(Graphics g, Brush b, PointF[] pts, float ox, float oy, float scale = 1f)
        {
            g.FillPolygon(b, pts.Select(p => new PointF(ox + p.X * scale, oy + p.Y * scale)).ToArray());
        }

        // Draws the cached panel bitmap with the current spring scale/opacity and hands it to Windows.
        void Compose()
        {
            if (!IsHandleCreated || content == null) return;
            if (surface == null) surface = new Surface(Width, Height);

            float p = (float)Math.Max(0, Math.Min(1, open.Value));
            float alpha = p; // spring alpha, clamped during the opening overshoot
            // A small scale is enough to read as the sheet unfolding; the rim/refraction
            // are drawn with the same Reveal value, so all three components move together.
            float scale = 0.965f + 0.035f * p;
            float ox = anchor.X - Left, oy = Gutter;

            var m = new ColorMatrix { Matrix00 = 1, Matrix11 = 1, Matrix22 = 1, Matrix33 = alpha, Matrix44 = 1 };
            fade.SetColorMatrix(m);

            using (Graphics g = surface.Begin())
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.TranslateTransform(ox, oy);
                g.ScaleTransform(scale, scale);
                g.TranslateTransform(-ox, -oy);
                // Settled and fully opaque: a plain copy is much cheaper than a color-matrix blit.
                if (alpha >= 0.999f && Math.Abs(scale - 1f) < 0.0005f) g.DrawImageUnscaled(content, 0, 0);
                else g.DrawImage(content, new Rectangle(0, 0, Width, Height), 0, 0, Width, Height, GraphicsUnit.Pixel, fade);

                if (dragRow != null && dragActive)
                {
                    g.ResetTransform();
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    PanelRow t = DragTarget(dragNow);
                    if (t != null)
                        using (var path = Layered.RoundedRect(Rectangle.Inflate(t.Rect, 2, 2), 22))
                        using (var pen = new Pen(Color.FromArgb(230, 255, 255, 255), 2.5f))
                            g.DrawPath(pen, path);
                    // Lifted preview of the tile under the cursor, slightly translucent.
                    Rectangle src = dragRow.Rect;
                    Rectangle dst = new Rectangle(dragNow.X - dragFrom.X + src.X, dragNow.Y - dragFrom.Y + src.Y, src.Width, src.Height);
                    var gm = new ColorMatrix { Matrix00 = 1, Matrix11 = 1, Matrix22 = 1, Matrix33 = 0.82f, Matrix44 = 1 };
                    using (var ia = new ImageAttributes())
                    {
                        ia.SetColorMatrix(gm);
                        g.DrawImage(content, dst, src.X, src.Y, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                    }
                }
            }
            surface.Present(Handle, Left, Top);
        }

        // ---------- animation + input polling ----------

        void Step()
        {
            ticks++;

            double dt = clock.Next();
            // Spring, not an opacity ramp: opening is slightly under-damped, closing is
            // critically damped so the sheet never swings back past the anchor.
            open.Step(closing ? 0 : 1, closing ? CloseOmega : OpenOmega, closing ? CloseZeta : OpenZeta, dt);
            bool settled = !closing && open.IsSettled(1, 0.004);

            if (closing && open.Value < 0.03)
            {
                Close();
                return;
            }

            // The first press can be consumed by another top-most/transparent surface before this
            // no-activate layered window sees WM_LBUTTONDOWN.  In that case OnMouseDown never sets
            // dragging, so the old polling below had nothing to follow.  Start the drag from the
            // physical button edge as well, but only when the pointer is actually on a slider.
            bool left = LeftHeld();
            if (settled && !closing && dragging == null && left && !wasLeftDown && open.Value >= 0.999
                && Bounds.Contains(Cursor.Position))
            {
                Point local = InPanel(PointToClient(Cursor.Position));
                foreach (PanelRow r in rows)
                {
                    if (r.Kind != RowKind.Slider || !r.Rect.Contains(local)) continue;
                    if (r.Extra != null && r.ExtraRect.Contains(local)) continue;
                    dragging = r;
                    try { Capture = true; } catch { }
                    SetSlider(r, local.X);
                    break;
                }
            }
            wasLeftDown = left;

            // A ShowWithoutActivation layered panel does not reliably keep mouse capture.  Detect the
            // release from the physical button state, and never gate that check on the fade having
            // settled: a panel that starts closing mid-drag used to keep `dragging` alive, so the next
            // open let the slider follow the bare pointer.
            if (dragging != null && !LeftHeld())
            {
                PanelRow row = dragging;
                dragging = null;
                Capture = false;
                if (row.Committed != null) { try { row.Committed(row.Value); } catch { } }
            }
            if (settled && open.Value >= 0.999 && dragging != null)
            {
                SetSlider(dragging, InPanel(PointToClient(Cursor.Position)).X);
            }

            bool tilesMoved = StepTiles(dt);
            tilesMoved |= StepLayout(dt);
            if (tilesMoved) RenderContent();
            // While the spring is moving, re-bake the sheet so the rim, refraction and
            // alpha all follow the same curve. Once settled the cached bitmap is reused.
            if (!settled && LiquidGlass.Active)
            {
                RenderContent();
                Compose();
            }
            else if (!settled || dragging != null || tilesMoved) Compose(); // nothing to redraw while the panel just sits there
            if (settled && !settledLast)
            {
                RenderContent();
                Compose();
            }
            settledLast = settled;
            if (GlassPerf.Version != perfVersion)
            {
                perfVersion = GlassPerf.Version;
                RenderContent();
                Compose();
            }
            if (settled && dragging == null && !tilesMoved) { if (vd.Active) vd.Sleep(); timer.Interval = 15; if (!timer.Enabled) timer.Start(); }
            else if (!vd.Active) { timer.Stop(); vd.Wake(); } // moving: one step per refresh of this monitor

            // The liquid highlight drifts even when the pointer is still. 8 fps on the
            // already-composited panel bitmap is enough to read as flow without a new
            // animation loop or a second background capture. The governor turns this
            // loop off as soon as the material falls back to static frost.
            if (settled && !closing && LiquidGlass.Active && !GlassPerf.Degraded && ticks % 12 == 0)
            {
                RenderContent();
                Compose();
            }

            if (settled && !closing && rows.Any(r => r.Spin) && spinShown != SpinFrame) { spinShown = SpinFrame; RenderContent(); Compose(); }

            if (settled || ticks % 2 == 0) PollInput(); // every tick once idle, so a quick tap outside is not missed
        }

        // Glass layout: rows glide to their new place and size (soft ease-out) after a reorder, resize or add/remove.
        bool StepLayout(double dt)
        {
            if (!glass) return false;
            bool moved = false;
            double k = 1 - Math.Exp(-Math.Min(dt, 0.05) * 11); // gentle ease-out so resizes and moves settle softly
            foreach (PanelRow r in rows)
            {
                if (!r.HasShown || r.Fixed.IsEmpty) continue;
                RectangleF t = r.Fixed, s = r.Shown;
                if (Math.Abs(t.X - s.X) + Math.Abs(t.Y - s.Y) + Math.Abs(t.Width - s.Width) + Math.Abs(t.Height - s.Height) < 0.6f) s = t;
                else
                {
                    s = new RectangleF(s.X + (t.X - s.X) * (float)k, s.Y + (t.Y - s.Y) * (float)k, s.Width + (t.Width - s.Width) * (float)k, s.Height + (t.Height - s.Height) * (float)k);
                    moved = true;
                }
                r.Shown = s;
                r.Rect = new Rectangle(Gutter + (int)Math.Round(s.X), Gutter + (int)Math.Round(s.Y), (int)Math.Round(s.Width), (int)Math.Round(s.Height));
            }
            return moved;
        }

        // Eases each tile's colour toward its on/off state. Returns true while any tile is still moving.
        bool StepTiles(double dt)
        {
            bool moved = false;
            foreach (PanelRow r in rows)
            {
                if (r.Kind != RowKind.Tile) continue;
                double target = r.Active ? 1 : 0;
                if (Math.Abs(target - r.Anim) < 0.002) { r.Anim = target; continue; }
                r.Anim += (target - r.Anim) * (1 - Math.Exp(-dt * 14)); // about a quarter second
                moved = true;
            }
            return moved;
        }

        static Color Lerp(Color a, Color b, double t)
        {
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                                  (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // Control Center pill: rounded tile, round icon, title and subtitle. Colours cross-fade with Anim.
        void DrawTile(Graphics g, PanelRow r, bool light)
        {
            Rectangle rc = r.Rect;
            double t = Math.Max(0, Math.Min(1, r.Anim));

            Color offFill = light ? Color.FromArgb(22, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255);
            // As in the reference, only Dark Mode turns the whole pill white; the others keep the glass and light up the icon.
            // Dark Mode "on" pill contrasts with the panel: dark on the white panel, light on the dark grey one.
            Color onFill = r.WhiteWhenOn ? (light ? Color.FromArgb(255, 44, 44, 46) : Color.FromArgb(255, 245, 245, 250)) : offFill;
            FillRound(g, rc, rc.Height / 2f, Lerp(offFill, onFill, t));

            Rectangle ic = new Rectangle(rc.Left + 14, rc.Top + (rc.Height - 36) / 2, 36, 36);
            Color iconOff = light ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(60, 255, 255, 255);
            Color iconOn = CcGlyphs.Accent(r.Glyph);
            Color glyphOff = light ? Color.FromArgb(255, 28, 28, 30) : Color.FromArgb(255, 245, 245, 250);
            Color textOff = light ? Color.FromArgb(255, 28, 28, 30) : Color.FromArgb(255, 245, 245, 250);
            Color textOn = r.WhiteWhenOn ? (light ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 28, 28, 30)) : textOff;
            Color subOff = light ? Color.FromArgb(150, 60, 60, 67) : Color.FromArgb(150, 235, 235, 245);
            Color subOn = r.WhiteWhenOn ? (light ? Color.FromArgb(200, 255, 255, 255) : Color.FromArgb(170, 28, 28, 30)) : subOff;

            Color iconFill = Lerp(iconOff, iconOn, t);
            using (var b = new SolidBrush(iconFill)) g.FillEllipse(b, ic);
            DrawGlyph(g, r.Glyph, ic, Lerp(glyphOff, Color.White, t));

            var left = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            using (var tb = new SolidBrush(Lerp(textOff, textOn, t)))
                Gfx.DrawString(g, r.Text, tileTitle, tb, new Rectangle(rc.Left + 58, string.IsNullOrEmpty(r.Sub) ? rc.Top + (rc.Height - 20) / 2 : rc.Top + 12, rc.Width - 66, 20), left);
            using (var sb = new SolidBrush(Lerp(subOff, subOn, t)))
                Gfx.DrawString(g, r.Sub ?? "", small, sb, new Rectangle(rc.Left + 58, rc.Top + 32, rc.Width - 66, 18), left);
        }

        static void DrawGlyph(Graphics g, string glyph, Rectangle ic, Color c)
        {
            CcGlyphs.Draw(g, glyph, ic.Left + ic.Width / 2f, ic.Top + ic.Height / 2f, ic.Width / 36f, c);
        }

        void PollInput()
        {
            NativeMethods.POINT p;
            NativeMethods.GetCursorPos(out p);
            var screen = new Point(p.X, p.Y);

            bool escape = (Win32.GetAsyncKeyState(0x1B) & 0x8000) != 0;
            if (escape && !wasEscape) BeginClose();
            wasEscape = escape;

            bool down = (Win32.GetAsyncKeyState(0x01) & 0x8000) != 0 || (Win32.GetAsyncKeyState(0x02) & 0x8000) != 0;
            // A panel opened by a click elsewhere (control centre row, menu item) must not die on the
            // very press that opened it: prime the edge detector, and ignore outside clicks for a moment.
            if (!primed) { primed = true; wasDown = down; wasEscape = escape; }
            if (down && !wasDown && unchecked(Environment.TickCount - shownAt) > 320 && !Bounds.Contains(screen) && screen.Y >= barHeight) BeginClose();
            wasDown = down;

            if (dragging != null) return;
            int index = -1;
            if (Bounds.Contains(screen) && open.Value > 0.9)
            {
                Point local = InPanel(PointToClient(screen));
                for (int i = 0; i < rows.Count; i++)
                    if (rows[i].Interactive && rows[i].Rect.Contains(local)) { index = i; break; }
            }
            if (index != hover)
            {
                hover = index;
                RenderContent();
                Compose();
            }
        }

        // ---------- mouse ----------

        // Physical left-button state straight from the OS. Control.MouseButtons is filled from the
        // window's own message queue: when a no-activate layered panel misses the WM_LBUTTONUP
        // (another top-most surface took it), that property keeps reporting "held" and the slider
        // stayed armed, following the bare pointer after a single click.
        static bool LeftHeld()
        {
            return (Win32.GetAsyncKeyState(0x01) & 0x8000) != 0;
        }

        // Losing the capture is the last moment we can be sure the press is over; without this
        // the drag stayed armed until the next tick, which the idle timer may never deliver.
        // A capture that was refused while the button is genuinely held keeps the polling drag alive.
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (Capture || dragging == null || LeftHeld()) return;
            PanelRow row = dragging;
            dragging = null;
            if (row.Committed != null) { try { row.Committed(row.Value); } catch { } }
        }

        void SetSlider(PanelRow r, int x)
        {
            Rectangle track = Track(r);
            r.Value = Math.Max(0, Math.Min(1, (x - track.Left) / (double)track.Width));
            if (r.ValueChanged != null) r.ValueChanged(r.Value);
            RenderContent();
            Compose();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            foreach (PanelRow r in rows)
            {
                if (r.Kind == RowKind.Slider && r.Rect.Contains(InPanel(e)) && !(r.Extra != null && r.ExtraRect.Contains(InPanel(e))))
                {
                    dragging = r;
                    Capture = true;
                    SetSlider(r, e.X);
                    return;
                }
            }
            // Edit mode: pressing a draggable tile (not one of its small buttons) may start a reorder drag.
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                PanelRow r = rows[i];
                if (!r.Rect.Contains(InPanel(e))) continue;
                if (r.Resize != null)
                {
                    resizeRow = r; resizeFrom = InPanel(e); Capture = true;
                    r.Resize(0, 0, false);
                    return;
                }
                if (r.DragId != null)
                {
                    dragRow = r; dragFrom = InPanel(e); dragNow = InPanel(e); dragActive = false;
                    Capture = true;
                }
                return;
            }
        }

        PanelRow DragTarget(Point p)
        {
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                PanelRow r = rows[i];
                if (r.DragId != null && r.DragId != dragRow.DragId && r.Rect.Contains(p)) return r;
            }
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging != null)
            {
                // Only the left button drags a slider: a pointer move with the button up must never
                // move it, even if a WM_LBUTTONUP was swallowed while the capture sat elsewhere.
                if (!LeftHeld())
                {
                    PanelRow row = dragging;
                    dragging = null;
                    Capture = false;
                    if (row.Committed != null) { try { row.Committed(row.Value); } catch { } }
                }
                else SetSlider(dragging, e.X);
            }
            if (resizeRow != null) resizeRow.Resize(e.X - resizeFrom.X, e.Y - resizeFrom.Y, false);
            if (dragRow != null)
            {
                dragNow = InPanel(e);
                if (!dragActive && (Math.Abs(e.X - dragFrom.X) > 6 || Math.Abs(e.Y - dragFrom.Y) > 6)) dragActive = true;
                if (dragActive) Compose();
            }

            // Keep the pointer-tracked rim responsive inside one row. The old timer only
            // re-baked when the hovered row changed, so sliding along a button froze the
            // highlight. Throttled to ~30 fps and skipped entirely when the governor has
            // fallen back to static frost.
            if (LiquidGlass.Active && !GlassPerf.Degraded && !closing && open.Value > 0.9)
            {
                int now = Environment.TickCount;
                if (unchecked(now - lastLiquidMove) >= 33)
                {
                    lastLiquidMove = now;
                    RenderContent();
                    Compose();
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (resizeRow != null)
            {
                PanelRow rr = resizeRow;
                resizeRow = null; Capture = false;
                rr.Resize(e.X - resizeFrom.X, e.Y - resizeFrom.Y, true);
                return;
            }
            if (dragRow != null)
            {
                PanelRow src = dragRow;
                bool was = dragActive;
                dragRow = null; dragActive = false; Capture = false;
                if (was)
                {
                    PanelRow t = null;
                    for (int i = rows.Count - 1; i >= 0; i--)
                        if (rows[i].DragId != null && rows[i].DragId != src.DragId && rows[i].Rect.Contains(InPanel(e))) { t = rows[i]; break; }
                    if (t != null && src.Drop != null) src.Drop(t.DragId);
                    else { RenderContent(); Compose(); }
                    return;
                }
            }
            if (dragging != null)
            {
                PanelRow row = dragging;
                dragging = null;
                Capture = false;
                // A drag writes the cheap scalar on every move; settle once on release so the
                // endpoint ends on the exact level the knob shows.
                if (row.Committed != null) { try { row.Committed(row.Value); } catch { } }
                return;
            }
            if (e.Button == MouseButtons.Right)
            {
                Point rp = InPanel(e);
                for (int ri = rows.Count - 1; ri >= 0; ri--)
                    if (rows[ri].RightClick != null && rows[ri].Rect.Contains(rp)) { rows[ri].RightClick(); break; }
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            for (int ri = rows.Count - 1; ri >= 0; ri--) // topmost first: edit-mode buttons sit over their tile
            {
                PanelRow r = rows[ri];
                // Lock pin toggles the lock; a locked row ignores the quit item.
                if (r.LockClick != null && r.PinRect.Contains(InPanel(e)))
                {
                    r.LockClick();
                    RenderContent();
                    Compose();
                    return;
                }
                if (r.Extra != null && r.ExtraRect.Contains(InPanel(e)))
                { if(r.Kind!=RowKind.AppRow)BeginClose(); if (!r.Locked) r.Extra(); return; }
                foreach (var h in r.Hits)
                    if (h.Key.Contains(InPanel(e))) { h.Value(); RenderContent(); Compose(); return; }
                if (r.Toggle.HasValue && r.ToggleRect.Contains(InPanel(e)))
                {
                    r.Toggle = !r.Toggle.Value;
                    if (r.Toggled != null) r.Toggled(r.Toggle.Value);
                    RenderContent();
                    Compose();
                    return;
                }
                if (r.Click != null && r.Rect.Contains(InPanel(e)))
                {
                    Action click = r.Click;
                    if (r.KeepOpen)
                    {
                        click();
                        RenderContent();
                        Compose();
                    }
                    else
                    {
                        BeginClose();
                        click();
                    }
                    return;
                }
            }
        }
    }

    // Builds the content for each status icon and fills in slow data (networks, devices) in the background.
    static class Panels
    {
        const int Width = 330;
        const int CcWidth = 360;              // Control Center is a little wider than the status pop-ups
        const int AppsWidth = 400;

        static int Sx(int v) { return (int)Math.Round(v * PanelRow.Scale); }

        // Raised when a panel asks for another panel (Control Center -> Wi-Fi, for example).
        public static event Action<string> Navigate;

        static Action Open(string target)
        {
            return () => { try { ShellOpen.Open(target); } catch { } };
        }

        static Action Go(string id)
        {
            return () => { if (Navigate != null) Navigate(id); };
        }

        public static GlassPanel Create(string id, Point anchor, int barHeight, Action closed)
        {
            PanelRow.Scale = Math.Max(1f, Dpi.Of(new Rectangle(anchor, new Size(1, 1))));
            string fdpi = Environment.GetEnvironmentVariable("VD_FORCE_DPI");
            float forceDpi;
            if (!string.IsNullOrEmpty(fdpi) && float.TryParse(fdpi, out forceDpi) && forceDpi > 0.1f) PanelRow.Scale = forceDpi;
            float s0 = PanelRow.Scale;
            List<PanelRow> rows;
            switch (id)
            {
                case "wifi": rows = new List<PanelRow> { PanelRow.Title("Wi-Fi"), PanelRow.Info("Status", "Scanning...") }; break;
                case "bluetooth": rows = new List<PanelRow> { PanelRow.Title("Bluetooth"), PanelRow.Info("Status", "Checking...") }; break;
                case "sound": soundPick = null; rows = SoundRows(null, AudioOut.Devices(true), AudioOut.DefaultId()); break;
                case "battery": rows = BatteryRows(); break;
                case "control": rows = new List<PanelRow>(); break;
                case "apps": rows = new List<PanelRow>(); break;
                case "nightlight": rows = NightLightRows(); break;
                default: rows = ProfileRows(); break;
            }

            var panel = new GlassPanel(id == "control" ? Sx(CcWidth) : id == "apps" ? Sx(AppsWidth) : Width, rows, anchor, barHeight, closed,id=="apps");
            panel.BaseScale = s0;
            if (id == "control" || id == "apps") { panel.GlassCard = id == "apps"; panel.EnableGlass(); }
            if(id=="apps"){
                panel.Scanning=true;panel.SetRows(AppsRows(panel));panel.Scanning=false;
                panel.Shown+=delegate{RefreshApps(panel);};
            }
            // Rebuild hooks: used when the sheet has to shrink to fit a short desktop. They run at
            // whatever PanelRow.Scale is current, so type and geometry shrink together, in vector.
            if (id == "control") panel.RebuildRows = delegate { panel.SetRows(ControlRows(panel, true)); };
            if (id == "apps") panel.RebuildRows = delegate { panel.SetRows(AppsRows(panel)); };

            if (id == "wifi") { Background(panel, () => WifiRows(panel)); Background(panel, () => WifiRows(panel, true)); } // cached list at once, fresh scan after
            else if (id == "bluetooth") Background(panel, () => BluetoothRows(panel));
            else if (id == "nightlight" && NightLight.NeedsRead) Background(panel, () => { NightLight.ReadActual(); return NightLightRows(); });
            else if (id == "control")
            {
                ccEdit = false;
                // Cached values paint the panel at once; the live pass (Wi-Fi scan, WMI, radios) then replaces them.
                if (ccWarm) Background(panel, () => ControlRows(panel, true));
                Background(panel, () => ControlRows(panel));
            }
            return panel;
        }

        // Headless render used by "--panel-shot <id> <png>" while iterating on panel layout.
        // Two optional switches for layout probes: VD_SHOT_Y (anchor Y) and VD_FORCE_DPI (pretend a
        // different display scale), so the same screen can be checked against short-height layouts.
        public static int Shot(string id, string path)
        {
            Application.EnableVisualStyles();
            int ay = 80;
            string sy = Environment.GetEnvironmentVariable("VD_SHOT_Y");
            if (!string.IsNullOrEmpty(sy)) int.TryParse(sy, out ay);
            using (var panel = Create(id, new Point(200, ay), 30, null))
            {
                panel.Show();
                // Wait for the first paint instead of a fixed 120 ms: the snapshot below reads
                // the surface the paint loop has already composed.
                var painted = new System.Threading.ManualResetEventSlim(false);
                panel.Paint += (s, e) => painted.Set();
                panel.Refresh();
                painted.Wait(1000);
                Application.DoEvents();
                using (Bitmap bmp = panel.Snapshot())
                {
                    if (bmp == null) return 1;
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
                return 0;
            }
        }

        // ---------- All background apps ----------

        // A late recheck only updates the status. A replacement process never inherits
        // the previous confirmation or receives another exit request.
        static List<DockForm.AppRun> ScanAfterExit(List<DockForm.ExitTicket> watch){
            var next=DockForm.RunningAppsSnapshot();
            try{
                if(watch.Count==0)return next;
                var hidden=watch.Where(ticket=>DockForm.MayStop(ticket,true)).ToList();
                if(hidden.Count!=1)return next;
                var t=hidden[0];
                var match=next.Find(a=>string.Equals(a.Target,t.Target,StringComparison.OrdinalIgnoreCase));
                if(match==null){
                    match=new DockForm.AppRun{Name=t.Name,Target=t.Target,Resident=true,Icon=DockForm.AppIcon(t.Target)};
                    next.Insert(0,match);
                }
                if(match.Resident && !match.MultipleOwners && !DockForm.AmbiguousOwners(match) &&
                    match.ResidentSamples.Values.All(id=>id==t.Id) && (match.Remaining==null||match.Remaining.Id==t.Id)){
                    match.ReadOnlyReason=null;
                    match.Remaining=t;next.Remove(match);next.Insert(0,match);
                }
                return next;
            }catch{GlassPanel.ReleaseApps(next);throw;}
        }
        // A newer scan or a confirmation must never inherit an earlier exit action.
        static bool WatchCurrent(GlassPanel panel,int generation){
            return !panel.IsDisposed && generation==panel.ScanGeneration && panel.PendingApp==null && panel.AppsMessage!=null;
        }
        static async void RecheckExit(GlassPanel panel,List<DockForm.ExitTicket> watch,int generation){
            try{
                foreach(int delay in new[]{3200,6500}){
                    await Task.Delay(delay);
                    if(!WatchCurrent(panel,generation))return;
                    string result=await Task.Run(()=>DockForm.ExitStatus(watch));
                    if(!WatchCurrent(panel,generation))return;
                    if(result==panel.AppsMessage)continue;
                    var next=await Task.Run(()=>ScanAfterExit(watch));
                    if(!WatchCurrent(panel,generation)){
                        GlassPanel.ReleaseApps(next);return;
                    }
                    GlassPanel.ReleaseApps(panel.Apps);
                    panel.Apps=next;panel.UsageOrder="";
                    panel.AppsPage=Math.Min(panel.AppsPage,Math.Max(0,(next.Count-1)/PageSize));
                    panel.AppsMessage=result;
                    panel.RebuildRows();
                    generation=++panel.ScanGeneration;
                    TrackUsage(panel,generation);
                }
            }catch(Exception ex){Program.Log(ex);}
        }
        static async void TrackUsage(GlassPanel panel,int generation){
            try{
                while(panel.SamplingApps && panel.ScanGeneration==generation && panel.Apps.Count>0){
                    // One sample per unique owner, including off-screen pages. Only explicit
                    // clicks change the order so a moving metric never moves an exit target.
                    var rows=panel.Apps.ToArray();
                    var data=await Task.Run(()=>rows.Select(a=>AppUsage.Read(a,a.Usage)).ToArray());
                    if(!panel.SamplingApps || generation!=panel.ScanGeneration)return;
                    for(int i=0;i<rows.Length;i++)rows[i].Usage=data[i];
                    // An app may close, minimize to tray, or reopen outside this panel.
                    // Leave confirmation, details and the delayed exit check in control.
                    int? lastScan=panel.LastAutomaticScan;
                    if(data.Any(d=>d.WindowsChanged) && panel.PendingApp==null && panel.DetailApp==null &&
                        !panel.Scanning && panel.AppsMessage==null && Control.MouseButtons==MouseButtons.None &&
                        (!lastScan.HasValue || unchecked((uint)(Environment.TickCount-lastScan.Value))>=4000)){
                        panel.LastAutomaticScan=Environment.TickCount;
                        RefreshApps(panel);
                        return;
                    }
                    if(!FinishUsageWait(panel))panel.RefreshUsage();
                    await Task.Delay(2000);
                }
            }catch(Exception ex){Program.Log(ex);}
        }
        static async void RefreshApps(GlassPanel panel,int delay=0){
            if(panel.IsDisposed || panel.Scanning)return;
            panel.Scanning=true;
            panel.ScanGeneration++;
            panel.PendingApp=null;
            panel.BatchExit=false;
            panel.SetRows(AppsRows(panel));
            try{
                if(delay>0)await Task.Delay(delay);
                if(panel.IsDisposed)return;
                var watch=panel.ExitWatch;
                if(watch.Count>0){
                    if(panel.ExitWatchCts!=null)panel.ExitWatchCts.Cancel();
                    using(var cts=new CancellationTokenSource()){
                        panel.ExitWatchCts=cts;
                        panel.AppsMessage=await DockForm.ObserveExit(watch,cts.Token);
                        if(ReferenceEquals(panel.ExitWatchCts,cts))panel.ExitWatchCts=null;
                    }
                }
                if(panel.IsDisposed)return;
                var next=await Task.Run(()=>ScanAfterExit(watch));
                if(watch.Count>0){
                    panel.ExitWatch=new List<DockForm.ExitTicket>();panel.AppsFilter=0;
                    RecheckExit(panel,watch,panel.ScanGeneration);
                }
                if(panel.IsDisposed){GlassPanel.ReleaseApps(next);return;}
                GlassPanel.ReleaseApps(panel.Apps);
                panel.Apps=next;
                panel.AppsPage=0;panel.UsageOrder="";
                TrackUsage(panel,panel.ScanGeneration);
            }catch(Exception ex){Program.Log(ex);panel.AppsMessage="扫描未完成，请刷新重试";}
            finally{
                panel.Scanning=false;
                if(!panel.IsDisposed)panel.SetRows(AppsRows(panel));
            }
        }

        const int PageSize=6;
        const string WaitingForCpu="正在采样，读数就绪后自动按 CPU 排序";
        static bool FinishUsageWait(GlassPanel panel){
            if(panel.AppsMessage!=WaitingForCpu)return false;
            if(panel.PendingApp!=null || panel.DetailApp!=null){
                panel.AppsMessage=null;return false;
            }
            if(panel.Apps.Any(a=>AppUsage.Rank(a.Usage,true)>=0)){
                panel.AppsMessage=null;
                OrderUsage(panel,"cpu");
                return true;
            }
            if(++panel.UsageWaits<3)return false;
            panel.AppsMessage="暂时无法读取 CPU，请稍后重试";
            panel.RebuildRows();return true;
        }
        static void OrderUsage(GlassPanel panel,string key){
            if(panel.Scanning || panel.IsDisposed || panel.Apps.Count<2)return;
            bool cpu=key=="cpu";
            panel.PendingApp=null;
            panel.ConfirmationTick=0;
            if(!panel.Apps.Any(a=>AppUsage.Rank(a.Usage,cpu)>=0)){
                panel.UsageWaits=0;panel.AppsMessage=cpu?WaitingForCpu:"暂无可用的内存数据";
                panel.RebuildRows();return;
            }
            var ranked=panel.Apps.OrderByDescending(a=>AppUsage.Rank(a.Usage,cpu)).ToArray();
            panel.Apps.Clear();panel.Apps.AddRange(ranked);
            panel.AppsPage=0;
            panel.AppsMessage=null;
            panel.UsageOrder=key;
            panel.RebuildRows();
        }
        static List<PanelRow> AppDetails(GlassPanel panel,DockForm.AppRun app){
            bool view=app.Resident && app.Remaining==null;
            bool locked=BackgroundLocks.Contains("app#"+app.Target);
            bool force=app.Resident && !view && !locked;
            var detail=new PanelRow{Kind=RowKind.AppDetail,App=app,Active=force};
            if(view){
                detail.Text="仅查看";
                detail.Sub=app.ReadOnlyReason??"无法确认可安全结束的进程";
                detail.Glyph="请在应用菜单或系统托盘中退出。";
            }else if(locked){
                detail.Text="已保护";
                detail.Sub="VineDock 已阻止从此处退出该应用。";
                detail.Glyph="需要退出时，可返回列表解除保护。";
            }else if(force){
                detail.Text="后台驻留  ·  PID "+app.Remaining.Id;
                detail.Sub="没有可正常关闭的窗口，请优先从托盘退出。";
                detail.Glyph="强制结束可能丢失未保存内容。";
            }else{
                detail.Text="可请求退出  ·  "+app.Handles.Count+" 个窗口";
                detail.Sub="发送关闭请求后，会检查进程是否仍在运行。";
                detail.Glyph="如出现保存提示，请在应用中处理。";
            }
            return new List<PanelRow>{
                PanelRow.At(new PanelRow{Kind=RowKind.GlassTitle,Text="应用详情"},Sx(5),Sx(3),Sx(230),Sx(32)),
                PanelRow.At(new PanelRow{Kind=RowKind.Chip,Text="‹ 返回",KeepOpen=true,
                    Click=delegate{panel.DetailApp=null;panel.RebuildRows();}},Sx(AppsWidth-81),Sx(6),Sx(72),Sx(27)),
                PanelRow.At(detail,Sx(6),Sx(47),Sx(AppsWidth-12),Sx(353))
            };
        }
        static int AppGroup(DockForm.AppRun app){
            if(app.Resident && app.Remaining==null)return 4;
            if(BackgroundLocks.Contains("app#"+app.Target))return 3;
            return app.Resident?2:1;
        }
        static readonly string[] GroupNames={"全部","可关闭","驻留","已保护","仅查看"};
        static readonly string[] GroupHints={
            "退出前请保存文件，驻留应用请优先从托盘退出",
            "可发送关闭请求，应用可能提示保存或转入托盘",
            "没有可关闭的窗口，强退可能丢失未保存内容",
            "解除保护前，VineDock 不会从这里退出应用",
            "无法确认安全退出，请在应用菜单或托盘中操作"};
        static List<PanelRow> BatchExitRows(GlassPanel panel,int W,List<DockForm.AppRun> targets){
            int Wp=Sx(AppsWidth);
            var rows=new List<PanelRow>();
            rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.GlassTitle,Text="确认退出以下应用"},Sx(5),Sx(3),W-Sx(20),Sx(32)));
            rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Header,
                Text="只发送正常关闭请求，不会自动强制结束。请先保存文档。"},Sx(8),Sx(40),W-Sx(16),Sx(24)));
            int y=Sx(68);
            foreach(var a in targets.Take(6)){
                int n=Math.Max(1,a.Handles.Count);
                rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Header,
                    Text="•  "+a.Name+"  ·  "+n+" 个窗口"},Sx(12),y,W-Sx(24),Sx(24)));
                y+=Sx(28);
            }
            if(targets.Count>6)
                rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Header,Text="另有 "+(targets.Count-6)+" 个应用未列出"},
                    Sx(12),y,W-Sx(24),Sx(24)));
            y+=Sx(34);
            rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Header,
                Text="确认后逐个核实结果；出现保存提示时请在应用中处理。"},Sx(8),y,W-Sx(16),Sx(32)));
            y+=Sx(40);
            rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Chip,Text="取消",KeepOpen=true,
                Click=delegate{if(!panel.Scanning){panel.BatchExit=false;panel.BatchTick=0;panel.RebuildRows();}}},
                Sx(10),y,Sx(72),Sx(30)));
            bool ready=unchecked((uint)(Environment.TickCount-panel.BatchTick))>=350;
            rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Chip,Text=ready?"确认退出 "+targets.Count+" 个":"请先核对清单",Active=ready,
                KeepOpen=true,Click=delegate{
                    if(panel.Scanning)return;
                    uint elapsed=unchecked((uint)(Environment.TickCount-panel.BatchTick));
                    if(elapsed<350){panel.RebuildRows();return;}
                    if(elapsed>15000){panel.BatchExit=false;panel.RebuildRows();return;}
                    var watch=new List<DockForm.ExitTicket>();
                    foreach(var app in targets)watch.AddRange(DockForm.RequestExit(app));
                    panel.BatchExit=false;panel.BatchTick=0;panel.ExitWatch=watch;
                    panel.AppsMessage=watch.Count>0?"正在核实进程是否退出…":"未发送请求，请检查窗口状态或权限";
                    RefreshApps(panel);
                }},W-Sx(targets.Count>9?150:132),y,Sx(targets.Count>9?140:122),Sx(30)));
            return rows;
        }
        static List<PanelRow> AppsRows(GlassPanel panel){
            var apps=panel.Apps;
            if(panel.DetailApp!=null && !panel.Scanning && apps.Contains(panel.DetailApp))
                return AppDetails(panel,panel.DetailApp);
            panel.DetailApp=null;
            int W=Sx(AppsWidth);
            if(panel.BatchExit && !panel.Scanning){
                var targets=apps.Where(a=>DockForm.CanEndApp(a)).ToList();
                if(targets.Count>0)return BatchExitRows(panel,W,targets);
                panel.BatchExit=false;
            }
            var counts=new int[GroupNames.Length];
            var filtered=new List<DockForm.AppRun>();
            foreach(var app in apps){
                int group=AppGroup(app);
                counts[0]++;counts[group]++;
                if(panel.AppsFilter==0 || panel.AppsFilter==group)filtered.Add(app);
            }
            int pages=(filtered.Count+PageSize-1)/PageSize;
            panel.AppsPage=Math.Max(0,Math.Min(panel.AppsPage,pages-1));
            var rows=new List<PanelRow>();
            rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.GlassTitle,Text="后台应用"},Sx(5),Sx(3),W-Sx(220),Sx(32)));
            if(apps.Count>1){
                foreach(string keyName in new[]{"cpu","ram"}){
                    string order=keyName;
                    bool cpu=order=="cpu";
                    rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Chip,Text=cpu?"CPU ↓":"内存 ↓",Active=panel.UsageOrder==order,
                        KeepOpen=true,Click=delegate{OrderUsage(panel,order);}},W-Sx(cpu?209:140),Sx(6),Sx(62),Sx(27)));
                }
            }
            Action refresh=delegate{panel.AppsMessage=null;RefreshApps(panel);};
            rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Chip,Text=panel.Scanning?"刷新中":"刷新",KeepOpen=true,
                Click=panel.Scanning?null:refresh},W-Sx(69),Sx(6),Sx(60),Sx(27)));
            int offset=6;
            int[] widths={66,83,65,79,79};
            for(int i=0;i<GroupNames.Length;i++){
                int pick=i;
                rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Chip,Text=GroupNames[i]+" "+counts[i],
                    Key="group"+i,Active=panel.AppsFilter==i,KeepOpen=true,Click=delegate{
                        if(panel.Scanning)return;
                        panel.AppsFilter=pick;panel.AppsPage=0;
                        panel.PendingApp=null;panel.ConfirmationTick=0;
                        if(panel.AppsMessage==WaitingForCpu)panel.AppsMessage=null;
                        panel.RebuildRows();
                    }},Sx(offset),Sx(43),Sx(widths[i]),Sx(28)));
                offset+=widths[i]+4;
            }
            string status=panel.Scanning?"正在检查窗口…":apps.Count==0?"未发现可识别的后台窗口":
                filtered.Count==0?"此分类暂无应用，点「全部」查看其他应用":GroupHints[panel.AppsFilter];
            bool canBatch=!panel.Scanning && apps.Any(a=>DockForm.CanEndApp(a));
            rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Header,Text=panel.AppsMessage??status},Sx(7),Sx(74),W-Sx(canBatch?108:14),Sx(25)));
            if(canBatch)
                rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Chip,Text="批量退出",KeepOpen=true,Click=delegate{
                    if(panel.Scanning)return;
                    panel.DetailApp=null;panel.PendingApp=null;panel.AppsMessage=null;
                    panel.BatchExit=true;panel.BatchTick=Environment.TickCount;panel.RebuildRows();
                }},W-Sx(100),Sx(74),Sx(90),Sx(26)));
            int y=Sx(103);
            foreach(var app in filtered.Skip(panel.AppsPage*PageSize).Take(PageSize)){
                var a=app;
                string key="app#"+a.Target;
                var row=new PanelRow{Kind=RowKind.AppRow,App=a,Text=a.Name,Img=a.Icon,Key=key};
                row.Details=delegate{
                    if(panel.Scanning || !panel.Apps.Contains(a))return;
                    panel.PendingApp=null;
                    panel.DetailApp=a;
                    panel.RebuildRows();
                };
                bool force=a.Resident && a.Remaining!=null;
                row.Active=force;
                if(a.Resident && !force)row.Sub=a.ReadOnlyReason??"请通过应用菜单或托盘退出";
                else{
                    row.Locked=BackgroundLocks.Contains(key);
                    row.Checked=!row.Locked && panel.PendingApp==key;
                    row.Sub=row.Locked?"已阻止从此处退出":force?
                        (row.Checked?"强制结束会丢失未保存内容":"后台驻留 · PID "+a.Remaining.Id):
                        row.Checked?"请求退出 · "+a.Handles.Count+" 个窗口":
                        (a.Minimized==a.Handles.Count?"已最小化":"后台运行")+" · "+a.Handles.Count+" 个窗口";
                    row.KeepOpen=true;
                    row.Click=delegate{
                        if(panel.Scanning)return;
                        if(row.Checked){panel.PendingApp=null;panel.RebuildRows();return;}
                        if(force)return;
                        if(DockForm.ActivateApp(a))panel.BeginClose();else refresh();
                    };
                    row.LockClick=delegate{
                        if(panel.Scanning)return;
                        if(!row.Checked)BackgroundLocks.Toggle(key);
                        panel.PendingApp=null;panel.AppsMessage=null;panel.RebuildRows();
                    };
                    if(!row.Locked){
                        row.RightClick=delegate{if(!panel.Scanning){panel.PendingApp=key;panel.ConfirmationTick=Environment.TickCount;panel.RebuildRows();}};
                        row.Extra=delegate{
                            if(panel.Scanning)return;
                            if(!row.Checked){row.RightClick();return;}
                        if(panel.PendingApp!=key || !panel.Apps.Contains(a) || BackgroundLocks.Contains(key))return;
                            uint elapsed=unchecked((uint)(Environment.TickCount-panel.ConfirmationTick));
                            if(elapsed<350){
                                panel.AppsMessage="请核实应用名称后再点确认";panel.RebuildRows();return;
                            }
                            if(elapsed>15000){refresh();return;}
                            if(force){
                                if(!DockForm.StopResident(a.Remaining)){
                                    panel.AppsMessage="未结束，请检查保护、窗口状态或权限";
                                    RefreshApps(panel);return;
                                }
                                panel.ExitWatch=new List<DockForm.ExitTicket>{a.Remaining};
                            }else panel.ExitWatch=DockForm.RequestExit(a);
                            panel.AppsMessage=panel.ExitWatch.Count>0?"正在核实进程是否退出…":"未发送请求，请检查窗口状态或权限";
                            RefreshApps(panel);
                        };
                    }
                }
                rows.Add(PanelRow.At(row,Sx(6),y,W-Sx(12),Sx(74)));y+=Sx(79);
            }
            if(pages>1){
                rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Header,Text=(panel.AppsPage+1)+" / "+pages+" 页"},Sx(10),y,Sx(110),Sx(30)));
                foreach(int step in new[]{-1,1}){
                    int next=panel.AppsPage+step;
                    if(next<0||next>=pages)continue;
                    rows.Add(PanelRow.At(new PanelRow{Kind=RowKind.Chip,Text=step<0?"上一页":"下一页",KeepOpen=true,
                        Click=delegate{if(!panel.Scanning){panel.AppsPage=next;panel.PendingApp=null;panel.RebuildRows();}}},
                        W-Sx(step<0?146:74),y,Sx(66),Sx(29)));
                }
            }
            return rows;
        }

        static void Background(GlassPanel panel, Func<List<PanelRow>> build)
        {
            Task.Run(() =>
            {
                List<PanelRow> rows;
                try { rows = build(); } catch { return; }
                try
                {
                    if (!panel.IsDisposed) panel.BeginInvoke(new Action(() => panel.SetRows(rows)));
                }
                catch { }
            });
        }


        static List<PanelRow> WifiRows(GlassPanel panel, bool rescan = false)
        {
            bool? radio = DeviceFeed.RadioOn("WiFi");
            List<WifiNetwork> networks = radio == false ? new List<WifiNetwork>() : Wifi.Scan(rescan);
            WifiNetwork current = networks.FirstOrDefault(n => n.Connected);

            var rows = new List<PanelRow>();
            rows.Add(PanelRow.Title("Wi-Fi", radio, on => Task.Run(() =>
            {
                DeviceFeed.SetRadio("WiFi", on);
                System.Threading.Thread.Sleep(on ? 2500 : 300);
                Background(panel, () => WifiRows(panel));
            })));

            if (radio == null && SystemInfo.Net == NetKind.Ethernet)
                rows.Add(PanelRow.Info("Ethernet", "Connected"));
            else if (radio == null)
                rows.Add(PanelRow.Info("Wi-Fi", "Not available on this PC"));
            else
                rows.Add(current != null ? PanelRow.Info("Connected", current.Name) : PanelRow.Info("Status", radio == true ? "Not connected" : "Off"));

            if (radio == true)
            {
                rows.Add(PanelRow.Separator());
                rows.Add(PanelRow.Header("Networks"));
                foreach (WifiNetwork net in networks.Take(8))
                {
                    WifiNetwork n = net;
                    string detail = (n.Profile != null ? Zh.T("Saved") : (n.Security == "Open" ? "开放网络" : Zh.T(n.Security))) + "  " + n.Signal + "%";
                    PanelRow item = PanelRow.Item(n.Name, n.Connected ? "Disconnect" : detail, n.Connected, null);
                    item.KeepOpen = true;
                    item.Click = () => WifiClick(panel, item, n);
                    rows.Add(item);
                }
                if (Wifi.LocationBlocked) rows.Add(PanelRow.Item("Location access is off", "Open Settings", false, Open("ms-settings:privacy-location")));
                else if (networks.Count == 0) rows.Add(PanelRow.Info("Networks", rescan ? "None found" : "Scanning..."));
            }
            rows.Add(PanelRow.Separator());
            PanelRow again = PanelRow.Button("Rescan", null);
            again.KeepOpen = true;
            again.Click = () => { again.Text = "Scanning..."; Background(panel, () => WifiRows(panel, true)); };
            rows.Add(again);
            rows.Add(PanelRow.Button("Wi-Fi Settings...", Open("ms-settings:network-wifi")));
            return rows;
        }

        static void WifiClick(GlassPanel panel, PanelRow item, WifiNetwork n)
        {
            if (!n.Connected && n.Profile == null && n.Secured)
            {
                panel.BeginClose();
                if (n.Enterprise) Open("ms-settings:network-wifi")();   // work/school sign-in: Windows handles it
                else WifiPasswordForm.Ask(n, null);
                return;
            }
            item.Sub = n.Connected ? "Disconnecting..." : "Connecting...";
            var ui = System.Threading.SynchronizationContext.Current;
            Task.Run(() =>
            {
                string result = n.Connected ? Wifi.Disconnect(n) : Wifi.Connect(n, null);
                if (n.Connected) System.Threading.Thread.Sleep(1000);
                // A saved password that no longer works: ask for the new one.
                else if (result != null && n.Secured && !n.Enterprise && ui != null) ui.Post(_ => WifiPasswordForm.Ask(n, result), null);
                Background(panel, () =>
                {
                    List<PanelRow> r2 = WifiRows(panel);
                    if (result != null) r2.Insert(2, PanelRow.Info("Error", result));
                    return r2;
                });
            });
        }

        static List<PanelRow> BluetoothRows(GlassPanel panel)
        {
            bool? radio = DeviceFeed.RadioOn("Bluetooth");
            List<BtDevice> devices = radio == true ? BtClassic.Paired() : new List<BtDevice>();
            List<string> le = radio == true ? DeviceFeed.ConnectedBluetooth() : new List<string>();

            if (radio.HasValue) TopBar.BtState = radio == false ? 0 : devices.Any(x => x.Connected) || le.Count > 0 ? 2 : 1;

            var rows = new List<PanelRow>();
            rows.Add(PanelRow.Title("Bluetooth", radio, on => Task.Run(() =>
            {
                DeviceFeed.SetRadio("Bluetooth", on);
                System.Threading.Thread.Sleep(on ? 2000 : 300);
                Background(panel, () => BluetoothRows(panel));
            })));
            if (radio == null)
            {
                rows.Add(PanelRow.Info("Bluetooth", "Not available on this PC"));
            }
            else
            {
                rows.Add(PanelRow.Info("Status", radio == true ? "On" : "Off"));
                if (radio == true)
                {
                    rows.Add(PanelRow.Separator());
                    rows.Add(PanelRow.Header("My devices"));
                    foreach (BtDevice dev in devices.Take(8))
                    {
                        BtDevice d = dev;
                        PanelRow item = PanelRow.Item(d.Name, d.Connected ? "Disconnect" : "Connect", d.Connected, null);
                        item.KeepOpen = true;
                        item.Click = () =>
                        {
                            item.Sub = d.Connected ? "Disconnecting..." : "Connecting...";
                            Task.Run(() =>
                            {
                                BtClassic.SetConnected(d.Address, !d.Connected);
                                System.Threading.Thread.Sleep(1500);
                                Background(panel, () => BluetoothRows(panel));
                            });
                        };
                        rows.Add(item);
                    }
                    foreach (string n in le)
                        if (!devices.Any(x => x.Name == n)) rows.Add(PanelRow.Item(n, "Connected", false, null));
                    if (devices.Count == 0 && le.Count == 0) rows.Add(PanelRow.Info("Devices", "None paired"));
                    NearbyRows(panel, rows);
                }
            }
            rows.Add(PanelRow.Separator());
            rows.Add(PanelRow.Button("Bluetooth Settings...", Open("ms-settings:bluetooth")));
            return rows;
        }

        static void NearbyRows(GlassPanel panel, List<PanelRow> rows)
        {
            rows.Add(PanelRow.Separator());
            rows.Add(PanelRow.Header("Nearby devices"));
            foreach (string[] dev in BtScan.Devices().Take(8))
            {
                string[] d = dev;
                bool busy = d[2] == "Pairing...";
                PanelRow item = PanelRow.Item(d[1], busy ? PairingText : d[2], false, null);
                item.KeepOpen = true;
                item.Spin = busy;
                item.Click = () =>
                {
                    if (item.Spin) return;
                    item.Spin = true; item.Sub = PairingText;
                    Task.Run(() =>
                    {
                        if (BtScan.Pair(d[0])) System.Threading.Thread.Sleep(1500);
                        Background(panel, () => BluetoothRows(panel));
                    });
                };
                rows.Add(item);
            }
            PanelRow scan = PanelRow.Item(BtScan.Scanning ? "Scanning..." : "Scan for devices", null, false, null);
            scan.KeepOpen = true;
            scan.Spin = BtScan.Scanning;
            scan.Click = () =>
            {
                if (scan.Spin) return;
                scan.Spin = true; scan.Text = "Scanning...";
                Task.Run(() => ScanFor(panel, 30));
            };
            rows.Add(scan);
        }

        const string PairingText = "Pairing...        "; // trailing space leaves room for the spinner

        // Runs one discovery pass, refreshing the panel as devices appear; ends early if the panel closes.
        static void ScanFor(GlassPanel panel, int seconds)
        {
            int scan = BtScan.Start(), seen = -1;
            var watch = Stopwatch.StartNew();
            while (!panel.IsDisposed && BtScan.Current(scan) && watch.Elapsed.TotalSeconds < seconds)
            {
                if (seen != BtScan.Version) { seen = BtScan.Version; Background(panel, () => BluetoothRows(panel)); }
                System.Threading.Thread.Sleep(700);
            }
            BtScan.Stop(scan);
            if (!panel.IsDisposed) Background(panel, () => BluetoothRows(panel));
        }

        static string soundPick; // the device just clicked; keeps the tick on it until Windows agrees

        static List<PanelRow> SoundRows(GlassPanel panel, List<AudioOut.Device> outputs, string defaultId)
        {
            float volume = Audio.Volume;
            var rows = new List<PanelRow>();
            rows.Add(PanelRow.Title("Sound"));

            if (volume < 0)
            {
                rows.Add(PanelRow.Info("Output", "No audio device"));
            }
            else
            {
                rows.Add(PanelRow.Slider(volume,
                    v => { if (Audio.Muted) Audio.Muted = false; Audio.SetVolumeQuick((float)v); },
                    v => Audio.SetVolume((float)v)));
                PanelRow mute = PanelRow.Item("Mute", null, Audio.Muted, null);
                mute.KeepOpen = true;
                mute.Click = () => { Audio.Muted = !Audio.Muted; mute.Checked = Audio.Muted; };
                rows.Add(mute);
            }

            var apps = AppVolume.List();
            if (apps.Count > 0)
            {
                rows.Add(PanelRow.Separator());
                rows.Add(PanelRow.Header("Apps"));
                foreach (AppSession a in apps.Take(6)) { AppSession s = a; rows.Add(PanelRow.Info(s.Name, "")); rows.Add(PanelRow.Slider(s.Level, v => s.Set((float)v))); }
            }
            rows.Add(PanelRow.Separator());
            rows.Add(PanelRow.Header("Output"));
            if (outputs == null) rows.Add(PanelRow.Info("Devices", "Loading..."));
            else
            {
                string shownDefault = soundPick ?? defaultId;
                foreach (AudioOut.Device d in outputs.Take(6))
                {
                    AudioOut.Device dev = d;
                    PanelRow row = PanelRow.Item(dev.Name, null, dev.Id == shownDefault, null);
                    row.KeepOpen = true;
                    row.Click = () =>
                    {
                        soundPick = dev.Id;
                        AudioOut.SetDefault(dev.Id);
                        panel.SetRows(SoundRows(panel, AudioOut.Devices(true), AudioOut.DefaultId()));
                        RefreshSoundSoon(panel, dev.Id, 0);
                    };
                    rows.Add(row);
                }
                if (outputs.Count == 0) rows.Add(PanelRow.Info("Devices", "None found"));
            }
            rows.Add(PanelRow.Separator());
            rows.Add(PanelRow.Button("Sound Settings...", Open("ms-settings:sound")));
            return rows;
        }

        // Windows can report the old default for a moment after SetDefaultEndpoint returns, so poll until
        // the wanted device really is the default (max ~1.2 s) and only then redraw the ticks.
        static void RefreshSoundSoon(GlassPanel panel, string want, int tries)
        {
            if (panel == null || panel.IsDisposed) return;
            var timer = new System.Windows.Forms.Timer { Interval = 200 };
            timer.Tick += delegate
            {
                timer.Stop();
                timer.Dispose();
                if (panel.IsDisposed) return;
                string now = AudioOut.DefaultId();
                if (now != want && tries < 6)
                {
                    RefreshSoundSoon(panel, want, tries + 1);
                    return;
                }
                if (now == want) soundPick = null;
                panel.SetRows(SoundRows(panel, AudioOut.Devices(true), now));
            };
            timer.Start();
        }

        static string FormatTime(int seconds)
        {
            if (seconds < 0) return "Calculating...";
            return (seconds / 3600) + " h " + (seconds % 3600) / 60 + " min";
        }

        static int prevSaverLevel = 0; // threshold to restore when Battery Saver is switched off
        static List<PanelRow> BatteryRows()
        {
            SystemInfo.UpdateFast();
            var rows = new List<PanelRow>();
            int saverLvl = SetSys.BatterySaverLevel();
            if (SystemInfo.HasBattery && saverLvl >= 0)
            {
                bool saverOn = SetSys.BatterySaverOn() || saverLvl >= 100;
                rows.Add(PanelRow.Title("Battery", saverOn, on => Task.Run(() =>
                {
                    if (on) { int cur = SetSys.BatterySaverLevel(); if (cur >= 0 && cur < 100) prevSaverLevel = cur; SetSys.SetBatterySaverLevel(100); }
                    else SetSys.SetBatterySaverLevel(prevSaverLevel);
                })));
                rows.Add(PanelRow.Info("Battery Saver", SetSys.BatterySaverOn() ? "On" : saverLvl >= 100 ? "Armed (on when unplugged)" : "Off"));
            }
            else rows.Add(PanelRow.Title("Battery"));

            if (!SystemInfo.HasBattery)
            {
                rows.Add(PanelRow.Info("Battery", "None detected"));
                rows.Add(PanelRow.Info("Power source", "AC power"));
            }
            else
            {
                string status = SystemInfo.Charging ? "Charging" : SystemInfo.OnAc ? "Plugged in, not charging" : "On battery";
                rows.Add(PanelRow.Big(SystemInfo.BatteryPercent + "%", status));
                rows.Add(PanelRow.Info("Power source", SystemInfo.OnAc ? "AC power" : "Battery"));
                if (!SystemInfo.OnAc) rows.Add(PanelRow.Info("Time remaining", FormatTime(SystemInfo.BatterySecondsLeft)));
            }
            rows.Add(PanelRow.Separator());
            rows.Add(PanelRow.Button("Battery Settings...", Open("ms-settings:batterysaver")));
            return rows;
        }

        // Control Center: tiles are picked from a catalog (see CcCatalog) and saved as "@cctiles" in dock.txt. "Edit Controls"
        // switches the panel to edit mode: tap a tile to remove it, tap a "+" chip to add one. Wi-Fi, Bluetooth, Dark Mode,
        // Mute, Night Light, Battery saver, Airplane and Do Not Disturb are set in code; Stage/Mirroring/Project use
        // Windows shortcuts, Widgets toggles VineDock's own desktop widgets, and Lock calls LockWorkStation.
        sealed class CcTile
        {
            public string Id, Name;
            public Func<CcState, PanelRow[]> Build; // one tile, or two round buttons sharing a cell
        }

        sealed class CcState { public bool? Wifi, Bluetooth; public string Ssid; public bool Edit; }

        static readonly string[] CcDefault = { "wifi", "bluetooth", "now", "focus", "stage", "iphone", "widgets", "nightlight", "project", "saver", "airplane", "shot", "rec", "dark", "lock" };

        static readonly List<CcTile> CcCatalog = BuildCcCatalog();

        static List<CcTile> BuildCcCatalog()
        {
            Func<string, string, Action, PanelRow> round = (glyph, name, click) => new PanelRow { Kind = RowKind.Round, Glyph = glyph, Text = name, Click = click };
            var l = new List<CcTile>();
            l.Add(new CcTile { Id = "wifi", Name = "Wi-Fi", Build = s =>
            {
                PanelRow w = RadioTile("Wi-Fi", "WiFi", s.Wifi, "wifi", "ms-settings:network-wifi");
                if (s.Wifi == true && !string.IsNullOrWhiteSpace(s.Ssid)) w.Sub = s.Ssid.Trim();
                w.Extra = Go("wifi");
                return new[] { w };
            } });
            l.Add(new CcTile { Id = "now", Name = "Now Playing", Build = s => new[] { new PanelRow { Kind = RowKind.Media, Text = "Now Playing" } } });
            l.Add(new CcTile { Id = "bluetooth", Name = "Bluetooth", Build = s => { PanelRow b = RadioTile("Bluetooth", "Bluetooth", s.Bluetooth, "bluetooth", "ms-settings:bluetooth"); b.Extra = Go("bluetooth"); return new[] { b }; } });
            l.Add(new CcTile { Id = "stage", Name = "Stage + Mirroring", Build = s => new[] {
                round("stage", "Stage", () => WinUtil.Combo(WinUtil.VK_LWIN, 0x09)),
                round("mirror", "Mirroring", () => WinUtil.Combo(WinUtil.VK_LWIN, (byte)'K')) } });
            l.Add(new CcTile { Id = "iphone", Name = "iPhone 镜像", Build = s => new[] {
                PanelRow.Tile("iPhone 镜像", Mirror.Connected ? "镜像中" : (Mirror.Running ? "广播中" : "未启动"), "airplay", Mirror.Running, false, () => MirrorForm.Open()) } });
            l.Add(new CcTile { Id = "focus", Name = "Do Not Disturb", Build = s => new[] { DndTile() } });
            // 1.9.17: this tile is the clock and the calendar now; the shelves have their own tile
            // (「桌面收纳」in Control Center). Naming it 「桌面小组件」while it no longer owns the
            // board is what made the two switches look like one.
            l.Add(new CcTile { Id = "widgets", Name = "时钟与日历", Build = s => new[] {
                PanelRow.Tile("时钟与日历", WidgetCfg.IsOn ? "开" : "关", "grid", WidgetCfg.IsOn, false, () => WidgetCfg.Toggle()) } });
            l.Add(new CcTile { Id = "nightlight", Name = "Night Light", Build = s => new[] { NightLightTile() } });
            l.Add(new CcTile { Id = "project", Name = "Project", Build = s => new[] { PanelRow.Tile("Project", "", "project", false, false, () => WinUtil.Combo(WinUtil.VK_LWIN, (byte)'P')) } });
            l.Add(new CcTile { Id = "saver", Name = "Battery Saver", Build = s => new[] { BatterySaverTile() } });
            l.Add(new CcTile { Id = "airplane", Name = "Airplane", Build = s => new[] { AirplaneTile(s.Wifi, s.Bluetooth) } });
            l.Add(new CcTile { Id = "shot", Name = "Screenshot", Build = s => new[] { CaptureTile(false) } });
            l.Add(new CcTile { Id = "rec", Name = "Screen Record", Build = s => new[] { CaptureTile(true) } });
            l.Add(new CcTile { Id = "dark", Name = "Dark Mode", Build = s => new[] { DarkModeTile() } });
            l.Add(new CcTile { Id = "mute", Name = "Mute", Build = s => new[] { MuteTile() } });
            l.Add(new CcTile { Id = "lock", Name = "Lock Screen", Build = s => new[] { PanelRow.Tile("Lock Screen", "", "lock", false, false, () => { try { Process.Start("rundll32.exe", "user32.dll,LockWorkStation"); } catch { } }) } });
            return l;
        }

        static List<string> CcLoad()
        {
            string v = SetCfg.Get("cctiles");
            if (v == null) return new List<string>(CcDefault);
            var ids = new List<string>();
            foreach (string p in v.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (CcCatalog.Any(c => c.Id == p) && !ids.Contains(p)) ids.Add(p);
            return ids;
        }

        static void CcSave(List<string> ids)
        {
            SetCfg.Set("cctiles", string.Join(",", ids.ToArray()), true);
        }

        // Adds/removes a tile and keeps the Screenshot / Screen Record Settings toggles in step with it.
        public static void CcSetMember(string id, bool member)
        {
            var cur = CcLoad();
            if (member) { if (!cur.Contains(id)) cur.Add(id); } else cur.Remove(id);
            CcSave(cur);
            if (id == "shot") ScreenCapture.TileShot = member;
            else if (id == "rec") ScreenCapture.TileRec = member;
        }

        // Per-tile size flags: bit0 = wide, bit1 = tall. Persisted as "id:n,id:n" in the "ccsizes" setting.
        static Dictionary<string, int> ccSize = CcLoadSizes();

        static Dictionary<string, int> CcLoadSizes()
        {
            var d = new Dictionary<string, int>();
            string v = SetCfg.Get("ccsizes");
            if (v == null) return d;
            foreach (string p in v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = p.Split(':');
                int n;
                if (kv.Length == 2 && int.TryParse(kv[1], out n) && n > 0 && n < 4) d[kv[0]] = n;
            }
            return d;
        }

        static void CcCycleSize(string id)
        {
            CcTile t = CcCatalog.First(c => c.Id == id);
            int cur = ccSize.ContainsKey(id) ? ccSize[id] : 0;
            int next = (cur + 1) & 3;
            if (next == 0) ccSize.Remove(id); else ccSize[id] = next;
            SetCfg.Set("ccsizes", string.Join(",", ccSize.Select(k => k.Key + ":" + k.Value).ToArray()), true);
        }

        static int ccResizeBase;
        // Drag-resize: past ~40px right/down the tile grows, past ~40px left/up it shrinks. Returns true when the size changed.
        static bool CcDragSize(string id, int dx, int dy, bool fin)
        {
            int cur = ccSize.ContainsKey(id) ? ccSize[id] : 0;
            if (dx == 0 && dy == 0 && !fin) { ccResizeBase = cur; return false; }
            CcTile t = CcCatalog.First(c => c.Id == id);
            int b = ccResizeBase, n = b;
            if (dx > 40) n |= 1; else if (dx < -40) n &= ~1;
            if (dy > 40) n |= 2; else if (dy < -40) n &= ~2;
            if (n == cur) return false;
            if (n == 0) ccSize.Remove(id); else ccSize[id] = n;
            SetCfg.Set("ccsizes", string.Join(",", ccSize.Select(k => k.Key + ":" + k.Value).ToArray()), true);
            return true;
        }

        // Moves the dragged tile into the slot of the tile it was dropped on.
        static void CcReorder(string id, string target)
        {
            var cur = CcLoad();
            int i = cur.IndexOf(id), j = cur.IndexOf(target);
            if (i < 0 || j < 0 || i == j) return;
            cur.RemoveAt(i);
            cur.Insert(j, id);
            CcSave(cur);
        }

        static bool ccEdit;

        // Custom tile names: persisted as "id=name|id=name" in the "ccnames" setting.
        static Dictionary<string, string> ccNames = CcLoadNames();
        static Dictionary<string, string> CcLoadNames()
        {
            var d = new Dictionary<string, string>();
            string v = SetCfg.Get("ccnames");
            if (v == null) return d;
            foreach (string p in v.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int i = p.IndexOf('=');
                if (i > 0 && i < p.Length - 1) d[p.Substring(0, i)] = p.Substring(i + 1);
            }
            return d;
        }
        static void CcRename(string id)
        {
            CcTile t = CcCatalog.First(c => c.Id == id);
            string cur = ccNames.ContainsKey(id) ? ccNames[id] : t.Name;
            string n = Microsoft.VisualBasic.Interaction.InputBox(Zh.T("Tile name (leave empty to reset):"), Zh.T("Rename tile"), cur);
            if (n == null) return;
            n = n.Replace("|", " ").Replace("=", " ").Replace("\r", " ").Replace("\n", " ").Trim();
            if (n.Length == 0 || n == t.Name) ccNames.Remove(id); else ccNames[id] = n;
            SetCfg.Set("ccnames", string.Join("|", ccNames.Select(k => k.Key + "=" + k.Value).ToArray()), true);
        }

        static volatile bool ccWarm;
        static bool? ccWifi, ccBt;
        static string ccSsid;
        static int ccBright = -1;

        // Called once at startup (background): loads WinRT/WMI/Wi-Fi so the first click on Control Center is instant.
        public static void WarmControlCenter()
        {
            Task.Run(() => { try { ControlRows(null); } catch { } });
        }

        static List<PanelRow> ControlRows(GlassPanel panel, bool quick = false)
        {
            bool edit = ccEdit;
            List<string> ids = CcLoad();
            var st = new CcState { Edit = edit };
            int brightness;
            if (quick)
            {
                st.Wifi = ccWifi; st.Bluetooth = ccBt; st.Ssid = ccSsid; brightness = ccBright;
            }
            else
            {
                if (ids.Contains("wifi") || ids.Contains("airplane")) st.Wifi = DeviceFeed.RadioOn("WiFi");
                if (ids.Contains("bluetooth") || ids.Contains("airplane")) st.Bluetooth = DeviceFeed.RadioOn("Bluetooth");
                if (!edit && st.Wifi == true && ids.Contains("wifi"))
                    try { WifiNetwork cur = Wifi.Scan().FirstOrDefault(n => n.Connected); if (cur != null) st.Ssid = cur.Name; } catch { }
                brightness = Brightness.Get();
                ccWifi = st.Wifi; ccBt = st.Bluetooth; ccSsid = st.Ssid; ccBright = brightness; ccWarm = true;
            }
            float volume = Audio.Volume;

            int W = Sx(CcWidth), Col = (W - Sx(10)) / 2, Gap = Sx(10), Row = Sx(66);
            int xr = Col + Gap;
            var rows = new List<PanelRow>();
            Action refresh = () => { if (panel != null) Background(panel, () => ControlRows(panel)); };

            int yl = 0, yr = 0;
            foreach (string id in ids)
            {
                CcTile t = CcCatalog.First(c => c.Id == id);
                if (id == "shot" && !ScreenCapture.TileShot && !edit) continue;
                if (id == "rec" && !ScreenCapture.TileRec && !edit) continue;
                int size = ccSize.ContainsKey(id) ? ccSize[id] : 0;
                bool now = id == "now";
                bool wide = now || (size & 1) != 0;
                bool tall = !now && (size & 2) != 0;
                bool left = yl <= yr;
                int x0 = wide ? 0 : (left ? 0 : xr), y0 = wide ? Math.Max(yl, yr) : (left ? yl : yr);
                int h = now ? Sx(88) : (tall ? Row * 2 + Gap : Row);
                int cellW = wide ? W : Col;
                PanelRow[] cells = t.Build(st);
                string removeId = id;
                for (int i = 0; i < cells.Length; i++)
                {
                    PanelRow c = cells[i];
                    int cx = x0, cw = cellW;
                    if (cells.Length == 2)
                    {
                        int innerGap = Sx(8);
                        cw = (cellW - innerGap) / 2;
                        cx = x0 + i * (cw + innerGap);
                    }
                    c.Key = id + "#" + i;
                    if (cells.Length == 1 && ccNames.ContainsKey(id) && c.Kind != RowKind.Media) c.Text = ccNames[id];
                    if (edit)
                    {
                        if (c.Kind == RowKind.Tile) { c.Sub = ""; c.Active = false; c.Anim = 0; }
                        c.Click = null; c.Extra = null; c.Toggle = null;
                        c.DragId = id;
                        c.Drop = to => { CcReorder(removeId, to); refresh(); };
                    }
                    rows.Add(PanelRow.At(c, cx, y0, cw, h));
                }
                if (edit)
                {
                    string sizeLabel = new[] { "S", "W", "T", "L" }[size & 3];
                    rows.Add(PanelRow.At(new PanelRow { Kind = RowKind.Chip, Key = id + "!x", Text = "×", KeepOpen = true,
                        Click = () => { CcSetMember(removeId, false); refresh(); } }, x0 + Sx(6), y0 + Sx(6), Sx(26), Sx(22)));
                    if (cells.Length == 1 && t.Id != "now")
                        rows.Add(PanelRow.At(new PanelRow { Kind = RowKind.Chip, Key = id + "!r", Text = "✎", KeepOpen = true,
                            Click = () => { CcRename(removeId); refresh(); } }, x0 + Sx(36), y0 + Sx(6), Sx(26), Sx(22)));
                    rows.Add(PanelRow.At(new PanelRow { Kind = RowKind.Chip, Key = id + "!s", Text = sizeLabel, KeepOpen = true,
                        Click = () => { CcCycleSize(removeId); refresh(); } }, x0 + cellW - Sx(32), y0 + Sx(6), Sx(26), Sx(22)));
                    // Grip in the bottom-right corner: drag right/left for wide/narrow, down/up for tall/short.
                    rows.Add(PanelRow.At(new PanelRow { Kind = RowKind.Chip, Key = id + "!g", Text = "◢", KeepOpen = true,
                        Resize = (dx, dy, fin) => { if (CcDragSize(removeId, dx, dy, fin)) refresh(); } }, x0 + cellW - Sx(30), y0 + h - Sx(28), Sx(24), Sx(22)));
                }
                if (wide) { yl = yr = y0 + h + Gap; }
                else if (left) yl += h + Gap; else yr += h + Gap;
            }
            int y5 = Math.Max(yl, yr);
            if (brightness >= 0)
            {
                PanelRow sun = PanelRow.Slider(brightness / 100.0, v => Brightness.SetLatest((int)Math.Round(v * 100)));
                sun.Sun = true; sun.Card = true;
                rows.Add(PanelRow.At(sun, 0, y5, W, Sx(58)));
                y5 += Sx(58) + Gap;
            }
            if (volume >= 0)
            {
                PanelRow sound = PanelRow.Slider(volume, v => { Audio.Volume = (float)v; if (Audio.Muted) Audio.Muted = false; });
                sound.Card = true;
                sound.Extra = Open("ms-settings:sound");
                rows.Add(PanelRow.At(sound, 0, y5, W, Sx(58)));
                y5 += Sx(58) + Gap;
            }
            if (edit)
            {
                var hidden = CcCatalog.Where(c => !ids.Contains(c.Id)).ToList();
                for (int i = 0; i < hidden.Count; i++)
                {
                    string addId = hidden[i].Id;
                    rows.Add(PanelRow.At(new PanelRow { Kind = RowKind.Chip, Text = "+ " + hidden[i].Name, KeepOpen = true,
                        Click = () => { CcSetMember(addId, true); refresh(); } },
                        (i % 2) * xr, y5 + (i / 2) * Sx(38), Col, Sx(30)));
                }
                y5 += ((hidden.Count + 1) / 2) * Sx(38);
            }
            rows.Add(PanelRow.At(new PanelRow { Kind = RowKind.Chip, Text = edit ? "Done" : "Edit Controls", KeepOpen = true,
                Click = () => { ccEdit = !ccEdit; refresh(); } }, (W - Sx(132)) / 2, y5, Sx(132), Sx(30)));
            return rows;
        }

        static PanelRow MuteTile()
        {
            bool on = Audio.Volume >= 0 && Audio.Muted;
            PanelRow tile = PanelRow.Tile("Mute", on ? "Muted" : "Off", "mute", on, true, null);
            tile.KeepOpen = true;
            tile.Click = () => { Audio.Muted = !Audio.Muted; tile.Active = Audio.Muted; tile.Sub = tile.Active ? "Muted" : "Off"; };
            return tile;
        }

        // Do Not Disturb: Windows 11 keeps it in NOC_GLOBAL_SETTING_TOASTS_ENABLED (0 = banners off).
        static PanelRow DndTile()
        {
            bool on = DoNotDisturb.IsOn();
            PanelRow tile = PanelRow.Tile("Focus", on ? "On" : "Off", "moon", on, true, null);
            tile.KeepOpen = true;
            tile.Click = () =>
            {
                tile.Active = !tile.Active;
                tile.Sub = tile.Active ? "On" : "Off";
                bool want = tile.Active;
                Task.Run(() => DoNotDisturb.Set(want));
            };
            return tile;
        }


        static PanelRow RadioTile(string title, string kind, bool? on, string glyph, string settings)
        {
            if (on == null) return PanelRow.Tile(title, "Not available", glyph, false, true, null);
            PanelRow tile = PanelRow.Tile(title, on.Value ? "On" : "Off", glyph, on.Value, true, null);
            tile.KeepOpen = true;
            tile.Click = () =>
            {
                tile.Active = !tile.Active;
                tile.Sub = tile.Active ? "On" : "Off";
                bool want = tile.Active;
                Task.Run(() => DeviceFeed.SetRadio(kind, want));
            };
            return tile;
        }

        // Night Light toggles through Windows' stored switch (see NightLight). If that value isn't present on this PC
        // the tile opens the Night Light settings page instead.
        static PanelRow NightLightTile()
        {
            bool? on = NightLight.IsOn();
            if (on == null) return PanelRow.Tile("Night Light", "Opens Settings", "warm", false, true, Open("ms-settings:nightlight"));
            return PanelRow.Tile("Night Light", on.Value ? "On" : "Off", "warm", on.Value, true, Go("nightlight"));
        }

        // Night Light menu: on/off switch and the strength slider (colour temperature, 6500 K = 0% down to 1200 K = 100%).
        static List<PanelRow> NightLightRows()
        {
            bool? on = NightLight.IsOn();
            var rows = new List<PanelRow>();
            rows.Add(PanelRow.Title("Night Light", on, v => Task.Run(() => NightLight.Set(v))));
            int pct = NightLight.Strength();
            if (pct >= 0)
            {
                PanelRow s = PanelRow.Slider(pct / 100.0, v => NightLight.SetStrengthLatest((int)Math.Round(v * 100)));
                rows.Add(PanelRow.Header("Strength"));
                rows.Add(s);
            }
            else rows.Add(PanelRow.Info("Strength", "Not available"));
            rows.Add(PanelRow.Separator());
            rows.Add(PanelRow.Button("Night Light Settings...", Open("ms-settings:nightlight")));
            return rows;
        }

        // Battery saver: state comes from Windows' power status; there is no public toggle, so a click opens its Settings page.
        static PanelRow BatterySaverTile()
        {
            // Windows has no direct switch. Setting the "turn on at" level to 100% makes it engage whenever the PC runs on
            // battery (immediately if already unplugged); 0 turns that off. The tile reads the real state plus that setting.
            bool live = SetSys.BatterySaverOn();
            bool armed = SetSys.BatterySaverLevel() >= 100;
            PanelRow tile = PanelRow.Tile("Battery", live ? "Saver on" : armed ? "Saver armed" : "Saver off", "saver", live || armed, true, null);
            tile.KeepOpen = true;
            tile.Click = () =>
            {
                tile.Active = !tile.Active;
                tile.Sub = tile.Active ? "Saver on" : "Saver off";
                bool want = tile.Active;
                Task.Run(() => SetSys.SetBatterySaverLevel(want ? 100 : 0));
            };
            return tile;
        }

        // Airplane mode = every radio off. Uses the same Radio API as Windows' own switch for Wi-Fi and Bluetooth.
        static PanelRow AirplaneTile(bool? wifi, bool? bt)
        {
            if (!wifi.HasValue && !bt.HasValue) return PanelRow.Tile("Airplane", "Not available", "airplane", false, true, Open("ms-settings:network-airplanemode"));
            bool on = wifi != true && bt != true;
            PanelRow tile = PanelRow.Tile("Airplane", on ? "On" : "Off", "airplane", on, true, null);
            tile.KeepOpen = true;
            tile.Click = () =>
            {
                tile.Active = !tile.Active;
                tile.Sub = tile.Active ? "On" : "Off";
                bool air = tile.Active;
                Task.Run(() =>
                {
                    if (wifi.HasValue) DeviceFeed.SetRadio("WiFi", !air);
                    if (bt.HasValue) DeviceFeed.SetRadio("Bluetooth", !air);
                });
            };
            return tile;
        }

        static PanelRow CaptureTile(bool record)
        {
            if (!record) return PanelRow.Tile("Screenshot", "Capture screen", "shot", false, false, () => ScreenCapture.Screenshot());
            bool on = ScreenCapture.Recording;
            PanelRow tile = PanelRow.Tile("Record", on ? "Recording" : "Start", "rec", on, true, null);
            tile.KeepOpen = true;
            tile.Click = () =>
            {
                tile.Active = !tile.Active;
                tile.Sub = tile.Active ? "Recording" : "Start";
                ScreenCapture.ToggleRecord();
            };
            return tile;
        }

        static PanelRow DarkModeTile()
        {
            bool on = DarkMode.IsOn();
            PanelRow tile = PanelRow.Tile("Dark Mode", on ? "On" : "Off", "dark", on, true, null);
            tile.WhiteWhenOn = true;
            tile.KeepOpen = true;
            tile.Click = () =>
            {
                tile.Active = !tile.Active;
                tile.Sub = tile.Active ? "On" : "Off";
                bool want = tile.Active;
                Task.Run(() => DarkMode.Set(want));
            };
            return tile;
        }

        static List<PanelRow> ProfileRows()
        {
            string role = "标准用户";
            try { role = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator) ? "管理员" : "标准用户"; }
            catch { }

            var rows = new List<PanelRow>();
            rows.Add(PanelRow.Big(Environment.MachineName, "本机账户"));
            rows.Add(PanelRow.Info("Computer", Environment.MachineName));
            rows.Add(PanelRow.Info("Account type", role));
            rows.Add(PanelRow.Separator());
            rows.Add(PanelRow.Button("Account Settings...", Open("ms-settings:yourinfo")));
            rows.Add(PanelRow.Button("Lock Screen", () => Process.Start("rundll32.exe", "user32.dll,LockWorkStation")));
            rows.Add(PanelRow.Button("Sign Out...", () =>
            {
                if (TopMostBox.Show(Zh.T("Sign out of Windows now?"), Brand.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    Process.Start("shutdown", "/l");
            }));
            return rows;
        }
    }
}

