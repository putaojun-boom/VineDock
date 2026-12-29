using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock {
    internal sealed class LayoutRequests {
        int? last;
        internal bool Pending {get{return last.HasValue;}}
        internal void Push(int now){last=now;}
        internal bool Take(int now,bool playing){
            if(playing||!last.HasValue||!Fullscreen.Due(now,last.Value,220))return false;
            last=null;return true;
        }
    }

    sealed partial class DockForm {
        readonly LayoutRequests layoutRequests=new LayoutRequests();
        readonly Timer layoutTimer=new Timer{Interval=225};
        readonly Timer focusTimer=new Timer{Interval=55};
        static readonly uint shellNotice=Win32.RegisterWindowMessage("SHELLHOOK");
        [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr window);
        [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(IntPtr window);
        IntPtr shellListener;
        bool secondCheck;
        internal static bool InterestingShellEvent(int code,bool active,bool manual){
            if(manual)return false;
            // HSHELL_WINDOWACTIVATED / HSHELL_RUDEAPPACTIVATED / HSHELL_WINDOWDESTROYED
            return code==4||code==0x8004||(code==2&&active);
        }
        void ListenForTransitions(){
            if(shellListener==IntPtr.Zero && shellNotice!=0){
                try{if(RegisterShellHookWindow(Handle))shellListener=Handle;}
                catch(EntryPointNotFoundException){} // keep timer polling
            }
        }
        protected override void OnHandleDestroyed(EventArgs e){
            if(shellListener!=IntPtr.Zero){
                try{DeregisterShellHookWindow(shellListener);}catch(EntryPointNotFoundException){}
                shellListener=IntPtr.Zero;
            }
            base.OnHandleDestroyed(e);
        }
        bool immediateFocusPosted;
        internal static bool CheckImmediately(int code,IntPtr changed,IntPtr active){
            if(changed==IntPtr.Zero)return false;
            if(active==IntPtr.Zero)return code==0x8004;
            return (code==2 && changed==active) || ((code==4 || code==0x8004) && changed!=active);
        }
        void QueueFocusCheck(int code, IntPtr changed){
            layerCheckAt=null;
            if (!sessionPaused && !GameMode.On && animTimer.Enabled && animTimer.Interval > 50 && ShowDockOn)
                animTimer.Interval=16;
            secondCheck=true;
            // Shell notifications can arrive in a burst while Explorer is still
            // destroying a window. Read the actual foreground on the next UI turn.
            // The normal timer is retained for throttled samples and handovers.
            if(!immediateFocusPosted && CheckImmediately(code,changed,Fullscreen.ActiveWindow)){
                immediateFocusPosted=true;
                try {
                    BeginInvoke((Action)delegate {
                        immediateFocusPosted=false;
                        if(IsDisposed || Program.QuitRequested || GameMode.UserHeld)return;
                        try{
                            if(Fullscreen.Active)Fullscreen.VerifyStillActive();
                            else if(code==0x8004)Fullscreen.Update();
                        }catch(Exception ex){Program.Log(ex);}
                    });
                }catch(InvalidOperationException){immediateFocusPosted=false;}
            }
            // A new shell message takes priority over a pending grace deadline.
            if(focusTimer.Interval!=55)focusTimer.Interval=55;
            if(!focusTimer.Enabled)focusTimer.Start();
        }
        void CheckFocus(object sender,EventArgs e){
            focusTimer.Stop();
            if(IsDisposed||Program.QuitRequested||GameMode.UserHeld)return;
            try{
                // Notifications only wake the existing detector. Re-read the real
                // foreground and PID, including on late and duplicated messages.
                if(Fullscreen.Active)Fullscreen.VerifyStillActive();else Fullscreen.Update();
                if(secondCheck && !Fullscreen.Active){
                    secondCheck=false;focusTimer.Interval=55;focusTimer.Start();
                }
            }catch(Exception ex){Program.Log(ex);}
        }
        // A system notification always supersedes the cheap post-resume check.
        bool verifyResumedDock;
        System.Drawing.Rectangle resumedScreen;
        long resumeFitMs,resumeDrawMs,resumeShowMs;
        bool resumeEarly;
        internal static bool CanShowFirst(bool taskbarHidden,bool presented,bool game){
            // With the Windows taskbar visible, FitCanvas depends on the final work area. With it
            // hidden, FitCanvas only reads the monitor bounds, which are already live while a
            // display-change refresh is still queued (a fullscreen game usually switches the display
            // mode back on exit). Showing before the appbar is registered keeps Show() at ~10 ms;
            // registering first makes Explorer reflow the desktop and Show() wait 180-380 ms.
            return taskbarHidden && presented && !game;
        }
        internal void RequestLayoutRefresh(){
            if(IsDisposed||Program.QuitRequested||!IsHandleCreated)return;
            if(InvokeRequired){
                try{BeginInvoke((Action)RequestLayoutRefresh);}catch(InvalidOperationException){}
                return;
            }
            verifyResumedDock=false;
            layoutRequests.Push(Environment.TickCount);
            layoutTimer.Stop();
            if(!GameMode.On)layoutTimer.Start();
        }
        void RefreshDesktopLayout(object sender,EventArgs e){
            layoutTimer.Stop();
            if(IsDisposed||Program.QuitRequested||GameMode.On)return;
            if(!layoutRequests.Take(Environment.TickCount,false)){
                if(layoutRequests.Pending)layoutTimer.Start();
                return;
            }
            var sw=Stopwatch.StartNew();
            try{
                Fullscreen.Update();
                if(GameMode.On || Fullscreen.StepAside){
                    layoutRequests.Push(Environment.TickCount);
                    if(!GameMode.On)layoutTimer.Start();
                    return;
                }
                bool checkOnly=verifyResumedDock && ShowDockOn && Visible && hideTaskbar &&
                    dockReserved && DockReserve.Positioned && DockScreen.Bounds==resumedScreen &&
                    surface!=null && surface.LastPresentOk && surface.Width==Width && surface.Height==Height;
                verifyResumedDock=false;
                if(checkOnly){
                    TaskbarControl.EnsureHidden();
                    DockReserve.Recheck();
                    KeepOnTop(this);
                }else Reassert();
                var bar=TopBar.Current;
                if(bar!=null&&!bar.IsDisposed){bar.Reposition();KeepOnTop(bar);}
                var board=VineWidget.Program.Board;
                if(!GameMode.On && board!=null&&!board.IsDisposed&&WidgetCfg.AnyVisible){
                    board.Reposition();
                    if(!GameMode.On && !board.Visible)board.Show();
                }
            }catch(Exception ex){Program.Log(ex);}
            finally{Program.Slow("desktop layout",sw);}
        }
        // Capture only the geometry the board was actually using before the game.
        RectangleForCards cardScreen;
        struct RectangleForCards {
            public System.Drawing.Rectangle Bounds;
            public string Device;
        }
        internal static bool CanRestoreBeforeReserve(bool shown,bool sameDisplay,bool playing){
            // A queued layout refresh no longer matters when the primary display still has the
            // geometry the cached card frames were painted for.
            return shown && sameDisplay && !playing;
        }
        internal static bool CardDisplayUnchanged(string device,System.Drawing.Rectangle bounds,Screen primary){
            return device!=null && primary!=null &&
                primary.DeviceName==device && primary.Bounds==bounds;
        }
        long earlyCardMs;
        bool earlyCardDisplay;
        internal static bool ClosedTransient(Item item){
            if(item.Section!=4 || item.Kind!=Kind.App || item.Fixed || item.Entry!=null ||
                item.BackgroundOnly || item.Handles.Count==0)return false;
            foreach(var hwnd in item.Handles)if(NativeMethods.IsWindow(hwnd))return false;
            return true;
        }
        int PruneClosedWindows(){
            if(dragItem!=null)return 0;
            int removed=items.RemoveAll(delegate(Item item){
                if(!ClosedTransient(item))return false;
                item.ReleaseSizes();
                return true;
            });
            if(removed>0){
                for(int i=0;i<items.Count;i++){
                    Item it=items[i];
                    it.SepBefore=i>0 && (items[i-1].Section!=it.Section || (it.Entry!=null && it.Entry.SepBefore));
                }
                hoverIndex=labelIndex=-1;
                KbExit();
                rebuiltSnap=null;
                DockScan.Kick();
            }
            return removed;
        }
        int removedOnReturn;
        void RestoreAutomaticDock(Stopwatch elapsed,ref long reserved,bool resumeBoard=false){
            if(!ShowDockOn||Visible||GameMode.On||Fullscreen.StepAside||!IsHandleCreated)return;
            resumeEarly=false;
            resumeDrawMs=resumeShowMs=0;
            // Do not build the first frame from a dead, unpinned game window.
            removedOnReturn=PruneClosedWindows();
            FitCanvas();
            resumeFitMs=elapsed.ElapsedMilliseconds;
            // An invisible appbar is not yet contributing to the monitor work area.
            // Show the already-painted dock before registering it with Explorer, so
            // visibility and position do not each trigger a separate shell layout.
            wasBusy=false;
            bool cardSame=CardDisplayUnchanged(cardScreen.Device,cardScreen.Bounds,Screen.PrimaryScreen);
            // A display-change refresh queued while the game owned the screen (a fullscreen game
            // usually switches the display mode back on exit) no longer blocks the early show: with
            // the taskbar hidden FitCanvas depends only on the live monitor bounds, and the queued
            // refresh still re-checks the final layout afterwards.
            if(hideTaskbar){
                Redraw();
                resumeDrawMs=elapsed.ElapsedMilliseconds-resumeFitMs;
                if(CanShowFirst(hideTaskbar,surface!=null && surface.LastPresentOk,GameMode.On)){
                    long beforeShow=elapsed.ElapsedMilliseconds;
                    Show();
                    resumeShowMs=elapsed.ElapsedMilliseconds-beforeShow;
                    resumeEarly=Visible;
                }
            }
            if(GameMode.On){if(Visible)Hide();return;}
            if(resumeBoard && resumeEarly && cardSame){
                var board=VineWidget.Program.Board;
                if(CanRestoreBeforeReserve(resumeEarly,cardSame,GameMode.On) &&
                    board!=null && board.CanRestoreFrames()){
                    // The card windows have their own screen coordinates. Show the
                    // cached frames before Explorer begins changing the work area.
                    long started=elapsed.ElapsedMilliseconds;
                    try{board.ResumeCards();earlyCardDisplay=board.Visible;}
                    catch(Exception ex){Program.Log(ex);}
                    earlyCardMs=elapsed.ElapsedMilliseconds-started;
                }
            }
            if(GameMode.On){if(Visible)Hide();return;}
            long beforeReserve=elapsed.ElapsedMilliseconds;
            UpdateReservation();
            reserved=resumeFitMs+elapsed.ElapsedMilliseconds-beforeReserve;
            if(!resumeEarly){
                if(!hideTaskbar)FitCanvas();
                long beforeDraw=elapsed.ElapsedMilliseconds;
                Redraw();
                resumeDrawMs+=elapsed.ElapsedMilliseconds-beforeDraw;
                if(GameMode.On)return;
                long beforeShow=elapsed.ElapsedMilliseconds;
                Show();
                resumeShowMs=elapsed.ElapsedMilliseconds-beforeShow;
            }
            KeepOnTop(this);
        }
    }
}
