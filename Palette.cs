using System.Drawing;

namespace VineDock
{
    // VineDock Glass: one semantic color per role. New and migrated UI code should use these
    // values instead of raw Color.FromArgb calls, so light/dark and emphasis stay consistent.
    static class Palette
    {
        // VineDock brand accent: Apple system blue. One accent for every selected /
        // enabled / progress state across the dock, panels, popups and settings, so a
        // control never renders in a different hue depending on which file draws it.
        public static readonly Color Accent = Color.FromArgb(10, 132, 255);
        public static readonly Color AccentHover = Color.FromArgb(64, 156, 255);
        public static readonly Color AccentPressed = Color.FromArgb(0, 110, 220);
        public static readonly Color AccentLight = Color.FromArgb(100, 180, 255);
        public static readonly Color AccentSoftLight = Color.FromArgb(232, 242, 255);
        public static readonly Color AccentSoftDark = Color.FromArgb(26, 40, 58);

        public static readonly Color Success = Color.FromArgb(48, 209, 88);
        public static readonly Color Warning = Color.FromArgb(255, 159, 10);
        public static readonly Color Danger = Color.FromArgb(255, 69, 58);

        public static readonly Color TextPrimary = Color.FromArgb(28, 28, 30);
        public static readonly Color TextSecondary = Color.FromArgb(110, 110, 118);
        public static readonly Color TextTertiary = Color.FromArgb(142, 142, 147);
        public static readonly Color TextOnAccent = Color.FromArgb(255, 255, 255);
        public static readonly Color TextPrimaryDark = Color.FromArgb(245, 245, 247);
        public static readonly Color TextSecondaryDark = Color.FromArgb(174, 174, 178);
        public static readonly Color TextTertiaryDark = Color.FromArgb(142, 142, 147);

        // Neutral surfaces: one warm-grey family for every light panel, one
        // graphite family for every dark panel. Light/dark are two variants of
        // the same hierarchy, not two unrelated color schemes.
        public static readonly Color SurfaceLight = Color.FromArgb(245, 245, 247);
        public static readonly Color SurfaceLightRaised = Color.FromArgb(236, 236, 240);
        public static readonly Color SurfaceDark = Color.FromArgb(28, 28, 30);
        public static readonly Color SurfaceDarkRaised = Color.FromArgb(44, 44, 46);
        public static readonly Color SurfaceDarkFloating = Color.FromArgb(58, 58, 60);
        public static readonly Color CardLight = Color.FromArgb(255, 255, 255);
        public static readonly Color CardDark = Color.FromArgb(44, 44, 46);

        public static readonly Color SeparatorLight = Color.FromArgb(31, 60, 60, 67);
        public static readonly Color SeparatorDark = Color.FromArgb(31, 255, 255, 255);
        public static readonly Color HoverLight = Color.FromArgb(15, 0, 0, 0);
        public static readonly Color HoverDark = Color.FromArgb(20, 255, 255, 255);
        public static readonly Color PressedLight = Color.FromArgb(31, 0, 0, 0);
        public static readonly Color PressedDark = Color.FromArgb(36, 255, 255, 255);
        // Menu rows need a stronger hover than list rows, without turning into the blue selection.
        public static readonly Color MenuHoverLight = Color.FromArgb(34, 0, 0, 0);
        public static readonly Color MenuHoverDark = Color.FromArgb(66, 255, 255, 255);

        public static Color Alpha(Color color, int alpha)
        {
            return Color.FromArgb(alpha, color.R, color.G, color.B);
        }

        public static Color White(int alpha) { return Color.FromArgb(alpha, 255, 255, 255); }
        public static Color Black(int alpha) { return Color.FromArgb(alpha, 0, 0, 0); }
    }
}
