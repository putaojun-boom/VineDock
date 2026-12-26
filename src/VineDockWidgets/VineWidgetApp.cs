// In-process VineWidget feature: the seven desktop cards and the four-page control centre
// are compiled into VineDock.exe. This adapter owns the dock tile and opens the panel;
// there is deliberately no VineWidget.exe and no second process.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace VineDock
{
    static class VineWidgetApp
    {
        public const string ConfigTarget = "[widgets]";
        public const string ItemTarget = "@widgets";
        static Bitmap cachedIcon;

        public static Item DockItem(Entry entry)
        {
            return new Item
            {
                Kind = Kind.App,
                Target = ItemTarget,
                Entry = entry,
                Section = entry != null ? entry.Section : -1,
                Label = entry != null && !string.IsNullOrEmpty(entry.Label) ? entry.Label : "VineDock小组件",
                Icon = Icon(),
                Fixed = entry != null && entry.Section < 0
            };
        }

        public static bool IsTarget(string target)
        {
            return string.Equals(target, ConfigTarget, StringComparison.OrdinalIgnoreCase)
                || string.Equals(target, ItemTarget, StringComparison.OrdinalIgnoreCase);
        }

        public static void Ensure()
        {
            if (VineWidget.Program.Board == null) VineWidget.Program.Board = new VineWidget.WidgetBoard();
        }

        public static void Open()
        {
            OpenPage(0);
        }

        public static void OpenPage(int page)
        {
            try
            {
                // 1.3.96: there is no separate VineWidget control centre window any more.
                // The dock tile goes straight to VineDock 设置 → 小组件, where the four
                // pages are embedded. The old ControlCenter class is left only for API
                // compatibility and is never shown.
                VineWidget.WidgetSettingsPanel.OpenTab = Math.Max(0, Math.Min(3, page));
                SettingsForm.ShowSettings("widgets");
            }
            catch (Exception ex) { Program.Log("VineWidget settings: " + ex.Message); }
        }


        public static int Shot(string path)
        {
            try
            {
                // Prime CPU/disk/network counters so the screenshot shows live values
                // instead of the zeroed first frame.
                VineWidget.Metrics.Sample();
                System.Threading.Thread.Sleep(320);
                VineWidget.Metrics.Sample();
                using (var board = new VineWidget.WidgetBoard())
                {
                    board.Show();
                    board.Reposition();
                    Application.DoEvents();
                    board.Render();
                    board.SaveSnapshot(path);
                }
                return 0;
            }
            catch (Exception ex)
            {
                Program.Log("VineWidget shot: " + ex.Message);
                return 1;
            }
        }

        // Renders the flip clock with the exact production painter so it can be checked
        // without a desktop screenshot: --clock-shot flip <png>
        public static int ClockShot(string style, string path, int width = 360, int height = 310)
        {
            try
            {
                using (var board = new VineWidget.WidgetBoard())
                using (var bitmap = new Bitmap(width + 32, height + 28, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.FromArgb(255, 12, 16, 22));
                    g.TranslateTransform(16f, 14f);
                    board.DrawCardTo(g, "clock", width, height, false, null, null);
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    bitmap.Save(path, ImageFormat.Png);
                }
                return 0;
            }
            catch (Exception ex)
            {
                Program.Log("Clock shot: " + ex.Message);
                return 1;
            }
        }

        public static Bitmap Icon()
        {
            if (cachedIcon != null) return cachedIcon;
            try
            {
                using (Stream s = typeof(VineWidgetApp).Assembly.GetManifestResourceStream("VineWidgetIcon.png"))
                using (var src = s == null ? null : new Bitmap(s))
                {
                    if (src != null)
                    {
                        cachedIcon = Scale(src, 96);
                        return cachedIcon;
                    }
                }
            }
            catch { }

            var bmp = new Bitmap(96, 96);
            using (Graphics g = Graphics.FromImage(bmp))
            using (var bg = new LinearGradientBrush(new Rectangle(0, 0, 96, 96),
                Color.FromArgb(255, 33, 42, 55), Color.FromArgb(255, 17, 23, 31), 90f))
            using (var edge = new Pen(Color.FromArgb(50, 255, 255, 255), 1f))
            using (var accent = new Pen(Color.FromArgb(255, 125, 226, 196), 5f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath p = Round(new RectangleF(8, 8, 80, 80), 20f))
                {
                    g.FillPath(bg, p);
                    g.DrawPath(edge, p);
                }
                g.DrawLine(accent, 38, 28, 38, 68);
                g.DrawLine(accent, 38, 48, 58, 28);
                g.DrawLine(accent, 38, 48, 58, 68);
            }
            cachedIcon = bmp;
            return cachedIcon;
        }

        static Bitmap Scale(Bitmap src, int size)
        {
            var bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                g.DrawImage(src, new Rectangle(0, 0, size, size));
            }
            return bmp;
        }

        static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2f;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
