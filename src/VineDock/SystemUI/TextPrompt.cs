using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    // Small topmost text prompt. Microsoft.VisualBasic's InputBox has no owner and can open behind every
    // window, which made the "add website" action look broken when the Dock menu was used over other apps.
    static class TextPrompt
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        public static string Show(string title, string label, string value)
        {
            string result = null;
            using (var f = new Form())
            using (var lbl = new Label())
            using (var tb = new TextBox())
            using (var ok = new Button())
            using (var cancel = new Button())
            {
                f.Text = title;
                f.TopMost = true;
                f.ShowInTaskbar = false;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.StartPosition = FormStartPosition.CenterScreen;
                f.ClientSize = new Size(380, 124);

                lbl.Text = label;
                lbl.SetBounds(14, 12, 352, 20);
                tb.SetBounds(14, 36, 352, 24);
                tb.Text = value ?? "";
                ok.Text = Zh.T("OK");
                ok.SetBounds(212, 80, 74, 26);
                ok.DialogResult = DialogResult.OK;
                cancel.Text = Zh.T("Cancel");
                cancel.SetBounds(294, 80, 74, 26);
                cancel.DialogResult = DialogResult.Cancel;

                f.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                f.Shown += (s, e) =>
                {
                    f.TopMost = true;
                    f.Activate();
                    SetForegroundWindow(f.Handle);
                    tb.Focus();
                    tb.SelectAll();
                };
                if (f.ShowDialog() == DialogResult.OK) result = tb.Text;
            }
            return result;
        }
    }
}
