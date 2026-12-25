// Complete configuration backup: one .vdbackup container holding the main dock config,
// widget layout, icon map and the current appearance snapshot (including theme colour).
// Entries are read into memory with strict name/size limits before anything on disk changes.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Text;

namespace VineDock
{
    static class ConfigBackup
    {
        internal const string Header = "# VineDock backup 1";
        const int MaxEntry = 2097152;
        const int MaxTotal = 67108864;
        const string Prefix = "custom-pack/";
        internal static string CleanWidgets(string text)
        {
            var output = new StringBuilder();
            using (var input = new StringReader(text.TrimStart('\uFEFF'))) {
                string line;
                while ((line = input.ReadLine()) != null) {
                    int split = line.IndexOf('=');
                    if (split >= 0 && line.Substring(0,split).Trim().Equals("shutdown-at",StringComparison.OrdinalIgnoreCase)) continue;
                    output.AppendLine(line);
                }
            }
            return output.ToString();
        }

        static void NoLinks(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("不支持链接文件或目录 " + Path.GetFileName(path));
        }
        static readonly string[] Allowed = { "manifest.txt", "dock.txt", "widgets.txt", "iconmap.txt", "theme.vdtheme" };
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        internal static bool SafeName(string name)
        {
            if (Array.IndexOf(Allowed, name) >= 0) return true;
            if (name == null || !name.StartsWith(Prefix,StringComparison.Ordinal)) return false;
            string leaf = name.Substring(Prefix.Length);
            return leaf.Length > 0 && leaf.Length <= 150 && leaf == leaf.Trim() &&
                leaf.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !leaf.StartsWith(".") &&
                !System.Text.RegularExpressions.Regex.IsMatch(leaf, @"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]|CONIN\$|CONOUT\$)\s*\.", System.Text.RegularExpressions.RegexOptions.IgnoreCase) &&
                IconPack.IsPackFile(leaf);
        }

