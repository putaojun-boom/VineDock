using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace VineDock
{
    sealed partial class DockForm
    {
        const string GroupKey="dock-bundles";
        static readonly string[] BundleLabels={"工作","游戏","常用","工具"};
        static string GroupTitle(int id)
        {
            string label=SetCfg.Get("bundle-name-"+id);
            return string.IsNullOrWhiteSpace(label)?BundleLabels[id]:label;
        }
        static int ChooseDropGroup(Dictionary<string,int> map,string target)
        {
            int id;
            if(map.TryGetValue(target,out id))return id;
            for(int i=0;i<BundleLabels.Length;i++)if(!map.ContainsValue(i))return i;
            return -1;
        }
        Item BundleUnderPointer(Item origin,Point pos)
        {
            if(origin==null || !CanBundle(origin) || (Control.ModifierKeys&Keys.Shift)==0)return null;
            return items.FirstOrDefault(it=>it!=origin && (CanBundle(it)||it.Kind==Kind.Bundle) && it.Rect.Contains(pos));
        }
        bool TryBundleDrop(Item moved)
        {
            var dest=BundleUnderPointer(moved,PointToClient(Cursor.Position));
            if(dest==null)return false;
            var groups=DecodeBundles(SetCfg.Get(GroupKey));
            string target=dest.Kind==Kind.Bundle?dest.Members[0].Target:dest.Target;
            int id=ChooseDropGroup(groups,target);
            if(id<0) {
                RebuildItems();
                ShowActionToast("四个分组已使用，请拖入已有分组");
                return true;
            }
            groups[target]=groups[moved.Target]=id;
            StoreBundles(groups);
            ShowActionToast("已加入 "+GroupTitle(id));
            return true;
        }
        void NameBundle(Item group)
        {
            int id;
            if(!DecodeBundles(SetCfg.Get(GroupKey)).TryGetValue(group.Members[0].Target,out id))return;
            var result=RenameBox.Show(GroupTitle(id),true);
            if(result==null)return;
            string name=(result.Text??"").Trim();
            if(!result.Reset && (name.Length>24 || name.Length==0 || name.Any(char.IsControl))) {
                ShowActionToast("组名请使用 1 至 24 个字符");return;
            }
            SetCfg.StoreOptions(new Dictionary<string,string>{{"bundle-name-"+id,result.Reset?null:name.Replace('=','＝')}});
            RebuildItems();
            Redraw();
        }
        static bool CanBundle(Item it)
        {
            return it.Kind==Kind.App && it.Entry!=null && !it.Fixed && !it.NoDot &&
                !string.IsNullOrWhiteSpace(it.Target) && !it.Target.StartsWith("[") && !it.Target.StartsWith("@");
        }
        internal static Dictionary<string,int> DecodeBundles(string raw)
        {
            var groups=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach(string row in (raw??"").Split(';')) {
                int split=row.IndexOf(':'),id;
                if(split<=0 || !int.TryParse(row.Substring(0,split),out id) || id<0 || id>=BundleLabels.Length) continue;
                string target=Uri.UnescapeDataString(row.Substring(split+1));
                if(!string.IsNullOrWhiteSpace(target)) groups[target]=id;
            }
            return groups;
        }
        internal static string EncodeBundles(Dictionary<string,int> groups)
        {
            return string.Join(";",groups.Select(pair=>pair.Value+":"+Uri.EscapeDataString(pair.Key)).ToArray());
        }
        void StoreBundles(Dictionary<string,int> groups)
        {
            try {
                SetCfg.StoreOptions(new Dictionary<string,string>{{GroupKey,EncodeBundles(groups)}});
                RebuildItems();
                Redraw();
            } catch(Exception e) { MessageBox.Show("保存分组失败\n"+e.Message,"VineDock"); }
        }
        void AssignBundle(Item it,int id)
        {
            var groups=DecodeBundles(SetCfg.Get(GroupKey));
            if(id<0) groups.Remove(it.Target); else groups[it.Target]=id;
            StoreBundles(groups);
        }
        void BuildBundles(List<Item> list)
        {
            var groups=DecodeBundles(SetCfg.Get(GroupKey));
            if(groups.Count==0) return;
            for(int id=0;id<BundleLabels.Length;id++) {
                var members=list.Where(it=>CanBundle(it) && groups.ContainsKey(it.Target) && groups[it.Target]==id).ToList();
                if(members.Count<2) continue;
                int pos=list.IndexOf(members[0]);
                var icon=SnapGroups.ComposeBundle(members.Take(4).Select(it=>it.Icon??Logo()).ToList(),
                    VineWidget.Themes.Get(VineWidgetTheme.ToWidget(Theme.Current)).Light);
                var group=new Item { Kind=Kind.Bundle,Target="@bundle-"+id,Label=GroupTitle(id)+" · "+members.Count,
                    Members=members,Section=members[0].Section,Icon=icon,OwnedSnapshotTile=icon,
                    Handles=members.SelectMany(m=>m.Handles).Distinct().ToList() };
                foreach(var member in members) list.Remove(member);
                list.Insert(pos,group);
            }
        }
        void BundlePopup(List<MenuEntry> rows,Point at)
        {
            if(popup!=null) popup.Close();
            if(preview!=null) preview.Close();
            var pt=PointToScreen(at);
            var area=Screen.FromPoint(pt).WorkingArea;
            MenuPopup menu=null;
            menu=new MenuPopup(rows,pt,0,()=>{if(popup==menu)popup=null;});
            menu.launchpadGlass=true;
            menu.Location=new Point(Math.Max(area.Left+4,Math.Min(pt.X-menu.Width/2,area.Right-menu.Width-4)),
                Math.Max(area.Top+4,Math.Min(area.Bottom,pt.Y)-menu.Height-12));
            popup=menu;
            menu.Show();
        }
        void ChooseBundle(Item it,Point at)
        {
            var rows=new List<MenuEntry>();
            var groups=DecodeBundles(SetCfg.Get(GroupKey));
            int current;
            if(!groups.TryGetValue(it.Target,out current)) current=-1;
            rows.Add(MenuEntry.Item("同组固定应用满两个后折叠",null,null));
            for(int i=0;i<BundleLabels.Length;i++) {
                int id=i;
                var entry=MenuEntry.Item(GroupTitle(id),null,()=>AssignBundle(it,id));
                entry.Checked=current==id;
                rows.Add(entry);
            }
            if(current>=0) rows.Add(MenuEntry.Item("移出分组",null,()=>AssignBundle(it,-1)));
            BundlePopup(rows,at);
        }
        static string BundleMemberName(Item it)
        {
            if (it == null) return "";
            // Same display-name pipeline as the dock tooltip (itemnames.txt -> AppDescription/Stem -> Zh).
            string shown = ItemNames.Display(it.Target, it.Label);
            if (string.IsNullOrWhiteSpace(shown)) shown = it.Label;
            if (string.IsNullOrWhiteSpace(shown)) shown = System.IO.Path.GetFileNameWithoutExtension(it.Target);
            bool customName = ItemNames.Get(it.Target) != null;
            return (customName ? (shown ?? "") : Zh.T(shown ?? "")).Replace("\r", " ").Replace("\n", " ").Trim();
        }
        Form bundleGrid;
        void OpenBundleGrid(Item group,Point at)
        {
            if(bundleGrid!=null && !bundleGrid.IsDisposed)bundleGrid.Close();
            if(preview!=null)preview.Close();
            var anchor=PointToScreen(at);
            var bounds=Screen.FromPoint(anchor).WorkingArea;
            var pal=VineWidget.Themes.Get(VineWidgetTheme.ToWidget(Theme.Current));
            int cell=Math.Min(Px(108),Math.Min((bounds.Width-28)/3,(bounds.Height-Px(80))/3));
            int cols=Math.Min(group.Members.Count,3),rows=(group.Members.Count+cols-1)/cols;
            int pad=Px(9),header=Px(37);
            var grid=new Form { Text=group.Label,AutoScaleMode=AutoScaleMode.None,StartPosition=FormStartPosition.Manual,
                FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,TopMost=true,KeyPreview=true,
                BackColor=Color.FromArgb(255,pal.Window),ForeColor=pal.Text,ClientSize=new Size(cols*cell+pad*2,rows*cell+header+pad)};
            bundleGrid=grid;
            grid.Location=new Point(Math.Max(bounds.Left,Math.Min(bounds.Right-grid.Width,anchor.X-grid.Width/2)),
                Math.Max(bounds.Top,Math.Min(bounds.Bottom-grid.Height,anchor.Y-grid.Height-Px(16))));
            var title=new Label {Text=group.Label,Font=Typography.Text(10f),TextAlign=ContentAlignment.MiddleCenter,Width=grid.Width,Height=header};
            grid.Controls.Add(title);
            for(int i=0;i<group.Members.Count;i++){
                var member=group.Members[i];
                string memberName=BundleMemberName(member);
                var icon=member.Icon==null?null:new Bitmap(member.Icon,new Size(cell/2,cell/2));
                var button=new Button {Text=memberName,AccessibleName=memberName,Image=icon,UseMnemonic=false,AutoEllipsis=true,
                    FlatStyle=FlatStyle.Flat,Font=Typography.Text(9f),TextImageRelation=TextImageRelation.ImageAboveText,
                    Bounds=new Rectangle(pad+(i%cols)*cell,header+(i/cols)*cell,cell,cell)};
                button.FlatAppearance.BorderSize=0;
                button.FlatAppearance.MouseOverBackColor=pal.Track;
                button.Disposed+=delegate{if(icon!=null)icon.Dispose();};
                button.Click+=delegate{grid.Close();Activate(member);};
                grid.Controls.Add(button);
            }
            // Clicking the panel background or header (empty space) dismisses immediately.
            MouseEventHandler blankClose=delegate(object sender,MouseEventArgs e){
                if((e.Button==MouseButtons.Left || e.Button==MouseButtons.Right) && !grid.IsDisposed && !grid.Disposing)grid.Close();
            };
            grid.MouseDown+=blankClose;
            title.MouseDown+=blankClose;
            grid.Shown+=delegate{
                using(var shape=RoundedRect(new RectangleF(0,0,grid.Width,grid.Height),Px(17)))grid.Region=new Region(shape);
                grid.Activate();
            };
            grid.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape)grid.Close();};
            grid.Deactivate+=delegate{if(!grid.IsDisposed && !grid.Disposing)grid.Close();};
            // Deactivate does not fire when the click lands on a no-activate surface (the dock itself),
            // so poll the physical mouse/ESC state and dismiss on any outside click or Escape.
            var outside=new Timer { Interval=40 };
            bool armed=false, downWas=true, escWas=false;
            outside.Tick+=delegate{
                if(grid.IsDisposed || grid.Disposing){outside.Stop();return;}
                bool down=(Win32.GetAsyncKeyState(0x01) & 0x8000)!=0 || (Win32.GetAsyncKeyState(0x02) & 0x8000)!=0;
                bool esc=(Win32.GetAsyncKeyState(0x1B) & 0x8000)!=0;
                if(!armed){
                    if(!down)armed=true;
                    downWas=down; escWas=esc;
                    return;
                }
                if((down && !downWas && !grid.Bounds.Contains(Cursor.Position)) || (esc && !escWas)){
                    outside.Stop();
                    if(!grid.IsDisposed && !grid.Disposing)grid.Close();
                    return;
                }
                downWas=down; escWas=esc;
            };
            grid.Shown+=delegate{outside.Start();};
            grid.FormClosed+=delegate{outside.Stop();outside.Dispose();if(bundleGrid==grid)bundleGrid=null;};
            grid.Show();
        }
        void ShowBundle(Item it,Point at,bool manage,int page=0)
        {
            if(!manage && it.Members.Count<=9) { OpenBundleGrid(it,at);return; }
            var rows=new List<MenuEntry>();
            rows.Add(MenuEntry.Item(manage ? "调整分组 · "+it.Label : it.Label,null,null));
            foreach(var member in it.Members.Skip(page*8).Take(8)) {
                Item app=member;
                string label=BundleMemberName(app);
                rows.Add(MenuEntry.Item(label,manage?"›":null,()=> {
                    if(manage) BeginInvoke((Action)(()=>ChooseBundle(app,at)));
                    else Activate(app);
                }));
            }
            if(page>0) rows.Add(MenuEntry.Item("上一页",null,()=>BeginInvoke((Action)(()=>ShowBundle(it,at,manage,page-1)))));
            if((page+1)*8<it.Members.Count) rows.Add(MenuEntry.Item("下一页",null,()=>BeginInvoke((Action)(()=>ShowBundle(it,at,manage,page+1)))));
            if(manage) {
                rows.Add(MenuEntry.Sep());
                rows.Add(MenuEntry.Item("重命名分组…",null,()=>BeginInvoke((Action)(()=>NameBundle(it)))));
                rows.Add(MenuEntry.Item("解散分组，保留固定应用",null,()=> {
                    var groups=DecodeBundles(SetCfg.Get(GroupKey));
                    foreach(var app in it.Members) groups.Remove(app.Target);
                    StoreBundles(groups);
                }));
            }
            BundlePopup(rows,at);
        }
    }
}
