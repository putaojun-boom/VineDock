// "iPhone 屏幕镜像" panel: the glass card from the reference design, drawn by hand in the same visual language as the
// rest of VineDock. It drives the MirrorDock AirPlay engine (Mirror.cs) and collapses to a slim floating bar while a
// phone is on screen so it never covers the picture.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    sealed class MirrorForm : Form
    {
        // ---- static entry ----

        static MirrorForm current;

        // "--mirror-shot <png>": headless layout check used while building the panel (no engine started).
        public static int Shot(string path)
        {
            return Shot(path, "iphone");
        }

        public static int Shot(string path, string which)
        {
            try
            {
                var f = new MirrorForm();
                if (!string.IsNullOrEmpty(which)) f.tab = which;
                f.SyncTheme();
                f.Relayout(ContentY);
                f.Location = new Point(60, 60);
                f.CaptureBackdrop();
                f.Show();
                f.Activate();
                Application.DoEvents();
                System.Threading.Thread.Sleep(350);
                Application.DoEvents();
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
                // real pixels (blurred backdrop + window chrome) for a quick visual check
                Rectangle box = f.Bounds;
                using (var scr = new Bitmap(box.Width, box.Height))
                {
                    using (Graphics sg = Graphics.FromImage(scr))
                        sg.CopyFromScreen(box.Left, box.Top, 0, 0, box.Size);
                    scr.Save(Path.ChangeExtension(path, null) + "-screen.png", System.Drawing.Imaging.ImageFormat.Png);
                }
                f.Close();
                return 0;
            }
            catch (Exception ex) { Program.Log("MIRROR shot: " + ex); return 1; }
        }

        // "--mirror-open-test <png>": opens the panel exactly like the menu does, lets it auto-start, shoots the screen.
        public static int OpenTest(string path)
        {
            try
            {
                Open();
                for (int i = 0; i < 25; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(100); }
                Program.Log("MIRROR opentest running=" + Mirror.Running + " listening=" + Mirror.Listening + " connected=" + Mirror.Connected + " bounds=" + (current == null ? "null" : current.Bounds.ToString()));
                if (current != null && !current.IsDisposed)
                {
                    Rectangle box = current.Bounds;
                    using (var scr = new Bitmap(box.Width, box.Height))
                    {
                        using (Graphics sg = Graphics.FromImage(scr)) sg.CopyFromScreen(box.Left, box.Top, 0, 0, box.Size);
                        scr.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    current.Close();
                    current = null;
                }
                Mirror.Stop();
                return Mirror.Listening ? 0 : 2;
            }
            catch (Exception ex) { Program.Log("MIRROR opentest: " + ex); return 1; }
        }

        public static void Open()
        {
            try
            {
                if (current != null && !current.IsDisposed)
                {
                    current.Expand();
                    current.Show();
                    current.Activate();
                    current.RefreshState(true);
                    return;
                }
                current = new MirrorForm();
                current.ShowPanel();
            }
            catch (Exception ex)
            {
                Program.Log("MirrorForm.Open: " + ex);
                try { MessageBox.Show(Zh.F("The iPhone mirroring panel could not open: {0}", ex.Message), Brand.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning); } catch { }
            }
        }

        // ---- design constants (96-dpi units) ----

        const int DW = 470, Pad = 22, Radius = 26;
        const int HeaderY = 18, TabsY = 56, TabH = 40, ContentY = 108;

        float s = 1f;
        int V(int px) { return (int)Math.Round(px * s); }
        int D(int px) { return px; }

        // ---- state ----

        string tab = "iphone";
        bool compact, autoCollapsed;
        string hoverKey = "";
        Bitmap backdrop;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer toastTimer = new System.Windows.Forms.Timer();
        string toast = "";
        int lastHash;

        List<AndroidDevice> devices = new List<AndroidDevice>();
        string androidError = "";
        bool androidScanning;
        string androidQuality = "sharp";
        bool androidStarted;

        // Android / Harmony tabs share one layout: [ip, pair ip, pair code], two switches.
        readonly string[] aField = { "", "", "" };
        readonly string[] hField = { "", "", "" };
        string focusField = "";
        bool androidStayAwake = true, androidOnTop, harmonyStayAwake = true, harmonyOnTop;

        // Tabs body geometry (logical units). Painting and hit testing both read these, so they cannot drift apart.
        const int BodyH = 858;
        const int MockY = 104, MockH = 250;
        const int StatusY = 364;
        const int IPY = 390, PairY = 436, QualityY = 482;
        const int Toggle1Y = 528, Toggle2Y = 566, CTAY = 608;
        const int SecondaryY = 666, NotesY = 714;
        const int RowH = 38;

        // The iPhone page shares the phone tabs' skeleton: the two field rows there are the AirPlay name and the
        // local address here, so every later row (quality, CTA, secondary, notes) sits on the same Y in all tabs.
        const int IphQualityY = QualityY, IphCTAY = CTAY, IphSecondaryY = SecondaryY, IphNotesY = NotesY;

        readonly Dictionary<string, Rectangle> hits = new Dictionary<string, Rectangle>();

        // Follows the four Themes like the rest of the app: read live from SetUi instead of caching a constant, so
        // switching theme repaints the tabs, chips and the big button without reopening the panel.
        static Color Accent { get { return SetUi.Accent; } }

        // Mint and cyan accents are light enough that white labels wash out on them; pick the label colour from the
        // accent's perceived brightness, the same rule Ink.Button uses for primary buttons.
        static Color OnAccent
        {
            get
            {
                Color a = Accent;
                int luma = (a.R * 299 + a.G * 587 + a.B * 114) / 1000;
                return luma > 150 ? Color.FromArgb(16, 20, 24) : Color.White;
            }
        }
        static readonly Color Green = Palette.Success;
        static readonly Color Red = Color.FromArgb(255, 59, 48);
        static readonly Color Amber = Palette.Warning;

        // theme-dependent colours, refreshed each paint
        Color cText, cSub, cFaint, cCard, cCardLine, cChipHover, cPage;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        // =====================================================================

        MirrorForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            Text = Zh.T("iPhone Screen Mirroring");
            s = Math.Max(1f, Dpi.Of(Screen.PrimaryScreen));
            ApplyTheme();

            tick.Interval = 700;
            tick.Tick += (a, b) => Poll();
            toastTimer.Interval = 3600;
            toastTimer.Tick += (a, b) => { toastTimer.Stop(); toast = ""; Invalidate(); };

            KeyDown += (a, e) => { if (e.KeyCode == Keys.Escape) { if (focusField.Length > 0) { focusField = ""; Invalidate(); } else Close(); } };
            FormClosed += (a, b) => { tick.Stop(); toastTimer.Stop(); if (current == this) current = null; };
        }

        // ---- text fields (wireless IP / pair code) ----

        string[] FieldsOf(string key)
        {
            return key.Length > 0 && key[0] == 'h' ? hField : aField;
        }

        int FieldIndex(string key)
        {
            if (key.EndsWith(":ip")) return 0;
            return key.EndsWith(":pair") ? 1 : 2;
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (focusField.Length == 0) { base.OnKeyPress(e); return; }
            if (char.IsControl(e.KeyChar)) return;
            string[] f = FieldsOf(focusField);
            int i = FieldIndex(focusField);
            if (f[i].Length < 46) f[i] += e.KeyChar;
            e.Handled = true;
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (focusField.Length > 0)
            {
                string[] f = FieldsOf(focusField);
                int i = FieldIndex(focusField);
                if (e.KeyCode == Keys.Back)
                {
                    if (f[i].Length > 0) f[i] = f[i].Substring(0, f[i].Length - 1);
                    e.Handled = true;
                    Invalidate();
                    return;
                }
                if (e.Control && e.KeyCode == Keys.V)
                {
                    try
                    {
                        string clip = Clipboard.ContainsText() ? Clipboard.GetText().Trim() : "";
                        clip = clip.Replace("\r", "").Replace("\n", "");
                        if (clip.Length > 0) f[i] = clip.Length > 46 ? clip.Substring(0, 46) : clip;
                    }
                    catch { }
                    e.Handled = true;
                    Invalidate();
                    return;
                }
                if (e.KeyCode == Keys.Enter)
                {
                    RunKey(focusField[0] + (i == 0 ? ":connect" : ":pairgo"));
                    e.Handled = true;
                    return;
                }
            }
            base.OnKeyDown(e);
        }

        // Long adb calls must never freeze the panel: run them off the UI thread and toast the one-line result.
        void RunBg(string busy, Func<string> work)
        {
            Toast(busy);
            Invalidate();
            var t = new Thread(() =>
            {
                string result;
                try { result = work(); }
                catch (Exception ex) { result = "失败：" + ex.Message; }
                try
                {
                    if (!IsDisposed) BeginInvoke(new Action(() =>
                    {
                        Toast(result);
                        Invalidate();
                        ScanAndroid();
                    }));
                }
                catch { }
            }) { IsBackground = true };
            t.Start();
        }

        void ApplyTheme()
        {
            bool light = Theme.Light;
            cText = light ? Color.FromArgb(26, 26, 30) : Color.FromArgb(245, 246, 250);
            cSub = light ? Color.FromArgb(108, 110, 118) : Color.FromArgb(168, 171, 180);
            cFaint = light ? Color.FromArgb(146, 148, 156) : Color.FromArgb(128, 131, 140);
            cCard = light ? Color.FromArgb(226, 255, 255, 255) : Color.FromArgb(30, 255, 255, 255);
            cCardLine = light ? Color.FromArgb(38, 0, 0, 0) : Color.FromArgb(26, 255, 255, 255);
            cChipHover = light ? Color.FromArgb(255, 255, 255) : Color.FromArgb(44, 255, 255, 255);
            cPage = light ? Color.FromArgb(236, 244, 246, 250) : Color.FromArgb(228, 26, 27, 32);
        }

        // The accent and the light/dark flag both live outside this window. Read them on open and every few ticks so a
        // theme switch lands without reopening the panel; never per paint, where it would hit the registry each frame.
        int themeTick;

        void SyncTheme()
        {
            try { SetUi.Apply(SetUi.ThemeSetting()); } catch { }
            try { Theme.Refresh(); } catch { }
        }

        void ShowPanel()
        {
            SyncTheme();
            ApplyTheme();
            Relayout(ContentY);
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + Math.Max(30, (area.Height - Height) / 2 - 30));
            CaptureBackdrop();
            Show();
            Activate();
            tick.Start();
            if (!Mirror.Running) StartEngine();
        }

        void StartEngine()
        {
            if (Mirror.Running) return;
            if (!Mirror.Available)
            {
                Toast(Zh.F("Mirror engine missing: {0}", Mirror.ExePath));
                return;
            }
            var t = new System.Threading.Thread(() => { try { Mirror.Start(); } catch (Exception ex) { Program.Log(ex); } });
            t.IsBackground = true;
            t.Start();
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { } // DWMWCP_ROUND
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            s = Math.Max(1f, e.DeviceDpiNew / 96f);
            Relayout(ContentY);
            CaptureBackdrop();
            Invalidate();
        }

        void CaptureBackdrop()
        {
            try
            {
                Rectangle b = Bounds;
                if (b.Width <= 0 || b.Height <= 0) return;
                Rectangle cap = Rectangle.Intersect(Rectangle.Inflate(b, 60, 60), SystemInformation.VirtualScreen);
                if (cap.Width <= 0 || cap.Height <= 0) return;
                using (var shot = new Bitmap(cap.Width, cap.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                {
                    using (Graphics g = Graphics.FromImage(shot)) g.CopyFromScreen(cap.Location, Point.Empty, cap.Size);
                    using (Bitmap blur = GlassPanel.BlurBitmap(shot, 26))
                    {
                        if (backdrop != null) backdrop.Dispose();
                        backdrop = new Bitmap(b.Width, b.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(backdrop))
                            g.DrawImage(blur, new Rectangle(0, 0, b.Width, b.Height), new Rectangle(b.Left - cap.Left, b.Top - cap.Top, b.Width, b.Height), GraphicsUnit.Pixel);
                    }
                }
            }
            catch { }
        }

        // =====================================================================
        // layout: one pass per tab, also rebuilds the hit map

        void Relayout(int top)
        {
            hits.Clear();
            int w, h;

            if (compact)
            {
                w = V(370); h = V(56);
                Size = new Size(w, h);
                Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
                Location = new Point(area.Right - w - V(14), area.Top + V(14));
                hits["compact:expand"] = new Rectangle(w - V(178), V(16), V(76), V(24));
                hits["compact:stop"] = new Rectangle(w - V(94), V(12), V(82), V(32));
                hits["compact:drag"] = new Rectangle(V(8), 0, w - V(190), V(56));
                return;
            }

            if (tab == "iphone")
            {
                w = V(DW);
                h = V(BodyH);
                Size = new Size(w, h);
                BuildIphoneHits(w);
                return;
            }
            if (tab == "android")
            {
                w = V(DW);
                h = V(BodyH);
                Size = new Size(w, h);
                BuildAndroidHits(w);
                return;
            }
            w = V(DW);
            h = V(BodyH);
            Size = new Size(w, h);
            BuildHarmonyHits(w);
        }

        void BuildIphoneHits(int w)
        {
            hits["close"] = new Rectangle(V(Pad), V(HeaderY + 4), V(22), V(22));
            hits["compact"] = new Rectangle(w - V(Pad) - V(86), V(HeaderY - 2), V(86), V(30));
            int tabW = (DW - 2 * Pad - 16) / 3;
            hits["tab:iphone"] = new Rectangle(V(Pad), V(TabsY), V(tabW), V(TabH));
            hits["tab:android"] = new Rectangle(V(Pad + tabW + 8), V(TabsY), V(tabW), V(TabH));
            hits["tab:harmony"] = new Rectangle(V(Pad + 2 * (tabW + 8)), V(TabsY), V(tabW), V(TabH));

            // Device-name hotspot follows the phone mock, exactly like the two phone tabs' caption rows.
            int pW = 172, pH = 214;
            int pX = Pad + (DW - 2 * Pad - pW) / 2, pY = MockY + (MockH - pH) / 2;
            hits["name"] = new Rectangle(V(pX + 6), V(pY + 126), V(pW - 12), V(18));
            int qw = (DW - 2 * Pad - 16) / 3;
            hits["quality:sharpest"] = new Rectangle(V(Pad), V(IphQualityY), V(qw), V(36));
            hits["quality:balanced"] = new Rectangle(V(Pad + qw + 8), V(IphQualityY), V(qw), V(36));
            hits["quality:performance"] = new Rectangle(V(Pad + 2 * (qw + 8)), V(IphQualityY), V(qw), V(36));
            hits["toggle"] = new Rectangle(V(Pad), V(IphCTAY), V(DW - 2 * Pad), V(46));
            int half = (DW - 2 * Pad - 10) / 2;
            hits["usb"] = new Rectangle(V(Pad), V(IphSecondaryY), V(half), V(36));
            hits["firewall"] = new Rectangle(V(Pad + half + 10), V(IphSecondaryY), V(DW - 2 * Pad - half - 10), V(36));
        }

        void BuildAndroidHits(int w)
        {
            BuildMobileHits(w, "a");
        }

        void BuildHarmonyHits(int w)
        {
            BuildMobileHits(w, "h");
        }

        // One hit map for both phone tabs; the prefix keeps the state of each tab apart.
        void BuildMobileHits(int w, string p)
        {
            hits["close"] = new Rectangle(V(Pad), V(HeaderY + 4), V(22), V(22));
            hits["compact"] = new Rectangle(w - V(Pad) - V(86), V(HeaderY - 2), V(86), V(30));
            int tabW = (DW - 2 * Pad - 16) / 3;
            hits["tab:iphone"] = new Rectangle(V(Pad), V(TabsY), V(tabW), V(TabH));
            hits["tab:android"] = new Rectangle(V(Pad + tabW + 8), V(TabsY), V(tabW), V(TabH));
            hits["tab:harmony"] = new Rectangle(V(Pad + 2 * (tabW + 8)), V(TabsY), V(tabW), V(TabH));

            int inner = DW - 2 * Pad;
            hits[p + ":ip"] = new Rectangle(V(Pad), V(IPY), V(inner - 126), V(RowH));
            hits[p + ":connect"] = new Rectangle(V(Pad + inner - 116), V(IPY), V(116), V(RowH));
            hits[p + ":pair"] = new Rectangle(V(Pad), V(PairY), V(160), V(RowH));
            hits[p + ":code"] = new Rectangle(V(Pad + 170), V(PairY), V(94), V(RowH));
            hits[p + ":pairgo"] = new Rectangle(V(Pad + 274), V(PairY), V(inner - 274), V(RowH));

            int qw = (inner - 16) / 3;
            hits[p + ":q:sharp"] = new Rectangle(V(Pad), V(QualityY), V(qw), V(36));
            hits[p + ":q:balanced"] = new Rectangle(V(Pad + qw + 8), V(QualityY), V(qw), V(36));
            hits[p + ":q:fast"] = new Rectangle(V(Pad + 2 * (qw + 8)), V(QualityY), V(qw), V(36));

            hits[p + ":awake"] = new Rectangle(V(Pad), V(Toggle1Y), V(inner), V(34));
            hits[p + ":ontop"] = new Rectangle(V(Pad), V(Toggle2Y), V(inner), V(34));
            hits[p + ":start"] = new Rectangle(V(Pad), V(CTAY), V(inner), V(46));
            int half = (inner - 10) / 2;
            hits[p + ":usbwifi"] = new Rectangle(V(Pad), V(SecondaryY), V(half), V(36));
            hits[p + ":rescan"] = new Rectangle(V(Pad + half + 10), V(SecondaryY), V(inner - half - 10), V(36));
        }

        // =====================================================================
        // paint

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            ApplyTheme();

            Rectangle all = new Rectangle(0, 0, Width, Height);
            using (GraphicsPath outer = SetUi.Round(new RectangleF(0, 0, Width - 1, Height - 1), V(compact ? 24 : Radius)))
            {
                g.SetClip(outer);
                g.Clear(Theme.Light ? Color.FromArgb(243, 245, 249) : Color.FromArgb(26, 27, 32));
                if (backdrop != null) g.DrawImage(backdrop, all);
                // The blurred desktop is only a hint of colour: a strong tint keeps the card readable on busy walls.
                using (var b = new SolidBrush(Theme.Light ? Color.FromArgb(205, 243, 245, 249) : Color.FromArgb(215, 26, 27, 32)))
                    g.FillRectangle(b, all);
                // A soft top light instead of a hard band: a visible seam across the card reads as a bug.
                Rectangle glowRect = new Rectangle(0, 0, Width, V(170));
                using (var b = new LinearGradientBrush(glowRect, Theme.Light ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    g.FillRectangle(b, glowRect);
            }
            g.ResetClip();

            if (compact) PaintCompact(g);
            else
            {
                PaintHeader(g);
                PaintTabs(g);
                if (tab == "iphone") PaintIphone(g);
                else if (tab == "android") PaintAndroid(g);
                else PaintHarmony(g);
                PaintToast(g);
            }

            using (GraphicsPath border = SetUi.Round(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), V(compact ? 24 : Radius)))
            using (var p = new Pen(Theme.Light ? Color.FromArgb(120, 255, 255, 255) : Color.FromArgb(36, 255, 255, 255), 1f))
                g.DrawPath(p, border);
        }

        void PaintHeader(Graphics g)
        {
            int dot = V(15);
            Rectangle dr = new Rectangle(V(Pad), V(HeaderY + 8), dot, dot);
            using (var b = new SolidBrush(hoverKey == "close" ? Color.FromArgb(255, 95, 86) : Color.FromArgb(255, 95, 87)))
                g.FillEllipse(b, dr);
            if (hoverKey == "close")
                Txt(g, "✕", Typography.Text(7.4f, Weight.Semibold), new Rectangle(dr.X, dr.Y - V(1), dr.Width, dr.Height), Color.FromArgb(120, 40, 0, 0),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            string title = tab == "android" ? "安卓手机 120Hz 触控镜像"
                         : tab == "harmony" ? "鸿蒙 HarmonyOS 屏幕镜像"
                         : Zh.T("iPhone Screen Mirroring");
            Txt(g, title, Typography.Text(15f, Weight.Semibold),
                new Rectangle(V(Pad + 30), V(HeaderY), Width - V(2 * (Pad + 30)), V(30)), cText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            Rectangle pill = hits.ContainsKey("compact") ? hits["compact"] : Rectangle.Empty;
            if (pill.IsEmpty) pill = new Rectangle(Width - V(Pad) - V(86), V(HeaderY - 2), V(86), V(30));
            bool hot = hoverKey == "compact";
            Fill(g, pill, V(15), hot ? cChipHover : Color.FromArgb(Theme.Light ? 120 : 40, 255, 255, 255));
            Stroke(g, pill, V(15));
            Txt(g, "▲ " + Zh.T("Slim bar"), Typography.Text(8.4f, Weight.Medium), pill, cSub,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        void PaintTabs(Graphics g)
        {
            string[][] tabs = new string[][] {
                new string[] { "iphone", "iPhone " + Zh.T("Mirror") },
                new string[] { "android", Zh.T("Android 120Hz") },
                new string[] { "harmony", Zh.T("HarmonyOS") } };
            for (int i = 0; i < tabs.Length; i++)
            {
                Rectangle r;
                if (!hits.TryGetValue("tab:" + tabs[i][0], out r)) continue;
                bool on = tab == tabs[i][0];
                bool hot = hoverKey == "tab:" + tabs[i][0];
                // One accent for all three tabs: the page you are on must not repaint the chrome.
                Color tabAccent = Accent;
                Color back = on ? tabAccent : (hot ? cChipHover : Color.FromArgb(Theme.Light ? 150 : 46, 255, 255, 255));
                Fill(g, r, V(13), back);
                if (!on) Stroke(g, r, V(13));
                Font f = Typography.Text(9.4f, on ? Weight.Semibold : Weight.Medium);
                Color ink = on ? OnAccent : cSub;
                // Icon + label are measured together and centred as one group, like the reference tabs.
                string label = tabs[i][1];
                Size ts = TextRenderer.MeasureText(g, label, f, new Size(r.Width, r.Height), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int iconW = V(14), gap = V(6);
                int gx = r.X + (r.Width - iconW - gap - ts.Width) / 2;
                TabIcon(g, tabs[i][0], gx, r.Y + (r.Height - V(14)) / 2, ink);
                Txt(g, label, f, new Rectangle(gx + iconW + gap, r.Y, ts.Width + V(2), r.Height), ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        // Small marks used inside the tab pills: a hand for the phone mirror, a handset for Android,
        // two overlapping rings for Harmony.
        void TabIcon(Graphics g, string kind, int x, int y, Color ink)
        {
            using (var pen = new Pen(ink, 1.25f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (kind == "android")
                {
                    Rectangle body = new Rectangle(x + V(3), y + V(2), V(8), V(10));
                    using (var p = SetUi.Round(body, V(2))) g.DrawPath(pen, p);
                    g.DrawLine(pen, x + V(4), y + V(1), x + V(4), y);
                    g.DrawLine(pen, x + V(10), y + V(1), x + V(10), y);
                }
                else if (kind == "harmony")
                {
                    g.DrawEllipse(pen, x + V(1), y + V(3), V(9), V(9));
                    g.DrawArc(pen, x + V(6), y + V(3), V(7), V(9), -90, 200);
                }
                else
                {
                    using (var p = SetUi.Round(new Rectangle(x + V(3), y, V(8), V(14)), V(2))) g.DrawPath(pen, p);
                    g.DrawLine(pen, x + V(6), y + V(11), x + V(8), y + V(11));
                }
            }
        }

        void PaintIphone(Graphics g)
        {
            bool running = Mirror.Running, listening = Mirror.Listening, connected = Mirror.Connected;
            string state = connected ? Zh.T("Mirroring now") : (listening ? Zh.T("AirPlay + USB listening") : (running ? Zh.T("Starting…") : Zh.T("Service stopped")));
            Color dotColor = connected || listening ? Green : (running ? Amber : Palette.TextTertiary);

            // Same card, same phone mock, same notch and same accent as the two phone tabs. Switching tabs must not
            // resize anything: only the rows this tab owns differ.
            Rectangle card = new Rectangle(V(Pad), V(MockY), V(DW - 2 * Pad), V(MockH));
            using (GraphicsPath p = SetUi.Round(card, V(20)))
            using (var b = new LinearGradientBrush(card, Color.FromArgb(22, 25, 34), Color.FromArgb(10, 12, 18), 90f))
                g.FillPath(b, p);
            Stroke(g, card, V(20));

            // phone silhouette (the device that will appear here)
            int pw = V(172), ph = V(214);
            int cx = card.X + card.Width / 2;
            Rectangle phone = new Rectangle(cx - pw / 2, card.Y + (card.Height - ph) / 2, pw, ph);
            using (GraphicsPath p = SetUi.Round(phone, V(22)))
            using (var b = new LinearGradientBrush(phone, Color.FromArgb(46, 50, 64), Color.FromArgb(14, 16, 24), 90f))
                g.FillPath(b, p);
            using (GraphicsPath p = SetUi.Round(phone, V(22)))
            using (var pen = new Pen(Color.FromArgb(connected || listening ? 150 : 90, Accent), 1.3f))
                g.DrawPath(pen, p);

            // camera pill
            Rectangle notch = new Rectangle(cx - V(22), phone.Y + V(12), V(44), V(5));
            using (GraphicsPath p = SetUi.Round(notch, V(3))) using (var b = new SolidBrush(Color.FromArgb(84, 90, 104))) g.FillPath(b, p);

            // status dot with glow, centred in the same ring the phone tabs draw
            using (var ring = new Pen(Color.FromArgb(40, 46, 60), V(10)))
                g.DrawEllipse(ring, cx - V(26), phone.Y + V(34), V(52), V(52));
            int cy = phone.Y + V(60);
            using (var b = new SolidBrush(Color.FromArgb(50, dotColor))) g.FillEllipse(b, cx - V(11), cy - V(11), V(22), V(22));
            using (var b = new SolidBrush(dotColor)) g.FillEllipse(b, cx - V(4), cy - V(4), V(8), V(8));

            Txt(g, state, Typography.Text(9.8f, Weight.Semibold), new Rectangle(phone.X + V(6), phone.Y + V(98), phone.Width - V(12), V(22)), Color.FromArgb(246, 248, 252),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            Txt(g, Zh.T("Device name") + "：" + Mirror.DeviceName, Typography.Text(7.4f), new Rectangle(phone.X - V(24), phone.Y + V(126), phone.Width + V(48), V(18)), Color.FromArgb(150, 156, 170),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            if (hoverKey == "name")
                using (var pen = new Pen(Color.FromArgb(90, Accent), 1f))
                    g.DrawLine(pen, phone.X + V(10), phone.Y + V(145), phone.Right - V(10), phone.Y + V(145));

            // broadcast line
            string line;
            if (connected) line = Zh.T("Mirroring to this PC") + " · " + Mirror.DeviceName;
            else if (listening) line = Zh.F("Broadcasting \"{0}\" ({1})", Mirror.DeviceName, "IP: " + Mirror.Ip());
            else if (running) line = Zh.T("Starting the receiver…");
            else line = Zh.T("Receiver is off");
            Txt(g, line, Typography.Text(8.4f, Weight.Medium), new Rectangle(V(Pad), V(StatusY), V(DW - 2 * Pad), V(18)), cSub,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            // The phone tabs put their two IP fields on these exact rows; here they carry the two facts an AirPlay
            // client needs, so the quality row below starts at the same Y on all three tabs.
            InfoRow(g, V(IPY), "AirPlay 设备名", Mirror.DeviceName);
            InfoRow(g, V(PairY), "本机地址", Mirror.Ip() + "  ·  与手机同一 Wi-Fi");

            // quality
            PaintQuality(g, "quality:", Mirror.Quality,
                new string[] { "sharpest", "balanced", "performance" },
                new string[] { Zh.T("Sharpest"), Zh.T("Balanced quality"), Zh.T("Lowest latency") });

            // Same row slots the phone tabs use for their two switches; here they report the receiver state, so the
            // big button below stays on the same Y across all three tabs.
            InfoBar(g, V(Toggle1Y), "接收服务",
                connected ? "镜像中" : (listening ? "AirPlay 广播中" : (running ? "启动中…" : "已停止")),
                connected || listening ? Green : (running ? Amber : Palette.TextTertiary));
            InfoBar(g, V(Toggle2Y), "上屏方式", connected ? "USB / AirPlay 已连接" : "无线 AirPlay · 或 USB 有线");

            // start / stop
            Rectangle toggle = hits.ContainsKey("toggle") ? hits["toggle"] : new Rectangle(V(Pad), V(IphCTAY), V(DW - 2 * Pad), V(46));
            bool hotT = hoverKey == "toggle";
            Color tb = running ? (hotT ? Color.FromArgb(240, 82, 72) : Color.FromArgb(230, 59, 48)) : (hotT ? Lighten(Accent, 0.18f) : Accent);
            Fill(g, toggle, V(13), tb);
            string tt = running ? "■   " + Zh.T("Stop iPhone mirroring service") : "▶   " + Zh.T("Start iPhone mirroring service");
            Txt(g, tt, Typography.Text(9.6f, Weight.Semibold), toggle, running ? Color.White : OnAccent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // aux buttons
            PaintAux(g, "usb", Zh.T("Set up USB mirroring driver"));
            PaintAux(g, "firewall", Zh.T("Allow through the firewall"));

            // Same closing notes block as the two phone tabs, so the three pages share one skeleton top to bottom.
            Steps(g, new string[]
            {
                "① iPhone 控制中心 →「屏幕镜像 / AirPlay」→ 选择「" + Mirror.DeviceName + "」，手机与电脑需连同一 Wi-Fi",
                "② 首次连接手机会弹「信任 / 允许」，点允许即上屏；画面中断请在手机端点「停止镜像」后重连",
                "③ 有线方式：USB 连接后在 iPhone 点「信任此电脑」，走 USB 镜像通道可获得更低延迟"
            }, IphNotesY);
        }

        void PaintQuality(Graphics g, string prefix, string current, string[] keys, string[] labels)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                Rectangle r;
                if (!hits.TryGetValue(prefix + keys[i], out r)) continue;
                bool on = current == keys[i];
                bool hot = hoverKey == prefix + keys[i];
                Color sel = Accent;
                Fill(g, r, V(12), on ? sel : (hot ? cChipHover : Color.FromArgb(Theme.Light ? 140 : 42, 255, 255, 255)));
                if (!on) Stroke(g, r, V(12));
                Txt(g, labels[i], Typography.Text(9.2f, on ? Weight.Semibold : Weight.Regular), r, on ? OnAccent : cSub,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        // Steps are laid out by measured height: a wrapped line must push the next step down, or the
        // three lines collide when the copy is long.
        void Steps(Graphics g, string[] steps, int top)
        {
            Font f = Typography.Text(8.2f);
            int y = V(top), w = V(DW - 2 * Pad);
            TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak;
            for (int i = 0; i < steps.Length; i++)
            {
                Size need = TextRenderer.MeasureText(g, steps[i], f, new Size(w, V(300)), flags);
                Rectangle r = new Rectangle(V(Pad), y, w, need.Height + V(2));
                Txt(g, steps[i], f, r, cSub, flags);
                y += need.Height + V(8);
            }
        }


        // Read-only twin of Field: same box, same metrics, used by the iPhone tab where the phone tabs show inputs.
        void InfoRow(Graphics g, int y, string label, string value)
        {
            Rectangle r = new Rectangle(V(Pad), y, V(DW - 2 * Pad), V(RowH));
            Fill(g, r, V(11), Color.FromArgb(Theme.Light ? 150 : 34, 255, 255, 255));
            Stroke(g, r, V(11));
            Txt(g, label, Typography.Text(8.4f), new Rectangle(r.X + V(12), r.Y, V(92), r.Height), cFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Txt(g, value, Typography.Text(8.4f, Weight.Medium), new Rectangle(r.X + V(110), r.Y, r.Width - V(122), r.Height), cText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        // Read-only twin of ToggleRow: same box height and radius, no switch, used by the iPhone tab.
        void InfoBar(Graphics g, int y, string label, string value, Color dot)
        {
            Rectangle r = new Rectangle(V(Pad), y, V(DW - 2 * Pad), V(34));
            Fill(g, r, V(10), Color.FromArgb(Theme.Light ? 120 : 30, 255, 255, 255));
            Txt(g, label, Typography.Text(8.2f), new Rectangle(r.X + V(12), r.Y, V(92), r.Height), cSub,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            int cyy = r.Y + r.Height / 2, rr = V(3);
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, r.X + V(110), cyy - rr, rr * 2, rr * 2);
            Txt(g, value, Typography.Text(8.2f, Weight.Medium), new Rectangle(r.X + V(120), r.Y, r.Width - V(132), r.Height), cText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        void InfoBar(Graphics g, int y, string label, string value)
        {
            InfoBar(g, y, label, value, Color.FromArgb(0, 0, 0, 0));
        }

        void PaintAux(Graphics g, string key, string label)
        {
            Rectangle r;
            if (!hits.TryGetValue(key, out r)) return;
            bool hot = hoverKey == key;
            Fill(g, r, V(11), hot ? cChipHover : Color.FromArgb(Theme.Light ? 120 : 34, 255, 255, 255));
            Stroke(g, r, V(11));
            Txt(g, label, Typography.Text(8.3f, Weight.Medium), r, cSub,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        void PaintAndroid(Graphics g)
        {
            PaintMobileTab(g, false);
        }

        void PaintHarmony(Graphics g)
        {
            PaintMobileTab(g, true);
        }

        // The Android and HarmonyOS pages share one layout (the reference draws them with the same skeleton and
        // only swaps the accent + copy): phone mock, status line, wireless fields, quality, two switches,
        // a big start button, two secondary buttons and the three-line notes.
        void PaintMobileTab(Graphics g, bool hm)
        {
            string p = hm ? "h" : "a";
            string[] field = hm ? hField : aField;
            Color accent = Accent;
            bool awake = hm ? harmonyStayAwake : androidStayAwake;
            bool ontop = hm ? harmonyOnTop : androidOnTop;
            int inner = DW - 2 * Pad;

            // ---- phone mock ----
            Rectangle card = new Rectangle(V(Pad), V(MockY), V(inner), V(MockH));
            using (GraphicsPath cp = SetUi.Round(card, V(20)))
            using (var b = new LinearGradientBrush(card, Color.FromArgb(22, 25, 34), Color.FromArgb(10, 12, 18), 90f))
                g.FillPath(b, cp);
            Stroke(g, card, V(20));

            bool have = devices.Count > 0;
            // Phone mock as in the reference: centred, tall enough that the three caption lines sit inside the
            // body instead of being ellipsized.
            int pw = V(172), phh = V(214);
            Rectangle phone = new Rectangle(card.X + (card.Width - pw) / 2, card.Y + (card.Height - phh) / 2, pw, phh);
            using (GraphicsPath pp = SetUi.Round(phone, V(22)))
            using (var b = new LinearGradientBrush(phone, Color.FromArgb(46, 50, 64), Color.FromArgb(14, 16, 24), 90f))
                g.FillPath(b, pp);
            using (GraphicsPath pp = SetUi.Round(phone, V(22)))
            using (var pen = new Pen(Color.FromArgb(have ? 150 : 90, accent), 1.3f))
                g.DrawPath(pen, pp);
            Rectangle notch = new Rectangle(phone.X + phone.Width / 2 - V(22), phone.Y + V(12), V(44), V(5));
            using (GraphicsPath np = SetUi.Round(notch, V(3)))
            using (var b = new SolidBrush(Color.FromArgb(84, 90, 104))) g.FillPath(b, np);
            using (var ring = new Pen(Color.FromArgb(40, 46, 60), V(10)))
                g.DrawEllipse(ring, phone.X + phone.Width / 2 - V(26), phone.Y + V(34), V(52), V(52));

            string l1, l2, l3;
            if (hm)
            {
                l1 = have ? devices[0].Model : "等待连接鸿蒙手机";
                l2 = "";
                l3 = "";
            }
            else
            {
                l1 = have ? devices[0].Model : "等待连接安卓手机";
                l2 = "";
                l3 = "";
            }
            int py = phone.Y;
            Txt(g, l1, Typography.Text(9.8f, Weight.Semibold), new Rectangle(phone.X + V(6), py + V(98), phone.Width - V(12), V(22)), Color.FromArgb(246, 248, 252),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            Txt(g, l2, Typography.Text(7.4f), new Rectangle(phone.X - V(24), py + V(126), phone.Width + V(48), V(18)), Color.FromArgb(150, 156, 170),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Txt(g, l3, Typography.Text(7.4f), new Rectangle(phone.X - V(24), py + V(148), phone.Width + V(48), V(18)), Color.FromArgb(126, 132, 146),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // ---- status line ----
            string status;
            if (hm)
                status = have ? ("已检测到 " + devices[0].Model + " · 可直接启动") : "未检测到 USB 鸿蒙设备 · 纯血鸿蒙 5 可直接点下方「无线投屏接收」";
            else
                status = have ? ("已检测到 " + devices[0].Model + " · 可直接启动")
                       : (androidStarted ? "投屏已启动 · 可直接操作手机"
                       : (androidScanning ? "正在扫描安卓设备…"
                       : "未检测到安卓手机 · 请插入 USB 数据线（开启 USB 调试）或输入无线 IP"));
            Txt(g, status, Typography.Text(8.4f, Weight.Medium), new Rectangle(V(Pad), V(StatusY), V(inner), V(18)), cSub,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            // ---- wireless fields ----
            Field(g, hits[p + ":ip"], p + ":ip", field[0], "无线调试 IP:端口（如 192.168.1.5:38421）");
            SmallButton(g, p + ":connect", "连接无线");
            Field(g, hits[p + ":pair"], p + ":pair", field[1], "配对 IP:端口（首次配对）");
            Field(g, hits[p + ":code"], p + ":code", field[2], "6 位配对码");
            SmallButton(g, p + ":pairgo", "无线配对");

            // ---- quality ----
            PaintQuality(g, p + ":q:", androidQuality,
                new string[] { "sharp", "balanced", "fast" },
                new string[] { "120Hz 超清", "60Hz 均衡", "极速低延迟" });

            // ---- switches ----
            ToggleRow(g, p + ":awake", "投屏时保持手机屏幕点亮", awake, accent);
            ToggleRow(g, p + ":ontop", "投屏画面普通层级显示（不强制置顶）", ontop, accent);

            // ---- start ----
            Rectangle cta = hits[p + ":start"];
            bool running = AndroidMirror.Running || androidStarted;
            bool ch = hoverKey == p + ":start";
            Fill(g, cta, V(13), running ? (ch ? Color.FromArgb(240, 82, 72) : Color.FromArgb(230, 59, 48)) : (ch ? Lighten(accent, 0.18f) : accent));
            Txt(g, running ? "■  停止投屏" : (hm ? "▶  立即启动鸿蒙 120Hz / 无线投屏" : "▶  立即启动安卓 120Hz 触控镜像"),
                Typography.Text(9.6f, Weight.Semibold), cta, running ? Color.White : OnAccent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // ---- secondary ----
            SmallButton(g, p + ":usbwifi", hm ? "⇄ 纯血鸿蒙 5 无线投屏接收" : "⇄ USB 一键转无线投屏");
            SmallButton(g, p + ":rescan", hm ? "↻ 扫描鸿蒙设备（ADB/HDC）" : "↻ 重新扫描安卓设备");

            // ---- notes ----
            string[] notes = hm ? new string[]
            {
                "① 鸿蒙 2/3/4：设置 → 关于手机连点版本号开发者选项 → 打开「USB 调试」与「仅充电模式下允许 ADB 调试」",
                "② 插线允许授权后即可 120Hz 键鼠直控，也可输入无线 IP:端口享受同 Wi-Fi 无线投屏",
                "③ 纯血鸿蒙 5 / HarmonyOS NEXT：点左侧「无线投屏接收」，手机下拉控制中心选「无线投屏」即刻上屏！"
            } : new string[]
            {
                "① Android 11+ 免线无线调试：打开手机「开发者选项 → 无线调试」→ 点「使用配对码配对设备」，将配对 IP:端口与 6 位码填入上方「无线配对」",
                "② 配对成功后，填入无线调试主页面的「IP 地址和端口」点「连接无线」即可 120Hz 触控直投",
                "③ 有线方式：开启「USB 调试」插线允许授权即可直投，并可点「USB 一键转无线投屏」拔线使用"
            };
            Steps(g, notes, NotesY);
        }

        static Color Lighten(Color c, float k)
        {
            return Color.FromArgb(c.A, Math.Min(255, (int)(c.R + (255 - c.R) * k)), Math.Min(255, (int)(c.G + (255 - c.G) * k)), Math.Min(255, (int)(c.B + (255 - c.B) * k)));
        }

        // Rounded input box. The caret is measured, not guessed, so it sits right after the text.
        void Field(Graphics g, Rectangle r, string key, string text, string hint)
        {
            Fill(g, r, V(11), Color.FromArgb(Theme.Light ? 150 : 34, 255, 255, 255));
            Stroke(g, r, V(11));
            bool focused = focusField == key;
            string shown = string.IsNullOrEmpty(text) ? hint : text;
            Color ink = string.IsNullOrEmpty(text) ? cFaint : cText;
            Font f = Typography.Text(8.4f);
            Rectangle tr = new Rectangle(r.X + V(12), r.Y, r.Width - V(18), r.Height);
            Txt(g, shown, f, tr, ink, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            if (focused)
            {
                Size sz = TextRenderer.MeasureText(g, text, f, new Size(tr.Width, tr.Height), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int cx = tr.X + Math.Min(sz.Width + V(1), tr.Width - V(2));
                int h = V(16);
                using (var pen = new Pen(Accent, 1.4f)) g.DrawLine(pen, cx, r.Y + (r.Height - h) / 2, cx, r.Y + (r.Height + h) / 2);
            }
        }

        void SmallButton(Graphics g, string key, string label)
        {
            Rectangle r;
            if (!hits.TryGetValue(key, out r)) return;
            bool hot = hoverKey == key;
            Fill(g, r, V(11), hot ? cChipHover : Color.FromArgb(Theme.Light ? 130 : 40, 255, 255, 255));
            Stroke(g, r, V(11));
            Txt(g, label, Typography.Text(8.3f, Weight.Medium), r, cSub,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        void ToggleRow(Graphics g, string key, string label, bool on, Color accent)
        {
            Rectangle r;
            if (!hits.TryGetValue(key, out r)) return;
            Fill(g, r, V(10), Color.FromArgb(Theme.Light ? 120 : 30, 255, 255, 255));
            Txt(g, label, Typography.Text(8.2f), new Rectangle(r.X + V(12), r.Y, r.Width - V(72), r.Height), cSub,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            int sw = V(36), sh = V(20);
            Rectangle track = new Rectangle(r.Right - sw - V(12), r.Y + (r.Height - sh) / 2, sw, sh);
            Fill(g, track, sh / 2, on ? accent : Color.FromArgb(96, 120, 124, 136));
            int knob = sh - V(4);
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, on ? track.Right - knob - V(2) : track.X + V(2), track.Y + V(2), knob, knob);
        }

        void PaintCompact(Graphics g)
        {
            bool connected = Mirror.Connected;
            Color dot = connected ? Green : (Mirror.Running ? Amber : Palette.TextTertiary);
            int cy = Height / 2, cx = V(26), rr = V(7);
            using (var b = new SolidBrush(Color.FromArgb(40, dot))) g.FillEllipse(b, cx - rr * 2, cy - rr * 2, rr * 4, rr * 4);
            using (var b = new SolidBrush(dot)) g.FillEllipse(b, cx - rr, cy - rr, rr * 2, rr * 2);

            string title = connected ? Zh.T("iPhone is mirroring") : Zh.T("Mirror receiver");
            Txt(g, title, Typography.Text(9.6f, Weight.Semibold), new Rectangle(V(42), V(9), V(140), V(20)), cText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Txt(g, Mirror.DeviceName + (Mirror.Listening ? " · " + Zh.T("listening") : ""), Typography.Text(7.8f),
                new Rectangle(V(42), V(28), V(140), V(16)), cFaint,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            Rectangle expand = hits["compact:expand"];
            Fill(g, expand, V(8), hoverKey == "compact:expand" ? cChipHover : Color.FromArgb(Theme.Light ? 130 : 40, 255, 255, 255));
            Stroke(g, expand, V(8));
            Txt(g, Zh.T("Expand"), Typography.Text(8.4f, Weight.Medium), expand, cSub,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            Rectangle stop = hits["compact:stop"];
            Fill(g, stop, V(10), hoverKey == "compact:stop" ? Color.FromArgb(255, 82, 72) : Red);
            Txt(g, "■ " + Zh.T("Stop"), Typography.Text(8.6f, Weight.Semibold), stop, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        void PaintToast(Graphics g)
        {
            if (toast.Length == 0) return;
            int w = Math.Min(Width - V(2 * Pad), V(390));
            Rectangle r = new Rectangle((Width - w) / 2, Height - V(54), w, V(34));
            Fill(g, r, V(12), Color.FromArgb(230, 32, 34, 42));
            Txt(g, toast, Typography.Text(8.3f), r, Color.FromArgb(240, 244, 248),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        // ---- small paint helpers ----

        void Fill(Graphics g, Rectangle r, int radius, Color c)
        {
            using (GraphicsPath p = SetUi.Round(new RectangleF(r.X, r.Y, r.Width, r.Height), radius))
            using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        void Stroke(Graphics g, Rectangle r, int radius)
        {
            using (GraphicsPath p = SetUi.Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), radius))
            using (var pen = new Pen(cCardLine, 1f)) g.DrawPath(pen, p);
        }

        void Txt(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(s)) return;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            TextRenderer.DrawText(g, s, f, r, c, Color.Transparent, flags | TextFormatFlags.NoPrefix);
        }

        // =====================================================================
        // state

        void Poll()
        {
            if (++themeTick >= 8) { themeTick = 0; SyncTheme(); }
            if (androidStarted && !AndroidMirror.Running) androidStarted = false;
            int hash = (Mirror.Running ? 1 : 0) | (Mirror.Listening ? 2 : 0) | (Mirror.Connected ? 4 : 0) |
                       (AndroidMirror.Running ? 8 : 0) | (androidScanning ? 16 : 0) | (devices.Count << 5);
            // Theme changes are not an engine event, so fold the live palette into the same hash that drives repaints.
            hash = hash ^ ((Theme.Light ? 131 : 0) ^ Accent.ToArgb()) * 31;
            if (!compact && Mirror.Connected && !autoCollapsed)
            {
                autoCollapsed = true;
                Collapse();
            }
            else if (compact && autoCollapsed && !Mirror.Connected)
            {
                autoCollapsed = false;
                Expand();
            }
            if (hash != lastHash || toastTimer.Enabled) { lastHash = hash; Invalidate(); }
        }

        void RefreshState(bool force)
        {
            if (force) lastHash = -1;
            Invalidate();
        }

        void Toast(string message)
        {
            toast = message;
            toastTimer.Stop();
            toastTimer.Start();
            Invalidate();
        }

        void Collapse()
        {
            if (compact) return;
            compact = true;
            TopMost = true;
            Relayout(ContentY);
            Invalidate();
        }

        void Expand()
        {
            if (!compact) return;
            compact = false;
            TopMost = true;
            Relayout(ContentY);
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + Math.Max(30, (area.Height - Height) / 2 - 30));
            CaptureBackdrop();
            Invalidate();
        }

        // =====================================================================
        // input

        protected override void OnMouseMove(MouseEventArgs e)
        {
            string key = HitKey(e.Location);
            if (key != hoverKey) { hoverKey = key; Cursor = key.Length > 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hoverKey.Length > 0) { hoverKey = ""; Cursor = Cursors.Default; Invalidate(); }
            base.OnMouseLeave(e);
        }

        string HitKey(Point p)
        {
            foreach (KeyValuePair<string, Rectangle> kv in hits) if (kv.Value.Contains(p)) return kv.Key;
            return "";
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                string key = HitKey(e.Location);
                if (key == "compact:drag" || (key.Length == 0 && e.Y < V(52)))
                {
                    ReleaseCapture();
                    SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN, HTCAPTION
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                string key = HitKey(e.Location);
                if (!key.EndsWith(":ip") && !key.EndsWith(":pair") && !key.EndsWith(":code")) focusField = "";
                RunKey(key);
            }
            base.OnMouseUp(e);
        }

        void RunKey(string key)
        {
            if (key.Length == 0) return;
            if (key == "close") { Close(); return; }
            if (key == "compact") { autoCollapsed = false; Collapse(); return; }
            if (key == "compact:expand") { autoCollapsed = false; Expand(); return; }
            if (key == "compact:stop")
            {
                Mirror.Stop();
                autoCollapsed = false;
                Expand();
                Toast(Zh.T("Mirroring service stopped"));
                return;
            }
            if (key.StartsWith("tab:"))
            {
                string next = key.Substring(4);
                if (next == tab) return;
                tab = next;
                focusField = "";
                Relayout(ContentY);
                Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
                Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + Math.Max(30, (area.Height - Height) / 2 - 30));
                if (tab == "android" || tab == "harmony") ScanAndroid();
                Invalidate();
                return;
            }
            if (key == "name") { RenameDevice(); return; }
            if (key == "toggle")
            {
                if (Mirror.Running)
                {
                    Mirror.Stop();
                    Toast(Zh.T("Mirroring service stopped"));
                    Invalidate();
                }
                else StartEngine();
                return;
            }
            if (key == "firewall")
            {
                if (Mirror.AllowFirewall()) Toast(Zh.T("Firewall rules requested — allow the UAC prompt"));
                else Toast(Zh.T("Could not request firewall rules") + ": " + Mirror.LastError);
                return;
            }
            if (key == "usb")
            {
                if (Mirror.InstallUsbDriver()) Toast(Zh.T("USB driver setup started — allow the UAC prompt"));
                else Toast(Zh.T("Could not start the USB driver setup") + ": " + Mirror.LastError);
                return;
            }
            if (key.StartsWith("quality:"))
            {
                string q = key.Substring(8);
                Mirror.SetQuality(q);
                Toast(Zh.F("Quality: {0}", Mirror.QualityName(q)));
                Invalidate();
                return;
            }
            if (key.StartsWith("android:q:"))
            {
                androidQuality = key.Substring(10);
                Invalidate();
                return;
            }
            if (key.StartsWith("a:q:") || key.StartsWith("h:q:"))
            {
                androidQuality = key.Substring(4);
                Invalidate();
                return;
            }
            if (key.EndsWith(":ip") || key.EndsWith(":pair") || key.EndsWith(":code"))
            {
                focusField = focusField == key ? "" : key;
                Invalidate();
                return;
            }
            if (key == "a:awake") { androidStayAwake = !androidStayAwake; Invalidate(); return; }
            if (key == "a:ontop") { androidOnTop = !androidOnTop; Invalidate(); return; }
            if (key == "h:awake") { harmonyStayAwake = !harmonyStayAwake; Invalidate(); return; }
            if (key == "h:ontop") { harmonyOnTop = !harmonyOnTop; Invalidate(); return; }
            if (key.EndsWith(":rescan")) { ScanAndroid(); return; }
            if (key == "a:connect" || key == "h:connect")
            {
                string address = (key[0] == 'h' ? hField : aField)[0];
                if (address.Length == 0) { Toast("请先填写无线调试 IP:端口"); return; }
                RunBg("正在连接 " + address + " …", () =>
                {
                    string m;
                    return AndroidMirror.WirelessConnect(address, out m) ? "已连接：" + m.Trim() : "连接失败：" + m.Trim();
                });
                return;
            }
            if (key == "a:pairgo" || key == "h:pairgo")
            {
                string[] f = key[0] == 'h' ? hField : aField;
                if (f[1].Length == 0 || f[2].Length == 0) { Toast("请先填写配对 IP:端口 和 6 位配对码"); return; }
                string addr = f[1], code = f[2];
                RunBg("正在与 " + addr + " 配对 …", () =>
                {
                    string m;
                    return AndroidMirror.WirelessPair(addr, code, out m) ? "配对成功：" + m.Trim() : "配对失败：" + m.Trim();
                });
                return;
            }
            if (key == "a:usbwifi")
            {
                RunBg("正在把 USB 设备切换为无线调试 …", () =>
                {
                    string m;
                    return AndroidMirror.UsbToWireless(out m) ? "已切换无线：" + m.Trim() : "切换失败：" + m.Trim();
                });
                return;
            }
            if (key == "h:usbwifi")
            {
                try { WinUtil.Combo(WinUtil.VK_LWIN, (byte)'K'); Toast("已打开 Windows 无线显示（Win+K）"); } catch { }
                return;
            }
            if (key == "a:start" || key == "h:start")
            {
                bool hm = key[0] == 'h';
                if (AndroidMirror.Running || androidStarted) { AndroidMirror.Stop(); androidStarted = false; Toast("投屏已停止"); Invalidate(); return; }
                bool awake = hm ? harmonyStayAwake : androidStayAwake;
                bool ontop = hm ? harmonyOnTop : androidOnTop;
                if (devices.Count == 0)
                {
                    // The tab scan is asynchronous; a fast click used to fail before adb had answered.
                    // Re-check adb synchronously instead of trusting the empty cached list.
                    Toast(hm ? "正在检测鸿蒙设备…" : "正在检测安卓设备…");
                    string scanError;
                    devices = AndroidMirror.Devices(out scanError) ?? new List<AndroidDevice>();
                    androidError = scanError ?? "";
                    androidScanning = false;
                    Invalidate();

                    // If a wireless address was typed (or saved in config) but not connected yet,
                    // try it before giving up.
                    string wireless = (hm ? hField : aField)[0].Trim();
                    if (wireless.Length == 0) wireless = (SetCfg.Get("androidWirelessAddr") ?? "").Trim();
                    if (devices.Count == 0 && wireless.Length > 0)
                    {
                        string connectMessage;
                        if (AndroidMirror.WirelessConnect(wireless, out connectMessage))
                            SetCfg.Set("androidWirelessAddr", wireless, false);
                        devices = AndroidMirror.Devices(out scanError) ?? new List<AndroidDevice>();
                        androidError = scanError ?? "";
                        Invalidate();
                    }
                }
                if (devices.Count == 0)
                {
                    // adb's list can be empty while scrcpy can still auto-select a single device
                    // (wireless debugging often exposes a transient/unnamed transport).
                    string autoError;
                    if (AndroidMirror.StartAuto(androidQuality, awake, ontop, out autoError))
                    {
                        androidStarted = true;
                        Toast("投屏已启动");
                        Invalidate();
                        return;
                    }
                    string extra = string.IsNullOrEmpty(androidError) ? "" : "：" + androidError;
                    Toast((hm ? "未检测到鸿蒙设备：请插 USB 或先无线连接" : "未检测到安卓手机：请插 USB 或先无线连接") + extra);
                    return;
                }
                string error;
                if (AndroidMirror.Start(devices[0], androidQuality, awake, ontop, out error)) { androidStarted = true; Toast("投屏已启动"); }
                else Toast("启动失败：" + error);
                Invalidate();
                return;
            }
        }

        void ScanAndroid()
        {
            if (androidScanning) return;
            androidScanning = true;
            androidError = "";
            Invalidate();
            var t = new System.Threading.Thread(() =>
            {
                string error;
                List<AndroidDevice> found = AndroidMirror.Devices(out error);
                try
                {
                    if (!IsDisposed) BeginInvoke(new Action(() =>
                    {
                        devices = found ?? new List<AndroidDevice>();
                        androidError = error ?? "";
                        androidScanning = false;
                        Invalidate();
                    }));
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void RenameDevice()
        {
            using (var dlg = new MirrorNameDialog(Mirror.DeviceName))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string name = dlg.Value;
                if (name.Length == 0 || name == Mirror.DeviceName) return;
                Mirror.SetDeviceName(name);
                Toast(Zh.F("Device name: {0}", name));
                Invalidate();
            }
        }
    }

    // Minimal text prompt in the panel's own style (the system InputBox looked out of place next to the glass card).
    sealed class MirrorNameDialog : Form
    {
        public string Value = "";
        readonly TextBox box = new TextBox();
        Rectangle okRect, cancelRect;
        bool hotOk, hotCancel;
        float s = 1f;
        int V(int px) { return (int)Math.Round(px * s); }

        public MirrorNameDialog(string current)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(32, 33, 40);
            s = Math.Max(1f, Dpi.Of(Screen.PrimaryScreen));
            ClientSize = new Size(V(400), V(160));

            box.BorderStyle = BorderStyle.FixedSingle;
            box.Font = Typography.Body();
            box.BackColor = Color.FromArgb(46, 48, 57);
            box.ForeColor = Color.FromArgb(240, 242, 248);
            box.Text = current;
            box.SetBounds(V(22), V(58), V(356), V(30));
            box.KeyDown += (a, e) =>
            {
                if (e.KeyCode == Keys.Enter) { Value = box.Text.Trim(); DialogResult = DialogResult.OK; Close(); }
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
            Controls.Add(box);
            okRect = new Rectangle(V(400) - V(22) - V(84), V(104), V(84), V(34));
            cancelRect = new Rectangle(okRect.X - V(94), V(104), V(84), V(34));
            MouseMove += (a, e) => { bool o = okRect.Contains(e.Location), c = cancelRect.Contains(e.Location); if (o != hotOk || c != hotCancel) { hotOk = o; hotCancel = c; Invalidate(); } };
            MouseUp += (a, e) =>
            {
                if (okRect.Contains(e.Location)) { Value = box.Text.Trim(); DialogResult = DialogResult.OK; Close(); }
                else if (cancelRect.Contains(e.Location)) { DialogResult = DialogResult.Cancel; Close(); }
            };
            KeyDown += (a, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };
            Shown += (a, e) => { box.Focus(); box.SelectAll(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = SetUi.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), V(18)))
            using (var b = new SolidBrush(Color.FromArgb(32, 33, 40))) g.FillPath(b, p);
            using (GraphicsPath p = SetUi.Round(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), V(18)))
            using (var pen = new Pen(Color.FromArgb(50, 255, 255, 255), 1f)) g.DrawPath(pen, p);

            TextRenderer.DrawText(g, Zh.T("Receiver name"), Typography.Text(11f, Weight.Semibold),
                new Rectangle(V(22), V(20), V(356), V(24)), Color.FromArgb(245, 246, 250),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Zh.T("Shown in the iPhone Screen Mirroring list"), Typography.Text(8.3f),
                new Rectangle(V(22), V(40), V(356), V(16)), Color.FromArgb(150, 154, 166),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            DrawButton(g, cancelRect, Zh.T("Cancel"), hotCancel, false);
            DrawButton(g, okRect, Zh.T("Save"), hotOk, true);
        }

        void DrawButton(Graphics g, Rectangle r, string text, bool hot, bool primary)
        {
            using (GraphicsPath p = SetUi.Round(r, V(10)))
            using (var b = new SolidBrush(primary ? (hot ? Color.FromArgb(30, 150, 255) : Palette.Accent) : (hot ? Color.FromArgb(70, 72, 82) : Color.FromArgb(52, 54, 63))))
                g.FillPath(b, p);
            TextRenderer.DrawText(g, text, Typography.Text(9.4f, Weight.Semibold), r, primary ? Color.White : Color.FromArgb(210, 214, 222),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
