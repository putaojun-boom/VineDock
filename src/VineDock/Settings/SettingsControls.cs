using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;

using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VineDock
{
    // ---------- colours and small helpers ----------

    // Label that paints its own text with ClearTypeGridFit on an opaque fill (sharp, hinted Inter).
    class CrispLabel : Label
    {
        public CrispLabel() { SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            SetText.DrawText(g, Text, Font, ClientRectangle, ForeColor, BackColor,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    // Section headers are laid out by the settings flow; a plain Control keeps the exact bounds
    // instead of letting Label.AutoSize collapse them to the preferred text size.
    sealed class SetHead : Control
    {
        public SetHead()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = SetMetrics.HeadH;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            // No background fill: the pane's liquid-glass sheet has to stay visible behind the
            // group heading, otherwise every heading sits on its own flat patch.
            TextRenderer.DrawText(g, Zh.T(Text), Font, ClientRectangle, ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    static class SetUi
    {

        public static Color Side, Content, Card, CardLine, Text, Dim;
        public static Color Track, Chevron, RowLine, SepLine, SearchFill, SearchLine, PillFill, PillLine, NavDim, HoverFill, EdgeLine, SelectedFill;
        public static Color Accent;
        public static bool Dark = false;
        public static string ThemeId = "snow";
        // Settings uses fixed pixel spacing, so scale its type instead of stretching
        // every card. FontScale is ONLY the user's extra text gain combined with the
        // Windows accessibility text-size preference; monitor DPI is applied separately
        // by Dpi.UiTextScale (100% DPI is the design baseline). No screen width/height
        // is allowed in this calculation.
        public static float FontScale = 1f;

        static SetUi() { Apply("light"); }

        public static void UpdateFontScale(Screen scr, int dpi = 0)
        {
            try
            {
                Screen s = scr ?? Screen.PrimaryScreen;
                FontScale = Dpi.UiTextScale(s, dpi);
            }
            catch { FontScale = 1f; }
        }

        public static void Apply(bool dark) { Apply(dark ? "dark" : "light"); }

        public static void Apply(string mode)
        {
            var palette = VineWidget.Themes.Get(mode);
            if (palette.Id == mode && mode != "glass" && mode != "aurora" && mode != "paper" && mode != "graphite")
            {
                Apply(!palette.Light);
                ThemeId = mode; Accent = Appearance.Accent(palette.Accent);
                Side = palette.Rail; Content = palette.Window;
                if (VineWidget.Themes.IsMist(mode)) { Text = palette.Text; Dim = NavDim = palette.Muted; }
                Card = SearchFill = PillFill = palette.Surface;
                CardLine = SearchLine = PillLine = EdgeLine = palette.Border;
                if (ThemeId == "midnight")
                {
                    // Midnight glass is a deep translucent surface, not a graphite slab: keep a
                    // visible moon-blue rim so cards and the search field still read as glass.
                    CardLine = SearchLine = PillLine = Color.FromArgb(36, Accent);
                    EdgeLine = Color.FromArgb(58, Accent);
                }
                HoverFill = palette.SurfaceHover;
                SelectedFill = Color.FromArgb(Dark ? 44 : 28, Accent);
                RowLine = SepLine = Color.FromArgb(32, Accent);
                return;
            }
            if (string.Equals(mode, "system", StringComparison.OrdinalIgnoreCase))
                mode = WantDark() ? "dark" : "light";
            if (string.Equals(mode, "aurora", StringComparison.OrdinalIgnoreCase))
            {
                Dark = true;
                ThemeId = "aurora";
                Side = Color.FromArgb(8, 18, 31); Content = Color.FromArgb(12, 24, 40);
                Card = Color.FromArgb(16, 31, 48); CardLine = Color.FromArgb(48, 112, 205, 220);
                Text = Color.FromArgb(240, 246, 250); Dim = Color.FromArgb(151, 171, 187);
                Track = Color.FromArgb(48, 255, 255, 255); Chevron = Color.FromArgb(145, 164, 182); RowLine = Color.FromArgb(40, 112, 205, 220);
                SepLine = Color.FromArgb(44, 112, 205, 220);
                SearchFill = Color.FromArgb(16, 31, 48); SearchLine = Color.FromArgb(52, 112, 205, 220);
                PillFill = Color.FromArgb(16, 31, 48); PillLine = Color.FromArgb(52, 112, 205, 220);
                NavDim = Color.FromArgb(136, 157, 174); HoverFill = Color.FromArgb(30, 113, 212, 219); EdgeLine = Color.FromArgb(38, 112, 205, 220);
                SelectedFill = Color.FromArgb(46, 113, 212, 219);
                Accent = Color.FromArgb(113, 212, 219);
            }
            else if (string.Equals(mode, "glass", StringComparison.OrdinalIgnoreCase))
            {
                // iOS liquid glass: cool blue-white canvas, translucent white cards with a
                // bright rim, system-blue accent and violet/cyan secondary glows.
                Dark = false;
                ThemeId = "glass";
                Side = Color.FromArgb(228, 238, 250); Content = Color.FromArgb(236, 244, 252);
                Card = Color.FromArgb(248, 251, 255); CardLine = Color.FromArgb(22, 65, 94, 124);
                Text = Color.FromArgb(28, 38, 54); Dim = Color.FromArgb(104, 121, 143);
                Track = Color.FromArgb(76, 120, 150, 185); Chevron = Color.FromArgb(128, 145, 167);
                RowLine = Color.FromArgb(20, 40, 72, 105); SepLine = Color.FromArgb(80, 210, 228, 244);
                SearchFill = Color.FromArgb(255, 255, 255); SearchLine = Color.FromArgb(120, 255, 255, 255);
                PillFill = Color.FromArgb(255, 255, 255); PillLine = Color.FromArgb(130, 255, 255, 255);
                NavDim = Color.FromArgb(126, 142, 164);
                HoverFill = Color.FromArgb(52, 255, 255, 255);
                EdgeLine = Color.FromArgb(90, 255, 255, 255);
                SelectedFill = Color.FromArgb(72, 0, 122, 255);
                Accent = Color.FromArgb(0, 122, 255);
            }
            else if (string.Equals(mode, "dark", StringComparison.OrdinalIgnoreCase))
            {
                Dark = true;
                ThemeId = "graphite";
                Side = Palette.SurfaceDarkRaised; Content = Palette.SurfaceDark;
                Card = Palette.CardDark; CardLine = Palette.White(22);
                Text = Palette.TextPrimaryDark; Dim = Palette.TextSecondaryDark;
                Track = Palette.White(58); Chevron = Palette.TextTertiary; RowLine = Palette.White(18);
                SepLine = Palette.SeparatorDark;
                SearchFill = Palette.SurfaceDarkRaised; SearchLine = Palette.White(24);
                PillFill = Palette.SurfaceDark; PillLine = Palette.White(24);
                NavDim = Palette.TextTertiaryDark; HoverFill = Palette.HoverDark; EdgeLine = Palette.Black(36);
                SelectedFill = Color.FromArgb(38, 125, 226, 196);
                Accent = Color.FromArgb(125, 226, 196);
            }
            else
            {
                Dark = false;
                ThemeId = "snow";
                Side = Color.FromArgb(244, 247, 251); Content = Color.FromArgb(248, 250, 253);
                Card = Color.White; CardLine = Color.FromArgb(226, 233, 242);
                Text = Color.FromArgb(29, 29, 31); Dim = Color.FromArgb(104, 112, 124);
                Track = Color.FromArgb(201, 205, 212); Chevron = Color.FromArgb(142, 146, 153); RowLine = Color.FromArgb(236, 240, 245);
                SepLine = Color.FromArgb(232, 237, 244);
                SearchFill = Color.White; SearchLine = Color.FromArgb(226, 233, 242);
                PillFill = Color.White; PillLine = Color.FromArgb(226, 233, 242);
                NavDim = Color.FromArgb(142, 146, 153); HoverFill = Color.FromArgb(238, 244, 251); EdgeLine = Color.FromArgb(229, 235, 243);
                SelectedFill = Color.FromArgb(219, 234, 254);
                Accent = Color.FromArgb(0, 122, 255);
            }
            Accent = Appearance.Accent(Accent);
        }

        // "dark", "light", "aurora", "glass" or "system" (follow the Windows app theme), from "@theme" in dock.txt.
        public static string ThemeSetting()
        {
            string v = (SetCfg.Get("theme") ?? "mist-night").Trim().ToLowerInvariant();
            v = Appearance.Resolve(v);
            return v == "dark" || v == "light" || VineWidget.Themes.Get(v).Id == v || v == "system" ? v : "light";
        }

        public static bool WantDark()
        {
            string t = ThemeSetting();
            return t == "system" ? RegInt(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0 : t == "dark" || !VineWidget.Themes.Get(t).Light;
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            float d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ChoiceKey = @"Software\" + Brand.Slug;
        // 1.0.0: start at login is on by default (installer writes it, missing value means on).
        public static bool GetAutostart() { return RegInt(ChoiceKey, "AutostartChoice", 1) == 1; }
        public static void SetAutostart(bool on)
        {
            RegSet(ChoiceKey, "AutostartChoice", on ? 1 : 0);
            System.Threading.ThreadPool.QueueUserWorkItem(_ => ApplyAutostart());
        }

        static string AutoExe()
        {
            try { return Path.GetFullPath(Application.ExecutablePath); }
            catch (Exception ex) { Program.Log(ex); return Application.ExecutablePath; }
        }

        // Every launch (and after the Settings toggle): make Windows match the person's choice.
        public static void EnsureAutostart()
        {
            System.Threading.ThreadPool.QueueUserWorkItem(_ => ApplyAutostart());
        }

        static readonly object autoLock = new object();

        // 1.0.0: default on. On uses the current user's Run entry (HKCU\...\Run\VineDock); the old
        // per-user VineDockGuard logon task is removed so Windows starts the dock exactly once.
        // Off removes the Run entry and any legacy logon task. The dock never adds an every-minute task.
        static void ApplyAutostart()
        {
            lock (autoLock)
            {
                try
                {
                    int choice = RegInt(ChoiceKey, "AutostartChoice", 1);
                    string xml;
                    bool exists = Schtasks("/Query /TN VineDockGuard /XML", out xml) == 0;
                    if (choice == 0)
                    {
                        if (exists && (xml.Contains("<LogonTrigger") || xml.Contains("<TimeTrigger"))) Schtasks("/Delete /TN VineDockGuard /F", out xml);
                        SetRunValue(null);
                        return;
                    }
                    string exe = AutoExe();
                    SetRunValue("\"" + exe + "\"");
                    // Remove a legacy logon/relaunch task so the Run entry is the only startup path.
                    if (exists) Schtasks("/Delete /TN VineDockGuard /F", out xml);
                }
                catch (Exception ex) { Program.Log(ex); }
            }
        }

        static void SetRunValue(string value)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (value != null) k.SetValue(Brand.Slug, value);
                else k.DeleteValue(Brand.Slug, false);
            }
        }

        static int Schtasks(string args, out string output)
        {
            var psi = new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true };
            using (var p = Process.Start(psi))
            {
                output = p.StandardOutput.ReadToEnd();
                return p.WaitForExit(15000) ? p.ExitCode : -1;
            }
        }

        public static int RegInt(string path, string name, int def)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(path))
                {
                    if (k == null) return def;
                    object v = k.GetValue(name);
                    return v is int ? (int)v : def;
                }
            }
            catch { return def; }
        }
        public static void RegSet(string path, string name, int value)
        {
            try { using (var k = Registry.CurrentUser.CreateSubKey(path)) k.SetValue(name, value, RegistryValueKind.DWord); }
            catch { }
        }

        // Shuts VineDock down for good: disables only the VineDockGuard task, blocks self-relaunch, kills other VineDock.exe, exits.
        // The next launch re-enables the guard task if start at login is on.
        public static void ForceStop()
        {
            Program.QuitRequested = true;
            try { IslandApp.Stop(); } catch { }
            try
            {
                foreach (string args in new[] { "/Change /TN VineDockGuard /DISABLE", "/End /TN VineDockGuard" })
                {
                    var psi = new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden };
                    using (var p = Process.Start(psi)) p.WaitForExit(2000);
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            try
            {
                // Ask our own standby host to exit first. Never kill copies from another
                // folder/session that cannot be proven to belong to this installation.
                try { using (var ev = System.Threading.EventWaitHandle.OpenExisting(Brand.Slug + "QuitEvent")) ev.Set(); } catch { }
                int me = Process.GetCurrentProcess().Id;
                string self = Path.GetFullPath(Application.ExecutablePath);
                var own = new List<Process>();
                foreach (var p in Process.GetProcessesByName(Brand.Slug))
                {
                    try
                    {
                        if (p.Id == me) continue;
                        string path = null;
                        try { path = p.MainModule.FileName; } catch { }
                        if (path != null && string.Equals(Path.GetFullPath(path), self, StringComparison.OrdinalIgnoreCase))
                        {
                            if (p.SessionId == Process.GetCurrentProcess().SessionId) own.Add(p);
                            else p.Dispose();
                        }
                        else
                        {
                            Program.Log("SKIP separate instance pid=" + p.Id + " path=" + (path ?? "unknown"));
                            p.Dispose();
                        }
                    }
                    catch { try { p.Dispose(); } catch { } }
                }
                foreach (var p in own) using (p) { try { if (!p.WaitForExit(800)) Program.Log("own standby still exiting pid=" + p.Id); } catch { } }
            }
            catch (Exception ex) { Program.Log(ex); }
            // Give the desktop back before the process ends: taskbar state, tray windows and desktop icons.
            try { TaskbarControl.RestoreForQuit(); } catch { }
            try { DesktopIcons.Show(); } catch { }
            // Force stop must not leave a half-exited shell behind (the old Application.Exit could be
            // blocked by a modal/child window while the island kept running).
            Environment.Exit(0);
        }

        public static void RestartApp()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--wait") { UseShellExecute = false });
                Program.QuitRequested=true;
                Application.Exit();
            }
            catch (Exception ex) { MessageBox.Show(Zh.F("Could not restart VineDock:\n{0}", ex.Message), Brand.Name); }
        }
    }

    // Settings-only typography wrapper. Every text run inside the Settings window
    // goes through here, so one DPI policy (Dpi.UiTextScale) drives the whole page.
    // Roles intentionally stay few: Title > Heading > Menu/Body > Secondary > Caption/Label.
    static class SetFont
    {
        static float K { get { float g = SetUi.FontScale <= 0f ? 1f : SetUi.FontScale; return g * SetMetrics.K; } }
        public static Font Text(float points, Weight weight = Weight.Regular) { return Typography.Text(Math.Max(Dpi.MinFontPt, points) * K, weight); }
        public static Font Title() { return Text(15f, Weight.Semibold); }
        public static Font Heading() { return Text(10f, Weight.Semibold); }
        public static Font Menu() { return Text(11f); }
        public static Font Body() { return Text(10.5f); }
        public static Font Secondary() { return Text(10f); }
        public static Font Caption() { return Text(9f); }
        public static Font Label() { return Text(9f, Weight.Semibold); }
        public static Font Display(float points, Weight weight = Weight.Semibold) { return Text(points, weight); }
    }

    // ---------- controls ----------

    sealed class SetToggle : Control
    {
        bool on;
        float pos;            // 0 = off, 1 = on (animated)
        Timer anim;
        public event EventHandler Changed;

        public SetToggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Size = new Size(SetMetrics.S(46), SetMetrics.S(28));
            Cursor = Cursors.Hand;
        }

        public bool On
        {
            get { return on; }
            set { if (on == value) return; on = value; Animate(); }
        }

        void Animate()
        {
            if (Motion.Reduced || !IsHandleCreated || !Visible) { pos = on ? 1f : 0f; Invalidate(); return; }
            if (anim == null)
            {
                anim = new Timer { Interval = 15 };
                anim.Tick += (s, e) =>
                {
                    float target = on ? 1f : 0f;
                    pos += (target - pos) * 0.35f;
                    if (Math.Abs(target - pos) < 0.02f) { pos = target; anim.Stop(); }
                    Invalidate();
                };
            }
            anim.Start();
        }

        protected override void Dispose(bool disposing) { if (disposing && anim != null) { anim.Dispose(); anim = null; } base.Dispose(disposing); }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); pos = on ? 1f : 0f; }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Flip();
        }

        public void Flip()
        {
            if (!Enabled) return;
            on = !on;
            Animate();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var track = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Color offColor=SetUi.Track.A==255?SetUi.Track:Mix(SetUi.Card,SetUi.Track,SetUi.Track.A/255f);
            Color tc = Mix(offColor, SetUi.Accent, pos);
            using (var path = SetUi.Round(track, track.Height / 2))
            using (var b = new SolidBrush(Color.FromArgb(Enabled ? 255 : 110, tc)))
                g.FillPath(b, path);
            float k = Height - 5;
            float x = 2.5f + (Width - k - 5f) * pos;
            using (var sh = new SolidBrush(Color.FromArgb(Enabled ? 40 : 15, 0, 0, 0)))
                g.FillEllipse(sh, x, 3f, k, k);
            using (var b = new SolidBrush(Color.FromArgb(Enabled ? 255 : 170, 255, 255, 255)))
                g.FillEllipse(b, x, 2.5f, k, k);
        }
    }

    // One set of measurements for every Settings page. The 小组件 page is painted by
    // VineWidget.WidgetSettingsPanel instead of the SetCard controls, and it used to carry its
    // own numbers (32 px pad, title row inside the card, 56 px rows, 14 px radius), which made two
    // pages of the same window read as two different apps. Both consumers now read these.
    internal static class SetMetrics
    {
        // 1.6.25: the whole Settings surface is one block. K is the block scale — 1.0 is the design
        // size the pages were checked at (4K), and every row height, gutter, radius and glyph size is
        // read through these properties so they shrink and grow together with the fonts. Set by
        // SettingsForm from the client size; fonts are scaled by Graphics.ScaleTransform in each
        // painted control, so they stay vector and never get clipped.
        public static float K = 1f;
        public static int S(int v) { return (int)Math.Round(v * K); }
        public static float F(float v) { return v * K; }

        // Row pitch. 56 read cramped once the group headings moved out of the cards, so rows carry
        // a little more air; every row in every page (and the widget page) uses this one value.
        public static int RowH { get { return S(64); } }
        public static int Radius { get { return S(18); } }
        public static int CardGap { get { return S(16); } }      // between two cards
        public static int HeadH { get { return S(36); } }

        public static int HeadGapAbove { get { return S(12); } }
        public static int HeadGapBelow { get { return S(10); } } // group heading -> its card
        public static int RowInset { get { return S(18); } }     // label inset and separator inset
        public static int OuterMargin { get { return S(44); } }  // page gutters
        public static int ColumnMax { get { return S(1080); } }  // reading column cap
    }

    sealed class SetRow : Control
    {
        public string Label, Value;
        internal bool SearchMatch;
        public bool Chevron;
        public Control Widget;
        public new Action Click;
        int widgetW;

        public void MakeStatic()
        {
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Cursor = Cursors.Default;
        }

        public SetRow(string label)
        {
            Label = label;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Height = SetCard.RowH;
        }

        public void SetWidget(Control w)
        {
            Widget = w;
            if(w!=null && string.IsNullOrEmpty(w.AccessibleName))w.AccessibleName=Zh.T(Label);
            widgetW = w.Width;
            Controls.Add(w);
            if (Width > 0) Fit(Width);
        }

        const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.WordBreak|TextFormatFlags.VerticalCenter;
        Rectangle title,detail;
        public int Fit(int width)
        {
            int inset=SetMetrics.RowInset;
            int space=Math.Max(60,width-2*inset-(Chevron?SetMetrics.S(18):0));
            var font=SetFont.Text(11.2f);
            var small=SetFont.Text(10.5f);
            var picker=Widget as SetPicker;
            if(picker!=null) widgetW=picker.RequiredWidth();
            string shownLabel=Zh.T(Label), shownValue=Zh.T(Value);
            int desired=Widget!=null?widgetW:string.IsNullOrEmpty(shownValue)?0:TextRenderer.MeasureText(shownValue,small).Width;
            int left=TextRenderer.MeasureText(shownLabel,font).Width;
            bool stack=desired>0 && (left+desired+16>space || (picker!=null && picker.Expanded));
            int tw=stack||desired==0?space:space-desired-16;
            int th=TextRenderer.MeasureText(shownLabel,font,new Size(tw,int.MaxValue),flags).Height+12;
            int dw=stack?space:desired;
            if(picker!=null) picker.Arrange(Math.Min(dw,widgetW));
            int dh=Widget!=null?Widget.Height:desired==0?0:TextRenderer.MeasureText(shownValue,small,new Size(dw,int.MaxValue),flags).Height+10;
            int h=Math.Max(SetCard.RowH,stack?th+dh+12:Math.Max(th,dh+6));
            title=new Rectangle(inset,0,tw,stack?th:h);
            detail=new Rectangle(inset+space-dw,stack?th:0,dw,stack?h-th:h);
            if(Widget!=null){
                int ww=Math.Min(dw,widgetW);
                Widget.SetBounds(inset+space-ww,detail.Top+(detail.Height-dh)/2,ww,dh);
            }
            return h;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (Click != null) {
                try { Click(); }
                catch(Exception ex) { MessageBox.Show(FindForm(),ex.Message,Brand.Name,MessageBoxButtons.OK,MessageBoxIcon.Warning); }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;

            if(SearchMatch){
                using(var tint=new SolidBrush(Color.FromArgb(30,SetUi.Accent)))g.FillRectangle(tint,ClientRectangle);
                using(var bar=new SolidBrush(SetUi.Accent))g.FillRectangle(bar,0,3,SetMetrics.S(3),Height-6);
            }
            int right = Width - SetMetrics.RowInset;
            if (Chevron)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(Enabled ? SetUi.Chevron : SetUi.Dim, 1.8f))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                    float cx = right - 5, cy = Height / 2f;
                    g.DrawLines(pen, new[] { new PointF(cx, cy - 4.5f), new PointF(cx + 4.5f, cy), new PointF(cx, cy + 4.5f) });
                }
            }
            TextRenderer.DrawText(g,Zh.T(Label),SetFont.Text(11.2f),title,Enabled ? SetUi.Text : SetUi.Dim,flags);
            if(!string.IsNullOrEmpty(Value)) TextRenderer.DrawText(g,Zh.T(Value),SetFont.Text(10.5f),detail,SetUi.Dim,flags|TextFormatFlags.Right);
        }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled && Click != null ? Cursors.Hand : Cursors.Default; Invalidate(); }
    }

    // 1.0.7: a single prominent action button (used by the one-click online update flow).
    // Drawn in the same restrained macOS-style card language as the rest of Settings: accent-tinted
    // rounded surface, thin accent rim and centered semibold label; keeps native tab focus + Enter/Space.
    sealed class SetUpdateButton : Control
    {
        public new Action Click;
        bool hover, down;

        public SetUpdateButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            TabStop = true;
            Cursor = Cursors.Hand;
            Height = SetMetrics.S(54);
            AccessibleName = "检查更新";
        }

        static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            Color fill = Mix(SetUi.Card, SetUi.Accent, down ? 0.42f : hover ? 0.30f : 0.20f);
            if (!Enabled) fill = Mix(SetUi.Card, SetUi.Track, 0.35f);
            using (var path = SetUi.Round(r, SetMetrics.S(14)))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                using (var p = new Pen(Enabled ? SetUi.Accent : SetUi.Dim, Focused ? 2.2f : 1.2f)) g.DrawPath(p, path);
            }
            var font = SetFont.Text(12.2f, Weight.Semibold);
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, Zh.T(Text ?? ""), font, ClientRectangle, Enabled ? SetUi.Text : SetUi.Dim, flags);
            if (Focused && ShowFocusCues)
            {
                var fr = Rectangle.Inflate(ClientRectangle, -4, -4);
                using (var path = SetUi.Round(new RectangleF(fr.X, fr.Y, fr.Width - 1, fr.Height - 1), SetMetrics.S(10)))
                using (var p = new Pen(Color.FromArgb(120, SetUi.Text), 1f)) g.DrawPath(p, path);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { down = true; Focus(); Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down = false; Invalidate(); }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled || Click == null) return;
            try { Click(); }
            catch (Exception ex) { MessageBox.Show(FindForm(), ex.Message, Brand.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Enter || keyData == Keys.Space) return true;
            return base.IsInputKey(keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Enabled && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space))
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
        }
        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            hover = false; down = false;
            Invalidate();
        }
    }

    sealed class SetCard : Control
    {
        public static int RowH { get { return SetMetrics.RowH; } }
        readonly List<SetRow> rows = new List<SetRow>();

        public SetCard()
        {
            // Transparent, not a flat fill: the content pane paints the liquid-glass sheet, and an
            // opaque card control used to erase a full rectangle of it, which is why pages made of
            // SetCard had a flat patch behind their cards while the self-painted widget page did not.
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        public SetRow Add(SetRow r)
        {
            rows.Add(r);
            Controls.Add(r);
            // The real column width arrives in Relayout. Measuring the growing
            // list at zero width on every Add produced quadratic layout work.
            if (Width > 0) LayoutRows();
            return r;
        }

        internal void RemoveRows(SetRow first, SetRow second)
        {
            if (rows.Remove(first)) first.Dispose();
            if (rows.Remove(second)) second.Dispose();
            LayoutRows();
        }

        int layoutWidth;
        internal void LayoutRows()
        {
            layoutWidth=Width;
            if(rows==null || rows.Count==0)return;
            int y=0;
            foreach(var row in rows){
                int h=row.Fit(Width);
                row.SetBounds(0,y,Width,h);
                y+=h;
            }
            if(Height!=y)Height=y;
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if(Width!=layoutWidth)LayoutRows(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (var path = SetUi.Round(r, SetMetrics.Radius))
            {
                using (var b = new SolidBrush(SetUi.Card)) g.FillPath(b, path);
                using (var p = new Pen(SetUi.CardLine)) g.DrawPath(p, path);
            }
            using (var p = new Pen(SetUi.RowLine))
                for (int i = 1; i < rows.Count; i++)
                    g.DrawLine(p, SetMetrics.RowInset, rows[i].Top, Width - SetMetrics.RowInset, rows[i].Top);
        }
    }

    // Compact −/value/+ stepper for values that move in small fixed increments (lyric offset).
    sealed class SetStepper : Control
    {
        double val, min = -3, max = 3, step = 0.05;
        public event Action<double> Changed;
        public Func<double, string> Format;

        public SetStepper()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Size = new Size(SetMetrics.S(190), SetMetrics.RowH-6);
            Cursor = Cursors.Hand;
        }

        public double Value { get { return val; } set { val = Clamp(value); Invalidate(); } }
        public double Min { get { return min; } set { min = value; } }
        public double Max { get { return max; } set { max = value; } }
        public double Step { get { return step; } set { if (value > 0) step = value; } }

        double Clamp(double v)
        {
            double c = Math.Max(min, Math.Min(max, v));
            return Math.Round(c / step) * step;
        }

        Rectangle Btn(bool plus)
        {
            const int d = 26;
            return new Rectangle(plus ? Width - d : 0, (Height - d) / 2, d, d);
        }

        Rectangle Chip
        {
            get { return new Rectangle(32, 4, Math.Max(20, Width-64), Height-8); }
        }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            double nv = val;
            if (Btn(true).Contains(e.Location)) nv = Clamp(val + step);
            else if (Btn(false).Contains(e.Location)) nv = Clamp(val - step);
            else return;
            if (Math.Abs(nv - val) < 1e-9) return;
            val = nv;
            Invalidate();
            if (Changed != null) Changed(val);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int a = Enabled ? 255 : 100;
            float d = 26f, y = (Height - d) / 2f;
            Button(g, 0, y, d, false, a);
            Button(g, Width - d, y, d, true, a);
            RectangleF chip = Chip;
            using (GraphicsPath p = SetUi.Round(chip, 7f))
            using (var b = new SolidBrush(SetUi.PillFill)) g.FillPath(b, p);
            using (GraphicsPath p = SetUi.Round(chip, 7f))
            using (var pen = new Pen(SetUi.PillLine)) g.DrawPath(pen, p);
            string text = Format != null ? Format(val) : val.ToString("0.00");
            TextRenderer.DrawText(g, text, SetFont.Secondary(), Rectangle.Round(chip), Color.FromArgb(a, SetUi.Text),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        void Button(Graphics g, float x, float y, float d, bool plus, int a)
        {
            using (var b = new SolidBrush(Color.FromArgb(SetUi.Dark ? 54 : 14, SetUi.Text))) g.FillEllipse(b, x, y, d, d);
            using (var pen = new Pen(Color.FromArgb(a, SetUi.Text), 1.6f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                float cx = x + d / 2f, cy = y + d / 2f, r = 5f;
                g.DrawLine(pen, cx - r, cy, cx + r, cy);
                if (plus) g.DrawLine(pen, cx, cy - r, cx, cy + r);
            }
        }
    }

    // macOS-style slider: thin rounded track, accent fill, white knob. Changed fires for every move while dragging.
    sealed class SetSlider : Control
    {
        const int Pad = 11;
        double val;
        bool drag;
        public event Action<double> Changed;

        public Action Released;
        double initial;
        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            if(drag && key==Keys.Escape){
                drag=false;Capture=false;Value=initial;
                if(Changed!=null)Changed(val);
                return true;
            }
            if(!drag && (key==Keys.Left || key==Keys.Right || key==Keys.Home || key==Keys.End)){
                Value=key==Keys.Home?0:key==Keys.End?1:val+(key==Keys.Left?-.02:.02);
                if(Changed!=null)Changed(val);
                if(Released!=null)Released();
                return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        void FinishDrag(){
            if(!drag)return;
            drag=false;
            Capture=false;
            if(Released!=null)Released();
        }
        protected override void OnMouseCaptureChanged(EventArgs e){
            base.OnMouseCaptureChanged(e);
            if(!Capture)FinishDrag();
        }
        public SetSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Size = new Size(SetMetrics.S(230), SetMetrics.S(28));
            Cursor = Cursors.Hand;
        }

        public double Value { get { return val; } set { val = Math.Max(0, Math.Min(1, value)); Invalidate(); } }

        void Pick(int x)
        {
            double v = (x - Pad) / (double)Math.Max(1, Width - 2 * Pad);
            val = Math.Max(0, Math.Min(1, v));
            Invalidate();
            if (Changed != null) Changed(val);
        }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Focus(); initial=val; drag = true; Capture = true; Pick(e.X); } }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (drag) Pick(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); FinishDrag(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int a = Enabled ? 255 : 110;
            float cy = Height / 2f, x = Pad + (float)val * (Width - 2 * Pad);
            using (var p = SetUi.Round(new RectangleF(Pad, cy - 2.5f, Width - 2 * Pad, 5), 2.5f))
            using (var b = new SolidBrush(SetUi.Track)) g.FillPath(b, p);
            if (x > Pad)
                using (var p = SetUi.Round(new RectangleF(Pad, cy - 2.5f, x - Pad, 5), 2.5f))
                using (var b = new SolidBrush(Color.FromArgb(a, SetUi.Accent))) g.FillPath(b, p);
            using (var b = new SolidBrush(Color.FromArgb(Enabled ? 50 : 20, 0, 0, 0))) g.FillEllipse(b, x - 9.5f, cy - 8.5f, 19, 19);
            using (var b = new SolidBrush(Color.FromArgb(a, 255, 255, 255))) g.FillEllipse(b, x - 9, cy - 9, 18, 18);
            using (var p = new Pen(Color.FromArgb(Enabled ? 70 : 30, 0, 0, 0))) g.DrawEllipse(p, x - 9, cy - 9, 18, 18);
        }
    }

    sealed class SetDockPreview : Control
    {
        const int Count = 7;
        static readonly Color[] Cols = { Color.FromArgb(70, 140, 235), Color.FromArgb(235, 100, 90), Color.FromArgb(90, 190, 120), Color.FromArgb(240, 180, 70), Color.FromArgb(160, 110, 220), Color.FromArgb(70, 190, 200), Color.FromArgb(150, 150, 160) };

        Bitmap landscape;
        string sceneId;
        public string Trial;
        readonly Bitmap[] samples=new Bitmap[Count];
        static readonly string[] sampleNames={"Documents","Mail","Photos","Music","Clock","Calendar","System Settings"};
        protected override void Dispose(bool disposing)
        {
            if(disposing && landscape!=null) landscape.Dispose();
            if(disposing)for(int i=0;i<samples.Length;i++) {
                if(samples[i]!=null){samples[i].Dispose();samples[i]=null;}
            }
            base.Dispose(disposing);
        }
        void LoadSamples()
        {
            for(int i=0;i<Count;i++) {
                try {
                    string file=Path.Combine(Application.StartupPath,"icons",sampleNames[i]+".png");
                    if(!File.Exists(file))continue;
                    using(var src=Image.FromFile(file)) samples[i]=new Bitmap(src,96,96);
                } catch { }
            }
        }
        readonly float[] sc=new float[Count];
        public int DockSize = 48;
        public double Magnify = 1.75;
        float mx = -1;

        public SetDockPreview()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Opaque, true);
            BackColor = SetUi.Content;
            LoadSamples();
            Height = 150;
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); mx = e.X; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); mx = -1; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(SetUi.Content);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if(Width<48 || Height<40)return;
            var theme=VineWidget.Themes.Get(Trial??(SetUi.ThemeId=="snow"?"paper":SetUi.ThemeId));
            var accent=Appearance.Accent(theme.Accent);
            if(landscape==null || sceneId!=theme.Id || landscape.Size!=ClientSize){
                if(landscape!=null)landscape.Dispose();
                landscape=LakeScene.Render(theme,Width,Height);
                sceneId=theme.Id;
            }
            var r = new RectangleF(.5f,.5f,Width-1,Height-1);
            using(var path=SetUi.Round(r,SetMetrics.Radius)){
                var state=g.Save();
                g.SetClip(path);
                g.DrawImageUnscaled(landscape,0,0);
                g.Restore(state);
                using(var edge=new Pen(SetUi.CardLine))g.DrawPath(edge,path);
            }
            if(Width>=280 && Height>=120){
                string label=Trial==null?theme.Name:"预览 · "+theme.Name;
                Font face=SetFont.Text(9.5f,Weight.Semibold);
                Size m=TextRenderer.MeasureText(label,face);
                var badge=new Rectangle(14,13,m.Width+18,m.Height+8);
                using(var p=SetUi.Round(badge,badge.Height/2f))
                using(var b=new SolidBrush(Color.FromArgb(170,12,26,38)))g.FillPath(b,p);
                TextRenderer.DrawText(g,label,face,badge,Color.White,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
            }
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            float k = Math.Min(.74f,Math.Max(.15f,(Width-68f)/(DockSize*(Count+3f))));
            float s = Math.Max(2,Math.Min(DockSize*k,(Height-42f)/(float)Math.Max(1,Magnify))), gap = 5, pad = 7;
            float total = Count * s + (Count - 1) * gap;
            float x0 = (Width - total) / 2f;
            float center = mx >= 0 ? mx : x0 + total / 2f;
            // zoom per icon: cosine falloff within ~2.2 icons of the pointer

            float cx = x0 + s / 2f;
            float reach = 2.2f * (s + gap), sum = 0;
            for (int i = 0; i < Count; i++)
            {
                float d = Math.Abs(x0 + i * (s + gap) + s / 2f - center);
                float t = d >= reach ? 0 : (float)(0.5 + 0.5 * Math.Cos(Math.PI * d / reach));
                sc[i] = 1f + (float)(Magnify - 1) * t;
                sum += s * sc[i] + (i < Count - 1 ? gap : 0);
            }
            float fit=Math.Min(1,(Width-30f)/sum);
            s*=fit; gap*=fit; sum*=fit;
            float x = (Width - sum) / 2f;
            float baseY = Height - 22 - pad;
            float dockH = s + pad * 2;
            var pane=new RectangleF(x-pad-4,baseY-s-pad,sum+2*pad+8,dockH);
            float radius=dockH*(Appearance.Roundness==0?25:Appearance.Roundness)/100f;
            float density=Appearance.Strength==0?1f:Appearance.Density;
            bool glass=theme.Id=="glass" || theme.Id=="midnight";
            if(theme.Id!="invisible")using(var path=SetUi.Round(pane,radius))
            {
                using(var fill=new SolidBrush(Color.FromArgb(Math.Min(248,(int)((glass?(theme.Light?138:172):204)*density)),theme.Window))) g.FillPath(fill,path);
                using(var frost=new LinearGradientBrush(pane,Palette.White(glass?15:20),Color.FromArgb(16,accent),90f)) g.FillPath(frost,path);
                if(!glass)using(var rim=new Pen(Palette.White(100),1f)) g.DrawPath(rim,path);
            }
            
            for (int i = 0; i < Count; i++)
            {
                float sz = s * sc[i];
                var rc = new RectangleF(x, baseY - sz, sz, sz);
                if(i==3) DockMarker.Paint(g,x+sz/2,baseY+3.5f,1f,accent);
                else if(i==1 || i==5)using(var dot=new SolidBrush(theme.Text))g.FillEllipse(dot,x+sz/2-1.5f,baseY+2,3,3);
                if(samples[i]!=null) g.DrawImage(samples[i],rc);
                else {
                    using (var p = SetUi.Round(rc, sz * 0.23f))
                    using (var b = new LinearGradientBrush(rc, ControlPaint.Light(Cols[i], 0.25f), Cols[i], 90f)) g.FillPath(b, p);
                    TextRenderer.DrawText(g,sampleNames[i].Substring(0,1),Font,Rectangle.Round(rc),Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                }
                x += sz + gap;
            }
        }
    }

    // ---------- power and wallpaper plumbing ----------

    static class SetSys
    {

        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        [StructLayout(LayoutKind.Sequential)]
        struct PowerStatus { public byte Ac, Flag, Life, Saver; public int Left, Full; }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus s);

        static readonly Guid SubEnergy = new Guid("de830923-a562-41af-a086-e3a2c6bad2da"), BattThreshold = new Guid("e69653ca-cf7f-4f05-aa73-cb833fa90ad4");

        static uint? ReadIndex(bool ac, Guid sub, Guid setting)
        {
            IntPtr sp;
            if (PowerGetActiveScheme(IntPtr.Zero, out sp) != 0 || sp == IntPtr.Zero) return null;
            try
            {
                Guid scheme = (Guid)Marshal.PtrToStructure(sp, typeof(Guid));
                uint v;
                uint r = ac ? PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out v) : PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out v);
                return r == 0 ? (uint?)v : null;
            }
            catch { return null; }
            finally { LocalFree(sp); }
        }

        // Battery Saver's "turn on automatically at" level (percent, 0 = never), or -1 if this PC doesn't expose it.
        public static int BatterySaverLevel() { uint? v = ReadIndex(false, SubEnergy, BattThreshold); return v.HasValue ? (int)v.Value : -1; }

        public static bool SetBatterySaverLevel(int percent)
        {
            return Powercfg("/setdcvalueindex SCHEME_CURRENT SUB_ENERGYSAVER ESBATTTHRESHOLD " + percent) && Powercfg("/setactive SCHEME_CURRENT");
        }

        public static bool BatterySaverOn() { PowerStatus s; return GetSystemPowerStatus(out s) && (s.Saver & 1) != 0; }

        public static bool Powercfg(string args)
        {
            try
            {
                var psi = new ProcessStartInfo("powercfg.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                using (Process p = Process.Start(psi))
                {
                    p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd();
                    return p.WaitForExit(10000) && p.ExitCode == 0;
                }
            }
            catch { return false; }
        }

        // ---- wallpaper ----

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(int action, int param, StringBuilder value, int flags);

        public static string GetWallpaper()
        {
            var sb = new StringBuilder(520);
            string source=SystemParametersInfo(0x73,520,sb,0)?sb.ToString():"";
            string cached=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Windows\Themes\TranscodedWallpaper");
            return WallpaperFile(source,cached);
        }
        internal static string WallpaperFile(string source,string cached){
            if(string.IsNullOrWhiteSpace(source) || File.Exists(source))return source;
            return File.Exists(cached)?cached:source;
        }

    }

    // Dark/light themed colours for the picker's drop-down menu.
    sealed class SetPicker : Control
    {
        public string[] Options=new string[0];
        public int Index;
        public bool Expanded {get; private set;}
        public event Action<int> Changed;
        readonly List<Rectangle> lines=new List<Rectangle>();
        const TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.Right;
        public SetPicker(){
            SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.ResizeRedraw|ControlStyles.OptimizedDoubleBuffer,true);
            BackColor=Color.Transparent; Cursor=Cursors.Hand;TabStop=true;
            AccessibleRole=AccessibleRole.ComboBox;
        }
        int hotLine=-1,focusLine;
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            int i=lines.FindIndex(r=>e.Y>=r.Top && e.Y<r.Bottom);
            if(i!=hotLine){hotLine=i;Invalidate();}
        }
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hotLine=-1;Invalidate();}
        protected override bool IsInputKey(Keys key){
            return key==Keys.Up || key==Keys.Down || key==Keys.Enter || key==Keys.Escape || base.IsInputKey(key);
        }
        protected override void OnKeyDown(KeyEventArgs e){
            base.OnKeyDown(e);
            if(e.KeyCode==Keys.Escape){if(Expanded)ShowOptions();else return;}
            else if(e.KeyCode==Keys.Up || e.KeyCode==Keys.Down){
                if(!Expanded)ShowOptions();
                focusLine=Math.Max(1,Math.Min(Options.Length,focusLine+(e.KeyCode==Keys.Up?-1:1)));Invalidate();
            }else if(e.KeyCode==Keys.Enter || e.KeyCode==Keys.Space){
                if(!Expanded)ShowOptions();
                else if(focusLine>0 && focusLine<=Options.Length){Index=focusLine-1;ShowOptions();if(Changed!=null)Changed(Index);}
            }else return;
            e.Handled=e.SuppressKeyPress=true;
        }
        public int RequiredWidth(){
            int w=SetMetrics.S(148);
            foreach(var s in Options) w=Math.Max(w,TextRenderer.MeasureText(s,SetFont.Secondary()).Width+44);
            return w;
        }
        string Current {get{return Index>=0 && Index<Options.Length?Options[Index]:"";}}
        public void Arrange(int width){
            lines.Clear();
            int y=0;
            for(int i=-1;i<(Expanded?Options.Length:0);i++){
                int w=Math.Max(20,width-34);
                int h=Math.Max(SetMetrics.RowH-8,TextRenderer.MeasureText(i<0?Current:Options[i],SetFont.Secondary(),new Size(w,int.MaxValue),flags).Height+14);
                lines.Add(new Rectangle(0,y,w,h));y+=h;
            }
            Height=y;
        }
        public void ShowOptions(){
            if(!Enabled)return;
            Expanded=!Expanded;
            focusLine=Expanded?Index+1:0;hotLine=-1;
            var card=(SetCard)Parent.Parent;
            card.LayoutRows();
            ((SettingsForm)FindForm()).Relayout();
            Invalidate();
        }
        protected override void OnMouseClick(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            Focus();
            int n=lines.FindIndex(r=>e.Y>=r.Top && e.Y<r.Bottom)-1;
            if(n>=0)Index=n;
            ShowOptions();
            if(n>=0 && Changed!=null)Changed(n);
        }
        protected override void OnPaint(PaintEventArgs e){
            for(int i=0;i<lines.Count;i++){
                var r=lines[i];
                bool active=i>0 && i-1==Index;
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                var frame=new RectangleF(1,r.Y+4,Math.Max(2,Width-2),Math.Max(2,r.Height-8));
                if(active || hotLine==i || (Focused && focusLine==i)){
                    using(var path=SetUi.Round(frame,SetMetrics.S(10)))
                    using(var b=new SolidBrush(Color.FromArgb(active?36:20,SetUi.Accent)))g.FillPath(b,path);
                }
                TextRenderer.DrawText(g,i==0?Current:Options[i-1],SetFont.Secondary(),r,i==0||active?SetUi.Text:SetUi.Dim,flags);
                float x=Width-16,y=r.Y+r.Height*.5f;
                using(var pen=new Pen(active?SetUi.Accent:SetUi.Dim,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                    if(i==0){
                        float d=Expanded?-1f:1f;
                        g.DrawLines(pen,new[]{new PointF(x-5,y-2*d),new PointF(x,y+3*d),new PointF(x+5,y-2*d)});
                    }else if(active)g.DrawLines(pen,new[]{new PointF(x-5,y),new PointF(x-1,y+4),new PointF(x+6,y-4)});
                }
            }
        }
    }

    interface IFlowGrid { int HeightFor(int width); }

    sealed class SetThemePicker : Control, IFlowGrid
    {
        static readonly string[] ThemeIds = { "glass", "midnight", "mist-day", "mist-night", "paper", "invisible" };
        VineWidget.ThemePalette[] Choices = CuratedThemes();
        internal bool SelectTheme(string id)
        {
            Selected = id;
            if (Choices.Length == ThemeIds.Length || Array.IndexOf(ThemeIds, VineWidgetTheme.ToWidget(id)) < 0)
                return false;
            // A legacy theme appears as an extra last choice until a standard one is picked.
            string extra = Choices[Choices.Length - 1].Id;
            Bitmap icon;
            if (tiles.TryGetValue(extra, out icon)) { tiles.Remove(extra); icon.Dispose(); }
            Choices = CuratedThemes();
            hover = keyIndex = -1;
            return true;
        }
        static VineWidget.ThemePalette[] CuratedThemes()
        {
            string current=SetUi.ThemeId=="snow"?"paper":SetUi.ThemeId;
            var list = new System.Collections.Generic.List<VineWidget.ThemePalette>();
            foreach (string id in ThemeIds) list.Add(VineWidget.Themes.Get(id));
            if (Array.IndexOf(ThemeIds, current) < 0) list.Add(VineWidget.Themes.Get(current));
            return list.ToArray();
        }
        static Font CardNameFont { get { return SetFont.Text(10f,Weight.Semibold); } }
        public string Selected;
        public Action<string> Picked,Preview;
        int hover=-1,keyIndex=-1;
        readonly Dictionary<string,Bitmap> tiles=new Dictionary<string,Bitmap>();
        public SetThemePicker(){
            SetStyle(ControlStyles.Opaque|ControlStyles.Selectable|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            TabStop=true;
            AccessibleName="主题，方向键预览，回车应用";
        }
        protected override void Dispose(bool disposing){
            if(disposing){foreach(Bitmap b in tiles.Values)b.Dispose();tiles.Clear();}
            base.Dispose(disposing);
        }
        int Columns(int w){return Math.Max(1,Math.Min(Choices.Length,w/Math.Max(122,SetMetrics.S(152))));}
        int Pitch {get{return Math.Max(80,SetMetrics.S(102));}}
        public int HeightFor(int width){int c=Columns(width);return Pitch*((Choices.Length+c-1)/c);}
        Rectangle Rect(int i){
            int c=Columns(Width),w=Width/c;
            return new Rectangle(4+i%c*w,4+i/c*Pitch,Math.Max(4,w-8),Pitch-8);
        }
        int IndexAt(Point p){
            for(int i=0;i<Choices.Length;i++)if(Rect(i).Contains(p))return i;
            return -1;
        }
        int SelectedIndex(){return Math.Max(0,Array.FindIndex(Choices,t=>VineWidgetTheme.ToDock(t.Id)==Selected));}
        void ShowTrial(int i){
            if(Preview!=null)Preview(i<0||VineWidgetTheme.ToDock(Choices[i].Id)==Selected?null:Choices[i].Id);
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            int i=IndexAt(e.Location);
            Cursor=i>=0?Cursors.Hand:Cursors.Default;
            if(i==hover && keyIndex<0)return;
            keyIndex=-1; hover=i; ShowTrial(i);
        }
        protected override void OnMouseLeave(EventArgs e){
            base.OnMouseLeave(e);hover=-1;ShowTrial(keyIndex);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            int i=IndexAt(e.Location);
            if(e.Button==MouseButtons.Left && i>=0 && Picked!=null)Picked(VineWidgetTheme.ToDock(Choices[i].Id));
        }
        protected override bool IsInputKey(Keys key){
            switch(key & Keys.KeyCode){
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: case Keys.Enter: return true;
            }
            return base.IsInputKey(key);
        }
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);keyIndex=hover=-1;ShowTrial(-1);}
        protected override void OnKeyDown(KeyEventArgs e){
            base.OnKeyDown(e);
            if(e.Modifiers!=Keys.None)return;
            int i=keyIndex<0?SelectedIndex():keyIndex;
            switch(e.KeyCode){
                case Keys.Left:i--;break;
                case Keys.Right:i++;break;
                case Keys.Up:i-=Columns(Width);break;
                case Keys.Down:i+=Columns(Width);break;
                case Keys.Space:case Keys.Enter:
                    e.SuppressKeyPress=true;
                    if(Picked!=null)Picked(VineWidgetTheme.ToDock(Choices[i].Id));
                    return;
                default:return;
            }
            e.SuppressKeyPress=true;hover=-1;keyIndex=Math.Min(Choices.Length-1,Math.Max(0,i));ShowTrial(keyIndex);
        }
        protected override void OnPaint(PaintEventArgs e){
            Graphics g=e.Graphics;g.Clear(SetUi.Content);g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int i=0;i<Choices.Length;i++){
                var t=Choices[i];var r=Rect(i);
                if(r.Width<16)continue;
                bool sel=Selected==VineWidgetTheme.ToDock(t.Id);
                bool hot=hover==i||keyIndex==i;
                bool focus=Focused && (keyIndex<0?SelectedIndex():keyIndex)==i;
                int cap=Math.Min(r.Height/2,Math.Max(32,CardNameFont.Height+8));
                var top=new Rectangle(r.X,r.Y,r.Width,r.Height-cap);
                Bitmap tile;
                if(!tiles.TryGetValue(t.Id,out tile)||tile.Size!=top.Size){
                    if(tile!=null)tile.Dispose();
                    tiles[t.Id]=tile=LakeScene.Render(t,top.Width,top.Height);
                }
                using(var p=SetUi.Round(r,12)){
                    var state=g.Save();g.SetClip(p);
                    using(var b=new SolidBrush(hot?SetUi.HoverFill:SetUi.Card))g.FillRectangle(b,r);
                    g.DrawImageUnscaled(tile,top.Location);g.Restore(state);
                    using(var pen=new Pen(focus?SetUi.Text:sel?SetUi.Accent:hot?SetUi.Dim:SetUi.CardLine,sel||focus?2.5f:1))g.DrawPath(pen,p);
                }
                if(sel){
                    int x=r.Right-19,y=r.Y+16;
                    g.FillEllipse(Brushes.White,x-10,y-10,20,20);
                    using(var pen=new Pen(Color.FromArgb(22,47,54),2.3f))g.DrawLines(pen,new[]{new Point(x-5,y),new Point(x-1,y+4),new Point(x+5,y-4)});
                }
                TextRenderer.DrawText(g,t.Name,CardNameFont,new Rectangle(r.X+3,top.Bottom,r.Width-6,cap),SetUi.Text,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
            }
        }
    }

    sealed class SetSide : Control
    {
        public sealed class Item
        {
            public string Key, Name, Glyph, Keywords;
            public bool Divider;
            public int Height { get { return SetMetrics.S(Divider ? 20 : 52); } }
        }

        public readonly List<Item> All = new List<Item>();
        List<Item> shown = new List<Item>();
        public string Selected;
        int hover = -1, off;
        public event Action<string> Picked;
        string iconFont;

        public SetSide()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = SetUi.Side;
            iconFont = Typography.Installed("Segoe Fluent Icons") ? "Segoe Fluent Icons" : (Typography.Installed("Segoe MDL2 Assets") ? "Segoe MDL2 Assets" : null);
        }

        public Item Group(string key) {return All.Find(i=>!i.Divider && i.Key==key)??All[0];}
        public void PickFirst(){if(shown.Count>0) Choose(shown[0]);}
        void Choose(Item item){if(!item.Divider && Picked!=null) Picked(item.Key);}

        public void Filter(string q)
        {
            q = (q ?? "").Trim();
            hover=-1;
            shown=q.Length==0?new List<Item>(All):All.Where(i=>!i.Divider &&
                (i.Name+" "+i.Keywords).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            off = 0; offF = 0; offTarget = 0;
            if (vsync != null) vsync.Sleep();
            Invalidate();
        }

        int Total() { return Math.Max(60,shown.Sum(i=>i.Height)+8); }
        public static bool BenchOn; public static readonly List<double> BGap = new List<double>(), BPaint = new List<double>();
        public int BenchTotal { get { return Total(); } }

        float offF, offTarget; Spring offS = new Spring(0);
        VsyncDriver vsync; readonly FrameClock clock = new FrameClock();

        // Wheel input moves a target; a vsync-timed loop (monitor refresh rate, delta-time easing) glides the offset to it.
        public void Scroll(int delta)
        {
            offTarget = Math.Max(0, Math.Min(Math.Max(0, Total() - Height), offTarget + delta));
            if (vsync == null)
                vsync = new VsyncDriver(this, () =>
                {
                    double rawS = clock.Next(); if (BenchOn) BGap.Add(rawS * 1000.0); double dt = vsync.Frame(rawS);
                    offS.Step(offTarget, SettingsForm.ScrollOmega, 1, dt);
                    if (offS.IsSettled(offTarget, 0.5)) { offS.Snap(offTarget); vsync.Sleep(); }
                    offF = (float)offS.Value;
                    int n = (int)Math.Round(offF);
                    if (n != off) { off = n; scrollInval = true; Invalidate(); scrollInval = false; Update(); }
                });
            if (!vsync.Active) { offF = off; offS.Snap(off); offTarget = Math.Max(0, Math.Min(Math.Max(0, Total() - Height), off + delta)); clock.Reset(); vsync.Wake(); }
        }

        int IndexAt(int y)
        {
            y += off;
            int top = 0;
            for (int i = 0; i < shown.Count; i++)
            {
                int h = shown[i].Height;
                if (y >= top && y < top + h) return i;
                top += h;
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = IndexAt(e.Y);
            bool hand=i>=0 && !shown[i].Divider;
            if(!hand)i=-1;
            Cursor = hand ? Cursors.Hand : Cursors.Default;
            if (i != hover) { hover = i; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hover != -1) { hover = -1; Invalidate(); } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int i = IndexAt(e.Y);

            if(e.Button==MouseButtons.Left && i>=0) Choose(shown[i]);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var psw = System.Diagnostics.Stopwatch.StartNew();
            int w = Math.Max(1, Width), h = Math.Max(1, Total());
            if (cache == null || cacheDirty || cache.Width != w || cache.Height != h)
            {
                if (cache != null && (cache.Width != w || cache.Height != h)) { cache.Dispose(); cache = null; }
                if (cache == null) cache = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                using (Graphics cg = Graphics.FromImage(cache))
                {
                    bool painted = false;
                    try { PaintList(cg); painted = true; }
                    catch (Exception ex) { Program.Log("SETSIDE paint failed: " + ex.Message); }
                    if (!painted)
                    {
                        // Never leave the sidebar as a blank strip when a custom font
                        // fails to resolve. The fallback uses the system UI font and
                        // keeps every navigation label readable.
                        try { PaintListFallback(cg); } catch { }
                    }
                }
                cacheDirty = false;
            }
            e.Graphics.Clear(SetUi.Side);
            e.Graphics.DrawImageUnscaled(cache, 0, -off);
            if (BenchOn) BPaint.Add(psw.Elapsed.TotalMilliseconds);
        }

        // The whole list is drawn once into a bitmap and only re-drawn when something changes (hover, selection, filter,
        // theme); scrolling just blits it, so a frame costs well under one refresh interval.
        Bitmap cache; bool cacheDirty = true, scrollInval;
        protected override void OnInvalidated(InvalidateEventArgs e) { if (!scrollInval) cacheDirty = true; base.OnInvalidated(e); }
        protected override void Dispose(bool disposing) { if(disposing){if(cache!=null)cache.Dispose();if(vsync!=null)vsync.Dispose();}base.Dispose(disposing); }

        void PaintListFallback(Graphics g)
        {
            g.Clear(SetUi.Side);
            using (Font font = SystemFonts.MessageBoxFont)
            {
                int y = 0;
                for (int idx = 0; idx < shown.Count; idx++)
                {
                    Item it = shown[idx];
                    int h = it.Height;
                    if (!it.Divider)
                    {
                        bool sel = it.Key == Selected;
                        if (sel)
                            using (var b = new SolidBrush(SetUi.SelectedFill))
                                g.FillRectangle(b, 8, y + 1, Math.Max(1, Width - 16), h - 2);
                        Rectangle text = new Rectangle(20,y,Math.Max(20,Width-32),h);
                        TextRenderer.DrawText(g, it.Name, font, text, SetUi.Text,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }
                    y += h;
                }
            }
        }

        void PaintList(Graphics g)
        {
            g.Clear(SetUi.Side);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            const TextFormatFlags f = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.Left;
            int y = 0;
            if(shown.Count==0) SetText.DrawText(g,"未找到相关设置",SetFont.Secondary(),new Rectangle(20,0,Width-32,52),SetUi.Dim,f);
            for (int idx = 0; idx < shown.Count; idx++)
            {
                Item it = shown[idx];
                int h = it.Height;
                if (it.Divider)
                {
                    using (var p = new Pen(SetUi.SepLine)) g.DrawLine(p, 16, y + h / 2, Width - 16, y + h / 2);
                }

                else
                {
                    bool sel=it.Key==Selected;
                    var row=new RectangleF(12,y+3,Width-24,h-6);
                    if(sel || idx==hover)
                        using(var path=SetUi.Round(row,11))
                        using(var wash=new SolidBrush(sel?SetUi.SelectedFill:SetUi.HoverFill)) g.FillPath(wash,path);
                    if(sel) using(var mark=new SolidBrush(SetUi.Accent))g.FillRectangle(mark,12,y+h/2-9,3,18);
                    if(iconFont!=null)
                        using(var font=new Font(iconFont,SetMetrics.S(19),GraphicsUnit.Pixel))
                            TextRenderer.DrawText(g,it.Glyph,font,new Rectangle(SetMetrics.S(21),y,30,h),sel?SetUi.Accent:SetUi.Dim,
                                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
                    int left=iconFont==null?28:Math.Max(47,SetMetrics.S(60));
                    SetText.DrawText(g,it.Name,SetFont.Menu(),new Rectangle(left,y,Width-left-16,h),SetUi.Text,f);
                }
                y += h;
            }
        }
    }

    // ---------- the window ----------

    // Panel that composes its children off-screen and presents them once, so moving it while scrolling doesn't flicker.
    sealed class SmoothPanel : Panel
    {
        public SmoothPanel() { DoubleBuffered = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // One opaque sheet avoids caustic seams at child HWND boundaries.
            base.OnPaintBackground(e);
        }
    }

    // While the page glides, a bitmap snapshot of it is blitted instead of moving hundreds of child controls
    // (which re-laid-out and repainted every frame and left artifacts on pages with many toggles).
    sealed class SnapView : Control
    {
        public Bitmap Bmp; public int Off;
        public SnapView() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            // The glass sheet is translucent, so the captured page bitmap still has transparent
            // pixels between the cards. This control is opaque and GDI shows those pixels as black;
            // fill with the page colour first so a wheel glide never flashes a black background.
            e.Graphics.Clear(SetUi.Content);
            if (Bmp != null) e.Graphics.DrawImageUnscaled(Bmp, 0, -Off);
            SettingsForm.SnapPaintCost(sw.Elapsed.TotalMilliseconds);
        }
        protected override void Dispose(bool d) { if (d && Bmp != null) { Bmp.Dispose(); Bmp = null; } base.Dispose(d); }
    }

    // 1.6.24: slim overlay scroll thumb for the settings viewport. macOS hides these behind a
    // fade; Windows users expect to see that the page continues, so it stays visible while the
    // page is taller than the window and can be dragged as well as wheeled.
    sealed class ScrollThin : Control
    {
        public Func<int> GetMax, GetOffset;
        public Action<int> SetOffset;
        int dragAt = -1, dragStart;

        public ScrollThin()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        static GraphicsPath Pill(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        int Track { get { return Math.Max(1, Height - 8); } }

        int ThumbH()
        {
            int max = GetMax == null ? 0 : GetMax();
            if (max <= 0) return 0;
            int track = Track;
            long total = (long)max + Math.Max(1, Height);
            int h = (int)((long)track * Math.Max(1, Height) / total);
            return Math.Max(44, Math.Min(track, h));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int max = GetMax == null ? 0 : GetMax();
            if (max <= 0) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int track = Track, th = ThumbH();
            int travel = Math.Max(1, track - th);
            int off = GetOffset == null ? 0 : GetOffset();
            if (off < 0) off = 0; if (off > max) off = max;
            int top = 4 + (int)((long)travel * off / max);
            using (var p = Pill(new RectangleF(Width - 10, 4, 4, track), 2f))
            using (var b = new SolidBrush(Color.FromArgb(26, SetUi.Text))) g.FillPath(b, p);
            using (var p = Pill(new RectangleF(Width - 11, top, 6, th), 3f))
            using (var b = new SolidBrush(Color.FromArgb(135, SetUi.Text))) g.FillPath(b, p);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (GetMax == null || GetMax() <= 0) return;
            dragAt = e.Y; dragStart = GetOffset == null ? 0 : GetOffset();
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragAt < 0 || SetOffset == null) return;
            int max = GetMax == null ? 0 : GetMax();
            int travel = Math.Max(1, Track - ThumbH());
            int v = dragStart + (int)((long)(e.Y - dragAt) * max / travel);
            if (v < 0) v = 0; if (v > max) v = max;
            SetOffset(v);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragAt = -1; Capture = false;
            base.OnMouseUp(e);
        }
    }
}
