using System;
using System.Drawing;
using System.Windows.Forms;

namespace VineDock
{
    static class FocusClock
    {
        internal const long MaxTicks=120L*TimeSpan.TicksPerMinute;
        internal static long ReadTicks(string key){
            long v;
            return long.TryParse(SetCfg.Get(key),out v) && v>0 && v<=MaxTicks?v:0;
        }
        internal static bool Save(long end,long held,long total,bool rest){
            try{return Write(end,held,total,rest,0);}
            catch(System.IO.IOException ex){Program.Log(ex);return false;}
            catch(UnauthorizedAccessException ex){Program.Log(ex);return false;}
        }
        internal static bool Recent(long end,long now){
            return end>0 && now>=end && now-end<=12L*TimeSpan.TicksPerHour;
        }
        internal static bool Write(long end,long held,long total,bool rest,long expectedEnd){
            if(end>0)held=0;
            if(end<=0 && held<=0){total=0;rest=false;}
            return SetCfg.StoreFocus(new System.Collections.Generic.Dictionary<string,string>{
                {"focus-end",end>0?end.ToString():null},
                {"focus-held",held>0?held.ToString():null},
                {"focus-total",total>0?total.ToString():null},
                {"focus-break",rest?"1":null}
            },expectedEnd);
        }
    }

