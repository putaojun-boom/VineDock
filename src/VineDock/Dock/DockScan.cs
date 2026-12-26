using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    // Keeps every slow or blocking lookup the dock needs off the UI thread, so a frozen app, a sleeping drive or a slow
    // shell extension can never freeze the dock. A background thread takes a snapshot about once a second (open windows,
    // Recycle Bin state, which pinned targets exist, file stamps, dock.txt stamp); the UI only reads the latest snapshot.
    static class DockScan
    {
        internal sealed class Snap
        {
            public Dictionary<string, List<IntPtr>> Running;
            public bool TrashFull;
            public Dictionary<string, Kind?> Kinds; // null: target does not exist
            public Dictionary<string, long> Stamps;
            public DateTime ConfigStamp;
            public string Sig;
        }

        static volatile Snap latest;
        static int scanStart; static volatile bool scanning;
        public static int RunningMs { get { return scanning ? unchecked(Environment.TickCount - scanStart) : 0; } }
        static volatile string[] wanted = new string[0];
        static readonly Dictionary<string, long> lastVisible = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        static volatile bool parked; // a game owns the screen: no scan is needed until it lets go
        public static void SetParked(bool value)
        {
            bool was = parked;
            parked = value;
            // Wake on both edges. A parked scan must not run, even after a Kick.
            if(was!=value)wake.Set();
        }
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static readonly object gate = new object();
        static string configPath;
        static bool trashFull; static long trashAt;
        // What kind of thing a pinned target is does not change between scans (a file stays a file, an exe stays
        // an app), yet classifying costs a File.Exists and sometimes a shell query per target on every pass.
        // The answer is kept per target for a minute; a target that stops existing is re-asked as soon as its
        // stamp changes, and a new target has no entry at all and is classified immediately.
        static readonly Dictionary<string, KeyValuePair<long, Kind?>> kindCache = new Dictionary<string, KeyValuePair<long, Kind?>>(StringComparer.OrdinalIgnoreCase);
        const int KindTtl = 60000;

        public static Snap Latest { get { return latest; } }
        public static void Kick() { wake.Set(); }
        // The first full scan can take over a second (window enumeration + shell queries). Startup
        // only needs the pinned list; give the worker the config path and let it fill running apps
        // after the dock is already visible.
        public static void SetConfig(string cfg) { configPath = cfg; }

        // Targets the UI will ask about (pinned entries); running windows' exes are added by the scan itself.
        public static void Want(IEnumerable<string> targets)
        {
            var a = targets.Where(t => !string.IsNullOrEmpty(t)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var cur = wanted;
            if (a.Length != cur.Length || a.Except(cur, StringComparer.OrdinalIgnoreCase).Any()) { wanted = a; Kick(); }
        }


        public static void Start(Control ui, Action changed)
        {
            var t = new Thread(() =>
            {
                while (true)
                {
                    wake.WaitOne(parked ? Timeout.Infinite : 1000);
                    if(parked)continue;
                    try
                    {
                        if (ui.IsDisposed) return;
                        var sw = Stopwatch.StartNew();
                        scanStart = Environment.TickCount; scanning = true;
                        Snap old = latest, s; try { s = Scan(); } finally { scanning = false; }
                        if(parked)continue;
                        if (sw.ElapsedMilliseconds >= 1000) Program.Log("SLOW DockScan (background, dock unaffected) " + sw.ElapsedMilliseconds + " ms");
                        // The UI uses identity to detect a missed notification. Keep the
                        // published reference stable until some visible input changes.
                        if (!Different(old,s))continue;
                        latest=s;
                        if (ui.IsHandleCreated) ui.BeginInvoke(changed);
                    }
                    catch (Exception ex) { Program.Log(ex); }
                }
            });
            t.IsBackground = true; t.Name = "DockScan"; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        internal static bool Different(Snap a,Snap b)
        {
            if(a==null || a.Sig!=b.Sig || a.TrashFull!=b.TrashFull ||
                a.ConfigStamp!=b.ConfigStamp || a.Stamps.Count!=b.Stamps.Count)return true;
            foreach(var kv in b.Stamps){
                long stamp;
                if(!a.Stamps.TryGetValue(kv.Key,out stamp) || stamp!=kv.Value)return true;
            }
            return false;
        }

        internal static void AppendWindow(System.Text.StringBuilder key,IntPtr h)
        {
            key.Append(h.ToInt64()).Append(':');
            // HWNDS alone miss minimize/restore and changes in snap layout.
            if(NativeMethods.IsIconic(h))key.Append('m');
            else if(!NativeMethods.IsWindowVisible(h))key.Append('h');
            else{
                Win32.RECT r;
                if(NativeMethods.GetWindowRect(h,out r))
                    key.Append(r.Left).Append('/').Append(r.Top).Append('/').Append(r.Right).Append('/').Append(r.Bottom);
            }
            key.Append(',');
        }

        static Snap Scan()
        {
            lock (gate)
            {
                var s = new Snap();
                long now = Environment.TickCount;
                s.Running = DockForm.EnumerateRunningWindows(wanted, lastVisible.Keys.ToArray());
                // Remember every exe that ever showed a real window. If its window is destroyed later, the process
                // fallback above keeps the dock icon (and its dot) instead of pretending the app exited.
                foreach (var kv in s.Running)
                {
                    bool visible = false;
                    foreach (IntPtr h in kv.Value)
                        if (DockForm.IsWindowVisible(h)) { visible = true; break; }
                    if (visible) lock (lastVisible) lastVisible[kv.Key] = now;
                }
                lock (lastVisible)
                {
                    foreach (string key in lastVisible.Keys.ToArray())
                        if (!s.Running.ContainsKey(key) && !DockForm.IsProcessRunning(key)) lastVisible.Remove(key);
                }
                // SHQueryRecycleBin walks every drive, and a sleeping or network volume makes that call slow.
                // The bin's "is it full" badge only has to be right within half a minute, so the answer is
                // cached for 30 s instead of 3 s.
                if (trashAt == 0 || now - trashAt > 30000) { trashFull = RecycleBin.IsFull(); trashAt = now == 0 ? 1 : now; }
                s.TrashFull = trashFull;
                s.Kinds = new Dictionary<string, Kind?>(StringComparer.OrdinalIgnoreCase);
                s.Stamps = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                foreach (string t in wanted)
                {
                    KeyValuePair<long, Kind?> hit;
                    Kind? kind;
                    if (kindCache.TryGetValue(t, out hit) && now - hit.Key >= 0 && now - hit.Key < KindTtl) kind = hit.Value;
                    else
                    {
                        Kind k;
                        kind = DockForm.TryClassify(t, out k) ? (Kind?)k : null;
                        kindCache[t] = new KeyValuePair<long, Kind?>(now, kind);
                    }
                    s.Kinds[t] = kind;
                    s.Stamps[t] = DockForm.FileStamp(t);
                }
                if (kindCache.Count > s.Kinds.Count)
                    foreach (string t in kindCache.Keys.ToArray()) if (!s.Kinds.ContainsKey(t)) kindCache.Remove(t);
                foreach (string t in s.Running.Keys) if (!s.Stamps.ContainsKey(t)) s.Stamps[t] = DockForm.FileStamp(t);
                try { s.ConfigStamp = configPath != null && File.Exists(configPath) ? File.GetLastWriteTime(configPath) : DateTime.MinValue; } catch { }
                var sb = new System.Text.StringBuilder();
                foreach (var kv in s.Running.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
                { sb.Append(kv.Key).Append('='); foreach (IntPtr h in kv.Value)AppendWindow(sb,h); sb.Append('|'); }
                // Foreground order matters for overlapping snap candidates.
                foreach(var pair in s.Running)if(pair.Value.Count>0)sb.Append(pair.Value[0].ToInt64()).Append(',');
                foreach (var kv in s.Kinds) sb.Append(kv.Key).Append(':').Append(kv.Value).Append('|');
                s.Sig = sb.ToString();
                return s;
            }
        }

        // A copy for one rebuild: the UI may hand these lists to items, so they never share the snapshot's own lists.
        public static Dictionary<string, List<IntPtr>> RunningCopy()
        {
            var r = new Dictionary<string, List<IntPtr>>(StringComparer.OrdinalIgnoreCase);
            Snap s = latest; if (s == null) return r;
            foreach (var kv in s.Running) r[kv.Key] = new List<IntPtr>(kv.Value);
            return r;
        }

        public static bool TrashFull() { Snap s = latest; return s != null ? s.TrashFull : trashFull; }

        // Unknown target (just pinned): classify it now, once, and ask the scanner to track it.
        public static bool Classify(string target, out Kind kind)
        {
            Snap s = latest; Kind? k;
            if (s != null && target != null && s.Kinds.TryGetValue(target, out k)) { kind = k ?? Kind.File; return k.HasValue; }
            // The first pass has no snapshot yet. Avoid a synchronous log write for every pin.
            return DockForm.TryClassify(target, out kind);
        }

        public static long Stamp(string target)
        {
            Snap s = latest; long v;
            if (s != null && target != null && s.Stamps.TryGetValue(target, out v)) return v;
            if (string.IsNullOrEmpty(target) || target.Length < 3 || target[1] != ':') return 0; // FileStamp is 0 for these anyway
            return 0; // The next background scan will publish the stamp. Never probe a drive on the UI thread.
        }
    }

    // Builds dock icons on one background (STA) thread. The UI waits at most a moment for a new icon, then shows a
    // placeholder and swaps the real icon in when it is ready; stale icons keep showing while they are refreshed.
    static class IconWorker
    {
        sealed class Job { public Control Ui; public string Key; public Item It; public bool Disk, Force; public Bitmap Result; public bool Finished; public int Epoch; }
        static readonly Queue<Job> queue = new Queue<Job>();
        static readonly Dictionary<string, Job> pending = new Dictionary<string, Job>(StringComparer.OrdinalIgnoreCase);
        static Thread thread;
        static int epoch;
        internal static Func<Item, Bitmap> Build;      // DockForm.BuildIcon
        internal static Func<Item, bool> WebFallback;  // true: do not keep this icon on disk
        internal static Action<string, Bitmap> Ready;  // runs on the UI thread

        // Theme / icon-pack refreshes invalidate queued or in-flight builds from the previous look.
        // Old on-screen bitmaps stay visible; the replacement requests are built under the new epoch.
        internal static void ResetEpoch()
        {
            lock (queue)
            {
                epoch++;
                queue.Clear();
                foreach (Job old in pending.Values)
                    if (old.Result != null) old.Result.Dispose();
                pending.Clear();
                posted = false;
                Monitor.PulseAll(queue);
            }
        }

        // Returns the icon if it is ready within waitMs, else null (the result arrives later through Ready).
        public static Bitmap Request(Control ui, string key, Item it, bool disk, bool force, int waitMs)
        {
            Job j;
            lock (queue)
            {
                if (!pending.TryGetValue(key, out j))
                {
                    if(pending.Count>=512)return null;
                    j = new Job { Ui = ui, Key = key, It = it, Disk = disk, Force = force, Epoch = epoch };
                    pending[key] = j; queue.Enqueue(j); Monitor.PulseAll(queue);
                    if (thread == null) { thread = new Thread(Loop); thread.IsBackground = true; thread.Name = "IconWorker"; thread.SetApartmentState(ApartmentState.STA); thread.Start(); }
                }
                // A fire-and-forget request must never consume a completed UI result.
                if (waitMs <= 0) return null;
                if (!j.Finished) Monitor.Wait(queue, waitMs);
                Job current;
                if (j.Epoch == epoch && j.Finished && pending.TryGetValue(key, out current) && ReferenceEquals(j, current))
                {
                    pending.Remove(key);
                    return j.Result;
                }
            }
            return null;
        }

        // Results can arrive before the first HWND exists. Keep them until a UI
        // drain can safely patch the current items, including after handle recreation.
        static bool posted;
        internal static void Schedule(Control ui){
            lock(queue){
                if(posted || ui.IsDisposed || !ui.IsHandleCreated || !pending.Values.Any(j=>j.Finished))return;
                posted=true;
            }
            try{ui.BeginInvoke((Action)Drain);}
            catch(InvalidOperationException){lock(queue)posted=false;}
        }
        static void Drain(){
            Job[] batch;
            lock(queue){
                posted=false;
                batch=pending.Values.Where(j=>j.Finished).ToArray();
                foreach(var j in batch)pending.Remove(j.Key);
            }
            foreach (Job j in batch)
            {
                if (j.Result == null) continue;
                var ready = Ready;
                if (j.Epoch == Volatile.Read(ref epoch) && ready != null) ready(j.Key, j.Result);
                else j.Result.Dispose();
            }
        }

        static void Loop()
        {
            while (true)
            {
                Job j;
                lock (queue) { while (queue.Count == 0) Monitor.Wait(queue); j = queue.Dequeue(); if (j.Epoch != epoch) continue; }
                var sw = Stopwatch.StartNew();
                Bitmap b = null;
                try
                {
                    if(j.It==null || Build==null)throw new InvalidOperationException("Icon worker not initialized");
                    string path = j.Disk ? IconDisk.PathFor(j.Key+"|"+IconChoice.CacheIdentity(j.It.Target,j.It.Label), j.It.Target, j.Epoch) : null;
                    if (j.Disk && !j.Force) b = IconDisk.TryLoad(path);
                    if (b == null && j.Epoch == Volatile.Read(ref epoch))
                    {
                        b = Build(j.It);
                        if (b != null && j.Disk && !WebFallback(j.It) && j.Epoch == Volatile.Read(ref epoch))
                            IconDisk.Save(path, b);
                    }
                }
                catch (Exception ex) { Program.Log(ex); }
                if (sw.ElapsedMilliseconds >= 1000) Program.Log("SLOW icon build (background, dock unaffected) " + sw.ElapsedMilliseconds + " ms");
                bool stale;
                lock(queue){
                    stale = j.Epoch != epoch;
                    if (!stale) { j.Result=b;j.Finished=true;Monitor.PulseAll(queue); }
                }
                if (stale) { if (b != null) b.Dispose(); continue; }
                Schedule(j.Ui);
            }
        }
    }
}
