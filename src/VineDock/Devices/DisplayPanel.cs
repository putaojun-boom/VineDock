// VineDock 4.0-style Display sheet, hung under the menu-bar display icon: brightness, the three appearance
// switches, refresh rate and resolution. Same glass and the same flat accent as Control Center, because both
// sheets are the same surface seen from two doors.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VineDock
{
    sealed class DisplayPanel : Form
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public struct POINT { public int X; public int Y; }

        // Logical design box (96 dpi): title strip, brightness card, three equal switches, refresh card,
        // resolution card. Heights below are laid out in these units and scaled by s at paint time.
        const int DW = 380;
        const int DH = 470;

        static Color Ink { get { return Theme.Light ? Palette.TextPrimary : Palette.TextPrimaryDark; } }
        static Color Sub { get { return Theme.Light ? Palette.TextSecondary : Palette.TextSecondaryDark; } }
        static Color Accent { get { return Palette.Accent; } }
        static Color OnAccent { get { return Color.FromArgb(255, 255, 255, 255); } }
        static Color Groove { get { return Theme.Light ? Color.FromArgb(255, 210, 214, 222) : Color.FromArgb(52, 255, 255, 255); } }
        // Unpainted cards sit a step above the sheet, so a switch reads as pressable before it is pressed.
        static Color CardFill { get { return Theme.Light ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(30, 255, 255, 255); } }
        static Color CardRim { get { return Theme.Light ? Color.FromArgb(70, 255, 255, 255) : Color.FromArgb(26, 255, 255, 255); } }

        readonly float s;
        readonly Dictionary<string, Rectangle> hits = new Dictionary<string, Rectangle>();
        readonly DisplayModes.Display display;
        readonly string device;

        Bitmap backdrop;
        Timer tick;
        int openedAt, beat;
        bool closing, downWas, escWas, primed, dragging;
        string hover = "";
        // Writes such as the theme switch land a moment later on another thread; polling the old value straight
        // after a click would flash the switch back to where it was.
        int holdUntil;
        // The panel is a live sheet, not a snapshot: Windows can flip light/dark while it is open, and the
        // sheet, the cards and the ink all read Theme.Light, so re-read it on a slow beat and repaint.
        int themeTick;
        bool lightSeen;

        int bright = -1;
        bool darkOn, nightOn;
        DisplayModes.Mode cur;
        readonly List<int> rates = new List<int>();
        readonly List<DisplayModes.Mode> modes = new List<DisplayModes.Mode>();

        Rectangle rBright, rTrack, rDark, rNight, rHzCard, rResCard;
        readonly Rectangle[] rHz = new Rectangle[3];
        readonly Rectangle[] rRes = new Rectangle[3];

        Font fTitle, fSub, fCard, fBtn, fRow;

        public DisplayPanel(Point anchor)
        {
            Screen screen = Screen.FromPoint(anchor);
            device = screen.DeviceName;
            display = new DisplayModes.Display(device);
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
            try { Theme.Refresh(); } catch { }
            lightSeen = Theme.Light;

            Rectangle area = screen.WorkingArea;
            int x = anchor.X - Width / 2;
            if (x < area.Left) x = area.Left;
            if (x + Width > area.Right) x = area.Right - Width;
            int y = anchor.Y + V(6);
            if (y + Height > area.Bottom - V(4)) y = Math.Max(area.Top, area.Bottom - Height - V(4));
            Location = new Point(x, y);

            fTitle = Typography.Text(15f, Weight.Semibold);
            fSub = Typography.Text(9.6f);
            fCard = Typography.Text(10.2f, Weight.Semibold);
            fBtn = Typography.Text(9.6f, Weight.Medium);
            fRow = Typography.Text(10.4f);

            LayoutSheet();

            CaptureBackdrop();
            openedAt = Environment.TickCount;
            PollAll(true);
            tick = new Timer { Interval = 33 };
            tick.Tick += (o, e) => Heartbeat();
            tick.Start();
        }

        int V(float px) { return (int)Math.Round(px * s); }
        Rectangle R(float x, float y, float w, float h) { return new Rectangle(V(x), V(y), V(w), V(h)); }

        // The sheet's own geometry. Kept in one place so hit boxes and paint can never drift apart.
        void LayoutSheet()
        {
            int pad = 16, w = DW - pad * 2;
            rBright = R(pad, 48, w, 56);
            rTrack = R(pad + 42, 48 + 22, w - 42 - 54, 12);
            hits["bright"] = R(pad + 30, 48 + 12, w - 30, 32);

            int gap = 8, bw = (w - gap) / 2, by = 116, bh = 74;
            rDark = R(pad, by, bw, bh);
            rNight = R(pad + bw + gap, by, bw, bh);

            rHzCard = R(pad, 202, w, 88);
            int hw = (w - 28 - gap * 2) / 3;
            for (int i = 0; i < 3; i++) rHz[i] = R(pad + 14 + i * (hw + gap), 202 + 34, hw, 34);

            rResCard = R(pad, 302, w, 30 + 3 * 36 + 8);
            for (int i = 0; i < 3; i++) rRes[i] = R(pad + 6, 302 + 26 + i * 36, w - 12, 34);

            hits["dark"] = rDark;
            hits["night"] = rNight;
        }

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

        // ------------------------------------------------------------------ data

        void PollAll(bool force)
        {
            // Theme first and outside the hold window: flipping 深色模式 has to recolour this very sheet,
            // and that is a repaint, not a switch state that could flash back.
            bool themeChanged = false;
            if (force || unchecked(Environment.TickCount - themeTick) > 1000)
            {
                themeTick = Environment.TickCount;
                try { Theme.Refresh(); } catch { }
                if (Theme.Light != lightSeen) { lightSeen = Theme.Light; themeChanged = true; }
            }
            if (themeChanged) Invalidate();
            if (!force && Environment.TickCount < holdUntil) return;
            int b = -1;
            try { b = Brightness.Get(); } catch { }
            bool d = darkOn, n = nightOn;
            try { d = DarkMode.IsOn(); } catch { }
            try { bool? v = NightLight.IsOn(); n = v.HasValue && v.Value; } catch { }
            DisplayModes.Mode c = display.Read(false);
            bool modeChanged = force || !c.Matches(cur);

            bool changed = modeChanged || themeChanged || d != darkOn || n != nightOn;
            if (b >= 0 && b != bright) { bright = b; changed = true; }

            darkOn = d; nightOn = n; cur = c;
            if (modeChanged) Rebuild();
            if (changed) Invalidate();
        }

        void Rebuild()
        {
            DisplayModes.Choices(cur,display.Supported(),modes,rates);
            hits.Remove("hz0"); hits.Remove("hz1"); hits.Remove("hz2");
            for (int i = 0; i < rates.Count && i < 3; i++) hits["hz" + i] = rHz[i];
            hits.Remove("res0"); hits.Remove("res1"); hits.Remove("res2");
            for (int i = 0; i < modes.Count && i < 3; i++) hits["res" + i] = rRes[i];
        }

        void Heartbeat()
        {
            beat++;
            if (closing) return;
            PollInput();
            if (!closing && beat % 40 == 1) PollAll(false);
        }

        void PollInput()
        {
            POINT pt; GetCursorPos(out pt);
            Point screen = new Point(pt.X, pt.Y);
            bool esc = (GetAsyncKeyState(0x1B) & 0x8000) != 0;
            if (esc && !escWas) { ClosePanel(); return; }
            escWas = esc;

            bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0;
            // Poll only for dismissal outside this no-activate sheet. Short
            // clicks inside must not be lost between timer ticks.
            if (primed && down && !downWas && !dragging && !Bounds.Contains(screen) &&
                unchecked(Environment.TickCount-openedAt)>280) { ClosePanel(); return; }
            primed=true;
            downWas=down;
            if (!down) dragging=false;

            string old = hover;
            hover = "";
            if (Bounds.Contains(screen))
            {
                Point p = PointToClient(screen);
                foreach (var kv in hits) if (kv.Value.Contains(p)) { hover = kv.Key; break; }
            }
            if (hover != old) Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || closing) return;
            dragging = rTrack.Contains(e.Location) || hits["bright"].Contains(e.Location);
            if (dragging) SetBright(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging && e.Button==MouseButtons.Left && !closing) SetBright(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button==MouseButtons.Left) dragging=false;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (closing || dragging || e.Button!=MouseButtons.Left) return;
            if (rDark.Contains(e.Location)) { ToggleDark(); return; }
            if (rNight.Contains(e.Location)) { ToggleNight(); return; }
            for (int i=0;i<rates.Count;i++)
                if (rHz[i].Contains(e.Location))
                {
                    var target=cur;
                    target.Hz=rates[i];
                    SetMode(target);
                    return;
                }
            for (int i=0;i<modes.Count && i<rRes.Length;i++)
                if (rRes[i].Contains(e.Location)) { SetMode(modes[i]); return; }
        }

        void SetBright(int x)
        {
            float frac = (x - rTrack.Left) / (float)Math.Max(1, rTrack.Width);
            frac = Math.Max(0, Math.Min(1, frac));
            int pct = (int)Math.Round(frac * 100);
            if (pct == bright) return;
            bright = pct;
            try { Brightness.SetLatest(pct); } catch { }
            Invalidate();
        }

        void ToggleDark()
        {
            bool want = !DarkMode.IsOn();
            darkOn = want;
            holdUntil = Environment.TickCount + 900;
            Invalidate();
            Task.Run(() => { try { DarkMode.Set(want); } catch { } });
        }

        void ToggleNight()
        {
            bool want = !nightOn;
            nightOn = want;
            holdUntil = Environment.TickCount + 700;
            Invalidate();
            try { NightLight.Set(want); } catch { }
        }

        void SetMode(DisplayModes.Mode mode)
        {
            if (mode.Matches(cur)) return;
            // Display changes can close or relocate every flyout. Retire this one
            // before the driver call, outside the confirmation's modal message loop.
            ClosePanel();
            try
            {
                string problem=DisplayModes.Apply(display,cur,mode,live=>DisplayModes.Confirm(device,live));
                if (problem!=null)
                    MessageBox.Show(problem,"VineDock · 显示设置",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                Program.Log(ex);
                MessageBox.Show("切换失败，请在 Windows 显示设置中核对当前模式。","VineDock · 显示设置",
                    MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }

        public void ClosePanel()
        {
            if (closing) return;
            closing=true;
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                closing=true;
                if (tick!=null) { tick.Dispose(); tick=null; }
                if (backdrop!=null) { backdrop.Dispose(); backdrop=null; }
            }
            base.Dispose(disposing);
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
            PaintBright(g);
            PaintSwitches(g);
            PaintRates(g);
            PaintModes(g);
        }

        void PaintGlass(Graphics g)
        {
            RectangleF full = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            // The sheet colour has to come from the same theme value as Ink and Sub, otherwise a dark
            // theme draws near-white text on a near-white sheet and the whole card goes unreadable.
            Color sheet = Theme.Light ? Palette.SurfaceLight : Palette.SurfaceDark;
            using (GraphicsPath outer = SetUi.Round(full, V(24)))
            {
                GraphicsState st = g.Save();
                g.SetClip(outer, CombineMode.Replace);
                using (var b = new SolidBrush(Palette.Alpha(sheet, 238))) g.FillRectangle(b, ClientRectangle);
                if (backdrop != null) g.DrawImage(backdrop, ClientRectangle);
                using (var t = new SolidBrush(Palette.Alpha(sheet, 214))) g.FillRectangle(t, ClientRectangle);
                using (var sheen = new LinearGradientBrush(new Rectangle(0, 0, Width, Math.Max(1, V(140))), Color.FromArgb(Theme.Light ? 52 : 26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    g.FillRectangle(sheen, 0, 0, Width, V(140));
                g.Restore(st);
                using (var pen = new Pen(Color.FromArgb(Theme.Light ? 135 : 60, 255, 255, 255), 1f)) g.DrawPath(pen, outer);
            }
        }

        void Card(Graphics g, Rectangle rc, bool hot)
        {
            using (GraphicsPath p = SetUi.Round(new RectangleF(rc.X, rc.Y, rc.Width, rc.Height), V(14)))
            {
                int a = Theme.Light ? (hot ? 190 : 150) : (hot ? 44 : 30);
                using (var b = new SolidBrush(Color.FromArgb(a, 255, 255, 255))) g.FillPath(b, p);
                using (var pen = new Pen(CardRim, 1f)) g.DrawPath(pen, p);
            }
        }

        void Txt(Graphics g, string text, Font f, Rectangle rc, Color c, int align)
        {
            TextFormatFlags fl = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (align == 1) fl |= TextFormatFlags.HorizontalCenter;
            else if (align == 2) fl |= TextFormatFlags.Right;
            TextRenderer.DrawText(g, text, f, rc, c, fl);
        }

        void PaintHead(Graphics g)
        {
            Txt(g, "显示器", fTitle, R(20, 14, 160, 26), Ink, 0);
            string info = cur.Valid ? cur.Label + (cur.Hz>1 ? " · " + cur.Hz + " Hz" : "") : "显示器不可用";
            Txt(g, info, fSub, R(DW - 200, 18, 180, 20), Sub, 2);
        }

        void PaintBright(Graphics g)
        {
            Card(g, rBright, hover == "bright" || dragging);
            DrawSun(g, new Rectangle(rBright.X + V(16), rBright.Y + V(20), V(16), V(16)), Ink);
            float frac = bright < 0 ? 0 : bright / 100f;
            DrawTrack(g, rTrack, frac);
            string pct = (bright < 0 ? "--" : bright.ToString()) + "%";
            Txt(g, pct, fSub, new Rectangle(rBright.Right - V(52), rBright.Y + V(6), V(40), V(18)), Sub, 2);
        }

        // One flat groove with one flat fill: the same progress bar the volume and brightness cards use
        // everywhere else in the shell, so no two sliders look like different ideas.
        void DrawTrack(Graphics g, Rectangle rc, float frac)
        {
            int h = Math.Max(2, rc.Height / 2);
            Rectangle groove = new Rectangle(rc.X, rc.Y + (rc.Height - h) / 2, rc.Width, h);
            using (GraphicsPath p = SetUi.Round(groove, h / 2f))
                using (var b = new SolidBrush(Groove)) g.FillPath(b, p);
            int fw = (int)Math.Round(rc.Width * Math.Max(0, Math.Min(1, frac)));
            if (fw > 2)
            {
                Rectangle fill = new Rectangle(rc.X, groove.Y, fw, h);
                using (GraphicsPath p = SetUi.Round(fill, h / 2f))
                    using (var b = new SolidBrush(Accent)) g.FillPath(b, p);
            }
            int knob = Math.Max(8, rc.Height + 6);
            int kx = rc.X + fw - knob / 2;
            kx = Math.Max(rc.X - knob / 2, Math.Min(rc.X + rc.Width - knob / 2, kx));
            int ky = rc.Y + rc.Height / 2 - knob / 2;
            using (var b = new SolidBrush(Color.FromArgb(252, 255, 255, 255))) g.FillEllipse(b, kx, ky, knob, knob);
            using (var pen = new Pen(Color.FromArgb(30, 0, 0, 0), 1f)) g.DrawEllipse(pen, kx, ky, knob, knob);
        }

        void PaintSwitches(Graphics g)
        {
            DrawSwitch(g, rDark, "dark", darkOn, "moon");
            DrawSwitch(g, rNight, "night", nightOn, "night");
            Txt(g, "深色模式", fBtn, new Rectangle(rDark.X, rDark.Y + V(38), rDark.Width, V(20)), darkOn ? OnAccent : Ink, 1);
            Txt(g, "夜景模式", fBtn, new Rectangle(rNight.X, rNight.Y + V(38), rNight.Width, V(20)), nightOn ? OnAccent : Ink, 1);
        }

        void DrawSwitch(Graphics g, Rectangle rc, string id, bool on, string glyph)
        {
            using (GraphicsPath p = SetUi.Round(new RectangleF(rc.X, rc.Y, rc.Width, rc.Height), V(14)))
            {
                if (on)
                {
                    using (var b = new SolidBrush(Accent)) g.FillPath(b, p);
                }
                else
                {
                    int a = hover == id ? (Theme.Light ? 190 : 44) : (Theme.Light ? 150 : 30);
                    using (var b = new SolidBrush(Color.FromArgb(a, 255, 255, 255))) g.FillPath(b, p);
                    using (var pen = new Pen(CardRim, 1f)) g.DrawPath(pen, p);
                }
            }
            Rectangle ic = new Rectangle(rc.X + rc.Width / 2 - V(9), rc.Y + V(14), V(18), V(18));
            Color ink = on ? OnAccent : Ink;
            if (glyph == "moon") DrawMoon(g, ic, ink);
            else DrawNight(g, ic, ink);
        }

        void PaintRates(Graphics g)
        {
            // rHzCard and rHz[] already carry the DPI scale: they are hit boxes. Painting them through R() again
            // scaled them twice and pushed the card title below its own buttons.
            Card(g, rHzCard, false);
            Txt(g, "刷新率", fSub, new Rectangle(rHzCard.X + V(14), rHzCard.Y + V(6), V(200), V(20)), Sub, 0);
            for (int i = 0; i < rates.Count && i < 3; i++)
            {
                Rectangle rc = rHz[i];
                bool on = rates[i] == cur.Hz;
                bool hot = hover == ("hz" + i);
                using (GraphicsPath p = SetUi.Round(new RectangleF(rc.X, rc.Y, rc.Width, rc.Height), V(10)))
                {
                    if (on) using (var b = new SolidBrush(Accent)) g.FillPath(b, p);
                    else
                    {
                        int a = hot ? (Theme.Light ? 200 : 48) : (Theme.Light ? 160 : 32);
                        using (var b = new SolidBrush(Color.FromArgb(a, 255, 255, 255))) g.FillPath(b, p);
                    }
                }
                Txt(g, rates[i] + " Hz", fBtn, rc, on ? OnAccent : Ink, 1);
            }
        }

        void PaintModes(Graphics g)
        {
            Card(g, rResCard, false);
            Txt(g, "分辨率（点击预览，确认后保留）", fSub, new Rectangle(rResCard.X + V(14), rResCard.Y + V(6), rResCard.Width - V(28), V(18)), Sub, 0);
            for (int i = 0; i < modes.Count && i < 3; i++)
            {
                Rectangle rc = rRes[i];
                DisplayModes.Mode m = modes[i];
                bool on = m.SameSize(cur);
                if (on)
                {
                    using (var b = new SolidBrush(Color.FromArgb(Theme.Light ? 120 : 28, Accent.R, Accent.G, Accent.B)))
                        g.FillRectangle(b, rc);
                }
                else if (hover == ("res" + i))
                {
                    using (var b = new SolidBrush(Theme.Light ? Color.FromArgb(60, 0, 0, 0) : Color.FromArgb(30, 255, 255, 255)))
                        g.FillRectangle(b, rc);
                }

                string label = m.Label;
                if (on) label += "（当前）";
                else if (m.Hz>1 && m.Hz!=cur.Hz) label += " · " + m.Hz + " Hz";
                Txt(g, label, fRow, new Rectangle(rc.X + V(8), rc.Y, rc.Width - V(40), rc.Height), on ? Accent : Ink, 0);
                if (on) DrawCheck(g, new Rectangle(rc.Right - V(26), rc.Y + V(10), V(14), V(14)), Accent);
            }
        }

        // ------------------------------------------------------------------ glyphs

        static void DrawSun(Graphics g, Rectangle rc, Color c)
        {
            float cx = rc.X + rc.Width / 2f, cy = rc.Y + rc.Height / 2f;
            float r = rc.Width * 0.2f;
            using (var b = new SolidBrush(c)) g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(c, Math.Max(1.2f, rc.Width * 0.075f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                for (int i = 0; i < 8; i++)
                {
                    double a = Math.PI * i / 4;
                    float x1 = cx + (float)Math.Cos(a) * (r + rc.Width * 0.11f);
                    float y1 = cy + (float)Math.Sin(a) * (r + rc.Width * 0.11f);
                    float x2 = cx + (float)Math.Cos(a) * (r + rc.Width * 0.24f);
                    float y2 = cy + (float)Math.Sin(a) * (r + rc.Width * 0.24f);
                    g.DrawLine(pen, x1, y1, x2, y2);
                }
        }

        static void DrawMoon(Graphics g, Rectangle rc, Color c)
        {
            float u = rc.Width / 18f;
            using (var path = new GraphicsPath())
            {
                // A lit disc with a second disc bitten out of its lower-right: reads as a crescent at 18 px,
                // where a stroked moon turns into a smudge.
                path.AddEllipse(rc.X + 2 * u, rc.Y + 2 * u, 14 * u, 14 * u);
                path.AddEllipse(rc.X + 8 * u, rc.Y + 8 * u, 12 * u, 12 * u);
                path.FillMode = FillMode.Alternate;
                using (var b = new SolidBrush(c)) g.FillPath(b, path);
            }
        }

        // Night shift: a half-lit disc, the same idea as the Control Center tile.
        static void DrawNight(Graphics g, Rectangle rc, Color c)
        {
            float cx = rc.X + rc.Width / 2f, cy = rc.Y + rc.Height / 2f, r = rc.Width * 0.34f;
            using (var pen = new Pen(c, Math.Max(1.4f, rc.Width * 0.085f)))
                g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
            using (var b = new SolidBrush(c))
                g.FillPie(b, cx - r, cy - r, r * 2, r * 2, 270, 180);
        }

        static void DrawCheck(Graphics g, Rectangle rc, Color c)
        {
            using (var pen = new Pen(c, Math.Max(1.6f, rc.Width * 0.16f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLine(pen, rc.X + rc.Width * 0.16f, rc.Y + rc.Height * 0.55f, rc.X + rc.Width * 0.42f, rc.Y + rc.Height * 0.8f);
                g.DrawLine(pen, rc.X + rc.Width * 0.42f, rc.Y + rc.Height * 0.8f, rc.X + rc.Width * 0.86f, rc.Y + rc.Height * 0.22f);
            }
        }
    }
}
