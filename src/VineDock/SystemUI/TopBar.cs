// macOS-style menu bar along the top of the screen, with working dropdown menus.
// The logo, File, Edit, View and Window menus act on the app that was in front when the menu opened.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    sealed class MenuEntry
    {
        public string Text;
        public string Shortcut;
        public Action Action;
        public bool Separator;
        public bool Disabled;
        public bool Checked;
        public Color? Dot; // colour swatch drawn at the right edge

        public static MenuEntry Sep() { return new MenuEntry { Separator = true }; }

        public static MenuEntry Item(string text, string shortcut, Action action)
        {
            return new MenuEntry { Text = text, Shortcut = shortcut, Action = action, Disabled = action == null };
        }
    }

    // The frosted dropdown. Never takes focus, so the app underneath keeps receiving the menu's keystrokes.
    sealed class MenuPopup : Form
    {
        // Metrics in base pixels; msc multiplies them so dropdowns grow with the menu bar.
        const int ItemHeight = Tokens.ControlSm, SepHeight = 10, PadY = Tokens.Space2, PadX = Tokens.Space4, Radius = Tokens.RadiusControl;
        readonly float msc;

        readonly List<MenuEntry> entries;
        readonly Action closed;
        readonly Rectangle[] rows;
        readonly Timer timer = new Timer();
        readonly Font font;
        readonly int barHeight;
        Surface surface;
        Bitmap backdrop;
        public bool launchpadGlass; // dock menu: Launchpad-style glass (set before the window is shown)
        int hover = -1;
        bool wasDown;
        int blurDivisor;

        // Blurred snapshot of the desktop behind the menu, taken at its FINAL position (callers move it after
        // construction) and before it becomes visible.
        void CaptureBackdrop()
        {
            if (backdrop != null) { backdrop.Dispose(); backdrop = null; }
            try
            {
                // Capture a margin around the menu so the blur has real neighbours at the edges (like Launchpad'msc
                // full-screen capture), then crop back to the menu.
                Rectangle vs = SystemInformation.VirtualScreen;
                Rectangle cap = Rectangle.Intersect(Rectangle.Inflate(Bounds, 64, 64), vs);
                using (var shot = new Bitmap(cap.Width, cap.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                {
                    using (Graphics sg = Graphics.FromImage(shot)) sg.CopyFromScreen(cap.Location, Point.Empty, cap.Size);
                    using (Bitmap big = GlassPanel.BlurBitmap(shot, blurDivisor))
                    {
                        var crop = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                        using (Graphics cg = Graphics.FromImage(crop)) cg.DrawImage(big, new Rectangle(0, 0, Width, Height), new Rectangle(Left - cap.Left, Top - cap.Top, Width, Height), GraphicsUnit.Pixel);
                        backdrop = crop;
                    }
                }
            }
            catch { backdrop = null; }
        }

        // Open: a ~120 ms ease-out fade of the whole window. Dismiss: an ~80 ms fade. Only the window opacity changes
        // per frame (the bitmap and the blur window stay put), so it costs next to nothing.
        const double FadeInMs = 120, FadeOutMs = 80;
        readonly Stopwatch clock = Stopwatch.StartNew();
        double animStart;
        bool closing, faded;

        public MenuPopup(List<MenuEntry> entries, Point anchor, int barHeight, Action closed, int blurDivisor = 20, int bottomLimit = int.MaxValue)
        {
            this.entries = entries;
            this.closed = closed;
            this.barHeight = barHeight;
            msc = Math.Max(1f, Math.Min(2f, TopBar.BarScale));
            font = Typography.Text(9.75f * msc);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;

            float textW = 0, shortcutW = 0;
            using (var probe = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(probe))
            {
                foreach (MenuEntry e in entries.Where(x => !x.Separator))
                {
                    textW = Math.Max(textW, g.MeasureString(Zh.T(e.Text), font).Width);
                    if (!string.IsNullOrEmpty(e.Shortcut)) shortcutW = Math.Max(shortcutW, g.MeasureString(e.Shortcut, font).Width);
                }
            }

            // Add a small right-side buffer: WinForms scales the menu font when the handle is created, so
            // MeasureString above can be narrower than the text actually painted. Without it the last
            // Chinese character of a long item ("退出 VineDock 桌面") gets clipped by the menu edge.
            int width = Math.Max((int)Math.Round(210 * msc), (int)Math.Round(PadX * 2 * msc + 18 * msc + textW + (shortcutW > 0 ? 28 * msc + shortcutW : 0))) + (int)Math.Round(36 * msc);
            rows = new Rectangle[entries.Count];
            int y = (int)Math.Round(PadY * msc);
            for (int i = 0; i < entries.Count; i++)
            {
                int h = entries[i].Separator ? (int)Math.Round(SepHeight * msc) : (int)Math.Round(ItemHeight * msc);
                rows[i] = new Rectangle(0, y, width, h);
                y += h;
            }
            int height = y + (int)Math.Round(PadY * msc);

            Rectangle area = Screen.FromPoint(anchor).Bounds;
            int left = Math.Max(area.Left + 4, Math.Min(anchor.X, area.Right - width - 4));
            // Keep the whole menu above the screen edge (and above the dock when given): flip upward, else shift.
            int top = anchor.Y;
            int limit = Math.Min(area.Bottom - 4, bottomLimit);
            if (top + height > limit)
            {
                int up = anchor.Y - height - 4;
                top = (up >= area.Top + 4 && up + height <= limit) ? up : Math.Max(area.Top + 4, limit - height);
            }
            Bounds = new Rectangle(left, top, width, height);

            this.blurDivisor = blurDivisor;

            timer.Interval = 16;
            timer.Tick += (sender, e) => Poll();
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
            CaptureBackdrop();
            animStart = clock.Elapsed.TotalMilliseconds;
            if (vsync == null) vsync = new VsyncDriver(this, AnimateFade);
            Redraw();
            vsync.Wake(); // fade in at the display'msc refresh rate
        }

        VsyncDriver vsync;

        // Fades the menu out, then closes it. Picking an item still closes at once.
        void Dismiss()
        {
            if (closing) return;
            closing = true;
            animStart = clock.Elapsed.TotalMilliseconds;
            vsync.Wake();
        }

        byte Opacity255()
        {
            double t = (clock.Elapsed.TotalMilliseconds - animStart) / (closing ? FadeOutMs : FadeInMs);
            t = Math.Max(0, Math.Min(1, t));
            if (closing) return (byte)Math.Round(255 * (1 - t));
            double eased = 1 - Math.Pow(1 - t, 3);
            return (byte)Math.Round(255 * eased);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;

            int index = RowAt(e.Location);
            if (index < 0 || entries[index].Separator || entries[index].Disabled) return;

            MenuEntry entry = entries[index];
            Action action = entry.Action;
            Close();
            if (action != null) { try { action(); } catch (Exception ex) { Program.Log("Menu action failed: " + ex); } }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            vsync.Dispose();
            base.OnFormClosed(e);
            MemTrim.Soon(400);
            if (closed != null) closed();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                if (surface != null) surface.Dispose();
                if (backdrop != null) backdrop.Dispose();
            }
            base.Dispose(disposing);
        }

        int RowAt(Point p)
        {
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].Contains(p)) return i;
            return -1;
        }

        // Tracks hover and closes the menu on a click outside it. Clicks on the bar are left to the bar.
        void Poll()
        {
            NativeMethods.POINT p;
            NativeMethods.GetCursorPos(out p);
            Point screen = new Point(p.X, p.Y);

            int index = Bounds.Contains(screen) ? RowAt(PointToClient(screen)) : -1;
            if (index >= 0 && (entries[index].Separator || entries[index].Disabled)) index = -1;
            if (index != hover)
            {
                hover = index;
                Redraw();
            }

            bool down = (Win32.GetAsyncKeyState(0x01) & 0x8000) != 0 || (Win32.GetAsyncKeyState(0x02) & 0x8000) != 0;
            if (down && !wasDown && !Bounds.Contains(screen) && screen.Y >= barHeight) Dismiss();
            wasDown = down;
            if ((Win32.GetAsyncKeyState(0x1B) & 0x8000) != 0) Dismiss(); // Esc
        }

        // One fade step per display refresh; the driver goes back to sleep once the fade ends.
        void AnimateFade()
        {
            if (IsDisposed || !IsHandleCreated) return;
            byte opacity = Opacity255();
            if (surface != null) surface.Present(Handle, Left, Top, opacity);
            if (closing && opacity == 0) { vsync.Sleep(); Close(); return; }
            if (!closing && opacity == 255) { faded = true; vsync.Sleep(); }
        }

        void Redraw()
        {
            if (!IsHandleCreated) return;
            if (surface == null) surface = new Surface(Width, Height);

            bool light = Theme.Light; // white in light mode, dark grey in dark mode
            Color text = light ? Palette.TextPrimary : Palette.TextPrimaryDark;
            Color muted = light ? Palette.TextSecondary : Palette.TextSecondaryDark;
            Color separator = light ? Palette.SeparatorLight : Palette.SeparatorDark;
            Color highlight = light ? Palette.MenuHoverLight : Palette.MenuHoverDark; // translucent grey, no blue
            float px = PadX * msc;

            using (Graphics g = surface.Begin())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Typography.Prepare(g);

                GlassPanel.DrawMenuGlass(g, new Rectangle(0, 0, Width - 1, Height - 1), Radius * msc, backdrop, Point.Empty, light);

                var left = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
                var right = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap };

                for (int i = 0; i < entries.Count; i++)
                {
                    MenuEntry e = entries[i];
                    Rectangle row = rows[i];

                    if (e.Separator)
                    {
                        using (var pen = new Pen(separator))
                            g.DrawLine(pen, px, row.Top + row.Height / 2, Width - px, row.Top + row.Height / 2);
                        continue;
                    }

                    bool hot = i == hover;
                    if (hot)
                    {
                        var hl = new RectangleF(6 * msc, row.Top, Width - 12 * msc, row.Height);
                        using (GraphicsPath hp = Layered.RoundedRect(hl, 5 * msc))
                        using (var b = new SolidBrush(highlight))
                            g.FillPath(b, hp);
                    }

                    Color main = hot ? (light ? text : Palette.TextOnAccent) : (e.Disabled ? muted : text);
                    Color sub = hot ? (light ? muted : Palette.White(210)) : muted;
                    using (var mb = new SolidBrush(main))
                    using (var sb = new SolidBrush(sub))
                    {
                        if (e.Checked) Gfx.DrawString(g, "✓", font, mb, new RectangleF(px - 4 * msc, row.Top, 18 * msc, row.Height), left);
                        float textLeft = px + 18 * msc;
                        Gfx.DrawString(g, e.Text, font, mb, new RectangleF(textLeft, row.Top, Width - px - textLeft, row.Height), left);
                        if (!string.IsNullOrEmpty(e.Shortcut))
                            Gfx.DrawString(g, e.Shortcut, font, sb, new RectangleF(px, row.Top, Width - px * 2, row.Height), right);
                        if (e.Dot.HasValue)
                        {
                            float d = 12 * msc, dx = Width - px - d + 2 * msc, dy = row.Top + (row.Height - d) / 2;
                            using (var db = new SolidBrush(e.Dot.Value)) g.FillEllipse(db, dx, dy, d, d);
                            using (var dp = new Pen(Color.FromArgb(70, 128, 128, 128))) g.DrawEllipse(dp, dx, dy, d, d);
                        }
                    }
                }
            }
            surface.Present(Handle, Left, Top, faded ? (byte)255 : Opacity255());
        }
    }

    sealed class TopBar : Form
    {
        // Base height in 96-dpi pixels. The whole strip is painted through one scale transform (BarScale),
        // so a taller bar also means bigger text and icons instead of a thin strip with tiny content.
        public const int BarBase = 30;
        internal static float BarScale
        {
            get
            {
                float dpi = 1f;
                try { dpi = Math.Max(1f, Math.Min(2f, Dpi.Of(BarScreen()))); } catch { }
                // Default 110%; 100% is the minimum (older saved 80/90 values clamp up to 100).
                int pct = 110;
                string raw = SetCfg.Get("bar-scale");
                if (!string.IsNullOrEmpty(raw))
                {
                    int parsed;
                    if (int.TryParse(raw, out parsed)) pct = Math.Max(100, Math.Min(200, parsed));
                }
                return dpi * pct / 100f;
            }
        }
        public static int BarHeight { get { return Math.Max(24, (int)Math.Round(BarBase * BarScale)); } }
        // Keep desktop icons below the menu bar. Windows only re-lays Explorer's icon
        // grid when the work area changes, so the bar reserves its full height by
        // default (24 px at 100%). A user can still choose -1 in settings to turn the
        // reservation off and go back to the old overlay behavior.
        internal static int ReserveH
        {
            get
            {
                string raw = SetCfg.Get("bar-reserve-trim");
                if (string.IsNullOrEmpty(raw)) return BarHeight;
                if (raw == "-1") return 0;
                int t;
                if (!int.TryParse(raw, out t)) return BarHeight;
                t = Math.Max(0, Math.Min(10, t));
                return BarHeight - t;
            }
        }
        const int LogoMenu = 0, AppMenu = 1;

        sealed class Hit
        {
            public RectangleF Rect;
            public Action Click;
        }

        readonly Timer timer = new Timer();
        readonly AccountPic profile = new AccountPic();
        bool profileStarted;
        DateTime immersiveTopSince = DateTime.MinValue;
        readonly Font regular = Typography.Text(9.25f, Weight.Medium);
        readonly Font small = Typography.Text(8.5f, Weight.Medium);
        readonly Font badgeFont = Typography.Text(6.5f, Weight.Semibold);
        readonly List<Hit> hits = new List<Hit>();
        readonly Dictionary<string, string> appNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Menu-bar app names follow the executable, so pinyin/English descriptions need a Chinese display name.
        // Stems cover lower-case process names; descriptions cover apps whose version resource is English.
        static readonly Dictionary<string, string> AppStemNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "douyin", "抖音" }, { "douyin_tray", "抖音" },
            { "doubao", "豆包" }, { "doubao_tray", "豆包" },
            { "league of legends", "英雄联盟" }, { "leagueclient", "英雄联盟" }, { "leagueclientux", "英雄联盟" },
            { "yy", "YY语音" }, { "yyexternal", "YY语音" },
            { "flashcenter", "Flash中心" },
            { "steam", "Steam 游戏平台" }, { "wegame", "WeGame 游戏平台" },
            { "wegamewebhelper", "WeGame 游戏平台" }, { "wegameoverlayhost", "WeGame 游戏平台" },
            { "wegameminibrowser", "WeGame 游戏平台" },
            { "gpuview", "GPU 事件查看器" }, { "wpa", "Windows 性能分析器" }, { "wprui", "Windows 性能记录器" },
            { "ksomisc", "WPS 办公" }, { "ksolaunch", "WPS 办公" },
            { "zerotier_desktop_ui", "ZeroTier 虚拟网络" }, { "virtual pet", "华硕虚拟助手" },
            { "acad", "AutoCAD 制图" }, { "excel", "Excel 表格" }, { "msaccess", "Access 数据库" }, { "onenote", "OneNote 笔记" },
            { "powerpnt", "PowerPoint 演示" }, { "setlang", "Office 语言设置" }, { "winword", "Word 文档" },
            { "landingpage", "SQL Server 安装中心" }, { "moonlight", "Moonlight 串流" },
            { "nvidia app", "英伟达设置" }, { "nvidia overlay", "英伟达设置" },
            { "razerappengine", "雷蛇 Synapse" }, { "razerappenginelauncher", "雷蛇 Synapse" },
            { "qq", "腾讯QQ" }, { "vinedock", "程序坞" }, { "code", "VS Code 编辑器" },
            { "python", "Python 解释器" }, { "pythonw", "Python 解释器" }, { "quark", "夸克" },
            { "baidunetdisk", "百度网盘" }, { "applicationframehost", "应用框架宿主" },
            { "control", "控制面板" }, { "livecaptions", "实时字幕" }, { "odbcad32", "ODBC 数据源管理器" },
            { "powershell", "PowerShell 终端" }, { "powershell_ise", "PowerShell ISE 编辑器" },
            { "textinputhost", "输入体验" }, { "clash-verge", "Clash Verge 代理" },
            { "ikuuuvpn", "iKuuu 加速器" }, { "kurocat", "KuroCat 桌面" },
            { "telegram", "电报" },
            { "chrome", "谷歌浏览器" }, { "msedge", "Microsoft Edge" },
            { "explorer", "文件资源管理器" }, { "notepad", "记事本" }, { "calc", "计算器" },
            { "mspaint", "画图" }, { "cmd", "命令提示符" }, { "wechat", "微信" }, { "weixin", "微信" },
            { "cloudmusic", "网易云音乐" }, { "qqmusic", "QQ音乐" }, { "kugou", "酷狗音乐" }, { "kwmusic", "酷我音乐" }
        };
        static readonly Dictionary<string, string> AppDescriptionNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "YY", "YY语音" }, { "Flash Center", "Flash中心" },
            { "Steam", "Steam 游戏平台" }, { "WeGame", "WeGame 游戏平台" },
            { "WeGame WebHelper", "WeGame 游戏平台" }, { "WeGame Overlay Host", "WeGame 游戏平台" },
            { "WeGame MiniBrowser", "WeGame 游戏平台" },
            { "GPU ETW Event Viewer", "GPU 事件查看器" },
            { "Windows Performance Analyzer", "Windows 性能分析器" },
            { "Microsoft Windows Performance Recorder", "Windows 性能记录器" },
            { "WPS Office Module", "WPS 办公" }, { "WPS Office", "WPS 办公" },
            { "Virtual Pet", "华硕虚拟助手" },
            { "AutoCAD Application", "AutoCAD 制图" }, { "AutoCAD component", "AutoCAD 制图" },
            { "Microsoft Excel", "Excel 表格" }, { "Microsoft Access", "Access 数据库" }, { "Microsoft OneNote", "OneNote 笔记" },
            { "Microsoft PowerPoint", "PowerPoint 演示" }, { "Microsoft Word", "Word 文档" },
            { "Microsoft Office Language Preferences", "Office 语言设置" },
            { "Managed SQL Server Landing Page", "SQL Server 安装中心" }, { "LandingPage", "SQL Server 安装中心" },
            { "Moonlight Game Streaming Client", "Moonlight 串流" }, { "NVIDIA App", "英伟达设置" },
            { "RazerAppEngine", "雷蛇 Synapse" }, { "RazerAppEngineLauncher.exe", "雷蛇 Synapse" },
            { "QQ", "腾讯QQ" }, { "VineDock", "程序坞" }, { "VineDock 设置", "VineDock设置" }, { "VineDock 镜像", "Airplay镜像" }, { "镜像", "Airplay镜像" }, { "Visual Studio Code", "VS Code 编辑器" },
            { "Python", "Python 解释器" }, { "Quark", "夸克" }, { "BaiduNetdisk", "百度网盘" },
            { "Application Frame Host", "应用框架宿主" }, { "Windows Control Panel", "控制面板" },
            { "Live captions", "实时字幕" }, { "ODBC Administrator", "ODBC 数据源管理器" },
            { "Windows PowerShell 5.1", "PowerShell 终端" }, { "Windows PowerShell ISE 5.1", "PowerShell ISE 编辑器" },
            { "TextInputHost", "输入体验" }, { "Clash Verge", "Clash Verge 代理" },
            { "iKuuuVPN Win7 Launcher", "iKuuu 加速器" }, { "KuroCat", "KuroCat 桌面" },
            { "Telegram Desktop", "电报" }, { "InstallShield", "安装程序" },
            { "League of Legends", "英雄联盟" }, { "Google Chrome", "谷歌浏览器" },
            { "Microsoft Edge", "Microsoft Edge" }, { "File Explorer", "文件资源管理器" },
            { "Notepad", "记事本" }, { "Calculator", "计算器" }, { "Paint", "画图" },
            { "Command Prompt", "命令提示符" }, { "Desktop", "桌面" },
            { "NetEase Cloud Music", "网易云音乐" }, { "Weixin", "微信" }, { "WeChat", "微信" },
            { "Douyin", "抖音" }, { "Doubao", "豆包" },
            { "Kazumi", "Kazumi 动漫" },
            { "Microsoft Store", "微软商店" }, { "Photos", "照片" }, { "Camera", "相机" },
            { "Mail", "邮件" }, { "Calendar", "日历" }, { "Clock", "时钟" }, { "Weather", "天气" },
            { "News", "资讯" }, { "Maps", "地图" }, { "Media Player", "媒体播放器" },
            { "Snipping Tool", "截图工具" }, { "Terminal", "终端" }, { "Task Manager", "任务管理器" },
            { "Windows Security", "Windows 安全中心" }, { "Xbox", "Xbox 游戏" },
            { "Game Bar", "游戏栏" }, { "Phone Link", "手机连接" }, { "Your Phone", "手机连接" },
            { "Quick Assist", "快速助手" }, { "Remote Desktop", "远程桌面" },
            { "WordPad", "写字板" }, { "Windows Update", "Windows 更新" },
            { "Windows Calculator", "计算器" }
        };

        // All dock labels go through this: explicit app display names first, then the
        // executable stem, and finally the general Chinese layer. Custom dock names
        // (itemnames.txt) are handled by ItemNames before this method is called.
        internal static string DisplayAppName(string target, string label)
        {
            string name;
            if (!string.IsNullOrWhiteSpace(label) && AppDescriptionNames.TryGetValue(label, out name)) return name;
            string stem = "";
            try { stem = Path.GetFileNameWithoutExtension(target ?? ""); } catch { }
            if (!string.IsNullOrEmpty(stem) && AppStemNames.TryGetValue(stem, out name)) return name;
            return Zh.T(label);
        }

        readonly RectangleF[] titleRects = new RectangleF[7];
        readonly Dictionary<string, RectangleF> iconRects = new Dictionary<string, RectangleF>();
        readonly uint self;

        static int volumePercent;
        // Sampled together with the level, once per 500 ms, instead of one COM read per paint: the
        // glyph then cannot disagree with the sample it was drawn from.
        static bool volumeMuted;
        static int volumeMiss; // consecutive samples where the endpoint answered nothing

        Surface surface;
        MenuPopup popup;
        GlassPanel panel;
        ControlCenterPanel cc;
        NowPlayingPanel nowPlaying;
        DisplayPanel display;
        string panelId;
        int openMenu = -1;
        int hoverTitle = -1;
        const int ActiveInterval = 100;
        int lastStatsAt, lastStatusAt;
        bool bluetoothStarted;
        BarState lastState;
        bool barDirty = true;
        RateLabel download, upload;

        IntPtr target = IntPtr.Zero;
        IntPtr lastForeground;
        uint lastForegroundPid;
        string targetExe;
        string appName = "Desktop";
        static IntPtr escHook;
        static TopBar escBar;
        static LowLevelProc escProc;
        delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)]
        struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr extra; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, LowLevelProc proc, IntPtr mod, uint thread);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

        public event Action BellClicked;
        public event Action SearchClicked;

        // Test hook (same idea as the dock's @snap): write the bar's own frame to a PNG so the layout
        // can be inspected without a screen grab, which misses layered windows.
        internal static TopBar Current;

        internal void SaveSnapshot(string path)
        {
            try
            {
                if (surface == null) return;
                using (var b = new Bitmap(surface.Bitmap)) b.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        public TopBar()
        {
            Text=IslandLayout.Caption;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            ZOrder.Assign(this, ZOrder.LayerChrome);
            StartPosition = FormStartPosition.Manual;
            using (Process me = Process.GetCurrentProcess()) self = (uint)me.Id;

            Rectangle screen = BarScreen().Bounds;
            Bounds = new Rectangle(screen.Left, screen.Top, screen.Width, BarHeight);

            Theme.Refresh();
            SystemInfo.UpdateFast();
            SystemInfo.UpdateNet();
            float firstVol = Audio.Volume;
            if (firstVol >= 0) volumePercent = (int)Math.Round(firstVol * 100);
            volumeMuted = Audio.Muted;

            Panels.Navigate += NavigatePanel;
            GameMode.Changed += OnGameModeChanged;
            lastStatsAt = lastStatusAt = Environment.TickCount;
            timer.Interval = ActiveInterval;
            timer.Tick += (s, e) => Tick();
            timer.Start();
        }

        void NavigatePanel(string id)
        {
            if (!Disposing && !IsDisposed && !GameMode.On &&
                (iconRects.ContainsKey(id) || id == "nightlight" || id == "apps")) TogglePanel(id);
        }

        void OnGameModeChanged()
        {
            // The input hook may run on a different thread.
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            try { BeginInvoke((Action)ApplyGameMode); }
            catch (InvalidOperationException) { } // Handle destroyed during shutdown.
        }

        void ApplyGameMode()
        {
            if (IsDisposed || Disposing) return;
            if (GameMode.On) Suspend(); else Resume();
        }

        void ProfileReady()
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            try { BeginInvoke((Action)delegate { barDirty = true; }); }
            catch (InvalidOperationException) { }
        }

        // Always (re)opens the panel, e.g. when files arrive from Explorer's right-click menu.
        public void OpenPanel(string id)
        {
            if (panel == null || panelId != id) { TogglePanel(id); return; }
            ClosePanel();
            var t = new Timer { Interval = 450 };
            t.Tick += (s, e) => { t.Stop(); t.Dispose(); if (!IsDisposed && !Disposing && !GameMode.On && (panel == null || panelId != id)) TogglePanel(id); };
            t.Start();
        }

        // Called from the island's Volume mixer button: reuse the real Sound panel (master + per-app sliders).

        // Called from a panel's shortcut buttons (All apps -> Wi-Fi / Bluetooth / Control Center).
        internal static void ShowPanel(string id)
        {
            TopBar bar = Application.OpenForms.OfType<TopBar>().FirstOrDefault();
            if (bar == null) return;
            bar.BeginInvoke(new Action(() => { bar.CloseMenu(); bar.TogglePanel(id); }));
        }

        // The Control Center's media card opens the full Now Playing sheet instead of blind-toggling the player.


        // Opens the panel under its status icon, or closes it if it is already open.
        void TogglePanel(string id)
        {
            if (id == "display")
            {
                // The display sheet is its own window, like Control Center, so it toggles before the shared
                // pop-up bookkeeping below has a chance to close the one that is already open.
                if (display != null && !display.IsDisposed) { ClosePanel(); CloseMenu(); return; }
                ClosePanel();
                CloseMenu();
                RectangleF dr = iconRects.ContainsKey(id) ? iconRects[id] : new RectangleF(Width - 100, 0, 30, BarHeight);
                var sheet = new DisplayPanel(new Point(Left + (int)(dr.Left + dr.Width / 2), Top + BarHeight));
                display = sheet;
                sheet.FormClosed += (s, e) => { if (display == sheet) display = null; };
                sheet.Show();
                return;
            }

            if (id == "control")
            {
                if (cc != null && !cc.IsDisposed) { ClosePanel(); CloseMenu(); return; }
                ClosePanel();
                CloseMenu();
                    RectangleF cr = iconRects.ContainsKey(id) ? iconRects[id] : new RectangleF(Width - 100, 0, 30, BarHeight);
                var sheet = new ControlCenterPanel(new Point(Left + (int)(cr.Left + cr.Width / 2), Top + BarHeight));
                cc = sheet;
                sheet.FormClosed += (s, e) => { if (cc == sheet) cc = null; };
                sheet.Show();
                return;
            }

            bool same = panel != null && panelId == id;
            ClosePanel();
            CloseMenu();
            if (same) return;

            if (id == "cc-edit")
            {
                RectangleF er = iconRects.ContainsKey("control") ? iconRects["control"] : new RectangleF(Width - 100, 0, 30, BarHeight);
                panelId = "cc-edit";
                GlassPanel classic = null;
                classic = Panels.Create("control", new Point(Left + (int)(er.Left + er.Width / 2), Top + BarHeight), BarHeight, () =>
                {
                    if (panel != classic) return;
                    panel = null;
                    panelId = null;
                });
                panel = classic;
                classic.Show();
                return;
            }

            RectangleF r = iconRects.ContainsKey(id) ? iconRects[id] : (id == "nightlight") && iconRects.ContainsKey("control") ? iconRects["control"] : new RectangleF(Width - 100, 0, 30, BarHeight);
            panelId = id;
            GlassPanel mine = null;
            mine = Panels.Create(id, new Point(Left + (int)(r.Left + r.Width / 2), Top + BarHeight), BarHeight, () =>
            {
                if (panel != mine) return; // an older panel finishing its fade must not forget the newer one
                panel = null;
                panelId = null;
            });
            panel = mine;
            panel.Show();
        }

        void ClosePanel()
        {
            GlassPanel old = panel;
            panel = null;
            panelId = null;
            if (old != null) old.BeginClose();
            ControlCenterPanel sheet = cc;
            cc = null;
            if (sheet != null && !sheet.IsDisposed) sheet.BeginClose();
            NowPlayingPanel np = nowPlaying;
            nowPlaying = null;
            if (np != null && !np.IsDisposed) np.ClosePanel();
            DisplayPanel dsp = display;
            display = null;
            if (dsp != null && !dsp.IsDisposed) dsp.ClosePanel();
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

        internal static void ApplyScaleNow()
        {
            foreach (TopBar b in Application.OpenForms.OfType<TopBar>().ToArray())
            {
                try { b.BeginInvoke(new Action(b.ApplyBarScale)); } catch { }
            }
        }

        // @bar-scale changed: rebuild the strip at its new height and resize the reserved work-area strip.
        internal void ApplyBarScale()
        {
            try
            {
                if (GameMode.On || IsDisposed) return;
                Reposition();
            }
            catch { }
        }

        internal static void ReserveNow()
        {
            foreach (TopBar b in Application.OpenForms.OfType<TopBar>().ToArray())
            {
                try { b.BeginInvoke(new Action(b.ApplyReservation)); } catch { }
            }
        }

        void ApplyReservation()
        {
            if (!IsHandleCreated || IsDisposed) return;
            int h = GameMode.On ? 0 : ReserveH;
            if (h <= 0)
            {
                // Pure overlay mode: never touch the desktop work area, so Explorer has no
                // reason to re-lay desktop icons when VineDock starts, stops or changes scale.
                TopBarReserve.Detach(Handle);
                return;
            }
            TopBarReserve.Set(Handle, BarScreen().Bounds, h);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (!profileStarted) { profileStarted = true; profile.Start(ProfileReady); }
            if (!GameMode.On && !timer.Enabled) timer.Start();
            ApplyReservation();
            Redraw();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02E0)
            {
                // The strip spans its configured screen. Never take the generic
                // WinForms suggested window size or scale our hit regions twice.
                if (!GameMode.On && !dpiQueued && IsHandleCreated)
                {
                    dpiQueued = true;
                    BeginInvoke(new Action(delegate {
                        dpiQueued = false;
                        if (!IsDisposed && !GameMode.On) Reposition();
                    }));
                }
                return;
            }
            if (m.Msg == (int)TopBarReserve.Message)
                TopBarReserve.HandleCallback((int)m.WParam);
            base.WndProc(ref m);
        }

        protected override void OnVisibleChanged(EventArgs e){
            base.OnVisibleChanged(e);
            if(Visible && IsHandleCreated) {
                DockClamp.SetBar(BarScreen().Bounds,Bounds.Bottom);
                ZOrder.StackBar(Handle);
            } else if (Current == this) DockClamp.SetBar(Rectangle.Empty,0);
        }

        // The display the menu bar and island live on: @bar-monitor in dock.txt (a display device name), else the main display.
        internal static Screen BarScreen()
        {
            try
            {
                string want = SetCfg.Get("bar-monitor");
                if (!string.IsNullOrEmpty(want))
                    foreach (Screen sc in Screen.AllScreens) if (string.Equals(sc.DeviceName, want, StringComparison.OrdinalIgnoreCase)) return sc;
            }
            catch { }
            return Screen.PrimaryScreen;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Panels.Navigate -= NavigatePanel;
                GameMode.Changed -= OnGameModeChanged;
                ZOrder.Forget(this);
                if (Current == this) { Current = null; DockClamp.SetBar(Rectangle.Empty,0); }
                if (escBar == this) ReleaseEscHook();
                profile.Dispose();
                // RC5 / 05B: Control.Handle must not be read while the form is going away.
                // Once the window is destroyed (or the form is already disposed) the getter
                // calls CreateHandle on a disposed control and throws
                // ObjectDisposedException("TopBar"); that terminated the process on every
                // clean quit, so the recovery watcher saw a crash and restored the shell twice.
                // The appbar only needs removing while this window still owns it.
                if (!IsDisposed && IsHandleCreated && TopBarReserve.Attached)
                {
                    try { TopBarReserve.Detach(Handle); } catch { }
                }
                timer.Dispose();
                if (popup != null) popup.Close();
                if (panel != null) panel.Close();
                ReleaseSurface();
            }
            base.Dispose(disposing);
        }

        // ---------- polling ----------

        bool dpiQueued;
        internal void Reposition()
        {
            Rectangle screen = BarScreen().Bounds;
            var want = new Rectangle(screen.Left, screen.Top, screen.Width, BarHeight);
            if (Bounds != want)
            {
                CloseMenu();
                ClosePanel();
                gapLeft = gapRight = 0;
                Bounds = want;
            }
            if (Visible) DockClamp.SetBar(screen, Bounds.Bottom);
            ApplyReservation();
            Redraw();
        }

        // F11 is passed through to the app untouched; the menu uses WindowFullscreen directly.

        static IntPtr EscHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (!GameMode.On && !Fullscreen.Active && nCode >= 0 && (wParam == (IntPtr)0x0100 || wParam == (IntPtr)0x0104))
            {
                var k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                if (k.vkCode == 0x1B && WindowFullscreen.AnyOn() && WindowFullscreen.IsOn(Win32.GetForegroundWindow())) // VK_ESCAPE, only while the forced window owns the foreground
                {
                    // Queue the restore directly from the hook (ThreadPool, non-blocking). Do not rely
                    // on escBar/BeginInvoke: when game mode suspended/hid the bar, the old path could
                    // consume Esc without restoring. Closing menus/panels stays a separate UI post.
                    WindowFullscreen.RestoreAsync();
                    TopBar bar = escBar;
                    if (bar != null && !bar.IsDisposed && bar.IsHandleCreated)
                    {
                        try
                        {
                            bar.BeginInvoke(new Action(() =>
                            {
                                if (bar.IsDisposed) return;
                                bar.CloseMenu();
                                bar.ClosePanel();
                            }));
                        }
                        catch { }
                    }
                    return (IntPtr)1; // consume Esc so the app doesn't also handle it
                }
                if (k.vkCode == 0x1B) Fullscreen.NotifyEscape(); // native fullscreen: let the app exit, then re-sample at once
            }
            return CallNextHookEx(escHook, nCode, wParam, lParam);
        }

        static void ReleaseEscHook()
        {
            if (escHook != IntPtr.Zero && !UnhookWindowsHookEx(escHook)) return;
            escHook = IntPtr.Zero;
            escBar = null;
            escProc = null;
        }

        void EnsureEscHotkey()
        {
            // Install once and keep it: Esc is only consumed while we own a forced fullscreen; apps keep
            // their own Esc/F11 handling, which is what prevents Flutter players like Kazumi from being
            // pushed into and out of a style-forced fullscreen by our global hook.
            if (escHook == IntPtr.Zero)
            {
                escBar = this;
                escProc = EscHookProc;
                escHook = SetWindowsHookEx(13, escProc, GetModuleHandle(null), 0); // WH_KEYBOARD_LL
                if (escHook == IntPtr.Zero) Program.Log("keyboard hook failed");
            }
        }

        // Called from the fullscreen hotkey path so forced fullscreen always has Esc available even
        // when game mode already suspended this bar (its timer is stopped then, so Tick cannot install).
        internal void EnsureForcedFullscreenHook()
        {
            if (IsDisposed || !IsHandleCreated) return;
            EnsureEscHotkey();
        }

        // A game owns the screen: the bar is not on it, so its 100 ms poll has nothing to ask Windows. Stopping
        // the timer (instead of letting Tick return early) is what makes the game cost nothing at all. The Esc
        // hook goes with it: a low-level hook wakes this thread on every key the game receives, and Esc here can
        // only mean "close a panel", which no panel is open to need.
        internal void Suspend()
        {
            timer.Stop();
            if (IsHandleCreated) TopBarReserve.Detach(Handle);
            DockClamp.SetBar(Rectangle.Empty, 0);
            try { CloseMenu(); ClosePanel(); } catch { }
            if (Visible) Hide();
            ReleaseSurface();
            if (escBar == this && !WindowFullscreen.AnyOn()) ReleaseEscHook();
        }

        // The game let go: let the next tick put the bar back. Tick already knows from the settings whether the
        // bar belongs on screen, so nothing is decided here. The Esc hook is reinstalled by the next
        // EnsureEscHotkey call from Tick, so nothing is forced back that the current state does not want.
        internal void Resume()
        {
            barDirty = true;
            if(IsDisposed||Disposing||!IsHandleCreated||GameMode.On)return;
            if (!timer.Enabled) timer.Start();
            var screen=BarScreen().Bounds;
            var targetBounds=new Rectangle(screen.Left,screen.Top,screen.Width,BarHeight);
            if(Bounds!=targetBounds)Reposition();
            else {if (Visible) DockClamp.SetBar(screen, Bounds.Bottom);ApplyReservation();TopBarReserve.Recheck();}
            Tick();
        }

        internal static int PollInterval(bool interacting, bool timing, DateTime now)
        {
            if (interacting || timing || (now.Second == 59 && now.Millisecond >= 750)) return ActiveInterval;
            return 250;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (timer != null && timer.Enabled && timer.Interval != ActiveInterval)
                timer.Interval = ActiveInterval;
        }

        void Tick()
        {
            if (GameMode.On) { Suspend(); return; }
            if (Fullscreen.Active)
            {
                immersiveTopSince = DateTime.MinValue;
                if (Visible) { CloseMenu(); ClosePanel(); Hide(); barDirty = true; }
                if (timer.Interval != ActiveInterval) timer.Interval = ActiveInterval;
                return;
            }
            var screenBounds = BarScreen().Bounds;
            if (screenBounds.Width != Width || screenBounds.Left != Left || screenBounds.Top != Top) Reposition();
            UpdateForeground();

            bool immersive = WindowFullscreen.AnyOn();
            EnsureEscHotkey();

            NativeMethods.POINT cursor;
            NativeMethods.GetCursorPos(out cursor);
            Point screenPoint = new Point(cursor.X, cursor.Y);
            bool onBar = Visible && Bounds.Contains(screenPoint);
            bool atTopEdge = cursor.X >= Bounds.Left && cursor.X < Bounds.Right
                && cursor.Y >= Bounds.Top && cursor.Y <= Bounds.Top + 3;
            bool menuOpen = popup != null || openMenu >= 0;
            bool panelOpen = panel != null || cc != null || nowPlaying != null;
            bool show;

            if (immersive)
            {
                // A fullscreen app owns the display. Keep the strip tucked away until the pointer rests at
                // the very top edge (or a menu/panel was already opened), so video is never permanently covered.
                if (onBar || menuOpen || panelOpen)
                {
                    immersiveTopSince = DateTime.MinValue;
                    show = true;
                }
                else if (atTopEdge)
                {
                    if (immersiveTopSince == DateTime.MinValue) immersiveTopSince = DateTime.UtcNow;
                    show = (DateTime.UtcNow - immersiveTopSince).TotalMilliseconds >= 320;
                }
                else
                {
                    immersiveTopSince = DateTime.MinValue;
                    show = false;
                }
            }
            else
            {
                immersiveTopSince = DateTime.MinValue;
                show = true;
            }

            if (!show)
            {
                if (timer.Interval != ActiveInterval) timer.Interval = ActiveInterval;
                if (Visible)
                {
                    CloseMenu();
                    ClosePanel();
                    Hide();
                    barDirty = true;
                }
                return;
            }
            if (!Visible)
            {
                Show();
                barDirty = true;
            }

            // Sample by elapsed time. Pointer activity changes the poll interval,
            // never the half-second meter or five-second device cadence.
            int now = Environment.TickCount;
            bool slow = Fullscreen.Due(now, lastStatusAt, 5000);
            if (slow)
            {
                lastStatusAt = now;
                bool wasLight = Theme.Light;
                Theme.Refresh();
                if (wasLight != Theme.Light) WindowTheme.ThemeChanged();
                if (wasLight != Theme.Light && DockForm.Instance != null) { IconPack.Reset(); MissionControl.IconsChanged(); DockForm.Instance.RefreshIcons(); }
                SystemInfo.UpdateNet();
            }
            if (slow || !bluetoothStarted) { PollBluetooth(); bluetoothStarted = true; }
            if (Fullscreen.Due(now, lastStatsAt, 500))
            {
                lastStatsAt = now;
                SystemInfo.UpdateFast();
                // A failed read answers -1. Storing that as "0 %" painted the mute glyph for half a
                // second every time the endpoint was re-opened — and opening the sound panel is
                // exactly what re-opens it, so clicking the icon a few times made it flicker
                // between muted and not. Keep the last good value instead, and only fall back to
                // 0 once the device has been silent for a while.
                float volume = Audio.Volume;
                if (volume >= 0) { volumePercent = (int)Math.Round(volume * 100); volumeMiss = 0; }
                else if (++volumeMiss >= 10) volumePercent = 0;
                volumeMuted = Audio.Muted;
                bool xd = SetCfg.GetBool("stats-disk", false), xn = SetCfg.GetBool("stats-net", false);
                if (xd || xn) SystemInfo.UpdateExtra(xd, xn);
            }

            Point local = PointToClient(screenPoint);
            int hover = -1;
            if (local.Y >= 0 && local.Y < Height)
            {
                for (int i = 0; i < titleRects.Length; i++)
                    if (titleRects[i].Contains(local.X, local.Y)) { hover = i; break; }
            }
            hoverTitle = hover;
            if (popup != null && hover >= 0 && hover != openMenu) OpenMenu(hover); // slide between menus like macOS

            DateTime wall = DateTime.Now;
            if (BarChanged(wall)) Redraw();
            int delay = PollInterval(onBar || menuOpen || panelOpen || immersive,
                lastState.Countdown > 0 || lastState.Shutdown > 0, wall);
            if (timer.Interval != delay) timer.Interval = delay;
        }

        // Bluetooth status icon: 0 off (or no radio), 1 on, 2 a device is connected.
        internal static volatile int BtState = 1;
        int btPolling;

        void PollBluetooth()
        {
            if (System.Threading.Interlocked.Exchange(ref btPolling, 1) == 1) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    bool on = DeviceFeed.RadioOn("Bluetooth") == true;
                    BtState = !on ? 0 : BtClassic.Paired().Any(d => d.Connected) || DeviceFeed.ConnectedBluetooth().Count > 0 ? 2 : 1;
                }
                finally { btPolling = 0; }
            });
        }

        void UpdateForeground()
        {
            IntPtr fg = Win32.GetForegroundWindow();
            if (fg == IntPtr.Zero) return;
            uint pid;
            NativeMethods.GetWindowThreadProcessId(fg, out pid);
            if (pid == 0 || pid == self) return;
            // Shell windows deliberately have no app target. Remember the actual
            // foreground window separately to avoid querying its class every tick.
            if (fg == lastForeground && pid == lastForegroundPid) return;
            lastForeground = fg;
            lastForegroundPid = pid;

            var cls = new System.Text.StringBuilder(64);
            NativeMethods.GetClassName(fg, cls, cls.Capacity);
            string c = cls.ToString();
            if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd")
            {
                target = IntPtr.Zero;
                targetExe = null;
                appName = "桌面";
                return;
            }

            target = fg;
            targetExe = Proc.Path(pid);
            // Clock/calendar opens the Windows notification centre (ShellExperienceHost). It is a
            // shell flyout, not an app; showing its process name put an English long title in the bar.
            string stem = Path.GetFileNameWithoutExtension(targetExe ?? "").ToLowerInvariant();
            if (stem == "shellexperiencehost" || stem == "shellhost" || stem == "startmenuexperiencehost"
                || stem == "searchhost" || stem == "textinputhost" || stem == "widgets" || stem == "widgetservice")
            {
                target = IntPtr.Zero;
                targetExe = null;
                appName = "桌面";
                return;
            }
            appName = FriendlyName(targetExe);
        }

        string FriendlyName(string exe)
        {
            if (exe == null) return "应用";
            string name;
            if (appNames.TryGetValue(exe, out name)) return name;

            string stem = Path.GetFileNameWithoutExtension(exe);
            string localized;
            if (AppStemNames.TryGetValue(stem, out localized)) name = localized;
            else
            {
                string product = null;
                try
                {
                    var vi = FileVersionInfo.GetVersionInfo(exe);
                    name = vi.FileDescription;
                    product = vi.ProductName;
                }
                catch { name = null; }
                if (string.IsNullOrWhiteSpace(name)) name = product;
                if (string.IsNullOrWhiteSpace(name)) name = stem;
                if (AppDescriptionNames.TryGetValue(name, out localized)) name = localized;
                else if (!HasChinese(name) && !string.IsNullOrWhiteSpace(product) && HasChinese(product)) name = product;
                else name = Zh.T(name);
            }
            name = name.Trim();
            if (name.Length > 28) name = name.Substring(0, 27) + "…";
            appNames[exe] = name;
            return name;
        }

        static bool HasChinese(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (c >= '\u4e00' && c <= '\u9fff') return true;
            return false;
        }

        // ---------- drawing ----------

        // Cache only the last displayed rate per direction. Two samples may
        // differ in bytes while rounding to the same visible KB/s or MB/s.
        struct RateLabel
        {
            long bytes;
            string text;
            internal string Format(long value)
            {
                if (text == null || value != bytes)
                {
                    text = SystemInfo.Speed(value);
                    bytes = value;
                }
                return text;
            }
        }

        struct BarState
        {
            internal long Minute;
            internal string App, ThemeName, Order, Spacing, Down, Up;
            internal int Hover, Menu, Accent, Shade, Battery, Unread, Sound, Bluetooth;
            internal int Cpu, Ram, Disk, Countdown, Shutdown;
            internal bool Light, DarkText, Powered, Arrows;
            internal NetKind Connection;

            internal bool Matches(ref BarState b)
            {
                return Minute == b.Minute && App == b.App && Hover == b.Hover && Menu == b.Menu &&
                    Cpu == b.Cpu && Ram == b.Ram && Disk == b.Disk && Down == b.Down && Up == b.Up &&
                    Arrows == b.Arrows && Connection == b.Connection && Countdown == b.Countdown &&
                    Shutdown == b.Shutdown && Battery == b.Battery && Powered == b.Powered &&
                    Unread == b.Unread && Sound == b.Sound && Bluetooth == b.Bluetooth &&
                    ThemeName == b.ThemeName && Accent == b.Accent && Light == b.Light &&
                    DarkText == b.DarkText && Shade == b.Shade && Order == b.Order && Spacing == b.Spacing;
            }
        }

        // Compare visible values without boxing numbers or formatting the clock
        // on every poll. The renderer still owns the localized strings.
        bool BarChanged(DateTime now)
        {
            var view = DesktopMeter.Current;
            bool net = SetCfg.GetBool("stats-net", false);
            string mode = net ? SetCfg.Get("stats-net-mode") : null;
            DateTime shutdown = VineWidget.Config.ShutdownAt;
            var state = new BarState {
                Minute = now.Ticks / TimeSpan.TicksPerMinute, App = appName,
                Hover = hoverTitle, Menu = openMenu, ThemeName = Theme.Current,
                Accent = Appearance.Custom.ToArgb(), Light = Theme.Light,
                DarkText = DarkBarText, Shade = BarOpacity, Order = SetCfg.Get("bar-order"),
                Spacing = SetCfg.Get("bar-spacing"), Connection = view.Connection,
                Battery = SystemInfo.HasBattery ? SystemInfo.BatteryPercent : -1,
                Powered = SystemInfo.HasBattery && (SystemInfo.Charging || SystemInfo.OnAc),
                Unread = Math.Min(10, Feed.Unread), Bluetooth = BtState,
                Sound = volumeMuted ? -1 : volumePercent > 40 ? 2 : volumePercent > 0 ? 1 : 0,
                Cpu = SetCfg.GetBool("stats-cpu", true) ? SystemInfo.Cpu : -1,
                Ram = SetCfg.GetBool("stats-ram", true) ? SystemInfo.Ram : -1,
                Disk = SetCfg.GetBool("stats-disk", false) ? view.Used : -1,
                Down = net && mode != "up" ? download.Format(view.Speed.Rx) : null,
                Up = net && mode != "down" ? upload.Format(view.Speed.Tx) : null,
                Arrows = net && SetCfg.GetBool("stats-net-arrows", true),
                Countdown = VineWidget.SystemActions.TimerRunning ?
                    (int)Math.Ceiling(VineWidget.SystemActions.TimerRemaining.TotalSeconds) : 0,
                Shutdown = shutdown > now ? (int)Math.Ceiling((shutdown - now).TotalSeconds) : 0
            };
            if (!barDirty && lastState.Matches(ref state)) return false;
            lastState = state;
            barDirty = false;
            return true;
        }

        int gapLeft,gapRight;
        float hitScale;
        string savedOrder;
        List<string> blockOrder;

        void ReleaseSurface()
        {
            if (surface != null) { surface.Dispose(); surface = null; }
            hits.Clear();
            iconRects.Clear();
            widths.Clear();
            barDirty = true;
        }

        void Redraw()
        {
            if (Disposing || IsDisposed || !IsHandleCreated || GameMode.On || Width <= 0) return;
            int height = BarHeight;
            if (Height != height)
            {
                Height = height;
                gapLeft = gapRight = 0;
                if (Visible) DockClamp.SetBar(BarScreen().Bounds, Bounds.Bottom);
                ApplyReservation();
            }
            if (surface == null || surface.Width != Width || surface.Height != height)
            {
                if (surface != null) { surface.Dispose(); surface = null; }
                widths.Clear();
                surface = new Surface(Width, height);
            }

            using (Graphics g = surface.Begin())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Typography.Prepare(g);
                DrawBar(g);
            }
            IslandLayout.Publish(Handle,gapLeft,gapRight);
            BarInk.AddContour(surface.Bitmap,DarkBarText);
            surface.Present(Handle, Left, Top);
        }

        static bool DarkBarText {get{
            string choice=SetCfg.Get("bar-ink");
            return choice=="dark" || (choice!="light" && SceneEditor.BrightTop);
        }}
        static int BarOpacity {get{
            string choice=SetCfg.Get("bar-shade");
            return choice=="soft"?38:choice=="strong"?76:1;
        }}
        static Color BarForeground {get{return DarkBarText?Color.FromArgb(25,33,48):Color.White;}}
        // Cache the logical span independently of DPI. Most frames need only
        // one pass. A new label or status chip may require a second pass before
        // the surface and the matching hit regions can be published.
        float contentSpan;
        int drawnBlocks;

        void DrawBar(Graphics g)
        {
            int requestedGap;
            if (!int.TryParse(SetCfg.Get("bar-spacing"),out requestedGap)) requestedGap=6;
            requestedGap=Math.Max(0,Math.Min(40,requestedGap));
            float requestedScale = BarScale;
            for (int pass=0; pass<2; pass++)
            {
                int gap = requestedGap;
                float s = BarLayout.Fit(Width,requestedScale,contentSpan,drawnBlocks,ref gap);
                if (pass != 0) g.Clear(Color.Transparent);
                hits.Clear();
                iconRects.Clear();
                hitScale = s;
                DrawContent(g,s,gap);
                if (pass != 0) break;
                int nextGap = requestedGap;
                float next = BarLayout.Fit(Width,requestedScale,contentSpan,drawnBlocks,ref nextGap);
                if (Math.Abs(next-s)<.0001f && nextGap==gap) break;
            }
        }

        void DrawContent(Graphics g,float s,int gapPx)
        {
            float W = Width / s;
            GraphicsState gsc = g.Save();
            var barTheme=VineWidget.Themes.Get(VineWidgetTheme.ToWidget(Theme.Current));
            Color highlight=Appearance.Accent(barTheme.Accent);
            Color barInk=BarForeground;
            int alpha=BarOpacity;
            if(alpha==1)BarInk.ClearRail(g,Width,Height);
            else using(var wash=new SolidBrush(Color.FromArgb(alpha,DarkBarText?Color.White:Color.FromArgb(10,17,28))))g.FillRectangle(wash,0,0,Width,Height);
            float offset=Math.Max(0,(Height-BarBase*s)/2f);
            g.TranslateTransform(0,offset);
            g.ScaleTransform(s,s);
            using (var white = new SolidBrush(Color.FromArgb(240,barInk)))
            using (var typographic = StringFormat.GenericTypographic)
            using (var format = new StringFormat(typographic))
            using (var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                format.LineAlignment = StringAlignment.Center;

                // Left: logo + menu titles. The Help menu was emptied on request, so its title is gone too.
                string[] names = { null, appName, "File", "Edit", "View", "Window" };
                float x = 10;
                for (int i = 0; i < names.Length; i++)
                {
                    string label = i >= 2 ? Zh.T(names[i]) : names[i]; // slots must fit the Chinese label that is actually drawn
                    float w = i == LogoMenu ? 18 : (float)Math.Round(MeasureLogical(g, label, regular) + 18);
                    titleRects[i] = new RectangleF(x, 3, w, 30 - 7);

                    if (i == hoverTitle || i == openMenu)
                    {
                        using (GraphicsPath hp = Layered.RoundedRect(titleRects[i], 6))
                        using (var hb = new SolidBrush(i==openMenu?Color.FromArgb(70,highlight):Color.FromArgb(38,Color.White)))
                            g.FillPath(hb, hp);
                    }

                    if (i == LogoMenu) DrawWindowsLogo(g, x + 2, 8, 14, white);
                    else Gfx.DrawString(g, label, regular, white,
                        new RectangleF(x + 9, 0, w, 30 - 1), format);
                    x += w + 2;
                }

                // Right: laid out from the edge inward, like the macOS menu extras.
                float right = W - 18;

                // The right side is a set of blocks laid out from the edge inward, in the order saved as @bar-order (Settings > Menu bar).
                var blocks = new Dictionary<string, Action>(BarLayout.BarDefaultOrder.Length);
                blocks["clock"] = () =>
                {
                string clock = DateTime.Now.ToString("M月d日 ddd HH:mm");
                float clockW = Math.Max(48f, MeasureLogical(g, clock, regular));
                right -= clockW;
                using (var cf = new StringFormat(typographic))
                {
                    cf.Alignment = StringAlignment.Far;
                    cf.LineAlignment = StringAlignment.Center;
                    cf.FormatFlags = StringFormatFlags.NoWrap;
                    Gfx.DrawString(g, clock, regular, white, new RectangleF(right, 0, clockW, 30 - 1), cf);
                }
                AddHit("clock", right - 6, clockW + 12, () =>
                {
                    // Windows may already have closed the flyout on mouse-down; don't reopen it in that case.
                    if (clockWasOpen || (DateTime.UtcNow - clockClosedAt).TotalMilliseconds < 400) { clockWasOpen = false; return; }
                    WinUtil.Combo(WinUtil.VK_LWIN, (byte)'N');
                });
                right -= 12;
                };
                blocks["profile"] = () =>
                {
                // Profile avatar.
                right -= 18;
                var avatar = new RectangleF(right, 6, 18, 18);

                if (!profile.Draw(g, avatar, Math.Max(18, (int)Math.Round(avatar.Width * s))))
                {
                    using (var ab = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
                        g.FillEllipse(ab, avatar);
                    Gfx.DrawString(g, Environment.MachineName.Substring(0, 1).ToUpperInvariant(), small, white, new RectangleF(avatar.X, avatar.Y, avatar.Width, avatar.Height + 1), centered);
                }
                AddHit("profile", right - 5, 28, () => TogglePanel("profile"));
                right -= 12;
                };
                blocks["bell"] = () =>
                {
                // Notification bell with an unread badge.
                right -= 15;
                DrawBell(g, right, 8, white);
                if (Feed.Unread > 0)
                {
                    string count = Feed.Unread > 9 ? "9+" : Feed.Unread.ToString();
                    var badge = new RectangleF(right + 8, 3, 10, 10);
                    using (var red = new SolidBrush(Palette.Danger))
                        g.FillEllipse(red, badge);
                    Gfx.DrawString(g, count, badgeFont, Brushes.White, new RectangleF(badge.X - 2, badge.Y, badge.Width + 4, badge.Height + 1), centered);
                }
                AddHit("bell", right - 6, 27, () => { ClosePanel(); if (BellClicked != null) BellClicked(); });
                right -= 12;
                };
                blocks["screenshot"] = () =>
                {
                if (ScreenCapture.BarShot)
                {
                    right -= 16;
                    using (var pen = new Pen(Color.FromArgb(240,BarForeground), 1.5f))
                    {
                        g.DrawRectangle(pen, right, 11, 16, 11);
                        g.DrawRectangle(pen, right + 5, 8, 6, 3);
                        g.DrawEllipse(pen, right + 5, 13, 6, 6);
                    }
                    AddHit("screenshot", right - 6, 28, () => { ClosePanel(); ScreenCapture.Screenshot(); });
                    right -= 12;
                }
                };
                blocks["record"] = () =>
                {
                bool recOn = ScreenCapture.Recording;
                if (ScreenCapture.BarRec)
                {
                    right -= 16;
                    using (var pen = new Pen(Color.FromArgb(240,BarForeground), 1.5f))
                    using (var red = new SolidBrush(Palette.Danger))
                    {
                        g.DrawEllipse(pen, right, 7, 14, 14);
                        if (recOn) g.FillRectangle(red, right + 4, 11, 6, 6); else g.FillEllipse(red, right + 3.5f, 10.5f, 7, 7);
                    }
                    AddHit("screenrecord", right - 6, 26, () => { ClosePanel(); ScreenCapture.ToggleRecord(); });
                    right -= 12;
                }
                };
                blocks["control"] = () =>
                {
                // Control Center.
                right -= 16;
                DrawControlCenter(g, right, 8);
                AddHit("control", right - 6, 28, () => TogglePanel("control"));
                right -= 12;
                };
                blocks["search"] = () =>
                {
                // Search (opens Spotlight).
                right -= 14;
                DrawMagnifier(g, right, 8);
                AddHit("search", right - 6, 26, () => { ClosePanel(); if (SearchClicked != null) SearchClicked(); });
                right -= 12;
                };
                blocks["battery"] = () =>
                {
                if (SystemInfo.HasBattery)
                {
                    string pct = SystemInfo.BatteryPercent + "%";
                    float pctW = MeasureLogical(g, "100%", regular);
                    right -= pctW;
                    Gfx.DrawString(g, pct, regular, white, new RectangleF(right, 0, pctW + 1, 30 - 1), format);
                    right -= 30;
                    DrawBattery(g, right, 9);
                    AddHit("battery", right - 6, 30 + pctW + 12, () => TogglePanel("battery"));
                    right -= 12;
                }
                };
                blocks["wifi"] = () =>
                {
                right -= 16;
                DrawNetwork(g, right, 7);
                AddHit("wifi", right - 6, 28, () => TogglePanel("wifi"));
                right -= 12;
                };
                blocks["sound"] = () =>
                {
                right -= 16;
                DrawVolume(g, right, 8);
                AddHit("sound", right - 6, 28, () => TogglePanel("sound"));
                right -= 12;
                };
                blocks["apps"] = () =>
                {
                right -= 12;
                DrawAppsGrid(g, right, 8);
                AddHit("apps", right - 10, 32, () => { Program.Log("APPS icon"); TogglePanel("apps"); });
                right -= 18;
                };
                blocks["bluetooth"] = () =>
                {
                right -= 12;
                DrawBluetooth(g, right, 8);
                AddHit("bluetooth", right - 6, 24, () => TogglePanel("bluetooth"));
                right -= 18;
                };
                blocks["display"] = () =>
                {
                right -= 16;
                DrawDisplayIcon(g, right, 8);
                AddHit("display", right - 6, 26, () => TogglePanel("display"));
                right -= 12;
                };
                blocks["stats"] = () =>
                {
                bool showCpu = SetCfg.GetBool("stats-cpu", true), showRam = SetCfg.GetBool("stats-ram", true);
                var parts = new List<string>(); var pcts = new List<int>();
                string speedSlot=null;
                if (showCpu) { parts.Add("处理器：" + SystemInfo.Cpu + "%"); pcts.Add(SystemInfo.Cpu); }
                if (showRam) { parts.Add("内存：" + SystemInfo.Ram + "%"); pcts.Add(SystemInfo.Ram); }
                if (SetCfg.GetBool("stats-disk", false)) { parts.Add("磁盘：" + SystemInfo.DiskPct + "%"); pcts.Add(0); }
                if (SetCfg.GetBool("stats-net", false))
                {
                    string nm = SetCfg.Get("stats-net-mode") ?? "both"; bool arrows = SetCfg.GetBool("stats-net-arrows", true);
                    var speed = DesktopMeter.Current.Speed;
                    string dn = (arrows ? "\u2193" : "") + download.Format(speed.Rx), up = (arrows ? "\u2191" : "") + upload.Format(speed.Tx);
                    string dnSlot=(arrows?"↓":"")+"888.8MB/s",upSlot=(arrows?"↑":"")+"888.8MB/s";
                    speedSlot=nm=="down"?dnSlot:nm=="up"?upSlot:dnSlot+" "+upSlot;
                    parts.Add(nm == "down" ? dn : nm == "up" ? up : dn + " " + up);
                    if (pcts.Count < parts.Count) pcts.Add(0);
                }
                if (parts.Count > 0)
                {
                    // Orange above 80%, red above 90% (CPU and RAM), like MyDockFinder's monitoring hints.
                    float total = 0; var ws = new float[parts.Count];
                    var pf = new Font[parts.Count];
                    for(int pi=0;pi<parts.Count;pi++){
                        string part=parts[pi];
                        pf[pi]=Typography.FontFor(regular,part);
                        int sep=part.IndexOf('：');
                        string slot=sep>=0?part.Substring(0,sep+1)+"100%":speedSlot??part;
                        ws[pi]=Math.Max(MeasureLogical(g,slot,pf[pi]),MeasureLogical(g,part,pf[pi]));
                        total+=ws[pi]+(pi>0?14:0);
                    }
                    // A tall, narrow bar has room for a second line of metrics.
                    // Break at the most balanced column without dropping a reading.
                    int split = 0;
                    if (parts.Count >= 3 && Width <= Height * 24)
                    {
                        float row=0, best=total;
                        for (int j=1; j<parts.Count; j++)
                        {
                            row+=ws[j-1]+(j>1?14:0);
                            float span=Math.Max(row,total-row-14);
                            if (span < best) { best=span; split=j; }
                        }
                        total=best;
                    }
                    right -= total;
                    float sx = right;
                    for (int pi = 0; pi < parts.Count; pi++)
                    {
                        if (pi == split) sx = right;
                        else if (pi > 0) sx += 14;
                        float y = split == 0 ? 0 : (pi < split ? -9 : 9);
                        int pc = pi < pcts.Count ? pcts[pi] : 0;
                        Brush pb = white;
                        if (pc > 80) pb = new SolidBrush(pc > 90 ? Palette.Danger : Palette.Warning);
                        Gfx.DrawString(g, parts[pi], pf[pi], pb, new RectangleF(sx, y, ws[pi] + 1, 30 - 1), format);
                        if (pb != white) pb.Dispose();
                        sx += ws[pi];
                    }
                    AddHit("stats", right - 6, total + 12, () => Process.Start("taskmgr.exe"));
                }
                right -= 12;
                };
                // A running countdown or a scheduled shutdown stays pinned beside the clock until it ends or is
                // cancelled. It is a solid tinted chip rather than a faint outline so it reads at a glance, it
                // turns orange in the last minute, and the × on its right cancels it.
                Action<string, bool, Action> statusChip = delegate(string text, bool urgent, Action cancel)
                {
                    float tw = Math.Max(40f, MeasureTabLogical(g, text, regular));
                    float boxW = tw + 36f;
                    right -= boxW;
                    var box = new RectangleF(right, 3, boxW, 24);
                    using (GraphicsPath bp = Layered.RoundedRect(box, 12))
                    {
                        using (var bb = new SolidBrush(urgent ? Color.FromArgb(126, Palette.Warning) : Color.FromArgb(96, 118, 205, 255)))
                            g.FillPath(bb, bp);
                        using (var br = new Pen(Color.FromArgb(92, 255, 255, 255), 1f))
                            g.DrawPath(br, bp);
                    }
                    Gfx.DrawString(g, text, regular, white, new RectangleF(box.X + 13, 0, tw + 1, 30 - 1), format);
                    float cx = box.Right - 15f;
                    using (var xp = new Pen(Color.FromArgb(240,BarForeground), 1.5f))
                    {
                        g.DrawLine(xp, cx - 3.6f, 10.6f, cx + 3.6f, 17.4f);
                        g.DrawLine(xp, cx - 3.6f, 17.4f, cx + 3.6f, 10.6f);
                    }
                    AddHit("chip-cancel", box.Right - 28f, 28f, cancel);
                    right -= 12;
                };
                blocks["timer"] = () =>
                {
                    if (!VineWidget.SystemActions.TimerRunning) return;
                    statusChip("倒计时 " + VineWidget.SystemActions.TimerText,
                        VineWidget.SystemActions.TimerRemaining.TotalSeconds <= 60,
                        delegate { VineWidget.SystemActions.StopTimer(); barDirty = true; Redraw(); });
                };
                blocks["shutdown"] = () =>
                {
                    if (!VineWidget.SystemActions.ShutdownRunning) return;
                    string left2 = VineWidget.SystemActions.ShutdownFieldText;
                    statusChip("定时关机 " + left2,
                        left2.StartsWith("00:00") || left2.StartsWith("00:01"),
                        delegate { VineWidget.SystemActions.CancelShutdown(null); barDirty = true; Redraw(); });
                };
                string order = SetCfg.Get("bar-order");
                if (blockOrder == null || savedOrder != order)
                {
                    savedOrder = order;
                    blockOrder = BarLayout.Parse(order);
                }
                drawnBlocks = 0;
                foreach (string bid in blockOrder)
                {
                    Action block;
                    if (!blocks.TryGetValue(bid,out block)) continue;
                    float before = right;
                    block();
                    if (right < before) { drawnBlocks++; right -= gapPx; }
                }
                contentSpan = (float)Math.Ceiling(x + W - right - drawnBlocks*gapPx + 16);
                gapLeft=(int)Math.Ceiling((x+6)*s);
                gapRight=IslandLayout.StableEdge(gapRight,(int)Math.Floor((right-6)*s),(int)Math.Ceiling(12*s));
            }

            g.Restore(gsc);
            for (int i = 0; i < titleRects.Length; i++) { RectangleF r = titleRects[i]; titleRects[i] = new RectangleF(r.X * s, offset + r.Y * s, r.Width * s, r.Height * s); }
        }

        // One drawing surface has a fixed DPI. Keep a bounded set of recent
        // measurements and require the same font instance after a font change.
        struct TextWidth { internal Font Font; internal float Width; }
        readonly Dictionary<string,TextWidth> widths = new Dictionary<string,TextWidth>();

        // Widths must be measured without the bar's scale transform, otherwise GDI+ reports them 1.5x too wide
        // and the right-hand blocks walk off the screen.
        float MeasureLogical(Graphics g, string text, Font f)
        {
            TextWidth cached;
            if (widths.TryGetValue(text, out cached) && cached.Font == f) return cached.Width;
            GraphicsState st = g.Save();
            g.ResetTransform();
            try
            {
                float width;
                using (var format = StringFormat.GenericTypographic)
                    width = g.MeasureString(text, f, 1000, format).Width;
                if (widths.Count >= 64) widths.Clear();
                widths[text] = new TextWidth { Font = f, Width = width };
                return width;
            }
            finally { g.Restore(st); }
        }

        float MeasureTabLogical(Graphics g, string text, Font f)
        {
            GraphicsState st = g.Save();
            g.ResetTransform();
            try { return Typography.MeasureTabular(g, text, f); }
            finally { g.Restore(st); }
        }

        void AddHit(string id, float x, float w, Action click)
        {
            // Blocks are painted from right to left. Neighbouring padding may
            // meet at narrow spacing, but one pixel must never have two actions.
            float limit = hits.Count == 0 ? Width : hits[hits.Count-1].Rect.Left;
            var rect = BarLayout.HitBounds(x,w,hitScale,Height,limit);
            iconRects[id] = rect;
            hits.Add(new Hit { Rect = rect, Click = click });
        }

        static void DrawVolume(Graphics g, float x, float y)
        {
            // Mute is a state of its own: a 0 % level is still an unmuted speaker. Tying the glyph to
            // volumePercent painted the cross whenever a sample read 0, which is what made the icon
            // flip back and forth. The sampled mute bit is the only thing that may draw the cross.
            bool muted = volumeMuted;
            Color c = Color.FromArgb(240,BarForeground);
            using (var b = new SolidBrush(c))
            using (var pen = new Pen(c, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.FillPolygon(b, new[] { new PointF(x, y + 5), new PointF(x + 3.5f, y + 5), new PointF(x + 7.5f, y + 1.5f), new PointF(x + 7.5f, y + 12.5f), new PointF(x + 3.5f, y + 9), new PointF(x, y + 9) });
                if (muted)
                {
                    g.DrawLine(pen, x + 10, y + 4.5f, x + 15, y + 9.5f);
                    g.DrawLine(pen, x + 15, y + 4.5f, x + 10, y + 9.5f);
                    return;
                }
                if (volumePercent <= 0) return; // 0 %: speaker only, and no cross — it is not muted
                g.DrawArc(pen, x + 4, y + 3, 8, 8, -50, 100);
                if (volumePercent > 40) g.DrawArc(pen, x + 2, y + 0.5f, 13, 13, -55, 110);
            }
        }

        // 2x2 rounded squares: "all background apps", sits with the status icons at the right end of the bar.
        static void DrawAppsGrid(Graphics g, float x, float y)
        {
            Color c = Color.FromArgb(240,BarForeground);
            float s = 5.4f, gap = 1.9f;
            using (var b = new SolidBrush(c))
                for (int r = 0; r < 2; r++)
                    for (int col = 0; col < 2; col++)
                        using (GraphicsPath p = Layered.RoundedRect(new RectangleF(x + col * (s + gap), y + r * (s + gap), s, s), 1.7f))
                            g.FillPath(b, p);
        }

        static void DrawBluetooth(Graphics g, float x, float y)
        {
            string glyph = BtState == 0 ? "bluetooth-off" : BtState == 2 ? "bluetooth-connected" : "bluetooth";
            CcGlyphs.Draw(g, glyph, x + 4, y + 7, 0.74f, Color.FromArgb(240,BarForeground));
        }

        // A monitor outline with its stand: the door to the display sheet, next to Wi-Fi and Bluetooth.
        static void DrawDisplayIcon(Graphics g, float x, float y)
        {
            Color c = Color.FromArgb(240,BarForeground);
            using (var pen = new Pen(c, 1.4f))
            using (var b = new SolidBrush(c))
            {
                using (GraphicsPath p = Layered.RoundedRect(new RectangleF(x, y, 16, 11), 2.4f)) g.DrawPath(pen, p);
                g.FillRectangle(b, x + 6.6f, y + 12.4f, 2.8f, 1.5f);
                g.FillRectangle(b, x + 3.4f, y + 14.0f, 9.2f, 1.5f);
            }
        }

        static void DrawControlCenter(Graphics g, float x, float y)
        {
            Color c = Color.FromArgb(240,BarForeground);
            using (var pen = new Pen(c, 1.4f))
            using (var b = new SolidBrush(c))
            {
                using (GraphicsPath top = Layered.RoundedRect(new RectangleF(x, y, 15, 6), 3)) g.DrawPath(pen, top);
                g.FillEllipse(b, x + 9.5f, y + 1.5f, 3, 3);
                using (GraphicsPath bottom = Layered.RoundedRect(new RectangleF(x, y + 8, 15, 6), 3)) g.DrawPath(pen, bottom);
                g.FillEllipse(b, x + 2.5f, y + 9.5f, 3, 3);
            }
        }

        static void DrawWindowsLogo(Graphics g, float x, float y, float size, Brush brush)
        {
            float pane = (size - 2) / 2f;
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 2; c++)
                    g.FillRectangle(brush, x + c * (pane + 2), y + r * (pane + 2), pane, pane);
        }

        static void DrawBell(Graphics g, float x, float y, Brush brush)
        {
            using (var path = new GraphicsPath())
            {
                path.AddArc(x + 2, y, 10, 10, 180, 180);
                path.AddLine(x + 12, y + 5, x + 14, y + 11);
                path.AddLine(x + 14, y + 11, x, y + 11);
                path.AddLine(x, y + 11, x + 2, y + 5);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
            g.FillEllipse(brush, x + 5, y + 12, 4, 3);
        }

        static void DrawMagnifier(Graphics g, float x, float y)
        {
            using (var pen = new Pen(Color.FromArgb(240,BarForeground), 1.6f) { EndCap = LineCap.Round })
            {
                g.DrawEllipse(pen, x, y, 9, 9);
                g.DrawLine(pen, x + 8, y + 8, x + 13, y + 13);
            }
        }

        void DrawBattery(Graphics g, float x, float y)
        {
            Color fillColor = SystemInfo.Charging || SystemInfo.OnAc ? Palette.Success
                : SystemInfo.BatteryPercent <= 10 ? Palette.Danger
                : SystemInfo.BatteryPercent < 20 ? Palette.Warning
                : Color.FromArgb(240,BarForeground);

            using (var pen = new Pen(Color.FromArgb(200,BarForeground), 1f))
            using (GraphicsPath body = Layered.RoundedRect(new RectangleF(x, y, 22, 11), 3))
            using (var fill = new SolidBrush(fillColor))
            using (var tip = new SolidBrush(Color.FromArgb(200,BarForeground)))
            {
                g.DrawPath(pen, body);
                float w = Math.Max(1.5f, 18f * SystemInfo.BatteryPercent / 100f);
                using (GraphicsPath inner = Layered.RoundedRect(new RectangleF(x + 2, y + 2, w, 7), 1.5f))
                    g.FillPath(fill, inner);
                g.FillRectangle(tip, x + 23, y + 3.5f, 1.8f, 4);
            }
        }

        static void DrawNetwork(Graphics g, float x, float y)
        {
            Color c = SystemInfo.Net == NetKind.None ? Color.FromArgb(90,BarForeground) : Color.FromArgb(240,BarForeground);
            using (var pen = new Pen(c, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var dot = new SolidBrush(c))
            {
                if (SystemInfo.Net == NetKind.Ethernet)
                {
                    g.DrawRectangle(pen, x + 1, y + 2, 12, 8);
                    g.DrawLine(pen, x + 7, y + 10, x + 7, y + 13);
                    g.DrawLine(pen, x + 3, y + 13, x + 11, y + 13);
                    return;
                }
                float cx = x + 7, bottom = y + 13;
                foreach (float r in new[] { 4f, 8f, 12f })
                    g.DrawArc(pen, cx - r, bottom - r, r * 2, r * 2, 225, 90);
                g.FillEllipse(dot, cx - 1.5f, bottom - 2.5f, 3, 3);
            }
        }

        // ---------- clicks ----------

        bool clockWasOpen;
        DateTime clockClosedAt = DateTime.MinValue;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            clockWasOpen = false;
            if (e.Button != MouseButtons.Left) return;
            RectangleF cr;
            if (iconRects.TryGetValue("clock", out cr) && cr.Contains(e.X, e.Y))
                {
                    try
                    {
                        IntPtr fg = Win32.GetForegroundWindow();
                        uint pid; NativeMethods.GetWindowThreadProcessId(fg, out pid);
                        string exe = pid == self ? null : Proc.Path(pid);
                        clockWasOpen = exe != null && exe.EndsWith("ShellExperienceHost.exe", StringComparison.OrdinalIgnoreCase);
                        if (clockWasOpen) { WinUtil.Combo(0x1B); clockClosedAt = DateTime.UtcNow; }
                    }
                    catch { }
                }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "IsZoomed")] static extern bool IsZoomedWin(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        DateTime dblAt = DateTime.MinValue;
        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left) return;
            // Double-click on empty bar space maximizes or restores the front window.
            bool onHit = false; foreach (Hit h in hits) if (h.Rect.Contains(e.X, e.Y)) { onHit = true; break; } foreach (RectangleF tr in titleRects) if (tr.Contains(e.X, e.Y)) { onHit = true; break; }
            if (!onHit) { IntPtr fg = Win32.GetForegroundWindow(); uint fpid = 0; if (fg != IntPtr.Zero) NativeMethods.GetWindowThreadProcessId(fg, out fpid);
                // Never our own windows (dock, island, Settings): maximizing the dock window wrecks its layout. Async, so a hung app can't freeze the bar.
                if (fg != IntPtr.Zero && fpid != (uint)Process.GetCurrentProcess().Id && fg != GetShellWindow() && fg != GetDesktopWindow()) { dblAt = DateTime.UtcNow; try { NativeMethods.ShowWindowAsync(fg, IsZoomedWin(fg) ? 9 : 3); } catch { } } }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && (DateTime.UtcNow - dblAt).TotalMilliseconds < 400) return;
            if (e.Button == MouseButtons.Right) return;
            if (e.Button != MouseButtons.Left) return;

            for (int i = 0; i < titleRects.Length; i++)
            {
                if (!titleRects[i].Contains(e.X, e.Y)) continue;
                if (popup != null && openMenu == i) CloseMenu(); else OpenMenu(i);
                return;
            }

            foreach (Hit h in hits)
            {
                if (h.Rect.Contains(e.X, e.Y))
                {
                    CloseMenu();
                    try { h.Click(); } catch (Exception ex) { Program.Log("bar hit failed: " + ex); }
                    return;
                }
            }

            // Empty bar space counts as "elsewhere".
            CloseMenu();
            ClosePanel();
        }

        void CloseMenu()
        {
            if (popup != null) popup.Close();
        }

        void OpenMenu(int index)
        {
            CloseMenu();
            ClosePanel();
            List<MenuEntry> items = BuildMenu(index);
            if (items.Count == 0) { openMenu = -1; Redraw(); return; } // empty menu: nothing to show
            openMenu = index;
            Redraw();

            RectangleF r = titleRects[index];
            popup = new MenuPopup(items, new Point(Left + (int)r.Left, Top + BarHeight + 2), BarHeight, () =>
            {
                popup = null;
                openMenu = -1;
                barDirty = true;
            });
            popup.Show();
        }

        // ---------- menu content ----------

        // The window the menu should act on. The timer can lag or still point at an app that was closed,
        // so prefer the real foreground window unless it is one of our own bars/menus.
        IntPtr ActiveTarget()
        {
            IntPtr fg = Win32.GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(fg, out pid);
                if (pid != self) return fg;
            }
            return target;
        }

        static Action Keys(params byte[] keys) { return () => WinUtil.Combo(keys); }

        static Action Open(string target)
        {
            return () => { try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { } };
        }

        static Action Confirm(string question, Action action)
        {
            return () =>
            {
                if (TopMostBox.Show(Zh.T(question), Brand.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) action();
            };
        }

        List<MenuEntry> BuildMenu(int index)
        {
            const byte CTRL = WinUtil.VK_CONTROL;
            var m = new List<MenuEntry>();

            switch (index)
            {
                case LogoMenu:
                    m.Add(MenuEntry.Item("About This PC", null, Open("ms-settings:about")));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("All Apps", null, () => MissionControl.Toggle(true)));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("VineDock Settings...", null, () => SettingsForm.ShowSettings()));
                    m.Add(MenuEntry.Item("iPhone Screen Mirroring", null, () => MirrorForm.Open()));
                    if (DockForm.ShowDockOn)
                        m.Add(MenuEntry.Item("Hide Dock", null, () => DockForm.Instance.SetDockVisible(false)));
                    else
                        m.Add(MenuEntry.Item("Show Dock", null, () => DockForm.Instance.SetDockVisible(true)));
                    m.Add(MenuEntry.Item("System Settings...", null, Open("ms-settings:")));
                    m.Add(MenuEntry.Item("Task Manager...", "Ctrl+Shift+Esc", () => Process.Start("taskmgr.exe")));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("Add Folder to Dock...", null, () => DockForm.Instance.PromptAddFolder()));
                    m.Add(MenuEntry.Item("Add App or File to Dock...", null, () => DockForm.Instance.PromptAddApp()));
                    m.Add(MenuEntry.Item("Add Website to Dock...", null, () => DockForm.Instance.PromptAddWebsite()));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("Sleep", null, () => PowerActions.Sleep()));
                    m.Add(MenuEntry.Item("Restart...", null, Confirm("Restart this PC now?", () => Process.Start("shutdown", "/r /t 0"))));
                    m.Add(MenuEntry.Item("Shut Down...", null, Confirm("Shut down this PC now?", () => Process.Start("shutdown", "/s /t 0"))));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("Lock Screen", "Win+L", VineWidget.SystemActions.LockScreen));
                    m.Add(MenuEntry.Item("Log Out...", null, Confirm("Sign out of Windows now?", () => Process.Start("shutdown", "/l"))));
                    break;

                case AppMenu:
                    bool hasApp = target != IntPtr.Zero;
                    IntPtr win = target;
                    string exe = targetExe;
                    m.Add(MenuEntry.Item(Zh.F("Show {0} in Folder", appName), null, !hasApp || exe == null ? null : (Action)(() => ShellOpen.Locate(exe))));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item(Zh.F("Hide {0}", appName), "Win+Down", !hasApp ? null : (Action)(() => DockForm.MinimizeSafely(win))));
                    m.Add(MenuEntry.Item("Hide Others", null, !hasApp ? null : (Action)(() => HideOthers(exe))));
                    m.Add(MenuEntry.Item("Show All", null, ShowAll));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item(Zh.F("Quit {0}", appName), "Alt+F4", !hasApp ? null : (Action)(() => Quit(exe))));
                    break;

                case 2:
                    m.Add(MenuEntry.Item("New Window", "Ctrl+N", Keys(CTRL, (byte)'N')));
                    m.Add(MenuEntry.Item("New Tab", "Ctrl+T", Keys(CTRL, (byte)'T')));
                    m.Add(MenuEntry.Item("Open...", "Ctrl+O", Keys(CTRL, (byte)'O')));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("Close Window", "Ctrl+W", Keys(CTRL, (byte)'W')));
                    m.Add(MenuEntry.Item("Save", "Ctrl+S", Keys(CTRL, (byte)'S')));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("Print...", "Ctrl+P", Keys(CTRL, (byte)'P')));
                    break;

                case 3:
                    m.Add(MenuEntry.Item("Undo", "Ctrl+Z", Keys(CTRL, (byte)'Z')));
                    m.Add(MenuEntry.Item("Redo", "Ctrl+Y", Keys(CTRL, (byte)'Y')));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("Cut", "Ctrl+X", Keys(CTRL, (byte)'X')));
                    m.Add(MenuEntry.Item("Copy", "Ctrl+C", Keys(CTRL, (byte)'C')));
                    m.Add(MenuEntry.Item("Paste", "Ctrl+V", Keys(CTRL, (byte)'V')));
                    m.Add(MenuEntry.Item("Select All", "Ctrl+A", Keys(CTRL, (byte)'A')));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("Find...", "Ctrl+F", Keys(CTRL, (byte)'F')));
                    break;

                case 4:
                    IntPtr fsTarget = ActiveTarget();
                    bool fsOn = WindowFullscreen.IsOn(fsTarget);
                    m.Add(MenuEntry.Item(fsOn ? "Exit Full Screen" : "Enter Full Screen", fsOn ? "Esc" : null,
                        () => WindowFullscreen.Toggle(ActiveTarget())));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("Zoom In", "Ctrl++", Keys(CTRL, 0xBB)));
                    m.Add(MenuEntry.Item("Zoom Out", "Ctrl+-", Keys(CTRL, 0xBD)));
                    m.Add(MenuEntry.Item("Actual Size", "Ctrl+0", Keys(CTRL, (byte)'0')));
                    m.Add(MenuEntry.Sep());
                    m.Add(MenuEntry.Item("Reload", "F5", Keys(0x74)));
                    break;

                case 5:
                    IntPtr w = target;
                    bool any = w != IntPtr.Zero;
                    m.Add(MenuEntry.Item("Minimize", "Win+Down", !any ? null : (Action)(() => DockForm.MinimizeSafely(w))));
                    m.Add(MenuEntry.Item(any && Win32.IsZoomed(w) ? "Restore" : "Zoom", "Win+Up",
                        !any ? null : (Action)(() => NativeMethods.ShowWindowAsync(w, Win32.IsZoomed(w) ? 9 : 3))));
                    m.Add(MenuEntry.Item("Close Window", "Alt+F4", !any ? null : (Action)(() => Win32.PostMessage(w, WinUtil.WM_CLOSE, IntPtr.Zero, IntPtr.Zero))));
                    m.Add(MenuEntry.Sep());
                    int listed = 0;
                    foreach (KeyValuePair<string, List<IntPtr>> app in DockForm.EnumerateRunningWindows())
                    {
                        foreach (IntPtr h in app.Value)
                        {
                            if (listed >= 12) break;
                            string title = WinUtil.TitleOf(h);
                            if (title.Length > 46) title = title.Substring(0, 45) + "…";
                            IntPtr handle = h;
                            var entry = MenuEntry.Item(title, null, () => WinUtil.Focus(handle));
                            entry.Checked = handle == w;
                            m.Add(entry);
                            listed++;
                        }
                    }
                    if (listed == 0) m.Add(MenuEntry.Item("No open windows", null, null));
                    break;

                default:
                    // Help menu is intentionally empty: the bar keeps its macOS-style title, but every
                    // entry under it (Search, Windows Help, settings shortcuts) was removed on request.
                    break;
            }
            return m;
        }

        static void HideOthers(string exe)
        {
            foreach (KeyValuePair<string, List<IntPtr>> app in DockForm.EnumerateRunningWindows())
            {
                if (string.Equals(app.Key, exe, StringComparison.OrdinalIgnoreCase)) continue;
                DockForm.MinimizeSafely(app.Value);
            }
        }

        static void ShowAll()
        {
            foreach (KeyValuePair<string, List<IntPtr>> app in DockForm.EnumerateRunningWindows())
                foreach (IntPtr h in app.Value)
                    if (NativeMethods.IsIconic(h)) NativeMethods.ShowWindowAsync(h, 9);
        }

        // Asks every window of the app to close, like Cmd+Q.
        static void Quit(string exe)
        {
            List<IntPtr> handles;
            if (exe != null && DockForm.EnumerateRunningWindows().TryGetValue(exe, out handles))
                foreach (IntPtr h in handles) Win32.PostMessage(h, WinUtil.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }
    }

    // Order of the right-hand menu bar items (Settings > Menu bar): @bar-order in dock.txt.
    static class BarLayout
    {
        internal static RectangleF HitBounds(float x,float width,float scale,int height,float rightLimit)
        {
            float left = Math.Max(0,(float)Math.Round(x*scale));
            float right = Math.Min(rightLimit,(float)Math.Round((x+width)*scale));
            return new RectangleF(left,0,Math.Max(0,right-left),height);
        }

        internal static float Fit(int width,float scale,float span,int blocks,ref int gap)
        {
            if (span<=0 || blocks==0 || width<=0) return scale;
            int available = (int)Math.Floor((width/scale-span)/blocks);
            gap = Math.Min(gap,Math.Max(3,available));
            return Math.Min(scale,width/(span+blocks*gap));
        }

        // A running countdown / scheduled shutdown sits right next to the clock: the most visible spot on the
        // bar, instead of being buried at the inner end beside the CPU readout.
        internal static readonly string[] BarDefaultOrder = { "clock", "timer", "shutdown", "profile", "bell", "screenshot", "record", "control", "search", "battery", "apps", "wifi", "sound", "bluetooth", "display", "stats" };

        // Saved order (@bar-order), with anything missing appended in the default order and unknown ids dropped.
        internal static List<string> Order()
        {
            return Parse(SetCfg.Get("bar-order"));
        }

        internal static List<string> Parse(string v)
        {
            var res = new List<string>(BarDefaultOrder.Length);
            if (!string.IsNullOrWhiteSpace(v))
                foreach (string id in v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                { string t = id.Trim(); if (Array.IndexOf(BarDefaultOrder, t) >= 0 && !res.Contains(t)) res.Add(t); }
            foreach (string id in BarDefaultOrder) if (!res.Contains(id)) res.Add(id);
            return res;
        }

        internal static void Move(string id, int newIndex)
        {
            var o = Order(); o.Remove(id); o.Insert(Math.Max(0, Math.Min(o.Count, newIndex)), id);
            SetCfg.Set("bar-order", string.Join(",", o.ToArray()), false);
        }
    }

}
