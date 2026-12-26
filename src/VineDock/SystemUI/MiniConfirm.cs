// A compact yes/no popup that appears right next to the control that raised it.
// MessageBox centres itself on the screen (via TopMostBox's invisible owner), which put the
// confirmation far away from the app chip the user had just clicked.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    sealed class MiniConfirm : Form
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        readonly string text;
        readonly float s;
        Rectangle btnCancel, btnConfirm;
        int hot = -1;
        bool confirmed;

        public static bool Ask(string text, Point anchor)
        {
            return Ask(text, anchor, false);
        }

        // leftSide: the confirmation sits just outside the anchor's left edge, vertically centred on it.
        // Used when the panel is docked at the screen edge and anything to its right would be off-screen.
        public static bool Ask(string text, Point anchor, bool leftSide)
        {
            using (var f = new MiniConfirm(text, anchor, leftSide)) { f.ShowDialog(); return f.confirmed; }
        }

        internal MiniConfirm(string text, Point anchor, bool leftSide)
        {
            this.text = text;
            s = Math.Max(1f, Dpi.Of(Screen.FromPoint(anchor)));

            Font = new Font("Microsoft YaHei UI", 13f * s, FontStyle.Regular, GraphicsUnit.Pixel);
            int pad = Dpi.S(14, s);
            int btnH = Dpi.S(28, s), btnW = Dpi.S(62, s), gap = Dpi.S(8, s);
            int textW = TextRenderer.MeasureText(text, Font, new Size(Dpi.S(420, s), 0), TextFormatFlags.SingleLine).Width;
            int w = Math.Max(Dpi.S(250, s), textW + pad * 2);
            int h = pad + Dpi.S(22, s) + Dpi.S(14, s) + btnH + pad;

            FormBorderStyle = FormBorderStyle.None;
            KeyPreview = true;
            AccessibleName = "VineDock 确认";
            AccessibleDescription = text;
            AccessibleRole = AccessibleRole.Dialog;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Palette.SurfaceDark;
            DoubleBuffered = true;
            ClientSize = new Size(w, h);

            btnConfirm = new Rectangle(w - pad - btnW, h - pad - btnH, btnW, btnH);
            btnCancel = new Rectangle(btnConfirm.Left - gap - btnW, btnConfirm.Top, btnW, btnH);

            Rectangle wa = Screen.FromPoint(anchor).WorkingArea;
            int edge = Dpi.S(12, s);
            int x = leftSide ? anchor.X - w - edge : anchor.X + edge;
            x = Math.Max(wa.Left + Dpi.S(8, s), Math.Min(x, wa.Right - w - Dpi.S(8, s)));
            int y = anchor.Y - h / 2;
            y = Math.Max(wa.Top + Dpi.S(8, s), Math.Min(y, wa.Bottom - h - Dpi.S(8, s)));
            Location = new Point(x, y);

            using (var path = Round(new Rectangle(0, 0, w, h), Dpi.S(12, s)))
                Region = new Region(path);
            Shown += delegate { hot = 0; Invalidate(); try { SetForegroundWindow(Handle); } catch { } };
        }

        static GraphicsPath Round(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = Math.Max(1, radius * 2);
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            bool hc = SystemInformation.HighContrast;
            if (hc) { using (var bg = new SolidBrush(SystemColors.Window)) g.FillRectangle(bg, ClientRectangle); }
            else
            {
                using (var bg = new SolidBrush(BackColor)) g.FillRectangle(bg, ClientRectangle);
                using (var pen = new Pen(Palette.White(24), Math.Max(1f, s)))
                using (var path = Round(new Rectangle(0, 0, ClientSize.Width - 1, ClientSize.Height - 1), Dpi.S(12, s)))
                    g.DrawPath(pen, path);
            }

            using (var ink = new SolidBrush(hc ? SystemColors.ControlText : Palette.TextPrimaryDark))
                g.DrawString(text, Font, ink, Dpi.S(14, s), Dpi.S(13, s));

            DrawButton(g, btnCancel, "取消", false, hot == 1);
            DrawButton(g, btnConfirm, "结束", true, hot == 0);
        }

        void DrawButton(Graphics g, Rectangle r, string label, bool primary, bool hover)
        {
            bool hc = SystemInformation.HighContrast;
            Color fill = primary
                ? (hc ? SystemColors.Highlight : hover ? Palette.TextOnAccent : Palette.Alpha(Palette.TextOnAccent, 240))
                : (hc ? SystemColors.Control : hover ? Palette.SurfaceDarkRaised : Palette.SurfaceDark);
            Color ink = primary ? (hc ? SystemColors.HighlightText : Palette.TextPrimary) : (hc ? SystemColors.ControlText : Palette.TextPrimaryDark);
            using (var b = new SolidBrush(fill))
            using (var path = Round(r, Dpi.S(7, s)))
                g.FillPath(b, path);
            using (var tb = new SolidBrush(ink))
            {
                var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(label, Font, tb, r, fmt);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = btnConfirm.Contains(e.Location) ? 0 : btnCancel.Contains(e.Location) ? 1 : -1;
            if (h != hot) { hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hot != -1) { hot = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (btnConfirm.Contains(e.Location)) { confirmed = true; DialogResult = DialogResult.Yes; Close(); }
            else if (btnCancel.Contains(e.Location)) { DialogResult = DialogResult.No; Close(); }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { DialogResult = DialogResult.No; Close(); return true; }
            if (keyData == Keys.Tab || keyData == (Keys.Tab | Keys.Shift)) { hot = hot == 0 ? 1 : 0; Invalidate(); return true; }
            if (keyData == Keys.Space)
            {
                if (hot == 1) { DialogResult = DialogResult.No; Close(); }
                else { confirmed = true; DialogResult = DialogResult.Yes; Close(); }
                return true;
            }
            if (keyData == Keys.Enter)
            {
                if (hot == 1) { DialogResult = DialogResult.No; Close(); }
                else { confirmed = true; DialogResult = DialogResult.Yes; Close(); }
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
