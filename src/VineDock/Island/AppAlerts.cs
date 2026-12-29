using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Text;

namespace VineDock
{
    internal enum AlertSource { None, WeChat, Outlook }

    internal static class AppAlerts
    {
        internal const string PreviewOption = "island-alert-preview";
        internal static bool Previews { get { return SetCfg.GetBool(PreviewOption, true); } }
        internal const string ChatOption = "island-wechat-alert";
        internal const string MailOption = "island-outlook-alert";
        internal static bool ChatEnabled { get { return SetCfg.GetBool(ChatOption, true); } }
        internal static bool MailEnabled { get { return SetCfg.GetBool(MailOption, false); } }
        internal static bool Enabled(AlertSource source)
        {
            return source == AlertSource.WeChat ? ChatEnabled : source == AlertSource.Outlook && MailEnabled;
        }

        internal static bool WeChat(string name)
        {
            return string.Equals(name, "Weixin", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "WeChat", StringComparison.OrdinalIgnoreCase);
        }

        internal static AlertSource Identify(string appId, string app)
        {
            string id = (appId ?? "").Trim().ToLowerInvariant();
            string file = id.Substring(id.LastIndexOf('\\') + 1);
            if (file == "weixin.exe" || file == "wechat.exe" || WeChat(id) ||
                id == "tencent.wechat" || id == "tencent.weixin" || id.StartsWith("tencent.wechat_") ||
                id.StartsWith("tencent.weixin_") || WeChat(app) || app == "微信") return AlertSource.WeChat;
            if (file == "outlook.exe" || file == "olk.exe" || id == "microsoft.office.outlook" ||
                id.StartsWith("microsoft.outlookforwindows_") || id.StartsWith("microsoft.office.outlook.") ||
                string.Equals(app, "Outlook", StringComparison.OrdinalIgnoreCase)) return AlertSource.Outlook;
            return AlertSource.None;
        }

        internal static void Arrived(NotificationInfo n)
        {
            AlertSource source = FreshSource(n, DateTime.Now);
            if (source==AlertSource.None || !Enabled(source)) return;
            Send(new IslandMessage(source,n.Title,n.Body,Previews) {
                Id=n.Id, Stamp=n.Time.Ticks, Signal=SignalKind.Toast
            });
        }

        internal static AlertSource FreshSource(NotificationInfo n, DateTime now)
        {
            var age = now - n.Time;
            return age.TotalSeconds < -2 || age.TotalSeconds > 8 ? AlertSource.None : Identify(n.AppId, n.App);
        }

        // HSHELL_FLASH is an attention request, not an unread count. Never inspect window text.
        internal static void Flash(IntPtr window)
        {
            if (window == IntPtr.Zero || GameMode.On || Fullscreen.Active || !ChatEnabled ||
                window == Win32.GetForegroundWindow()) return;
            uint pid;
            NativeMethods.GetWindowThreadProcessId(window, out pid);
            if (WeChat(Proc.WindowName(pid))) Send(new IslandMessage(AlertSource.WeChat));
        }

        static void Send(IslandMessage message)
        {
            if (GameMode.On || Fullscreen.Active || !IslandCfg.Enabled || !Enabled(message.Source)) return;
            var island = IslandForm.Instance;
            if (!IslandForm.SuppressBuiltIn && island != null && !island.IsDisposed && island.Visible)
                island.ReceiveAlert(message);
            else
            {
                var dock = DockForm.Instance;
                if (dock == null || !dock.IsHandleCreated || dock.IsDisposed) return;
                EnqueueRelay(dock.Handle,message);
            }
        }

        // Keep a notification burst on one short-lived worker. The UI never waits for
        // a second process, and a stalled receiver cannot accumulate a backlog.
        static readonly Queue<Tuple<IntPtr,IslandMessage>> outgoing=new Queue<Tuple<IntPtr,IslandMessage>>();
        static bool draining;

        static void EnqueueRelay(IntPtr sender,IslandMessage message)
        {
            message.Tick=Environment.TickCount;
            lock(outgoing)
            {
                if(outgoing.Count>=AlertBatch.Limit)outgoing.Dequeue();
                outgoing.Enqueue(Tuple.Create(sender,message));
                if(draining)return;
                draining=true;
            }
            Task.Run((Action)DrainAlerts);
        }

