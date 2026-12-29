using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;

namespace VineDock
{
    internal enum CallKind { None, Incoming, Voice, Video }
    internal enum SignalKind { Flash, Popup, Toast }

    // Store only the current, bounded set of notification previews in memory.
    internal sealed class IslandMessage
    {
        internal readonly AlertSource Source;
        internal string Title, Body;
        internal long Id;
        internal long Stamp=DateTime.Now.Ticks;
        internal IntPtr Window;
        internal SignalKind Signal;
        internal CallKind Call;
        internal int Tick;
        internal bool Paired;
        internal string Received { get { return new DateTime(Stamp).ToString("HH:mm"); } }
        internal bool HasPreview { get { return Title.Length!=0 || Body.Length!=0; } }
        internal string App { get { return Source==AlertSource.WeChat ? "微信" : "Outlook"; } }
        internal string Heading { get { return Title.Length!=0 ? Title : App; } }
        internal string CallLabel { get { return Call==CallKind.Video ? "视频来电" : Call==CallKind.Voice ? "语音来电" : "微信来电"; } }
        internal string Summary { get { return Call!=CallKind.None ? CallLabel :
            Body.Length!=0 ? Body : Source==AlertSource.WeChat ? "有新消息" : "有新通知"; } }

        internal IslandMessage(AlertSource source,string title=null,string body=null,bool preview=false)
        {
            Source=source;
            Signal=title==null && body==null ? SignalKind.Flash : SignalKind.Toast;
            if(source==AlertSource.WeChat)Call=Incoming((title??"")+" "+(body??""),false);
            Title=preview ? Line(title,96) : "";
            Body=preview ? Line(body,512) : "";
            if (Title==App || (source==AlertSource.WeChat && AppAlerts.WeChat(Title))) Title="";
            if (Body==Title) Body="";
            if (source==AlertSource.WeChat && Body.Length==0 && (Title.Contains("：") || Title.Contains(": ")))
            {Body=Title;Title="";}
            if (Title.Length==0 && source==AlertSource.WeChat)
            {
                int i=Body.IndexOfAny(new[]{'：',':'});
                if(i>0 && i<=32 && i+1<Body.Length && !Body.StartsWith("http",StringComparison.OrdinalIgnoreCase)
                    && !char.IsDigit(Body[i-1]))
                {
                    Title=Body.Substring(0,i).Trim();
                    Body=Body.Substring(i+1).Trim();
                }
            }
        }

        internal static CallKind Incoming(string text,bool callWindow)
        {
            string t=text.Trim().ToLowerInvariant();
            if (t.Contains("未接") || t.Contains("已结束") || t.Contains("已取消") || t.Contains("已拒绝") ||
                t.Contains("missed call") || t.Contains("call ended"))return CallKind.None;
            bool invite=callWindow || t.Contains("邀请你") || t.Contains("邀请您") || t.Contains("邀请我") ||
                t.Contains("邀請你") || t.Contains("邀請您") || t.Contains("来电") || t.Contains("來電") ||
                t.Contains("incoming") || t.Contains("invites you") || t.Contains("is calling");
            if(!invite)return CallKind.None;
            bool video=t.Contains("视频") || t.Contains("視訊") || t.Contains("視像") || t.Contains("video");
            bool voice=t.Contains("语音") || t.Contains("語音") || t.Contains("voice") || t.Contains("audio");
            bool call=callWindow || t.Contains("通话") || t.Contains("通話") || t.Contains("聊天") || t.Contains("来电") ||
                t.Contains("來電") || t.Contains("call") || t.Contains(" chat");
            if(!call)return CallKind.None;
            if(video && !voice)return CallKind.Video;
            if(voice && !video)return CallKind.Voice;
            return callWindow || t.Contains("微信来电") || t.Contains("incoming call") ? CallKind.Incoming : CallKind.None;
        }