    sealed partial class IslandForm
    {
        DateTime pauseSince,mediaUntil,nextDeskSync,doneUntil;
        DateTime nextBandRead;
        int deskSecond=-1;
        bool wasDesk,showingDone;
        long heldTicks,focusTotal,endedTimer;
        bool shortBreak;
        int customMinutes=25;
        bool DeskMode {
            get {
                return !HasMedia || (!Playing && pauseSince!=DateTime.MinValue &&
                    (DateTime.UtcNow-pauseSince).TotalSeconds>=12 && DateTime.UtcNow>=mediaUntil && !volumeOpen && !seeking);
            }
        }
        // Reuse the settings timer. The compact view only repaints when its label changes.
        void DeskTick(){
            var now=DateTime.UtcNow;
            if(HasMedia && !Playing){
                if(pauseSince==DateTime.MinValue)pauseSince=now;
            }else{pauseSince=mediaUntil=DateTime.MinValue;}
            if(now>=nextDeskSync){
                nextDeskSync=now.AddSeconds(1);
                CheckReminder(now);
                if(SetUi.ThemeSetting()=="invisible" && now>=nextBandRead && (VineWidget.Program.Board==null || WallpaperTone.Current==null)){
                    nextBandRead=now.AddSeconds(6);
                    System.Threading.Tasks.Task.Run(delegate{
                        try{
                            bool top,bottom,middle;
                            var last=WallpaperTone.Current;
                            SceneEditor.ReadBands(out top,out bottom,out middle);
                            if(last==WallpaperTone.Current)return;
                            BeginInvoke((Action)delegate{
                                SceneEditor.BrightBottom=bottom;SceneEditor.BrightTop=top;SceneEditor.BrightMiddle=middle;
                                Redraw();
                            });
                        }catch(Exception){ /* No accessible static wallpaper. */ }
                    });
                }
                long end;
                if(!long.TryParse(SetCfg.Get("focus-end"),out end) || end<0 || end>DateTime.MaxValue.Ticks)end=0;
                long held=end==0?FocusClock.ReadTicks("focus-held"):0;
                if(heldTicks!=held || focusEnd!=end)deskSecond=-1;
                heldTicks=held;
                focusTotal=FocusClock.ReadTicks("focus-total");
                shortBreak=SetCfg.Get("focus-break")=="1";
                if((held>0 || end>now.Ticks) && toolPage==4)toolPage=0;
                if(end>now.Ticks && end!=focusEnd){
                    heldTicks=0;
                    NotifyState("◷","倒计时开始",Math.Ceiling((end-now.Ticks)/(double)TimeSpan.TicksPerMinute)+" 分钟");
                }
                if(end>0 && end<=now.Ticks){
                    // Claim only the observed timer. A new countdown in Settings takes precedence.
                    bool claimed=false,failed=false;
                    try{claimed=FocusClock.Write(0,0,0,false,end);}
                    catch(System.IO.IOException ex){Program.Log(ex);failed=true;}
                    catch(UnauthorizedAccessException ex){Program.Log(ex);failed=true;}
                    if(failed)nextDeskSync=now.AddSeconds(15);
                    if(endedTimer!=end && (claimed || failed)){
                        endedTimer=end;
                        if(FocusClock.Recent(end,now.Ticks)){
                            string when=new DateTime(end,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm");
                            NotifyState("✓","倒计时结束",(shortBreak?"休息":"专注")+"已于 "+when+" 完成");
                            doneUntil=now.AddSeconds(8);
                        }
                        if(failed)NotifyState("!","计时已结束","无法清除记录，稍后重试");
                    }
                    end=0;focusTotal=0;shortBreak=false;
                }
                focusEnd=end;
            }
            bool desk=DeskMode;
            int stamp=focusEnd>0?(int)Math.Ceiling((focusEnd-now.Ticks)/(double)TimeSpan.TicksPerSecond):DateTime.Now.Minute;
            if(desk!=wasDesk || (desk && (deskSecond!=stamp || (now<doneUntil)!=showingDone))){
                showingDone=now<doneUntil;
                wasDesk=desk;deskSecond=stamp;
                if(desk)volumeOpen=false;
                Redraw();
            }
        }
        void ChangeFocus(long end){
            if(end<=0 && heldTicks==0){focusTotal=0;shortBreak=false;}
            if(!FocusClock.Save(end,heldTicks,focusTotal,shortBreak)){
                nextDeskSync=DateTime.MinValue;
                NotifyState("!","计时未更新","无法保存设置，请检查写入权限");
                return;
            }
            focusEnd=end;nextDeskSync=DateTime.MinValue;doneUntil=DateTime.MinValue;
            pendingNotices.RemoveAll(n=>n.Title=="倒计时开始" || n.Title=="倒计时结束");
            Redraw();
        }
        void StartCountdown(int minutes,bool rest){
            focusTotal=TimeSpan.FromMinutes(Math.Max(5,Math.Min(120,minutes))).Ticks;
            heldTicks=0;shortBreak=rest;toolPage=0;
            ChangeFocus(DateTime.UtcNow.Ticks+focusTotal);
        }
        void ExtendCountdown(){
            long now=DateTime.UtcNow.Ticks;
            long remaining=heldTicks>0?heldTicks:focusEnd-now;
            if(remaining<=0)return;
            long total=Math.Max(remaining,focusTotal);
            long extra=Math.Min(5L*TimeSpan.TicksPerMinute,FocusClock.MaxTicks-total);
            if(extra<=0)return;
            focusTotal=total+extra;
            if(heldTicks>0){heldTicks+=extra;ChangeFocus(0);}
            else ChangeFocus(focusEnd+extra);
        }
        void AdjustCountdown(int delta){
            customMinutes=Math.Max(5,Math.Min(120,customMinutes+delta));Redraw();
        }
        void DrawCountdownEditor(Graphics g,Palette p,int a){
            DeskButton(g,p,a,"home","‹ 返回",18,13,72,27,false,delegate{ShowTool(0);});
            DeskLabel(g,"自定义专注",Rect(100,11,216,28),14,A(p.Ink,a),true);
            DeskButton(g,p,a,"less","−5",19,48,63,34,false,delegate{AdjustCountdown(-5);});
            DeskLabel(g,customMinutes+" 分钟",Rect(85,40,104,46),20,A(p.Ink,a),true);
            DeskButton(g,p,a,"more","+5",192,48,63,34,false,delegate{AdjustCountdown(5);});
            DeskButton(g,p,a,"start","开始专注",266,48,134,34,true,delegate{StartCountdown(customMinutes,false);});
            int[] presets={10,25,45,60};
            for(int i=0;i<presets.Length;i++){
                int minutes=presets[i];
                DeskButton(g,p,a,"pick"+minutes,minutes+" 分钟",19+97*i,96,89,34,customMinutes==minutes,
                    delegate{customMinutes=minutes;Redraw();});
            }
        }
        string Remaining(){
            long ticks=heldTicks>0?heldTicks:Math.Max(0,focusEnd-DateTime.UtcNow.Ticks);
            long sec=(ticks+TimeSpan.TicksPerSecond-1)/TimeSpan.TicksPerSecond;
            return (sec/60).ToString("00")+":"+(sec%60).ToString("00");
        }
        void DeskLabel(Graphics g,string text,RectangleF r,float size,Color ink,bool bold){
            DrawText(g,text,r.X,r.Y,r.Width,r.Height,size,bold?FontStyle.Bold:FontStyle.Regular,ink,StringAlignment.Center);
        }
        void DeskButton(Graphics g,Palette pal,int alpha,string id,string text,float x,float y,float width,float h,bool primary,Action click){
            RectangleF r=Rect(x,y,width,h);
            Color fill=primary?pal.Accent:Color.FromArgb(hoverId==id?53:25,pal.Ink);
            using(var b=new SolidBrush(Color.FromArgb(primary?alpha:fill.A*alpha/255,fill)))FillRound(g,r,Math.Min(11f,h/2)*S,b);
            Color onAccent=(fill.R*299+fill.G*587+fill.B*114)>=145000?Color.FromArgb(14,21,29):Color.White;
            DeskLabel(g,text,r,11f,A(primary?onAccent:pal.Ink,alpha),primary);
            if(openT>.86f && click!=null)AddHit(id,r,delegate{
                pinned=false;lastInside=DateTime.Now;click();
            });
        }
        void DrawDeskCompact(Graphics g,Palette pal,int alpha){
            bool timerOn=focusEnd>0 || heldTicks>0;
            string clock=timerOn?Remaining():DateTime.Now.ToString("HH:mm");
            string tag=timerOn?(heldTicks>0?"暂停":shortBreak?"休息":"专注"):DateTime.Now.ToString("M/d")+" 周"+"日一二三四五六"[(int)DateTime.Now.DayOfWeek];
            if(!timerOn){
                var remaining=reminderUtc-DateTime.UtcNow;
                if(reminderDue)tag="待办提醒";
                else if(remaining.TotalMinutes>0 && remaining.TotalMinutes<=60)tag=(int)Math.Ceiling(remaining.TotalMinutes)+" 分钟后";
            }
            Color ink=A(pal.Ink,alpha);
            bool side=IslandCfg.Dock=="left" || IslandCfg.Dock=="right";
            var save=g.Save();
            if(side){g.TranslateTransform(panelRect.X+panelRect.Width/2,panelRect.Y+panelRect.Height/2);g.RotateTransform(IslandCfg.Dock=="right"?90:-90);}
            else g.TranslateTransform(panelRect.Left+panelRect.Width/2,panelRect.Top+panelRect.Height/2);
            using(var b=new SolidBrush(A(pal.Accent,alpha)))
                g.FillEllipse(b,-60*S,-2.6f*S,5.2f*S,5.2f*S);
            DeskLabel(g,clock,new RectangleF(-53*S,-12*S,51*S,24*S),13,ink,true);
            DeskLabel(g,tag,new RectangleF(1*S,-12*S,62*S,24*S),10,ink,false);
            g.Restore(save);
            if(!expanded)AddHit("island",panelRect,delegate{expanded=true;pinned=false;lastInside=DateTime.Now;});
        }
        void DrawDesk(Graphics g,Palette pal,int alpha){
            bool running=focusEnd>0,paused=heldTicks>0;
            string text=running||paused?Remaining():DateTime.Now.ToString("HH:mm");
            string sub=paused?"已暂停":running?(shortBreak?"休息":"专注")+" · "+new DateTime(focusEnd,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm")+" 结束":DateTime.UtcNow<doneUntil?"计时完成":"选择一段专注时间";
            if(!paused && !running && reminderUtc!=DateTime.MinValue){
                var when=reminderUtc.ToLocalTime();
                sub=reminderDue?"提醒已到 · 查看":(when.Date==DateTime.Today?"今日 ":when.ToString("M/d "))+when.ToString("HH:mm")+" 提醒";
            }
            DeskLabel(g,text,Rect(14,13,146,48),32,A(pal.Ink,alpha),true);
            DeskLabel(g,sub,Rect(11,61,152,22),11,A(pal.Muted,alpha),false);
            DateTime now=DateTime.Now;
            DeskLabel(g,now.ToString("M月d日")+"  星期"+"日一二三四五六"[(int)now.DayOfWeek],Rect(159,12,116,26),11,A(pal.Ink,alpha),true);
            DeskButton(g,pal,alpha,"tools",reminderDue?"提醒 •":reminderUtc!=DateTime.MinValue?"提醒 ›":"工具 ›",278,11,55,26,reminderDue,delegate{ShowTool(reminderUtc!=DateTime.MinValue?3:1);});
            Color ink=A(pal.Ink,alpha);
            DrawPin(g,354,24,6.5f,ink,pal.Paper,userPinned);
            DrawGear(g,389,24,7.5f,ink,pal.Paper);
            if(openT>.86f){
                AddHit("pin",CircleRect(354,24,14),TogglePin);
                AddHit("gear",CircleRect(389,24,14),delegate{SettingsForm.ShowSettings("island");});
            }
            if(running||paused){
                if(focusTotal>0){
                    long left=paused?heldTicks:Math.Max(0,focusEnd-DateTime.UtcNow.Ticks);
                    float filled=(float)Math.Max(0,Math.Min(1,1-left/(double)focusTotal));
                    using(var b=new SolidBrush(Color.FromArgb(38*alpha/255,pal.Ink)))FillRound(g,Rect(20,86,379,3),1.5f*S,b);
                    if(filled>.008f)using(var b=new SolidBrush(A(pal.Accent,alpha)))FillRound(g,Rect(20,86,379*filled,3),1.5f*S,b);
                }
                DeskButton(g,pal,alpha,"pause",paused?"继续":"暂停",167,44,78,36,true,delegate{
                    if(heldTicks>0){long end=DateTime.UtcNow.Ticks+heldTicks;heldTicks=0;ChangeFocus(end);}
                    else{heldTicks=Math.Max(0,focusEnd-DateTime.UtcNow.Ticks);ChangeFocus(0);}
                });
                if(focusTotal<FocusClock.MaxTicks && (paused || focusEnd-DateTime.UtcNow.Ticks<FocusClock.MaxTicks))DeskButton(g,pal,alpha,"extend","+5 分钟",253,44,71,36,false,ExtendCountdown);
                else DeskLabel(g,"已达上限",Rect(253,44,71,36),10,A(pal.Muted,alpha),false);
                DeskButton(g,pal,alpha,"cancel","结束",332,44,68,36,false,delegate{heldTicks=0;ChangeFocus(0);});
            }else{
                DeskButton(g,pal,alpha,"focus","专注 25 分",167,44,83,36,true,delegate{StartCountdown(25,false);});
                DeskButton(g,pal,alpha,"break","休息 5 分",258,44,77,36,false,delegate{StartCountdown(5,true);});
                DeskButton(g,pal,alpha,"custom","自定义",343,44,57,36,false,delegate{ShowTool(4);});
            }
            DeskButton(g,pal,alpha,"calendar","日历",19,96,89,34,false,delegate{WinUtil.Combo(WinUtil.VK_LWIN,(byte)'N');});
            DeskButton(g,pal,alpha,"calc","计算器",116,96,89,34,false,VineWidget.SystemActions.OpenCalculator);
            DeskButton(g,pal,alpha,"clip","剪贴板",213,96,89,34,false,delegate{WinUtil.Combo(WinUtil.VK_LWIN,(byte)'V');});
            if(HasMedia)DeskButton(g,pal,alpha,"player","播放器",310,96,90,34,false,delegate{mediaUntil=DateTime.UtcNow.AddSeconds(45);Redraw();});
            else DeskButton(g,pal,alpha,"docs","文档",310,96,90,34,false,delegate{ShellOpen.Open(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));});
        }
    }
}
