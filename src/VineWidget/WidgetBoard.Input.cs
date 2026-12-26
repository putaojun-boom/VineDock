// WidgetBoard — Input part.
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
        void PollActions()
        {
            if (!Visible || IsDisposed || !IsHandleCreated) return;
            // Independent card windows own their own mouse capture, drag and hover
            // state. This controller board must not also poll the global mouse: while
            // the user drags any other window across a card, the old poll would treat
            // the card as being dragged too and leave a blank white card behind.
            if (Config.IndependentCards) return;
            NativePoint point;
            if (!GetCursorPos(out point)) return;
            Point cursor = new Point(point.X, point.Y);
            bool down = (GetAsyncKeyState(0x01) & 0x8000) != 0;
            int hit = ActionAt(cursor);
            CardLayout overResize = ResizeAt(cursor);

            if (!down)
            {
                Cursor next = hit >= 0 ? Cursors.Hand : (overResize != null ? Cursors.SizeNWSE : Cursors.Default);
                if (Cursor != next)
                {
                    try { Cursor = next; } catch { }
                }
            }
            if (hit != hoverAction)
            {
                hoverAction = hit;
                Render();
            }

            if (down && !actionDown)
            {
                actionDown = true;
                actionDownId = hit;
                if (hit < 0)
                {
                    resizeCard = ResizeAt(cursor);
                    if (resizeCard != null)
                    {
                        resizing = true;
                        resizeStartRect = resizeCard.Rect;
                        pressPoint = cursor;
                        BringToFrontInList(resizeCard);
                        UpdateWindowRegion(true);
                    }
                    else
                    {
                        pressedCard = CardAt(cursor);
                        pressRect = pressedCard != null ? pressedCard.Rect : RectangleF.Empty;
                        pressPoint = cursor;
                        dragging = false;
                        dragCard = null;
                    }
                }
            }
            else if (down && actionDown && (resizing || pressedCard != null))
            {
                // Esc abandons the drag/resize in progress: the card goes back to where it started
                // and nothing is saved. The button is still held, so releasing it later does nothing.
                bool cancelDrag = (GetAsyncKeyState(0x1B) & 0x8000) != 0;
                if (cancelDrag && (resizing || dragging))
                {
                    if (resizing && resizeCard != null) resizeCard.Rect = resizeStartRect;
                    if (dragging && dragCard != null) dragCard.Rect = pressRect;
                    resizing = false;
                    resizeCard = null;
                    dragging = false;
                    dragCard = null;
                    pressedCard = null;
                    actionDown = false;
                    UpdateWindowRegion(false);
                    Render();
                }
                else
                {
                int dx = cursor.X - pressPoint.X;
                int dy = cursor.Y - pressPoint.Y;
                if (resizing && resizeCard != null)
                {
                    float unit = Math.Max(0.01f, scale * DpiScale);
                    float maxW = Math.Min(Config.MaxUnits * GridUnitX - GridGap,
                        Math.Max(GridUnitX - GridGap, ClientSize.Width / unit - GridOriginX - resizeStartRect.X));
                    float maxH = Math.Min(Config.MaxUnits * GridUnitY - GridGap,
                        Math.Max(GridUnitY - GridGap, ClientSize.Height / unit - GridOriginY - resizeStartRect.Y));
                    float minW = GridUnitX - GridGap;
                    float minH = GridUnitY - GridGap;
                    float w = Math.Max(minW, resizeStartRect.Width + dx / unit);
                    float h = Math.Max(minH, resizeStartRect.Height + dy / unit);
                    w = Math.Min(maxW, w);
                    h = Math.Min(maxH, h);
                    resizeCard.Rect = new RectangleF(resizeStartRect.X, resizeStartRect.Y, w, h);
                    Render();
                }
                else if (pressedCard != null)
                {
                    if (!dragging && (Math.Abs(dx) > 5 || Math.Abs(dy) > 5))
                    {
                        dragging = true;
                        dragCard = pressedCard;
                        BringToFrontInList(dragCard);
                        UpdateWindowRegion(true);
                    }
                    if (dragging && dragCard != null)
                    {
                        float unit = Math.Max(0.01f, scale * DpiScale);
                        float w = pressRect.Width;
                        float h = pressRect.Height;
                        float maxX = Math.Max(GridOriginX, ClientSize.Width / unit - GridOriginX - w);
                        float maxY = Math.Max(GridOriginY, ClientSize.Height / unit - GridOriginY - h);
                        float x = pressRect.X + dx / unit;
                        float y = pressRect.Y + dy / unit;
                        x = Math.Max(GridOriginX, Math.Min(maxX, x));
                        y = Math.Max(GridOriginY, Math.Min(maxY, y));
                        dragCard.Rect = new RectangleF(x, y, w, h);
                        Render();
                    }
                }
                }
            }
            else if (!down && actionDown)
            {
                actionDown = false;
                if (resizing && resizeCard != null)
                {
                    int cols = (int)Math.Round((resizeCard.Rect.Width + GridGap) / GridUnitX);
                    int rows = (int)Math.Round((resizeCard.Rect.Height + GridGap) / GridUnitY);
                    cols = Math.Max(1, Math.Min(Config.MaxUnits, cols));
                    rows = Math.Max(1, Math.Min(Config.MaxUnits, rows));
                    int col = Math.Max(0, (int)Math.Round((resizeCard.Rect.X - GridOriginX) / GridUnitX));
                    int row = Math.Max(0, (int)Math.Round((resizeCard.Rect.Y - GridOriginY) / GridUnitY));
                    Config.FreeLayout = true;
                    Config.SetPlacement(resizeCard.Def.Id, new Config.WidgetPlacement(col, row, cols, rows));
                    Rebuild();
                }
                                else if (dragging && dragCard != null)
                {
                    int col = (int)Math.Round((dragCard.Rect.X - GridOriginX) / GridUnitX);
                    int row = (int)Math.Round((dragCard.Rect.Y - GridOriginY) / GridUnitY);
                    col = Math.Max(0, col);
                    row = Math.Max(0, row);
                    Config.FreeLayout = true;
                    string dbg = "WIDGET drop cursor=" + cursor.X + "," + cursor.Y + " bounds=" + Bounds.X + "," + Bounds.Y + " drag=" + dragCard.Def.Id + " hit=" + dragCard.Hit;
                    foreach (CardLayout cd in cards) dbg += " | " + cd.Def.Id + "=" + cd.Hit;
                    Config.Log(dbg);
                    CardLayout swapTarget = CardAt(cursor, dragCard);
                    Config.Log("WIDGET swap target=" + (swapTarget == null ? "null" : swapTarget.Def.Id));
                    if (swapTarget == null) swapTarget = CardAt(CardCenter(dragCard), dragCard);
                    if (swapTarget != null)
                    {
                        int oldCol = dragCard.Col, oldRow = dragCard.Row;
                        Config.SetPlacement(dragCard.Def.Id,
                            new Config.WidgetPlacement(swapTarget.Col, swapTarget.Row, dragCard.Cols, dragCard.Rows));
                        Config.SetPlacement(swapTarget.Def.Id,
                            new Config.WidgetPlacement(oldCol, oldRow, swapTarget.Cols, swapTarget.Rows));
                    }
                    else
                    {
                        Config.SetPlacement(dragCard.Def.Id,
                            new Config.WidgetPlacement(col, row, dragCard.Cols, dragCard.Rows));
                    }
                    Rebuild();
                }
                else if (hit >= 0 && hit == actionDownId)
                {
                    InvokeAction(hit);
                    Rebuild();
                }
                resizing = false;
                resizeCard = null;
                dragging = false;
                dragCard = null;
                pressedCard = null;
                actionDownId = -1;
                UpdateWindowRegion(false);
            }
            wasDown = down;
            bool rightDown = (GetAsyncKeyState(0x02) & 0x8000) != 0;
            wasRightDown = rightDown;
        }

        void BringToFrontInList(CardLayout card)
        {
            if (card == null) return;
            if (cards.Remove(card)) cards.Add(card);
        }

        static bool IsShelf(WidgetDef def)
        {
            return def != null && (def.Kind == WidgetKind.ShelfWork || def.Kind == WidgetKind.ShelfDocs);
        }

        static int ShelfIndex(WidgetDef def)
        {
            return def != null && def.Kind == WidgetKind.ShelfDocs ? 1 : 0;
        }

        CardLayout CardAt(Point screen)
        {
            return CardAt(screen, null);
        }

        // Hit-test cards under a point, optionally ignoring the card being dragged.
        // The dragged card is on top, so without the skip every drop would hit itself.
        CardLayout CardAt(Point screen, CardLayout skip)
        {
            if (cards.Count == 0) return null;
            float unit = Math.Max(0.01f, scale * DpiScale);
            PointF p = new PointF((screen.X - Bounds.X) / unit, (screen.Y - Bounds.Y) / unit);
            for (int i = cards.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(cards[i], skip)) continue;
                RectangleF hit = cards[i].Hit.Width > 0f ? cards[i].Hit : cards[i].Rect;
                if (hit.Contains(p)) return cards[i];
            }
            return null;
        }

        Point CardCenter(CardLayout card)
        {
            float factor = scale * DpiScale;
            return new Point(
                Bounds.X + (int)Math.Round((card.Rect.X + card.Rect.Width / 2f) * factor),
                Bounds.Y + (int)Math.Round((card.Rect.Y + card.Rect.Height / 2f) * factor));
        }

        CardLayout ResizeAt(Point screen)
        {
            CardLayout card = CardAt(screen);
            if (card == null) return null;
            float unit = Math.Max(0.01f, scale * DpiScale);
            PointF p = new PointF((screen.X - Bounds.X) / unit, (screen.Y - Bounds.Y) / unit);
            RectangleF r = card.Hit.Width > 0f ? card.Hit : card.Rect;
            if (p.X >= r.Right - 26f && p.Y >= r.Bottom - 26f) return card;
            return null;
        }

        int ActionAt(Point screen)
        {
            NativePoint native;
            native.X = screen.X;
            native.Y = screen.Y;
            IntPtr under = WindowFromPoint(native);
            if (under != Handle)
            {
                StringBuilder name = new StringBuilder(64);
                GetClassName(under, name, name.Capacity);
                string cls = name.ToString();
                if (cls != "SHELLDLL_DefView" && cls != "Progman" && cls != "WorkerW") return -1;
            }

            float factor = scale * DpiScale;
            for (int i = 0; i < actionHits.Count; i++)
            {
                RectangleF design = actionHits[i].Rect;
                RectangleF rect = new RectangleF(
                    Bounds.X + design.X * factor,
                    Bounds.Y + design.Y * factor,
                    design.Width * factor,
                    design.Height * factor);
                if (rect.Contains(screen)) return actionHits[i].Id;
            }
            return -1;
        }

        CardLayout ShelfAt(Point screen)
        {
            CardLayout card = CardAt(screen);
            return card != null && IsShelf(card.Def) ? card : null;
        }

        void BoardDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = ShelfAt(new Point(e.X, e.Y)) != null && e.Data.GetDataPresent(DataFormats.FileDrop)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        }

        void BoardDragOver(object sender, DragEventArgs e)
        {
            e.Effect = ShelfAt(new Point(e.X, e.Y)) != null && e.Data.GetDataPresent(DataFormats.FileDrop)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        }

        void BoardDragDrop(object sender, DragEventArgs e)
        {
            Point point = new Point(e.X, e.Y);
            CardLayout card = ShelfAt(point);
            if (card == null) return;
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0) return;
            VineDock.ShelfPanel.AddWidgetPaths(ShelfIndex(card.Def), paths);
            Rebuild();
        }

        void AddShelfFiles(int shelf)
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Multiselect = true;
                dialog.Title = "放进「" + (shelf == 1 ? "常用文档" : "工作收纳框") + "」";
                if (dialog.ShowDialog() != DialogResult.OK) return;
                VineDock.ShelfPanel.AddWidgetPaths(shelf, dialog.FileNames);
                ShelfPageToLast(shelf);
                Rebuild();
            }
        }

        // A Desktop tile opens the file with whatever app owns it. Deliberately read-only: the card
        // is a live mirror of the Desktop, so it never renames or deletes anything.
        static void OpenDesktopFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try { VineDock.ShellOpen.Open(path); }
            catch { }
        }

        // The path behind a 「常用文档」 row id (one range per shelf and group).
        public bool DeskItemPath(int actionId, out string path, out int group)
        {
            path = null; group = -1;
            if (actionId < DeskItemBase) return false;
            int encoded = actionId - DeskItemBase;
            int g = (encoded / ShelfStride) % DesktopFiles.GroupCount;
            int index = encoded % ShelfStride;
            if (g < 0 || g >= DesktopFiles.GroupCount) return false;
            List<string> files = DesktopFiles.Get(g);
            if (index < 0 || index >= files.Count) return false;
            path = files[index];
            group = g;
            return true;
        }

        // Right-click delete, after the card has asked for confirmation: the file goes to the
        // Recycle Bin, never straight off the disk.
        public void DeleteDeskFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            catch { return; }
            // The scan is cached for four seconds; without this the row would stay on the card
            // right after the user removed it.
            DesktopFiles.Invalidate();
            deskStamp = -1;
            TuneDesktopShelf();
            Render();
        }

        internal const int ShelfFindBase=8900;
        void InvokeAction(int id)
        {
            // One line per press: the only record of what a widget button actually did, which is
            // what makes a "clicked and nothing happened" report checkable after the fact.
            Config.Log("ACTION " + id);
            if (id >= GithubItemBase && id < GithubTabTop)
            {
                OpenGithub(PaintedRepo(id));
                return;
            }
            if (id == GithubTabTop || id == GithubTabNew)
            {
                Config.GithubRank = id == GithubTabTop ? "top" : "new";
                GithubHot.Ensure(Config.GithubRank);
                Render();
                return;
            }
            if (id == GithubRefresh)
            {
                GithubHot.Refresh(Config.GithubRank);
                Render();
                return;
            }
            if(id==ShelfFindBase || id==ShelfFindBase+1){VineDock.ShelfFinder.Open(id-ShelfFindBase,delegate{if(!IsDisposed)Rebuild();});return;}
            // The desktop groups sit above the manual-pin ranges, so they
            // must be matched first: the >= ShelfRemoveBase branch below would swallow them.
            if (id >= DeskItemBase)
            {
                int encoded = id - DeskItemBase;
                int group = (encoded / ShelfStride) % DesktopFiles.GroupCount;
                int index = encoded % ShelfStride;
                List<string> files = DesktopFiles.Get(group);
                if (index >= 0 && index < files.Count) OpenDesktopFile(files[index]);
                return;
            }
            if (id >= ShelfFoldBase)
            {
                int encoded = id - ShelfFoldBase;
                int shelf = encoded / 10;
                int group = encoded % 10;
                if (group < 0 || group >= DesktopFiles.GroupCount) return;
                Config.Set("shelf-fold-" + shelf + "-" + group,
                    ShelfGroupFolded(shelf, group) ? "0" : "1");
                // Fold/unfold changes the body height, so the card has to shrink or grow with it.
                if (!string.IsNullOrEmpty(ActiveCardId)) FitShelfCard(ActiveCardId);
                Render();
                return;
            }
            if (id >= ShelfPageBase && id < ShelfAddBase)
            {
                int encoded = id - ShelfPageBase;
                int shelf = encoded / 10;
                int direction = encoded % 10;
                int step = direction == 0 ? -1 : 1;
                // 1.0.1: clamp against the painted page count so clicking a disabled arrow
                // or a stale action can never move the page outside [0, Pages-1].
                SetShelfPage(shelf, NextShelfPage(shelf, step));
                return;
            }
            if (id == PinBase)
            {
                if (!string.IsNullOrEmpty(ActiveCardId))
                {
                    Config.SetPinned(ActiveCardId, !Config.Pinned(ActiveCardId));
                    Render();
                }
                return;
            }
            if (id >= ShelfRemoveBase)
            {
                int encoded = id - ShelfRemoveBase;
                VineDock.ShelfPanel.RemoveWidgetItem(encoded / ShelfStride, encoded % ShelfStride);
                Rebuild();
            }
            else if (id >= ShelfItemBase)
            {
                int encoded = id - ShelfItemBase;
                VineDock.ShelfPanel.OpenWidgetItem(encoded / ShelfStride, encoded % ShelfStride);
            }
            else if (id >= ShelfAddBase)
            {
                AddShelfFiles(id - ShelfAddBase);
            }
            else if (id == 0)
            {
                if (SystemActions.Cleaning) return;
                SystemActions.StartClean(delegate { Render(); });
            }
            else if (id == 1)
            {
                if (Config.ShutdownAt > DateTime.Now)
                {
                    SystemActions.CancelShutdown(delegate { Render(); });
                }
                else
                {
                    // The strip has no room for a text field, so the first click asks for the time.
                    Rectangle rect = HasActionRect ? LastActionRect : Rectangle.Empty;
                    if (rect.Width > 0 && rect.Height > 0)
                        SystemActions.EditShutdownInline(rect, delegate { Render(); }, ActiveCardOwner());
                    else SystemActions.ScheduleShutdownFromInput(delegate { Render(); });
                }
            }
            else if (id == 2)
            {
                if (VineDock.DesktopIcons.Arranging) return;
                VineDock.DesktopIcons.Arrange(delegate(string status) { Render(); });
            }
            else if (id == 3)
            {
                SystemActions.ConfirmExit();
            }
            else if (id == 5)
            {
                VineDock.Fullscreen.ToggleGame();
                Render();
            }
            else if (id == 4)
            {
                if (SystemActions.TimerRunning)
                {
                    SystemActions.ToggleTimer();
                    Render();
                }
                else
                {
                    // Same rule as 定时关机: a stopped countdown asks for the duration first.
                    Rectangle rect = HasActionRect ? LastActionRect : Rectangle.Empty;
                    if (rect.Width > 0 && rect.Height > 0)
                        SystemActions.EditTimerInline(rect, delegate { Render(); }, ActiveCardOwner());
                    else SystemActions.ToggleTimer();
                }
            }
            else if (id == 15)
            {
                Rectangle rect = HasActionRect ? LastActionRect : Rectangle.Empty;
                if (rect.Width > 0 && rect.Height > 0)
                    SystemActions.EditTimerInline(rect, delegate { Render(); }, ActiveCardOwner());
            }
            else if (id == 16)
            {
                Rectangle rect = HasActionRect ? LastActionRect : Rectangle.Empty;
                if (rect.Width > 0 && rect.Height > 0)
                    SystemActions.EditShutdownInline(rect, delegate { Render(); }, ActiveCardOwner());
            }
            else if (id == 11) ShowToolMenu();
            else if (id == 6) VineDock.ScreenCapture.Screenshot();
            else if (id == 7) VineDock.ScreenCapture.ToggleRecord();
            else if (id == 8) SystemActions.RestartComputer();
            else if (id == 9) SystemActions.ShutdownComputer();
            else if (id == 10) SystemActions.OpenCalculator();
        }

        // The strip only has room for the seven things it does most; the rest live behind the
        // last button as a native menu, so they stay discoverable without a second row of icons.
        // The menu is kept on the field and disposed on the next open: disposing it from its own
        // Closed event tears it down while Windows Forms is still closing it and kills the process.
        ContextMenuStrip toolMenu;

        void ShowToolMenu()
        {
            try
            {
                if (toolMenu != null) { toolMenu.Dispose(); toolMenu = null; }
                int[] ids = { 6, 7, 8, 9, 10 };
                ContextMenuStrip menu = new ContextMenuStrip();
                menu.ShowImageMargin = false;
                for (int i = 0; i < PowerTrayNames.Length; i++)
                {
                    int id = ids[i];
                    if (i == 2 || i == 4) menu.Items.Add(new ToolStripSeparator());
                    menu.Items.Add(new ToolStripMenuItem(PowerTrayNames[i], null,
                        delegate { try { InvokeAction(id); } catch (Exception ex) { Config.Log("Tool menu " + id + ": " + ex.Message); } }));
                }
                // A popup hands focus to its owner on close, which would leave the card above every app.
                menu.Closed += delegate { try { Native.LowerToBottom(Handle); } catch { } };
                toolMenu = menu;
                menu.Show(Cursor.Position);
            }
            catch (Exception ex) { Config.Log("Tool menu: " + ex.Message); }
        }









        public void Toggle()
        {
            // The tray item and the master switch are the same switch: both drive the card
            // set, never the window alone. Hiding the window while the cards stayed visible
            // was what let a later card toggle bring the whole board back.
            VineDock.WidgetCfg.Toggle();
        }

        public void SaveSnapshot(string path)
        {
            if (Config.IndependentCards)
            {
                SaveIndependentSnapshot(path);
                return;
            }
            if (Canvas == null) Render();
            if (Canvas == null) return;
            int margin = 54;
            int width = Canvas.Width + margin * 2;
            int height = Canvas.Height + margin * 2;
            using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                Rectangle all = new Rectangle(0, 0, width, height);
                using (LinearGradientBrush bg = new LinearGradientBrush(all,
                    Color.FromArgb(255, 19, 25, 33), Color.FromArgb(255, 8, 11, 15), LinearGradientMode.ForwardDiagonal))
                {
                    g.FillRectangle(bg, all);
                }
                using (Pen grid = new Pen(Color.FromArgb(12, 255, 255, 255), 1f))
                {
                    for (int x = 0; x < width; x += 44) g.DrawLine(grid, x, 0, x, height);
                    for (int y = 0; y < height; y += 44) g.DrawLine(grid, 0, y, width, y);
                }
                g.DrawImage(Canvas, margin, margin);
                using (SolidBrush labelBrush = new SolidBrush(Color.FromArgb(150, 255, 255, 255)))
                {
                    g.DrawString(Brand.Name, Typo.UI(10f, FontStyle.Regular),
                        labelBrush, margin, 20f);
                }
                try
                {
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    bitmap.Save(path, ImageFormat.Png);
                }
                catch (Exception ex)
                {
                    Config.Log("Save snapshot failed: " + ex.Message);
                }
            }
        }

        void SaveIndependentSnapshot(string path)
        {
            try
            {
                Rectangle work = Screen.PrimaryScreen.WorkingArea;
                int margin = 54;
                using (Bitmap bitmap = new Bitmap(work.Width + margin * 2, work.Height + margin * 2,
                    PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    Rectangle all = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
                    using (LinearGradientBrush bg = new LinearGradientBrush(all,
                        Color.FromArgb(255, 19, 25, 33), Color.FromArgb(255, 8, 11, 15), LinearGradientMode.ForwardDiagonal))
                    {
                        g.FillRectangle(bg, all);
                    }
                    using (Pen grid = new Pen(Color.FromArgb(12, 255, 255, 255), 1f))
                    {
                        for (int x = 0; x < bitmap.Width; x += 44) g.DrawLine(grid, x, 0, x, bitmap.Height);
                        for (int y = 0; y < bitmap.Height; y += 44) g.DrawLine(grid, 0, y, bitmap.Width, y);
                    }

                    float factor = Math.Max(0.01f, scale * DpiScale);
                    for (int i = 0; i < cards.Count; i++)
                    {
                        CardLayout card = cards[i];
                        RectangleF hit = card.Hit.Width > 0f ? card.Hit : card.Rect;
                        int cw = Math.Max(80, (int)Math.Round(hit.Width * factor));
                        int ch = Math.Max(60, (int)Math.Round(hit.Height * factor));
                        int cx = margin + (int)Math.Round(hit.X * factor);
                        int cy = margin + (int)Math.Round(hit.Y * factor);
                        using (Bitmap cardBitmap = new Bitmap(cw, ch, PixelFormat.Format32bppPArgb))
                        using (Graphics cg = Graphics.FromImage(cardBitmap))
                        {
                            cg.SmoothingMode = SmoothingMode.AntiAlias;
                            cg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            cg.ScaleTransform(factor, factor);
                            DrawCardTo(cg, card.Def.Id, hit.Width, hit.Height, false, null, null);
                            g.DrawImage(cardBitmap, cx, cy);
                        }
                    }
                    using (SolidBrush labelBrush = new SolidBrush(Color.FromArgb(150, 255, 255, 255)))
                    {
                        g.DrawString(Brand.Name + " · " + Catalog.All.Length + " 张组件 · 每卡独立窗口",
                            Typo.UI(10f, FontStyle.Regular), labelBrush, margin, 20f);
                    }
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    bitmap.Save(path, ImageFormat.Png);
                }
            }
            catch (Exception ex)
            {
                Config.Log("Save independent snapshot failed: " + ex.Message);
            }
        }
    }
}
