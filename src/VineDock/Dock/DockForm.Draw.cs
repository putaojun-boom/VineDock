// DockForm — Draw part.
// Split out of VineDockMain.cs. Same class, same members, no logic changes.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VineDock
{
    sealed partial class DockForm : Form
    {
        // Fully transparent pixels let clicks fall through to whatever is underneath.
        internal static bool DockHotEdge(Rectangle screen,Point mouse,int distance)
        {
            return screen.Contains(mouse) && mouse.Y>=screen.Bottom-Math.Max(1,distance);
        }

        void ReleaseDockImages()
        {
            if (tipLayout != null) { tipLayout.Dispose(); tipLayout = null; }
            if (lensStrip != null) { lensStrip.Dispose(); lensStrip = null; }
            foreach (var item in items) item.ReleaseSizes();
            lastScaleBuild = null;
        }

        void ReleaseHiddenDock()
        {
            ReleaseDockImages();
            if (surface != null) { surface.Dispose(); surface = null; }
        }

        void Redraw()
        {
            if (!ShowDockOn || sessionPaused || GameMode.On || !IsHandleCreated || Width <= 0 || Height <= 0) return;
            // A restore may paint before Show(), but a covered window never needs this work.
            if (!Visible && Fullscreen.StepAside) return;
            if (surface == null || surface.Width != Width || surface.Height != Height)
            {
                if (surface != null) surface.Dispose();
                surface = new Surface(Width, Height);
            }

            using (Graphics g = surface.Begin())
            {
                DrawDock(g);
            }
            surface.Present(Handle, Left, Top);
        }

        Bitmap lensStrip;
        bool stripLight;
        float stripDensity;
        int stripRadius;
        internal void RefreshWallpaperInk(){ Redraw(); }

        // Render the lens once at a fixed aspect ratio. Keep both end caps
        // intact while magnification stretches only the middle of the dock.
        void PaintDockLens(Graphics g, RectangleF r, bool light)
        {
            int h = Math.Max(4, (int)Math.Round(r.Height));
            int cap = h / 2 + 2, w = 4 * h;
            if (lensStrip == null || lensStrip.Height != h + 4 || stripLight != light ||
                stripRadius != FittedRadius || stripDensity != Appearance.Density)
            {
                var next = new Bitmap(w + 4, h + 4, PixelFormat.Format32bppPArgb);
                try
                {
                    using (var canvas = Graphics.FromImage(next))
                    {
                        var pane = new RectangleF(2, 2, w, h);
                        canvas.SmoothingMode=SmoothingMode.AntiAlias;
                        using(var shape=RoundedRect(pane,FittedRadius)){
                            var paper=light?Color.FromArgb(240,247,255):Color.FromArgb(22,30,51);
                            int a=Math.Min(238,(int)((light?138:172)*Appearance.Density));
                            using(var wash=new LinearGradientBrush(pane,Color.FromArgb(Math.Min(249,a+17),paper),Color.FromArgb(a,paper),90f))
                                canvas.FillPath(wash,shape);
                        }
                    }
                }
                catch { next.Dispose(); throw; }
                if (lensStrip != null) lensStrip.Dispose();
                lensStrip = next;
                stripLight = light; stripDensity = Appearance.Density; stripRadius = FittedRadius;
            }
            int left = (int)Math.Round(r.Left)-2, y = (int)Math.Round(r.Top)-2;
            int right = (int)Math.Round(r.Right)+2;
            int middle = right-left-2*cap;
            if (middle <= 0)
            {
                g.DrawImage(lensStrip, left, y, right-left, h+4);
                return;
            }
            // This is the first layer on a cleared premultiplied surface.
            var beforeLens=g.Save();
            g.CompositingMode=CompositingMode.SourceOver;
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(lensStrip,new Rectangle(left,y,cap,h+4),0,0,cap,h+4,GraphicsUnit.Pixel);
            g.DrawImage(lensStrip,new Rectangle(left+cap,y,middle,h+4),cap,0,w+4-2*cap,h+4,GraphicsUnit.Pixel);
            g.DrawImage(lensStrip,new Rectangle(right-cap,y,cap,h+4),w+4-cap,0,cap,h+4,GraphicsUnit.Pixel);
            g.Restore(beforeLens);
        }
        IntPtr activeWindow;
        void DrawDock(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Icons are stored at 96px and drawn at 48-84px every animation frame. High-quality bilinear
            // pre-filters when shrinking and costs about half of bicubic, which keeps hover animation light.
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Typography.Prepare(g);
            g.TranslateTransform(0, (float)(hideSpring.Value * HideDistance));

            // Glass pill, same material as the bar and panels: a faint cool tint, a soft sheen that fades
            // downward, and a thin rim that is brightest along the top edge (the specular highlight).
            var dockColors = VineWidget.Themes.Get(VineWidgetTheme.ToWidget(Theme.Current));
            bool mist = VineWidget.Themes.IsMist(dockColors.Id);
            bool lensMode = Theme.Current == "glass" || Theme.Current == "midnight";
            Color dockAccent=Appearance.Accent(dockColors.Accent);
            bool clearDock=Theme.Current=="invisible";
            Color statusInk=clearDock?(SceneEditor.BrightBottom?Color.FromArgb(24,33,48):Color.White):dockColors.Text;
            if(clearDock){
                // Alpha 1 keeps the hit surface across gaps on layered windows.
                using(var hit=new SolidBrush(Color.FromArgb(1,0,0,0)))g.FillRectangle(hit,pillRect);
            }
            else if (lensMode && !GlassPerf.Degraded && pillRect.Width > 4 && pillRect.Height > 4)
                PaintDockLens(g,pillRect,dockColors.Light);
            else
            {
                int alpha = Math.Min(245,(int)((mist ? 206 : lensMode ? 164 : dockColors.Id=="paper"?180:124)*Appearance.Density));
                using (GraphicsPath pill = RoundedRect(pillRect, FittedRadius))
                using (var fill = new SolidBrush(Color.FromArgb(alpha,dockColors.Window)))
                using (var sheen = new LinearGradientBrush(pillRect,Palette.White(mist ? 27 : 46),Color.FromArgb(24,dockAccent),LinearGradientMode.Vertical))
                using (var rim = new LinearGradientBrush(pillRect,Palette.White(lensMode ? 192 : 96),Palette.White(42),LinearGradientMode.Vertical))
                using (var edge = new Pen(rim,1f))
                {
                    g.FillPath(fill,pill);
                    g.FillPath(sheen,pill);
                    g.DrawPath(edge,pill);
                }
            }
            // A short pool of light follows the hovered item, including when magnification is off.
            if(!clearDock && labelIndex>=0 && labelIndex<items.Count && dragItem==null && !GlassPerf.Degraded && pillRect.Height>8 && pillRect.Width>8){
                var icon=items[labelIndex].Rect;
                float span=Math.Min(pillRect.Height,icon.Width*.86f);
                if(span>2){
                    var area=new RectangleF(icon.Left+icon.Width/2-span,pillRect.Top,2*span,pillRect.Height);
                    var saved=g.Save();
                    using(var clip=RoundedRect(pillRect,FittedRadius))
                    using(var wash=new LinearGradientBrush(area,Color.FromArgb(0,dockAccent),Color.FromArgb(27,dockAccent),0f)){
                        wash.SetSigmaBellShape(.5f);g.SetClip(clip,CombineMode.Intersect);g.FillRectangle(wash,area);
                    }
                    g.Restore(saved);
                }
            }
            if(dragItem!=null) {
                Item dest=BundleUnderPointer(dragItem,PointToClient(Cursor.Position));
                if(dest!=null)using(var border=new Pen(dockAccent,Px(3)))
                    using(var rounded=RoundedRect(RectangleF.Inflate(dest.Rect,Px(3),Px(3)),Px(12)))g.DrawPath(border,rounded);
            }
            using (var dot = new SolidBrush(Color.FromArgb(240,statusInk)))
            using (var minDot = new SolidBrush(Palette.Warning))
            using (var bgDot = new SolidBrush(mist ? dockColors.Muted : dockColors.Light?Color.FromArgb(226,68,94,128):Color.FromArgb(225, 169, 196, 226)))
            
            using (var sepPen = new Pen(mist ? Color.FromArgb(64,dockColors.Text) : Color.FromArgb(78,dockColors.Text)))
            {
                for (int i = 0; i < items.Count; i++)
                {
                    Item it = items[i];

                    if (!clearDock && it.SepBefore && i > 0)
                    {
                        float x = it.Rect.Left - (Gap + GroupGap) / 2f;
                        g.DrawLine(sepPen, x, pillRect.Top + Px(14), x, pillRect.Bottom - Px(14));
                    }

                    if (it == dragItem) continue; // drawn last, lifted above the others
                    if (!clearDock && it == dropHot) // file drag resting here: it will take the drop
                    {
                        RectangleF hr = RectangleF.Inflate(it.Rect, Px(5), Px(5));
                        using (GraphicsPath hp = RoundedRect(hr, Px(Tokens.RadiusMd)))
                        using (var hf = new SolidBrush(Color.FromArgb(65,dockAccent)))
                        using (var hb = new Pen(Color.FromArgb(225,dockAccent), Math.Max(1f,Sc*1.6f)))
                        { g.FillPath(hf, hp); g.DrawPath(hb, hp); }
                    }
                    if (it.Kind == Kind.Folder && preview is DownloadsFan && previewItem != null && previewItem.Key == it.Key) DrawFanTile(g, it, ((DownloadsFan)preview).Presence);
                    else DrawIcon(g, it, it.Rect);
                    if (!it.NoDot && (it.Handles.Count > 0 || it.BackgroundOnly) && it.Kind != Kind.Minimized)
                    {
                        // Foreground uses a short accent bar. Other apps retain their status dot: normal,
                        // orange when any window is minimized, blue-grey when the app lives on in the tray with only
                        // hidden windows. In that last case the dot stays put instead of vanishing after the X button.
                        bool found = false, visible = false, minimized = false, front = false;
                        foreach (IntPtr h in it.Handles)
                        {
                            // An active marker wins. Once both dot flags are known, only the
                            // foreground handle can still change the result for this frame.
                            if (visible && minimized && h != activeWindow) continue;
                            if (!NativeMethods.IsWindow(h)) continue;
                            found = true;
                            if (h == activeWindow) { front = true; break; }
                            visible = visible || NativeMethods.IsWindowVisible(h);
                            minimized = minimized || NativeMethods.IsIconic(h);
                        }
                        if (found || it.BackgroundOnly)
                        {
                            float d = Px(4);
                            Brush color = !found ? dot : (!visible ? bgDot : (minimized ? minDot : dot));
                            if (front)
                            {
                                float cx = it.Rect.Left + it.Rect.Width / 2f, y = pillRect.Bottom - Px(5);
                                DockMarker.Paint(g,cx,y,Sc,dockAccent);
                            }
                            else g.FillEllipse(color,
                                it.Rect.Left + it.Rect.Width / 2f - d / 2f, pillRect.Bottom - Px(7), d, d);
                        }
                    }
                }

                if (dragItem != null)
                {
                    RectangleF r = dragItem.Rect;
                    using (var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
                        g.FillEllipse(shadow, r.Left + Px(6), pillRect.Bottom - PadY - Px(2), r.Width - Px(12), Px(8));
                    DrawIcon(g, dragItem, r);
                }
            }

            bool stripTipShown = false;
            if (preview == null && labelIndex >= 0 && labelIndex < items.Count)
            {
                Item it = items[labelIndex];
                if (string.Equals(it.Target, "@system", StringComparison.OrdinalIgnoreCase))
                {
                    // The system buttons share one dock slot, so the bubble has to name the button under the
                    // pointer rather than the row: 清理内存 over the ring, then 截图 / 录像 / 整理桌面 / 游戏模式 / 显示桌面.
                    if (stripZone >= 0)
                    {
                        var rect=ToolBounds(it,it.CompactStrip?(stripZone==6?1:2):stripZone);
                        float zx=rect.Left+rect.Width/2;
                        if(kbIndex==labelIndex)using(var focus=new Pen(SystemColors.Highlight,Px(2)))
                            g.DrawRectangle(focus,Rectangle.Round(rect));
                        string zoneText = StripZoneText();
                        string zoneHint = StripZoneHint();
                        if (zoneHint != null) DrawDockTip(g, zoneText, zoneHint, zx, it.Rect.Top);
                        else DrawDockTip(g, zoneText, zx, it.Rect.Top);
                        stripTipShown = true;
                    }
                }
                else
                {
                string shown = ItemNames.Display(it.Target, it.Label);
                if (string.IsNullOrWhiteSpace(shown)) shown = it.Label;
                if (string.IsNullOrWhiteSpace(shown)) shown = Path.GetFileNameWithoutExtension(it.Target);
                // A custom dock name is already the finished text the user typed. Translating it
                // again made "Microsoft Edge" reappear as "微软 Edge 浏览器" in the tooltip, so
                // renaming to the English name looked like it had been ignored.
                bool customName = ItemNames.Get(it.Target) != null;
                shown = (customName ? (shown ?? "") : Zh.T(shown ?? "")).Replace("\r", " ").Replace("\n", " ").Trim();
                DrawDockTip(g, shown, it.Rect.Left + it.Rect.Width / 2f, it.Rect.Top);
                }
            }
            // The clean result stays up for a couple of seconds even after the pointer leaves the ring.
            if (!stripTipShown && stripToast != null && DateTime.Now < stripToastUntil)
                DrawDockTip(g, stripToast, pillRect.Left + pillRect.Width / 2f, pillRect.Top);
        }

        // Keep only the most recent measurement. The position and palette stay live.
        TipLayout tipLayout;

        internal sealed class TipLayout : IDisposable
        {
            readonly Font source;
            readonly float scale, dpiX, dpiY;
            readonly int width;
            readonly string title, hint;
            internal readonly string Title, Hint;
            internal readonly Font MainFont, HintFont;
            internal readonly float TextHeight, HintHeight, TextWidth;

            internal TipLayout(Graphics g, Font font, int available, string shown, string detail)
            {
                source = font;
                scale = Sc;
                width = available;
                dpiX = g.DpiX;
                dpiY = g.DpiY;
                title = shown;
                hint = detail;
                Title = Typography.Safe(shown ?? "");
                Hint = string.IsNullOrEmpty(detail) ? null : Typography.Safe(detail);
                MainFont = Typography.FontFor(font, Title);
                var bounds = new SizeF(Math.Max(1, available - Px(24) - 8), 1000);
                using (var format = StringFormat.GenericTypographic)
                {
                    SizeF size = g.MeasureString(Title, MainFont, bounds, format);
                    TextHeight = Math.Max(size.Height, MainFont.GetHeight(g));
                    TextWidth = size.Width;
                    if (Hint == null) return;
                    HintFont = new Font(MainFont.FontFamily, Math.Max(8f, MainFont.SizeInPoints * .82f), FontStyle.Regular, GraphicsUnit.Point);
                    size = g.MeasureString(Hint, HintFont, bounds, format);
                    HintHeight = Math.Max(size.Height, HintFont.GetHeight(g));
                    TextWidth = Math.Max(TextWidth, size.Width);
                }
            }

            internal bool Matches(Graphics g, Font font, int available, string shown, string detail)
            {
                return title == shown && hint == detail && width == available && scale == Sc
                    && ReferenceEquals(source, font) && dpiX == g.DpiX && dpiY == g.DpiY;
            }

            public void Dispose()
            {
                // Typography owns the shared main font.
                if (HintFont != null) HintFont.Dispose();
            }
        }

        // One tooltip pill: the same material, rounding and little arrow as the macOS dock bubble.
        // 3.2.5: the optional second line (e.g. "右键切换方式") sits under the main label, smaller
        // and slightly muted, so the bubble stays compact above the hovered tile instead of
        // stretching a long single line sideways across its neighbours.
        void DrawDockTip(Graphics g, string shown, float cx, float anchorTop)
        {
            DrawDockTip(g, shown, null, cx, anchorTop);
        }

        void DrawDockTip(Graphics g, string shown, string hint, float cx, float anchorTop)
        {
            if (string.IsNullOrEmpty(shown) && string.IsNullOrEmpty(hint)) return;
            var tipPalette=VineWidget.Themes.Get(VineWidgetTheme.ToWidget(Theme.Current));
            if (tipLayout == null || !tipLayout.Matches(g, labelFont, Width, shown, hint))
            {
                var next = new TipLayout(g, labelFont, Width, shown, hint);
                if (tipLayout != null) tipLayout.Dispose();
                tipLayout = next;
            }
            var tip = tipLayout;
            float th = tip.TextHeight;
            float gap = tip.HintFont == null ? 0 : Px(1);
            float w = Math.Min(Width - 8, tip.TextWidth + Px(24));
            float contentH = th + (tip.HintFont == null ? 0 : gap + tip.HintHeight);
            float h = Math.Max(Px(28), contentH + Px(6));
            float x = Math.Max(4, Math.Min(Width - w - 4, cx - w / 2));
            float y = Math.Max(Px(4), anchorTop - h - Px(12));
            using (GraphicsPath lp = RoundedRect(new RectangleF(x, y, w, h), Px(Tokens.RadiusSm)))
            using (var b = new SolidBrush(Color.FromArgb(240,tipPalette.Window)))
            {
                g.FillPath(b, lp);
                // Small arrow pointing at the icon, like the macOS dock tooltip.
                g.FillPolygon(b, new[] { new PointF(cx - Px(6), y + h - 0.5f), new PointF(cx + Px(6), y + h - 0.5f), new PointF(cx, y + h + Px(6)) });
            }
            using(var centerText=new StringFormat{Alignment=StringAlignment.Center})
            using (var tb = new SolidBrush(tipPalette.Text))
            {
                float top = y + (h - contentH) / 2f;
                g.DrawString(tip.Title,tip.MainFont,tb,new RectangleF(x+Px(8),top,w-Px(16),th+2),centerText);
                if (tip.HintFont != null)
                {
                    using (var hb = new SolidBrush(Color.FromArgb(185, tipPalette.Text)))
                        g.DrawString(tip.Hint,tip.HintFont,hb,new RectangleF(x+Px(8),top+th+gap,w-Px(16),tip.HintHeight+2),centerText);
                }
            }
        }

        // What the strip button under the pointer is, including its running state.
        string StripZoneText()
        {
            if (stripToast != null && DateTime.Now < stripToastUntil) return stripToast;
            return ToolName(stripZone);
        }
        static string ToolName(int zone)
        {
            switch (zone)
            {
                case 6: return "更多工具";
                case 0: return VineWidget.SystemActions.Cleaning ? "正在清理…" : "清理内存";
                case 1: return "截图";
                case 2: return ScreenCapture.Recording ? "停止录像" : "录像";
                case 3: return DesktopIcons.Arranging ? "正在整理…" : "整理桌面";
                case 5: return "显示桌面";
                case 4: return GameMode.On ? "关闭游戏模式" : "游戏模式";
            }
            return "系统";
        }

        // Secondary line under the main tooltip label. Screenshot and Game mode show their live global
        // shortcut here (follows Settings rebinding); 整理桌面 keeps its right-click / left-click hint;
        // 录像 has no global shortcut so its bubble stays single-line. Toast results never show a hint.
        string StripZoneHint()
        {
            if (stripToast != null && DateTime.Now < stripToastUntil) return null;
            switch (stripZone)
            {
                case 1: return "快捷键 " + HotkeyHook.Label("hotkey-screenshot", HotkeyHook.DefaultScreenshot);
                case 3: return DesktopIcons.Arranging ? null : "右键选方式即整理 · 左键重复";
                case 5: return "收起窗口，再点尝试撤销 · Win + D 为系统快捷键";
                case 4: return "快捷键 " + HotkeyHook.Label("hotkey-gamemode", HotkeyHook.DefaultGameMode);
                default: return null;
            }
        }

        // While a folder's fan is open its dock slot turns into a dark tile with a chevron (click it to fold the fan back);
        // the chevron nudges down and up as a hint.
        void DrawFanTile(Graphics g, Item it, double k)
        {
            if (k < 0.98) DrawIcon(g, it, it.Rect); // the folder shows through while the tile fades and scales in or out
            RectangleF r = it.Rect;
            if (k <= 0.01) return;
            float sc = (float)(0.55 + 0.45 * k); r = new RectangleF(r.Left + r.Width * (1 - sc) / 2, r.Top + r.Height * (1 - sc) / 2, r.Width * sc, r.Height * sc);
            int a = (int)(255 * k);
            float bob = (float)Math.Sin(Environment.TickCount / 260.0) * 1.6f * (r.Width / 64f);
            using (GraphicsPath tp = RoundedRect(RectangleF.Inflate(r, -Px(3), -Px(3)), Px(Tokens.RadiusMd)))
            using (var fill = new SolidBrush(Palette.Alpha(Palette.SurfaceDarkRaised, 235 * a / 255)))
            using (var edge = new Pen(Color.FromArgb(60 * a / 255, 255, 255, 255), 1f))
            { g.FillPath(fill, tp); g.DrawPath(edge, tp); }
            float cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2 + bob, w = r.Width * 0.14f;
            using (var pen = new Pen(Color.FromArgb(245 * a / 255, 255, 255, 255), Math.Max(2f, r.Width * 0.055f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(cx - w, cy - w * 0.5f), new PointF(cx, cy + w * 0.5f), new PointF(cx + w, cy - w * 0.5f) });
        }

        int? lastScaleBuild;
        void DrawIcon(Graphics g, Item it, RectangleF r)
        {
            if (string.Equals(it.Target, "@system", StringComparison.OrdinalIgnoreCase))
            {
                DrawSystemStrip(g, it, r);
                return;
            }
            int sz = (int)Math.Round(Math.Min(r.Width, r.Height));
            Bitmap source=DockArtwork(it);
            if (source == null || sz < 4 || sz > 200) { if (source != null) g.DrawImage(source, r); return; }
            if(it.ScaledFrom!=source){it.ReleaseSizes();it.ScaledFrom=source;}
            Bitmap b;
            if (!it.Scaled.TryGetValue(sz, out b))
            {

                b = new Bitmap(sz, sz, PixelFormat.Format32bppPArgb);
                using (Graphics bg = Graphics.FromImage(b))
                {
                    bg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    bg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    bg.DrawImage(source, new Rectangle(0, 0, sz, sz));
                }
                it.RememberSize(sz,b);
                lastScaleBuild=Environment.TickCount;
            }
            g.DrawImage(b, new Rectangle((int)Math.Round(r.Left + (r.Width - sz) / 2f), (int)Math.Round(r.Top + (r.Height - sz) / 2f), sz, sz));
        }

        static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2;
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // ---------- animation and layout ----------

        // Auto-hide: the dock slides away while a normal app window is in front, and comes back when the cursor
        // rests on the bottom 3 px of the screen (about 150 ms) or while it stays over the dock. The cursor is
        // polled here, so the reveal works even while the dock window is hidden.
        DateTime edgeSince = DateTime.MaxValue, leftSince = DateTime.MaxValue;


        // The panel button and the Ctrl+Alt+G hook both end up in GameMode.Changed, and the hook runs on a
        // system input thread. Touching WinForms timers or surfaces from that thread blocks it until the UI
        // thread answers — that is what the "UI STALL" on leaving game mode actually was. Post the switch.
        void PostGameModeSwitch()
        {
            if (IsDisposed || Disposing) return;
            try
            {
                if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)(() => { if (!IsDisposed) ApplyGameModeSwitch(); }));
                else ApplyGameModeSwitch();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        int suspendedAt;
        int resumeGuardAt, resumeGuardStep;
        internal static bool NeedsDockRestore(bool showDock,bool visible,bool game,bool fullscreen){
            return showDock && !visible && !game && !fullscreen;
        }
        // Two light checks shortly after leaving game/focus mode: if the shell restore missed the dock,
        // timers, or an island that was still paused, put them back before the user notices a blank desktop.
        void GuardResume(){
            try{
                if(GameMode.On)return;
                bool away = Fullscreen.StepAside;
                if(ShowDockOn && NeedsDockRestore(ShowDockOn,Visible,GameMode.On,away)){
                    if(!Fullscreen.Active)Fullscreen.Update();
                    away = Fullscreen.StepAside;
                    if(!GameMode.On && NeedsDockRestore(ShowDockOn,Visible,GameMode.On,away)){
                        long ignored=0;
                        RestoreAutomaticDock(Stopwatch.StartNew(),ref ignored,false);
                        if(Visible)Program.Log("RESUME GUARD: dock restored");
                    }
                }
                if(ShowDockOn){
                    if(!refreshTimer.Enabled)refreshTimer.Start();
                    if(!cursorGuard.Enabled)cursorGuard.Start();
                }
                var island=IslandForm.Instance;
                if(island!=null && !island.IsDisposed && island.GamePaused && IslandCfg.Enabled && !IslandForm.SuppressBuiltIn){
                    island.ResumeForGame();
                    Program.Log("RESUME GUARD: island resumed");
                }
            }catch(Exception ex){Program.Log(ex);}
        }
        internal static bool ReuseSurface(int width,int height,bool manual,int elapsed){
            return !manual && width>0 && height>0 && (long)width*height<=512*1024 && (uint)elapsed<3000u;
        }

        internal static void ResetGameItem(Item it)
        {
            // Never replay a delayed focus request or a launch bounce after Alt+Tab.
            it.LaunchStart=it.RestUntil=DateTime.MinValue;
            it.BounceHeight=it.BounceVelocity=0;
            it.Goal=1;
            it.ScaleSpring.Snap(1);
            it.Shift.Snap(0);
        }

        void ResetDockAfterFocusLoss()
        {
            foreach(var it in items)ResetGameItem(it);
            hoverIndex=labelIndex=stripZone=-1;
            lastPreviewClose=DateTime.MinValue;hoverTarget=null;warmPreview=false;
            smoothX=double.NaN;smoothTk=0;
            hideSpring.Snap(0);
            wasBusy=false;
        }

        bool resumedLate;
        void ApplyGameModeSwitch()
        {
            resumedLate=false;
            var sw=Stopwatch.StartNew();
            bool entering=GameMode.On;
            if(entering)resumeGuardStep=0;
            else{resumeGuardAt=Environment.TickCount;resumeGuardStep=1;}
            long reserved=0, dockReady=0, cardsReady=0;
            resumeFitMs=resumeDrawMs=resumeShowMs=0;
            earlyCardMs=0;earlyCardDisplay=false;removedOnReturn=0;
            resumeEarly=false;
            try{SwitchDesktop(entering,sw,ref reserved,ref dockReady,ref cardsReady);}
            finally{
                long total=sw.ElapsedMilliseconds;
                if(!entering && dockReady>=reserved && cardsReady>=dockReady)
                {
                    var board=VineWidget.Program.Board;
                    bool resumeBoardMeasured=board!=null && (earlyCardDisplay || resumedLate);
                    Program.Log("RESUME reserveMs="+reserved+" dockMs="+(dockReady-reserved-earlyCardMs)+
                        " widgetsMs="+(earlyCardMs+cardsReady-dockReady)+" otherMs="+(total-cardsReady)+" totalMs="+total+
                        " fitMs="+resumeFitMs+" drawMs="+resumeDrawMs+" showMs="+resumeShowMs+
                        (reserved>0?DockReserve.Timings:"")+" early="+(resumeEarly?1:0)+
                        " cardEarly="+(earlyCardDisplay?1:0)+" boardMs="+(resumeBoardMeasured?board.ResumeBoardMs:0)+
                        " cardShowMs="+(resumeBoardMeasured?board.ResumeShowMs:0)+" cardPaintMs="+(resumeBoardMeasured?board.ResumePaintMs:0)+
                        " expiredItems="+removedOnReturn);
                }
                if(total>=150)Program.Slow(entering?"game suspend":"desktop resume",sw);
            }
        }

        void SwitchDesktop(bool entering,Stopwatch elapsed,ref long reserved,ref long dockReady,ref long cardsReady)
        {
            if (entering)
            {
                DesktopCommand.ResetRestore();
                layoutTimer.Stop();
                vsync.Sleep();
                animTimer.Interval = 500;
                try
                {
                    if (powerMenu != null) powerMenu.Close();
                    if (popup != null) popup.Close();
                    if (preview != null) preview.Close();
                }
                catch (Exception ex) { Program.Log(ex); }
                ResetDockAfterFocusLoss();
                foreach(Form open in Application.OpenForms.Cast<Form>().ToArray())
                    if(open is ShelfFinder || open is ControlCenterPanel)open.Close();
                var board=VineWidget.Program.Board;
                cardScreen=new RectangleForCards();
                if(board!=null && board.Visible){
                    var primary=Screen.PrimaryScreen;
                    if(primary!=null && !GameMode.UserHeld){
                        cardScreen.Bounds=primary.Bounds;
                        cardScreen.Device=primary.DeviceName;
                    }
                    board.Hide();
                }
                var island=IslandForm.Instance;
                if(island!=null && !island.IsDisposed)island.SuspendForGame();
                if (GameMode.UserHeld) animTimer.Stop(); else animTimer.Start();
                refreshTimer.Stop(); cursorGuard.Stop();
                ReleaseDockImages();
                MissionControl.ClearSavedGrid();
                // Hold at most one small DIB for a quick round trip. It is cleared
                // before painting, so it can never show a pre-game icon or tooltip.
                suspendedAt=Environment.TickCount;
                if(surface!=null && !ReuseSurface(surface.Width,surface.Height,GameMode.UserHeld,0)){
                    surface.Dispose();surface=null;
                }
                // No glass is painted while a game owns the screen; drop its cached lenses and glow states so
                // the parked process keeps less memory. They rebuild lazily on the first paint after resume.
                try{LiquidGlass.ClearCaches();}catch(Exception ex){Program.Log(ex);}
                // Only manual (hotkey / button) and focus modes promise "the shell is gone, Windows alone". An
                // automatic fullscreen switch keeps the old behaviour: the app already covers the screen, and
                // restoring the taskbar underneath a borderless window would put it back in view.
                if (GameMode.UserHeld) ApplyGameShell(true);
                else {
                    if(Visible)Hide();
                    if(dockReserved)ReleaseBottom();
                }
            }
            else
            {
                // Restore the dock in this UI turn before the periodic workers restart.
                animTimer.Interval = 50; if (!animTimer.Enabled) animTimer.Start();
                refreshTimer.Interval = 2000; refreshTimer.Start(); cursorGuard.Start();
                activeWindow=Win32.GetForegroundWindow();
                Fullscreen.NotifyDisplayChange();
                Fullscreen.Update();
                if (shellTakenApart) ApplyGameShell(false);
                else RestoreAutomaticDock(elapsed,ref reserved,true);
                dockReady=elapsed.ElapsedMilliseconds;
                if(GameMode.On)return;
                var board=VineWidget.Program.Board;
                // A resolution/DPI change needs fresh bounds before exposing any card. A queued layout
                // refresh is harmless when the primary display kept the geometry the cards were on.
                bool cardSame=CardDisplayUnchanged(cardScreen.Device,cardScreen.Bounds,Screen.PrimaryScreen);
                if((!layoutRequests.Pending || cardSame) && board!=null && !board.IsDisposed && !board.Visible && WidgetCfg.AnyVisible){
                    board.ResumeCards();
                    resumedLate=true;
                }
                cardsReady=elapsed.ElapsedMilliseconds;
                var island=IslandForm.Instance;
                if(island!=null && !island.IsDisposed && island.GamePaused && IslandCfg.Enabled && !IslandForm.SuppressBuiltIn)
                    island.ResumeForGame();
                // The game may have changed the display mode while every worker was parked and display
                // notifications were dropped: always re-fit dock, bar and widgets against the current bounds,
                // and re-read the wallpaper tones the transparent surfaces depend on.
                SceneEditor.SampleLater();
                bool justPainted=Visible && hideTaskbar && surface!=null && surface.LastPresentOk && dockReserved && DockReserve.Positioned;
                if(justPainted)resumedScreen=DockScreen.Bounds;
                RequestLayoutRefresh();
                verifyResumedDock=justPainted;
            }
        }

        // True while ApplyGameShell has taken the desktop shell apart, so a held mode (manual + fullscreen at
        // the same time) does not repeat the Explorer round-trip on every Changed notification.
        bool shellTakenApart;

        // Game mode is meant to look like VineDock is not installed at all: the reserved bottom strip goes
        // back to Explorer, the taskbar and the desktop icons come back, and every VineDock surface leaves
        // the screen. Leaving the mode puts the same shell back. Both passes only touch live state; the
        // user's saved choices (hide-taskbar, deskicons-hide, the widget card set) are read, never written.
        void ApplyGameShell(bool off)
        {
            if (off == shellTakenApart) return;
            shellTakenApart = off;
            try
            {
                if (off)
                {

                    if (Visible) Hide();
                    // The appbar is what makes maximized windows stop above the dock. Detaching it is the
                    // step that actually hands the work area back; the reservation normally follows the
                    // dock's existence, so it has to be dropped explicitly here.
                    ReleaseBottom();
                    TaskbarControl.Restore();
                    DesktopIcons.Show();
                    // Leave icon positions alone. The independent island listens for the dock's pause state.
                    Program.Log("GAME shell off: appbar released, taskbar + desktop icons back, dock/widgets/island hidden");
                }
                else
                {
                    if (ShowDockOn && !Fullscreen.StepAside)
                    {
                        if (!Visible && hideTaskbar)
                        {
                            // Same order as RestoreAutomaticDock: paint and show the dock before the appbar
                            // is registered. Registering first makes Explorer reflow the desktop and the
                            // following Show() wait 200-400 ms.
                            FitCanvas();
                            long beforeDraw=Environment.TickCount;
                            Redraw();
                            resumeDrawMs=Environment.TickCount-beforeDraw;
                            if (surface!=null && surface.LastPresentOk)
                            {
                                long beforeShow=Environment.TickCount;
                                Show();
                                resumeShowMs=Environment.TickCount-beforeShow;
                                resumeEarly=Visible;
                            }
                            UpdateReservation();
                            if (!Visible)
                            {
                                long beforeShow=Environment.TickCount;
                                Show();
                                resumeShowMs+=Environment.TickCount-beforeShow;
                            }
                        }
                        else
                        {
                            UpdateReservation();
                            if (!Visible) Show();
                        }
                        Reassert();
                    }
                    // Back to exactly what the settings describe, not to a fixed default: a user who keeps
                    // the Windows taskbar visible or wants desktop icons hidden gets that again.
                    if (hideTaskbar) TaskbarControl.Hide(); else TaskbarControl.Restore();
                    if (SetCfg.GetBool("deskicons-hide", false)) DesktopIcons.Hide(); else DesktopIcons.Show();
                    // Widget restoration is shared with automatic fullscreen exit.
                    if (IslandCfg.Enabled)
                    {
                        if (IslandApp.AnyRunning) IslandForm.SuppressBuiltIn = true;
                        else if (IslandApp.Standalone && IslandApp.Available) IslandApp.Start();
                        else IslandForm.Start();
                    }

                    Program.Log("GAME shell on: appbar reserved, taskbar/icons per settings, dock/widgets/island back");
                }
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        // Runs each tick: reads the cursor, eases each icon toward its target size, and redraws only when something moved.
        // Avoid constructing an enumerable and delegate on every idle tick.
        internal static bool HasMotion(List<Item> row)
        {
            for (int i = 0; i < row.Count; i++)
                if (NeedsMotion(row[i])) return true;
            return false;
        }

        internal static bool NeedsMotion(Item item){
            return item.Bouncing || item.LaunchStart!=DateTime.MinValue ||
                !item.ScaleSpring.IsSettled(1) || !item.Shift.IsSettled(0);
        }

        internal bool sessionPaused;
        internal void SessionPaused(bool paused)
        {
            sessionPaused=paused;
            if(paused){
                KbExit();
                animTimer.Stop();cursorGuard.Stop();refreshTimer.Stop();
                if(vsync.Active)vsync.Sleep();
            }else if(!GameMode.On){
                animTimer.Interval=16;animTimer.Start();cursorGuard.Start();refreshTimer.Start();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if(!sessionPaused && !GameMode.On && animTimer!=null && animTimer.Interval>50)animTimer.Interval=16;
        }

        internal static int RestInterval(uint idleMs)
        {
            return idleMs >= 5000 ? 150 : 50;
        }

        internal static bool CheckDue(int now, ref int? last, int interval)
        {
            if (last.HasValue && !Fullscreen.Due(now, last.Value, interval)) return false;
            last = now;
            return true;
        }

        void Step()
        {
            if(sessionPaused){SessionPaused(true);return;}
            if (GameMode.On)
            {
                if(surface!=null && !ReuseSurface(surface.Width,surface.Height,GameMode.UserHeld,unchecked(Environment.TickCount-suspendedAt))){
                    surface.Dispose();surface=null;
                }
                // A game owns the screen. The whole point of this branch is that nothing runs while it does:
                // no animation, no frame sync, no scanning, no taskbar policing. The shell was already taken
                // apart once by ApplyGameShell, so this branch only has to stay quiet and keep any surface a
                // stray path revives off the screen.
                if (Visible) Hide();
                if (vsync.Active) vsync.Sleep();
                if (!GameMode.UserHeld && !animTimer.Enabled) animTimer.Start();
                // Manual and focus modes have no window to watch: the user or timer decides when it ends, so
                // polling for a fullscreen app every four seconds would only spend CPU inside the session.
                // Automatic mode still needs the poll to notice when the fullscreen app is gone.
                if (!GameMode.UserHeld)
                {
                    if (Fullscreen.Active) Fullscreen.VerifyStillActive();
                    else if ((++gmPoll & 1) == 0) Fullscreen.Update();
                }
                return;
            }

            if(resumeGuardStep>0){
                uint age=unchecked((uint)(Environment.TickCount-resumeGuardAt));
                if(resumeGuardStep==1 && age>=250){resumeGuardStep=2;GuardResume();}
                else if(resumeGuardStep==2 && age>=1600){resumeGuardStep=0;GuardResume();}
            }

            int sampleTick = Environment.TickCount;
            if (!Fullscreen.Active && hideTaskbar &&
                CheckDue(sampleTick, ref taskbarCheckAt, animTimer.Interval > 50 ? 300 : 200))
                TaskbarControl.EnsureHidden();

            // Hide Dock / Show Dock is the only visibility switch. There is no hover reveal,
            // no auto-hide slide and no fullscreen slide: the dock stays in its fixed strip.
            if (!ShowDockOn)
            {
                Fullscreen.Update();
                if(GameMode.On)return;
                if (Visible) { Hide(); ReleaseBottom(); }
                if (vsync.Active) vsync.Sleep();
                animTimer.Interval = 250;
                return;
            }

            fullscreenTick++;
            if (animTimer.Interval>50 || fullscreenTick % 3 == 0) Fullscreen.Update();
            if(GameMode.On)return; // every ~150 ms idle: the bar must step aside before the resize reads as a hitch
            // Re-assert the dock as soon as a native fullscreen window is gone. The 2 s watchdog was the
            // reason ESC looked like it "left the dock in the background": the window existed but stayed
            // under the player's last fullscreen composition for up to two seconds.
            // Native fullscreen and our own Ctrl+Alt+F fullscreen both own the display. The latter is not
            // Fullscreen.Active (to avoid auto game mode), so every dock visibility path uses StepAside.
            bool away = Fullscreen.StepAside;
            // Focus changes bypass the guard. A spring animation must not reorder
            // windows at display refresh rate just to keep the same stacking order.
            if (Visible && !away && CheckDue(sampleTick, ref layerCheckAt, 200)) KeepOnTop(this);
            // The dock steps aside only for a real fullscreen app (F11, a video, a game) or our managed
            // fullscreen: a merely maximized window leaves it alone, which is what "maximizing must not
            // affect the dock" means here. Hiding also releases the reserved strip so the fullscreen app
            // can own every pixel; leaving fullscreen brings the dock back through the !Visible branch.

            if (!Visible)
            {
                if (vsync.Active) { vsync.Sleep(); animTimer.Interval = 50; if (!animTimer.Enabled) animTimer.Start(); }
                if (!away)
                {
                    activeWindow=Win32.GetForegroundWindow();
                    long ignored=0;
                    RestoreAutomaticDock(Stopwatch.StartNew(),ref ignored);
                }
                return;
            }

            NativeMethods.POINT p;
            NativeMethods.GetCursorPos(out p);
            Point local = PointToClient(new Point(p.X, p.Y));
            // Smart auto-hide: visible while the pointer is in the pill strip, near the selected
            // display's bottom edge, or any popup/preview/drag is active; otherwise slide out after
            // the configured delay. AppBar is already detached while auto-hide is on, so hiding and
            // revealing never makes Explorer reflow maximized windows.
            if (!AutoHideDock) { autoHideSince = DateTime.MinValue; autoHideHidden = false; }
            else if (!away)
            {
                Rectangle autoScreen = DockScreen.Bounds;
                bool hotEdge = DockHotEdge(autoScreen,new Point(p.X,p.Y),Px(5));
                bool insideStrip = ClientRectangle.Contains(local) && local.Y >= Height - (PillHeightConst + BottomMargin + Px(10));
                bool busySurface = (powerMenu!=null && !powerMenu.IsDisposed && powerMenu.Visible) || bundleGrid!=null || popup != null || preview != null || dragItem != null || pressItem != null || dropIndex >= 0 || kbIndex >= 0 || stripZone >= 0;
                if (hotEdge || insideStrip || busySurface || hoverIndex >= 0 || labelIndex >= 0)
                {
                    autoHideSince = DateTime.MinValue;
                    autoHideHidden = false;
                }
                else if (hideSpring.Value < 0.5)
                {
                    if (autoHideSince == DateTime.MinValue) autoHideSince = DateTime.UtcNow;
                    if ((DateTime.UtcNow - autoHideSince).TotalMilliseconds >= AutoHideDelayMs) autoHideHidden = true;
                }
            }
            bool autoHidden = AutoHideDock && autoHideHidden && !away;
            // Keep polling the pointer and foreground at the normal rate. A resting
            // dock outside the cursor needs no new icon row, spring steps or hit tests.
            if(!away && autoHidden && hideSpring.IsSettled(1,0.003) && !wasBusy && !vsync.Active &&
                hoverIndex<0 && labelIndex<0 && !HasMotion(items)) return;
            if(!away && !AutoHideDock && !wasBusy && !vsync.Active && hoverIndex<0 && labelIndex<0 && stripZone<0 &&
                kbIndex<0 && dropIndex<0 && dragItem==null && pressItem==null && preview==null && popup==null &&
                hideSpring.IsSettled(0,0.003) && !ClientRectangle.Contains(local) && !HasMotion(items)){
                if(lastScaleBuild.HasValue && unchecked(Environment.TickCount-lastScaleBuild.Value)>=30000){
                    lastScaleBuild=null;
                    foreach(var item in items)item.TrimIdleSizes((int)Math.Round(Math.Min(item.Rect.Width,item.Rect.Height)));
                }
                if(!Fullscreen.Active && resumeGuardStep==0)animTimer.Interval=RestInterval(MemTrim.IdleMs());
                smoothX=double.NaN;smoothTk=0;priorPointerX=local.X;
                speedAt=DateTime.UtcNow;speedPt=local;hoverTarget=null;
                IntPtr front=Win32.GetForegroundWindow();
                if(front!=activeWindow){activeWindow=front;Redraw();}
                return;
            }
            // Long press: holding still on a pinned icon picks it up; moving before the hold finishes cancels it.
            if (pressItem != null)
            {
                if ((Control.MouseButtons & MouseButtons.Left) == 0) pressItem = null;
                else if (dragItem == null)
                {
                    bool still = Math.Abs(local.X - pressPoint.X) + Math.Abs(local.Y - pressPoint.Y) <= HoldTolerance;
                    if (!still) BeginDrag(pressItem); // drag immediately, like macOS; no long press needed
                    else if ((DateTime.Now - pressTime).TotalMilliseconds >= HoldMs) BeginDrag(pressItem);
                }
            }
            if (dragItem != null)
            {
                dragX = local.X;
                ContinueDrag();
            }

            int n = items.Count;
            float baseTotal;
            float[] baseX = Row(false, out baseTotal);
            float hoverPx=BasePx*FitRow(baseX,ref baseTotal,baseTotal);
            float baseLeft = (Width - (baseTotal + 2 * PadX)) / 2f + PadX;
            if (kbIndex >= 0)
            {
                if (kbIndex >= n || p.X != kbCursor.X || p.Y != kbCursor.Y) KbExit(); // moving the mouse hands control back
                else local = new Point((int)(baseLeft + baseX[kbIndex] + hoverPx / 2.0), (int)pillRect.Top + 1);
            }

            // A button held that the dock didn't start (resizing/moving a window, dragging a selection) must not wake the dock:
            // no magnify, no window-preview popup while the cursor passes over it.
            bool foreignPress = (Control.MouseButtons & (MouseButtons.Left | MouseButtons.Right)) != 0 && pressItem == null && dragItem == null && dropIndex < 0 && popup == null;
            // Entering needs the cursor near the pill (app controls just above must not wake the dock); once icons are magnified the full height keeps them hoverable.
            bool magnified = false;
            for (int i = 0; i < n; i++) if (items[i].Scale > 1.02) { magnified = true; break; }
            bool nearDock = !away && !foreignPress && hideSpring.Value < 0.05 && ClientRectangle.Contains(local) && local.Y >= pillRect.Top - (magnified ? (MaxScale - 1) * hoverPx + 4 : 6);
            // Magnify follows a time-based low-pass of the cursor X (sub-pixel, frame-rate independent) so integer
            // cursor steps and uneven frame gaps don't show up as stepping in the icon sizes. Hover uses the raw X.
            long nowTk = System.Diagnostics.Stopwatch.GetTimestamp();
            double sdt = smoothTk == 0 ? 1 : Math.Min(0.05, (nowTk - smoothTk) / (double)System.Diagnostics.Stopwatch.Frequency);
            smoothTk = nowTk;
            if (!nearDock || Motion.Reduced || double.IsNaN(smoothX) || Math.Abs(smoothX - local.X) > hoverPx * 4) smoothX = local.X;
            else smoothX=TrackPointer(smoothX,local.X,hoverPx,sdt);
            double sweep=Math.Min(1,Math.Abs(local.X-priorPointerX)/Math.Max(1,hoverPx)*.016/Math.Max(.004,sdt));
            priorPointerX=local.X;
            if(!nearDock || dragItem!=null)sweep=0;
            bool smoothBusy = nearDock && Math.Abs(smoothX - local.X) > 0.05;
            if (!smoothBusy) smoothX = local.X;
            int hover = -1;
            int stripHover = -1;
            for (int i = 0; i < n; i++)
            {
                // The system strip keeps its drawn size. It is a readout row, not an app icon, and
                // magnifying it also left the hit box disagreeing with what the user could see
                // (clicks landed outside it and nothing happened).
                bool solid = string.Equals(items[i].Target, "@system", StringComparison.OrdinalIgnoreCase);
                double span = hoverPx * items[i].WidthUnits;
                double center = baseLeft + baseX[i] + span / 2.0;
                double dist = Math.Abs(smoothX - center);
                double t = dist / (hoverPx * (Appearance.Motion==0 ? 2.55 : Appearance.Motion==2 ? 1.95 : 2.2));
                if (solid) items[i].Goal = 1;
                else if (dragItem != null) items[i].Goal = items[i] == dragItem ? DragScale : 1; // no magnifying while rearranging
                else items[i].Goal = nearDock && t < 1 ? 1 + (MaxScale - 1) * (1-t*t*t*(10+t*(6*t-15))) : 1;
                // The strip still reports hover so its tooltip can name each button, but it never opens a
                // window preview (it owns no windows) and never grows.
                if (dragItem == null && nearDock && Math.Abs(local.X - center) < span / 2.0)
                {
                    if (solid) stripHover = i;
                    else if (Math.Abs(local.X - center) < hoverPx / 2.0) hover = i;
                }
            }
            int previousZone=stripZone;
            if(kbIndex>=0 && items[kbIndex].Target=="@system"){
                stripHover=kbIndex;
                hover=-1;
                stripZone=ZoneFor(items[kbIndex],KeyboardSlot(items[kbIndex]));
            }
            else stripZone = stripHover >= 0 ? StripZoneAt(items[stripHover], local.X, local.Y) : -1;

            double dt;
            if (wasBusy) dt = vsync.Frame(clock.Next());
            else { clock.Reset(); dt = vsync.Dt; } // first frame after idling

            bool busy = false;
            foreach (Item it in items)
            {
                if (!Motion.Reduced && !it.ScaleSpring.IsSettled(it.Goal))
                {
                    double pace=Appearance.Motion==0?.78:Appearance.Motion==2?1.25:1.0;
                    it.ScaleSpring.Step(it.Goal,MagnifyOmega*pace*(1+.46*sweep),MagnifyZeta+.1*sweep,dt);
                    busy = true;
                }
                else it.ScaleSpring.Snap(it.Goal);

                if (Math.Abs(it.Shift.Value) > 0.3 || Math.Abs(it.Shift.Velocity) > 0.3)
                {
                    it.Shift.Step(0, ShiftOmega, ShiftZeta, dt); // icons glide into the gap left by a rearranged neighbour
                    busy = true;
                }
                else it.Shift.Snap(0);

                if (StepBounce(it, dt)) busy = true;
            }
            if (dragItem != null || smoothBusy) busy = true; // follow the cursor every frame
            if (preview is DownloadsFan) busy = true; // the folder tile fades and bobs with the fan

            double hideTarget = (away || autoHidden) ? 1 : 0;
            if (!hideSpring.IsSettled(hideTarget, 0.003))
            {
                hideSpring.Step(hideTarget, HideOmega, HideZeta, dt);
                busy = true;
            }
            else hideSpring.Snap(hideTarget);
            wasBusy = busy;

            // A magnified icon extends outside its original slot. Use its visible bounds too.
            if(nearDock && dragItem==null && stripHover<0){
                for(int i=0;i<n;i++){
                    if(items[i].Rect.Contains(local.X,local.Y) && items[i].Target!="@system"){
                        hover=i;break;
                    }
                }
            }
            Item nextTarget=hover>=0?items[hover]:null;
            bool hoverChanged=hover!=hoverIndex || !SamePreviewItem(hoverTarget,nextTarget);
            hoverTarget=nextTarget;
            var pointerTime=DateTime.UtcNow;
            if(hoverChanged){
                hoverSince=pointerTime;
                warmPreview=preview!=null || (pointerTime-lastPreviewClose).TotalMilliseconds<160;
                folderPrefetched=false;
            }
            if(hoverChanged || Math.Abs(local.X-speedPt.X)+Math.Abs(local.Y-speedPt.Y)>=4){
                speedPt=local;speedAt=pointerTime;
            }
            hoverIndex = hover;
            // The exact hover gate is half an icon wide; a pointer resting near an icon edge (or between two magnified
            // icons) can miss it. Pick the nearest icon separately so the name bubble still follows the icon under the
            // pointer instead of disappearing.
            int lastLabel=labelIndex;
            labelIndex = hover >= 0 ? hover : stripHover;
            if (labelIndex < 0 && nearDock && n > 0)
            {
                double best = hoverPx * 1.1; int bestI = -1;
                for (int i = 0; i < n; i++)
                {
                    double center = baseLeft + baseX[i] + hoverPx / 2.0;
                    double dist = Math.Abs(local.X - center);
                    if (dist < best) { best = dist; bestI = i; }
                }
                labelIndex = bestI;
            }
            // 1.4.31: the dock sits above the desktop and never used to reset the cursor. A wait cursor left by
            // any shell/startup operation therefore stuck over the whole strip. The dock is a pure launcher, so it
            // always shows the normal arrow (same as the macOS Dock); re-assert it here for an immediate response.
            Cursor wantedCursor = Cursors.Default;
            if (Cursor != wantedCursor) Cursor = wantedCursor;
            if (ClientRectangle.Contains(local))
            {
                try { NativeMethods.SetCursor(wantedCursor.Handle); } catch { }
            }
            double dwell=(pointerTime-hoverSince).TotalMilliseconds;
            if(nextTarget!=null && nextTarget.Kind==Kind.Folder && !folderPrefetched && dwell>=65 &&
                dragItem==null && popup==null && dropIndex<0 && !FanClickMode(nextTarget)){
                folderPrefetched=true;
                DownloadsFan.Prefetch(Environment.ExpandEnvironmentVariables(nextTarget.Target));
            }
            if (dropIndex >= 0 && dropIndex < items.Count && popup == null && dragItem == null)
            {
                // A file drag is resting on an icon: after ~600 ms an app's window strip springs open.
                Item di = items[dropIndex];
                if (preview != null && (previewItem == null || previewItem.Key != di.Key)) preview.Close();
                else if (preview == null && di.Kind == Kind.App && di.Handles.Count > 0 && (DateTime.UtcNow - dropSince).TotalMilliseconds >= 600)
                    ShowPreview(di);
            }
            else if (dropIndex >= 0) { }
            else if (nextTarget!=null && popup==null && dragItem==null && pressItem==null &&
                (preview==null || !SamePreviewItem(previewItem,nextTarget)) &&
                !(preview is DownloadsFan && ((DownloadsFan)preview).Pinned) &&
                PreviewReady(dwell,(pointerTime-speedAt).TotalMilliseconds,warmPreview,nextTarget.Kind==Kind.Folder))
            {
                // Keep the existing preview alive while crossing intermediate icons.
                if(preview!=null)preview.Close();
                warmPreview=false;
                if(!FanClickMode(nextTarget))ShowPreview(nextTarget);
                else hoverSince=DateTime.MaxValue;
            }
            LayoutItems();

            IntPtr nextFront = Win32.GetForegroundWindow();
            bool focusChanged = nextFront != activeWindow;
            activeWindow = nextFront;
            if (previousZone!=stripZone || busy || hoverChanged || focusChanged || lastLabel!=labelIndex) Redraw();
            if (away && hideSpring.Value >= 0.999)
            {
                // A managed fullscreen window (Ctrl+Alt+F) is borderless and already owns every pixel.
                // Detaching the bottom AppBar here changes the work area, and Chromium/Electron answers
                // that by re-fitting its borderless window to the new work area (measured: 0,0,2560,1440
                // shrank to 0,24,2560,1392 right after the dock hid). Keep the reservation for managed
                // fullscreen; native fullscreen keeps the original release so players own the last row.
                // Keep the work area stable across fullscreen changes. Only manual mode detaches it.
                Hide(); // fully out of sight: stop drawing and stop catching clicks
            }
            if (busy)
            {
                if (!vsync.Active) { animTimer.Stop(); vsync.Wake(); } // motion: one step per display refresh, no timer
            }
            else
            {
                if (vsync.Active) vsync.Sleep();
                animTimer.Interval = 50;
                if (!animTimer.Enabled) animTimer.Start();
            }
        }

        // Bouncing ball. While an app is launching, rounds of bounces repeat until its window appears.
        bool StepBounce(Item it, double dt)
        {
            if (it.LaunchStart != DateTime.MinValue)
            {
                bool finished = it.Handles.Count > 0 || (DateTime.Now - it.LaunchStart).TotalSeconds > LaunchTimeout;
                if (finished)
                {
                    it.LaunchStart = DateTime.MinValue;
                }
                else if (!it.Bouncing && DateTime.Now >= it.RestUntil) it.BounceVelocity = LaunchSpeed;
            }

            // Launched app: once its window shows up (possibly long after the bounce gives up) force it to the front, then
            // re-assert shortly after in case focus was stolen back.
            // Windows owns foreground selection after launch, even if an app starts slowly.
            if (!it.Bouncing)
            {
                it.BounceHeight = 0;
                it.BounceVelocity = 0;
                return it.LaunchStart != DateTime.MinValue; // keep ticking while waiting for the next round
            }

            // Integrate a constant acceleration over the frame, independent of refresh rate.
            it.BounceHeight += (it.BounceVelocity - .5 * Gravity * dt) * dt;
            it.BounceVelocity -= Gravity * dt;
            if (it.BounceHeight <= 0)
            {
                it.BounceHeight = 0;
                it.BounceVelocity = -it.BounceVelocity * Restitution;
                if (it.BounceVelocity < MinBounceSpeed)
                {
                    it.BounceVelocity = 0;
                    it.RestUntil = DateTime.Now.AddMilliseconds(180);
                }
            }
            return true;
        }

        // Lays items out in a row centered in the pill. Scaled icons grow from the bottom and push neighbors aside.
        float[] baseOffsets, scaledOffsets;
        int FittedRadius { get { return Math.Max(1,Math.Min(PillRadius,(int)(Math.Min(pillRect.Width,pillRect.Height)/2))); } }
        float fittedPx;
        // Keep the unscaled width for FitCanvas so a small monitor never
        // becomes the size limit after switching back to a wider display.
        float FitRow(float[] xs,ref float total,float rest)
        {
            float room=Math.Max(1,Width-2*PadX-4);
            float reserve=(float)(BasePx*Math.Max(0,MaxScale-1)*2.6);
            float need=Math.Max(total,rest+reserve);
            if(need<=room || need<=0)return 1;
            float factor=room/need;
            for(int i=0;i<xs.Length;i++)xs[i]*=factor;
            total*=factor;
            return factor;
        }
        float[] Row(bool scaled, out float total)
        {
            FitSystemTools();
            int count = items.Count;
            var xs = scaled ? scaledOffsets : baseOffsets;
            if (xs == null || xs.Length != count)
            {
                xs = new float[count];
                if (scaled) scaledOffsets = xs; else baseOffsets = xs;
            }
            float x = 0, rest=0;
            for (int i = 0; i < count; i++)
            {
                xs[i] = x;
                if(scaled) rest+=BasePx*items[i].WidthUnits;
                x += (float)(BasePx * (scaled ? items[i].Scale : 1.0) * items[i].WidthUnits);
                if (i < count - 1)
                {
                    float space=Gap+(items[i+1].SepBefore?GroupGap:0);
                    x+=space;
                    rest+=space;
                }
            }
            if(scaled) fittedPx=BasePx*FitRow(xs,ref x,rest);
            total = x;
            return xs;
        }

        void LayoutItems()
        {
            int n = items.Count;

            float total;
            float[] xs = Row(true, out total);
            float pillWidth = Math.Max(fittedPx, total) + 2 * PadX;
            float pillHeight = (float)Math.Ceiling(fittedPx)+2*PadY;
            float left = (Width - pillWidth) / 2f;
            pillRect = new RectangleF(left, Height - BottomMargin - pillHeight, pillWidth, pillHeight);

            float baseline = pillRect.Bottom - PadY;
            for (int i = 0; i < n; i++)
            {
                Item it = items[i];
                float size = (float)(fittedPx * it.Scale);
                float wide = size * it.WidthUnits;
                float pos=left+PadX+xs[i]+(float)it.Shift.Value;
                it.Rect = new RectangleF(Math.Max(left,Math.Min(pillRect.Right-wide,pos)), baseline - size - (float)it.BounceHeight, wide, size);
            }

            // The picked-up icon follows the cursor, lifted a little, and stays inside the pill.
            if (dragItem != null && items.Contains(dragItem))
            {
                float size = (float)(fittedPx * dragItem.Scale);
                float wide=size*dragItem.WidthUnits;
                float cx = Math.Max(pillRect.Left + wide / 2, Math.Min(pillRect.Right - wide / 2, (float)dragX));
                dragItem.Rect = new RectangleF(cx - wide / 2, baseline - size - 12, wide, size);
            }
        }

        // ---------- rearranging ----------

    }
}
