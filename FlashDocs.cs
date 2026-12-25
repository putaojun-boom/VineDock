using System;
using System.IO;
using VineWidget;

namespace VineDock
{
    internal static class FlashDocs
    {
        internal static readonly string[] ScopeNames = { "仅本机", "工作收纳框", "近期修改" };
        internal const long RecentWindowTicks = 30L * TimeSpan.TicksPerDay;

        internal static bool Matches(FlashItem item, int scope, long nowTicks)
        {
            if (item == null || item.Kind != 3) return true;
            if (scope == 1) return item.FromWorkShelf;
            if (scope == 2) return item.ModifiedTicks > 0 && nowTicks > item.ModifiedTicks && nowTicks - item.ModifiedTicks <= RecentWindowTicks;
            return true;
        }

        internal static FlashItem Document(string path, bool workShelf, bool indexed)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) return null;
            string name = Path.GetFileName(path.TrimEnd('\\', '/'));
            if (string.IsNullOrWhiteSpace(name)) return null;
            long modified = 0;
            try
            {
                if (File.Exists(path)) modified = File.GetLastWriteTimeUtc(path).Ticks;
                else if (Directory.Exists(path)) modified = Directory.GetLastWriteTimeUtc(path).Ticks;
            }
            catch { }
            string parent = Path.GetDirectoryName(path) ?? "";
            if (modified > 0)
            {
                try { parent = parent + "   ·   " + new DateTime(modified, DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm"); }
                catch { }
            }
            return new FlashItem
            {
                Kind = 3, Name = name, Detail = parent, Target = path,
                Symbol = GlyphKind.Folder, Indexed = indexed, FromWorkShelf = workShelf, ModifiedTicks = modified
            };
        }

        // 0 text, 1 image, 2 pdf, 3 metadata-only (Office/CAD and unknown binary).
        internal static int PreviewKind(string path)
        {
            string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            if (Array.IndexOf(new[] { ".txt", ".md", ".csv", ".log", ".json", ".xml", ".ini", ".yaml", ".yml" }, ext) >= 0) return 0;
            if (Array.IndexOf(new[] { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp" }, ext) >= 0) return 1;
            if (ext == ".pdf") return 2;
            return 3;
        }

        internal static string MetadataNote(string path)
        {
            string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            if (Array.IndexOf(new[] { ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".dwg", ".dxf" }, ext) >= 0)
                return "Office / CAD 文件仅显示文件信息；不运行宏、不联网、不调用外部程序。";
            return "当前类型仅显示文件信息。返回列表按 Enter 可使用默认应用打开。";
        }
    }
}