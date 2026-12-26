using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace VineDock {
    internal sealed class Workspace {
        internal string Name="";
        internal int Split=50;
        internal int LayoutSlot=-1;
        internal string Monitor="";
        internal string App1="";
        internal string App2="";
        internal Workspace Copy(){
            return new Workspace{Name=Name,Split=Split,LayoutSlot=LayoutSlot,Monitor=Monitor,App1=App1,App2=App2};
        }
    }

    internal sealed class WorkspacePreviewInfo {
        internal Rectangle WorkArea;
        internal bool MonitorFallback;
        internal string MonitorName="";
        internal List<FlashItem> LeftCandidates=new List<FlashItem>();
        internal List<FlashItem> RightCandidates=new List<FlashItem>();
    }

    internal sealed class WorkspaceRestoreResult {
        internal bool Ok;
        internal int Restored;
        internal int Expected=2;
        internal bool LayoutRestored;
        internal bool MonitorFallback;
        internal string Message="";
    }

    // Versioned desktop-window workspaces live in their own file. Only portable
    // app identifiers, split ratios and monitor preference are saved here.
    internal static class WorkspaceStore {
        const string Header="# VineDock workspace data 1";
        const int Version=1;
        internal const int MaxCount=20;
        internal const int MaxNameLength=40;

        internal static string FilePath {get{return Path.Combine(AppPaths.DataDir,"workspaces-v1.txt");}}
        static readonly Encoding Utf8=new UTF8Encoding(false,true);

        internal static string AppKey(string raw){
            if(string.IsNullOrWhiteSpace(raw))return "";
            string text=raw.Trim();
            int cut=Math.Max(text.LastIndexOf('\\'),text.LastIndexOf('/'));
            if(cut>=0)text=text.Substring(cut+1);
            if(text.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))text=text.Substring(0,text.Length-4);
            text=text.Trim().ToLowerInvariant();
            var sb=new StringBuilder();
            for(int i=0;i<text.Length;i++){
                char c=text[i];
                if(char.IsControl(c) || c=='=' || c=='|' || c==':' || c=='/' || c=='\\')continue;
                sb.Append(c);
            }
            string clean=sb.ToString();
            if(clean.Length>64)clean=clean.Substring(0,64);
            return clean;
        }

        internal static string AppKey(FlashItem item){
            if(item==null)return "";
            return AppKey(!string.IsNullOrEmpty(item.Alias)?item.Alias:item.Target);
        }

        static string Encode(string value){
            if(value==null)value="";
            return Convert.ToBase64String(Utf8.GetBytes(value));
        }

        static string Decode(string value){
            if(value==null || value.Length==0)return "";
            byte[] bytes=Convert.FromBase64String(value);
            return Utf8.GetString(bytes);
        }

        static string ValidateName(string name){
            if(string.IsNullOrWhiteSpace(name))throw new InvalidDataException("请填写工作空间名称。");
            name=name.Trim();
            if(name.Length>MaxNameLength)throw new InvalidDataException("工作空间名称最多 40 个字符。");
            for(int i=0;i<name.Length;i++)if(char.IsControl(name[i]))throw new InvalidDataException("工作空间名称含有无效字符。");
            return name;
        }

        static string ValidateImportApp(string value,string label){
            if(string.IsNullOrWhiteSpace(value))throw new InvalidDataException(label+"缺少应用标识。");
            string raw=value.Trim();
            if(raw.Length>80)throw new InvalidDataException(label+"应用标识过长。");
            if(raw.IndexOf('\\')>=0 || raw.IndexOf('/')>=0 || raw.IndexOf(':')>=0)
                throw new InvalidDataException(label+"不能包含文件路径。");
            for(int i=0;i<raw.Length;i++){
                char c=raw[i];
                if(char.IsControl(c) || c=='=' || c=='|')throw new InvalidDataException(label+"含有无效字符。");
            }
            string key=AppKey(raw);
            if(key.Length==0 || key.Length>64)throw new InvalidDataException(label+"应用标识无效。");
            return key;
        }

        static int ValidateSplit(int split){
            if(split!=50 && split!=60 && split!=70)throw new InvalidDataException("分屏比例只支持 50/50、60/40、70/30。");
            return split;
        }

        static int ValidateLayout(int slot){
            if(slot<-1 || slot>2)throw new InvalidDataException("组件布局槽位无效。");
            return slot;
        }

        static string ValidateMonitor(string monitor){
            if(monitor==null)return "";
            if(monitor.Length>128)throw new InvalidDataException("显示器标识过长。");
            for(int i=0;i<monitor.Length;i++)if(char.IsControl(monitor[i]))throw new InvalidDataException("显示器标识含有无效字符。");
            return monitor;
        }

        internal static string Serialize(IList<Workspace> list){
            if(list==null)throw new InvalidDataException("工作空间列表为空。");
            if(list.Count>MaxCount)throw new InvalidDataException("最多保存 20 个工作空间。");
            var sb=new StringBuilder();
            sb.Append(Header).Append("\r\n");
            sb.Append("version=").Append(Version.ToString()).Append("\r\n");
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<list.Count;i++){
                Workspace ws=list[i];
                if(ws==null)throw new InvalidDataException("工作空间数据无效。");
                string name=ValidateName(ws.Name);
                if(!seen.Add(name))throw new InvalidDataException("工作空间名称重复："+name);
                int split=ValidateSplit(ws.Split);
                int slot=ValidateLayout(ws.LayoutSlot);
                string monitor=ValidateMonitor(ws.Monitor);
                string app1=ValidateImportApp(ws.App1,"左侧窗口");
                string app2=ValidateImportApp(ws.App2,"右侧窗口");
                sb.Append("[workspace]\r\n");
                sb.Append("name=").Append(Encode(name)).Append("\r\n");
                sb.Append("split=").Append(split.ToString()).Append("\r\n");
                sb.Append("layout=").Append(slot.ToString()).Append("\r\n");
                sb.Append("monitor=").Append(Encode(monitor)).Append("\r\n");
                sb.Append("app1=").Append(Encode(app1)).Append("\r\n");
                sb.Append("app2=").Append(Encode(app2)).Append("\r\n");
                sb.Append("[/workspace]\r\n");
            }
            return sb.ToString();
        }

        static List<Workspace> Parse(string text,bool strict,out string error){
            error=null;
            var result=new List<Workspace>();
            if(text==null || text.Trim().Length==0){
                if(strict){error="工作空间文件为空。";return null;}
                return result;
            }
            string[] lines=text.Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            int index=0;
            while(index<lines.Length && lines[index].Trim().Length==0)index++;
            if(index>=lines.Length || lines[index].Trim()!=Header){
                error="工作空间文件版本不受支持或已损坏，原文件未改动。";
                return null;
            }
            index++;
            bool sawVersion=false,inside=false;
            string name=null,monitor="",app1=null,app2=null;
            int split=50,slot=-1;
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for(;index<lines.Length;index++){
                string line=lines[index].Trim();
                if(line.Length==0)continue;
                if(line.StartsWith("#"))continue;
                if(line=="[workspace]"){
                    if(inside){error="工作空间分节嵌套无效。";return null;}
                    inside=true;name=null;monitor="";app1=null;app2=null;split=50;slot=-1;
                    continue;
                }
                if(line=="[/workspace]"){
                    if(!inside){error="工作空间分节结束标记无效。";return null;}
                    inside=false;
                    try{
                        string cleanName=ValidateName(Decode(name));
                        if(!seen.Add(cleanName))throw new InvalidDataException("工作空间名称重复："+cleanName);
                        if(result.Count>=MaxCount)throw new InvalidDataException("工作空间数量超过 20 个。");
                        result.Add(new Workspace{
                            Name=cleanName,Split=ValidateSplit(split),LayoutSlot=ValidateLayout(slot),
                            Monitor=ValidateMonitor(Decode(monitor)),
                            App1=ValidateImportApp(Decode(app1),"左侧窗口"),
                            App2=ValidateImportApp(Decode(app2),"右侧窗口")
                        });
                    }catch(Exception ex){
                        error=ex is InvalidDataException?ex.Message:"工作空间数据编码无效。";
                        return null;
                    }
                    continue;
                }
                int eq=line.IndexOf('=');
                if(eq<=0){error="工作空间数据行格式无效。";return null;}
                string key=line.Substring(0,eq).Trim();
                string value=line.Substring(eq+1).Trim();
                if(!inside){
                    if(key=="version"){
                        int v;
                        if(!int.TryParse(value,out v) || v!=Version){error="工作空间文件版本不受支持，原文件未改动。";return null;}
                        sawVersion=true;
                    }
                    continue;
                }
                try{
                    if(key=="name")name=value;
                    else if(key=="split"){
                        if(!int.TryParse(value,out split)){error="分屏比例无效。";return null;}
                    }else if(key=="layout"){
                        if(!int.TryParse(value,out slot)){error="组件布局槽位无效。";return null;}
                    }else if(key=="monitor")monitor=value;
                    else if(key=="app1")app1=value;
                    else if(key=="app2")app2=value;
                }catch(Exception){error="工作空间数据编码无效。";return null;}
            }
            if(inside){error="工作空间分节没有结束标记。";return null;}
            if(!sawVersion){error="工作空间文件缺少版本信息。";return null;}
            return result;
        }

        internal static string SerializeList(IList<Workspace> list){
            return Serialize(list);
        }

        internal static List<Workspace> ValidateImport(string text,out string error){
            return Parse(text,true,out error);
        }

        internal static string ExportText(IList<Workspace> list){
            return Serialize(list);
        }

        internal static List<Workspace> Load(out string error){
            error=null;
            try{
                using(ConfigFile.Lock(FilePath)){
                    string text=ConfigFile.ReadForMerge(FilePath);
                    if(text==null)return new List<Workspace>();
                    return Parse(text,false,out error);
                }
            }catch(Exception ex){
                error="读取工作空间失败："+ex.Message;
                return new List<Workspace>();
            }
        }

        internal static List<Workspace> Load(){
            string error;
            List<Workspace> list=Load(out error);
            return list==null?new List<Workspace>():list;
        }

        static List<Workspace> LoadStrict(){
            string error;
            List<Workspace> list=Load(out error);
            if(error!=null || list==null)throw new InvalidDataException(error??"工作空间文件无效。");
            return list;
        }

        internal static void SaveAll(IList<Workspace> list){
            string text=Serialize(list);
            using(ConfigFile.Lock(FilePath))ConfigFile.SaveWidgets(FilePath,text);
        }

        internal static Workspace SaveWorkspace(string name,int split,int layoutSlot,string monitor,string app1,string app2){
            name=ValidateName(name);
            split=ValidateSplit(split);
            layoutSlot=ValidateLayout(layoutSlot);
            monitor=ValidateMonitor(monitor);
            string key1=ValidateImportApp(app1,"左侧窗口");
            string key2=ValidateImportApp(app2,"右侧窗口");
            List<Workspace> list=LoadStrict();
            var ws=new Workspace{Name=name,Split=split,LayoutSlot=layoutSlot,Monitor=monitor,App1=key1,App2=key2};
            int at=-1;
            for(int i=0;i<list.Count;i++)if(string.Equals(list[i].Name,name,StringComparison.OrdinalIgnoreCase)){at=i;break;}
            if(at>=0)list[at]=ws;
            else{
                if(list.Count>=MaxCount)throw new InvalidDataException("最多保存 20 个工作空间。");
                list.Add(ws);
            }
            SaveAll(list);
            return ws;
        }

        internal static bool DeleteWorkspace(string name){
            if(string.IsNullOrWhiteSpace(name))return false;
            List<Workspace> list=LoadStrict();
            int removed=list.RemoveAll(delegate(Workspace w){return w!=null && string.Equals(w.Name,name,StringComparison.OrdinalIgnoreCase);});
            if(removed==0)return false;
            SaveAll(list);
            return true;
        }

        // Incoming data is fully validated before the caller previews it. Applying
        // only merges plain records; nothing is launched or executed on import.
        internal static bool ApplyImport(IList<Workspace> incoming,out string error){
            error=null;
            try{
                if(incoming==null){error="没有可导入的工作空间。";return false;}
                List<Workspace> list=LoadStrict();
                for(int i=0;i<incoming.Count;i++){
                    Workspace ws=incoming[i];
                    if(ws==null){error="工作空间数据无效。";return false;}
                    var copy=new Workspace{
                        Name=ValidateName(ws.Name),Split=ValidateSplit(ws.Split),LayoutSlot=ValidateLayout(ws.LayoutSlot),
                        Monitor=ValidateMonitor(ws.Monitor),
                        App1=ValidateImportApp(ws.App1,"左侧窗口"),App2=ValidateImportApp(ws.App2,"右侧窗口")
                    };
                    int at=-1;
                    for(int j=0;j<list.Count;j++)if(string.Equals(list[j].Name,copy.Name,StringComparison.OrdinalIgnoreCase)){at=j;break;}
                    if(at>=0)list[at]=copy;else list.Add(copy);
                    if(list.Count>MaxCount){error="导入后工作空间数量超过 20 个。";return false;}
                }
                SaveAll(list);
                return true;
            }catch(Exception ex){
                error=ex.Message;
                return false;
            }
        }

        internal static Rectangle WorkAreaFor(string monitor,out bool fallback){
            fallback=false;
            if(!string.IsNullOrEmpty(monitor)){
                Screen[] screens=Screen.AllScreens;
                for(int i=0;i<screens.Length;i++)if(string.Equals(screens[i].DeviceName,monitor,StringComparison.OrdinalIgnoreCase))
                    return screens[i].WorkingArea;
            }
            fallback=true;
            return Screen.PrimaryScreen.WorkingArea;
        }

        internal static WorkspacePreviewInfo Inspect(Workspace ws,IList<FlashItem> windows){
            var info=new WorkspacePreviewInfo{MonitorName=ws==null?"":ws.Monitor};
            bool fallback;
            info.WorkArea=WorkAreaFor(ws==null?"":ws.Monitor,out fallback);
            info.MonitorFallback=fallback;
            if(ws!=null && windows!=null){
                for(int i=0;i<windows.Count;i++){
                    FlashItem item=windows[i];
                    if(item==null || item.Kind!=1)continue;
                    string key=AppKey(item);
                    if(key==ws.App1)info.LeftCandidates.Add(item);
                    if(key==ws.App2)info.RightCandidates.Add(item);
                }
            }
            return info;
        }

        internal static async System.Threading.Tasks.Task<WorkspaceRestoreResult> RestoreAsync(
            Workspace ws,FlashItem leftItem,FlashItem rightItem,Rectangle workArea,bool monitorFallback,bool restoreLayout){
            var result=new WorkspaceRestoreResult{MonitorFallback=monitorFallback,Expected=2};
            if(ws==null){result.Message="工作空间无效";return result;}
            if(GameMode.On){result.Message="游戏模式中，未调整窗口";return result;}
            if(leftItem!=null && rightItem!=null && leftItem.Handle==rightItem.Handle)rightItem=null;
            if(workArea.Width<40 || workArea.Height<40){
                bool fallback;
                workArea=WorkAreaFor(ws.Monitor,out fallback);
                monitorFallback=result.MonitorFallback=fallback;
            }
            if(leftItem==null && rightItem==null){
                result.Message="已恢复 0/2，两个窗口均已关闭"+(monitorFallback?"（原显示器不可用，原方案已保留）":"");
                return result;
            }
            ArrangeResult arranged;
            if(leftItem!=null && rightItem!=null)
                arranged=await FlashWindow.ArrangeInAsync(leftItem,1,rightItem,true,ws.Split,false,workArea,null);
            else if(leftItem!=null)
                arranged=await FlashWindow.ArrangeInAsync(leftItem,1,null,true,ws.Split,false,workArea,null);
            else
                arranged=await FlashWindow.ArrangeInAsync(rightItem,2,null,true,ws.Split,false,workArea,null);
            if(!arranged.Ok){
                result.Message="未恢复："+arranged.Message;
                return result;
            }
            result.Ok=true;
            result.Restored=(leftItem!=null?1:0)+(rightItem!=null?1:0);
            if(restoreLayout && ws.LayoutSlot>=0){
                try{
                    if(VineWidget.Config.HasLayout(ws.LayoutSlot)){
                        VineWidget.Config.LoadLayout(ws.LayoutSlot);
                        VineWidget.Program.Apply();
                        result.LayoutRestored=true;
                        bool widgetApplied=result.LayoutRestored;
                        FlashWindow.AttachLastUndoExtra(delegate{
                            if(!widgetApplied)return;
                            VineWidget.Config.UndoLayout();
                            VineWidget.Program.Apply();
                        });
                    }
                }catch(Exception ex){
                    Program.Log("Workspace layout "+ex.GetType().Name);
                    result.LayoutRestored=false;
                }
            }
            string message=result.Restored==2?"已恢复 2/2":"已恢复 1/2，另一窗口已关闭";
            if(result.LayoutRestored)message+="，组件布局已恢复";
            if(monitorFallback)message+="（原显示器不可用，已在可用工作区恢复，原方案已保留）";
            result.Message=message;
            return result;
        }
    }
}