using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace VineDock
{
    static class MediaCache
    {
        internal static readonly SemaphoreSlim Workers=new SemaphoreSlim(2);
        internal const string Signal="VineDockIslandClearMediaCache";
        static readonly object gate=new object();
        static int version;
        internal static int Version { get {return Volatile.Read(ref version);} }
        #if VINE_TESTS
        internal static string Root {get{return Path.Combine(AppPaths.DataDir,"media-cache");}}
#else
        internal static string Root {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VineDock","media-cache");}}
#endif
        internal static string FileName(string key,string ext)
        {
            using(var hash=SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-","")+ext;
        }
        internal static byte[] Read(string key,string ext)
        {
            try{
                string file=Path.Combine(Root,FileName(key,ext));
                var info=new FileInfo(file);
                if(info.Exists && info.Length>0 && info.Length<=Limit(ext))return File.ReadAllBytes(file);
            }catch{}
            return null;
        }
        static int Limit(string ext){return ext==".jpg"?4194304:1048576;}
        internal static void Write(int epoch,string key,string ext,byte[] bytes)
        {
            if(bytes==null || bytes.Length==0 || bytes.Length>Limit(ext))return;
            lock(gate){
                if(epoch!=Version)return;
                string tmp=null;
                try{
                    Directory.CreateDirectory(Root);
                    string path=Path.Combine(Root,FileName(key,ext));
                    tmp=Path.Combine(Root,Guid.NewGuid().ToString("N")+".tmp");
                    File.WriteAllBytes(tmp,bytes);
                    if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
                    foreach(var file in new DirectoryInfo(Root).GetFiles("*"+ext)
                        .Where(f=>f.FullName!=path).OrderByDescending(f=>f.LastWriteTimeUtc).Skip(59))file.Delete();
                }catch{}finally{if(tmp!=null)try{File.Delete(tmp);}catch{}}
            }
        }

        internal static bool Clear(bool signal)
        {
            bool ok=true;
            lock(gate){
                Interlocked.Increment(ref version);
                foreach(string folder in new[]{Root,Path.Combine(Path.GetDirectoryName(Root),"covers-v3")}){
                    try{
                        if(Directory.Exists(folder))foreach(var f in Directory.GetFiles(folder)){
                            if(f.EndsWith(".jpg") || (folder==Root && f.EndsWith(".json")))File.Delete(f);
                        }
                    }catch{ok=false;}
                }
            }
            MediaFeed.ClearCovers();
            LyricsService.ClearCache();
            if(signal)try{using(var ev=EventWaitHandle.OpenExisting(Signal))ev.Set();}
            catch(WaitHandleCannotBeOpenedException){}catch{ok=false;}
            return ok;
        }
    }
}
