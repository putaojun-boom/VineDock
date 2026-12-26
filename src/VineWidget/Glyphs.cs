using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace VineWidget
{
    enum GlyphKind
    {
        Widgets,
        Plus,
        Palette,
        Gear,
        Clock,
        Calendar,
        Close,
        Minus,
        Check,
        Folder,
        Power,
        Reset,
        Lock,
        Sleep,
        Calculator,
        Camera,
        Record,
        More,
        Gamepad,
        Branch,
        Desktop
    }

    static class Glyph
    {
        public static void Draw(Graphics g, GlyphKind kind, RectangleF rect, Color color, float stroke)
        {
            using (Pen pen = new Pen(color, stroke))
            using (SolidBrush brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float x = rect.X;
                float y = rect.Y;
                float w = rect.Width;
                float h = rect.Height;
                float cx = rect.X + w / 2f;
                float cy = rect.Y + h / 2f;

                switch (kind)
                {

                    case GlyphKind.Desktop:
                        g.DrawRoundRect(pen, x + .04f*w, y + .12f*h, w*.92f, h*.61f, w*.1f);
                        g.DrawLine(pen, cx, y + .73f*h, cx, y + .91f*h);
                        g.DrawLine(pen, x + .30f*w, y + .91f*h, x + .70f*w, y + .91f*h);
                        break;

                    case GlyphKind.Clock:
                        g.DrawEllipse(pen, x + w * 0.08f, y + h * 0.08f, w * 0.84f, h * 0.84f);
                        g.DrawLine(pen, cx, cy, cx, y + h * 0.28f);
                        g.DrawLine(pen, cx, cy, x + w * 0.70f, cy + h * 0.10f);
                        break;

                    case GlyphKind.Calendar:
                        g.DrawRoundRect(pen, x + w * 0.12f, y + h * 0.14f, w * 0.76f, h * 0.72f, 3f);
                        g.DrawLine(pen, x + w * 0.12f, y + h * 0.36f, x + w * 0.88f, y + h * 0.36f);
                        g.DrawLine(pen, x + w * 0.32f, y + h * 0.09f, x + w * 0.32f, y + h * 0.24f);
                        g.DrawLine(pen, x + w * 0.68f, y + h * 0.09f, x + w * 0.68f, y + h * 0.24f);
                        g.FillEllipse(brush, x + w * 0.28f, y + h * 0.48f, w * 0.10f, h * 0.10f);
                        g.FillEllipse(brush, x + w * 0.50f, y + h * 0.48f, w * 0.10f, h * 0.10f);
                        g.FillEllipse(brush, x + w * 0.28f, y + h * 0.66f, w * 0.10f, h * 0.10f);
                        break;

                    case GlyphKind.Widgets:
                        g.DrawRoundRect(pen, x + w * 0.10f, y + h * 0.10f, w * 0.34f, h * 0.34f, 2f);
                        g.DrawRoundRect(pen, x + w * 0.56f, y + h * 0.10f, w * 0.34f, h * 0.34f, 2f);
                        g.DrawRoundRect(pen, x + w * 0.10f, y + h * 0.56f, w * 0.34f, h * 0.34f, 2f);
                        g.DrawRoundRect(pen, x + w * 0.56f, y + h * 0.56f, w * 0.34f, h * 0.34f, 2f);
                        break;

                    case GlyphKind.Plus:
                        g.DrawLine(pen, cx, y + h * 0.18f, cx, y + h * 0.82f);
                        g.DrawLine(pen, x + w * 0.18f, cy, x + w * 0.82f, cy);
                        break;

                    case GlyphKind.Minus:
                        g.DrawLine(pen, x + w * 0.18f, cy, x + w * 0.82f, cy);
                        break;

                    case GlyphKind.Close:
                        g.DrawLine(pen, x + w * 0.24f, y + h * 0.24f, x + w * 0.76f, y + h * 0.76f);
                        g.DrawLine(pen, x + w * 0.76f, y + h * 0.24f, x + w * 0.24f, y + h * 0.76f);
                        break;

                    case GlyphKind.Check:
                        g.DrawLine(pen, x + w * 0.18f, y + h * 0.52f, x + w * 0.42f, y + h * 0.76f);
                        g.DrawLine(pen, x + w * 0.42f, y + h * 0.76f, x + w * 0.84f, y + h * 0.24f);
                        break;

                    case GlyphKind.Palette:
                        g.DrawEllipse(pen, x + w * 0.10f, y + h * 0.10f, w * 0.80f, h * 0.80f);
                        g.FillEllipse(brush, x + w * 0.27f, y + h * 0.30f, w * 0.10f, h * 0.10f);
                        g.FillEllipse(brush, x + w * 0.50f, y + h * 0.22f, w * 0.10f, h * 0.10f);
                        g.FillEllipse(brush, x + w * 0.64f, y + h * 0.46f, w * 0.10f, h * 0.10f);
                        break;

                    case GlyphKind.Gear:
                        g.DrawEllipse(pen, x + w * 0.28f, y + h * 0.28f, w * 0.44f, h * 0.44f);
                        for (int i = 0; i < 8; i++)
                        {
                            double angle = i * Math.PI / 4.0;
                            float sx = cx + (float)Math.Cos(angle) * w * 0.30f;
                            float sy = cy + (float)Math.Sin(angle) * h * 0.30f;
                            float ex = cx + (float)Math.Cos(angle) * w * 0.44f;
                            float ey = cy + (float)Math.Sin(angle) * h * 0.44f;
                            g.DrawLine(pen, sx, sy, ex, ey);
                        }
                        break;

                    case GlyphKind.Folder:
                        g.DrawRoundRect(pen, x + w * 0.10f, y + h * 0.22f, w * 0.80f, h * 0.58f, 3f);
                        g.DrawLine(pen, x + w * 0.12f, y + h * 0.36f, x + w * 0.88f, y + h * 0.36f);
                        g.DrawLine(pen, x + w * 0.16f, y + h * 0.22f, x + w * 0.42f, y + h * 0.22f);
                        g.DrawLine(pen, x + w * 0.42f, y + h * 0.22f, x + w * 0.50f, y + h * 0.30f);
                        break;

                    case GlyphKind.Power:
                        g.DrawArc(pen, x + w * 0.14f, y + h * 0.14f, w * 0.72f, h * 0.72f, -50, 280);
                        g.DrawLine(pen, cx, y + h * 0.10f, cx, y + h * 0.48f);
                        break;

                    case GlyphKind.Reset:
                        g.DrawArc(pen, x + w * 0.12f, y + h * 0.12f, w * 0.76f, h * 0.76f, 30, 280);
                        g.DrawLine(pen, x + w * 0.72f, y + h * 0.10f, x + w * 0.88f, y + h * 0.22f);
                        g.DrawLine(pen, x + w * 0.88f, y + h * 0.22f, x + w * 0.72f, y + h * 0.34f);
                        break;

                    case GlyphKind.Lock:
                        g.DrawArc(pen, x + w * 0.27f, y + h * 0.10f, w * 0.46f, h * 0.36f, 180, 180);
                        g.DrawLine(pen, x + w * 0.27f, y + h * 0.28f, x + w * 0.27f, y + h * 0.42f);
                        g.DrawLine(pen, x + w * 0.73f, y + h * 0.28f, x + w * 0.73f, y + h * 0.42f);
                        g.DrawRoundRect(pen, x + w * 0.14f, y + h * 0.40f, w * 0.72f, h * 0.48f, 3f);
                        g.FillEllipse(brush, cx - w * 0.05f, y + h * 0.56f, w * 0.10f, h * 0.10f);
                        g.DrawLine(pen, cx, y + h * 0.66f, cx, y + h * 0.76f);
                        break;

                    case GlyphKind.Sleep:
                        // Solid crescent, matching the supplied 03-sleep icon:
                        // a broad outer left arc with a smaller inner cut, closed
                        // at the top/bottom tips. At 26 px this keeps a clear
                        // concave opening on the right instead of reading as a ring.
                        using (GraphicsPath moon = new GraphicsPath())
                        {
                            moon.AddArc(x + w * 0.04f, y + h * 0.04f, w * 0.92f, h * 0.92f, 90, 180);
                            moon.AddArc(x + w * 0.34f, y + h * 0.08f, w * 0.62f, h * 0.84f, 270, -180);
                            moon.CloseFigure();
                            g.FillPath(brush, moon);
                        }
                        break;

                    case GlyphKind.Gamepad:
                        // Game mode: a rounded body, two shoulder nubs and the d-pad / button pair.
                        g.DrawRoundRect(pen, x + w * 0.04f, y + h * 0.28f, w * 0.92f, h * 0.44f, h * 0.22f);
                        g.DrawLine(pen, x + w * 0.30f, y + h * 0.28f, x + w * 0.34f, y + h * 0.16f);
                        g.DrawLine(pen, x + w * 0.66f, y + h * 0.16f, x + w * 0.70f, y + h * 0.28f);
                        g.DrawLine(pen, x + w * 0.22f, cy, x + w * 0.34f, cy);
                        g.DrawLine(pen, x + w * 0.28f, cy - h * 0.06f, x + w * 0.28f, cy + h * 0.06f);
                        g.FillEllipse(brush, x + w * 0.66f - w * 0.045f, cy - h * 0.045f, w * 0.09f, h * 0.09f);
                        g.FillEllipse(brush, x + w * 0.76f - w * 0.045f, cy - h * 0.10f, w * 0.09f, h * 0.09f);
                        break;

                    case GlyphKind.More:
                        // Overflow: three dots on the optical centre line.
                        for (int dot = -1; dot <= 1; dot++)
                        {
                            float dx = cx + dot * w * 0.30f;
                            g.FillEllipse(brush, dx - w * 0.07f, cy - h * 0.07f, w * 0.14f, h * 0.14f);
                        }
                        break;

                    case GlyphKind.Camera:
                        // Screenshot: a small body with a viewfinder bump and one lens ring.
                        g.DrawRoundRect(pen, x + w * 0.07f, y + h * 0.28f, w * 0.86f, h * 0.54f, 3f);
                        g.DrawLine(pen, x + w * 0.32f, y + h * 0.28f, x + w * 0.38f, y + h * 0.15f);
                        g.DrawLine(pen, x + w * 0.62f, y + h * 0.15f, x + w * 0.68f, y + h * 0.28f);
                        g.DrawEllipse(pen, cx - w * 0.15f, y + h * 0.42f, w * 0.30f, h * 0.26f);
                        break;

                    case GlyphKind.Record:
                        // Screen recording: an open ring with a solid dot, the usual "REC" mark.
                        g.DrawEllipse(pen, x + w * 0.10f, y + h * 0.10f, w * 0.80f, h * 0.80f);
                        g.FillEllipse(brush, cx - w * 0.18f, cy - h * 0.18f, w * 0.36f, h * 0.36f);
                        break;

                    case GlyphKind.Calculator:
                        g.DrawRoundRect(pen, x + w * 0.18f, y + h * 0.08f, w * 0.64f, h * 0.84f, 2.5f);
                        g.DrawRectangle(pen, x + w * 0.26f, y + h * 0.17f, w * 0.48f, h * 0.15f);
                        for (int row = 0; row < 3; row++)
                        {
                            for (int col = 0; col < 3; col++)
                            {
                                g.FillEllipse(brush, x + w * 0.28f + col * w * 0.17f,
                                    y + h * 0.42f + row * h * 0.15f, w * 0.08f, h * 0.08f);
                            }
                        }
                        break;

                    case GlyphKind.Branch:
                        // Git branch: one trunk with two commits and a side commit.
                        g.FillEllipse(brush, x + w * 0.16f, y + h * 0.06f, w * 0.22f, h * 0.22f);
                        g.FillEllipse(brush, x + w * 0.16f, y + h * 0.72f, w * 0.22f, h * 0.22f);
                        g.FillEllipse(brush, x + w * 0.62f, y + h * 0.34f, w * 0.22f, h * 0.22f);
                        g.DrawLine(pen, x + w * 0.27f, y + h * 0.28f, x + w * 0.27f, y + h * 0.72f);
                        g.DrawLine(pen, x + w * 0.27f, y + h * 0.60f, x + w * 0.62f, y + h * 0.45f);
                        break;
                }
            }
        }

        public static void DrawInTile(Graphics g, GlyphKind kind, RectangleF tile, Color accent)
        {
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(28, accent)))
            using (GraphicsPath path = Ink.Round(tile, 8f))
            {
                g.FillPath(fill, path);
            }
            RectangleF icon = new RectangleF(tile.X + tile.Width * 0.26f, tile.Y + tile.Height * 0.26f,
                tile.Width * 0.48f, tile.Height * 0.48f);
            Draw(g, kind, icon, accent, 1.6f);
        }

        static void DrawRoundRect(this Graphics g, Pen pen, float x, float y, float w, float h, float radius)
        {
            using (GraphicsPath path = Ink.Round(new RectangleF(x, y, w, h), radius))
            {
                g.DrawPath(pen, path);
            }
        }
    }
}
