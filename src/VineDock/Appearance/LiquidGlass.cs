// Liquid Glass material for the "液态玻璃" theme.
//
// The heavy lifting (desktop blur) stays on the GPU through DWM acrylic / the captured
// acrylic backdrop. This layer adds the part that made ordinary acrylic look flat:
//   - a magnified lens ring at the edge, so the background bends instead of just blurring
//   - cool/warm dispersion on the rim
//   - two or three slow caustic pools and a pointer-tracked specular highlight
//   - a tint sampled from the pixels actually behind the sheet, not a fixed white
// Everything is GDI+ composited into the same surface the app already paints, so a
// moving highlight costs one invalidate, not a new window or a D3D device.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace VineDock
{
    static class LiquidGlass
    {
        public static bool Active
        {
            get
            {
                try
                {
                    string saved = SetUi.ThemeSetting();
                    if (!string.IsNullOrEmpty(saved)) return saved == "glass" || saved == "midnight";
                }
                catch { }
                return string.Equals(SetUi.ThemeId, "glass", StringComparison.OrdinalIgnoreCase);
            }
        }

        public static float Phase
        {
            get { return (Environment.TickCount % 600000) / 1000f; }
        }

        // 0 while a panel starts opening, 1 when it is settled. It lets the rim and
        // refraction grow with the panel instead of appearing on a finished bitmap.
        public static float Reveal = 1f;

        public static void ClearCaches()
        {
            try { LensCache.Clear(); } catch { }
            try { lock(glowStates) glowStates.Clear(); } catch { }
        }

        // The blur and the sharp crop have the same owner and lifetime. Discard
        // only that owner's lens surfaces when a panel closes or moves.
        internal static void ReleaseBackdrop(ref Bitmap blur, ref Bitmap sharp)
        {
            if (blur != null)
            {
                LensCache.Release(blur);
                blur.Dispose();
                blur = null;
            }
            if (sharp != null) { sharp.Dispose(); sharp = null; }
        }

        internal static void ReplaceBackdrop(ref Bitmap blur, ref Bitmap sharp,
            Bitmap blurred, Bitmap shot, Rectangle source, Size size)
        {
            Bitmap next = null, detail = null;
            try
            {
                var dest = new Rectangle(Point.Empty, size);
                next = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(next)) g.DrawImage(blurred, dest, source, GraphicsUnit.Pixel);
                detail = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(detail)) g.DrawImage(shot, dest, source, GraphicsUnit.Pixel);
                ReleaseBackdrop(ref blur, ref sharp);
                blur = next;
                sharp = detail;
                next = detail = null;
            }
            finally
            {
                if (next != null) next.Dispose();
                if (detail != null) detail.Dispose();
            }
        }

        public static PointF PointerIn(Rectangle screenRect)
        {
            try
            {
                Point p = Control.MousePosition;
                return new PointF(p.X - screenRect.Left, p.Y - screenRect.Top);
            }
            catch { return PointF.Empty; }
        }

        public static void Draw(Graphics g, RectangleF rect, float radius, Bitmap backdrop,
            Point origin, bool light, bool hot, PointF pointer, float strength = 1f, Bitmap sharp = null,
            Color? bodyTint = null, float body = 1f, bool transparentDock = false)
        {
            if (rect.Width < 3f || rect.Height < 3f) return;
            body *= Appearance.Density;
            float k = Math.Max(0.15f, Math.Min(1.4f, strength));
            if (GlassPerf.Degraded)
            {
                DrawStatic(g, rect, radius, backdrop, origin, light, pointer, k, bodyTint);
                return;
            }

            float reveal = Math.Max(0f, Math.Min(1f, Reveal));
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            GlowState glowState; lock(glowStates) glowState = GlowFor(rect, pointer);
            float glow = glowState.Glow * (hot ? 1.16f : 1f);

            using (GraphicsPath path = Round(rect, radius))
            {
                // The lens layer is built once per panel size: it contains the whole
                // rounded body with a graded edge magnification. Drawing it is a plain
                // bitmap blit, so moving the pointer never re-samples the wallpaper.
                Bitmap lens = null;
                if (backdrop != null && rect.Width * rect.Height >= 40000f)
                    lens = LensCache.Get(backdrop, sharp, rect, radius, origin);

                if (lens != null)
                {
                    GraphicsState ls = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    g.DrawImageUnscaled(lens, (int)Math.Round(rect.X), (int)Math.Round(rect.Y));
                    g.Restore(ls);
                }
                else if (backdrop != null)
                {
                    FillBackdrop(g, path, backdrop, origin, rect, 1f);
                    // Small cards keep the cheap one-band lens. The band is deliberately
                    // gentler than before; a card should bend the wallpaper, not become a
                    // fisheye lens.
                    float inset = Math.Min(10f, Math.Max(3f, radius * 0.35f));
                    RectangleF inner = RectangleF.Inflate(rect, -inset, -inset);
                    using (GraphicsPath innerPath = Round(inner, Math.Max(1f, radius - inset)))
                    {
                        GraphicsState ring = g.Save();
                        g.SetClip(path);
                        using (Region innerRegion = new Region(innerPath))
                            g.ExcludeClip(innerRegion);
                        FillBackdrop(g, path, sharp ?? backdrop, origin, rect, 1.035f);
                        g.Restore(ring);
                    }
                }
                else
                {
                    GraphicsState wash = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    if (!transparentDock) Ambient(g, rect, light);
                    g.Restore(wash);
                }

                int bgLum;
                Color sample = backdrop != null ? Sample(backdrop, origin, rect, light, out bgLum) : StudioTint(light, out bgLum);
                if (body > 1.001f && light)
                {
                    sample = Whiten(sample, Math.Min(0.96f, (body - 1f) * 0.85f));
                    // Apple's sheet is a cool white, never a neutral grey: the sampled hue is
                    // pushed a few points toward blue so the card reads as lit glass.
                    sample = Color.FromArgb(sample.A,
                        Math.Max(0, sample.R - 5), sample.G, Math.Min(255, sample.B + 8));
                }

                // A light neutral veil protects text; the sampled hue is laid over it so
                // the sheet takes on the room's colour instead of becoming a grey filter.
                int veil = 0;
                if (backdrop != null)
                {
                    int baseVeil = light
                        ? (bgLum < 90 ? 82 : (bgLum < 145 ? 48 : 22))
                        : (bgLum > 170 ? 86 : (bgLum > 95 ? 64 : 42));
                    veil = (int)Math.Round(baseVeil * body * k * (0.55f + 0.45f * reveal));
                    if (veil > 196) veil = 196;
                }
                if (veil > 0)
                    using (SolidBrush milk = new SolidBrush(light
                        ? Color.FromArgb(veil, 255, 255, 255)
                        : Color.FromArgb(veil, 12, 18, 28)))
                        g.FillPath(milk, path);

                int ta = (int)Math.Round((light ? 72 : 82) * body * k * (0.55f + 0.45f * reveal));
                ta = Math.Max(0, Math.Min(255, ta));
                if (ta > 0)
                {
                    Color tintA = Color.FromArgb(ta, sample);
                    Color tintB = Color.FromArgb((int)(ta * 0.82f), Shift(sample, -10));
                    using (LinearGradientBrush tint = new LinearGradientBrush(
                        RectangleF.Inflate(rect, -1, -1), tintA, tintB, 32f))
                    {
                        tint.WrapMode = WrapMode.TileFlipXY;
                        g.FillPath(tint, path);
                    }
                }

                // Callers that used to pass a near-opaque tint (status pop-ups, menus)
                // keep a readable scrim, but it is now translucent enough for the lens
                // and the moving rim to remain visible.
                if (bodyTint.HasValue)
                {
                    Color bt = bodyTint.Value;
                    int alpha = bt.A;
                    int cap = light ? 132 : 158;
                    if (alpha > cap) alpha = cap;
                    alpha = (int)(alpha * (0.72f + 0.28f * reveal));
                    if (alpha > 0)
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, bt.R, bt.G, bt.B)))
                            g.FillPath(b, path);
                }

                // Broad top sheen + a whisper of bottom shade: the two cues that make a
                // translucent sheet read as a solid piece of glass rather than a tinted hole.
                using (LinearGradientBrush sheen = new LinearGradientBrush(rect,
                    Color.FromArgb((int)((light ? 48 : 30) * k * reveal), 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255), 90f))
                    g.FillPath(sheen, path);
                using (LinearGradientBrush foot = new LinearGradientBrush(rect,
                    Color.FromArgb(0, 20, 30, 45),
                    Color.FromArgb((int)((light ? 16 : 28) * k * reveal), 20, 30, 45), 90f))
                    g.FillPath(foot, path);

                InnerShadow(g, path, rect, light, k * (0.65f + 0.35f * reveal));
                Caustics(g, path, rect, light, k * reveal);
                if (!GlassPerf.Degraded) {
                    Flow(g, path, rect, light, k * reveal);
                    if(glowState.Has && rect.Width>4 && rect.Height>4) {
                        float w=Math.Min(140f,rect.Width*.52f);
                        var shineBounds=new RectangleF(glowState.Smooth.X-w,rect.Top,2*w,rect.Height);
                        using(var b=new LinearGradientBrush(shineBounds,Color.Transparent,Color.Transparent,0f))
                        using(var edge=new Pen(b,1.6f)){
                            b.WrapMode=WrapMode.TileFlipX;
                            b.InterpolationColors=new ColorBlend(3){Positions=new[]{0f,.5f,1f},Colors=new[]{Color.Transparent,Color.FromArgb((int)Math.Min(145,145*glow*reveal),235,249,255),Color.Transparent}};
                            edge.Brush=b;
                            g.DrawPath(edge,path);
                        }
                    }
                }
                Highlight(g, path, rect, light, hot, glowState.Smooth, k * reveal, glow);
                // A desktop card has no pointer to catch the light, so its contour keeps a
                // standing specular: the bright 1px edge is what sells it as real glass.
                Rim(g, path, rect, light, k, radius, glowState.Smooth,
                    body > 1.001f ? 0.95f : glow, reveal);
            }
            g.Restore(state);
        }

        // No lens, no pointer highlight, no animated caustics: the original frosted
        // acrylic look, retained for performance fallback and for callers that opt out.
        static void DrawStatic(Graphics g, RectangleF rect, float radius, Bitmap backdrop,
            Point origin, bool light, PointF pointer, float k, Color? bodyTint)
        {
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Round(rect, radius))
            {
                if (backdrop != null) FillBackdrop(g, path, backdrop, origin, rect, 1f);
                else
                {
                    GraphicsState wash = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    Ambient(g, rect, light);
                    g.Restore(wash);
                }
                int bgLum;
                Color sample = backdrop != null ? Sample(backdrop, origin, rect, light, out bgLum) : StudioTint(light, out bgLum);
                int veil = backdrop != null ? (light ? 112 : 58) : 0;
                if (veil > 0)
                    using (SolidBrush milk = new SolidBrush(light ? Color.FromArgb(veil, 255, 255, 255)
                        : Color.FromArgb(veil, 12, 18, 28)))
                        g.FillPath(milk, path);
                using (SolidBrush tint = new SolidBrush(Color.FromArgb(light ? 34 : 58, sample)))
                    g.FillPath(tint, path);
                if (bodyTint.HasValue)
                {
                    Color bt = bodyTint.Value;
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(Math.Min(bt.A, light ? 145 : 170), bt.R, bt.G, bt.B)))
                        g.FillPath(b, path);
                }
                using (LinearGradientBrush sheen = new LinearGradientBrush(rect,
                    Color.FromArgb((int)((light ? 42 : 26) * k), 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255), 90f))
                    g.FillPath(sheen, path);
                using (Pen rim = new Pen(Color.FromArgb(light ? 70 : 52, 255, 255, 255), 1f))
                    g.DrawPath(rim, path);
            }
            g.Restore(state);
        }

        // A card for the desktop widgets.
        //
        // This used to be the only surface that skipped the real material. A card is a
        // per-pixel layered window, so the desktop showed through it unblurred: the
        // wallpaper's own details -- light trails, high-contrast edges -- ran straight
        // across the sheet, text lost contrast, and the whole card read as tinted glass
        // with stripes behind it rather than as one piece of glass.
        //
        // Now the card window captures the wallpaper behind itself, blurs it once and hands
        // it over, and the card is drawn through the same path as the Control Center: lens
        // ring, caustics, rim, inner shadow. Only the body is heavier, because a desktop
        // card sits on a photograph instead of a dimmed panel. Without a capture (first
        // frame, capture refused, a card being dragged) it falls back to the tint-only sheet.
        public static void DrawCard(Graphics g, RectangleF rect, float radius, bool light, float opacity,
            Bitmap backdrop, Bitmap sharp)
        {
            if (rect.Width < 3f || rect.Height < 3f) return;
            float k = Math.Max(0.05f, Math.Min(1f, opacity * Appearance.Density));

            if (backdrop != null && backdrop.Width >= 4 && backdrop.Height >= 4)
            {
                Draw(g, rect, radius, backdrop, Point.Empty, light, false, PointF.Empty,
                    k, sharp, null, 2.6f);
                return;
            }

            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Round(rect, radius))
            {
                // Two washes stack, so the numbers below are not the visible opacity: light used
                // to reach ~76% white and read as frosted paper rather than glass. 78 + 50 lands
                // near 45%, which lets the wallpaper's own colours move through the sheet while
                // the caustics and rim keep it reading as one solid piece of glass.
                Color a = light ? Color.FromArgb((int)(78 * k), 232, 244, 255)
                                : Color.FromArgb((int)(60 * k), 44, 58, 78);
                Color b = light ? Color.FromArgb((int)(50 * k), 246, 235, 255)
                                : Color.FromArgb((int)(42 * k), 25, 24, 42);
                using (LinearGradientBrush wash = new LinearGradientBrush(rect, a, b, 28f))
                    g.FillPath(wash, path);
                Caustics(g, path, rect, light, k);
                Highlight(g, path, rect, light, false, PointF.Empty, k * 0.8f);
                Rim(g, path, rect, light, k, radius);
            }
            g.Restore(state);
        }

        static void FillBackdrop(Graphics g, GraphicsPath path, Bitmap backdrop, Point origin,
            RectangleF rect, float scale)
        {
            if (backdrop == null) return;
            using (TextureBrush tex = new TextureBrush(backdrop, WrapMode.Clamp))
            {
                float cx = rect.X + rect.Width / 2f;
                float cy = rect.Y + rect.Height / 2f;
                using (Matrix m = new Matrix())
                {
                    m.Translate(origin.X + cx, origin.Y + cy);
                    m.Scale(scale, scale);
                    m.Translate(-(origin.X + cx), -(origin.Y + cy));
                    tex.Transform = m;
                }
                g.FillPath(tex, path);
            }
        }

        static Color Sample(Bitmap backdrop, Point origin, RectangleF rect, bool light, out int lum)
        {
            lum = light ? 210 : 30;
            try
            {
                int x0 = (int)Math.Max(0, origin.X + rect.X);
                int y0 = (int)Math.Max(0, origin.Y + rect.Y);
                int x1 = (int)Math.Min(backdrop.Width, origin.X + rect.Right);
                int y1 = (int)Math.Min(backdrop.Height, origin.Y + rect.Bottom);
                if (x1 <= x0 || y1 <= y0) return StudioTint(light, out lum);

                long r = 0, gg = 0, b = 0;
                int n = 0;
                int stepX = Math.Max(1, (x1 - x0) / 9);
                int stepY = Math.Max(1, (y1 - y0) / 7);
                for (int y = y0; y < y1; y += stepY)
                {
                    for (int x = x0; x < x1; x += stepX)
                    {
                        Color c = backdrop.GetPixel(x, y);
                        r += c.R; gg += c.G; b += c.B; n++;
                    }
                }
                if (n == 0) return StudioTint(light, out lum);
                int ar = (int)(r / n), ag = (int)(gg / n), ab = (int)(b / n);
                lum = (ar * 54 + ag * 183 + ab * 19) >> 8;
                // Keep the hue but only nudge it toward the theme's clean glass tone. A
                // two-thirds pull to white used to erase every warm/cool reflection,
                // which made the sheet look like grey acrylic rather than liquid glass.
                if (light)
                {
                    ar = (ar * 3 + 238) / 4; ag = (ag * 3 + 246) / 4; ab = (ab * 3 + 255) / 4;
                }
                else
                {
                    ar = (ar * 3 + 34) / 4; ag = (ag * 3 + 40) / 4; ab = (ab * 3 + 48) / 4;
                }
                // Gentle saturation (not a neon filter): the sheet should pick up the
                // wallpaper's hue instead of turning it into grey milk.
                int sl = (ar * 77 + ag * 150 + ab * 29) >> 8;
                ar = Math.Max(0, Math.Min(255, sl + (ar - sl) * 13 / 10));
                ag = Math.Max(0, Math.Min(255, sl + (ag - sl) * 13 / 10));
                ab = Math.Max(0, Math.Min(255, sl + (ab - sl) * 13 / 10));
                return Color.FromArgb(ar, ag, ab);
            }
            catch { return StudioTint(light, out lum); }
        }

        static Color Shift(Color c, int delta)
        {
            return Color.FromArgb(c.A,
                Math.Max(0, Math.Min(255, c.R + delta)),
                Math.Max(0, Math.Min(255, c.G + delta)),
                Math.Max(0, Math.Min(255, c.B + delta)));
        }

        static Color StudioTint(bool light, out int lum)
        {
            lum = light ? 220 : 32;
            return light ? Color.FromArgb(236, 244, 255) : Color.FromArgb(27, 35, 46);
        }

        // A desktop card sits on a photograph, not on a dimmed panel behind a panel. Pulling
        // the sampled hue most of the way to white is what keeps a dark wallpaper from
        // turning the sheet into smoked glass and taking the text contrast with it.
        static Color Whiten(Color c, float amount)
        {
            if (amount <= 0f) return c;
            if (amount > 1f) amount = 1f;
            return Color.FromArgb(c.A,
                (int)Math.Round(c.R + (255 - c.R) * amount),
                (int)Math.Round(c.G + (255 - c.G) * amount),
                (int)Math.Round(c.B + (255 - c.B) * amount));
        }

        static void Ambient(Graphics g, RectangleF rect, bool light)
        {
            RectangleF area = RectangleF.Inflate(rect, 2, 2);
            Color a = light ? Color.FromArgb(206, 231, 255) : Color.FromArgb(16, 24, 38);
            Color b = light ? Color.FromArgb(247, 219, 255) : Color.FromArgb(31, 28, 55);
            using (LinearGradientBrush wash = new LinearGradientBrush(area, a, b, 28f))
                g.FillRectangle(wash, area);

            float p = Phase;
            Blob(g, rect, 0.22f + 0.07f * (float)Math.Sin(p * 0.42f), 0.32f,
                light ? Color.FromArgb(105, 120, 210, 255) : Color.FromArgb(70, 70, 170, 255),
                0.42f, 0.55f);
            Blob(g, rect, 0.78f, 0.22f + 0.08f * (float)Math.Cos(p * 0.37f),
                light ? Color.FromArgb(80, 190, 150, 255) : Color.FromArgb(65, 150, 90, 255),
                0.40f, 0.48f);
            Blob(g, rect, 0.55f + 0.08f * (float)Math.Sin(p * 0.23f), 0.82f,
                light ? Color.FromArgb(65, 255, 255, 255) : Color.FromArgb(48, 200, 240, 255),
                0.55f, 0.34f);
        }

        static void Blob(Graphics g, RectangleF rect, float fx, float fy, Color color, float fw, float fh)
        {
            RectangleF e = new RectangleF(rect.X + rect.Width * (fx - fw / 2f),
                rect.Y + rect.Height * (fy - fh / 2f), rect.Width * fw, rect.Height * fh);
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(e);
                using (PathGradientBrush b = new PathGradientBrush(p))
                {
                    b.CenterColor = color;
                    b.SurroundColors = new[] { Color.FromArgb(0, color) };
                    b.CenterPoint = new PointF(e.X + e.Width * 0.45f, e.Y + e.Height * 0.45f);
                    g.FillPath(b, p);
                }
            }
        }

        static void Caustics(Graphics g, GraphicsPath path, RectangleF rect, bool light, float k)
        {
            GraphicsState st = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            float p = Phase;
            for (int i = 0; i < 3; i++)
            {
                float fx = 0.30f + 0.18f * (float)Math.Sin(p * (0.22f + i * 0.045f) + i * 2.2f);
                float fy = 0.38f + 0.20f * (float)Math.Cos(p * (0.18f + i * 0.04f) + i * 1.7f);
                float fw = 0.32f + 0.10f * (float)Math.Sin(p * 0.31f + i);
                float fh = 0.26f + 0.10f * (float)Math.Cos(p * 0.27f + i);
                RectangleF e = new RectangleF(rect.X + rect.Width * (fx - fw / 2f),
                    rect.Y + rect.Height * (fy - fh / 2f), rect.Width * fw, rect.Height * fh);
                using (GraphicsPath ep = new GraphicsPath())
                {
                    ep.AddEllipse(e);
                    using (PathGradientBrush b = new PathGradientBrush(ep))
                    {
                        int alpha = (int)((light ? 46 : 36) * k);
                        Color warm = i == 0 ? Color.FromArgb(alpha, 255, 246, 224)
                            : i == 1 ? Color.FromArgb(alpha, 176, 225, 255)
                            : Color.FromArgb(alpha, 255, 255, 255);
                        b.CenterColor = warm;
                        b.SurroundColors = new[] { Color.FromArgb(0, warm) };
                        b.CenterPoint = new PointF(e.X + e.Width * 0.50f, e.Y + e.Height * 0.42f);
                        g.FillPath(b, ep);
                    }
                }
            }
            g.Restore(st);
        }

        static void Flow(Graphics g, GraphicsPath path, RectangleF rect, bool light, float k)
        {
            // A very slow, very soft vertical gleam drifting across the sheet. It is
            // deliberately not tied to the pointer: this is the "liquid" cue that keeps
            // the material alive when the mouse is still, while the pointer rim handles
            // interaction. Alpha stays under 30 so labels never lose contrast.
            float p = Phase;
            float bw = rect.Width * 0.20f;
            float cx = rect.X - bw * 1.2f + (rect.Width + bw * 2.4f) * (0.08f + 0.84f * (0.5f + 0.5f * (float)Math.Sin(p * 0.085f)));
            float alpha = (light ? 24f : 18f) * k;
            if (alpha < 1f) return;
            RectangleF band = new RectangleF(cx - bw / 2f, rect.Y - 4f, bw, rect.Height + 8f);
            GraphicsState st = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            using (LinearGradientBrush left = new LinearGradientBrush(
                new RectangleF(band.X, band.Y, band.Width / 2f, band.Height),
                Color.FromArgb(0, 255, 255, 255), Color.FromArgb((int)alpha, 255, 255, 255), 0f))
                g.FillRectangle(left, new RectangleF(band.X, band.Y, band.Width / 2f, band.Height));
            using (LinearGradientBrush right = new LinearGradientBrush(
                new RectangleF(band.X + band.Width / 2f, band.Y, band.Width / 2f, band.Height),
                Color.FromArgb((int)alpha, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 0f))
                g.FillRectangle(right, new RectangleF(band.X + band.Width / 2f, band.Y, band.Width / 2f, band.Height));
            g.Restore(st);
        }

        static void Highlight(Graphics g, GraphicsPath path, RectangleF rect, bool light, bool hot,
            PointF pointer, float k, float glow = 0.75f)
        {
            PointF p = pointer;
            if (p.IsEmpty || (!rect.Contains(p) && glow <= 0.02f))
            {
                float ph = Phase;
                p = new PointF(rect.X + rect.Width * (0.24f + 0.07f * (float)Math.Sin(ph * 0.31f)),
                    rect.Y + rect.Height * (0.26f + 0.05f * (float)Math.Cos(ph * 0.27f)));
            }
            float rad = Math.Min(rect.Width, rect.Height) * (hot ? 0.62f : 0.52f);
            RectangleF e = new RectangleF(p.X - rad * 0.55f, p.Y - rad * 0.42f, rad * 1.10f, rad * 0.84f);
            GraphicsState st = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            using (GraphicsPath ep = new GraphicsPath())
            {
                ep.AddEllipse(e);
                using (PathGradientBrush b = new PathGradientBrush(ep))
                {
                    int alpha = (int)((light ? (hot ? 96 : 66) : (hot ? 58 : 38)) * k * (0.30f + 0.70f * glow));
                    b.CenterColor = Color.FromArgb(alpha, 255, 255, 255);
                    b.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                    b.CenterPoint = new PointF(p.X, p.Y);
                    g.FillPath(b, ep);
                }
            }
            // A second, narrower cool lobe makes the highlight feel wet instead of white paint.
            RectangleF e2 = new RectangleF(p.X - rad * 0.22f, p.Y - rad * 0.16f, rad * 0.44f, rad * 0.30f);
            using (GraphicsPath ep = new GraphicsPath())
            {
                ep.AddEllipse(e2);
                using (PathGradientBrush b = new PathGradientBrush(ep))
                {
                    b.CenterColor = Color.FromArgb((int)((light ? 58 : 40) * k * (0.32f + 0.68f * glow)), 180, 235, 255);
                    b.SurroundColors = new[] { Color.FromArgb(0, 180, 235, 255) };
                    g.FillPath(b, ep);
                }
            }
            g.Restore(st);
        }

        // The rim is a directional gradient plus one soft specular lobe that sits on
        // the nearest edge point. Moving the pointer slides both around the rounded
        // contour; leaving the panel lets GlowState ease the lobe down to a thin base
        // rim instead of snapping it off.
        static void Rim(Graphics g, GraphicsPath path, RectangleF rect, bool light, float k, float radius,
            PointF pointer = default(PointF), float glow = 0.55f, float reveal = 1f)
        {
            float rv = Math.Max(0f, Math.Min(1f, reveal));
            float cx = rect.X + rect.Width / 2f, cy = rect.Y + rect.Height / 2f;
            float dx = pointer.IsEmpty ? -0.7f : pointer.X - cx;
            float dy = pointer.IsEmpty ? -0.7f : pointer.Y - cy;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.5f) { dx = -0.7f; dy = -0.7f; len = 0.9f; }
            dx /= len; dy /= len;
            // A minute orbital drift keeps the rim alive on a still pointer; it is
            // deliberately slow and small so it never looks like a spinning light.
            float wobble = (float)Math.Sin(Phase * 0.42f) * 0.16f;
            float wx = dx + wobble, wy = dy - wobble * 0.7f;
            float wl = (float)Math.Sqrt(wx * wx + wy * wy);
            if (wl > 0.01f) { dx = wx / wl; dy = wy / wl; }

            float diag = (float)Math.Sqrt(rect.Width * rect.Width + rect.Height * rect.Height) * 0.62f;
            int hi = (int)Math.Max(0, Math.Min(255, (light ? 210 : 150) * k * (0.26f + 0.74f * glow) * rv));
            int lo = (int)Math.Max(0, Math.Min(255, (light ? 58 : 54) * k * rv));
            // A soft cool halo sits just outside the contour; it is what makes the
            // edge read as a lit sheet of glass on a light wallpaper, without a hard line.
            using (Pen halo = new Pen(Color.FromArgb((int)(48 * k * rv), 132, 202, 255), 4.0f))
                g.DrawPath(halo, path);
            using (LinearGradientBrush lg = new LinearGradientBrush(
                new PointF(cx - dx * diag, cy - dy * diag),
                new PointF(cx + dx * diag, cy + dy * diag),
                Color.FromArgb(lo, 255, 228, 198),
                Color.FromArgb(hi, 255, 255, 255)))
            using (Pen pen = new Pen(lg, 1.8f))
                g.DrawPath(pen, path);

            // Soft specular segment: clip to the glass rim so it stays a highlight,
            // never a pasted-on white oval.
            float inset = Math.Min(7f, Math.Max(2f, radius * 0.30f));
            using (GraphicsPath inner = Round(RectangleF.Inflate(rect, -inset, -inset), Math.Max(1f, radius - inset)))
            {
                GraphicsState st = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (Region hole = new Region(inner)) g.ExcludeClip(hole);

                float tx = Math.Abs(dx) < 0.001f ? float.MaxValue : (dx > 0 ? (rect.Right - cx) / dx : (rect.Left - cx) / dx);
                float ty = Math.Abs(dy) < 0.001f ? float.MaxValue : (dy > 0 ? (rect.Bottom - cy) / dy : (rect.Top - cy) / dy);
                float t = Math.Min(tx, ty) * 0.97f;
                PointF edge = new PointF(cx + dx * t, cy + dy * t);
                float rr = Math.Max(10f, Math.Min(rect.Width, rect.Height) * 0.30f);
                float phase = (float)Math.Sin(Phase * 0.55f) * 0.18f;
                for (int i = 0; i < 2; i++)
                {
                    float ox = i == 0 ? 0f : -dy * rr * (0.28f + phase);
                    float oy = i == 0 ? 0f : dx * rr * (0.28f + phase);
                    RectangleF e = new RectangleF(edge.X - rr + ox, edge.Y - rr + oy, rr * 2f, rr * 2f);
                    using (GraphicsPath ep = new GraphicsPath())
                    {
                        ep.AddEllipse(e);
                        using (PathGradientBrush b = new PathGradientBrush(ep))
                        {
                            int a = (int)((i == 0 ? (light ? 150 : 105) : (light ? 70 : 52)) * k * (0.18f + 0.82f * glow) * rv);
                            b.CenterColor = Color.FromArgb(Math.Max(0, Math.Min(255, a)), 255, 255, 255);
                            b.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                            b.CenterPoint = edge;
                            g.FillPath(b, ep);
                        }
                    }
                }
                g.Restore(st);
            }

            // A hairline inner rim reads as thickness without a grey border.
            using (GraphicsPath inner = Round(RectangleF.Inflate(rect, -2.2f, -2.2f), Math.Max(1f, radius - 2.2f)))
            using (Pen p = new Pen(Color.FromArgb((int)(light ? 34 : 44), 90, 180, 235), 0.8f))
                g.DrawPath(p, inner);
        }

        static void InnerShadow(Graphics g, GraphicsPath path, RectangleF rect, bool light, float k)
        {
            // A few soft inset rings + a low bottom gradient. Kept under 12 alpha so
            // text and icons stay crisp; this is thickness, not a dark vignette.
            GraphicsState st = g.Save();
            g.SetClip(path, CombineMode.Intersect);
            for (int i = 1; i <= 6; i++)
            {
                using (GraphicsPath p = Round(RectangleF.Inflate(rect, -i * 1.15f, -i * 1.15f),
                    Math.Max(1f, Math.Min(rect.Width, rect.Height) * 0.22f - i)))
                using (Pen pen = new Pen(Color.FromArgb((int)((light ? 7 : 9) * k), 0, 0, 0), 1.4f))
                    g.DrawPath(pen, p);
            }
            using (LinearGradientBrush shade = new LinearGradientBrush(rect,
                Color.FromArgb(0, 0, 0, 0), Color.FromArgb((int)((light ? 16 : 22) * k), 0, 0, 0), 90f))
                g.FillPath(shade, path);
            g.Restore(st);
        }


        sealed class GlowState
        {
            public float Glow;
            public PointF Smooth;
            public bool Has;
            public int Last;
        }

        static readonly Dictionary<Rectangle, GlowState> glowStates = new Dictionary<Rectangle, GlowState>();

        static GlowState GlowFor(RectangleF rect, PointF pointer)
        {
            Rectangle key = Rectangle.Round(rect);
            GlowState st;
            if (!glowStates.TryGetValue(key, out st))
            {
                if (glowStates.Count >= 48)
                {
                    Rectangle? oldest=null; uint age=0; int now=Environment.TickCount;
                    foreach(var kv in glowStates) {
                        uint elapsed=unchecked((uint)(now-kv.Value.Last));
                        if(oldest==null || elapsed>age){oldest=kv.Key;age=elapsed;}
                    }
                    if(oldest.HasValue)glowStates.Remove(oldest.Value);
                }
                st = new GlowState { Glow = 0.35f, Smooth = new PointF(rect.X + rect.Width * 0.5f, rect.Y + rect.Height * 0.5f), Has = false };
                glowStates[key] = st;
            }
            st.Last = Environment.TickCount;
            bool inside = !pointer.IsEmpty && rect.Contains(pointer);
            if (inside)
            {
                if (!st.Has) { st.Smooth = pointer; st.Has = true; }
                else
                {
                    st.Smooth = new PointF(
                        st.Smooth.X + (pointer.X - st.Smooth.X) * 0.30f,
                        st.Smooth.Y + (pointer.Y - st.Smooth.Y) * 0.30f);
                }
            }
            float target = inside ? 1f : 0.34f;
            st.Glow += (target - st.Glow) * 0.16f;
            return st;
        }

        // A rounded body with a graded edge magnification. It is intentionally cached:
        // the wallpaper does not change while a panel is open, so the expensive pixel
        // work is paid once at panel size, not once per animation frame.
        internal static class LensCache
        {
            // A grid of small tiles can reuse all of its lenses without raising
            // the pixel budget. Large surfaces still evict by total byte cost.
            const int MaxEntries = 12;
            const int MaxPixels = 1600000;
            const int Budget = 2 * MaxPixels;
            sealed class Entry
            {
                public Rectangle Bounds;
                public int Radius, Pixels;
                public Point Origin;
                public WeakReference Source, Sharp;
                public Bitmap Lens;
            }

            // Ordered from least to most recently used on the painting thread.
            static readonly List<Entry> entries = new List<Entry>(MaxEntries);
            static int pixels;

            static void Remove(int index)
            {
                Entry old = entries[index];
                entries.RemoveAt(index);
                pixels -= old.Pixels;
                old.Lens.Dispose();
            }

            public static Bitmap Get(Bitmap source, Bitmap sharp, RectangleF rect, float radius, Point origin)
            {
                if (source == null) return null;
                Rectangle bounds = Rectangle.Round(rect);
                int w = Math.Max(4, bounds.Width), h = Math.Max(4, bounds.Height);
                if ((long)w * h > MaxPixels) return null;
                int roundedRadius = (int)Math.Round(radius);
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    Entry e = entries[i];
                    object backdrop = e.Source.Target;
                    object detail = e.Sharp == null ? null : e.Sharp.Target;
                    if (backdrop == null || (e.Sharp != null && detail == null))
                    {
                        Remove(i);
                        continue;
                    }
                    if (e.Bounds != bounds || e.Origin != origin || e.Radius != roundedRadius ||
                        !ReferenceEquals(backdrop, source) || !ReferenceEquals(detail, sharp)) continue;
                    if (i != entries.Count - 1)
                    {
                        entries.RemoveAt(i);
                        entries.Add(e);
                    }
                    return e.Lens;
                }

                int cost = w * h;
                while (entries.Count >= MaxEntries || pixels + cost > Budget) Remove(0);
                Bitmap lens = null;
                try
                {
                    lens = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    Build(lens, source, sharp, rect, radius, origin);
                    entries.Add(new Entry {
                        Bounds = bounds, Origin = origin, Radius = roundedRadius, Pixels = cost,
                        Source = new WeakReference(source), Sharp = sharp == null ? null : new WeakReference(sharp),
                        Lens = lens
                    });
                    pixels += cost;
                    return lens;
                }
                catch
                {
                    if (lens != null) lens.Dispose();
                    return null;
                }
            }

            internal static void Release(Bitmap source)
            {
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    var target = entries[i].Source.Target;
                    if (target == null || ReferenceEquals(target, source)) Remove(i);
                }
            }

            public static void Clear()
            {
                while (entries.Count != 0) Remove(entries.Count - 1);
            }

            static void Build(Bitmap bmp, Bitmap source, Bitmap sharp, RectangleF rect, float radius, Point origin)
            {
                int w = bmp.Width, h = bmp.Height;
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.Clear(Color.Transparent);
                    RectangleF local = new RectangleF(0, 0, w, h);
                    Point localOrigin = new Point(origin.X + (int)Math.Round(rect.X), origin.Y + (int)Math.Round(rect.Y));

                    using (GraphicsPath basePath = Round(local, radius))
                        FillBackdrop(g, basePath, source, localOrigin, local, 1f);

                    float depth = Math.Max(8f, Math.Min(62f, Math.Min(w, h) * 0.16f));
                    const int bands = 14;
                    for (int i = 0; i < bands; i++)
                    {
                        float d0 = depth * i / bands;
                        float d1 = depth * (i + 1) / bands;
                        RectangleF outer = RectangleF.Inflate(local, -d0, -d0);
                        RectangleF inner = RectangleF.Inflate(local, -d1, -d1);
                        if (inner.Width <= 2 || inner.Height <= 2) break;
                        using (GraphicsPath outerPath = Round(outer, Math.Max(1f, radius - d0)))
                        using (GraphicsPath innerPath = Round(inner, Math.Max(1f, radius - d1)))
                        {
                            GraphicsState st = g.Save();
                            g.SetClip(outerPath, CombineMode.Intersect);
                            using (Region hole = new Region(innerPath)) g.ExcludeClip(hole);
                            float u = 1f - (d0+d1)/(2f*depth);
                            float bend = Math.Min(0.026f, 7f/Math.Max(w,h)) * u*u*(3f-2f*u);
                            FillBackdrop(g, outerPath, source, localOrigin, local, 1f + bend);
                            g.Restore(st);
                        }
                    }
                    // A narrow sharp bevel: the only place where the unblurred capture is
                    // allowed through. It gives the rounded edge a real refracted texture
                    // while the rest of the sheet stays softly blurred.
                    if (sharp != null && sharp.Width > 4 && sharp.Height > 4)
                    {
                        RectangleF bevel = local;
                        RectangleF holeRect = RectangleF.Inflate(local, -4f, -4f);
                        using (GraphicsPath outerPath = Round(bevel, radius))
                        using (GraphicsPath innerPath = Round(holeRect, Math.Max(1f, radius - 4f)))
                        {
                            GraphicsState st = g.Save();
                            g.SetClip(outerPath, CombineMode.Intersect);
                            using (Region hole = new Region(innerPath)) g.ExcludeClip(hole);
                            FillBackdrop(g, outerPath, sharp, localOrigin, local, 1.045f);
                            g.Restore(st);
                        }
                    }
                }

            }
        }

        static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Max(0f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
            if (d <= 0.2f) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
