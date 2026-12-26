using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace VineWidget
{
    // Keep the exact pixels underneath the transparent seconds leaf, including
    // wallpaper and glass, so alpha never accumulates on repeated updates.
    internal sealed class SecondsLayer : IDisposable {
        readonly Bitmap patch;
        readonly Size size;
        readonly float dpi;
        readonly bool clear;
        readonly long minute;
        public readonly Rectangle Dirty;
        public SecondsLayer(Bitmap frame,float scale,bool invisible,DateTime time){
            size=frame.Size;dpi=scale;clear=invisible;
            minute=time.Ticks/TimeSpan.TicksPerMinute;
            float s=Math.Min(size.Width/380f,size.Height/190f);
            float x=(size.Width-380*s)*.5f+256*s,y=(size.Height-190*s)*.5f+14*s;
            Dirty=Rectangle.Intersect(new Rectangle(Point.Empty,size),Rectangle.FromLTRB(
                (int)Math.Floor(x)-3,(int)Math.Floor(y)-3,
                (int)Math.Ceiling(x+110*s)+3,(int)Math.Ceiling(y+116*s)+3));
            patch=frame.Clone(Dirty,PixelFormat.Format32bppPArgb);
        }
        public bool Fits(Size next,float scale,DateTime time){
            return size==next && scale==dpi && minute==time.Ticks/TimeSpan.TicksPerMinute;
        }
        public void Draw(Bitmap target,DateTime time){
            using(var g=Graphics.FromImage(target)){
                g.CompositingMode=CompositingMode.SourceCopy;
                g.DrawImageUnscaled(patch,Dirty.Location);
                g.CompositingMode=CompositingMode.SourceOver;
                g.SetClip(Dirty);
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                float w=size.Width/dpi,h=size.Height/dpi,s=Math.Min(w/380f,h/190f);
                g.ScaleTransform(dpi,dpi);
                g.TranslateTransform((w-380*s)*.5f,(h-190*s)*.5f);
                g.ScaleTransform(s,s);
                WidgetBoard.DrawFlap(g,new RectangleF(256,14,110,116),time.Second.ToString("00",CultureInfo.InvariantCulture),clear);
            }
        }
        public void Dispose(){patch.Dispose();}
    }

    partial class WidgetCardWindow
    {
        SecondsLayer seconds;
        bool preparingClock;
        void ReleaseClock(){if(seconds!=null){seconds.Dispose();seconds=null;}}
        protected override void FinishFrame(){
            if(!preparingClock || !painter.DeferredClock.HasValue)return;
            var now=painter.DeferredClock.Value;
            seconds=new SecondsLayer(Canvas,DpiScale,Themes.Get(VineDock.VineWidgetTheme.CurrentWidgetTheme()).Id=="invisible",now);
            seconds.Draw(Canvas,now);
        }
        public void TickClock(DateTime now){
            if(!IsHandleCreated || IsDisposed || dragging || resizing || pointerInside || Width<80 || Height<48){
                Render();return;
            }
            if(seconds==null || Canvas==null || !seconds.Fits(Size,DpiScale,now)){
                ReleaseClock();
                preparingClock=true;
                painter.DeferredClock=now;
                try{Render();}
                finally{preparingClock=false;painter.DeferredClock=null;}
                return;
            }
            var watch=Stopwatch.StartNew();
            try{
                seconds.Draw(Canvas,now);
                double draw=watch.Elapsed.TotalMilliseconds;
                SubmitPart(seconds.Dirty);
                double elapsed=watch.Elapsed.TotalMilliseconds;
                VineDock.RuntimeStats.Record(def.Id,0,draw,elapsed-draw);
                if(elapsed>=24)Config.Log(string.Format("WIDGET slow render clock {0:F0} ms (seconds draw {1:F1}, submit {2:F1})",elapsed,draw,elapsed-draw));
            }catch(Exception){ReleaseClock();Render();}
        }
    }
}