        internal static IslandMessage FromPopup(List<string> lines,bool callWindow,bool previews)
        {
            string header="",body="";
            var call=Incoming(string.Join(" ",lines),callWindow);
            if(callWindow && call==CallKind.None)return null;
            foreach(string raw in lines)
            {
                string line=raw.Trim();
                if(line.Length==0 || line=="微信" || AppAlerts.WeChat(line) ||
                   line=="接听" || line=="拒绝" || line=="挂断" || line=="关闭" || line=="取消")continue;
                if(call!=CallKind.None && Incoming(line,false)!=CallKind.None)
                {
                    int index=line.IndexOf("邀请",StringComparison.Ordinal);
                    if(index>0 && header.Length==0)header=line.Substring(0,index).Trim();
                    continue;
                }
                if(header.Length==0)header=line;
                else if(body.Length==0 && line!=header)body=line;
            }
            if(body.Length==0 && call==CallKind.None){body=header;header="";}
            return new IslandMessage(AlertSource.WeChat,header,body,previews){Signal=SignalKind.Popup,Call=call};
        }

        static string Line(string raw,int max)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var text=new StringBuilder(Math.Min(max,raw.Length));
            bool space=false;
            for(int i=0;i<raw.Length && text.Length<max && i<1024;i++)
            {
                char c=raw[i];
                if (char.IsControl(c) || char.IsWhiteSpace(c)) { space=text.Length>0; continue; }
                if ((c>=0x202A && c<=0x202E) || (c>=0x2066 && c<=0x2069)) continue;
                if (space) { text.Append(' '); space=false; }
                if (text.Length<max) text.Append(c);
            }
            if (text.Length==max && raw.Length>max)
            {
                text.Length--;
                if(text.Length>0 && char.IsHighSurrogate(text[text.Length-1]))text.Length--;
                text.Append('…');
            }
            if(text.Length>0 && char.IsHighSurrogate(text[text.Length-1]))text.Length--;
            return text.ToString().TrimEnd();
        }

    }

    // Resolve live main windows, including an app minimized to its tray.
    // Never run the executable again, even if the program has since closed.
    internal static class AlertWindows
    {
        internal static bool Candidate(AlertSource source,string cls,string title,int ex,int w,int h,bool iconic)
        {
            if ((ex & (0x80|0x08000000))!=0 || (!iconic && (w<260 || h<200))) return false;
            if (source==AlertSource.WeChat)
                return (cls=="WeChatMainWndForPC" ||
                    (cls.StartsWith("Qt",StringComparison.Ordinal) && cls.EndsWith("QWindowIcon",StringComparison.Ordinal)
                     && (title=="微信" || AppAlerts.WeChat(title))));
            return source==AlertSource.Outlook && !string.IsNullOrWhiteSpace(title) &&
                   (cls=="rctrl_renwnd32" || cls=="Outlook Host" || cls=="ApplicationFrameWindow" ||
                    cls.StartsWith("Chrome_WidgetWin_1",StringComparison.Ordinal));
        }

        internal static IntPtr Find(AlertSource source)
        {
            if (source==AlertSource.None) return IntPtr.Zero;
            var ids=new HashSet<uint>();
            var names=source==AlertSource.WeChat ? new[]{"Weixin","WeChat"} : new[]{"olk","OUTLOOK"};
            foreach (var group in Proc.ByNameSet(names).Values) ids.UnionWith(group);
            if (ids.Count==0) return IntPtr.Zero;
            var cls=new StringBuilder(120);
            long best=-1;
            IntPtr result=IntPtr.Zero;
            NativeMethods.EnumWindows((h,unused)=>{
                uint pid;
                NativeMethods.GetWindowThreadProcessId(h,out pid);
                if(!ids.Contains(pid) || NativeMethods.GetWindow(h,4)!=IntPtr.Zero) return true;
                Win32.RECT r;
                if(!NativeMethods.GetWindowRect(h,out r))return true;
                int w=r.Right-r.Left,height=r.Bottom-r.Top;
                cls.Clear();
                NativeMethods.GetClassName(h,cls,cls.Capacity);
                bool iconic=NativeMethods.IsIconic(h);
                if(!Candidate(source,cls.ToString(),WinUtil.TitleOf(h),NativeMethods.GetWindowLong(h,-20),w,height,iconic))return true;
                long score=(long)w*height+(NativeMethods.IsWindowVisible(h)?1L<<40:0);
                if(score>best){best=score;result=h;}
                return true;
            },IntPtr.Zero);
            return result;
        }

        internal static bool Switch(IslandMessage message)
        {
            var source=message.Source;
            IntPtr h=message.Call!=CallKind.None && message.Window!=IntPtr.Zero &&
                NativeMethods.IsWindowVisible(message.Window) ? message.Window : Find(source);
            if(h==IntPtr.Zero || GameMode.On) return false;
            uint pid;
            NativeMethods.GetWindowThreadProcessId(h,out pid);
            string app=Proc.WindowName(pid);
            if(source==AlertSource.WeChat ? !AppAlerts.WeChat(app) :
                !(string.Equals(app,"olk",StringComparison.OrdinalIgnoreCase) ||
                  string.Equals(app,"outlook",StringComparison.OrdinalIgnoreCase)))return false;
            if(!NativeMethods.IsWindowVisible(h))
            {
                int command=NativeMethods.IsIconic(h)?9:5; // SW_RESTORE / SW_SHOW
                if(!NativeMethods.ShowWindowAsync(h,command))return false;
            }
            WinUtil.Focus(h);
            return true;
        }
    }

    sealed class AlertBatch
    {
        internal const int Limit=24;
        internal readonly List<IslandMessage> Items=new List<IslandMessage>();
        internal int Count;
        internal IslandMessage First { get { return Items.Count==0 ? null : Items[0]; } }
        internal void Add(IslandMessage message)
        {
            if(message.Signal!=SignalKind.Flash && message.Call==CallKind.None)Count++;
            int index=0;
            while(index<Items.Count && (Items[index].Call!=CallKind.None ||
                (message.Call==CallKind.None && Items[index].Stamp>message.Stamp)))index++;
            Items.Insert(index,message);
            if(Items.Count>Limit)Items.RemoveAt(Limit);
        }
        internal void Clear(){Items.Clear();Count=0;}
        internal void Filter()
        {
            int old=Items.Count;
            Items.RemoveAll(m=>!AppAlerts.Enabled(m.Source));
            if(Items.Count!=old)Count=Items.FindAll(m=>m.Signal!=SignalKind.Flash && m.Call==CallKind.None).Count;
            if(!AppAlerts.Previews)foreach(var item in Items){item.Title="";item.Body="";}
        }
    }

    sealed partial class IslandForm
    {
        AlertBatch inbox=new AlertBatch(),opened=new AlertBatch();
        IslandMessage pendingAlert { get { return inbox.First; } }
        IslandMessage readingAlert { get { return opened.First; } }
        int alertAt,alertPage;
        bool showAlertHint,alertUnavailable;
        bool Ringing { get { return pendingAlert!=null && pendingAlert.Call!=CallKind.None; } }
        bool HoverOpens { get { return pendingAlert==null && !hoverLock; } }
        int AlertPages { get { return (opened.Items.Count+1)/2; } }
        int? lastFlash;
        void EndReading()
        {
            CloseReader();opened.Clear();alertPage=0;
        }
        void ClearAlerts()
        {
            inbox.Clear();EndReading();
            showAlertHint=alertPaintPending=false;
        }

        void FilterAlerts()
        {
            CloseReader();
            inbox.Filter();opened.Filter();
            if(pendingAlert==null)showAlertHint=false;
            alertPage=Math.Max(0,Math.Min(AlertPages-1,alertPage));
        }

        // Coalesce arrivals into the island's next frame. No additional timer.
        bool alertPaintPending;
        void ScheduleAlertPaint()
        {
            if(alertPaintPending)return;
            alertPaintPending=true;
            if(timer!=null && timer.Enabled && timer.Interval>15)timer.Interval=15;
        }

        static IslandMessage Recent(AlertBatch batch,IslandMessage next,int now)
        {
            foreach(var old in batch.Items)
            {
                if(old.Source!=next.Source)continue;
                if(next.Id!=0 && old.Id==next.Id)return old;
                if(TimerDue(now,old.Tick,3500))continue;
                if(old.Signal==SignalKind.Flash || next.Signal==SignalKind.Flash)return old;
                if(old.Call!=CallKind.None && next.Call!=CallKind.None)return old;
                if(!old.Paired && old.Signal!=next.Signal && old.Call==next.Call && (!old.HasPreview || !next.HasPreview ||
                    (old.Title==next.Title && old.Body==next.Body)))return old;
            }
            return null;
        }

        void QueueAlert(IslandMessage next,int now)
        {
            next.Tick=now;
            if(next.Signal==SignalKind.Flash)
            {
                if(!TimerDue(now,lastFlash,4000))return;
                if(inbox.Items.Exists(m=>m.Signal==SignalKind.Flash))
                {
                    lastFlash=alertAt=now;showAlertHint=true;ScheduleAlertPaint();return;
                }
            }
            var batch=inbox;
            var old=Recent(inbox,next,now);
            if(old==null){batch=opened;old=Recent(opened,next,now);}
            if(old!=null)
            {
                if(next.Signal==SignalKind.Flash || (next.Id!=0 && next.Id==old.Id))return;
                if(old.Signal==SignalKind.Flash && next.Call==CallKind.None)batch.Count++;
                if(old.Call==CallKind.None && next.Call!=CallKind.None)
                {
                    batch.Items.Remove(old);
                    batch.Add(next);
                }
                else
                {
                    if(old.Signal!=SignalKind.Flash && old.Signal!=next.Signal)old.Paired=true;
                    if(next.HasPreview && (!old.HasPreview || next.Signal==SignalKind.Toast))
                    {old.Title=next.Title;old.Body=next.Body;}
                    if(next.Signal==SignalKind.Toast || old.Signal==SignalKind.Flash)old.Signal=next.Signal;
                    if(next.Id!=0)old.Id=next.Id;
                    if(next.Window!=IntPtr.Zero)old.Window=next.Window;
                    if(next.Call!=CallKind.None && next.Call!=CallKind.Incoming)old.Call=next.Call;
                }
            }
            else
            {
                if(next.Source==AlertSource.WeChat && next.Call==CallKind.None && next.Signal!=SignalKind.Flash &&
                   !TimerDue(now,lastFlash,3000) && pendingAlert==null && readingAlert==null)
                {lastFlash=null;return;}
                if(next.Signal==SignalKind.Flash)lastFlash=now;
                if(next.Call!=CallKind.None)
                {
                    CloseReader();
                    inbox.Items.RemoveAll(m=>m.Call!=CallKind.None);
                    opened.Items.RemoveAll(m=>m.Call!=CallKind.None);
                    if(readingAlert!=null){opened.Add(next);alertPage=0;}
                    else inbox.Add(next);
                }
                else inbox.Add(next);
            }
            if(next.Source==AlertSource.WeChat && next.Signal!=SignalKind.Flash) lastFlash=null;
            if(next.Call!=CallKind.None && !expanded && !GamePaused)
                capsNoticeUntil=DateTime.MinValue;
            alertAt=now;showAlertHint=pendingAlert!=null;
            ScheduleAlertPaint();
        }

        void UpdateAlertHint(int now)
        {
            if(alertPaintPending){alertPaintPending=false;Redraw();}
            var call=readingAlert!=null && readingAlert.Call!=CallKind.None ? readingAlert : pendingAlert;
            if(call!=null && call.Call!=CallKind.None && (TimerDue(now,call.Tick,45000) ||
                (call.Window!=IntPtr.Zero && !NativeMethods.IsWindowVisible(call.Window))))
            {
                if(call==readingAlert){CloseReader();opened.Items.Remove(call);}else inbox.Items.Remove(call);
                alertPage=0;
                Redraw();
            }
            if(showAlertHint && TimerDue(now,alertAt,5500) && (pendingAlert==null || pendingAlert.Call==CallKind.None))
            {showAlertHint=false;Redraw();}
        }

        void ChangeAlertPage(int change)
        {
            lastInside=DateTime.Now;
            if (MoveAlertPage(change)) Redraw();
        }
        bool MoveAlertPage(int change)
        {
            int current=readingBody!=null?bodyPage:alertPage;
            int pages=readingBody!=null?bodyPages.Count:AlertPages;
            int next=Math.Max(0,Math.Min(pages-1,current+change));
            if(next==current && !alertUnavailable)return false;
            if(readingBody!=null)bodyPage=next;
            else alertPage=next;
            alertUnavailable=false;
            return true;
        }
        RectangleF AlertButton { get { return Rect(270,104,128,30); } }
        RectangleF RowButton(int row){return Rect(321,44+row*50,82,32);}
        int AlertIndex(Point point)
        {
            if(opened.Items.Count==1)return AlertButton.Contains(point)?0:-1;
            for(int i=0;i<2;i++)
                if(2*alertPage+i<opened.Items.Count && RowButton(i).Contains(point))return 2*alertPage+i;
            return -1;
        }

        bool AlertClick(Point point)
        {
            if(seeking || volumeDrag || volumeOpen || toolDialogOpen)return false;
            if(readingAlert!=null)
            {
                if(openT>=.99f)
                {
                    if(ReaderClick(point))return true;
                    if(readingBody==null && AlertPages>1 && Rect(296,3,108,31).Contains(point))
                    {
                        ChangeAlertPage(point.X<panelRect.Left+350*S ? -1 : 1);
                        return true;
                    }
                    int index=readingBody==null?AlertIndex(point):-1;
                    var switchTo=readingBody==null ? (index>=0 ? opened.Items[index] : null) :
                        (AlertButton.Contains(point)?readingBody:null);
                    if(switchTo!=null && !AlertWindows.Switch(switchTo))
                    {
                        alertUnavailable=true;Redraw();return true;
                    }
                }
                EndReading();
            }
            else if(pendingAlert!=null)
            {
                var empty=opened;opened=inbox;inbox=empty;
                showAlertHint=false;alertUnavailable=false;alertPage=0;
            }
            else return false;
            lastInside=DateTime.Now;capsNoticeUntil=DateTime.MinValue;
            expanded=true;pinned=false;hoverLock=false;hoverId="";
            if(timer!=null)timer.Interval=15;
            Redraw();return true;
        }


        static string Total(int n){return n>99?"99+":n.ToString();}

        void AlertCounter(Graphics g,float x,float y,int count,Palette p)
        {
            string value=count==0?"":Total(count);
            float width=(value.Length==0?9:value.Length==1?18:value.Length==2?24:30)*S;
            float height=(value.Length==0?9:17)*S;
            var box=new RectangleF(x-width/2,y-height/2,width,height);
            using(var rim=new SolidBrush(p.Paper))
            using(var fill=new SolidBrush(Color.FromArgb(226,58,76)))
            {
                var outer=box;outer.Inflate(S,S);
                FillRound(g,outer,outer.Height/2,rim);
                FillRound(g,box,height/2,fill);
            }
            if(value.Length!=0)DrawText(g,value,box.X,box.Y-S,box.Width,box.Height+S,10.5f,FontStyle.Bold,Color.White,StringAlignment.Center);
        }

        static void CallBadge(Graphics g,RectangleF box,CallKind kind)
        {
            var state=g.Save();
            g.TranslateTransform(box.X,box.Y);
            g.ScaleTransform(box.Width/40,box.Height/40);
            using(var green=new SolidBrush(Color.FromArgb(23,184,105)))g.FillEllipse(green,0,0,40,40);
            if(kind==CallKind.Video)
            {
                FillRound(g,new RectangleF(8,13,16,14),3,Brushes.White);
                g.FillPolygon(Brushes.White,new[]{new Point(26,17),new Point(32,13),new Point(32,27),new Point(26,23)});
            }
            else
            {
                using(var pen=new Pen(Color.White,4.6f))
                {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    g.DrawBezier(pen,12,12,10,19,21,30,28,28);
                    g.DrawLine(pen,14,11,17,16);
                    g.DrawLine(pen,24,23,29,26);
                }
            }
            g.Restore(state);
        }

        void DrawAlertHint(Graphics g,Palette pal,IslandMessage message)
        {
            var save=g.Save();
            g.TranslateTransform(panelRect.Left+panelRect.Width/2,panelRect.Top+panelRect.Height/2);
            if(SideDock)g.RotateTransform(IslandCfg.Dock=="right"?90:-90);
            var box=new RectangleF(-61*S,-10*S,20*S,20*S);
            bool call=message.Call!=CallKind.None;
            if(call)CallBadge(g,box,message.Call);else DrawAlertBadge(g,box,message.Source);
            string label=call ? message.CallLabel : message.Source==AlertSource.WeChat ? "微信消息" : "Outlook";
            if(!showAlertHint && !call && readingAlert==null)
            {
                if(DeskMode)label=focusEnd>0 || heldTicks>0 ? Remaining() : DateTime.Now.ToString("HH:mm");
                else if(HasMedia && !string.IsNullOrWhiteSpace(media.Title))label=media.Title;
            }
            DrawText(g,label,-33*S,-11*S,67*S,22*S,12,FontStyle.Bold,pal.Ink,StringAlignment.Near);
            if(call)
            {
                using(var pen=new Pen(Color.FromArgb(43,197,125),2.1f*S))
                    for(int i=0;i<3;i++)g.DrawArc(pen,(31-i*4)*S,(-4-i*4)*S,(8+i*8)*S,(8+i*8)*S,-48,96);
            }
            else AlertCounter(g,47*S,0,readingAlert==null?inbox.Count:opened.Count,pal);
            g.Restore(save);
        }

        void DrawUnread(Graphics g,Palette pal)
        {
            float x=panelRect.Left+panelRect.Width/2,y=panelRect.Top+7*S;
            if(openT<.85f)return;
            if(Ringing && panelRect.Width>=175*S)
            {
                var band=new RectangleF(x-67*S,panelRect.Top+6*S,134*S,27*S);
                using(var bg=new SolidBrush(Color.FromArgb(21,100,69)))FillRound(g,band,13*S,bg);
                CallBadge(g,new RectangleF(band.Left+6*S,band.Top+3*S,21*S,21*S),pendingAlert.Call);
                band.X+=24*S;band.Width-=24*S;
                DeskLabel(g,pendingAlert.CallLabel+" ›",band,12,Color.White,true);
            }
            else if(Ringing)
                CallBadge(g,new RectangleF(x-8*S,y-6*S,16*S,16*S),pendingAlert.Call);
            else AlertCounter(g,x,y,0,pal);
        }

        void AlertLabel(Graphics g,string text,float x,float y,float w,float h,float px,Color color,bool bold=false,bool right=false)
        {
            var box=Rect(x,y,w,h);
            DrawText(g,text,box.X,box.Y,box.Width,box.Height,px,bold?FontStyle.Bold:FontStyle.Regular,
                color,right?StringAlignment.Far:StringAlignment.Near);
        }

        static readonly Color[] senderColors={
            Color.FromArgb(47,131,159),Color.FromArgb(116,97,180),Color.FromArgb(155,85,120),
            Color.FromArgb(42,126,105),Color.FromArgb(57,104,178),Color.FromArgb(175,98,60)
        };
        void SenderBadge(Graphics g,RectangleF box,IslandMessage item,int alpha)
        {
            if(item.Call!=CallKind.None){CallBadge(g,box,item.Call);return;}
            if(item.Title.Length==0){DrawAlertBadge(g,box,item.Source);return;}
            int n=0;
            foreach(char c in item.Title)n=(n*31+c)&0x7fff;
            Color tone=senderColors[n%senderColors.Length];
            using(var b=new LinearGradientBrush(box,A(Mix(tone,Color.White,.21f),alpha),A(tone,alpha),65f))
                g.FillEllipse(b,box);
            DeskLabel(g,System.Globalization.StringInfo.GetNextTextElement(item.Title),box,15,A(Color.White,alpha),true);
            DrawAlertBadge(g,new RectangleF(box.Right-12*S,box.Bottom-13*S,14*S,14*S),item.Source);
        }

        void DrawAlertRow(Graphics g,Palette p,int alpha,int row,IslandMessage item)
        {
            float y=36+50*row;
            bool call=item.Call!=CallKind.None;
            var box=Rect(19,y+6,36,36);
            SenderBadge(g,box,item,alpha);
            AlertLabel(g,item.Heading,66,y+2,194,21,13,A(p.Ink,alpha),true);
            Font font=Typography.FontFor(F(12,FontStyle.Regular),item.Summary);
            bool overflow;
            using(var format=StringFormat.GenericTypographic)
                overflow=!call && g.MeasureString(item.Summary,font,PointF.Empty,format).Width>240*S;
            if(overflow)
            {
                expandRows|=1<<row;
                DeskButton(g,p,alpha,"read-alert"+row,"展开 ›",253,y+1,57,23,false,null);
            }
            else AlertLabel(g,item.Received,258,y+3,48,19,10,A(p.Muted,alpha),false,true);
            AlertLabel(g,item.Summary,66,y+24,242,21,12,A(p.Muted,alpha));
            DeskButton(g,p,alpha,"alert-row"+row,call?"查看来电":"切到"+item.App,321,y+8,82,32,call,null);
        }

        // The notification batch is consumed once. Reading a longer preview is a
        // subview of that batch, with its own position and no retained history.
        readonly List<string> bodyPages=new List<string>();
        IslandMessage readingBody;
        string measuredBody;
        Font measuredFont;
        float measuredScale;
        int bodyPage,expandRows;

        void CloseReader()
        {
            readingBody=null;
            measuredBody=null;
            measuredFont=null;
            bodyPages.Clear();
            bodyPage=expandRows=0;
            alertUnavailable=false;
        }

        static int FitBody(Graphics g,string text,Font font,SizeF box,StringFormat format)
        {
            int chars,lines;
            g.MeasureString(text,font,box,format,out chars,out lines);
            return chars;
        }

        static int SafeBreak(string text,int length)
        {
            if(length>=text.Length)return text.Length;
            int[] starts=System.Globalization.StringInfo.ParseCombiningCharacters(text);
            int i=Array.BinarySearch(starts,length);
            if(i<0)i=~i-1;
            while(i>0)
            {
                int pos=starts[i];
                if(text[pos]!='\u200D' && text[pos-1]!='\u200D' && text[pos]!='\uFE0F')return pos;
                i--;
            }
            return starts.Length>1?starts[1]:text.Length;
        }

        void MeasureBody(Graphics g,Font font,SizeF box,StringFormat style)
        {
            string text=readingBody.Summary;
            if(measuredBody==text && measuredFont==font && measuredScale==S)return;
            int offset=0;
            for(int i=0;i<bodyPage && i<bodyPages.Count;i++)offset+=bodyPages[i].Length;
            bodyPages.Clear();
            measuredScale=S;
            measuredFont=font;
            measuredBody=text;
            bodyPage=0;
            int cursor=0;
            while(cursor<text.Length)
            {
                string rest=text.Substring(cursor);
                int fitted=FitBody(g,rest,font,box,style);
                int count=SafeBreak(rest,fitted);
                if(cursor<=offset)bodyPage=bodyPages.Count;
                bodyPages.Add(rest.Substring(0,count));
                cursor+=count;
            }
        }

        RectangleF ExpandButton(int row)
        {
            return opened.Items.Count==1 ? Rect(159,104,81,30) : Rect(253,37+50*row,57,23);
        }

        bool ReaderClick(Point point)
        {
            if(readingBody!=null)
            {
                if(Rect(21,104,108,30).Contains(point) && opened.Items.Count>1)
                {CloseReader();lastInside=DateTime.Now;Redraw();return true;}
                if(bodyPages.Count>1 && Rect(138,104,122,30).Contains(point))
                {ChangeAlertPage(point.X<panelRect.Left+199*S?-1:1);return true;}
                return false;
            }
            for(int row=0;row<2;row++)
            {
                int i=alertPage*2+row;
                if((expandRows&(1<<row))==0 || i>=opened.Items.Count || !ExpandButton(row).Contains(point))continue;
                readingBody=opened.Items[i];
                lastInside=DateTime.Now;
                alertUnavailable=false;
                Redraw();
                return true;
            }
            return false;
        }

        void DrawReader(Graphics g,Palette p,int a)
        {
            var m=readingBody;
            DrawAlertBadge(g,Rect(22,13,23,23),m.Source);
            AlertLabel(g,m.Heading,54,12,274,23,14,A(p.Ink,a),true);
            AlertLabel(g,m.Received,333,12,64,22,11,A(p.Muted,a),false,true);
            var font=Typography.FontFor(F(13,FontStyle.Regular),m.Summary);
            var box=Rect(22,41,375,60);
            using(var style=new StringFormat(StringFormat.GenericTypographic))
            using(var ink=new SolidBrush(A(p.Ink,a)))
            {
                style.FormatFlags=StringFormatFlags.LineLimit;
                style.Trimming=StringTrimming.None;
                MeasureBody(g,font,box.Size,style);
                g.DrawString(bodyPages[bodyPage],font,ink,box,style);
            }
            if(bodyPages.Count>1)
            {
                DeskLabel(g,"‹",Rect(138,104,30,30),20,A(p.Ink,bodyPage==0?a/3:a),false);
                DeskLabel(g,(bodyPage+1)+" / "+bodyPages.Count,Rect(168,104,62,30),11,A(p.Muted,a),true);
                DeskLabel(g,"›",Rect(230,104,30,30),20,A(p.Ink,bodyPage+1==bodyPages.Count?a/3:a),false);
            }
            DrawAlertActions(g,p,a,m,opened.Items.Count>1?"返回列表":"返回灵动岛");
        }

        void DrawAlertActions(Graphics g,Palette pal,int a,IslandMessage message,string back)
        {
            DeskButton(g,pal,a,"return-alert",back,21,104,108,30,false,null);
            if(alertUnavailable)
                DeskLabel(g,"未找到应用窗口",Rect(249,104,149,30),12,A(pal.Muted,a),false);
            else
                DeskButton(g,pal,a,"switch-alert",message.Call!=CallKind.None?"查看来电":"切到"+message.App,270,104,128,30,true,null);
        }

        void DrawAlertPage(Graphics g,Palette pal)
        {
            var message=readingAlert;
            if(openT<.65f){if(!SideDock || openT<.25f)DrawAlertHint(g,pal,message);return;}
            int a=(int)(255*Smooth((openT-.65f)/.35f));
            expandRows=0;
            if(readingBody!=null){DrawReader(g,pal,a);return;}
            bool call=message.Call!=CallKind.None;
            if(opened.Items.Count>1)
            {
                string title=call?"微信来电":opened.Count>AlertBatch.Limit?"最近 24 条": "消息提醒";
                if(alertUnavailable)title="未找到应用窗口";
                AlertLabel(g,title,20,8,123,22,13,A(pal.Ink,a),true);
                if(!alertUnavailable && opened.Count>0)
                {
                    using(var tag=new SolidBrush(A(pal.Accent,a/6)))FillRound(g,Rect(107,9,82,20),10*S,tag);
                    DeskLabel(g,opened.Count+" 条通知",Rect(107,8,82,21),11,A(pal.Dark?pal.Accent:pal.Ink,a),true);
                }
                if(AlertPages>1)
                {
                    DeskLabel(g,"‹",Rect(294,3,34,30),20,A(pal.Ink,alertPage==0?a/3:a),false);
                    DeskLabel(g,(alertPage+1)+" / "+AlertPages,Rect(325,5,50,26),11,A(pal.Muted,a),true);
                    DeskLabel(g,"›",Rect(372,3,34,30),20,A(pal.Ink,alertPage+1==AlertPages?a/3:a),false);
                }
                else AlertLabel(g,"点按返回",305,8,92,22,11,A(pal.Muted,a),false,true);
                for(int i=0;i<2 && 2*alertPage+i<opened.Items.Count;i++)
                {
                    using(var pen=new Pen(A(pal.Ink,a/10),Math.Max(1,S)))
                        g.DrawLine(pen,panelRect.Left+(i==0?19:66)*S,panelRect.Top+(35+50*i)*S,panelRect.Right-18*S,panelRect.Top+(35+50*i)*S);
                    DrawAlertRow(g,pal,a,i,opened.Items[2*alertPage+i]);
                }
                return;
            }
            if(call)
            {
                pal.Accent=Color.FromArgb(42,201,130);
                using(var wash=new LinearGradientBrush(panelRect,A(pal.Accent,a/6),A(pal.Accent,0),10f))
                    g.FillRectangle(wash,panelRect);
            }
            SenderBadge(g,Rect(21,15,41,41),message,a);
            string app=message.Title.Length!=0?message.App:"通知";
            string label=call?"微信  ·  "+(message.Call==CallKind.Incoming?"来电":message.CallLabel):app+(opened.Count>0?"  ·  "+opened.Count+" 条通知":"");
            AlertLabel(g,label,73,12,233,18,11,A(pal.Muted,a));
            AlertLabel(g,message.Received,316,13,80,18,11,A(pal.Muted,a),false,true);
            AlertLabel(g,message.Heading,73,30,320,25,16,A(pal.Ink,a),true);
            string summary=call?"请在微信中接听或拒绝":message.Summary;
            var font=Typography.FontFor(F(13,FontStyle.Regular),summary);
            var body=Rect(22,61,375,40);
            using(var style=new StringFormat { FormatFlags=StringFormatFlags.LineLimit })
            using(var ink=new SolidBrush(A(pal.Ink,a)))
            {
                if(!call && FitBody(g,summary,font,body.Size,style)<summary.Length)
                {
                    expandRows=1;
                    DeskButton(g,pal,a,"read-alert","展开 ›",159,104,81,30,false,null);
                }
                style.Trimming=StringTrimming.EllipsisCharacter;
                g.DrawString(summary,font,ink,body,style);
            }
            DrawAlertActions(g,pal,a,message,"返回灵动岛");
        }
    }
}
