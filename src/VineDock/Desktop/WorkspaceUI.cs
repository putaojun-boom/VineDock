using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VineDock {
    internal sealed class SaveLayoutChoice {
        internal int Slot;
        internal string Text;
        public override string ToString(){return Text;}
    }

    internal sealed class SaveWindowChoice {
        internal FlashItem Item;
        internal string Text;
        public override string ToString(){return Text;}
    }

    internal sealed class WorkspaceRestorePlan {
        internal FlashItem Left,Right;
        internal Rectangle WorkArea;
        internal bool MonitorFallback;
        internal bool RestoreLayout;
    }

    internal static class WorkspaceUI {
        static readonly Color Page=Color.FromArgb(246,247,249);
        static readonly Color Ink=Color.FromArgb(28,36,48);
        static readonly Color Muted=Color.FromArgb(100,112,128);
        static readonly Color Accent=Color.FromArgb(10,132,255);
        static readonly Color Warn=Color.FromArgb(168,96,0);

        static Font UiFont(float px){
            return new Font("Microsoft YaHei UI",px,FontStyle.Regular,GraphicsUnit.Pixel);
        }

        static Form Dialog(string title,int width,int height){
            return new Form{
                Text=title,ClientSize=new Size(width,height),BackColor=Page,ForeColor=Ink,
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,
                ShowInTaskbar=false,StartPosition=FormStartPosition.CenterScreen,TopMost=true,
                AutoScaleMode=AutoScaleMode.Dpi,Font=UiFont(13)
            };
        }

        static Label Caption(string text,int x,int y,int w,int h,Color color,bool bold){
            return new Label{
                Text=text,Location=new Point(x,y),Size=new Size(w,h),ForeColor=color,BackColor=Color.Transparent,
                AutoEllipsis=true,Font=new Font("Microsoft YaHei UI",bold?13f:12f,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)
            };
        }

        static Button Primary(string text){
            var b=new Button{Text=text,AutoSize=false,Size=new Size(92,32),FlatStyle=FlatStyle.Flat,BackColor=Accent,ForeColor=Color.White,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;
            return b;
        }

        static Button Secondary(string text){
            var b=new Button{Text=text,AutoSize=false,Size=new Size(80,32),FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Ink,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderColor=Color.FromArgb(210,216,224);
            b.FlatAppearance.BorderSize=1;
            return b;
        }

        static string SplitLabel(int split){
            return split==60?"60 / 40":split==70?"70 / 30":"50 / 50";
        }

        static string ItemLabel(FlashItem item){
            if(item==null)return "不恢复";
            string app=!string.IsNullOrEmpty(item.Alias)?item.Alias:WorkspaceStore.AppKey(item);
            return item.Name+(string.IsNullOrEmpty(app)?"":"  ·  "+app);
        }

        internal static void ShowToast(string text){
            if(string.IsNullOrEmpty(text))return;
            DockForm dock=DockForm.Instance;
            if(dock!=null && !dock.IsDisposed && dock.IsHandleCreated){
                try{
                    if(dock.InvokeRequired)dock.BeginInvoke((Action)delegate{dock.ShowActionToast(text);});
                    else dock.ShowActionToast(text);
                    return;
                }catch(Exception){}
            }
            try{
                var toast=new Form{
                    FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,TopMost=true,
                    StartPosition=FormStartPosition.Manual,BackColor=Color.FromArgb(35,42,54),ForeColor=Color.White,
                    ClientSize=new Size(Math.Min(520,Math.Max(260,text.Length*15+44)),48),Font=UiFont(13)
                };
                var label=new Label{Text=text,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Color.White,BackColor=Color.Transparent,AutoEllipsis=true};
                toast.Controls.Add(label);
                var area=Screen.PrimaryScreen.WorkingArea;
                toast.Location=new Point(area.Left+(area.Width-toast.Width)/2,area.Bottom-toast.Height-36);
                var timer=new Timer{Interval=2600};
                timer.Tick+=delegate{timer.Stop();timer.Dispose();toast.Close();};
                toast.Shown+=delegate{timer.Start();};
                toast.Show();
            }catch(Exception){}
        }

        // Pair preview save: effective left/right already include swap state.
        internal static Workspace PromptSavePair(IWin32Window owner,FlashItem left,FlashItem right,int split,bool swapped){
            if(left==null || right==null)return null;
            if(swapped){FlashItem t=left;left=right;right=t;}
            using(var dialog=new SaveDialog(left,right,null,split)){
                if(dialog.ShowDialog(owner)==DialogResult.OK)return dialog.Saved;
            }
            return null;
        }

        internal static void SaveFromDesktop(IWin32Window owner){
            List<FlashItem> windows=FlashSearch.Windows(Win32.GetForegroundWindow());
            if(windows==null || windows.Count<2){
                ShowToast("当前没有足够的可见窗口来保存组合");
                return;
            }
            using(var dialog=new SaveDialog(null,null,windows,50)){
                if(dialog.ShowDialog(owner)==DialogResult.OK && dialog.Saved!=null)
                    ShowToast("已保存工作空间："+dialog.Saved.Name);
            }
        }

        internal static void Run(IWin32Window owner,Workspace ws){
            if(ws==null)return;
            if(GameMode.On){ShowToast("游戏模式中，未调整窗口");return;}
            List<FlashItem> windows=FlashSearch.Windows(Win32.GetForegroundWindow());
            var info=WorkspaceStore.Inspect(ws,windows);
            using(var dialog=new RestoreDialog(ws,info,windows)){
                if(dialog.ShowDialog(owner)!=DialogResult.OK || dialog.Plan==null)return;
                ExecuteRestore(ws,dialog.Plan);
            }
        }

        static async void ExecuteRestore(Workspace ws,WorkspaceRestorePlan plan){
            WorkspaceRestoreResult result=await WorkspaceStore.RestoreAsync(
                ws,plan.Left,plan.Right,plan.WorkArea,plan.MonitorFallback,plan.RestoreLayout);
            ShowToast(result.Message);
        }

        internal static void ImportInteractive(IWin32Window owner){
            using(var pick=new OpenFileDialog()){
                pick.Title="导入工作空间";
                pick.Filter="VineDock 工作空间 (*.txt)|*.txt";
                if(pick.ShowDialog(owner)!=DialogResult.OK)return;
                string text;
                try{
                    var info=new FileInfo(pick.FileName);
                    if(info.Length>512*1024){ShowToast("导入文件过大");return;}
                    text=File.ReadAllText(pick.FileName,new System.Text.UTF8Encoding(false,true));
                }catch(Exception){ShowToast("无法读取导入文件");return;}
                string error;
                List<Workspace> incoming=WorkspaceStore.ValidateImport(text,out error);
                if(incoming==null){ShowToast(error??"导入文件无效");return;}
                if(incoming.Count==0){ShowToast("导入文件中没有工作空间");return;}
                var lines=new List<string>();
                for(int i=0;i<incoming.Count;i++)lines.Add("· "+incoming[i].Name+"（"+SplitLabel(incoming[i].Split)+"）");
                string summary="将导入 "+incoming.Count+" 个工作空间（同名项会被替换，仅保存布局比例、应用标识和显示器偏好，不会启动或执行任何内容）：\r\n\r\n"+string.Join("\r\n",lines.ToArray());
                if(MessageBox.Show(summary,"导入工作空间预览",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
                string applyError;
                if(!WorkspaceStore.ApplyImport(incoming,out applyError))ShowToast(applyError??"导入失败");
                else ShowToast("已导入 "+incoming.Count+" 个工作空间");
            }
        }

        sealed class SplitPreview : Control {
            internal string LeftText="";
            internal string RightText="";
            internal int Split=50;
            internal SplitPreview(){
                DoubleBuffered=true;BackColor=Color.White;
            }
            protected override void OnPaint(PaintEventArgs e){
                base.OnPaint(e);
                var g=e.Graphics;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var border=new Pen(Color.FromArgb(218,224,232)))
                    g.DrawRectangle(border,0,0,Width-1,Height-1);
                int left=(int)Math.Floor(Width*Split/100.0);
                var leftRect=new Rectangle(4,4,Math.Max(1,left-8),Height-8);
                var rightRect=new Rectangle(left,4,Math.Max(1,Width-left-8),Height-8);
                using(var a=new SolidBrush(Color.FromArgb(222,238,255)))
                using(var b=new SolidBrush(Color.FromArgb(241,243,246)))
                {
                    g.FillRectangle(a,leftRect);
                    g.FillRectangle(b,rightRect);
                }
                var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g,LeftText,Font,leftRect,Ink,flags);
                TextRenderer.DrawText(g,RightText,Font,rightRect,Muted,flags);
            }
        }

        sealed class SaveDialog : Form {
            internal Workspace Saved;
            readonly FlashItem fixedLeft,fixedRight;
            readonly TextBox nameBox=new TextBox();
            readonly ComboBox leftCombo=new ComboBox(),rightCombo=new ComboBox(),splitCombo=new ComboBox(),layoutCombo=new ComboBox();
            readonly Label error=new Label();
            readonly List<FlashItem> windows;
            internal SaveDialog(FlashItem left,FlashItem right,List<FlashItem> all,int split){
                fixedLeft=left;fixedRight=right;windows=all??new List<FlashItem>();
                Text="保存当前组合";ClientSize=new Size(480,fixedLeft!=null?292:352);BackColor=Page;ForeColor=Ink;
                FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
                StartPosition=FormStartPosition.CenterScreen;TopMost=true;AutoScaleMode=AutoScaleMode.Dpi;Font=UiFont(13);
                Controls.Add(Caption("保存当前组合",22,18,430,26,Ink,true));
                Controls.Add(Caption("只保存窗口布局比例、应用标识与显示器偏好；不会保存标题、路径或启动应用。",22,48,436,22,Muted,false));
                int y=80;
                Controls.Add(Caption("名称",22,y,80,24,Ink,false));
                nameBox.SetBounds(108,y-2,344,26);nameBox.MaxLength=WorkspaceStore.MaxNameLength;
                var existing=WorkspaceStore.Load();
                nameBox.Text="工作空间 "+(existing.Count+1);
                Controls.Add(nameBox);y+=40;
                if(fixedLeft!=null){
                    Controls.Add(Caption("左侧窗口",22,y,80,24,Muted,false));
                    Controls.Add(Caption(ItemLabel(fixedLeft),108,y-2,344,26,Ink,true));y+=34;
                    Controls.Add(Caption("右侧窗口",22,y,80,24,Muted,false));
                    Controls.Add(Caption(ItemLabel(fixedRight),108,y-2,344,26,Ink,true));y+=36;
                }else{
                    Controls.Add(Caption("左侧窗口",22,y,80,24,Muted,false));
                    leftCombo.DropDownStyle=ComboBoxStyle.DropDownList;leftCombo.SetBounds(108,y-2,344,26);
                    Controls.Add(leftCombo);y+=36;
                    Controls.Add(Caption("右侧窗口",22,y,80,24,Muted,false));
                    rightCombo.DropDownStyle=ComboBoxStyle.DropDownList;rightCombo.SetBounds(108,y-2,344,26);
                    Controls.Add(rightCombo);y+=36;
                    foreach(var item in windows){
                        leftCombo.Items.Add(new SaveWindowChoice{Item=item,Text=ItemLabel(item)});
                        rightCombo.Items.Add(new SaveWindowChoice{Item=item,Text=ItemLabel(item)});
                    }
                    if(leftCombo.Items.Count>0)leftCombo.SelectedIndex=0;
                    if(rightCombo.Items.Count>1)rightCombo.SelectedIndex=1;
                }
                Controls.Add(Caption("分屏比例",22,y,80,24,Muted,false));
                splitCombo.DropDownStyle=ComboBoxStyle.DropDownList;splitCombo.SetBounds(108,y-2,150,26);
                splitCombo.Items.AddRange(new object[]{"50 / 50（各半）","60 / 40","70 / 30"});
                splitCombo.SelectedIndex=split==60?1:split==70?2:0;
                Controls.Add(splitCombo);
                Controls.Add(Caption("组件布局",272,y,72,24,Muted,false));
                layoutCombo.DropDownStyle=ComboBoxStyle.DropDownList;layoutCombo.SetBounds(348,y-2,104,26);
                layoutCombo.Items.Add(new SaveLayoutChoice{Slot=-1,Text="不关联"});
                for(int slot=0;slot<3;slot++){
                    if(!VineWidget.Config.HasLayout(slot))continue;
                    layoutCombo.Items.Add(new SaveLayoutChoice{Slot=slot,Text="布局 "+(slot+1)});
                }
                layoutCombo.SelectedIndex=0;Controls.Add(layoutCombo);y+=40;
                error.SetBounds(22,y,436,22);error.ForeColor=Warn;error.AutoEllipsis=true;Controls.Add(error);
                var cancel=Secondary("取消");cancel.SetBounds(280,ClientSize.Height-46,80,32);cancel.DialogResult=DialogResult.Cancel;
                var ok=Primary("保存");ok.SetBounds(368,ClientSize.Height-46,92,32);
                ok.Click+=delegate{AcceptSave();};
                Controls.Add(cancel);Controls.Add(ok);AcceptButton=ok;CancelButton=cancel;
            }
            void AcceptSave(){
                FlashItem left=fixedLeft,right=fixedRight;
                if(left==null && leftCombo.SelectedItem!=null)left=((SaveWindowChoice)leftCombo.SelectedItem).Item;
                if(right==null && rightCombo.SelectedItem!=null)right=((SaveWindowChoice)rightCombo.SelectedItem).Item;
                if(left==null || right==null){error.Text="请选择左右两个窗口。";return;}
                if(left.Handle==right.Handle){error.Text="左右不能选择同一个窗口。";return;}
                int split=splitCombo.SelectedIndex==1?60:splitCombo.SelectedIndex==2?70:50;
                int slot=layoutCombo.SelectedItem==null?-1:((SaveLayoutChoice)layoutCombo.SelectedItem).Slot;
                string monitor="";
                try{monitor=Screen.FromHandle(left.Handle).DeviceName;}catch(Exception){}
                try{
                    Saved=WorkspaceStore.SaveWorkspace(nameBox.Text,split,slot,monitor,WorkspaceStore.AppKey(left),WorkspaceStore.AppKey(right));
                    DialogResult=DialogResult.OK;Close();
                }catch(Exception ex){
                    error.Text=ex.Message;
                }
            }
        }

        sealed class RestoreDialog : Form {
            internal WorkspaceRestorePlan Plan;
            readonly Workspace ws;
            readonly FlashItem[] candidatesLeft=new FlashItem[0],candidatesRight=new FlashItem[0];
            readonly ComboBox leftCombo=new ComboBox(),rightCombo=new ComboBox();
            readonly CheckBox layoutCheck=new CheckBox();
            readonly SplitPreview preview=new SplitPreview();
            readonly Label error=new Label();
            readonly Rectangle workArea;
            readonly bool fallback;
            internal RestoreDialog(Workspace workspace,WorkspacePreviewInfo info,List<FlashItem> windows){
                ws=workspace;workArea=info.WorkArea;fallback=info.MonitorFallback;
                Text="恢复工作空间 · "+ws.Name;ClientSize=new Size(520,430);BackColor=Page;ForeColor=Ink;
                FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
                StartPosition=FormStartPosition.CenterScreen;TopMost=true;AutoScaleMode=AutoScaleMode.Dpi;Font=UiFont(13);
                Controls.Add(Caption("恢复工作空间 · "+ws.Name,22,18,476,26,Ink,true));
                string monitorText;
                if(fallback)monitorText="原显示器 "+(string.IsNullOrEmpty(ws.Monitor)?"未知":ws.Monitor)+" 不可用，将回退到可用工作区（原方案保留）";
                else monitorText="显示器 "+info.MonitorName+" · 工作区 "+workArea.Width+"×"+workArea.Height;
                Controls.Add(Caption("分屏 "+SplitLabel(ws.Split)+" · "+monitorText,22,48,476,22,fallback?Warn:Muted,false));
                preview.SetBounds(22,78,476,64);preview.Split=ws.Split;Controls.Add(preview);
                var all=windows??new List<FlashItem>();
                var usedLeft=new HashSet<IntPtr>();
                for(int i=0;i<info.LeftCandidates.Count;i++)usedLeft.Add(info.LeftCandidates[i].Handle);
                var usedRight=new HashSet<IntPtr>();
                for(int i=0;i<info.RightCandidates.Count;i++)usedRight.Add(info.RightCandidates[i].Handle);
                Controls.Add(Caption("左侧窗口  ·  "+ws.App1,22,158,476,22,Muted,false));
                leftCombo.DropDownStyle=ComboBoxStyle.DropDownList;leftCombo.SetBounds(22,182,476,26);Controls.Add(leftCombo);
                Controls.Add(Caption("右侧窗口  ·  "+ws.App2,22,218,476,22,Muted,false));
                rightCombo.DropDownStyle=ComboBoxStyle.DropDownList;rightCombo.SetBounds(22,242,476,26);Controls.Add(rightCombo);
                FillChoices(leftCombo,info.LeftCandidates,info.RightCandidates,all,"left");
                FillChoices(rightCombo,info.RightCandidates,info.LeftCandidates,all,"right");
                int y=282;
                if(ws.LayoutSlot>=0 && VineWidget.Config.HasLayout(ws.LayoutSlot)){
                    layoutCheck.Text="同时恢复关联组件布局（布局 "+(ws.LayoutSlot+1)+"）";
                    layoutCheck.Checked=true;layoutCheck.SetBounds(22,y,476,24);layoutCheck.BackColor=Color.Transparent;Controls.Add(layoutCheck);y+=30;
                }else{
                    layoutCheck.Visible=false;
                }
                error.SetBounds(22,y,476,22);error.ForeColor=Warn;error.AutoEllipsis=true;Controls.Add(error);
                var cancel=Secondary("取消");cancel.SetBounds(310,ClientSize.Height-46,80,32);cancel.DialogResult=DialogResult.Cancel;
                var ok=Primary("恢复");ok.SetBounds(406,ClientSize.Height-46,92,32);
                ok.Click+=delegate{AcceptRestore();};
                Controls.Add(cancel);Controls.Add(ok);AcceptButton=ok;CancelButton=cancel;
                leftCombo.SelectedIndexChanged+=delegate{RefreshPreview();};
                rightCombo.SelectedIndexChanged+=delegate{RefreshPreview();};
                RefreshPreview();
            }
            void FillChoices(ComboBox combo,List<FlashItem> matches,List<FlashItem> otherMatches,List<FlashItem> all,string side){
                var seen=new HashSet<IntPtr>();
                var items=new List<SaveWindowChoice>();
                for(int i=0;i<matches.Count;i++){
                    if(!seen.Add(matches[i].Handle))continue;
                    items.Add(new SaveWindowChoice{Item=matches[i],Text="匹配："+ItemLabel(matches[i])});
                }
                if(items.Count==0)items.Add(new SaveWindowChoice{Item=null,Text="不恢复（窗口已关闭）"});
                else items.Add(new SaveWindowChoice{Item=null,Text="不恢复此窗口（仅恢复另一窗口）"});
                for(int i=0;i<all.Count;i++){
                    FlashItem item=all[i];
                    if(item==null || item.Kind!=1 || seen.Contains(item.Handle))continue;
                    items.Add(new SaveWindowChoice{Item=item,Text="选择替代窗口："+ItemLabel(item)});
                }
                for(int i=0;i<items.Count;i++)combo.Items.Add(items[i]);
                if(items.Count>0)combo.SelectedIndex=0;
            }
            FlashItem Chosen(ComboBox combo){
                if(combo.SelectedItem==null)return null;
                return ((SaveWindowChoice)combo.SelectedItem).Item;
            }
            void RefreshPreview(){
                FlashItem left=Chosen(leftCombo),right=Chosen(rightCombo);
                preview.LeftText=left==null?"不恢复":ItemLabel(left);
                preview.RightText=right==null?"不恢复":ItemLabel(right);
                preview.Invalidate();
            }
            void AcceptRestore(){
                FlashItem left=Chosen(leftCombo),right=Chosen(rightCombo);
                if(left==null && right==null){error.Text="至少选择一个要恢复的窗口。";return;}
                if(left!=null && right!=null && left.Handle==right.Handle){error.Text="左右不能选择同一个窗口。";return;}
                if(left!=null && !FlashWindow.Alive(left)){error.Text="左侧窗口已关闭，请重新选择。";return;}
                if(right!=null && !FlashWindow.Alive(right)){error.Text="右侧窗口已关闭，请重新选择。";return;}
                Plan=new WorkspaceRestorePlan{
                    Left=left,Right=right,WorkArea=workArea,MonitorFallback=fallback,
                    RestoreLayout=layoutCheck.Visible && layoutCheck.Checked
                };
                DialogResult=DialogResult.OK;Close();
            }
        }
    }
}