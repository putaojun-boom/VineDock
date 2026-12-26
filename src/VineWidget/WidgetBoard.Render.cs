// WidgetBoard — Render part.
// Split out of WidgetBoard.cs. Same class, same members, no logic changes.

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
    partial class WidgetBoard : LayeredForm
    {
        protected override void Draw(Graphics g, float width, float height)
        {
            if (Config.IndependentCards) return;
            g.ScaleTransform(scale, scale);
            actionHits.Clear();
            ThemePalette theme = Themes.Get(VineDock.VineWidgetTheme.CurrentWidgetTheme());
            DateTime now = DateTime.Now;
            for (int i = 0; i < cards.Count; i++)
            {
                DrawCard(g, cards[i], theme, now);
            }
        }

        public override void Render()
        {
            if (Config.IndependentCards)
            {
                if (!IsHandleCreated || !Visible) return;
                foreach (WidgetCardWindow window in cardWindows.Values)
                {
                    try { if (window.Visible) window.Render(); } catch { }
                }
                return;
            }
            base.Render();
        }

        // Per-second refresh. Shelf cards only need a repaint when their items,
        // hover state or size change; repainting them here every second was the
        // main reason a full shelf made the desktop feel sluggish.
        internal static bool SeedCardPosition(bool free,bool usable,bool placed)
        {
            return free && usable && !placed;
        }

        int lastGithubWait;
        bool GithubChanged()
        {
            int wait=GithubHot.WaitSeconds(Config.GithubRank);
            if(wait==lastGithubWait && GithubHot.Revision==lastGithubRevision) return false;
            lastGithubWait=wait;
            return true;
        }
        public void RenderTick()
        {
            bool metadataChanged=ShelfMetadata.ConsumeChanges();
            if (!Config.IndependentCards)
            {
                base.Render();
                return;
            }
            if (!IsHandleCreated || !Visible) return;
            DateTime now = DateTime.Now;
            foreach (WidgetCardWindow window in cardWindows.Values)
            {
                try
                {
                    if (!window.Visible) continue;
                    string id = window.WidgetId;
                    // Only the running countdown needs a one-second card repaint. The
                    // calendar is effectively static and can wait much longer.
                    double interval = 30;
                    if(metadataChanged && (id==Config.ShelfWorkId || id==Config.ShelfDocsId))interval=0;
                    else if (id == "clock")
                    {
                        // Paint exactly once per wall-clock second: the timer ticks at
                        // 250 ms, and only the first tick carrying a new second repaints.
                        // This also keeps the minute exact when seconds are hidden.
                        long second=now.Ticks/TimeSpan.TicksPerSecond;
                        if (second == lastClockSecond) continue;
                        lastClockSecond = second;
                        interval = 0;
                    }
                    else if (id == "github-hot" && GithubChanged())
                    {
                        // A background search finished (or started): repaint right away
                        // instead of waiting for the 30 s slow tick.
                        lastGithubRevision = GithubHot.Revision;
                        interval = 0;
                    }
                    DateTime last;
                    if (lastCardTick.TryGetValue(id, out last) &&
                        (now - last).TotalSeconds < interval) continue;
                    lastCardTick[id] = now;
                    if(id=="clock") window.TickClock(now);
                    else window.Render();
                }
                catch { }
            }
        }

        // The wallpaper behind the card that is being painted. A card window owns its own
        // capture and hands it in here, so two cards can never borrow each other's backdrop.
        internal void RefreshTone(){
            foreach(var window in new List<WidgetCardWindow>(cardWindows.Values))
                if(!window.IsDisposed && window.Visible)window.Render();
        }
        Bitmap cardBackdrop;
        Bitmap cardSharp;

        // Draws one card into a card-owned layered window. The card keeps the same
        // header/body renderer as the original board, but its coordinates start at 0,0
        // and its action hits are cached per widget id.
        public void DrawCardTo(Graphics g, string id, float width, float height, bool showPin,
            Bitmap backdrop, Bitmap sharp)
        {
            WidgetDef def = Catalog.ById(id);
            if (def == null || width < 1f || height < 1f) return;
            Bitmap previousBackdrop = cardBackdrop;
            Bitmap previousSharp = cardSharp;
            cardBackdrop = backdrop;
            cardSharp = sharp;
            try
            {
                actionHits.Clear();
                CardLayout card = new CardLayout();
                card.Def = def;
                card.Rect = new RectangleF(0f, 0f, width, height);
                card.Hit = card.Rect;
                card.Zoom = 1f;
                DrawCard(g, card, Themes.Get(VineDock.VineWidgetTheme.CurrentWidgetTheme()), DateTime.Now, showPin);

                List<ActionHit> hits = new List<ActionHit>();
                for (int i = 0; i < actionHits.Count; i++)
                    hits.Add(new ActionHit { Id = actionHits[i].Id, Rect = actionHits[i].Rect });
                cardActionHits[id] = hits;
            }
            finally
            {
                cardBackdrop = previousBackdrop;
                cardSharp = previousSharp;
            }
        }

        internal List<Rectangle> VisibleCardBounds(string exceptId)
        {
            List<Rectangle> list = new List<Rectangle>();
            foreach (KeyValuePair<string, WidgetCardWindow> pair in cardWindows)
            {
                if (String.Equals(pair.Key, exceptId, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if (pair.Value.Visible) list.Add(pair.Value.Bounds);
                }
                catch { }
            }
            return list;
        }

        public int ActionAtLocalPoint(string id, Point point)
        {
            List<ActionHit> hits;
            if (!cardActionHits.TryGetValue(id, out hits)) return -1;
            // Later hits are painted on top (for example the shelf remove x), so
            // scan backwards to let the topmost affordance win.
            for (int i = hits.Count - 1; i >= 0; i--)
            {
                if (hits[i].Rect.Contains(point)) return hits[i].Id;
            }
            return -1;
        }

        public void ActivateAction(int id)
        {
            // Switching to another action must dismiss any inline text field first;
            // the card windows are no-activate, so the editor would otherwise stay
            // on top of the next row.
            SystemActions.CloseInlineEditor();
            InvokeAction(id);
        }

        public void SetHoverAction(int id)
        {
            if (hoverAction == id) return;
            hoverAction = id;
            Render();
        }

        public void DropShelfFiles(string id, string[] paths)
        {
            if (paths == null || paths.Length == 0) return;
            if (string.Equals(id, Config.ShelfWorkId, StringComparison.OrdinalIgnoreCase))
                VineDock.ShelfPanel.AddWidgetPaths(0, paths);
            else if (string.Equals(id, Config.ShelfDocsId, StringComparison.OrdinalIgnoreCase))
                VineDock.ShelfPanel.AddWidgetPaths(1, paths);
            else
                return;
            ShelfPageToLast(string.Equals(id, Config.ShelfDocsId, StringComparison.OrdinalIgnoreCase) ? 1 : 0);
            Config.Log("Widget shelf drop " + id + ": " + string.Join("; ", paths));
            Rebuild();
        }

        public void DropShelfItem(int fromShelf, int fromIndex, Point screen)
        {
            int toShelf = fromShelf;
            int toIndex = fromIndex;
            IntPtr under = Native.WindowAt(screen);
            foreach (WidgetCardWindow window in cardWindows.Values)
            {
                if (window.Handle != under) continue;
                bool shelf = window.WidgetId == Config.ShelfWorkId || window.WidgetId == Config.ShelfDocsId;
                if (!shelf) return;
                toShelf = window.WidgetId == Config.ShelfDocsId ? 1 : 0;
                toIndex = ShelfDropIndex(toShelf, window.ShelfLocal(screen));
                break;
            }
            if (toShelf == fromShelf && toIndex == fromIndex) return;
            VineDock.ShelfPanel.MoveWidgetItem(fromShelf, fromIndex, toShelf, toIndex);
            Config.Log("Widget shelf move " + fromShelf + ":" + fromIndex + " -> " + toShelf + ":" + toIndex);
            Rebuild();
        }

        int ShelfDropIndex(int shelf, Point local)
        {
            string id = shelf == 1 ? Config.ShelfDocsId : Config.ShelfWorkId;
            List<ActionHit> hits;
            if (!cardActionHits.TryGetValue(id, out hits)) return VineDock.ShelfPanel.WidgetCount(shelf);
            int count = VineDock.ShelfPanel.WidgetCount(shelf);
            int best = count;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < hits.Count; i++)
            {
                int start = ShelfItemBase + shelf * ShelfStride;
                if (hits[i].Id < start || hits[i].Id >= start + ShelfStride) continue;
                int index = hits[i].Id - start;
                if (index < 0 || index >= count) continue;
                if (hits[i].Rect.Contains(local)) return index;
                float dx = local.X - (hits[i].Rect.X + hits[i].Rect.Width / 2f);
                float dy = local.Y - (hits[i].Rect.Y + hits[i].Rect.Height / 2f);
                float distance = dx * dx + dy * dy;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = index;
                }
            }
            return best;
        }

        // A shelf card is sized by its contents, never by the size the user last
        // dragged out of it. The card window asks for this on every resize frame so
        // the frame tracks the item count live instead of keeping a black slab.
        public bool IsShelfCard(string id)
        {
            for (int i = 0; i < cards.Count; i++)
                if (string.Equals(cards[i].Def.Id, id, StringComparison.OrdinalIgnoreCase))
                    return ShelfKind(cards[i].Def.Kind);
            return false;
        }

        // Width of the same shelf card snapped to a whole number of columns, in physical pixels.
        public int ShelfCardWidth(string id, int physicalWidth)
        {
            if (!IsShelfCard(id)) return 0;
            // Both shelves are single-column lists now, so there is no tile grid to snap to:
            // their width stays exactly what the user dragged.
            for (int i = 0; i < cards.Count; i++)
                if (string.Equals(cards[i].Def.Id, id, StringComparison.OrdinalIgnoreCase) &&
                    ShelfKind(cards[i].Def.Kind))
                    return 0;
            float dpi = Math.Max(0.01f, DpiScale);
            int cols = ShelfColsForWidth(physicalWidth / dpi);
            return (int)Math.Round(ShelfExactWidth(cols) * dpi);
        }

        internal static int ShelfHeightPixels(float planned, float dpi, float fit, int workHeight)
        {
            int requested = (int)Math.Round(HeaderH + (planned * dpi - HeaderH) * fit);
            return Math.Min(requested, Math.Max(60, workHeight - 24));
        }

        public int ShelfCardHeight(string id, int physicalWidth)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                CardLayout card = cards[i];
                if (!string.Equals(card.Def.Id, id, StringComparison.OrdinalIgnoreCase)) continue;
                if (!ShelfKind(card.Def.Kind)) return 0;
                int count = VineDock.ShelfPanel.WidgetItems(ShelfIndex(card.Def)).Count;
                if (count <= 0 && ShelfIndex(card.Def) != DocsShelf) return 0;
                float dpi = Math.Max(0.01f, DpiScale);
                float cardWidth = Math.Max(1f, physicalWidth / dpi);
                // 1.6.14: when the fit pass shrank the desktop, the content height has to be
                // scaled too — otherwise the next desktop scan grows the shelf back to its
                // full size and the card hangs off the bottom of the screen.
                float shrink = (!Config.FreeLayout || !handUsable) && lastFit < 0.999f ? lastFit : 1f;
                // 1.6.16: the title row is drawn in screen pixels and never scales, so only
                // the body below it may be multiplied by the fit. Scaling the whole card
                // height left the body short by exactly the header on every shrunken
                // desktop, which is why the last Desktop group was always cut off.
                float planned = PlanShelfForCard(card.Def, count, cardWidth).Height;
                return ShelfHeightPixels(planned, dpi, shrink, Screen.PrimaryScreen.WorkingArea.Height);
            }
            return 0;
        }

        // Shrink a live shelf window back onto its items. Called when a resize ends so
        // the frame and the persisted card-size agree without waiting for a restart.
        // 「常用文档」 mirrors the Desktop, so it must resize itself when the user saves a screenshot
        // or deletes a file — nothing inside VineDock changed, only the folder. The scan is cached
        // for four seconds, so this costs one integer compare per tick until the counts move.
        int deskStamp = -1;
        void TuneDesktopShelf()
        {
            if (!Config.IndependentCards || cards == null) return;
            // Every group takes part, so dropping a .zip on the Desktop grows the card too.
            // Publish on the same thread as hit testing and painting.
            bool changed=DesktopFiles.ApplyPending();
            int stamp = 0;
            for (int g = 0; g < DesktopFiles.GroupCount; g++)
                stamp = stamp * 31 + DesktopFiles.TotalOf(g);
            if (!changed && stamp == deskStamp) return;
            deskStamp = stamp;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].Def.Kind != WidgetKind.ShelfDocs) continue;
                FitShelfCard(cards[i].Def.Id);
                WidgetCardWindow shelf;
                if(changed && cardWindows.TryGetValue(cards[i].Def.Id,out shelf) && !shelf.IsDisposed && shelf.Visible)shelf.Render();
                break;
            }
        }

        bool UseAutoColumn()
        {
            return cards.Count<=6 && (!Config.FreeLayout || cards.TrueForAll(
                c=>Config.Get("card-pos-"+c.Def.Id,"").Length==0));
        }

        public void FitShelfCard(string id)
        {
            WidgetCardWindow window;
            if (!cardWindows.TryGetValue(id, out window) || window.IsDisposed) return;
            if (!IsShelfCard(id)) return;
            int h = ShelfCardHeight(id, window.Width);
            if (h <= 0 || h == window.Height) return;
            // 1.0.1: height changes can now happen from the rows-per-page setting,
            // folding and desktop scans. Run the full sync so automatic columns are
            // packed again and hand-placed cards below the shelf are pushed clear.
            SyncCardWindows();
        }

        // Initial automatic column. The design-space plan can differ from the final
        // window sizes (empty shelves, saved design sizes, monitor scaling).
        internal static Rectangle NextAutoCard(Rectangle card, Rectangle work,List<Rectangle> placed,int gap)
        {
            if(placed.Count==0) return card;
            Rectangle last=placed[placed.Count-1];
            int top=last.Bottom+gap;
            if(top+card.Height<=work.Bottom-8 && last.Left+card.Width<=work.Right-8)
                return new Rectangle(last.Left,top,card.Width,card.Height);
            int right=last.Right;
            foreach(Rectangle item in placed) right=Math.Max(right,item.Right);
            if(right+gap+card.Width<=work.Right-8 && placed[0].Top+card.Height<=work.Bottom-8)
                return new Rectangle(right+gap,placed[0].Top,card.Width,card.Height);
            return card;
        }

        void SyncCardWindows()
        {
            if (!Config.IndependentCards)
            {
                DisposeCardWindows();
                return;
            }

            float factor = Math.Max(0.01f, scale * DpiScale);
            // 1.9.14: 4K is 1.0. Saved sizes and spots are design pixels, so a 2K or 1K
            // desktop renders the same composition smaller instead of keeping 4K cards.
            float ui = Config.UiScale();
            HashSet<string> live = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            List<Rectangle> placedRects = new List<Rectangle>();
            bool autoColumn=UseAutoColumn();
            for (int i = 0; i < cards.Count; i++)
            {
                CardLayout card = cards[i];
                string id = card.Def.Id;
                live.Add(id);
                RectangleF hit = card.Hit.Width > 0f ? card.Hit : card.Rect;
                float dpi = Math.Max(0.01f, DpiScale);
                // The flip clock is a wide 2:1 board. It stays hand-resizable down to a
                // compact 240x120 logical footprint; the pin locks it when the user wants.
                bool compactClock = card.Def.Kind == WidgetKind.Clock;
                bool handPlaced = Config.FreeLayout && handUsable && Config.Get("card-pos-" + id, "").Length > 0;
                // 1.6.13: when the fit pass shrank the rails, the card must keep exactly the
                // size the fit decided. Growing it back to its saved size or to a minimum is
                // what would make it overlap the next card on a small desktop.
                bool shrunk = !handPlaced && lastFit < 0.999f;
                int minWidth = shrunk ? 24 : (int)Math.Round((compactClock ? 240f : Config.MinCardW) * dpi * ui);
                int minHeight = shrunk ? 24 : (int)Math.Round((compactClock ? 120f : Config.MinCardH) * dpi * ui);
                int width = Math.Max(minWidth, (int)Math.Round(hit.Width * factor));
                int height = Math.Max(minHeight, (int)Math.Round(hit.Height * factor));
                int baseWidth = minWidth;
                int baseHeight = minHeight;
                SizeF savedSize = shrunk ? SizeF.Empty : Config.CardSize(id, SizeF.Empty);
                if (savedSize.Width > 0f && savedSize.Height > 0f)
                {
                    // Saved sizes are logical and scale with the global "组件大小"
                    // slider, so enlarging the slider still enlarges a hand-resized card.
                    // Saved sizes are 100%-physical pixels, so the slider scales them
                    // directly; multiplying by DPI again double-scaled on 150% screens.
                    width = (int)Math.Round(savedSize.Width * scale * ui);
                    height = (int)Math.Round(savedSize.Height * scale * ui);
                    width = Math.Max(width, minWidth);
                    height = Math.Max(height, minHeight);
                }
                width = Math.Min(width, Math.Max(80, work.Width - 24));
                if (ShelfKind(card.Def.Kind) && (!shrunk || autoColumn))
                {
                    // Row metrics come from the rendered card width. UiScale has
                    // already been applied to that width and to the saved position.
                    // Reuse the scan/resize path so a relayout cannot shrink the list twice.
                    int contentHeight = ShelfCardHeight(id, width);
                    if (contentHeight > 0) height = contentHeight;
                }
                height = Math.Min(height, Math.Max(60, work.Height - 24));
                Rectangle bounds = new Rectangle(
                    Bounds.X + (int)Math.Round(hit.X * factor),
                    Bounds.Y + (int)Math.Round(hit.Y * factor),
                    width,
                    height);
                // Hand layout restores the saved spot, converted from design pixels to the
                // screen by the same factor the sizes use; arrange mode always takes the grid
                // coordinates computed above, otherwise the saved spots pinned every card
                // and the "排列模式" switch looked dead.
                if (Config.FreeLayout && handUsable && Config.Get("card-pos-" + id, "").Length > 0)
                {
                    Point stored = Config.CardPosition(id, Point.Empty);
                    bounds.Location = new Point(
                        (int)Math.Round(stored.X * ui),
                        (int)Math.Round(stored.Y * ui));
                }
                // Never leave a card stranded outside the primary working area after
                // a monitor or scale change. The user can drag it again afterwards.
                if (bounds.Right < work.Left + 24 || bounds.Left > work.Right - 24 ||
                    bounds.Bottom < work.Top + 24 || bounds.Top > work.Bottom - 24)
                {
                    bounds.Location = new Point(
                        Bounds.X + (int)Math.Round(hit.X * factor),
                        Bounds.Y + (int)Math.Round(hit.Y * factor));
                    Config.Set("card-pos-" + id, "");
                }
                // A column-snapped shelf can be a little wider than the card the user placed;
                // slide it back so the last column is never half off the screen.
                if (bounds.Right > work.Right - 8)
                    bounds.X = Math.Max(work.Left + 8, work.Right - 8 - bounds.Width);
                if (bounds.Bottom > work.Bottom - 8)
                    bounds.Y = Math.Max(work.Top + 8, work.Bottom - 8 - bounds.Height);
                // 1.6.13: the top/left edge needs the same guard; a smaller monitor used to
                // leave cards hanging above the menu bar or off the left bezel.
                if (bounds.Left < work.Left + 8) bounds.X = work.Left + 8;
                if (bounds.Top < work.Top + 8) bounds.Y = work.Top + 8;
                // Saved spots are pixels, so after a monitor or scale change they can land on
                // top of each other. Nudge only the cards that really collide, and only on the
                // pass that follows such a change, so a deliberate overlap the user made is
                // not undone on every launch. The new spot is saved, otherwise the next start
                // would read the old one back and collide again.
                // Only a hand-placed card needs this: a rail card was already laid out by the
                // adaptive pass, and nudging it here is what pushed the shelves into the
                // bottom-left corner on a resolution change.
                if (metricsMoved && handPlaced && placedRects.Count > 0)
                {
                    Rectangle probe = bounds;
                    for (int guard = 0; guard < 24; guard++)
                    {
                        bool clash = false;
                        for (int k = 0; k < placedRects.Count; k++)
                        {
                            if (!probe.IntersectsWith(placedRects[k])) continue;
                            probe.Y = placedRects[k].Bottom + (int)Math.Round(GridGap * 2f * factor);
                            clash = true;
                            break;
                        }
                        if (!clash) break;
                    }
                    if (probe.Y != bounds.Y)
                    {
                        bounds.Y = probe.Y;
                        if (bounds.Bottom > work.Bottom - 8)
                            bounds.Y = Math.Max(work.Top + 8, work.Bottom - 8 - bounds.Height);
                        if (Config.FreeLayout && handUsable) Config.StorePosition(id, bounds.Location);
                        Config.Log("WIDGET de-overlap " + id + " -> " + bounds.X + "," + bounds.Y);
                    }
                }
                if(autoColumn)
                    bounds=NextAutoCard(bounds,work,placedRects,Math.Max(8,(int)Math.Round(GridGap*2f*factor)));
                placedRects.Add(bounds);

                WidgetCardWindow window;
                if (!cardWindows.TryGetValue(id, out window) || window.IsDisposed)
                {
                    window = new WidgetCardWindow(this, card.Def, bounds);
                    window.SetMinimumSize(new Size(baseWidth, baseHeight));
                    cardWindows[id] = window;
                    if (Visible) window.Show();
                    // Round-trip conversion and temporary work-area clamping must not
                    // overwrite an existing hand placement when a card window is created.
                    // Auto-fit positions are transient. A saved coordinate would turn the next
                    // metrics pass into manual layout with larger unscaled card heights.
                    if (!autoColumn && SeedCardPosition(Config.FreeLayout,handUsable,handPlaced))
                        Config.StorePosition(id, bounds.Location);
                }
                else
                {
                    window.SetMinimumSize(new Size(baseWidth, baseHeight));
                    window.Place(bounds);
                    if (Visible && !window.Visible) window.Show();
                }
            }

            List<string> stale = new List<string>();
            foreach (string id in cardWindows.Keys)
                if (!live.Contains(id)) stale.Add(id);
            for (int i = 0; i < stale.Count; i++)
            {
                WidgetCardWindow window;
                if (cardWindows.TryGetValue(stale[i], out window))
                {
                    cardWindows.Remove(stale[i]);
                    try { window.Close(); window.Dispose(); } catch { }
                }
            }
            if (!autoColumn && Config.FreeLayout && handUsable)
                GuardShelfHandOverlap(work, factor);
            metricsMoved = false;
        }

        // 1.0.1: a shelf card is content-sized and can grow when the user raises the
        // rows-per-page setting or unfolds a group. In hand-placed layouts the cards
        // below keep their saved pixels, so without this pass the taller shelf painted
        // over 「工作收纳框」. Shift only the cards below a content-sized shelf and only
        // when they really collide; the shift stays in memory so the saved layout is not
        // rewritten by a mere render, unless the user later drags the card itself.
        void GuardShelfHandOverlap(Rectangle work, float factor)
        {
            int gap = Math.Max(8, (int)Math.Round(GridGap * 2f * factor));
            List<KeyValuePair<string, Rectangle>> items = new List<KeyValuePair<string, Rectangle>>();
            foreach (KeyValuePair<string, WidgetCardWindow> pair in cardWindows)
            {
                if (pair.Value == null || pair.Value.IsDisposed) continue;
                if (Config.Get("card-pos-" + pair.Key, "").Length == 0) continue;
                items.Add(new KeyValuePair<string, Rectangle>(pair.Key, pair.Value.Bounds));
            }
            if (items.Count < 2) return;
            items.Sort(delegate(KeyValuePair<string, Rectangle> a, KeyValuePair<string, Rectangle> b)
            {
                int cmp = a.Value.Top.CompareTo(b.Value.Top);
                return cmp != 0 ? cmp : a.Value.Left.CompareTo(b.Value.Left);
            });
            for (int round = 0; round < 12; round++)
            {
                bool moved = false;
                for (int i = 0; i < items.Count; i++)
                {
                    string aId = items[i].Key;
                    Rectangle a = items[i].Value;
                    if (!IsShelfCard(aId)) continue;
                    // Empty work shelf keeps its saved size; docs and populated shelves
                    // have a content height that can grow past the next card.
                    if (ShelfCardHeight(aId, a.Width) <= 0) continue;
                    for (int j = i + 1; j < items.Count; j++)
                    {
                        Rectangle b = items[j].Value;
                        if (b.Left >= a.Right || b.Right <= a.Left) continue;
                        if (b.Top < a.Top) continue;
                        if (b.Top >= a.Bottom + gap) continue;
                        int wantedTop = a.Bottom + gap;
                        if (wantedTop + b.Height > work.Bottom - 8)
                        {
                            // No room below: converge this shelf's height to the free
                            // gap instead of pushing the next card off the screen.
                            int room = b.Top - gap - a.Top;
                            if (room >= 110 && room < a.Height)
                            {
                                Rectangle shorter = new Rectangle(a.X, a.Top, a.Width, room);
                                WidgetCardWindow aw;
                                if (cardWindows.TryGetValue(aId, out aw) && !aw.IsDisposed) aw.Place(shorter);
                                items[i] = new KeyValuePair<string, Rectangle>(aId, shorter);
                                a = shorter;
                            }
                            continue;
                        }
                        Rectangle movedRect = new Rectangle(b.X, wantedTop, b.Width, b.Height);
                        WidgetCardWindow bw;
                        if (cardWindows.TryGetValue(items[j].Key, out bw) && !bw.IsDisposed) bw.Place(movedRect);
                        items[j] = new KeyValuePair<string, Rectangle>(items[j].Key, movedRect);
                        moved = true;
                    }
                }
                if (!moved) break;
            }
        }

        internal static bool NeedsResumePaint(bool resume, string id, bool reusable)
        {
            return !resume || !reusable || id == "clock";
        }

        void ShowCardWindows(bool show)
        {
            if (!Config.IndependentCards) return;
            foreach (WidgetCardWindow window in cardWindows.Values)
            {
                try
                {
                    if (show)
                    {
                        long start=resumeClock.ElapsedMilliseconds;
                        if (!window.Visible) window.Show();
                        if(resumingCards)ResumeShowMs+=resumeClock.ElapsedMilliseconds-start;
                        string id = window.WidgetId;
                        var frame = window.Canvas;
                        bool reuse = frame != null && frame.Width == window.Width && frame.Height == window.Height;
                        DateTime shown = DateTime.Now;
                        if (NeedsResumePaint(resumingCards, id, reuse))
                        {
                            start=resumeClock.ElapsedMilliseconds;
                            window.Render();
                            if(resumingCards)ResumePaintMs+=resumeClock.ElapsedMilliseconds-start;
                            if (id == "clock") lastClockSecond = shown.Ticks/TimeSpan.TicksPerSecond;
                        }
                        // Avoid a second repaint at the 250ms timer tick during layout settling.
                        lastCardTick[id] = DateTime.Now;
                    }
                    else if (window.Visible) window.Hide();
                }
                catch { }
            }
        }

        void DisposeCardWindows()
        {
            foreach (WidgetCardWindow window in cardWindows.Values)
            {
                try { window.Close(); window.Dispose(); } catch { }
            }
            cardWindows.Clear();
        }

        // Renders one card body (no title row, no card chrome) into a bitmap at the
        // widget's own design size. The Settings gallery scales it down, so previews
        // are the real thing rather than a hand-drawn approximation.

    }
}
