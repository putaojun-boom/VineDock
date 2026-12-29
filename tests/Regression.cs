#if VINE_TESTS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Area=VineDock.DesktopMap.Area;
using Config=VineWidget.Config;

namespace VineDock
{
    internal sealed partial class MissionControl
    {
        static bool Released(Bitmap bitmap)
        {
            try { return bitmap.Width == 0; }
            catch (ArgumentException) { return true; }
            catch (ObjectDisposedException) { return true; }
        }

        internal static void CheckLaunchpad()
        {
            using (var ready = new Bitmap(TileIcon, TileIcon, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                if (PrepareTileIcon(ready) != ready) throw new Exception("copied ready tile");
            }
            if (PrepareTileIcon(null) != null) throw new Exception("null icon");
            foreach (int size in new[]{96,120,144,192})
            {
                var source = new Bitmap(size,size);
                using (var g = Graphics.FromImage(source)) g.Clear(Color.CornflowerBlue);
                using (var result = PrepareTileIcon(source))
                {
                    if (!Released(source) || result.Width != TileIcon || result.Height != TileIcon ||
                        result.GetPixel(TileIcon/2,TileIcon/2).ToArgb() != Color.CornflowerBlue.ToArgb())
                        throw new Exception("tile preparation at "+size);
                }
            }
            Console.WriteLine("PASS single launchpad bitmap, 4 icon source sizes and ownership");
            var transparent = new Bitmap(32,32);
            if (VisibleIcon(transparent) != null || !Released(transparent) || !ShellIcons.IsBlank(transparent))
                throw new Exception("empty bitmap accepted");
            using (var visible = new Bitmap(32,32))
            {
                visible.SetPixel(31,31,Color.Red);
                if (VisibleIcon(visible) != visible) throw new Exception("visible pixel discarded");
            }
            if (ShellIcons.Initial("  ") != "?" || ShellIcons.Initial(" 示例") != "示")
                throw new Exception("missing icon label");
            const string key = "missing-test-icon";
            iconsLoading.Add(key);
            if (!PublishIcon(iconGeneration,key,null) || iconsLoading.Contains(key) || tileIconCache.ContainsKey(key))
                throw new Exception("miss blocked retry");

            // Use a real package when available. Tile consumes its input bitmap.
            AppDirectory.Build();
            int count = 0;
            foreach (var pair in AppDirectory.Apps.Where(app => app.Value.Contains("!")))
            {
                string target = @"shell:AppsFolder\" + pair.Value;
                var first = UwpIcons.Load(target,TileIcon);
                if (first == null) continue;
                using (DockForm.Tile(first))
                using (var second = UwpIcons.Load(target,TileIcon))
                {
                    if (second == null || ReferenceEquals(first,second) || Released(second))
                        throw new Exception("reused a consumed package icon");
                }
                count++;
            }
            Console.WriteLine("PASS transparent/retry checks and {0} package icon reloads",count);
        }

        internal static void CheckMemory()
        {
            if (!KeepGrid(new Size(2048,1024)) || KeepGrid(new Size(3840,2160)))
                throw new Exception("grid size limit");
            for(int n=0;n<32;n++)
            {
                var frame=new GlassFrame(new Bitmap(80,60),new Rectangle(1,1,75,56));
                var pending=new TaskCompletionSource<GlassFrame>();
                if(n%2==0) pending.SetResult(frame);
                GlassFrame.ReleaseWhenReady(pending.Task);
                if(n%2!=0) pending.SetResult(frame);
                if(!SpinWait.SpinUntil(()=>Released(frame.Blur) && Released(frame.Composite),2000))
                    throw new Exception("late glass frame");
            }
            const string key="test-icon";
            var obsolete=new Bitmap(10,10);
            iconsLoading.Add(key);
            if(PublishIcon(iconGeneration-1,key,obsolete) || !Released(obsolete) || !iconsLoading.Contains(key))
                throw new Exception("stale generation");
            using(var currentIcon=new Bitmap(32,32))
            {
                if(!PublishIcon(iconGeneration,key,currentIcon) || tileIconCache[key]!=currentIcon || iconsLoading.Contains(key))
                    throw new Exception("current generation");
                tileIconCache.Remove(key);
            }
            var item=new Item();
            for(int n=96;n<120;n++)item.RememberSize(n,new Bitmap(n,n));
            var keep=item.Scaled[96];
            var discard=item.Scaled[119];
            long before=item.Scaled.Keys.Sum(n=>(long)n*n*4);
            item.TrimIdleSizes(96);
            long after=item.Scaled.Keys.Sum(n=>(long)n*n*4);
            if(item.Scaled.Count!=8 || item.Scaled[96]!=keep || !Released(discard) || Released(keep))
                throw new Exception("idle scale trim");
            item.ReleaseSizes();
            if(!Released(keep))throw new Exception("game scale trim");
            Console.WriteLine("PASS 32 early/late closures, grid budget, stale/current icon generations, idle scale bytes {0} -> {1}",before,after);
        }
    }

    sealed partial class IslandForm
    {
        void PaintAlertTest()
        {
            using(var g=surface.Begin())
            {
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                PaintIsland(g);
            }
        }

