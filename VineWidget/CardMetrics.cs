using System;

namespace VineWidget
{
    // Shared responsive geometry for information cards that reflow to their real frame
    // instead of scaling one fixed 340x312 design as a centred block.
    static class CardMetrics
    {
        internal struct CalendarLayout
        {
            public float GridLeft;
            public float GridTop;
            public float GridWidth;
            public float CellWidth;
            public float CellHeight;
            public float PanelX;
            public float PanelWidth;
            public float FestivalTop;
            public float FestivalHeight;
            public float FestivalGap;
            public float BottomPad;
        }

        internal static float CardScale(float width, float height, float baseWidth, float baseHeight)
        {
            float area = (float)Math.Sqrt(
                Math.Max(0.01f, width / Math.Max(1f, baseWidth)) *
                Math.Max(0.01f, height / Math.Max(1f, baseHeight)));
            return Math.Max(0.72f, Math.Min(1.55f, area));
        }

        internal static CalendarLayout Calendar(float width, float height, int rows)
        {
            if (rows < 1) rows = 1;
            CalendarLayout layout = new CalendarLayout();
            layout.GridLeft = 18f;
            layout.GridTop = 66f;
            layout.BottomPad = 10f;

            float panelWidth = Math.Max(126f, Math.Min(176f, width * 0.30f));
            layout.PanelWidth = panelWidth;
            layout.PanelX = Math.Max(170f, width - 18f - panelWidth);
            layout.GridWidth = Math.Max(120f, layout.PanelX - layout.GridLeft - 12f);
            layout.CellWidth = layout.GridWidth / 7f;

            float gridAvailable = Math.Max(30f, height - layout.GridTop - layout.BottomPad);
            layout.CellHeight = gridAvailable / rows;

            layout.FestivalTop = 82f;
            layout.FestivalGap = 10f;
            float festivalAvailable = Math.Max(120f,
                height - layout.FestivalTop - layout.BottomPad - 2f * layout.FestivalGap);
            layout.FestivalHeight = Math.Max(42f, festivalAvailable / 3f);
            return layout;
        }
    }
}