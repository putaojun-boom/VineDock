using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace VineDock {
    // Each edge has its own owner. Explorer notifies both owners after either
    // edge is set, including when only the opposite edge changed.
    internal sealed class DesktopStrip {
        const uint NewBar=0,Remove=1,Query=2,SetPos=3;
        readonly bool top;
        readonly string messageName;
        readonly Func<Rectangle> screen;
        uint message;
        IntPtr owner;
        int height;
        Rectangle bounds;
        bool applying;
        // Registration and the actual work-area change are separate Explorer operations.
        internal bool Positioned { get { return Attached && height>0 && !retry; } }
        bool retry;
        internal long AttachMs,QueryMs,SetMs;
        int? repairAt;
        internal DesktopStrip(bool top,string name,Func<Rectangle> screen){
            this.top=top;messageName=name;this.screen=screen;
        }
        internal uint Message {
            get { if(message==0)message=Win32.RegisterWindowMessage(messageName);return message; }
        }
        internal bool Attached {get{return owner!=IntPtr.Zero;}}
        Win32.APPBARDATA Data(IntPtr h){
            return new Win32.APPBARDATA { cbSize=Marshal.SizeOf(typeof(Win32.APPBARDATA)),hWnd=h,
                uCallbackMessage=Message,uEdge=top?1u:3u };
        }
        internal static bool Covered(Rectangle display,Rectangle work,int pixels,bool upper){
            if(pixels<=0||work.Width<=0||work.Height<=0||!display.Contains(work))return false;
            return upper ? work.Top>=display.Top+pixels : work.Bottom<=display.Bottom-pixels;
        }
        internal bool Attach(IntPtr h){
            if(h==IntPtr.Zero)return false;
            if(owner==h)return true;
            if(Attached)Detach(owner);
            var data=Data(h);
            if(Win32.SHAppBarMessage(NewBar,ref data)==UIntPtr.Zero)return false;
            owner=h;return true;
        }
        internal void Forget(){owner=IntPtr.Zero;height=0;bounds=Rectangle.Empty;repairAt=null;retry=false;}
        internal void Detach(IntPtr h){
            if(!Attached||(h!=IntPtr.Zero&&h!=owner))return;
            var data=Data(owner);
            Forget();
            try{Win32.SHAppBarMessage(Remove,ref data);}catch{}
        }
        internal void Set(IntPtr h,Rectangle display,int pixels){
            if(applying||h==IntPtr.Zero)return;
            if(pixels<=0){Detach(h);return;}
            if(display.Height<=0||display.Width<=0)return;
            pixels=Math.Max(1,Math.Min(display.Height/(top?4:3),pixels));
            if(!retry && h==owner && pixels==height && display==bounds)return;
            applying=true;
            try{
                AttachMs=QueryMs=SetMs=0;
                var watch=System.Diagnostics.Stopwatch.StartNew();
                if(!Attach(h))return;
                AttachMs=watch.ElapsedMilliseconds;
                // Keep the requested geometry after failure so a later check can retry.
                retry=true;bounds=display;height=pixels;
                var data=Data(h);
                data.rc.Left=display.Left;data.rc.Right=display.Right;
                data.rc.Top=top?display.Top:display.Bottom-pixels;
                data.rc.Bottom=data.rc.Top+pixels;
                Win32.SHAppBarMessage(Query,ref data);
                QueryMs=watch.ElapsedMilliseconds-AttachMs;
                data.rc.Top=top?display.Top:display.Bottom-pixels;
                data.rc.Bottom=data.rc.Top+pixels;
                retry=Win32.SHAppBarMessage(SetPos,ref data)==UIntPtr.Zero;
                SetMs=watch.ElapsedMilliseconds-AttachMs-QueryMs;
            }finally{applying=false;}
        }
        internal void Recheck(){
            if(applying||!Attached||height<=0||GameMode.On)return;
            Rectangle monitor,work;bool primary;
            Rectangle display=screen();
            if(display==bounds && !retry){
                if(!Fullscreen.MonitorRect(owner,out monitor,out work,out primary)||
                    monitor!=bounds||Covered(monitor,work,height,top))return;
            }
            int now=Environment.TickCount;
            if(display==bounds && repairAt.HasValue && !Fullscreen.Due(now,repairAt.Value,400))return;
            // A new monitor is a layout change, not a repair attempt. Its first
            // lost reservation must still be repairable immediately.
            repairAt=display==bounds?(int?)now:null;
            retry=true;
            Set(owner,display,height);
        }
    }
}
