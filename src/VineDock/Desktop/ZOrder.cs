using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    // A visible higher layer takes precedence over a lower window's raise request.
    internal static class ZOrder
    {
        internal const int LayerDock = 100;    // the dock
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

        static readonly Dictionary<Form, int> layers = new Dictionary<Form, int>();

        internal static void Assign(Form f, int layer)
        {
            if (f == null || f.IsDisposed) return;
            if (!layers.ContainsKey(f)) f.Disposed += WindowDisposed;
            layers[f] = layer;
        }

        static void WindowDisposed(object sender, EventArgs e)
        {
            Forget((Form)sender);
        }

        internal static void Forget(Form f)
        {
            if (f != null && layers.Remove(f)) f.Disposed -= WindowDisposed;
        }

        internal static void KeepOnTop(Form f)
        {
            if (f == null || f.IsDisposed || !f.IsHandleCreated || !f.Visible || ScreenCapture.Capturing) return;
            int wanted;
            if (!layers.TryGetValue(f, out wanted)) wanted = LayerDock;
            foreach (var slot in layers)
            {
                // The small island must not prevent the bar itself from being raised.
                if (slot.Value <= wanted || slot.Value == LayerIsland) continue;
                Form other = slot.Key;
                if (!other.IsDisposed && other.IsHandleCreated && other.Visible) return;
            }
            Raise(f);
        }

        // Puts a window on top without moving or activating it, and does nothing at all when
        // it is already there: a needless call is one more recomposition of the layers below.
        static void Raise(Form f)
        {
            if(f is TopBar){StackBar(f.Handle);return;}
            bool topmost = (GetWindowLong(f.Handle, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0;
            if(topmost && Above(f.Handle)==IntPtr.Zero)return;
            SetWindowPos(f.Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }
    }
}
