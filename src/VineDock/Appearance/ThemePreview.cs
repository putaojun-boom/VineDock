using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using VineWidget;

namespace VineDock
{
    // Read-only snapshot of the user's desktop layout. It records paths and geometry only:
    // no screen capture, no window titles, no writing to config or disk.
    internal sealed class ThemePreviewLayout
    {
        internal string WallpaperPath = "";
        internal string WallpaperMode = "10";
        internal Rectangle ScreenBounds = new Rectangle(0, 0, 1920, 1080);
        internal bool TopBar = true, Island = true, Clock = true, Calendar = true, ShelfWork = true, ShelfDocs = true;
        internal int WorkCount, DocsCount;
        internal float DpiScale = 1f;

        internal static ThemePreviewLayout Capture()
        {
            var l = new ThemePreviewLayout();
            try { l.WallpaperPath = SetSys.GetWallpaper() ?? ""; } catch { }
            try { l.WallpaperMode = WallpaperTone.Mode(); } catch { }
            try { l.ScreenBounds = Screen.PrimaryScreen.Bounds; } catch { }
            try { l.DpiScale = Math.Max(1f, Screen.PrimaryScreen != null ? Screen.PrimaryScreen.Bounds.Width / Math.Max(1f, (float)Screen.PrimaryScreen.WorkingArea.Width) : 1f); } catch { l.DpiScale = 1f; }
            try
            {
                HashSet<string> ids = global::VineWidget.Config.VisibleIds();
                l.Clock = ids.Contains("clock");
                l.Calendar = ids.Contains("calendar");
                l.ShelfWork = ids.Contains("shelf-work");
                l.ShelfDocs = ids.Contains("shelf-docs");
            }
            catch { }
            // Read the island switch without the legacy migration write performed by IslandCfg.Enabled:
            // opening or sliding the theme editor must never modify dock.txt.
            try
            {
                string enabled = SetCfg.Get("island-enabled");
                if (string.IsNullOrEmpty(enabled))
                {
                    string legacy = SetCfg.Get("island");
                    bool off = false;
                    if (!string.IsNullOrEmpty(legacy))
                    {
                        string v = legacy.Trim().ToLowerInvariant();
                        off = v == "off" || v == "false" || v == "0" || v == "no" ||
                              v == "hidden" || v == "hide" || v == "关" || v == "关闭";
                    }
                    l.Island = !off;
                }
                else l.Island = SetCfg.GetBool("island-enabled", true);
            }
            catch { }
            try { l.WorkCount = ShelfPanel.WidgetItems(0).Count; } catch { }
            try { l.DocsCount = ShelfPanel.WidgetItems(1).Count; } catch { }
            return l;
        }
    }

    internal sealed class ThemePreviewSpec
    {
        internal string ThemeId = "paper";
        internal int Density = 100;
        internal int DockRound = 25;
        internal Color Accent = Color.FromArgb(0, 106, 214);
        internal int ScalePercent = 100;
        internal bool UseCurrentDesktop = true;
        internal ThemePreviewLayout Layout = new ThemePreviewLayout();
    }

    internal static class ThemePreviewRenderer
    {
        internal sealed class SceneLayout
        {
            internal RectangleF TopLeft, TopRight, Island, Dock, Clock, Calendar, ShelfWork, ShelfDocs;
        }

        internal static float S(float v, int scalePercent) { return v * Math.Max(0.5f, scalePercent / 100f); }

