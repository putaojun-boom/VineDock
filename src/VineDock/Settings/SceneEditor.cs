using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace VineDock
{
    internal static class SceneEditor
    {
        static volatile bool pending=true;
        internal static bool BrightBottom,BrightTop,BrightMiddle;
        static bool Bright(Bitmap b,int row){
            int luma=0;
            for(int i=0;i<b.Width;i++){
                Color c=b.GetPixel(i,row);
                luma+=c.R*299+c.G*587+c.B*114;
            }
            return luma>b.Width*146000;
        }
        sealed class Sample {
            internal string Key;
            internal WallpaperTone Tone;
            internal bool Top,Bottom,Middle;
            internal Color Accent;
        }
        static readonly object bandGate=new object();
        static Sample cached;
        static Sample LoadBands(string path,string mode){
            lock(bandGate){
                bool solid=string.IsNullOrWhiteSpace(path);
                var file=solid?null:new FileInfo(path);
                string key=solid?"solid:"+SystemColors.Desktop.ToArgb():
                    path+"|"+file.LastWriteTimeUtc.Ticks+"|"+file.Length+"|"+mode;
                if(cached!=null && cached.Key==key)return cached;
                using(var stream=solid?null:new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using(var image=solid?new Bitmap(2,2):Image.FromStream(stream,false,false)){
                    if(solid)using(var g=Graphics.FromImage(image))g.Clear(SystemColors.Desktop);
                    using(var tiny=new Bitmap(image,48,24)){
                        cached=new Sample{Key=key,Tone=new WallpaperTone(image,solid?"2":mode),
                            Top=Bright(tiny,0),Bottom=Bright(tiny,22),Middle=Bright(tiny,12),
                            Accent=Appearance.WallpaperColor(image)};
                        return cached;
                    }
                }
            }
        }
        static Sample CurrentSample(){return LoadBands(SetSys.GetWallpaper(),WallpaperTone.Mode());}
        internal static Color CurrentAccent(){return CurrentSample().Accent;}
        internal static void ReadBands(out bool top,out bool bottom,out bool middle){
            var sample=CurrentSample();
            WallpaperTone.Current=sample.Tone;
            top=sample.Top;bottom=sample.Bottom;middle=sample.Middle;
        }
        static DateTime nextCheck;
        static int sampling;
        internal static void Attach(Form dock)
        {
            Microsoft.Win32.UserPreferenceChangedEventHandler changed=(s,e)=>{
                if(e.Category==Microsoft.Win32.UserPreferenceCategory.Desktop || e.Category==Microsoft.Win32.UserPreferenceCategory.General) pending=true;
            };
            Theme.Changed+=SampleLater;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged+=changed;
            dock.Disposed+=delegate{Theme.Changed-=SampleLater;Microsoft.Win32.SystemEvents.UserPreferenceChanged-=changed;};
        }
        internal static void SampleLater() {pending=true;}
        internal static void SampleIfChanged(Form dock)
        {
            if((!pending && DateTime.UtcNow<nextCheck) || GameMode.On || System.Threading.Interlocked.CompareExchange(ref sampling,1,0)!=0) return;
            bool requested=pending;
            pending=false;
            nextCheck=DateTime.UtcNow.AddSeconds(6);

            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                try {
                    if(GameMode.On) {pending=true;return;}
                    // Every theme uses wallpaper-derived ink on the transparent top bar.
                    {
                        var sample=CurrentSample();
                        if(!requested && WallpaperTone.Current==sample.Tone)return;
                        WallpaperTone.Current=sample.Tone;
                        bool top=sample.Top,bottom=sample.Bottom,middle=sample.Middle;
                        dock.BeginInvoke((Action)delegate{
                            BrightBottom=bottom;BrightTop=top;BrightMiddle=middle;
                            if(Theme.Current=="invisible"){
                                ((DockForm)dock).RefreshWallpaperInk();
                                if(VineWidget.Program.Board!=null)VineWidget.Program.Board.RefreshTone();
                            }
                        });
                        if(!SetCfg.GetBool("auto-accent",false))return;
                    }
                    Color color=CurrentAccent();
                    dock.BeginInvoke((Action)(()=>{
                        if(GameMode.On) {pending=true;return;}
                        if(!SetCfg.GetBool("auto-accent",false))return;
                        var p=VineWidget.Themes.Get(VineWidgetTheme.ToWidget(SetUi.ThemeSetting()));
                        Color ink=p.Light?Color.FromArgb(35,57,58):Color.FromArgb(223,240,234);
                        Color accent=Color.FromArgb((color.R+ink.R*2)/3,(color.G+ink.G*2)/3,(color.B+ink.B*2)/3);
                        string hex=(accent.ToArgb()&0xffffff).ToString();
                        if(SetCfg.Get("theme-color")==hex)return;
                        try {
                            SetCfg.StoreOptions(new Dictionary<string,string>{{"theme-color",hex}});
                            Appearance.Load();
                            SettingsForm.ReapplyTheme();
                        } catch(Exception ex){Program.Log(ex);}
                    }));
                } catch(Exception ex){Program.Log(ex);}
                finally {System.Threading.Interlocked.Exchange(ref sampling,0);}
            });
        }
    }
}