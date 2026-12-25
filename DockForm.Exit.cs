using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace VineDock {
    sealed partial class DockForm {
        internal sealed class ExitTicket {
            public string Target,Name;
            public int Id;
            public long Started,RequestedAt;
            public IntPtr HiddenWindow;
        }
        // Classification shown in the background panel. Never infer success from access denial or timeout.
        internal enum ExitOutcome { None, WaitSave, Tray, OtherInstance, Restarted, Unknown, Exited }
        // Phased recheck: total 2300 ms, so a normal app that takes more than two seconds to close is not
        // reported as failed, while a clear result (exit / restart / second instance) can return earlier.
        internal static readonly int[] ExitPhasesMs = new int[] { 120, 180, 300, 400, 550, 750 };
        static readonly int panelSession=Process.GetCurrentProcess().SessionId;
        static ExitTicket Identify(AppRun a,uint pid,IntPtr hidden){
            try{
                using(var p=Process.GetProcessById((int)pid)){
                    if(p.SessionId!=panelSession || p.HasExited ||
                       !string.Equals(Proc.Path(pid),a.Target,StringComparison.OrdinalIgnoreCase))return null;
                    return new ExitTicket{Id=p.Id,Name=a.Name,Target=a.Target,Started=p.StartTime.ToUniversalTime().Ticks,HiddenWindow=hidden};
                }
            }catch{return null;}
        }
        // null means access could not be verified. Never infer success from access denial.
        internal static bool? IsSameInstance(ExitTicket t){
            if(t==null)return null;
            try{
                using(var p=Process.GetProcessById(t.Id)){
                    if(p.HasExited || p.StartTime.ToUniversalTime().Ticks!=t.Started)return false;
                    string path=Proc.Path((uint)t.Id);
                    if(string.IsNullOrEmpty(path))return null;
                    return p.SessionId==panelSession && string.Equals(path,t.Target,StringComparison.OrdinalIgnoreCase);
                }
            }catch(ArgumentException){return false;}catch{return null;}
        }
        static bool HasSurface(int id){
            bool found=false;
            bool complete=NativeMethods.EnumWindows(delegate(IntPtr h,IntPtr unused){
                uint owner;NativeMethods.GetWindowThreadProcessId(h,out owner);
                if(owner==id && NativeMethods.IsWindowVisible(h)){
                    var cls=new System.Text.StringBuilder(80);
                    NativeMethods.GetClassName(h,cls,cls.Capacity);
                    if(cls.ToString()=="PseudoConsoleWindow")return true;
                    found=true;return false;
                }
                return true;
            },IntPtr.Zero);
            return found || !complete;
        }
        internal static bool MayStop(ExitTicket t,bool preview=false){
            return StopBlock(t,preview)==null;
        }
        static string StopBlock(ExitTicket t,bool preview){
            if(t==null || t.Id<=4 || IsSameInstance(t)!=true)return "无法核实进程身份或所属会话";
            if(!preview && BackgroundLocks.Contains("app#"+t.Target))return "应用已受保护";
            string stem=Path.GetFileNameWithoutExtension(t.Target).ToLowerInvariant();
            if(ProtectedClose(stem)||stem.StartsWith("vine") || IsSystemPickerSurface(t.Target) ||
                t.Target.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase) ||
                (IsRuntimeExe(t.Target) && stem!="wxwork" && stem!="msedge"))return "系统组件或辅助进程受保护";
            if(string.Equals(ForegroundPath(),t.Target,StringComparison.OrdinalIgnoreCase))return "应用正在前台运行";
            if(HasSurface(t.Id))return "可能仍有窗口，请先检查并保存内容";
            if(t.HiddenWindow!=IntPtr.Zero){
                uint pid;NativeMethods.GetWindowThreadProcessId(t.HiddenWindow,out pid);
                if(pid!=t.Id || NativeMethods.IsWindowVisible(t.HiddenWindow) ||
                   !string.Equals(ResidentPath(t.HiddenWindow,pid),t.Target,StringComparison.OrdinalIgnoreCase))return "窗口状态已变化，请刷新列表";
            }
            return null;
        }
        // Only reachable through the separate, explicit destructive confirmation.
        // Pin one process handle, never terminate a process tree or match on basename.
        internal static bool StopResident(ExitTicket t){
            if(!MayStop(t))return false;
            try{
                using(var p=Process.GetProcessById(t.Id)){
                    IntPtr handle=p.Handle;
                    if(handle==IntPtr.Zero || p.HasExited || p.StartTime.ToUniversalTime().Ticks!=t.Started || !MayStop(t))return false;
                    t.RequestedAt=DateTime.UtcNow.Ticks;
                    p.Kill();
                    return true;
                }
            }catch{return false;}
        }
        internal static List<ExitTicket> RequestExit(AppRun a){
            var sent=new List<ExitTicket>();
            if(!CanEndApp(a))return sent;
            foreach(var group in a.Handles.Where(h=>StillOwned(a,h)).GroupBy(h=>a.Owners[h])){
                ExitTicket t=Identify(a,group.Key,IntPtr.Zero);
                if(t==null)continue;
                t.RequestedAt=DateTime.UtcNow.Ticks;
                bool ok=false;
                foreach(var h in group)if(StillOwned(a,h) && IsSameInstance(t)==true)
                    ok |= Win32.PostMessage(h,WinUtil.WM_CLOSE,IntPtr.Zero,IntPtr.Zero);
                if(ok)sent.Add(t);
            }
            return sent;
        }

        // Classifies one target without side effects: alive with a visible window, alive without one,
        // replaced by a new process, another same-path instance, unreadable, or exited.
        static ExitOutcome ClassifyOne(ExitTicket t){
            if(t==null)return ExitOutcome.None;
            bool? same=IsSameInstance(t);
            if(same==true){
                if(HasSurface(t.Id))return ExitOutcome.WaitSave;
                return ExitOutcome.Tray;
            }
            if(same==null)return ExitOutcome.Unknown;
            long since=t.RequestedAt;
            bool existing=false,newInstance=false;
            try{
                foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(t.Target))){
                    using(p){
                        try{
                            if(p.SessionId!=panelSession || p.HasExited ||
                               !string.Equals(Proc.Path((uint)p.Id),t.Target,StringComparison.OrdinalIgnoreCase))continue;
                            if(since>0 && p.StartTime.ToUniversalTime().Ticks>=since)newInstance=true;
                            else existing=true;
                        }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                    }
                }
            }catch{return ExitOutcome.Unknown;}
            if(existing)return ExitOutcome.OtherInstance;
            if(newInstance)return ExitOutcome.Restarted;
            return ExitOutcome.Exited;
        }

        internal static ExitOutcome ClassifyExit(List<ExitTicket> tickets){
            if(tickets==null || tickets.Count==0)return ExitOutcome.None;
            var outcomes=tickets.Select(ClassifyOne).ToList();
            if(outcomes.Any(o=>o==ExitOutcome.WaitSave))return ExitOutcome.WaitSave;
            if(outcomes.Any(o=>o==ExitOutcome.Unknown))return ExitOutcome.Unknown;
            if(outcomes.Any(o=>o==ExitOutcome.OtherInstance))return ExitOutcome.OtherInstance;
            if(outcomes.Any(o=>o==ExitOutcome.Restarted))return ExitOutcome.Restarted;
            if(outcomes.Any(o=>o==ExitOutcome.Tray))return ExitOutcome.Tray;
            if(outcomes.All(o=>o==ExitOutcome.Exited))return ExitOutcome.Exited;
            return ExitOutcome.Unknown;
        }

        static string ExitName(List<ExitTicket> tickets){
            string name=tickets[0].Name??Path.GetFileNameWithoutExtension(tickets[0].Target);
            if(name.Length>14)name=name.Substring(0,13)+"…";
            if(tickets.Count>1)return name+" 等 "+tickets.Count+" 个应用";
            return name;
        }

        // User-facing status for one outcome, with single-app vs batch wording. Kept pure so the
