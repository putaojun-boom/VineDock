using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    // Software brightness dimmer. Some external monitors accept DDC brightness writes but do not actually
    // change the panel, and HDR desktops ignore gamma entirely. This click-through topmost sheet gives the
    // brightness slider a visible effect; it never takes focus or mouse input. Night Light is not part of it.
    static class DisplayTint
    {
        sealed class TintForm : Form
        {
            public TintForm(Rectangle bounds)
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                Bounds = bounds;
                BackColor = Color.Black;
                TopMost = true;
                Opacity = 0;
                Visible = false;
                SetStyle(ControlStyles.Selectable, false);
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= 0x80000 | 0x20 | 0x08000000 | 0x8; // layered, transparent to mouse, no activate, topmost
                    return cp;
                }
            }

            public void Set(double opacity)
            {
                if (opacity <= 0.004)
                {
                    Opacity = 0;
                    if (Visible) Hide();
                    return;
                }
                Opacity = Math.Min(0.92, opacity);
                if (!Visible) Show();
            }
        }

        static readonly object gate = new object();
        static readonly ManualResetEventSlim ready = new ManualResetEventSlim(false);
        static Thread thread;
        static readonly List<TintForm> dims = new List<TintForm>();
        static int brightness = -1;
        static double sentDim = -1;

        public static int Brightness { get { return brightness; } }

        static void Ensure()
        {
            if (thread != null) return;
            lock (gate)
            {
                if (thread != null) return;
                var t = new Thread(Run);
                t.IsBackground = true;
                t.SetApartmentState(ApartmentState.STA);
                t.Name = "DisplayTint";
                thread = t;
                t.Start();
            }
            ready.Wait(1500);
        }

        static void Run()
        {
            try
            {
                foreach (Screen s in Screen.AllScreens)
                {
                    var d = new TintForm(s.Bounds);
                    d.Show();
                    d.Hide();
                    dims.Add(d);
                }
                ready.Set();
                Application.Run();
            }
            catch { ready.Set(); }
        }

        static void Post()
        {
            int b;
            lock (gate) b = brightness;
            double dim = b < 0 ? 0 : Math.Max(0, 100 - b) / 100.0 * 0.52;
            if (Math.Abs(dim - sentDim) > 0.004)
            {
                sentDim = dim;
                foreach (TintForm f in dims.ToArray()) try { f.BeginInvoke((Action)(() => f.Set(dim))); } catch { }
            }
        }

        public static void SetBrightness(int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));
            Ensure();
            lock (gate) brightness = percent;
            Post();
        }
    }
}
