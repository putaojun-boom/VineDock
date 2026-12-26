using System;
using System.Runtime.InteropServices;

namespace VineDock
{
    // Manual quiet mode for the desktop shell. The mode only turns on when the user asks for it:
    //   - manual: the 「游戏模式」 button on the desktop card, the Settings action, or the shortcut;
    //   - focus: a timed quiet session started by hand from Settings (25/45/60/90 minutes).
    //
    // There is intentionally no automatic source: fullscreen apps, process-name lists and game
    // launchers never toggle this mode. Fullscreen apps are handled separately by Fullscreen.Active
    // so the dock and bar can step aside for videos without suspending the whole shell.
    //
    // When it turns on, two things happen; both are reversed the moment the last source lets go:
    //   1. The process drops to the idle priority class. The scheduler then hands every cycle the other
    //      application wants to it: whatever VineDock still does cannot take a frame away.
    //   2. Every periodic worker parks itself: the window scan, the icon list refresh, the window-pixel
    //      sampler, the window clamp and the menu bar stop running, and the dock's own loop slows to a watch.
    //
    // The process deliberately stays resident instead of entering Windows' background mode: that mode trims
    // the working set to a few megabytes, and every wake-up then pays for page faults that cost more CPU than
    // the parked workers ever did.
    internal static class GameMode
    {
        [DllImport("kernel32.dll")] static extern bool SetPriorityClass(IntPtr process, uint priorityClass);
        [DllImport("kernel32.dll")] static extern uint GetPriorityClass(IntPtr process);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();

        const uint Idle = 0x00000040;
        const uint Normal = 0x00000020;

        static readonly IntPtr self = GetCurrentProcess();
        static volatile bool on, manual, focus, silent = true;
        static long focusDeadlineMs;
        static object focusToken;
        static long NowMs { get { return (long)(System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency); } }
        static System.Threading.Timer focusTimer;
        static readonly object focusLock = new object();
        static uint saved;
        internal static readonly System.Threading.ManualResetEvent DesktopReady=new System.Threading.ManualResetEvent(true);
        static string activeReason = "";
        static long enteredStamp;

        internal static double LastRestoreMs { get { return GameModeLog.LastRestoreMs; } }
        internal static string HeldBy { get { return manual ? "button" : focus ? "focus timer" : "none"; } }

        static volatile int focusChoice;
        internal static readonly int[] FocusMinutesChoices={25,45,60,90};
        internal static int FocusChoice {get{return focusChoice;}}
        internal static int FocusMinutes {get{return FocusMinutesChoices[focusChoice];}}
        internal static bool Silent {get{return silent;}}

        static int Option(string key,int max,int fallback){
            int result;
            return int.TryParse(SetCfg.Get(key),out result) && result>=0 && result<=max ? result : fallback;
        }

        internal static void LoadOptions()
        {
            focusChoice=Option("game-focus-mins",FocusMinutesChoices.Length-1,0);
            silent=SetCfg.GetBool("game-silent",true);
        }

        internal static bool SaveOption(string name,string value){
            if(name!="game-silent" && name!="game-focus-mins")return false;
            SetCfg.StoreOptions(new System.Collections.Generic.Dictionary<string,string>{{name,value}});
            LoadOptions();
            return true;
        }

        // During a manual session no window may be repaired or rearranged.
        internal static bool SkipWindowRepair(IntPtr h){
            return on || h==IntPtr.Zero || Fullscreen.Active || Fullscreen.CoversDisplay(h);
        }

