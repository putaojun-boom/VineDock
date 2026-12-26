using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace VineDock
{
    internal static class Welcome
    {
        internal static Dictionary<string,string> Choices(int option,bool island,bool widgets)
        {
            if(option<0 || option>2)throw new ArgumentOutOfRangeException("option");
            return new Dictionary<string,string>{
                {"hide-taskbar",option==1?"on":"off"},
                {"island-enabled",option!=2 || island?"on":"off"},
                {"widgets",option!=2 || widgets?null:"off"},
                {"welcome-pending",null}
            };
        }

        internal static void ShowIfNeeded()
        {
            if(!SetCfg.GetBool("welcome-pending",false))return;
            using(var window=new Form())
            using(var font=new Font("Microsoft YaHei UI",10f))
            using(var title=new Font(font.FontFamily,15f,FontStyle.Bold)){
                window.Text="欢迎使用 VineDock";
                window.Font=font;
                window.StartPosition=FormStartPosition.CenterScreen;
                window.MinimizeBox=window.MaximizeBox=false;
                window.FormBorderStyle=FormBorderStyle.FixedDialog;
                window.AutoScaleMode=AutoScaleMode.None;
                window.BackColor=SystemInformation.HighContrast?SystemColors.Window:Color.FromArgb(248,249,251);
                window.ForeColor=SystemColors.WindowText;
                int unit=Math.Max(18,font.Height);
                int width=Math.Min(Screen.PrimaryScreen.WorkingArea.Width-48,unit*26);
                window.ClientSize=new Size(width,Math.Min(Screen.PrimaryScreen.WorkingArea.Height-96,unit*20));
                var stack=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,
                    WrapContents=false,AutoScroll=true,Padding=new Padding(unit)};
                window.Controls.Add(stack);
                Action<Control> add=c=>{
                    c.AutoSize=true;
                    c.MaximumSize=new Size(width-3*unit,0);
                    c.Margin=new Padding(0,0,0,unit/2);
                    c.TabIndex=stack.Controls.Count;
                    stack.Controls.Add(c);
                };
                add(new Label{Text="选择桌面体验",Font=title});
                var keep=new RadioButton{Text="保留 Windows 任务栏，启用灵动岛和小组件",Checked=true};
                var full=new RadioButton{Text="完整体验，运行时隐藏 Windows 任务栏"};
                var custom=new RadioButton{Text="按需启用，保留 Windows 任务栏"};
                add(keep);add(full);add(custom);
                var island=new CheckBox{Text="灵动岛",Enabled=false};
                var cards=new CheckBox{Text="桌面小组件",Enabled=false};
                custom.CheckedChanged+=delegate {island.Enabled=cards.Enabled=custom.Checked;};
                add(island);add(cards);
                add(new Label{Text="三种方式都会启用程序坞。按 Ctrl + Alt + G 切换原生待机，双击托盘图标可恢复。右键托盘图标可完全退出。"});
                var start=new Button{Text="开始使用",DialogResult=DialogResult.OK,Padding=new Padding(unit,3,unit,3)};
                add(start);
                window.AcceptButton=start;
                bool ok=window.ShowDialog()==DialogResult.OK;
                int option=!ok?0:full.Checked?1:custom.Checked?2:0;
                try{SetCfg.StoreOptions(Choices(option,island.Checked,cards.Checked));}
                catch(Exception ex){Program.Log("Welcome save "+ex.GetType().Name);
                    MessageBox.Show("未能保存选择，请在设置中检查任务栏和组件选项。","VineDock");}
            }
        }
    }
}
