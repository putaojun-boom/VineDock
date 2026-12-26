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



        // Height of the cards alone. The gaps between them are a fixed pixel amount that
        // does not shrink with the cards, so the fit has to reserve them separately instead
        // of scaling them along with the bodies.
        public static float Sum(float[] values)
        {
            float sum = 0f;
            if (values == null) return sum;
            for (int i = 0; i < values.Length; i++) sum += Math.Max(0f, values[i]);
            return sum;
        }

        public static float Gaps(float[] values, float gap)
        {
            if (values == null || values.Length < 2) return 0f;
            return (values.Length - 1) * gap;
        }

        public static float Max(float[] values)
        {
            float best = 0f;
            if (values == null) return best;
            for (int i = 0; i < values.Length; i++) if (values[i] > best) best = values[i];
            return best;
        }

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
