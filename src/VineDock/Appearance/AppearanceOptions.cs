using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;

namespace VineDock
{
    static class Appearance
    {
        static volatile int requested = 60;
        static volatile bool saver = true, battery;
        static int checkedAt = unchecked(Environment.TickCount-6000);
        public static int FrameLimit {
            get {
                int now=Environment.TickCount;
                if(saver && unchecked((uint)(now-checkedAt))>=5000) {
                    checkedAt=now;
                    try { battery=SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Offline; }
                    catch { battery=false; }
                }
                return saver && battery ? 30 : requested;
            }
        }
        public static int Material, Strength, Roundness, Blur, Layout, Motion;
        // 1.0.17 E08: when on, spring-driven motion snaps to its target instead of bouncing/transitioning.
        public static volatile bool ReduceMotion;
        public static Color Custom = Color.Empty;
        public static int Read(string key,int fallback,int low,int high)
        {
            int n;
            return int.TryParse(SetCfg.Get(key),out n) ? Math.Max(low,Math.Min(high,n)) : fallback;
        }
        public static string Resolve(string mode)
        {
            if (mode != "schedule") return mode;
            int now = DateTime.Now.Hour, day = Read("day-hour",7,0,23), night = Read("night-hour",20,0,23);
            bool lit = day <= night ? now >= day && now < night : now >= day || now < night;
            return lit ? "glass" : "midnight";
        }
        public static void Load()
        {
            Material = Read("material",1,0,2);
            Strength = Read("density",100,40,160);
            Roundness = Read("dock-round",25,10,50);
            Blur = Read("blur-strength",100,50,180);
            Motion = Read("dock-motion",2,0,2);
            Layout = Read("quick-order",0,0,119);
            ReduceMotion = SetCfg.GetBool("reduce-motion",false);
            saver=SetCfg.GetBool("battery-saver",false);
            requested = new int[]{30,60,120,0}[Read("quality",2,0,3)];
            int rgb = Read("theme-color",-1,-1,16777215);
            Custom = rgb < 0 ? Color.Empty : Color.FromArgb(rgb | unchecked((int)0xff000000));
        }
        public static float Density { get { return Strength/100f * (Material==0 ? .67f : Material==2 ? 1.45f : 1f); } }
        public static string Order()
        {
            int rank=Layout;
            if(rank==1) return "34012";
            if(rank==2) return "12340";
            if(rank==90) rank=1;
            else if(rank==33) rank=2;
            string pool="01234", result="";
            foreach(int step in new[]{24,6,2,1,1})
            {
                int at=rank/step; rank%=step;
                result+=pool[at]; pool=pool.Remove(at,1);
            }
            return result;
        }
        public static int Slot(int index) { return Order()[index]-'0'; }
        public static void Move(int index,int item)
        {
            string order=Order();
            order=order.Remove(order.IndexOf((char)('0'+item)),1).Insert(index,item.ToString());
            int rank=0;
            for(int i=0;i<5;i++)
            {
                rank*=5-i;
                for(int j=i+1;j<5;j++) if(order[j]<order[i]) rank++;
            }
            Layout=rank==90?1:rank==33?2:rank==1?90:rank==2?33:rank;
            SetCfg.Set("quick-order",Layout.ToString(),false);
        }
        public static Color Accent(Color fallback) { return Custom.IsEmpty ? fallback : Custom; }
        public static Color Wallpaper()
        {
            return SceneEditor.CurrentAccent();
        }
        internal static Color WallpaperColor(Image image)
        {
            using (Bitmap b = new Bitmap(image,24,24))
            {
                int r=0,g=0,blue=0,total=0;
                for(int x=0;x<24;x++) for(int y=0;y<24;y++)
                {
                    Color c=b.GetPixel(x,y);
                    int weight=1+(int)(c.GetSaturation()*12);
                    r+=c.R*weight;g+=c.G*weight;blue+=c.B*weight;total+=weight;
                }
                return Color.FromArgb(r/total,g/total,blue/total);
            }
        }
        public static readonly string[] Keys = {"theme","material","density","dock-round","blur-strength","quality","dock-motion","quick-order","theme-color","day-hour","night-hour","shelf-weight","wallpaper-contrast"};
        public static void Save(string path)
        {
            var lines=new List<string>();
            foreach(string key in Keys) lines.Add(key+"="+(SetCfg.Get(key)??""));
            File.WriteAllLines(path,lines);
        }
        public static void Restore(string path) { SetCfg.StoreOptions(ParseTheme(path)); }
        internal static Dictionary<string,string> ParseTheme(string path)
        {
            if(new FileInfo(path).Length>8192) throw new InvalidDataException();
            var values=new Dictionary<string,string>();
            foreach(string line in File.ReadAllLines(path))
            {
                int i=line.IndexOf('=');
                if(i<1) throw new InvalidDataException();
                string key=line.Substring(0,i), val=line.Substring(i+1);
                int n;
                if(Array.IndexOf(Keys,key)<0 || (val!="" && (key=="theme" ?
                    !(val=="light" || val=="dark" || val=="system" || val=="schedule" || VineWidget.Themes.Get(val).Id==val)
                    : !int.TryParse(val,out n)))) throw new InvalidDataException();
                if(key!="theme" && val!="") {
                    int[] lo={0,0,40,10,50,0,0,0,-1,0,0,0,0};
                    int[] hi={0,2,160,50,180,3,2,119,16777215,23,23,2,1};
                    int pos=Array.IndexOf(Keys,key);
                    n=int.Parse(val);
                    if(n<lo[pos] || n>hi[pos]) throw new InvalidDataException();
                    val=n.ToString();
                }
                values.Add(key,val);
            }
            // Legacy exports lack both shelf options. Preserve the current local choices.
            if(values.Count==Keys.Length-2 && !values.ContainsKey("shelf-weight") && !values.ContainsKey("wallpaper-contrast"))return values;
            if(values.Count!=Keys.Length) throw new InvalidDataException();
            return values;
        }
        static Appearance() { Load(); }
    }
}
