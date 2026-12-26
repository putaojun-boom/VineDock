using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace VineWidget
{
    // Two thin top-most click-through strips are much cheaper than repainting a
    // full-screen layered bitmap while the pointer moves.
    static class WidgetGuides
    {
        static GuideLine vertical;
        static GuideLine horizontal;

        public static void Show(int? x, int? y)
        {
            if (!x.HasValue && !y.HasValue) { Hide(); return; }
            if (x.HasValue)
            {
                if (vertical == null || vertical.IsDisposed) vertical = new GuideLine(true);
                vertical.Place(x.Value);
            }
            else if (vertical != null) vertical.Hide();

            if (y.HasValue)
            {
                if (horizontal == null || horizontal.IsDisposed) horizontal = new GuideLine(false);
                horizontal.Place(y.Value);
            }
            else if (horizontal != null) horizontal.Hide();
        }

        public static void Hide()
        {
            try { if (vertical != null) vertical.Hide(); } catch { }
            try { if (horizontal != null) horizontal.Hide(); } catch { }
        }
    }

    sealed class GuideLine : Form
    {
        readonly bool vertical;

        public GuideLine(bool vertical)
        {
            this.vertical = vertical;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.FromArgb(0, 122, 255);
            Opacity = 0.86;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x20;          // WS_EX_TRANSPARENT: click-through
                cp.ExStyle |= 0x08000000;    // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x80;          // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        public void Place(int coordinate)
        {
            Rectangle screen = SystemInformation.VirtualScreen;
            Bounds = vertical
                ? new Rectangle(coordinate, screen.Top, 2, screen.Height)
                : new Rectangle(screen.Left, coordinate, screen.Width, 2);
            if (!Visible) Show();
        }
    }

    static class WidgetAlign
    {
        // Snap the moving card's left/centre/right and top/middle/bottom to the
        // matching edges of another visible card. Returns the best target lines
        // for the guide overlay; null means that axis has no alignment.
        public static Rectangle Snap(Rectangle moving, IList<Rectangle> others, int tolerance,
            out int? guideX, out int? guideY)
        {
            guideX = null;
            guideY = null;
            if (others == null || others.Count == 0) return moving;

            int bestX = tolerance + 1, bestY = tolerance + 1;
            int dx = 0, dy = 0;
            int targetX = 0, targetY = 0;

            for (int i = 0; i < others.Count; i++)
            {
                Rectangle other = others[i];
                int[] ox = { other.Left, other.Left + other.Width / 2, other.Right };
                int[] mx = { moving.Left, moving.Left + moving.Width / 2, moving.Right };
                for (int a = 0; a < ox.Length; a++)
                    for (int b = 0; b < mx.Length; b++)
                    {
                        int d = ox[a] - mx[b];
                        if (Math.Abs(d) <= tolerance && Math.Abs(d) < bestX)
                        {
                            bestX = Math.Abs(d);
                            dx = d;
                            targetX = ox[a];
                        }
                    }

                int[] oy = { other.Top, other.Top + other.Height / 2, other.Bottom };
                int[] my = { moving.Top, moving.Top + moving.Height / 2, moving.Bottom };
                for (int a = 0; a < oy.Length; a++)
                    for (int b = 0; b < my.Length; b++)
                    {
                        int d = oy[a] - my[b];
                        if (Math.Abs(d) <= tolerance && Math.Abs(d) < bestY)
                        {
                            bestY = Math.Abs(d);
                            dy = d;
                            targetY = oy[a];
                        }
                    }
            }

            if (bestX <= tolerance)
            {
                moving.X += dx;
                guideX = targetX;
            }
            if (bestY <= tolerance)
            {
                moving.Y += dy;
                guideY = targetY;
            }
            return moving;
        }

        // A resize keeps its top-left anchored, so only the moving right/bottom
        // edges participate. The guide is the other card's matching edge.
        public static Rectangle SnapResize(Rectangle moving, IList<Rectangle> others, int tolerance,
            out int? guideX, out int? guideY)
        {
            guideX = null;
            guideY = null;
            if (others == null || others.Count == 0) return moving;

            int bestX = tolerance + 1, bestY = tolerance + 1;
            int dx = 0, dy = 0;
            int targetX = 0, targetY = 0;

            for (int i = 0; i < others.Count; i++)
            {
                Rectangle other = others[i];
                int[] ox = { other.Left, other.Left + other.Width / 2, other.Right };
                for (int a = 0; a < ox.Length; a++)
                {
                    int d = ox[a] - moving.Right;
                    if (Math.Abs(d) <= tolerance && Math.Abs(d) < bestX)
                    {
                        bestX = Math.Abs(d);
                        dx = d;
                        targetX = ox[a];
                    }
                }

                int[] oy = { other.Top, other.Top + other.Height / 2, other.Bottom };
                for (int a = 0; a < oy.Length; a++)
                {
                    int d = oy[a] - moving.Bottom;
                    if (Math.Abs(d) <= tolerance && Math.Abs(d) < bestY)
                    {
                        bestY = Math.Abs(d);
                        dy = d;
                        targetY = oy[a];
                    }
                }
            }

            if (bestX <= tolerance)
            {
                moving.Width += dx;
                guideX = targetX;
            }
            if (bestY <= tolerance)
            {
                moving.Height += dy;
                guideY = targetY;
            }
            return moving;
        }
    }
}
