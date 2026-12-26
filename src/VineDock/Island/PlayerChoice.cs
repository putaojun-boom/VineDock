using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace VineDock
{
    static partial class MediaFeed
    {
        static volatile string[] available=new string[0];
        static volatile string preferred="", activeChoice="";
        internal static string[] Sources { get { return available; } }
        internal static string Preferred { get { return preferred; } }
        internal static string ActiveChoice { get { return activeChoice; } }

        internal static string SelectSource(string wanted,IEnumerable<string> sources)
        {
            return sources.FirstOrDefault(x=>string.Equals(x,wanted,StringComparison.OrdinalIgnoreCase))??"";
        }

        internal static void Choose(string source)
        {
            SetCfg.StoreOptions(new Dictionary<string,string>{{"media-preferred",
                source==""?null:Convert.ToBase64String(Encoding.UTF8.GetBytes(source))}});
            preferred=source;
            activeChoice=source;
            pinnedSource="";
            System.Threading.Interlocked.Increment(ref playbackSerial);
            System.Threading.Interlocked.Increment(ref seekVersion);
        }

        // Run on the existing serialized poller. The context menu only consumes a snapshot.
        static object RefreshChoices(MediaInfo native)
        {
            string wanted="";
            try{wanted=Encoding.UTF8.GetString(Convert.FromBase64String(SetCfg.Get("media-preferred")??""));}catch{}
            var choices=new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase);
            if(native!=null)choices["cloudmusic"]=null;
            try{
                foreach(object s in (IEnumerable)Rt.Call(manager,"GetSessions")){
                    var name=SourceOf(s);
                    if(!string.IsNullOrWhiteSpace(name) && !IsDouyinSource(name) && !choices.ContainsKey(name))choices[name]=s;
                }
            }catch { return null; }
            available=choices.Keys.ToArray();
            preferred=wanted;
            activeChoice=SelectSource(wanted,available);
            if(wanted.Length>0)pinnedSource="";
            object selected;
            return choices.TryGetValue(activeChoice,out selected)?selected:null;
        }

        internal static bool AllowsCard(MediaInfo card)
        {
            string choice=activeChoice;
            return card!=null && (choice.Length==0 || (choice=="cloudmusic"?card.CloudPid!=0:
                card.Session!=null && string.Equals(choice,card.Source,StringComparison.OrdinalIgnoreCase)));
        }
    }

    sealed partial class IslandForm
    {
        int choiceVersion;
        bool wasFallback;
        void ShowPlayerMenu(System.Drawing.Point at)
        {
            var menu=new ContextMenuStrip();
            menu.Items.Add("打开灵动岛工具",null,delegate {ShowTool(reminderDue?3:1);});
            menu.Items.Add(new ToolStripSeparator());
            string wanted=MediaFeed.Preferred;
            Action<string,string> add=(source,label)=>{
                var item=new ToolStripMenuItem(label.Replace("&","&&")){Checked=source==wanted};
                item.Click+=delegate {
                    try{
                        MediaFeed.Choose(source);
                        ++choiceVersion;
                        ResetPlayerVolume();CancelSeek();
                        lastPollAt=nextFullPoll=DateTime.MinValue;
                        NotifyState("♪",source==""?"自动选择播放器":"已固定播放器",label);
                    }catch{NotifyState("!","未能保存播放器","请检查配置权限");}
                };
                menu.Items.Add(item);
            };
            add("","自动选择播放器");
            foreach(string source in MediaFeed.Sources)
                add(source,source=="cloudmusic"?"网易云音乐（本机）":NowPlayingPanel.AppName(source));
            if(wanted!="" && MediaFeed.ActiveChoice=="")
                menu.Items.Add("固定来源离线，暂时自动选择").Enabled=false;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("重新获取歌词和封面",null,delegate{
                if(!HasMedia)return;
                clearedLyricKey=null;
                LyricsService.Retry(media.Title,media.Artist,media.SongId);
                MediaFeed.RetryCover(media.Title,media.Artist,media.SongId);
                UpdateLyrics();
                nextFullPoll=DateTime.MinValue;
                Redraw();
            }).Enabled=HasMedia;
            toolDialogOpen=true;
            menu.Closed+=delegate{toolDialogOpen=false;menu.Dispose();};
            menu.Show(this,at);
        }
    }
}
