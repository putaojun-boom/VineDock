using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using VineWidget;

namespace VineDock
{
    // Static landscape cached by the preview controls. No desktop capture or timers.
    static class LakeScene
    {
        static Color C(int rgb) { return Color.FromArgb(unchecked((int)0xff000000) | rgb); }

        public static Bitmap Render(ThemePalette theme, int w, int h)
        {
            int sky, horizon, rock, light;
            switch (theme.Id) {
                case "mist-day": sky=0x8FBEBB; horizon=0xFFE3BB; rock=0x164448; light=0xFFF2D1; break;
                case "glass": sky=0x518ADD; horizon=0xBCEFFB; rock=0x204998; light=0xFFFDF1; break;
                case "invisible": sky=0x183643; horizon=0x8AC5BD; rock=0x102D38; light=0xFAF2CD; break;
                case "paper": sky=0xC6D4E8; horizon=0xFFEEE1; rock=0x566784; light=0xFFFFFF; break;
                case "midnight": sky=0x111632; horizon=0x887EC2; rock=0x0E173D; light=0xFFF1DA; break;
                default: sky=0x0B242E; horizon=0x558C90; rock=0x071F2A; light=0xFFCC99; break;
            }
            var image=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(image)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                float water=.64f*h, x=.76f*w, y=.29f*h, r=Math.Min(w*.054f,h*.106f);
                var rng=new Random(912);
                using(var b=new LinearGradientBrush(new PointF(0,-1),new PointF(0,water+2),C(sky),C(horizon)))
                    g.FillRectangle(b,0,0,w,h);
                if(!theme.Light) using(var star=new SolidBrush(Color.FromArgb(156,Color.White))) {
                    for(int i=0;i<w/8;i++){
                        float d=i%8==0?1.85f:1;
                        g.FillEllipse(star,rng.Next(w),rng.Next(Math.Max(1,(int)(h*.4))),d,d);
                    }
                }
                using(var halo=new GraphicsPath()){
                    halo.AddEllipse(x-r*4,y-r*4,8*r,8*r);
                    using(var glow=new PathGradientBrush(halo)){
                        glow.CenterColor=Color.FromArgb(120,C(light));glow.SurroundColors=new[]{Color.FromArgb(0,C(light))};
                        g.FillPath(glow,halo);
                    }
                }
                using(var disk=new SolidBrush(C(light)))g.FillEllipse(disk,x-r,y-r,2*r,2*r);
                // Layered ridges with a valley under the sun.
                for(int j=0;j<3;j++){
                    var ridge=new PointF[163];
                    for(int i=0;i<=160;i++){
                        double u=i/160.0;
                        double v=.47+.085*j+.08*Math.Cos(u*10-1+j)+.045*Math.Sin(27*u+2*j)
                            +.017*Math.Cos(56*u+j)+.018*rng.NextDouble()+.12*Math.Exp(-Math.Pow((u-.76)*9,2));
                        ridge[i]=new PointF((float)(w*u),Math.Min(water,(float)v*h));
                    }
                    ridge[161]=new PointF(w,water+1);ridge[162]=new PointF(0,water+1);
                    using(var ink=new SolidBrush(Color.FromArgb(62+j*48,C(rock))))g.FillPolygon(ink,ridge);
                }
                using(var lake=new LinearGradientBrush(new PointF(0,water-1),new PointF(0,h+1),C(horizon),C(rock)))
                    g.FillRectangle(lake,0,water,w,h-water);
                using(var pen=new Pen(Color.FromArgb(140,C(light)),Math.Max(1,h/170f))){
                    for(int i=0;i<36;i++){
                        float t=i/36f, dx=(float)(rng.NextDouble()-.5)*r*(1+t*2),len=(float)rng.NextDouble()*r*.8f;
                        float yy=water+t*h*.32f;
                        g.DrawLine(pen,x+dx-len,yy,x+dx+len,yy);
                    }
                }
                for(int j=0;j<2;j++){
                    float offset=j==0?0:w, direction=j==0?1:-1;
                    using(var b=new SolidBrush(Color.FromArgb(224,C(rock)))){
                        for(int i=0;i<100;i++){
                            float u=i/100f,xx=offset+direction*u*w*(j==0?.36f:.2f);
                            float yy=h*(.42f+.63f*u+.04f*(float)Math.Sin(u*10+j));
                            float tree=h*(float)rng.NextDouble()*.13f*(1-u);
                            g.FillRectangle(b,xx-w*.005f,yy,w*.01f,h);
                            g.FillPolygon(b,new[]{new PointF(xx,yy-tree),new PointF(xx-tree*.24f,yy+3),new PointF(xx+tree*.24f,yy+3)});
                        }
                    }
                }
            }
            return image;
        }
    }

    static class DockMarker
    {
        public static void Paint(Graphics g,float cx,float y,float scale,Color accent)
        {
            using(var edge=new Pen(Color.FromArgb(114,accent.GetBrightness()>.58f?Color.Black:Color.White),4.8f*scale))
            using(var pen=new Pen(accent,3f*scale)){
                edge.StartCap=edge.EndCap=pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLine(edge,cx-5.5f*scale,y,cx+5.5f*scale,y);
                g.DrawLine(pen,cx-5.5f*scale,y,cx+5.5f*scale,y);
            }

        }
    }

    sealed class AccentSwatch : Button
    {
        public bool Chosen;
        public Color Ink;
        public AccentSwatch() { FlatStyle=FlatStyle.Flat; DoubleBuffered=true; }
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;
            g.Clear(SetUi.Card);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int d=Math.Min(Width,Height)-7;
            if(d<2)return;
            Rectangle r=new Rectangle((Width-d)/2,(Height-d)/2,d,d);
            using(var fill=new SolidBrush(Ink))g.FillEllipse(fill,r);
            if(Chosen || Focused || ClientRectangle.Contains(PointToClient(Cursor.Position))){
                r.Inflate(2,2);
                using(var pen=new Pen(Chosen||Focused?SetUi.Text:SetUi.Dim,Chosen?2:1))g.DrawEllipse(pen,r);
            }
            if(Chosen)using(var check=new Pen(Color.FromArgb(38,Color.Black),2))
                g.DrawEllipse(check,(Width-5)/2,(Height-5)/2,5,5);
            if(Chosen)g.FillEllipse(Brushes.White,(Width-5)/2,(Height-5)/2,5,5);
        }
    }
}
