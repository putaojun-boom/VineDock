using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    // MessageBox with an invisible topmost owner. Plain MessageBox.Show() has no owner, so a confirmation
    // opened from the Dock menu / system-status widget can end up behind every other window.
    static class TopMostBox
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon,
                                        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.Button1)
        {
            using (var owner = new Form())
            {
                owner.TopMost = true;
                owner.ShowInTaskbar = false;
                owner.FormBorderStyle = FormBorderStyle.None;
                owner.StartPosition = FormStartPosition.CenterScreen;
                owner.ClientSize = new Size(1, 1);
                owner.Opacity = 0.01;
                owner.BackColor = Color.Black;
                owner.Show();
                owner.Activate();
                SetForegroundWindow(owner.Handle);
                try
                {
                    return MessageBox.Show(owner, text, caption, buttons, icon, defaultButton);
                }
                finally
                {
                    owner.Close();
                }
            }
        }
    }
}
