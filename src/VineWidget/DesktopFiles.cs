using System;
using System.Collections.Generic;
using System.IO;

namespace VineWidget
{
    // 「常用文档」不再只靠手动添加：它直接读桌面，把文档、截图、图片、压缩包和其它文件
    // 分组摆在卡片里。桌面上的子文件夹也读一层，所以「大片感_车牌清晰_4K」这类放图片的
    // 文件夹不会再被漏掉——以前只扫桌面根目录，里面的 40 张图一张都进不来。
    // The scan is deliberately cheap and cached: the board repaints several times a second, and a
    // desktop folder listing is far too slow to run per frame.
    static class DesktopFiles
    {
        public const int GroupCount = 4;
        public static readonly string[] GroupNames = { "文档", "截图", "图片", "压缩包" };

        const int DocGroup = 0;
        const int ShotGroup = 1;
        const int PicGroup = 2;
        const int ZipGroup = 3;

        // 桌面上有什么就列什么，不再按组截断：要看清整张桌面，就得给全部文件留位置。
        // 代价是卡片会随文件数长高，长到下一张卡顶上时由布局自己让位。

        // Archives used to fall through every extension list, so a .zip sitting on the
        // Desktop never appeared in the card at all.
        static readonly string[] ZipExt =
        {
            ".zip", ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".zst", ".iso", ".cab"
        };

        static readonly string[] DocExt =
        {
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".md",
            ".csv", ".rtf", ".odt", ".ods", ".odp", ".wps", ".et", ".dps"
        };

        static readonly string[] PicExt =
        {
            ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".heic"
        };

        // Everything the common screenshot tools stamp into a file name. Windows' own tool writes
        // "屏幕截图" / "Screenshot"; Snipaste, QQ 和微信 write their own prefixes.
        static readonly string[] ShotWords =
        {
            "screenshot", "screen shot", "screen_shot", "snipaste", "snipping", "capture",
            "截图", "截屏", "屏幕快照", "屏幕截图", "qq截图", "微信截图", "全屏截图"
        };

        static readonly List<string>[] Empty =
        {
            new List<string>(), new List<string>(), new List<string>(), new List<string>()
        };

        static readonly object Gate = new object();
        static List<string>[] cached = Empty;
        static int[] cachedTotals = new int[GroupCount];
        static DateTime cachedAt = DateTime.MinValue;
        static bool scanning;
        static int revision;
        static List<string>[] pending;
        internal static bool ApplyPending(){
            lock(Gate){
                if(pending==null)return false;
                bool changed=false;
                for(int i=0;i<GroupCount;i++){
                    if(!System.Linq.Enumerable.SequenceEqual(cached[i],pending[i]))changed=true;
                }
                if(changed)Publish(pending);
                pending=null;
                return changed;
            }
        }
        static void Publish(List<string>[] lists){
            cached=lists;
            cachedTotals=Array.ConvertAll(lists,list=>list.Count);
        }

        public static string Folder
        {
            get
            {
                try { return Environment.GetFolderPath(Environment.SpecialFolder.Desktop); }
                catch { return ""; }
            }
        }

        public static List<string> Get(int group)
        {
            Refresh();
            List<string>[] all;
            lock (Gate) all = cached;
            if (all == null || group < 0 || group >= all.Length) return new List<string>();
            return all[group];
        }

        public static int Count(int group)
        {
            return Get(group).Count;
        }

        // How many files this group actually holds, before the per-group cap. The group header
        // prints this number so a capped list never looks like a missed file.
        public static int TotalOf(int group)
        {
            Refresh();
            int[] totals;
            lock (Gate) totals = cachedTotals;
            if (totals == null || group < 0 || group >= totals.Length) return 0;
            return totals[group];
        }

        // A file was deleted from the card: the four second window would keep showing it.
        public static void Invalidate()
        {
            lock (Gate){cachedAt=DateTime.MinValue;pending=null;revision++;}
        }

