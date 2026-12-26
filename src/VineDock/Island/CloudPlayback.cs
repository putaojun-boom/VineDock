// Playback format and local player commands adapted from Daozai 0.6.77
// Copyright (c) 2026 小唐的Token and Daozai contributors, MIT. See LICENSE-Daozai.txt.
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace VineDock
{
    // Used on the media worker under MediaFeed's poll lock. Keep only the current
    // song and an incomplete playback line. Never write or send raw events.
    internal sealed class CloudPlayback
    {
        internal const string DaozaiLicense = @"MIT License

Copyright (c) 2026 小唐的Token and Daozai contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the ""Software""), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED ""AS IS"", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.";
        const int Limit = 4 * 1024 * 1024;
        const string Marker = "【playing】,";
        const string Host = "OrpheusBrowserHost";
        static readonly string PathName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NetEase","CloudMusic","cloudmusic.elog");
        static readonly byte[] Lookup = BuildLookup();
        static readonly byte[] Signal = Encoding.UTF8.GetBytes(Marker);
        readonly byte[] block = new byte[32768], line = new byte[262144];
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 262144, RecursionLimit = 40 };
        long offset, creation, id, stamp;
        int used;
        uint pid;
        bool skip, ready, running;
        string name, artist;
        double position, length;

        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string label, string caption);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] static extern ushort GlobalFindAtom(string atom);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

        static byte[] BuildLookup()
        {
            byte[] table = new byte[256];
            for (int b=0; b<table.Length; b++)
            {
                int upper = b >> 4;
                table[b] = (byte)(((upper ^ ((b+8)&15)) << 4) | (upper ^ 3));
            }
            return table;
        }

        static IntPtr Player(out uint owner)
        {
            owner = 0;
            IntPtr hwnd = FindWindow(Host, null);
            if (hwnd == IntPtr.Zero || GetWindowThreadProcessId(hwnd, out owner)==0 ||
                !string.Equals(Proc.Name(owner), "cloudmusic", StringComparison.OrdinalIgnoreCase)) return IntPtr.Zero;
            return hwnd;
        }

        public static bool Command(MediaInfo card, string key)
        {
            uint owner;
            IntPtr hwnd = Player(out owner);
            if (hwnd == IntPtr.Zero || hwnd != card.PlayerWindow || owner != card.CloudPid) return false;
            string command = key=="play" ? "play_pause_local" : key=="prev" ? "prev_local" : key=="next" ? "next_local" : null;
            if (command == null) return false;
            ushort atom = GlobalFindAtom(command);
            return atom != 0 && PostMessage(hwnd, 0x0312, new IntPtr(atom), IntPtr.Zero);
        }

        void ClearTrack(long song)
        {
            id = song; ready = running = false; position = length = 0;
            name = artist = "";
        }

        void Reset(uint owner)
        {
            ClearTrack(0); pid = owner; used = 0; skip = false;
            stamp = creation = offset = 0;
        }

        public MediaInfo Poll()
        {
            uint owner;
            IntPtr hwnd = Player(out owner);
            if (hwnd == IntPtr.Zero) { if (pid!=0) Reset(0); return null; }
            try
            {
                using (var f = new FileStream(PathName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                {
                    long fileId = File.GetCreationTimeUtc(PathName).Ticks;
                    long end = f.Length;
                    if (pid!=owner || creation!=fileId || end<offset) Reset(owner);
                    creation = fileId;
                    if (end-offset>Limit) { offset=end-Limit; used=0; skip=true; }
                    if (offset < end)
                    {
                        f.Seek(offset,SeekOrigin.Begin);
                        while (offset<end)
                        {
                            int n=f.Read(block,0,(int)Math.Min(block.Length,end-offset));
                            if (n<=0) break;
                            Ingest(block,n);
                            offset+=n;
                        }
                    }
                }
                MediaInfo card=Snapshot((long)GetTickCount64());
                if (card==null) return null;
                card.PlayerWindow=hwnd;
                return card;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        internal void Ingest(byte[] data, int count)
        {
            for (int i=0; i<count; ++i)
            {
                byte b=Lookup[data[i]];
                if (b==10)
                {
                    if (!skip && used>0 && line[0]=='[')
                    {
                        int marker=Array.IndexOf(line,Signal[0],0,used);
                        while (marker>=0 && marker+Signal.Length<used)
                        {
                            int j=1;
                            while (j<Signal.Length && line[marker+j]==Signal[j]) ++j;
                            if (j==Signal.Length)
                            {
                                try { Accept(Encoding.UTF8.GetString(line,0,used)); }
                                catch (ArgumentException) { }
                                catch (InvalidOperationException) { }
                                break;
                            }
                            marker=Array.IndexOf(line,Signal[0],marker+1,used-marker-1);
                        }
                    }
                    used=0; skip=false;
                }
                else if (!skip)
                {
                    if (used==line.Length) skip=true;
                    else line[used++]=b;
                }
            }
        }

        static object Field(Dictionary<string,object> row,string key)
        {
            object v;
            return row!=null && row.TryGetValue(key,out v) ? v : null;
        }

        double At(long tick) { return position+(running ? Math.Max(0,tick-stamp)*.001 : 0); }

        internal void Accept(string row)
        {
            int end=row.IndexOf(']');
            if (end<2 || end>300) return;
            string[] fields=row.Substring(1,end-1).Split(':');
            uint owner; long at;
            if (fields.Length<4 || !uint.TryParse(fields[0],out owner) || owner!=pid ||
                !long.TryParse(fields[3],out at) || at<stamp) return;
            int start=row.IndexOf(Marker,end,StringComparison.Ordinal);
            if (start<0) return;
            start+=Marker.Length;
            int comma=row.IndexOf(',',start);
            if (comma<=start || comma-start>96) return;
            string action=row.Substring(start,comma-start).Trim().Trim('"');
            string arg=row.Substring(comma+1).Trim();
            bool native=action.StartsWith("native",StringComparison.Ordinal);
            long song;
            if (action=="playOneTrackInPlayingList" || action=="checkPlayPrivilege")
            {
                var root=json.DeserializeObject(arg) as Dictionary<string,object>;
                var track=Field(root,"track") as Dictionary<string,object> ?? root;
                string title=Field(track,"name") as string;
                if (string.IsNullOrWhiteSpace(title) || title.Length>1024 ||
                    !long.TryParse(Convert.ToString(Field(track,"id")),out song) || song<=0) return;
                if (song!=id)
                {
                    if (action=="checkPlayPrivilege" && id!=0) return;
                    ClearTrack(song);
                }
                name=title.Trim();
                var list=Field(track,"artists") as object[];
                var names=new List<string>();
                if (list!=null) foreach(object item in list)
                {
                    var a=Field(item as Dictionary<string,object>,"name") as string;
                    if (!string.IsNullOrWhiteSpace(a) && a.Length<256 && names.Count<15) names.Add(a.Trim());
                }
                if (names.Count>0) artist=string.Join(" / ",names.ToArray());
                long ms;
                if (long.TryParse(Convert.ToString(Field(track,"duration")),out ms) && ms>0 && ms<86400000) length=ms*.001;
                return;
            }
            if (native && action.Contains("load完成"))
            {
                var root=json.DeserializeObject(arg) as Dictionary<string,object>;
                if (!long.TryParse(Convert.ToString(Field(root,"songId")),out song) || song<=0) return;
                // Same-song reload (output device change, resume after a CEF/buffer refresh) must
                // not rewind a mid-song timeline to 0. New songs still start at zero.
                if (id!=song) { ClearTrack(song); position=0; }
                else if (length>0 && At(at)>=length-1) position=0;
                else position=At(at);
                long ms;
                if (long.TryParse(Convert.ToString(Field(root,"songDuration")),out ms) && ms>0 && ms<86400000)
                    length=ms*.001;
                running=true;
            }
            else if (id>0 && (action=="setPlayingPosition" || action=="loadingSeek"))
            {
                double seconds;
                if (!double.TryParse(arg.Split(',')[0],NumberStyles.Float,CultureInfo.InvariantCulture,out seconds) ||
                    !(seconds>=0 && seconds<86400) || (length>0 && seconds>length+1)) return;
                // NetEase logs the remembered playback position as loadingSeek right before
                // play starts (and often follows with setPlayingPosition). Honor both so a
                // resumed mid-song track never flashes as 0:00.
                position=seconds;
            }
            else if (id>0 && native && action.EndsWith("state",StringComparison.Ordinal))
            {
                string[] parts=arg.Split(',');
                string state=parts[0].Trim().Trim('"');
                if (state!="1" && state!="2") return;
                // Reject a late pause/play event belonging to the previous track's play
                // instance; otherwise rapid Next/Prev calls can pause the new song's clock.
                if (parts.Length>1)
                {
                    string play=parts[1].Trim().Trim('"');
                    int cut=play.IndexOf('_');
                    long playSong;
                    if (cut>0 && long.TryParse(play.Substring(0,cut),out playSong) && playSong!=id) return;
                }
                position=At(at);running=state=="1";
            }
            else return;
            stamp=at;
            ready=true;
        }

        internal MediaInfo Snapshot(long tick)
        {
            // A title can be missing when the metadata line scrolled out of the initial tail
            // window; MediaFeed fills it from the player window instead of dropping the real
            // playback clock and falling back to a 0:00 estimate.
            if (!ready || id<=0 || tick<stamp || tick-stamp>86400000) return null;
            double seconds=At(tick);
            if (seconds<0) seconds=0;
            if (length>0 && seconds>length+3) seconds=length; // finished/ended: hold at the end, never restart at 0
            return new MediaInfo {
                Source="cloudmusic",CloudPid=pid,SongId=id,Title=name??"",Artist=artist??"",Playing=running,
                HasTimeline=true,Duration=length,Position=length>0 ? Math.Min(seconds,length):seconds,
                TimelineTicks=stamp,SampleTicks=DateTime.UtcNow.Ticks
            };
        }
    }
}

