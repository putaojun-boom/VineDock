using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace VineDock {
    // Both executables can read the last painted gap without a timer, disk access or a screen capture.
    internal static class IslandLayout {
        internal const string Caption="VineDock.TopBar.Layout.222";
        const string Key="VineDock.Layout.Gap";
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string name);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SetProp(IntPtr hwnd,string key,IntPtr value);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr GetProp(IntPtr hwnd,string key);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
        internal static void Publish(IntPtr bar,int from,int to){
            int lo=Math.Max(1,Math.Min(65535,from));
            int hi=Math.Max(1,Math.Min(65535,to));
            SetProp(bar,Key,new IntPtr((hi<<16)|lo));
        }
        internal static bool Read(Rectangle screen, int height, out int lo,out int hi){
            lo=hi=0;
            IntPtr bar=IntPtr.Zero;
            // A hidden bar (full screen, display change or old instance) can
            // precede the live one in Z order. Only use a visible published gap.
            for(int i=0;i<16;i++){
                IntPtr candidate=FindWindowEx(IntPtr.Zero,bar,null,Caption);
                if(candidate==IntPtr.Zero || candidate==bar) break;
                bar=candidate;
                if(!IsWindowVisible(bar)) continue;
                Win32.RECT bounds;
                if (!NativeMethods.GetWindowRect(bar, out bounds) || bounds.Left != screen.Left ||
                    bounds.Top != screen.Top || bounds.Right != screen.Right || bounds.Bottom != screen.Top + height) continue;
                int packed=unchecked((int)GetProp(bar,Key).ToInt64());
                if(packed==0) continue;
                lo=packed&65535;hi=(packed>>16)&65535;
                return true;
            }
            return false;
        }
        // Ignore tiny expansions in the free area. Contractions are applied immediately.
        internal static int StableEdge(int prior,int next,int slack){
            return prior>0 && next>prior && next-prior<=slack?prior:next;
        }
        // X is the panel's client origin, Y is the vertical offset when even the compact view cannot fit.
        internal static Point Place(int screen,int width,int compact,int preferred,int lo,int hi,int height){
            int limit=Math.Max(0,screen-width);
            preferred=Math.Max(0,Math.Min(limit,preferred));
            int a=Math.Max(0,lo-(width-compact)/2);
            int b=Math.Min(limit,hi-(width+compact+1)/2);
            if(a>b)return new Point(preferred,height);
            return new Point(Math.Max(a,Math.Min(b,preferred)),0);
        }
    }
}