        public static int Total
        {
            get
            {
                int n = 0;
                for (int g = 0; g < GroupCount; g++) n += Count(g);
                return n;
            }
        }

        static bool IsShot(string name)
        {
            for (int i = 0; i < ShotWords.Length; i++)
                if (name.IndexOf(ShotWords[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // Returns -1 for a type this list does not know. The caller decides what an unknown
        // extension means: on the Desktop root it is still a file the user put there and must be
        // visible, inside a sub folder it is almost always a source tree or build output.
        internal static int Classify(string name, string ext)
        {
            if (Array.IndexOf(PicExt, ext) >= 0) return IsShot(name) ? ShotGroup : PicGroup;
            if (Array.IndexOf(ZipExt, ext) >= 0) return ZipGroup;
            if (Array.IndexOf(DocExt, ext) >= 0) return DocGroup;
            return -1;
        }

        // One folder, one pass. `root` decides whether unknown types are worth keeping: a Desktop
        // shortcut is a shortcut, but inside a sub folder an unknown extension is usually a
        // source tree the card has no business listing.
        static void ScanDir(string folder, bool root, List<FileInfo>[] found)
        {
            string[] files;
            try { files = Directory.GetFiles(folder); }
            catch { return; }
            for (int i = 0; i < files.Length; i++)
            {
                string path = files[i];
                string name = Path.GetFileName(path);
                string ext = Path.GetExtension(name).ToLowerInvariant();
                if (ext == ".lnk" || ext == ".url" || ext == ".ini" || ext == ".tmp" ||
                    ext == ".dat" || ext == ".db") continue;
                if (name.StartsWith("~$", StringComparison.Ordinal)) continue; // Office lock files

                int group = Classify(name, ext);
                if (group < 0)
                {
                    if (!root && ext!=".dwg" && ext!=".dxf" && ext!=".stp" && ext!=".step" && ext!=".xlsm") continue;
                    // 桌面根上的 .dwg / .psd / .mp4 以前被直接跳过，卡片里一个都看不见。
                    group = DocGroup;
                }

                try { found[group].Add(new FileInfo(path)); } catch { }
            }
        }

        static void Refresh()
        {
            int token;
            lock(Gate){
                bool initial=cachedAt==DateTime.MinValue;
                if(!initial && (scanning || DateTime.UtcNow-cachedAt<TimeSpan.FromSeconds(4)))return;
                cachedAt=DateTime.UtcNow;
                token=revision;
                if(!initial){
                    scanning=true;
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate{
                        try{
                            var lists=ReadFolder();
                            lock(Gate)if(token==revision)pending=lists;
                        }catch(Exception){}
                        finally{lock(Gate)scanning=false;}
                    });
                    return;
                }
            }
            // First layout and explicit deletion need immediate, consistent rows.
            try{
                var first=ReadFolder();
                lock(Gate)if(token==revision)Publish(first);
            }catch(Exception){}
        }
        static List<string>[] ReadFolder(){
            List<FileInfo>[] found =
            {
                new List<FileInfo>(), new List<FileInfo>(), new List<FileInfo>(),
                new List<FileInfo>(), new List<FileInfo>()
            };
            try
            {
                string folder = Folder;
                if (folder.Length > 0 && Directory.Exists(folder))
                {
                    // 只看桌面这一层。子文件夹里的东西（一个 40 张图的素材包、一个 142 个
                    // .cs 的源码目录）不属于"桌面上摆着的东西"，塞进卡片只会把卡片撑爆。
                    ScanDir(folder, true, found);
                }
            }
            catch { }

            List<string>[] lists = new List<string>[GroupCount];
            for (int g = 0; g < GroupCount; g++)
            {
                List<FileInfo> list = found[g];
                list.Sort(delegate(FileInfo a, FileInfo b)
                {
                    int byTime = b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc);
                    return byTime != 0 ? byTime : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
                lists[g] = new List<string>(list.Count);
                for (int i = 0; i < list.Count; i++) lists[g].Add(list[i].FullName);
            }

            return lists;
        }
    }
}
