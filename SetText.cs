// Settings text: same call shapes as TextRenderer, but drawn with GDI+ grayscale anti-aliasing (no ClearType colour fringes),
// matching the rest of VineDock's text (see Typography.Prepare).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace VineDock
{
    static class SetText
    {
        static StringFormat Fmt(TextFormatFlags f)
        {
            var sf = new StringFormat(StringFormat.GenericTypographic);
            sf.Alignment = (f & TextFormatFlags.HorizontalCenter) != 0 ? StringAlignment.Center : (f & TextFormatFlags.Right) != 0 ? StringAlignment.Far : StringAlignment.Near;
            sf.LineAlignment = (f & TextFormatFlags.VerticalCenter) != 0 ? StringAlignment.Center : (f & TextFormatFlags.Bottom) != 0 ? StringAlignment.Far : StringAlignment.Near;
            sf.Trimming = (f & TextFormatFlags.EndEllipsis) != 0 ? StringTrimming.EllipsisCharacter : StringTrimming.None;
            sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            if ((f & TextFormatFlags.WordBreak) == 0) sf.FormatFlags |= StringFormatFlags.NoWrap;
            sf.HotkeyPrefix = (f & TextFormatFlags.NoPrefix) != 0 ? System.Drawing.Text.HotkeyPrefix.None : System.Drawing.Text.HotkeyPrefix.Show;
            return sf;
        }

        public static void DrawText(Graphics g, string text, Font font, Rectangle r, Color c, TextFormatFlags f)
        {
            if (string.IsNullOrEmpty(text) || font == null) return;
            if (r.Width <= 0 || r.Height <= 0) return;
            var old = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            try
            {
                using (var sf = Fmt(f)) using (var b = new SolidBrush(c))
                {
                    try { g.DrawString(Zh.T(text), font, b, r, sf); }
                    catch (ArgumentException)
                    {
                        // Some font/GDI+ combinations reject a valid rectangle; GDI text is a
                        // tolerant fallback and keeps the sidebar from turning into a red X.
                        Font safe = font;
                        try { if (font.Height <= 0) safe = Control.DefaultFont; }
                        catch { safe = Control.DefaultFont; }
                        TextRenderer.DrawText(g, Zh.T(text), safe, r, c, f);
                    }
                }
            }
            finally
            {
                g.TextRenderingHint = old;
            }
        }
        public static void DrawText(Graphics g, string text, Font font, Rectangle r, Color c, Color back, TextFormatFlags f) { DrawText(g, text, font, r, c, f); }

        public static Size MeasureText(Graphics g, string text, Font font, Size box, TextFormatFlags f)
        {
            if (string.IsNullOrEmpty(text) || font == null) return Size.Empty;
            using (var sf = Fmt(f))
            {
                SizeF s = g.MeasureString(Zh.T(text), font, new SizeF(box.Width == int.MaxValue ? 100000 : Math.Max(1, box.Width), box.Height <= 0 ? 100000 : box.Height), sf);
                return new Size((int)Math.Ceiling(s.Width), (int)Math.Ceiling(s.Height));
            }
        }
        public static Size MeasureText(string text, Font font, Size box, TextFormatFlags f)
        {
            using (var bmp = new Bitmap(1, 1)) using (var g = Graphics.FromImage(bmp)) return MeasureText(g, text, font, box, f);
        }
    }
}
