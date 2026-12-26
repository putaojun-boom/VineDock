using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;

using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VineDock
{
    static class SetCfg
    {
        static readonly object gate = new object();

        static bool IsKey(string line, string key)
        {
            string t = line.Trim();
            if (!t.StartsWith("@")) return false;
            t = t.Substring(1);
            if (!t.StartsWith(key, StringComparison.OrdinalIgnoreCase)) return false;
            if (t.Length == key.Length) return true;
            char c = t[key.Length];
            return c == ' ' || c == '=' || c == '\t';
        }

        // Read a single snapshot per settings revision, including during theme changes.
        static string[] directives;
        static readonly object memoGate = new object();
        static readonly Dictionary<string, string> memo = new Dictionary<string, string>();
        static long memoTicks = -1, memoLen = -1; static int memoAt;
        public static void ReplaceConfig(string data)
        {
            lock(gate) {
                ConfigFile.SaveText(AppPaths.Config, data);
                ForgetMemo();
            }
        }
        internal static void ForgetMemo() { lock (memoGate) { memo.Clear(); directives=null; memoTicks = -1; memoLen = -1; } }

        public static string Get(string key)
        {
            try
            {
                lock(memoGate)
                {
                    int now=Environment.TickCount;
                    if(directives==null || unchecked((uint)(now-memoAt))>=100){
                        var fi=new FileInfo(AppPaths.Config);
                        if(!fi.Exists){ForgetMemo();return null;}
                        long ticks=fi.LastWriteTimeUtc.Ticks,len=fi.Length;
                        if(directives==null || ticks!=memoTicks || len!=memoLen){
                            directives=File.ReadAllLines(fi.FullName)
                                .Where(line=>line.TrimStart().StartsWith("@",StringComparison.Ordinal)).ToArray();
                            memo.Clear();
                            memoTicks=ticks;
                            memoLen=len;
                        }
                        memoAt=now;
                    }
                    string found;
                    if(memo.TryGetValue(key,out found))return found;
                    foreach(string raw in directives){
                        if(!IsKey(raw,key))continue;
                        // Only a leading '=' separates key and value. Embedded '=' characters
                        // belong to the payload (Base64 padding, URLs, file names).
                        string t=raw.Trim().Substring(1+key.Length).TrimStart();
                        found=t.StartsWith("=",StringComparison.Ordinal)?t.Substring(1).TrimStart():t;
                    }
                    memo[key]=found;
                    return found;
                }
            }
            catch { return null; }
        }

        public static bool GetBool(string key, bool def)
        {
            string v = Get(key);
            if (v == null) return def;
            v = v.ToLowerInvariant();
            return !(v == "off" || v == "false" || v == "no" || v == "0");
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
