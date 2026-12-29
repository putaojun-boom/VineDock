using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineWidget
{
    abstract class LayeredForm : Form
    {
        readonly bool noActivate;
        VineDock.Surface backing;
        protected virtual void FinishFrame() { }
        void DropCanvas(){
            canvas=null;
            if(backing!=null){backing.Dispose();backing=null;}
        }
        protected override void Dispose(bool disposing){
            if(disposing)DropCanvas();
            base.Dispose(disposing);
        }
        protected void SubmitPart(Rectangle dirty){
            if(backing!=null && IsHandleCreated)
                backing.Present(Handle,Left,Top,255,dirty);
        }
        Bitmap canvas;
        float dpiScale = 1f;

        // A card that draws a small pill on a large transparent sheet still owns the whole rectangle, so a
        // click on the empty part would land on the card instead of the desktop. Subclasses answer by
        // geometry -- a rectangle compare -- never by reading pixels: the hit test runs on every mouse move.
        protected virtual bool HitTransparent(Point client)
        {
            return false;
        }

        protected override void WndProc(ref Message m)
        {
            // These layered forms paint and hit-test in the same logical units.
            // The framework event is optional on .NET Framework, so consume the
            // native notification once instead of also accepting automatic scaling.
            if (m.Msg == 0x02E0 && m.LParam != IntPtr.Zero)
            {
                int dpi = (int)(m.WParam.ToInt64() & 0xffff);
                var r = (VineDock.Win32.RECT)Marshal.PtrToStructure(m.LParam, typeof(VineDock.Win32.RECT));
                if (dpi > 0 && r.Right > r.Left && r.Bottom > r.Top)
                {
                    float previous = dpiScale;
                    dpiScale = dpi / 96f;
                    if (!VineDock.GameMode.On)
                        OnDisplayScale(previous, Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom));
                    return;
                }
            }
            // A no-activate window still has to answer WM_MOUSEACTIVATE with MA_NOACTIVATE. Left at the
            // default the system spends the click trying to activate a window that cannot take focus,
            // and the button never sees a mouse down -- clicks looked dead while hover kept working.
            if (m.Msg == 0x0021 && noActivate)
            {
                m.Result = (IntPtr)3; // MA_NOACTIVATE
                return;
            }
            base.WndProc(ref m);
            if (m.Msg != 0x0084 || m.Result != (IntPtr)1) return;
            long packed = m.LParam.ToInt64();
            Point screen = new Point((short)(packed & 0xFFFF), (short)((packed >> 16) & 0xFFFF));
            if (!HitTransparent(PointToClient(screen))) return;
            m.Result = (IntPtr)(-1); // HTTRANSPARENT: let the click through to whatever is behind
        }

        protected LayeredForm(bool noActivate)
        {
            this.noActivate = noActivate;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        }

        public float DpiScale
        {
            get { return dpiScale; }
        }

        protected void RefreshDpiScale()
        {
            if (IsHandleCreated) dpiScale = Native.GetDpiScale(Handle);
        }

        public Bitmap Canvas
        {
            get { return canvas; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW;
                if (noActivate) cp.ExStyle |= Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return noActivate; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            dpiScale = Native.GetDpiScale(Handle);
        }

        protected abstract void OnDisplayScale(float previous, Rectangle suggested);

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Render();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            DropCanvas();
            if (Visible && IsHandleCreated) Render();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            // Keep paint empty: re-presenting from WM_PAINT caused a repaint loop
            // and high CPU. Layered surfaces are refreshed by Render(), while the
            // move handler below keeps a dragged card's surface attached.
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        protected double lastPaintMs,lastPresentMs;
        public virtual void Render()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
            var meter=System.Diagnostics.Stopwatch.StartNew();
            if (canvas == null || canvas.Width != Width || canvas.Height != Height)
            {
                DropCanvas();
                backing=new VineDock.Surface(Width,Height);
                canvas=backing.Bitmap;
            }

            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.ScaleTransform(dpiScale, dpiScale);
                Draw(g, Width / dpiScale, Height / dpiScale);
            }

            FinishFrame();
            lastPaintMs=meter.Elapsed.TotalMilliseconds;
            meter.Restart();
            Present(canvas);
            lastPresentMs=meter.Elapsed.TotalMilliseconds;
        }

        protected abstract void Draw(Graphics g, float width, float height);

        // Hand the wallpaper one composited frame: the card submits a fully transparent
        // surface so a screen capture taken right after sees the desktop underneath it
        // instead of the card's own last paint. The caller must redraw before the frame
        // is allowed to stay, otherwise the card visibly blinks out.
        protected void ClearSurface()
        {
            if (canvas == null || !IsHandleCreated) return;
            using (Graphics g = Graphics.FromImage(canvas))
                g.Clear(Color.Transparent);
            Present(canvas);
        }

        protected Point ToLogical(Point point)
        {
            return new Point((int)Math.Round(point.X / dpiScale), (int)Math.Round(point.Y / dpiScale));
        }

        protected RectangleF ToLogical(Rectangle rect)
        {
            return new RectangleF(rect.X / dpiScale, rect.Y / dpiScale,
                rect.Width / dpiScale, rect.Height / dpiScale);
        }

        void Present(Bitmap bitmap)
        {
            if(backing!=null)backing.PresentHere(Handle);
        }
    }
}
