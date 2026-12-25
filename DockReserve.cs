using System;
using System.Drawing;

namespace VineDock {
    internal static class DockReserve {
        static readonly DesktopStrip strip=new DesktopStrip(false,"VineDockDockAppBar",
            ()=>DockForm.DockScreen.Bounds);
        internal static uint Message {get{return strip.Message;}}
        internal static bool Attached {get{return strip.Attached;}}
        internal static bool Positioned {get{return strip.Positioned;}}
        internal static string Timings {get{return " attachMs="+strip.AttachMs+" queryMs="+strip.QueryMs+" setMs="+strip.SetMs;}}
        internal static void Set(IntPtr hwnd,Rectangle screen,int thickness){strip.Set(hwnd,screen,thickness);}
        internal static void Detach(IntPtr hwnd){strip.Detach(hwnd);}
        internal static void Forget(){strip.Forget();}
        internal static void Recheck(){strip.Recheck();}
        internal static void HandleCallback(int reason){if(reason==1)strip.Recheck();}
    }
}
