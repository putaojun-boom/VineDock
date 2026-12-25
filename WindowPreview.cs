// Hover popup above a dock icon, styled like DockDoor: one app header, one card per window,
// each card with a title pill and macOS-style close / minimize / zoom dots. Click a card to focus its window.
// DWM on a separate non-layered window, clipped to each live surface.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VineDock
{
    sealed class WindowPreview : Form
    {
        static WindowPreview currentOpen;
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);

        const int TileW = 270, ThumbH = 160, CtrlH = 18, HeaderH = 34;
        const int Pad = 12, Gap = 10, HeaderGap = 8, Radius = 14;
        const int LightD = 10, LightGap = 6;
        internal const int ThumbDelayMs = 45;
        internal const int LeaveGraceMs = 220;
        const int SW_MAXIMIZE = 3, SW_MINIMIZE = 6, SW_RESTORE = 9;

        sealed class Tile { public IntPtr Window; public long Owner; public bool Blocked; public Rectangle Cell, Pill, ThumbArea; public bool Minimized; public string Title; public IntPtr Live; public int SourceW,SourceH; public Bitmap Shot; public DateTime ShotAt; }

        readonly List<Tile> tiles = new List<Tile>();
        readonly Bitmap appIcon;
        readonly string appName;
        readonly Action<IntPtr> focus;
        readonly Action closed;
        readonly Func<Point, bool> keepOpen; // true while the cursor is over the dock icon this popup belongs to
        readonly Font headerFont = Typography.Text(10.5f, Weight.Semibold);
        readonly Font bodyFont = Typography.Text(8.6f);
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly ThumbHost host;
        Surface surface;
        Bitmap backdrop;
        DateTime lastSync=DateTime.UtcNow;
        int retries=2;
        int hover = -1, lightHot = -1;
        bool wasDown = true;
        Point anchor; Rectangle full;   // anchor + bounds the backdrop covers
        bool dragMode;                  // opened while a file drag was in progress (button held)
        bool thumbsPending;             // titles paint first; live pictures attach on the next tick
        DateTime shownAt;
        int dwellIdx = -1; DateTime dwellSince;
        DateTime leftSince = DateTime.MinValue, lastPrune = DateTime.UtcNow;
        bool keyLeft, keyRight, keyEnter, keyEsc;
        bool keyboardMode;
        int page,capacity=1;
        Rectangle backPage,nextPage;
        int Pages {get{return Math.Max(1,(tiles.Count+capacity-1)/capacity);}}
        void SelectWindow(int index){
            if(tiles.Count==0)return;
            index=(index%tiles.Count+tiles.Count)%tiles.Count;
            keyboardMode=true;hover=index;lightHot=-1;
            if(index/capacity!=page){
                page=index/capacity;Layout(false);
                dwellIdx=-1;retries=2;
                if(Visible){host.Bounds=Bounds;SetupThumbs();}
            }
            if(Visible)Redraw();
        }
        void Wheel(int delta){
            if(tiles.Count>1 && delta!=0)SelectWindow((hover<0?page*capacity:hover)+(delta>0?-1:1));
        }
        protected override void OnMouseWheel(MouseEventArgs e){Wheel(e.Delta);}
        Point lastCursor; bool hasCursor;

        public WindowPreview(List<IntPtr> windows, Bitmap icon, string name, Point anchorTopCenter, Action<IntPtr> focus, Func<Point, bool> keepOpen, Action closed)
        {
            appIcon = icon == null ? null : new Bitmap(icon);
            appName = name ?? "";
            this.focus = focus; this.keepOpen = keepOpen; this.closed = closed;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;

            foreach (IntPtr h in windows)
            {
                if (!NativeMethods.IsWindow(h)) continue;
                tiles.Add(new Tile { Window = h, Owner = MinimizedDock.Owner(h), Minimized = NativeMethods.IsIconic(h), Title = WindowTitle(h) });
            }
            anchor = anchorTopCenter;
            Layout(false);
            full = Bounds;
            host = new ThumbHost(this);
            timer.Interval = 30;
            timer.Tick += (s, e) => Poll();
        }

        Rectangle CardBody(Tile t)
        {
            return new Rectangle(t.Cell.Left + 6, t.Cell.Top + CtrlH + 4, TileW - 12, ThumbH - 8);
        }

        static string WindowTitle(IntPtr hwnd)
        {
            try
            {
                var sb = new StringBuilder(300);
                Win32.GetWindowText(hwnd, sb, sb.Capacity);
                return sb.ToString().Trim();
            }
            catch { return ""; }
        }

        internal static Rectangle PlacePopup(Rectangle work,Point at,Size size){
            // Use the monitor's work area, including the offset of a side taskbar.
            int x=Math.Max(work.Left+4,Math.Min(at.X-size.Width/2,work.Right-size.Width-4));
            int y=Math.Max(work.Top+4,Math.Min(at.Y-size.Height,work.Bottom-size.Height-4));
            return ClampToWork(new Rectangle(x,y,size.Width,size.Height),work);
        }

        // Keeps a popup inside the work area of the monitor it was opened from, including negative-coordinate
        // secondary monitors and popups that become slightly wider after a card is removed.
        internal static Rectangle ClampToWork(Rectangle r, Rectangle work){
            int x=Math.Max(work.Left+4,Math.Min(r.Left,work.Right-4-r.Width));
            int y=Math.Max(work.Top+4,Math.Min(r.Top,work.Bottom-4-r.Height));
            return new Rectangle(x,y,r.Width,r.Height);
        }

        // Diagonal travel from a dock icon to the popup must stay inside one continuous corridor.
        // A plain rectangle around the popup misses the diagonal corner and closed the preview by accident.
        internal static bool BridgeContains(Rectangle popup, Point anchor, Point cursor){
            if (Rectangle.Inflate(popup,12,8).Contains(cursor)) return true;
            if (cursor.Y < popup.Bottom-12) return false;
            float bottom=popup.Bottom;
            float endY=Math.Max(bottom+120f,anchor.Y+90f);
            if (cursor.Y>endY) return false;
            float popupCenter=(popup.Left+popup.Right)/2f;
            float t=Math.Max(0f,Math.Min(1f,(cursor.Y-bottom)/Math.Max(1f,endY-bottom)));
            float centerX=popupCenter+(anchor.X-popupCenter)*Math.Min(1f,t*2.2f);
            float half=Math.Max(popup.Width/2f*(1f-t)+34f,52f);
            return Math.Abs(cursor.X-centerX)<=half;
        }

        new void Layout(bool shrink)
        {
            var space=Screen.FromPoint(anchor).WorkingArea;
            int allowed=Math.Max(1,Math.Min(4,(space.Width-40-Pad*2+Gap)/(TileW+Gap)));
            int maxRows=Math.Max(1,Math.Min(2,(Math.Min(anchor.Y,space.Bottom-4)-space.Top-2*Pad-HeaderH-HeaderGap-6+Gap)/(CtrlH+ThumbH+Gap)));
            capacity=allowed*maxRows;
            page=Math.Min(page,Pages-1);
            int n=Math.Max(1,Math.Min(tiles.Count,capacity));
            int perRow=Math.Min(allowed,n);
            int rowsN = (n + perRow - 1) / perRow;
            int cardH = CtrlH + ThumbH;
            int width = Pad * 2 + perRow * TileW + (perRow - 1) * Gap;
            int height = Pad * 2 + HeaderH + HeaderGap + rowsN * cardH + (rowsN - 1) * Gap;
            for (int i = 0; i < tiles.Count; i++)
            {
                int local=i-page*capacity;
                if(local<0 || local>=capacity){
                    Tile far=tiles[i];
                    far.Cell=far.Pill=far.ThumbArea=Rectangle.Empty;
                    ReleaseThumb(far);
                    if(far.Shot!=null){far.Shot.Dispose();far.Shot=null;}
                    continue;
                }
                int r=local/perRow,c=local%perRow;
                int rowCount = Math.Min(perRow, tiles.Count - page * capacity - r * perRow); // centre a short last row
                int x0 = Pad + (perRow - rowCount) * (TileW + Gap) / 2;
                Tile t = tiles[i];
                int cellY = Pad + HeaderH + HeaderGap + r * (cardH + Gap);
                t.Cell = new Rectangle(x0 + c * (TileW + Gap), cellY, TileW, cardH);
                int lightTotal = 3 * LightD + 2 * LightGap;
                t.Pill = new Rectangle(t.Cell.Right - 8 - lightTotal, t.Cell.Top + 4, lightTotal, CtrlH);
                t.ThumbArea = CardBody(t);
            }
            var placed=PlacePopup(space,anchor,new Size(width,height));
            int left=placed.Left,top=placed.Top;
            if (shrink) { left = Math.Max(full.Left, Math.Min(left, full.Right - width)); top = full.Bottom - height; }
            var clamped=ClampToWork(new Rectangle(left,top,width,height),space);
            Bounds = clamped;
            backPage=Pages>1?new Rectangle(width-119,Pad,32,HeaderH):Rectangle.Empty;
            nextPage=Pages>1?new Rectangle(width-43,Pad,32,HeaderH):Rectangle.Empty;
        }

        static bool Current(Tile t)
        {
            return t.Owner != 0 && t.Owner == MinimizedDock.Owner(t.Window);
        }

        // Only the visibility check in Poll can confirm closure. The app may ask to save or cancel.
        void CloseTile(int i)
        {
            Tile t = tiles[i];
            if (!Current(t)) { RemoveDead(i); return; }
            try { Win32.PostMessage(t.Window, WinUtil.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); } catch { }
            lastPrune = DateTime.MinValue;
        }

        void MinimizeTile(int i)
        {
            Tile t = tiles[i];
            if (!Current(t)) { RemoveDead(i); return; }
            if (!NativeMethods.IsIconic(t.Window)) DockForm.MinimizeSafely(t.Window);
            lastSync=DateTime.MinValue;
            Redraw();
        }

        void MaximizeTile(int i)
        {
            Tile t = tiles[i];
            if (!Current(t)) { RemoveDead(i); return; }
            NativeMethods.ShowWindowAsync(t.Window, Win32.IsZoomed(t.Window) ? SW_RESTORE : SW_MAXIMIZE);
            focus(t.Window);
            Redraw();
        }

        // Drops tile i (its window is closing or gone) and relayouts; the card hides when none remain.
        void RemoveDead(int i)
        {
            Tile t = tiles[i];
            if (t.Shot != null) { t.Shot.Dispose(); t.Shot = null; }
            ReleaseThumb(t);
            tiles.RemoveAt(i);
            hover = -1; lightHot = -1; keyboardMode = false;
            if (tiles.Count == 0) { Close(); return; }
            Layout(true);
            // Re-pick the hovered tile at the new layout so its border is drawn straight away.
            try
            {
                NativeMethods.POINT cp; NativeMethods.GetCursorPos(out cp);
                Point c = new Point(cp.X - Bounds.Left, cp.Y - Bounds.Top);
                for (int k = 0; k < tiles.Count; k++) if (tiles[k].Cell.Contains(c)) { hover = k; break; }
            }
            catch { }
            if (backdrop != null)
            {
                try
                {
                    var nb = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using (Graphics bg = Graphics.FromImage(nb)) bg.DrawImage(backdrop, new Rectangle(0, 0, Width, Height),
                        new Rectangle(Left - full.Left, Top - full.Top, Width, Height), GraphicsUnit.Pixel);
                    backdrop.Dispose(); backdrop = nb;
                }
                catch { }
            }
            full = Bounds;
            if (surface != null) { surface.Dispose(); surface = null; }
            host.Bounds = Bounds;
            SetupThumbs();
            Redraw();
        }

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x80 | 0x08000000; return cp; }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        public new void Show()
        {
            if (currentOpen != null && !ReferenceEquals(currentOpen, this) && !currentOpen.IsDisposed)
            {
                try { currentOpen.Close(); } catch { }
            }
            currentOpen = this;
            // Grab the blurred desktop at the final position, right before the window appears.
            try
            {
                using (var shot = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                {
                    using (Graphics sg = Graphics.FromImage(shot)) sg.CopyFromScreen(Bounds.Location, Point.Empty, Bounds.Size);
                    if (backdrop != null) backdrop.Dispose();
                    backdrop = GlassPanel.BlurBitmap(shot, 20);
                }
            }
            catch { backdrop = null; }
            dragMode = (Win32.GetAsyncKeyState(0x01) & 0x8000) != 0;
            host.Bounds = Bounds;
            // Paint the shell and titles first (fast). SetupThumbs runs from Poll after ThumbDelayMs so a
            // slow frame grab cannot delay the first visible feedback.
            base.Show();
            host.Show(this);
            Redraw();
            shownAt = DateTime.UtcNow;
            thumbsPending = true;
            timer.Start();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ThumbProps {
            public uint Flags;
            public Win32.RECT Dest,Source;
            public byte Opacity;
            public int Visible,ClientOnly;
        }
        [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr source,out IntPtr id);
        [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr id);
        [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr id,out Size size);
        [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr id,ref ThumbProps props);
        static void ReleaseThumb(Tile t){
            if(t.Live!=IntPtr.Zero){DwmUnregisterThumbnail(t.Live);t.Live=IntPtr.Zero;}
        }
        void SetupThumbs(){
            using(var cut=new Region()){
                cut.MakeEmpty();
                foreach(Tile t in tiles){
                    ReleaseThumb(t);
                    if(t.Cell.IsEmpty)continue;
                    t.Minimized=NativeMethods.IsIconic(t.Window);
                    t.Blocked = !Current(t) || MinimizedDock.Protected(t.Window);
                    if(t.Blocked){
                        if(t.Shot!=null){t.Shot.Dispose();t.Shot=null;}
                        continue;
                    }
                    // Prefer an actual saved frame over a minimized compositor placeholder.
                    if(t.Minimized && t.Shot==null)t.Shot=Grab(t.Window);
                    if(t.Minimized && t.Shot!=null)continue;
                    try{
                        IntPtr token;
                        if(DwmRegisterThumbnail(host.Handle,t.Window,out token)==0 && token!=IntPtr.Zero){
                            t.Live=token;
                            Size source;
                            if(DwmQueryThumbnailSourceSize(token,out source)==0 && source.Width>1 && source.Height>1){
                                t.SourceW=source.Width;t.SourceH=source.Height;
                                Rectangle r=Box(t,source.Width,source.Height);
                                var props=new ThumbProps{Flags=1|4|8,Opacity=255,Visible=1,
                                    Dest=new Win32.RECT{Left=r.Left,Top=r.Top,Right=r.Right,Bottom=r.Bottom}};
                                if(DwmUpdateThumbnailProperties(token,ref props)==0){
                                    cut.Union(r);
                                    if(t.Shot!=null){t.Shot.Dispose();t.Shot=null;}
                                    continue;
                                }
                            }
                            ReleaseThumb(t);
                        }
                    }catch(ExternalException){ReleaseThumb(t);}
                    if(!Visible && t.Shot==null)t.Shot=Grab(t.Window);
                }
                host.Region=cut.Clone();
            }
        }

        // Real pixels only. PrintWindow(PW_RENDERFULLCONTENT) is a synchronous cross-process request and is exactly what
        // leaves Chromium/CEF/Qt windows white or black, so it is never used here. A visible, uncovered window is read
        // off the screen before the popup appears; a minimized window borrows the picture taken as it went down. Anything
        // else shows the icon and title instead of a fake blank surface.
        static Bitmap Grab(IntPtr hwnd)
        {
            try
            {
                if (MinimizedDock.Protected(hwnd)) return null;
                // Minimized window bounds are placeholders. Fetch the saved frame before consulting geometry.
                if (NativeMethods.IsIconic(hwnd)) return MinimizedDock.Snap(hwnd);
                return MinimizedDock.VisibleFrame(hwnd, MinimizedDock.Owner(hwnd), false);
            }
            catch { return null; }
        }

        internal static bool Usable(Bitmap image) { return !IsBlank(image) && !IsGhost(image); }
        // True when every sampled pixel has the same colour: an empty frame rather than a real window.
        static bool IsBlank(Bitmap b)
        {
            int first = 0; bool has = false;
            int sx = Math.Max(1, b.Width / 12), sy = Math.Max(1, b.Height / 12);
            for (int y = 0; y < b.Height; y += sy)
                for (int x = 0; x < b.Width; x += sx)
                {
                    int c = b.GetPixel(x, y).ToArgb();
                    if (!has) { first = c; has = true; continue; }
                    if (Math.Abs(((c >> 16) & 0xFF) - ((first >> 16) & 0xFF)) > 10 ||
                        Math.Abs(((c >> 8) & 0xFF) - ((first >> 8) & 0xFF)) > 10 ||
                        Math.Abs((c & 0xFF) - (first & 0xFF)) > 10) return false;
                }
            return true;
        }

        // PrintWindow on a window that hides its surface answers with the shell's placeholder: a flat sheet (light grey,
        // white or black) carrying at most a small icon. One colour then covers nearly the whole frame. Real pages have
        // text, chrome and shading, so they stay well below the share; anything that looks like a blank sheet is
        // dropped and the card falls back to the app icon + title instead of showing an empty picture.
        static bool IsGhost(Bitmap b)
        {
            var hist = new Dictionary<int, int>();
            int n = 0;
            int sx = Math.Max(1, b.Width / 20), sy = Math.Max(1, b.Height / 20);
            for (int y = 0; y < b.Height; y += sy)
                for (int x = 0; x < b.Width; x += sx)
                {
                    int key = b.GetPixel(x, y).ToArgb() & 0xFFFFFF;
                    int v; hist.TryGetValue(key, out v); hist[key] = v + 1; n++;
                }
            int best = 0, bestKey = 0;
            foreach (var kv in hist) if (kv.Value > best) { best = kv.Value; bestKey = kv.Key; }
            if (n == 0) return false;
            int r = (bestKey >> 16) & 0xFF, gg = (bestKey >> 8) & 0xFF, bb = bestKey & 0xFF;
            int span = Math.Max(r, Math.Max(gg, bb)) - Math.Min(r, Math.Min(gg, bb));
            int share = best * 100 / n;
            if (span > 14) return false;                       // a coloured picture, not a blank sheet
            if (r <= 24) return share >= 88;                   // black frame
            if (r >= 232) return share >= 92;                  // white / light grey frame
            return false;
        }

        void RefreshShots(bool all)
        {
            bool dirty = false;
            // Screen grabs are cheap compared with the old cross-process PrintWindow call, so every card is filled now.
            int budget = all ? tiles.Count : 1;
            for (int i = 0; i < tiles.Count && budget > 0; i++)
            {
                Tile t = tiles[i];
                if(t.Cell.IsEmpty)continue;
                if (!all && i != hover && t.Shot != null) continue;
                if (!all && (DateTime.UtcNow - t.ShotAt).TotalMilliseconds < 900) continue;
                budget--;
                Bitmap nb = Grab(t.Window);
                t.ShotAt = DateTime.UtcNow;
                if (nb == null) continue;
                if (t.Shot != null) t.Shot.Dispose();
                t.Shot = nb; dirty = true;
            }
            if (dirty && IsHandleCreated && Visible) Redraw();
        }

        // Fits the window's picture inside the card body, keeping its aspect ratio.
        static Rectangle Box(Tile t, int sw, int sh)
        {
            Rectangle area = t.ThumbArea;
            int areaW = area.Width - 8, areaH = area.Height - 8;
            double s = Math.Min(Math.Min((double)areaW / sw, (double)areaH / sh), 1.0);
            int w = Math.Max(1, (int)(sw * s)), h = Math.Max(1, (int)(sh * s));
            return new Rectangle(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
        }

        Rectangle LightRect(Tile t, int index)
        {
            int x = t.Pill.Left + index * (LightD + LightGap);
            int y = t.Pill.Top + (t.Pill.Height - LightD) / 2;
            return new Rectangle(x, y, LightD, LightD);
        }

        // Returns 0 close, 1 minimize, 2 zoom; -1 when the cursor is not on one of the three dots.
        int LightAt(int tileIndex, Point c)
        {
            if (tileIndex < 0 || tileIndex >= tiles.Count) return -1;
            for (int i = 0; i < 3; i++) if (LightRect(tiles[tileIndex], i).Contains(c)) return i;
            return -1;
        }

        // Returns true when the click was consumed by a card or one of its traffic lights.
        bool ClickClient(Point c)
        {
            if(backPage.Contains(c) || nextPage.Contains(c)){
                int next=(page+(nextPage.Contains(c)?1:-1)+Pages)%Pages;
                SelectWindow(next*capacity);return true;
            }
            int idx = -1, light = -1;
            for (int i = 0; i < tiles.Count; i++) if (tiles[i].Cell.Contains(c)) { idx = i; break; }
            light = LightAt(idx, c);
            if (light == 0) { CloseTile(idx); return true; }
            if (light == 1) { MinimizeTile(idx); return true; }
            if (light == 2) { MaximizeTile(idx); return true; }
            if (idx >= 0)
            {
                if (!Current(tiles[idx])) { RemoveDead(idx); return true; }
                IntPtr w = tiles[idx].Window;
                Close();
                focus(w);
                return true;
            }
            return false;
        }

        internal void ClickAtScreen(Point sp)
        {
            if (!Bounds.Contains(sp)) return;
            wasDown = true;
            ClickClient(PointToClient(sp));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { wasDown = true; ClickClient(e.Location); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) wasDown = false;
        }

        void Poll()
        {
            // Titles paint before live or static thumbnails are attached.
            if(thumbsPending && (DateTime.UtcNow-shownAt).TotalMilliseconds>=ThumbDelayMs){
                thumbsPending=false;SetupThumbs();Redraw();
            }
            NativeMethods.POINT p; NativeMethods.GetCursorPos(out p);
            Point sp = new Point(p.X, p.Y);
            bool over = Bounds.Contains(sp) || BridgeContains(Bounds, anchor, sp);
            if (!over && !keepOpen(sp))
            {
                if (leftSince == DateTime.MinValue) leftSince = DateTime.UtcNow;
                if ((DateTime.UtcNow - leftSince).TotalMilliseconds >= LeaveGraceMs) { Close(); return; }
            }
            else leftSince = DateTime.MinValue;

            if ((DateTime.UtcNow - lastPrune).TotalMilliseconds >= 400)
            {
                lastPrune = DateTime.UtcNow;
                for (int i = tiles.Count - 1; i >= 0; i--)
                    if (!Current(tiles[i]) || (!NativeMethods.IsWindowVisible(tiles[i].Window) && !NativeMethods.IsIconic(tiles[i].Window))) { RemoveDead(i); if (IsDisposed || !Visible) return; }
            }
            if((DateTime.UtcNow-lastSync).TotalMilliseconds>=650){
                lastSync=DateTime.UtcNow;
                foreach(Tile t in tiles){
                    Size size;
                    if(t.Cell.IsEmpty)continue;
                    if(t.Blocked != MinimizedDock.Protected(t.Window) || t.Minimized!=NativeMethods.IsIconic(t.Window) ||
                      (t.Live!=IntPtr.Zero && (DwmQueryThumbnailSourceSize(t.Live,out size)!=0 || size.Width!=t.SourceW || size.Height!=t.SourceH)) ||
                      (!t.Blocked && t.Live==IntPtr.Zero && t.Shot==null && retries>0)){
                        if(retries>0)retries--;
                        SetupThumbs();Redraw();break;
                    }
                }
            }

            bool moved = !hasCursor || sp != lastCursor;
            if (moved) { keyboardMode = false; lastCursor = sp; hasCursor = true; }
            int idx = -1, light = -1;
            Point client = PointToClient(sp);
            if (over && !keyboardMode)
            {
                for (int i = 0; i < tiles.Count; i++) if (tiles[i].Cell.Contains(client)) { idx = i; break; }
                light = LightAt(idx, client);
            }
            else if (keyboardMode) idx = hover;
            if (idx != hover || light != lightHot) { hover = idx; lightHot = light; Redraw(); }
            // Arrow keys / Enter work without activating the popup (the dock and this window are no-activate).
            bool kLeft = (Win32.GetAsyncKeyState(0x25) & 0x8000) != 0;
            bool kRight = (Win32.GetAsyncKeyState(0x27) & 0x8000) != 0;
            bool kEnter = (Win32.GetAsyncKeyState(0x0D) & 0x8000) != 0;
            bool kEsc = (Win32.GetAsyncKeyState(0x1B) & 0x8000) != 0;
            if (kEsc && !keyEsc) { Close(); return; }
            if (kLeft && !keyLeft && tiles.Count > 0)
            {
                SelectWindow(hover<0?tiles.Count-1:hover-1);
            }
            if (kRight && !keyRight && tiles.Count > 0)
            {
                SelectWindow(hover<0?page*capacity:hover+1);
            }
            bool pressedEnter=kEnter && !keyEnter;
            keyLeft = kLeft; keyRight = kRight; keyEnter = kEnter; keyEsc = kEsc;
            if (pressedEnter && keyboardMode && hover >= 0 && hover < tiles.Count)
            {
                if (!Current(tiles[hover])) { RemoveDead(hover); return; }
                IntPtr w = tiles[hover].Window;
                Close();
                focus(w);
                return;
            }

            if (dragMode)
            {
                // Spring-loaded: resting a dragged file on a thumbnail brings that window forward so the drop can land on it.
                bool holding = (Win32.GetAsyncKeyState(0x01) & 0x8000) != 0;
                if (!holding) { dragMode = false; wasDown = false; return; }
                if (idx != dwellIdx) { dwellIdx = idx; dwellSince = DateTime.UtcNow; }
                else if (idx >= 0 && (DateTime.UtcNow - dwellSince).TotalMilliseconds >= 500)
                {
                    if (!Current(tiles[idx])) { RemoveDead(idx); return; }
                    IntPtr dw = tiles[idx].Window;
                    Close();
                    focus(dw);
                }
                return;
            }
            bool down = (Win32.GetAsyncKeyState(0x01) & 0x8000) != 0;
            if (down && !wasDown)
            {
                wasDown = true;
                if (ClickClient(client)) return;
            }
            wasDown = down;
        }

        void DrawHeader(Graphics g, Color text, Color muted)
        {
            Rectangle r = new Rectangle(Pad, Pad, Width - Pad * 2, HeaderH);
            if (appIcon != null)
            {
                int s = 24;
                g.DrawImage(appIcon, new Rectangle(r.Left, r.Top + (HeaderH - s) / 2, s, s));
            }
            var fmt = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            using(fmt)
            using(var tb=new SolidBrush(text)){
                string label=tiles.Count>1?appName+"  ·  "+tiles.Count+" 个窗口":appName;
                g.DrawString(Typography.Safe(label),headerFont,tb,new RectangleF(r.Left+32,r.Top,r.Width-(Pages>1?152:40),HeaderH),fmt);
                if(Pages>1){
                    fmt.Alignment=StringAlignment.Center;
                    g.DrawString("‹",headerFont,tb,backPage,fmt);
                    g.DrawString("›",headerFont,tb,nextPage,fmt);
                    g.DrawString((page+1)+"/"+Pages,bodyFont,tb,new Rectangle(backPage.Right,Pad,44,HeaderH),fmt);
                }
            }
        }

        void DrawLights(Graphics g, Tile t, int index)
        {
            Color[] colors =
            {
                Color.FromArgb(245, 255, 95, 88),
                Color.FromArgb(245, 255, 190, 58),
                Color.FromArgb(245, 66, 198, 94)
            };
            for (int i = 0; i < 3; i++)
            {
                Rectangle lr = LightRect(t, i);
                using (var b = new SolidBrush(colors[i])) g.FillEllipse(b, lr);
                using (var rim = new Pen(Color.FromArgb(150, 255, 255, 255), 1f))
                    g.DrawEllipse(rim, lr.Left + 0.5f, lr.Top + 0.5f, lr.Width - 1, lr.Height - 1);
                if (index == hover && lightHot == i)
                    using (var hot = new Pen(Color.FromArgb(235, 255, 255, 255), 1.5f))
                        g.DrawEllipse(hot, lr.Left - 2, lr.Top - 2, lr.Width + 4, lr.Height + 4);
            }
        }

        void Redraw()
        {
            if (!IsHandleCreated) return;
            if (surface == null) surface = new Surface(Width, Height);
            using (Graphics g = surface.Begin()) Paint(g);
            surface.Present(Handle, Left, Top, 255);
        }

        // Paints the whole card; kept free of the layered surface so a headless render can reuse it.
        new void Paint(Graphics g)
        {
            bool light = Theme.Light;
            Color text = light ? Palette.TextPrimary : Palette.TextPrimaryDark;
            Color muted = light ? Palette.TextSecondary : Palette.TextSecondaryDark;
            Color tileFill = light ? Palette.HoverLight : Palette.HoverDark;
            Color hotFill = light ? Palette.PressedLight : Palette.PressedDark;
            Color thumbFill = light ? Palette.HoverLight : Palette.HoverDark;
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                Typography.Prepare(g);
                GlassPanel.DrawLaunchpadGlass(g, new Rectangle(0, 0, Width - 1, Height - 1), Radius, backdrop, Point.Empty);
                DrawHeader(g, text, muted);
                for (int i = 0; i < tiles.Count; i++)
                {
                    Tile t = tiles[i];
                    if(t.Cell.IsEmpty)continue;
                    using (GraphicsPath cp = Layered.RoundedRect(new RectangleF(t.Cell.X, t.Cell.Y, t.Cell.Width, t.Cell.Height), Tokens.RadiusCard))
                    using (var cb = new SolidBrush(i == hover ? hotFill : tileFill))
                        g.FillPath(cb, cp);
                    using (GraphicsPath tp = Layered.RoundedRect(new RectangleF(t.ThumbArea.X, t.ThumbArea.Y, t.ThumbArea.Width, t.ThumbArea.Height), Tokens.RadiusControl))
                    using (var tb = new SolidBrush(thumbFill))
                        g.FillPath(tb, tp);
                    DrawLights(g, t, i);
                    if(tiles.Count>1){
                        using(var f=new StringFormat{LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
                        using(var b=new SolidBrush(i==hover?text:muted))
                            g.DrawString(Typography.Safe((i+1)+"  "+(string.IsNullOrEmpty(t.Title)?appName:t.Title)),Typography.PixelWeighted(12,Weight.Regular),b,
                                new Rectangle(t.Cell.X+10,t.Cell.Y,t.Cell.Width-76,CtrlH+3),f);
                    }
                    if(i==hover && t.Live!=IntPtr.Zero)
                        using(var bp=Layered.RoundedRect(new RectangleF(t.Cell.X+1,t.Cell.Y+1,t.Cell.Width-2,t.Cell.Height-2),Tokens.RadiusCard))
                        using(var pen=new Pen(Palette.Alpha(Palette.Accent,220),2f))g.DrawPath(pen,bp);

                    if(t.Live!=IntPtr.Zero)continue;
                    if (t.Shot != null)
                    {
                        Rectangle box = Box(t, t.Shot.Width, t.Shot.Height);
                        using (GraphicsPath clip = Layered.RoundedRect(new RectangleF(t.ThumbArea.X, t.ThumbArea.Y, t.ThumbArea.Width, t.ThumbArea.Height), Tokens.RadiusControl))
                        {
                            GraphicsState st = g.Save();
                            g.SetClip(clip);
                            g.DrawImage(t.Shot, box);
                            g.Restore(st);
                        }
                    }
                    else
                    {
                        // No snapshot at all (window hides its surface, or it is minimized and the app refuses
                        // PrintWindow): show the app icon plus the window title, so the card still says what it is.
                        int s = Math.Min(52, t.ThumbArea.Height - 46);
                        int iconY = t.ThumbArea.Top + (t.ThumbArea.Height - s) / 2 - 10;
                        if (appIcon != null && s > 0)
                            g.DrawImage(appIcon, new Rectangle(t.ThumbArea.Left + (t.ThumbArea.Width - s) / 2, iconY, s, s));
                        string cap = (t.Minimized?"已最小化":"预览不可用")+" · "+(string.IsNullOrEmpty(t.Title)?appName:t.Title);
                        var cf = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                        using (var cb = new SolidBrush(muted))
                            g.DrawString(Typography.Safe(cap), bodyFont, cb,
                                new RectangleF(t.ThumbArea.Left + 10, iconY + s + 6, t.ThumbArea.Width - 20, 20), cf);
                    }
                    if (i == hover)
                    {
                        using (var bp = Layered.RoundedRect(new RectangleF(t.Cell.X + 0.5f, t.Cell.Y + 0.5f, t.Cell.Width - 1, t.Cell.Height - 1), Tokens.RadiusCard))
                        using (var pen = new Pen(Palette.Alpha(Palette.Accent, 220), 2f))
                            g.DrawPath(pen, bp);
                    }
                }
            }
        }

        // "--preview-live <hwnd> <png>": renders one live card off-screen (never shown), so the real screen-capture
        // path can be checked without hovering the dock.
        public static int ShotLive(string handle, string png)
        {
            try
            {
                IntPtr h = (IntPtr)long.Parse(handle);
                using (var pv = new WindowPreview(new List<IntPtr> { h }, null, "Preview", new Point(700, 1200), x => { }, p => true, () => { }))
                using (var bmp = new Bitmap(pv.Width, pv.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    pv.RefreshShots(true);
                    using (Graphics g = Graphics.FromImage(bmp)) pv.Paint(g);
                    bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                }
                return 0;
            }
            catch (Exception ex) { Program.Log(ex); return 1; }
        }

        // "--preview-shot <png> <image>": renders one card off-screen from a saved picture, so the layout can be
        // checked without hovering the dock (a synthetic cursor does not open the popup).
        public static int ShotImage(string png, string imagePath)
        {
            try
            {
                using (var shot = (Bitmap)Image.FromFile(imagePath))
                using (var pv = new WindowPreview(new List<IntPtr>(), null, Path.GetFileNameWithoutExtension(imagePath), new Point(700, 1200), h => { }, p => true, () => { }))
                {
                    pv.tiles.Add(new Tile { Window = IntPtr.Zero, Title = Path.GetFileName(imagePath), Shot = new Bitmap(shot) });
                    pv.Layout(true);
                    using (var bmp = new Bitmap(pv.Width, pv.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(bmp)) pv.Paint(g);
                        bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                return 0;
            }
            catch (Exception ex) { Program.Log(ex); return 1; }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (ReferenceEquals(currentOpen, this)) currentOpen = null;
            timer.Stop();
            foreach (Tile t in tiles) { if (t.Shot != null) { t.Shot.Dispose(); t.Shot = null; } }
            foreach(Tile t in tiles)ReleaseThumb(t);
            host.Close();
            base.OnFormClosed(e);
            MemTrim.Soon(400);
            if (closed != null) closed();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach(Tile t in tiles)ReleaseThumb(t);
                timer.Dispose(); host.Dispose();
                if (surface != null) surface.Dispose();
                if (backdrop != null) backdrop.Dispose();
                if (appIcon != null) appIcon.Dispose();
                foreach (Tile t in tiles) if (t.Shot != null) { t.Shot.Dispose(); t.Shot = null; }
            }
            base.Dispose(disposing);
        }

        sealed class ThumbHost : Form
        {
            readonly bool layered;
            readonly WindowPreview owner;
            public ThumbHost(WindowPreview owner) : this(owner, false) { }
            public ThumbHost(WindowPreview owner, bool layered)
            {
                this.owner = owner;
                this.layered = layered;
                FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
                BackColor = Color.Black;
            }
            protected override void OnMouseWheel(MouseEventArgs e){if(owner!=null)owner.Wheel(e.Delta);}
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left && owner != null) owner.ClickAtScreen(PointToScreen(e.Location));
            }
            protected override CreateParams CreateParams
            {
                get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x08000000 | 0x20 | (layered ? 0x80000 : 0); return cp; } // tool, no-activate, transparent to mouse
            }
            protected override bool ShowWithoutActivation { get { return true; } }
        }
    }
}
