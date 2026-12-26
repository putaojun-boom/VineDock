// WidgetBoard — Cards part.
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
        void DrawCard(Graphics g, CardLayout card, ThemePalette theme, DateTime now, bool showPin = false)
        {
            bool prior=Ink.OnWallpaper;
            Ink.OnWallpaper=theme.Id=="invisible";
            try{DrawCardCore(g,card,theme,now,showPin);}
            finally{Ink.OnWallpaper=prior;}
        }

        void DrawCardCore(Graphics g,CardLayout card,ThemePalette theme,DateTime now,bool showPin){
            RectangleF r = card.Rect;
            float z = card.Zoom <= 0.01f ? 1f : card.Zoom;
            GraphicsState cardState = g.Save();
            if (z < 0.999f)
            {
                // Shrink the whole card (shape, header and body) around the slot centre.
                // Geometry, hit tests and saved columns/rows keep using the full slot.
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;
                g.TranslateTransform(cx, cy);
                g.ScaleTransform(z, z);
                g.TranslateTransform(-cx, -cy);
            }
            WidgetDef def = card.Def;
            bool clockCard = def.Kind == WidgetKind.Clock;
            // Every card, including the clock, now sits on the same Liquid Glass / theme
            // surface. The flip face is a material inside the card, not a separate shell.
            if(theme.Id=="invisible"){
                using(var target=new SolidBrush(Color.FromArgb(1,0,0,0)))g.FillRectangle(target,r);
                // Mixed bright and dark bands can cross the same row. Fixed ink and
                // a local contour keep the opacity independent of the rest of the screen.
                theme=theme.Copy();theme.Light=false;
                theme.Text=Color.White;
                theme.Muted=Color.FromArgb(225,233,243);
                theme.Accent=Color.FromArgb(145,241,219);
                theme.Danger=Color.FromArgb(255,150,143);
            }else Ink.Card(g, r, theme, Config.Opacity, Config.CardRadius, cardBackdrop, cardSharp);
            bool headerless = Headerless(def);
            GraphicsState state = g.Save();
            g.SetClip(r);

            if (clockCard)
            {
                DrawClock(g, r, theme, now);
                // The clock face stays free of title/meta; hiding it stays in the context menu.
                g.Restore(state);
                // 1.9.18: the clock leaves through this early return, so the pin has to be drawn
                // here too — otherwise the one card people most often want to leave in place is
                // the only one without a lock.
                DrawCardButtons(g, def, r, theme, showPin);
                g.Restore(cardState);
                return;
            }

            float baseWidth = Math.Max(1f, def.Width);
            float baseHeight = Math.Max(1f, def.Height);
            float headerBase = headerless ? 0f : HeaderBaseH;

            float k = Math.Min(r.Width / baseWidth, r.Height / baseHeight);
            // Resizing only adds or removes space; type never grows with the card and
            // never shrinks below a readable floor. The four information cards are
            // allowed to zoom so their content actually fills an enlarged card.
            float maxK = headerless ? 2.0f : 1.15f;
            bool githubCard = def.Kind == WidgetKind.GithubHot;
            bool calendarCard = def.Kind == WidgetKind.Calendar;
            bool reflowCard = githubCard || calendarCard;
            float headerScale = headerless ? k : Math.Min(1f, Math.Max(.5f, lastFit));
            if (reflowCard)
            {
                // 信息卡片按真实卡片尺寸重排：字号随面积缩放，正文吃满标题以下的宽高。
                // 以前按固定 340x312/470x310 画布取短边缩放居中，宽扁或加高时会出现
                // 大块空白，文字占比也偏小。
                k = CardMetrics.CardScale(r.Width, r.Height, baseWidth, baseHeight);
                headerScale = k;
            }
            else
            {
                if (k > maxK) k = maxK;
                if (k < 0.45f) k = 0.45f;
            }
            float contentW = reflowCard ? r.Width : baseWidth * k;
            float contentX = reflowCard ? r.X : r.X + (r.Width - contentW) / 2f;
            float bodyWidth = reflowCard ? r.Width / k : baseWidth;
            float bodyHeight = reflowCard ? r.Height / k : baseHeight;
            float bodyTop=r.Y+headerBase*headerScale;
            ShelfPlan plan=null;
            List<string> items=null;
            if (def.Kind == WidgetKind.ShelfWork || def.Kind == WidgetKind.ShelfDocs)
            {
                items=VineDock.ShelfPanel.WidgetItems(ShelfIndex(def));
                plan=PlanShelfForCard(def,items.Count,r.Width);
                float fitK=lastFit>.05f?Math.Min(1f,lastFit):1f;
                float available=r.Bottom-bodyTop;
                k=Math.Max(Math.Max(.45f,fitK*.85f),Math.Min(fitK,Math.Min((r.Width-20f)/250f,available/Math.Max(1f,plan.Height-headerBase))));
                contentX=r.X+10f;
                bodyWidth=Math.Max(80f,(r.Width-20f)/k);
                bodyHeight=headerBase+Math.Max(1f,available/k);
            }
            // Shelf rows include the title inset. Transform hits and rows from the same origin.
            // The GitHub card also draws from the card origin (y=64 is its tab row); the other
            // cards keep the historical layout origin below the fixed title band.
            float originY=reflowCard ? r.Y : bodyTop-headerBase*k;
            bodyVisibleUnits = Math.Max(96f, Math.Max(1f, r.Bottom - bodyTop) / Math.Max(0.15f, k));
            int hitStart = actionHits.Count;
            RectangleF bodyClip = new RectangleF(r.X, bodyTop, r.Width, Math.Max(0f, r.Bottom - bodyTop));
            // Title first: it lives above the body clip line, so it gets its own clip and the
            // same transform. Painting it here (not outside the scale) is what makes the card
            // shrink as one piece.
            GraphicsState headState = g.Save();
            g.SetClip(r, CombineMode.Intersect);
            if (!headerless){
                g.TranslateTransform(r.X,r.Y);
                g.ScaleTransform(headerScale,headerScale);
                DrawHeader(g,def,new RectangleF(0,0,r.Width/headerScale,headerBase),theme);
            }
            g.Restore(headState);
            GraphicsState bodyState = g.Save();
            g.SetClip(bodyClip, CombineMode.Intersect);
            g.TranslateTransform(contentX, originY);
            g.ScaleTransform(k, k);
            var body=new RectangleF(0,0,bodyWidth,bodyHeight);
            if(plan!=null)DrawShelf(g,card,body,theme,items,plan);
            else if(def.Kind==WidgetKind.Calendar)DrawCalendar(g,body,theme,now);
            else if(def.Kind==WidgetKind.GithubHot)DrawGithubHot(g,body,theme);
            g.Restore(bodyState);
            for (int i = hitStart; i < actionHits.Count; i++)
            {
                RectangleF hit = actionHits[i].Rect;
                actionHits[i].Rect = new RectangleF(contentX + hit.X * k, originY + hit.Y * k,
                    hit.Width * k, hit.Height * k);
            }
            // 1.0.1: the pager lives in the shelf body's right gutter now, so it no
            // longer competes with the search and pin buttons in the header.
            // Every card carries the pin, including the clock and the calendar: a pinned clock is
            // as much a "do not move this" request as a pinned shelf.
            DrawCardButtons(g, def, r, theme, showPin);
            g.Restore(state);
            // Resize stays available from the corner hot zone, but the decorative grip
            // is no longer painted on every card.
            if (z < 0.999f)
            {
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;
                for (int i = hitStart; i < actionHits.Count; i++)
                {
                    RectangleF hit = actionHits[i].Rect;
                    actionHits[i].Rect = new RectangleF(
                        cx + (hit.X - cx) * z, cy + (hit.Y - cy) * z,
                        hit.Width * z, hit.Height * z);
                }
            }
            g.Restore(cardState);
        }

        // 1.9.18: one control only — the pushpin in the corner. It appears while the pointer is
        // over the card and disappears otherwise, so a card at rest is just artwork. The eye that
        // used to sit beside it (hide this card) is gone together with its hit target: hiding a
        // card from the card itself left no way back except the settings page.
        void DrawCardButtons(Graphics g, WidgetDef def, RectangleF r, ThemePalette theme, bool hover)
        {
            if(Config.EditingLayout)
            {
                using(var edge=new Pen(Config.Pinned(def.Id)?theme.Muted:theme.Accent,2f))
                using(var shape=Ink.Round(new RectangleF(r.Left+2,r.Top+2,r.Width-4,r.Height-4),14f))
                    g.DrawPath(edge,shape);
            }
            if (!hover && !Config.EditingLayout) return;
            if(IsShelf(def)){
                RectangleF find=new RectangleF(r.Right-60,r.Y+ShelfButtonY,26,24);
                Color fg=theme.Id=="invisible"?(Ink.LocalTone(g,find)>0?Color.FromArgb(18,32,48):Color.White):theme.Text;
                using(var pen=new Pen(fg,1.8f){EndCap=LineCap.Round}){
                    g.DrawEllipse(pen,find.X+5,find.Y+5,11,11);
                    g.DrawLine(pen,find.X+14.5f,find.Y+14.5f,find.X+19,find.Y+19);
                }
                actionHits.Add(new ActionHit{Id=ShelfFindBase+ShelfIndex(def),Rect=find});
            }
            // Smaller pin, smaller hit area: 24 px is still a comfortable click, and at 16 px the
            // glyph reads as a pin instead of a badge stuck to the corner.
            RectangleF pinHit = new RectangleF(r.Right - 30f, r.Y + (IsShelf(def)?ShelfButtonY:6f), 24f, 24f);
            DrawPushPin(g, new RectangleF(pinHit.X + 5f, pinHit.Y + 3f, 14f, 16f), Config.Pinned(def.Id), theme);
            actionHits.Add(new ActionHit { Id = PinBase, Rect = pinHit });
        }

        // Vertical pushpin matching the reference: flat cap, tapered neck, wide flange
        // and a fine needle. Unpinned is a white/silver pin; pinned uses the theme
        // accent so the click is immediately visible without adding a background.
        static void DrawPushPin(Graphics g, RectangleF r, bool pinned, ThemePalette theme)
        {
            float cx = r.X + r.Width / 2f;
            float top = r.Y + 2f;
            float tip = r.Bottom - 2f;
            // Keep one drawing recipe and scale it with the requested icon box, so the
            // smaller header pin keeps the same silhouette instead of turning into a
            // different, squat symbol.
            float sx = r.Width / 28f;
            float sy = r.Height / 30f;
            using (GraphicsPath path = new GraphicsPath())
            {
                using (GraphicsPath head = Ink.Round(new RectangleF(cx - 7.2f * sx, top, 14.4f * sx, 5.4f * sy), 2.5f * sy))
                    path.AddPath(head, false);
                path.AddPolygon(new PointF[]
                {
                    new PointF(cx - 3.6f * sx, top + 4.8f * sy),
                    new PointF(cx + 3.6f * sx, top + 4.8f * sy),
                    new PointF(cx + 4.8f * sx, top + 14.2f * sy),
                    new PointF(cx - 4.8f * sx, top + 14.2f * sy)
                });
                using (GraphicsPath flange = Ink.Round(new RectangleF(cx - 9.4f * sx, top + 13.1f * sy, 18.8f * sx, 5.8f * sy), 2.7f * sy))
                    path.AddPath(flange, false);
                path.AddPolygon(new PointF[]
                {
                    new PointF(cx - 1.5f * sx, top + 17.2f * sy),
                    new PointF(cx + 1.5f * sx, top + 17.2f * sy),
                    new PointF(cx, tip)
                });

                // A tight offset shadow gives the white pin an edge on the snow-white
                // card without reintroducing the bulky circular background.
                using (GraphicsPath shadow = (GraphicsPath)path.Clone())
                {
                    using (Matrix matrix = new Matrix())
                    {
                        matrix.Translate(0f, 1.1f);
                        shadow.Transform(matrix);
                    }
                    using (SolidBrush shadowFill = new SolidBrush(Color.FromArgb(pinned ? 80 : 68, 0, 0, 0)))
                        g.FillPath(shadowFill, shadow);
                }

                Color start = pinned
                    ? ControlPaint.Light(theme.Accent, 0.28f)
                    : (theme.Light ? Color.FromArgb(255, 128, 138, 152) : Color.FromArgb(255, 226, 232, 240));
                Color end = pinned
                    ? ControlPaint.Dark(theme.Accent, 0.05f)
                    : (theme.Light ? Color.FromArgb(255, 64, 74, 88) : Color.FromArgb(255, 166, 178, 194));
                RectangleF gradientRect = new RectangleF(r.X, r.Y, r.Width, Math.Max(2f, r.Height));
                using (LinearGradientBrush fill = new LinearGradientBrush(gradientRect, start, end,
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(fill, path);
                }

                if (theme.Light || pinned)
                {
                    Color outline = pinned
                        ? ControlPaint.Dark(theme.Accent, 0.18f)
                        : Color.FromArgb(112, 82, 96, 112);
                    using (Pen pen = new Pen(outline, 0.8f)) g.DrawPath(pen, path);
                }
                using (SolidBrush highlight = new SolidBrush(Color.FromArgb(pinned ? 130 : 185, 255, 255, 255)))
                    g.FillEllipse(highlight, cx - 3.8f * sx, top + 1.2f * sy, 6.8f * sx, 2.4f * sy);
            }
        }

        // The system-actions card at rest: one pill in the card's top-left corner, island-style. Everything
        // below it stays unpainted, and LayeredForm's alpha hit test follows the pixels, so the empty part of
        // the slot is click-through to the desktop instead of an invisible blocker.
        internal static RectangleF ShelfHeadingArea(RectangleF r,float scale)
        {
            // The search and pin hit targets stay full-size when the header scales down.
            return new RectangleF(r.X+21f,r.Y+14f,Math.Max(0,r.Width-21f-64f/scale),30f);
        }

        void DrawHeader(Graphics g, WidgetDef def, RectangleF r, ThemePalette theme)
        {
            bool showIcon = Config.ShowWidgetIcons;
            if (def.Kind == WidgetKind.ShelfDocs || def.Kind == WidgetKind.ShelfWork)
            {
                // Same metrics for both shelves, independent of list density and file count.
                var area = ShelfHeadingArea(r,Math.Min(1f,Math.Max(.5f,lastFit)));
                if (theme.Id=="invisible")
                    Ink.ShelfHeading(g,area,def.Name,def.Kind==WidgetKind.ShelfDocs,showIcon,null);
                else
                {
                    if(showIcon) Glyph.DrawInTile(g,GlyphFor(def),
                        new RectangleF(area.X,area.Y+5f,20f,20f),theme.Accent);
                    float inset = showIcon ? 28f : 0f;
                    var label = new RectangleF(area.X+inset,area.Y,Math.Max(1f,area.Width-inset),area.Height);
                    var face = Ink.ShelfFace(true);
                    Ink.Text(g,FitText(def.Name,face,label.Width),face,theme.Text,label,
                        StringAlignment.Near,StringAlignment.Center);
                }
                return;
            }
            if(theme.Id=="invisible"){
                Ink.CardHeading(g,new RectangleF(r.X+24,r.Y+14,r.Width-86,30),
                    def.Name,def.Kind==WidgetKind.ShelfDocs,showIcon,null,def.Kind==WidgetKind.GithubHot);
                return;
            }
            if(showIcon)Glyph.DrawInTile(g,GlyphFor(def),new RectangleF(r.X+21,r.Y+15,28,28),theme.Accent);
            float start=showIcon?60f:21f;
            Ink.Text(g,def.Name,VineDock.Typography.PixelWeighted(19f,VineDock.Weight.Semibold),theme.Text,
                new RectangleF(r.X+start,r.Y+13,Math.Max(20,r.Width-start-38),32),
                StringAlignment.Near,StringAlignment.Center);
        }

        static GlyphKind GlyphFor(WidgetDef def)
        {
            if (def.Glyph != GlyphKind.Widgets) return def.Glyph;
            switch (def.Kind)
            {
                case WidgetKind.Clock: return GlyphKind.Clock;
                case WidgetKind.Calendar: return GlyphKind.Calendar;
                case WidgetKind.ShelfWork:
                case WidgetKind.ShelfDocs:
                    return GlyphKind.Folder;
                case WidgetKind.GithubHot: return GlyphKind.Branch;
                default: return GlyphKind.Widgets;
            }
        }

        void DrawClock(Graphics g, RectangleF r, ThemePalette theme, DateTime now)
        {
            // The clock is the whole card: no title row, no icon, no meta badge and no
            // outer padding. The flip face is the only style; time is always local wall
            // clock so the old timezone/location override cannot make it read wrong.
            if(DeferredClock.HasValue)
                PaintClockFace(g,r,theme,DeferredClock.Value,true);
            else DrawFlipClock(g,r,theme,now);
        }

        // Use the same tabular face for all three leaves, including legacy profiles
        // which used the last slot for the day. Local time is sampled once per frame.
        internal static string ClockFooter(DateTime t){
            return t.ToString("M月d日",CultureInfo.InvariantCulture)+"   星期"+"日一二三四五六"[(int)t.DayOfWeek];
        }

        internal DateTime? DeferredClock {get;set;}
        static void DrawFlipClock(Graphics g,RectangleF r,ThemePalette theme,DateTime t){
            PaintClockFace(g,r,theme,t,false);
        }
        internal static void PaintClockFace(Graphics g,RectangleF r,ThemePalette theme,DateTime t,bool deferSeconds){
            float unit=Math.Min(r.Width/380f,r.Height/190f);
            if(unit<=0)return;
            var saved=g.Save();
            try{
                g.TranslateTransform(r.X+(r.Width-380*unit)/2,r.Y+(r.Height-190*unit)/2);
                g.ScaleTransform(unit,unit);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                bool clear=theme.Id=="invisible";
                Color accent=VineDock.Appearance.Accent(theme.Accent);
                bool bright=clear && Ink.LocalTone(g,new RectangleF(25,140,330,12))>0;
                Color rule=clear?(bright?Color.FromArgb(163,19,35,44):Color.FromArgb(188,242,246,255)):Color.FromArgb(120,theme.Text);
                string[] digits=t.ToString("HH':'mm':'ss",CultureInfo.InvariantCulture).Split(':');
                for(int i=0;i<3;i++){
                    var tile=new RectangleF(14+i*121,14,110,116);
                    if(i!=2 || !deferSeconds)DrawFlap(g,tile,digits[i],clear);
                    if(i==2)continue;
                    float cx=tile.Right+5.5f;
                    foreach(float y in new[]{61f,83f}){
                        using(var edge=new SolidBrush(Color.FromArgb(160,0,0,0)))g.FillEllipse(edge,cx-3.3f,y-2.8f,6.6f,6.6f);
                        using(var dot=new SolidBrush(clear?(bright?Color.FromArgb(19,35,44):Color.White):theme.Text))g.FillEllipse(dot,cx-2.4f,y-2.4f,4.8f,4.8f);
                    }
                }
                // The centre notch keeps the footer aligned with the minute pair.
                using(var pen=new Pen(rule,.85f)){
                    g.DrawLine(pen,25,144,355,144);
                    for(int i=0;i<=40;i++){
                        float x=25+i*8.25f;
                        g.DrawLine(pen,x,144,x,144+(i%5==0?6:3));
                    }
                }
                using(var marker=new SolidBrush(clear?(bright?Color.FromArgb(170,56,40):Color.FromArgb(255,161,83)):accent))
                    g.FillPolygon(marker,new[]{new PointF(184,135),new PointF(196,135),new PointF(190,143)});
                Ink.Text(g,ClockFooter(t),VineDock.Typography.PixelWeighted(17f,VineDock.Weight.Semibold),
                    clear?Color.White:theme.Text,new RectangleF(8,152,364,29),StringAlignment.Center,StringAlignment.Center);
            }finally{g.Restore(saved);}
        }

        [ThreadStatic] static Dictionary<string,Bitmap> clockTiles;
        [ThreadStatic] static int clockScale;
        internal static void DrawFlap(Graphics g,RectangleF tile,string value,bool clear){
            // Single-size cache per drawing thread. Round up so high-DPI displays retain fine edges.
            int scale;
            using(var tx=g.Transform) scale=Math.Min(4,Math.Max(1,(int)Math.Ceiling(Math.Abs(tx.Elements[0]))));
            if(clockTiles==null) clockTiles=new Dictionary<string,Bitmap>();
            if(clockScale!=scale || clockTiles.Count>=Math.Max(8,64/(scale*scale)) && !clockTiles.ContainsKey((clear?"c":"s")+value)) {
                foreach(var old in clockTiles.Values) old.Dispose();
                clockTiles.Clear();
                clockScale=scale;
            }
            string key=(clear?"c":"s")+value;
            Bitmap bitmap;
            if(!clockTiles.TryGetValue(key,out bitmap)){
                bitmap=new Bitmap(110*scale,116*scale,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using(var ctx=Graphics.FromImage(bitmap)){
                    ctx.ScaleTransform(scale,scale);
                    ctx.SmoothingMode=SmoothingMode.AntiAlias;
                    PaintFlap(ctx,new RectangleF(0,0,110,116),value,clear);
                }
                clockTiles.Add(key,bitmap);
            }
            g.DrawImage(bitmap,tile);
        }
        static void PaintFlap(Graphics g,RectangleF tile,string value,bool clear){
            float mid=tile.Top+tile.Height*.5f;
            using(var frame=Ink.Round(tile,14f)){
                using(var plate=new LinearGradientBrush(tile,Color.FromArgb(clear?210:248,17,20,28),Color.FromArgb(clear?188:245,40,43,54),90f))
                    g.FillPath(plate,frame);
                var old=g.Save();
                g.SetClip(frame,CombineMode.Intersect);
                var lower=new RectangleF(tile.X,mid,tile.Width,tile.Height*.5f);
                using(var shade=new LinearGradientBrush(lower,Color.FromArgb(80,0,0,0),Color.FromArgb(8,0,0,0),90f))
                    g.FillRectangle(shade,lower);
                using(var family=new FontFamily("Segoe UI"))
                using(var fmt=StringFormat.GenericTypographic)
                using(var numbers=new GraphicsPath())
                using(var sample=new GraphicsPath()){
                    sample.AddString("88",family,(int)FontStyle.Bold,100,PointF.Empty,fmt);
                    numbers.AddString(value,family,(int)FontStyle.Bold,100,PointF.Empty,fmt);
                    var baseBox=sample.GetBounds();
                    float sx=93f/baseBox.Width,sy=79f/baseBox.Height;
                    using(var tr=new Matrix(sx,0,0,sy,tile.Left+55f-(baseBox.Left+baseBox.Width/2)*sx,mid-(baseBox.Top+baseBox.Height/2)*sy))
                        numbers.Transform(tr);
                    using(var ink=new LinearGradientBrush(tile,Color.White,Color.FromArgb(188,193,205),90f)){
                        ink.InterpolationColors=new ColorBlend{
                            Colors=new[]{Color.White,Color.FromArgb(246,247,251),Color.FromArgb(201,206,217),Color.FromArgb(235,236,242)},
                            Positions=new[]{0f,.49f,.51f,1f}};
                        g.FillPath(ink,numbers);
                    }
                }
                using(var seam=new Pen(Color.FromArgb(235,8,9,14),1.8f))g.DrawLine(seam,tile.Left,mid,tile.Right,mid);
                using(var lip=new Pen(Color.FromArgb(42,Color.White),.8f))g.DrawLine(lip,tile.Left,mid+1,tile.Right,mid+1);
                foreach(float x in new[]{tile.Left+1,tile.Right-5}){
                    var pin=new RectangleF(x,mid-5,4,10);
                    using(var b=new LinearGradientBrush(pin,Color.FromArgb(90,94,104),Color.FromArgb(20,21,28),90f))Ink.FillRound(g,b,pin,1.7f);
                }
                g.Restore(old);
            }
        }

        sealed class CalendarMonthCache
        {
            public int Key;
            public readonly string[] Festival = new string[32];
            public readonly string[] Sub = new string[32];
        }

        static volatile CalendarMonthCache calendarMonth;

        static CalendarMonthCache CalendarMonth(DateTime now)
        {
            int key = now.Year * 12 + now.Month;
            CalendarMonthCache cache = calendarMonth;
            if (cache != null && cache.Key == key) return cache;
            cache = new CalendarMonthCache();
            cache.Key = key;
            int days = DateTime.DaysInMonth(now.Year, now.Month);
            for (int day = 1; day <= days; day++)
            {
                DateTime date = new DateTime(now.Year, now.Month, day);
                LunarCalendar.LunarDate lunar = LunarCalendar.FromSolar(date);
                cache.Sub[day] = LunarCalendar.CellText(lunar);
                cache.Festival[day] = LunarCalendar.Festival(date, lunar);
            }
            calendarMonth = cache;
            return cache;
        }

        static void DrawCalendar(Graphics g, RectangleF r, ThemePalette theme, DateTime now)
        {
            string[] weekdays = { "一", "二", "三", "四", "五", "六", "日" };
            DateTime first = new DateTime(now.Year, now.Month, 1);
            int offset = ((int)first.DayOfWeek + 6) % 7;
            int days = DateTime.DaysInMonth(now.Year, now.Month);
            int rows = Math.Max(1, (offset + days + 6) / 7);
            CardMetrics.CalendarLayout layout = CardMetrics.Calendar(r.Width, r.Height, rows);
            CalendarMonthCache cache = CalendarMonth(now);

            // Resolve shared fonts once per frame; the old loop asked Typography for two
            // fonts per day (80+ cached lookups/locks on every repaint).
            Font monthFont = Typo.Strong(17f);
            Font weekFont = Typo.UI(9.5f, FontStyle.Regular);
            Font dayFont = Typo.UI(11.5f, FontStyle.Regular);
            Font todayFont = Typo.UI(12.5f, FontStyle.Bold);
            Font subFont = Typo.UI(theme.Id == "invisible" ? 8.6f : 7.8f, FontStyle.Regular);
            Font festSubFont = Typo.UI(theme.Id == "invisible" ? 8.6f : 8f, FontStyle.Bold);
            Font festLongFont = Typo.UI(theme.Id == "invisible" ? 8f : 7.2f, FontStyle.Bold);
            Font lunarLabelFont = Typo.UI(9.5f, FontStyle.Regular);
            Font lunarStrongFont = Typo.Strong(18f);
            Font festNameFont = Typo.UI(10.5f, FontStyle.Regular);
            Font festValueFont = Typo.Strong(17f);
            Font festUnitFont = Typo.UI(9f, FontStyle.Regular);

            float left = layout.GridLeft;
            float cellWidth = layout.CellWidth;
            float cellHeight = layout.CellHeight;
            float gridTop = layout.GridTop;
            float gridWidth = layout.GridWidth;

            Ink.Text(g, now.Year.ToString(CultureInfo.InvariantCulture) + "年" +
                now.Month.ToString(CultureInfo.InvariantCulture) + "月",
                monthFont, theme.Text,
                new RectangleF(left, 14f, gridWidth, 26f));

            for (int i = 0; i < 7; i++)
            {
                Ink.Text(g, weekdays[i], weekFont,
                    i >= 5 ? theme.Danger : theme.Muted,
                    new RectangleF(left + cellWidth * i, 46f, cellWidth, 16f),
                    StringAlignment.Center, StringAlignment.Near);
            }

            for (int day = 1; day <= days; day++)
            {
                int index = offset + day - 1;
                int row = index / 7;
                int col = index % 7;
                float columnX = left + cellWidth * col;
                float cx = columnX + cellWidth / 2f;
                bool today = day == now.Day;
                float cellTop = gridTop + cellHeight * row;
                if (today)
                {
                    float pillH = Math.Min(Math.Max(26f, cellHeight - 8f), 42f);
                    float pillW = Math.Min(34f, Math.Max(24f, cellWidth - 6f));
                    RectangleF pill = new RectangleF(cx - pillW / 2f,
                        cellTop + (cellHeight - pillH) / 2f, pillW, pillH);
                    using (SolidBrush brush = new SolidBrush(Color.FromArgb(235, theme.Accent)))
                    {
                        Ink.FillRound(g, brush, pill, 9f);
                    }
                }

                float blockTop = cellTop + Math.Max(0f, (cellHeight - 33f) / 2f);
                Color dayColor = today ? (theme.Light ? Color.White : Color.FromArgb(15, 19, 23)) :
                    (col >= 5 ? theme.Danger : theme.Text);
                Ink.Text(g, day.ToString(CultureInfo.InvariantCulture),
                    today ? todayFont : dayFont, dayColor,
                    new RectangleF(columnX, blockTop, cellWidth, 18f),
                    StringAlignment.Center, StringAlignment.Near);

                string festival = cache.Festival[day] ?? "";
                string sub = festival.Length > 0 ? festival : (cache.Sub[day] ?? "");
                Color subColor = today ? (theme.Light ? Color.FromArgb(225, 255, 255, 255) : Color.FromArgb(235, 15, 19, 23)) :
                    (festival.Length > 0 ? theme.Accent : theme.Muted);
                Font subFace = festival.Length >= 3 ? festLongFont : (festival.Length > 0 ? festSubFont : subFont);
                Ink.Text(g, sub, subFace, subColor,
                    new RectangleF(columnX, blockTop + 17f, cellWidth, 15f),
                    StringAlignment.Center, StringAlignment.Near);
            }

            // Lunar strip on the right, then the next three festivals. The three
            // festival boxes divide the remaining height so tall cards never end in a
            // blank bottom band.
            float panelX = layout.PanelX;
            float panelWidth = layout.PanelWidth;
            LunarCalendar.LunarDate lunar = LunarCalendar.FromSolar(now);
            Ink.Text(g, "农历", lunarLabelFont, theme.Muted,
                new RectangleF(panelX, 12f, panelWidth, 16f));
            Ink.Text(g, (lunar.Leap ? "闰" : "") + LunarCalendar.MonthName(lunar.Month) +
                LunarCalendar.DayName(lunar.Day),
                lunarStrongFont, theme.Text,
                new RectangleF(panelX, 30f, panelWidth, 28f));
            if(theme.Id!="invisible")using (Pen line = new Pen(theme.Track, 1f))
            {
                g.DrawLine(line, panelX, 70f, panelX + panelWidth - 6f, 70f);
            }

            int lunarYear = lunar.Year;
            DateTime christmas = new DateTime(now.Year, 12, 25);
            if (christmas < now.Date) christmas = new DateTime(now.Year + 1, 12, 25);
            DateTime newYear = new DateTime(now.Year + 1, 1, 1);
            DateTime spring = LunarCalendar.SpringFestival(lunarYear);
            if (spring < now.Date) spring = LunarCalendar.SpringFestival(lunarYear + 1);

            float festivalStep = layout.FestivalHeight + layout.FestivalGap;
            DrawFestivalRow(g, theme, "圣诞", LunarCalendar.DaysUntil(christmas, now),
                panelX, layout.FestivalTop, panelWidth, layout.FestivalHeight,
                festNameFont, festValueFont, festUnitFont);
            DrawFestivalRow(g, theme, "元旦", LunarCalendar.DaysUntil(newYear, now),
                panelX, layout.FestivalTop + festivalStep, panelWidth, layout.FestivalHeight,
                festNameFont, festValueFont, festUnitFont);
            DrawFestivalRow(g, theme, "春节", LunarCalendar.DaysUntil(spring, now),
                panelX, layout.FestivalTop + festivalStep * 2f, panelWidth, layout.FestivalHeight,
                festNameFont, festValueFont, festUnitFont);
        }

        static void DrawFestivalRow(Graphics g, ThemePalette theme, string name, int days,
            float x, float y, float width, float height,
            Font nameFont, Font valueFont, Font unitFont)
        {
            RectangleF box = new RectangleF(x, y, width, height);
            if(theme.Id!="invisible")using (SolidBrush fill = new SolidBrush(Color.FromArgb(18, theme.Accent)))
            {
                Ink.FillRound(g, fill, box, 10f);
            }
            float top = y + Math.Max(7f, (height - 38f) / 2f);
            Ink.Text(g, name, nameFont, theme.Muted,
                new RectangleF(x + 10f, top, width - 20f, 15f));
            string value = days <= 0 ? "今天" : days.ToString(CultureInfo.InvariantCulture);
            Ink.Text(g, value, valueFont, theme.Accent,
                new RectangleF(x + 10f, top + 15f, width - 20f, 22f));
            if (days > 0)
            {
                Ink.Text(g, "天", unitFont, theme.Muted,
                    new RectangleF(x + width - 30f, top + 19f, 20f, 14f), StringAlignment.Far, StringAlignment.Near);
            }
        }





        static readonly Dictionary<string, float> TextWidthCache = new Dictionary<string, float>();

        // Measure in logical units on a 96-DPI bitmap, so layout never depends on the
        // monitor DPI; the renderer scales the finished logical layout afterwards.
        static float MeasureLogical(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            string key = font.Size.ToString("0.00", CultureInfo.InvariantCulture) + "|" +
                font.Style.ToString() + "|" + text;
            float cached;
            if (TextWidthCache.TryGetValue(key, out cached)) return cached;
            float width;
            using (Bitmap probe = new Bitmap(4, 4))
            using (Graphics mg = Graphics.FromImage(probe))
            {
                mg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                width = mg.MeasureString(text, font, new PointF(0f, 0f), StringFormat.GenericTypographic).Width;
            }
            TextWidthCache[key] = width;
            return width;
        }

        static string FitText(string text, Font font, float maxWidth)
        {
            if (MeasureLogical(text, font) <= maxWidth) return text;
            string ellipsis = "…";
            for (int len = text.Length - 1; len > 0; len--)
            {
                string trial = text.Substring(0, len).TrimEnd() + ellipsis;
                if (MeasureLogical(trial, font) <= maxWidth) return trial;
            }
            return ellipsis;
        }


    }
}
