using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VineWidget
{
    class CardLayout
    {
        public WidgetDef Def;
        public RectangleF Rect;
        // The visible card can be drawn smaller than its grid slot so the same saved
        // layout stays valid on every screen while 4K does not turn every widget huge.
        public RectangleF Hit;
        public float Zoom = 1f;
        public int Col;
        public int Row;
        public int Cols;
        public int Rows;
    }

    class ActionHit
    {
        public int Id;
        public RectangleF Rect;
    }

    partial class WidgetBoard : LayeredForm
    {
        static readonly CultureInfo Zh = CultureInfo.GetCultureInfo("zh-CN");
        // One cell mirrors a desktop icon cell. Keep the horizontal unit smaller than
        // the vertical one so dense four-column cards do not look oversized; the grid
        // still aligns, but the card bodies and labels are visibly reduced.
        const float GridUnitX = 72f;
        const float GridUnitY = 78f;
        const float GridGap = 14f;
        const float GridOriginX = 22f;
        // The board is already positioned at the working-area top, below the menu bar.
        // Keep a small optical gap so the first row does not look glued to the menu bar.
        const float GridOriginY = 8f;
        // 1.9.13: the desk is a single column now — clock, calendar, work shelf and docs
        // shelf stack top to bottom on the left edge, exactly the way the cards are
        // placed by hand. The old 3+2 two-rail split, its fold and its rebalance search
        // are gone, so no resolution can turn the column into a different silhouette:
        // a short desktop only scales the same column down.
        // Header is drawn in screen pixels, not inside the card content scale. This keeps
        // every card's icon tile and title the same size and on the same baseline, even
        // when the cards have different grid sizes.
        const float HeaderBaseH = 58f;
        // Action ids above the four fixed system-action ids. A shelf card only owns
        // its plus button, its item tiles, remove affordances and page arrows; 100
        // slots per shelf is still ample, and the page arrows use their own range.
        internal const int ShelfAddBase = 10000;
        // One range per shelf/group so long lists cannot overlap adjacent actions.
        internal const int ShelfStride = 1 << 24;
        internal const int ShelfItemBase = 11000;
        internal const int ShelfRemoveBase = ShelfItemBase + 2 * ShelfStride;
        internal const int ShelfPageBase = 9000;
        internal const int PinBase = ShelfRemoveBase + 2 * ShelfStride;
        // Hover captions for the power tray, in the same order as the glyphs it draws (ids 6..10):
        // camera, record, restart, shutdown, calculator.
        static readonly string[] PowerTrayNames = { "截图", "录制", "重启", "关机", "计算器" };
        const float HeaderH = 58f;

        // The four information cards are designed edge-to-edge like macOS widgets:
        // their own header is part of the artwork, so the dock-style title row is
        // omitted and the whole card height is available to the renderer.
        static bool Headerless(WidgetDef def)
        {
            return def != null && (def.Kind == WidgetKind.Clock || def.Kind == WidgetKind.Calendar);
        }

        // The visible card is a fixed fraction of its grid slot. This is a DPI decision:
        // 100% DPI is the design baseline, so the same logical slot is physically larger
        // on a 150% or 200% monitor. Screen resolution is deliberately NOT consulted here;
        // 1K and 4K at the same DPI must produce the same logical card.
        static float CardZoomFor(float dpi)
        {
            // 1.9.13: the four-card column leaves room for 1:1 cards on every DPI, so the
            // slot stays at 100% and type keeps its designed size.
            return 1f;
        }
        readonly Timer timer;
        readonly Timer clickTimer;
        // 1.6.13: the uniform scale the last Arrange pass applied to the rail cards. The card
        // windows read it so a shrunken card is not grown back by its saved size.
        float lastFit = 1f;
        // 1.6.13: set once when the working area or DPI changed. Hand-placed cards store
        // pixels, so the pass after a monitor / scale change is the only moment where their
        // saved spots are re-checked for collisions instead of being trusted blindly.
        bool metricsMoved;
        // 1.6.14: a hand-placed layout stores pixels from the desktop it was arranged on. On a
        // smaller screen some of those spots fall outside the work area, and clamping them
        // back inside is what makes two cards overlap. When that happens this flag goes false
        // for the session and the adaptive rails take over; the stored spots stay untouched,
        // so a return to the big screen restores the arrangement.
        bool handUsable = true;
        readonly List<CardLayout> cards = new List<CardLayout>();
        readonly List<ActionHit> actionHits = new List<ActionHit>();
        readonly Dictionary<string, WidgetCardWindow> cardWindows =
            new Dictionary<string, WidgetCardWindow>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, List<ActionHit>> cardActionHits =
            new Dictionary<string, List<ActionHit>>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, DateTime> lastCardTick =
            new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        // Wall-clock second last painted on the clock card. The board ticks four times a
        // second and paints the clock once the displayed second actually changes, so the
        // seconds can never freeze for 30 s or show two identical values.
        long lastClockSecond = -1;
        int lastGithubRevision = -1;
        readonly Dictionary<int, int> shelfPages = new Dictionary<int, int>();
        // Tiles that fitted on one page at the last paint, per shelf. A resize changes this
        // number, which means the stored page index now points at a different slice of the
        // list; DrawShelf resets to the first page when it changes.
        readonly Dictionary<int, int> shelfPageFit = new Dictionary<int, int>();
        // Last painted page count per shelf (1.0.1), used to clamp pager actions and
        // wheel paging in the same frame the card was laid out.
        Dictionary<int, int> shelfPageCount = new Dictionary<int, int>();
        float scale = 1.00f;
        // Body units that actually survive the header clip on the current card. The card is
        // laid out in 310-unit design space, but a small card clips the body much earlier;
        // clock faces size themselves against this so nothing gets cut off.
        float bodyVisibleUnits = 252f;
        // The system-actions card is one flat tool strip, always in the same shape: a memory dial and a row of
        // icon buttons. Nothing folds away and nothing has to be hovered first, so there is no expanded state.
        int hoverAction = -1;
        bool actionDown;
        int actionDownId = -1;
        CardLayout pressedCard;
        Point pressPoint;
        RectangleF pressRect;
        bool dragging;
        CardLayout dragCard;
        bool resizing;
        CardLayout resizeCard;
        RectangleF resizeStartRect;
        bool wasDown;
        bool wasRightDown;
        internal string ActiveCardId = "";
        internal Point MenuAnchor = Point.Empty;
        internal bool HasMenuAnchor;
        internal Rectangle LastActionRect = Rectangle.Empty;
        internal bool HasActionRect;

        internal void PrepareCardAction(string id, Point anchor)
        {
            PrepareCardAction(id, anchor, Rectangle.Empty);
        }

        internal void PrepareCardAction(string id, Point anchor, Rectangle actionRect)
        {
            ActiveCardId = id;
            MenuAnchor = anchor;
            HasMenuAnchor = true;
            LastActionRect = actionRect;
            HasActionRect = actionRect.Width > 0 && actionRect.Height > 0;
        }

        // Temporarily open any editor or confirmation as a child of the card that
        // triggered it, so the popup stays in the desktop layer instead of floating
        // above normal application windows.
        internal IWin32Window ActiveCardOwner()
        {
            WidgetCardWindow window;
            if (!string.IsNullOrEmpty(ActiveCardId) &&
                cardWindows.TryGetValue(ActiveCardId, out window) &&
                window != null && !window.IsDisposed)
            {
                return window;
            }
            return null;
        }

        internal RectangleF ActionRectInCard(string cardId, int actionId)
        {
            List<ActionHit> hits;
            if (!cardActionHits.TryGetValue(cardId, out hits)) return RectangleF.Empty;
            for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Id == actionId) return hits[i].Rect;
            return RectangleF.Empty;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativePoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out NativePoint point);

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        static extern IntPtr WindowFromPoint(NativePoint point);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern int GetClassName(IntPtr handle, StringBuilder name, int count);

        internal static int ClockDelay(int ms){
            int left=1000-ms;
            return left>275?250:Math.Max(16,left+2);
        }

        public WidgetBoard()
            : base(true)
        {
            timer = new Timer();
            // Keep status checks responsive while aiming the last tick at the next second.
            timer.Interval = 250;

            timer.Tick += delegate
            {
                SystemActions.Watch(delegate { RenderTick(); });
                RenderTick();
                TuneDesktopShelf();
                int next=ClockDelay(DateTime.Now.Millisecond);
                if(timer.Interval!=next)timer.Interval=next;
            };

            clickTimer = new Timer();
            clickTimer.Interval = 40;
            clickTimer.Tick += delegate { PollActions(); };

            // Shelves are normal cards now, so the board itself accepts Explorer
            // file drops. The cursor determines which shelf card receives the files.
            AllowDrop = true;
            DragEnter += BoardDragEnter;
            DragOver += BoardDragOver;
            DragDrop += BoardDragDrop;
        }


        public void Reposition()
        {
            if (IsDisposed) return;
            Rebuild();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeCardWindows();
                try { timer.Stop(); timer.Dispose(); } catch { }
                try { clickTimer.Stop(); clickTimer.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.SetOwnerDesktop(Handle);
            Native.LowerToBottom(Handle);
            Rebuild();
        }

        protected override void OnDpiReady()
        {
            Rebuild();
        }

        bool resumingCards;
        internal long ResumeShowMs,ResumePaintMs,ResumeBoardMs;
        readonly Stopwatch resumeClock=new Stopwatch();
        internal bool CanRestoreFrames(){
            if(IsDisposed || Visible || !IsHandleCreated || !Config.IndependentCards ||
                cardWindows.Count==0 || !Config.VisibleIds().SetEquals(cardWindows.Keys) ||
                Math.Abs(DpiScale-Native.GetDpiScale(Handle))>.001f)return false;
            foreach(var w in cardWindows.Values){
                if(w.IsDisposed || !w.IsHandleCreated || w.Canvas==null ||
                    w.Canvas.Size!=w.Size || !Bounds.Contains(w.Bounds))return false;
            }
            return true;
        }
        internal void ResumeCards()
        {
            if (Visible || IsDisposed || VineDock.GameMode.On) return;
            // A settled layout pass will refresh static cards and their backdrops.
            // Reuse only existing layered surfaces in the meantime.
            resumingCards = Config.IndependentCards && cardWindows.Count > 0;
            ResumeShowMs=ResumePaintMs=ResumeBoardMs=0;
            resumeClock.Restart();
            try { Show(); }
            finally {
                resumeClock.Stop();
                ResumeBoardMs=Math.Max(0,resumeClock.ElapsedMilliseconds-ResumeShowMs-ResumePaintMs);
                resumingCards=false;
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible)
            {
                timer.Start();
                clickTimer.Enabled=!Config.IndependentCards;
                Native.SetOwnerDesktop(Handle);
                Native.LowerToBottom(Handle);
                ShowCardWindows(true);
                if (!Config.IndependentCards) Render();
            }
            else
            {
                timer.Stop();
                clickTimer.Stop();
                ShowCardWindows(false);
                VineDock.ShelfPanel.HideWidgets();
            }
        }

        public void Rebuild()
        {
            // Layout is retried on resume. Do not clear the live card list or
            // save positions against temporary in-game display dimensions.
            if (VineDock.GameMode.On) return;
            // Independent windows handle input directly, without board polling.
            clickTimer.Enabled=Visible && !Config.IndependentCards;
            // 1.3.131: shelves are ordinary cards painted by this board. Hide any
            // legacy ShelfPanel windows left over from an older running build.
            try { VineDock.ShelfPanel.HideWidgets(); } catch { }
            cards.Clear();
            actionHits.Clear();
            hoverAction = -1;
            HashSet<string> ids = Config.VisibleIds();
            // Follow the saved draw order. Hidden cards keep a saved placement too, so
            // re-enabling one does not move cards the user has already arranged.
            List<string> order = Config.OrderIds();
            for (int i = 0; i < order.Count; i++)
            {
                WidgetDef def = Catalog.ById(order[i]);
                if (def != null && ids.Contains(def.Id)) cards.Add(new CardLayout { Def = def });
            }

            if (cards.Count == 0)
            {
                DisposeCardWindows();
                Hide();
                return;
            }

            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            // The menu bar is a pure overlay and no longer changes the desktop work area.
            // Keep the widget board below it explicitly, otherwise the top row of cards
            // would sit under the bar when the work area starts at y=0.
            int barTop = VineDock.TopBar.BarHeight;
            if (work.Top < barTop)
            {
                work.Y = barTop;
                work.Height = Math.Max(100, work.Height - barTop);
            }
            // A display-mode change can also change the window DPI; refresh it here so
            // the logical canvas and the user's scale never mix old and new DPI values.
            RefreshDpiScale();
            // 100% DPI is the design canvas. The grid is never enlarged or shrunk from the
            // monitor's pixel width/height; DPI is applied once by `unit` below. A smaller
            // working area only clamps card placement (FindPlacement), never font size.
            float dpi = Math.Max(0.01f, DpiScale);
            // Assign the field, not a local: SyncCardWindows/mouse mapping/resize all read
            // this field, and a shadowed local left them stuck at 1.00 (slider did nothing).
            scale = Config.Scale;
            if (scale < 0.35f) scale = 0.35f;
            if (scale > 4.00f) scale = 4.00f;

            // The layered board covers the whole work area, but its window region only
            // contains the cards. This removes the old "invisible canvas" clipping: a card
            // can be dragged anywhere on the desktop without its bounds cutting the card.
            float unit = Math.Max(0.01f, scale * DpiScale);
            float logicalWidth = work.Width / unit;
            float logicalHeight = work.Height / unit;
            float cardZoom = CardZoomFor(dpi);
            string metrics = work.Width + "x" + work.Height + "@" +
                dpi.ToString("0.00", CultureInfo.InvariantCulture) + "@" +
                scale.ToString("0.000", CultureInfo.InvariantCulture) + "@" +
                cardZoom.ToString("0.00", CultureInfo.InvariantCulture);
            string lastMetrics = Config.Get("widgets-metrics", "");
            if (Config.IndependentCards && lastMetrics.Length > 0 && lastMetrics != metrics)
            {
                // Keep the user's hand-placed coordinates across restarts and DPI
                // changes. Out-of-screen cards are clamped below; do not silently
                // re-pack the whole desktop just because the display scale changed.
                Config.Set("widgets-metrics", metrics);
                Config.Log("WIDGET display metrics changed, keeping card positions: " + lastMetrics + " -> " + metrics);
                metricsMoved = true;
            }
            else if (string.IsNullOrEmpty(lastMetrics))
            {
                Config.Set("widgets-metrics", metrics);
            }
            Config.Log("WIDGET metrics screen=" + work.Width + "x" + work.Height +
                " dpi=" + dpi.ToString("0.00", CultureInfo.InvariantCulture) +
                " scale=" + scale.ToString("0.000", CultureInfo.InvariantCulture) +
                " zoom=" + cardZoom.ToString("0.00", CultureInfo.InvariantCulture));

            List<RectangleF> placed = new List<RectangleF>();
            // 1.9.13: a fresh layout is one column on the left edge. Clock, calendar and the
            // two shelves stack in order, so every resolution reads as the same dashboard.
            float[] widths = new float[cards.Count];
            bool[] isShelf = new bool[cards.Count];
            for (int i = 0; i < cards.Count; i++)
            {
                Config.WidgetPlacement pp = Config.Placement(cards[i].Def.Id);
                cards[i].Cols = Math.Max(1, Math.Min(Config.MaxUnits, pp.Cols));
                cards[i].Rows = Math.Max(1, Math.Min(Config.MaxUnits, pp.Rows));
                widths[i] = cards[i].Cols * GridUnitX - GridGap;
                isShelf[i] = cards[i].Def.Id.StartsWith("shelf-", StringComparison.Ordinal);
            }
            float leftX = GridOriginX;
            float[] heights = new float[cards.Count];
            float[] visW = new float[cards.Count];
            float[] visH = new float[cards.Count];
            bool[] hand = new bool[cards.Count];
            List<int> leftRail = new List<int>();
            for (int i = 0; i < cards.Count; i++)
            {
                CardLayout c0 = cards[i];
                heights[i] = c0.Rows * GridUnitY - GridGap;
                // 1.6.13: the rail step must use the size the card is actually shown at.
                // A hand-resized card used to keep its grid height while its window grew,
                // so the next card on the same rail was stacked under a phantom edge and
                // the two overlapped once the saved size was larger than the grid slot.
                // Saved sizes are 100%-DPI pixels; this canvas is logical (work / scale / dpi).
                SizeF saved = Config.CardSize(c0.Def.Id, SizeF.Empty);
                if (saved.Width > 0f && saved.Height > 0f)
                {
                    widths[i] = saved.Width / dpi;
                    // 1.6.16: a shelf takes its width from the same saved size as every other
                    // card, so one factor shrinks the whole set. Reading its width from the
                    // grid slot instead (5 columns = 346 logical) left the right rail at half
                    // the width of the left one once a smaller desktop scaled everything down.
                    // Its height still comes from the shelf plan below, which is what the
                    // card really needs for the items it holds.
                    if (!ShelfKind(c0.Def.Kind)) heights[i] = saved.Height / dpi;
                }
                if (ShelfKind(c0.Def.Kind))
                {
                    // Same rule as the independent-card path: the visible card is exactly as
                    // tall as the shelf needs, never taller. 「常用文档」 also carries the three
                    // Desktop groups, so the plan decides the height.
                    int count = VineDock.ShelfPanel.WidgetItems(ShelfIndex(c0.Def)).Count;
                    float planned = PlanShelfForCard(c0.Def, count, widths[i]).Height;
                    if (planned > 0) heights[i] = planned;
                }
                visW[i] = widths[i] * cardZoom;
                visH[i] = heights[i] * cardZoom;
                hand[i] = Config.FreeLayout && Config.Get("card-pos-" + c0.Def.Id, "").Length > 0;
                if (hand[i]) continue;
                // 1.9.13: one column for every card. Shelves used to be pushed to a right
                // rail, which is what produced the 3+2 composition this build retires.
                leftRail.Add(i);
            }

            // 1.6.14: the saved spots are pixels from the desktop they were placed on. On a
            // smaller screen a card can sit past the right or bottom edge, and the clamp that
            // pulls it back inside is exactly what makes two cards overlap. Check that once
            // here: if any saved spot no longer fits this canvas, the hand layout is put aside
            // for the session and the adaptive rails lay the cards out instead. Nothing is
            // written back, so going back to the larger screen restores the same arrangement.
            handUsable = true;
            if (Config.FreeLayout && leftRail.Count < cards.Count)
            {
                // 1.9.15: saved spots and saved sizes are 4K design pixels, and the renderer
                // shows every card at (value * ui). Comparing a raw 4K spot against a 2K
                // working area therefore reported "does not fit" on every smaller screen and
                // fell back to the adaptive rails, which is exactly why the 2K/1K desktop
                // stopped matching the 4K composition. Both sides are converted the same way
                // the renderer converts them, so the check only fires when a spot really is
                // off screen after scaling.
                float ui = Config.UiScale();
                for (int i = 0; i < cards.Count && handUsable; i++)
                {
                    if (!hand[i]) continue;
                    Point pos = Config.CardPosition(cards[i].Def.Id, Point.Empty);
                    if (pos.X == 0 && pos.Y == 0) continue;
                    SizeF savedSz = Config.CardSize(cards[i].Def.Id, SizeF.Empty);
                    float cw = savedSz.Width > 0f ? savedSz.Width * scale * ui : visW[i] * unit;
                    float ch = savedSz.Height > 0f ? savedSz.Height * scale * ui : visH[i] * unit;
                    float px = pos.X * ui;
                    float py = pos.Y * ui;
                    if (px + cw > work.Right + 8 || py + ch > work.Bottom + 8 ||
                        px < work.Left - 8 || py < work.Top - 8)
                    {
                        handUsable = false;
                    }
                }
                if (!handUsable)
                {
                    Config.Log("WIDGET hand layout does not fit " +
                        logicalWidth.ToString("0") + "x" + logicalHeight.ToString("0") +
                        ", using adaptive rails");
                    for (int i = 0; i < cards.Count; i++) hand[i] = false;
                    leftRail.Clear();
                    for (int i = 0; i < cards.Count; i++) leftRail.Add(i);
                }
            }

            // 1.9.13: a short desktop no longer folds or rebalances anything. The column
            // keeps its order and every card shrinks by the same factor until the stack fits.
            float availW = logicalWidth - GridOriginX * 2f;
            float availH = logicalHeight - GridOriginY - 14f;
            if (availW > 1f && availH > 1f && leftRail.Count > 0)
            {
                float wide = 0f;
                float tall = 0f;
                for (int r = 0; r < leftRail.Count; r++)
                {
                    int i = leftRail[r];
                    if (visW[i] > wide) wide = visW[i];
                    tall += visH[i];
                }
                // Inter-card gaps are fixed pixels, so they are reserved before the scale is
                // applied instead of shrinking with the cards; otherwise a short desktop
                // overshoots the canvas by the total gap length.
                float gaps = Math.Max(0, leftRail.Count - 1) * GridGap * 2f;
                float fit = LayoutFit.Scale(wide, tall, availW, availH - gaps);
                if (fit < 0.999f)
                {
                    lastFit = fit;
                    // 1.6.16: a shelf's title row stays 58 px, so only the list below it is
                    // multiplied by the fit. Using the same factor on the whole card is what
                    // shorted the body by one header per shelf and clipped the last group.
                    float headLogical = HeaderH / Math.Max(0.01f, dpi);
                    for (int r = 0; r < leftRail.Count; r++)
                    {
                        int i = leftRail[r];
                        widths[i] *= fit;
                        if (isShelf[i]) { heights[i] = headLogical + (heights[i] - headLogical) * fit; }
                        else heights[i] *= fit;
                        visW[i] *= fit; visH[i] *= fit;
                        if (isShelf[i]) visH[i] = headLogical + (visH[i] / fit - headLogical) * fit;
                    }
                    Config.Log("WIDGET fit " + fit.ToString("0.000", CultureInfo.InvariantCulture) +
                        " canvas=" + logicalWidth.ToString("0") + "x" + logicalHeight.ToString("0") +
                        " body=" + tall.ToString("0") + " wide=" + wide.ToString("0") +
                        " column=" + leftRail.Count);
                }
                else
                {
                    lastFit = 1f;
                }
            }
            else
            {
                // 1.6.18: hand-placed cards never enter the fit pass, so the ratio left over
                // from a smaller screen used to survive the trip back to a full-size desktop
                // and shrink the shelves' type to 62%. Nothing is being fitted here.
                lastFit = 1f;
            }

            List<RectangleF> occupied = new List<RectangleF>();
            for (int i = 0; i < cards.Count; i++)
            {
                if (!hand[i]) continue;
                CardLayout card = cards[i];
                Config.WidgetPlacement p = Config.Placement(card.Def.Id);
                float w = widths[i], h = heights[i];
                float maxCol = Math.Max(0f, (logicalWidth - GridOriginX - w) / GridUnitX);
                float maxRow = Math.Max(0f, (logicalHeight - GridOriginY - h) / GridUnitY);
                card.Col = Math.Max(0, Math.Min((int)Math.Floor(maxCol), Math.Max(0, p.Col)));
                card.Row = Math.Max(0, Math.Min((int)Math.Floor(maxRow), Math.Max(0, p.Row)));
                card.Zoom = cardZoom;
                card.Rect = new RectangleF(GridOriginX + card.Col * GridUnitX,
                    GridOriginY + card.Row * GridUnitY, w, h);
                card.Hit = new RectangleF(card.Rect.X + (w - visW[i]) / 2f,
                    card.Rect.Y + (h - visH[i]) / 2f, visW[i], visH[i]);
                occupied.Add(card.Hit);
            }

            if (cards.Count > 6)
            {
                // Dense mode: every visible widget must stay on screen. Five columns,
                // three per column when possible; shrink uniformly if the desktop is narrow.
                int cols = 5;
                float avail = logicalWidth - GridOriginX * 2f;
                float maxVW = 0f;
                for (int i = 0; i < cards.Count; i++) if (!hand[i] && visW[i] > maxVW) maxVW = visW[i];
                if (maxVW <= 0f) maxVW = 1f;
                float gap2 = GridGap * 2f;
                float dense = (avail - gap2 * (cols - 1)) / (cols * maxVW);
                if (dense > 1f) dense = 1f;
                if (dense < 0.45f) dense = 0.45f;
                float colStep = maxVW * dense + gap2;
                int gridRows = (cards.Count + cols - 1) / cols;
                float gy = GridOriginY;
                for (int r = 0; r < gridRows; r++)
                {
                    float rowH = 0f;
                    for (int c = 0; c < cols; c++)
                    {
                        int idx = r * cols + c;
                        if (idx >= cards.Count) break;
                        float sh = visH[idx] * dense;
                        if (sh > rowH) rowH = sh;
                    }
                    for (int c = 0; c < cols; c++)
                    {
                        int idx = r * cols + c;
                        if (idx >= cards.Count) break;
                        PlaceAuto(cards[idx], GridOriginX + c * colStep, gy,
                            widths[idx] * dense, heights[idx] * dense,
                            visW[idx] * dense, visH[idx] * dense, cardZoom * dense);
                    }
                    gy += rowH + gap2;
                }
            }
            else
            {
            // 1.9.13: one column, each card stacked on the previous one. Sharing row heights
            // would leave a hole under a short card, so the step is the card's own height.
            float yLeft = GridOriginY;
            for (int r = 0; r < leftRail.Count; r++)
            {
                int li = leftRail[r];
                float ay = AvoidY(leftX, yLeft, visW[li], visH[li], occupied);
                PlaceAuto(cards[li], leftX, ay, widths[li], heights[li], visW[li], visH[li], cardZoom);
                occupied.Add(cards[li].Hit);
                yLeft = ay + visH[li] + GridGap * 2f;
            }
            }

            if (VineDock.GameMode.On) return;
            Bounds = work;
            if (!Visible) Show();
            Native.SetOwnerDesktop(Handle);
            Native.LowerToBottom(Handle);
            SyncCardWindows();
            UpdateWindowRegion(false);
            // A rebuild can happen while dragging (e.g. metrics refresh); keep the drag state valid.
            if (dragCard != null && !cards.Contains(dragCard)) { dragCard = null; pressedCard = null; dragging = false; }
            if (resizeCard != null && !cards.Contains(resizeCard)) { resizeCard = null; resizing = false; }
            Render();
        }

        float AvoidY(float x, float y, float vw, float vh, List<RectangleF> occupied)
        {
            if (occupied == null || occupied.Count == 0) return y;
            float tryY = y;
            for (int guard = 0; guard < 24; guard++)
            {
                bool hit = false;
                RectangleF probe = new RectangleF(x, tryY, vw, vh);
                for (int i = 0; i < occupied.Count; i++)
                {
                    if (!probe.IntersectsWith(occupied[i])) continue;
                    tryY = occupied[i].Bottom + GridGap * 2f;
                    hit = true;
                    break;
                }
                if (!hit) return tryY;
            }
            return tryY;
        }

        void PlaceAuto(CardLayout card, float x, float y, float w, float h, float vw, float vh, float zoom)
        {
            card.Zoom = 1f;
            card.Col = 0;
            card.Row = (int)Math.Round((y - GridOriginY) / GridUnitY);
            // The slot itself is the card. No whole-card zoom transform is applied, so a
            // slot can never hang off-screen or bleed into the neighbouring column; the
            // body is fitted inside the slot and the header stays fixed-size.
            card.Rect = new RectangleF(x, y, vw, vh);
            card.Hit = card.Rect;
        }

        static void FindPlacement(int desiredCol, int desiredRow, float w, float h,
            float maxCol, float maxRow, List<RectangleF> placed, out int col, out int row)
        {
            int maxC = Math.Max(0, (int)Math.Floor(maxCol));
            int maxR = Math.Max(0, (int)Math.Floor(maxRow));
            col = Math.Max(0, Math.Min(maxC, desiredCol));
            row = Math.Max(0, Math.Min(maxR, desiredRow));
            double best = double.MaxValue;
            int bestCol = -1, bestRow = -1;
            for (int r = 0; r <= maxR; r++)
            {
                for (int c = 0; c <= maxC; c++)
                {
                    RectangleF candidate = new RectangleF(GridOriginX + c * GridUnitX,
                        GridOriginY + r * GridUnitY, w, h);
                    bool overlap = false;
                    for (int i = 0; i < placed.Count; i++)
                    {
                        if (candidate.IntersectsWith(placed[i])) { overlap = true; break; }
                    }
                    if (overlap) continue;
                    double dx = c - desiredCol;
                    double dy = r - desiredRow;
                    double distance = dx * dx + dy * dy;
                    if (distance < best)
                    {
                        best = distance;
                        bestCol = c;
                        bestRow = r;
                    }
                }
            }
            if (bestCol >= 0)
            {
                col = bestCol;
                row = bestRow;
            }
        }

        void UpdateWindowRegion(bool full)
        {
            if (!IsHandleCreated) return;
            Region next;
            if (full)
            {
                next = new Region(ClientRectangle);
            }
            else
            {
                next = new Region();
                // In independent-window mode the controller board must not paint or
                // hit-test the desktop. Every visible card owns its own window.
                if (Config.IndependentCards) next.MakeEmpty();
                else if (cards.Count == 0) next.MakeEmpty();
            }
            if (!Config.IndependentCards)
            {
                float factor = scale * DpiScale;
                for (int i = 0; i < cards.Count; i++)
                {
                    RectangleF r = cards[i].Rect;
                    Rectangle pixel = Rectangle.FromLTRB(
                        (int)Math.Floor(r.Left * factor),
                        (int)Math.Floor(r.Top * factor),
                        (int)Math.Ceiling(r.Right * factor),
                        (int)Math.Ceiling(r.Bottom * factor));
                    next.Union(pixel);
                }
            }
            Region old = Region;
            Region = next;
            if (old != null) old.Dispose();
        }

        // Horizontal window span available for desktop icons: after the widget column, so
        // icons are never dropped underneath a card. A shelf only narrows the span when it
        // really sits on the right half — in the 1.9.13 single-column layout all cards are
        // on the left edge, and treating them as a right-side shelf collapsed the span to
        // zero and pushed every icon into the first column.
        public void DesktopIconSpan(out int left, out int right)
        {
            left = Bounds.Left;
            right = Bounds.Right;
            float unit = Math.Max(0.01f, scale * DpiScale);
            int mid = Bounds.Left + Bounds.Width / 2;
            bool foundLeft = false;
            // 1.9.21: 优先用卡片窗口的真实屏幕矩形。card.Rect × unit 在"组件大小"不是
            // 100% 时会算出 1251 这种远大于卡片实际右边缘(≈603)的边界，图标网格因此被推偏。
            bool fromWindows = false;
            if (cardWindows != null && cardWindows.Count > 0)
            {
                foreach (System.Collections.Generic.KeyValuePair<string, WidgetCardWindow> pair in cardWindows)
                {
                    WidgetCardWindow w = pair.Value;
                    if (w == null || w.IsDisposed) continue;
                    Rectangle b;
                    try
                    {
                        if (!w.Visible) continue;
                        b = w.Bounds;
                    }
                    catch { continue; }
                    if (b.Width < 40 || b.Height < 40) continue;
                    if (b.Left > mid) right = Math.Min(right, b.Left);
                    else { left = Math.Max(left, b.Right); foundLeft = true; }
                    fromWindows = true;
                }
            }
            if (!fromWindows)
            {
                for (int i = 0; i < cards.Count; i++)
                {
                    CardLayout card = cards[i];
                    int cardLeft = Bounds.X + (int)Math.Round(card.Rect.Left * unit);
                    int cardRight = Bounds.X + (int)Math.Round(card.Rect.Right * unit);
                    if (cardLeft > mid)
                    {
                        right = Math.Min(right, cardLeft);
                    }
                    else
                    {
                        left = Math.Max(left, cardRight);
                        foundLeft = true;
                    }
                }
            }
            if (!foundLeft) left = Bounds.Left + (int)Math.Round(GridOriginX * unit);
        }

        // ShelfPanel reports a user move/resize here. Snap the window back into the same
        // grid the other cards use and persist that placement.
        internal void SyncShelfBounds(int index, Rectangle screenBounds)
        {
            string id = index == 1 ? Config.ShelfDocsId : Config.ShelfWorkId;
            float unit = Math.Max(0.01f, scale * DpiScale);
            // The live shelf window is the visible (already zoomed) card. Recover the
            // full grid slot before deriving columns/rows, otherwise every drag would
            // turn 5x4 into 4x3, then 3x2, because the zoom is applied again each time.
            CardLayout card = null;
            for (int i = 0; i < cards.Count; i++)
                if (string.Equals(cards[i].Def.Id, id, StringComparison.OrdinalIgnoreCase)) { card = cards[i]; break; }
            float zoom = card != null && card.Zoom > 0.01f ? card.Zoom : 1f;
            float fullW = screenBounds.Width / zoom;
            float fullH = screenBounds.Height / zoom;
            float fullX = screenBounds.X - (fullW - screenBounds.Width) / 2f;
            float fullY = screenBounds.Y - (fullH - screenBounds.Height) / 2f;
            float x = (fullX - Bounds.X) / unit;
            float y = (fullY - Bounds.Y) / unit;
            int cols = (int)Math.Round((fullW / unit + GridGap) / GridUnitX);
            int rows = (int)Math.Round((fullH / unit + GridGap) / GridUnitY);
            cols = Math.Max(1, Math.Min(Config.MaxUnits, cols));
            rows = Math.Max(1, Math.Min(Config.MaxUnits, rows));
            int col = Math.Max(0, (int)Math.Round((x - GridOriginX) / GridUnitX));
            int row = Math.Max(0, (int)Math.Round((y - GridOriginY) / GridUnitY));
            Config.SetPlacement(id, new Config.WidgetPlacement(col, row, cols, rows));
            Rebuild();
        }

    }
}