        static void DrainAlerts()
        {
            while(true)
            {
                Tuple<IntPtr,IslandMessage> entry;
                lock(outgoing)
                {
                    if(outgoing.Count==0){draining=false;return;}
                    entry=outgoing.Dequeue();
                }
                if(GameMode.On || Fullscreen.Active || IslandForm.TimerDue(Environment.TickCount,entry.Item2.Tick,2500))continue;
                Relay(entry.Item1,entry.Item2);
            }
        }

        // The standalone island is a sibling executable. Transfer only bounded text in
        // memory, never toast activation arguments, paths, credentials or a launch URI.
        internal const int CopyData = 0x004A;
        const int Tag = 0x56444100;
        [StructLayout(LayoutKind.Sequential)]
        struct Packet { internal IntPtr Kind; internal int Size; internal IntPtr Text; }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string caption);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr target, int msg, IntPtr sender, ref Packet packet, uint flags, uint ms, out IntPtr result);

        static bool Sibling(IntPtr window, string name)
        {
            uint pid;
            if (window == IntPtr.Zero || NativeMethods.GetWindowThreadProcessId(window,out pid)==0) return false;
            return string.Equals(Proc.QueryImage(pid), Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name),
                                 StringComparison.OrdinalIgnoreCase);
        }

        internal static void Relay(IntPtr sender, IslandMessage message)
        {
            try
            {
                IntPtr target = IntPtr.Zero;
                for (int i=0; i<8; i++)
                {
                    target = FindWindowEx(IntPtr.Zero, target, null, ZOrder.IslandCaption);
                    if (target == IntPtr.Zero) return;
                    if (!NativeMethods.IsWindowVisible(target) || !Sibling(target, IslandApp.FileName)) continue;
                    string text=message.Id+"|"+message.Stamp+"|"+(int)message.Signal+"|"+(int)message.Call+"\n"+message.Title+"\n"+message.Body;
                    var packet = new Packet { Kind=new IntPtr(Tag+(int)message.Source), Size=text.Length*2,
                                              Text=Marshal.StringToHGlobalUni(text) };
                    try
                    {
                        IntPtr result;
                        SendMessageTimeout(target,CopyData,sender,ref packet,2,400,out result);
                    }
                    finally { Marshal.FreeHGlobal(packet.Text); }
                    return;
                }
            }
            catch (Exception ex) { Program.Log("Island relay: "+ex.GetType().Name); }
        }

        internal static IslandMessage Decode(IntPtr sender,IntPtr data)
        {
            if (data==IntPtr.Zero || !Sibling(sender,"VineDock.exe")) return null;
            var packet=(Packet)Marshal.PtrToStructure(data,typeof(Packet));
            if (packet.Text==IntPtr.Zero || packet.Size<2 || packet.Size>1536 || packet.Size%2!=0) return null;
            var source=(AlertSource)(packet.Kind.ToInt64()-Tag);
            if (!Enabled(source)) return null;
            string text=Marshal.PtrToStringUni(packet.Text,packet.Size/2);
            var fields=text.Split('\n');
            if(fields.Length!=3)return null;
            var meta=fields[0].Split('|');
            long id,stamp;int signal,call;
            if(meta.Length!=4 || !long.TryParse(meta[0],out id) || !long.TryParse(meta[1],out stamp) ||
               stamp<0 || stamp>DateTime.MaxValue.Ticks || !int.TryParse(meta[2],out signal) || signal<0 || signal>2 ||
               !int.TryParse(meta[3],out call) || call<0 || call>3)return null;
            return new IslandMessage(source,fields[1],fields[2],Previews){
                Id=id,Stamp=stamp,Signal=(SignalKind)signal,Call=(CallKind)call
            };
        }

        internal static bool PopupBounds(Rectangle r, Rectangle work, float scale)
        {
            // Ignore the main window, tiny tooltips, the tray host and ordinary floating panels.
            return r.Width >= 180 * scale && r.Width <= 500 * scale &&
                   r.Height >= 52 * scale && r.Height <= 230 * scale &&
                   r.Width > r.Height * 1.25 && Math.Abs((long)work.Right - r.Right) <= 64 * scale &&
                   Math.Abs((long)work.Bottom - r.Bottom) <= 110 * scale;
        }
    }

    sealed partial class IslandForm
    {
        // Older and newer desktop WeChat versions can show their own topmost popup
        // without emitting a Windows toast. Observe window shows, never poll the desktop.
        delegate void ShowEvent(IntPtr hook, uint kind, IntPtr window, int obj, int child, uint thread, uint tick);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, ShowEvent callback, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        IntPtr popupHook;
        ShowEvent onPopup;
        int alertEpoch;
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x02E0) { QueueReposition(); return; }
            if (m.Msg == 0x007E) QueueReposition(); // WM_DISPLAYCHANGE
            if (m.Msg != AppAlerts.CopyData) { base.WndProc(ref m); return; }
            if (!AcceptAlerts) return;
            var message=AppAlerts.Decode(m.WParam,m.LParam);
            if (message==null) return;
            int epoch=alertEpoch;
            BeginInvoke((Action)delegate { if (epoch==alertEpoch) ReceiveAlert(message); });
            m.Result=new IntPtr(1);
        }

        bool AcceptAlerts
        {
            get { return !IsDisposed && Visible && !SuppressBuiltIn && !sessionLocked && !GamePaused &&
                         !FullscreenHidden && !Fullscreen.Active && !GameMode.On && IslandCfg.Enabled; }
        }

        void SyncAlerts(bool stop = false)
        {
            bool active = !stop && AcceptAlerts;
            bool chat = active && AppAlerts.ChatEnabled;
            if (chat && popupHook == IntPtr.Zero)
            {
                if (onPopup == null) onPopup = PopupShown;
                const uint show = 0x8002, skipOwnProcess = 2;
                popupHook = SetWinEventHook(show, show, IntPtr.Zero, onPopup, 0, 0, skipOwnProcess);
            }
            if (!chat && popupHook != IntPtr.Zero)
            {
                UnhookWinEvent(popupHook);
                popupHook = IntPtr.Zero;
            }
            if(!chat)lastFlash=null;
            alertEpoch++;
            if(!active)ClearAlerts();
            else
            {
                FilterAlerts();
            }
        }

        // Window-show events also cover WeChat's separate incoming call surface.
        // Restrict accessibility reads to a notification or a verified VOIP tray.
        readonly HashSet<IntPtr> popupReads=new HashSet<IntPtr>();
        static readonly System.Threading.SemaphoreSlim uiSlots=new System.Threading.SemaphoreSlim(4);
        void PopupShown(IntPtr hook, uint kind, IntPtr window, int obj, int child, uint thread, uint tick)
        {
            if((obj!=0 && obj!=-4) || child!=0 || window==IntPtr.Zero || hook!=popupHook ||
               unchecked((uint)Environment.TickCount-tick)>3000 ||
               (NativeMethods.GetWindowLong(window,-16)&0x40000000)!=0 || !NativeMethods.IsWindowVisible(window))return;
            try
            {
                var buffer=new StringBuilder(96);
                NativeMethods.GetClassName(window,buffer,buffer.Capacity);
                string name=buffer.ToString();
                bool voip=name.IndexOf("Voip",StringComparison.OrdinalIgnoreCase)>=0;
                if(!voip && !(name.StartsWith("Qt",StringComparison.Ordinal) && name.Contains("QWindow")) &&
                   !name.StartsWith("WeChat",StringComparison.OrdinalIgnoreCase))return;
                uint pid;
                NativeMethods.GetWindowThreadProcessId(window,out pid);
                Win32.RECT r;
                if(!AppAlerts.WeChat(Proc.WindowName(pid)) || !NativeMethods.GetWindowRect(window,out r) || !AcceptAlerts)return;
                var screen=Screen.FromHandle(window);
                var rect=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
                float scale=Dpi.Of(screen);
                bool toast=(NativeMethods.GetWindowLong(window,-20)&8)!=0 && Win32.GetForegroundWindow()!=window &&
                    AppAlerts.PopupBounds(rect,screen.WorkingArea,scale);
                if(!toast && !voip && (rect.Width>620*scale || rect.Height>620*scale || rect.Width<120*scale))return;
                if(popupReads.Count>=4 || !popupReads.Add(window))return;
                ReadPopup(window,pid,alertEpoch,toast,name);
            }
            catch(Exception ex){Program.Log("Island popup: "+ex.GetType().Name);}
        }

        async void ReadPopup(IntPtr window,uint pid,int epoch,bool toast,string name)
        {
            int started=Environment.TickCount;
            try
            {
                await Task.Delay(120);
                if(epoch!=alertEpoch || !AcceptAlerts)return;
                bool preview=AppAlerts.Previews;
                if(!uiSlots.Wait(0))
                {
                    if(toast)ReceiveAlert(new IslandMessage(AlertSource.WeChat){Signal=SignalKind.Popup});
                    return;
                }
                var task=Task.Run(delegate {
                    try { return PopupText(window,pid,toast,name,preview); }
                    catch(Exception) { return null; }
                    finally { uiSlots.Release(); }
                });
                var done=await Task.WhenAny(task,Task.Delay(1200));
                if(epoch!=alertEpoch || !AcceptAlerts || TimerDue(Environment.TickCount,started,3000))return;
                var item=done==task ? await task : null;
                if(done!=task && toast)item=new IslandMessage(AlertSource.WeChat){Signal=SignalKind.Popup};
                if(item==null)return;
                if(item.Call!=CallKind.None)item.Window=window;
                ReceiveAlert(item);
            }
            catch(Exception ex){Program.Log("Island preview: "+ex.GetType().Name);}
            finally{popupReads.Remove(window);}
        }

        static IslandMessage PopupText(IntPtr window,uint pid,bool toast,string name,bool preview)
        {
            uint owner;
            NativeMethods.GetWindowThreadProcessId(window,out owner);
            if(owner!=pid || !NativeMethods.IsWindowVisible(window) || !AppAlerts.WeChat(Proc.WindowName(owner)))return null;
            string caption=WinUtil.TitleOf(window);
            bool tray=name.IndexOf("VOIPTray",StringComparison.OrdinalIgnoreCase)>=0 ||
                name.IndexOf("VoipInvite",StringComparison.OrdinalIgnoreCase)>=0;
            var lines=new List<string>();
            if(IslandMessage.Incoming(caption,false)!=CallKind.None)lines.Add(caption);
            try
            {
                var root=AutomationElement.FromHandle(window);
                if(root==null)return toast || tray ? IslandMessage.FromPopup(lines,tray,preview) : null;
                if(root.Current.ProcessId!=pid)return null;
                string cls=root.Current.ClassName??"";
                // Weixin 4.x separates an incoming tray invitation from the active call.
                if(cls=="mmui::MainWindow" || cls=="mmui::VOIPWindow")return null;
                tray|=cls.IndexOf("VOIPTrayWindow",StringComparison.OrdinalIgnoreCase)>=0;
                if(!tray && !toast && lines.Count==0)return null;
                if(toast && !tray)
                {
                    Win32.RECT r;
                    if(!NativeMethods.GetWindowRect(window,out r))return null;
                    var screen=Screen.FromHandle(window);
                    if(!AppAlerts.PopupBounds(Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom),screen.WorkingArea,Dpi.Of(screen)))return null;
                }
                if(!preview)return IslandMessage.FromPopup(lines,tray,false);
                var labels=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text));
                for(int i=0;i<Math.Min(8,labels.Count);i++)
                {
                    var label=labels[i].Current;
                    if(label.IsOffscreen || label.IsPassword || label.ProcessId!=pid)continue;
                    string text=label.Name??"";
                    if(text.Length>512)continue;
                    foreach(var line in text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
                        if(!lines.Contains(line))lines.Add(line);
                }
            }
            catch(Exception){ /* Some builds expose no accessible text. Retain confirmed signals only. */ }
            if(!tray && !toast && lines.Count==0)return null;
            return IslandMessage.FromPopup(lines,tray,preview);
        }

        internal void ReceiveAlert(IslandMessage next)
        {
            if(!AcceptAlerts || !AppAlerts.Enabled(next.Source))return;
            if(!AppAlerts.Previews)next.Title=next.Body="";
            QueueAlert(next,Environment.TickCount);
        }

        static Color AlertTint(AlertSource source)
        {
            return source == AlertSource.WeChat ? Color.FromArgb(7,175,92) : Color.FromArgb(34,118,215);
        }

        static void DrawAlertBadge(Graphics g, RectangleF box, AlertSource source)
        {
            float unit = box.Width / 46f;
            var state = g.Save();
            g.TranslateTransform(box.Left, box.Top);
            g.ScaleTransform(unit, unit);
            using (var fill = new SolidBrush(AlertTint(source)))
            using (var shape = Rounded(new RectangleF(0,0,46,46), 12))
            using (var line = new Pen(Color.White, 2))
            {
                g.FillPath(fill, shape);
                if (source == AlertSource.WeChat)
                {
                    g.FillEllipse(Brushes.White, 8, 10, 30, 23);
                    g.FillPolygon(Brushes.White, new[] { new Point(16,29), new Point(13,37), new Point(24,31) });
                    for (int x = 16; x <= 30; x += 7) g.FillEllipse(fill, x-1.7f,20,3.4f,3.4f);
                }
                else
                {
                    g.DrawRectangle(line, 10, 14, 26, 19);
                    g.DrawLines(line, new[] { new Point(10,15), new Point(23,25), new Point(36,15) });
                }
            }
            g.Restore(state);
        }
    }
}
