using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace VineDock {
    static class BarInk {
        // One alpha step keeps empty parts of a layered window available for mouse input.
        internal static void ClearRail(Graphics g,float width,float height){
            using(var touch=new SolidBrush(Color.FromArgb(1,0,0,0)))g.FillRectangle(touch,0,0,width,height);
        }
        // Blend a one-pixel opposite-tone edge behind strong glyphs only.
        // The cutoff exceeds any generated halo, avoiding feedback in the same pass.
        internal static unsafe void AddContour(Bitmap image,bool darkText){
            if(image.Width<3 || image.Height<3)return;
            var data=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
            try{
                int stride=data.Stride,w=data.Width,h=data.Height;
                for(int y=1;y<h-1;y++){
                    byte* p=(byte*)data.Scan0+y*stride+4;
                    for(int x=1;x<w-1;x++,p+=4){
                        int a=p[3];
                        if(a>=200)continue;
                        int peak=Math.Max(Math.Max(p[-1],p[7]),Math.Max(p[3-stride],p[3+stride]));
                        if(peak<=200)continue;
                        int add=(255-a)*peak/400;
                        if(darkText){p[0]+=(byte)add;p[1]+=(byte)add;p[2]+=(byte)add;}
                        p[3]=(byte)(a+add);
                    }
                }
            }finally{image.UnlockBits(data);}
        }
    }
}
