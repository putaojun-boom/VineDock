using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using VineWidget;

namespace VineDock
{
    sealed class ThemeStudio:Form
    {
        readonly ComboBox scheme=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
        readonly PictureBox canvas=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.StretchImage};
        readonly TrackBar density=new TrackBar(),radius=new TrackBar();
        readonly Label densityLabel=new Label(),radiusLabel=new Label();
        readonly Button colorButton=new Button();
        readonly CheckBox useDesktop=new CheckBox{Text="当前桌面预览（只读壁纸与布局，不截取窗口）",Checked=true,AutoSize=false};
        Color accent;
        bool colorEdited;
        Bitmap wallpaper, desktopWallpaper;
        string wallpaperId, desktopWallpaperKey;
        ThemePreviewLayout layout;
        public ThemeStudio(){
            Text="VineDock  ·  主题编辑器";
            StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;MaximizeBox=false;
            Font=Typography.Text(10f);
            var current=Themes.Get(VineWidgetTheme.CurrentWidgetTheme());
            BackColor=Color.FromArgb(255,current.Window);ForeColor=current.Text;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            int u=Font.Height;
            ClientSize=new Size(Math.Min(area.Width-70,Math.Max(560,u*32)),Math.Min(area.Height-90,Math.Max(456,u*26)));
            MinimumSize=new Size(460,430);
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=6,Padding=new Padding(16)};
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,34));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,66));
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,Math.Max(28,u*1.8f)));
            for(int i=0;i<4;i++)root.RowStyles.Add(new RowStyle(SizeType.Absolute,Math.Max(42,u*2.5f)));
            Controls.Add(root);root.Controls.Add(canvas,0,0);root.SetColumnSpan(canvas,2);
            useDesktop.Dock=DockStyle.Fill;useDesktop.TextAlign=ContentAlignment.MiddleLeft;useDesktop.BackColor=BackColor;useDesktop.ForeColor=current.Text;
            root.Controls.Add(useDesktop,0,1);root.SetColumnSpan(useDesktop,2);
            useDesktop.CheckedChanged+=delegate{layout=null;desktopWallpaper=null;desktopWallpaperKey=null;Preview();};
            scheme.Items.AddRange(Themes.All.Select(p=>p.Name).ToArray());
            scheme.SelectedIndex=Math.Max(0,Array.FindIndex(Themes.All,x=>x.Id==current.Id));
            scheme.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            scheme.AccessibleName="应用后使用手动主题";
            colorButton.FlatStyle=FlatStyle.Flat;colorButton.Dock=DockStyle.Fill;colorButton.Margin=new Padding(10,6,3,6);
            root.Controls.Add(scheme,0,2);root.Controls.Add(colorButton,1,2);
            SetupSlider(density,densityLabel,root,3,40,160,Appearance.Read("density",100,40,160),"玻璃浓度");
            SetupSlider(radius,radiusLabel,root,4,10,50,Appearance.Read("dock-round",25,10,50),"程序坞圆角");
            accent=SetUi.Accent;
            string original=SetCfg.Get("theme-color");
            bool manual=!string.IsNullOrWhiteSpace(original) && original!="-1" && !SetCfg.GetBool("auto-accent",false);
            scheme.SelectedIndexChanged+=delegate{
                if(!colorEdited && !manual && !SetCfg.GetBool("auto-accent",false))accent=Themes.All[scheme.SelectedIndex].Accent;
                Preview();
            };
            colorButton.Click+=delegate{
                using(var picker=new ColorDialog{Color=accent,FullOpen=true}){
                    if(picker.ShowDialog(this)==DialogResult.OK){accent=picker.Color;colorEdited=true;Preview();}
                }
            };
            var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat};
            var apply=new Button{Text="应用手动主题",Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat};
            root.Controls.Add(cancel,0,5);root.Controls.Add(apply,1,5);CancelButton=cancel;
            apply.Click+=delegate{
                try{
                    var data=new Dictionary<string,string>{{"theme",VineWidgetTheme.ToDock(Themes.All[scheme.SelectedIndex].Id)},
                        {"density",density.Value.ToString()},{"dock-round",radius.Value.ToString()}};
                    if(colorEdited){data["theme-color"]=(accent.ToArgb()&0xffffff).ToString();data["auto-accent"]="off";}
                    SetCfg.StoreOptions(data);DialogResult=DialogResult.OK;
                } catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
            };
            canvas.Resize+=delegate{if(IsHandleCreated)Preview();};
            Shown+=delegate{Preview();};
        }
        void SetupSlider(TrackBar slider,Label label,TableLayoutPanel root,int row,int lo,int hi,int value,string name){
            slider.Minimum=lo;slider.Maximum=hi;slider.Value=value;slider.TickStyle=TickStyle.None;slider.SmallChange=1;
            slider.AccessibleName=name;slider.Dock=DockStyle.Fill;slider.BackColor=BackColor;
            label.Dock=DockStyle.Fill;label.TextAlign=ContentAlignment.MiddleLeft;
            root.Controls.Add(label,0,row);root.Controls.Add(slider,1,row);
            slider.ValueChanged+=delegate{Preview();};
        }
        void Preview(){
            int w=canvas.Width,h=canvas.Height;
            if(w<50 || h<50 || scheme.SelectedIndex<0)return;
            var theme=Themes.All[scheme.SelectedIndex];
            colorButton.Text="强调色    #"+(accent.ToArgb()&0xffffff).ToString("X6");
            colorButton.BackColor=accent;colorButton.ForeColor=accent.GetBrightness()>.6f?Color.Black:Color.White;
            densityLabel.Text="玻璃浓度   "+density.Value+"%";
            radiusLabel.Text="程序坞圆角   "+radius.Value+"%";
            Bitmap frame;
            if(useDesktop.Checked){
                if(layout==null)layout=ThemePreviewLayout.Capture();
                string key=w+"x"+h+"|"+layout.WallpaperPath+"|"+layout.WallpaperMode;
                if(desktopWallpaper==null || desktopWallpaperKey!=key){
                    if(desktopWallpaper!=null)desktopWallpaper.Dispose();
                    desktopWallpaper=ThemePreviewRenderer.LoadWallpaper(layout,w,h);
                    desktopWallpaperKey=key;
                }
                var spec=new ThemePreviewSpec{ThemeId=theme.Id,Density=density.Value,DockRound=radius.Value,Accent=accent,
                    ScalePercent=100,UseCurrentDesktop=true,Layout=layout};
                frame=ThemePreviewRenderer.Render(theme,spec,desktopWallpaper,w,h);
            }else{
                // Schematic fallback still uses the same renderer, icon ladder, cards and island geometry.
                if(wallpaper==null || wallpaper.Size!=canvas.Size || wallpaperId!=theme.Id){
                    if(wallpaper!=null)wallpaper.Dispose();
                    wallpaper=LakeScene.Render(theme,w,h);
                    wallpaperId=theme.Id;
                }
                var schematic=new ThemePreviewLayout{TopBar=true,Island=true,Clock=true,Calendar=true,ShelfWork=true,ShelfDocs=true,
                    WorkCount=4,DocsCount=3,WallpaperMode="2"};
                var spec=new ThemePreviewSpec{ThemeId=theme.Id,Density=density.Value,DockRound=radius.Value,Accent=accent,
                    ScalePercent=100,UseCurrentDesktop=false,Layout=schematic};
                frame=ThemePreviewRenderer.Render(theme,spec,wallpaper,w,h);
            }
            var old=canvas.Image;canvas.Image=frame;if(old!=null)old.Dispose();
        }
        protected override void Dispose(bool disposing){
            if(disposing){if(canvas.Image!=null){canvas.Image.Dispose();canvas.Image=null;}if(wallpaper!=null){wallpaper.Dispose();wallpaper=null;}if(desktopWallpaper!=null){desktopWallpaper.Dispose();desktopWallpaper=null;}}
            base.Dispose(disposing);
        }
    }
}