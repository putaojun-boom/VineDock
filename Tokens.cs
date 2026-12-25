using System;

namespace VineDock
{
    // Design tokens shared by every window: corner radii and spacing (96-dpi units, scale with Dpi), durations (seconds)
    // and easing curves. Springs stay in Anim.cs; this is for fixed-time transitions. One font stack: Typography.cs (Inter).
    static class Tokens
    {
        // Radii: one scale for every surface. Old names stay as aliases so existing call sites
        // keep compiling while they are migrated.
        public const int RadiusControl = 10, RadiusCard = 14, RadiusWindow = 20;
        public const int RadiusSm = RadiusControl, RadiusMd = RadiusCard, RadiusLg = RadiusWindow;
        // Spacing: 4/8/12/16/20/24/32. Everything should snap to this scale.
        public const int Space1 = 4, Space2 = 8, Space3 = 12, Space4 = 16, Space5 = 20, Space6 = 24, Space7 = 32;
        // Control heights and focus ring.
        public const int ControlSm = 28, ControlMd = 32, ControlLg = 36;
        public const int FocusRing = 2;
        // Type scale (points), used with Typography.Text(...).
        public const float TextCaption = 11f, TextSmall = 12f, TextBody = 13f, TextEmphasis = 15f;
        public const float TextTitle = 17f, TextHeadline = 20f, TextDisplay = 24f, TextHero = 28f;
        // Durations (seconds); Motion.Scale shortens them all to zero when Reduce Motion is on.
        public const double Fast = 0.12, Normal = 0.22, Slow = 0.38;

        public static double Duration(double seconds) { return seconds * Motion.Scale; }

        public static double EaseIn(double t) { t = Clamp(t); return t * t * t; }
        static double Clamp(double t) { return t < 0 ? 0 : t > 1 ? 1 : t; }
    }

    // Reduce Motion: Windows "Animation effects" off (SPI_GETCLIENTAREAANIMATION). Scale is 1 normally, 0 when reduced.
    static class Motion
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);
        public static bool Reduced;
        public static double Scale { get { return Reduced ? 0 : 1; } }
        public static void Refresh()
        {
            bool on = true;
            try { if (SystemParametersInfo(0x1042, 0, ref on, 0)) Reduced = !on; } catch { }
        }
    }
}
