// VineDock 4.0-style Control Center: one glass sheet with Wi-Fi / Bluetooth / screenshot rows, mirroring and
// Stage Manager, quick toggles and the sound / display sliders.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VineDock
{
    sealed class ControlCenterPanel : Form
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        // Logical design box (96 dpi). Everything below is laid out in these units and scaled by s at paint time.
        // 420 wide gives the two-column tiles enough room for labels such as 台前调度 / 桌面收纳.
        const int DW = 420, DH = 560;

        // Text follows the same light/dark answer as every other surface in the shell. These used to be readonly
        // light-theme constants, which left dark text sitting on dark glass whenever the theme was dark.
        static Color Ink { get { return Theme.Light ? Palette.TextPrimary : Palette.TextPrimaryDark; } }
        static Color Sub { get { return Theme.Light ? Palette.TextSecondary : Palette.TextSecondaryDark; } }
        static Color Chev { get { return Theme.Light ? Palette.TextTertiary : Palette.TextTertiaryDark; } }
        // Emphasis for a lit control. Reuses the app-wide accent so the panel can never drift from the
        // menu-bar popups, which draw from Palette: one semantic colour, one definition.
        static Color Accent { get { return Appearance.Accent(VineWidget.Themes.Get(VineWidgetTheme.ToWidget(Theme.Current)).Accent); } }
        static Color AccentLight { get { return ControlPaint.Light(Accent,.22f); } }
        static Color OnAccent { get { Color c=Accent; return c.R*299+c.G*587+c.B*114>150000 ? Color.FromArgb(20,24,32) : Color.White; } }
        // Sliders are a plain progress bar: one flat grey groove and one flat fill, no gradient. The fill follows the
        // accent so a bar and a lit control read as the same system.
        static Color SliderGroove { get { return Theme.Light ? Color.FromArgb(255, 214, 217, 224) : Color.FromArgb(58, 255, 255, 255); } }
        static readonly Color Pink1 = Color.FromArgb(255, 64, 96);
        static readonly Color Pink2 = Color.FromArgb(255, 38, 84);

        readonly float s;
        readonly float fontScale;
        readonly Point anchor;
        readonly Dictionary<string, Rectangle> hits = new Dictionary<string, Rectangle>();
        readonly Dictionary<string, Rectangle> tracks = new Dictionary<string, Rectangle>();

        Bitmap backdrop;
        Bitmap backdropSharp;
        Timer tick;
        int openedAt;
        int beat;
        int perfSeen;
        bool closing;
        bool downWas, escWas;
        string hover = "";
        string drag = "";
        Point lastHitPoint;
        int lastDragApply;
        int lastMediaKey = int.MinValue;
        string tintKey = "";
        Color tintColor = Color.Empty;
        bool busy;
        // A centre panel is not a pop-up menu: the pointer glow that the menu-bar panels follow does not belong
        // here, and following it forced a full-window repaint on every mouse move (the sheet is ~1100x1500, so
        // clicking around made it stutter). The material is called with a pointer far outside every rect, so its
        // glow stays at rest and the panel only repaints on hover changes, data changes and the slow flow tick.
        static readonly PointF NoPointer = new PointF(-4096f, -4096f);

        // live state
        int volume = 50;
        bool volumeKnown;
        int bright = -1;
        string ssid = "";
        string soundName = "";
        bool? btOn;
        int btConnected;
        bool lightOn;
        bool nightOn;
        bool dockHidden;
        bool widgetsOn;

        Rectangle rWifi, rBt, rShot, rMirror, rRecord, rStage, rDeskA, rDeskB, rSound, rDisplay, rEdit, rPlaying;
        readonly Rectangle[] rCircles = new Rectangle[5];

        // edit mode: every control can be taken off the sheet and put back
        static readonly string[] QuickIds = { "hotspot", "light", "night", "autohide", "widgets" };
        internal static readonly string[] EditKeys = { "wifi", "bt", "shot", "record", "mirror", "stage", "quick", "sound", "display" };
        readonly HashSet<string> hidden = HiddenItems();
        static HashSet<string> HiddenItems(){
            return new HashSet<string>((SetCfg.Get("cc-hidden")??"").Split(',').Select(k=>k.Trim()).Where(k=>EditKeys.Contains(k)));
        }
        static void SaveHidden(HashSet<string> items){
            SetCfg.Set("cc-hidden",items.Count==0?null:string.Join(",",EditKeys.Where(items.Contains)),false);
        }
        internal static bool IsShown(string key){return !HiddenItems().Contains(key);}
        internal static void SetShown(string key,bool show){
            var items=HiddenItems();
            if(show)items.Remove(key);else items.Add(key);
            SaveHidden(items);
        }
        readonly Dictionary<string, Rectangle> addHits = new Dictionary<string, Rectangle>();
        bool editing;
        int layoutAt;   // resizing the sheet must not count the click that caused it as "outside"

        internal static string EditLabel(string k)
        {
            switch (k)
            {
                case "wifi": return "Wi-Fi";
                case "bt": return "蓝牙";
                case "shot": return "截屏";
                case "mirror": return "手机镜像";
                case "record": return "屏幕录制";
                case "stage": return "台前调度";
                case "quick": return "快捷按钮";
                case "sound": return "声音";
                default: return "显示器";
            }
        }

        bool Hid(string k) { return hidden.Contains(k); }

        Font fRowTitle, fRowSub, fTile, fLabel, fPct, fEdit;

        public ControlCenterPanel(Point anchor)
        {
            this.anchor = anchor;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.Black;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            try { AutoScaleMode = AutoScaleMode.None; } catch { }

            Screen scr = Screen.FromPoint(anchor);
            Rectangle area = scr.WorkingArea;
            float dpi = Math.Max(1f, Dpi.Of(new Rectangle(anchor, new Size(1, 1))));

            // DPI-only sizing: 420x560 at 100% is the logical baseline. The working area is
            // used only as a maximum-fit clamp, never as a size tier (no 1K/2K/4K branch).
            float maxScale = Math.Min((area.Width - 24f) / DW, (area.Height - 24f) / DH);
            s = Math.Max(0.70f, Math.Min(dpi, maxScale));

            // Geometry already scales with the monitor DPI, and the point-based font
            // follows the monitor DPI as well. Only the part of UiTextScale that is
            // above the monitor DPI (Windows accessibility text + the user's optional
            // gain) is applied here, so the panel does not double-apply DPI and
            // truncate labels at 150%/200%.
            float extraText = dpi > 0.01f ? Dpi.UiTextScale(scr) / dpi : 1f;
            fontScale = Math.Max(1f, Math.Min(extraText, 1.10f));
            Size = new Size(V(DW), V(DH));
            ApplyRegion();
            int x = anchor.X - Width / 2;
            if (x < area.Left) x = area.Left;
            if (x + Width > area.Right) x = area.Right - Width;
            int y = anchor.Y + V(6);
            if (y + Height > area.Bottom - V(4)) y = Math.Max(area.Top, area.Bottom - Height - V(4));
            Location = new Point(x, y);

            fRowTitle = Typography.Text(12.5f * fontScale, Weight.Semibold);
            fRowSub = Typography.Text(9.2f * fontScale);
            fTile = Typography.Text(10.4f * fontScale, Weight.Semibold);
            fLabel = Typography.Text(9.2f * fontScale);
            fPct = Typography.Text(9.2f * fontScale);
            fEdit = Typography.Text(10.2f * fontScale, Weight.Medium);


            try { dockHidden = DockForm.Instance != null && !DockForm.ShowDockOn; } catch { }

            Build();
            CaptureBackdrop();
            Brightness.Changed += OnBrightnessChanged;

            openedAt = Environment.TickCount;
            tick = new Timer { Interval = 16 };
            tick.Tick += (o, e) => Heartbeat();
            tick.Start();

            // First values arrive asynchronously; defaults are already on screen.
            SyncQuick();
            KickSlow();
        }

        int V(float px) { return (int)Math.Round(px * s); }

        Rectangle R(float x, float y, float w, float h) { return new Rectangle(V(x), V(y), V(w), V(h)); }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x80; // no-activate, tool window
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
            try { int policy = 1; DwmSetWindowAttribute(Handle, 2, ref policy, 4); } catch { }
            try { int none = unchecked((int)0xFFFFFFFE); DwmSetWindowAttribute(Handle, 34, ref none, 4); } catch { }
            ApplyRegion();
        }

        // Clip the host window to the same rounded contour as the glass. Without this
        // the four corners (and the thin seam around the sheet) showed the black form
        // background on a bright wallpaper.
        void ApplyRegion()
        {
            if (!IsHandleCreated || Width <= 2 || Height <= 2) return;
            try
            {
                using (GraphicsPath path = SetUi.Round(new RectangleF(0, 0, Width, Height), V(Tokens.RadiusWindow)))
                {
                    Region old = Region;
                    Region = new Region(path);
                    if (old != null) old.Dispose();
                }
            }
            catch { }
        }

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
                    using (Bitmap blur = GlassPanel.BlurBitmap(shot, 38))
                    {
                        if (backdrop != null) backdrop.Dispose();
                        backdrop = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(backdrop))
                            g.DrawImage(blur, new Rectangle(0, 0, b.Width, b.Height), new Rectangle(b.Left - cap.Left, b.Top - cap.Top, b.Width, b.Height), GraphicsUnit.Pixel);
                    }
                    if (backdropSharp != null) { backdropSharp.Dispose(); backdropSharp = null; }
                    backdropSharp = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(backdropSharp))
                        g.DrawImage(shot, new Rectangle(0, 0, b.Width, b.Height), new Rectangle(b.Left - cap.Left, b.Top - cap.Top, b.Width, b.Height), GraphicsUnit.Pixel);
                }
            }
            catch { }
        }

        // =====================================================================
        // layout + hit map

        void Build()
        {
            hits.Clear();
            tracks.Clear();
            addHits.Clear();
            rWifi = rBt = rShot = rMirror = rRecord = rStage = rDeskB = rSound = rDisplay = rPlaying = Rectangle.Empty;

            int y = 14;
            // The first three rows use equal left/right tile widths: 14px outer margins, 10px center gap.
            int topW = (DW - 28 - 10) / 2;
            int rightX = 14 + topW + 10;
            if (!Hid("wifi")) { rWifi = R(14, y, topW, 52); Add("wifi", rWifi); y += 60; }
            if (!Hid("bt")) { rBt = R(14, y, topW, 52); Add("bt", rBt); y += 60; }
            if (!Hid("shot")) { rShot = R(14, y, topW, 52); Add("shot", rShot); y += 60; }

            if (!Hid("record")) { rRecord=R(14,y,topW,52); Add("record",rRecord); y+=60; }
            if (!Hid("mirror")) { rMirror = R(rightX, 14, topW, 52); Add("mirror", rMirror); }

            rPlaying = R(rightX, 74, topW, 110);
            int ncx = rPlaying.X + rPlaying.Width / 2, ncy = rPlaying.Y + V(84);
            Add("npseek", new Rectangle(rPlaying.X + V(8), rPlaying.Y + V(54), rPlaying.Width - V(16), V(12)));
            Add("npprev", new Rectangle(ncx - V(50), ncy - V(14), V(26), V(28)));
            Add("npplay", new Rectangle(ncx - V(17), ncy - V(17), V(34), V(34)));
            Add("npnext", new Rectangle(ncx + V(24), ncy - V(14), V(26), V(28)));

            int band = y;
            if (band < 196) band = 196;   // the right-hand tiles own the top-right corner
            if (!Hid("stage"))
            {
                int stageW = DW - 14 - 14 - 8 - 86 - 8 - 86;
                int deskAX = 14 + stageW + 8;
                int deskBX = deskAX + 86 + 8;
                rStage = R(14, band, stageW, 82);
                rDeskA = R(deskAX, band, 86, 82);
                rDeskB = R(deskBX, band, 86, 82);
                Add("stage", rStage);
                Add("deskorg", rDeskA);
                Add("deskicon", rDeskB);
                band += 96;
            }
            if (!Hid("quick"))
            {
                for (int i = 0; i < 5; i++)
                {
                    int cell = V((DW - 28) / 5f);
                    int cx = V(14) + cell * i + cell / 2;
                    rCircles[i] = new Rectangle(cx - V(20), V(band), V(40), V(40));
                    hits[QuickIds[Appearance.Slot(i)]] = rCircles[i];
                }
                band += 72;   // circles plus their captions
            }
            else
            {
                for (int i = 0; i < 5; i++) rCircles[i] = Rectangle.Empty;
            }

            if (!Hid("sound"))
            {
                rSound = R(14, band, DW - 28, 62);
                Add("sounddev", new Rectangle(rSound.Right - V(158), rSound.Y + V(4), V(148), V(26)));
                tracks["slidersound"] = new Rectangle(rSound.X + V(16), rSound.Y + V(34), rSound.Width - V(32), V(16));
                band += 76;
            }
            if (!Hid("display"))
            {
                rDisplay = R(14, band, DW - 28, 62);
                Add("display", new Rectangle(rDisplay.Right - V(110), rDisplay.Y + V(4), V(100), V(26)));
                tracks["sliderdisplay"] = new Rectangle(rDisplay.X + V(16), rDisplay.Y + V(34), rDisplay.Width - V(32), V(16));
                band += 76;
            }

            rEdit = R((DW - 110) / 2f, band, 110, 28);
            Add("edit", rEdit);
            band += 28;

            if (editing)
            {
                foreach (string k in EditKeys)
                {
                    if (Hid(k)) continue;
                    Rectangle rc = BandRect(k);
                    if (rc.IsEmpty) continue;
                    hits["del:" + k] = new Rectangle(rc.X - V(8), rc.Y - V(8), V(24), V(24));
                }

                // restore chips, laid out in pixels so they line up with the badges above
                int chipY = V(band) + V(6);
                int chipX = V(14);
                int right = V(DW - 14);
                int bottom = chipY;
                foreach (string k in EditKeys)
                {
                    if (!Hid(k)) continue;
                    string label = "＋ " + EditLabel(k);
                    int w = TextRenderer.MeasureText(label, fLabel).Width + V(18);
                    if (chipX + w > right) { chipX = V(14); chipY += V(30); }
                    Rectangle chip = new Rectangle(chipX, chipY, w, V(24));
                    addHits[k] = chip;
                    hits["add:" + k] = chip;
                    chipX += w + V(8);
                    bottom = Math.Max(bottom, chip.Bottom);
                }
                int hpx = V(band + 18);
                if (addHits.Count > 0) hpx = Math.Max(hpx, bottom + V(14));
                Size = new Size(V(DW), hpx);
                ApplyRegion();
                return;
            }

            Size = new Size(V(DW), V(band + 18));
            ApplyRegion();
            layoutAt = Environment.TickCount;
        }

        Rectangle BandRect(string k)
        {
            switch (k)
            {
                case "wifi": return rWifi;
                case "bt": return rBt;
                case "shot": return rShot;
                case "mirror": return rMirror;
                case "record": return rRecord;
                case "stage": return rStage;
                case "quick":
                    if (rCircles[0].IsEmpty) return Rectangle.Empty;
                    return new Rectangle(rCircles[0].X, rCircles[0].Y, rCircles[4].Right - rCircles[0].X, V(64));
                case "sound": return rSound;
                default: return rDisplay;
            }
        }

        void Add(string id, Rectangle rc) { hits[id] = rc; }

        // =====================================================================
        // paint

        protected override void OnPaint(PaintEventArgs e)
        {
            var perf = Stopwatch.StartNew();
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            PaintGlass(g);
            long t1 = perf.ElapsedMilliseconds;
            PaintRows(g);
            PaintNowPlaying(g);
            PaintFeatures(g);
            PaintStage(g);
            PaintDesks(g);
            PaintCircles(g);
            PaintSliders(g);
            PaintEdit(g);
            if (editing) PaintEditBadges(g);
            GlassPerf.ReportFrame(t1);
        }

        void PaintGlass(Graphics g)
        {
            RectangleF full = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            float radius = V(Tokens.RadiusWindow);
            if (LiquidGlass.Active)
            {
                // Same strength as the menu-bar panels and the cards, and the light/dark answer comes from the
                // global theme instead of being pinned to light: the centre is one piece of the same glass.
                LiquidGlass.Draw(g, full, radius, backdrop, Point.Empty, Theme.Light, false, NoPointer, 1f, backdropSharp);
                return;
            }
            using (GraphicsPath outer = SetUi.Round(full, radius))
            {
                GraphicsState st = g.Save();
                g.SetClip(outer, CombineMode.Replace);
                Color sheet = Theme.Light ? Palette.SurfaceLight : Palette.SurfaceDark;
                using (var b = new SolidBrush(Palette.Alpha(sheet, 242))) g.FillRectangle(b, ClientRectangle);
                if (backdrop != null) g.DrawImage(backdrop, ClientRectangle);
                using (var t = new SolidBrush(Palette.Alpha(sheet, 210))) g.FillRectangle(t, ClientRectangle);
                using (var sheen = new LinearGradientBrush(new Rectangle(0, 0, Width, Math.Max(1, V(140))), Color.FromArgb(56, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    g.FillRectangle(sheen, 0, 0, Width, V(140));
                g.Restore(st);
                using (var pen = new Pen(Color.FromArgb(Theme.Light ? 130 : 46, 255, 255, 255), 1f)) g.DrawPath(pen, outer);
            }
        }

        // One rounded card. hot adds the hover lift.
        void Card(Graphics g, Rectangle rc, string id, int radius)
        {
            bool hot = hover == id;
            RectangleF rf = new RectangleF(rc.X + 0.5f, rc.Y + 0.5f, rc.Width - 1, rc.Height - 1);
            if (LiquidGlass.Active)
            {
                LiquidGlass.Draw(g, rf, V(radius), backdrop, Point.Empty, Theme.Light, hot, NoPointer, 0.9f, backdropSharp);
                // The sheet on top of the material is a tint, not a fill: thin milk on the light theme so the card
                // reads as glass above the wallpaper, a dark press on the dark theme so white text stays legible
                // over a bright wallpaper. A heavier sheet used to flatten the refraction into a grey panel.
                int sheet = Theme.Light ? (hot ? 46 : 32) : (hot ? 34 : 46);
                Color sheetTint = Theme.Light ? Color.White : Color.FromArgb(16, 20, 28);
                using (GraphicsPath p = SetUi.Round(rf, V(radius)))
                using (var b = new SolidBrush(Color.FromArgb(sheet, sheetTint)))
                    g.FillPath(b, p);
                return;
            }
            using (GraphicsPath p = SetUi.Round(rf, V(radius)))
            {
                // Frosted fallback (a non-glass theme): the sheet follows the light/dark answer too, otherwise a
                // dark theme put white text on a white card.
                Color baseFill = Theme.Light ? Color.FromArgb(hot ? 250 : 202, 255, 255, 255) : Color.FromArgb(hot ? 210 : 176, 44, 44, 46);
                Color baseRim = Theme.Light ? Color.FromArgb(hot ? 240 : 190, 255, 255, 255) : Color.FromArgb(70, 255, 255, 255);
                using (var b = new SolidBrush(baseFill)) g.FillPath(b, p);
                using (var pen = new Pen(baseRim, 1f)) g.DrawPath(pen, p);
            }
        }

        void Txt(Graphics g, string text, Font f, Rectangle rc, Color c, int align)
        {
            TextFormatFlags fl = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (align == 1) fl |= TextFormatFlags.HorizontalCenter;
            else if (align == 2) fl |= TextFormatFlags.Right;
            TextRenderer.DrawText(g, text, f, rc, c, fl);
        }

        void Glyph(Graphics g, string name, Rectangle box, Color c, float fill)
        {
            float cx = box.X + box.Width / 2f, cy = box.Y + box.Height / 2f;
            float size = Math.Min(box.Width, box.Height) * fill;
            switch (name)
            {
                case "folder": DrawFolder(g, new RectangleF(cx - size / 2, cy - size / 2, size, size), c); break;
                case "monitor": DrawMonitor(g, new RectangleF(cx - size / 2, cy - size / 2, size, size), c, false); break;
                case "dock": DrawDock(g, new RectangleF(cx - size / 2, cy - size / 2, size, size), c); break;
                case "hotspot": DrawHotspot(g, new RectangleF(cx - size / 2, cy - size / 2, size, size), c); break;
                case "widgets": DrawWidgets(g, new RectangleF(cx - size / 2, cy - size / 2, size, size), c); break;
                default: CcGlyphs.Draw(g, name, cx, cy, size / 24f, c); break;
            }
        }

        void CircleIcon(Graphics g, Rectangle rc, string glyph, Color fg, Color bg)
        {
            using (var b = new SolidBrush(bg)) g.FillEllipse(b, rc);
            using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255))) g.DrawEllipse(pen, rc);
            int pad = rc.Width * 26 / 100;
            Glyph(g, glyph, Rectangle.Inflate(rc, -pad, -pad), fg, 0.92f);
        }

        void Chevron(Graphics g, int x, int y, Color c)
        {
            using (var p = new Pen(c, Math.Max(1.4f, V(1.4f))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(p, new[] { new PointF(x, y - V(4)), new PointF(x + V(4), y), new PointF(x, y + V(4)) });
        }

        void PaintRows(Graphics g)
        {
            if (!rWifi.IsEmpty) PaintRow(g, rWifi, "wifi", "wifi", "Wi-Fi", string.IsNullOrEmpty(ssid) ? "未连接" : ssid, Accent);
            bool btVisible = btOn.HasValue ? btOn.Value : TopBar.BtState != 0;
            string btText = !btVisible ? "关闭" : (btConnected > 0 ? "已连接 " + btConnected + " 台设备" : "打开");
            if (!rBt.IsEmpty) PaintRow(g, rBt, "bt", "bluetooth", "蓝牙", btText, Accent);
            if (!rRecord.IsEmpty) PaintRow(g,rRecord,"record","rec","屏幕录制",ScreenCapture.Recording?"停止录制":"开始录制",Accent);
            if (!rShot.IsEmpty) PaintRow(g, rShot, "shot", "shot", "截屏", "保存图片并复制", Accent);
        }

        // Disc behind a card glyph: white on the light theme, graphite on the dark one, so the coloured glyph
        // keeps its contrast instead of sitting on a glowing white dot.
        static Color IconDisc()
        {
            return Theme.Light ? Color.FromArgb(245, 255, 255, 255) : Color.FromArgb(245, 58, 60, 66);
        }

        void PaintRow(Graphics g, Rectangle rc, string id, string glyph, string title, string sub, Color glyphColor)
        {
            Card(g, rc, id, 13);
            Rectangle ic = new Rectangle(rc.X + V(11), rc.Y + (rc.Height - V(30)) / 2, V(30), V(30));
            CircleIcon(g, ic, glyph, glyphColor, IconDisc());
            int tx = rc.X + V(51);
            Txt(g, title, fRowTitle, new Rectangle(tx, rc.Y + (rc.Height - V(22)) / 2, rc.Width - V(64), V(22)), Ink, 0);
        }

        Color ArtTint(MediaInfo m)
        {
            if (m == null || m.Art == null) return Color.Empty;
            string key = (m.Title ?? "") + "\u0001" + (m.Artist ?? "");
            if (key == tintKey) return tintColor;
            tintKey = key;
            tintColor = Color.Empty;
            try
            {
                using (var small = new Bitmap(m.Art, new Size(8, 8)))
                {
                    long r = 0, gg = 0, b = 0;
                    int n = 0;
                    for (int y = 0; y < 8; y++)
                        for (int x = 0; x < 8; x++)
                        {
                            Color c = small.GetPixel(x, y);
                            r += c.R; gg += c.G; b += c.B; n++;
                        }
                    tintColor = Color.FromArgb(255, (int)(r / n), (int)(gg / n), (int)(b / n));
                }
            }
            catch { tintColor = Color.Empty; }
            return tintColor;
        }

        void PaintNowPlaying(Graphics g)
        {
            Rectangle rc = rPlaying;
            if (rc.IsEmpty) return;
            MediaInfo m = Feed.Media;

            using (var sh = new SolidBrush(Palette.Black(16)))
            using (var sp = SetUi.Round(new RectangleF(rc.X + 0.5f, rc.Y + V(2.5f), rc.Width - 1, rc.Height - 1), V(Tokens.RadiusWindow)))
                g.FillPath(sh, sp);
            if (LiquidGlass.Active)
            {
                LiquidGlass.Draw(g, new RectangleF(rc.X + 0.5f, rc.Y + 0.5f, rc.Width - 1, rc.Height - 1),
                    V(Tokens.RadiusWindow), backdrop, Point.Empty, Theme.Light, hover == "media", NoPointer, 1f, backdropSharp);
            }
            else
            using (GraphicsPath p = SetUi.Round(new RectangleF(rc.X + 0.5f, rc.Y + 0.5f, rc.Width - 1, rc.Height - 1), V(Tokens.RadiusWindow)))
            {
                Color body = Theme.Light ? Palette.White(236) : Palette.Alpha(Palette.SurfaceDarkRaised, 236);
                using (var b = new SolidBrush(body)) g.FillPath(b, p);
                Color tint = ArtTint(m);
                if (tint != Color.Empty)
                {
                    Color pastel = Color.FromArgb(255, (tint.R + 255 * 3) / 4, (tint.G + 255 * 3) / 4, (tint.B + 255 * 3) / 4);
                    GraphicsState st = g.Save();
                    g.SetClip(p, CombineMode.Intersect);
                    using (var lg = new LinearGradientBrush(rc, Color.FromArgb(120, pastel), Color.FromArgb(0, pastel), 90f))
                        g.FillRectangle(lg, rc);
                    g.Restore(st);
                }
                using (var pen = new Pen(Color.FromArgb(210, 255, 255, 255), 1f)) g.DrawPath(pen, p);
            }

            Rectangle art = new Rectangle(rc.X + V(10), rc.Y + V(10), V(44), V(44));
            using (GraphicsPath p = SetUi.Round(art, V(Tokens.RadiusControl)))
            {
                GraphicsState st = g.Save();
                g.SetClip(p, CombineMode.Intersect);
                if (m != null && m.Art != null)
                {
                    float sc = Math.Max(art.Width / (float)m.Art.Width, art.Height / (float)m.Art.Height);
                    float w = m.Art.Width * sc, h = m.Art.Height * sc;
                    g.DrawImage(m.Art, art.X + (art.Width - w) / 2f, art.Y + (art.Height - h) / 2f, w, h);
                }
                else
                {
                    Color artTop = Theme.Light ? Color.FromArgb(206, 209, 215) : Color.FromArgb(74, 80, 94);
                    Color artLow = Theme.Light ? Color.FromArgb(166, 170, 178) : Color.FromArgb(48, 54, 66);
                    using (var b = new LinearGradientBrush(art, artTop, artLow, 60f)) g.FillRectangle(b, art);
                    using (var pen = new Pen(Color.FromArgb(232, 255, 255, 255), Math.Max(1.5f, V(1.8f))) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        float nx = art.X + art.Width * 0.45f, ny = art.Y + art.Height * 0.64f;
                        g.DrawEllipse(pen, nx - V(5), ny - V(3), V(10), V(7));
                        g.DrawLine(pen, nx + V(4), ny, nx + V(4), art.Y + art.Height * 0.28f);
                        g.DrawLine(pen, nx + V(4), art.Y + art.Height * 0.28f, nx + V(11), art.Y + art.Height * 0.36f);
                    }
                }
                g.Restore(st);
                using (var pen = new Pen(Color.FromArgb(90, 0, 0, 0), 1f)) g.DrawPath(pen, p);
            }

            string title = m == null || string.IsNullOrEmpty(m.Title) ? "未在播放" : m.Title;
            Txt(g, title, fRowTitle, new Rectangle(rc.X + V(62), rc.Y + V(10), rc.Width - V(72), V(22)), Ink, 0);

            if (m == null) return;
            Rectangle bar = new Rectangle(rc.X + V(10), rc.Y + V(61), rc.Width - V(20), V(3));
            using (var b = new SolidBrush(Color.FromArgb(38, 0, 0, 0))) g.FillRectangle(b, bar);
            if (m != null && m.Duration > 0)
            {
                float frac = (float)Math.Max(0.0, Math.Min(1.0, m.Position / m.Duration));
                using (var b = new SolidBrush(Palette.Alpha(Accent, 225)))
                    g.FillRectangle(b, bar.X, bar.Y, Math.Max(1, (int)Math.Round(bar.Width * frac)), bar.Height);
            }

            int cx = rc.X + rc.Width / 2, cy = rc.Y + V(84);
            Glyph(g, "backward", new Rectangle(cx - V(46), cy - V(11), V(22), V(22)), Ink, 0.60f);
            Glyph(g, "forward", new Rectangle(cx + V(24), cy - V(11), V(22), V(22)), Ink, 0.60f);
            Rectangle playR = new Rectangle(cx - V(13), cy - V(13), V(26), V(26));
            using (var b = new SolidBrush(Color.FromArgb(30, 0, 0, 0)))
                g.FillEllipse(b, new Rectangle(playR.X, playR.Y + V(1), playR.Width, playR.Height));
            using (var b = new LinearGradientBrush(playR, AccentLight, Accent, 90f)) g.FillEllipse(b, playR);
            using (var pen = new Pen(Color.FromArgb(34, 0, 0, 0), 1f)) g.DrawEllipse(pen, playR);
            Glyph(g, MediaFeed.DisplayPlayingFor(m) ? "pause" : "play", new Rectangle(cx - V(8), cy - V(8), V(16), V(16)), OnAccent, 0.78f);
        }

        void PaintFeatures(Graphics g)
        {
            if (!rMirror.IsEmpty) PaintFeature(g, rMirror, "mirror", "mirror", "手机镜像", "投屏到电脑");
        }

        void PaintFeature(Graphics g, Rectangle rc, string id, string glyph, string title, string sub)
        {
            Card(g, rc, id, 13);
            Rectangle ic = new Rectangle(rc.X + V(11), rc.Y + (rc.Height - V(30)) / 2, V(30), V(30));
            CircleIcon(g, ic, glyph, Accent, IconDisc());
            int tx = rc.X + V(51);
            Txt(g, title, fRowTitle, new Rectangle(tx, rc.Y + (rc.Height - V(22)) / 2, rc.Width - V(60), V(22)), Ink, 0);
        }

        void PaintStage(Graphics g)
        {
            if (rStage.IsEmpty) return;
            Card(g, rStage, "stage", 15);
            Glyph(g, "stage", new Rectangle(rStage.X + V(16), rStage.Y + V(20), V(34), V(34)), Ink, 0.78f);
            Txt(g, "台前调度", fRowTitle, new Rectangle(rStage.X + V(58), rStage.Y + (rStage.Height - V(22)) / 2, rStage.Width - V(78), V(22)), Ink, 0);
            Chevron(g, rStage.Right - V(18), rStage.Y + rStage.Height / 2, Chev);
        }

        void PaintDesks(Graphics g)
        {
            if (rDeskA.IsEmpty) return;
            PaintDesk(g, rDeskA, "deskorg", "folder", "桌面收纳");
            PaintDesk(g, rDeskB, "deskicon", "monitor", "桌面图标");
        }

        void PaintDesk(Graphics g, Rectangle rc, string id, string glyph, string label)
        {
            // 「桌面收纳」只看两张收纳卡自己在不在，总闸（「小组件」）关着时它也照样如实显示；
            // 两个开关各管各的，点一个不会把另一个的状态带跑。
            bool on = id == "deskorg"
                ? WidgetCfg.ShelfVisible
                : (id == "deskicon" && DesktopIcons.Hidden);
            if (on)
            {
                using (GraphicsPath p = SetUi.Round(new RectangleF(rc.X + 0.5f, rc.Y + 0.5f, rc.Width - 1, rc.Height - 1), V(Tokens.RadiusCard)))
                using (var b = new SolidBrush(Accent)) g.FillPath(b, p);
            }
            else Card(g, rc, id, 15);
            bool hidden = id == "deskicon" && DesktopIcons.Hidden;
            Color ink = on ? OnAccent : (hidden ? Chev : Ink);
            Glyph(g, glyph, new Rectangle(rc.X + (rc.Width - V(26)) / 2, rc.Y + V(14), V(26), V(26)), ink, 0.8f);
            Txt(g, label, fLabel, new Rectangle(rc.X, rc.Y + V(50), rc.Width, V(20)), on ? OnAccent : (hidden ? Sub : Ink), 1);
        }

        void PaintCircles(Graphics g)
        {
            if (rCircles[0].IsEmpty) return;
            string[] ids = { "hotspot", "light", "night", "autohide", "widgets" };
            string[] glyphs = { "hotspot", "sunmin", "moon", "dock", "widgets" };
            string[] labels = { "电脑热点", "浅色", "夜览", dockHidden ? "显示程序坞" : "隐藏程序坞", "小组件" };
            bool[] active = { false, lightOn, nightOn, dockHidden, widgetsOn };
            for (int i = 0; i < 5; i++)
            {
                Rectangle rc = rCircles[Appearance.Order().IndexOf((char)(48+i))];
                bool hot = hover == ids[i];
                // Off-state disc: a translucent cool grey, the way a control centre tile sits on glass. Solid
                // white made five pasted-on dots that fought the material behind them.
                Color bg = active[i] ? Accent
                    : (Theme.Light ? Color.FromArgb(hot ? 84 : 60, 118, 126, 146) : Color.FromArgb(hot ? 92 : 70, 236, 241, 252));
                using (var sh = new SolidBrush(Color.FromArgb(active[i] ? 30 : 12, 0, 0, 0)))
                    g.FillEllipse(sh, new Rectangle(rc.X, rc.Y + V(2), rc.Width, rc.Height));
                if (active[i])
                {
                    using (var b = new LinearGradientBrush(rc, AccentLight, Accent, 90f)) g.FillEllipse(b, rc);
                }
                else
                {
                    using (var b = new SolidBrush(bg)) g.FillEllipse(b, rc);
                }
                using (var pen = new Pen(Color.FromArgb(active[i] ? 70 : (Theme.Light ? 96 : 44), 255, 255, 255), 1f)) g.DrawEllipse(pen, rc);
                int pad = V(11);
                Glyph(g, glyphs[i], Rectangle.Inflate(rc, -pad, -pad),
                    active[i] ? OnAccent : (Theme.Light ? Color.FromArgb(48, 50, 56) : Color.FromArgb(238, 240, 246)), 0.9f);
                Txt(g, labels[i], fLabel, new Rectangle(rc.X - V(14), rc.Bottom + V(4), rc.Width + V(28), V(18)), Ink, 1);
            }
        }

        void PaintSliders(Graphics g)
        {
            if (!rSound.IsEmpty) PaintSound(g);
            if (!rDisplay.IsEmpty) PaintDisplay(g);
        }

        void PaintSound(Graphics g)
        {
            Card(g, rSound, "sound", 15);
            Glyph(g, "speakerwave", new Rectangle(rSound.X + V(14), rSound.Y + V(10), V(18), V(18)), Ink, 0.9f);
            string dev = string.IsNullOrEmpty(soundName) ? "扬声器" : soundName;
            Txt(g, "声音 · " + dev, Typography.Text(10.2f * fontScale, Weight.Semibold), new Rectangle(rSound.X + V(38), rSound.Y + V(7), V(180), V(22)), Ink, 0);
            int vol = volumeKnown ? volume : 50;
            Txt(g, vol + "%", fPct, new Rectangle(rSound.Right - V(170), rSound.Y + V(7), V(150), V(22)), Sub, 2);
            Chevron(g, rSound.Right - V(14), rSound.Y + V(18), Chev);
            Slider(g, "slidersound", tracks["slidersound"], vol / 100f);
        }

        void OnBrightnessChanged(int value)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<int>(OnBrightnessChanged), value); } catch { }
                return;
            }
            bright = value;
            Invalidate();
        }

        void PaintDisplay(Graphics g)
        {
            Card(g, rDisplay, "display", 15);
            Glyph(g, "sunmin", new Rectangle(rDisplay.X + V(14), rDisplay.Y + V(10), V(18), V(18)), Ink, 0.9f);
            Txt(g, "显示器", Typography.Text(10.2f * fontScale, Weight.Semibold), new Rectangle(rDisplay.X + V(38), rDisplay.Y + V(7), V(120), V(22)), Ink, 0);
            int bv = bright >= 0 ? bright : 90;
            Txt(g, bv + "%", fPct, new Rectangle(rDisplay.Right - V(72), rDisplay.Y + V(7), V(52), V(22)), Sub, 2);
            Chevron(g, rDisplay.Right - V(14), rDisplay.Y + V(18), Chev);
            Slider(g, "sliderdisplay", tracks["sliderdisplay"], bv / 100f);
        }

        void Slider(Graphics g, string id, Rectangle tr, float frac)
        {
            frac = Math.Max(0f, Math.Min(1f, frac));
            int h = V(8);
            Rectangle track = new Rectangle(tr.X, tr.Y + (tr.Height - h) / 2, tr.Width, h);
            using (var p = SetUi.Round(new RectangleF(track.X, track.Y, track.Width, track.Height), h / 2f))
            using (var b = new SolidBrush(SliderGroove)) g.FillPath(b, p);
            int fw = (int)Math.Round(track.Width * frac);
            if (fw > 2)
                using (var p = SetUi.Round(new RectangleF(track.X, track.Y, fw, track.Height), h / 2f))
                using (var b = new SolidBrush(Accent))
                    g.FillPath(b, p);

            int kd = V(17);
            int kx = track.X + fw - kd / 2;
            if (kx < track.X - kd / 2) kx = track.X - kd / 2;
            if (kx > track.Right - kd / 2) kx = track.Right - kd / 2;
            Rectangle knob = new Rectangle(kx, track.Y + track.Height / 2 - kd / 2, kd, kd);
            using (var b = new SolidBrush(Color.FromArgb(28, 0, 0, 0))) g.FillEllipse(b, new Rectangle(knob.X, knob.Y + V(1), knob.Width, knob.Height));
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, knob);
            using (var pen = new Pen(Color.FromArgb(200, 200, 202, 208))) g.DrawEllipse(pen, knob);
        }

        void PaintEdit(Graphics g)
        {
            bool hot = hover == "edit";
            using (GraphicsPath p = SetUi.Round(new RectangleF(rEdit.X + 0.5f, rEdit.Y + 0.5f, rEdit.Width - 1, rEdit.Height - 1), rEdit.Height / 2f))
            {
                int fill = Theme.Light ? (hot ? 235 : 170) : (hot ? 46 : 28);
                using (var b = new SolidBrush(Color.FromArgb(fill, 255, 255, 255))) g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(Theme.Light ? 150 : 70, 255, 255, 255))) g.DrawPath(pen, p);
            }
            Txt(g, editing ? "完成" : "编辑控制…", fEdit, rEdit, Ink, 1);
        }

        // Edit mode furniture: a white minus badge on every control, plus restore chips for the hidden ones.
        void PaintEditBadges(Graphics g)
        {
            int d = V(20);
            foreach (string k in EditKeys)
            {
                if (Hid(k)) continue;
                Rectangle rc = BandRect(k);
                if (rc.IsEmpty) continue;
                Rectangle badge = new Rectangle(rc.X - V(8), rc.Y - V(8), d, d);
                using (var b = new SolidBrush(Color.FromArgb(255, 252, 252, 253))) g.FillEllipse(b, badge);
                using (var pen = new Pen(Color.FromArgb(190, 176, 178, 186), Math.Max(1f, V(1f)))) g.DrawEllipse(pen, badge);
                using (var pen = new Pen(Color.FromArgb(255, 96, 98, 106), Math.Max(1.6f, V(1.6f))) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(pen, badge.X + V(6), badge.Y + badge.Height / 2f, badge.Right - V(6), badge.Y + badge.Height / 2f);
            }

            foreach (var kv in addHits)
            {
                bool hot = hover == "add:" + kv.Key;
                using (GraphicsPath p = SetUi.Round(new RectangleF(kv.Value.X + 0.5f, kv.Value.Y + 0.5f, kv.Value.Width - 1, kv.Value.Height - 1), kv.Value.Height / 2f))
                {
                    int fill = Theme.Light ? (hot ? 255 : 200) : (hot ? 54 : 32);
                    using (var b = new SolidBrush(Color.FromArgb(fill, 255, 255, 255))) g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(Theme.Light ? 160 : 76, 255, 255, 255))) g.DrawPath(pen, p);
                }
                Txt(g, "＋ " + EditLabel(kv.Key), fLabel, kv.Value, Ink, 1);
            }
        }

        // ---- small vector shapes the glyph table does not cover ----

        void DrawFolder(Graphics g, RectangleF r, Color c)
        {
            float pen = Math.Max(1.6f, r.Width * 0.085f);
            using (var p = new Pen(c, pen) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddLine(r.Left + r.Width * 0.04f, r.Top + r.Height * 0.30f, r.Left + r.Width * 0.30f, r.Top + r.Height * 0.30f);
                    path.AddLine(r.Left + r.Width * 0.30f, r.Top + r.Height * 0.30f, r.Left + r.Width * 0.40f, r.Top + r.Height * 0.16f);
                    path.AddLine(r.Left + r.Width * 0.40f, r.Top + r.Height * 0.16f, r.Left + r.Width * 0.72f, r.Top + r.Height * 0.16f);
                    path.AddLine(r.Left + r.Width * 0.72f, r.Top + r.Height * 0.16f, r.Left + r.Width * 0.80f, r.Top + r.Height * 0.30f);
                    path.AddLine(r.Left + r.Width * 0.80f, r.Top + r.Height * 0.30f, r.Right - r.Width * 0.08f, r.Top + r.Height * 0.30f);
                    g.DrawPath(p, path);
                }
                using (GraphicsPath body = SetUi.Round(new RectangleF(r.Left + r.Width * 0.06f, r.Top + r.Height * 0.32f, r.Width * 0.88f, r.Height * 0.54f), r.Width * 0.10f))
                    g.DrawPath(p, body);
            }
        }

        void DrawMonitor(Graphics g, RectangleF r, Color c, bool taskbar)
        {
            float pen = Math.Max(1.6f, r.Width * 0.085f);
            using (var p = new Pen(c, pen) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                RectangleF body = new RectangleF(r.Left + r.Width * 0.08f, r.Top + r.Height * 0.14f, r.Width * 0.84f, r.Height * 0.56f);
                using (GraphicsPath bp = SetUi.Round(body, r.Width * 0.10f)) g.DrawPath(p, bp);
                g.DrawLine(p, r.Left + r.Width * 0.36f, r.Top + r.Height * 0.82f, r.Left + r.Width * 0.64f, r.Top + r.Height * 0.82f);
                g.DrawLine(p, r.Left + r.Width * 0.50f, body.Bottom, r.Left + r.Width * 0.50f, r.Top + r.Height * 0.82f);
            }
        }

        void DrawDock(Graphics g, RectangleF r, Color c)
        {
            float pen = Math.Max(1.6f, r.Width * 0.085f);
            using (var p = new Pen(c, pen) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                using (GraphicsPath bp = SetUi.Round(new RectangleF(r.Left + r.Width * 0.12f, r.Top + r.Height * 0.60f, r.Width * 0.76f, r.Height * 0.26f), r.Width * 0.07f))
                    g.DrawPath(p, bp);
                float cx = r.Left + r.Width * 0.50f;
                g.DrawLine(p, cx, r.Top + r.Height * 0.14f, cx, r.Top + r.Height * 0.46f);
                g.DrawLines(p, new[] { new PointF(cx - r.Width * 0.13f, r.Top + r.Height * 0.29f), new PointF(cx, r.Top + r.Height * 0.14f), new PointF(cx + r.Width * 0.13f, r.Top + r.Height * 0.29f) });
            }
        }

        void DrawHotspot(Graphics g, RectangleF r, Color c)
        {
            float pen = Math.Max(1.6f, r.Width * 0.085f);
            using (var p = new Pen(c, pen) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float cx = r.Left + r.Width * 0.50f;
                float baseY = r.Top + r.Height * 0.78f;
                for (int i = 0; i < 3; i++)
                {
                    float rr = r.Width * (0.15f + i * 0.14f);
                    g.DrawArc(p, cx - rr, baseY - rr, rr * 2, rr * 2, 215, 110);
                }
                using (var b = new SolidBrush(c)) g.FillEllipse(b, cx - r.Width * 0.06f, baseY - r.Width * 0.06f, r.Width * 0.12f, r.Width * 0.12f);
            }
        }

        void DrawWidgets(Graphics g, RectangleF r, Color c)
        {
            float pen = Math.Max(1.5f, r.Width * 0.08f);
            float gap = r.Width * 0.10f;
            float w = (r.Width - gap) / 2f;
            using (var p = new Pen(c, pen) { LineJoin = LineJoin.Round })
            {
                for (int i = 0; i < 2; i++)
                    for (int j = 0; j < 2; j++)
                        using (GraphicsPath bp = SetUi.Round(new RectangleF(r.Left + j * (w + gap), r.Top + i * (w + gap), w, w), w * 0.28f))
                            g.DrawPath(p, bp);
            }
        }

        // =====================================================================
        // input

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string h = Hit(e.Location);
            if (h != hover) { hover = h; Cursor = h.Length > 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            if (drag.Length > 0)
            {
                // Only the left button drags: a pointer move with the button up must not touch the
                // slider, even when a WM_LBUTTONUP was swallowed by another surface.
                if ((GetAsyncKeyState(0x01) & 0x8000) == 0) { drag = ""; Capture = false; }
                else ApplySlider(drag, e.X);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            // Leaving the panel is the same story as moving inside it: the material is at rest, so only the
            // hover state has to be dropped, and the panel repaints just when a card really loses the pointer.
            if (hover.Length > 0) { hover = ""; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            foreach (string k in tracks.Keys)
            {
                Rectangle tr = tracks[k];
                Rectangle hit = new Rectangle(tr.X - V(6), tr.Y - V(10), tr.Width + V(12), tr.Height + V(20));
                if (hit.Contains(e.Location)) { drag = k; Capture = true; ApplySlider(k, e.X); return; }
            }
            string h = Hit(e.Location);
            if (h.Length == 0) return;
            lastHitPoint = e.Location;
            Run(h);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (drag == "slidersound") Audio.SetVolume(volume / 100f); // settle on the verified path
            drag = "";
            Capture = false;
        }

        // A lost capture ends the press: clear the sliders right here so a missed WM_LBUTTONUP can
        // never leave the knob following a pointer that is no longer holding the button.
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (Capture || drag.Length == 0 || (GetAsyncKeyState(0x01) & 0x8000) != 0) return;
            if (drag == "slidersound") Audio.SetVolume(volume / 100f);
            drag = "";
        }

        string Hit(Point p)
        {
            foreach (var kv in hits) if (kv.Value.Contains(p)) return kv.Key;
            return "";
        }

        void ApplySlider(string id, int x)
        {
            Rectangle tr = tracks[id];
            float frac = (x - tr.X) / (float)tr.Width;
            frac = Math.Max(0f, Math.Min(1f, frac));
            if (id == "slidersound")
            {
                // While dragging, follow the pointer exactly. Reading the level back here made the
                // knob jump backwards whenever the endpoint reported its previous value for a frame.
                Audio.SetVolumeQuick(frac);
                volume = (int)Math.Round(frac * 100);
                volumeKnown = true;
            }
            else
            {
                Brightness.SetLatest((int)Math.Round(frac * 100));
                bright = (int)Math.Round(frac * 100);
            }
            Invalidate();
        }

        void Run(string id)
        {
            if (editing)
            {
                if (id.StartsWith("del:")) { SetHidden(id.Substring(4), true); return; }
                if (id.StartsWith("add:")) { SetHidden(id.Substring(4), false); return; }
                if (id != "edit") return;   // controls are inert while rearranging
            }

            switch (id)
            {
                case "wifi": BeginClose(); TopBar.ShowPanel("wifi"); return;
                case "bt": BeginClose(); TopBar.ShowPanel("bluetooth"); return;
                case "record": BeginClose(); StartRecordingAfterClose(); return;
                case "shot": BeginClose(); Task.Run(async () => { await Task.Delay(320); try { ScreenCapture.Screenshot(); } catch { } }); return;
                case "mirror": BeginClose(); try { MirrorForm.Open(); } catch { } return;
                case "stage": try { WinUtil.Combo(WinUtil.VK_LWIN, 0x09); } catch { } BeginClose(); return;
                case "deskorg": WidgetCfg.ToggleShelf(); Invalidate(); return;
                case "deskicon": DesktopIcons.SetHidden(!DesktopIcons.Hidden); Invalidate(); return;
                case "hotspot": OpenUri("ms-settings:network-mobilehotspot"); return;
                case "light": lightOn = !lightOn; Invalidate(); ToggleDark(); return;
                case "night": nightOn = !nightOn; Invalidate(); try { NightLight.Set(nightOn); } catch { } return;
                case "autohide":
                {
                    bool showDock = !DockForm.ShowDockOn;
                    if (DockForm.Instance != null) DockForm.Instance.SetDockVisible(showDock);
                    dockHidden = !showDock;
                    Invalidate();
                    return;
                }
                case "widgets": widgetsOn = !widgetsOn; Invalidate(); try { WidgetCfg.Toggle(); } catch { } return;
                case "sounddev": OpenUri("ms-settings:sound"); return;
                case "npprev": MediaFeed.Previous(); Invalidate(); return;
                case "npplay": MediaFeed.TogglePlayPause(); Invalidate(); return;
                case "npnext": MediaFeed.Next(); Invalidate(); return;
                case "npseek":
                    {
                        MediaInfo m = Feed.Media;
                        if (m != null && m.Duration > 0)
                        {
                            Rectangle bar = new Rectangle(rPlaying.X + V(10), rPlaying.Y + V(61), rPlaying.Width - V(20), V(3));
                            double frac = (lastHitPoint.X - bar.X) / (double)Math.Max(1, bar.Width);
                            MediaFeed.Seek(m, Math.Max(0.0, Math.Min(1.0, frac)) * m.Duration, null);
                            Invalidate();
                        }
                        return;
                    }
                case "display": OpenUri("ms-settings:display"); return;
                case "edit": ToggleEdit(); return;
            }
        }

        void ToggleEdit()
        {
            editing = !editing;
            hover = "";
            Build();
            CaptureBackdrop();
            Invalidate();
            try { Program.Log("CC edit mode=" + editing + " size=" + Size + " bounds=" + Bounds); } catch { }
        }

        async void StartRecordingAfterClose(){await Task.Delay(320); ScreenCapture.ToggleRecord();}
        void SetHidden(string key, bool hide)
        {
            if (hide) hidden.Add(key); else hidden.Remove(key);
            SaveHidden(hidden);
            Build();
            CaptureBackdrop();
            Invalidate();
        }

        void OpenUri(string uri)
        {
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { }
            BeginClose();
        }

        void ToggleDark()
        {
            bool want = !DarkMode.IsOn();
            lightOn = !want;
            Task.Run(() => { try { DarkMode.Set(want); } catch { } });
        }

        // =====================================================================
        // heartbeat + data

        void Heartbeat()
        {
            if (closing || !IsHandleCreated) return;
            int now = Environment.TickCount;

            bool esc = (GetAsyncKeyState(0x1B) & 0x8000) != 0;
            if (esc && !escWas) { BeginClose(); return; }
            escWas = esc;

            bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0;
            // A layered/no-activate sheet can lose the first WM_LBUTTONDOWN to a top-most surface.
            // Recover the press edge from the physical mouse so the slider still starts.
            if (down && !downWas && drag.Length == 0 && Bounds.Contains(Cursor.Position))
            {
                Point pt = PointToClient(Cursor.Position);
                foreach (string k in tracks.Keys)
                {
                    Rectangle tr = tracks[k];
                    Rectangle hit = new Rectangle(tr.X - V(6), tr.Y - V(10), tr.Width + V(12), tr.Height + V(20));
                    if (!hit.Contains(pt)) continue;
                    drag = k;
                    try { Capture = true; } catch { }
                    ApplySlider(k, pt.X);
                    break;
                }
            }
            if (drag.Length > 0)
            {
                // ShowWithoutActivation windows can lose the mouse capture used by a slider.
                // Keep following the physical cursor until the button is released.
                if (!down)
                {
                    if (drag == "slidersound") Audio.SetVolume(volume / 100f); // settle on the verified path
                    drag = "";
                    Capture = false;
                }
                else if (unchecked(now - lastDragApply) > 35)
                {
                    lastDragApply = now;
                    ApplySlider(drag, PointToClient(Cursor.Position).X);
                }
            }
            // Clicks on the menu bar itself are left to TopBar, which toggles this sheet; closing here on mouse-down
            // would race its mouse-up handler and immediately reopen the sheet.
            if (down && !downWas && unchecked(now - openedAt) > 260 && unchecked(now - layoutAt) > 350 && Cursor.Position.Y > anchor.Y + V(3) && !Bounds.Contains(Cursor.Position))
            {
                BeginClose();
                return;
            }
            downWas = down;

            // The slider drags below still poll the physical cursor, because a no-activate layered window can
            // swallow WM_MOUSEMOVE; nothing else needs the cursor position now that the glass stays at rest.

            beat++;
            if (beat % 30 == 0)
            {
                MediaInfo mm = Feed.Media;
                int mk = mm == null ? 0
                    : (((mm.Title ?? "") + "\u0001" + (mm.Artist ?? "")).GetHashCode() ^ (MediaFeed.DisplayPlayingFor(mm) ? 1 : 0) ^ ((int)mm.Position << 1));
                if (mk != lastMediaKey) { lastMediaKey = mk; Invalidate(); }
            }
            if (beat % 90 == 0)
            {
                bool changed = SyncQuick();
                KickSlow();
                if (changed) Invalidate();
            }
            // 15 fps liquid flow while the sheet is open; the heavy background blur is still
            // a one-off capture, so this is only the cheap caustic highlight layer. The
            // governor stops this loop completely when the material degrades.
            if (LiquidGlass.Active && !GlassPerf.Degraded && beat % 5 == 0) Invalidate();
            if (GlassPerf.Version != perfSeen)
            {
                perfSeen = GlassPerf.Version;
                try { Program.Log("CC liquid perf degraded=" + GlassPerf.Degraded + " ema=" + GlassPerf.FrameMs.ToString("0.0") + "ms gpu=" + GlassPerf.GpuLoad.ToString("0")); } catch { }
                Invalidate();
            }
        }

        bool SyncQuick()
        {
            bool changed = false;
            try
            {
                // While the knob is held the pointer owns the value: polling the endpoint here
                // pulled the knob back to a stale level and looked like the volume drifting.
                if (drag.Length == 0)
                {
                    float v = Audio.Volume;
                    if (v >= 0)
                    {
                        int nv = (int)Math.Round(v * 100);
                        if (!volumeKnown || nv != volume) changed = true;
                        volume = nv;
                        volumeKnown = true;
                    }
                }
            }
            catch { }
            try { bool l = !DarkMode.IsOn(); if (l != lightOn) { lightOn = l; changed = true; } } catch { }
            try { bool? n = NightLight.IsOn(); if (n.HasValue && n.Value != nightOn) { nightOn = n.Value; changed = true; } } catch { }
            try { if (DockForm.Instance != null) { bool h = !DockForm.ShowDockOn; if (h != dockHidden) { dockHidden = h; changed = true; } } } catch { }
            try { bool w = WidgetCfg.IsOn; if (w != widgetsOn) { widgetsOn = w; changed = true; } } catch { }
            return changed;
        }

        void KickSlow()
        {
            if (busy) return;
            busy = true;
            Task.Run(() =>
            {
                bool? bt = null;
                int br = -2;
                int btc = -1;
                string ss = null;
                string snd = null;
                try { bt = DeviceFeed.RadioOn("Bluetooth"); } catch { }
                try { btc = DeviceFeed.ConnectedBluetooth().Count; } catch { }
                try { string def; DeviceFeed.AudioOutputs(out def); snd = def; } catch { }
                try { br = Brightness.Get(); } catch { }
                try
                {
                    WifiNetwork cur = Wifi.Scan().FirstOrDefault(n => n.Connected);
                    ss = cur == null ? "" : cur.Name;
                }
                catch { }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        busy = false;
                        bool ch = false;
                        if (bt.HasValue && bt != btOn) { btOn = bt; ch = true; }
                        if (btc >= 0 && btc != btConnected) { btConnected = btc; ch = true; }
                        if (br != -2 && br != bright) { bright = br; ch = true; }
                        if (ss != null && ss != ssid) { ssid = ss; ch = true; }
                        if (snd != null && snd != soundName) { soundName = snd; ch = true; }
                        if (ch) Invalidate();
                    }));
                }
                catch { busy = false; }
            });
        }

        public void BeginClose()
        {
            if (closing) return;
            closing = true;
            drag = "";
            Capture = false;
            try { if (tick != null) tick.Stop(); } catch { }
            // Leave the screen first, then destroy. Tearing the layered window down (two full-size backdrop
            // bitmaps plus the form) costs long enough to be visible as a hitch, and hiding is instant.
            try { Hide(); } catch { }
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            // Note: no LiquidGlass.ClearCaches() here. Those caches are shared with the dock, the menu bar and
            // every card, and the lens entries are keyed by rect, so dropping the centre's entries took the whole
            // shell's glass with it: the next frame everywhere had to rebuild its lens. That was the hitch on
            // close. The panel's own bitmaps are the only thing this form owns, and they are disposed below.
            base.OnFormClosed(e);
            Brightness.Changed -= OnBrightnessChanged;
            try { if (tick != null) { tick.Stop(); tick.Dispose(); } } catch { }
            if (backdrop != null) { backdrop.Dispose(); backdrop = null; }
            if (backdropSharp != null) { backdropSharp.Dispose(); backdropSharp = null; }
        }

        // Headless render used by "--cc-shot <png>" while iterating on the layout.
        public static int Shot(string path, string mode = null)
        {
            Application.EnableVisualStyles();
            // A real launch resolves the stored theme before any window paints; this headless path used to skip
            // that and silently fall back to the dark default, so the render it produced was not what users see.
            Theme.Refresh();
            using (var f = new ControlCenterPanel(new Point(200, 200)))
            {
                if (!string.IsNullOrEmpty(mode))
                {
                    int at = mode.IndexOf("hide:", StringComparison.OrdinalIgnoreCase);
                    if (at >= 0) f.hidden.Add(mode.Substring(at + 5).Trim());
                    if (mode.IndexOf("edit", StringComparison.OrdinalIgnoreCase) >= 0) f.editing = true;
                    f.Build();
                }
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                    bmp.Save(path, ImageFormat.Png);
                }
            }
            return 0;
        }
    }
}
