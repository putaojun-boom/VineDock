// VineDock settings window: a dark, macOS "System Settings"-style page (sidebar + grouped rows).
//
// Launcher options are stored as "@key value" lines in dock.txt (the same file the dock reads), so changes made here
// are picked up by the running dock (the taskbar option applies at once) and by the next start (the rest).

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
    // ---------- dock.txt directives ----------

    static class SetCfg
    {
        static readonly object gate = new object();

        static bool IsKey(string line, string key)
        {
            string t = line.Trim();
            if (!t.StartsWith("@")) return false;
            t = t.Substring(1);
            if (!t.StartsWith(key, StringComparison.OrdinalIgnoreCase)) return false;
            if (t.Length == key.Length) return true;
            char c = t[key.Length];
            return c == ' ' || c == '=' || c == '\t';
        }

        // Read a single snapshot per settings revision, including during theme changes.
        static string[] directives;
        static readonly object memoGate = new object();
        static readonly Dictionary<string, string> memo = new Dictionary<string, string>();
        static long memoTicks = -1, memoLen = -1; static int memoAt;
        public static void ReplaceConfig(string data)
        {
            lock(gate) {
                ConfigFile.SaveText(AppPaths.Config, data);
                ForgetMemo();
            }
        }
        internal static void ForgetMemo() { lock (memoGate) { memo.Clear(); directives=null; memoTicks = -1; memoLen = -1; } }

        public static string Get(string key)
        {
            try
            {
                lock(memoGate)
                {
                    int now=Environment.TickCount;
                    if(directives==null || unchecked((uint)(now-memoAt))>=100){
                        var fi=new FileInfo(AppPaths.Config);
                        if(!fi.Exists){ForgetMemo();return null;}
                        long ticks=fi.LastWriteTimeUtc.Ticks,len=fi.Length;
                        if(directives==null || ticks!=memoTicks || len!=memoLen){
                            directives=File.ReadAllLines(fi.FullName)
                                .Where(line=>line.TrimStart().StartsWith("@",StringComparison.Ordinal)).ToArray();
                            memo.Clear();
                            memoTicks=ticks;
                            memoLen=len;
                        }
                        memoAt=now;
                    }
                    string found;
                    if(memo.TryGetValue(key,out found))return found;
                    foreach(string raw in directives){
                        if(!IsKey(raw,key))continue;
                        // Only a leading '=' separates key and value. Embedded '=' characters
                        // belong to the payload (Base64 padding, URLs, file names).
                        string t=raw.Trim().Substring(1+key.Length).TrimStart();
                        found=t.StartsWith("=",StringComparison.Ordinal)?t.Substring(1).TrimStart():t;
                    }
                    memo[key]=found;
                    return found;
                }
            }
            catch { return null; }
        }

        public static bool GetBool(string key, bool def)
        {
            string v = Get(key);
            if (v == null) return def;
            v = v.ToLowerInvariant();
            return !(v == "off" || v == "false" || v == "no" || v == "0");
        }

        internal static string[] MergeOptions(IEnumerable<string> source, IDictionary<string,string> values)
        {
            var result=new List<string>();
            foreach(var kv in values) {
                if(string.IsNullOrEmpty(kv.Key) || kv.Key.Any(ch=>!char.IsLetterOrDigit(ch) && ch!='-') ||
                   (kv.Value!=null && kv.Value.IndexOfAny(new[]{(char)10,(char)13,(char)0})>=0)) throw new InvalidDataException();
                if(!string.IsNullOrEmpty(kv.Value)) result.Add("@"+kv.Key+" "+kv.Value);
            }
            foreach(string line in source)
                if(!values.Keys.Any(key=>IsKey(line,key))) result.Add(line);
            return result.ToArray();
        }
        // The island and Settings can live in separate processes. Check the current file
        // inside the same critical section used by both timer writers.
        internal static bool StoreFocus(IDictionary<string,string> values,long expectedEnd){
            using(var mutex=new System.Threading.Mutex(false,@"Local\VineDock.FocusClock")){
                try{if(!mutex.WaitOne(120))throw new IOException("计时设置正在写入");}
                catch(System.Threading.AbandonedMutexException){ /* acquired after owner exit */ }
                try{
                    lock(gate){
                        var lines=File.Exists(AppPaths.Config)?File.ReadAllLines(AppPaths.Config):new string[0];
                        if(expectedEnd>0){
                            string current=lines.LastOrDefault(line=>IsKey(line,"focus-end"));
                            long saved;
                            if(current==null || !long.TryParse(current.Trim().Substring(10).TrimStart(' ','\t','='),out saved) || saved!=expectedEnd){
                                ForgetMemo();
                                return false;
                            }
                        }
                        ConfigFile.Save(AppPaths.Config,MergeOptions(lines,values));
                        ForgetMemo();
                        return true;
                    }
                }finally{mutex.ReleaseMutex();}
            }
        }
        internal static void StoreOptions(IDictionary<string,string> values)
        {
            lock(gate) {
                var lines=File.Exists(AppPaths.Config)?File.ReadAllLines(AppPaths.Config):new string[0];
                ConfigFile.Save(AppPaths.Config,MergeOptions(lines,values));
                ForgetMemo();
            }
        }
        public static void SetBool(string key, bool on) { Set(key, on ? "on" : "off", false); }

        // value == null removes the line. useEquals writes "@key = value", otherwise "@key value".
        public static void Set(string key, string value, bool useEquals)
        {
            lock (gate)
            {
                try
                {
                    List<string> lines = File.Exists(AppPaths.Config) ? File.ReadAllLines(AppPaths.Config).ToList() : new List<string>();
                    string newLine = value == null ? null : (useEquals ? "@" + key + " = " + value : "@" + key + " " + value);

                    int first = -1;
                    for (int i = lines.Count - 1; i >= 0; i--)
                    {
                        if (!IsKey(lines[i], key)) continue;
                        lines.RemoveAt(i);
                        first = i;
                    }
                    if (newLine != null)
                    {
                        if (first < 0)
                        {
                            // Before the first pin, after the leading comments and options.
                            first = lines.Count;
                            for (int i = 0; i < lines.Count; i++)
                            {
                                string t = lines[i].Trim();
                                if (t.Length == 0 || t.StartsWith("#") || t.StartsWith("@")) continue;
                                first = i;
                                break;
                            }
                        }
                        lines.Insert(first, newLine);
                    }
                    ConfigFile.Save(AppPaths.Config, lines.ToArray());
                    ForgetMemo();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Zh.F("Could not save settings:\n{0}", ex.Message), Brand.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }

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

        public static void UpdateFontScale(Screen scr)
        {
            try
            {
                Screen s = scr ?? Screen.PrimaryScreen;
                FontScale = Dpi.UiTextScale(s);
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
            widgetW = w.Width;
            Controls.Add(w);
            Fit(Width);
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

            LayoutRows();
            return r;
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

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { drag = true; Capture = true; Pick(e.X); } }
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
        readonly VineWidget.ThemePalette[] Choices = CuratedThemes();
        static VineWidget.ThemePalette[] CuratedThemes()
        {
            string current=SetUi.ThemeId=="snow"?"paper":SetUi.ThemeId;
            string[] ids = { "glass", "midnight", "mist-day", "mist-night", "paper", "invisible" };
            var list = new System.Collections.Generic.List<VineWidget.ThemePalette>();
            foreach (string id in ids) list.Add(VineWidget.Themes.Get(id));
            if (Array.IndexOf(ids, current) < 0) list.Add(VineWidget.Themes.Get(current));
            return list.ToArray();
        }
        static Font CardNameFont { get { return SetFont.Text(10f,Weight.Semibold); } }
        public string Selected;
        public Action<string> Picked,Preview;
        int hover=-1,keyIndex=-1;
        readonly Dictionary<string,Bitmap> tiles=new Dictionary<string,Bitmap>();
        public SetThemePicker(){
            SetStyle(ControlStyles.Selectable|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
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

    sealed class SettingsForm : Form, IMessageFilter
    {
        const int W = 1560, H = 1060, SideW = 300, TopH = 64, Grip = 0;
        // Block-scaled versions of the two shell measurements. K == 1 keeps the design size exactly.
        static int SW { get { return SetMetrics.S(SideW); } }
        static int TH { get { return SetMetrics.S(TopH); } }
        const int OuterMargin = 44;

        static SettingsForm instance;
        bool lastSystemDark;

        public static void ShowSettings(string page = null)
        {
            try { ShowSettingsCore(page); }
            catch (Exception ex)
            {
                Program.Log("ShowSettings failed: " + ex);
                try { if (instance != null && !instance.IsDisposed) instance.Dispose(); } catch { }
                instance = null;
                try { MessageBox.Show(Zh.F("VineDock Settings could not open: {0}\r\nDetails are in dock.log. The dock keeps running.", ex.Message), Brand.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning); } catch { }
            }
        }

        public static void CloseForTest() { try { if (instance != null && !instance.IsDisposed) instance.Close(); } catch (Exception ex) { Program.Log(ex); } }

        // Build the Settings surface in an isolated process and draw it to a PNG for visual checks.
        public static int Shot(string path, string page, int width = 0)
        {
            try
            {
                var f = new SettingsForm();
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(20, 20);
                f.ClientSize = new Size(width > 0 ? width : W, Math.Min(H, Math.Max(480, Screen.PrimaryScreen.WorkingArea.Height - 40)));
                f.ForceBlockScale();
                f.CreateControl();
                string pageName = string.IsNullOrEmpty(page) ? "general" : page;
                int subPage = 0;
                int colon = pageName.IndexOf(':');
                if (colon > 0)
                {
                    int.TryParse(pageName.Substring(colon + 1), out subPage);
                    pageName = pageName.Substring(0, colon);
                }
                if (string.Equals(pageName, "widgets", StringComparison.OrdinalIgnoreCase))
                    VineWidget.WidgetSettingsPanel.OpenTab = Math.Max(0, Math.Min(3, subPage));
                f.GoTo(pageName, true);
                f.Show();
                Application.DoEvents();
                Application.DoEvents();
                f.Update();
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
                f.Dispose();
                return 0;
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(path + ".error.txt", ex.ToString()); } catch { }
                return 1;
            }
        }

        static void ShowSettingsCore(string page)
        {
            Program.Log("SET new"); Program.Mark = "SET new"; if (instance == null || instance.IsDisposed) instance = new SettingsForm(); Program.Log("SET ctor done");
            if (instance.Visible) { if (page != null) instance.GoTo(page, true); instance.WindowState = FormWindowState.Normal; KeepOnScreen(instance); instance.Activate(); return; }
            // 1.0.4: every show-ready step runs while the window is still invisible and natively
            // layered at alpha 0: final monitor metrics, final ClientSize/K, final page layout,
            // final centered Bounds, then handle creation on that monitor. WinForms auto-scaling
            // is disabled (AutoScaleMode.None), so no 96-DPI / small-font frame can appear between
            // handle creation and the 180ms fade. `SetVisibleCore` re-asserts alpha 0 right before
            // the window becomes visible, and Refresh paints the final content while transparent.
            instance.holdTransparentUntilFade = true;
            instance.firstShowPending = true;
            instance.Opacity = 0;
            instance.StartPosition = FormStartPosition.Manual;
            Screen target = Screen.FromPoint(Cursor.Position);
            SetUi.UpdateFontScale(target);
            Rectangle av = instance.Avail(target);
            int wishW = Math.Min(W, Math.Max(720, av.Width - 40));
            int wishH = Math.Min(H, Math.Max(480, av.Height - 40));
            instance.SuspendLayout();
            try
            {
                instance.ClientSize = new Size(wishW, wishH);
                instance.ForceBlockScale();
                instance.search.Font = SetFont.Body();
                instance.side.Invalidate(true);
                // 1.0.9: always build the page at the final ClientSize/FontScale/K. The constructor
                // builds the default page at its preliminary size; page == null (dock/top bar/shortcut)
                // must rebuild it too, otherwise its rows/fonts keep the pre-show metrics.
                string pageKey = page != null ? page : instance.current;
                instance.GoTo(pageKey, page != null);
                instance.Bounds = new Rectangle(
                    av.Left + (av.Width - instance.Width) / 2,
                    av.Top + (av.Height - instance.Height) / 2,
                    instance.Width, instance.Height);
                instance.PerformLayout();
                Program.Log("SET bounds"); instance.CreateControl(); Program.Log("SET created");
                instance.EnsureLayeredZero();
                // 1.0.9: handle creation can still change the client box or monitor DPI. Re-sync
                // both K and FontScale (and rebuild the page if either moved) while still hidden.
                instance.SyncShowMetrics();
                instance.PerformLayout(); Program.Log("SET layout");
            }
            finally { instance.ResumeLayout(false); }
            instance.PerformLayout();
            instance.EnsureLayeredZero();
            var f = instance;
            Point home = f.Location;
            // Start the fade at its final downward-offset position before the window becomes visible,
            // so no post-Show Location jump can expose an intermediate frame.
            f.Location = new Point(home.X, home.Y + 10);
            f.Show(); Program.Log("SET shown");
            f.WindowState = FormWindowState.Normal;
            f.EnsureLayeredZero();
            // 1.0.9: Show can settle the final client box/DPI and arm the 160ms resize debounce;
            // sync again and drop that timer while alpha is still 0, before the first visible frame.
            f.SyncShowMetrics();
            // Paint the final layout once while still fully transparent; the first frame that can
            // ever receive alpha > 0 is already the finished page at the final scale.
            f.Refresh();
            f.Update();
            f.Activate();
            f.holdTransparentUntilFade = false;
            var sw = Stopwatch.StartNew();
            var t = new FrameTimer(f);
            t.Tick += (s, e) =>
            {
                if (f.IsDisposed || f.WindowState != FormWindowState.Normal) { t.Dispose(); if (!f.IsDisposed) f.Opacity = 1; return; }
                double k = Math.Min(1.0, sw.ElapsedMilliseconds / 180.0), ease = 1 - Math.Pow(1 - k, 3);
                f.Opacity = ease;
                f.Location = new Point(home.X, home.Y + (int)Math.Round(10 * (1 - ease)));
                if (k >= 1.0) t.Dispose();
            };
            t.Start();
        }

        // A window remembered partly off-screen hides the sidebar/title and looks like missing text.
        // Bring it fully back into the current monitor's work area before showing it again.
        static void KeepOnScreen(SettingsForm f)
        {
            Rectangle av = f.Avail(Screen.FromControl(f));
            int w = Math.Min(f.Width, av.Width), h = Math.Min(f.Height, av.Height);
            int x = Math.Max(av.Left, Math.Min(f.Left, av.Right - w));
            int y = Math.Max(av.Top, Math.Min(f.Top, av.Bottom - h));
            if (x != f.Left || y != f.Top || w != f.Width || h != f.Height)
                f.Bounds = new Rectangle(x, y, w, h);
        }

        bool fadingOut, fadedOut;

        // Fade out (~160ms) before really closing; timer is disposed afterwards.
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // 1.0.6: auto-install runs after the download finishes; keep the settings window alive while downloading.
            if (updateDownloading && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                SetStatus("正在下载更新，下载完成后将自动安装");
                return;
            }
            if (!fadedOut && Visible && WindowState == FormWindowState.Normal && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                if (fadingOut) return;
                fadingOut = true;
                double start = Opacity;
                var sw = Stopwatch.StartNew();
                var t = new FrameTimer(this);
                t.Tick += (s, ev) =>
                {
                    double k = Math.Min(1.0, sw.ElapsedMilliseconds / 160.0);
                    if (IsDisposed) { t.Dispose(); return; }
                    Opacity = start * (1 - k);
                    if (k >= 1.0) { t.Dispose(); fadedOut = true; Close(); }
                };
                t.Start();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            // Settings owns the largest transient bitmaps in the app; release them before returning to idle.
            MemTrim.Now(true);
            MemTrim.TrimWorkingSet();
        }

        readonly SetSide side = new SetSide();
        readonly Panel viewport = new SmoothPanel();
        readonly Panel body = new SmoothPanel();
        // 1.6.24: a slim, always-visible scroll thumb. The wheel already scrolled, but nothing on
        // screen said so once the window was smaller than the page; this makes it obvious (and
        // draggable) instead of silently clipping the bottom of the page.
        readonly ScrollThin scrollBar = new ScrollThin();
        readonly TextBox search = new TextBox();
        readonly Panel searchHost = new Panel();
        readonly List<Control> flow = new List<Control>();
        // The embedded widgets page owns its own scroll range. SettingsForm's
        // application message filter must route wheel input here before page scroll.
        VineWidget.WidgetSettingsPanel widgetPanel;
        readonly List<string> history = new List<string>();
        int historyAt = -1;
        int scroll;
        string current = "general";
        bool searchPlaceholder = true;
        // 1.0.3 online update state (kept while the Settings window is open, never polled).
        bool updateChecking, updateDownloading, updateChecked;
        string updateError, updateLatestVersion, updateReadyPath;
        OnlineUpdate.ReleaseInfo updateRelease;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")] static extern int GetWindowLong32(IntPtr h, int idx);
        [DllImport("user32.dll", EntryPoint = "SetWindowLong")] static extern int SetWindowLong32(IntPtr h, int idx, int val);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        const int GWL_EXSTYLE = -20;
        const int WS_EX_LAYERED = 0x00080000;
        const uint LWA_ALPHA = 0x2;
        bool holdTransparentUntilFade;
        bool firstShowPending = true;

        // 1.0.4: guarantee the native window is layered at alpha 0 before it is ever shown,
        // independent of when Form.Opacity happened to be pushed into the handle.
        void EnsureLayeredZero()
        {
            if (!IsHandleCreated) return;
            try
            {
                int ex = GetWindowLong32(Handle, GWL_EXSTYLE);
                if ((ex & WS_EX_LAYERED) == 0) SetWindowLong32(Handle, GWL_EXSTYLE, ex | WS_EX_LAYERED);
                SetLayeredWindowAttributes(Handle, 0, 0, LWA_ALPHA);
            }
            catch { }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (value && holdTransparentUntilFade && firstShowPending)
            {
                firstShowPending = false;
                if (!IsHandleCreated) CreateControl();
                Opacity = 0;
                EnsureLayeredZero();
            }
            base.SetVisibleCore(value);
        }

        public SettingsForm()
        {
            Program.Mark = "SET apply-theme"; SetUi.Apply(SetUi.ThemeSetting()); SetUi.UpdateFontScale(Screen.FromPoint(Cursor.Position)); Program.Mark = "SET form-props";
            // 1.0.4: everything inside Settings is laid out explicitly from SetMetrics.K and
            // Dpi.UiTextScale. Turn off WinForms' own font/DPI auto-scaling so handle creation
            // can never rescale the form or its children after the final layout was built.
            AutoScaleMode = AutoScaleMode.None;
            lastSystemDark = SetUi.WantDark();
            string appVer = typeof(SettingsForm).Assembly.GetName().Version.ToString(3);

            Text = Zh.T("VineDock Settings") + "  " + appVer;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true; MinimizeBox = true;
            try { Icon = DockForm.LogoIcon(); ShowIcon = true; } catch { }
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            TopMost = false; // the music island is topmost; keeping Settings non-topmost keeps the island fully visible while previewing themes
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = SetUi.Content;
            int h = Math.Min(H, Screen.PrimaryScreen.WorkingArea.Height - 40);
            ClientSize = new Size(W, h);
            ForceBlockScale();
            MinimumSize = new Size(492, 330);

            // Sidebar

            side.Picked += key => GoTo(key, true);
            Program.Mark = "SET sidebar-items"; AddSidebarItems(); Program.Mark = "SET sidebar-added";
            Controls.Add(side);

            searchHost.BackColor = SetUi.Side;
            searchHost.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = SetUi.Round(new RectangleF(0.5f, 0.5f, searchHost.Width - 1, searchHost.Height - 1), 16.5f))
                {
                    using (var b = new SolidBrush(SetUi.SearchFill)) e.Graphics.FillPath(b, path);
                    using (var p = new Pen(SetUi.SearchLine)) e.Graphics.DrawPath(p, path);
                    float cy=searchHost.Height/2f;
                    using(var pen=new Pen(SetUi.Dim,1.6f)) {
                        e.Graphics.DrawEllipse(pen,12,cy-6,10,10);
                        e.Graphics.DrawLine(pen,21,cy+3,25,cy+7);
                    }
                }
            };
            search.BorderStyle = BorderStyle.None;
            search.BackColor = SetUi.SearchFill;
            search.ForeColor = SetUi.Dim;
            Program.Mark = "SET search-font"; search.Font = SetFont.Body(); Program.Mark = "SET search-done";
            search.Text = Zh.T("Search");
            ShellLayout();
            search.Top = (searchHost.Height - search.Height) / 2 + 1;
            search.GotFocus += (s, e) => { if (searchPlaceholder) { search.Text = ""; search.ForeColor = SetUi.Text; searchPlaceholder = false; } };
            search.LostFocus += (s, e) => { if (search.Text.Length == 0) { searchPlaceholder = true; search.Text = Zh.T("Search"); search.ForeColor = SetUi.Dim; } };
            search.TextChanged += (s, e) => { if (!searchPlaceholder) side.Filter(search.Text); };
            search.KeyDown+=(sender,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;side.PickFirst();}else if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;search.Clear();}};
            searchHost.Controls.Add(search);
            Controls.Add(searchHost);

            // Content
            viewport.SetBounds(SW, TH, Math.Max(200, Width - SW - Grip), h - TH - Grip);
            viewport.BackColor = SetUi.Content;
            body.BackColor = SetUi.Content;
            viewport.Controls.Add(body);
            viewport.Resize += (s, e) => Relayout();
            viewport.MouseWheel += (s, e) => { if (Visible) Wheel(e.Delta); };
            body.MouseWheel += (s, e) => { if (Visible) Wheel(e.Delta); };
            Controls.Add(viewport);

            // Slim scroll thumb over the viewport's right edge (only when the page is taller).
            scrollBar.GetMax = delegate { return Math.Max(0, body.Height - viewport.Height); };
            scrollBar.GetOffset = delegate { return scroll; };
            scrollBar.SetOffset = delegate (int v)
            {
                scrollTarget = v; scroll = v; scrollF = v;
                if (vsync != null) vsync.Sleep();
                ApplyScroll();
            };
            scrollBar.Visible = false;
            Controls.Add(scrollBar);
            scrollBar.BringToFront();

            history.Add("general");
            historyAt = 0;

            Program.Log("SET ctor-build"); BuildPage("general"); Program.Log("SET ctor-built");

            captureTimer.Tick += (s, e) => CancelCapture();
            Application.AddMessageFilter(this);
            FormClosed += (s, e) => { CancelCapture(); captureTimer.Dispose(); Application.RemoveMessageFilter(this); };
        }

        // PMv2: moving the window to a monitor with another scale factor must refresh the
        // type scale and the cached sidebar bitmap. Nothing here looks at screen resolution.
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            try
            {
                SetUi.UpdateFontScale(Screen.FromControl(this));
                search.Font = SetFont.Body();
                side.Invalidate(true);
                ForceBlockScale();
                GoTo(current, false);
                Invalidate(true);
            }
            catch (Exception ex) { Program.Log("SET dpi-change: " + ex.Message); }
        }

        // Fallback for environments where the application message filter does not see
        // WM_MOUSEWHEEL (for example when a child control owns focus). The filter still
        // handles the pointer-over-sidebar case and marks the message handled.
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Visible)
            {
                Wheel(e.Delta);
                return;
            }
            base.OnMouseWheel(e);
        }

        void AddSidebarItems()
        {
            side.All.Add(new SetSide.Item {Key="general",Name="通用",Glyph="\uE713",Keywords="登录 启动 桌面图标 快捷键 热键 冲突 占用 游戏模式 专注 全屏 模式 联网 歌词 图标 搜索"});
            side.All.Add(new SetSide.Item {Key="appearance",Name="外观",Glyph="\uE790",Keywords="主题 壁纸 玻璃 字体 圆角 日夜 颜色 模糊 场景 预览"});
            side.All.Add(new SetSide.Item {Divider=true});
            side.All.Add(new SetSide.Item {Key="menubar",Name="菜单栏",Glyph="\uE9E9",Keywords="状态 网速 内存 CPU 排列"});
            side.All.Add(new SetSide.Item {Key="controls",Name="控制中心",Glyph="\uE9F5",Keywords="截屏 截图 录屏 热点 快捷按钮"});
            side.All.Add(new SetSide.Item {Key="dock",Name="程序坞",Glyph="\uE7F4",Keywords="Dock 屏幕 显示器 放大 大小 图标 任务栏 锁定 布局 保存 桌面整理"});
            side.All.Add(new SetSide.Item {Key="launchpad",Name="启动台",Glyph="\uE80F",Keywords="排序 显示方式 网格"});
            side.All.Add(new SetSide.Item {Key="island",Name="灵动岛",Glyph="\uE768",Keywords="电量 音量 蓝牙 传输 倒计时 专注 歌词 音乐 日程 提醒 暂存 文件 下载"});
            side.All.Add(new SetSide.Item {Key="widgets",Name="小组件",Glyph="\uECA5",Keywords="时钟 日历 文件夹"});
            side.All.Add(new SetSide.Item {Divider=true});
            side.All.Add(new SetSide.Item {Key="backup",Name="备份与关于",Glyph="\uE895",Keywords="恢复 导出 导入 配置 版本 日志 诊断 布局 预览 脱敏 隐私 自检 修复"});

            side.Filter("");
        }

        // ----- navigation -----

        public void GoTo(string key, bool record)
        {
            if (key=="version") key="backup";
            if(key=="keys" || key=="performance") key="general";
            key=side.Group(key).Key;

            if (record)
            {
                while (history.Count > historyAt + 1) history.RemoveAt(history.Count - 1);
                if (history[historyAt] != key) { history.Add(key); historyAt = history.Count - 1; }
            }

            Bitmap from = null, to = null;
            bool fade = !Motion.Reduced && IsHandleCreated && Visible && viewport.Width > 0 && viewport.Height > 0 && key != current;
            if (fade)
            {
                try { from = new Bitmap(viewport.Width, viewport.Height); viewport.DrawToBitmap(from, new Rectangle(0, 0, from.Width, from.Height)); }
                catch { if (from != null) from.Dispose(); from = null; fade = false; }
            }
            if (fadeCover != null) { Controls.Remove(fadeCover); fadeCover.Dispose(); fadeCover = null; }
            if (fade) SendMessage(viewport.Handle,0x000B,IntPtr.Zero,IntPtr.Zero);
            try { BuildPage(key); }
            catch { if(from!=null)from.Dispose(); throw; }
            finally { if(fade) SendMessage(viewport.Handle,0x000B,(IntPtr)1,IntPtr.Zero); }
            if (fade)
            {
                try { to = new Bitmap(viewport.Width, viewport.Height); viewport.DrawToBitmap(to, new Rectangle(0, 0, to.Width, to.Height)); }
                catch { if (to != null) to.Dispose(); to = null; }
            }
            if (fade && from != null && to != null) StartFade(from, to);
            else { if (from != null) from.Dispose(); if (to != null) to.Dispose(); viewport.Invalidate(true); }
            Invalidate(new Rectangle(SW, 0, Width - SW, TH));
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        Control fadeCover;

        // Clean cross-fade between category pages: old and new pages are snapshotted and blended on a cover; no layout is animated.
        void StartFade(Bitmap from, Bitmap to)
        {
            var cover = new FadeCover(from, to) { Bounds = viewport.Bounds };
            fadeCover = cover;
            Controls.Add(cover);
            cover.BringToFront();
            var t = new FrameTimer(this);
            var sw = Stopwatch.StartNew();
            t.Tick += (s, e) =>
            {
                if (cover.IsDisposed) { t.Dispose(); return; }
                double k = Math.Min(1.0, sw.ElapsedMilliseconds / 160.0);
                cover.Alpha = (float)(1 - Math.Pow(1 - k, 2));
                cover.Invalidate();
                if (k >= 1.0)
                {
                    t.Dispose();
                    if (fadeCover == cover) fadeCover = null;
                    Controls.Remove(cover); cover.Dispose();
                    viewport.Invalidate(true);
                }
            };
            t.Start();
        }

        sealed class FadeCover : Control
        {
            readonly Bitmap a, b; public float Alpha;
            public FadeCover(Bitmap from, Bitmap to)
            {
                a = from; b = to;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.DrawImageUnscaled(a, 0, 0);
                using (var ia = new System.Drawing.Imaging.ImageAttributes())
                {
                    ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Alpha });
                    g.DrawImage(b, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, ia);
                }
            }
            protected override void Dispose(bool d) { if (d) { a.Dispose(); b.Dispose(); } base.Dispose(d); }
        }

        string TitleOf(string key)
        {

            return side.Group(key).Name;
        }

        // ----- window chrome -----

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(SetUi.Side)) g.FillRectangle(b, 0, 0, SW, Height);

        // back / forward pill
            var pill = new RectangleF(SW + SetMetrics.S(14), SetMetrics.S(17), SetMetrics.S(58), SetMetrics.S(28));
            using (var path = SetUi.Round(pill, 13))
            {
                using (var b = new SolidBrush(SetUi.PillFill)) g.FillPath(b, path);
                using (var p = new Pen(SetUi.PillLine)) g.DrawPath(p, path);
            }
            Color backC = historyAt > 0 ? SetUi.Text : SetUi.NavDim;
            Color fwdC = historyAt < history.Count - 1 ? SetUi.Text : SetUi.NavDim;
            using (var p = new Pen(backC, 1.8f)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; g.DrawLines(p, new[] { new PointF(SW + SetMetrics.S(31), SetMetrics.F(24.5f)), new PointF(SW + SetMetrics.S(26), SetMetrics.S(31)), new PointF(SW + SetMetrics.S(31), SetMetrics.F(37.5f)) }); }
            using (var p = new Pen(fwdC, 1.8f)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; using (var sp = new Pen(SetUi.PillLine)) g.DrawLine(sp, SW + SetMetrics.S(43), SetMetrics.S(23), SW + SetMetrics.S(43), SetMetrics.S(39)); g.DrawLines(p, new[] { new PointF(SW + SetMetrics.S(55), SetMetrics.F(24.5f)), new PointF(SW + SetMetrics.S(60), SetMetrics.S(31)), new PointF(SW + SetMetrics.S(55), SetMetrics.F(37.5f)) }); }

            SetText.DrawText(g, TitleOf(side.Selected), SetFont.Title(), new Rectangle(SW + SetMetrics.S(90), 0, Math.Max(0, Width - SW - SetMetrics.S(104)), TH), SetUi.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.X >= SW + SetMetrics.S(14) && e.X < SW + SetMetrics.S(72) && e.Y >= SetMetrics.S(17) && e.Y < SetMetrics.S(45))
            {
                if (e.X < SW + SetMetrics.S(43) && historyAt > 0) { historyAt--; GoTo(history[historyAt], false); }
                else if (e.X >= SW + SetMetrics.S(43) && historyAt < history.Count - 1) { historyAt++; GoTo(history[historyAt], false); }
                return;
            }
            if (e.Y < TH)
            {
                ReleaseCapture();
                SendMessage(Handle, 0xA1, 2, 0);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyBackdrop();
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        void ApplyBackdrop()
        {
            if (!IsHandleCreated) return;
            Blur.Disable(Handle); // opaque charcoal like System Settings
            int dark = SetUi.WantDark() ? 1 : 0; // DWMWA_USE_IMMERSIVE_DARK_MODE: caption follows the theme
            try
            {
                DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
                int cap = SetUi.Content.R | (SetUi.Content.G << 8) | (SetUi.Content.B << 16); // COLORREF: caption + border blend with the page
                int txt = SetUi.Text.R | (SetUi.Text.G << 8) | (SetUi.Text.B << 16);
                DwmSetWindowAttribute(Handle, 35, ref cap, sizeof(int)); // DWMWA_CAPTION_COLOR
                DwmSetWindowAttribute(Handle, 34, ref cap, sizeof(int)); // DWMWA_BORDER_COLOR
                DwmSetWindowAttribute(Handle, 36, ref txt, sizeof(int)); // DWMWA_TEXT_COLOR
            }
            catch { }
        }

        public void ApplyTheme(string theme)
        {
            SetUi.Apply(theme);
            BackColor = SetUi.Content;
            searchHost.BackColor = SetUi.Side;
            search.BackColor = SetUi.SearchFill;
            search.ForeColor = searchPlaceholder ? SetUi.Dim : SetUi.Text;
            side.BackColor = SetUi.Side;
            viewport.BackColor = SetUi.Content;
            body.BackColor = SetUi.Content;
            ApplyBackdrop();
            BuildPage(current);
            searchHost.Invalidate();
            side.Invalidate();
            Invalidate(true);
        }

        public static void ReapplyTheme()
        {
            bool wasLight = Theme.Light;
            Theme.Refresh();
            IslandForm.SyncAppearance();
            if (wasLight != Theme.Light)
            {
                try { WindowTheme.ThemeChanged(); } catch { }
                try
                {
                    if (DockForm.Instance != null)
                    {
                        IconPack.Reset();
                        MissionControl.ResetIcons();
                        DockForm.Instance.RefreshIcons();
                    }
                }
                catch { }
            }
            if (instance != null && !instance.IsDisposed && instance.IsHandleCreated)
                instance.BeginInvoke((Action)(() => instance.ApplyTheme(SetUi.ThemeSetting()))); // after the clicked row's handler returns
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (side == null || viewport == null || searchHost==null || search==null || Width < 100) return;
            ShellLayout();
            if (Visible) ScheduleBlock();
            Invalidate();
        }

        // 1.6.25: the Settings surface shrinks and grows as one block. K follows the smaller of the two
        // axis ratios, so a narrow window scales down the type, the rows and the cards by the same
        // amount instead of clipping the bottom of the page. Rebuilding is debounced because every
        // rebuild re-creates the page's rows at the new pitch.
        Timer blockTimer;
        void ScheduleBlock()
        {
            if (blockTimer == null)
            {
                blockTimer = new Timer { Interval = 160 };
                blockTimer.Tick += (s, e) => { blockTimer.Stop(); ApplyBlock(true); };
            }
            blockTimer.Stop();
            blockTimer.Start();
        }

        float BlockFor(int cw, int ch)
        {
            float k = Math.Min((float)Math.Max(1, cw) / W, (float)Math.Max(1, ch) / H);
            if (k < 0.68f) k = 0.68f;   // 9pt copy stays legible; below this the page scrolls instead
            if (k > 1f) k = 1f;        // 4K design is the ceiling: the block only shrinks, never blows up
            return k;
        }

        // Sets K without touching the page — used before a page is built (headless shots, first show).
        public void ForceBlockScale()
        {
            SetMetrics.K = BlockFor(ClientSize.Width, ClientSize.Height);
            ShellLayout();
        }

        // 1.0.9: K, FontScale and the built page must describe the same final client box before
        // the first visible frame. Rebuild only when the show pipeline changed either value and
        // cancel any resize debounce that was armed while the window was still hidden.
        void SyncShowMetrics()
        {
            float oldFont = SetUi.FontScale;
            float oldK = SetMetrics.K;
            SetUi.UpdateFontScale(IsHandleCreated ? Screen.FromControl(this) : Screen.FromPoint(Cursor.Position));
            float newK = BlockFor(ClientSize.Width, ClientSize.Height);
            bool fontChanged = Math.Abs(SetUi.FontScale - oldFont) >= 0.0001f;
            bool kChanged = Math.Abs(newK - oldK) >= 0.0001f;
            if (kChanged) { SetMetrics.K = newK; ShellLayout(); }
            if (fontChanged || kChanged)
            {
                search.Font = SetFont.Body();
                side.Invalidate(true);
                GoTo(current, false);
                Invalidate(true);
            }
            if (blockTimer != null) blockTimer.Stop();
        }

        // The two shell panes derive from K and the client size; every path that changes either one
        // must come through here, otherwise the sidebar keeps an old width and the content pane runs
        // past the window edge.
        void ShellLayout()
        {
            if (side == null || viewport == null || searchHost==null || search==null || Width < 100) return;
            int searchHeight=Math.Max(search.PreferredHeight+8,SetMetrics.S(40));
            searchHost.SetBounds(SetMetrics.S(14),SetMetrics.S(14),SW-SetMetrics.S(28),searchHeight);
            search.SetBounds(34,(searchHeight-search.PreferredHeight)/2,Math.Max(40,searchHost.Width-50),search.PreferredHeight);
            int top=searchHost.Bottom+SetMetrics.S(12);
            side.SetBounds(Grip,top,SW-Grip,Math.Max(1,ClientSize.Height-top-Grip));
            viewport.SetBounds(SW, TH, Math.Max(200, Width - SW - Grip), Height - TH - Grip);
        }

        void ApplyBlock(bool rebuild)
        {
            float k = BlockFor(ClientSize.Width, ClientSize.Height);
            if (Math.Abs(k - SetMetrics.K) < 0.015f) return;
            SetMetrics.K = k;
            search.Font = SetFont.Body();
            side.Invalidate(true);
            ShellLayout();
            if (!rebuild) return;
            string cur = current;

            BuildPage(cur);
            Relayout();
            ApplyScroll();
            Invalidate(true);
        }

        [StructLayout(LayoutKind.Sequential)] struct WINPOS { public IntPtr hwnd, after; public int x, y, cx, cy; public uint flags; }
        [StructLayout(LayoutKind.Sequential)] struct MINMAX { public Point ptReserved; public Size ptMaxSize; public Point ptMaxPosition; public Size ptMinTrackSize; public Size ptMaxTrackSize; }

        // The screen's work area, minus the dock when it sits at the bottom: Settings never covers the dock.
        Rectangle Avail() { return Avail(Screen.FromControl(this)); }
        Rectangle Avail(Screen scr)
        {
            Rectangle wa = scr.WorkingArea;
            DockForm dock = DockForm.Instance;
            if (dock != null && !dock.IsDisposed && dock.Visible)
            {
                Rectangle db = dock.Bounds;
                if (db.IntersectsWith(wa) && db.Top > wa.Top + wa.Height / 2) wa.Height = Math.Max(300, db.Top - wa.Top);
            }
            return wa;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0046 && WindowState == FormWindowState.Normal) // WM_WINDOWPOSCHANGING: stay above the dock
            {
                var wp = (WINPOS)Marshal.PtrToStructure(m.LParam, typeof(WINPOS));
                if ((wp.flags & 0x0002) == 0 || (wp.flags & 0x0001) == 0) // not both NOMOVE and NOSIZE
                {
                    Rectangle av = Avail();
                    int x = wp.x, y = wp.y, cx = wp.cx, cy = wp.cy;
                    if ((wp.flags & 0x0001) != 0) { cx = Width; cy = Height; } // NOSIZE: keep the current size
                    if (cy > av.Height) cy = av.Height;
                    if (cx > av.Width) cx = av.Width;
                    if (y + cy > av.Bottom) y = av.Bottom - cy;
                    if (y < av.Top) y = av.Top;
                    if (wp.x != x || wp.y != y || wp.cx != cx || wp.cy != cy)
                    {
                        if ((wp.flags & 0x0002) == 0 || (wp.flags & 0x0001) == 0) { wp.x = x; wp.y = y; wp.flags &= ~0x0002u; }
                        if ((wp.flags & 0x0001) == 0) { wp.cx = cx; wp.cy = cy; }
                        Marshal.StructureToPtr(wp, m.LParam, false);
                    }
                }
            }
            if (m.Msg == 0x0024) // WM_GETMINMAXINFO: maximizing fills the area above the dock, not the screen
            {
                base.WndProc(ref m);
                Rectangle av = Avail(), mon = Screen.FromControl(this).Bounds;
                // 1.6.24: the settings surface is drawn at a fixed pixel scale (its rows, column width and
                // side bar do not grow with the window), so filling a 3840-wide work area left a 300 px
                // side bar and a 1080 px column floating in empty glass. Cap the maximized size at 1.5x the
                // design box and centre it, which keeps every ratio the design was checked at.
                int capW = Math.Min(av.Width, (int)Math.Round(W * 1.5));
                int capH = Math.Min(av.Height, (int)Math.Round(H * 1.5));
                var mm = (MINMAX)Marshal.PtrToStructure(m.LParam, typeof(MINMAX));
                mm.ptMaxPosition = new Point(av.Left - mon.Left + (av.Width - capW) / 2, av.Top - mon.Top + (av.Height - capH) / 2);
                mm.ptMaxSize = new Size(capW, capH);
                mm.ptMaxTrackSize = new Size(Math.Min(av.Width, Math.Max(capW, (int)Math.Round(W * 1.5))), Math.Min(av.Height, Math.Max(capH, (int)Math.Round(H * 1.5))));
                Marshal.StructureToPtr(mm, m.LParam, false);
                return;
            }
            if (m.Msg == 0x001A && SetUi.ThemeSetting() == "system")
            {
                bool dark = SetUi.WantDark();
                if (dark != lastSystemDark)
                {
                    lastSystemDark = dark;
                    BeginInvoke((Action)(() => { if (!IsDisposed) ApplyTheme(SetUi.ThemeSetting()); }));
                }
            }
            base.WndProc(ref m);
        }

        // Mouse wheel scrolls the page wherever the pointer is over the window.
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x020A || !Visible || !IsHandleCreated) return false;
            Rectangle screenBounds = RectangleToScreen(ClientRectangle);
            if (!screenBounds.Contains(Cursor.Position)) return false;
            int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
            if (side.RectangleToScreen(side.ClientRectangle).Contains(Cursor.Position)) { side.Scroll(-delta * 60 / 120); return true; }
            // Settings > Widgets has an inner card list. Without this branch the page
            // consumes every wheel notch and the list's own scrollbar never moves.
            VineWidget.WidgetSettingsPanel panel = widgetPanel;
            if (panel != null && !panel.IsDisposed && panel.IsHandleCreated && panel.Visible &&
                panel.RectangleToScreen(panel.ClientRectangle).Contains(Cursor.Position))
            {
                panel.WheelBy(delta);
                return true;
            }
            Wheel(delta);
            return true;
        }

        // ----- scroll benchmark (VineDock.exe --scroll-bench <out.txt>) -----
        public static bool NoSnap;
        static readonly List<double> bGap = new List<double>(), bCost = new List<double>(), bPaint = new List<double>();
        static bool benching;

        internal static void SnapPaintCost(double ms) { if (benching) bPaint.Add(ms); }

        static string Stats(string name, List<double> v, double refMs)
        {
            if (v.Count == 0) return name + ": n=0";
            var s = new List<double>(v); s.Sort();
            double mean = 0; foreach (double x in s) mean += x; mean /= s.Count;
            int late = 0; foreach (double x in s) if (x > refMs * 1.5) late++;
            return string.Format("{0}: n={1} mean={2:0.00} p50={3:0.00} p95={4:0.00} p99={5:0.00} max={6:0.00} late(>1.5xrefresh)={7:0.0}%",
                name, s.Count, mean, s[s.Count / 2], s[(int)(s.Count * 0.95)], s[Math.Min(s.Count - 1, (int)(s.Count * 0.99))], s[s.Count - 1], 100.0 * late / s.Count);
        }

        // Read-only preview with one explicit save action. The text is sanitized again
        // here so even legacy log lines (paths, song queries) never leave the machine raw.
        public static void ShowLogPreview(IWin32Window owner)
        {
            string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Brand.Slug,"dock.log");
            if(!File.Exists(path)){MessageBox.Show(owner,"还没有生成日志。",Brand.Name,MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
            string raw;
            try{raw=File.ReadAllText(path,Encoding.UTF8);}catch(Exception ex){MessageBox.Show(owner,"无法读取日志："+ex.Message,Brand.Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
            string safe=VineDockLog.SanitizeLog(raw);
            using(var f=new Form{Text="诊断日志预览（已脱敏）",ClientSize=new Size(760,520),StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,ShowInTaskbar=false,TopMost=true,Font=new Font("Noto Sans SC",9f)}){
                var note=new Label{Text="已隐藏盘符路径、URL 查询参数、歌名/搜索词。分享前仍请人工检查。",Dock=DockStyle.Top,Height=34,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(10,0,0,0)};
                var box=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Dock=DockStyle.Fill,BackColor=SystemColors.Window,Text=safe};
                var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,FlowDirection=FlowDirection.RightToLeft,Height=42,Padding=new Padding(8,6,8,6)};
                var close=new Button{Text="关闭",Width=80,DialogResult=DialogResult.Cancel};
                var save=new Button{Text="保存脱敏副本…",Width=120};
                save.Click+=(s,e)=>{
                    using(var dlg=new SaveFileDialog{Filter="文本文件|*.txt",FileName="VineDock-dock-sanitized.txt"}){
                        if(dlg.ShowDialog(f)!=DialogResult.OK)return;
                        try{File.WriteAllText(dlg.FileName,safe,Encoding.UTF8);MessageBox.Show(f,"已保存脱敏副本。",Brand.Name,MessageBoxButtons.OK,MessageBoxIcon.Information);}catch(Exception ex){MessageBox.Show(f,"保存失败："+ex.Message,Brand.Name,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                    }
                };
                bar.Controls.Add(close);bar.Controls.Add(save);
                f.Controls.Add(box);f.Controls.Add(note);f.Controls.Add(bar);
                f.CancelButton=close;
                f.Shown+=(s,e)=>{box.SelectionStart=0;box.SelectionLength=0;};
                f.ShowDialog(owner);
            }
        }

        public static int ScrollBench(string outPath)
        {
            var lines = new List<string>();
            Application.EnableVisualStyles();
            ShowSettings();
            var f = instance;
            Action<int> pump = ms => { var sw = Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); System.Threading.Thread.Sleep(1); } };
            pump(600);
            var dm = new VsyncDriver(f, () => { });
            double refMs = dm.Dt * 1000.0; dm.Dispose();
            lines.Add("refresh interval ms: " + refMs.ToString("0.00") + " (" + (1000.0 / refMs).ToString("0") + " Hz); window " + f.Width + "x" + f.Height);
            benching = true;
            foreach (bool nosnap in new[] { true, false })
                foreach (string page in new[] { "general", "appearance", "dock", "menubar", "launchpad" })
                {
                    NoSnap = nosnap;
                    f.GoTo(page, false); pump(500);
                    bGap.Clear(); bCost.Clear(); bPaint.Clear();
                    // a fast flick: 5 wheel notches per 16 ms frame-ish for ~1.2 s, then down/up
                    for (int pass = 0; pass < 2; pass++)
                    {
                        int sign = pass == 0 ? -120 : 120;
                        for (int i = 0; i < 40; i++) { f.Wheel(sign); pump(30); }
                        pump(900);
                    }
                    lines.Add("");
                    lines.Add("== page=" + page + " body=" + f.body.Height + "px view=" + f.viewport.Height + "px snapshot=" + (!nosnap));
                    lines.Add(Stats("  frame gap ms ", bGap, refMs));
                    lines.Add(Stats("  step cost ms ", bCost, refMs));
                    lines.Add(Stats("  snap paint ms", bPaint, refMs));
                }
            benching = false;
            f.Height = 560; pump(400);
            SetSide.BenchOn = true; SetSide.BGap.Clear(); SetSide.BPaint.Clear();
            for (int pass = 0; pass < 2; pass++) { for (int i = 0; i < 40; i++) { f.side.Scroll(pass == 0 ? 60 : -60); pump(30); } pump(900); }
            SetSide.BenchOn = false;
            lines.Add(""); lines.Add("== sidebar content=" + f.side.BenchTotal + "px view=" + f.side.Height + "px");
            lines.Add(Stats("  frame gap ms ", SetSide.BGap, refMs)); lines.Add(Stats("  paint ms     ", SetSide.BPaint, refMs));
            File.WriteAllLines(outPath, lines.ToArray());
            f.Close();
            return 0;
        }

        internal void Wheel(int delta)
        {
            // Accumulate fractional (touchpad) deltas and glide to the target instead of jumping a notch per tick.
            scrollTarget -= delta * 56f / 120f;
            ClampTarget();
            if (vsync == null)
                vsync = new VsyncDriver(this, () =>
                {
                    var cw = Stopwatch.StartNew();
                    double raw = vsyncClock.Next();
                    if (benching) bGap.Add(raw * 1000.0);
                    double dt = vsync.Frame(raw);
                    // Critically damped spring: speed builds and decays continuously, so notches blend into one glide.
                    scrollS.Step(scrollTarget, ScrollOmega, 1, dt);
                    if (scrollS.IsSettled(scrollTarget, 0.5)) { scrollS.Snap(scrollTarget); vsync.Sleep(); }
                    scrollF = (float)scrollS.Value;
                    scroll = (int)Math.Round(scrollF);
                    ApplyScroll();
                    if (!vsync.Active) snapTimer.Start(); // glide finished: real controls come back shortly, unless the wheel turns again
                    if (benching) { bCost.Add(cw.Elapsed.TotalMilliseconds); }
                });
            if (snapTimer == null) { snapTimer = new System.Windows.Forms.Timer { Interval = 260 }; snapTimer.Tick += (s, e) => { if (vsync == null || !vsync.Active) EndSnap(); else snapTimer.Stop(); }; }
            snapTimer.Stop();
            // The page snapshot is costly to take, so one taken for the previous notch is reused instead of re-taken per notch.
            if (!vsync.Active) { scrollF = scroll; scrollS.Snap(scroll); if (snap == null) BeginSnap(); vsyncClock.Reset(); vsync.Wake(); }
        }

        SnapView snap; System.Windows.Forms.Timer snapTimer;
        internal const double ScrollOmega = 24; // rad/s: one notch settles in about a quarter second

        void BeginSnap()
        {
            EndSnap();
            int w = body.Width, h = body.Height;
            if (NoSnap || w < 1 || h <= viewport.Height || h > 14000) return;
            try
            {
                var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                // DrawToBitmap leaves the glass sheet's translucent pixels transparent. Pre-fill with
                // the page colour so the snapshot itself is opaque and the gliding layer has no holes.
                using (var g = Graphics.FromImage(bmp)) g.Clear(SetUi.Content);
                body.DrawToBitmap(bmp, new Rectangle(0, 0, w, h));
                snap = new SnapView { Bmp = bmp, Off = scroll, Bounds = viewport.ClientRectangle };
                snap.MouseDown += (s, e) => { scrollTarget = scroll; if (vsync != null) vsync.Sleep(); EndSnap(); }; // a click stops the glide and frees the controls
                viewport.Controls.Add(snap);
                snap.BringToFront();
                snap.Update();
            }
            catch { EndSnap(); }
        }

        void EndSnap()
        {
            if (snapTimer != null) snapTimer.Stop();
            if (snap == null) return;
            var s = snap; snap = null;
            body.Top = -scroll;
            body.Update();
            viewport.Controls.Remove(s);
            s.Dispose();
        }

        float scrollF, scrollTarget; Spring scrollS = new Spring(0);
        VsyncDriver vsync; readonly FrameClock vsyncClock = new FrameClock();

        void ClampTarget()
        {
            float max = Math.Max(0, body.Height - viewport.Height);
            if (scrollTarget < 0) scrollTarget = 0;
            if (scrollTarget > max) scrollTarget = max;
        }

        // ----- page body -----

        void ClearBody()
        {
            CancelCapture();
            widgetPanel = null;
            foreach (Control c in flow) c.Dispose();
            flow.Clear();
            body.Controls.Clear();
            scroll = 0; scrollF = 0; scrollTarget = 0;
            if (vsync != null) vsync.Sleep();
            EndSnap();
        }

        internal void Relayout()
        {
            EndSnap();
            // The viewport is created with the design width, but this window is resizable. Re-anchor it
            // to the real client width so controls at the right edge (toggles, pickers) stay clickable.
            int vw = Math.Max(240, ClientSize.Width - SW - Grip);
            int vh = Math.Max(120, ClientSize.Height - TH - Grip);
            if (viewport.Width != vw) viewport.Width = vw;
            if (viewport.Height != vh) viewport.Height = vh;
            // Tablet-style reading column: keep groups from stretching into very long lines on a wide desktop,
            // and centre the column in the content pane.
            int w = Math.Min(vw - 2 * SetMetrics.OuterMargin, SetMetrics.ColumnMax);
            if (w < 260) w = Math.Max(220, vw - 2 * SetMetrics.OuterMargin);
            int x = Math.Max(SetMetrics.OuterMargin, (vw - w) / 2);
            int y = 12;
            for (int i = 0; i < flow.Count; i++)
            {
                Control c = flow[i];
                string kind = c.Tag as string;
                if(kind=="head" && i>0)y+=SetMetrics.HeadGapAbove;
                if(c is SetCard || c is SetUpdateButton)c.Width=w;
                int h = c.Height;
                if (kind == "grid") h = ((IFlowGrid)c).HeightFor(w);
    
                if (kind == "full") { x = 0; w = vw; h = Math.Max(240, vh - y - 12); }
                if (kind == "note")
                    h = SetText.MeasureText(c.Text, c.Font, new Size(w - 8, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height + 6;
                c.SetBounds(x, y, w, h);
                y += h + (kind == "head" ? SetMetrics.HeadGapBelow : SetMetrics.CardGap);
            }
            body.Height = y + 24;
            body.Width = vw;
            if (scrollBar != null)
            {
                scrollBar.SetBounds(viewport.Left + viewport.Width - 14, viewport.Top + 2, 14, Math.Max(20, viewport.Height - 4));
                scrollBar.BringToFront();
            }
            ApplyScroll();
        }

        void ApplyScroll()
        {
            int max = Math.Max(0, body.Height - viewport.Height);
            if (scroll < 0) scroll = 0;
            if (scroll > max) scroll = max;
            ClampTarget();
            if (scrollBar != null)
            {
                bool need = max > 0;
                if (scrollBar.Visible != need) scrollBar.Visible = need;
                if (need) scrollBar.Invalidate();
            }
            if (snap != null) { if (snap.Off != scroll) { snap.Off = scroll; snap.Invalidate(); snap.Update(); /* paint right after the vsync wake so it lands in the next DWM frame */ } return; }
            if (body.Top != -scroll) body.Top = -scroll;
        }

        void Head(string text)
        {
            var l = new SetHead();
            l.Text = text; l.Tag = "head"; l.Height = 36;
            l.Font = SetFont.Text(12.0f, Weight.Semibold); l.ForeColor = SetUi.Text; l.BackColor = Color.Transparent;
            Add(l);
        }

        Label Note(string text)
        {
            var l = new CrispLabel();
            l.Text = text; l.Tag = "note"; l.AutoSize = false; l.UseMnemonic = false;
            l.Font = SetFont.Secondary(); l.ForeColor = SetUi.Dim; l.BackColor = SetUi.Content;
            Add(l);
            return l;
        }

        void SetStatus(string text)
        {
            if(!string.IsNullOrEmpty(text)) MessageBox.Show(this,text,Brand.Name,MessageBoxButtons.OK,MessageBoxIcon.Information);
        }

        void OnUi(Action a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch { }
        }

        SetRow SliderRow(SetCard card, string label, double value, bool enabled, Action<double> changed)
        {
            var row = new SetRow(label);
            var s = new SetSlider();
            s.Value = value;
            s.Enabled = enabled;
            s.Changed += changed;
            row.SetWidget(s);
            return card.Add(row);
        }

        SetRow StepperRow(SetCard card, string label, double value, double step, double min, double max,
            Func<double, string> fmt, Action<double> changed)
        {
            var row = new SetRow(label);
            var s = new SetStepper();
            s.Min = min; s.Max = max; s.Step = step; s.Format = fmt;
            s.Value = value;
            s.Changed += changed;
            row.SetWidget(s);
            return card.Add(row);
        }

        static void AddFontChoice(List<string[]> list, string label, string family)
        {
            if (list.Any(x => string.Equals(x[1], family, StringComparison.OrdinalIgnoreCase))) return;
            if (Typography.Available(family)) list.Add(new[] { label, family });
        }

        // A short, readable shortlist instead of a raw text field. Only families present on this PC are offered.
        static string[][] FontChoices()
        {
            var list = new List<string[]> { new[] { "默认（跟随系统）", "" } };
            AddFontChoice(list, "Inter", "Inter");
            AddFontChoice(list, "Segoe UI 可变字体", "Segoe UI Variable Text");
            AddFontChoice(list, "Segoe UI", "Segoe UI");
            AddFontChoice(list, "微软雅黑 UI", "Microsoft YaHei UI");
            AddFontChoice(list, "微软雅黑", "Microsoft YaHei");
            AddFontChoice(list, "思源黑体", "Noto Sans SC");
            AddFontChoice(list, "鸿蒙黑体", "HarmonyOS Sans SC");
            AddFontChoice(list, "Source Han Sans SC", "Source Han Sans SC");
            AddFontChoice(list, "Arial", "Arial");
            AddFontChoice(list, "Calibri", "Calibri");
            AddFontChoice(list, "Consolas", "Consolas");
            return list.ToArray();
        }

        SetRow PickerRow(SetCard card, string label, string[] options, int index, Func<int, bool> apply, string failMsg)
        {
            var row = new SetRow(label);
            var pk = new SetPicker();
            pk.AccessibleName=Zh.T(label);
            pk.Options = options.Select(o => Zh.T(o)).ToArray();
            pk.Index = index;
            pk.Enabled = index >= 0;
            int prev = index;
            pk.Changed += n =>
            {
                int old=prev;
                try {
                    if(!apply(n)) throw new InvalidOperationException(failMsg);
                    prev=n;
                } catch(Exception ex) {
                    if(!pk.IsDisposed) {pk.Index=old;pk.Invalidate();}
                    SetStatus(ex.Message);
                }
            };
            row.SetWidget(pk);
            row.Cursor=pk.Enabled?Cursors.Hand:Cursors.Default;
            row.Click=pk.ShowOptions;
            return card.Add(row);
        }

        SetCard NewCard() { var c = new SetCard(); c.Tag = "card"; Add(c); return c; }

        void Add(Control c) { flow.Add(c); body.Controls.Add(c); }

        SetRow Toggle(SetCard card, string label, bool value, Action<bool> changed)
        {
            var row = new SetRow(label);
            var t = new SetToggle();
            t.On = value;
            t.Changed += (s, e) => {
                try { changed(t.On); }
                catch(Exception ex) { if(!t.IsDisposed)t.On=!t.On; SetStatus(ex.Message); }
            };
            row.SetWidget(t);
            row.Cursor = Cursors.Hand;
            row.Click = () => t.Flip();
            return card.Add(row);
        }

        SetRow Link(SetCard card, string label, string value, Action click)
        {
            var row = new SetRow(label);
            row.Value = value; row.Chevron = true; row.Click = click; row.Cursor = Cursors.Hand;
            return card.Add(row);
        }

        SetRow Info(SetCard card, string label, string value)
        {
            var row = new SetRow(label);
            row.Value = value;
            row.MakeStatic();
            return card.Add(row);
        }

        // A row that records a key combo: click it, press the shortcut (Esc cancels). Saved as "@<cfgKey> = Win+Tab".
        Action cancelCapture;
        readonly System.Windows.Forms.Timer captureTimer = new System.Windows.Forms.Timer();

        void CancelCapture()
        {
            captureTimer.Stop();
            if (HotkeyHook.Capture != null) HotkeyHook.Capture = null;
            if (cancelCapture != null) { var a = cancelCapture; cancelCapture = null; a(); }
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); CancelCapture(); }

        static readonly string[][] HotkeySlots =
        {
            new[] { "hotkey-spotlight", HotkeyHook.DefaultSpotlight, "Search (Spotlight)" },
            new[] { "hotkey-launchpad", HotkeyHook.DefaultLaunchpad, "Launchpad" },
            new[] { "hotkey-mission", HotkeyHook.DefaultMission, "Mission Control" },
            new[] { "hotkey-fullscreen", HotkeyHook.DefaultFullscreen, "Fullscreen" },
            new[] { "hotkey-screenshot", HotkeyHook.DefaultScreenshot, "Screenshot" },
            new[] { "hotkey-gamemode", HotkeyHook.DefaultGameMode, "Game mode" }
        };

        void HotkeyRow(SetCard card, string label, string cfgKey, string def)
        {
            var row = Link(card, label, SetCfg.Get(cfgKey) ?? def, null);
            row.Click = () =>
            {
                CancelCapture();
                row.Value = Zh.T("Press shortcut... (Esc cancels)");
                row.Invalidate();
                cancelCapture = () => { row.Value = SetCfg.Get(cfgKey) ?? def; row.Invalidate(); };
                captureTimer.Interval = 8000;
                captureTimer.Start();
                HotkeyHook.Capture = (mods, vk) =>
                {
                    HotkeyHook.Capture = null;
                    captureTimer.Stop();
                    cancelCapture = null;
                    if (vk == 0x1B && mods == 0) { row.Value = SetCfg.Get(cfgKey) ?? def; row.Invalidate(); return; }
                    string text = HotkeyHook.Format(mods, vk);
                    int m, k;
                    if (!HotkeyHook.TryParse(text, out m, out k)) { row.Value = SetCfg.Get(cfgKey) ?? def; row.Invalidate(); MessageBox.Show(Zh.T("Use at least one modifier key (Win, Ctrl, Alt or Shift) with the shortcut."), Brand.Name); return; }
                    // Refuse a combo another shortcut already uses.
                    string currentText = SetCfg.Get(cfgKey) ?? def;
                    bool sameAsCurrent = string.Equals(text, currentText, StringComparison.OrdinalIgnoreCase);
                    foreach (string[] other in HotkeySlots)
                    {
                        if (other[0] == cfgKey) continue;
                        int om, ok;
                        if (HotkeyHook.TryParse(SetCfg.Get(other[0]) ?? other[1], out om, out ok) && om == m && ok == k)
                        {
                            row.Value = currentText; row.Invalidate();
                            MessageBox.Show(text + " 已被 VineDock 的“" + Zh.T(other[2]) + "”使用，请换一个组合。", Brand.Name);
                            return;
                        }
                    }
                    if (!sameAsCurrent && HotkeyHook.Occupied(m, k))
                    {
                        row.Value = currentText; row.Invalidate();
                        MessageBox.Show(text + " 已被系统或其他程序占用（例如输入法或任务视图），请换一个组合。\r\nWin + 空格可在下方关闭“占用 Win + 空格打开搜索”，将输入法切换归还系统。", Brand.Name);
                        return;
                    }
                    SetCfg.Set(cfgKey, text, true);
                    HotkeyHook.Reload();
                    row.Value = text;
                    row.Invalidate();
                };
            };
            Link(card, Zh.F("Reset {0} shortcut", Zh.T(label)), def, () => { CancelCapture(); SetCfg.Set(cfgKey, null, true); HotkeyHook.Reload(); BuildPage(current); });
        }

        static Action Confirm(string question, Action action)
        {
            return () => { if (TopMostBox.Show(Zh.T(question), Brand.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) action(); };
        }

        void ApplyAccent(string hex)
        {
            hex=hex.Trim().TrimStart('#');
            int rgb;
            if(hex.Length!=6 || !int.TryParse(hex,System.Globalization.NumberStyles.AllowHexSpecifier,System.Globalization.CultureInfo.InvariantCulture,out rgb)){
                SetStatus("请输入六位十六进制颜色，例如 #518BEB");return;
            }
            SetCfg.StoreOptions(new Dictionary<string,string>{{"theme-color",rgb.ToString()},{"auto-accent","off"}});
            RefreshAppearance();
        }

        void RefreshAppearance()
        {
            Appearance.Load();
            LiquidGlass.ClearCaches();
            VineWidgetTheme.ApplyDockChoice(SetUi.ThemeSetting());
            ReapplyTheme();
        }

        void StyleChoice(SetCard card,string key,string label,int def,params string[] choices)
        {
            PickerRow(card,label,choices,Appearance.Read(key,def,0,choices.Length-1),i=>{
                SetCfg.Set(key,i.ToString(),false);
                OnUi(RefreshAppearance);
                return true;
            },"保存设置失败");
        }

        void StyleNumber(SetCard card,string key,string label,int def,int delta,int min,int max,string unit)
        {
            StepperRow(card,label,Appearance.Read(key,def,min,max),delta,min,max,n=>n.ToString("0")+unit,n=>{
                SetCfg.Set(key,((int)n).ToString(),false);
                Appearance.Load();
                if (key.EndsWith("-hour")) BeginInvoke((Action)RefreshAppearance);
                else Invalidate(true);
            });
        }

        internal static string SwitchMode(int mode,string displayed)
        {
            return mode==1?"system":mode==2?"schedule":VineWidgetTheme.ToDock(displayed);
        }

        void AppearanceControls()
        {
            var card=NewCard();
            var scenes=new[]{
                new[]{"mist-day","115","25","1"},new[]{"mist-night","125","35","1"},
                new[]{"paper","125","20","0"},new[]{"glass","95","45","2"}};
            PickerRow(card,"快速套用场景",new[]{"选择方案","专注办公","夜间阅读","轻量节能","流畅动效"},0,i=>{
                if(i==0)return true;
                var values=scenes[i-1];
                SetCfg.StoreOptions(new Dictionary<string,string>{{"theme",VineWidgetTheme.ToDock(values[0])},
                    {"density",values[1]},{"dock-round",values[2]},{"quality",values[3]}});
                OnUi(RefreshAppearance);return true;
            },"无法应用场景");
            string raw=SetCfg.Get("theme");
            PickerRow(card,"主题切换",new[]{"手动选择","跟随系统","日间玻璃 · 夜间午夜"},raw=="system"?1:raw=="schedule"?2:0,i=>{
                SetCfg.Set("theme",SwitchMode(i,SetUi.ThemeId),false);
                OnUi(RefreshAppearance);return true;
            },"切换失败");
            if(raw=="schedule"){
                StyleNumber(card,"day-hour","日间开始",7,1,0,23,":00");
                StyleNumber(card,"night-hour","夜间开始",20,1,0,23,":00");
            }
            var colors=new[]{"#518BEB","#35A998","#9875DB","#F18068","#D96398","#C99344"};
            var swatches=new TableLayoutPanel {Width=SetMetrics.S(288),Height=SetMetrics.RowH-14,ColumnCount=colors.Length,RowCount=1};
            foreach(string color in colors){
                string hex=color;
                swatches.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/colors.Length));
                var swatch=new AccentSwatch {Dock=DockStyle.Fill,Ink=ColorTranslator.FromHtml(hex),Chosen=SetUi.Accent.ToArgb()==ColorTranslator.FromHtml(hex).ToArgb(),AccessibleName=hex,Cursor=Cursors.Hand};
                swatch.Click+=delegate{ApplyAccent(hex);};
                swatches.Controls.Add(swatch);
            }
            var paletteRow=new SetRow("强调色");
            paletteRow.SetWidget(swatches);card.Add(paletteRow);
            var custom=new SetRow("自定义色值");
            var input=new TextBox {Font=SetFont.Secondary(),BackColor=SetUi.Card,ForeColor=SetUi.Text,BorderStyle=BorderStyle.FixedSingle,
                MaxLength=7,Width=SetMetrics.S(160),Text="#"+(SetUi.Accent.ToArgb()&0xffffff).ToString("X6")};
            input.KeyDown+=(sender,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;ApplyAccent(input.Text);}};
            custom.SetWidget(input);card.Add(custom);
            Link(card,"应用自定义色值","保存",()=>ApplyAccent(input.Text));

            Toggle(card,"壁纸变化时自动匹配强调色",SetCfg.GetBool("auto-accent",false),enabled=>{
                SetCfg.SetBool("auto-accent",enabled);
                SceneEditor.SampleLater();
            });
            Link(card,"从当前壁纸提取强调色","提取",()=>{
                try { SetCfg.Set("theme-color",(Appearance.Wallpaper().ToArgb()&0xffffff).ToString(),false);RefreshAppearance(); }
                catch { SetStatus("无法读取当前壁纸"); }
            });
            Link(card,"恢复主题默认色","还原",()=>{SetCfg.StoreOptions(new Dictionary<string,string>{{"theme-color",null},{"auto-accent","off"}});RefreshAppearance();});
            Head("玻璃材质");
            card=NewCard();
            StyleChoice(card,"material","玻璃质感",1,"清透","标准","磨砂");
            StyleNumber(card,"density","玻璃浓度",100,10,40,160,"%");
            StyleNumber(card,"blur-strength","背景模糊",100,10,50,180,"%");
            StyleNumber(card,"dock-round","程序坞圆角",25,5,10,50,"%");
            Head("外观方案");
            card=NewCard();
            Link(card,"主题编辑器 · 实时预览","打开",()=>{
                using(var editor=new ThemeStudio()) if(editor.ShowDialog(this)==DialogResult.OK)RefreshAppearance();
            });
            Link(card,"导出外观方案","保存",()=>{
                using(var d=new SaveFileDialog {Filter="VineDock 主题|*.vdtheme",FileName="VineDock.vdtheme"})
                    if(d.ShowDialog(this)==DialogResult.OK) try {Appearance.Save(d.FileName);SetStatus("已导出");} catch(Exception ex){SetStatus(ex.Message);}
            });
            Link(card,"导入外观方案","选择文件",()=>{
                using(var d=new OpenFileDialog {Filter="VineDock 主题|*.vdtheme"})
                    if(d.ShowDialog(this)==DialogResult.OK) try {Appearance.Restore(d.FileName);RefreshAppearance();} catch {SetStatus("主题格式无效或无法读取");}
            });
            Link(card,"恢复外观默认值","还原",Confirm("恢复外观默认值？",()=>{
                var defaults=Appearance.Keys.ToDictionary(k=>k,k=>k=="theme"?"mist-night":null);
                defaults["auto-accent"]="off";
                SetCfg.StoreOptions(defaults);
                RefreshAppearance();
            }));
        }

        void ManageConfig(string mode)
        {
            try {
                string path=AppPaths.Config;
                if(mode=="save") {
                    using(var save=new SaveFileDialog {Filter="VineDock|*.vdconfig",FileName="VineDock.vdconfig"}) {
                        if(save.ShowDialog(this)!=DialogResult.OK)return;
                        File.WriteAllText(save.FileName,"# VineDock config 1"+Environment.NewLine+File.ReadAllText(path),new UTF8Encoding(true));
                        SetStatus("已保存主配置");
                    }
                    return;
                }
                string data;
                if(mode=="load") {
                    using(var open=new OpenFileDialog {Filter="VineDock|*.vdconfig"}) {
                        if(open.ShowDialog(this)!=DialogResult.OK)return;
                        if(new FileInfo(open.FileName).Length>4194304)throw new InvalidDataException();
                        data=File.ReadAllText(open.FileName,new UTF8Encoding(false,true));
                        string marker="# VineDock config 1"+Environment.NewLine;
                        if(!data.StartsWith(marker,StringComparison.Ordinal)||data.IndexOf((char)0)>=0)throw new InvalidDataException();
                        data=data.Substring(marker.Length);
                        if(MessageBox.Show(this,"配置可能包含程序路径和启动参数。确认来源可信并覆盖当前配置后重启？","导入配置",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                    }
                } else if(mode=="undo")data=File.ReadAllText(path+".bak");
                else {
                    BuiltinDefaults.RestoreAll();
                    LiquidGlass.ClearCaches();
                    SetUi.RestartApp();
                    return;
                }
                SetCfg.ReplaceConfig(data);
                SetUi.RestartApp();
            } catch(Exception ex){SetStatus("操作失败 · "+ex.Message);}
        }

        void SetFocusMinutes(int minutes)
        {
            if(!FocusClock.Save(minutes==0?0:DateTime.UtcNow.AddMinutes(minutes).Ticks,0,TimeSpan.FromMinutes(minutes).Ticks,minutes==5)){
                MessageBox.Show(this,"无法保存倒计时，请检查设置文件的写入权限。");return;
            }
            IslandForm.ApplySettings();
            BuildPage("island");
        }

        void AddLayoutProtection(SetCard card)
        {
            var gate=DesktopIcons.LayoutLock;
            var row=Toggle(card,"锁定自定义布局",!gate.Unlocked,locked=>gate.Unlocked=!locked);
            var save=Link(card,"保存当前桌面摆放为自定义","已锁定",delegate{
                DesktopIcons.CaptureCustom(this,gate,delegate{},delegate(string msg){
                    if(IsDisposed)return;
                    if(current=="general")BuildPage("general");
                    SetStatus(msg);
                });
            });
            Action<bool> update=unlocked=>{
                if(row.IsDisposed || save.IsDisposed)return;
                ((SetToggle)row.Widget).On=!unlocked;
                save.Enabled=unlocked;
                save.Chevron=unlocked;
                save.Value=unlocked?"保存":"已锁定";
                save.Cursor=unlocked?Cursors.Hand:Cursors.Default;
                card.LayoutRows();
                save.Invalidate();
            };
            gate.Changed+=update;
            row.Disposed+=delegate { gate.Changed-=update; };
            update(gate.Unlocked);
        }

        static string ShortenText(string s, int max)
        {
            s = (s ?? "").Replace("\r", "").Replace("\n", " · ").Trim();
            while (s.IndexOf("  ", StringComparison.Ordinal) >= 0) s = s.Replace("  ", " ");
            if (max > 0 && s.Length > max) s = s.Substring(0, max - 1) + "…";
            return s.Length == 0 ? "—" : s;
        }

        static string CleanNotes(string notes)
        {
            string s = (notes ?? "").Trim();
            if (s.Length == 0) return "暂无更新说明";
            return ShortenText(s, 600);
        }

        bool EditUpdateSource()
        {
            string cur = OnlineUpdate.ResolveSourceUrl();
            using (var d = new Form())
            {
                d.Text = "设置更新源";
                d.FormBorderStyle = FormBorderStyle.FixedDialog;
                d.StartPosition = FormStartPosition.CenterParent;
                d.MinimizeBox = false; d.MaximizeBox = false; d.ShowInTaskbar = false;
                d.AutoScaleMode = AutoScaleMode.Dpi;
                d.BackColor = SetUi.Content; d.ForeColor = SetUi.Text;
                d.Font = SetFont.Body();
                d.ClientSize = new Size(640, 286);
                var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(20, 16, 20, 14), BackColor = SetUi.Content };
                root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
                root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                var tip = new Label
                {
                    AutoSize = true, MaximumSize = new Size(590, 0), Margin = new Padding(0, 0, 0, 6),
                    Text = "填写以下任一种更新源地址；留空保存可恢复默认更新源：\r\n1）GitHub Releases API：https://api.github.com/repos/OWNER/REPO/releases/latest\r\n2）通用 update.json：https://example.com/VineDock/update.json\r\n\r\n默认源：putaojun-boom/VineDock 的 GitHub Releases Latest。\r\nVineDock 只会在点击“检查更新”时联网。",
                    ForeColor = SetUi.Text, BackColor = SetUi.Content
                };
                var box = new TextBox
                {
                    Dock = DockStyle.Fill, Multiline = true, WordWrap = true, ScrollBars = ScrollBars.Vertical,
                    BorderStyle = BorderStyle.FixedSingle, BackColor = SetUi.SearchFill, ForeColor = SetUi.Text,
                    Text = cur, Margin = new Padding(0, 0, 0, 8)
                };
                var example = new Label
                {
                    AutoSize = true, Margin = new Padding(0, 0, 0, 6), ForeColor = SetUi.Dim, BackColor = SetUi.Content,
                    Text = "update.json 示例：{\"version\":\"1.0.10\",\"notes\":\"更新说明\",\"url\":\"https://example.com/VineDockSetup-1.0.10.exe\",\"sha256\":\"可选，64 位 SHA-256\"}"
                };
                var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = SetUi.Content, Margin = new Padding(0, 4, 0, 0) };
                var saveBtn = new Button { Text = "保存", AutoSize = true, MinimumSize = new Size(88, 32), Margin = new Padding(8, 0, 0, 0) };
                var cancelBtn = new Button { Text = "取消", AutoSize = true, MinimumSize = new Size(88, 32), Margin = new Padding(8, 0, 0, 0), DialogResult = DialogResult.Cancel };
                var clearBtn = new Button { Text = "恢复默认", AutoSize = true, MinimumSize = new Size(104, 32), Margin = new Padding(8, 0, 0, 0) };
                saveBtn.Click += delegate
                {
                    string raw = box.Text.Trim();
                    if (raw.Length == 0)
                    {
                        SetCfg.Set(OnlineUpdate.ConfigKey, null, true);
                        d.DialogResult = DialogResult.OK; d.Close();
                        return;
                    }
                    string norm, err;
                    if (!OnlineUpdate.TryNormalizeSourceUrl(raw, out norm, out err))
                    {
                        MessageBox.Show(d, err, "设置更新源", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        box.Focus();
                        return;
                    }
                    SetCfg.Set(OnlineUpdate.ConfigKey, norm, true);
                    d.DialogResult = DialogResult.OK; d.Close();
                };
                clearBtn.Click += delegate
                {
                    SetCfg.Set(OnlineUpdate.ConfigKey, null, true);
                    d.DialogResult = DialogResult.OK; d.Close();
                };
                bar.Controls.Add(saveBtn); bar.Controls.Add(cancelBtn); bar.Controls.Add(clearBtn);
                root.Controls.Add(tip, 0, 0);
                root.Controls.Add(box, 0, 1);
                root.Controls.Add(example, 0, 2);
                root.Controls.Add(bar, 0, 3);
                d.Controls.Add(root);
                d.AcceptButton = saveBtn; d.CancelButton = cancelBtn;
                d.Shown += delegate { box.Focus(); box.SelectionStart = box.Text.Length; };
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    // Source changed: discard any previous check/download result.
                    updateChecked = false; updateChecking = false; updateDownloading = false;
                    updateError = null; updateLatestVersion = null; updateRelease = null; updateReadyPath = null;
                    BuildPage("backup");
                    return true;
                }
            }
            return false;
        }

        void StartUpdateCheck()
        {
            if (updateChecking || updateDownloading) return;
            string src = OnlineUpdate.ResolveSourceUrl();
            if (src == null)
            {
                MessageBox.Show(this, "未配置更新源，且默认更新源不可用。\n\n请在“更新源”中填写 GitHub Releases API 或 update.json 地址。", Brand.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            updateChecking = true; updateChecked = false; updateError = null;
            updateLatestVersion = null; updateRelease = null; updateReadyPath = null;
            BuildPage("backup");
            OnlineUpdate.CheckAsync(src, delegate(OnlineUpdate.CheckResult res)
            {
                OnUi(delegate
                {
                    if (IsDisposed) return;
                    updateChecking = false; updateChecked = true;
                    if (res != null && res.Ok)
                    {
                        updateError = null;
                        updateLatestVersion = res.LatestVersion;
                        updateRelease = res.Release;
                    }
                    else
                    {
                        updateError = res != null && !string.IsNullOrEmpty(res.Error) ? res.Error : "检查更新失败。";
                        updateRelease = null;
                    }
                    if (current == "backup") BuildPage("backup");
                    // 1.0.6: one click -> confirmation popup -> automatic download and silent install.
                    if (updateRelease != null) PromptConfirmUpdateAndInstall();
                });
            });
        }

        void StartUpdateDownloadOrInstall()
        {
            if (updateChecking || updateDownloading || updateRelease == null) return;
            if (!string.IsNullOrEmpty(updateReadyPath) && File.Exists(updateReadyPath))
            {
                InstallDownloadedUpdate();
                return;
            }
            updateDownloading = true; updateError = null; updateReadyPath = null;
            Program.Log("UPDATE download start v=" + updateRelease.Version);
            BuildPage("backup");
            OnlineUpdate.ReleaseInfo rel = updateRelease;
            OnlineUpdate.DownloadAsync(rel, delegate(string path, string err)
            {
                OnUi(delegate
                {
                    if (IsDisposed) return;
                    updateDownloading = false;
                    if (string.IsNullOrEmpty(err) && !string.IsNullOrEmpty(path))
                    {
                        updateReadyPath = path;
                        Program.Log("UPDATE download done path=" + path);
                        if (current == "backup") BuildPage("backup");
                        InstallDownloadedUpdate();
                    }
                    else
                    {
                        updateError = string.IsNullOrEmpty(err) ? "下载失败。" : err;
                        Program.Log("UPDATE download failed: " + updateError);
                        if (current == "backup") BuildPage("backup");
                        MessageBox.Show(this, "下载新版本失败：\n" + updateError + "\n\n请检查网络或更新源后重试。", Brand.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                });
            });
        }

        // 1.0.6: single confirmation before the automatic download + silent install.
        void PromptConfirmUpdateAndInstall()
        {
            if (updateRelease == null) return;
            string notes = CleanNotes(updateRelease.Notes);
            string msg = "发现新版本 " + updateRelease.Version + "（当前版本 " + OnlineUpdate.CurrentVersion() + "）。\n\n" +
                "更新说明：" + notes + "\n\n" +
                "点击“确定”立即下载并自动安装：下载完成后 VineDock 会自动退出并在当前安装目录静默安装新版本，安装完成后请手动重新打开 VineDock。";
            if (MessageBox.Show(this, msg, "发现新版本 " + updateRelease.Version, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) != DialogResult.OK)
            {
                Program.Log("UPDATE prompt cancelled v=" + updateRelease.Version);
                return;
            }
            Program.Log("UPDATE prompt confirmed v=" + updateRelease.Version);
            StartUpdateDownloadOrInstall();
        }

        void InstallDownloadedUpdate()
        {
            if (string.IsNullOrEmpty(updateReadyPath) || !File.Exists(updateReadyPath))
            {
                MessageBox.Show(this, "安装包不存在，请重新检查更新并下载。", Brand.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Program.Log("UPDATE launching installer path=" + updateReadyPath);
            string err;
            if (!OnlineUpdate.LaunchInstallerAndExit(updateReadyPath, out err))
                MessageBox.Show(this, err ?? "无法启动安装程序。", Brand.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void BuildPage(string key)
        {
            ClearBody();
            current = key;
            var group=side.Group(key);
            side.Selected=group.Key;
            side.Invalidate();

            SetCard c;
            switch (key)
            {
                case "general":
                    Head("桌面偏好");
                    c = NewCard();
                    Toggle(c, "登录时打开 VineDock", SetUi.GetAutostart(), SetUi.SetAutostart);
                    Toggle(c, "显示桌面图标", !DesktopIcons.Hidden, v => DesktopIcons.SetHidden(!v));
                    PickerRow(c, "桌面整理方式", DesktopIcons.ModeLabels, DesktopIcons.ModeIndex,
                        i => DesktopIcons.SetMode(DesktopIcons.Modes[i]), "无法保存桌面整理方式");
                Link(c, DesktopIcons.RestoreLabel(), "恢复", () =>
                    DesktopIcons.Arrange("custom", msg => { if (!IsDisposed) SetStatus(msg); }));
                    AddLayoutProtection(c);
                {
                    Head("动画与性能");
                    var card=NewCard();
            StyleChoice(card,"dock-motion","图标响应",2,"柔和","自然","敏捷");
            StyleChoice(card,"quality","动画帧率上限",2,"节能 · 30","均衡 · 60","高质量 · 120","跟随显示器");
                    Toggle(card,"使用电池时限制至 30 帧",SetCfg.GetBool("battery-saver",false),v=>{
                        SetCfg.SetBool("battery-saver",v); RefreshAppearance();
                    });
                    Head("游戏与专注模式");
                    card=NewCard();
                    GameMode.LoadOptions();
                    Toggle(card,"游戏/专注时完全静默",GameMode.Silent,v=>GameMode.SaveOption("game-silent",v?"on":"off"));
                    SetRow focusRow=null, manualRow=null;
                    Action syncFocus=delegate {
                        if(focusRow==null || manualRow==null || focusRow.IsDisposed || manualRow.IsDisposed)return;
                        long seconds=(GameMode.FocusRemainingMs+999)/1000;
                        string label=GameMode.FocusActive
                            ? "剩余 "+(seconds/60).ToString("00")+":"+(seconds%60).ToString("00")+" · 结束"
                            : "开始 "+GameMode.FocusMinutes+" 分钟";
                        string gameLabel=GameMode.FocusActive?"结束专注":GameMode.On?"恢复桌面":"立即开启";
                        if(focusRow.Value!=label){focusRow.Value=label;focusRow.Invalidate();}
                        if(manualRow.Value!=gameLabel){manualRow.Value=gameLabel;manualRow.Invalidate();}
                    };
                    PickerRow(card,"专注静默时长",new[]{"25 分钟","45 分钟","60 分钟","90 分钟"},GameMode.FocusChoice,
                        i=>{bool ok=GameMode.SaveOption("game-focus-mins",i.ToString());if(ok)syncFocus();return ok;},"无法保存专注时长");
                    focusRow=Link(card,"专注模式 · 定时暂停程序坞与通知","",()=>{
                        if(GameMode.FocusActive)GameMode.StopFocus();
                        else if(MessageBox.Show(this,"专注模式将在 "+GameMode.FocusMinutes+" 分钟内暂停程序坞、灵动岛动画与通知，不退出 VineDock 进程；到点自动恢复完整桌面。\r\n\r\n是否开始？","专注模式",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes) {
                            if (GameMode.FocusActive) GameMode.StopFocus(); // a timed focus session is replaced, not stacked
                            if (GameMode.StartFocus(GameMode.FocusMinutes)) WindowState=FormWindowState.Minimized;
                            else SetStatus("无法开始专注模式");
                        }
                        syncFocus();
                    });
                    string keyGame=SetCfg.Get("hotkey-gamemode")??HotkeyHook.DefaultGameMode;
                    int gameMods,gameVk;
                    if(!HotkeyHook.TryParse(keyGame,out gameMods,out gameVk)) keyGame=HotkeyHook.DefaultGameMode;
                    manualRow=Link(card,"手动游戏模式 · "+keyGame,"",()=>{
                        if(GameMode.FocusActive)GameMode.StopFocus();
                        else if(GameMode.On)Fullscreen.ToggleGame();
                        else if(MessageBox.Show(this,"将退出 VineDock 桌面、灵动岛与后台服务，使用 Windows 原生桌面。按 "+keyGame+" 或双击托盘图标恢复。","游戏模式",MessageBoxButtons.OKCancel)==DialogResult.OK) {
                            WindowState=FormWindowState.Minimized;
                            GameMode.SetManual(true);
                        }
                        syncFocus();
                    });
                    var focusClock=new System.Windows.Forms.Timer { Interval=1000 };
                    EventHandler syncClock=delegate {
                        focusClock.Enabled=focusRow.Visible && WindowState!=FormWindowState.Minimized;
                        if(focusClock.Enabled)syncFocus();
                    };
                    focusClock.Tick+=delegate {syncFocus();};
                    focusRow.VisibleChanged+=syncClock;
                    Resize+=syncClock;
                    focusRow.Disposed+=delegate {Resize-=syncClock;focusRow.VisibleChanged-=syncClock;focusClock.Dispose();};
                    syncFocus();
                    syncClock(null,EventArgs.Empty);
                    Note("模式说明：完整桌面＝程序坞、顶栏、灵动岛与后台服务全部运行；专注模式＝定时暂停程序坞与通知，到点自动恢复，不退出进程；原生待机＝手动游戏模式下退出灵动岛与后台服务，仅保留托盘和恢复快捷键；完全退出＝在托盘右键选择，之后需重新打开 VineDock.exe。");
                    Note("游戏模式仅支持手动开启。切换到 Windows 原生桌面后，仅保留托盘与恢复快捷键。双击托盘图标可恢复。");
                }
                    Head("Keyboard shortcuts");
                    c = NewCard();
                    Info(c,"键盘操作程序坞","Ctrl + Alt + Shift + D");
                    HotkeyRow(c, "Search (Spotlight)", "hotkey-spotlight", HotkeyHook.DefaultSpotlight);
                    HotkeyRow(c, "Launchpad", "hotkey-launchpad", HotkeyHook.DefaultLaunchpad);
                    HotkeyRow(c, "Fullscreen", "hotkey-fullscreen", HotkeyHook.DefaultFullscreen);
                    HotkeyRow(c, "Screenshot", "hotkey-screenshot", HotkeyHook.DefaultScreenshot);
                    HotkeyRow(c, "Game mode", "hotkey-gamemode", HotkeyHook.DefaultGameMode);
                    Info(c, "Lock screen", "Win + L");
                    Head("统一搜索");
                    c = NewCard();
                    Info(c, "搜索入口", "Win + Space / Alt + Space / 轻点 Win 键");
                    Toggle(c, "Alt + Space 打开搜索", SetCfg.GetBool("search-alt-space", true), v => { SetCfg.SetBool("search-alt-space", v); HotkeyHook.Reload(); });
                    Toggle(c, "占用 Win + 空格打开搜索", SetCfg.GetBool("search-win-space", true), v => { SetCfg.SetBool("search-win-space", v); HotkeyHook.Reload(); });
                    string spotNow = HotkeyHook.Label("hotkey-spotlight", HotkeyHook.DefaultSpotlight).Replace(" ", "");
                    if (string.Equals(spotNow, "Win+Space", StringComparison.OrdinalIgnoreCase))
                        Note(SetCfg.GetBool("search-win-space", true)
                            ? "提示：Win + 空格与中文输入法切换冲突。当前由 VineDock 优先占用；关闭上方开关可归还系统输入法，搜索仍可从顶栏、Alt + 空格或轻点 Win 键打开。"
                            : "Win + 空格已归还系统输入法；VineDock 搜索请使用顶栏、Alt + 空格（若启用）或轻点 Win 键。");
                    Toggle(c, "轻点 Win 键打开搜索", SetCfg.GetBool("search-win-key", true), v => { SetCfg.SetBool("search-win-key", v); HotkeyHook.Reload(); });
                    Toggle(c, "Win + 1~9 打开程序坞槽位", SetCfg.GetBool("search-win-digits", true), v => { SetCfg.SetBool("search-win-digits", v); HotkeyHook.Reload(); });
                    Note("可用拼音首字母找应用，输入“灵动岛”直达设置，输入 12*8 或 25.4mm转in 计算，选择结果即可复制。");
                    Toggle(c,"顶栏搜索打开闪搜",SetCfg.GetBool("flash-bar",true),v=>SetCfg.SetBool("flash-bar",v));
                    Toggle(c,"Ctrl + Alt + 空格 打开闪搜",SetCfg.GetBool("flash-key",true),v=>{
                        SetCfg.SetBool("flash-key",v);
                        var dock=DockForm.Instance;if(dock!=null)dock.BindFlash();
                    });
                    Link(c,"闪搜 · 窗口、应用与文件","打开",FlashPanel.Toggle);
                    if(SetCfg.GetBool("flash-key",true) && DockForm.Instance!=null && !DockForm.Instance.FlashRegistered)
                        Note("快捷键暂不可用，可以从顶栏打开闪搜。");
                    string evPath = Spotlight.FindEverythingExe();
                    SetRow evRow = Link(c, "Everything 文件搜索", evPath == null ? "Windows 搜索" : "已连接 es.exe", null);
                    evRow.Click = () =>
                    {
                        using (var open = new OpenFileDialog { Title = "选择 Everything 的 es.exe", Filter = "Everything 命令行 (es.exe)|es.exe|程序 (*.exe)|*.exe" })
                        {
                            if (open.ShowDialog(this) != DialogResult.OK) return;
                            SetCfg.Set("everything-exe", open.FileName, true);
                            evRow.Value = "已连接 es.exe";
                            evRow.Invalidate();
                        }
                    };
                    Link(c, "重置 Everything 路径", "自动检测", () => { SetCfg.Set("everything-exe", "", true); BuildPage(current); });
                    break;

                case "appearance":
                    Head("桌面预览");
                    var desktopPreview=new SetDockPreview {Tag="card",Height=SetMetrics.S(224),DockSize=DockForm.CurrentSize,Magnify=DockForm.CurrentMagnify};
                    Add(desktopPreview);
                    Head("选择主题");
                    string theme = SetUi.ThemeId;
                    var themePicker = new SetThemePicker();
                    themePicker.Tag = "grid";
                    themePicker.Preview = id => { desktopPreview.Trial=id; desktopPreview.Invalidate(); };
                    themePicker.Selected=theme=="graphite"?"dark":theme=="snow"?"light":theme;
                    themePicker.Picked = id =>
                    {
                        SetCfg.Set("theme",id,false);
                        OnUi(RefreshAppearance);
                    };
                    Add(themePicker);
                    c=NewCard();
                    StyleChoice(c,"shelf-weight","收纳框文字",0,"标题加粗","常规","全部加粗");
                    StyleChoice(c,"wallpaper-contrast","混合背景描边",1,"柔和","增强");
                    AppearanceControls();

                    c = NewCard();
                    {
                        var fonts = FontChoices();
                        string curFont = SetCfg.Get("font") ?? "";
                        int fit = 0;
                        for (int i = 0; i < fonts.Length; i++) if (string.Equals(fonts[i][1], curFont, StringComparison.OrdinalIgnoreCase)) { fit = i; break; }
                        if (fit == 0 && curFont.Length > 0)
                        {
                            // Keep an already configured custom family visible instead of silently snapping to Default.
                            var list = fonts.ToList();
                            list.Insert(1, new[] { "当前字体（" + curFont + "）", curFont });
                            fonts = list.ToArray(); fit = 1;
                        }
                        PickerRow(c, "字体", fonts.Select(f => f[0]).ToArray(), fit, i =>
                        {
                            string picked = fonts[i][1];
                            SetCfg.Set("font", picked.Length == 0 ? null : picked, true);
                            Typography.SetFamily(picked);
                            // Long-lived surfaces cache Font objects, so restart once to make every window use
                            // the new typeface: dock, menu bar, island, popups and this Settings window.
                            BeginInvoke((Action)(() =>
                            {
                                SetStatus("字体已保存，VineDock 将重启以应用到所有界面…");
                                var t = new Timer { Interval = 450 };
                                t.Tick += (a, b) => { t.Stop(); t.Dispose(); SetUi.RestartApp(); };
                                t.Start();
                            }));
                            return true;
                        }, "字体切换失败。");
                    }

                    break;

                case "backup":
                    Head("VineDock");
                    c=NewCard();
                    Info(c,"当前版本",typeof(SettingsForm).Assembly.GetName().Version.ToString(3));

                    // 1.0.8: built-in default GitHub Releases source; standalone one-click button: check -> single confirm -> auto download + silent install.
                    Head("在线更新");
                    {
                        string srcUrl = OnlineUpdate.ResolveSourceUrl();
                        string customSrc = OnlineUpdate.GetSourceUrl();
                        string ver = typeof(SettingsForm).Assembly.GetName().Version.ToString(3);
                        bool busy = updateChecking || updateDownloading;
                        string btnText = updateDownloading ? "正在下载并自动安装…" : updateChecking ? "正在检查更新…" : "检查更新 v" + ver;
                        var updateBtn = new SetUpdateButton { Text = btnText };
                        updateBtn.Enabled = !busy;
                        updateBtn.Click = delegate
                        {
                            if (updateChecking || updateDownloading) return;
                            if (updateRelease != null && !string.IsNullOrEmpty(updateReadyPath) && File.Exists(updateReadyPath))
                            {
                                PromptConfirmUpdateAndInstall();
                                return;
                            }
                            if (updateRelease != null) PromptConfirmUpdateAndInstall();
                            else StartUpdateCheck();
                        };
                        Add(updateBtn);

                        if (updateDownloading) Note("正在下载更新并自动安装（网络较慢时可能需要 1–3 分钟），完成后 VineDock 会自动退出；请保持设置窗口打开。");
                        else if (updateChecking) Note("正在检查最新版本…");
                        else if (updateChecked && !string.IsNullOrEmpty(updateError)) Note("检查更新失败：" + updateError + "　请检查更新源地址或网络后重试。");
                        else if (updateRelease != null) Note("发现新版本 " + updateRelease.Version + "，点击上方按钮确认后会自动下载并静默安装。");
                        else if (updateChecked) Note("当前已是最新版本 v" + ver + "。");
                        else Note("点一下即可检查最新版本；发现新版本后只需确认一次，就会自动下载、退出并静默安装。");

                        SetCard uc = NewCard();
                        Link(uc, "更新源", OnlineUpdate.SourceKind(srcUrl) + " · 修改", delegate { EditUpdateSource(); });
                        Note((string.IsNullOrEmpty(customSrc) ? "默认更新源：" : "自定义更新源：") + ShortenText(srcUrl, 96));
                    }

                    Head("完整配置备份");
                    c=NewCard();
                    Link(c,"导出完整配置包 · 主配置 / 布局 / 图标 / 主题","导出",()=>{
                        using(var save=new SaveFileDialog{Filter="VineDock 完整备份|*.vdbackup",FileName="VineDock-完整备份.vdbackup"}){
                            if(save.ShowDialog(this)!=DialogResult.OK)return;
                            try{ConfigBackup.Export(save.FileName,AppPaths.DataDir);SetStatus("已导出完整配置包");}
                            catch(Exception ex){SetStatus("导出失败 · "+ex.Message);}
                        }
                    });
                    Link(c,"导入完整配置包并重启","导入",()=>{
                        using(var open=new OpenFileDialog{Filter="VineDock 完整备份|*.vdbackup"}){
                            if(open.ShowDialog(this)!=DialogResult.OK)return;
                            try{
                                var snapshot = ConfigBackup.Read(open.FileName);
                                if(MessageBox.Show(this,ConfigBackup.Preview(snapshot),"导入完整配置包",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                                ConfigBackup.Apply(snapshot, AppPaths.DataDir);
                                SetUi.RestartApp();
                            }catch(Exception ex){SetStatus("导入失败 · "+ex.Message);}
                        }
                    });
                    Head("联网内容");
                    c=NewCard();
                    Toggle(c,"在线获取歌词（网易云 / LRCLIB）",SetCfg.GetBool("online-lyrics",true),v=>SetCfg.SetBool("online-lyrics",v));
                    Toggle(c,"在线获取网站图标",SetCfg.GetBool("online-site-icons",true),v=>SetCfg.SetBool("online-site-icons",v));
                    Toggle(c,"使用 Google favicon 兜底",SetCfg.GetBool("online-google-favicon",true),v=>SetCfg.SetBool("online-google-favicon",v));
                    Note("关闭后只使用本地缓存与默认图标；离线时程序坞、顶栏、搜索和窗口管理保持可用。");
                    Head("一键修复中心");
                    c=NewCard();
                    Info(c,"适用场景","卡区 / 任务栏未恢复 / 资源管理器异常 / 主题布局错乱");
                    Link(c,"恢复 Windows 任务栏","恢复",()=>{
                        bool ok=RepairCenter.RestoreTaskbar();
                        SetStatus(ok?"已恢复 Windows 任务栏":"任务栏恢复失败，请重试");
                    });
                    Link(c,"重启资源管理器","重启",()=>{
                        if(MessageBox.Show(this,"重启资源管理器会短暂刷新任务栏与桌面，并关闭当前打开的资源管理器窗口。继续？","重启资源管理器",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                        SetStatus("正在重启资源管理器…");
                        System.Threading.ThreadPool.QueueUserWorkItem(_=>{
                            bool ok=RepairCenter.RestartExplorer();
                            try{if(IsHandleCreated)BeginInvoke((Action)(()=>{if(!IsDisposed)SetStatus(ok?"资源管理器已重启":"资源管理器重启失败，请稍后重试");}));}catch{}
                        });
                    });
                    Link(c,"清除光标裁剪","释放",()=>{
                        bool ok=RepairCenter.ClearCursorClip();
                        SetStatus(ok?"已清除光标裁剪":"已发送释放请求，并持续观察 3.5 秒");
                    });
                    Link(c,"重置主题与组件布局","重置",Confirm("恢复默认主题与组件布局并重启？当前组件布局会先备份为 widgets.txt.bak。",()=>RepairCenter.ResetThemeLayout()));
                    Head("主配置");
                    c=NewCard();
                    Link(c,"导出主配置","保存",()=>ManageConfig("save"));
                    Link(c,"导入可信的主配置","选择文件",()=>ManageConfig("load"));
                    if(File.Exists(AppPaths.Config+".bak")) Link(c,"恢复上次保存前的配置","恢复",Confirm("覆盖当前主配置并重启？",()=>ManageConfig("undo")));
                    else Info(c,"上次配置","暂无备份");
                    Link(c,"恢复安装默认设置，保留固定项目","恢复",Confirm("恢复安装默认设置并重启？",()=>ManageConfig("reset")));
                    Head("组件布局");
                    c=NewCard();
                    Link(c,"保存组件布局和显示选项","导出",()=>DesktopPlan.Transfer(this,false));
                    Link(c,"导入组件布局和显示选项","导入",()=>DesktopPlan.Transfer(this,true));
                    Head("本机诊断");
                    c=NewCard();
                    Link(c,"性能监控 · 进程和组件耗时","打开",()=>{ using(var monitor=new RuntimeMonitor()) monitor.ShowDialog(this); });
                    Link(c,"运行摘要 · 不含路径和窗口标题","预览并导出",()=>{
                        try {
                            var data=new List<string>{
                                "VineDock "+Application.ProductVersion,
                                "Windows "+Environment.OSVersion.Version,
                                "Theme "+Theme.Current,
                                "FPS limit "+Appearance.FrameLimit,
                                "Glass fallback "+GlassPerf.Degraded,
                                "Game mode "+GameMode.On
                            };
                            using(var self=Process.GetCurrentProcess()) {
                                data.Add("Working set MiB "+(self.WorkingSet64/1048576));
                                data.Add("Handles "+self.HandleCount);
                                data.Add("Threads "+self.Threads.Count);
                                data.Add("CPU seconds "+self.TotalProcessorTime.TotalSeconds.ToString("F2"));
                            }
                            foreach(var screen in Screen.AllScreens) data.Add("Display "+screen.Bounds.Size);
                            if(MessageBox.Show(this,"导出前预览（已排除路径与窗口标题）：\r\n\r\n"+string.Join("\r\n",data.ToArray())+"\r\n\r\n确认导出？","运行摘要",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                            using(var file=new SaveFileDialog {Filter="文本文件|*.txt",FileName="VineDock-diagnostics.txt"}) {
                                if(file.ShowDialog(this)!=DialogResult.OK)return;
                                File.WriteAllLines(file.FileName,data.ToArray(),Encoding.UTF8);
                            }
                            SetStatus("已导出本机摘要");
                        } catch(Exception ex){SetStatus("导出失败 · "+ex.Message);}
                    });
                    Link(c,"预览脱敏日志","打开预览",()=>ShowLogPreview(this));
                    Link(c,"原始日志目录（未脱敏，分享前请使用上方预览）","打开目录",()=>{
                        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Brand.Slug);
                        if(!Directory.Exists(dir)){SetStatus("还没有生成日志。");return;}
                        try {Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});}catch(Exception ex){SetStatus(ex.Message);}
                    });
                    break;
                case "dock":
                    Head("显示器");
                    c=NewCard();
                    var screens=Screen.AllScreens;
                    var monitorLabels=new List<string>{"跟随主显示器"};
                    int activeScreen=0;
                    foreach(var display in screens){
                        monitorLabels.Add(display.DeviceName+" · "+display.Bounds.Width+" × "+display.Bounds.Height);
                        if(display.DeviceName==DockForm.DockMonitor)activeScreen=monitorLabels.Count-1;
                    }
                    PickerRow(c,"程序坞位置",monitorLabels.ToArray(),activeScreen,i=>{
                        var form=DockForm.Instance;
                        if(form==null)return false;
                        form.ChangeMonitor(i==0?"":screens[i-1].DeviceName);
                        BeginInvoke((Action)(()=>BuildPage("dock")));
                        return true;
                    },"切换显示器失败");
                    Info(c, "当前显示器", DockForm.DockScreen.DeviceName + " · " + DockForm.DockScreen.Bounds.Width + " × " + DockForm.DockScreen.Bounds.Height);
                    Link(c, "把程序坞移到鼠标所在显示器", "立即移动", () => {
                        var form = DockForm.Instance;
                        if (form == null || !form.MoveToCursorScreen()) return;
                        BeginInvoke((Action)(() => BuildPage("dock")));
                    });
                    Head("Dock");
                    {
                        var prev = new SetDockPreview();
                        prev.Tag = "card";
                        prev.DockSize = DockForm.CurrentSize; prev.Magnify = DockForm.CurrentMagnify;
                        Add(prev);
                        double lastMag = DockForm.CurrentMagnify > 1.0 ? DockForm.CurrentMagnify : 1.75;
                        double sizeSpan = DockForm.MaxSize - DockForm.MinSize, magLo = 1.2, magSpan = DockForm.MaxMagnify - 1.2;
                        SetCard dc = NewCard();
                        string[] tools={"auto","light","original"};
                        PickerRow(dc,"固定工具图标",new[]{"跟随主题","浅色","原始图标"},Math.Max(0,Array.IndexOf(tools,SetCfg.Get("dock-tool-style"))),
                            i=>{SetCfg.Set("dock-tool-style",tools[i],false);if(DockForm.Instance!=null)DockForm.Instance.RefreshWallpaperInk();return true;},"无法更改图标样式");
                        SetSlider magSlider = null;
                        Action<int,double> push=(sz,mg)=>{
                            if(prev.DockSize==sz && Math.Abs(prev.Magnify-mg)<.0001)return;
                            prev.DockSize=sz;prev.Magnify=mg;prev.Invalidate();
                        };
                        Action commit=()=>{
                            if(prev.DockSize!=DockForm.CurrentSize || Math.Abs(prev.Magnify-DockForm.CurrentMagnify)>.0001)
                                DockForm.Instance.ApplyDockSize(prev.DockSize,prev.Magnify);
                        };
                        SetRow sizeRow=SliderRow(dc, "Size", (DockForm.CurrentSize - DockForm.MinSize) / sizeSpan, true,
                            v => push((int)Math.Round(DockForm.MinSize + v * sizeSpan), DockForm.CurrentMagnify));
                        ((SetSlider)sizeRow.Widget).Released=commit;
                        bool magOn = DockForm.CurrentMagnify > 1.0 + 0.001;
                        Toggle(dc, "Magnification", magOn, on =>
                        {
                            if (magSlider != null) magSlider.Enabled = on;
                            push(DockForm.CurrentSize, on ? lastMag : 1.0);commit();
                        });
                        SetRow mr = SliderRow(dc, "Magnification amount", Math.Max(0, (lastMag - magLo) / magSpan), magOn, v =>
                        {
                            lastMag = magLo + v * magSpan;
                            push(DockForm.CurrentSize, lastMag);
                        });
                        magSlider = (SetSlider)mr.Widget;magSlider.Released=commit;
                    }
                    c = NewCard();
                    Toggle(c, "Show Dock", DockForm.ShowDockOn, v => DockForm.Instance.SetDockVisible(v));
                    Toggle(c, "智能自动隐藏（贴边唤出）", DockForm.AutoHideDock, v => { if (DockForm.Instance != null) DockForm.Instance.SetAutoHide(v); });
                    {
                        int[] ad = { 300, 600, 900, 1200 };
                        int adi = Array.IndexOf(ad, DockForm.AutoHideDelayMs); if (adi < 0) adi = 1;
                        PickerRow(c, "自动隐藏延迟", new[] { "0.3 秒", "0.6 秒", "0.9 秒", "1.2 秒" }, adi,
                            i => { if (DockForm.Instance != null) DockForm.Instance.SetAutoHideDelay(ad[i]); return true; }, "无法设置自动隐藏延迟");
                    }
                    Toggle(c, "Show Launchpad button in Dock", DockForm.Instance.LaunchpadPinned, v => DockForm.Instance.SetLaunchpadButton(v));
                    Toggle(c, "Show Start icon in Dock", SetCfg.GetBool("show-start-icon", true), v => DockForm.Instance.SetStartIcon(v));
                    Toggle(c, "Minimize windows into the Dock (as thumbnails)", MinimizedDock.On, v => { SetCfg.SetBool("minimize-to-dock", v); if (!v) MinimizedDock.Prune(); DockForm.Instance.RebuildSoon(); });
                    Toggle(c, "Show window previews on hover", SetCfg.GetBool("window-previews", true), v => SetCfg.SetBool("window-previews", v));
                    Toggle(c, "Open folder fans on click instead of hover", SetCfg.GetBool("fan-click", false), v => SetCfg.SetBool("fan-click", v));
                    Head("Windows taskbar");
                    c = NewCard();
                    Toggle(c, "Hide the Windows taskbar while VineDock runs", SetCfg.GetBool("hide-taskbar", true), v => { SetCfg.SetBool("hide-taskbar", v); if (DockForm.Instance != null) DockForm.Instance.ApplyHideTaskbar(v); });
                    break;

                case "menubar":
                    Head("Menu bar size");
                    c = NewCard();
                    { int[] sc = { 100, 110, 115, 125, 150, 175, 200 }; int cur = 110; int parsed; if (int.TryParse(SetCfg.Get("bar-scale"), out parsed)) cur = parsed; cur = Math.Max(100, Math.Min(200, cur)); int si = Array.IndexOf(sc, cur); if (si < 0) si = Array.IndexOf(sc, 110);
                      PickerRow(c, "Bar height, text and icons", sc.Select(v => v == 110 ? Zh.T("110% (default)") : v + "%").ToArray(), si, i => { SetCfg.Set("bar-scale", sc[i].ToString(), false); TopBar.ApplyScaleNow(); return true; }, "Couldn't change the menu bar size."); }

                    {
                        string[] inks={"auto","light","dark"},shades={"clear","soft","strong"};
                        PickerRow(c,"顶栏文字与图标",new[]{"跟随壁纸","浅色","深色"},Math.Max(0,Array.IndexOf(inks,SetCfg.Get("bar-ink"))),
                            i=>{SetCfg.Set("bar-ink",inks[i],false);return true;},"无法更改顶栏文字颜色");
                        PickerRow(c,"顶栏底色",new[]{"透明","轻雾 15%","柔雾 30%"},Math.Max(0,Array.IndexOf(shades,SetCfg.Get("bar-shade"))),
                            i=>{SetCfg.Set("bar-shade",shades[i],false);return true;},"无法更改顶栏底色");
                    }
                    Head("Status readouts");
                    c = NewCard();
                    Toggle(c, "CPU usage", SetCfg.GetBool("stats-cpu", true), v => SetCfg.SetBool("stats-cpu", v));
                    Toggle(c, "Memory (RAM) usage", SetCfg.GetBool("stats-ram", true), v => SetCfg.SetBool("stats-ram", v));
                    Toggle(c, "Disk usage", SetCfg.GetBool("stats-disk", false), v => SetCfg.SetBool("stats-disk", v));
                    Toggle(c, "Network speed", SetCfg.GetBool("stats-net", false), v => SetCfg.SetBool("stats-net", v));
                    { string[] nmv = { "both", "down", "up" }; int ni = Array.IndexOf(nmv, SetCfg.Get("stats-net-mode") ?? "both"); PickerRow(c, "Network speed shows", new[] { "Download and upload", "Download only", "Upload only" }, ni < 0 ? 0 : ni, i => { SetCfg.Set("stats-net-mode", nmv[i], false); return true; }, Zh.T("Couldn't change the network display.")); }
                    Toggle(c, "Arrows next to network speed", SetCfg.GetBool("stats-net-arrows", true), v => SetCfg.SetBool("stats-net-arrows", v));

                    Head("Order of items on the right");
                    c = NewCard();
                    {
                        var names = new Dictionary<string, string> { { "clock", "Date & time" }, { "timer", "计时器" }, { "shutdown", "关机倒计时" }, { "profile", "Account picture" }, { "bell", "Notifications" }, { "screenshot", "Screenshot button" }, { "record", "Screen record button" },
                            { "control", "Control Center" }, { "search", "Search" }, { "battery", "Battery" }, { "apps", "后台应用" }, { "wifi", "Network" }, { "sound", "Volume" }, { "bluetooth", "Bluetooth" }, { "display", "显示器" }, { "stats", "Status readouts (CPU, memory...)" } };
                        var order = BarLayout.Order();
                        var posOpts = Enumerable.Range(1, order.Count).Select(n => n == 1 ? Zh.T("1 (far right)") : n == order.Count ? Zh.F("{0} (leftmost)", n) : n.ToString()).ToArray();
                        for (int oi = 0; oi < order.Count; oi++)
                        {
                            string oid = order[oi];
                            string label;
                            if (!names.TryGetValue(oid, out label)) label = oid;
                            PickerRow(c, label, posOpts, oi, pos => { BarLayout.Move(oid, pos); BeginInvoke((Action)(() => BuildPage("menubar"))); return true; }, Zh.T("Couldn't move that item."));
                        }
                        { int[] tr = { -1, 0, 2, 4, 6, 8, 10 }; string rawTrim = SetCfg.Get("bar-reserve-trim"); int tc = 0; if (!string.IsNullOrEmpty(rawTrim)) int.TryParse(rawTrim, out tc); int ti = Array.IndexOf(tr, tc); if (ti < 0) ti = 0;
                          PickerRow(c, "菜单栏下方预留空间", tr.Select(v => v < 0 ? Zh.T("不预留，桌面图标会贴到屏幕顶部") : v == 0 ? Zh.T("完整菜单栏高度") : Zh.F("菜单栏高度减 {0} px", v)).ToArray(), ti, i => { SetCfg.Set("bar-reserve-trim", tr[i].ToString(), false); TopBar.ReserveNow(); return true; }, Zh.T("无法修改预留空间。")); }
                        { var scr = Screen.AllScreens; string cm = SetCfg.Get("bar-monitor"); int mi = 0;
                          for (int k = 0; k < scr.Length; k++) if (string.Equals(scr[k].DeviceName, cm, StringComparison.OrdinalIgnoreCase)) mi = k + 1;
                          var mo = new List<string> { Zh.T("Main display (default)") };
                          for (int k = 0; k < scr.Length; k++) mo.Add(scr[k].Primary ? Zh.F("Display {0} ({1}x{2}) - main", k + 1, scr[k].Bounds.Width, scr[k].Bounds.Height) : Zh.F("Display {0} ({1}x{2})", k + 1, scr[k].Bounds.Width, scr[k].Bounds.Height));
                          PickerRow(c, "Menu bar display", mo.ToArray(), mi, i => { SetCfg.Set("bar-monitor", i == 0 ? "" : scr[i - 1].DeviceName, false); return true; }, Zh.T("Couldn't change the display.")); }
                        { int[] sp = { 0, 2, 4, 6, 8, 10, 14, 18, 24 }; string raw = SetCfg.Get("bar-spacing"); int cur = 6; if (!string.IsNullOrEmpty(raw)) int.TryParse(raw, out cur); int si = Array.IndexOf(sp, cur); if (si < 0) si = 3;
                          PickerRow(c, "Extra spacing between items", sp.Select(v => v == 0 ? Zh.T("No extra spacing") : v + " px").ToArray(), si, i => { SetCfg.Set("bar-spacing", sp[i].ToString(), false); return true; }, Zh.T("Couldn't change the spacing.")); }
                        Link(c, "Reset order", null, () => { SetCfg.Set("bar-order", string.Join(",", BarLayout.BarDefaultOrder), false); SetCfg.Set("bar-spacing", "6", false); BuildPage("menubar"); });
                    }

                    Head("Menu bar buttons");
                    c = NewCard();
                    Toggle(c, "Screenshot button", ScreenCapture.BarShot, v => ScreenCapture.BarShot = v);
                    Toggle(c, "Screen record button", ScreenCapture.BarRec, v => ScreenCapture.BarRec = v);

                    break;

                case "controls":
                {
                    SetCard card;
            Head("控制中心 · 快捷按钮顺序");
            card=NewCard();
            for(int pos=0;pos<5;pos++)
            {
                int slot=pos;
                PickerRow(card,"位置 "+(pos+1),new[]{"电脑热点","浅色","夜览","程序坞","小组件"},Appearance.Slot(pos),item=>{
                    OnUi(()=>{Appearance.Move(slot,item);ReapplyTheme();});
                    return true;
                },"排序失败");
            }
                    Head("面板内容");
                    c=NewCard();
                    foreach(string id in ControlCenterPanel.EditKeys){
                        string tile=id;
                        Toggle(c,"显示"+ControlCenterPanel.EditLabel(tile)+"入口",ControlCenterPanel.IsShown(tile),v=>ControlCenterPanel.SetShown(tile,v));
                    }
                    Note("下次打开控制中心时生效。点击截屏会保存图片并复制，点击屏幕录制可开始或停止录制。");

                    break;
                }

                case "island":
                    Head("外观");
                    c = NewCard();
                    Toggle(c,"显示灵动岛",IslandCfg.Enabled,v=>{
                        SetCfg.SetBool("island-enabled",v);
                        IslandForm.ApplySettings();
                        OnUi(()=>{if(current=="island") BuildPage(current);});
                    });
                    if(!IslandCfg.Enabled)Note("灵动岛已关闭。下方偏好会保存，开启后生效。");
                    Info(c, "跟随外观主题", VineWidget.Themes.Get(VineWidgetTheme.CurrentWidgetTheme()).Name);
                    {
                        string[] mats = { "none", "matte", "acrylic" };
                        string[] names = { "无", "磨砂", "亚克力" };
                        int mi = Array.IndexOf(mats, IslandCfg.Material);
                        if (mi < 0) mi = 0;
                        PickerRow(c, "材质", names, mi, i =>
                        {
                            SetCfg.Set("island-material", mats[i], false);
                            IslandForm.SyncAppearance();
                            return true;
                        }, "无法保存材质。");
                    }
                    {
                        string[] shapes = { "notch", "pill" };
                        string[] names = { "刘海", "胶囊" };
                        int si = Array.IndexOf(shapes, IslandCfg.Shape);
                        if (si < 0) si = 0;
                        PickerRow(c, "形状", names, si, i =>
                        {
                            SetCfg.Set("island-shape", shapes[i], false);
                            IslandForm.SyncAppearance();
                            return true;
                        }, "无法保存形状。");
                    }
                    int nextSize=IslandCfg.SizePct;
                    SetRow sizeLabel=null;
                    SetRow islandSize=SliderRow(c, "大小", (IslandCfg.SizePct - 80) / 60f, true, v =>
                    {
                        int pct = (int)Math.Round(80 + Math.Max(0f, Math.Min(1f, v)) * 60);
                        pct = (int)(Math.Round(pct / 5f) * 5);
                        if(nextSize==pct)return;
                        nextSize=pct;
                        if(sizeLabel!=null){sizeLabel.Value=pct+"%";sizeLabel.Invalidate();}
                    });
                    sizeLabel=Info(c,"展开尺寸",nextSize+"%");
                    ((SetSlider)islandSize.Widget).Released=delegate{
                        if(IslandCfg.SizePct==nextSize)return;
                        SetCfg.Set("island-size",nextSize.ToString(),false);
                        IslandForm.SyncAppearance();
                    };
                    Link(c, "恢复默认", null, () =>
                    {
                        IslandCfg.Reset();
                        IslandForm.ApplySettings();
                        BuildPage("island");
                    });

                    Head("提醒");
                    c=NewCard();
                    Toggle(c,"下载完成提示 · 默认下载文件夹",SetCfg.GetBool("island-download-alert",false),v=>SetCfg.SetBool("island-download-alert",v));
                    Toggle(c,"截图保存提示 · 图片下的 Screenshots",SetCfg.GetBool("island-shot-alert",false),v=>SetCfg.SetBool("island-shot-alert",v));
                    Toggle(c,"蓝牙连接提示",SetCfg.GetBool("island-bt",false),v=>SetCfg.SetBool("island-bt",v));
                    Toggle(c,"音量与静音提示",SetCfg.GetBool("island-sound-alert",true),v=>SetCfg.SetBool("island-sound-alert",v));
                    Toggle(c,"充电与低电量提示",SetCfg.GetBool("island-power-alert",true),v=>SetCfg.SetBool("island-power-alert",v));
                    Note("点击灵动岛的「工具」或右键打开暂存、下载和日程提醒。文件可直接拖到岛上，退出后清空暂存路径。");
                    Head("专注倒计时");
                    c=NewCard();
                    long ends;
                    if(long.TryParse(SetCfg.Get("focus-end"),out ends) && ends>DateTime.UtcNow.Ticks && ends<=DateTime.MaxValue.Ticks){
                        Info(c,"结束时间",new DateTime(ends,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm"));
                        Link(c,"结束倒计时","取消",()=>SetFocusMinutes(0));
                    } else if(FocusClock.ReadTicks("focus-held")>0){
                        long remaining=FocusClock.ReadTicks("focus-held");
                        Info(c,"已暂停","剩余 "+Math.Ceiling(remaining/(double)TimeSpan.TicksPerMinute)+" 分钟");
                        Link(c,"继续倒计时","继续",()=>{
                            long paused=FocusClock.ReadTicks("focus-held");
                            if(paused>0 && string.IsNullOrEmpty(SetCfg.Get("focus-end")) &&
                                !FocusClock.Save(DateTime.UtcNow.Ticks+paused,0,FocusClock.ReadTicks("focus-total"),SetCfg.Get("focus-break")=="1"))
                                MessageBox.Show(this,"无法继续倒计时，请检查设置文件的写入权限。");
                            IslandForm.ApplySettings();BuildPage("island");
                        });
                        Link(c,"结束倒计时","取消",()=>SetFocusMinutes(0));
                    } else if(!IslandCfg.Enabled) Info(c,"专注与短休息","开启灵动岛后可开始计时");
                    else {
                        Link(c,"专注","25 分钟",()=>SetFocusMinutes(25));
                        Link(c,"短休息","5 分钟",()=>SetFocusMinutes(5));
                    }

                    Head("位置");
                    c = NewCard();
                    Info(c, "显示屏", "跟随主屏");
                    {
                        string[] docks = { "top", "bottom", "left", "right" };
                        string[] names = { "顶部", "底部", "左侧", "右侧" };
                        int di = Array.IndexOf(docks, IslandCfg.Dock);
                        if (di < 0) di = 0;
                        PickerRow(c, "停靠", names, di, i =>
                        {
                            SetCfg.Set("island-dock", docks[i], false);
                            IslandForm.ApplySettings();
                            return true;
                        }, "无法保存停靠位置。");
                        if (IslandCfg.Dock == "left" || IslandCfg.Dock == "right")
                            Note("侧边停靠时，音乐面板变为竖排双栏歌词，收起态显示一列竖排歌词与律动条；工具页和专注面板仍使用横向布局。");
                    }
                    SetRow positionLabel=null;
                    int nextOffset=IslandCfg.OffsetPct;
                    SetRow islandPosition=SliderRow(c, "位置偏移", (IslandCfg.OffsetPct + 100) / 200f, true, v =>
                    {
                        int pct = (int)Math.Round(-100 + Math.Max(0f, Math.Min(1f, v)) * 200);
                        if(nextOffset==pct)return;
                        nextOffset=pct;
                        if(positionLabel!=null){positionLabel.Value=pct.ToString("+0;-0;0")+"%";positionLabel.Invalidate();}
                    });
                    ((SetSlider)islandPosition.Widget).Released=delegate{
                        if(IslandCfg.OffsetPct==nextOffset)return;
                        SetCfg.Set("island-offset",nextOffset.ToString(),false);
                        IslandForm.SyncAppearance();
                    };
                    positionLabel=Info(c,"当前偏移",IslandCfg.OffsetPct.ToString("+0;-0;0")+"%");
                    Link(c, "恢复居中", null, () =>
                    {
                        SetCfg.Set("island-offset", "0", false);
                        IslandForm.ApplySettings();
                        BuildPage("island");
                    });
                    Toggle(c, "嵌入顶栏并置顶", IslandCfg.TopBarFit, v =>
                    {
                        SetCfg.SetBool("island-topbar-fit", v);
                        IslandForm.ApplySettings();
                    });

                    if(IslandApp.Available) Toggle(c, "独立灵动岛 App", IslandApp.Standalone, v =>
                    {
                        SetCfg.SetBool("island-standalone", v);
                        if (v)
                        {
                            if (IslandCfg.Enabled) IslandApp.Start();
                        }
                        else
                        {
                            IslandApp.Stop();
                        }
                        IslandForm.ApplySettings();
                        BuildPage("island");
                    });
                    if (!IslandApp.Available)
                        Note("当前目录没有 VineIsland.exe，独立模式不可用，请使用完整安装包。");

                    Head("音乐");
                    c = NewCard();

                    Note("在可跳转的进度条上滚动可快进或后退 5 秒，按住 Shift 滚动微调 1 秒。悬停查看目标歌词。顶部、底部停靠收起时显示单行歌词和律动条；侧边停靠时显示竖排双栏歌词。");
                    Toggle(c, "展开时显示歌词", IslandCfg.PanelLyrics, v =>
                    {
                        SetCfg.SetBool("island-panel-lyrics", v);
                        IslandForm.ApplySettings();
                    });
                    Toggle(c, "收起时显示单行歌词", IslandCfg.CollapsedLyrics, v =>
                    {
                        SetCfg.SetBool("island-collapsed-lyrics", v);
                        IslandForm.ApplySettings();
                    });
                    Toggle(c, "有逐字时间时高亮歌词", IslandCfg.WordLyrics, v =>
                    {
                        SetCfg.SetBool("island-word-lyrics", v);
                        IslandForm.ApplySettings();
                    });
                    StepperRow(c, "时间偏移", IslandCfg.LyricOffset, 0.05, -3, 3,
                        v => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " 秒",
                        v =>
                        {
                            SetCfg.Set("island-lyric-offset", v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), false);
                            IslandForm.ApplySettings();
                        });
                    break;

                case "widgets":
                    {
                        var panel = new VineWidget.WidgetSettingsPanel();
                        panel.Height = 700;
                        panel.Tag = "full"; // the control centre owns the whole content pane and scrolls inside
                        Add(panel);
                        widgetPanel = panel;
                    }
                    break;

                case "launchpad":
                    Head("启动台图标");
                    c = NewCard();
                    {
                        Note("窗口尺寸、图标大小与每行列数均固定，内容超出时上下滚动。");
                        // 不分类：所有程序一个网格；按分类：回到 我的软件 / 系统自带 两栏。
                        bool split = string.Equals(SetCfg.Get("launchpad-split"), "on", StringComparison.OrdinalIgnoreCase);
                        PickerRow(c, "显示方式", new string[] { "不分类", "按用途分类" }, split ? 1 : 0, i =>
                        {
                            SetCfg.Set("launchpad-split", i == 1 ? "on" : null, false);
                            MissionControl.RefreshLaunchpadGrid();
                            return true;
                        }, "无法修改启动台显示方式。");
                    }

                    Head("排列方式");
                    c = NewCard();
                    {
                        string[] modes = { "name-asc", "date-new", "date-old", "custom" };
                        string[] names = { "按名称", "最近使用优先", "最早使用优先", "自定义顺序" };
                        int mi = Array.IndexOf(modes, LaunchpadOrder.Mode); if (mi < 0) mi = 0;
                        PickerRow(c, "排序方式", names, mi, i =>
                        {
                            LaunchpadOrder.Mode = modes[i];
                            MissionControl.RefreshLaunchpadGrid();
                            return true;
                        }, "无法保存启动台排序方式。");
                    }

                    Head("打开启动台");
                    c = NewCard();
                    Link(c, "启动台（所有应用）", null, () => MissionControl.Toggle(true));
                    break;

            }
            Relayout();
        }
    }
}
