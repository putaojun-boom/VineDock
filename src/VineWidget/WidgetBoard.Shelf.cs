// WidgetBoard — Shelf part.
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
        const float ActionFieldW = 96f;
        const float ActionButtonW = 96f;

        // Shelf geometry is shared by the painter and the window sizing, so an
        // auto-grown card always has exactly enough rows for its items.
        const float ShelfCellW = 92f;
        const float ShelfCellH = 92f;
        const float ShelfGap = 10f;
        const float ShelfRowStep = ShelfCellH + 8f;
        const float ShelfTopPad = 60f;
        const float ShelfBottomPad = 14f;

        // 「常用文档」 draws a one-line-per-file list instead of 92 px tiles: a tile could only
        // show the first few characters of a name, which made every long invoice name look the
        // same. The work shelf keeps the tiles — it holds app icons, where a big icon is the point.
        const float ShelfListRowH = 30f;
        const float ShelfListRowGap = 2f;
        const float ShelfListRowStep = ShelfListRowH + ShelfListRowGap;

        // Both shelves draw one line per item. The 92 px tile could only fit the first few characters of a
        // name (「虎牙英雄联盟」 came out as「虎牙英雄联…」), which is the exact problem 「常用文档」 had before
        // 1.6.5. The work shelf holds app shortcuts, so its rows show the kind (应用 / 文件夹) instead of a date.
        static bool ShelfIsList(int shelf) { return true; }

        static int ShelfColsFor(int shelf, float cardWidth)
        {
            return ShelfIsList(shelf) ? 1 : ShelfColumns(cardWidth);
        }

        static float ShelfStepFor(int shelf) { return ShelfIsList(shelf) ? ShelfListRowStep : ShelfRowStep; }

        static float ShelfRowHFor(int shelf) { return ShelfIsList(shelf) ? ShelfListRowH : ShelfCellH; }

        // rows*step minus the trailing gap: the height a block of rows actually occupies.
        static float ShelfRowsHeight(int shelf, int rows)
        {
            if (rows <= 0) return 0f;
            return rows * ShelfStepFor(shelf) - (ShelfStepFor(shelf) - ShelfRowHFor(shelf));
        }

        static bool ShelfKind(WidgetKind kind)
        {
            return kind == WidgetKind.ShelfWork || kind == WidgetKind.ShelfDocs;
        }

        // Columns follow the card's logical width: a wider card simply fits more
        // fixed-size 92 px cells per row.
        static int ShelfColumns(float cardWidth)
        {
            float bodyWidth = Math.Max(340f, cardWidth - 20f);
            float tileArea = Math.Max(1f, bodyWidth - 36f);
            return Math.Max(1, (int)((tileArea + ShelfGap) / (ShelfCellW + ShelfGap)));
        }


        static int ShelfRowsFitFor(int shelf, float cardHeight)
        {
            float step = ShelfStepFor(shelf), rowH = ShelfRowHFor(shelf);
            return Math.Max(1, (int)((cardHeight - ShelfTopPad - ShelfBottomPad + (step - rowH)) / step));
        }

        // A shelf whose width is not an exact number of columns leaves a strip of empty card
        // on the right (up to a full 102 px column step). Width is therefore quantised to the
        // tile grid: 18 px padding on both sides, 10 px between cells, n fixed 92 px cells.
        const float ShelfPitch = ShelfCellW + ShelfGap;
        const float ShelfSidePad = 18f;
        const float ShelfBodyInset = 20f;
        // w = n*102 - 10 (cells and gaps) + 36 (side padding) + 20 (body inset) = n*102 + 46.
        const float ShelfWidthBias = ShelfBodyInset + ShelfSidePad * 2f - ShelfGap;
        // Three columns is the narrowest card that still clears Config.MinCardW (300 logical).
        const int ShelfMinColumns = 3;

        static int ShelfColsForWidth(float cardWidth)
        {
            // Must agree with ShelfColumns, which is what the painter uses. This used to round
            // to the nearest column while the painter floors, so a width a little past a
            // half-column claimed one column more than the card could hold: the height was
            // then sized for one row fewer than the tiles needed (9 items -> 2 rows of 4 = 8
            // visible) and the last item was pushed onto a pager page nobody could see.
            return Math.Max(ShelfMinColumns, ShelfColumns(cardWidth));
        }

        static float ShelfExactWidth(int cols)
        {
            return cols * ShelfPitch + ShelfWidthBias;
        }


        // 「常用文档」 also lists the Desktop, split into 文档 / 截图 / 图片. Every number the painter
        // needs is produced here once, so the card is always exactly as tall as what gets drawn
        // (the 1.5.9 class of bug was two places disagreeing about how many rows exist).
        const float ShelfGroupHeadH = 26f;
        const float ShelfGroupHeadGap = 6f;
        // Group headers carry their own click ids, well clear of the shelf tile ranges.
        internal const int ShelfFoldBase = PinBase + 100;
        internal const int DeskItemBase = ShelfFoldBase + 100;
        const int DocsShelf = 1;

        // 1.0.1: a card shows at most the configured number of lines; the rest is paged
        // by the vertical pager in a reserved gutter on the right.
        const float ShelfPagerW = 38f;
        const float ShelfPagerBtnH = 28f;
        const float ShelfPagerLabelH = 16f;
        const float ShelfPagerBlockH = 76f;

        sealed class ShelfLine
        {
            public const int Manual = 0;
            public const int Header = 1;
            public const int Desk = 2;
            public int Kind;
            public int Group;
            public int Index;
            public bool Continued;
        }

        sealed class ShelfPage
        {
            public readonly List<ShelfLine> Lines = new List<ShelfLine>();
        }

        sealed class ShelfPlan
        {
            public int Cols;
            public int Page, Pages;
            public int PerPage;
            public int TotalLines;
            public int VisibleLines;
            public readonly int[] GroupRows = new int[DesktopFiles.GroupCount];
            public readonly bool[] Folded = new bool[DesktopFiles.GroupCount];
            public readonly int[] GroupCounts = new int[DesktopFiles.GroupCount];
            public readonly List<ShelfPage> PageList = new List<ShelfPage>();
            public float Height;
        }

        static bool ShelfGroupFolded(int shelf, int group)
        {
            return Config.Get("shelf-fold-" + shelf + "-" + group, "0") == "1";
        }

        static int ShelfConfiguredRows()
        {
            return Math.Max(Config.MinShelfPageRows, Math.Min(Config.MaxShelfPageRows, Config.ShelfPageRows));
        }

        static float ShelfSlotsHeight(float step, int slots)
        {
            return slots <= 0 ? 0f : slots * step;
        }

        ShelfPlan PlanShelf(int shelf, int manualCount, float cardWidth)
        {
            ShelfPlan plan = new ShelfPlan();
            plan.Cols = ShelfColsFor(shelf, cardWidth);
            plan.PerPage = ShelfConfiguredRows();
            ShelfPage current = new ShelfPage();
            plan.PageList.Add(current);
            Action newPage = delegate
            {
                current = new ShelfPage();
                plan.PageList.Add(current);
            };
            Action<ShelfLine> push = delegate(ShelfLine line)
            {
                if (current.Lines.Count >= plan.PerPage) newPage();
                current.Lines.Add(line);
            };

            for (int i = 0; i < manualCount; i++)
                push(new ShelfLine { Kind = ShelfLine.Manual, Index = i });

            if (shelf == DocsShelf)
            {
                for (int g = 0; g < DesktopFiles.GroupCount; g++)
                {
                    int n = DesktopFiles.Count(g);
                    // The badge reports the full group size, even when rows are paged.
                    plan.GroupCounts[g] = DesktopFiles.TotalOf(g);
                    if (n == 0) continue; // an empty group draws nothing at all, not an empty header
                    bool folded = ShelfGroupFolded(shelf, g);
                    plan.Folded[g] = folded;
                    plan.GroupRows[g] = folded ? 0 : n;
                    if (folded)
                    {
                        push(new ShelfLine { Kind = ShelfLine.Header, Group = g });
                        continue;
                    }
                    // Never leave an expanded header alone at the bottom of a page:
                    // move both the header and its first row to the next page.
                    if (current.Lines.Count > 0 && plan.PerPage - current.Lines.Count < 2) newPage();
                    current.Lines.Add(new ShelfLine { Kind = ShelfLine.Header, Group = g });
                    int index = 0;
                    while (index < n)
                    {
                        if (current.Lines.Count >= plan.PerPage)
                        {
                            newPage();
                            current.Lines.Add(new ShelfLine { Kind = ShelfLine.Header, Group = g, Continued = true });
                        }
                        current.Lines.Add(new ShelfLine { Kind = ShelfLine.Desk, Group = g, Index = index });
                        index++;
                    }
                }
            }

            int total = 0;
            for (int i = 0; i < plan.PageList.Count; i++) total += plan.PageList[i].Lines.Count;
            plan.TotalLines = total;
            plan.Pages = Math.Max(1, plan.PageList.Count);
            if (total == 0)
            {
                plan.VisibleLines = 0;
                plan.Height = ShelfTopPad + 26f + ShelfBottomPad;
            }
            else
            {
                plan.VisibleLines = Math.Min(total, plan.PerPage);
                plan.Height = ShelfTopPad + ShelfSlotsHeight(ShelfListRowStep, plan.VisibleLines) + ShelfBottomPad;
            }
            return plan;
        }

        ShelfPlan PlanShelfForCard(WidgetDef def, int manualCount, float cardWidth)
        {
            return PlanShelf(ShelfIndex(def), manualCount, cardWidth);
        }


        // A hover caption for the icon-only controls. macOS relies on a tooltip here and
        // Windows users expect the same, but a native ToolTip on these no-activate layered
        // cards lags, flickers white and steals z-order, so the caption is painted inside
        // the card: a 24 px pill above the tile (below it when the card edge is in the
        // way), sized to the text so 睡眠 and 计算器 both breathe.

        void DrawShelf(Graphics g, CardLayout card, RectangleF r, ThemePalette theme, List<string> items, ShelfPlan plan)
        {
            int shelf = ShelfIndex(card.Def);
            if (shelfPageCount != null) shelfPageCount[shelf] = plan.Pages;

            int requested;
            if (shelfPages.TryGetValue(shelf, out requested) && requested == int.MaxValue && plan.Pages > 0)
            {
                // Put a freshly added item on the last page; ShelfPageIndex below
                // performs the final clamp when files were removed or groups folded.
                shelfPageFit[shelf] = plan.PerPage;
                shelfPages[shelf] = plan.Pages - 1;
            }
            plan.Page = ShelfPageIndex(shelf, plan.Pages, plan.PerPage);

            if (plan.TotalLines == 0 || plan.PageList.Count == 0 || plan.Page >= plan.PageList.Count)
            {
                Ink.Text(g, "拖入文件或文件夹", theme.Id == "invisible" ? Ink.ShelfFace(false) : VineDock.Typography.PixelWeighted(14f, VineDock.Weight.Regular),
                    theme.Text, new RectangleF(r.X + ShelfSidePad - 4f, r.Y + ShelfTopPad, Math.Max(60f, r.Width - ShelfSidePad * 2f + 8f), 26), StringAlignment.Near, StringAlignment.Center);
                return;
            }

            bool hasPager = plan.Pages > 1;
            float gutter = hasPager ? ShelfPagerW : 0f;
            float rowLeft = r.X + ShelfSidePad - 4f;
            float rowW = Math.Max(80f, r.Right - ShelfSidePad + 4f - gutter - rowLeft);
            float rowH = ShelfRowHFor(shelf), step = ShelfStepFor(shelf);
            float y = r.Y + ShelfTopPad;
            ShelfPage page = plan.PageList[plan.Page];

            for (int slot = 0; slot < page.Lines.Count; slot++)
            {
                ShelfLine line = page.Lines[slot];
                float top = y + slot * step;
                if (line.Kind == ShelfLine.Manual)
                {
                    if (line.Index < 0 || line.Index >= items.Count) continue;
                    RectangleF row = new RectangleF(rowLeft, top, rowW, rowH);
                    DrawShelfRow(g, row, items[line.Index], theme,
                        ShelfItemBase + shelf * ShelfStride + line.Index,
                        ShelfRemoveBase + shelf * ShelfStride + line.Index,
                        shelf == DocsShelf);
                }
                else if (line.Kind == ShelfLine.Desk)
                {
                    List<string> files = DesktopFiles.Get(line.Group);
                    if (line.Index < 0 || line.Index >= files.Count) continue;
                    RectangleF row = new RectangleF(rowLeft, top, rowW, rowH);
                    DrawShelfRow(g, row, files[line.Index], theme,
                        DeskItemBase + (shelf * DesktopFiles.GroupCount + line.Group) * ShelfStride + line.Index);
                }
                else if (line.Kind == ShelfLine.Header)
                {
                    int gi = line.Group;
                    int count = plan.GroupCounts[gi];
                    bool folded = plan.Folded[gi];
                    int foldId = ShelfFoldBase + shelf * 10 + gi;
                    bool hot = hoverAction == foldId;
                    RectangleF head = new RectangleF(rowLeft, top + ShelfGroupHeadGap, rowW, ShelfGroupHeadH);
                    if (hot)
                    {
                        using (GraphicsPath hp = Ink.Round(head, 7f))
                        using (SolidBrush fill = new SolidBrush(Color.FromArgb(22, theme.Accent)))
                            g.FillPath(fill, hp);
                    }
                    string title = DesktopFiles.GroupNames[gi] + (line.Continued ? "（续）" : "");
                    Font titleFont = Typo.Strong(10.5f);
                    float titleW = Math.Min(head.Width - 48f, g.MeasureString(title, titleFont).Width);
                    Ink.Text(g, title, titleFont, theme.Text,
                        new RectangleF(head.X + 6f, head.Y + 5f, Math.Max(24f, titleW + 4f), 18f), StringAlignment.Near, StringAlignment.Near);
                    string badge = count + (folded ? " 个 · 已折叠" : " 个");
                    float badgeX = head.X + 6f + titleW + 8f;
                    float badgeW = head.Right - 26f - badgeX;
                    if (badgeW > 16f)
                        Ink.Text(g, badge, Typo.UI(9.5f, FontStyle.Regular), theme.Muted,
                            new RectangleF(badgeX, head.Y + 6f, badgeW, 18f), StringAlignment.Near, StringAlignment.Near);
                    // Chevron: pointing right when folded, down when open.
                    float cx = head.Right - 13f, cy = head.Y + head.Height / 2f;
                    Color arrow = Ink.OnWallpaper && Ink.LocalTone(g, new RectangleF(cx - 6, cy - 6, 12, 12)) > 0 ? Color.FromArgb(19, 35, 44) : theme.Muted;
                    using (Pen pen = new Pen(Color.FromArgb(185, arrow), 1.4f))
                    {
                        if (folded)
                        {
                            g.DrawLines(pen, new[]
                            {
                                new PointF(cx - 2.5f, cy - 4.5f), new PointF(cx + 2f, cy), new PointF(cx - 2.5f, cy + 4.5f)
                            });
                        }
                        else
                        {
                            g.DrawLines(pen, new[]
                            {
                                new PointF(cx - 4.5f, cy - 2f), new PointF(cx, cy + 2.5f), new PointF(cx + 4.5f, cy - 2f)
                            });
                        }
                    }
                    actionHits.Add(new ActionHit { Id = foldId, Rect = head });
                }
            }

            if (hasPager)
                DrawShelfSidePager(g, r, theme, shelf, plan, y, step, Math.Max(1, plan.VisibleLines));
        }

        float ShelfButtonY {get{return Math.Max(5f,HeaderBaseH*Math.Min(1f,lastFit)*.5f-12f);}}

        // 1.0.1: vertical pager in a reserved gutter on the right. It never overlaps the
        // file names/dates or the search/pin buttons in the header. Both hit targets stay
        // present on the first/last page; disabled arrows are dimmed and InvokeAction clamps
        // their action, so a boundary click cannot leave the page range.
        void DrawShelfSidePager(Graphics g, RectangleF area, ThemePalette theme, int shelf, ShelfPlan plan,
            float rowTop, float rowStep, int slots)
        {
            if (plan.Pages <= 1) return;
            float stripLeft = area.Right - ShelfSidePad - ShelfPagerW;
            float cx = stripLeft + ShelfPagerW / 2f;
            float top = rowTop + Math.Max(0f, (slots * rowStep - ShelfPagerBlockH) / 2f);
            RectangleF block = new RectangleF(stripLeft, top, ShelfPagerW, ShelfPagerBlockH);
            Color baseInk = theme.Id == "invisible"
                ? (Ink.LocalTone(g, block) > 0 ? Color.FromArgb(22, 30, 40) : Color.White)
                : theme.Text;
            Color muted = theme.Id == "invisible" ? Color.FromArgb(170, baseInk) : theme.Muted;
            for (int i = 0; i < 2; i++)
            {
                int direction = i == 0 ? -1 : 1;
                bool enabled = direction < 0 ? plan.Page > 0 : plan.Page < plan.Pages - 1;
                int id = ShelfPageBase + shelf * 10 + i;
                RectangleF hit = new RectangleF(cx - 15f, i == 0 ? top : top + ShelfPagerBtnH + ShelfPagerLabelH + 4f, 30f, ShelfPagerBtnH);
                if (enabled && hoverAction == id)
                {
                    using (GraphicsPath bg = Ink.Round(new RectangleF(hit.X + 3f, hit.Y + 1f, hit.Width - 6f, hit.Height - 2f), 8f))
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(34, theme.Accent)))
                        g.FillPath(fill, bg);
                }
                Color arrow = enabled ? Color.FromArgb(228, baseInk) : Color.FromArgb(72, baseInk);
                using (Pen pen = new Pen(arrow, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    float gx = cx, gy = hit.Y + hit.Height / 2f;
                    if (direction < 0)
                        g.DrawLines(pen, new[] { new PointF(gx - 4f, gy + 2f), new PointF(gx, gy - 2.5f), new PointF(gx + 4f, gy + 2f) });
                    else
                        g.DrawLines(pen, new[] { new PointF(gx - 4f, gy - 2f), new PointF(gx, gy + 2.5f), new PointF(gx + 4f, gy - 2f) });
                }
                actionHits.Add(new ActionHit { Id = id, Rect = hit });
            }
            RectangleF label = new RectangleF(stripLeft, top + ShelfPagerBtnH + 2f, ShelfPagerW, ShelfPagerLabelH);
            Ink.Text(g, (plan.Page + 1).ToString(CultureInfo.InvariantCulture) + "/" + plan.Pages.ToString(CultureInfo.InvariantCulture),
                Typo.UI(9f, FontStyle.Regular), muted, label, StringAlignment.Center, StringAlignment.Center);
        }

        // One 92 px tile: icon, name, hover plate, optional remove cross.
        void DrawShelfTile(Graphics g, RectangleF tile, string path, ThemePalette theme,
            int itemId, int removeId, bool allowRemove)
        {
            bool active = hoverAction == itemId || (allowRemove && hoverAction == removeId);
            using (GraphicsPath p = Ink.Round(tile, 10f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(active ? 34 : 18, theme.Accent)))
            {
                g.FillPath(fill, p);
            }

            Bitmap thumb = ShellThumb.Get(path, 48, 48);
            if (thumb != null)
            {
                g.DrawImage(thumb, new RectangleF(tile.X + (ShelfCellW - 48f) / 2f, tile.Y + 8f, 48f, 48f));
            }
            else
            {
                Glyph.Draw(g, GlyphKind.Folder,
                    new RectangleF(tile.X + (ShelfCellW - 36f) / 2f, tile.Y + 14f, 36f, 30f),
                    theme.Accent, 1.5f);
            }
            string name = ShelfDisplayName(path);
            Ink.Text(g, FitText(name, Typo.UI(9.5f, FontStyle.Regular), ShelfCellW - 8f),
                Typo.UI(9.5f, FontStyle.Regular), theme.Text,
                new RectangleF(tile.X + 4f, tile.Y + 60f, ShelfCellW - 8f, 20f),
                StringAlignment.Center, StringAlignment.Near);

            actionHits.Add(new ActionHit { Id = itemId, Rect = tile });
            if (!allowRemove || !active) return;
            // A quiet remove affordance appears only while the tile is
            // hovered; it sits above the tile hit so a click removes it.
            RectangleF remove = new RectangleF(tile.Right - 18f, tile.Y + 4f, 15f, 15f);
            using (GraphicsPath p = Ink.Round(remove, 7.5f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(210, theme.Danger)))
            {
                g.FillPath(fill, p);
            }
            Ink.Text(g, "×", Typo.Strong(9.5f),
                Color.White, remove, StringAlignment.Center, StringAlignment.Center);
            actionHits.Add(new ActionHit { Id = removeId, Rect = remove });
        }

        // One list row: 20 px file-type icon, the whole name, the modified date. 「常用文档」 uses
        // this instead of tiles — a 92 px tile clipped every long invoice name to "模具设计部…".
        void DrawShelfRow(Graphics g, RectangleF row, string path, ThemePalette theme, int itemId,
            int removeId = 0, bool showDate = true)
        {
            bool rowHot = hoverAction == itemId || (removeId > 0 && hoverAction == removeId);
            if (rowHot)
            {
                using (GraphicsPath p = Ink.Round(row, 7f))
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(30, theme.Accent)))
                    g.FillPath(fill, p);
            }

            const float iconPx = 20f, gap = 8f, dateW = 46f;
            RectangleF icon = new RectangleF(row.X + 6f, row.Y + (row.Height - iconPx) / 2f, iconPx, iconPx);
            Bitmap glyph = ShellThumb.GetIcon(path, 20);
            if (glyph != null) g.DrawImage(glyph, icon);
            else Glyph.Draw(g, GlyphKind.Folder, icon, theme.Accent, 1.3f);

            // A removable row keeps 22 px clear on the right for the hover cross, so the label never collides with it.
            float right = row.Right - (removeId > 0 ? 22f : 0f);
            string trailing = "";
            if (Config.ShowWidgetMeta)
            {
                if (showDate)
                {
                    try { var stamp=File.GetLastWriteTime(path);trailing=stamp.Year>1601?stamp.ToString("M/d"):"—"; }
                    catch (Exception) { trailing="—"; }
                }
                else trailing = ShelfKindLabel(path);
            }
            float textX = icon.Right + gap;
            float textW = Math.Max(24f, right - (trailing.Length > 0 ? dateW : 0f) - 8f - textX);
            Font nameFont = theme.Id=="invisible"?Ink.ShelfFace(false):Typo.UI(10f, FontStyle.Regular);
            string name = ShelfDisplayName(path);
            Ink.Text(g, FitShelfFilename(name, nameFont, textW), nameFont, theme.Text,
                new RectangleF(textX, row.Y, textW, row.Height), StringAlignment.Near, StringAlignment.Center);
            if (trailing.Length > 0)
                Ink.Text(g, trailing, Typo.UI(9f, FontStyle.Regular), theme.Muted,
                    new RectangleF(right - dateW - 6f, row.Y, dateW, row.Height),
                    StringAlignment.Far, StringAlignment.Center);

            actionHits.Add(new ActionHit { Id = itemId, Rect = row });
            if (removeId <= 0 || !rowHot) return;
            // Same quiet remove cross the tiles had: only while this row is hovered, above the row hit.
            RectangleF remove = new RectangleF(row.Right - 20f, row.Y + (row.Height - 15f) / 2f, 15f, 15f);
            using (GraphicsPath p = Ink.Round(remove, 7.5f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(210, theme.Danger)))
            {
                g.FillPath(fill, p);
            }
            Ink.Text(g, "×", Typo.Strong(9.5f), Color.White, remove,
                StringAlignment.Center, StringAlignment.Center);
            actionHits.Add(new ActionHit { Id = removeId, Rect = remove });
        }

        // What a manually added entry is, for the work shelf's trailing column.
        static string ShelfKindLabel(string path)
        {
            try
            {
                if (Directory.Exists(path)) return "文件夹";
                string ext = Path.GetExtension(path);
                if (".lnk".Equals(ext, StringComparison.OrdinalIgnoreCase) ||
                    ".url".Equals(ext, StringComparison.OrdinalIgnoreCase) ||
                    ".exe".Equals(ext, StringComparison.OrdinalIgnoreCase) ||
                    ".appref-ms".Equals(ext, StringComparison.OrdinalIgnoreCase))
                    return "应用";
                return "文件";
            }
            catch { return ""; }
        }

        static string FitShelfFilename(string name, Font font, float width)
        {
            if (MeasureLogical(name,font) <= width) return name;
            int dot = name.LastIndexOf('.');
            if (dot <= 0 || name.Length - dot > 12) return FitText(name,font,width);
            string ext = name.Substring(dot);
            float remaining = width - MeasureLogical(ext,font);
            if (remaining < MeasureLogical("M…",font)) return FitText(name,font,width);
            return FitText(name.Substring(0,dot),font,remaining) + ext;
        }

        static string ShelfDisplayName(string path)
        {
            string name = Path.GetFileName(path);
            if (string.IsNullOrEmpty(name)) name = path;
            string ext = Path.GetExtension(name);
            // Software entries are shortcuts or executables; the shelf should read
            // like an Explorer view, not expose the implementation suffix. Real
            // documents keep their extension so .docx and .pdf remain distinguishable.
            if (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".url", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".appref-ms", StringComparison.OrdinalIgnoreCase))
                name = Path.GetFileNameWithoutExtension(name);
            return name;
        }


        int ShelfPageIndex(int shelf, int pageCount, int perPage)
        {
            int page = 0;
            shelfPages.TryGetValue(shelf, out page);
            // A drag-resize walks through many capacities per second. Every one of them re-slices
            // the list, so the page stored for the old capacity landed on the tail slice and the
            // enlarged card showed a single tile (usually the last item added) on an otherwise
            // empty body. A capacity change means a new viewport: start at the first item.
            int fit;
            if (!shelfPageFit.TryGetValue(shelf, out fit) || fit != perPage)
            {
                shelfPageFit[shelf] = perPage;
                page = 0;
            }

            if (page < 0) page = 0;
            if (page >= pageCount) page = pageCount - 1;
            if (page != 0 || shelfPages.ContainsKey(shelf)) shelfPages[shelf] = page;
            return page;
        }

        void SetShelfPage(int shelf, int page)
        {
            int pages;
            if (shelfPageCount != null && shelfPageCount.TryGetValue(shelf, out pages) && pages > 0)
                page = Math.Max(0, Math.Min(pages - 1, page));
            else
                page = Math.Max(0, page);
            shelfPages[shelf] = page;
            hoverAction = -1;
            Render();
        }

        void ShelfPageToLast(int shelf)
        {
            // Page count depends on the card geometry, which is only known while
            // painting. A large sentinel is clamped by ShelfPageIndex on the next
            // render, so the newly added item is visible immediately.
            shelfPages[shelf] = int.MaxValue;
        }

        // 1.0.1: shared page-step calculation for the pager arrows and wheel paging.
        // The result is always clamped to the last painted page count, so a boundary
        // click or a stale stored index can never leave the valid range.
        internal int NextShelfPage(int shelf, int direction)
        {
            int page = 0;
            int pages = 0;
            bool knownPages = shelfPageCount != null && shelfPageCount.TryGetValue(shelf, out pages) && pages > 0;
            if (!shelfPages.TryGetValue(shelf, out page) || page == int.MaxValue)
                page = knownPages ? pages - 1 : 0;
            int target = page + direction;
            if (knownPages) target = Math.Max(0, Math.Min(pages - 1, target));
            else target = Math.Max(0, target);
            return target;
        }

        // 1.0.1: wheel paging for shelf cards. Returns true when the card owns the wheel
        // (pages > 1) so the event does not leak to anything behind the card.
        internal bool ScrollShelfPageById(string id, int direction)
        {
            if (cards == null) return false;
            for (int i = 0; i < cards.Count; i++)
            {
                if (!string.Equals(cards[i].Def.Id, id, StringComparison.OrdinalIgnoreCase)) continue;
                if (!ShelfKind(cards[i].Def.Kind)) return false;
                int shelf = ShelfIndex(cards[i].Def);
                int pages;
                if (shelfPageCount == null || !shelfPageCount.TryGetValue(shelf, out pages) || pages <= 1) return false;
                int page;
                if (!shelfPages.TryGetValue(shelf, out page) || page == int.MaxValue) page = pages - 1;
                page = Math.Max(0, Math.Min(pages - 1, page));
                int target = NextShelfPage(shelf, direction);
                if (target != page) SetShelfPage(shelf, target);
                return true;
            }
            return false;
        }

        // Called when the "rows per page" slider commits: every shelf returns to page 1.
        internal void ResetShelfPaging(int rows)
        {
            rows = Math.Max(Config.MinShelfPageRows, Math.Min(Config.MaxShelfPageRows, rows));
            shelfPages[0] = 0;
            shelfPages[1] = 0;
            shelfPageFit[0] = rows;
            shelfPageFit[1] = rows;
        }

    }
}
