using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace VineDock
{
    // Optional companion to the v3 coordinates. A v3-only writer invalidates it by changing the digest.
    static class DesktopMap
    {
        internal const string Key = "deskicons-screen-map";
        public sealed class Area
        {
            public string Id;
            public int X,Y,W,H;
            internal Rectangle Bounds { get { return new Rectangle(X,Y,W,H); } }
        }
        public sealed class Entry
        {
            public string Key;
            public int Screen;
            public double U,V;
        }
        public sealed class Snapshot
        {
            public string Digest;
            public Area[] Screens;
            public Entry[] Items;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Display
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Registry;
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string device,int index,ref Display display,int flags);
        [StructLayout(LayoutKind.Sequential)]
        struct FileData
        {
            public uint Attributes,CreatedLow,CreatedHigh,AccessLow,AccessHigh,WriteLow,WriteHigh,
                        Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr sec,uint mode,uint flags,IntPtr template);
        [DllImport("kernel32.dll")]
        static extern bool GetFileInformationByHandle(SafeFileHandle file,out FileData data);

        static string Hash(string s)
        {
            using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
        }
        internal static string Identity(string path)
        {
            if(string.IsNullOrEmpty(path))return "";
            // Metadata only, including directories and reparse points. Never read a shortcut target.
            if(Path.IsPathRooted(path) && !path.StartsWith(@"\\"))
            using(var file=CreateFile(path,0,7,IntPtr.Zero,3,0x02200000,IntPtr.Zero)){
                FileData d;
                if(!file.IsInvalid && GetFileInformationByHandle(file,out d) && (d.IndexHigh|d.IndexLow)!=0)
                    return "f"+Hash(d.Volume+":"+d.IndexHigh+":"+d.IndexLow+":"+d.CreatedHigh+":"+d.CreatedLow);
            }
            return "s"+Hash(path.ToUpperInvariant());
        }

        internal static Area[] Displays(int left,int top)
        {
            return Screen.AllScreens.OrderByDescending(s=>s.Primary).Select(s=>{
                var d=new Display{Size=Marshal.SizeOf(typeof(Display))};
                string id=EnumDisplayDevices(s.DeviceName,0,ref d,1) && !string.IsNullOrEmpty(d.Id)?d.Id:s.DeviceName;
                var b=s.WorkingArea;
                return new Area{Id=Hash(id),X=b.X-left,Y=b.Y-top,W=b.Width,H=b.Height};
            }).Where(a=>a.W>0 && a.H>0).ToArray();
        }

        internal static string Encode(string raw,Area[] areas,Point[] pos,string[] keys)
        {
            var items=new Entry[pos.Length];
            for(int i=0;i<pos.Length;i++){
                var p=pos[i];
                int n=Array.FindIndex(areas,a=>a.Bounds.Contains(p));
                if(n<0)n=0;
                var b=areas[n];
                items[i]=new Entry{Key=keys[i],Screen=n,U=(p.X-b.X)/(double)b.W,V=(p.Y-b.Y)/(double)b.H};
            }
            var json=new JavaScriptSerializer().Serialize(new Snapshot{Digest=Hash(raw),Screens=areas,Items=items});
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        }
        internal static Snapshot Decode(string raw,string data,int count)
        {
            if(string.IsNullOrEmpty(data) || data.Length>3000000)return null;
            try {
                var s=new JavaScriptSerializer().Deserialize<Snapshot>(Encoding.UTF8.GetString(Convert.FromBase64String(data)));
                if(s.Digest!=Hash(raw) || s.Items.Length!=count || s.Screens.Length==0 ||
                    s.Items.Any(i=>i.Screen<0 || i.Screen>=s.Screens.Length || !(Math.Abs(i.U)<100 && Math.Abs(i.V)<100)))return null;
                return s;
            } catch { return null; }
        }

        // Reserve exact, still-connected slots first, then remapped slots, then new files.
        internal static Point[] Resolve(DesktopIcons.CustomLayout old,Snapshot map,Area[] now,
            Point[] current,string[] names,string[] ids,int width,int height,int dx,int dy,out string summary)
        {
            int n=names.Length,matched=0,offline=0;
            int[] priority=Enumerable.Repeat(3,n).ToArray();
            var targets=(Point[])current.Clone();
            var used=new HashSet<int>();
            var taken=new List<Point>();
            var byId=new Dictionary<string,int>(StringComparer.Ordinal);
            for(int i=0;i<n;i++)if(!string.IsNullOrEmpty(ids[i]))byId[ids[i]]=byId.ContainsKey(ids[i])?-1:i;
            for(int pass=0;pass<2;pass++)
            for(int j=0;j<old.Points.Length;j++){
                var e=map==null?null:map.Items[j];
                string id=e==null?"":e.Key;
                int k=-1;
                if(!string.IsNullOrEmpty(id)){
                    if(pass!=0 || !byId.TryGetValue(id,out k) || k<0)continue;
                } else {
                    if(pass==0)continue;
                    var label=old.Names[j];
                    int hits=0;
                    for(int i=0;i<n;i++)if(names[i]==label && priority[i]==3){
                        hits++; k=i;
                        if(current[i]==old.Points[j]){hits=1;break;}
                    }
                    if(hits!=1 || (old.Names.Count(x=>x==label)>1 && current[k]!=old.Points[j]))continue;
                }
                if(!used.Add(k))continue;
                var p=old.Points[j];
                if(e!=null){
                    var original=map.Screens[e.Screen];
                    var a=Array.Find(now,b=>b.Id==original.Id);
                    if(a==null){a=now[0];offline++;priority[k]=2;}
                    else priority[k]=a.W==original.W && a.H==original.H?0:1;
                    p=new Point(a.X+(int)Math.Round(a.W*e.U),a.Y+(int)Math.Round(a.H*e.V));
                    if(priority[k]!=0){
                        p.X=a.X+(int)Math.Round((p.X-a.X)/(double)dx)*dx;
                        p.Y=a.Y+(int)Math.Round((p.Y-a.Y)/(double)dy)*dy;
                    }
                }else{
                    priority[k]=1;
                    p=new Point((int)Math.Round(p.X*(double)width/old.Width),(int)Math.Round(p.Y*(double)height/old.Height));
                }
                targets[k]=p;
                matched++;
            }
            if(matched==0)throw new DesktopIcons.LayoutError("没有可确认的图标，未改动桌面");
            Func<Point,bool> free=p=>!taken.Any(t=>Math.Abs(t.X-p.X)<dx*.75 && Math.Abs(t.Y-p.Y)<dy*.75);
            var pending=new List<int>();
            foreach(int k in Enumerable.Range(0,n).OrderBy(i=>priority[i])){
                var p=targets[k];
                if(now.Any(a=>a.Bounds.Contains(p) && p.X<=a.X+a.W-dx/2 && p.Y<=a.Y+a.H-dy/2) && free(p))
                    taken.Add(p);
                else pending.Add(k);
            }
            foreach(int k in pending){
                bool found=false;
                var preferred=targets[k];
                foreach(var a in now.OrderByDescending(b=>b.Bounds.Contains(preferred))){
                    for(int y=a.Y;y<=a.Y+a.H-dy && !found;y+=dy)
                    for(int x=a.X;x<=a.X+a.W-dx;x+=dx){
                        var p=new Point(x,y);
                        if(!free(p))continue;
                        taken.Add(p); targets[k]=p; found=true; break;
                    }
                    if(found)break;
                }
                if(!found)throw new DesktopIcons.LayoutError("可用桌面空间不足，未移动图标");
            }
            summary="已恢复 "+matched+" · 新增或未识别 "+(n-matched)+" · 暂缺 "+(old.Names.Length-matched)
                +(offline>0?" · 临时映射 "+offline:"");
            return targets;
        }
    }
}
