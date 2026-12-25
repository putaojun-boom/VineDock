using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VineDock {
    // Manual entries may be reordered. Auto-discovered desktop entries are read-only.
    sealed class ShelfFinder : Form {
        static ShelfFinder active;
        readonly TextBox query=new TextBox();
        readonly ComboBox types=new ComboBox();
        readonly ListBox matches=new ListBox();
        readonly Label total=new Label();
        readonly List<string> paths=new List<string>();
        sealed class FinderButton:Button {
            internal Color Muted;
            protected override void OnPaint(PaintEventArgs e){
                if(Enabled){base.OnPaint(e);return;}
                e.Graphics.Clear(BackColor);
                TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            }
        }
        readonly FinderButton up=new FinderButton(),down=new FinderButton(),undo=new FinderButton();
        readonly Label prompt=new Label();
        readonly int shelf;
        Action redraw;
        bool filtering;
        readonly Color ink,dim,selected;
        static readonly string[] groups={"全部类型","文档","截图","图片","压缩包","设计图纸","音视频","文件夹","其他","PDF","Excel 表格","Word 文档","近 7 天修改","同名文件"};
        internal static int Group(string path){
            string ext=Path.GetExtension(path).ToLowerInvariant();
            int n=VineWidget.DesktopFiles.Classify(Path.GetFileName(path),ext);
            if(n>=0)return n+1;
            if(new[]{".dwg",".dxf",".step",".stp",".psd",".ai",".skp",".sldprt",".sldasm"}.Contains(ext))return 5;
            if(new[]{".mp4",".mov",".mkv",".avi",".wav",".mp3",".flac",".m4a"}.Contains(ext))return 6;
            return Directory.Exists(path)?7:8;
        }
        internal static bool Match(string name,string input){
            return input.Split(new[]{' ','　'},StringSplitOptions.RemoveEmptyEntries)
                .All(word=>QuickSearch.Rank(name,word)<4);
        }
        internal static void Open(int shelf,Action refresh){
            if(active!=null && !active.IsDisposed)active.Close();
            active=new ShelfFinder(shelf);active.redraw=refresh;
            active.Show();active.Activate();active.query.Focus();
        }
        readonly Dictionary<string,int> categories=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        internal ShelfFinder(int shelf){
            Text=shelf==0?"工作收纳框 · 快速查找":"常用文档 · 快速查找";
            this.shelf=shelf;
            var pal=VineWidget.Themes.Get(SetUi.ThemeSetting());
            bool light=pal.Light;
            ink=light?Color.FromArgb(28,39,54):Color.FromArgb(242,246,252);
            dim=light?Color.FromArgb(76,93,112):Color.FromArgb(170,188,207);
            selected=light?Color.FromArgb(205,231,242):Color.FromArgb(43,67,80);
            BackColor=light?Color.FromArgb(246,248,251):Color.FromArgb(24,31,42);
            var fill=light?Color.White:Color.FromArgb(34,43,56);
            ForeColor=ink;Font=Typography.Text(10f);
            FormBorderStyle=FormBorderStyle.SizableToolWindow;ShowInTaskbar=false;KeyPreview=true;TopMost=true;
            StartPosition=FormStartPosition.Manual;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            float k=Math.Max(1f,Math.Min(2f,Font.Height/18f));
            ClientSize=new Size(Math.Min((int)(560*k),area.Width-36),Math.Min((int)(426*k),area.Height-72));
            MinimumSize=new Size(Math.Max(360,Font.Height*17),Math.Max(270,Font.Height*9+90));
            Location=new Point(Math.Max(area.Left,Math.Min(area.Right-Width,Cursor.Position.X-Width/2)),
                Math.Max(area.Top,Math.Min(area.Bottom-Height,Cursor.Position.Y+8)));
            query.AccessibleName="搜索文件名或扩展名";types.AccessibleName="按类别筛选";
            query.BorderStyle=BorderStyle.FixedSingle;types.DropDownStyle=ComboBoxStyle.DropDownList;
            types.Items.AddRange(groups);types.SelectedIndex=0;
            matches.BorderStyle=BorderStyle.None;matches.DrawMode=DrawMode.OwnerDrawFixed;
            matches.ItemHeight=Font.Height*2+16;matches.IntegralHeight=false;
            foreach(Control c in new Control[]{query,types,matches,total}){c.BackColor=fill;c.ForeColor=ink;Controls.Add(c);}
            total.BackColor=BackColor;total.ForeColor=dim;total.TextAlign=ContentAlignment.MiddleLeft;
            foreach(var b in new[]{up,down,undo}){
                b.Muted=dim;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=fill;b.ForeColor=ink;
                b.FlatAppearance.MouseOverBackColor=selected;b.Cursor=Cursors.Hand;Controls.Add(b);
            }
            up.Text="上移";down.Text="下移";undo.Text="撤销";
            up.AccessibleName="上移 Alt+↑";down.AccessibleName="下移 Alt+↓";undo.AccessibleName="撤销收纳操作 Ctrl+Z";
            up.Click+=delegate{ShiftItem(-1);};down.Click+=delegate{ShiftItem(1);};undo.Click+=delegate{Undo();};
            matches.DrawItem+=PaintRow;
            var context=new ContextMenuStrip();
            context.Items.Add("预览文件    空格",null,delegate{PreviewFile();});
            context.Items.Add("添加到工作收纳框",null,delegate{
                var path=matches.SelectedItem as string;
                if(path==null)return;
                ShelfPanel.AddWidgetPaths(0,new[]{path});
                if(redraw!=null)redraw();
                total.Text="已加入工作收纳框，原文件位置不变";
            });
            matches.ContextMenuStrip=context;
            matches.MouseDown+=delegate(object sender,MouseEventArgs e){
                if(e.Button==MouseButtons.Right)matches.SelectedIndex=matches.IndexFromPoint(e.Location);
            };
            FormClosed+=delegate{context.Dispose();};
            matches.SelectedIndexChanged+=delegate{if(!filtering)UpdateActions();};
            query.TextChanged+=delegate{Filter();};types.SelectedIndexChanged+=delegate{Filter();};
            matches.MouseDoubleClick+=delegate(object s,MouseEventArgs e){if(matches.IndexFromPoint(e.Location)>=0)Launch();};
            KeyDown+=delegate(object s,KeyEventArgs e){
                if(types.DroppedDown)return;
                if(e.KeyCode==Keys.Escape)Close();
                else if(e.KeyCode==Keys.Space && matches.Focused)PreviewFile();
                else if(e.Alt && (e.KeyCode==Keys.Up || e.KeyCode==Keys.Down))ShiftItem(e.KeyCode==Keys.Up?-1:1);
                else if(e.Control && e.KeyCode==Keys.Z && (!query.Focused||query.TextLength==0))Undo();
                else if(e.KeyCode==Keys.Enter && !(ActiveControl is Button))Launch();
                else if(query.Focused && matches.Items.Count>0 && (e.KeyCode==Keys.Up||e.KeyCode==Keys.Down))
                    matches.SelectedIndex=Math.Max(0,Math.Min(matches.Items.Count-1,matches.SelectedIndex+(e.KeyCode==Keys.Up?-1:1)));
                else return;
                e.SuppressKeyPress=true;
            };
            Resize+=delegate{Arrange();};Arrange();Reload(null);
            prompt.Text="文件名、拼音首字母或目录";prompt.ForeColor=dim;prompt.BackColor=fill;
            prompt.TextAlign=ContentAlignment.MiddleLeft;prompt.Cursor=Cursors.IBeam;
            prompt.Click+=delegate{query.Focus();};
            Controls.Add(prompt);prompt.BringToFront();
            query.TextChanged+=delegate{prompt.Visible=query.TextLength==0;};
            query.GotFocus+=delegate{prompt.Visible=false;};
            query.LostFocus+=delegate{prompt.Visible=query.TextLength==0;};
            Shown+=delegate{query.Focus();};
            FormClosed+=delegate{if(active==this)active=null;};
        }
        void Arrange(){
            int w=ClientSize.Width,h=ClientSize.Height,t=Math.Max(types.Height,query.Height)+30;
            int filter=Math.Min(w/2,Font.Height*7);
            types.SetBounds(w-filter-16,14,filter,types.Height);
            query.SetBounds(16,14,w-filter-42,query.Height);
            prompt.Bounds=Rectangle.Inflate(query.Bounds,-4,-2);
            int line=Font.Height+14;
            matches.SetBounds(16,t,w-32,Math.Max(40,h-t-2*line-14));
            total.SetBounds(16,matches.Bottom,w-32,line);
            int bw=Math.Min((w-64)/4,Font.Height*4);
            up.SetBounds(16,total.Bottom,bw,line);
            down.SetBounds(up.Right+6,total.Bottom,bw,line);
            undo.SetBounds(w-16-bw*2,total.Bottom,bw*2,line);
        }
        internal static void NotifyChange(string message){
            if(active==null || active.IsDisposed)return;
            active.Reload(active.matches.SelectedItem as string);
            if(message!=null)active.total.Text=message;
        }
        void Reload(string keep){
            paths.Clear();categories.Clear();
            var files=new List<string>(ShelfPanel.WidgetItems(shelf));
            if(shelf==1)for(int i=0;i<VineWidget.DesktopFiles.GroupCount;i++)files.AddRange(VineWidget.DesktopFiles.Get(i));
            foreach(string path in files.Distinct(StringComparer.OrdinalIgnoreCase)){
                paths.Add(path);categories[path]=Group(path);
            }
            duplicates=new HashSet<string>(paths.GroupBy(p=>Path.GetFileName(p),StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1).Select(g=>g.Key),StringComparer.OrdinalIgnoreCase);
            changed.Clear();
            Filter();
            if(keep!=null && matches.Items.Contains(keep))matches.SelectedItem=keep;
        }
        int ManualIndex(){
            if(types.SelectedIndex!=0 || query.TextLength!=0)return -1;
            string path=matches.SelectedItem as string;
            return path==null?-1:ShelfPanel.WidgetItems(shelf).IndexOf(path);
        }
        void UpdateActions(){
            int i=ManualIndex();
            up.Enabled=i>0;down.Enabled=i>=0 && i+1<ShelfPanel.WidgetCount(shelf);
            string label=ShelfPanel.UndoLabel(shelf);
            undo.Enabled=label!=null;undo.Text=label==null?"撤销":"撤销"+label;
            total.Text=matches.Items.Count==0?"没有匹配项，试试其他名称或类型":
                matches.Items.Count+" 项    "+(i>=0?"Alt + ↑↓ 排序    Enter 打开":
                (query.TextLength!=0||types.SelectedIndex!=0?"列表空格预览 · 右键收纳":"Enter 打开 · 空格预览"));
        }
        void ShiftItem(int step){
            int i=ManualIndex();
            if(i<0 || i+step<0 || i+step>=ShelfPanel.WidgetCount(shelf))return;
            var path=(string)matches.SelectedItem;
            ShelfPanel.MoveWidgetItem(shelf,i,shelf,i+step);
            if(ShelfPanel.WidgetItems(shelf)[i+step]!=path)return;
            if(this!=active)Reload(path);
            if(redraw!=null)redraw();
            matches.Focus();
        }
        void Undo(){
            var path=matches.SelectedItem as string;
            if(!ShelfPanel.UndoShelf(shelf))return;
            if(this!=active)Reload(path);
            if(redraw!=null)redraw();
            matches.Focus();
        }
        HashSet<string> duplicates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,DateTime> changed=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
        internal static bool ExtraMatch(int choice,string path,DateTime modified,DateTime now,bool duplicate) {
            string ext=Path.GetExtension(path).ToLowerInvariant();
            switch(choice){
                case 9:return ext==".pdf";
                case 10:return ext==".xls"||ext==".xlsx"||ext==".xlsm"||ext==".csv"||ext==".et";
                case 11:return ext==".doc"||ext==".docx"||ext==".wps"||ext==".rtf";
                case 12:return modified>=now.AddDays(-7) && modified<=now;
                case 13:return duplicate;
                default:return false;
            }
        }
        void PreviewFile(){
            string path=matches.SelectedItem as string;
            if(path==null)return;
            using(var view=new ShelfPreview(path))view.ShowDialog(this);
        }
        void Filter(){
            filtering=true;matches.BeginUpdate();matches.Items.Clear();
            int choice=types.SelectedIndex;
            var now=DateTime.UtcNow;
            IEnumerable<string> pool=paths;
            if(choice==12){
                if(changed.Count==0){
                    foreach(string p in paths)try {changed[p]=File.GetLastWriteTimeUtc(p);} catch{changed[p]=DateTime.MinValue;}
                }
                pool=paths.OrderByDescending(p=>changed[p]);
            }
            foreach(string path in pool) {
                string file=Path.GetFileName(path);
                if((choice==0||choice==categories[path]||(choice>=9 && ExtraMatch(choice,path,choice==12?changed[path]:DateTime.MinValue,now,duplicates.Contains(file)))) &&
                    (Match(file,query.Text)||Match(Path.GetDirectoryName(path)??"",query.Text)))matches.Items.Add(path);
            }
            if(matches.Items.Count>0)matches.SelectedIndex=0;
            matches.EndUpdate();filtering=false;UpdateActions();
        }
        void Launch(){
            string path=matches.SelectedItem as string;
            if(path==null)return;
            if(ShellOpen.Open(path))Close();else total.Text="无法打开，请检查文件位置";
        }
        void PaintRow(object sender,DrawItemEventArgs e){
            if(e.Index<0||e.Index>=matches.Items.Count)return;
            string path=(string)matches.Items[e.Index];
            Rectangle r=e.Bounds;
            using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?selected:matches.BackColor))e.Graphics.FillRectangle(b,r);
            var flags=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
            TextRenderer.DrawText(e.Graphics,Path.GetFileName(path),Font,new Rectangle(12,r.Y+5,r.Width-24,Font.Height+3),ink,flags);
            TextRenderer.DrawText(e.Graphics,groups[categories[path]]+"    "+Path.GetDirectoryName(path),Typography.Caption(),new Rectangle(12,r.Y+Font.Height+7,r.Width-24,Font.Height+3),dim,flags);
        }
    }
}
