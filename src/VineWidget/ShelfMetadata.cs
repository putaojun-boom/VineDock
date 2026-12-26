using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace VineWidget
{
    // No file-system calls while rendering a card. One worker and at most 128 pending paths.
    internal static class ShelfMetadata
    {
        sealed class Value
        {
            internal string Date, Kind;
            internal DateTime Until;
        }
        static readonly Dictionary<string,Value> cache=new Dictionary<string,Value>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> pending=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly Queue<string> queue=new Queue<string>();
        static bool running;
        static int changed;

        internal static bool ConsumeChanges() { return Interlocked.Exchange(ref changed,0)!=0; }

        internal static string Read(string path,bool date)
        {
            if(string.IsNullOrEmpty(path))return "";
            lock(queue){
                Value v;
                if((!cache.TryGetValue(path,out v) || v.Until<DateTime.UtcNow) && queue.Count<128 && pending.Add(path)){
                    queue.Enqueue(path);
                    if(!running){running=true;ThreadPool.QueueUserWorkItem(Work);}
                }
                return v==null?"—":date?v.Date:v.Kind;
            }
        }
        static void Work(object state)
        {
            while(true){
                string path;
                lock(queue){
                    if(queue.Count==0){running=false;return;}
                    path=queue.Dequeue();
                }
                var v=new Value{Date="—",Kind="—",Until=DateTime.UtcNow.AddSeconds(45)};
                try {
                    var attr=File.GetAttributes(path);
                    string ext=Path.GetExtension(path).ToLowerInvariant();
                    v.Kind=(attr&FileAttributes.Directory)!=0?"文件夹":
                        ext==".lnk" || ext==".exe" || ext==".url" || ext==".appref-ms"?"应用":"文件";
                    var time=File.GetLastWriteTime(path);
                    if(time.Year>1601)v.Date=time.ToString("MM/dd",System.Globalization.CultureInfo.InvariantCulture);
                } catch { }
                lock(queue){
                    pending.Remove(path);
                    if(cache.Count>=512){
                        string first=null;
                        foreach(var key in cache.Keys){first=key;break;}
                        if(first!=null)cache.Remove(first);
                    }
                    cache[path]=v;
                }
                Interlocked.Exchange(ref changed,1);
            }
        }
    }
}