        internal static SceneLayout Measure(int w, int h, int scalePercent, ThemePreviewLayout l)
        {
            float k = Math.Max(0.5f, scalePercent / 100f);
            float pad = Math.Min(w, h) * 0.025f;
            float bar = Math.Max(16f, 24f * k);
            float islandW = l.Island ? Math.Min(w * 0.38f, 236f * k) : 0f;
            float islandH = l.Island ? Math.Max(16f, 28f * k) : 0f;
            float islandX = (w - islandW) / 2f;
            var s = new SceneLayout();
            s.Island = l.Island ? new RectangleF(islandX, 4f * k, islandW, islandH) : RectangleF.Empty;
            float gap = islandW > 0 ? islandW / 2f + 14f * k : 0f;
            s.TopLeft = new RectangleF(pad, 0, Math.Max(10f, w / 2f - gap - pad), bar);
            s.TopRight = new RectangleF(w / 2f + gap, 0, Math.Max(10f, w / 2f - gap - pad), bar);
            float dockIcon = Math.Min(h * 0.145f, 54f * k);
            float dockGap = dockIcon * 0.24f;
            float dockW = Math.Min(w - 2 * pad, 6 * dockIcon + 7 * dockGap);
            float dockH = dockIcon + 2 * dockGap;
            s.Dock = new RectangleF((w - dockW) / 2f, h - dockH - pad * 0.5f, dockW, dockH);

            float cardW = Math.Min(w * 0.24f, 154f * k), cardH = Math.Min(h * 0.19f, 74f * k);
            float colX = pad;
            float y = bar + pad * 1.4f;
            if (l.Clock) { s.Clock = new RectangleF(colX, y, cardW, cardH); y = s.Clock.Bottom + pad * 0.7f; }
            if (l.Calendar) { s.Calendar = new RectangleF(colX, y, cardW, cardH); y = s.Calendar.Bottom + pad * 0.7f; }
            float shelfW = Math.Min(w * 0.28f, 178f * k), shelfH = Math.Min(h * 0.2f, 70f * k);
            float bottomLimit = s.Dock.Top - pad;
            if (l.ShelfWork)
            {
                float sh = Math.Min(shelfH, Math.Max(36f, (bottomLimit - y - pad * 0.5f) / (l.ShelfDocs ? 2f : 1f)));
                s.ShelfWork = new RectangleF(colX, y, shelfW, Math.Max(30f, sh));
                y = s.ShelfWork.Bottom + pad * 0.5f;
            }
            if (l.ShelfDocs)
            {
                float sh = Math.Max(30f, Math.Min(shelfH, bottomLimit - y));
                s.ShelfDocs = new RectangleF(colX, y, shelfW, sh);
            }
            return s;
        }

        internal static float LocalLuminance(Image wallpaper, RectangleF normalized)
        {
            if (wallpaper == null) return 0.5f;
            int w = wallpaper.Width, h = wallpaper.Height;
            int x0 = Math.Max(0, Math.Min(w - 1, (int)(normalized.X * w)));
            int y0 = Math.Max(0, Math.Min(h - 1, (int)(normalized.Y * h)));
            int x1 = Math.Max(x0 + 1, Math.Min(w, (int)(normalized.Right * w)));
            int y1 = Math.Max(y0 + 1, Math.Min(h, (int)(normalized.Bottom * h)));
            double sum = 0; int n = 0, stepX = Math.Max(1, (x1 - x0) / 12), stepY = Math.Max(1, (y1 - y0) / 8);
            using (var b = new Bitmap(1, 1))
            {
                for (int y = y0; y < y1; y += stepY)
                    for (int x = x0; x < x1; x += stepX)
                    {
                        Color c;
                        Bitmap bmp = wallpaper as Bitmap;
                        if (bmp != null) c = bmp.GetPixel(x, y);
                        else using (var g = Graphics.FromImage(b)) { g.DrawImage(wallpaper, new Rectangle(0, 0, 1, 1), new Rectangle(x, y, 1, 1), GraphicsUnit.Pixel); c = b.GetPixel(0, 0); }
                        sum += (c.R * 299 + c.G * 587 + c.B * 114) / 1000.0;
                        n++;
                    }
            }
            return n == 0 ? 0.5f : (float)(sum / n / 255.0);
        }

