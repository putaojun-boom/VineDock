using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Collections.Generic;
namespace VineDock {
    // Bind each destination to the Explorer item at its original position before moving anything.
    // Desktop item indices are not persistent across position changes.
    internal static class DesktopPositioner
    {
        [ComImport,Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IShellWindows
        {
            void Count(); void Item(); void NewEnum(); void Register(); void RegisterPending();
            void Revoke(); void OnNavigate(); void OnActivated();
            [return:MarshalAs(UnmanagedType.IDispatch)]
            object FindWindowSW([In,MarshalAs(UnmanagedType.Struct)]ref object location,
                [In,MarshalAs(UnmanagedType.Struct)]ref object root,int kind,out int hwnd,int options);
        }
        [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IServiceProvider
        {
            [return:MarshalAs(UnmanagedType.Interface)]
            IShellBrowser QueryService(ref Guid service,ref Guid iid);
        }
        [ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellBrowser
        {
            void GetWindow(); void ContextSensitiveHelp(); void InsertMenusSB(); void SetMenuSB();
            void RemoveMenusSB(); void SetStatusTextSB(); void EnableModelessSB(); void TranslateAcceleratorSB();
            void BrowseObject(); void GetViewStateStream(); void GetControlWindow(); void SendControlMsg();
            [return:MarshalAs(UnmanagedType.IUnknown)] object QueryActiveShellView();
        }
        [ComImport,Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFolderView
        {
            void GetCurrentViewMode(); void SetCurrentViewMode(); void GetFolder();
            IntPtr Item(int index);
            int ItemCount(int flags);
            void Items(); void GetSelectionMarkedItem(); void GetFocusedItem();
            void GetItemPosition(IntPtr item,out Point point);
            void GetSpacing(); void GetDefaultSpacing(); void GetAutoArrange(); void SelectItem();
            void SelectAndPositionItems(int count,
                [In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)]IntPtr[] items,
                [In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=0)]Point[] points,int flags);
        }

        static void Release(object value)
        {
            if(value!=null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
        }

        internal static void Position(Point[] current,Point[] target)
        {
            Visit(current,target,null);
        }

        internal static string[] Identities(Point[] current)
        {
            var keys=new string[current.Length];
            Visit(current,null,keys);
            return keys;
        }

        [DllImport("shell32.dll")]
        static extern int SHGetNameFromIDList(IntPtr item,uint format,out IntPtr path);

        static string Identity(IntPtr pidl)
        {
            IntPtr text=IntPtr.Zero;
            try {
                // The desktop folder is the shell namespace root. Its children are absolute PIDLs.
                if(SHGetNameFromIDList(pidl,0x80028000,out text)!=0 || text==IntPtr.Zero)return "";
                return DesktopMap.Identity(Marshal.PtrToStringUni(text));
            } catch { return ""; }
            finally { if(text!=IntPtr.Zero)Marshal.FreeCoTaskMem(text); }
        }

        static void Visit(Point[] current,Point[] target,string[] keys)
        {
            const int SWC_DESKTOP=8, SWFO_NEEDDISPATCH=1, SVGIO_ALLVIEW=2, SVSI_POSITIONITEM=0x80;
            object windows=null,desktop=null,shellView=null;
            IShellBrowser browser=null;
            var items=new IntPtr[current.Length];
            try
            {
                windows=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
                object location=0,root=null;
                int hwnd;
                desktop=((IShellWindows)windows).FindWindowSW(ref location,ref root,SWC_DESKTOP,out hwnd,SWFO_NEEDDISPATCH);
                Guid service=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"),iid=typeof(IShellBrowser).GUID;
                browser=((IServiceProvider)desktop).QueryService(ref service,ref iid);
                shellView=browser.QueryActiveShellView();
                var view=(IFolderView)shellView;
                if(view.ItemCount(SVGIO_ALLVIEW)!=current.Length)throw new InvalidOperationException("Desktop count changed");
                var index=new Dictionary<Point,int>();
                var overlaps=new HashSet<Point>();
                for(int i=0;i<current.Length;i++){
                    if(index.ContainsKey(current[i]))overlaps.Add(current[i]);
                    else index.Add(current[i],i);
                }
                var points=new Point[current.Length];
                for(int i=0;i<items.Length;i++)
                {
                    items[i]=view.Item(i);
                    if(items[i]==IntPtr.Zero)throw new InvalidOperationException("Desktop item unavailable");
                    Point p;int slot;
                    view.GetItemPosition(items[i],out p);
                    if(overlaps.Contains(p)){
                        if(p!=current[i])throw new InvalidOperationException("Ambiguous desktop order");
                        slot=i;
                    }else{
                        if(!index.TryGetValue(p,out slot))throw new InvalidOperationException("Desktop positions changed");
                        index.Remove(p);
                    }
                    if(keys!=null)keys[slot]=Identity(items[i]);
                    else points[i]=target[slot];
                }
                if(view.ItemCount(SVGIO_ALLVIEW)!=items.Length)throw new InvalidOperationException("Desktop count changed");
                if(target!=null)view.SelectAndPositionItems(items.Length,items,points,SVSI_POSITIONITEM);
            }
            finally
            {
                foreach(var item in items) if(item!=IntPtr.Zero)Marshal.FreeCoTaskMem(item);
                Release(shellView); Release(browser); Release(desktop); Release(windows);
            }
        }
    }
}
