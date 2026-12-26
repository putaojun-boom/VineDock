using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace VineWidget
{
    class ThemePalette
    {
        public ThemePalette Copy() { return (ThemePalette)MemberwiseClone(); }
        public string Id;
        public string Name;
        public string Subtitle;
        public bool Light;
        public Color Card;
        public Color CardAlt;
        public Color Border;
        public Color Text;
        public Color Muted;
        public Color Accent;
        public Color Cyan;
        public Color Violet;
        public Color Amber;
        public Color Green;
        public Color Danger;
        public Color Track;
        public Color Window;
        public Color Rail;
        public Color Surface;
        public Color SurfaceHover;
        public Color SoftBorder;
        public int ShadowAlpha;
    }

    static class Themes
    {
        public static readonly ThemePalette Graphite = new ThemePalette
        {
            Id = "graphite",
            Name = "石墨",
            Subtitle = "深色玻璃与薄荷色",
            Light = false,
            Card = Color.FromArgb(240, 16, 21, 27),
            CardAlt = Color.FromArgb(245, 22, 28, 36),
            Border = Color.FromArgb(30, 255, 255, 255),
            Text = Color.FromArgb(238, 241, 244),
            Muted = Color.FromArgb(150, 160, 170),
            Accent = Color.FromArgb(125, 226, 196),
            Cyan = Color.FromArgb(76, 201, 240),
            Violet = Color.FromArgb(155, 93, 229),
            Amber = Color.FromArgb(255, 209, 102),
            Green = Color.FromArgb(6, 214, 160),
            Danger = Color.FromArgb(255, 99, 99),
            Track = Color.FromArgb(32, 255, 255, 255),
            Window = Color.FromArgb(252, 10, 13, 17),
            Rail = Color.FromArgb(245, 13, 17, 22),
            Surface = Color.FromArgb(255, 16, 22, 29),
            SurfaceHover = Color.FromArgb(255, 23, 31, 40),
            SoftBorder = Color.FromArgb(30, 255, 255, 255),
            ShadowAlpha = 105
        };

        public static readonly ThemePalette Paper = new ThemePalette
        {
            Id = "paper",
            Name = "雪白",
            Subtitle = "纯白卡片与海蓝强调色",
            Light = true,
            Card = Color.FromArgb(250, 255, 255, 255),
            CardAlt = Color.FromArgb(252, 252, 253, 255),
            Border = Color.FromArgb(34, 22, 32, 44),
            Text = Color.FromArgb(30, 28, 34),
            Muted = Color.FromArgb(106, 110, 118),
            Accent = Color.FromArgb(0, 106, 214),
            Cyan = Color.FromArgb(0, 122, 255),
            Violet = Color.FromArgb(126, 78, 190),
            Amber = Color.FromArgb(190, 116, 10),
            Green = Color.FromArgb(20, 143, 96),
            Danger = Color.FromArgb(205, 58, 52),
            Track = Color.FromArgb(24, 30, 40, 52),
            Window = Color.FromArgb(252, 247, 249, 252),
            Rail = Color.FromArgb(246, 241, 244, 249),
            Surface = Color.FromArgb(255, 255, 255),
            SurfaceHover = Color.FromArgb(255, 248, 251, 255),
            SoftBorder = Color.FromArgb(34, 22, 32, 44),
            ShadowAlpha = 42
        };

        public static readonly ThemePalette Aurora = new ThemePalette
        {
            Id = "aurora",
            Name = "极光",
            Subtitle = "深海军蓝与青色",
            Light = false,
            Card = Color.FromArgb(238, 9, 17, 30),
            CardAlt = Color.FromArgb(245, 14, 25, 42),
            Border = Color.FromArgb(38, 112, 205, 220),
            Text = Color.FromArgb(240, 245, 249),
            Muted = Color.FromArgb(145, 164, 182),
            Accent = Color.FromArgb(113, 212, 219),
            Cyan = Color.FromArgb(76, 201, 240),
            Violet = Color.FromArgb(167, 112, 255),
            Amber = Color.FromArgb(255, 209, 102),
            Green = Color.FromArgb(6, 214, 160),
            Danger = Color.FromArgb(255, 107, 129),
            Track = Color.FromArgb(34, 255, 255, 255),
            Window = Color.FromArgb(238, 9, 17, 30),
            Rail = Color.FromArgb(245, 14, 25, 42),
            Surface = Color.FromArgb(255, 15, 24, 40),
            SurfaceHover = Color.FromArgb(255, 23, 35, 54),
            SoftBorder = Color.FromArgb(38, 112, 205, 220),
            ShadowAlpha = 125
        };

        public static readonly ThemePalette Glass = new ThemePalette
        {
            Id = "glass",
            Name = "液态玻璃",
            Subtitle = "iOS 半透明与虹彩",
            Light = true,
            // Layers are deliberately a little translucent so the desktop glows through,
            // with a cool white rim instead of a hard grey border.
            Card = Color.FromArgb(214, 255, 255, 255),
            CardAlt = Color.FromArgb(230, 250, 253, 255),
            Border = Color.FromArgb(120, 255, 255, 255),
            Text = Color.FromArgb(28, 38, 54),
            Muted = Color.FromArgb(104, 121, 143),
            Accent = Color.FromArgb(0, 122, 255),
            Cyan = Color.FromArgb(90, 200, 250),
            Violet = Color.FromArgb(175, 130, 255),
            Amber = Color.FromArgb(255, 179, 64),
            Green = Color.FromArgb(52, 199, 89),
            Danger = Color.FromArgb(255, 69, 58),
            Track = Color.FromArgb(52, 120, 150, 190),
            Window = Color.FromArgb(232, 242, 252),
            Rail = Color.FromArgb(230, 250, 253, 255),
            Surface = Color.FromArgb(255, 255, 255),
            SurfaceHover = Color.FromArgb(255, 242, 249, 255),
            SoftBorder = Color.FromArgb(110, 255, 255, 255),
            ShadowAlpha = 48
        };

        static ThemePalette Tint(string id, string name, int bg, int accent, bool light)
        {
            var t = (light ? Paper : Aurora).Copy();
            t.Id = id; t.Name = name; t.Subtitle = name;
            t.Window = Color.FromArgb(bg | unchecked((int)0xff000000));
            t.Accent = Color.FromArgb(accent | unchecked((int)0xff000000));
            t.Rail = Mix(t.Window, t.Accent, 7);
            t.Surface = Mix(t.Window, Color.White, light ? 65 : 6);
            t.Card = Color.FromArgb(id == "midnight" ? 190 : 235, t.Surface);
            t.CardAlt = t.SurfaceHover = Mix(t.Surface, t.Accent, 10);
            t.Border = t.SoftBorder = Color.FromArgb(48,t.Accent);
            return t;
        }
        static Color Mix(Color a, Color b, int n)
        {
            return Color.FromArgb(a.R+(b.R-a.R)*n/100,a.G+(b.G-a.G)*n/100,a.B+(b.B-a.B)*n/100);
        }
        public static bool IsMist(string id) { return id == "mist-day" || id == "mist-night"; }
        static ThemePalette Mist(bool day)
        {
            var t = day ? Tint("mist-day","雾岛·昼",0xf2f0e9,0xaa3828,true)
                        : Tint("mist-night","雾岛·夜",0x152326,0xff876e,false);
            t.Text = day ? Color.FromArgb(25,47,48) : Color.FromArgb(238,243,237);
            t.Muted = day ? Color.FromArgb(71,90,89) : Color.FromArgb(179,199,193);
            t.Rail = Mix(t.Window,t.Text,5);
            t.Track = Color.FromArgb(42,t.Text);
            return t;
        }
        // Curated themes exposed in Settings (glass, midnight, mist-day, mist-night, paper, invisible),
        // plus graphite/aurora kept for legacy dark configuration compatibility.
        public static readonly ThemePalette[] All = { Graphite, Paper, Aurora, Glass,
            Tint("invisible","隐形",0x161e25,0x81e6cf,false),
            Tint("midnight","午夜玻璃",0x101625,0x93b6ff,false), Mist(true), Mist(false) };

        public static ThemePalette Get(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (string.Equals(All[i].Id, id, StringComparison.OrdinalIgnoreCase)) return All[i];
            }
            return Paper;
        }
    }

    static class Ink
    {
        [ThreadStatic] internal static bool OnWallpaper;
        internal static Font ShelfFace(bool title){
            string mode=VineDock.SetCfg.Get("shelf-weight");
            var weight=mode=="2"?VineDock.Weight.Semibold:mode=="1"?VineDock.Weight.Regular:
                title?VineDock.Weight.Semibold:VineDock.Weight.Regular;
            return VineDock.Typography.PixelWeighted(title?17f:13.2f*Typo.ExtraScale,weight);
        }
        [ThreadStatic] internal static Point ScreenOrigin;
        [ThreadStatic] internal static Rectangle ScreenArea;
        internal static int LocalTone(Graphics g,RectangleF r){
            var tone=VineDock.WallpaperTone.Current;
            if(tone==null || ScreenArea.IsEmpty)return 0;
            var pts=new[]{r.Location,new PointF(r.Right,r.Bottom)};
            g.TransformPoints(CoordinateSpace.Device,CoordinateSpace.World,pts);
            return tone.Tone(tone.Monitor(ScreenArea),new RectangleF(ScreenOrigin.X+pts[0].X,ScreenOrigin.Y+pts[0].Y,
                pts[1].X-pts[0].X,pts[1].Y-pts[0].Y));
        }
        static readonly PointF[] haloOffsets={ new PointF(-1.2f,0),new PointF(1.2f,0),new PointF(0,-1.1f),new PointF(0,1.35f),
            new PointF(-.85f,-.8f),new PointF(.85f,-.8f),new PointF(-.9f,1),new PointF(.9f,1) };
        public static GraphicsPath Round(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0.1f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = radius * 2f;
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Brush brush, RectangleF rect, float radius)
        {
            using (GraphicsPath path = Round(rect, radius)) g.FillPath(brush, path);
        }


        public static void Shadow(Graphics g, RectangleF rect, float radius, int alpha)
        {
            for (int i = 4; i >= 1; i--)
            {
                RectangleF r = rect;
                r.Inflate(i * 2.6f, i * 2.2f);
                r.Y += 5f + i * 0.6f;
                int a = alpha / (i + 4);
                if (a < 2) continue;
                using (GraphicsPath path = Round(r, radius + i * 2f))
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(a, 0, 0, 0)))
                {
                    g.FillPath(brush, path);
                }
            }
        }

        public static void Card(Graphics g, RectangleF rect, ThemePalette theme, float opacity, float radius,
            Bitmap backdrop = null, Bitmap sharp = null)
        {
            Shadow(g, rect, radius, theme.ShadowAlpha);
            if (theme.Id == "glass")
            {
                VineDock.LiquidGlass.DrawCard(g, rect, radius, theme.Light, opacity, backdrop, sharp);
                return;
            }
            using (GraphicsPath path = Round(rect, radius))
            {
                int alpha = (int)Math.Round(theme.Card.A * opacity);
                if (alpha < 0) alpha = 0;
                if (alpha > 255) alpha = 255;
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(alpha, theme.Card)))
                {
                    g.FillPath(fill, path);
                }

                RectangleF glossRect = new RectangleF(rect.X, rect.Y, rect.Width, rect.Height * 0.55f);
                using (GraphicsPath glossPath = Round(glossRect, radius))
                using (LinearGradientBrush gloss = new LinearGradientBrush(
                    glossRect, Color.FromArgb(theme.Light ? 70 : 18, 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical))
                {
                    GraphicsState state = g.Save();
                    g.SetClip(path);
                    g.FillPath(gloss, glossPath);
                    g.Restore(state);
                }

                using (Pen pen = new Pen(theme.Border, 1f))
                {
                    g.DrawPath(pen, path);
                }
            }
        }

        // The title sets the ink for both elements. Only the icon's outer stroke
        // needs extra contrast if a stripe passes between the icon and title.
        internal static bool AccentEdge(int glyph,int text){return glyph!=text || text==0;}
        internal static void ShelfHeading(Graphics g,RectangleF area,string title,bool docs,bool icon,int? exampleTone){
            CardHeading(g,area,title,docs,icon,exampleTone,false);
        }
        internal static void CardHeading(Graphics g,RectangleF area,string title,bool docs,bool icon,int? exampleTone,bool branch){
            Font font=ShelfFace(true);
            float gap=icon?30f:0f;
            if(area.Width<=gap+2)return;
            var glyph=new RectangleF(area.X,area.Y+(area.Height-20)*.5f,20,20);
            var label=new RectangleF(area.X+gap,area.Y,area.Width-gap,area.Height);
            bool accentEdge=false;
            int tone;
            if(exampleTone.HasValue)tone=exampleTone.Value;
            else{
                var ink=label;
                ink.Width=Math.Min(label.Width,g.MeasureString(title,font).Width);
                tone=LocalTone(g,ink);
                if(icon)accentEdge=AccentEdge(LocalTone(g,glyph),tone);
            }
            if(icon){
                var state=g.Save();
                try {
                    g.TranslateTransform(glyph.X,glyph.Y);
                    using(var path=new GraphicsPath()){
                        if(branch) {
                            path.AddEllipse(2,1,5,5);path.StartFigure();path.AddEllipse(13,2,5,5);
                            path.StartFigure();path.AddEllipse(2,14,5,5);
                            path.StartFigure();path.AddLine(4.5f,6,4.5f,14);
                            path.StartFigure();path.AddBezier(4.5f,13,5,8,15.5f,13,15.5f,7);
                        } else if(docs){
                            path.AddPolygon(new[]{new PointF(3,1.5f),new PointF(12,1.5f),new PointF(17,6.5f),
                                new PointF(17,18.5f),new PointF(3,18.5f)});
                            path.StartFigure();path.AddLines(new[]{new PointF(12,2),new PointF(12,6.5f),new PointF(16.5f,6.5f)});
                            path.StartFigure();path.AddLine(6.5f,10,13.5f,10);
                            path.StartFigure();path.AddLine(6.5f,14,11,14);
                        }else{
                            using(var bag=Round(new RectangleF(1.1f,5,17.8f,12.5f),2.2f))path.AddPath(bag,false);
                            path.StartFigure();path.AddLines(new[]{new PointF(6.5f,5),new PointF(6.5f,2),
                                new PointF(13.5f,2),new PointF(13.5f,5)});
                            path.StartFigure();path.AddLine(1.5f,10,18.5f,10);
                            path.StartFigure();path.AddLine(10,9,10,12);
                        }
                        bool strong=accentEdge && VineDock.SetCfg.Get("wallpaper-contrast")!="0";
                        using(var shadow=new Pen(tone>0?Color.FromArgb(strong?218:accentEdge?172:110,Color.White):
                            Color.FromArgb(strong?198:accentEdge?150:70,5,11,18),strong?3.8f:3f){LineJoin=LineJoin.Round})
                        using(var stroke=new Pen(tone>0?Color.FromArgb(15,27,39):Color.White,1.65f){
                            LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
                            g.DrawPath(shadow,path);g.DrawPath(stroke,path);
                        }
                    }
                }finally{g.Restore(state);}
            }
            TextCore(g,title,font,Color.White,label,StringAlignment.Near,StringAlignment.Center,tone);
        }

        [ThreadStatic] static StringFormat[] textFormats;
        [ThreadStatic] static SolidBrush textBrush;
        [ThreadStatic] static SolidBrush haloBrush;

        static StringFormat TextFormat(StringAlignment h, StringAlignment v)
        {
            int index = (int)v * 3 + (int)h;
            StringFormat[] formats = textFormats;
            if (formats == null)
            {
                formats = new StringFormat[9];
                textFormats = formats;
            }
            StringFormat format = formats[index];
            if (format == null)
            {
                format = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip);
                format.Alignment = h;
                format.LineAlignment = v;
                format.Trimming = StringTrimming.EllipsisCharacter;
                formats[index] = format;
            }
            return format;
        }

        public static void Text(Graphics g, string text, Font font, Color color, RectangleF rect,
            StringAlignment h, StringAlignment v)
        {
            TextCore(g,text,font,color,rect,h,v,null);
        }
        static void TextCore(Graphics g,string text,Font font,Color color,RectangleF rect,
            StringAlignment h,StringAlignment v,int? fixedTone)
        {
            if (string.IsNullOrEmpty(text)) return;
            // Reuse one format and two brushes per UI thread. A calendar repaint calls
            // this ~100 times; allocating 200 GDI+ objects per frame was a measurable
            // part of hover/resize latency across every card.
            StringFormat format = TextFormat(h, v);
            SolidBrush brush = textBrush;
            if (brush == null) { brush = new SolidBrush(color); textBrush = brush; }
            else brush.Color = color;
            // GDI+ lays glyphs out inside the rectangle and shaves off ascenders /
            // descenders when the box is a pixel shorter than the font's line
            // height. Inflate vertically so the full glyph is always painted.
            RectangleF drawRect = rect;
            drawRect.Y -= 2f;
            drawRect.Height += 4f;
            if((OnWallpaper || fixedTone.HasValue) && color.A>80 && color.GetBrightness()>.42f){
                // Only darken the glyph perimeter. The wallpaper between lines stays untouched.
                RectangleF inkRect=rect;
                if(!fixedTone.HasValue && rect.Width>85){
                    float measured=Math.Min(rect.Width,g.MeasureString(text,font).Width);
                    if(h==StringAlignment.Center)inkRect.X+=(rect.Width-measured)/2;
                    if(h==StringAlignment.Far)inkRect.X+=rect.Width-measured;
                    inkRect.Width=measured;
                }
                int tone=fixedTone??LocalTone(g,inkRect);
                if(tone>0){
                    Color dark=color.R>color.G+35?Color.FromArgb(136,34,38):
                        color.G>color.R+40?Color.FromArgb(2,73,67):Color.FromArgb(15,27,39);
                    brush.Color=Color.FromArgb(color.A,dark);
                }
                bool mixed=tone==0;
                bool strong=mixed && VineDock.SetCfg.Get("wallpaper-contrast")!="0";
                Color haloColor=tone>0?Color.FromArgb(125,255,255,255):Color.FromArgb(tone<0?70:strong?169:125,5,11,18);
                SolidBrush halo = haloBrush;
                if (halo == null) { halo = new SolidBrush(haloColor); haloBrush = halo; }
                else halo.Color = haloColor;
                for(int i=0;i<(tone==0?8:4);i++){
                    var d=haloOffsets[i];
                    float edge=strong?.98f:.72f;
                    var outline=drawRect;outline.Offset(d.X*edge,d.Y*edge+.24f);
                    g.DrawString(text,font,halo,outline,format);
                }
            }
            g.DrawString(text, font, brush, drawRect, format);
        }

        public static void Text(Graphics g, string text, Font font, Color color, float x, float y, float w, float h)
        {
            Text(g, text, font, color, new RectangleF(x, y, w, h), StringAlignment.Near, StringAlignment.Near);
        }

        public static void Text(Graphics g, string text, Font font, Color color, RectangleF rect)
        {
            Text(g, text, font, color, rect, StringAlignment.Near, StringAlignment.Near);
        }

        public static void Wrap(Graphics g, string text, Font font, Color color, RectangleF rect)
        {
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Near;
                format.LineAlignment = StringAlignment.Near;
                format.Trimming = StringTrimming.EllipsisCharacter;
                format.FormatFlags = StringFormatFlags.LineLimit;
                g.DrawString(text, font, brush, rect, format);
            }
        }



        public static void Bar(Graphics g, RectangleF rect, float percent, Color accent, Color track)
        {
            if (percent < 0f) percent = 0f;
            if (percent > 100f) percent = 100f;
            using (GraphicsPath bgPath = Round(rect, rect.Height / 2f))
            using (SolidBrush bg = new SolidBrush(track))
            {
                g.FillPath(bg, bgPath);
            }
            if (percent <= 0.1f) return;
            float width = rect.Width * percent / 100f;
            if (width < rect.Height) width = rect.Height;
            RectangleF fg = new RectangleF(rect.X, rect.Y, width, rect.Height);
            using (GraphicsPath fgPath = Round(fg, rect.Height / 2f))
            using (SolidBrush brush = new SolidBrush(accent))
            {
                g.FillPath(brush, fgPath);
            }
        }

        public static void Switch(Graphics g, RectangleF rect, bool on, Color accent)
        {
            float radius = rect.Height / 2f;
            Color offTrack = Color.FromArgb(42, 20, 28, 38);
            Color offKnob = Color.FromArgb(250, 255, 255, 255);
            Color onKnob = Color.FromArgb(250, 255, 255, 255);
            using (GraphicsPath path = Round(rect, radius))
            using (SolidBrush track = new SolidBrush(on ? Color.FromArgb(230, accent) : offTrack))
            {
                g.FillPath(track, path);
            }
            float knob = rect.Height - 6f;
            float x = on ? rect.Right - knob - 3f : rect.X + 3f;
            using (SolidBrush brush = new SolidBrush(on ? onKnob : offKnob))
            {
                g.FillEllipse(brush, x, rect.Y + 3f, knob, knob);
            }
        }

        public static void Button(Graphics g, RectangleF rect, string label, ThemePalette theme,
            bool primary, bool danger, bool hover, Font font = null, bool field = false)
        {
            Color fill;
            Color text;
            Color outline;
            if (danger)
            {
                fill = hover ? Color.FromArgb(32, theme.Danger) : Color.FromArgb(18, theme.Danger);
                text = theme.Danger;
                outline = Color.FromArgb(90, theme.Danger);
            }
            else if (primary)
            {
                fill = hover ? Color.FromArgb(255, theme.Accent) : Color.FromArgb(235, theme.Accent);
                text = theme.Light ? Color.White : Color.FromArgb(14, 18, 22);
                outline = Color.FromArgb(0, theme.Accent);
            }
            else
            {
                // Flat buttons get a standard light-neutral button fill so they read
                // as controls rather than another white input box, while all of them
                // keep the same colour. #F1F1F1 was almost indistinguishable from the
                // card surface; 24/255 of the text colour lands around #E7E8EA.
                fill = hover ? theme.SurfaceHover :
                    (field ? Color.FromArgb(24, theme.Text) : theme.Surface);
                text = theme.Text;
                outline = field ? theme.SoftBorder
                    : (theme.Light ? Color.FromArgb(54, 22, 32, 44) : Color.FromArgb(52, 255, 255, 255));
            }
            using (GraphicsPath path = Round(rect, 8f))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(outline, 1f))
            {
                g.FillPath(brush, path);
                if (!primary) g.DrawPath(pen, path);
            }
            Text(g, label, font ?? Typo.UI(11.5f, FontStyle.Regular), text, rect, StringAlignment.Center, StringAlignment.Center);
        }
    }

    static class Typo
    {
        static readonly Dictionary<string, Font> cache = new Dictionary<string, Font>();
        static readonly HashSet<string> families = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static Typo()
        {
            try
            {
                FontFamily[] all = FontFamily.Families;
                for (int i = 0; i < all.Length; i++)
                {
                    families.Add(all[i].Name);
                    all[i].Dispose();
                }
            }
            catch { }
        }

        static string Pick(string wanted, string fallback)
        {
            if (families.Contains(wanted)) return wanted;
            if (families.Contains(fallback)) return fallback;
            return "Segoe UI";
        }

        // VineWidget draws into a scaled canvas, so its historical "px" sizes read
        // noticeably smaller than the WinForms Settings page. Keep one readable base
        // scale here instead of tuning every label independently.
        const float UiScale = 1.32f;

        // The Settings window raises this for 2K/4K screens. Standalone widget
        // surfaces keep the normal scale because they already follow the desktop DPI.
        public static float ExtraScale = 1f;

        public static Font UI(float px, FontStyle style)
        {
            return GetShared(px * UiScale * ExtraScale, false, style);
        }

        // Semibold through a real face (Noto Sans SC Medium) rather than a synthetic bold,
        // so a widget label looks like the same typeface as the Settings window.
        public static Font Strong(float px)
        {
            return VineDock.Typography.PixelWeighted(px * UiScale * ExtraScale, VineDock.Weight.Semibold);
        }

        public static Font Display(float px, FontStyle style)
        {
            return GetShared(px * 1.08f * ExtraScale, true, style);
        }

        public static Font Light(float px)
        {
            // Hero numerals already have their own card-sized layout boxes; only the
            // small UI copy needs the readability scale.
            return GetShared(px, true, FontStyle.Regular);
        }

        // True light face for oversized clock digits: Segoe UI Light ships with Windows 11
        // and keeps its thin strokes at 100 px, where Inter Regular turns chunky.
        public static Font Thin(float px)
        {
            return Get(Pick("Segoe UI Light", "Segoe UI"), px, FontStyle.Regular);
        }

        // Semi-bold condensed face for the mechanical split-flap cards.
        public static Font Flip(float px)
        {
            return Get(Pick("DIN Next LT Pro Medium", Pick("Bahnschrift SemiBold Condensed", "Segoe UI Semibold")), px, FontStyle.Regular);
        }

        // Song/serif face for the 十二时辰 dial; Noto Serif SC ships with the app's font set.
        public static Font Serif(float px)
        {
            return Get(Pick("Noto Serif SC Medium", Pick("Noto Serif SC", "SimSun")), px, FontStyle.Regular);
        }

        public static Font Mono(float px, FontStyle style)
        {
            return Get(Pick("Cascadia Mono", "Consolas"), px * UiScale * ExtraScale, style);
        }

        // Every widget label now uses the same Inter/Noto Sans SC family as the
        // Settings window; only the pixel size differs.
        static Font GetShared(float px, bool display, FontStyle style)
        {
            return VineDock.Typography.Pixel(px, display, style);
        }

        static Font Get(string family, float px, FontStyle style)
        {
            string key = family + "|" + px.ToString("0.0") + "|" + ((int)style).ToString();
            Font font;
            if (!cache.TryGetValue(key, out font))
            {
                font = new Font(family, px, style, GraphicsUnit.Pixel);
                cache[key] = font;
            }
            return font;
        }
    }
}
