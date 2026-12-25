using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;
using VineWidget;

namespace VineDock {
    internal sealed partial class FlashPanel:Form {
        static FlashPanel open;
        internal static void Toggle(){
            if(open!=null && !open.IsDisposed){open.Close();return;}
            if(GameMode.On)return;
            try{
                var form=new FlashPanel();
                open=form;
                form.Show();form.Activate();WinUtil.Focus(form.Handle);
            }catch(Exception ex){Program.Log("Flash open "+ex.GetType().Name);if(open!=null)open.Dispose();open=null;}
        }
        sealed class SearchBox:TextBox {
            internal Color HintColor;
            internal string Hint="搜索窗口、应用、文件或操作";
            protected override void WndProc(ref Message m){
                base.WndProc(ref m);
                if((m.Msg==15 || m.Msg==0x318) && TextLength==0 && !IsDisposed && IsHandleCreated && !composing){
                    using(var g=m.Msg==15?CreateGraphics():Graphics.FromHdc(m.WParam))
                        TextRenderer.DrawText(g,Hint,Font,new Rectangle(2,0,Width-4,Height),HintColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
                }
                if(m.Msg==0x10D){composing=true;Invalidate();}
                if(m.Msg==0x10E){composing=false;Invalidate();}
            }
            internal bool composing;
        }
        readonly SearchBox input=new SearchBox();
        FlashItem partner;
        readonly Timer delay=new Timer{Interval=145};
        readonly Timer guard=new Timer{Interval=300};
        readonly List<FlashItem> local=new List<FlashItem>();
        readonly Dictionary<string,Bitmap> icons=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> failedIcons=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<FlashItem> files=new List<FlashItem>(),rows=new List<FlashItem>();
        bool picking,loading,iconBusy,closed,moved,shown,previewMode,arranging,swapped,demo;
        int category,selected,first,epoch,capacity=6,hot=-1,split=50,docScope,fileActive;
        CancellationTokenSource fileCancel;
        string status="";
        FlashItem Selected {get{return selected>=0 && selected<rows.Count?rows[selected]:null;}}
        int MaxFirst {get{return Math.Max(0,rows.Count-capacity);}}
        internal FlashPanel():this(false){}
        internal FlashPanel(bool demo){
            this.demo=demo;
            previewMode=demo;
            Text="VineDock 闪搜";ShowInTaskbar=false;TopMost=true;
            FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.Manual;KeyPreview=true;DoubleBuffered=true;
            SetStyle(ControlStyles.ResizeRedraw,true);
            var screen=Screen.FromPoint(Cursor.Position);
            var area=screen.WorkingArea;
            Configure(area);
            input.BorderStyle=BorderStyle.None;input.BackColor=BackColor;input.ForeColor=ink;input.HintColor=sub;
            input.Font=new Font("Microsoft YaHei UI",U(19),FontStyle.Regular,GraphicsUnit.Pixel);
            input.AccessibleName="搜索窗口、应用、文件或操作";
            input.MaxLength=100;input.SetBounds(U(60),(U(70)-input.PreferredHeight)/2,Width-U(146),input.PreferredHeight);
            Controls.Add(input);
            input.TextChanged+=delegate{RefreshQuery();};
            delay.Tick+=delegate{delay.Stop();RequestFiles();};
            guard.Tick+=delegate{if(!picking && GameMode.On)Close();};
            if(!demo){
                local.AddRange(FlashSearch.Windows(Win32.GetForegroundWindow()));
                local.AddRange(FlashSearch.Commands());
            }
            RefreshRows(false);
            Shown+=delegate{
                shown=true;input.Focus();
                if(!demo){guard.Start();LoadApps();LoadLocalDocs();LoadIcons();}
            };
            Deactivate+=delegate{if(shown && !picking && !demo && !closed)Close();};
        }
        protected override void Dispose(bool disposing){
            if(disposing && !closed){
                closed=true;epoch++;
                try{if(fileCancel!=null)fileCancel.Cancel();}catch{}
                if(open==this)open=null;
                delay.Dispose();guard.Dispose();
                foreach(var bit in icons.Values)bit.Dispose();
                icons.Clear();
                foreach(var font in fonts.Values)font.Dispose();
                var old=input.Font;input.Font=null;old.Dispose();
            }
            base.Dispose(disposing);
        }
        async void LoadApps(){
            try{
                var apps=await Task.Run(delegate{return FlashSearch.Apps();});
                if(closed || demo)return;
                var pins=new HashSet<string>(LaunchpadPins.Keys(),StringComparer.OrdinalIgnoreCase);
                foreach(var app in apps)app.Favorite=pins.Contains(app.Target);
                local.AddRange(apps);
                RefreshRows(moved);
            }catch(Exception){if(!closed){status="应用列表暂不可用";Invalidate();}}
        }
        // Local shelf and desktop documents are a separate, fast source: they appear even when the
        // system index is slow or unavailable.
        async void LoadLocalDocs(){
            try{
                var docs=await Task.Run(delegate{
                    var list=new List<FlashItem>();
                    list.AddRange(FlashSearch.DocumentsScoped(ShelfPanel.WidgetItems(0),true,false));
                    list.AddRange(FlashSearch.DocumentsScoped(ShelfPanel.WidgetItems(1),false,false));
                    var paths=new List<string>();
                    try{for(int i=0;i<DesktopFiles.GroupCount;i++)paths.AddRange(DesktopFiles.Get(i));}catch{}
                    list.AddRange(FlashSearch.DocumentsScoped(paths,false,false));
                    return list;
                });
                if(closed || demo)return;
                local.AddRange(docs);
                RefreshRows(moved);
            }catch(Exception){}
        }
        void ChangeDocScope(int scope){
            docScope=Math.Max(0,Math.Min(FlashDocs.ScopeNames.Length-1,scope));
            RefreshQuery();input.Focus();
        }
        void RefreshQuery(){
            delay.Stop();epoch++;moved=false;hot=-1;status="";
            try{if(fileCancel!=null)fileCancel.Cancel();}catch{}
            files.Clear();
            loading=!previewMode && FlashSearch.WantsFiles(input.Text,category);
            RefreshRows(false);
            if(loading)delay.Start();
        }
        async void RequestFiles(){
            if(!loading || closed)return;
            if(fileActive>=2){delay.Start();return;}
            int id=epoch;string text=input.Text.Trim();int cat=category;int scope=docScope;
            var cts=new CancellationTokenSource();
            fileCancel=cts;fileActive++;
            var localSnap=local.ToList();
            try{
                var computed=await Task.Run(delegate{
                    var found=Spotlight.SearchFiles(text,cts.Token);
                    cts.Token.ThrowIfCancellationRequested();
                    var items=new List<FlashItem>();
                    var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach(var result in found){
                        cts.Token.ThrowIfCancellationRequested();
                        if(string.IsNullOrWhiteSpace(result.Path) || string.IsNullOrWhiteSpace(result.Name) ||
                            !Path.IsPathRooted(result.Path) || !seen.Add(result.Path))continue;
                        var item=FlashDocs.Document(result.Path,false,true);
                        if(item!=null)items.Add(item);
                    }
                    // Ranking a large candidate set happens on this worker, never on the paint thread.
                    var ranked=FlashSearch.Filter(localSnap.Concat(items),text,cat,scope);
                    return new KeyValuePair<List<FlashItem>,List<FlashItem>>(items,ranked);
                },cts.Token);
                if(closed || id!=epoch || cts.IsCancellationRequested)return;
                files=computed.Key;
                loading=false;
                ApplyRows(computed.Value,moved);
            }catch(OperationCanceledException){}
            catch(Exception){if(!closed && id==epoch){loading=false;status="文件索引暂不可用";Invalidate();}}
            finally{
                if(id==epoch)loading=false;
                fileActive=Math.Max(0,fileActive-1);
                try{cts.Dispose();}catch{}
            }
        }
        void RefreshRows(bool keep){
            var next=FlashSearch.Filter(local.Concat(files),input.Text,category,docScope);
            ApplyRows(next,keep);
        }
        void ApplyRows(List<FlashItem> next,bool keep){
            string key=keep && Selected!=null?Selected.Key:null;
            rows=next;
            if(partner!=null)rows.RemoveAll(x=>x.Kind!=1 || x.Handle==partner.Handle);
            FitRows();
            int at=key==null?0:rows.FindIndex(x=>x.Key==key);
            if(!keep)first=0;
            MoveSelection(Math.Max(0,at),false);
        }
        void MoveSelection(int index,bool byUser){
            if(byUser){moved=true;hot=-1;status="";}
            selected=Math.Max(0,Math.Min(index,rows.Count-1));
            first=Math.Min(MaxFirst,Math.Max(0,Math.Min(selected,Math.Max(first,selected-capacity+1))));
            input.AccessibleDescription=Selected==null?"暂无结果":Selected.Name+"  "+FlashSearch.Names[Selected.Kind];
            Invalidate();LoadIcons();
        }
        async void LoadIcons(){
            if(closed || !shown || previewMode || iconBusy)return;
            iconBusy=true;
            try{
                while(!closed && !GameMode.On && icons.Count<72){
                    var next=rows.Skip(first).Take(capacity).FirstOrDefault(x=>x.Kind<3 && !string.IsNullOrWhiteSpace(x.Target) &&
                        !icons.ContainsKey(x.Target) && !failedIcons.Contains(x.Target));
                    if(next==null)return;
                    string key=next.Target;
                    Bitmap img=await Task.Run(delegate{
                        try{return ShellIcons.Load(key,48);}catch{return null;}
                    });
                    if(closed){if(img!=null)img.Dispose();return;}
                    if(img==null)failedIcons.Add(key);
                    else {icons.Add(key,img);Invalidate();}
                }
            }catch(Exception){ }
            finally{iconBusy=false;}
        }
        void ChangeCategory(int i){
            partner=null;
            swapped=false;split=50;
            category=(i+5)%5;
            input.Hint=category==0?"搜索窗口、应用、文件或操作":"搜索"+FlashSearch.Names[category];
            input.Invalidate();RefreshQuery();input.Focus();
        }
        void Fail(string why){status=why;Invalidate();}
        void PromptSave(){
            if(partner==null || Selected==null || Selected.Kind!=1 || arranging || picking)return;
            if(!FlashWindow.Alive(partner) || !FlashWindow.Alive(Selected)){Fail("窗口已关闭");return;}
            picking=true;
            try{
                Workspace saved=WorkspaceUI.PromptSavePair(this,partner,Selected,split,swapped);
                if(saved!=null){
                    status="已保存工作空间："+saved.Name;
                    WorkspaceUI.ShowToast("已保存工作空间："+saved.Name);
                }
            }catch(Exception ex){
                Program.Log("Workspace save "+ex.GetType().Name);
                Fail("保存组合失败");
            }finally{picking=false;}
            if(!closed){Invalidate();input.Focus();}
        }
        async void ArrangePairAsync(FlashItem right){
            if(arranging || closed || partner==null)return;
            arranging=true;picking=true;status="正在排列…";Invalidate();
            FlashItem left=partner;int useSplit=split;bool useSwapped=swapped;
            try{
                ArrangeResult result=await FlashWindow.ArrangeAsync(left,1,right,true,useSplit,useSwapped);
                if(closed)return;
                arranging=false;picking=false;
                if(!result.Ok){status=result.Message;Invalidate();input.Focus();return;}
                Close();
            }catch(Exception ex){
                if(closed)return;
                arranging=false;picking=false;
                Program.Log("Flash arrange "+ex.GetType().Name);
                Fail("无法排列这两个窗口");input.Focus();
            }
        }
        async void ArrangeSingleAsync(FlashItem item,int mode){
            if(arranging || closed)return;
            arranging=true;picking=true;status="正在排列…";Invalidate();
            try{
                ArrangeResult result=await FlashWindow.ArrangeAsync(item,mode,null,true,split,false);
                if(closed)return;
                arranging=false;picking=false;
                if(!result.Ok){status=result.Message;Invalidate();input.Focus();return;}
                Close();
            }catch(Exception ex){
                if(closed)return;
                arranging=false;picking=false;
                Program.Log("Flash arrange "+ex.GetType().Name);
                Fail("该窗口暂不支持调整大小");input.Focus();
            }
        }
        void Execute(int command){
            if(picking || closed || arranging || GameMode.On)return;
            var item=Selected;
            if(command==7){
                if(!FlashWindow.Undo()){Fail(FlashWindow.ReasonText("nothing"));return;}
                Close();return;
            }
            if(item==null)return;
            if(item.Kind==1){
                if(!FlashWindow.Alive(item)){local.Remove(item);RefreshRows(false);Fail("窗口已关闭");return;}
                if(partner!=null){ArrangePairAsync(item);return;}
                if(command==6){
                    partner=item;category=1;swapped=false;split=50;
                    input.Hint="选择右侧窗口 · Enter 排列 · Ctrl S 保存组合";
                    input.Clear();input.Invalidate();RefreshQuery();input.Focus();return;
                }
                if(command>=1 && command<=3){ArrangeSingleAsync(item,command);return;}
            }
            picking=true;
            try{
                if(item.Kind==1){
                    WinUtil.Focus(item.Handle);
                    Close();return;
                }
                if(item.Kind==3 && command==8){
                    ShelfPanel.AddWidgetPaths(0,new[]{item.Target});
                    if(!ShelfPanel.WidgetItems(0).Contains(item.Target,StringComparer.OrdinalIgnoreCase)){Fail("未能加入收纳框");return;}
                    var board=VineWidget.Program.Board;
                    if(board!=null && !board.IsDisposed)board.Reposition();
                    status="已加入工作收纳框";Invalidate();return;
                }
                if(item.Kind==3 && command==4){
                    using(var viewer=new ShelfPreview(item.Target))viewer.ShowDialog(this);
                    Activate();input.Focus();return;
                }
                if(item.Kind==3 && command==5){
                    Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+item.Target.Replace("\"","")+"\""){UseShellExecute=true});
                }else if(item.Kind==4){
                    if(item.Target.StartsWith("=")){item.Run();Close();return;}
                    Close();item.Run();return;
                }else if(item.Kind==2 && item.Target.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)){
                    if(!Pwa.Launch(item.Target)){Fail("应用未能启动");return;}
                    LaunchpadUsage.Touch(item.Target);
                }else Process.Start(new ProcessStartInfo(item.Target){UseShellExecute=true});
                Close();
            }catch(Exception ex){
                if(!closed)Fail("操作未完成，请检查目标是否可用");
                else MessageBox.Show("操作未完成，"+ex.Message,"闪搜");
            }finally{picking=false;}
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys){
            if(input.composing)return base.ProcessCmdKey(ref msg,keys);
            if(keys==Keys.Escape){if(partner!=null)ChangeCategory(1);else Close();return true;}
            if(partner!=null && keys==(Keys.Control|Keys.S)){PromptSave();return true;}
            if(keys==Keys.Tab || keys==(Keys.Shift|Keys.Tab)){ChangeCategory(category+(keys==Keys.Tab?1:-1));return true;}
            if(keys==Keys.Up || keys==Keys.Down || keys==Keys.PageDown || keys==Keys.PageUp){
                int step=keys==Keys.Up?-1:keys==Keys.Down?1:keys==Keys.PageUp?-capacity:capacity;
                MoveSelection(selected+step,true);return true;
            }
            if(keys==Keys.Enter){Execute(0);return true;}
            if(Selected!=null && Selected.Kind==1 && keys==(Keys.Control|Keys.Enter)){Execute(6);return true;}
            if(keys==(Keys.Control|Keys.Z) && input.Text.Length==0){Execute(7);return true;}
            if(Selected!=null && Selected.Kind==1 && (keys&Keys.Modifiers)==Keys.Control && (int)(keys&Keys.KeyCode)>=(int)Keys.D1 && (int)(keys&Keys.KeyCode)<=(int)Keys.D3){
                Execute((int)(keys&Keys.KeyCode)-(int)Keys.D0);return true;
            }
            if(Selected!=null && Selected.Kind==3){
                if(keys==(Keys.Control|Keys.Enter)){Execute(5);return true;}
                if(keys==(Keys.Control|Keys.D)){Execute(8);return true;}
                if(keys==(Keys.Alt|Keys.P)){Execute(4);return true;}
            }
            return base.ProcessCmdKey(ref msg,keys);
        }
    }
}