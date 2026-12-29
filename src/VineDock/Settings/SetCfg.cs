using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VineDock
{
    static class SetCfg
    {
        static readonly object gate = new object();

        static readonly char[] Separators = { ' ', '\t', '=' };
        static bool IsKey(string line, string key)
        {
            string t = line.Trim();
            int end = key.Length + 1;
            return t.Length >= end && t[0] == '@' &&
                (t.Length == end || Array.IndexOf(Separators, t[end]) >= 0) &&
                string.Compare(t, 1, key, 0, key.Length, StringComparison.OrdinalIgnoreCase) == 0;
        }

        // Index each revision once. Later directives override earlier ones, including
        // explicit empty values. Only the first separator '=' belongs to the syntax.
        static Dictionary<string, string> ReadOptions(string path)
        {
            var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in File.ReadLines(path))
            {
                string t = raw.Trim();
                if (t.Length < 2 || t[0] != '@') continue;
                int end = t.IndexOfAny(Separators, 1);
                if (end < 0) end = t.Length;
                if (end == 1) continue;
                int start = end;
                while (start < t.Length && char.IsWhiteSpace(t[start])) start++;
                if (start < t.Length && t[start] == '=')
                {
                    start++;
                    while (start < t.Length && char.IsWhiteSpace(t[start])) start++;
                }
                options[t.Substring(1, end - 1)] = t.Substring(start);
            }
            return options;
        }

        static readonly object memoGate = new object();
        static Dictionary<string, string> memo;
        static long memoTicks, memoLen;
        static int memoAt;
        public static void ReplaceConfig(string data)
        {
            lock(gate) {
                ConfigFile.SaveText(AppPaths.Config, data);
                ForgetMemo();
            }
        }
        internal static void ForgetMemo() { lock (memoGate) memo = null; }

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            try
            {
                lock (memoGate)
                {
                    int now = Environment.TickCount;
                    if (memo == null || unchecked((uint)(now - memoAt)) >= 100)
                    {
                        var file = new FileInfo(AppPaths.Config);
                        if (!file.Exists) { memo = null; return null; }
                        long ticks = file.LastWriteTimeUtc.Ticks, len = file.Length;
                        if (memo == null || ticks != memoTicks || len != memoLen)
                        {
                            memo = ReadOptions(file.FullName);
                            memoTicks = ticks;
                            memoLen = len;
                        }
                        memoAt = now;
                    }
                    string found;
                    return memo.TryGetValue(key, out found) ? found : null;
                }
            }
            catch { return null; }
        }

        public static bool GetBool(string key, bool def)
        {
            return ParseBool(Get(key), def);
        }

        internal static bool ParseBool(string v, bool def)
        {
            if (v == null) return def;
            return v != "0" && !v.Equals("off", StringComparison.OrdinalIgnoreCase)
                && !v.Equals("false", StringComparison.OrdinalIgnoreCase)
                && !v.Equals("no", StringComparison.OrdinalIgnoreCase);
        }

        internal static string[] MergeOptions(IEnumerable<string> source, IDictionary<string,string> values)
        {
            var result=new List<string>();
            foreach(var kv in values) {
                if(string.IsNullOrEmpty(kv.Key) || kv.Key.Any(ch=>!char.IsLetterOrDigit(ch) && ch!='-') ||
                   (kv.Value!=null && kv.Value.IndexOfAny(new[]{(char)10,(char)13,(char)0})>=0)) throw new InvalidDataException();
                if(!string.IsNullOrEmpty(kv.Value)) result.Add("@"+kv.Key+" "+kv.Value);
            }
            foreach(string line in source)
                if(!values.Keys.Any(key=>IsKey(line,key))) result.Add(line);
            return result.ToArray();
        }
        // The island and Settings can live in separate processes. Check the current file
        // inside the same critical section used by both timer writers.
        internal static bool StoreFocus(IDictionary<string,string> values,long expectedEnd){
            using(var mutex=new System.Threading.Mutex(false,@"Local\VineDock.FocusClock")){
                try{if(!mutex.WaitOne(120))throw new IOException("计时设置正在写入");}
                catch(System.Threading.AbandonedMutexException){ /* acquired after owner exit */ }
                try{
                    lock(gate){
                        var lines=File.Exists(AppPaths.Config)?File.ReadAllLines(AppPaths.Config):new string[0];
                        if(expectedEnd>0){
                            string current=lines.LastOrDefault(line=>IsKey(line,"focus-end"));
                            long saved;
                            if(current==null || !long.TryParse(current.Trim().Substring(10).TrimStart(' ','\t','='),out saved) || saved!=expectedEnd){
                                ForgetMemo();
                                return false;
                            }
                        }
                        ConfigFile.Save(AppPaths.Config,MergeOptions(lines,values));
                        ForgetMemo();
                        return true;
                    }
                }finally{mutex.ReleaseMutex();}
            }
        }
        internal static void StoreOptions(IDictionary<string,string> values)
        {
            lock(gate) {
                var lines=File.Exists(AppPaths.Config)?File.ReadAllLines(AppPaths.Config):new string[0];
                ConfigFile.Save(AppPaths.Config,MergeOptions(lines,values));
                ForgetMemo();
            }
        }
        public static void SetBool(string key, bool on) { Set(key, on ? "on" : "off", false); }

        // value == null removes the line. useEquals writes "@key = value", otherwise "@key value".
        public static void Set(string key, string value, bool useEquals)
        {
            lock (gate)
            {
                try
                {
                    List<string> lines = File.Exists(AppPaths.Config) ? File.ReadAllLines(AppPaths.Config).ToList() : new List<string>();
                    string newLine = value == null ? null : (useEquals ? "@" + key + " = " + value : "@" + key + " " + value);

                    int first = -1;
                    for (int i = lines.Count - 1; i >= 0; i--)
                    {
                        if (!IsKey(lines[i], key)) continue;
                        lines.RemoveAt(i);
                        first = i;
                    }
                    if (newLine != null)
                    {
                        if (first < 0)
                        {
                            // Before the first pin, after the leading comments and options.
                            first = lines.Count;
                            for (int i = 0; i < lines.Count; i++)
                            {
                                string t = lines[i].Trim();
                                if (t.Length == 0 || t.StartsWith("#") || t.StartsWith("@")) continue;
                                first = i;
                                break;
                            }
                        }
                        lines.Insert(first, newLine);
                    }
                    ConfigFile.Save(AppPaths.Config, lines.ToArray());
                    ForgetMemo();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(Zh.F("Could not save settings:\n{0}", ex.Message), Brand.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }
}
