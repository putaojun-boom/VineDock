using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using VineWidget;

namespace VineDock {
    internal sealed class FlashItem {
        internal int Kind; // 1 window, 2 app, 3 indexed file, 4 command
        internal string Name,Detail,Target,Alias;
        internal uint Pid;
        internal IntPtr Handle;
        internal GlyphKind Symbol;
        internal Action Run;
        internal bool Favorite,Indexed,FromWorkShelf;
        internal long ModifiedTicks;
        internal string Key {get{return Kind+":"+(Kind==1?Handle.ToString():Target);}}
    }

    internal static class FlashSearch {
        internal static readonly string[] Names={"全部","窗口","应用","文件","操作"};
        internal static List<FlashItem> Windows(IntPtr foreground){
            var result=new List<FlashItem>();
            var snap=DockScan.Latest;
            if(snap==null||snap.Running==null)return result;
            var seen=new HashSet<IntPtr>();
            int ours;
            using(var p=Process.GetCurrentProcess())ours=p.Id;
            foreach(var pair in snap.Running)foreach(var h in pair.Value){
                uint pid;
                if(h==IntPtr.Zero || !seen.Add(h) || !NativeMethods.IsWindowVisible(h) ||
                    NativeMethods.GetWindowThreadProcessId(h,out pid)==0 || pid==ours)continue;
                string title=WinUtil.TitleOf(h);
                if(string.IsNullOrWhiteSpace(title))continue;
                string app;
                try{app=Path.GetFileNameWithoutExtension(pair.Key);}catch{app="";}
                var item=new FlashItem{Kind=1,Name=title,Handle=h,Pid=pid,Target=pair.Key,Alias=app,Symbol=GlyphKind.Widgets,
                    Detail=app+(NativeMethods.IsIconic(h)?"   ·   已最小化":h==foreground?"   ·   当前窗口":"")};
                if(h==foreground)result.Insert(0,item);else result.Add(item);
            }
            return result;
        }
        static FlashItem Command(string name,string key,string alias,GlyphKind glyph,Action open){
            return new FlashItem{Kind=4,Name=name,Target=key,Alias=alias,Symbol=glyph,Run=open,Detail="VineDock"};
        }
        internal static IEnumerable<FlashItem> Commands(){
            if(FlashWindow.CanUndo)yield return Command("撤销排列","undo","撤销 恢复 还原 撤销排列 还原上次窗口布局 分屏 ctrl z",GlyphKind.Reset,delegate{FlashWindow.Undo();});
            yield return Command("保存当前组合","save-workspace","保存 工作空间 组合 分屏 保存组合 workspace",GlyphKind.Plus,delegate{WorkspaceUI.SaveFromDesktop(null);});
            string wsError;
            List<Workspace> workspaces=WorkspaceStore.Load(out wsError);
            if(workspaces!=null){
                for(int i=0;i<workspaces.Count;i++){
                    Workspace ws=workspaces[i];
                    yield return Command("恢复工作空间："+ws.Name,"workspace:"+ws.Name,
                        "恢复 工作空间 组合 "+ws.Name+" "+ws.App1+" "+ws.App2,GlyphKind.Reset,
                        delegate{WorkspaceUI.Run(null,ws);});
                }
            }
            if(!string.IsNullOrEmpty(wsError))yield return Command("工作空间文件异常","workspace-error","工作空间 损坏 版本",GlyphKind.Reset,delegate{MessageBox.Show(wsError,"VineDock");});
            yield return Command("导入工作空间","import-workspace","导入 工作空间 组合 workspace",GlyphKind.Folder,delegate{WorkspaceUI.ImportInteractive(null);});
            yield return Command("主题编辑器","studio","外观 壁纸 配色 主题 颜色",GlyphKind.Palette,delegate{
                using(var editor=new ThemeStudio())if(editor.ShowDialog()==DialogResult.OK){
                    Appearance.Load();LiquidGlass.ClearCaches();VineWidgetTheme.ApplyDockChoice(SetUi.ThemeSetting());
                    SettingsForm.ReapplyTheme();
                }});
                        yield return Command("性能监控","perf","资源 CPU 内存 诊断",GlyphKind.Branch,delegate{using(var form=new RuntimeMonitor())form.ShowDialog();});
            yield return Command("常用文档","docs","文档 收纳 搜索",GlyphKind.Folder,delegate{ShelfFinder.Open(1,null);});
            yield return Command("工作收纳框","work","工作 文件 查找",GlyphKind.Folder,delegate{ShelfFinder.Open(0,null);});
            yield return Command("启动台","launch","所有应用",GlyphKind.Widgets,delegate{MissionControl.ShowApps();});
            foreach(var row in new[]{"general|通用|设置 sz","appearance|外观|主题 wg","dock|程序坞|dock cxw","island|灵动岛|音乐 歌词 ldd","widgets|小组件|桌面 xzj","menubar|菜单栏|顶栏","controls|控制中心|kzzx","backup|备份与关于|备份 还原"}){
                var parts=row.Split('|');string page=parts[0];
                yield return Command(parts[1]+"设置",page,parts[2],GlyphKind.Gear,delegate{SettingsForm.ShowSettings(page);});
            }
        }
        internal static List<FlashItem> Apps(){
            var list=new List<FlashItem>();
            var seen=new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            List<KeyValuePair<string,string>> apps;
            lock(AppDirectory.Names)apps=AppDirectory.Apps.ToList();
            if(apps.Count==0){AppDirectory.Build();lock(AppDirectory.Names)apps=AppDirectory.Apps.ToList();}
            foreach(var pair in apps){
                string path="shell:AppsFolder\\"+pair.Value;
                string name=ItemNames.Display(path,pair.Key);
                if(string.IsNullOrWhiteSpace(name)||name.IndexOf("uninstall",StringComparison.OrdinalIgnoreCase)>=0 ||
                    name.Contains("卸载")||name.Contains("卸載")||MissionControl.IsLaunchpadHelper(name+" "+pair.Value)||!seen.Add(name))continue;
                list.Add(new FlashItem{Kind=2,Name=name,Target=path,Alias=pair.Key,Detail="开始菜单",Symbol=GlyphKind.Widgets});
            }
            foreach(var extra in LaunchpadExtra.Items()){
                string name=Path.GetFileNameWithoutExtension(extra[1]);
                if(seen.Add(name))list.Add(new FlashItem{Kind=2,Name=name,Target=extra[1],Detail="启动台",Symbol=GlyphKind.Widgets});
            }
            return list.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        internal static List<FlashItem> Documents(IEnumerable<string> paths){ return DocumentsScoped(paths,false,false); }
        internal static List<FlashItem> DocumentsScoped(IEnumerable<string> paths,bool workShelf,bool indexed){
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list=new List<FlashItem>();
            foreach(var path in paths){
                try{
                    if(string.IsNullOrWhiteSpace(path))continue;
                    string key=path.TrimEnd('\\','/');
                    if(!seen.Add(key))continue;
                    var item=FlashDocs.Document(path,workShelf,indexed);
                    if(item!=null)list.Add(item);
                }catch(ArgumentException){}
            }
            return list;
        }
        internal static bool WantsFiles(string query,int category){
            string q=query.Trim();
            return (category==3 || category==0 && q.Length>=2) && q.Length>0 && q.Length<=100 &&
                !q.StartsWith("=") && (category==3 || QuickSearch.Answer(q)==null);
        }
        static int Score(FlashItem item,string[] terms){
            if(terms.Length==0)return item.Favorite?-1:0;
            int total=0;
            foreach(var word in terms){
                int r=QuickSearch.Rank(item.Name,word);
                if(item.Name.Equals(word,StringComparison.CurrentCultureIgnoreCase))r=-2;
                if(r==4 && !string.IsNullOrEmpty(item.Alias) && QuickSearch.Rank(item.Alias,word)<4)r=3;
                if(r==4 && !item.Indexed)return 10000;
                total+=r;
            }
            return total;
        }
        internal static List<FlashItem> Filter(IEnumerable<FlashItem> source,string query,int category,int docScope=0){
            var words=query.Trim().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            long now=DateTime.UtcNow.Ticks;
            var seenDocs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rows=source.Where(i=>(category==0 || i.Kind==category) && !(category==0 && words.Length==0 && i.Kind==3) &&
                    (i.Kind!=3 || (seenDocs.Add(i.Target??"") && FlashDocs.Matches(i,docScope,now))))
                .Select(i=>new{Item=i,Rank=Score(i,words)}).Where(x=>x.Rank<10000)
                .OrderBy(x=>x.Rank).Select(x=>x.Item).ToList();
            string answer=QuickSearch.Answer(query);
            if(answer!=null && (category==0 || category==4))
                rows.Insert(0,Command(answer,"="+answer,"",GlyphKind.Calculator,delegate{Clipboard.SetText(answer);}));
            return rows;
        }
    }
}