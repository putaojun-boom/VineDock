using System;
using System.Drawing;
using System.Windows.Forms;
using VineDock;

namespace VineWidget
{
    // A card may live on a different display from the board that owns it.
    internal struct CardDisplay
    {
        internal Rectangle Work;
        internal float Dpi;
        internal Point Position;
        internal bool Missing;

        internal static Rectangle BelowBar(Rectangle work, Rectangle bar)
        {
            if (!work.IntersectsWith(bar) || bar.Bottom >= work.Bottom) return work;
            return Rectangle.FromLTRB(work.Left, bar.Bottom, work.Right, work.Bottom);
        }

        internal static Rectangle WorkArea(Screen screen)
        {
            var bar = TopBar.Current;
            return bar != null && !bar.IsDisposed && bar.Visible
                ? BelowBar(screen.WorkingArea, bar.Bounds) : screen.WorkingArea;
        }

        internal static Point ToLocal(Point point, Rectangle screen, float dpi)
        {
            return new Point((int)Math.Round((point.X-screen.X)/dpi), (int)Math.Round((point.Y-screen.Y)/dpi));
        }

        internal static Point FromLocal(Point point, Rectangle screen, float dpi)
        {
            return new Point(screen.X+(int)Math.Round(point.X*dpi), screen.Y+(int)Math.Round(point.Y*dpi));
        }

        internal static Rectangle Fit(Rectangle bounds, Rectangle work)
        {
            bounds.Width = Math.Min(bounds.Width, Math.Max(1,work.Width-16));
            bounds.Height = Math.Min(bounds.Height, Math.Max(1,work.Height-16));
            bounds.X = Math.Max(work.Left+8, Math.Min(work.Right-8-bounds.Width,bounds.Left));
            bounds.Y = Math.Max(work.Top+8, Math.Min(work.Bottom-8-bounds.Height,bounds.Top));
            return bounds;
        }

        internal CardDisplay Resolve(string value, float ui)
        {
            if (string.IsNullOrEmpty(value)) return this;
            string[] fields = value.Split(',');
            int x,y;
            if (fields.Length < 2 || !int.TryParse(fields[0], out x) || !int.TryParse(fields[1], out y))
                return new CardDisplay { Work=Work, Dpi=Dpi, Missing=true };
            if (fields.Length == 3)
            {
                foreach (var screen in Screen.AllScreens)
                {
                    if (!string.Equals(screen.DeviceName,fields[2],StringComparison.OrdinalIgnoreCase)) continue;
                    float dpi = VineDock.Dpi.Of(screen);
                    return new CardDisplay { Work=WorkArea(screen), Dpi=dpi,
                        Position=FromLocal(new Point(x,y),screen.Bounds,dpi) };
                }
                // Unplugged. Use an adaptive slot without overwriting the saved monitor.
                return new CardDisplay { Work=Work, Dpi=Dpi, Missing=true };
            }
            Point p = new Point((int)Math.Round(x*ui),(int)Math.Round(y*ui));
            if (!Screen.PrimaryScreen.Bounds.Contains(p))
            {
                Screen old = Screen.FromPoint(p);
                if (!old.Primary && old.Bounds.Contains(p))
                    return new CardDisplay { Work=WorkArea(old), Dpi=VineDock.Dpi.Of(old), Position=p };
            }
            return new CardDisplay { Work=Work, Dpi=Dpi, Position=p };
        }
    }
}