        internal static void CheckAppAlerts()
        {
            Typography.Configure(AppPaths.Config);
            var now=DateTime.Now;
            var info=new NotificationInfo { AppId=@"{GUID}\Tencent\Weixin\Weixin.exe", App="微信", Time=now,
                Title="private sender", Body="private body" };
            if(AppAlerts.FreshSource(info,now)!=AlertSource.WeChat ||
               AppAlerts.FreshSource(info,now.AddSeconds(9))!=AlertSource.None ||
               AppAlerts.Identify("WeChat.exe",null)!=AlertSource.WeChat ||
               AppAlerts.Identify("Microsoft.OutlookForWindows_8wekyb3d8bbwe!Microsoft.OutlookforWindows",null)!=AlertSource.Outlook ||
               AppAlerts.Identify("wxwork.exe","企业微信")!=AlertSource.None ||
               AppAlerts.Identify("WeType.exe","微信输入法")!=AlertSource.None ||
               AppAlerts.Identify("notwechat.exe","Browser")!=AlertSource.None)
                throw new Exception("notification identity or stale arrival");
            Directory.CreateDirectory(AppPaths.DataDir);
            SetCfg.SetBool(AppAlerts.ChatOption,false);
            SetCfg.SetBool(AppAlerts.MailOption,true);
            SetCfg.ForgetMemo();
            if (AppAlerts.ChatEnabled || !AppAlerts.MailEnabled) throw new Exception("alert settings");
            SetCfg.SetBool(AppAlerts.ChatOption,true);
            SetCfg.SetBool(AppAlerts.PreviewOption,false);
            SetCfg.ForgetMemo();
            var hidden=new IslandMessage(AlertSource.WeChat,info.Title,info.Body,AppAlerts.Previews);
            if(hidden.HasPreview || hidden.Heading!="微信" || hidden.Summary!="有新消息")
                throw new Exception("private preview");
            using(var island=new IslandForm(true))
            {
                island.ReceiveAlert(hidden);
                if(island.pendingAlert!=null || island.lastFlash!=null) throw new Exception("hidden alert");
            }
            SetCfg.SetBool(AppAlerts.PreviewOption,true);
            SetCfg.ForgetMemo();
            var clean=new IslandMessage(AlertSource.WeChat,"\r\n张三\u202E","今天\n\t一起吃饭吗？",AppAlerts.Previews);
            if(clean.Heading!="张三" || clean.Summary!="今天 一起吃饭吗？" || !clean.HasPreview) throw new Exception("preview normalization");
            var longMessage=new IslandMessage(AlertSource.WeChat,new string('张',101),new string('a',511)+"😀",true);
            if(longMessage.Title.Length!=96 || longMessage.Body.Length!=512 || !longMessage.Body.EndsWith("…") || char.IsHighSurrogate(longMessage.Body[510]))throw new Exception("preview bounds");
            if(!AlertWindows.Candidate(AlertSource.WeChat,"Qt51514QWindowIcon","微信",256,1195,843,false) ||
               AlertWindows.Candidate(AlertSource.WeChat,"Qt51514WxTrayIconMessageWindowClass","微信",256,1920,1023,false) ||
               AlertWindows.Candidate(AlertSource.WeChat,"Qt51514QWindowIcon","微信",8,300,90,false) ||
               !AlertWindows.Candidate(AlertSource.WeChat,"WeChatMainWndForPC","",0,0,0,true) ||
               AlertWindows.Find(AlertSource.None)!=IntPtr.Zero)throw new Exception("existing window selection");
            using(var island=new IslandForm(true))
            {
                var flash=new IslandMessage(AlertSource.WeChat);
                island.QueueAlert(flash,10);
                if(!island.showAlertHint || island.HoverOpens)throw new Exception("pending hover");
                island.OnMouseEnter(EventArgs.Empty);
                if(island.expanded || island.readingAlert!=null) throw new Exception("hover consumed hint");
                island.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,20,20,0));
                if(!island.expanded || island.readingAlert!=flash || island.pendingAlert!=null) throw new Exception("first click");
                island.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,20,20,0));
                if(!island.expanded || island.readingAlert!=null || !island.HoverOpens) throw new Exception("normal panel");
                island.QueueAlert(clean,500);
                if(island.pendingAlert!=null || island.AlertClick(Point.Empty))throw new Exception("late preview replay");
                island.QueueAlert(clean,5100);
                island.UpdateAlertHint(11001);
                if(island.showAlertHint || island.pendingAlert!=clean || !island.AlertClick(Point.Empty) ||
                   island.readingAlert!=clean)throw new Exception("pending after hint");
                island.SyncAlerts(true);
                if(island.readingAlert!=null || island.pendingAlert!=null)throw new Exception("alerts survive hide");
            }
            var voice=IslandMessage.FromPopup(new List<string>{"微信","林夏","邀请你进行语音通话","接听"},true,true);
            var video=IslandMessage.FromPopup(new List<string>{"周宁邀请你视频通话"},true,true);
            var plain=IslandMessage.FromPopup(new List<string>{"微信","许欣：今晚七点见"},false,true);
            if(voice.Call!=CallKind.Voice || voice.Title!="林夏" || video.Call!=CallKind.Video || video.Title!="周宁" ||
                plain.Title!="许欣" || plain.Body!="今晚七点见" ||
                IslandMessage.Incoming("未接视频通话",false)!=CallKind.None ||
                IslandMessage.Incoming("微信音视频通话",false)!=CallKind.None ||
                IslandMessage.Incoming("Incoming video call",false)!=CallKind.Video ||
                IslandMessage.Incoming("想发视频给你",false)!=CallKind.None ||
                IslandMessage.Incoming("",true)!=CallKind.Incoming)throw new Exception("call recognition");
            using(var island=new IslandForm(true))
            {
                island.QueueAlert(new IslandMessage(AlertSource.WeChat),0);
                island.QueueAlert(new IslandMessage(AlertSource.WeChat),100);
                if(island.inbox.Count!=0 || island.inbox.Items.Count!=1)throw new Exception("flash is not a count");
                island.QueueAlert(plain,200);
                island.QueueAlert(new IslandMessage(AlertSource.WeChat,"许欣","今晚七点见",true){Id=101},350);
                if(island.inbox.Count!=1 || island.inbox.Items.Count!=1)throw new Exception("popup + toast counted twice");
                island.QueueAlert(new IslandMessage(AlertSource.WeChat,"许欣","今晚七点见",true){Id=102},400);
                island.QueueAlert(new IslandMessage(AlertSource.WeChat,"许欣","今晚七点见",true){Id=102},450);
                island.QueueAlert(new IslandMessage(AlertSource.WeChat,"林夏","到时给我打电话。",true){Id=103},500);
                if(island.inbox.Count!=3 || island.inbox.Items.Count!=3)throw new Exception("burst / identical messages");
                island.AlertClick(Point.Empty);
                island.ChangeAlertPage(1);
                if(island.AlertPages!=2 || island.alertPage!=1 || island.opened.Count!=3)throw new Exception("paging");
                if(island.MoveAlertPage(1) || island.alertPage!=1)throw new Exception("extra paint after last page");
                if(!island.MoveAlertPage(-1) || island.alertPage!=0)throw new Exception("previous page not invalidated");
                if(island.MoveAlertPage(-1))throw new Exception("extra paint before first page");
                island.alertUnavailable=true;
                if(!island.MoveAlertPage(-1) || island.alertUnavailable)throw new Exception("stale alert error");
                island.QueueAlert(new IslandMessage(AlertSource.Outlook,"项目组","明天见",true){Id=104},600);
                island.AlertClick(Point.Empty);
                if(island.inbox.Count!=1 || island.opened.Count!=0)throw new Exception("fresh mail while reading");
                island.QueueAlert(video,700);
                if(island.pendingAlert!=video || island.inbox.Count!=1)throw new Exception("call priority or inflated count");
                island.UpdateAlertHint(6000);
                if(!island.showAlertHint)throw new Exception("early ring timeout");
                island.UpdateAlertHint(46000);
                if(island.pendingAlert==video || island.inbox.Count!=1)throw new Exception("call timeout");
                island.ClearAlerts();
                for(int i=1;i<=30;i++)island.QueueAlert(new IslandMessage(AlertSource.WeChat,"消息","同一内容",true){Id=i},i);
                if(island.inbox.Count!=30 || island.inbox.Items.Count!=24 || !island.alertPaintPending)throw new Exception("bounded detail list");
                island.UpdateAlertHint(30);
                if(island.alertPaintPending)throw new Exception("pending paint after frame");
                SetCfg.SetBool(AppAlerts.PreviewOption,false);
                island.inbox.Filter();
                if(island.inbox.Items.Any(x=>x.HasPreview) || island.inbox.Count!=30)throw new Exception("private list");
                SetCfg.SetBool(AppAlerts.PreviewOption,true);
            }
            foreach(var source in new[]{AlertSource.WeChat, AlertSource.Outlook})
            {
                var message=source==AlertSource.WeChat?
                    new IslandMessage(source,"林夏","明天的展览，十点在门口见吧。",true):
                    new IslandMessage(source,"项目组","周四的评审已调整到下午三点。",true);
                foreach(int scale in new[]{100,125,150,200})
                {
                    float f=scale/100f;
                    var work=new Rectangle(-1920,100,1920,1080);
                    var popup=new Rectangle(-(int)(330*f),1160-(int)(108*f),(int)(320*f),(int)(108*f));
                    if(!AppAlerts.PopupBounds(popup,work,f) || AppAlerts.PopupBounds(work,work,f)) throw new Exception("alert geometry");
                    popup.Offset(-500,-300);
                    if(AppAlerts.PopupBounds(popup,work,f))throw new Exception("floating panel");
                    foreach(string dock in new[]{"top","bottom","left","right"})
                    foreach(string shape in new[]{"pill","notch"})
                    using(var island=new IslandForm(true))
                    {
                        SetCfg.Set("island-dock",dock,false);
                        SetCfg.Set("island-shape",shape,false);
                        island.dpi=island.S=island.fullScale=island.compactScale=f;
                        island.surface=new Surface((int)(460*f),(int)((island.SideDock?370:160)*f));
                        if(source==AlertSource.WeChat && scale==150 && dock=="top" && shape=="notch")
                        {
                            foreach(var state in new[]{"hint","count","voice","video"})
                            {
                                island.ClearAlerts();
                                if(state=="voice" || state=="video")island.QueueAlert(state=="voice"?voice:video,0);
                                else for(int i=0;i<3;i++)island.QueueAlert(new IslandMessage(source,"林夏","明天见",true){Id=71+i},i);
                                if(state=="count")island.UpdateAlertHint(6000);
                                using(var g=island.surface.Begin())
                                {
                                    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                                    island.PaintIsland(g);
                                }
                                using(var crop=island.surface.Bitmap.Clone(new Rectangle(201,0,288,52),System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                                    crop.Save(Path.Combine(AppPaths.DataDir,"WeChat-"+state+".png"));
                            }
                            island.ClearAlerts();
                        }
                        island.QueueAlert(message,0);
                        using(var g=island.surface.Begin())island.PaintIsland(g);
                        island.AlertClick(Point.Empty);
                        island.openT=1;
                        foreach(var content in new[]{message,longMessage,hidden,voice,video,plain})
                        {
                            island.opened.Clear();
                            if(content==plain)
                            {
                                island.opened.Add(message);
                                island.opened.Add(new IslandMessage(AlertSource.WeChat,"向南","我已经到楼下了，慢慢来。",true));
                            }
                            island.opened.Add(content);
                            using(var g=island.surface.Begin())
                            {
                                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                                island.PaintIsland(g);
                            }
                            var frame=new RectangleF(0,0,island.surface.Width,island.surface.Height);
                            var panel=island.panelRect;
                            if(!frame.Contains(panel) || !panel.Contains(island.AlertButton))
                                throw new Exception("island notification geometry "+dock+" "+shape+" "+scale);
                            if(content==plain && (!panel.Contains(island.RowButton(1)) || island.AlertPages!=2))
                                throw new Exception("notification list layout");
                            if(scale==150 && dock=="top" && shape=="notch" && (content==message || content==plain || content==video))
                                island.surface.Bitmap.Save(Path.Combine(AppPaths.DataDir,source+"-"+(content==plain?"list":content==video?"call":"island")+".png"));
                        }
                        var paragraphs=new[]{
                            "明天十点在图书馆南门见吧。听说展览入口改到了二楼，记得带上学生证。看完展以后一起去旁边的咖啡店，我已经帮大家预留了靠窗的位置。如果临时有事，就在群里说一声，我们可以改到下午再出发。",
                            new string('春',128)+"😀 "+string.Concat(Enumerable.Repeat("A\u0301树叶🍃",60)),
                            new string('A',509)
                        };
                        foreach(var text in paragraphs)
                        {
                            var detailed=new IslandMessage(source,"林夏",text,true);
                            island.opened.Clear();
                            island.opened.Add(detailed);
                            island.opened.Add(plain);
                            island.opened.Add(message);
                            island.opened.Items[2]=detailed;
                            island.opened.Items[0]=message;
                            island.alertPage=1;
                            island.PaintAlertTest();
                            if((island.expandRows&1)==0)throw new Exception("long message affordance");
                            var button=island.ExpandButton(0);
                            island.AlertClick(Point.Round(new PointF(button.X+6,button.Y+6)));
                            island.PaintAlertTest();
                            if(island.readingBody!=detailed || island.bodyPages.Count<2 ||
                               string.Concat(island.bodyPages)!=detailed.Body ||
                               island.bodyPages.Any(x=>x.Length==0 || char.IsLowSurrogate(x[0]) || char.IsHighSurrogate(x[x.Length-1]) || x[0]=='\u0301'))
                                throw new Exception("incomplete or split preview "+scale+" "+dock);
                            if(scale==150 && dock=="top" && shape=="notch" && text==paragraphs[0] && source==AlertSource.WeChat)
                                island.surface.Bitmap.Save(Path.Combine(AppPaths.DataDir,"WeChat-reader.png"));
                            island.ChangeAlertPage(1);
                            island.PaintAlertTest();
                            if(island.bodyPage!=1 || island.alertPage!=1)throw new Exception("preview / list cursor");
                            island.AlertClick(Point.Round(island.Rect(38,115,1,1).Location));
                            if(island.readingBody!=null || island.alertPage!=1 || island.bodyPages.Count!=0)
                                throw new Exception("return to previous page");
                        }
                        island.opened.Clear();
                        island.alertPage=0;
                        island.opened.Add(longMessage);
                        island.PaintAlertTest();
                        if(island.expandRows!=1)throw new Exception("single preview");
                        island.AlertClick(Point.Round(island.Rect(170,115,1,1).Location));
                        island.PaintAlertTest();
                        if(island.bodyPages.Count<2)throw new Exception("single long text");
                        SetCfg.SetBool(AppAlerts.PreviewOption,false);
                        island.FilterAlerts();
                        if(island.bodyPages.Count!=0 || island.readingBody!=null || island.measuredBody!=null ||
                           island.readingAlert.HasPreview)throw new Exception("disabled preview retained data");
                        SetCfg.SetBool(AppAlerts.PreviewOption,true);
                        longMessage=new IslandMessage(AlertSource.WeChat,new string('张',101),new string('a',511)+"😀",true);
                        island.AlertClick(Point.Empty);
                        if(island.bodyPages.Count!=0 || island.measuredBody!=null)throw new Exception("preview data retained");
                        if(!island.expanded || island.readingAlert!=null || island.pendingAlert!=null)
                            throw new Exception("notification not consumed");
                    }
                }
            }
            SetCfg.Set("island-dock",null,false);
            SetCfg.Set("island-shape",null,false);
            SetCfg.Set(AppAlerts.PreviewOption,null,false);
            SetCfg.Set(AppAlerts.MailOption,null,false);
            SetCfg.Set(AppAlerts.ChatOption,null,false);
            Console.WriteLine("PASS one-shot island, notification bursts, privacy, call classification and timeout, paging, 384 detail renders, 256 long previews, Unicode pagination and return");
        }
    }

    public static class Regression
    {
        static void Check(bool pass,string label)
        {
            if(!pass)throw new InvalidOperationException(label);
        }
        static void VsyncLifecycle()
        {
            var count = 0;
            using (var owner = new Control())
            {
                var handle = owner.Handle;
                var driver = new VsyncDriver(owner, () => count++);
                for (int n = 0; n < 3; n++)
                {
                    int prior = count;
                    driver.Wake();
                    var until = Stopwatch.StartNew();
                    while (count == prior && until.ElapsedMilliseconds < 2000)
                    {
                        Application.DoEvents();
                        Thread.Sleep(1);
                    }
                    Check(count > prior, "resume frame");
                    driver.Sleep();
                }
                driver.Wake();
                owner.Dispose();
                driver.Wake();
                Check(!driver.Active, "disposed owner");
                int last = count;
                Thread.Sleep(80);
                Application.DoEvents();
                Check(last == count, "late frame");
                driver.Dispose();
            }
            Console.WriteLine("PASS vsync wake/sleep, owner disposal and late frame suppression");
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
        static void DockScanning()
        {
            string root = Directory.CreateDirectory(Path.Combine(AppPaths.DataDir, "pin-check")).FullName;
            string first = Path.Combine(root, "first.txt"), second = Path.Combine(root, "second.txt");
            string[] pins = {first, second, root, "[apps]", "https://example.invalid/"};
            File.WriteAllText(first, "pin");
            int now = Environment.TickCount;
            var a = new DockScan.Snap();
            DockScan.ReadPins(a, null, pins, now);
            Check(a.Kinds[first]==Kind.File && !a.Kinds[second].HasValue && a.Stamps[first]!=0, "local pin metadata");
            Check(a.Kinds[root]==Kind.Folder && a.Kinds["[apps]"]==Kind.Launchpad && a.Kinds[pins[4]]==Kind.Url, "special pins");
            File.Move(first,second);
            var b = new DockScan.Snap();
            DockScan.ReadPins(b,a,pins,unchecked(now+1000));
            Check(!b.Kinds[first].HasValue && b.Stamps[first]==0 && b.Kinds[second]==Kind.File &&
                b.Stamps[second]==a.Stamps[first], "rename on next scan");
            File.Move(second,first);
            var c = new DockScan.Snap();
            DockScan.ReadPins(c,b,pins,unchecked(now+2000));
            Check(c.Kinds[first]==Kind.File && !c.Kinds[second].HasValue, "restored pin");

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<10;i++) seen.Add(Path.Combine(root,"VineAbsent-"+i+".exe"));
            var windows = new Dictionary<string,List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
            var targets = seen.ToList();
            long count = Proc.SnapshotCount;
            DockForm.RestoreBackgroundApps(windows,targets,seen);
            long delta = Proc.SnapshotCount-count;
            Check(delta==1 && seen.Count==0 && windows.Count==0, "batch process fallback");
            using(var self = Process.GetCurrentProcess())
            {
                string exe = self.MainModule.FileName;
                seen.Add(exe);
                targets.Clear();
                targets.Add(exe);
                DockForm.RestoreBackgroundApps(windows,targets,seen);
                Check(windows.ContainsKey(exe) && windows[exe].Count==0 && seen.Contains(exe), "live tray app");
                string other = Path.Combine(root, Path.GetFileName(exe));
                Check(!DockForm.LiveExecutables(new[]{other}).Contains(other), "same name in unrelated folder");
            }
            Console.WriteLine("PASS next-scan rename/restore, 10 absent processes in one snapshot, tray and path checks");
        }

        static void GlassBudget()
        {
            using(var source=new Bitmap(32,32))
            {
                var rect = new RectangleF(0,0,1600,1000);
                try
                {
                    var a=LiquidGlass.LensCache.Get(source,null,rect,16,Point.Empty);
                    var b=LiquidGlass.LensCache.Get(source,null,rect,18,Point.Empty);
                    Check(a!=null && b!=null && !ReferenceEquals(a,b), "lens creation");
                    Check(ReferenceEquals(a,LiquidGlass.LensCache.Get(source,null,rect,16,Point.Empty)), "lens reuse");
                    var c=LiquidGlass.LensCache.Get(source,null,rect,20,Point.Empty);
                    Check(c!=null && a.Width==1600 && c.Width==1600, "recent lens retained");
                    bool released=false;
                    try { released=b.Width==0; } catch(ArgumentException) { released=true; }
                    Check(released, "least recent lens not released");
                    Check(LiquidGlass.LensCache.Get(source,null,new RectangleF(0,0,65536,65536),1,Point.Empty)==null,"oversized lens");
                }
                finally { LiquidGlass.LensCache.Clear(); }
            }
            Console.WriteLine("PASS glass reuse, pixel budget, eviction and oversized request");
        }

        static void PanelCache()
        {
            Bitmap blur = null, sharp = null;
            try
            {
                using (var src = new Bitmap(820,530))
                using (var other = new Bitmap(64,64))
                {
                    using (var g = Graphics.FromImage(src)) g.Clear(Color.DarkCyan);
                    var area = new Rectangle(5,5,800,500);
                    LiquidGlass.ReplaceBackdrop(ref blur,ref sharp,src,src,area,area.Size);
                    var peer = LiquidGlass.LensCache.Get(other,null,new RectangleF(0,0,218,201),12,Point.Empty);
                    var tiles = new Bitmap[6];
                    for(int pass=0;pass<3;pass++)
                        for(int k=0;k<tiles.Length;k++)
                        {
                            var rect = new RectangleF(5+260*(k%3),6+225*(k/3),240,200);
                            var tile = LiquidGlass.LensCache.Get(blur,sharp,rect,16,Point.Empty);
                            Check(tile!=null && (pass==0 || ReferenceEquals(tiles[k],tile)),"glass grid cache miss");
                            tiles[k]=tile;
                        }
                    LiquidGlass.ReplaceBackdrop(ref blur,ref sharp,src,src,area,area.Size);
                    foreach(var tile in tiles)
                    {
                        bool released=false;
                        try { released=tile.Width==0; } catch(ArgumentException) { released=true; }
                        Check(released,"old panel held a lens");
                    }
                    LiquidGlass.ReleaseBackdrop(ref blur,ref sharp);
                    Check(blur==null && sharp==null && peer!=null && ReferenceEquals(peer,
                        LiquidGlass.LensCache.Get(other,null,new RectangleF(0,0,218,201),12,Point.Empty)),
                        "panel closing discarded unrelated lenses");
                }
            }
            finally
            {
                LiquidGlass.ReleaseBackdrop(ref blur,ref sharp);
                LiquidGlass.LensCache.Clear();
            }
            Console.WriteLine("PASS six glass tiles, backdrop replacement and independent release");
        }

        static void Interaction()
        {
            var track = new Rectangle(30, 10, 400, 8);
            int updates = 0;
            var slider = PanelRow.Slider(.5, level => updates++);
            Check(GlassPanel.UpdateSlider(slider, track, 230, true), "first press at current value");
            for (int i = 0; i < 600; i++) GlassPanel.UpdateSlider(slider, track, 230 + i / 6, false);
            Check(updates == 100 && slider.Value == 299.0 / 400, "duplicate panel slider samples");
            Check(GlassPanel.UpdateSlider(slider, track, -10, false) && slider.Value == 0, "left clamp");
            Check(!GlassPanel.UpdateSlider(slider, track, -100, false), "outside track repeat");
            Check(GlassPanel.UpdateSlider(slider, track, 600, false) && slider.Value == 1, "right clamp");
            Check(!GlassPanel.UpdateSlider(slider, Rectangle.Empty, 30, true), "invalid track");
            float last = -1;
            Check(ControlCenterPanel.SliderChanged(track, 230, false, ref last) && last == 50, "brightness");
            Check(!ControlCenterPanel.SliderChanged(track, 231, false, ref last), "rounded brightness");
            Check(ControlCenterPanel.SliderChanged(track, 234, false, ref last) && last == 51, "display step");
            last = -1;
            Check(ControlCenterPanel.SliderChanged(track, 230, true, ref last) && last == .5f, "sound");
            Check(ControlCenterPanel.SliderChanged(track, 231, true, ref last) && last == 201f/400, "audio precision");
            Check(!ControlCenterPanel.SliderChanged(track, 231, true, ref last), "repeated sound");
            Check(ControlCenterPanel.SliderChanged(track, 230, true, ref last), "reverse drag");

            float oldScale = DockForm.Sc;
            try
            {
                using (var bitmap = new Bitmap(640, 180))
                using (var other = new Bitmap(640, 180))
                using (var font = new Font("Segoe UI", 11))
                {
                    other.SetResolution(192, 192);
                    bitmap.SetResolution(96, 96);
                    using (var g = Graphics.FromImage(bitmap))
                    using (var high = Graphics.FromImage(other))
                    using (var tip = new DockForm.TipLayout(g, font, 640, "截图", "Ctrl + F1"))
                    {
                        Check(tip.Matches(g, font, 640, "截图", "Ctrl + F1") && tip.HintHeight > 0, "tip reuse");
                        Check(!tip.Matches(g, font, 640, "截图", null), "tip text change");
                        Check(!tip.Matches(g, font, 300, "截图", "Ctrl + F1"), "tip width change");
                        Check(!tip.Matches(high, font, 640, "截图", "Ctrl + F1"), "tip monitor DPI change");
                        DockForm.Sc = oldScale + .25f;
                        Check(!tip.Matches(g, font, 640, "截图", "Ctrl + F1"), "tip scale change");
                    }
                }
            }
            finally { DockForm.Sc = oldScale; }
            Console.WriteLine("PASS slider first press, deduplication, precision, bounds and tooltip DPI");
        }

        static void IdleChecks()
        {
            Check(DockForm.RestInterval(4999)==50 && DockForm.RestInterval(5000)==150,"dock idle boundary");
            int? last=null;
            int start=int.MaxValue-100;
            Check(DockForm.CheckDue(start,ref last,200) &&
                  !DockForm.CheckDue(unchecked(start+199),ref last,200) &&
                  DockForm.CheckDue(unchecked(start+200),ref last,200),"stack guard rollover");
            last=null;
            int checks=0;
            for(int i=0;i<1000;i+=8) if(DockForm.CheckDue(i,ref last,200)) checks++;
            Check(checks==5,"animation polling");
            var now=new DateTime(2026,1,1,12,23,59,520);
            Check(TopBar.PollInterval(false,false,now)==250 &&
                  TopBar.PollInterval(false,true,now)==100 && TopBar.PollInterval(true,false,now)==100 &&
                  TopBar.PollInterval(false,false,now.AddMilliseconds(240))==100,"bar cadence");
            var layers=(Dictionary<Form,int>)typeof(ZOrder).GetField("layers",
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).GetValue(null);
            int before=layers.Count;
            for(int i=0;i<200;i++)
            {
                using(var f=new Form())
                {
                    ZOrder.Assign(f,ZOrder.LayerOverlay);
                    ZOrder.Assign(f,ZOrder.LayerOverlay);
                    if ((i&1)==0) ZOrder.Forget(f);
                }
                Check(layers.Count==before,"closed overlay retained");
            }
            Console.WriteLine("PASS idle dock, hover and timer cadence, 200 overlay disposals and tick wrap");
        }

        sealed class TestDisplay : DisplayModes.IDisplay
        {
            internal DisplayModes.Mode active, stored;
            internal bool reject, failSave, ignoreSave, ignorePreview;
            internal int writes, previews;
            internal TestDisplay(DisplayModes.Mode initial) { active=stored=initial; }
            public DisplayModes.Mode Read(bool saved) { return saved ? stored : active; }
            public int Change(DisplayModes.Mode next, uint flags)
            {
                if (flags==DisplayModes.Test) return reject ? -2 : 0;
                if (flags==DisplayModes.Preview)
                {
                    previews++;
                    if (!ignorePreview) active=next;
                    return 0;
                }
                Check(flags==0x40000001,"commit preview for this device");
                writes++;
                if (failSave) return -3;
                if (!ignoreSave) active=stored=next;
                return 0;
            }
        }

        static void DisplaySwitch()
        {
            var old=new DisplayModes.Mode { Width=2560,Height=1440,Hz=144 };
            var target=new DisplayModes.Mode { Width=1920,Height=1440,Hz=144 };
            var fast=target; fast.Hz=180;
            var lower=target; lower.Height=1200; lower.Hz=120;
            var sizes=new List<DisplayModes.Mode>();
            var rates=new List<int>();
            var choices=new List<DisplayModes.Mode> { fast,old,lower,target };
            DisplayModes.Choices(old,choices,sizes,rates);
            Check(sizes.Count==3 && sizes[1].Matches(target) && sizes[2].Matches(lower),"resolution keeps refresh rate");
            DisplayModes.Choices(target,choices,sizes,rates);
            Check(sizes[1].Matches(target) && rates.Contains(144) && rates.Contains(180),"stable selection and rates");
            var device=new TestDisplay(old);
            string message=DisplayModes.Apply(device,old,target,live=>{
                Check(live.Matches(target) && device.stored.Matches(old),"preview is temporary");
                Check(DisplayModes.Apply(device,old,target,x=>true)!=null,"reject repeated clicks");
                return true;
            });
            Check(message==null && device.active.Matches(target) && device.stored.Matches(target) &&
                device.previews==1 && device.writes==1,"keep after confirmation");
            Check(DisplayModes.Apply(device,target,fast,x=>true)==null && device.stored.Matches(fast),"rate change");
            device=new TestDisplay(old);
            Check(DisplayModes.Apply(device,old,target,x=>false)==null && device.active.Matches(old) &&
                device.writes==0 && device.previews==2,"timeout or cancel");
            device=new TestDisplay(old){reject=true};
            Check(DisplayModes.Apply(device,old,target,x=>true)!=null && device.previews==0,"unsupported mode");
            device=new TestDisplay(old){ignorePreview=true};
            Check(DisplayModes.Apply(device,old,target,x=>true)!=null && device.writes==0,"driver ignored change");
            foreach (bool fail in new[]{true,false})
            {
                device=new TestDisplay(old){failSave=fail,ignoreSave=!fail};
                Check(DisplayModes.Apply(device,old,target,x=>true)!=null && device.active.Matches(old)
                    && device.stored.Matches(old),"save failure or incorrect readback");
            }
            device=new TestDisplay(old);
            Check(DisplayModes.Apply(device,old,target,x=>{ device.active=lower; return true; })!=null &&
                device.active.Matches(lower) && device.writes==0,"external change during preview");
            device=new TestDisplay(old);
            try { DisplayModes.Apply(device,old,target,x=>{throw new OperationCanceledException();}); }
            catch (OperationCanceledException) { }
            Check(device.active.Matches(old) && DisplayModes.Apply(device,old,target,x=>true)==null,"exception releases switch");
            Console.WriteLine("PASS display clicks, confirmation, cancellation, persistence, driver rejection and external changes");
        }

        static void MixedDisplays()
        {
            var home = new Rectangle(0,0,2560,1440);
            var sample = new Win32.RECT { Left=200,Top=0,Right=1700,Bottom=1200 };
            var dock = new DockClamp.Edge(home,1360);
            foreach (var screen in new[] { new Rectangle(-1920,0,1920,1080),
                new Rectangle(0,-1440,2560,1440), new Rectangle(2560,-350,1080,1920),
                new Rectangle(-1280,-600,1280,720) })
            {
                var frame = new Win32.RECT { Left=screen.Left, Top=screen.Top, Right=screen.Right, Bottom=screen.Bottom };
                var menu = new DockClamp.Edge(screen,screen.Top+50);
                Check(dock.Owns(sample) && !menu.Owns(sample) && !dock.Owns(frame) && menu.Owns(frame),"bar and dock monitors");
                var bar = new Rectangle(screen.Left,screen.Top,screen.Width,50);
                var work = VineWidget.CardDisplay.BelowBar(screen,bar);
                Check(work.Top==bar.Bottom && work.Bottom==screen.Bottom &&
                    VineWidget.CardDisplay.BelowBar(home,bar)==home,"only reserve on the bar monitor");
                foreach(float dpi in new[]{1f,1.25f,1.5f,1.75f,2f,2.5f})
                {
                    int gap=40;
                    float fit=BarLayout.Fit(screen.Width,dpi*1.1f,1336,14,ref gap);
                    Check(fit<=dpi*1.1f && (1336+14*gap)*fit<=screen.Width+.01f,"menu and status strip overlap");
                    var battery = BarLayout.HitBounds(50,75,dpi,60,screen.Width);
                    var apps = BarLayout.HitBounds(19,32,dpi,60,battery.Left);
                    Check(!apps.IntersectsWith(battery) && apps.Width>=30*dpi,"menu hit boundary");
                    float island = IslandForm.FitScale(screen.Size,dpi*1.4f,457,356);
                    Check(Math.Ceiling(457*island)<=screen.Width && Math.Ceiling(356*island)<=screen.Height,"expanded island");
                    Point pt=new Point(screen.Left+137,screen.Top+141);
                    var stored=VineWidget.CardDisplay.ToLocal(pt,screen,dpi);
                    var restored=VineWidget.CardDisplay.FromLocal(stored,screen,dpi);
                    Check(Math.Abs(pt.X-restored.X)<=1 && Math.Abs(pt.Y-restored.Y)<=1,"card display-local position");
                    var card=VineWidget.CardDisplay.Fit(new Rectangle(restored,new Size((int)(570*dpi),(int)(361*dpi))),work);
                    Check(work.Contains(card),"card outside its display");
                }
            }
            var primary = new VineWidget.CardDisplay { Work=home,Dpi=1 };
            Check(primary.Resolve("42,37,missing-display",1).Missing,"lost secondary position");
            Check(primary.Resolve("100,100",.75f).Position==new Point(75,75),"legacy primary location");
            Console.WriteLine("PASS independent monitor edges, menu width, island bounds and widget coordinates across 24 display profiles");
        }

        static void BarAndDock()
        {
            var row = new List<Item>{ new Item(), new Item() };
            Check(!DockForm.HasMotion(row), "idle row");
            row[1].BounceVelocity = 1;
            Check(DockForm.HasMotion(row), "last icon in motion");
            row[1].BounceVelocity = 0;
            row[0].LaunchStart = DateTime.Now;
            Check(DockForm.HasMotion(row), "launch animation");
            var order = BarLayout.Parse("stats,clock,stats,unknown");
            Check(order[0]=="stats" && order[1]=="clock" &&
                order.Distinct().Count()==BarLayout.BarDefaultOrder.Length &&
                order.Count==BarLayout.BarDefaultOrder.Length, "bar order");
            using (var profile = new AccountPic())
            using (var original = new Bitmap(384,384))
            using (var slot = new Bitmap(72,72))
            using (var g = Graphics.FromImage(slot))
            {
                using(var ink=Graphics.FromImage(original)) ink.Clear(Color.Orange);
                Check(!profile.Draw(g,new RectangleF(0,0,18,18),18), "profile fallback");
                Check(profile.Replace(original), "first avatar");
                var writer = Task.Run(delegate {
                    for(int i=0;i<120;i++) Check(profile.Replace(original), "avatar replacement");
                });
                for(int i=0;i<400;i++)
                {
                    int px=18+(i%4)*18;
                    Check(profile.Draw(g,new RectangleF(0,0,px,px),px), "profile draw");
                }
                writer.Wait();
                Check(slot.GetPixel(36,36).A==255 && slot.GetPixel(0,0).A==0, "profile circle");
                profile.Dispose();
                Check(!profile.Replace(original) && !profile.Draw(g,new RectangleF(0,0,18,18),18), "late profile");
            }
            Console.WriteLine("PASS dock idle and animation, bar order, 120 avatar replacements, 400 paints and late disposal");
        }

        static void TimerInputs()
        {
            TimeSpan duration;
            foreach(string text in new[]{"60","60:00","01:00:00","01：00：00"})
                Check(VineWidget.SystemActions.TryParseDuration(text,out duration) && duration==TimeSpan.FromHours(1),"one-hour countdown "+text);
            Check(VineWidget.SystemActions.TryParseDuration("00:01",out duration) && duration.TotalSeconds==1,"one second");
            Check(VineWidget.SystemActions.TryParseDuration("5",out duration) && duration.TotalMinutes==5,"plain minutes");
            Check(VineWidget.SystemActions.TryParseDuration("01:30",out duration) && duration.TotalSeconds==90,"countdown MM:SS");
            foreach(string text in new[]{null,"","0","00:00","-1","61","60:01","01:01:00","1:60","abc","1::2","1:2:3:4","9999999999999"})
                Check(!VineWidget.SystemActions.TryParseDuration(text,out duration),"invalid countdown "+text);
            int minutes;
            Check(VineWidget.SystemActions.TryParseShutdownValue("01:30",out minutes) && minutes==90,"shutdown HH:MM");
            foreach(string text in new[]{"1440","24:00","24：00：00"})
                Check(VineWidget.SystemActions.TryParseShutdownValue(text,out minutes) && minutes==1440,"one-day shutdown "+text);
            foreach(string text in new[]{"0","1441","24:00:01","1:60","1::2","abc"})
                Check(!VineWidget.SystemActions.TryParseShutdownValue(text,out minutes),"invalid shutdown "+text);
            Console.WriteLine("PASS countdown and scheduled shutdown input boundaries");
        }
        static void ThumbnailCopy()
        {
            foreach (var size in new[]{new Size(9,17),new Size(319,480),new Size(480,271),new Size(480,480)})
            {
                int w=size.Width, h=size.Height;
                int[] pixels=Enumerable.Range(0,w*h).Select(i=>unchecked(i*7717)&0xffffff).ToArray();
                IntPtr bits=Marshal.AllocHGlobal(pixels.Length*4);
                try
                {
                    Marshal.Copy(pixels,0,bits,pixels.Length);
                    using (var image=ScreenGrab.CopyThumbnail(bits,w,h))
                    {
                        Check(image!=null && image.Size==size,"thumbnail dimensions");
                        for(int y=0;y<h;y++)
                            foreach(int x in new[]{0,w/2,w-1})
                                Check((image.GetPixel(x,y).ToArgb()&0xffffff)==pixels[y*w+x],"thumbnail channel or stride");
                    }
                }
                finally { Marshal.FreeHGlobal(bits); }
            }
            Console.WriteLine("PASS thumbnail row order and colors, four sizes");
        }

        static void CheckOptions()
        {
            Check(Path.GetFileName(AppPaths.DataDir).StartsWith("VineTests-"),"isolated config");
            string path = AppPaths.Config;
            byte[] original = File.ReadAllBytes(path);
            try
            {
                File.WriteAllLines(path,new[]{"# @demo wrong","@Demo first","@demo-alt untouched",
                    "  @DEMO\t =  a=b==  ","@empty","@cleared value","@CLEARED=","@key=Ctrl+Shift+=",
                    "@link https://example.org/path?a=1&b=2","@disabled NO","pin | app.exe"});
                SetCfg.ForgetMemo();
                Check(SetCfg.Get("demo")=="a=b==" && SetCfg.Get("Demo")=="a=b==" &&
                    SetCfg.Get("demo-alt")=="untouched" && SetCfg.Get("dem")==null,"directive matching");
                Check(SetCfg.Get("empty")=="" && SetCfg.Get("cleared")=="" &&
                    SetCfg.Get("key")=="Ctrl+Shift+=" && SetCfg.Get("link")=="https://example.org/path?a=1&b=2" &&
                    !SetCfg.GetBool("disabled",true),"empty, shortcuts, URLs and booleans");
                SetCfg.Set("demo","new",true);
                Check(SetCfg.Get("demo")=="new" && SetCfg.Get("demo-alt")=="untouched" &&
                    !File.ReadAllText(path).Contains("a=b=="),"replace duplicates without deleting prefixes");
                SetCfg.Set("demo",null,false);
                Check(SetCfg.Get("demo")==null && SetCfg.Get("demo-alt")=="untouched","directive removal");
                File.AppendAllText(path,"\n@demo external\n");
                System.Threading.Thread.Sleep(135);
                Check(SetCfg.Get("demo")=="external","external config refresh");
                File.AppendAllText(path,"@island-enabled off\n@island-size 135\n@island-dock left\n@island-wechat-alert off\n");
                SetCfg.ForgetMemo();
                string beforeReset=File.ReadAllText(path);
                Check(!IslandCfg.Enabled && IslandCfg.SizePct==135 && IslandCfg.Dock=="left","island custom settings");
                IslandCfg.Reset();
                Check(IslandCfg.Enabled && IslandCfg.SizePct==120 && IslandCfg.Dock=="top" &&
                    !AppAlerts.ChatEnabled && SetCfg.Get("demo")=="external" && File.ReadAllText(path+".bak")==beforeReset,
                    "island reset in one save, preserving unrelated preferences");
                SetCfg.Set("island","关闭",false);
                Check(!IslandCfg.Enabled && SetCfg.Get("island-enabled")=="off","legacy island migration");
            }
            finally { File.WriteAllBytes(path,original); SetCfg.ForgetMemo(); }
            Console.WriteLine("PASS directive index, duplicate replacement, external refresh and values");
        }

        static void Ui()
        {
            ThumbnailCopy();
            CheckOptions();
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
        static T Child<T>(Control parent) where T : Control
        {
            foreach (Control control in parent.Controls)
            {
                var item = control as T ?? Child<T>(control);
                if (item != null) return item;
            }
            return null;
        }

        [DllImport("user32.dll", EntryPoint="SendMessageW")]
        static extern IntPtr SendDpiChange(IntPtr window, int msg, IntPtr dpi, ref Win32.RECT suggested);

        // This opt-in test opens a real window, including native minimize/restore
        // messages. Ordinary regression runs stay headless.
        public static void SettingsRestore()
        {
            Action<int> pump = ms =>
            {
                var watch = Stopwatch.StartNew();
                do { Application.DoEvents(); Thread.Sleep(2); } while (watch.ElapsedMilliseconds < ms);
            };
            using (var form = new SettingsForm())
            {
                form.GoTo("appearance", false);
                form.Show();
                pump(350);
                foreach (int delay in new[]{20, 240, 500})
                {
                    var heading = Child<SetHead>(form);
                    var picker = Child<SetThemePicker>(form);
                    float original = SetMetrics.K, points = heading.Font.Size;
                    Size size = form.ClientSize;
                    form.WindowState = FormWindowState.Minimized;
                    pump(delay);
                    Check(form.WindowState == FormWindowState.Minimized && SetMetrics.K == original &&
                        !heading.IsDisposed && !picker.IsDisposed, "minimize changed the settings layout");
                    form.WindowState = FormWindowState.Normal;
                    Check(form.ClientSize == size && Child<SetHead>(form) == heading &&
                        heading.Font.Size == points && SetMetrics.K == original, "wrong first restored frame");
                    pump(300);
                    Check(Child<SetThemePicker>(form) == picker && SetMetrics.K == original &&
                        heading.Font.Size == points, "delayed scale jump");
                }
                // Exercise the native PMv2 path even on a single-monitor test machine.
                var work = Screen.FromControl(form).WorkingArea;
                int primaryDpi = (int)Math.Round(Dpi.Of(form.Handle) * 96);
                foreach (int dpi in new[]{96,120,144,168,192,96,primaryDpi})
                {
                    int w = Math.Min(work.Width - 30, dpi == 96 ? 990 : 1450);
                    int h = Math.Min(work.Height - 30, dpi == 96 ? 720 : 960);
                    var r = new Win32.RECT{Left=work.Left+8,Top=work.Top+8,Right=work.Left+8+w,Bottom=work.Top+8+h};
                    SendDpiChange(form.Handle, 0x02E0, (IntPtr)(dpi | dpi << 16), ref r);
                    var header = Child<SetHead>(form);
                    float k = Math.Max(.68f, Math.Min(1f, Math.Min(form.ClientSize.Width/1560f,form.ClientSize.Height/1060f)));
                    float gain = Dpi.UiTextScale(Screen.FromControl(form),dpi);
                    Check(Math.Abs(header.Font.Size - 12 * k * gain) < .1f, "first frame at DPI " + dpi);
                    pump(250);
                    Check(header == Child<SetHead>(form) && !header.IsDisposed, "late DPI rebuild " + dpi);
                }
                form.Hide();
            }
            Console.WriteLine("PASS settings restore and first frames at five simulated monitor DPIs");
        }

        static void PaletteSwitches()
        {
            string saved = File.Exists(AppPaths.Config) ? File.ReadAllText(AppPaths.Config) : "";
            string originalWidget = Config.Theme;
            try
            {
                SetCfg.ReplaceConfig("@theme midnight\r\n@island-enabled off\r\n");
                Theme.Refresh();
                Appearance.Load();
                using (var form = new SettingsForm())
                {
                    form.GoTo("appearance", false);
                    var picker = Child<SetThemePicker>(form);
                    var preview = Child<SetDockPreview>(form);
                    var heading = Child<SetHead>(form);
                    Check(picker != null && preview != null && heading != null, "appearance controls");
                    var input = Child<TextBox>(picker.Parent);
                    Check(input != null, "accent input");
                    foreach (string id in new[]{"mist-day","mist-night","light","glass","invisible","midnight","midnight"})
                    {
                        picker.Preview(VineWidgetTheme.ToWidget(id));
                        picker.Picked(id);
                        Check(!picker.IsDisposed && !preview.IsDisposed && picker.Selected == id && preview.Trial == null,
                            "selection or preview " + id);
                        Check(Theme.Current == id && SetCfg.Get("theme") == id && Config.Theme == VineWidgetTheme.ToWidget(id),
                            "desktop theme " + id);
                        Check(form.BackColor == SetUi.Content && preview.BackColor == SetUi.Content &&
                            heading.ForeColor == SetUi.Text && input.BackColor == SetUi.Card && input.ForeColor == SetUi.Text &&
                            input.Text == "#" + (SetUi.Accent.ToArgb() & 0xffffff).ToString("X6"), "mixed theme " + id);
                        Check(form.Controls.OfType<SetSide>().Single().BackColor == SetUi.Side, "sidebar " + id);
                    }
                    foreach (string mode in new[]{"system","schedule"})
                    {
                        SetCfg.Set("theme", mode, false);
                        Theme.Refresh();
                        form.ApplyTheme(SetUi.ThemeSetting());
                        picker = Child<SetThemePicker>(form);
                        var rows = picker.Parent.Controls.OfType<SetCard>()
                            .SelectMany(card => card.Controls.OfType<SetRow>()).ToList();
                        var choice = (SetPicker)rows.Single(row => row.Label == "主题切换").Widget;
                        var hours = rows.Where(row => row.Label == "日间开始" || row.Label == "夜间开始").ToList();
                        Check(hours.Count == (mode == "schedule" ? 2 : 0), "hour rows");
                        picker.Picked("mist-day");
                        Check(!picker.IsDisposed && choice.Index == 0 && !choice.IsDisposed &&
                            hours.All(row => row.IsDisposed) && Theme.Current == "mist-day", "return to manual " + mode);
                    }
                    form.GoTo("dock", false);
                    Check(Child<SetDockPreview>(form) != null, "standalone settings preview");
                }
            }
            finally
            {
                SetCfg.ReplaceConfig(saved);
                Config.SetTheme(originalWidget);
                Appearance.Load();
                Theme.Refresh();
                SetUi.Apply(SetUi.ThemeSetting());
            }
            Console.WriteLine("PASS six in-place palettes, selection, accent, sidebar, widget preference and repeat click");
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

        static void BackgroundWork()
        {
            var index = new NotificationIndex();
            var first = new NotificationInfo { Id = 91 };
            var rows = new List<NotificationInfo> { first, new NotificationInfo { Id = 90 } };
            index.Commit(rows, DateTime.Now);
            Check(index.Primed && index.Contains(90) && rows.Count == 0, "no replay on startup");
            var second = new NotificationInfo { Id = 92 };
            rows.AddRange(new[]{ first, second, second, first });
            index.Commit(rows, DateTime.Now);
            Check(rows.Count == 1 && rows[0] == second && index.Contains(92), "notification deduplication");
            index.Commit(rows, DateTime.Now);
            Check(rows.Count == 0, "repeat batch");
            DateTime now=DateTime.Now;
            for(int i=0;i<3000;i++)
            {
                rows.Clear();
                rows.Add(new NotificationInfo { Id=1000+i, Time=now });
                index.Commit(rows,now);
                Check(rows.Count==1,"fresh after rotation");
            }
            Check(!index.Contains(91) && index.Contains(3999),"bounded notification index");
            rows.Clear();
            rows.Add(first);
            index.Commit(rows,now);
            Check(rows.Count==0,"expired notification resurfaced");

            Check(Feed.SwallowArrivals(true,true) && !Feed.SwallowArrivals(true,false) &&
                !Feed.SwallowArrivals(false,true),"game suppression");
            Check(typeof(SystemInfo).GetMethod("CleanMemoryMb") != null, "widget memory command by name");

            int reads = 0;
            var read = new TaskCompletionSource<MediaInfo>();
            var panel = new PanelPlayback(delegate { reads++; return read.Task; });
            for (int i=0; i<600; i++) panel.Update(i*100,false);
            Check(reads == 0, "closed panel polled audio");
            int start = int.MaxValue - 150;
            for (int i=0; i<300; i++) panel.Update(unchecked(start+i),true);
            Check(reads == 1 && panel.Current == null, "overlapping media requests");
            read.SetResult(new MediaInfo { Source = "A", Title = "Track", Playing = true });
            Check(panel.Update(unchecked(start+300),true) && panel.Current.Source == "A","first media update");
            panel.Update(unchecked(start+699),true);
            Check(reads == 1, "poll interval wrap");
            read = new TaskCompletionSource<MediaInfo>();
            panel.Update(unchecked(start+700),true);
            Check(reads == 2, "second media request");
            read.SetResult(new MediaInfo { Source = "B", Title = "Track", Playing = true });
            Check(panel.Update(unchecked(start+701),true) && panel.Current.Source == "B","same title changed player");
            read = new TaskCompletionSource<MediaInfo>();
            panel.Update(unchecked(start+1400),true);
            panel.Update(unchecked(start+1401),false);
            read.SetResult(new MediaInfo { Source = "stale" });
            Check(!panel.Update(unchecked(start+1402),false) && panel.Current==null,"closed panel late response");
            read = new TaskCompletionSource<MediaInfo>();
            panel.Update(unchecked(start+1403),true);
            Check(reads == 4 && panel.Current == null,"immediate refresh on reopen");
            read.SetResult(null);
            Check(!panel.Update(unchecked(start+1404),true),"empty panel repaint");
            Console.WriteLine("PASS notification baseline, deduplication, no hidden audio queries, pending reads and reopen");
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
            IslandForm.CheckAppAlerts();Desktop();TimerInputs();DockScanning();GlassBudget();PanelCache();Interaction();IdleChecks();DisplaySwitch();MixedDisplays();BarAndDock();Ui();BackgroundWork();Media();PaletteSwitches();Themes();MissionControl.CheckMemory();MissionControl.CheckLaunchpad();VsyncLifecycle();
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
