// macOS-style screenshot overlay. The whole virtual desktop is frozen first, then a borderless
// topmost window shows it dimmed. Drag to select an area, drag inside to move it, drag an edge or
// corner to resize, Enter saves, Ctrl+C copies, Esc cancels. Double-click the empty desktop grabs
// the whole screen. The real screen is captured before this window appears, so the overlay itself
// never ends up in the picture.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    static class ScreenshotTool
    {
        static readonly object gate = new object();
        static ScreenshotOverlayForm current;
        static bool starting;

        // Entry point used by the menu bar button, Control Center tile and the screenshot panel row.
        public static void Begin()
        {
            lock (gate)
            {
                if (current != null && !current.IsDisposed)
                {
                    try { current.Activate(); } catch { }
                    return;
                }
                if (starting) return;
                starting = true;
            }

            var thread = new Thread(delegate()
            {
                ScreenshotOverlayForm form = null;
                Bitmap frozen = null;
                try
                {
                    // Let the menu bar menu / Control Center finish its close animation first,
                    // otherwise the fading panel is frozen into the screenshot.
                    Thread.Sleep(280);
                    Rectangle bounds = SystemInformation.VirtualScreen;
                    frozen = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(frozen))
                        g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
                    form = new ScreenshotOverlayForm(frozen, bounds);
                    lock (gate) current = form;
                    Application.Run(form);
                }
                catch (Exception ex)
                {
                    if (frozen != null) frozen.Dispose();
                    ScreenCapture.Toast("截图失败：" + ex.Message);
                }
                finally
                {
                    lock (gate)
                    {
                        starting = false;
                        if (current == form) current = null;
                    }
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
        }

        // Offline check: crop + full chrome render, no screen capture and no UI shown.
        // Called by "--shot-selftest <dir>".
        public static int SelfTest(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                Typography.Configure(AppPaths.Config);

                var lines = new List<string>();
                using (Bitmap desktop = FakeDesktop(1440, 900))
                {
                    Rectangle pick = new Rectangle(320, 230, 640, 360);
                    using (Bitmap crop = desktop.Clone(pick, PixelFormat.Format32bppArgb))
                    {
                        string cropPath = Path.Combine(dir, "crop.png");
                        crop.Save(cropPath, ImageFormat.Png);
                        Color corner = crop.GetPixel(0, 0);
                        lines.Add("crop=" + crop.Width + "x" + crop.Height);
                        lines.Add("crop-corner=" + corner.R + "," + corner.G + "," + corner.B);
                    }

                    using (var canvas = new Bitmap(1440, 900))
                    using (Graphics g = Graphics.FromImage(canvas))
                    {
                        g.PageUnit = GraphicsUnit.Pixel;
                        Render(g, canvas.Size, desktop, pick, true, false, true, 0, 1.5f);
                        canvas.Save(Path.Combine(dir, "overlay-preview.png"), ImageFormat.Png);
                    }

                    using (var canvas = new Bitmap(1440, 900))
                    using (Graphics g = Graphics.FromImage(canvas))
                    {
                        g.PageUnit = GraphicsUnit.Pixel;
                        Render(g, canvas.Size, desktop, Rectangle.Empty, false, false, false, 0, 1.5f);
                        canvas.Save(Path.Combine(dir, "overlay-empty.png"), ImageFormat.Png);
                    }
                }
                lines.Add("ok=1");
                File.WriteAllLines(Path.Combine(dir, "selftest.txt"), lines.ToArray());
                return 0;
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(dir, "selftest.txt"), "failed=" + ex); } catch { }
                return 1;
            }
        }

        static Bitmap FakeDesktop(int w, int h)
        {
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, w, h),
                    Color.FromArgb(36, 52, 82), Color.FromArgb(122, 146, 168), 35f))
                    g.FillRectangle(brush, 0, 0, w, h);
                using (var glow = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
                {
                    g.FillEllipse(glow, w - 560, -180, 720, 720);
                    g.FillEllipse(glow, -210, h - 430, 560, 560);
                }

                // A fake chat window, so the preview shows what a dimmed selection looks like.
                var win = new Rectangle(150, 140, 1100, 610);
                using (var path = SetUi.Round(win, 14))
                using (var fill = new SolidBrush(Color.FromArgb(246, 248, 251)))
                using (var line = new Pen(Color.FromArgb(40, 0, 0, 0), 1f))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(line, path);
                }
                using (var bar = new SolidBrush(Color.FromArgb(236, 240, 245)))
                    g.FillRectangle(bar, win.Left + 1, win.Top + 1, win.Width - 2, 48);
                using (var dot = new SolidBrush(Color.FromArgb(255, 95, 87)))
                    g.FillEllipse(dot, win.Left + 20, win.Top + 18, 12, 12);
                using (var dot = new SolidBrush(Color.FromArgb(255, 189, 46)))
                    g.FillEllipse(dot, win.Left + 40, win.Top + 18, 12, 12);
                using (var dot = new SolidBrush(Color.FromArgb(39, 201, 63)))
                    g.FillEllipse(dot, win.Left + 60, win.Top + 18, 12, 12);

                Font title = Typography.Text(14f, Weight.Semibold);
                Font body = Typography.Text(10.5f);
                Font small = Typography.Text(9f);
                using (var ink = new SolidBrush(Color.FromArgb(32, 40, 52)))
                using (var dim = new SolidBrush(Color.FromArgb(120, 132, 146)))
                {
                    Gfx.DrawString(g, "微信支付", title, ink, win.Left + 92, win.Top + 13);
                    Gfx.DrawString(g, "账单详情", small, dim, win.Left + 92, win.Top + 33);
                    Gfx.DrawString(g, "广东粤通卡ETC服务", title, ink, win.Left + 48, win.Top + 92);
                    Gfx.DrawString(g, "交易单号", body, dim, win.Left + 48, win.Top + 150);
                    Gfx.DrawString(g, "4200 1234 5678 9012 3456 7890 1234", body, ink, win.Left + 140, win.Top + 150);
                    Gfx.DrawString(g, "通行金额", body, dim, win.Left + 48, win.Top + 196);
                    Gfx.DrawString(g, "¥36.00", Typography.Text(18f, Weight.Semibold), ink, win.Left + 140, win.Top + 190);
                    Gfx.DrawString(g, "付款时间", body, dim, win.Left + 48, win.Top + 248);
                    Gfx.DrawString(g, "2026-12-10 22:18:44", body, ink, win.Left + 140, win.Top + 248);
                    Gfx.DrawString(g, "开票状态", body, dim, win.Left + 48, win.Top + 294);
                    Gfx.DrawString(g, "未开票", body, ink, win.Left + 140, win.Top + 294);
                }

                // A small floating calculator, to make the dim layer obvious at the edges.
                var card = new Rectangle(980, 470, 300, 220);
                using (var path = SetUi.Round(card, 16))
                using (var fill = new SolidBrush(Color.FromArgb(32, 36, 44)))
                    g.FillPath(fill, path);
                using (var ink = new SolidBrush(Color.FromArgb(240, 244, 248)))
                    Gfx.DrawString(g, "36.00", Typography.Text(30f, Weight.Semibold), ink, card.Left + 26, card.Top + 22);
            }
            return bmp;
        }

        // Shared by runtime and offline preview, so what the self-test renders is exactly what ships.
        internal static void Render(Graphics g, Size size, Bitmap shot, Rectangle sel, bool hasSel,
            bool dragging, bool showTools, int hot, float ui)
        {
            g.PageUnit = GraphicsUnit.Pixel;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            if (shot != null)
                g.DrawImage(shot, new Rectangle(0, 0, size.Width, size.Height),
                    0, 0, shot.Width, shot.Height, GraphicsUnit.Pixel);

            using (var dim = new SolidBrush(Color.FromArgb(118, 8, 10, 14)))
                g.FillRectangle(dim, 0, 0, size.Width, size.Height);

            bool visible = (hasSel || dragging) && sel.Width > 1 && sel.Height > 1;
            if (visible)
            {
                Rectangle r = Rectangle.Intersect(sel, new Rectangle(0, 0, size.Width, size.Height));
                if (r.Width > 0 && r.Height > 0 && shot != null)
                    g.DrawImage(shot, r, r, GraphicsUnit.Pixel);

                using (var edge = new Pen(Color.FromArgb(245, 255, 255, 255), 1f))
                    g.DrawRectangle(edge, r.X, r.Y, r.Width - 1, r.Height - 1);
                using (var accent = new Pen(Color.FromArgb(120, 0, 122, 255), 1f))
                    g.DrawRectangle(accent, r.X + 1, r.Y + 1, Math.Max(0, r.Width - 3), Math.Max(0, r.Height - 3));

                if (showTools)
                {
                    foreach (Rectangle handle in Handles(r, ui))
                    {
                        using (var fill = new SolidBrush(Color.FromArgb(250, 255, 255, 255)))
                            g.FillRectangle(fill, handle);
                        using (var line = new Pen(Color.FromArgb(210, 0, 122, 255), 1f))
                            g.DrawRectangle(line, handle.X, handle.Y, handle.Width - 1, handle.Height - 1);
                    }
                }

                DrawSizeBadge(g, size, r, ui);
            }

            string hint;
            if (dragging) hint = "松开鼠标完成选择 · Esc 退出";
            else if (hasSel) hint = "拖动边缘调整 · Enter 保存 · Ctrl+C 复制 · Esc 退出";
            else hint = "拖动鼠标框选区域 · 双击整屏截图 · Esc 退出";
            DrawHint(g, size, hint, ui);

            if (hasSel && !dragging && showTools && sel.Width > 1 && sel.Height > 1)
                DrawTools(g, size, sel, ui, hot);
        }

        internal static Rectangle[] Handles(Rectangle sel, float ui)
        {
            int s = Math.Max(5, Dpi.S(7, ui));
            int half = s / 2;
            int x0 = sel.Left, x1 = sel.Right - 1, y0 = sel.Top, y1 = sel.Bottom - 1;
            int cx = sel.Left + sel.Width / 2, cy = sel.Top + sel.Height / 2;
            return new Rectangle[]
            {
                new Rectangle(x0 - half, y0 - half, s, s),
                new Rectangle(cx - half, y0 - half, s, s),
                new Rectangle(x1 - half, y0 - half, s, s),
                new Rectangle(x0 - half, cy - half, s, s),
                new Rectangle(x1 - half, cy - half, s, s),
                new Rectangle(x0 - half, y1 - half, s, s),
                new Rectangle(cx - half, y1 - half, s, s),
                new Rectangle(x1 - half, y1 - half, s, s)
            };
        }

        internal struct ToolLayout
        {
            public Rectangle Bar, Save, Copy, Cancel;
        }

        internal static ToolLayout Tools(Size client, Rectangle sel, float ui)
        {
            int pad = Dpi.S(8, ui);
            int gap = Dpi.S(6, ui);
            int bw = Dpi.S(76, ui);
            int bh = Dpi.S(42, ui);
            int w = pad * 2 + bw * 3 + gap * 2;
            int h = bh + pad * 2;
            int x = sel.Right - w;
            if (x < Dpi.S(8, ui)) x = Dpi.S(8, ui);
            int y = sel.Bottom + Dpi.S(10, ui);
            if (y + h > client.Height - Dpi.S(8, ui)) y = sel.Top - Dpi.S(10, ui) - h;
            if (y < Dpi.S(8, ui)) y = sel.Bottom - Dpi.S(10, ui) - h;
            if (y < Dpi.S(8, ui)) y = Dpi.S(8, ui);

            var layout = new ToolLayout();
            layout.Bar = new Rectangle(x, y, w, h);
            int bx = x + pad;
            int by = y + pad;
            layout.Save = new Rectangle(bx, by, bw, bh);
            layout.Copy = new Rectangle(bx + bw + gap, by, bw, bh);
            layout.Cancel = new Rectangle(bx + (bw + gap) * 2, by, bw, bh);
            return layout;
        }

        static void DrawHint(Graphics g, Size size, string text, float ui)
        {
            Font font = Typography.Text(10.5f, Weight.Medium);
            SizeF measure = g.MeasureString(Zh.T(text), font, 2000, StringFormat.GenericTypographic);
            int padX = Dpi.S(16, ui);
            int h = Dpi.S(34, ui);
            int w = (int)Math.Ceiling(measure.Width) + padX * 2;
            int x = (size.Width - w) / 2;
            int y = Dpi.S(24, ui);
            var r = new Rectangle(x, y, w, h);
            using (var path = SetUi.Round(r, h / 2f))
            using (var fill = new SolidBrush(Color.FromArgb(226, 26, 29, 36)))
            using (var line = new Pen(Color.FromArgb(46, 255, 255, 255), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(line, path);
            }
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var ink = new SolidBrush(Color.FromArgb(246, 248, 251)))
                Gfx.DrawString(g, text, font, ink, r, sf);
        }

        static void DrawSizeBadge(Graphics g, Size size, Rectangle sel, float ui)
        {
            string text = sel.Width.ToString("0", CultureInfo.InvariantCulture) + " × " +
                          sel.Height.ToString("0", CultureInfo.InvariantCulture);
            Font font = Typography.Text(10.5f, Weight.Semibold);
            SizeF measure = g.MeasureString(text, font, 1000, StringFormat.GenericTypographic);
            int padX = Dpi.S(10, ui);
            int h = Dpi.S(26, ui);
            int w = (int)Math.Ceiling(measure.Width) + padX * 2;
            int x = sel.Left;
            int y = sel.Top - h - Dpi.S(8, ui);
            if (y < Dpi.S(8, ui)) y = sel.Top + Dpi.S(8, ui);
            if (x + w > size.Width - Dpi.S(8, ui)) x = size.Width - w - Dpi.S(8, ui);
            if (x < Dpi.S(8, ui)) x = Dpi.S(8, ui);
            var r = new Rectangle(x, y, w, h);
            using (var path = SetUi.Round(r, Dpi.S(6, ui)))
            using (var fill = new SolidBrush(Color.FromArgb(232, 24, 27, 34)))
            using (var line = new Pen(Color.FromArgb(42, 255, 255, 255), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(line, path);
            }
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var ink = new SolidBrush(Color.FromArgb(246, 248, 251)))
                Gfx.DrawString(g, text, font, ink, r, sf);
        }

        static void DrawTools(Graphics g, Size size, Rectangle sel, float ui, int hot)
        {
            ToolLayout layout = Tools(size, sel, ui);
            Rectangle bar = layout.Bar;
            using (var path = SetUi.Round(bar, Dpi.S(12, ui)))
            using (var fill = new SolidBrush(Color.FromArgb(232, 26, 29, 36)))
            using (var line = new Pen(Color.FromArgb(50, 255, 255, 255), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(line, path);
            }

            DrawToolButton(g, layout.Save, "保存", true, hot == 1, ui);
            DrawToolButton(g, layout.Copy, "复制", false, hot == 2, ui);
            DrawToolButton(g, layout.Cancel, "取消", false, hot == 3, ui);
        }

        static void DrawToolButton(Graphics g, Rectangle r, string text, bool primary, bool hover, float ui)
        {
            Color fillColor;
            if (primary) fillColor = hover ? Color.FromArgb(255, 40, 140, 255) : Color.FromArgb(255, 0, 122, 255);
            else fillColor = hover ? Color.FromArgb(44, 255, 255, 255) : Color.FromArgb(0, 255, 255, 255);
            using (var path = SetUi.Round(r, Dpi.S(8, ui)))
            using (var fill = new SolidBrush(fillColor))
                g.FillPath(fill, path);

            Font font = Typography.Text(10.5f, Weight.Semibold);
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var ink = new SolidBrush(Color.FromArgb(246, 248, 251)))
                Gfx.DrawString(g, text, font, ink, r, sf);
        }

        internal static string UniquePath(string dir)
        {
            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss");
            string path = Path.Combine(dir, "Screenshot " + stamp + ".png");
            int n = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(dir, "Screenshot " + stamp + " (" + n.ToString(CultureInfo.InvariantCulture) + ").png");
                n++;
            }
            return path;
        }
    }

    sealed class ScreenshotOverlayForm : Form
    {
        readonly Bitmap shot;
        readonly float ui;
        readonly System.Windows.Forms.Timer raise = new System.Windows.Forms.Timer();

        Rectangle sel;
        bool hasSel, dragging, moving, resizing;
        int handle = -1;
        Point downPt;
        Rectangle downRect;
        int hot;

        public ScreenshotOverlayForm(Bitmap frozen, Rectangle bounds)
        {
            shot = frozen;
            ui = Dpi.Of(Screen.PrimaryScreen);
            if (ui < 1f) ui = 1f;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Bounds = bounds;
            TopMost = true;
            ZOrder.Assign(this, ZOrder.LayerOverlay);
            KeyPreview = true;
            Cursor = Cursors.Cross;
            BackColor = Color.Black;
            DoubleBuffered = true;
            // VineDock's fullscreen watcher treats windows titled "截图"/"screenshot" as capture UI and
            // keeps the dock and menu bar steady while the overlay is up.
            Text = "VineDock 截图";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

            // The overlay owns the top of the z-order while the user picks an area: park the dock,
            // the bar and the island under it so they stop fighting for it (that fight is what looked
            // like blinking), and hand them back when the shot is taken.
            ScreenCapture.EnterCapture();
            raise.Interval = 450;
            raise.Tick += delegate { ScreenCapture.RaiseTopmost(Handle); };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80; // tool window: no Alt+Tab entry
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                WinUtil.Focus(Handle);
                Activate();
                BringToFront();
                Focus();
            }
            catch { }
            raise.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            ScreenCapture.LeaveCapture();
            raise.Stop();
            raise.Dispose();
            if (shot != null) shot.Dispose();
            base.OnFormClosed(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            ScreenshotTool.Render(e.Graphics, ClientSize, shot, sel, hasSel || dragging, dragging,
                hasSel && !dragging, hot, ui);
        }

        Rectangle Client
        {
            get { return new Rectangle(0, 0, ClientSize.Width, ClientSize.Height); }
        }

        static Rectangle Normalize(Point a, Point b)
        {
            int x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y);
            int w = Math.Abs(a.X - b.X), h = Math.Abs(a.Y - b.Y);
            return new Rectangle(x, y, w, h);
        }

        Rectangle Clamp(Rectangle r)
        {
            Rectangle c = Client;
            int x = Math.Max(c.Left, Math.Min(r.X, c.Right));
            int y = Math.Max(c.Top, Math.Min(r.Y, c.Bottom));
            int w = Math.Min(r.Width, c.Right - x);
            int h = Math.Min(r.Height, c.Bottom - y);
            return new Rectangle(x, y, Math.Max(0, w), Math.Max(0, h));
        }

        int HitHandle(Point p)
        {
            if (!hasSel) return -1;
            Rectangle[] handles = ScreenshotTool.Handles(sel, ui);
            int pad = Dpi.S(4, ui);
            for (int i = 0; i < handles.Length; i++)
            {
                Rectangle r = handles[i];
                r.Inflate(pad, pad);
                if (r.Contains(p)) return i;
            }
            return -1;
        }

        int HitTool(Point p)
        {
            if (!hasSel) return 0;
            ScreenshotTool.ToolLayout layout = ScreenshotTool.Tools(ClientSize, sel, ui);
            if (layout.Save.Contains(p)) return 1;
            if (layout.Copy.Contains(p)) return 2;
            if (layout.Cancel.Contains(p)) return 3;
            return 0;
        }

        static Cursor CursorFor(int h)
        {
            switch (h)
            {
                case 0: return Cursors.SizeNWSE;
                case 1: return Cursors.SizeNS;
                case 2: return Cursors.SizeNESW;
                case 3: return Cursors.SizeWE;
                case 4: return Cursors.SizeWE;
                case 5: return Cursors.SizeNESW;
                case 6: return Cursors.SizeNS;
                case 7: return Cursors.SizeNWSE;
                default: return Cursors.Cross;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                if (hasSel) { hasSel = false; sel = Rectangle.Empty; Invalidate(); }
                else Close();
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            int tool = HitTool(e.Location);
            if (tool == 1) { SaveShot(true); return; }
            if (tool == 2) { CopyShot(); return; }
            if (tool == 3) { Close(); return; }

            handle = HitHandle(e.Location);
            if (handle >= 0)
            {
                resizing = true;
                downPt = e.Location;
                downRect = sel;
                return;
            }
            if (hasSel && sel.Contains(e.Location))
            {
                moving = true;
                downPt = e.Location;
                downRect = sel;
                return;
            }

            dragging = true;
            hasSel = false;
            downPt = e.Location;
            sel = new Rectangle(e.Location.X, e.Location.Y, 0, 0);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (dragging)
            {
                Rectangle r = Normalize(downPt, e.Location);
                sel = Clamp(r);
            }
            else if (moving)
            {
                int dx = e.Location.X - downPt.X, dy = e.Location.Y - downPt.Y;
                Rectangle r = new Rectangle(downRect.X + dx, downRect.Y + dy, downRect.Width, downRect.Height);
                if (r.Left < 0) r.X = 0;
                if (r.Top < 0) r.Y = 0;
                if (r.Right > ClientSize.Width) r.X = ClientSize.Width - r.Width;
                if (r.Bottom > ClientSize.Height) r.Y = ClientSize.Height - r.Height;
                sel = r;
            }
            else if (resizing)
            {
                Rectangle r = downRect;
                int x1 = r.Left, y1 = r.Top, x2 = r.Right, y2 = r.Bottom;
                if (handle == 0 || handle == 3 || handle == 5) x1 = Math.Min(e.Location.X, x2 - 8);
                if (handle == 2 || handle == 4 || handle == 7) x2 = Math.Max(e.Location.X, x1 + 8);
                if (handle == 0 || handle == 1 || handle == 2) y1 = Math.Min(e.Location.Y, y2 - 8);
                if (handle == 5 || handle == 6 || handle == 7) y2 = Math.Max(e.Location.Y, y1 + 8);
                x1 = Math.Max(0, x1); y1 = Math.Max(0, y1);
                x2 = Math.Min(ClientSize.Width, x2); y2 = Math.Min(ClientSize.Height, y2);
                sel = new Rectangle(x1, y1, Math.Max(0, x2 - x1), Math.Max(0, y2 - y1));
            }
            else
            {
                int h = HitHandle(e.Location);
                int tool = HitTool(e.Location);
                hot = tool;
                if (tool > 0) Cursor = Cursors.Hand;
                else if (h >= 0) Cursor = CursorFor(h);
                else if (hasSel && sel.Contains(e.Location)) Cursor = Cursors.SizeAll;
                else Cursor = Cursors.Cross;
            }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;

            if (dragging)
            {
                dragging = false;
                if (sel.Width >= Dpi.S(8, ui) && sel.Height >= Dpi.S(8, ui)) hasSel = true;
                else { hasSel = false; sel = Rectangle.Empty; }
            }
            moving = false;
            resizing = false;
            handle = -1;
            Cursor = Cursors.Cross;
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left) return;
            if (hasSel && sel.Contains(e.Location)) SaveShot(true);
            else { sel = Client; hasSel = true; SaveShot(true); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                Close();
                return;
            }
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                SaveShot(true);
                return;
            }
            if (e.Control && e.KeyCode == Keys.C)
            {
                e.Handled = true;
                CopyShot();
                return;
            }
            if (e.Control && e.KeyCode == Keys.S)
            {
                e.Handled = true;
                SaveShot(false);
                return;
            }
            if (e.KeyCode == Keys.A && e.Control)
            {
                e.Handled = true;
                sel = Client;
                hasSel = true;
                Invalidate();
            }
        }

        void SaveShot(bool copyAlso)
        {
            Rectangle r = hasSel ? Rectangle.Intersect(sel, new Rectangle(0, 0, shot.Width, shot.Height))
                                 : new Rectangle(0, 0, shot.Width, shot.Height);
            if (r.Width < 2 || r.Height < 2) return;
            bool copied = false;
            string saved = null;
            try
            {
                using (Bitmap crop = shot.Clone(r, PixelFormat.Format32bppArgb))
                {
                    string dir = ScreenCapture.Dir();
                    Directory.CreateDirectory(dir);
                    saved = ScreenshotTool.UniquePath(dir);
                    crop.Save(saved, ImageFormat.Png);
                    if (copyAlso) copied = CopyImage(crop);
                }
            }
            catch (Exception ex)
            {
                ScreenCapture.Toast("截图保存失败：" + ex.Message);
                return;
            }
            if (saved != null && copied) ScreenCapture.Toast("截图已保存，已复制到剪贴板");
            else if (saved != null) ScreenCapture.Toast("截图已保存");
            else if (copied) ScreenCapture.Toast("截图已复制到剪贴板");
            Close();
        }

        void CopyShot()
        {
            Rectangle r = hasSel ? Rectangle.Intersect(sel, new Rectangle(0, 0, shot.Width, shot.Height))
                                 : new Rectangle(0, 0, shot.Width, shot.Height);
            if (r.Width < 2 || r.Height < 2) return;
            bool copied = false;
            try
            {
                using (Bitmap crop = shot.Clone(r, PixelFormat.Format32bppArgb))
                    copied = CopyImage(crop);
            }
            catch (Exception ex)
            {
                ScreenCapture.Toast("复制失败：" + ex.Message);
                return;
            }
            ScreenCapture.Toast(copied ? "截图已复制到剪贴板" : "复制失败：剪贴板被其他程序占用");
            if (copied) Close();
        }

        static bool CopyImage(Image img)
        {
            for (int i = 0; i < 6; i++)
            {
                try { Clipboard.SetImage(img); return true; }
                catch { Thread.Sleep(70); }
            }
            return false;
        }
    }
}
