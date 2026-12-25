using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VineDock {
    internal sealed class ArrangeResult {
        internal bool Ok;
        internal string Reason;
        internal string Message;
    }

    // Only manage top-level windows in the same dock snapshot with the same owner.
    internal static class FlashWindow {
        [StructLayout(LayoutKind.Sequential)]
        internal struct Placement {public int size,flags,show;public Point min,max;public Win32.RECT normal;}
        [DllImport("user32.dll")]static extern bool GetWindowPlacement(IntPtr hwnd,ref Placement p);
        [DllImport("user32.dll")]static extern bool SetWindowPlacement(IntPtr hwnd,ref Placement p);
        [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
        [DllImport("user32.dll")]static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")]static extern bool IsHungAppWindow(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out Win32.RECT r);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr hwnd,int key,out Win32.RECT r,int size);

        internal const int HistoryLimit=5;
        static readonly List<HistoryEntry> history=new List<HistoryEntry>();
        static readonly object historyLock=new object();
        static readonly SemaphoreSlim operationGate=new SemaphoreSlim(1,1);
        static int verifyTolerance=2;

        internal static string LastReason {get;private set;}
        internal static int HistoryCount {get{lock(historyLock)return history.Count;}}
        internal static int VerifyTolerance {get{return verifyTolerance;}}

        internal sealed class Saved {
            internal FlashItem Item;
            internal Placement Place;
            internal Rectangle OriginalVisible;
            internal Rectangle MonitorWork;
            internal uint Dpi;
            internal string Monitor;
            internal bool WasMinimized,WasMaximized;
        }

        sealed class HistoryEntry {
            internal Saved[] Saved;
            internal Action UndoExtra;
        }

        sealed class MoveOutcome {
            internal bool Ok,Moved,UserMoved;
            internal string Reason;
            internal Rectangle LastBounds;
        }

        static ArrangeResult OkResult(){
            return new ArrangeResult{Ok=true,Reason="ok",Message="已排列"};
        }

        static ArrangeResult Fail(string reason){
            LastReason=reason;
            return new ArrangeResult{Ok=false,Reason=reason,Message=ReasonText(reason)};
        }

        internal static string ReasonText(string reason){
            switch(reason){
                case "game-mode":return "游戏模式中不调整窗口";
                case "same-window":return "不能配对同一个窗口";
                case "closed":case "hidden":case "disabled":return "窗口已关闭或已隐藏";
                case "replaced":return "窗口实例已替换";
                case "fixed-size":case "fixed-or-denied":return "窗口使用固定尺寸，无法调整";
                case "not-responding":return "窗口暂时无响应";
                case "state-timeout":return "等待窗口退出最大化或最小化超时";
                case "user-moved":return "窗口已被手动移动，已跳过";
                case "constraints":return "窗口大小受应用限制，未达到目标位置";
                case "timeout":return "等待窗口到位超时";
                case "denied":return "系统拒绝移动该窗口";
                case "unavailable":return "无法读取窗口位置";
                case "invalid":return "窗口信息无效";
                case "nothing":return "当前没有可撤销的排列";
                default:return "无法排列窗口";
            }
        }

        internal static int NormalizeSplit(int split){
            if(split==60)return 60;
            if(split==70)return 70;
            return 50;
        }

        static int LeftWidth(int width,int split){
            split=NormalizeSplit(split);
            int left=split==50?width/2:(int)Math.Floor(width*(split/100.0));
            if(width<2)return width;
            return Math.Max(1,Math.Min(width-1,left));
        }

        internal static Rectangle Layout(Rectangle work,int mode){
            return LayoutSplit(work,mode,50);
        }

        internal static Rectangle LayoutSplit(Rectangle work,int mode,int split){
            if(mode==1)return new Rectangle(work.X,work.Y,LeftWidth(work.Width,split),work.Height);
            if(mode==2){
                int left=LeftWidth(work.Width,split);
                return new Rectangle(work.X+left,work.Y,work.Width-left,work.Height);
            }
            return Rectangle.Inflate(work,-work.Width/8,-work.Height/12);
        }

        internal static void PairLayout(Rectangle work,int split,bool swapped,out Rectangle left,out Rectangle right){
            Rectangle a=LayoutSplit(work,1,split);
            Rectangle b=LayoutSplit(work,2,split);
            if(swapped){left=b;right=a;}else{left=a;right=b;}
        }

        static string DeadReason(FlashItem item){
            if(item==null || item.Handle==IntPtr.Zero || !IsWindow(item.Handle))return "closed";
            uint pid;
            if(GetWindowThreadProcessId(item.Handle,out pid)==0)return "closed";
            if(pid!=item.Pid)return "replaced";
            if(!NativeMethods.IsWindowVisible(item.Handle))return "hidden";
            if(item.Pid==0 || !IsWindowEnabled(item.Handle))return "disabled";
            return "closed";
        }

        static string DeadReason(Saved saved){
            return DeadReason(saved==null?null:saved.Item);
        }

        internal static bool Alive(FlashItem item){
            if(item==null || item.Kind!=1 || item.Pid==0 || item.Handle==IntPtr.Zero)return false;
            if(!IsWindow(item.Handle) || !NativeMethods.IsWindowVisible(item.Handle))return false;
            uint pid;
            return GetWindowThreadProcessId(item.Handle,out pid)!=0 && pid==item.Pid && IsWindowEnabled(item.Handle);
        }

        static bool SameInstance(Saved saved){
            return saved!=null && Alive(saved.Item);
        }

        static Rectangle VisibleBounds(IntPtr h){
            Win32.RECT d;
            if(DwmGetWindowAttribute(h,9,out d,16)==0)return Rectangle.FromLTRB(d.Left,d.Top,d.Right,d.Bottom);
            Win32.RECT r;
            if(GetWindowRect(h,out r))return Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
            return Rectangle.Empty;
        }

        static Rectangle OuterWindowRect(IntPtr h){
            Win32.RECT r;
            if(GetWindowRect(h,out r))return Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
            return Rectangle.Empty;
        }

        static Rectangle OuterForVisible(IntPtr h,Rectangle goal){
            Rectangle outer=OuterWindowRect(h);
            Rectangle visible=VisibleBounds(h);
            if(outer.IsEmpty || visible.IsEmpty)return goal;
            int dl=outer.Left-visible.Left,dt=outer.Top-visible.Top,dr=outer.Right-visible.Right,db=outer.Bottom-visible.Bottom;
            if(Math.Abs(dl)<40 && Math.Abs(dt)<40 && Math.Abs(dr)<40 && Math.Abs(db)<40)
                return Rectangle.FromLTRB(goal.Left+dl,goal.Top+dt,goal.Right+dr,goal.Bottom+db);
            return goal;
        }

        static bool ClampedAtGoal(Rectangle current,Rectangle goal){
            return !current.IsEmpty && !Near(current,goal,8) &&
                Math.Abs(current.Left-goal.Left)<=64 && Math.Abs(current.Top-goal.Top)<=64 &&
                current.Width<=goal.Width+2 && current.Height<=goal.Height+2;
        }
        static bool Near(Rectangle a,Rectangle b,int tolerance){
            if(a.IsEmpty || b.IsEmpty)return false;
            return Math.Abs(a.Left-b.Left)<=tolerance && Math.Abs(a.Top-b.Top)<=tolerance &&
                Math.Abs(a.Right-b.Right)<=tolerance && Math.Abs(a.Bottom-b.Bottom)<=tolerance;
        }

        static uint DpiOf(IntPtr h){
            try{
                uint dpi=GetDpiForWindow(h);
                return dpi==0?96u:dpi;
            }catch(Exception){return 96u;}
        }

        static Saved Capture(FlashItem item,out string reason){
            reason="ok";
            if(item==null || item.Kind!=1 || item.Handle==IntPtr.Zero || item.Pid==0){reason="invalid";return null;}
            if(!Alive(item)){reason=DeadReason(item);return null;}
            IntPtr h=item.Handle;
            if(IsHungAppWindow(h)){reason="not-responding";return null;}
            if((GetWindowLong(h,-16)&0x40000)==0){reason="fixed-size";return null;}
            Placement p=new Placement{size=Marshal.SizeOf(typeof(Placement))};
            if(!GetWindowPlacement(h,ref p)){reason="unavailable";return null;}
            var screen=Screen.FromHandle(h);
            bool minimized=p.show==2 || IsIconic(h);
            bool maximized=p.show==3 || IsZoomed(h);
            Rectangle original=minimized || maximized
                ?Rectangle.FromLTRB(p.normal.Left,p.normal.Top,p.normal.Right,p.normal.Bottom)
                :VisibleBounds(h);
            if(original.IsEmpty)original=OuterWindowRect(h);
            return new Saved{
                Item=item,Place=p,OriginalVisible=original,MonitorWork=screen.WorkingArea,
                Dpi=DpiOf(h),Monitor=screen.DeviceName,WasMinimized=minimized,WasMaximized=maximized
            };
        }

        internal static string CaptureSummary(FlashItem item){
            string why;
            Saved s=Capture(item,out why);
            if(s==null)return "reason="+why;
            return "pid="+s.Item.Pid+" hwnd="+s.Item.Handle.ToInt64()+" monitor="+s.Monitor+
                " work="+s.MonitorWork+" dpi="+s.Dpi+" bounds="+s.OriginalVisible+
                " max="+(s.WasMaximized?"1":"0")+" min="+(s.WasMinimized?"1":"0");
        }

        internal static bool CanUndo {
            get{
                lock(historyLock){
                    for(int i=0;i<history.Count;i++)
                        for(int j=0;j<history[i].Saved.Length;j++)
                            if(Alive(history[i].Saved[j].Item))return true;
                    return false;
                }
            }
        }

        static bool Restore(Saved saved){
            if(saved==null || !Alive(saved.Item) || IsHungAppWindow(saved.Item.Handle))return false;
            var p=saved.Place;p.flags|=4;
            return SetWindowPlacement(saved.Item.Handle,ref p);
        }

        internal static bool Undo(){
            if(GameMode.On)return false;
            lock(historyLock){
                while(history.Count>0){
                    HistoryEntry entry=history[0];
                    history.RemoveAt(0);
                    bool any=false;
                    for(int i=0;i<entry.Saved.Length;i++)
                        if(Restore(entry.Saved[i]))any=true;
                    if(!any)continue;
                    if(entry.UndoExtra!=null){
                        try{entry.UndoExtra();}
                        catch(Exception ex){Program.Log("Flash undo extra "+ex.GetType().Name);}
                    }
                    LastReason="ok";
                    return true;
                }
            }
            LastReason="nothing";
            return false;
        }

        internal static void AttachLastUndoExtra(Action extra){
            if(extra==null)return;
            lock(historyLock){
                if(history.Count>0)history[0].UndoExtra=extra;
            }
        }

        static void PushHistory(HistoryEntry entry){
            lock(historyLock){
                history.Insert(0,entry);
                while(history.Count>HistoryLimit)history.RemoveAt(history.Count-1);
            }
        }

        static Task<ArrangeResult> EnsureReadyAsync(Saved saved){
            if(!saved.WasMinimized && !saved.WasMaximized)return Task.FromResult(OkResult());
            return Task.Run(delegate{
                if(GameMode.On)return Fail("game-mode");
                if(!SameInstance(saved))return Fail(DeadReason(saved));
                IntPtr h=saved.Item.Handle;
                // Restore minimized/maximized windows first, then wait for the
                // placement state to settle without blocking the UI thread.
                NativeMethods.ShowWindowAsync(h,9);
                var watch=Stopwatch.StartNew();
                while(watch.ElapsedMilliseconds<900){
                    if(GameMode.On)return Fail("game-mode");
                    if(!SameInstance(saved))return Fail(DeadReason(saved));
                    Placement p=new Placement{size=Marshal.SizeOf(typeof(Placement))};
                    if(GetWindowPlacement(h,ref p) && p.show==1 && !IsIconic(h) && !IsZoomed(h))
                        return OkResult();
                    Thread.Sleep(25);
                }
                return Fail("state-timeout");
            });
        }

        static Task<MoveOutcome> MoveAndVerifyAsync(Saved saved,Rectangle goal){
            return Task.Run(delegate{
                IntPtr h=saved.Item.Handle;
                Rectangle initial=VisibleBounds(h);
                if(GameMode.On)return new MoveOutcome{Reason="game-mode",LastBounds=initial};
                if(!SameInstance(saved))return new MoveOutcome{Reason=DeadReason(saved),LastBounds=initial};
                if(IsHungAppWindow(h))return new MoveOutcome{Reason="not-responding",LastBounds=initial};
                Rectangle before=initial;
                bool sentMoved=false;
                Rectangle last=initial;
                for(int attempt=0;attempt<2;attempt++){
                    if(GameMode.On)return new MoveOutcome{Moved=sentMoved,Reason="game-mode",LastBounds=last};
                    if(!SameInstance(saved))return new MoveOutcome{Moved=sentMoved,Reason=DeadReason(saved),LastBounds=last};
                    Rectangle outer=OuterForVisible(h,goal);
                    bool sent=SetWindowPos(h,IntPtr.Zero,outer.Left,outer.Top,outer.Width,outer.Height,0x4014);
                    if(!sent){
                        if(attempt==0)continue;
                        return new MoveOutcome{Moved=sentMoved,Reason="denied",LastBounds=last};
                    }
                    if(!SameInstance(saved))return new MoveOutcome{Moved=sentMoved,Reason=DeadReason(saved),LastBounds=last};
                    Thread.Sleep(12);
                    Rectangle applied=VisibleBounds(h);
                    last=applied;
                    if(!applied.IsEmpty && !Near(applied,before,verifyTolerance))sentMoved=true;
                    if(Near(applied,goal,verifyTolerance))
                        return new MoveOutcome{Ok=true,Moved=sentMoved,Reason="ok",LastBounds=applied};
                    var watch=Stopwatch.StartNew();
                    while(watch.ElapsedMilliseconds<170){
                        if(GameMode.On)return new MoveOutcome{Moved=sentMoved,Reason="game-mode",LastBounds=last};
                        if(!SameInstance(saved))return new MoveOutcome{Moved=sentMoved,Reason=DeadReason(saved),LastBounds=last};
                        Rectangle current=VisibleBounds(h);
                        last=current;
                        if(Near(current,goal,verifyTolerance)){
                            if(!Near(current,before,verifyTolerance))sentMoved=true;
                            return new MoveOutcome{Ok=true,Moved=sentMoved,Reason="ok",LastBounds=current};
                        }
                        if(!current.IsEmpty && !Near(current,applied,4)){
                            if(ClampedAtGoal(current,goal)){
                                // The window manager clamped the requested rect (max/min track size
                                // or work area). That is a constraint, not the user taking over.
                                applied=current;
                            } else if(!Near(current,goal,8) && watch.ElapsedMilliseconds>=60){
                                // A second move away from the rect we applied, and not toward
                                // the target, means the user took over; never fight that move.
                                return new MoveOutcome{Moved=sentMoved,UserMoved=true,Reason="user-moved",LastBounds=current};
                            }
                        }
                        Thread.Sleep(20);
                    }
                    Rectangle final=VisibleBounds(h);
                    last=final;
                    if(Near(final,goal,verifyTolerance))return new MoveOutcome{Ok=true,Moved=sentMoved,Reason="ok",LastBounds=final};
                    if(ClampedAtGoal(final,goal))
                        return new MoveOutcome{Moved=true,Reason="constraints",LastBounds=final};
                    if(!final.IsEmpty && !Near(final,applied,4) && !Near(final,goal,8))
                        return new MoveOutcome{Moved=sentMoved,UserMoved=true,Reason="user-moved",LastBounds=final};
                    if(attempt==0 && Near(final,before,verifyTolerance))
                        return new MoveOutcome{Moved=false,Reason="fixed-or-denied",LastBounds=final};
                    if(attempt==1)
                        return new MoveOutcome{Moved=(sentMoved || !Near(final,before,verifyTolerance)),Reason="constraints",LastBounds=final};
                    if(Near(final,before,verifyTolerance))
                        return new MoveOutcome{Moved=false,Reason="fixed-or-denied",LastBounds=final};
                }
                return new MoveOutcome{Moved=sentMoved,Reason="timeout",LastBounds=last};
            });
        }

        static Task<bool> RestoreIfControlledAsync(Saved saved,Rectangle goal){
            return Task.Run(delegate{
                if(!SameInstance(saved))return false;
                IntPtr h=saved.Item.Handle;
                if(IsHungAppWindow(h))return false;
                // Only roll back a window that is still where this operation put it.
                // If the user moved it meanwhile, leave their position alone.
                if(!Near(VisibleBounds(h),goal,8))return false;
                var p=saved.Place;p.flags|=4;
                return SetWindowPlacement(h,ref p);
            });
        }

        static Task RestorePreparedStateAsync(Saved saved){
            return Task.Run(delegate{
                if(saved==null || (!saved.WasMinimized && !saved.WasMaximized))return;
                if(!SameInstance(saved) || IsHungAppWindow(saved.Item.Handle))return;
                var p=saved.Place;p.flags|=4;
                SetWindowPlacement(saved.Item.Handle,ref p);
            });
        }

        // Backwards-compatible synchronous entry for callers/tests that ran on 2.6.0.
        // UI code must call ArrangeInAsync so waiting never blocks the message loop.
        internal static bool Arrange(FlashItem item,int mode,FlashItem partner,bool focus){
            if(GameMode.On || mode<1 || mode>3)return false;
            try{
                return ArrangeInAsync(item,mode,partner,focus,50,false,null,null).GetAwaiter().GetResult().Ok;
            }catch(Exception ex){
                LastReason="exception";
                Program.Log("Flash arrange "+ex.GetType().Name);
                return false;
            }
        }

        internal static Task<ArrangeResult> ArrangeAsync(FlashItem item,int mode,FlashItem partner,bool focus,int split,bool swapped){
            return ArrangeInAsync(item,mode,partner,focus,split,swapped,null,null);
        }

        internal static async Task<ArrangeResult> ArrangeInAsync(FlashItem item,int mode,FlashItem partner,bool focus,
            int split,bool swapped,Rectangle? workOverride,Action undoExtra){
            await operationGate.WaitAsync().ConfigureAwait(false);
            try{
                return await ArrangeCoreAsync(item,mode,partner,focus,split,swapped,workOverride,undoExtra).ConfigureAwait(false);
            }finally{
                operationGate.Release();
            }
        }

        static async Task<ArrangeResult> ArrangeCoreAsync(FlashItem item,int mode,FlashItem partner,bool focus,
            int split,bool swapped,Rectangle? workOverride,Action undoExtra){
            if(GameMode.On)return Fail("game-mode");
            if(item==null || mode<1 || mode>3)return Fail("invalid");
            if(partner!=null && partner.Handle==item.Handle)return Fail("same-window");
            split=NormalizeSplit(split);
            string why;
            Saved left=Capture(item,out why);
            if(left==null)return Fail(why);
            Saved right=null;
            if(partner!=null){
                right=Capture(partner,out why);
                if(right==null)return Fail(why);
            }
            if(swapped && right!=null){Saved swap=left;left=right;right=swap;}
            Rectangle work=workOverride.HasValue?workOverride.Value:left.MonitorWork;
            if(work.Width<40 || work.Height<40)work=left.MonitorWork;

            ArrangeResult readyLeft=await EnsureReadyAsync(left).ConfigureAwait(false);
            if(!readyLeft.Ok)return readyLeft;
            if(right!=null){
                ArrangeResult readyRight=await EnsureReadyAsync(right).ConfigureAwait(false);
                if(!readyRight.Ok){
                    await RestorePreparedStateAsync(left).ConfigureAwait(false);
                    return readyRight;
                }
            }

            Rectangle goalLeft,goalRight=Rectangle.Empty;
            if(right!=null)PairLayout(work,split,false,out goalLeft,out goalRight);
            else goalLeft=LayoutSplit(work,mode,split);

            MoveOutcome moveLeft=await MoveAndVerifyAsync(left,goalLeft).ConfigureAwait(false);
            if(!moveLeft.Ok){
                if(moveLeft.Moved && !moveLeft.UserMoved)
                    await RestoreIfControlledAsync(left,moveLeft.LastBounds.IsEmpty?goalLeft:moveLeft.LastBounds).ConfigureAwait(false);
                else if(!moveLeft.Moved)
                    await RestorePreparedStateAsync(left).ConfigureAwait(false);
                return Fail(moveLeft.Reason);
            }
            if(right!=null){
                MoveOutcome moveRight=await MoveAndVerifyAsync(right,goalRight).ConfigureAwait(false);
                if(!moveRight.Ok){
                    if(moveRight.Moved && !moveRight.UserMoved)
                        await RestoreIfControlledAsync(right,moveRight.LastBounds.IsEmpty?goalRight:moveRight.LastBounds).ConfigureAwait(false);
                    else if(!moveRight.Moved)
                        await RestorePreparedStateAsync(right).ConfigureAwait(false);
                    if(moveLeft.Moved)
                        await RestoreIfControlledAsync(left,goalLeft).ConfigureAwait(false);
                    else
                        await RestorePreparedStateAsync(left).ConfigureAwait(false);
                    return Fail(moveRight.Reason);
                }
            }

            PushHistory(new HistoryEntry{Saved=right==null?new[]{left}:new[]{left,right},UndoExtra=undoExtra});
            if(focus && Alive(item)){
                // WinUtil.Focus's same-process branch assumes it runs on the UI thread
                // and taps Alt to force activation. ArrangeCore resumes on a worker
                // thread; tapping Alt at our own window from there would put its
                // message queue into menu mode and stall the caller's message pump.
                uint ownerPid;GetWindowThreadProcessId(item.Handle,out ownerPid);
                if(ownerPid!=(uint)Process.GetCurrentProcess().Id){
                    try{WinUtil.Focus(item.Handle);}catch(Exception){}
                }
            }
            LastReason="ok";
            return OkResult();
        }
    }
}