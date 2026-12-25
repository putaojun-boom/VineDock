using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace VineDock
{
    static class ConfigFile
    {
        const int Keep = 5;
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        static string BackupDir { get { return Path.Combine(AppPaths.DataDir, "backups"); } }

        // Sidecar state files used to live beside the executable. Keep user data when
        // moving to DataDir: copy a legacy file only when the new copy does not exist.
        internal static string DataPath(string name)
        {
            string target = Path.Combine(AppPaths.DataDir, name);
            try
            {
                if (!File.Exists(target))
                {
                    string legacy = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
                    if (File.Exists(legacy) && !string.Equals(Path.GetFullPath(legacy), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                    {
                        Directory.CreateDirectory(AppPaths.DataDir);
                        File.Copy(legacy, target, false);
                    }
                }
            }
            catch (Exception ex) { Program.Log("legacy sidecar migration (" + name + "): " + ex.Message); }
            return target;
        }

        sealed class LockHandle : IDisposable
        {
            readonly Mutex mutex;
            bool disposed;
            internal LockHandle(Mutex value) { mutex = value; }
            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                try { mutex.ReleaseMutex(); } catch (Exception) { }
                mutex.Dispose();
            }
        }

        static string LockName(string path)
        {
            string full = Path.GetFullPath(path).ToLowerInvariant();
            byte[] hash;
            using (var sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.UTF8.GetBytes(full));
            var text = new StringBuilder();
            for (int i = 0; i < 10; i++) text.Append(hash[i].ToString("x2"));
            return "Local\\VineDockCfg_" + text;
        }

        // Main dock and standalone island processes edit the same files. Serialize
        // read/merge/replace so a lost Update cannot overwrite another process's key.
        internal static IDisposable Lock(string path)
        {
            Mutex mutex = null;
            bool owned = false;
            for (int attempt = 0; attempt < 2 && !owned; attempt++)
            {
                try
                {
                    if (mutex != null) mutex.Dispose();
                    mutex = new Mutex(false, LockName(path));
                    try { owned = mutex.WaitOne(2500); }
                    catch (AbandonedMutexException) { owned = true; }
                }
                catch (UnauthorizedAccessException)
                {
                    if (mutex != null) mutex.Dispose();
                    mutex = null;
                }
            }
            if (!owned)
            {
                if (mutex != null) mutex.Dispose();
                throw new IOException("配置文件正忙，请稍后重试。");
            }
            return new LockHandle(mutex);
        }

        // Raw latest snapshot used by the merge writer. Absence is allowed; a
        // damaged or unreadable file propagates and leaves the live file untouched.
        internal static string ReadForMerge(string path)
        {
            try
            {
                string text = File.ReadAllText(path, Encoding.UTF8);
                if (!Clean(text)) throw new InvalidDataException("配置文件含有无效字符，已保留原文件。");
                return text;
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        public static void Save(string path, IEnumerable<string> lines)
        {
            var sb = new StringBuilder();
            foreach (string line in lines) sb.Append(line).Append("\r\n");
            SaveText(path, sb.ToString());
        }

        // Missing, unreadable and empty files are distinct states. Only absence
        // permits a first-run create. Sharing violations propagate to the caller.
        static string Read(string path)
        {
            try { return File.ReadAllText(path, Encoding.UTF8); }
            catch (FileNotFoundException) { return null; }
        }

        public static void SaveText(string path, string data)
        {
            using (Lock(path))
            {
                string old = Read(path);
                if (old == data) return;
                if (old != null && IsBroken(old))
                    throw new InvalidDataException("程序坞配置异常，已保留原文件，请重启后重试。");
                if (!Clean(data)) throw new InvalidDataException("程序坞配置含有无效字符。");
                if (!String.IsNullOrEmpty(old)) Snapshot(path, old);
                Publish(path, data, old == null ? null : path + ".bak");
            }
        }

        internal static void SaveWidgets(string path, string data)
        {
            using (Lock(path))
            {
                string old = Read(path);
                if (old == data) return;
                if (!Clean(data) || (old != null && !Clean(old)))
                    throw new InvalidDataException("小组件配置含有无效字符，已保留原文件。");
                Publish(path, data, old == null ? null : path + ".bak");
            }
        }

        // Never truncate the live file on a failed Replace. A unique sibling
        // stays on the same volume as the destination, even for redirected profiles.
        static void Publish(string path, string data, string backup)
        {
            string temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetRandomFileName() + ".tmp");
            bool created = false;
            try
            {
                byte[] bytes = Utf8.GetBytes(data);
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }
                if (backup == null) File.Move(temp, path);
                else File.Replace(temp, path, backup);
                created = false;
            }
            finally
            {
                if (created)
                    try { File.Delete(temp); }
                    catch (Exception e) { Program.Log("config temporary file cleanup: " + e.Message); }
            }
        }

        static List<FileInfo> History(string path)
        {
            var found = new List<FileInfo>();
            if (Directory.Exists(BackupDir))
            {
                string pattern = Path.GetFileNameWithoutExtension(path) + "-*.txt";
                foreach (string f in Directory.GetFiles(BackupDir, pattern)) found.Add(new FileInfo(f));
                found.Sort(delegate(FileInfo a, FileInfo b) {
                    int order = b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc);
                    return order != 0 ? order : String.CompareOrdinal(b.Name, a.Name);
                });
            }
            return found;
        }

        static void Snapshot(string path, string old)
        {
            try
            {
                Directory.CreateDirectory(BackupDir);
                var files = History(path);
                if (files.Count != 0 && Read(files[0].FullName) == old) return;
                string name = Path.GetFileNameWithoutExtension(path) + "-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 10) + ".txt";
                Publish(Path.Combine(BackupDir, name), old, null);
                for (int i = Keep - 1; i < files.Count; i++) files[i].Delete();
            }
            catch (Exception e)
            {
                // The independent .bak is still part of the atomic commit.
                Program.Log("config history: " + e.Message);
            }
        }

        public static int BackupCount(string path)
        {
            try { return History(path).Count; }
            catch (IOException) { return 0; }
            catch (UnauthorizedAccessException) { return 0; }
        }

        static bool Clean(string text)
        {
            return text != null && text.IndexOf('\0') < 0 && text.IndexOf('\uFFFD') < 0;
        }

        internal static bool IsBroken(string text)
        {
            // Blank dock lists are valid. Long directives and pinned paths can
            // also be valid single-line configurations without a final newline.
            if (!Clean(text)) return true;
            if (text.IndexOfAny(new[]{'\r','\n'}) >= 0 || Encoding.UTF8.GetByteCount(text) <= 300) return false;
            string first = text.TrimStart();
            return !(first.StartsWith("@") || first.StartsWith("#") || first.Contains("|") ||
                first.Contains("\\") || first.Contains("://"));
        }

        static string GoodDockBackup(string path)
        {
            // Replace always keeps the immediate predecessor here. Do not
            // mistake a newer but corrupt backup for a successful recovery.
            string data = Read(path + ".bak");
            if (!String.IsNullOrWhiteSpace(data) && !IsBroken(data)) return data;
            foreach (FileInfo f in History(path))
            {
                try { data = Read(f.FullName); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                if (!String.IsNullOrWhiteSpace(data) && !IsBroken(data)) return data;
            }
            return null;
        }

        static string Isolate(string path, string replacement)
        {
            string bad = path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") +
                "-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            if (replacement == null) File.Move(path, bad);
            else Publish(path, replacement, bad);
            return Path.GetFileName(bad);
        }

        internal static string RecoverIfBroken(string path)
        {
            string text = Read(path);
            if (text == null || !IsBroken(text)) return null;
            string good = GoodDockBackup(path);
            string bad = Isolate(path, good);
            return (good == null ? "dock.txt isolated, no usable backup: " : "dock.txt restored, original: ") + bad;
        }

        internal static bool WidgetData(string text)
        {
            if (!Clean(text)) return false;
            using (var reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.TrimStart();
                    if (!line.StartsWith("#") && line.IndexOf('=') > 0) return true;
                }
            }
            return false;
        }

        internal static string ReadWidgets(string path)
        {
            string text = Read(path);
            if (text == null || WidgetData(text)) return text;
            string data = Read(path + ".bak");
            string recovered = null;
            if (WidgetData(data))
            {
                // Restoring a layout must never reactivate a cancelled shutdown.
                var clean = new StringBuilder();
                using (var reader = new StringReader(data))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0 && line.Substring(0, eq).Trim().Equals("shutdown-at", StringComparison.OrdinalIgnoreCase))
                            continue;
                        clean.AppendLine(line);
                    }
                }
                if (WidgetData(clean.ToString())) recovered = clean.ToString();
            }
            string bad = Isolate(path, recovered);
            VineWidget.Config.Log((recovered == null ? "No usable backup, isolated " : "Restored widgets, original ") + bad);
            return recovered;
        }
    }
}