        internal static Color LocalInk(Image wallpaper, RectangleF normalized, Color light, Color dark)
        {
            return LocalLuminance(wallpaper, normalized) >= 0.56f ? dark : light;
        }

        internal static Bitmap LoadWallpaper(ThemePreviewLayout layout, int w, int h)
        {
            Bitmap source = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(layout.WallpaperPath) && File.Exists(layout.WallpaperPath))
                    using (var stream = new FileStream(layout.WallpaperPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var decoded = Image.FromStream(stream, false, false))
                        source = new Bitmap(decoded);
            }
            catch { source = null; }
            var result = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(result))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (source == null)
                {
                    using (var lg = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(38, 54, 78), Color.FromArgb(18, 26, 38), 35f)) g.FillRectangle(lg, 0, 0, w, h);
                    return result;
                }
                string mode = layout.WallpaperMode ?? "10";
                if (mode == "2") g.DrawImage(source, 0, 0, w, h);
                else if (mode == "0" || mode == "tile")
                {
                    if (mode == "tile") { using (var tb = new TextureBrush(source)) g.FillRectangle(tb, 0, 0, w, h); }
                    else g.DrawImage(source, (w - source.Width) / 2f, (h - source.Height) / 2f);
                }
                else
                {
                    float sx = w / (float)source.Width, sy = h / (float)source.Height;
                    float scale = mode == "6" ? Math.Min(sx, sy) : Math.Max(sx, sy);
                    float dw = source.Width * scale, dh = source.Height * scale;
                    g.DrawImage(source, (w - dw) / 2f, (h - dh) / 2f, dw, dh);
                }
            }
            if (source != null) source.Dispose();
            return result;
        }

        internal static Color TileBackground(ThemePalette theme, int index)
        {
            // Fixed icons share one tonal ladder on every theme so Glass and Paper no longer look
            // like two different icon packs. Third-party icons are intentionally not recoloured.
            Color tint = theme.Accent;
            int alpha = theme.Id == "invisible" ? 0 : theme.Light ? 214 : 224;
            if (alpha == 0) return Color.Transparent;
            double[] levels = { 0.86, 0.76, 0.66, 0.56, 0.46, 0.36 };
            double t = levels[Math.Abs(index) % levels.Length];
            int r = (int)(theme.Surface.R * (1 - t) + tint.R * t);
            int g = (int)(theme.Surface.G * (1 - t) + tint.G * t);
            int b = (int)(theme.Surface.B * (1 - t) + tint.B * t);
            return Color.FromArgb(alpha, Math.Max(0, Math.Min(255, r)), Math.Max(0, Math.Min(255, g)), Math.Max(0, Math.Min(255, b)));
        }

        static void DrawText(Graphics g, string text, RectangleF rect, Color ink, bool bold = false, bool center = false)
        {
            using (var fmt = new StringFormat { Alignment = center ? StringAlignment.Center : StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            using (var brush = new SolidBrush(ink))
            using (var font = new Font("Microsoft YaHei UI", Math.Max(7f, rect.Height * 0.48f), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
                g.DrawString(text, font, brush, rect, fmt);
        }

        static void DrawUnifiedIcon(Graphics g, GlyphKind kind, RectangleF tile, Color bg, Color glyphInk, float radius)
        {
            if (bg.A > 0)
                using (var fill = new SolidBrush(bg)) Ink.FillRound(g, fill, tile, radius);
            float inset = tile.Width * 0.23f;
            Glyph.Draw(g, kind, RectangleF.Inflate(tile, -inset, -inset), glyphInk, Math.Max(1.25f, tile.Width * 0.052f));
        }

        internal static Bitmap Render(ThemePalette theme, ThemePreviewSpec spec, Image wallpaper, int w, int h)
        {
            var l = spec.Layout ?? new ThemePreviewLayout();
            var scene = Measure(w, h, spec.ScalePercent, l);
            bool invisible = theme.Id == "invisible";
            var frame = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(frame))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                if (wallpaper != null) g.DrawImage(wallpaper, 0, 0, w, h);
                Color light = Color.FromArgb(246, 249, 255), dark = Color.FromArgb(24, 31, 43);
                Color accent = spec.Accent.IsEmpty ? theme.Accent : spec.Accent;
                float k = Math.Max(0.5f, spec.ScalePercent / 100f);
                float radius = Math.Max(2f, scene.Dock.Height * spec.DockRound / 100f);

                // Top bar: always transparent. Its left and right groups stop before the expanded island.
                if (l.TopBar)
                {
                    Color leftInk = LocalInk(wallpaper, new RectangleF(0, 0, 0.5f, 0.1f), light, dark);
                    Color rightInk = LocalInk(wallpaper, new RectangleF(0.5f, 0, 0.5f, 0.1f), light, dark);
                    DrawText(g, "VineDock", scene.TopLeft, leftInk);
                    DrawText(g, "12:34  ·  100%", scene.TopRight, rightInk, false, false);
                }

                // Island (shown expanded so the top bar makes room in the middle).
                if (l.Island && scene.Island.Width > 0)
                {
                    if (!invisible)
                        using (var fill = new SolidBrush(Color.FromArgb(Math.Min(250, (int)(spec.Density * 1.35)), theme.Card)))
                            Ink.FillRound(g, fill, scene.Island, scene.Island.Height / 2f);
                    Color ink = invisible ? LocalInk(wallpaper, new RectangleF(0.3f, 0, 0.4f, 0.12f), light, dark) : theme.Text;
                    float icon = scene.Island.Height * 0.55f;
                    DrawUnifiedIcon(g, GlyphKind.Clock, new RectangleF(scene.Island.X + icon * 0.45f, scene.Island.Y + (scene.Island.Height - icon) / 2f, icon, icon), invisible ? Color.Transparent : TileBackground(theme, 2), invisible ? ink : theme.Text, icon * 0.24f);
                    DrawText(g, "正在播放 · 歌词同步", new RectangleF(scene.Island.X + icon * 1.7f, scene.Island.Y + scene.Island.Height * 0.12f, scene.Island.Width - icon * 2.2f, scene.Island.Height * 0.76f), ink);
                }

                // Clock and calendar cards reuse the theme's real card, border and text colors.
                Color cardText = invisible ? LocalInk(wallpaper, new RectangleF(0, 0.1f, 0.3f, 0.5f), light, dark) : theme.Text;
                Color cardMuted = invisible ? cardText : theme.Muted;
                float cardRadius = Math.Max(4f, 14f * k);
                Action<RectangleF, string> card = (rect, title) =>
                {
                    if (rect.IsEmpty) return;
                    if (!invisible)
                    {
                        using (var fill = new SolidBrush(Color.FromArgb(Math.Min(246, (int)(spec.Density * 1.5)), theme.Card))) Ink.FillRound(g, fill, rect, cardRadius);
                        using (var pen = new Pen(theme.Border, Math.Max(1f, k)))
                        using (var outline=Ink.Round(rect,cardRadius))g.DrawPath(pen,outline);
                    }
                    DrawText(g, title, new RectangleF(rect.X + 10 * k, rect.Y + 7 * k, rect.Width - 20 * k, rect.Height * 0.32f), cardMuted);
                };
                if (!scene.Clock.IsEmpty)
                {
                    card(scene.Clock, "时钟");
                    DrawText(g, DateTime.Now.ToString("HH:mm"), new RectangleF(scene.Clock.X + 10 * k, scene.Clock.Y + scene.Clock.Height * 0.34f, scene.Clock.Width - 20 * k, scene.Clock.Height * 0.5f), cardText, true);
                }
                if (!scene.Calendar.IsEmpty)
                {
                    card(scene.Calendar, DateTime.Now.ToString("MM 月 · 日历"));
                    float gx = scene.Calendar.X + 12 * k, gy = scene.Calendar.Y + scene.Calendar.Height * 0.4f;
                    float cell = Math.Min((scene.Calendar.Width - 24 * k) / 7f, scene.Calendar.Height * 0.28f);
                    using (var dot = new SolidBrush(cardMuted))
                        for (int r = 0; r < 3; r++) for (int c = 0; c < 7; c++)
                                g.FillEllipse(dot, gx + c * cell + cell * 0.3f, gy + r * cell * 0.9f, cell * 0.3f, cell * 0.3f);
                }

                // Two shelves with identical geometry, icon size, label baseline and empty state.
                Action<RectangleF, string, int> shelf = (rect, title, count) =>
                {
                    if (rect.IsEmpty) return;
                    if (!invisible)
                    {
                        using (var fill = new SolidBrush(Color.FromArgb(Math.Min(244, (int)(spec.Density * 1.45)), theme.CardAlt))) Ink.FillRound(g, fill, rect, cardRadius);
                        using (var pen = new Pen(theme.Border, Math.Max(1f, k)))
                        using (var outline=Ink.Round(rect,cardRadius))g.DrawPath(pen,outline);
                    }
                    float ic = Math.Min(rect.Height * 0.46f, 24f * k);
                    var iconBox = new RectangleF(rect.X + 9 * k, rect.Y + (rect.Height - ic) / 2f, ic, ic);
                    DrawUnifiedIcon(g, GlyphKind.Folder, iconBox, invisible ? Color.Transparent : TileBackground(theme, count), invisible ? cardText : theme.Text, ic * 0.24f);
                    float tx = iconBox.Right + 8 * k;
                    DrawText(g, title, new RectangleF(tx, rect.Y + rect.Height * 0.15f, rect.Width - (tx - rect.X) - 8 * k, rect.Height * 0.38f), cardText, true);
                    DrawText(g, count > 0 ? count + " 个文件" : "空 · 拖入文件", new RectangleF(tx, rect.Y + rect.Height * 0.52f, rect.Width - (tx - rect.X) - 8 * k, rect.Height * 0.3f), cardMuted);
                };
                if (!scene.ShelfWork.IsEmpty) shelf(scene.ShelfWork, "工作收纳框", l.WorkCount);
                if (!scene.ShelfDocs.IsEmpty) shelf(scene.ShelfDocs, "常用文档", l.DocsCount);

                // Dock: invisible has no plate and no tile backgrounds; other themes share one plate/radius/density.
                if (!invisible)
                    using (var fill = new SolidBrush(Color.FromArgb(Math.Min(248, (int)(spec.Density * 1.4)), theme.Window)))
                        Ink.FillRound(g, fill, scene.Dock, radius);
                float gap = scene.Dock.Width * 0.028f;
                float size = Math.Min(scene.Dock.Height * 0.72f, (scene.Dock.Width - 8 * gap) / 6.4f);
                float gapUse = (scene.Dock.Width - 6 * size) / 7f;
                var symbols = new[] { GlyphKind.Widgets, GlyphKind.Calendar, GlyphKind.Folder, GlyphKind.Camera, GlyphKind.Clock, GlyphKind.Gear };
                for (int i = 0; i < 6; i++)
                {
                    var tile = new RectangleF(scene.Dock.X + gapUse + (size + gapUse) * i, scene.Dock.Y + (scene.Dock.Height - size) / 2f, size, size);
                    Color ink = invisible ? LocalInk(wallpaper, new RectangleF(tile.X / w, tile.Y / h, tile.Width / w, tile.Height / h), light, dark) : (theme.Light ? Color.FromArgb(44, 54, 68) : Color.FromArgb(240, 246, 252));
                    DrawUnifiedIcon(g, symbols[i], tile, TileBackground(theme, i), ink, size * 0.24f);
                }
            }
            return frame;
        }
    }
}