        // Only the dock owns the state handle. If it exits, the island sees the
        // handle disappear at the next check and can resume independently.
        internal const string Channel="Local\\VineDock.Game.Active";
        static System.Threading.EventWaitHandle owner, immersive;
        internal const string ImmersiveChannel=Channel+".VisualOnly";
        internal static void PublishImmersive(bool hidden){
            Publish(immersive,ImmersiveChannel,hidden);
            var island=IslandForm.Instance;
            if(island!=null && !island.IsDisposed && island.IsHandleCreated && !IslandApp.IsIslandProcess){
                try {island.BeginInvoke((Action)delegate {if(!island.IsDisposed)island.SetFullscreenHidden(hidden);});}
                catch(InvalidOperationException){}
            }
        }
        internal static void StartRelay(){
            try{
                owner=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,Channel);
                Publish(owner,Channel,on);
                immersive=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,ImmersiveChannel);
                PublishImmersive(Fullscreen.Active);
            }catch(Exception ex){Program.Log(ex);}
        }
        internal static void Publish(System.Threading.EventWaitHandle state,string name,bool paused){
            if(state==null)return;
            try{
                if(paused)state.Set();else state.Reset();
                System.Threading.EventWaitHandle pulse;
                if(System.Threading.EventWaitHandle.TryOpenExisting(name+".changed",out pulse))using(pulse)pulse.Set();
            }catch(Exception ex){Program.Log(ex);}
        }
        internal static bool ReadRelay(string name){
            try{
                System.Threading.EventWaitHandle state;
                if(System.Threading.EventWaitHandle.TryOpenExisting(name,out state))using(state)return state.WaitOne(0);
            }catch(UnauthorizedAccessException){}catch(System.Threading.WaitHandleCannotBeOpenedException){}
            return false;
        }
        public static bool On { get { return on; } }
        public static bool Manual { get { return manual; } }
        public static bool FocusActive { get { return focus; } }
        // True whenever the user holds the quiet state (button or focus timer).
        internal static bool UserHeld { get { return manual || focus; } }
        internal static long FocusRemainingMs {
            get {
                lock (focusLock) return focus ? Math.Max(0L, focusDeadlineMs - NowMs) : 0;
            }
        }

        // Raised after the flag flips, so surfaces can stop or restart their own timers.
        internal static event Action Changed;

        // The user pressed the button on the desktop card, the Settings action or the shortcut.
        internal static void SetManual(bool value)
        {
            lock (focusLock)
            {
                if (manual == value) return;
                manual = value;
                Apply(value ? "button" : null);
            }
        }
        // Explicit manual entry during a timed focus session wins: cancel the
        // deadline/token first so no queued FocusTick can later restore the desktop.
        internal static void PromoteFocusToManual()
        {
            lock (focusLock)
            {
                bool changed = false;
                if (focusTimer != null) { focusTimer.Dispose(); focusTimer = null; }
                if (focus) { focus = false; focusDeadlineMs = 0; focusToken = null; changed = true; }
                if (!manual) { manual = true; changed = true; }
                if (changed) Apply("button");
                else Raise();
            }
        }
        internal static bool StartFocus(int minutes)
        {
            if (minutes < 1 || minutes > 240) return false;
            int duration = minutes * 60000;
            lock (focusLock)
            {
                if (focusTimer != null) focusTimer.Dispose();
                focusToken = new object();
                focusDeadlineMs = NowMs + duration;
                focus = true;
                focusTimer = new System.Threading.Timer(FocusTick, focusToken, duration, System.Threading.Timeout.Infinite);
                Apply("focus " + minutes + "m");
                return true;
            }
        }
        internal static void StopFocus()
        {
            lock (focusLock)
            {
                if (!focus) return;
                focus = false;
                focusDeadlineMs = 0;
                focusToken = null;
                focusTimer.Dispose();
                focusTimer = null;
                Apply(null);
            }
        }
        static void FocusTick(object state)
        {
            lock (focusLock)
            {
                // Dispose cannot withdraw callbacks already queued for a previous session.
                if (!focus || state != focusToken) return;
                long remaining = focusDeadlineMs - NowMs;
                if (remaining > 0)
                {
                    focusTimer.Change((int)remaining, System.Threading.Timeout.Infinite);
                    return;
                }
                Program.Log("FOCUS timer elapsed");
                StopFocus();
            }
        }
        static void Apply(string reason)
        {
            bool want = manual || focus;
            if (want == on)
            {
                // One source let go while another still holds the mode: nothing has to change on screen.
                Program.Log("GAME held by " + HeldBy);
                Raise();
                return;
            }
            bool wasOn = on;
            on = want;
            DesktopMeter.Reset();
            if(want){enteredStamp=System.Diagnostics.Stopwatch.GetTimestamp();activeReason=reason??HeldBy;}
            if(want)DesktopReady.Reset();else DesktopReady.Set();
            Publish(owner,Channel,want);
            uint prior=saved;
            try
            {
                if (want) { if (saved == 0) saved = GetPriorityClass(self); SetPriorityClass(self, Idle); }
                else {SetPriorityClass(self, saved == 0 ? Normal : saved);saved=0;}
            }
            catch { }
            DockScan.SetParked(want);
            WindowHealth.SetParked(want);
            DockClamp.SetParked(want);
            ScheduleCleanup(want);
            double restoreMs = 0;
            if (!want && wasOn && enteredStamp != 0)
                restoreMs = (System.Diagnostics.Stopwatch.GetTimestamp() - enteredStamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            Program.Log(want
                ? "GAME on (" + reason + "): idle priority, workers parked"
                : "GAME off: priority " + (prior==0?Normal:prior) + " restored, workers resumed");
            if (want) GameModeLog.Write("enter", activeReason);
            else if (wasOn) GameModeLog.Write("restore", activeReason, restoreMs);
            Raise();
        }

        // A callback can already be queued when its timer is disposed. Match
        // the session token as well, including after rapid re-entry.
        static int trims;
        internal static int Trims { get { return System.Threading.Volatile.Read(ref trims); } }
        static readonly object cleanupLock = new object();
        static System.Threading.Timer cleanup;
        static object session;

        static void ScheduleCleanup(bool entering)
        {
            lock (cleanupLock)
            {
                if (cleanup != null) cleanup.Dispose();
                cleanup = null;
                session = entering ? new object() : null;
                if (entering) cleanup = new System.Threading.Timer(Cleanup, session, 1500, System.Threading.Timeout.Infinite);
            }
        }

        static void Cleanup(object token)
        {
            lock (cleanupLock)
            {
                if (!on || token == null || token != session) return;
                cleanup.Dispose();
                cleanup = null;
                session = null;
                // Keep the working set resident so desktop return does not fault it back in.
                GC.Collect(2, GCCollectionMode.Optimized, false);
                System.Threading.Interlocked.Increment(ref trims);
            }
        }

        static void Raise()
        {
            Action c = Changed;
            if (c != null) foreach (Action handler in c.GetInvocationList())
                try { handler(); } catch (Exception ex) { Program.Log(ex); }
        }
    }
}