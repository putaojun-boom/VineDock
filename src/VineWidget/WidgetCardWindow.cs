using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineWidget
{
    // One native layered window per card. The board no longer paints the cards into a
    // shared transparent surface; it remains the layout/data controller and this form
    // owns exactly one visible card.
    partial class WidgetCardWindow : LayeredForm
    {
        readonly WidgetBoard painter;
        readonly WidgetDef def;
        bool dragging;
        bool moved;
        bool pointerInside;
        bool resizing;
        bool resized;
        internal Point ShelfLocal(Point screen){return ToLogical(PointToClient(screen));}
        bool itemDragging;
        bool itemMoved;
        // 1.9.19: a pinned card still has to react to a click — the pin has to unlock, and a
        // file in 「常用文档」 has to open. It only refuses to move.
        bool tapOnly;
        Point tapStart;
        int itemShelf;
        int itemIndex;
        Point itemStart;
        Point dragCursor;
        Point dragOrigin;
        Size dragSize;
        bool placing;
        bool snappedX;
        bool snappedY;
        Rectangle resizeStartBounds;
        Point resizeStartCursor;
        Size minSize = Size.Empty;
        ContextMenuStrip menu;
        GithubRepo pressedRepo;
        ToolTip repoHint;
        string hintText="";

        // A card repaints on every hover change, and the actions card repaints on the expand tick. Anything
        // that takes longer than a frame lands in the log so a sluggish card can be traced instead of felt.
        public override void Render()
        {
            if(!preparingClock)ReleaseClock();
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            EnsureGlassBackdrop();
            double glassMs=watch.Elapsed.TotalMilliseconds;
            base.Render();
            VineDock.RuntimeStats.Record(def.Id,glassMs,lastPaintMs,lastPresentMs);
            if (watch.ElapsedMilliseconds >= 24) Config.Log("WIDGET slow render " + def.Id + " " + watch.ElapsedMilliseconds + " ms" + string.Format(" (glass {0:F1}, draw {1:F1}, submit {2:F1})",glassMs,lastPaintMs,lastPresentMs));
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmFlush();

        Bitmap glassBlur, glassSharp;
        Rectangle glassBounds;

        static bool GlassTheme()
        {
            return Themes.Get(VineDock.VineWidgetTheme.CurrentWidgetTheme()).Id == "glass";
        }

        // The card is a per-pixel layered window, so the compositor blurs nothing behind
        // it: the wallpaper used to show through sharp and its light trails cut straight
        // across the sheet. Capture the wallpaper once per size and position, blur it, and
        // let LiquidGlass draw the real material over it. While the user drags or resizes
        // the card falls back to the cheap sheet, so motion never waits on a capture.
        // Dragging and resizing always fall back to the cheap sheet: a capture taken at the
        // old position would smear the wallpaper across the moving card. The stale bitmaps
        // are dropped here and recaptured on the first still frame.
        void EnsureGlassBackdrop()
        {
            if (!GlassTheme() || dragging || resizing)
            {
                DropGlassBackdrop();
                return;
            }
            if (glassBlur == null || glassBounds != Bounds) CaptureGlassBackdrop();
        }

        void DropGlassBackdrop()
        {
            VineDock.LiquidGlass.ReleaseBackdrop(ref glassBlur, ref glassSharp);
            glassBounds = Rectangle.Empty;
        }

        void CaptureGlassBackdrop()
        {
            try
            {
                Rectangle area = Bounds;
                if (area.Width < 8 || area.Height < 8) return;
                // A 64 px margin gives the blur real neighbours, so the card's own edge does
                // not sample transparent black from outside the capture.
                Rectangle cap = Rectangle.Intersect(Rectangle.Inflate(area, 64, 64), SystemInformation.VirtualScreen);
                if (cap.Width < 8 || cap.Height < 8) return;

                // Show the wallpaper for the single frame the capture reads.
                ClearSurface();
                // A successful flush already waited for the compositor. An extra
                // sleep here delayed every card in turn on a switch to glass.
                bool flushed;
                try { flushed = DwmFlush() == 0; } catch { flushed = false; }
                if (!flushed) System.Threading.Thread.Sleep(16);

                float s = DpiScale <= 0.1f ? 1f : DpiScale;
                int lw = Math.Max(4, (int)Math.Round(area.Width / s));
                int lh = Math.Max(4, (int)Math.Round(area.Height / s));
                Rectangle from = new Rectangle(area.Left - cap.Left, area.Top - cap.Top, area.Width, area.Height);

                using (Bitmap shot = new Bitmap(cap.Width, cap.Height, PixelFormat.Format32bppPArgb))
                {
                    using (Graphics g = Graphics.FromImage(shot))
                        g.CopyFromScreen(cap.Location, Point.Empty, cap.Size);

                    using (Bitmap big = VineDock.GlassPanel.BlurBitmap(shot, 40))
                        VineDock.LiquidGlass.ReplaceBackdrop(ref glassBlur, ref glassSharp, big, shot, from, new Size(lw, lh));
                }
                glassBounds = area;
            }
            catch (Exception ex) { Config.Log("glass backdrop " + def.Id + ": " + ex.Message); }
        }

        public bool TickDue
        {
            get
            {
                // Shelf cards redraw only when their content or hover changes. The
                // other cards either show live numbers or are cheap enough to tick.
                return def.Kind != WidgetKind.ShelfWork && def.Kind != WidgetKind.ShelfDocs;
            }
        }

        public void SetMinimumSize(Size value)
        {
            if (value.Width > 0 && value.Height > 0) minSize = value;
        }

        bool ShelfCard
        {
            get { return def.Kind == WidgetKind.ShelfWork || def.Kind == WidgetKind.ShelfDocs; }
        }

        public WidgetCardWindow(WidgetBoard painter, WidgetDef def, Rectangle bounds)
            : base(true)
        {
            this.painter = painter;
            this.def = def;
            Text = def.Name;
            Bounds = bounds;
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragOver += OnDragOver;
            DragDrop += OnDragDrop;
            BuildMenu();
            // Measure the bezel on the constructor path too: a brand new window never goes through
            // Place(), so a card that lives on the edge would otherwise start fully open.
            baseBounds = bounds;
            ApplySlip();
        }

        public string WidgetId
        {
            get { return def.Id; }
        }

        public bool IsDragging
        {
            get { return dragging; }
        }

        // ---- 1.8.2: parked cards slide away at the screen edge --------------------------------
        // A card left against the left or right bezel slides almost entirely off screen and keeps a
        // 6 px lip. Pointing at the lip slides it back; leaving it parks it again. The slide is
        // eased over ~15 ms steps instead of jumping, because a jump read as a glitch.
        const int SlipPeek = 10;
        const int SlipEdge = 18;
        Rectangle baseBounds;
        float slip;              // 0 = fully out, 1 = fully parked
        float slipTarget;
        int slipDir;             // -1 parked at the left edge, +1 at the right edge, 0 not parked
        DateTime slipFreeAt = DateTime.MinValue;
        System.Windows.Forms.Timer slipTimer;
        System.Windows.Forms.Timer slipHold;

        public bool IsParked { get { return slipDir != 0 && slip > 0.5f; } }

        internal Rectangle RestBounds { get { return baseBounds; } }
        internal Rectangle CardWork { get { return CardDisplay.WorkArea(Screen.FromRectangle(baseBounds)); } }

        protected override void OnDisplayScale(float previous, Rectangle suggested)
        {
            DropGlassBackdrop();
            if (placing) return;
            float ratio = DpiScale / previous;
            minSize = new Size((int)Math.Round(minSize.Width*ratio), (int)Math.Round(minSize.Height*ratio));
            if (dragging)
            {
                suggested.Location = DragPosition(Cursor.Position, suggested.Size);
                Bounds = suggested;
            }
            else
            {
                baseBounds = CardDisplay.Fit(suggested,CardDisplay.WorkArea(Screen.FromRectangle(suggested)));
                ApplySlip();
            }
            if (Visible) Render();
        }

        Point DragPosition(Point cursor, Size size)
        {
            return new Point(cursor.X-(int)Math.Round((dragCursor.X-dragOrigin.X)*size.Width/(double)Math.Max(1,dragSize.Width)),
                cursor.Y-(int)Math.Round((dragCursor.Y-dragOrigin.Y)*size.Height/(double)Math.Max(1,dragSize.Height)));
        }

        public void Place(Rectangle bounds)
        {
            if (dragging || resizing) return;
            placing = true;
            try { baseBounds = bounds; ApplySlip(); }
            finally { placing = false; }
        }

        void ApplySlip()
        {
            if (baseBounds.Width <= 0) return;
            Rectangle wa = Screen.FromRectangle(baseBounds).WorkingArea;
            int dir = 0;
            // Opt-in per card. A card that ships in the default rail sits near the bezel too, and
            // auto-hiding it would look like the widget vanished on first launch; only a card the
            // user actually dropped on the edge learns the trick, and the setting sticks.
            if (Config.Get("card-park-" + def.Id, "") == "1")
            {
                if (baseBounds.Left <= wa.Left + SlipEdge) dir = -1;
                else if (baseBounds.Right >= wa.Right - SlipEdge) dir = 1;
            }
            // A shared bezel is not a hiding place. Moving the hidden portion
            // onto the neighbouring monitor would also change the window DPI.
            if (dir != 0)
            {
                Rectangle parked = baseBounds;
                parked.Offset(dir * Math.Max(0,baseBounds.Width-SlipPeek), 0);
                Screen owner = Screen.FromRectangle(baseBounds);
                foreach (Screen other in Screen.AllScreens)
                    if (other.DeviceName != owner.DeviceName && other.Bounds.IntersectsWith(parked)) { dir = 0; break; }
            }
            if (dir != slipDir)
            {
                // The card moved off the bezel: it must be fully visible again.
                slipDir = dir;
                slip = 0f;
                slipTarget = 0f;
                if (slipTimer != null) slipTimer.Stop();
            }
            if (slipDir != 0 && slip == 0f && slipTarget == 0f && !pointerInside &&
                DateTime.Now >= slipFreeAt)
            {
                // A card that already lives on the bezel starts parked. Without this it came back
                // fully open after every restart — the mouse was never over it, so no leave event
                // ever asked it to hide again.
                slip = 1f;
                slipTarget = 1f;
            }
            Bounds = SlipBounds();
        }

        Rectangle SlipBounds()
        {
            if (slipDir == 0 || slip <= 0.001f) return baseBounds;
            int travel = Math.Max(0, baseBounds.Width - SlipPeek);
            int dx = (int)Math.Round(travel * Math.Min(1f, Math.Max(0f, slip))) * slipDir;
            return new Rectangle(baseBounds.X + dx, baseBounds.Y, baseBounds.Width, baseBounds.Height);
        }

        void SlipTo(float target)
        {
            if (slipDir == 0) return;
            if (DateTime.Now < slipFreeAt) return;
            if (Math.Abs(slipTarget - target) < 0.001f && slipTimer != null && slipTimer.Enabled) return;
            slipTarget = target;
            if (slipTimer == null)
            {
                slipTimer = new System.Windows.Forms.Timer();
                slipTimer.Interval = 15;
                slipTimer.Tick += delegate
                {
                    float diff = slipTarget - slip;
                    if (Math.Abs(diff) <= 0.004f)
                    {
                        slip = slipTarget;
                        slipTimer.Stop();
                    }
                    else
                    {
                        slip += diff * 0.34f;
                    }
                    Rectangle next = SlipBounds();
                    if (next != Bounds) Bounds = next;
                    if (!slipTimer.Enabled)
                    {
                        try { Render(); } catch { }
                    }
                };
            }
            if (!slipTimer.Enabled) slipTimer.Start();
        }

        void ScheduleSlipAway()
        {
            if (slipDir == 0) return;
            if (slipHold == null)
            {
                slipHold = new System.Windows.Forms.Timer();
                slipHold.Interval = 520;
                slipHold.Tick += delegate
                {
                    slipHold.Stop();
                    if (!pointerInside && !dragging && !resizing && !itemDragging) SlipTo(1f);
                };
            }
            slipHold.Stop();
            slipHold.Start();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (slipHold != null) slipHold.Stop();
            SlipTo(0f);
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            // Keep the layered surface attached to the card while the user drags or
            // resizes it. Without this the DWM can leave the new position blank.
            if (Visible && IsHandleCreated && (dragging || resizing))
            {
                try { Render(); } catch { }
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // owner kept off the desktop window: an owned no-activate window spends a click trying to
                // activate its owner, so buttons never saw a mouse down while hover still worked.
                // LowerToBottom() alone keeps the card under normal windows.
            Native.LowerToBottom(Handle);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible)
            {
                // owner kept off the desktop window: an owned no-activate window spends a click trying to
                // activate its owner, so buttons never saw a mouse down while hover still worked.
                // LowerToBottom() alone keeps the card under normal windows.
                Native.LowerToBottom(Handle);
            }
        }

        protected override void Draw(Graphics g, float width, float height)
        {
            Ink.ScreenOrigin=Location;
            Ink.ScreenArea=Screen.FromControl(this).Bounds;
            try{painter.DrawCardTo(g,def.Id,width,height,pointerInside,glassBlur,glassSharp);}
            finally{Ink.ScreenArea=Rectangle.Empty;}
            // A quiet Windows-style resize grip: the card can be scaled from the
            // bottom-right corner, and the three strokes make that discoverable.
            // The clock is a transparent round face, so the strokes would sit on the
            // wallpaper as stray marks; it keeps the invisible corner hit target only.
            if (def.Kind == WidgetKind.Clock) return;
            ThemePalette theme = Themes.Get(VineDock.VineWidgetTheme.CurrentWidgetTheme());
            if(theme.Id=="invisible")return;
            using (Pen pen = new Pen(Color.FromArgb(64, theme.Muted), 1.1f))
            {
                float right = width - 7f;
                float bottom = height - 7f;
                for (int i = 0; i < 3; i++)
                {
                    float offset = i * 4.5f;
                    g.DrawLine(pen, right - offset - 4f, bottom - offset,
                        right - offset, bottom - offset - 4f);
                }
            }
        }

        void BuildMenu()
        {
            menu = new ContextMenuStrip();
            if (def.Kind == WidgetKind.GithubHot)
            {
                ToolStripMenuItem refreshItem = new ToolStripMenuItem("刷新热榜");
                refreshItem.Click += delegate { GithubHot.Refresh(Config.GithubRank); painter.Render(); };
                menu.Items.Add(refreshItem);
                ToolStripMenuItem rankItem = new ToolStripMenuItem("榜单");
                ToolStripMenuItem topItem = new ToolStripMenuItem("总榜");
                topItem.Click += delegate { SetGithubRank("top"); };
                ToolStripMenuItem newItem = new ToolStripMenuItem("近 30 天新星");
                newItem.Click += delegate { SetGithubRank("new"); };
                rankItem.DropDownItems.Add(topItem);
                rankItem.DropDownItems.Add(newItem);
                menu.Items.Add(rankItem);
                menu.Items.Add(new ToolStripSeparator());
                menu.Opening += delegate
                {
                    topItem.Checked = Config.GithubRank == "top";
                    newItem.Checked = Config.GithubRank == "new";
                    bool loading = GithubHot.IsLoading(Config.GithubRank);
                    int wait=GithubHot.WaitSeconds(Config.GithubRank);
                    refreshItem.Text = loading ? "正在刷新…" : wait>0 ? wait+" 秒后可刷新" : "刷新热榜";
                    refreshItem.Enabled = !loading && wait==0;
                };
            }
            ToolStripMenuItem settings = new ToolStripMenuItem("打开组件设置");
            settings.Click += delegate
            {
                try
                {
                    WidgetSettingsPanel.OpenTab = 1;
                    VineDock.SettingsForm.ShowSettings("widgets");
                }
                catch (Exception ex) { Config.Log("Open widget settings: " + ex.Message); }
            };
            menu.Items.Add(settings);

            ToolStripMenuItem hide = new ToolStripMenuItem("隐藏这张卡片");
            hide.Click += delegate
            {
                Config.SetVisible(def.Id, false);
                Program.Apply();
            };
            menu.Items.Add(hide);

            menu.Items.Add(new ToolStripSeparator());
            var edit=new ToolStripMenuItem("开始编辑桌面布局");
            var cancel=new ToolStripMenuItem("取消编辑并恢复全部位置");
            edit.Click+=delegate {
                if(Config.EditingLayout)Config.EndLayoutEdit(true);else Config.BeginLayoutEdit();
                Program.Apply();
            };
            cancel.Click+=delegate {Config.EndLayoutEdit(false);Program.Apply();};
            menu.Opening+=delegate {
                edit.Text=Config.EditingLayout?"完成编辑并保存布局":"开始编辑桌面布局";
                cancel.Visible=Config.EditingLayout;
                hide.Enabled=settings.Enabled=!Config.EditingLayout;
            };
            menu.Items.Add(edit);
            menu.Items.Add(cancel);
            var undo=new ToolStripMenuItem("撤销上次布局调整");
            undo.Click+=delegate { Config.UndoLayout(); Program.Apply(); };
            menu.Opening+=delegate { undo.Enabled=Config.CanUndo; };
            menu.Items.Add(undo);
            var layouts=new ToolStripMenuItem("桌面布局");
            string[] slots={"工作","娱乐","游戏"};
            for(int i=0;i<slots.Length;i++) {
                int slot=i;
                var entry=new ToolStripMenuItem(slots[slot]);
                var use=new ToolStripMenuItem("应用位置、大小和锁定状态");
                use.Click+=delegate { Config.LoadLayout(slot); Program.Apply(); };
                entry.DropDownOpening+=delegate { use.Enabled=Config.HasLayout(slot); };
                entry.DropDownItems.Add(use);
                entry.DropDownItems.Add("保存当前布局",null,delegate {
                    if(Config.HasLayout(slot) && VineDock.TopMostBox.Show("覆盖已保存的“"+slots[slot]+"”布局？",
                        "桌面布局",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK) return;
                    Config.SaveLayout(slot);
                });
                layouts.DropDownItems.Add(entry);
            }
            layouts.DropDownItems.Add(new ToolStripSeparator());
            layouts.DropDownItems.Add("锁定所有可见组件",null,delegate { Config.PinVisible(true); Program.Apply(); });
            layouts.DropDownItems.Add("解锁所有可见组件",null,delegate { Config.PinVisible(false); Program.Apply(); });
            menu.Opening+=delegate { layouts.Enabled=!Config.EditingLayout; };
            menu.Items.Add(layouts);
            ToolStripMenuItem reset = new ToolStripMenuItem("恢复默认位置");
            reset.Click += delegate
            {
                Config.RememberLayout();
                Config.Set("card-pos-" + def.Id, "");
                Program.Apply();
            };
            menu.Items.Add(reset);
            ToolStripMenuItem resetSize = new ToolStripMenuItem("恢复默认大小");
            resetSize.Click += delegate
            {
                Config.RememberLayout();
                Config.Set("card-size-" + def.Id, "");
                Program.Apply();
            };
            menu.Items.Add(resetSize);
            ContextMenuStrip = menu;
        }

        void SetGithubRank(string rank)
        {
            Config.GithubRank = rank;
            GithubHot.Ensure(Config.GithubRank);
            painter.Render();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (def.Kind == WidgetKind.GithubHot && e.Delta != 0)
            {
                painter.ScrollGithub(e.Delta>0 ? -1 : 1);
                if(repoHint!=null) { repoHint.RemoveAll(); hintText=""; }
                Render();
                return;
            }
            if ((def.Kind == WidgetKind.ShelfWork || def.Kind == WidgetKind.ShelfDocs) && e.Delta != 0)
            {
                if (painter.ScrollShelfPageById(def.Id, e.Delta > 0 ? -1 : 1)) return;
            }
            base.OnMouseWheel(e);
        }

        bool NearResizeCorner(Point point)
        {
            float edge = 26f * Math.Max(1f, DpiScale);
            return point.X >= ClientSize.Width - edge && point.Y >= ClientSize.Height - edge;
        }

        void PrepareAction(int actionId)
        {
            // The card windows are physical desktop windows even in a DPI-virtualized
            // process, so clamp against the board window itself instead of Screen
            // (Screen reports the virtual 3840 width and can put the popup off-screen).
            Rectangle work = painter.Bounds;
            int x = Bounds.Right + 10;
            int y = Math.Max(work.Top + 8, Math.Min(Bounds.Top + 78, work.Bottom - 430));
            if (x + 340 > work.Right)
            {
                // Rightmost cards have no room to the right; drop the chooser below
                // instead of covering the neighbouring widget on the left.
                x = Math.Max(work.Left + 8, Bounds.Left);
                y = Math.Min(Bounds.Bottom + 12, work.Bottom - 430);
            }
            Rectangle field = Rectangle.Empty;
            RectangleF local = painter.ActionRectInCard(def.Id, actionId);
            if (local.Width > 0f && local.Height > 0f)
            {
                float dpi = Math.Max(0.01f, DpiScale);
                field = new Rectangle(
                    Bounds.X + (int)Math.Round(local.X * dpi),
                    Bounds.Y + (int)Math.Round(local.Y * dpi),
                    (int)Math.Round(local.Width * dpi),
                    (int)Math.Round(local.Height * dpi));
            }
            painter.PrepareCardAction(def.Id, new Point(x, y), field);
        }

        // Right-click menu for a Desktop file row. Delete asks once first: the row is a live view
        // of the user's Desktop, and a mis-aimed right click must not quietly move a file away.
        void ShowDeskFileMenu(string path)
        {
            try
            {
                if(repoHint!=null) { repoHint.Dispose(); repoHint=null; }
                if (menu != null) { menu.Dispose(); menu = null; }
                menu = new ContextMenuStrip();
                menu.ShowImageMargin = false;
                ToolStripMenuItem open = new ToolStripMenuItem("打开");
                open.Click += delegate { try { VineDock.ShellOpen.Open(path); } catch { } };
                ToolStripMenuItem locate = new ToolStripMenuItem("在文件夹中显示");
                locate.Click += delegate { try { VineDock.ShellOpen.Locate(path); } catch { } };
                ToolStripMenuItem delete = new ToolStripMenuItem("移到回收站");
                delete.Click += delegate
                {
                    try
                    {
                        // TopMostBox, not MessageBox.Show(this, …): the card is a layered
                        // NOACTIVATE window, so a dialog owned by it can drop behind whatever the
                        // user had in front and the delete would look like it did nothing.
                        DialogResult answer = VineDock.TopMostBox.Show(
                            "要把「" + System.IO.Path.GetFileName(path) + "」移到回收站吗？",
                            "VineDock", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                        // Same reason: closing the dialog must not leave the card on top.
                        Native.LowerToBottom(Handle);
                        if (answer != DialogResult.Yes) return;
                        painter.DeleteDeskFile(path);
                    }
                    catch { }
                };
                menu.Items.Add(open);
                menu.Items.Add(locate);
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(delete);
                // A popup takes the owner to the top of the z order when it closes, which would
                // leave the card floating over every app. The card belongs at the desktop layer.
                menu.Closed += delegate { try { Native.LowerToBottom(Handle); } catch { } };
                menu.Show(Cursor.Position);
            }
            catch { }
        }

        // While a card is being dragged or resized, Esc abandons the gesture and puts the card
        // back exactly where it was, without saving anything. The timer runs only during the
        // gesture: a layered no-activate window never receives key events, so the key state is
        // sampled while the mouse button is held.
        System.Windows.Forms.Timer dragEscTimer;
        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vk);

        void StartDragEscWatch()
        {
            if (dragEscTimer == null)
            {
                dragEscTimer = new System.Windows.Forms.Timer();
                dragEscTimer.Interval = 40;
                dragEscTimer.Tick += delegate { CheckDragEscape(); };
            }
            dragEscTimer.Start();
        }

        void StopDragEscWatch()
        {
            if (dragEscTimer != null) dragEscTimer.Stop();
        }

        void CheckDragEscape()
        {
            if (!dragging && !resizing) { StopDragEscWatch(); return; }
            if ((GetAsyncKeyState(0x1B) & 0x8000) == 0) return;
            CancelDragInProgress();
        }

        void CancelDragInProgress()
        {
            StopDragEscWatch();
            if (resizing)
            {
                resizing = false;
                resized = false;
                Bounds = resizeStartBounds;
                Cursor = Cursors.Default;
            }
            if (dragging)
            {
                dragging = false;
                moved = false;
                Bounds = new Rectangle(dragOrigin,dragSize);
            }
            snappedX = false;
            snappedY = false;
            Capture = false;
            WidgetGuides.Hide();
            try { Render(); } catch { }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            // A parked card is only a lip on screen: the first press slides it back out and does
            // nothing else, otherwise the same click would also start a drag from the bezel.
            if (IsParked)
            {
                slipFreeAt = DateTime.Now.AddMilliseconds(600);
                SlipTo(0f);
                return;
            }
            if (e.Button == MouseButtons.Right)
            {
                // 「常用文档」 lists real Desktop files, so it also offers the one thing a file list
                // needs: a way to put a file away. Everything else on the card stays read-only.
                if (def.Kind == WidgetKind.ShelfDocs)
                {
                    int rightId = painter.ActionAtLocalPoint(def.Id, ToLogical(e.Location));
                    string rightPath;
                    int rightGroup;
                    if (painter.DeskItemPath(rightId, out rightPath, out rightGroup))
                        ShowDeskFileMenu(rightPath);
                }
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                WidgetGuides.Hide();
                snappedX = false;
                snappedY = false;
                // 1.9.18: the pushpin actually locks the card now. Dragging and resizing only
                // start on an unpinned card. 1.9.19: the click itself must still reach the pin
                // (otherwise a locked card could never be unlocked) and a shelf file must still
                // open, so the press is remembered and resolved on mouse-up instead of being
                // dropped here — and `dragging` stays false so nothing moves in between.
                int pressed=painter.ActionAtLocalPoint(def.Id,ToLogical(e.Location));
                if(def.Kind==WidgetKind.GithubHot && (pressedRepo=painter.PaintedRepo(pressed))!=null) {
                    tapStart=e.Location;
                    Capture=true;
                    return;
                }
                if (Config.Pinned(def.Id) || (pressed>=WidgetBoard.ShelfPageBase && pressed<WidgetBoard.ShelfAddBase) || pressed==WidgetBoard.ShelfFindBase || pressed==WidgetBoard.ShelfFindBase+1)
                {
                    tapOnly = true;
                    tapStart = e.Location;
                    return;
                }
                int action = painter.ActionAtLocalPoint(def.Id, ToLogical(e.Location));
                bool shelf = def.Kind == WidgetKind.ShelfWork || def.Kind == WidgetKind.ShelfDocs;
                if (shelf && action >= WidgetBoard.ShelfItemBase && action < WidgetBoard.ShelfRemoveBase)
                {
                    int encoded = action - WidgetBoard.ShelfItemBase;
                    itemDragging = true;
                    itemMoved = false;
                    itemShelf = encoded / WidgetBoard.ShelfStride;
                    itemIndex = encoded % WidgetBoard.ShelfStride;
                    itemStart = e.Location;
                    Capture = true;
                    return;
                }
                if (NearResizeCorner(e.Location))
                {
                    resizing = true;
                    resized = false;
                    resizeStartBounds = Bounds;
                    resizeStartCursor = Cursor.Position;
                    Capture = true;
                    StartDragEscWatch();
                    return;
                }
                dragging = true;
                moved = false;
                dragCursor = Cursor.Position;
                dragOrigin = Location;
                dragSize = Size;
                Capture = true;
                StartDragEscWatch();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            // The pushpin (and only the pushpin) follows the pointer: entering the card
            // repaints it in, so the lock control is one hover away without decorating
            // the desktop when nobody is pointing at it.
            if (!pointerInside)
            {
                pointerInside = true;
                try { Render(); } catch { }
            }
            if (itemDragging)
            {
                if (!itemMoved && Math.Abs(e.X - itemStart.X) + Math.Abs(e.Y - itemStart.Y) < 4) return;
                itemMoved = true;
                Cursor = Cursors.SizeNS;
                return;
            }
            if (resizing)
            {
                painter.SetHoverAction(-1);
                Point cursor = Cursor.Position;
                float dpi = Math.Max(1f, DpiScale);
                float zoom = Math.Max(0.70f, Config.Scale);
                int dx = cursor.X - resizeStartCursor.X;
                int dy = cursor.Y - resizeStartCursor.Y;
                if (!resized && Math.Abs(dx) + Math.Abs(dy) < 2) return;
                resized = true;
                int minW = minSize.Width > 0 ? minSize.Width : (int)Math.Round(Config.MinCardW * dpi * zoom);
                int minH = minSize.Height > 0 ? minSize.Height : (int)Math.Round(Config.MinCardH * dpi * zoom);
                int w = Math.Max(minW, resizeStartBounds.Width + dx);
                int h = Math.Max(minH, resizeStartBounds.Height + dy);
                w = Math.Min(w, (int)Math.Round(Config.MaxCardW * dpi * zoom * Config.UiScale()));
                h = Math.Min(h, (int)Math.Round(Config.MaxCardH * dpi * zoom * Config.UiScale()));

                Rectangle resizeProposed = new Rectangle(resizeStartBounds.X, resizeStartBounds.Y, w, h);
                int resizeTolerance = Math.Max(4, (int)Math.Round(9f * dpi));
                int? resizeGuideX, resizeGuideY;
                Rectangle resizeSnapped = WidgetAlign.SnapResize(
                    resizeProposed, painter.VisibleCardBounds(def.Id), resizeTolerance,
                    out resizeGuideX, out resizeGuideY);
                w = Math.Max(minW, resizeSnapped.Width);
                h = Math.Max(minH, resizeSnapped.Height);
                if (w != resizeSnapped.Width) resizeGuideX = null;
                if (h != resizeSnapped.Height) resizeGuideY = null;
                if (ShelfCard)
                {
                    // Snap the width to whole columns, then keep exactly the height those
                    // columns need. Width, columns and height all come from the same tile
                    // grid, so the frame can never be wider than its grid (a black strip on
                    // the right) or taller than its last row (a black slab at the bottom).
                    int snappedW = painter.ShelfCardWidth(def.Id, w, dpi);
                    if (snappedW > 0)
                    {
                        w = Math.Max(minW, snappedW);
                        resizeGuideX = null;
                    }
                    int contentH = painter.ShelfCardHeight(def.Id, w, dpi, CardWork.Height);
                    if (contentH > 0)
                    {
                        h = contentH;
                        resizeGuideY = null;
                    }
                }
                Bounds = new Rectangle(resizeStartBounds.X, resizeStartBounds.Y, w, h);
                WidgetGuides.Show(resizeGuideX, resizeGuideY);
                return;
            }

            int action = painter.ActionAtLocalPoint(def.Id, ToLogical(e.Location));
            if(def.Kind==WidgetKind.GithubHot) {
                var repo=painter.PaintedRepo(action);
                int wait=action==WidgetBoard.GithubRefresh ? GithubHot.WaitSeconds(Config.GithubRank) : 0;
                string hint=repo!=null ? repo.Repo+"\n"+repo.Description :
                    action==WidgetBoard.GithubRefresh ? (wait>0 ? wait+" 秒后可刷新" : "刷新热榜") : "";
                if(hint!=hintText) {
                    if(repoHint==null) repoHint=new ToolTip { InitialDelay=450,AutoPopDelay=9000,ShowAlways=true };
                    repoHint.SetToolTip(this,hint);
                    hintText=hint;
                }
            }
            painter.SetHoverAction(action);
            // 1.9.19: a locked card cannot be resized, so the corner must not advertise a
            // resize cursor either — the arrow appeared but the drag did nothing.
            Cursor = (!Config.Pinned(def.Id) && NearResizeCorner(e.Location)) ? Cursors.SizeNWSE :
                (action >= 0 ? Cursors.Hand : Cursors.Default);
            if (!dragging) return;
            Point moveCursor = Cursor.Position;
            int moveX = moveCursor.X - dragCursor.X;
            int moveY = moveCursor.Y - dragCursor.Y;
            if (!moved && Math.Abs(moveX) + Math.Abs(moveY) < 3) return;
            moved = true;

            // Magnetic alignment against the other visible cards. The two thin
            // guide strips are shown only while an edge/centre actually locks on.
            Rectangle proposed = new Rectangle(DragPosition(moveCursor, Size), Size);
            List<Rectangle> others = painter.VisibleCardBounds(def.Id);
            int tolerance = Math.Max(4, (int)Math.Round(9f * Math.Max(1f, DpiScale)));
            int? guideX, guideY;
            Rectangle snapped = WidgetAlign.Snap(proposed, others, tolerance, out guideX, out guideY);
            snappedX = guideX.HasValue;
            snappedY = guideY.HasValue;
            Location = snapped.Location;
            WidgetGuides.Show(guideX, guideY);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (pointerInside)
            {
                pointerInside = false;
                try { Render(); } catch { }
            }
            try { painter.SetHoverAction(-1); } catch { }
            // Leaving a card parked on the bezel parks it again after a short grace period.
            ScheduleSlipAway();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && !itemDragging) WidgetGuides.Hide();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            StopDragEscWatch();
            if(pressedRepo!=null) {
                var repo=pressedRepo;
                pressedRepo=null;
                Capture=false;
                if(Math.Abs(e.X-tapStart.X)+Math.Abs(e.Y-tapStart.Y)<=6) WidgetBoard.OpenGithub(repo);
                return;
            }
            if (tapOnly)
            {
                // A pinned card: no drag, no resize, but a click is still a click. Resolve it
                // here, and only when the pointer stayed put, so a failed drag on a locked card
                // never fires whatever happened to be under the press point.
                tapOnly = false;
                if (Math.Abs(e.X - tapStart.X) + Math.Abs(e.Y - tapStart.Y) <= 6)
                {
                    int tapAction = painter.ActionAtLocalPoint(def.Id, ToLogical(e.Location));
                    if (tapAction >= 0)
                    {
                        PrepareAction(tapAction);
                        painter.ActivateAction(tapAction);
                    }
                }
                return;
            }
            if (itemDragging)
            {
                itemDragging = false;
                Capture = false;
                if (itemMoved)
                {
                    painter.DropShelfItem(itemShelf, itemIndex, Cursor.Position);
                }
                else
                {
                    int action = painter.ActionAtLocalPoint(def.Id, ToLogical(e.Location));
                    // The first click of a double-click has already launched the
                    // shelf item. Suppress the second MouseUp so Explorer-style
                    // double-clicks open exactly one instance.
                    if (e.Clicks < 2 && action >= 0)
                    {
                        PrepareAction(action);
                        painter.ActivateAction(action);
                    }
                }
                itemMoved = false;
                return;
            }
            if (resizing)
            {
                resizing = false;
                Capture = false;
                Cursor = Cursors.Default;
                WidgetGuides.Hide();
                if (resized)
                {
                    float zoom = Math.Max(0.70f, Config.Scale);
                    // Shelf height already follows the column count during resize.
                    // Save the new geometry before a content refresh can restore the old size.
                    baseBounds = CardDisplay.Fit(Bounds,CardDisplay.WorkArea(Screen.FromRectangle(Bounds)));
                    Bounds = baseBounds;
                    Config.RememberLayout();
                    Config.StoreSize(def.Id, Width, Height, zoom, DpiScale / painter.DpiScale);
                    if (ShelfCard) painter.FitShelfCard(def.Id);
                    Render();
                }
                return;
            }
            if (!dragging) return;
            dragging = false;
            Capture = false;
            WidgetGuides.Hide();

            if (moved)
            {
                // Light magnetic grid: keeps hand placement exact but removes the
                // one-pixel jitter that makes a desktop look untidy. A guide-locked
                // axis keeps its exact alignment instead of jumping off the line.
                Point p = Location;
                if (!snappedX) p.X = (int)Math.Round(p.X / 8f) * 8;
                if (!snappedY) p.Y = (int)Math.Round(p.Y / 8f) * 8;
                Rectangle drop = new Rectangle(p, Size);
                Screen target = Screen.FromRectangle(drop);
                baseBounds = CardDisplay.Fit(drop, CardDisplay.WorkArea(target));
                slip = 0f;
                slipTarget = 0f;
                // Dropped on the bezel? Then this card learns to slide away there; dropped
                // anywhere else, it forgets the trick and stays fully visible.
                Rectangle slipArea = target.WorkingArea;
                bool edgeDrop = baseBounds.Left <= slipArea.Left + SlipEdge ||
                    baseBounds.Right >= slipArea.Right - SlipEdge;
                Config.RememberLayout();
                Config.StoreDrop(def.Id, baseBounds.Location, target, edgeDrop);
                slipFreeAt = DateTime.Now.AddMilliseconds(900);
                ApplySlip();
                // 1.8.2: the pin is gone, so dragging is the only way to place a card. Always save
                // the spot and switch hand layout on — otherwise the card springs back on restart
                // and the drag looks broken. Cards that were never dragged keep their rail slot.
                Render();
            }
            else
            {
                int action = painter.ActionAtLocalPoint(def.Id, ToLogical(e.Location));
                if (action >= 0)
                {
                    PrepareAction(action);
                    painter.ActivateAction(action);
                }
            }
            snappedX = false;
            snappedY = false;
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            try
            {
                // GitHub rows already open on the first click; do not pop settings afterwards.
                if (def.Kind == WidgetKind.GithubHot) return;
                // A shelf tile belongs to its file/app, not to the settings panel.
                // Before 1.4.52 every card double-click unconditionally opened
                // “小组件设置”, so double-clicking an app in 工作收纳框 / 常用文档
                // opened settings instead of the app.
                if (def.Kind == WidgetKind.ShelfWork || def.Kind == WidgetKind.ShelfDocs)
                {
                    int action = painter.ActionAtLocalPoint(def.Id, ToLogical(e.Location));
                    if (action >= WidgetBoard.ShelfItemBase && action < WidgetBoard.ShelfRemoveBase) return;
                }
                WidgetSettingsPanel.OpenTab = 1;
                VineDock.SettingsForm.ShowSettings("widgets");
            }
            catch { }
        }

        void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }

        void OnDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }

        void OnDragDrop(object sender, DragEventArgs e)
        {
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null) painter.DropShelfFiles(def.Id, paths);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ReleaseClock();
                if (menu != null) { menu.Dispose(); menu = null; }
                DropGlassBackdrop();
            }
            base.Dispose(disposing);
        }
    }
}