        internal static void Export(string zipPath, string dataDir)
        {
            if (string.IsNullOrEmpty(zipPath) || string.IsNullOrEmpty(dataDir)) throw new ArgumentException();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(zipPath)));
            string theme = Path.Combine(Path.GetTempPath(), "vinedock-theme-" + Guid.NewGuid().ToString("N") + ".vdtheme");
            string pending = zipPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Appearance.Save(theme);
                using (var fs = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    string manifest = Header + "\r\nVersion=" + typeof(ConfigBackup).Assembly.GetName().Version.ToString(3)
                        + "\r\nCreated=" + DateTime.UtcNow.ToString("o") + "\r\n";
                    Add(zip, "manifest.txt", Utf8.GetBytes(manifest));
                    AddFile(zip, "dock.txt", Path.Combine(dataDir, "dock.txt"));
                    string layout = Path.Combine(dataDir, "widgets.txt");
                    if(File.Exists(layout)) Add(zip,"widgets.txt",Utf8.GetBytes(CleanWidgets(File.ReadAllText(layout,Utf8))));
                    string icons = Path.Combine(dataDir,"custom-pack");
                    if(Directory.Exists(icons)) {
                        NoLinks(icons);
                        foreach(string file in Directory.EnumerateFiles(icons).Where(IconPack.IsPackFile)) {
                            NoLinks(file);
                            string key = Prefix + Path.GetFileName(file);
                            if(!SafeName(key)) throw new InvalidDataException("图标名称无效 " + key);
                            AddFile(zip,key,file);
                        }
                    }
                    AddFile(zip, "iconmap.txt", Path.Combine(dataDir, "iconmap.txt"));
                    AddFile(zip, "theme.vdtheme", theme);
                }
                Read(pending);
                if(File.Exists(zipPath)) File.Replace(pending,zipPath,null); else File.Move(pending,zipPath);
            }
            finally
            {
                try { File.Delete(pending); } catch { }
                try { if (File.Exists(theme)) File.Delete(theme); } catch { }
            }
        }

        static void AddFile(ZipArchive zip, string name, string path)
        {
            if (!File.Exists(path)) return;
            if (new FileInfo(path).Length > MaxEntry) throw new InvalidDataException(name + " 超过备份大小限制。");
            Add(zip, name, File.ReadAllBytes(path));
        }

        static void Add(ZipArchive zip, string name, byte[] data)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (Stream stream = entry.Open()) stream.Write(data, 0, data.Length);
        }

        internal static Dictionary<string, byte[]> Read(string zipPath)
        {
            var result = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            using (ZipArchive zip = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string name = entry.FullName;
                    if (string.IsNullOrEmpty(name) || !SafeName(name) || result.ContainsKey(name))
                        throw new InvalidDataException("备份包含不支持的条目。");
                    if (result.Count >= 1024 || entry.Length < 0 || entry.Length > MaxEntry || (total += entry.Length) > MaxTotal)
                        throw new InvalidDataException("备份包超过大小限制。");
                    using (Stream stream = entry.Open())
                    using (var memory = new MemoryStream())
                    {
                        byte[] buffer = new byte[8192];
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            if (memory.Length + read > MaxEntry) throw new InvalidDataException("备份条目过大。");
                            memory.Write(buffer, 0, read);
                        }
                        if (memory.Length != entry.Length) throw new InvalidDataException("备份长度不匹配。");
                        result[name] = memory.ToArray();
                    }
                }
            }
            byte[] manifestBytes;
            if (!result.TryGetValue("manifest.txt", out manifestBytes)) throw new InvalidDataException("备份缺少清单文件。");
            string manifest;
            try { manifest = Utf8.GetString(manifestBytes); }
            catch { throw new InvalidDataException("备份清单编码无效。"); }
            string[] lines = manifest.Replace("\r", "").Split('\n');
            if (lines.Length == 0 || lines[0] != Header) throw new InvalidDataException("不是 VineDock 完整备份文件。");
            byte[] dock;
            if (!result.TryGetValue("dock.txt", out dock) || dock.Length == 0) throw new InvalidDataException("备份缺少主配置。");
            foreach (KeyValuePair<string, byte[]> pair in result)
            {
                if(pair.Key.StartsWith(Prefix,StringComparison.Ordinal)) continue;
                string text;
                try { text = Utf8.GetString(pair.Value); }
                catch { throw new InvalidDataException(pair.Key + " 编码无效。"); }
                if (text.IndexOf('\0') >= 0) throw new InvalidDataException(pair.Key + " 含有无效字符。");
            }
            if (ConfigFile.IsBroken(Utf8.GetString(dock))) throw new InvalidDataException("主配置无效。");
            if (result.ContainsKey("widgets.txt")) {
                string clean = CleanWidgets(Utf8.GetString(result["widgets.txt"]));
                if (!ConfigFile.WidgetData(clean)) throw new InvalidDataException("组件配置无效。");
                result["widgets.txt"] = Utf8.GetBytes(clean);
            }
            if (result.ContainsKey("theme.vdtheme")) {
                string path = Path.GetTempFileName();
                try {
                    File.WriteAllBytes(path,result["theme.vdtheme"]);
                    // The dock file already contains all appearance directives. Validate the
                    // standalone snapshot, but never rewrite or reorder the original dock file.
                    Appearance.ParseTheme(path);
                } finally { File.Delete(path); }
            }
            return result;
        }

        internal static string Preview(Dictionary<string,byte[]> files)
        {
            string version = Utf8.GetString(files["manifest.txt"]).Split('\n').FirstOrDefault(x=>x.StartsWith("Version="));
            return "备份版本 " + (version == null ? "未知" : version.Substring(8).Trim()) +
                "\n主配置" + (files.ContainsKey("widgets.txt") ? "、组件布局" : "") +
                (files.ContainsKey("iconmap.txt") ? "、图标映射" : "") + (files.ContainsKey("theme.vdtheme") ? "、主题" : "") +
                "\n自定义图标 " + files.Keys.Count(x=>x.StartsWith(Prefix)) +
                " 个，同名文件将被替换。定时关机任务不会导入。\n\n保留现有文件的 .bak 副本，完成后重启，是否继续？";
        }

        internal static void Restore(string zipPath) { Apply(Read(zipPath), AppPaths.DataDir); }

        internal static void Apply(Dictionary<string,byte[]> files,string dir)
        {
            if (VineWidget.Config.SavePending) throw new IOException("组件仍有待保存的修改，请稍后重试。");
            var staged = new Dictionary<string,string>();
            var done = new Stack<KeyValuePair<string,bool>>();
            try {
                foreach(var item in files) {
                    if(!SafeName(item.Key)) throw new InvalidDataException();
                    if(item.Key=="manifest.txt" || item.Key=="theme.vdtheme") continue;
                    string target = Path.Combine(dir,item.Key.Replace('/','\\'));
                    string parent = Path.GetDirectoryName(target);
                    Directory.CreateDirectory(parent);
                    NoLinks(parent);
                    if(File.Exists(target)) NoLinks(target);
                    if(File.Exists(target+".bak")) NoLinks(target+".bak");
                    string temp = Path.Combine(parent,Path.GetRandomFileName());
                    staged.Add(target,temp);
                    using(var f = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        f.Write(item.Value,0,item.Value.Length);
                }
                foreach(var pair in staged) {
                    bool exists = File.Exists(pair.Key);
                    if(exists) File.Replace(pair.Value,pair.Key,pair.Key+".bak");
                    else File.Move(pair.Value,pair.Key);
                    done.Push(new KeyValuePair<string,bool>(pair.Key,exists));
                }
                SetCfg.ForgetMemo();
            } catch(Exception error) {
                var failed = new List<string>();
                foreach(var item in done) {
                    try {
                        if(item.Value) File.Copy(item.Key+".bak",item.Key,true);
                        else File.Delete(item.Key);
                    } catch { failed.Add(item.Key); }
                }
                SetCfg.ForgetMemo();
                if(failed.Count>0) throw new IOException("以下文件未能回滚，请检查 .bak 文件\n"+string.Join("\n",failed),error);
                throw;
            } finally {
                foreach(string temp in staged.Values) try { File.Delete(temp); } catch { }
            }
        }
    }
}
