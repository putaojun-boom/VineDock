using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace VineDock {
    sealed partial class DockForm {
        // Rasterize once at 2x per theme. The existing per-item size cache still handles magnification.
        static readonly Dictionary<string,Bitmap> themedTools=new Dictionary<string,Bitmap>();
        internal struct ToolTone {
            public Color Top,Bottom,Rim,Ink,Accent;
            public bool Clear;
        }
        static string ToolId(string target){
            if(target=="[apps]")return "apps";
            if(target=="@widgets")return "widgets";
            if(target=="@island")return "island";
            if(target=="@power")return "power";
            if(target=="ms-settings:")return "windows";
            if(IsSettingsTarget(target))return "settings";
            if(IsMirrorTarget(target))return "mirror";
            return "";
        }
        static Color MixRgb(Color a,Color b,int pct){
            return Color.FromArgb(255,a.R+(b.R-a.R)*pct/100,a.G+(b.G-a.G)*pct/100,a.B+(b.B-a.B)*pct/100);
        }
        static int Luma(Color c){
            return (c.R*299+c.G*587+c.B*114)/1000;
        }
        // Keep custom theme colours recognisable while guaranteeing the small accent details stay
        // readable: lift very dark accents toward the light theme text, dim very bright accents
        // toward the dark theme text.
        static Color ReadableAccent(Color accent,Color ink,bool light){
            int l=Luma(accent);
            if(light && l>175)return MixRgb(accent,ink,45);
            if(!light && l<100)return MixRgb(accent,ink,45);
            return accent;
        }
        // Derive one tool palette from the active theme. The plate uses the same ingredients as the
        // dock pill in DrawDock: the theme Window colour, a top white sheen and a subtle bottom accent
        // wash, so fixed tools read as part of the bar instead of a separate grey tile. Invisible
        // themes have no pill at all, so their tools skip the plate and adapt ink to the wallpaper.
        static ToolTone ToneFor(VineWidget.ThemePalette p){
            Color accent=Appearance.Accent(p.Accent);
            if(p.Id=="invisible"){
                bool bright=SceneEditor.BrightBottom;
                Color clearInk=bright?Color.FromArgb(24,33,48):Color.FromArgb(240,243,247);
                ToolTone clearTone;
                clearTone.Top=Color.Transparent;clearTone.Bottom=Color.Transparent;clearTone.Rim=Color.Transparent;
                clearTone.Ink=clearInk;clearTone.Accent=ReadableAccent(accent,clearInk,bright);clearTone.Clear=true;
                return clearTone;
            }
            Color detail=ReadableAccent(accent,p.Text,p.Light);
            Color top,bottom,rim,ink;
            if(p.Id=="glass"){
                Color paper=Color.FromArgb(247,255,255);
                top=MixRgb(paper,Color.White,15);
                bottom=MixRgb(paper,accent,9);
            }else if(p.Id=="midnight"){
                Color paper=Color.FromArgb(22,30,51);
                top=MixRgb(paper,Color.White,12);
                bottom=MixRgb(paper,accent,10);
            }else if(p.Light){
                top=MixRgb(p.Window,Color.White,10);
                bottom=MixRgb(p.Window,accent,p.Id=="mist-day"?8:7);
            }else{
                top=MixRgb(p.Window,Color.White,p.Id=="mist-night"?11:16);
                bottom=MixRgb(p.Window,accent,p.Id=="mist-night"?10:12);
            }
            ink=MixRgb(p.Text,accent,6);
            Color rimBase=MixRgb(detail,Color.White,p.Light?45:35);
            rim=Color.FromArgb(p.Light?54:58,rimBase.R,rimBase.G,rimBase.B);
            ToolTone t;
            t.Top=top;t.Bottom=bottom;t.Rim=rim;t.Ink=ink;t.Accent=detail;t.Clear=false;
            return t;
        }
        static bool IsWindowsSettingsApp(Item it){
            if(it==null || it.Kind!=Kind.App)return false;
            if(IsSettingsAppName(it.Label))return true;
            string t=it.Target??"";
            return t.IndexOf("windows.immersivecontrolpanel",StringComparison.OrdinalIgnoreCase)>=0;
        }
        static Bitmap DockArtwork(Item it){
            if(!it.Fixed){
                // The Windows Settings app tile (also shown in Launchpad) must use the exact same
                // artwork as Launchpad 设置. Before this it kept the baked System Settings.png (②
                // thin gear) in the dock while Launchpad showed the vector dial (③).
                if(IsWindowsSettingsApp(it)){
                    string akey="app-settings|"+IconPack.Enabled+"|"+Theme.Current+"|"+it.Label+"|"+IconChoice.UseOriginal(null,it.Label);
                    Bitmap ac;
                    if(themedTools.TryGetValue(akey,out ac))return ac;
                    Bitmap dial=LaunchpadSettingsArtwork(it.Label);
                    if(dial==null && !IsSettingsAppName(it.Label) && IconPack.Enabled && !IconChoice.UseOriginal(null,it.Label))
                        dial=LaunchpadSettingsForTheme(Theme.Current,192);
                    if(dial!=null){ themedTools[akey]=dial; return dial; }
                }
                return it.Icon;
            }
            if(SetCfg.Get("dock-tool-style")=="original")return it.Icon;
            if(it.ToolArtId==null)it.ToolArtId=ToolId(it.Target);
            if(it.ToolArtId.Length==0)return it.Icon;
            return ThemedToolArtwork(it);
        }
        // Every fixed tool sits on a plate derived from the active theme so the whole row follows
        // graphite, aurora, ocean, rose, mist and the rest instead of sharing one baked grey plate.
        static Bitmap ThemedToolArtwork(Item it){
            if(it==null || it.Icon==null)return it==null?null:it.Icon;
            var palette=VineWidget.Themes.Get(VineWidgetTheme.ToWidget(Theme.Current));
            Color accent=Appearance.Accent(palette.Accent);
            string key=palette.Id+"|"+accent.ToArgb()+"|"+(palette.Id=="invisible"?(SceneEditor.BrightBottom?"bright":"dark"):"")+"|"+it.Target+"|"+IconPack.Enabled+"|"+Theme.Light+"|"+System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(it.Icon);
            Bitmap cached;
            if(themedTools.TryGetValue(key,out cached))return cached;
            Bitmap art;
            if(it.ToolArtId=="windows"){
                // Dock "设置" (Windows Settings, ms-settings:) keeps the vector dial with 20 teeth,
                // three spokes and accent ticks, matching the Launchpad "设置" tile (③). Themes
                // recolour the shared plate, ink and accent; invisible keeps its transparent plate.
                art=DialToolArtwork(ToneFor(palette),96);
            }else{
                // VineDock设置 (②) keeps its own slashed gear from settings.ico on the same
                // themed plate, so the two dock settings entries stay visually distinct.
                art=UnifyTool(it.Icon,ToneFor(palette));
            }
            if(art==null)return it.Icon;
            themedTools[key]=art;
            return art;
        }
        internal static Bitmap UnifyToolForTheme(Bitmap source,string themeId){
            var palette=VineWidget.Themes.Get(VineWidgetTheme.ToWidget(themeId));
            return UnifyTool(source,ToneFor(palette));
        }
        // Launchpad "设置" and dock "设置" share the same vector dial (20 teeth, three spokes,
        // accent ticks). The dial sits on the themed plate; Launchpad falls back to graphite
        // for invisible themes so the tile stays legible on the dark Launchpad glass.
        internal static bool IsSettingsAppName(string appName){
            if(string.IsNullOrEmpty(appName))return false;
            string n=appName.Trim().Replace(" ","").ToLowerInvariant();
            return n=="设置" || n=="系统设置" || n=="settings" || n=="systemsettings" || n=="windows设置";
        }
        internal static Bitmap DialToolForTheme(string themeId){
            var palette=VineWidget.Themes.Get(VineWidgetTheme.ToWidget(themeId));
            return DialToolArtwork(ToneFor(palette),96);
        }
        internal static Bitmap LaunchpadSettingsForTheme(string themeId,int size){
            if(size<8)size=96;
            var palette=VineWidget.Themes.Get(VineWidgetTheme.ToWidget(themeId));
            ToolTone tone=ToneFor(palette);
            if(tone.Clear)tone=ToneFor(VineWidget.Themes.Get("graphite"));
            return DialToolArtwork(tone,size);
        }
        internal static Bitmap LaunchpadSettingsArtwork(string appName){
            if(!IconPack.Enabled)return null;
            if(!IsSettingsAppName(appName))return null;
            if(IconChoice.UseOriginal(null,appName))return null;
            return LaunchpadSettingsForTheme(Theme.Current,192);
        }
        static Bitmap DialToolArtwork(ToolTone tone,int S){
            var dst=new Bitmap(S,S,PixelFormat.Format32bppPArgb);
            using(Graphics g=Graphics.FromImage(dst)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                if(!tone.Clear){
                    var rect=new RectangleF(1.5f,1.5f,S-3,S-3);
                    using(GraphicsPath plate=RoundedRect(rect,S*0.225f))
                    using(var fill=new LinearGradientBrush(rect,tone.Top,tone.Bottom,90f))
                    using(var rim=new Pen(tone.Rim,Math.Max(1f,S/96f)))
                    {
                        g.FillPath(fill,plate);
                        g.DrawPath(rim,plate);
                    }
                }
                DrawDialTool(g,S,tone);
            }
            return dst;
        }
        internal static Bitmap UnifyDarkTool(Bitmap source){
            return UnifyTool(source,ToneFor(VineWidget.Themes.Get("graphite")));
        }
        // Icon-pack art is cropped to the plate bounds before it reaches the dock, so a baked rim highlight
        // touches the image border. Stock tool icons have no bright pixels in that outer 2px band.
        static bool HasBakedRimArc(Bitmap source){
            int w=source.Width,h=source.Height;
            if(w<8 || h<8)return false;
            int border=0,inside=0;
            for(int y=0;y<h;y++){
                int edgeY=Math.Min(y,h-1-y);
                for(int x=0;x<w;x++){
                    Color c=source.GetPixel(x,y);
                    if(c.A<=16)continue;
                    int maxc=Math.Max(c.R,Math.Max(c.G,c.B));
                    if(maxc<140)continue;
                    if(Math.Min(Math.Min(x,w-1-x),edgeY)<=1)border++;
                    else inside++;
                }
            }
            return border>=8 && inside>=20;
        }
        // Clean vector clockwork dial: 20 evenly spaced teeth, outer gear ring, inner ring, three
        // 120-degree spokes, ring hub and twelve dial ticks. Teeth/rings use the theme ink; ticks and
        // the hub dot use the theme accent so the dial follows the active palette.
        static void DrawDialTool(Graphics g,int S,ToolTone tone){
            float u=S/96f;
            float cx=S*0.5f, cy=S*0.5f;
            Color ink=tone.Ink, accent=tone.Accent;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            using(var pTeeth=new Pen(ink,4.4f*u))
            using(var pRing=new Pen(ink,4.8f*u))
            using(var pInner=new Pen(ink,2.4f*u))
            using(var pSpoke=new Pen(ink,4.4f*u))
            using(var pHub=new Pen(ink,4.2f*u))
            using(var pTick=new Pen(accent,2.0f*u))
            using(var dot=new SolidBrush(accent)){
                for(int i=0;i<20;i++){
                    double a=Math.PI*2.0*i/20.0;
                    float ca=(float)Math.Cos(a), sa=(float)Math.Sin(a);
                    g.DrawLine(pTeeth,cx+ca*25.0f*u,cy+sa*25.0f*u,cx+ca*30.2f*u,cy+sa*30.2f*u);
                }
                float rr=24.4f*u;
                g.DrawEllipse(pRing,cx-rr,cy-rr,rr*2f,rr*2f);
                float ri=19.0f*u;
                g.DrawEllipse(pInner,cx-ri,cy-ri,ri*2f,ri*2f);
                for(int i=0;i<3;i++){
                    double a=Math.PI*2.0*i/3.0;
                    float ca=(float)Math.Cos(a), sa=(float)Math.Sin(a);
                    g.DrawLine(pSpoke,cx+ca*5.4f*u,cy+sa*5.4f*u,cx+ca*19.0f*u,cy+sa*19.0f*u);
                }
                float rh=4.4f*u;
                g.DrawEllipse(pHub,cx-rh,cy-rh,rh*2f,rh*2f);
                g.FillEllipse(dot,cx-1.9f*u,cy-1.9f*u,3.8f*u,3.8f*u);
                int[] spokes=new int[]{0,120,240};
                for(int i=0;i<12;i++){
                    double deg=i*30.0+15.0;
                    bool near=false;
                    for(int k=0;k<spokes.Length;k++){
                        double d=Math.Abs(((deg-spokes[k]+540)%360)-180);
                        if(d<16)near=true;
                    }
                    if(near)continue;
                    double a=deg*Math.PI/180.0;
                    float ca=(float)Math.Cos(a), sa=(float)Math.Sin(a);
                    g.DrawLine(pTick,cx+ca*14.6f*u,cy+sa*14.6f*u,cx+ca*17.4f*u,cy+sa*17.4f*u);
                }
            }
        }
        internal static Bitmap UnifyTool(Bitmap source,ToolTone tone){
            return UnifyTool(source,tone,true);
        }
        static Bitmap UnifyTool(Bitmap source,ToolTone tone,bool allowBakedRimDial){
            return UnifyTool(source,tone,allowBakedRimDial,130f,206f);
        }
        static Bitmap UnifyTool(Bitmap source,ToolTone tone,bool allowBakedRimDial,float low,float high){
            if(source==null || source.Width<8 || source.Height<8)return null;
            try{
                int S=source.Width;
                var dst=new Bitmap(S,S,PixelFormat.Format32bppPArgb);
                using(Graphics g=Graphics.FromImage(dst)){
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);
                    if(!tone.Clear){
                        var rect=new RectangleF(1.5f,1.5f,S-3,S-3);
                        using(GraphicsPath plate=RoundedRect(rect,S*0.225f))
                        using(var fill=new LinearGradientBrush(rect,tone.Top,tone.Bottom,90f))
                        using(var rim=new Pen(tone.Rim,Math.Max(1f,S/96f)))
                        {
                            g.FillPath(fill,plate);
                            g.DrawPath(rim,plate);
                        }
                    }
                }
                // Rim-arc icon-pack art is redrawn as the vector dial so its teeth stay crisp and regular.
                if(allowBakedRimDial && HasBakedRimArc(source)){
                    using(Graphics g=Graphics.FromImage(dst))DrawDialTool(g,S,tone);
                    return dst;
                }
                // Stock tool icons: lift the glyph from the rounded inset and keep components at least
                // 10% of the largest one.
                float inset=S*0.075f;
                float left=inset,top=inset,right=S-inset,bottom=S-inset;
                float radius=Math.Max(1f,S*0.16f);
                float[,] cover=new float[S,S];
                for(int y=0;y<S;y++){
                    if(y<top || y>=bottom)continue;
                    int sy=Math.Min(source.Height-1,y*source.Height/S);
                    for(int x=0;x<S;x++){
                        if(x<left || x>=right)continue;
                        float cx=x<left+radius?left+radius:(x>right-radius?right-radius:x);
                        float cy=y<top+radius?top+radius:(y>bottom-radius?bottom-radius:y);
                        float dx=x-cx,dy=y-cy;
                        if(dx*dx+dy*dy>radius*radius)continue;
                        int sx=Math.Min(source.Width-1,x*source.Width/S);
                        Color c=source.GetPixel(sx,sy);
                        if(c.A<=16)continue;
                        int maxc=Math.Max(c.R,Math.Max(c.G,c.B));
                        float t=(maxc-low)/(high-low);
                        if(t<=0f)continue;
                        if(t>1f)t=1f;
                        t*=c.A/255f;
                        if(t>0.02f)cover[x,y]=t;
                    }
                }
                int[,] label=new int[S,S];
                var areas=new List<int>();
                var queue=new int[S*S];
                for(int y=0;y<S;y++)
                    for(int x=0;x<S;x++){
                        if(cover[x,y]<0.12f || label[x,y]!=0)continue;
                        int id=areas.Count+1, area=0, head=0, tail=0;
                        queue[tail++]=y*S+x; label[x,y]=id;
                        while(head<tail){
                            int p=queue[head++]; int px=p%S, py=p/S; area++;
                            for(int oy=-1;oy<=1;oy++)
                                for(int ox=-1;ox<=1;ox++){
                                    int nx=px+ox, ny=py+oy;
                                    if(nx<0 || nx>=S || ny<0 || ny>=S)continue;
                                    if(cover[nx,ny]<0.12f || label[nx,ny]!=0)continue;
                                    label[nx,ny]=id; queue[tail++]=ny*S+nx;
                                }
                        }
                        areas.Add(area);
                    }
                bool[] keep=new bool[areas.Count+1];
                int maxArea=0;
                for(int i=0;i<areas.Count;i++)if(areas[i]>maxArea)maxArea=areas[i];
                for(int i=0;i<areas.Count;i++)keep[i+1]=maxArea==0 || areas[i]*10>=maxArea;
                Color ink=tone.Ink;
                var data=dst.LockBits(new Rectangle(0,0,S,S),ImageLockMode.ReadWrite,dst.PixelFormat);
                try{
                    int stride=data.Stride;
                    byte[] row=new byte[stride];
                    for(int y=0;y<S;y++){
                        Marshal.Copy(IntPtr.Add(data.Scan0,y*stride),row,0,stride);
                        bool touched=false;
                        for(int x=0;x<S;x++){
                            float t=cover[x,y];
                            if(t<=0f || !keep[label[x,y]])continue;
                            int bi=x*4;
                            if(tone.Clear){
                                byte a=(byte)Math.Round(255f*t);
                                row[bi]=(byte)Math.Round(ink.B*t);
                                row[bi+1]=(byte)Math.Round(ink.G*t);
                                row[bi+2]=(byte)Math.Round(ink.R*t);
                                row[bi+3]=a;
                            }else{
                                row[bi]=(byte)Math.Round(row[bi]*(1f-t)+ink.B*t);
                                row[bi+1]=(byte)Math.Round(row[bi+1]*(1f-t)+ink.G*t);
                                row[bi+2]=(byte)Math.Round(row[bi+2]*(1f-t)+ink.R*t);
                                row[bi+3]=255;
                            }
                            touched=true;
                        }
                        if(touched)Marshal.Copy(row,0,IntPtr.Add(data.Scan0,y*stride),stride);
                    }
                }finally{dst.UnlockBits(data);}
                return dst;
            }catch{return null;}
        }
    }
}