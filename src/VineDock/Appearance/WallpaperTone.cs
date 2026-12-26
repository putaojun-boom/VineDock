using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VineDock {
    // Immutable after publication. Only a low-resolution luminance map survives decoding.
    internal sealed class WallpaperTone {
        const int W=256,H=144;
        readonly byte[] map=new byte[W*H];
        readonly int width,height;
        readonly string style;
        internal static volatile WallpaperTone Current;
        internal WallpaperTone(Image image,string mode){
            width=image.Width;height=image.Height;style=mode;
            using(var small=new Bitmap(image,W,H)){
                for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                    Color c=small.GetPixel(x,y);
                    map[y*W+x]=(byte)((c.R*299+c.G*587+c.B*114)/1000);
                }
            }
        }
        internal static string Mode(){
            string mode="10";
            try{
                using(var key=Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")){
                    if(key!=null)mode=Convert.ToString(key.GetValue("TileWallpaper","0"))=="1"?"tile":Convert.ToString(key.GetValue("WallpaperStyle","10"));
                }
            }catch{}
            return mode;
        }
        // -1 for dark, +1 for bright, 0 for uncertain / mixed backgrounds.
        internal int Tone(Rectangle bounds,RectangleF label){
            if(bounds.Width<=0 || bounds.Height<=0)return 0;
            double sx=bounds.Width/(double)width,sy=bounds.Height/(double)height;
            if(style=="6")sx=sy=Math.Min(sx,sy);
            else if(style=="0"||style=="tile")sx=sy=1;
            else if(style!="2")sx=sy=Math.Max(sx,sy);
            double w=width*sx,h=height*sy;
            double left=bounds.Left+(bounds.Width-w)/2,top=bounds.Top+(bounds.Height-h)/2;
            int min=255,max=0,sum=0;
            // Long filenames need enough samples to catch narrow highlights.
            int columns=Math.Max(7,Math.Min(33,(int)Math.Ceiling(label.Width/10)));
            for(int j=0;j<3;j++)for(int i=0;i<columns;i++){
                double x=label.X+label.Width*(i+.5)/columns,y=label.Y+label.Height*(j+.5)/3;
                double u=(x-left)/w,v=(y-top)/h;
                if(style=="tile"){
                    u=(x-bounds.Left)/w;v=(y-bounds.Top)/h;u-=Math.Floor(u);v-=Math.Floor(v);
                }
                if(u<0||v<0||u>=1||v>=1)return 0;
                int n=map[(int)(v*H)*W+(int)(u*W)];
                min=Math.Min(min,n);max=Math.Max(max,n);sum+=n;
            }
            if(max-min>108)return 0;
            return min>112 && sum>=columns*3*153?1:max<148?-1:0;
        }
        internal Rectangle Monitor(Rectangle screen){
            return style=="12"?SystemInformation.VirtualScreen:screen;
        }
    }
}
