using System;
using System.Drawing;

namespace VineDock {
    internal static class TopBarReserve {
        static readonly DesktopStrip strip=new DesktopStrip(true,"VineDockTopBarAppBar",
            ()=>TopBar.BarScreen().Bounds);
        internal static uint Message {get{return strip.Message;}}
        internal static bool Attached {get{return strip.Attached;}}
        internal static void Set(IntPtr hwnd,Rectangle screen,int thickness){strip.Set(hwnd,screen,thickness);}
        internal static void Detach(IntPtr hwnd){strip.Detach(hwnd);}
        internal static void Forget(){strip.Forget();}
        internal static void Recheck(){strip.Recheck();}
        internal static void HandleCallback(int reason){if(reason==1)strip.Recheck();}
    }
}
