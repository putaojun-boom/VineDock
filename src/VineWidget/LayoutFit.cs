using System;

namespace VineWidget
{
    // 1.6.13: pure geometry shared by the board and the layout probe.
    // The board used to stack the left and right rails with no idea whether both fit the
    // canvas, and the right rail only avoided cards it already knew about, so a 1366x768
    // or a 150% scaled 1080p desktop produced two overlapping columns. Everything here is
    // deliberately free of WinForms types so scratch\layoutprobe.cs can compile this very
    // file and check the same numbers the running board uses.
    static class LayoutFit
    {
        // Below this the card text stops being readable. The probe and the board both
        // report when this floor is what made a layout fit.
        public const float MinScale = 0.22f;

        // Uniform scale that fits the whole composition. Cards are equal-scaled so their
        // type keeps its proportions; the result is never above 1 (nothing is enlarged on
        // a big desktop) and never below MinScale (a canvas that small has no good answer,
        // and the board will simply show the smallest legible set instead of overlapping).
        public static float Scale(float needWidth, float needHeight, float availWidth, float availHeight)
        {
            if (availWidth <= 1f || availHeight <= 1f) return 1f;
            float s = 1f;
            if (needWidth > availWidth) s = availWidth / needWidth;
            if (needHeight > availHeight)
            {
                float byHeight = availHeight / needHeight;
                if (byHeight < s) s = byHeight;
            }
            if (s > 1f) s = 1f;
            if (s < MinScale) s = MinScale;
            return s;
        }
    }
}