// release check can verify every category without closing a real user application.
        internal static string ExitMessage(ExitOutcome outcome,int count,string name){
            if(string.IsNullOrEmpty(name))name="应用";
            bool many=count>1;
            switch(outcome){
                case ExitOutcome.WaitSave:
                    return many?"本次退出中有应用等待保存，仍有窗口，请检查保存提示或取消操作":
                        name+" 等待保存，仍有窗口，请检查保存提示或取消操作";
                case ExitOutcome.Tray:
                    return many?"本次退出中有应用已退到托盘，仍在后台运行":
                        name+" 已退到托盘，仍在后台运行";
                case ExitOutcome.OtherInstance:
                    return many?"原进程已退出，仍有其他实例在运行":
                        name+" 原进程已退出，仍有其他实例";
                case ExitOutcome.Restarted:
                    return many?"原进程已退出，部分应用已重启，检测到新进程":
                        name+" 已重启，检测到新进程";
                case ExitOutcome.Unknown:
                    return many?"部分进程状态无法确认":
                        name+" 无法确认进程状态（无法核实）";
                case ExitOutcome.Exited:
                    return many?"目标应用已退出":
                        name+" 已退出";
                default:
                    return "未发送请求，请检查窗口状态或权限";
            }
        }

        // Kept as a single synchronous check for legacy callers and the delayed RecheckExit pass.
        internal static string ExitStatus(List<ExitTicket> tickets){
            if(tickets==null || tickets.Count==0)return "未发送请求，请检查窗口状态或权限";
            return ExitMessage(ClassifyExit(tickets),tickets.Count,ExitName(tickets));
        }

        // Legacy one-argument entry used by existing tests.
        internal static Task<string> ObserveExit(List<ExitTicket> tickets){
            return ObserveExit(tickets,CancellationToken.None);
        }

        internal static async Task<string> ObserveExit(List<ExitTicket> tickets,CancellationToken cancel){
            if(tickets==null || tickets.Count==0)return "未发送请求，请检查窗口状态或权限";
            var requested=tickets.Select(t=>new ExitTicket{
                Target=t.Target,Name=t.Name,Id=t.Id,Started=t.Started,RequestedAt=t.RequestedAt,HiddenWindow=t.HiddenWindow
            }).ToList();
            try{
                foreach(int ms in ExitPhasesMs){
                    await Task.Delay(ms,cancel).ConfigureAwait(false);
                    cancel.ThrowIfCancellationRequested();
                    var outcome=ClassifyExit(requested);
                    if(outcome==ExitOutcome.Exited || outcome==ExitOutcome.Restarted || outcome==ExitOutcome.OtherInstance)
                        return ExitStatus(requested);
                }
                return ExitStatus(requested);
            }catch(OperationCanceledException){return "已取消退出观察";}
        }
    }
}