// Word-level timing and layout for the music island. Absolute timestamps use seconds.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace VineDock
{
    static partial class LyricsService
    {
        public struct Word
        {
            public double Start, End;
            public int First, Limit;
        }
        static readonly Regex YLine = new Regex(@"^\[([0-9]{1,9}),([0-9]{1,9})\]",RegexOptions.Compiled);
        static readonly Regex YWord = new Regex(@"\(([0-9]{1,9}),([0-9]{1,9}),[0-9]{1,9}\)",RegexOptions.Compiled);

        static List<Line> ParseYrc(string raw)
        {
            var result=new List<Line>();
            if (string.IsNullOrEmpty(raw) || raw.Length>1024*1024) return result;
            foreach (var input in raw.TrimStart('\ufeff').Split('\n'))
            {
                if (input.Length>8192) continue;
                var row=input.Trim();
                Match head=YLine.Match(row);
                if (!head.Success) continue;
                int start=int.Parse(head.Groups[1].Value,CultureInfo.InvariantCulture);
                int duration=int.Parse(head.Groups[2].Value,CultureInfo.InvariantCulture);
                var stamps=YWord.Matches(row,head.Length);
                if (duration==0 || stamps.Count==0 || stamps.Count>512 || stamps[0].Index!=head.Length) continue;
                var text=new StringBuilder();
                var words=new List<Word>(stamps.Count);
                int last=start;
                for(int n=0;n<stamps.Count;n++)
                {
                    Match m=stamps[n];
                    int at=int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture);
                    int len=int.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
                    if (at<last || at>start+duration+1000 || len>duration+1000) { words.Clear();break; }
                    last=at;
                    int first=m.Index+m.Length;
                    int limit=n+1<stamps.Count ? stamps[n+1].Index : row.Length;
                    if (limit==first) continue;
                    int from=text.Length;
                    text.Append(row,first,limit-first);
                    words.Add(new Word { Start=at/1000d,End=(at+len)/1000d,First=from,Limit=text.Length });
                }
                string label=text.ToString();
                if (words.Count==0 || string.IsNullOrWhiteSpace(label) || label.Length>1024) continue;
                result.Add(new Line { At=start/1000d,Text=label,Words=words.ToArray() });
                if (result.Count>=12000) break;
            }
            result.Sort((a,b)=>a.At.CompareTo(b.At));
            return result;
        }

        static string Payload(Dictionary<string,object> root,string key)
        {
            object data,value;
            if (root==null || !root.TryGetValue(key,out data)) return null;
            var record=data as Dictionary<string,object>;
            return record!=null && record.TryGetValue("lyric",out value) ? value as string : null;
        }

        static List<Line> ReadLyrics(string json,JavaScriptSerializer ser)
        {
            if (string.IsNullOrEmpty(json) || json.Length>4*1024*1024) return null;
            var root=ser.Deserialize<Dictionary<string,object>>(json);
            var timed=ParseYrc(Payload(root,"yrc"));
            var plain=ParseLrc(Payload(root,"lrc"));
            if (timed.Count==0) return plain.Count>0 ? plain : null;
            // A partial or damaged word track must not suppress the rest of the song.
            if (plain.Count==0 || timed.Count>=plain.Count*.85) return timed;
            foreach (var line in plain)
            {
                int i=IndexAt(timed,line.At+.65);
                if(i>=0 && Math.Abs(timed[i].At-line.At)<=.65 &&
                    timed[i].Text.Trim()==line.Text) {
                    line.Words=timed[i].Words;
                    line.Text=timed[i].Text;
                }
            }
            return plain;
        }

        // A pure lookup also works after a seek, a rate change or a long pause.
        internal static double Highlight(Line line,double time)
        {
            var words=line.Words;
            if(words==null || words.Length==0) return 0;
            int lo=0,hi=words.Length;
            while(lo<hi) {
                int mid=(lo+hi)/2;
                if(words[mid].Start<=time) lo=mid+1;
                else hi=mid;
            }
            if(lo==0) return 0;
            var w=words[lo-1];
            if(time>=w.End) return w.Limit;
            return w.First+(w.Limit-w.First)*(time-w.Start)/(w.End-w.Start);
        }
    }
    sealed partial class IslandForm
    {
        sealed class WordRow
        {
            public string Text;
            public int First,Limit;
            public float Width;
            public int[] Glyphs;
            public float[] Advances;
            public float Cut(double index)
            {
                if(index<=First) return 0;
                if(index>=Limit) return Width;
                int i=Array.BinarySearch(Glyphs,(int)index-First);
                if(i<0) i=(~i)-1;
                double fraction=(index-First-Glyphs[i])/(Glyphs[i+1]-Glyphs[i]);
                return Advances[i]+(Advances[i+1]-Advances[i])*(float)fraction;
            }
        }

        sealed class WordLayout
        {
            string text;
            float width,scale;
            public readonly List<WordRow> Rows=new List<WordRow>();
            public void Fit(Graphics g,string value,float room,float factor,Font font)
            {
                if(text==value && width==room && scale==factor) return;
                text=value;width=room;scale=factor;
                Rows.Clear();
                int[] offsets=StringInfo.ParseCombiningCharacters(value);
                Func<int,int> at=i=>i==offsets.Length ? value.Length : offsets[i];
                using(var fmt=StringFormat.GenericTypographic)
                {
                    fmt.FormatFlags|=StringFormatFlags.NoWrap|StringFormatFlags.MeasureTrailingSpaces;
                    for(int begin=0;begin<offsets.Length;)
                    {
                        int fit=begin+1,end=Math.Min(offsets.Length,begin+128);
                        while(fit<end)
                        {
                            int mid=(fit+end+1)/2;
                            string probe=value.Substring(at(begin),at(mid)-at(begin));
                            if(g.MeasureString(probe,font,PointF.Empty,fmt).Width<=room-2*factor) fit=mid;
                            else end=mid-1;
                        }
                        if(fit<offsets.Length)
                            for(int k=fit;k>begin+(fit-begin)/2;k--)
                                if(char.IsWhiteSpace(value[at(k-1)])) { fit=k;break; }
                        int first=at(begin),limit=at(fit);
                        string label=value.Substring(first,limit-first);
                        int count=fit-begin;
                        var row=new WordRow { Text=label,First=first,Limit=limit,
                            Glyphs=new int[count+1],Advances=new float[count+1] };
                        for(int i=1;i<=count;i++)
                        {
                            row.Glyphs[i]=at(begin+i)-first;
                            row.Advances[i]=g.MeasureString(label.Substring(0,row.Glyphs[i]),font,PointF.Empty,fmt).Width;
                        }
                        row.Width=row.Advances[count];
                        Rows.Add(row);
                        begin=fit;
                    }
                }
            }

            public int Page(double progress,int pageSize)
            {
                int i=0;
                while(i+1<Rows.Count && progress>Rows[i].Limit) i++;
                return i/pageSize*pageSize;
            }
        }

        readonly WordLayout compactWords=new WordLayout(), panelWords=new WordLayout();
        bool wordAnimating;

        bool DrawWords(Graphics g, LyricsService.Line line, double time, float x,float cy,float width,
            bool compact,Palette palette,int alpha)
        {
            if(line==null || line.Words==null || line.Words.Length==0 || width<20*S || !IslandCfg.WordLyrics) return false;
            var layout=compact ? compactWords : panelWords;
            float size=IslandType.Title;
            layout.Fit(g,line.Text,width,S,F(size,FontStyle.Bold));
            double progress=LyricsService.Highlight(line,time);
            bool reduced=Motion.Reduced;
            if(reduced) progress=Math.Floor(progress);
            int pageSize=compact ? 1 : 2;
            int first=layout.Page(progress,pageSize);
            int count=Math.Min(pageSize,layout.Rows.Count-first);
            wordAnimating=!reduced && Playing && progress<line.Text.Length && time>=line.Words[0].Start;
            Color active=A(Mix(palette.Accent,palette.Ink,palette.Dark ? .12f : .38f),alpha);
            Color future=A(Mix(palette.Ink,palette.Paper,.32f),alpha);
            if(palette.Alpha==1)
            {
                active=A(Mix(palette.Accent,palette.Ink,.36f),alpha);
                future=A(palette.Ink,alpha);
            }
            float height=compact ? 23*S : 20*S;
            for(int i=0;i<count;i++)
            {
                WordRow row=layout.Rows[first+i];
                float left=x+(compact ? (width-row.Width)*.5f : 0);
                float top=cy+(i-(count-1)*.5f)*height-height*.5f;
                float cut=row.Cut(progress);
                bool done=progress>=row.Limit;
                DrawText(g,row.Text,left,top,width,height,size,FontStyle.Bold,done ? active : future,StringAlignment.Near);
                if(!done && cut>0)
                {
                    var state=g.Save();
                    g.SetClip(new RectangleF(left-2*S,top,cut+2*S,height),CombineMode.Intersect);
                    DrawText(g,row.Text,left,top,width,height,size,FontStyle.Bold,active,StringAlignment.Near);
                    g.Restore(state);
                }
            }
            return true;
        }

        int? trackStart;
        void BeginTrack(bool animate)
        {
            trackStart=animate && !Motion.Reduced && !GamePaused ? (int?)Environment.TickCount : null;
            if(trackStart.HasValue && timer!=null) timer.Interval=15;
            wordAnimating=lyricMoving=false;
            lyricRow=-1;
            lyricPos=-1;
        }

        float TrackProgress(int now)
        {
            if(!trackStart.HasValue) return 1;
            uint elapsed=unchecked((uint)(now-trackStart.Value));
            if(elapsed>=210 || Motion.Reduced || GamePaused)
            {
                trackStart=null;
                return 1;
            }
            float remaining=1f-elapsed/210f;
            return 1f-remaining*remaining*remaining;
        }

        float trackPhase=1;
        float TrackShift { get { return (1-trackPhase)*5f; } }
    }
}

