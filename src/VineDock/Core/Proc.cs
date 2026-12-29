using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace VineDock
{
    // Window probes query one image. Enumeration and protected apps use a shared
    // Toolhelp snapshot so a denied handle never hides an app from the panel.
    internal static class Proc
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ENTRY
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }

        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref ENTRY e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref ENTRY e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(IntPtr h, uint code);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder sb, ref int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ProcessIdToSessionId(uint pid, out uint sid);

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr param);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder sb, int max);
        delegate bool EnumProc(IntPtr h, IntPtr param);

        const uint GW_OWNER = 4;

        static readonly object gate = new object();
        static Dictionary<uint, string> names = new Dictionary<uint, string>();
        static readonly object scanGate = new object();
        static int stamp;
        // Count actual snapshot attempts, including failed calls, never cache hits.
        static long snapshotCount;
        internal static long SnapshotCount { get { return System.Threading.Interlocked.Read(ref snapshotCount); } }
        static readonly Dictionary<uint, string> pathCache = new Dictionary<uint, string>();
        const int Ttl = 500;

        // Published dictionaries are immutable. Concurrent readers that observe
        // the same expired table share one scan, even if another thread finishes first.
        static Dictionary<uint,string> Current(out bool scanned)
        {
            Dictionary<uint,string> prior;
            lock (gate)
            {
                prior=names;
                scanned=prior.Count==0 || unchecked((uint)(Environment.TickCount-stamp))>=Ttl;
            }
            return scanned ? ScanAfter(prior) : prior;
        }

        public static void Refresh() { ScanAfter(null); }

        static Dictionary<uint,string> ScanAfter(Dictionary<uint,string> prior)
        {
            lock (scanGate)
            {
                lock (gate) if (prior!=null && !ReferenceEquals(prior,names)) return names;
                var next=new Dictionary<uint,string>();
                System.Threading.Interlocked.Increment(ref snapshotCount);
                IntPtr snap=CreateToolhelp32Snapshot(2,0);
                if (snap!=IntPtr.Zero && snap!=(IntPtr)(-1))
                {
                    try
                    {
                        var e=new ENTRY {dwSize=(uint)Marshal.SizeOf(typeof(ENTRY))};
                        for (bool ok=Process32FirstW(snap,ref e);ok;ok=Process32NextW(snap,ref e))
                            next[e.th32ProcessID]=StripExe(e.szExeFile);
                    }
                    finally { CloseHandle(snap); }
                }
                lock (pathCache)
                {
                    var dead=new List<uint>();
                    foreach (uint pid in pathCache.Keys)
                    {
                        string name;
                        if (!next.TryGetValue(pid,out name) ||
                            !string.Equals(name,StripExe(System.IO.Path.GetFileName(pathCache[pid])),StringComparison.OrdinalIgnoreCase))
                            dead.Add(pid);
                    }
                    foreach (uint pid in dead) pathCache.Remove(pid);
                }
                lock (gate) { names=next; stamp=Environment.TickCount; }
                return next;
            }
        }

        static string StripExe(string file)
        {
            if (string.IsNullOrEmpty(file)) return "";
            int dot = file.LastIndexOf('.');
            return dot > 0 ? file.Substring(0, dot) : file;
        }

        // A miss in a warm table may be a newly launched app. A miss in a
        // table just collected for this request does not justify a second scan.
        public static string Name(uint pid)
        {
            if (pid==0) return "";
            bool scanned;
            var view=Current(out scanned);
            string name;
            if (view.TryGetValue(pid,out name)) return name;
            return !scanned && ScanAfter(view).TryGetValue(pid,out name) ? name : "";
        }

        public static bool Alive(uint pid)
        {
            if (pid==0) return false;
            bool scanned;
            var view=Current(out scanned);
            return view.ContainsKey(pid) || (!scanned && ScanAfter(view).ContainsKey(pid));
        }

        [DllImport("kernel32.dll", SetLastError=true)]
        static extern uint WaitForSingleObject(IntPtr handle,uint timeoutMs);

        // Only needed while a game may be recreating its window. A zero-timeout
        // wait distinguishes a live process from a terminated one with open handles.
        internal static bool GameOwnerAlive(uint pid)
        {
            if(pid==0)return false;
            const uint Synchronize=0x00100000, Signaled=0, Timeout=258;
            const int InvalidParameter=87;
            IntPtr process=OpenProcess(Synchronize,false,pid);
            if(process==IntPtr.Zero)
            {
                if(Marshal.GetLastWin32Error()==InvalidParameter)return false;
                // Some games disallow even a wait-only handle.
                return Alive(pid);
            }
            try
            {
                uint state=WaitForSingleObject(process,0);
                if(state==Timeout)return true;
                if(state==Signaled)return false;
            }
            finally { CloseHandle(process); }
            return Alive(pid);
        }

        public static HashSet<uint> Pids()
        {
            bool scanned;
            return new HashSet<uint>(Current(out scanned).Keys);
        }

        public static Dictionary<string,List<uint>> ByNameSet(string[] exeNames)
        {
            var result=new Dictionary<string,List<uint>>(StringComparer.OrdinalIgnoreCase);
            if (exeNames==null) return result;
            foreach (var name in exeNames)
                if (!string.IsNullOrEmpty(name) && !result.ContainsKey(name)) result[name]=new List<uint>();
            if (result.Count==0) return result;
            bool scanned;
            var view=Current(out scanned);
            Collect(view,result);
            if (!scanned)
            {
                foreach (var list in result.Values)
                    if (list.Count==0)
                    {
                        foreach (var bucket in result.Values) bucket.Clear();
                        Collect(ScanAfter(view),result);
                        break;
                    }
            }
            return result;
        }

        static void Collect(Dictionary<uint,string> view,Dictionary<string,List<uint>> result)
        {
            foreach (var pair in view)
            {
                List<uint> bucket;
                if (result.TryGetValue(pair.Value,out bucket)) bucket.Add(pair.Key);
            }
        }

        public static List<uint> ByName(string name)
        {
            return string.IsNullOrEmpty(name) ? new List<uint>() : ByNameSet(new[]{name})[name];
        }

        // Never reuse a path cached only by pid when deciding which window is
        // in front. The previous process may have exited between focus events.
        internal static string WindowName(uint pid)
        {
            if (pid==0) return "";
            string path=QueryImage(pid);
            return string.IsNullOrEmpty(path) ? Name(pid) : StripExe(System.IO.Path.GetFileName(path));
        }

        /// <summary>Full image path via PROCESS_QUERY_LIMITED_INFORMATION; null when the target refuses.</summary>
        public static string Path(uint pid)
        {
            if (pid == 0) return null;
            lock (pathCache) { string hit; if (pathCache.TryGetValue(pid, out hit)) return hit; }

            string found = QueryImage(pid);
            if (!string.IsNullOrEmpty(found)) lock (pathCache) { pathCache[pid] = found; }
            return found;
        }

        internal static string QueryImage(uint pid)
        {
            string found = null;
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h != IntPtr.Zero)
            {
                try
                {
                    var sb = new StringBuilder(1024);
                    int n = sb.Capacity;
                    if (QueryFullProcessImageName(h, 0, sb, ref n)) found = sb.ToString();
                }
                finally { CloseHandle(h); }
            }
            return found;
        }

        /// <summary>Windows session id for a pid; uint.MaxValue when the pid is gone.</summary>
        public static uint Session(uint pid)
        {
            uint sid;
            return ProcessIdToSessionId(pid, out sid) ? sid : uint.MaxValue;
        }

        /// <summary>Ends one pid and reports the real Win32 error (5 = the app refuses).</summary>
        public static bool Kill(uint pid, out int err)
        {
            err = 0;
            IntPtr h = OpenProcess(0x0001, false, pid);
            if (h == IntPtr.Zero) { err = Marshal.GetLastWin32Error(); return false; }
            try
            {
                if (TerminateProcess(h, 1)) return true;
                err = Marshal.GetLastWin32Error();
                return false;
            }
            finally { CloseHandle(h); }
        }

        /// <summary>Top-level visible window owned by the pid, or Zero.</summary>
        public static IntPtr MainWindow(uint pid)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr p)
            {
                uint owner;
                GetWindowThreadProcessId(h, out owner);
                if (owner != pid) return true;
                if (!IsWindowVisible(h)) return true;
                if (GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;
                var sb = new StringBuilder(256);
                if (GetWindowTextW(h, sb, 256) == 0) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        public static string WindowTitle(IntPtr h)
        {
            var sb = new StringBuilder(512);
            GetWindowTextW(h, sb, 512);
            return sb.ToString();
        }

        /// <summary>Self-check used by the panel and the dock: is this pid still the same image?</summary>
        public static bool Matches(uint pid, string exeWithoutExtension)
        {
            return string.Equals(Name(pid), exeWithoutExtension, StringComparison.OrdinalIgnoreCase);
        }

        // Kept for callers that still want a Process for their own child (recorder, mirror):
        // those are started by us with inherited rights, so the .NET object is safe there.
        public static Process Own(uint pid)
        {
            try { return Process.GetProcessById((int)pid); } catch { return null; }
        }
    }
}
