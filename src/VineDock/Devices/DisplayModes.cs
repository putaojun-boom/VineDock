using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    // Bind every read, preview, save and rollback to the display that opened the sheet.
    static class DisplayModes
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplaySettings(string device, int index, ref DEVMODE dm);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int ChangeDisplaySettingsEx(string device, ref DEVMODE dm, IntPtr hwnd, uint flags, IntPtr param);

        const int WidthField=0x80000, HeightField=0x100000, FrequencyField=0x400000;
        internal const uint Test=2, Preview=0, Commit=0x40000001; // CDS_RESET | CDS_UPDATEREGISTRY

        internal struct Mode
        {
            internal int Width, Height, Hz;
            internal string Label { get { return Width + " × " + Height; } }
            internal bool Valid { get { return Width>0 && Height>0; } }
            internal bool SameSize(Mode other) { return Width==other.Width && Height==other.Height; }
            internal bool Matches(Mode other) { return SameSize(other) && (Hz==other.Hz || Hz<=1 && other.Hz<=1); }
        }

        internal interface IDisplay
        {
            Mode Read(bool saved);
            int Change(Mode target, uint flags);
        }

        internal sealed class Display : IDisplay
        {
            readonly string device;

            internal Display(string name)
            {
                if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("显示器名称为空");
                device = name;
            }

            bool ReadMode(int index, out Mode mode)
            {
                var dm = new DEVMODE { dmSize=(short)Marshal.SizeOf(typeof(DEVMODE)) };
                bool ok = EnumDisplaySettings(device,index,ref dm);
                mode = ok && (index<0 || dm.dmBitsPerPel>=32)
                    ? new Mode { Width=dm.dmPelsWidth, Height=dm.dmPelsHeight, Hz=dm.dmDisplayFrequency }
                    : new Mode();
                return ok;
            }

            public Mode Read(bool saved)
            {
                Mode mode;
                ReadMode(saved ? -2 : -1,out mode);
                return mode;
            }

            internal List<Mode> Supported()
            {
                var modes = new List<Mode>();
                Mode mode;
                for (int i=0; ReadMode(i,out mode); i++)
                    if (mode.Width>=800 && mode.Height>=600) modes.Add(mode);
                return modes;
            }

            public int Change(Mode target, uint flags)
            {
                // Never change the desktop origin, orientation or colour depth.
                var dm = new DEVMODE {
                    dmSize=(short)Marshal.SizeOf(typeof(DEVMODE)),
                    dmPelsWidth=target.Width, dmPelsHeight=target.Height,
                    dmDisplayFrequency=target.Hz, dmFields=WidthField | HeightField
                };
                if (target.Hz>1) dm.dmFields |= FrequencyField;
                return ChangeDisplaySettingsEx(device,ref dm,IntPtr.Zero,flags,IntPtr.Zero);
            }
        }

        // The resolution control should not silently switch to the highest refresh rate.
        internal static void Choices(Mode current, List<Mode> supported, List<Mode> sizes, List<int> rates)
        {
            rates.Clear();
            sizes.Clear();
            if (!current.Valid) return;
            if (current.Hz>1) rates.Add(current.Hz);
            foreach (Mode mode in supported)
            {
                if (mode.SameSize(current))
                {
                    if (mode.Hz>1 && !rates.Contains(mode.Hz)) rates.Add(mode.Hz);
                    continue;
                }
                int index=sizes.FindIndex(m => m.SameSize(mode));
                if (index<0) { sizes.Add(mode); continue; }
                int old=sizes[index].Hz;
                if (current.Hz<=1 ? mode.Hz>old :
                    mode.Hz>1 && (old<=1 || Math.Abs(mode.Hz-current.Hz)<Math.Abs(old-current.Hz)))
                    sizes[index]=mode;
            }
            // Keep the visible rows in the same order after selecting one.
            sizes.Add(current);
            sizes.Sort((a,b) => a.Width==b.Width ? b.Height.CompareTo(a.Height) : b.Width.CompareTo(a.Width));
            if (sizes.Count>3 && sizes.FindIndex(m=>m.SameSize(current))>=3) sizes[2]=current;
            if (sizes.Count>3) sizes.RemoveRange(3,sizes.Count-3);
            rates.Sort();
            while (rates.Count>3) rates.RemoveAt(rates[0]==current.Hz ? 1 : 0);
        }

        static int switching;
        internal static string Apply(IDisplay display, Mode expected, Mode target, Func<Mode,bool> confirm)
        {
            if (System.Threading.Interlocked.Exchange(ref switching,1)!=0) return "请先完成上一次显示设置。";
            try { return Switch(display,expected,target,confirm); }
            finally { System.Threading.Interlocked.Exchange(ref switching,0); }
        }

        static string Switch(IDisplay display, Mode expected, Mode target, Func<Mode,bool> confirm)
        {
            Mode old=display.Read(false);
            if (!old.Valid || !target.Valid) return "无法读取这块显示器，请检查连接。";
            if (old.Matches(target)) return null;
            if (!old.Matches(expected)) return "显示设置刚刚发生变化，请重新打开面板选择。";
            Mode previous=display.Read(true);
            if (!previous.Valid) return "无法读取已保存的显示设置，本次未切换。";
            int code=display.Change(target,Test);
            if (code!=0) return "驱动不支持该分辨率和刷新率组合（"+code+"）。";
            code=display.Change(target,Preview);
            if (code!=0) return "Windows 未能切换显示模式（"+code+"）。";

            // Keep the preview separate from the saved preference. Closing the
            // flyout during WM_DISPLAYCHANGE cannot cancel the confirmation.
            bool kept=false, wrote=false;
            string error=null;
            try
            {
                Mode live=display.Read(false);
                if (!target.Matches(live)) error="系统未采用所选的分辨率或刷新率。";
                else if (confirm(live))
                {
                    if (!live.Matches(display.Read(false)))
                        error="确认期间显示模式已改变，请检查显卡或远程显示设置。";
                    else
                    {
                        // The preview is already active. Explicitly commit that
                        // exact device mode even when Windows sees no size delta.
                        code=display.Change(live,Commit);
                        wrote=code==0 || code==1;
                        Mode persisted=display.Read(true);
                        Mode active=display.Read(false);
                        kept=code==0 && live.Matches(persisted) && live.Matches(active);
                        if (!kept) error=code==0 ? "保存后显示模式不一致。当前 "+active.Label+"，已保存 "+persisted.Label+"。" :
                            "Windows 未能保存显示设置（"+code+"）。";
                    }
                }
            }
            finally
            {
                if (!kept)
                {
                    bool ok=true;
                    if (wrote && !previous.Matches(display.Read(true)))
                        ok=display.Change(previous,Commit)==0 && previous.Matches(display.Read(true));
                    Mode now=display.Read(false);
                    if (now.Valid && !old.Matches(now) && (wrote || target.Matches(now)))
                        ok=(display.Change(old,Preview)==0 && old.Matches(display.Read(false))) && ok;
                    if (!ok || !now.Valid) error="无法确认已恢复原显示模式，请在 Windows 显示设置中检查。";
                }
            }
            return error;
        }

        internal static bool Confirm(string device, Mode mode)
        {
            Screen screen=Array.Find(Screen.AllScreens, s => string.Equals(s.DeviceName,device,StringComparison.OrdinalIgnoreCase));
            if (screen==null) return false;
            using (var dialog=new DisplayConfirmDialog(screen,mode))
                return dialog.ShowDialog()==DialogResult.OK;
        }
    }

    // 1.0.44: native Windows 11-style display confirmation.
    // White message area, #F3F3F3 command area, standard 4px-radius buttons and the
    // system accent colour. All pixels derive from 96-dpi logical units and scale
    // to the target monitor so 100%–250% DPI keeps the same proportions.
    sealed class DisplayConfirmDialog : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
        const int LogicalW=324, LogicalH=200;
        const int TotalSeconds=15;
        readonly float scale;
        readonly DisplayModes.Mode mode;
        readonly Timer timer=new Timer();
        readonly Stopwatch clock=new Stopwatch();
        readonly DisplayActionButton keep,restore;
        readonly Font titleFont,descFont;
        readonly Color accent;
        int lastSeconds=-1;

        internal DisplayConfirmDialog(Screen screen, DisplayModes.Mode mode, float forcedScale = 0f)
        {
            this.mode=mode;
            Rectangle area=screen.WorkingArea;
            if (forcedScale > 0f) scale=forcedScale;
            else
            {
                float fit=Math.Min((area.Width-24f)/LogicalW,(area.Height-24f)/LogicalH);
                scale=Math.Max(0.5f,Math.Min(Dpi.Of(screen),fit));
            }
            accent=SystemAccentBase();

            Text="VineDock · 显示设置";
            AutoScaleMode=AutoScaleMode.None;
            TopMost=true;
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;
            MinimizeBox=false;
            BackColor=Color.White;
            DoubleBuffered=true;
            KeyPreview=true;
            AccessibleName="VineDock 显示设置";
            AccessibleRole=AccessibleRole.Dialog;

            titleFont=new Font("Microsoft YaHei UI",20f*scale,FontStyle.Bold,GraphicsUnit.Pixel);
            descFont=new Font("Microsoft YaHei UI",14f*scale,FontStyle.Regular,GraphicsUnit.Pixel);

            keep=new DisplayActionButton("保留更改",false,accent);
            restore=new DisplayActionButton("恢复",true,accent);
            // 保持原生按钮顺序：左“保留更改”（Enter），右“恢复”（Esc / 倒计时结束）。
            keep.DialogResult=DialogResult.OK;
            restore.DialogResult=DialogResult.Cancel;
            keep.Bounds=LR(24,136,132,32);
            restore.Bounds=LR(168,136,132,32);
            keep.TabIndex=0;
            restore.TabIndex=1;
            Controls.Add(keep);
            Controls.Add(restore);
            AcceptButton=keep;
            CancelButton=restore;
            ActiveControl=keep;

            ClientSize=new Size(Px(LogicalW),Px(LogicalH));
            Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);

            timer.Interval=200;
            timer.Tick+=delegate {
                int leftSec=SecondsLeft();
                if (leftSec<=0)
                {
                    timer.Stop();
                    if (!IsDisposed) DialogResult=DialogResult.Cancel;
                    return;
                }
                if (leftSec!=lastSeconds)
                {
                    lastSeconds=leftSec;
                    Invalidate();
                }
            };
            Shown+=delegate {
                lastSeconds=SecondsLeft();
                clock.Start();
                timer.Start();
                Activate();
                keep.Focus();
                AccessibleDescription="保留 "+ModeText()+" 的显示设置？在 "+lastSeconds+" 秒内还原为以前的显示器设置。";
            };
            FormClosed+=delegate { timer.Stop(); };
        }

        static Color SystemAccentBase()
        {
            if (SystemInformation.HighContrast) return SystemColors.Highlight;
            try
            {
                using (var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    object v=key==null ? null : key.GetValue("AccentColor");
                    if (v is int)
                    {
                        int n=(int)v;
                        int r=n & 255, g=(n>>8) & 255, b=(n>>16) & 255;
                        // 原生任务对话框的命令按钮比窗口强调色略深。
                        return Color.FromArgb(255,(int)Math.Round(r*0.70),(int)Math.Round(g*0.70),(int)Math.Round(b*0.70));
                    }
                }
            }
            catch { }
            return Color.FromArgb(0,103,192);
        }

        int Px(float v) { return (int)Math.Round(v*scale); }
        Rectangle LR(int x,int y,int w,int h) { return new Rectangle(Px(x),Px(y),Px(w),Px(h)); }
        string ModeText() { return mode.Label+(mode.Hz>1 ? " · "+mode.Hz+" Hz" : ""); }
        int SecondsLeft()
        {
            int s=(int)Math.Ceiling(TotalSeconds-clock.Elapsed.TotalSeconds);
            return s<0 ? 0 : s;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            bool hc=SystemInformation.HighContrast;
            Color ink=hc ? SystemColors.WindowText : Color.FromArgb(26,26,26);
            Color footer=hc ? SystemColors.Control : Color.FromArgb(243,243,243);
            Color line=hc ? SystemColors.ControlDark : Color.FromArgb(229,229,229);
            g.Clear(hc ? SystemColors.Window : BackColor);

            int footerTop=Px(112);
            using (var b=new SolidBrush(footer)) g.FillRectangle(b,0,footerTop,Width,Height-footerTop);
            using (var p=new Pen(line,Math.Max(1f,scale))) g.DrawLine(p,0,footerTop,Width,footerTop);

            int leftSec=lastSeconds>0 ? lastSeconds : SecondsLeft();
            var flags=TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            TextRenderer.DrawText(g,"是否保留这些显示器设置？",titleFont,LR(24,24,280,30),ink,flags);
            TextRenderer.DrawText(g,"在 "+leftSec+" 秒内还原为以前的显示器设置。",descFont,LR(24,66,280,22),ink,flags);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round=2; DwmSetWindowAttribute(Handle,33,ref round,4); } catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            timer.Dispose();
            titleFont.Dispose();
            descFont.Dispose();
            base.OnFormClosed(e);
        }
    }

    sealed class DisplayActionButton : Button
    {
        readonly bool primary;
        readonly Color accent;
        bool hover,down;

        internal DisplayActionButton(string text,bool primary,Color accent)
        {
            Text=text;
            this.primary=primary;
            this.accent=accent;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,true);
            FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;
            BackColor=Color.Transparent;
            UseVisualStyleBackColor=false;
            Cursor=Cursors.Hand;
            TabStop=true;
        }

        static GraphicsPath Round(RectangleF r,float radius)
        {
            var p=new GraphicsPath();
            float d=Math.Max(1f,radius*2f);
            p.AddArc(r.Left,r.Top,d,d,180,90);
            p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            bool hc=SystemInformation.HighContrast;
            float k=Math.Max(0.5f,Height/32f);
            g.Clear(Parent!=null ? Parent.BackColor : Color.White);
            var r=new RectangleF(0.5f,0.5f,Width-1f,Height-1f);
            Color fill,edge,ink;
            if (hc)
            {
                fill=primary ? SystemColors.Highlight : SystemColors.Control;
                edge=primary ? SystemColors.Highlight : SystemColors.ControlDark;
                ink=primary ? SystemColors.HighlightText : SystemColors.ControlText;
            }
            else if (primary)
            {
                fill=down ? Color.FromArgb((int)(accent.R*0.82),(int)(accent.G*0.82),(int)(accent.B*0.82))
                    : hover ? Color.FromArgb(Math.Min(255,accent.R+18),Math.Min(255,accent.G+18),Math.Min(255,accent.B+18))
                    : accent;
                edge=fill;
                ink=Color.White;
            }
            else
            {
                fill=down ? Color.FromArgb(235,235,235) : hover ? Color.FromArgb(249,249,249) : Color.White;
                edge=Color.FromArgb(208,208,208);
                ink=Color.FromArgb(26,26,26);
            }
            using (var path=Round(r,4f*k))
            {
                using (var b=new SolidBrush(fill)) g.FillPath(b,path);
                using (var p=new Pen(edge,Math.Max(1f,k))) g.DrawPath(p,path);
            }
            var font=new Font("Microsoft YaHei UI",14f*k,FontStyle.Regular,GraphicsUnit.Pixel);
            try
            {
                var flags=TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
                TextRenderer.DrawText(g,Text,font,ClientRectangle,ink,flags);
                if (Focused && ShowFocusCues)
                {
                    var ring=new RectangleF(2.5f*k,2.5f*k,Width-5f*k,Height-5f*k);
                    using (var path=Round(ring,2.5f*k))
                    using (var p=new Pen(primary && !hc ? Color.FromArgb(235,255,255,255) : SystemColors.ControlText,1.5f*k))
                        g.DrawPath(p,path);
                }
            }
            finally { font.Dispose(); }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover=true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover=false; down=false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button==MouseButtons.Left) { down=true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); down=false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }
}