using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    // The single authority for window stacking.
    //
    // Every surface used to raise itself from its own timer: the dock and the top bar from
    // the 2 s watchdog, the island every 900 ms, the screenshot overlay every 450 ms. Any
    // two of them undid each other on the next tick, and every reversal made Windows
    // recomposite the translucent layers, so the screen visibly flashed while a screenshot
    // was open. The fix is not another timer: a window states the layer it belongs to and
    // this class decides the order once, refusing to lift a window past a visible window of
    // a higher layer.
    internal static class ZOrder
    {
        internal const int LayerDock = 100;    // the dock
        internal const int LayerPopup = 200;   // menus, panels, previews
        internal const int LayerOverlay = 300; // launchpad, screenshot overlay
        internal const int LayerChrome = 400;  // the top bar: stays above the launchpad

        internal const int LayerIsland = 500;
        const string IslandTag="VineDock.ActiveIsland";
        internal const string IslandCaption="VineDock.Island.Window";
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string text);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        const uint Placement=SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER;
        static IntPtr Above(IntPtr h){
            // Invisible tool windows are not occluders. Never reorder just to pass one.
            for(int i=0;i<128;i++){
                h=GetWindow(h,GW_HWNDPREV);
                if(h==IntPtr.Zero || (IsWindowVisible(h) && !IsIconic(h)))break;
            }
            return h;
        }
        internal static void StackBar(IntPtr bar){
            StackBarForCaption(bar,IslandCaption);
        }
        internal static void StackBarForCaption(IntPtr bar,string caption){
            if(bar==IntPtr.Zero || string.IsNullOrEmpty(caption))return;
            IntPtr island=FindWindow(null,caption);
            if(island==IntPtr.Zero || !IsWindowVisible(island) || GetProp(island,IslandTag)==IntPtr.Zero){
                if((GetWindowLong(bar,GWL_EXSTYLE)&WS_EX_TOPMOST)==0)
                    SetWindowPos(bar,HWND_TOPMOST,0,0,0,0,Placement);
                return;
            }
            // Maintain an ordered pair in the topmost band. A third window above
            // both is not a reason to shuffle the pair on every heartbeat.
            bool barTop=(GetWindowLong(bar,GWL_EXSTYLE)&WS_EX_TOPMOST)!=0;
            bool islandTop=(GetWindowLong(island,GWL_EXSTYLE)&WS_EX_TOPMOST)!=0;
            if(barTop && islandTop){
                IntPtr p=bar;
                for(int i=0;i<128;i++){
                    p=GetWindow(p,GW_HWNDPREV);
                    if(p==island)return;
                    if(p==IntPtr.Zero)break;
                }
            }
            if(!islandTop || Above(island)==bar)
                SetWindowPos(island,HWND_TOPMOST,0,0,0,0,Placement);
            if(Above(bar)!=island || (GetWindowLong(bar,GWL_EXSTYLE)&WS_EX_TOPMOST)==0)
                SetWindowPos(bar,island,0,0,0,0,Placement);
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr h,string name,IntPtr value);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h,string name);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h,string name);
        internal static void TagIsland(IntPtr h,bool active){
            if(active)SetProp(h,IslandTag,new IntPtr(1));else RemoveProp(h,IslandTag);
        }

        const uint GW_HWNDPREV = 3;
        const int GWL_EXSTYLE = -20;
        const int WS_EX_TOPMOST = 0x00000008;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        const uint SWP_NOSIZE = 0x0001;
        const uint SWP_NOMOVE = 0x0002;
        const uint SWP_NOACTIVATE = 0x0010;
        const uint SWP_NOOWNERZORDER = 0x0200;

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        static extern int GetWindowLong(IntPtr hwnd, int index);

        sealed class Slot
        {
            internal int Layer = LayerDock;
            internal int Seq;
        }

        static readonly Dictionary<Form, Slot> slots = new Dictionary<Form, Slot>();
        static readonly List<Form> pending = new List<Form>();
        static int seq;

        // Which layer a window belongs to. Called once, when the window is created.
        internal static void Assign(Form f, int layer)
        {
            if (f == null) return;
            Slot s;
            if (!slots.TryGetValue(f, out s)) slots[f] = s = new Slot { Seq = ++seq };
            s.Layer = layer;
        }

        internal static void Forget(Form f)
        {
            if (f == null) return;
            slots.Remove(f);
            pending.Remove(f);
        }

        static int LayerOf(Form f)
        {
            Slot s;
            return slots.TryGetValue(f, out s) ? s.Layer : LayerDock;
        }

        // A window that never called Assign belongs to no layer here, which means it manages
        // its own placement as it always did: it sorts last so it stays above the layers.
        static int SeqOf(Form f)
        {
            Slot s;
            return slots.TryGetValue(f, out s) ? s.Seq : int.MaxValue;
        }

        // "This window belongs on top." Recorded here, applied by Settle.
        internal static void Need(Form f)
        {
            if (f == null || f.IsDisposed) return;
            if (!pending.Contains(f)) pending.Add(f);
        }

        internal static void Settle()
        {
            if (pending.Count == 0) return;
            if (ScreenCapture.Capturing) { pending.Clear(); return; }

            int ceiling = int.MinValue;
            foreach (var kv in slots)
            {
                Form g = kv.Key;
                if (g == null || g.IsDisposed || !g.IsHandleCreated || !g.Visible) continue;
                // A small island must not prevent the bar itself from being raised.
                if(kv.Value.Layer==LayerIsland)continue;
                if (kv.Value.Layer > ceiling) ceiling = kv.Value.Layer;
            }

            int wanted = int.MinValue;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                Form f = pending[i];
                if (f == null || f.IsDisposed || !f.IsHandleCreated) { pending.RemoveAt(i); continue; }
                int l = LayerOf(f);
                if (l > wanted) wanted = l;
            }
            if (wanted == int.MinValue || wanted < ceiling) { pending.Clear(); return; }

            var act = new List<Form>(pending.Count);
            for (int i = 0; i < pending.Count; i++)
            {
                Form f = pending[i];
                if (f != null && !f.IsDisposed && f.IsHandleCreated && LayerOf(f) == wanted) act.Add(f);
            }
            pending.Clear();
            act.Sort((a, b) => SeqOf(a).CompareTo(SeqOf(b)));
            for (int i = 0; i < act.Count; i++) Raise(act[i]);
        }

        // Puts a window on top without moving or activating it, and does nothing at all when
        // it is already there: a needless call is one more recomposition of the layers below.
        static void Raise(Form f)
        {
            if (f == null || !f.IsHandleCreated || !f.Visible) return;
            if(f is TopBar){StackBar(f.Handle);return;}
            bool topmost = (GetWindowLong(f.Handle, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;
            if(topmost && Above(f.Handle)==IntPtr.Zero)return;
            SetWindowPos(f.Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }
    }
}
