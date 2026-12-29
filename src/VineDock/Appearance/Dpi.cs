using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VineDock
{
    // Per-monitor DPI helpers. The process is PerMonitorV2 (app.manifest); custom-painted windows scale their pixel
    // constants with Dpi.Of(screen) and re-layout on WM_DPICHANGED.
    //
    // DPI policy (do not use screen resolution here):
    //   100% DPI is the design baseline; layout constants are in 96-dpi units.
    //   Physical size = logical pt * Dpi.Of(monitor) * accessibility text scale * optional app gain.
    // Resolution must never appear in a font or control-size decision: 1K/2K/4K are all the same
    // logical canvas once Windows DPI has been applied. This is also what keeps a window sharp
    // when it is dragged between monitors with different scale factors.
    static class Dpi
    {
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr hmon, int type, out uint x, out uint y);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point pt, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        // Minimum readable point size for UI copy. A role may never go below this.
        public const float MinFontPt = 9f;

        // Scale factor (1.0 = 96 dpi) of the monitor that holds the centre of r.
        public static float Of(Rectangle r)
        {
            try
            {
                IntPtr m = MonitorFromPoint(new Point(r.Left + r.Width / 2, r.Top + r.Height / 2), 2);
                uint x, y;
                if (m != IntPtr.Zero && GetDpiForMonitor(m, 0, out x, out y) == 0 && x >= 48) return x / 96f;
            }
            catch { }
            return 1f;
        }
        public static float Of(Screen s) { return s == null ? 1f : Of(s.Bounds); }
        public static float Of(IntPtr hwnd)
        {
            try
            {
                IntPtr m = MonitorFromWindow(hwnd, 2);
                uint x, y;
                if (m != IntPtr.Zero && GetDpiForMonitor(m, 0, out x, out y) == 0 && x >= 48) return x / 96f;
            }
            catch { }
            return 1f;
        }
        public static int S(int v, float scale) { return (int)Math.Round(v * scale); }

        // Windows "Make text bigger" (Settings > Accessibility > Text size), 100-225%.
        // This is separate from display DPI: it is an accessibility preference that must be respected.
        public static float SystemTextScale()
        {
            try
            {
                object raw = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility",
                    "TextScaleFactor", 100);
                int pct = raw == null ? 100 : Convert.ToInt32(raw);
                if (pct < 100) pct = 100;
                if (pct > 225) pct = 225;
                return pct / 100f;
            }
            catch { return 1f; }
        }

        // Optional VineDock text gain, separate from both Windows DPI and the accessibility setting.
        // Stored in dock.txt as @text-gain 100 (100-130).
        public static int TextGainPercent()
        {
            try
            {
                int pct;
                string raw = SetCfg.Get("text-gain");
                if (!int.TryParse(raw, out pct)) pct = 100;
                if (pct < 100) pct = 100;
                if (pct > 130) pct = 130;
                return pct;
            }
            catch { return 100; }
        }
        public static float TextGain { get { return TextGainPercent() / 100f; } }

        // The complete UI text scale. The 1.20 cap keeps the fixed Settings grid
        // intact at 150/200%; Windows still applies the monitor DPI to the whole
        // window, while this factor only grows the cached font bitmaps.
        public static float UiTextScale(Screen screen, int dpi = 0)
        {
            // WM_DPICHANGED can arrive before monitor enumeration reflects the move.
            float factor = dpi > 0 ? dpi / 96f : Of(screen);
            return Math.Max(1f, Math.Min(1.20f, factor * SystemTextScale() * TextGain));
        }
    }
}
