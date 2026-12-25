using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VineDock {
    sealed partial class IslandForm {
        int toolPage; // 0 home, 1 shelf, 2 downloads, 3 reminder, 4 focus duration
        readonly List<string> staged=new List<string>();
        int stagedIndex;
        string toolFeedback="";
        DateTime feedbackUntil,nextDownload;
        bool toolDialogOpen;
        DateTime reminderUtc;
        string reminderTitle="";
        bool reminderDue;
        DownloadInfo downloads;
        bool checkingDownloads;

        void ShowTool(int page){
            toolPage=page;toolFeedback="";hoverId="";volumeOpen=false;
            expanded=true;hoverLock=false;lastInside=DateTime.Now;
            if(timer!=null)timer.Interval=15;
            capsNoticeUntil=DateTime.MinValue;
            if(page==2)nextDownload=DateTime.MinValue;
            Redraw();
        }
        void Feedback(string value){
            toolFeedback=value;feedbackUntil=DateTime.UtcNow.AddSeconds(3);Redraw();
        }
        void StageFiles(string[] paths){
            int added=0;bool full=false;
            foreach(var raw in paths){
                if(string.IsNullOrWhiteSpace(raw) || !Path.IsPathRooted(raw))continue;
                string path;
                try{path=Path.GetFullPath(raw);}catch{continue;}
                if(staged.Exists(p=>String.Equals(p,path,StringComparison.OrdinalIgnoreCase)))continue;
                if(staged.Count>=12){full=true;break;}
                staged.Add(path);stagedIndex=staged.Count-1;added++;
            }
            ShowTool(1);
            Feedback(full?"暂存位已满，最多 12 项":added==0?"没有新的路径":"已暂存 "+added+" 项 · 原文件留在原处");
        }
        protected override void OnDragEnter(DragEventArgs e){
            base.OnDragEnter(e);
            if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
            e.Effect=(e.AllowedEffect&DragDropEffects.Link)!=0?DragDropEffects.Link:e.AllowedEffect&DragDropEffects.Copy;
            if(e.Effect!=DragDropEffects.None)ShowTool(1);
        }
        protected override void OnDragOver(DragEventArgs e){
            base.OnDragOver(e);lastInside=DateTime.Now;
        }
        protected override void OnDragDrop(DragEventArgs e){
            base.OnDragDrop(e);
            try{var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null)StageFiles(paths);}
            catch{Feedback("无法读取拖入项");}
        }
        void PickFiles(){
            using(var d=new OpenFileDialog{Title="添加到灵动岛 · 仅暂存路径",Multiselect=true,RestoreDirectory=true,DereferenceLinks=false}){
                toolDialogOpen=true;
                try{if(d.ShowDialog(this)==DialogResult.OK)StageFiles(d.FileNames);}
                finally{toolDialogOpen=false;lastInside=DateTime.Now;}
            }
        }
        void CopySelected(){
            if(staged.Count==0)return;
            var file=staged[stagedIndex];
            try{
                if(!File.Exists(file) && !Directory.Exists(file)){Feedback("原路径已失效，请移除该项");return;}
                var items=new StringCollection();items.Add(file);Clipboard.SetFileDropList(items);
                Feedback("已复制，可在文件夹中粘贴");
            }catch{Feedback("剪贴板暂时不可用");}
        }
        void RemoveSelected(){
            if(staged.Count==0)return;
            staged.RemoveAt(stagedIndex);stagedIndex=Math.Max(0,Math.Min(stagedIndex,staged.Count-1));
            Feedback("已从暂存移除，原文件保留");
        }

        [DllImport("shell32.dll")]static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr path);
        static string DownloadsPath(){
            Guid id=new Guid("374DE290-123F-4565-9164-39C4925E467B");IntPtr ptr=IntPtr.Zero;
            try{if(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out ptr)==0)return Marshal.PtrToStringUni(ptr);}
            finally{if(ptr!=IntPtr.Zero)Marshal.FreeCoTaskMem(ptr);}
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
        }
        sealed class DownloadInfo{
            public DateTime Time;
            public string Folder;
            public int Count;
            public long Bytes,Rate;
            public readonly List<long> Rates=new List<long>();
            public bool Failed;
            public Dictionary<string,long> Sizes=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        }
        static DownloadInfo SampleDownloads(string folder,DownloadInfo previous,DateTime now){
            var info=new DownloadInfo{Time=now,Folder=folder};
            long growth=0;
            try{
                foreach(var f in new DirectoryInfo(folder).EnumerateFiles()){
                    string ext=f.Extension.ToLowerInvariant();
                    if(ext!=".crdownload" && ext!=".part" && ext!=".partial")continue;
                    try{
                        long size=f.Length,before;
                        info.Sizes[f.Name]=size;info.Count++;info.Bytes+=size;
                        if(previous!=null && previous.Sizes.TryGetValue(f.Name,out before))growth+=Math.Max(0,size-before);
                    }catch(IOException){}
                }
                if(previous!=null && now>previous.Time)info.Rate=(long)(growth/(now-previous.Time).TotalSeconds);
            }catch{info.Failed=true;}
            if(previous!=null && previous.Folder==folder && previous.Count>0 && !previous.Failed &&
                (now-previous.Time).TotalSeconds<6)info.Rates.AddRange(previous.Rates);
            info.Rates.Add(info.Rate);
            if(info.Rates.Count>16)info.Rates.RemoveRange(0,info.Rates.Count-16);
            return info;
        }
        void DrawRates(Graphics g,Palette p,int alpha,DownloadInfo d){
            long peak=1;
            foreach(long v in d.Rates)peak=Math.Max(peak,v);
            float t=Motion.Reduced?1:Smooth((float)((DateTime.UtcNow-d.Time).TotalMilliseconds/300));
            for(int i=0;i<16;i++){
                int idx=i+d.Rates.Count-16;
                float amount=idx<0?0:d.Rates[idx]/(float)peak;
                if(i==15)amount*=t;
                float h=3+amount*29;
                var bar=Rect(287+i*6,85-h,3.6f,h);
                using(var b=new SolidBrush(A(amount>0?p.Accent:p.Muted,amount>0?alpha:alpha/3)))g.FillRectangle(b,bar);
            }
        }
        static string BytesText(long bytes){
            double v=bytes;int i=0;
            while(v>=1024 && i<4){i++;v/=1024;}
            return v.ToString("0.#")+" "+new[]{"B","KB","MB","GB","TB"}[i];
        }
        void ToolsTick(DateTime now){
            if(toolFeedback.Length>0 && now>=feedbackUntil){toolFeedback="";if(toolPage>0)Redraw();}
            if(toolPage>0 && !expanded && openT==0 && !toolDialogOpen){toolPage=0;return;}
            if(toolPage==2 && expanded && downloads!=null && downloads.Rate>0 && !Motion.Reduced &&
               (now-downloads.Time).TotalMilliseconds<380)Redraw();
            if(toolPage!=2 || !expanded || checkingDownloads || now<nextDownload || !IsHandleCreated)return;
            nextDownload=now.AddSeconds(2);checkingDownloads=true;
            var prev=downloads;
            Task.Run(delegate{
                DownloadInfo result;
                try{result=SampleDownloads(DownloadsPath(),prev,DateTime.UtcNow);}
                catch{result=new DownloadInfo{Failed=true};}
                try{BeginInvoke((Action)delegate{
                    checkingDownloads=false;downloads=result;if(toolPage==2)Redraw();
                });}catch(InvalidOperationException){}
            });
        }
        const string ReminderKey="island-reminder";
        void SaveReminder(DateTime utc,string title){
            string clean=title.Replace("\r"," ").Replace("\n"," ").Trim();
            if(clean.Length==0)clean="日程提醒";
            string value=utc==DateTime.MinValue?null:utc.Ticks+"|"+clean;
            SetCfg.Set(ReminderKey,value,true);
            if(SetCfg.Get(ReminderKey)!=value){Feedback("提醒未保存");return;}
            pendingNotices.RemoveAll(n=>n.Title=="日程提醒");
            reminderUtc=utc;reminderTitle=clean;reminderDue=false;
            Redraw();
        }
        void CheckReminder(DateTime now){
            string entry=SetCfg.Get(ReminderKey)??"";
            long ticks;int divider=entry.IndexOf('|');
            if(divider<=0 || !long.TryParse(entry.Substring(0,divider),out ticks) || ticks<=0 || ticks>DateTime.MaxValue.Ticks){
                reminderUtc=DateTime.MinValue;reminderDue=false;return;
            }
            var stamp=new DateTime(ticks,DateTimeKind.Utc);
            if(stamp!=reminderUtc)reminderDue=false;
            reminderUtc=stamp;reminderTitle=entry.Substring(divider+1);
            if(now>=stamp && !reminderDue){
                reminderDue=true;
                NotifyState("!","日程提醒",reminderTitle);
                if(expanded && !toolDialogOpen)ShowTool(3);
                Redraw();
            }
        }
        void EditReminder(){
            toolDialogOpen=true;
            try{
                using(var dlg=new Form{Text="VineDock · 日程提醒",StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,
                    MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,TopMost=true,ClientSize=new Size(360,185),AutoScaleMode=AutoScaleMode.Dpi}){
                    var title=new TextBox{Left=18,Top=20,Width=324,MaxLength=36,Text=reminderUtc==DateTime.MinValue?"日程提醒":reminderTitle};
                    var dt=new DateTimePicker{Left=18,Top=60,Width=324,Format=DateTimePickerFormat.Custom,CustomFormat="yyyy年MM月dd日  HH:mm",ShowUpDown=true,
                        Value=reminderUtc>DateTime.UtcNow?reminderUtc.ToLocalTime():DateTime.Now.AddMinutes(30)};
                    var hint=new Label{Left=18,Top=96,Width=324,Height=32,Text="按本地时间提醒，需保持灵动岛运行"};
                    var cancel=new Button{Left=165,Top=139,Width=82,Height=29,Text="取消",DialogResult=DialogResult.Cancel};
                    var ok=new Button{Left=259,Top=139,Width=82,Height=29,Text="保存"};
                    ok.Click+=delegate{
                        var local=dt.Value.Date.AddHours(dt.Value.Hour).AddMinutes(dt.Value.Minute);
                        if(local<=DateTime.Now || TimeZoneInfo.Local.IsInvalidTime(local)){hint.Text="请选择有效的未来时间";return;}
                        SaveReminder(local.ToUniversalTime(),title.Text);dlg.Close();
                    };
                    dlg.Controls.AddRange(new Control[]{title,dt,hint,cancel,ok});dlg.AcceptButton=ok;dlg.CancelButton=cancel;
                    dlg.ShowDialog(this);
                }
            }finally{toolDialogOpen=false;lastInside=DateTime.Now;Redraw();}
        }
        void DrawTools(Graphics g,Palette p,int a){
            if(toolPage==4){DrawCountdownEditor(g,p,a);return;}
            DeskButton(g,p,a,"home","‹ 返回",18,13,71,28,false,delegate{ShowTool(0);});
            string[] labels={"文件暂存","下载","提醒"};
            for(int i=1;i<=3;i++){
                int tab=i;
                DeskButton(g,p,a,"tab"+tab,labels[i-1]+(i==3 && reminderDue?" •":""),99+(i-1)*103,13,96,28,toolPage==i,toolPage==i ? null : (Action)delegate{ShowTool(tab);});
            }
            string title="",detail="";
            if(toolPage==1){
                bool any=staged.Count>0;
                string leaf=any?Path.GetFileName(staged[stagedIndex]):"";
                title=any?(staged.Count>1?(stagedIndex+1)+" / "+staged.Count+"   ":"")+(leaf.Length>0?leaf:staged[stagedIndex]):"把文件拖到灵动岛";
                detail=any?staged[stagedIndex]:"仅在本次运行中暂存路径，最多 12 项";
                if(any){
                    bool multiple=staged.Count>1;
                    DeskButton(g,p,a,"pick","添加",18,103,multiple?88:121,30,false,PickFiles);
                    if(multiple) DeskButton(g,p,a,"next","下一项",115,103,88,30,false,delegate{stagedIndex=(stagedIndex+1)%staged.Count;toolFeedback="";Redraw();});
                    DeskButton(g,p,a,"copy","复制文件",multiple?212:149,103,multiple?90:121,30,true,CopySelected);
                    DeskButton(g,p,a,"unlist","移出暂存",multiple?311:280,103,multiple?90:121,30,false,RemoveSelected);
                }else DeskButton(g,p,a,"pick","选择文件",109,103,201,30,false,PickFiles);
            }else if(toolPage==2){
                var d=downloads;
                title=d==null?"正在读取下载目录":d.Failed?"无法读取下载目录":d.Count==0?"暂无未完成下载":d.Count+" 个临时文件   ·   "+BytesText(d.Bytes);
                if(d!=null && !d.Failed && d.Count>0){
                    DrawRates(g,p,a,d);
                    DeskLabel(g,d.Count+" 个临时文件 · "+BytesText(d.Bytes),Rect(14,46,260,28),15,A(p.Ink,a),true);
                    DeskLabel(g,"文件增长 "+BytesText(d.Rate)+"/s · 每 2 秒采样",Rect(13,73,263,22),10,A(p.Muted,a),false);
                    title="";detail="";
                }else detail="识别 .crdownload、.part 和 .partial 文件";
                if(d!=null && !d.Failed && !string.IsNullOrEmpty(d.Folder)) DeskButton(g,p,a,"downloads","打开下载目录",109,103,201,30,false,delegate{
                    if(downloads!=null && !downloads.Failed)ShellOpen.Open(downloads.Folder);else Feedback("下载目录暂不可用");
                });
            }else{
                bool any=reminderUtc!=DateTime.MinValue;
                title=any?(reminderDue?"已到时间   ":"")+reminderTitle:"安排下一件事";
                detail=any?reminderUtc.ToLocalTime().ToString("yyyy年M月d日  HH:mm"):"快捷提醒或自定义日期、时间和内容";
                if(any){
                    DeskButton(g,p,a,"edit","编辑",55,103,150,30,false,EditReminder);
                    DeskButton(g,p,a,"clear",reminderDue?"完成":"取消提醒",214,103,150,30,true,delegate{SaveReminder(DateTime.MinValue,"");});
                }else{
                    DeskButton(g,p,a,"ten","10 分钟后",18,103,121,30,false,delegate{SaveReminder(DateTime.UtcNow.AddMinutes(10),"日程提醒");});
                    DeskButton(g,p,a,"half","30 分钟后",149,103,121,30,false,delegate{SaveReminder(DateTime.UtcNow.AddMinutes(30),"日程提醒");});
                    DeskButton(g,p,a,"custom","自定义",280,103,121,30,true,EditReminder);
                }
            }
            DeskLabel(g,title,Rect(17,45,385,31),16,A(p.Ink,a),true);
            DeskLabel(g,toolFeedback.Length==0?detail:toolFeedback,Rect(17,74,385,22),10.5f,A(p.Muted,a),false);
        }
    }
}
