#if VINE_TESTS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Area=VineDock.DesktopMap.Area;
using Config=VineWidget.Config;

namespace VineDock
{
    public static class Regression
    {
        static void Check(bool pass,string label)
        {
            if(!pass)throw new InvalidOperationException(label);
        }
        static void Desktop()
        {
            var dual=new[]{new Area{Id="main",X=1280,W=3840,H=2100},new Area{Id="side",X=0,W=1280,H=1024}};
            var single=new[]{new Area{Id="main",W=1920,H=1040}};
            var labels=new[]{"同名","同名","旧名称","回收站","暂缺"};
            var saved=new[]{new Point(1380,100),new Point(1580,100),new Point(100,100),new Point(300,100),new Point(1780,100)};
            string file=Path.Combine(AppPaths.DataDir,"快捷方式.lnk");
            File.WriteAllText(file,"fixture");
            string id=DesktopMap.Identity(file);
            string renamed=Path.Combine(AppPaths.DataDir,"改名.lnk");
            File.Move(file,renamed);
            Check(id.StartsWith("f") && id==DesktopMap.Identity(renamed),"File identity after rename");
            string[] ids={"a.pdf","a.txt",id,"shell","offline"};
            string raw=DesktopIcons.EncodeCustomLayout(labels,saved,5120,2100);
            var old=DesktopIcons.DecodeCustomLayout(raw);
            string metadata=DesktopMap.Encode(raw,dual,saved,ids);
            var map=DesktopMap.Decode(raw,metadata,5);
            Check(map!=null && DesktopMap.Decode(raw+"x",metadata,5)==null,"companion validation");
            string summary;
            var current=new[]{new Point(0,0),new Point(100,0),new Point(200,0),new Point(300,0),new Point(400,0)};
            var now=new[]{"同名","改名","回收站","同名","新增"};
            var keys=new[]{"a.txt",id,"shell","a.pdf","new"};
            var temp=DesktopMap.Resolve(old,map,single,current,now,keys,1920,1040,100,100,out summary);
            Check(temp.Distinct().Count()==5 && temp.All(p=>single[0].Bounds.Contains(p)) && summary.Contains("暂缺 1"),"offline");
            var back=DesktopMap.Resolve(old,map,dual,temp,now,keys,5120,2100,100,100,out summary);
            Check(back[0]==saved[1] && back[1]==saved[2] && back[2]==saved[3] && back[3]==saved[0],"reconnect order");
            Check(DesktopMap.Resolve(old,map,dual,temp,labels,ids,5120,2100,100,100,out summary).SequenceEqual(saved),"returned item");
            Check(DesktopMap.Resolve(old,null,dual,saved,labels,new string[5],5120,2100,100,100,out summary).SequenceEqual(saved),"legacy v3");
            Check(DesktopMap.Encode(raw,dual,saved,ids)==metadata,"snapshot mutation");
            try{DesktopMap.Resolve(old,map,new[]{new Area{Id="main",W=100,H=100}},current,now,keys,100,100,100,100,out summary);
                throw new Exception("overflow accepted");}catch(DesktopIcons.LayoutError){}
            Check(DesktopIcons.Reorder(new[]{"x","y"},saved,new[]{"y","x"})[0]==saved[1],"undo identity");
            Console.WriteLine("PASS C04 rollback reorders by identity");
            Console.WriteLine("PASS C01 C03 v3, duplicate labels, real NTFS rename, offline, return, overflow");
        }
        static void Ui()
        {
            int checks=0;
            foreach(float dpi in new[]{1f,1.25f,1.5f,1.75f,2f,2.5f,3f,4f})
            foreach(bool desktop in new[]{true,false})
            foreach(int size in new[]{28,36,48,64,88}){
                var item=new Item{Target="@system",HasDesktopTile=desktop,CompactStrip=true};
                item.Rect=new RectangleF(-800,4,Math.Max(34,size)*dpi*DockForm.TileCount(item),size*dpi);
                for(int i=1;i<=DockForm.TileCount(item);i++){
                    var r=DockForm.ToolBounds(item,i);
                    foreach(float x in new[]{.01f,.50f,.99f}){
                        Check(DockForm.StripZoneAt(item,r.X+r.Width*x,r.Y+r.Height/2)==(i==1?6:5),"compact hit");
                        ++checks;
                    }
                }
                foreach(float fit in new[]{.5f,.75f,1f}){
                    var area=VineWidget.WidgetBoard.ShelfHeadingArea(new RectangleF(0,0,320/fit,58),fit);
                    Check(area.Right*fit<=256.01f && area.Top+area.Height/2==29,"shelf baseline");
                }
            }
            Check(!DockForm.DockHotEdge(new Rectangle(-1920,0,1920,1080),new Point(0,1079),5),"seam");
            Check(DockForm.DockHotEdge(new Rectangle(-1920,0,1920,1080),new Point(-1,1079),5),"negative edge");
            Console.WriteLine("PASS C08 C10 E03 "+checks+" compact hits, 8 scales, seam and shelf baseline");
            string[] merged=SetCfg.MergeOptions(new[]{"@x 2","@hide-taskbar on","@hide-taskbar off","Doc | file"},Welcome.Choices(2,false,false));
            Check(merged.Contains("@x 2") && merged.Contains("Doc | file") && merged.Count(x=>x.StartsWith("@hide-taskbar"))==1 && merged.Contains("@widgets off"),"settings merge");
            Check(Welcome.Choices(0,false,false)["hide-taskbar"]=="off" && Welcome.Choices(1,false,false)["hide-taskbar"]=="on","first use");
            Check(!SetCfg.GetBool("welcome-pending",false) || !File.ReadAllText(AppPaths.Config).Contains("custom-snapshot"),"fresh snapshot");
            Console.WriteLine("PASS F10 G06 settings merge, three starting modes");
            Config.Load();
            var names=new[]{"clock","calendar","shelf-work","shelf-docs","github-hot"};
            var before=names.Select(x=>Config.Get("card-pos-"+x,"")).ToArray();
            Config.BeginLayoutEdit();
            foreach(string name in names)Config.Set("card-pos-"+name,"7123,4567");
            Check(!File.ReadAllText(Config.FilePath).Contains("7123,4567"),"premature edit save");
            Config.EndLayoutEdit(false);
            Check(before.SequenceEqual(names.Select(x=>Config.Get("card-pos-"+x,""))),"edit cancel");
            Config.BeginLayoutEdit();Config.Set("card-pos-clock","7123,4567");Config.EndLayoutEdit(true);
            Check(File.ReadAllText(Config.FilePath).Contains("7123,4567"),"commit edit");
            Config.UndoLayout();
            Check(before[0]==Config.Get("card-pos-clock",""),"undo batch");
            Console.WriteLine("PASS E07 five cards, disk isolation, cancel, commit, undo");
        }
        static void Themes()
        {
            int count=0;
            using(var font=new Font("Microsoft YaHei UI",10f)){
                foreach(string title in new[]{"年度桌面整理项目会议纪要（最终核对）.docx","Final quarterly working documents for the review.pdf"}){
                    var fitted=VineWidget.WidgetBoard.FitShelfFilename(title,font,154);
                    Check(fitted.EndsWith(Path.GetExtension(title)) && fitted.Length<title.Length,"extension preserved");
                }
            }
            foreach(string id in new[]{"glass","midnight","mist-day","mist-night","paper","invisible"})
            foreach(int scale in new[]{100,125,150,175,200,250})
            foreach(int texture in new[]{0,1,2}){
                var spec=new ThemePreviewSpec{ThemeId=id,ScalePercent=scale,UseCurrentDesktop=false};
                spec.Layout.WorkCount=999;spec.Layout.DocsCount=0;
                var s=ThemePreviewRenderer.Measure(3840,2160,scale,spec.Layout);
                var rects=new[]{s.TopLeft,s.TopRight,s.Island,s.Dock,s.Clock,s.Calendar,s.ShelfDocs,s.ShelfWork};
                for(int i=0;i<rects.Length;i++){
                    Check(new RectangleF(0,0,3840,2160).Contains(rects[i]),"4K bounds");
                    for(int j=0;j<i;j++)Check(!rects[i].IntersectsWith(rects[j]),"4K overlap");
                }
                using(var wallpaper=new Bitmap(960,540)){
                    using(var g=Graphics.FromImage(wallpaper)){
                        g.Clear(texture==0?Color.Black:Color.White);
                        if(texture==2)for(int x=0;x<960;x+=14)g.FillRectangle(Brushes.DarkSlateGray,x,0,7,540);
                    }
                    using(var frame=ThemePreviewRenderer.Render(VineWidget.Themes.Get(id),spec,wallpaper,3840,2160)){
                        Check(frame.Size==new Size(3840,2160),"render");
                        if(scale==200 && texture==2 && id=="mist-night")
                            frame.Save(Path.Combine(AppPaths.DataDir,"mist-night-4k.png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                count++;
            }
            Console.WriteLine("PASS E01 E03 E04 E05 "+count+" 4K preview renders, extension and geometry");
        }

        static void Media()
        {
            for(int i=0;i<30;i++){
                Check(MediaFeed.SelectSource("App",new[]{"AppMusic","App"})=="App" && MediaFeed.SelectSource("App",new[]{"AppMusic"})=="","source exact");
                Check(!MediaSyncRules.AcceptCallback(i,i+1,"song","p","song","p") && !MediaSyncRules.AcceptCallback(i,i,"song","p","song","q"),"stale");
                foreach(double speed in new[]{.5,1,2}){
                    Check(MediaFeed.ProjectPosition(5,30,1,10000001,true,speed)==5+speed,"speed");
                    Check(MediaFeed.ProjectPosition(5,30,1,10000001,false,speed)==5,"pause");
                }
            }
            for(int i=0;i<65;i++)MediaCache.Write(MediaCache.Version,i.ToString(),".jpg",new byte[]{1,2,3});
            Check(Directory.GetFiles(MediaCache.Root,"*.jpg").Length==60 && MediaCache.Read("64",".jpg").Length==3,"cover capacity");
            int epoch=MediaCache.Version;
            MediaCache.Clear(false);
            MediaCache.Write(epoch,"old",".jpg",new byte[]{1});
            Check(MediaCache.Read("old",".jpg")==null,"stale cache");
            SetCfg.StoreOptions(new Dictionary<string,string>{{"online-lyrics","off"},{"online-covers","off"}});
            string key=LyricsService.Key("test","sample",0);
            MediaCache.Write(MediaCache.Version,key,".json",System.Text.Encoding.UTF8.GetBytes("[{\"At\":0,\"Text\":\"fixture\"}]"));
            LyricsService.Request("test","sample",0);
            Check(SpinWait.SpinUntil(()=>LyricsService.Get(key)!=null,3000) && LyricsService.Get(key)[0].Text=="fixture","offline lyrics");
            Check(MediaCache.FileName(new string('a',160)+"b",".jpg")!=MediaCache.FileName(new string('a',160)+"c",".jpg"),"long key");
            Console.WriteLine("PASS D01 D03 D04 D08 30 model rounds, offline lyrics and 65 cache writes");
        }
        [DllImport("user32.dll")] static extern uint GetGuiResources(IntPtr h,int kind);
        static void Sample(int round,int count)
        {
            using(var p=Process.GetCurrentProcess())
                Console.WriteLine("RES {0},{1},{2},{3},{4},{5},{6}",round,count,p.PrivateMemorySize64,p.HandleCount,
                    GetGuiResources(p.Handle,0),GetGuiResources(p.Handle,1),p.Threads.Count);
        }
        public static void Run(int rounds,int settleSeconds)
        {
            Console.WriteLine("Sandbox "+Path.GetFileName(AppPaths.DataDir));
            string log=VineDockLog.SanitizeLog(@"12:15:03 MEDIA failed C:\Users\示例\私人文档.pdf token=secret https://example.org/?artist=song");
            Check(log.Contains("MEDIA") && log.Contains("failed") && !log.Contains("示例") && !log.Contains("secret") && !log.Contains("song"),"redaction");
            Console.WriteLine("PASS G07 local diagnostic allowlist");
            Desktop();Ui();Media();Themes();
            for(int round=1;round<=rounds;round++){
                for(int i=0;i<=100;i++){
                    using(var settings=new SettingsForm())
                    using(var island=new IslandForm(true)){
                        settings.CreateControl();island.CreateControl();
                    }
                    if(i%20==0)Sample(round,i);
                }
                Thread.Sleep(settleSeconds*1000);Sample(round,101);
            }
        }
    }
}
#endif
