// DockForm — Items part.
// Split out of VineDockMain.cs. Same class, same members, no logic changes.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VineDock
{
    sealed partial class DockForm : Form
    {
        void BeginDrag(Item item)
        {
            if (item == null) return;
            dragItem = item;
            pressItem = null;
            hoverIndex = -1;
            dragX = item.Rect.Left + item.Rect.Width / 2;
            animTimer.Interval = 16;
        }

        // Swaps the dragged icon with a neighbour in its own section once the cursor passes that neighbour's centre.
        void ContinueDrag()
        {
            if((ModifierKeys&Keys.Shift)!=0 && CanBundle(dragItem))return;
            int k = items.IndexOf(dragItem);
            if (k < 0) return;

            while (k > 0 && items[k - 1].Section == dragItem.Section && dragX < items[k - 1].Rect.Left + items[k - 1].Rect.Width / 2)
            {
                MoveItem(k, k - 1);
                k--;
            }
            while (k < items.Count - 1 && items[k + 1].Section == dragItem.Section && dragX > items[k + 1].Rect.Left + items[k + 1].Rect.Width / 2)
            {
                MoveItem(k, k + 1);
                k++;
            }
        }

        void MoveItem(int from, int to)
        {
            var before = new Dictionary<Item, float>();
            foreach (Item it in items) before[it] = it.Rect.Left;

            Item moved = items[from];
            items.RemoveAt(from);
            items.Insert(to, moved);
            for (int i = 0; i < items.Count; i++) items[i].SepBefore = i > 0 && (items[i - 1].Section != items[i].Section || (items[i].Entry != null && items[i].Entry.SepBefore));
            LayoutItems();

            // Neighbours keep their on-screen position for a moment and then glide into their new slot.
            foreach (Item it in items)
                if (it != dragItem) it.Shift.Value += before[it] - it.Rect.Left;
        }

        void EndDrag()
        {
            Item moved = dragItem;
            dragItem = null;
            pressItem = null;
            if (moved == null) return;

            if(TryBundleDrop(moved))return;
            float releasedAt = moved.Rect.Left;

            // Dropping a pinned icon on the Recycle Bin removes it from the dock.
            // Fixed-dock icons never take this path; they can only be moved inside their rail.
            Item bin = items.FirstOrDefault(i => i.Kind == Kind.Trash);
            if (bin != null && moved != bin && moved.Entry != null && !moved.Fixed && moved.Kind != Kind.Trash
                && dragX >= bin.Rect.Left && dragX <= bin.Rect.Right)
            {
                RemovePin(moved.Entry.Raw);
                LoadConfig();
                RebuildItems();
                animTimer.Interval = 16;
                return;
            }

            // The icon that now follows it in the same section decides where its line goes in dock.txt.
            Entry next = null;
            int k = items.IndexOf(moved);
            for (int j = k + 1; j >= 0 && j < items.Count && items[j].Section == moved.Section; j++)
            {
                if(items[j].Kind==Kind.Bundle){next=items[j].Members[0].Entry;break;}
                if (items[j].Entry != null) { next = items[j].Entry; break; }
            }
            if (moved.Entry != null) ReorderPin(moved.Entry, next, moved.Section);

            LoadConfig();
            RebuildItems();

            // Let the dropped icon settle into its slot instead of snapping there.
            Item dropped = items.FirstOrDefault(i => i.Key == moved.Key);
            if (dropped != null)
            {
                dropped.Shift.Value = releasedAt - dropped.Rect.Left;
                LayoutItems();
                Redraw();
            }
            animTimer.Interval = 16;
        }

        // Moves one pin's line within dock.txt: just before the pin that follows it, or to the end of its section.
        void ReorderPin(Entry moved, Entry next, int section)
        {
            try
            {
                List<string> lines = File.ReadAllLines(configPath).ToList();
                int from = lines.FindIndex(l => l == moved.Raw);
                if (from < 0) return;
                lines.RemoveAt(from);

                int to;
                if (next != null)
                {
                    to = lines.FindIndex(l => l == next.Raw);
                    if (to < 0) to = lines.Count;
                }
                else if (section < 0)
                {
                    int main = lines.FindIndex(l => string.Equals(l.Trim(), "[main]", StringComparison.OrdinalIgnoreCase));
                    if (main >= 0) to = main;
                    else
                    {
                        int sep = lines.FindIndex(l => l.Trim() == "---");
                        to = sep >= 0 ? sep : lines.Count;
                    }
                }
                else if (section == 0)
                {
                    int sep = lines.FindIndex(l => l.Trim() == "---");
                    to = sep >= 0 ? sep : lines.Count;
                }
                else to = lines.Count;

                lines.Insert(to, moved.Raw);
                ConfigFile.Save(configPath, lines);
            }
            catch { }
        }

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        // Puts a window back above every other window without moving or activating it.
        // The decision itself lives in ZOrder so that two surfaces can no longer undo each
        // other: a window never rises past a visible window of a higher layer.
        internal static void KeepOnTop(Form f)
        {
            if (GameMode.On || Fullscreen.Active) return;
            ZOrder.KeepOnTop(f);
        }

        // After sleep, unlock or a display change: re-place the dock, hide the taskbar again and redraw.
        internal void Reassert()
        {
            if(GameMode.On || Fullscreen.StepAside)return;
            if (hideTaskbar) TaskbarControl.EnsureHidden();
            if (!ShowDockOn){UpdateReservation();return;}
            UpdateScale(DockScreen.Bounds);
            ReserveBottom();
            DockReserve.Recheck();
            FitCanvas();
            KeepOnTop(this);
            Redraw();
        }

        // Sizes the window to the current icon count (plus slack for magnification) and centers it at the screen bottom.
        void FitCanvas()
        {
            Rectangle area = DockScreen.Bounds;
            UpdateScale(area);
            float total;
            Row(false, out total);
            if (!hideTaskbar)
            {
                area = DockScreen.WorkingArea;
                if (dockReserved && DockReserve.Positioned) area.Height += dockReservedHeight; // the dock's own reservation must not push it up
            }
            int width = Math.Min(area.Width, (int)Math.Ceiling(total + 2 * PadX + CanvasSlack));
            Rectangle bounds = new Rectangle(area.Left + (area.Width - width) / 2, area.Bottom - FormHeight, width, FormHeight);
            if (Bounds != bounds) Bounds = bounds;
            LayoutItems();
            PublishDockAnchor();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            PublishDockAnchor();
        }

        // Match the fitted resting row, even when many icons compress it on a narrow display.
        void PublishDockAnchor()
        {
            try
            {
                if (ShowDockOn && Visible && IsHandleCreated && !IsDisposed && !GameMode.On)
                {
                    Rectangle monitor = DockScreen.Bounds;
                    int pillTop = Top + Height - BottomMargin -
                        (pillRect.Height > 0 ? (int)Math.Ceiling(pillRect.Height) : PillHeightConst);
                    DockAnchor.Publish(monitor, pillTop);
                }
                else DockAnchor.Clear();
            }
            catch { DockAnchor.Clear(); }
        }

        // ---------- items ----------

        // A minimize or restore shows up in the dock at once instead of on the next 2 s refresh.
        System.Windows.Forms.Timer rebuildSoon;
        internal void RebuildSoon()
        {
            if (rebuildSoon == null) { rebuildSoon = new System.Windows.Forms.Timer { Interval = 350 }; rebuildSoon.Tick += (s, e) => { rebuildSoon.Stop(); RebuildItems(); }; }
            rebuildSoon.Stop(); rebuildSoon.Start();
        }

        void RebuildItems() { var sw = Stopwatch.StartNew(); try { RebuildItems0(); } finally { Program.Slow("RebuildItems", sw); } }
        void RebuildItems0()
        {
            Program.Mark = "RebuildItems";             if (dragItem != null) return; // the order on screen is mid-change; it is saved when the icon is dropped

            Program.Mark = "RebuildItems:config";
            DockScan.Snap snap = DockScan.Latest;
            if (!configReadDeferred && snap != null && snap.ConfigStamp != DateTime.MinValue && snap.ConfigStamp != configStamp)
            {
                LoadConfig();
                ApplyTaskbarSetting();
                ApplyDockMode();
            }
            Program.Mark = "RebuildItems:taskbar"; if (hideTaskbar) TaskbarControl.EnsureHidden();

            // Open windows come from the background scan (DockScan): enumerating them here could block on a frozen app.
            Program.Mark = "RebuildItems:enum"; var swp = Stopwatch.StartNew(); Dictionary<string, List<IntPtr>> running = DockScan.RunningCopy(); Program.Slow("RebuildItems.EnumerateRunningWindows", swp); swp.Restart();
            DockScan.Want(entries.Select(x => x.Target));
            // 1.0.0: rebuilding after a minimize/restore is not a user gesture — never auto-surface UAC here.
            Program.Mark = "RebuildItems:uac"; SurfaceUac(running, false);
            // Filter this local snapshot once, before running, snap and minimized tiles diverge.
            ExcludeDockWindows(running);
            var previous = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
            foreach (Item old in items) previous[old.Key] = old;
            prevKeys = new HashSet<string>(previous.Keys, StringComparer.OrdinalIgnoreCase);

            var list = new List<Item>();
            var pinnedApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool showStart = SetCfg.GetBool("show-start-icon", true);

            // Fixed dock: a real, contiguous dock section at the far left. Its items are
            // regular dock.txt entries, so they can be reordered inside the section but
            // cannot be dropped into the normal section.
            iconBatch.Restart();
            var fixedItems = new List<Item>();
            // 1.8.9: the system strip (memory ring, live rates, four quick actions) sits at the far
            // left of the fixed dock, so the desktop card is gone and everything lives in the dock.
            fixedItems.Add(SystemDockItem());
            foreach (Entry e in entries.Where(x => x.Section == -1 && (showStart || x.Target != "[start]")))
            {
                AddEntryItem(fixedItems, e, running, pinnedApps);
                // The power button sits immediately right of the island: one click opens sleep /
                // lock / restart / shut down. It is a synthetic item, so it never enters dock.txt.
                if (string.Equals(e.Target, IslandApp.ConfigTarget, StringComparison.OrdinalIgnoreCase))
                    fixedItems.Add(PowerDockItem());
            }
            if (!fixedItems.Any(x => string.Equals(x.Target, "@power", StringComparison.OrdinalIgnoreCase)))
                fixedItems.Add(PowerDockItem());
            list.AddRange(fixedItems);

            foreach (Entry e in entries.Where(x => x.Section == 0 && (showStart || x.Target != "[start]")))
                AddEntryItem(list, e, running, pinnedApps);

            // Entries in the right-hand section may also be apps; they count as pinned too.
            var rightItems = new List<Item>();
            foreach (Entry e in entries.Where(x => x.Section == 2 && (showStart || x.Target != "[start]")))
                AddEntryItem(rightItems, e, running, pinnedApps);

            // Apps that are only running (not pinned) live at the far right, after the other right-hand
            // pins and the minimized tiles, so the dock keeps its stable pinned row on the left.
            var oldOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int oi = 0; oi < items.Count; oi++)
                if (items[oi].Section == 4) oldOrder[items[oi].Key] = oi;
            var runningItems = new List<Item>();

            foreach (string path in running.Keys.OrderBy(k => oldOrder.ContainsKey(k) ? oldOrder[k] : int.MaxValue).ThenBy(k => k))
            {
                // The fixed island slot represents VineIsland; never let its process add
                // a second icon (old builds used the purple VineDock icon).
                if (IsIslandTarget(path)) continue;
                if (!pinnedApps.Add(path)) continue;
                Program.Mark = "RebuildItems:running " + path;
                runningItems.Add(NewItem(Kind.App, path, null, null, 4, running));
            }
            // Windows tiled with Windows 11 snap layouts get one combined item (the apps keep their own icons too).
            Program.Mark = "RebuildItems:snap";
            try
            {
                var allHandles = new HashSet<IntPtr>();
                foreach (var kv in running) foreach (IntPtr h in kv.Value) allHandles.Add(h);
                foreach (List<IntPtr> grp in SnapGroups.FindAmong(allHandles))
                {
                    var icons = new List<Bitmap>(); var names = new List<string>(); var mem = new List<Item>();
                    foreach (IntPtr h in grp)
                    {
                        Item m = list.FirstOrDefault(x => x.Handles.Contains(h))
                            ?? rightItems.FirstOrDefault(x => x.Handles.Contains(h))
                            ?? runningItems.FirstOrDefault(x => x.Handles.Contains(h));
                        if (m == null || m.Icon == null) { icons.Clear(); break; }
                        icons.Add(m.Icon); names.Add(m.Label); if (!mem.Contains(m)) mem.Add(m);
                    }
                    if (icons.Count < 2) continue;
                    var si = new Item { Kind = Kind.Split, Section = 4, Members = mem, Label = string.Join(" + ", names.ToArray()), Handles = grp,
                        Target = "split|" + string.Join("|", grp.Select(x => x.ToInt64().ToString()).ToArray()) };
                    si.Icon = SnapGroups.Compose(icons);
                    runningItems.Add(si);
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            list.AddRange(rightItems);

            // Minimized windows get their own tiles just before the Recycle Bin (Settings > Dock: "Minimize windows into the Dock").
            Program.Mark = "RebuildItems:minimized";
            try
            {
                MinimizedDock.Prune();
                if (MinimizedDock.On)
                    foreach (var kv in running)
                        foreach (IntPtr h in kv.Value)
                        {
                            if (!NativeMethods.IsIconic(h) && !WinUtil.Collapsed(h)) continue;
                            Item owner = list.FirstOrDefault(x => x.Kind == Kind.App && x.Handles.Contains(h))
                                ?? runningItems.FirstOrDefault(x => x.Kind == Kind.App && x.Handles.Contains(h));
                            // A deduped launcher keeps its icon but not the real window's handle (UU: shortcut at the
                            // install root, window under bin). Match the minimized window by process path as well, or
                            // the dock grows a second white "minimized window" tile for an app already in the dock.
                            if (owner == null)
                                owner = FindAppOwnerByProcess(h, list.Concat(runningItems));
                            // The app icon already represents this minimized window with an orange dot/count.
                            // A second snapshot tile next to the trash made the same app appear twice.
                            if (owner != null) continue;
                            var ttl = new System.Text.StringBuilder(256); Win32.GetWindowText(h, ttl, ttl.Capacity);
                            var mi = new Item { Kind = Kind.Minimized, Section = 3, Target = "min|" + h.ToInt64(), Handles = new List<IntPtr> { h },
                                Label = ttl.Length > 0 ? ttl.ToString() : (owner != null ? owner.Label : "Window") };
                            mi.OwnedSnapshotTile = MinimizedDock.Tile(h, null);
                            mi.Icon = mi.OwnedSnapshotTile ?? Logo();
                            list.Add(mi);
                        }
            }
            catch (Exception ex) { Program.Log(ex); }

            // Running-only apps are the last app group before the Recycle Bin.
            list.AddRange(runningItems);

            BuildBundles(list);
            // The Recycle Bin always sits at the far right (like the macOS Trash), unless the user already pinned one.
            Program.Mark = "RebuildItems:trash";
            if (!list.Any(x => x.Kind == Kind.Trash))
                list.Add(NewItem(Kind.Trash, RecycleBin.Target, null, null, 3, running));

            for (int i = 0; i < list.Count; i++)
            {
                Item it = list[i];
                it.SepBefore = i > 0 && (list[i - 1].Section != it.Section || (it.Entry != null && it.Entry.SepBefore));

                Item old;
                if (previous.TryGetValue(it.Key, out old))
                {
                    it.ScaleSpring = old.ScaleSpring;
                    it.Goal = old.Goal;
                    it.BounceHeight = old.BounceHeight;
                    it.BounceVelocity = old.BounceVelocity;
                    it.LaunchStart = old.LaunchStart;
                    it.RestUntil = old.RestUntil;
                    it.Shift = old.Shift;
                    if(old.ScaledFrom!=null && old.Icon==it.Icon && old!=it){
                        it.ScaledFrom=old.ScaledFrom;
                        foreach(var kv in old.Scaled)it.Scaled.Add(kv.Key,kv.Value);
                        old.Scaled.Clear();old.ScaledFrom=null;
                    }
                }
            }

            var oldX = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            foreach (Item old in items) oldX[old.Key] = Left + old.Rect.Left; // on-screen position before the change

            foreach(var old in items)if(old.Scaled.Count!=0 && !list.Contains(old))old.ReleaseSizes();
            FlushRetired();
            foreach (Item old in items)
                if (old.OwnedSnapshotTile != null && !list.Contains(old))
                {
                    RetireIcon(old.OwnedSnapshotTile);
                    old.OwnedSnapshotTile = null;
                }
            if(iconCache.Count>128){
                var active=new HashSet<string>(list.Select(IconKey),StringComparer.OrdinalIgnoreCase);
                foreach(var group in list.Where(x=>x.Kind==Kind.Bundle)) foreach(var member in group.Members) active.Add(IconKey(member));
                foreach(string k in iconCache.Keys.Where(k=>!active.Contains(k)).ToArray()){
                    Bitmap old; if(iconCache.TryGetValue(k,out old))RetireIcon(old);
                    iconCache.Remove(k);iconStamp.Remove(k);
                }
            }
            Program.Mark = "RebuildItems:layout"; items = list; Program.Slow("RebuildItems.AddEntryItems", swp);
            var fans = list.Where(fi => fi.Kind == Kind.Folder).Select(fi => Environment.ExpandEnvironmentVariables(fi.Target)).ToList();
            if (fans.Count > 0) System.Threading.ThreadPool.QueueUserWorkItem(_ => { foreach (string f in fans) try { DownloadsFan.Prefetch(f); } catch { } }); // warm the fan caches (its folder stamp check is disk I/O)
            if (hoverIndex >= items.Count) hoverIndex = -1;
            refreshTimer.Interval = items.Any(i => i.LaunchStart != DateTime.MinValue) ? 500 : 2000;
            FitCanvas();

            // Icons that stay glide from where they were to their new slot when an app opens or closes.
            bool slid = false;
            if (!Motion.Reduced)
                foreach (Item it in items)
                {
                    float px;
                    if (!oldX.TryGetValue(it.Key, out px)) continue;
                    float d = px - (Left + it.Rect.Left);
                    if (Math.Abs(d) > 0.5f) { it.Shift.Value += d; slid = true; }
                }
            if (slid) { LayoutItems(); animTimer.Interval = 16; if (!animTimer.Enabled) animTimer.Start(); }
            Program.Mark = "RebuildItems:redraw"; Redraw();
            lastItemBuild=Environment.TickCount;
            rebuiltSnap = snap; // this list was built from that snapshot; the timer skips identical work
            Program.Mark = "idle (after RebuildItems)";
        }

        void AddEntryItem(List<Item> list, Entry e, Dictionary<string, List<IntPtr>> running, HashSet<string> pinnedApps)
        {
            Program.Mark = "RebuildItems:item " + e.Target;
            // [island] is a normal dock.txt entry now, so it can sit in the fixed dock,
            // be moved out, and later moved back like any other pin.
            if (string.Equals(e.Target, IslandApp.ConfigTarget, StringComparison.OrdinalIgnoreCase))
            {
                list.Add(IslandApp.DockItem(e));
                return;
            }
            if (VineWidgetApp.IsTarget(e.Target))
            {
                list.Add(VineWidgetApp.DockItem(e));
                return;
            }
            Kind kind;
            if (!DockScan.Classify(e.Target, out kind)) return;
            if (kind == Kind.App)
            {
                // The island has one fixed orange slot below; a pinned/old VineIsland.exe
                // would either add a second island icon or a second purple copy.
                if (IsIslandTarget(e.Target)) return;
                if (IsDockMainTarget(e.Target)) return;
                if (!pinnedApps.Add(e.Target)) return;
            }
            if (kind == Kind.App && !IsFeatureShortcut(e.Target))
            {                string exe = MatchRunning(running, e.Target);
                if (exe != null)
                {
                    pinnedApps.Add(exe);
                    // A launcher shortcut and the real window often live in the same install tree under different
                    // paths (UU: <root>\GameViewer.exe is pinned, <root>\bin\GameViewer.exe owns the window). Mark the
                    // whole executable family as pinned so the running twin does not appear as a second dock icon.
                    foreach (string k in running.Keys)
                        if (SameExecutableFamily(k, exe)) pinnedApps.Add(k);
                }
            }
            list.Add(NewItem(kind, e.Target, e.Label, e, e.Section, running));
        }

        Item NewItem(Kind kind, string target, string label, Entry entry, int section, Dictionary<string, List<IntPtr>> running)
        {
            var it = new Item
            {
                Kind = kind,
                Target = target,
                Entry = entry,
                Section = section,
                Fixed = section < 0,
                NoDot = kind == Kind.App && IsFeatureShortcut(target),
                Label = !string.IsNullOrEmpty(label) ? label : DefaultLabel(kind, target)
            };
            // Universal lookup: a running app's window carries its own AppUserModelID, which names the Start-menu entry
            // (proper name + icon) no matter how odd the exe is called.
            List<IntPtr> win;
            string runKey = kind == Kind.App ? MatchRunning(running, target) : null;
            if (runKey != null && !ShellIcons.IsAppsFolderItem(target) && running.TryGetValue(runKey, out win))
            {
                Program.Mark = "NewItem:aumid " + target;
                foreach (IntPtr h in win.Take(3))
                {
                    string id = Pwa.AumidOfWindow(h);
                    if (string.IsNullOrEmpty(id) || Pwa.IsWebAppId(id)) continue; // web apps share the browser's exe
                    it.Aumid = id;
                    lock (AppDirectory.Names)
                    {
                        string listed;
                        if (string.IsNullOrEmpty(label) && AppDirectory.Names.TryGetValue(id, out listed) && !string.IsNullOrWhiteSpace(listed)) it.Label = listed;
                    }
                    break;
                }
            }
            if (kind == Kind.App && Pwa.IsWebAppId(Pwa.IdOfTarget(target)) && running.TryGetValue(target, out win))
                { Program.Mark = "NewItem:winicon " + target; foreach (IntPtr h in win.Take(3)) { it.WinIcon = Pwa.WindowIcon(h); if (it.WinIcon != null) break; } }
            // Custom names must live on the item itself, not only in the display helper:
            // menus, accessibility, split-group captions and the settings/list views read Label directly.
            string customName = ItemNames.Get(target);
            if (!string.IsNullOrWhiteSpace(customName)) it.Label = customName;
            it.Icon = GetIcon(it, runKey != null && prevKeys.Count > 0 && !prevKeys.Contains(it.Key));

            List<IntPtr> handles;
            if (runKey != null && running.TryGetValue(runKey, out handles))
            {
                it.Handles = handles;
                it.BackgroundOnly = handles.Count == 0; // process is alive, but its window was destroyed
            }
            else if (kind == Kind.App && Pwa.IdOfTarget(target) != null)
            {
                Program.Mark = "NewItem:webshortcut " + target;
                List<IntPtr> web = MatchWebShortcut(running, Pwa.IdOfTarget(target));
                if (web != null) it.Handles = web;
            }
            return it;
        }

        static Item FindAppOwnerByProcess(IntPtr h, IEnumerable<Item> candidates)
        {
            try
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(h, out pid);
                if (pid == 0) return null;
                string path = Proc.Path(pid);
                if (string.IsNullOrEmpty(path) || path.StartsWith("elevated:", StringComparison.OrdinalIgnoreCase)) return null;
                foreach (Item it in candidates)
                {
                    if (it == null || it.Kind != Kind.App || string.IsNullOrEmpty(it.Target)) continue;
                    string exe = it.Target;
                    if (exe.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) exe = ResolveLnk(exe);
                    if (string.IsNullOrEmpty(exe) || exe.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                        || exe.StartsWith("{", StringComparison.Ordinal)) continue;
                    if (string.Equals(NormPath(exe), NormPath(path), StringComparison.OrdinalIgnoreCase)
                        || SameExecutableFamily(path, exe)) return it;
                }
            }
            catch { }
            return null;
        }

        static readonly System.Text.RegularExpressions.Regex PkgVersion = new System.Text.RegularExpressions.Regex(@"(WindowsApps\\[^_\\]+)_[^_\\]+_", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly Dictionary<string, KeyValuePair<long,string>> LnkCache = new Dictionary<string, KeyValuePair<long,string>>(StringComparer.OrdinalIgnoreCase);

        // Store packages carry their version in the folder name, which changes on update; ignore it when comparing.
        static string NormPath(string p) { return PkgVersion.Replace(p, "$1_*_"); }

        // A Start-menu web app shortcut ("Microsoft.AutoGenerated.{guid}", target = a browser exe with --app=URL): its windows carry
        // no AppUserModelID and share the browser's exe, so they are found by the URL on their process command line.
        static readonly Dictionary<uint, string> CmdCache = new Dictionary<uint, string>();
        static readonly Dictionary<string, string[]> AppLnkCache = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<uint> CmdPending = new HashSet<uint>();
        // WMI can take seconds; never block the UI thread on it. Unknown pids return "" now and are filled in the background (the 2 s refresh picks them up).
        static string CmdLineOf(uint pid)
        {
            string c;
            lock (CmdCache) { if (CmdCache.TryGetValue(pid, out c)) return c; if (!CmdPending.Add(pid)) return ""; }
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                string r = "";
                try
                {
                    using (var s = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid))
                        foreach (System.Management.ManagementObject o in s.Get()) { r = (o["CommandLine"] as string) ?? ""; break; }
                }
                catch { }
                lock (CmdCache) { CmdCache[pid] = r; CmdPending.Remove(pid); }
            });
            return "";
        }

        // Same query, but waits for the answer. Only used for Chromium/Tauri windows whose command line decides whether the
        // window is a real app window or a warm-up/helper skeleton, once per pid.
        static string CmdLineNow(uint pid)
        {
            lock (CmdCache) { string c; if (CmdCache.TryGetValue(pid, out c)) return c; }
            string r = "";
            try
            {
                using (var s = new System.Management.ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid))
                    foreach (System.Management.ManagementObject o in s.Get()) { r = (o["CommandLine"] as string) ?? ""; break; }
            }
            catch { }
            if (!string.IsNullOrEmpty(r))
                lock (CmdCache) { CmdCache[pid] = r; CmdPending.Remove(pid); }
            return r;
        }

        // Electron/Chromium helper processes (Douyin's --service_warm_up, renderer/utility children) may own a visible
        // top-level skeleton window. It is not an app window: restoring it gives a blank white/black page.
        static bool IsHelperProcess(uint pid)
        {
            string cmd = CmdLineOf(pid);
            if (string.IsNullOrEmpty(cmd)) cmd = CmdLineNow(pid);
            if (string.IsNullOrEmpty(cmd)) return false;
            return cmd.IndexOf("--service_warm_up", StringComparison.OrdinalIgnoreCase) >= 0
                || cmd.IndexOf("--type=", StringComparison.OrdinalIgnoreCase) >= 0
                || cmd.IndexOf("--utility-sub-type", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static List<IntPtr> MatchWebShortcut(Dictionary<string, List<IntPtr>> running, string id)
        {
            if(running.Count==0)return null;
            string name;
            lock (AppDirectory.Names) { if (!AppDirectory.Names.TryGetValue(id, out name)) return null; }
            string[] info;
            if (!AppLnkCache.TryGetValue(name, out info))
            {
                info = null;
                try
                {
                    dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    foreach (string dir in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) })
                    {
                        string root = Path.Combine(dir, @"Microsoft\Windows\Start Menu\Programs");
                        if (!Directory.Exists(root)) continue;
                        foreach (string f in Directory.GetFiles(root, name + ".lnk", SearchOption.AllDirectories))
                        {
                            dynamic sc = sh.CreateShortcut(f);
                            string args = (string)sc.Arguments ?? "", exe = (string)sc.TargetPath;
                            int i = args.IndexOf("--app=", StringComparison.OrdinalIgnoreCase);
                            if (i < 0 || string.IsNullOrEmpty(exe)) continue;
                            string url = args.Substring(i + 6).Trim().Trim('"');
                            int sp = url.IndexOf('"'); if (sp >= 0) url = url.Substring(0, sp);
                            if (url.Length > 0) { info = new[] { Environment.ExpandEnvironmentVariables(exe), url }; break; }
                        }
                        if (info != null) break;
                    }
                }
                catch { }
                AppLnkCache[name] = info;
            }
            if (info == null) return null;
            string key = running.Keys.FirstOrDefault(k => string.Equals(k, info[0], StringComparison.OrdinalIgnoreCase));
            if (key == null) return null;
            var found = new List<IntPtr>();
            foreach (IntPtr h in running[key])
            {
                uint pid; NativeMethods.GetWindowThreadProcessId(h, out pid);
                if (CmdLineOf(pid).IndexOf(info[1], StringComparison.OrdinalIgnoreCase) >= 0) found.Add(h);
            }
            return found.Count > 0 ? found : null;
        }

        static string ResolveLnk(string path)
        {
            return ResolveLnk(path, DockScan.Stamp(path));
        }

        // Only guard the dictionary. A shell lookup must not block other readers.
        static string ResolveLnk(string path, long stamp)
        {
            KeyValuePair<long,string> cached;
            lock (LnkCache)
                if (LnkCache.TryGetValue(path, out cached) && cached.Key == stamp) return cached.Value;
            string r = null;
            try
            {
                // Avoid loading the dynamic binder for each startup shortcut lookup.
                object shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                object link=null;
                try{
                    link=shell.GetType().InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,
                        null,shell,new object[]{path});
                    r=(string)link.GetType().InvokeMember("TargetPath",System.Reflection.BindingFlags.GetProperty,null,link,null);
                }finally{
                    if(link!=null && Marshal.IsComObject(link))Marshal.ReleaseComObject(link);
                    if(Marshal.IsComObject(shell))Marshal.ReleaseComObject(shell);
                }
                r = string.IsNullOrEmpty(r) ? null : Environment.ExpandEnvironmentVariables(r);
            }
            catch { }
            lock (LnkCache)
            {
                if (LnkCache.Count >= 512) LnkCache.Clear();
                LnkCache[path] = new KeyValuePair<long,string>(stamp,r);
            }
            return r;
        }

        // Douyin leaves a warm-up skeleton process behind. Its visible window has no title and is painted black;
        // treating it as the app's main window makes the dock dot "running" and a click focuses the black page.
        static bool IsDouyinTarget(string target)
        {
            try
            {
                string exe = target ?? "";
                if (exe.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) exe = ResolveLnk(exe);
                return exe != null && string.Equals(Path.GetFileName(exe), "douyin.exe", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        static void KillBlankDouyin()
        {
            foreach (uint pid in Proc.ByName("douyin"))
            {
                // The warm-up service owns a 158x26 skeleton whose title is just "douyin"; it survives a title-only
                // check. Kill it by command line, otherwise the next launch hands the blank skeleton to the user.
                string cmd = CmdLineNow(pid);
                bool warmup = cmd.IndexOf("--service_warm_up", StringComparison.OrdinalIgnoreCase) >= 0;
                IntPtr hw = Proc.MainWindow(pid);
                if (warmup || (hw != IntPtr.Zero && string.IsNullOrWhiteSpace(Proc.WindowTitle(hw))))
                {
                    int err;
                    Proc.Kill(pid, out err);
                }
            }
        }

        // Finds the key in `running` (an exe path) that belongs to a pinned target: the exe itself, the exe a .lnk points
        // at, or, for Start-menu / Store items, the exe whose window carries that AppUserModelID (or whose path ends
        // the item's "{KnownFolder}\Sub\App.exe" id).
        // True when a running exe is the real process behind a launcher shortcut: same install folder (or one nested
        // under the other), and one bare name is the other plus an underscore suffix ("uu" -> "uu_launcher").
        static bool SameExecutableFamily(string running, string target)
        {
            try
            {
                if (!Path.IsPathRooted(running) || !Path.IsPathRooted(target)) return false;
                string rd = Path.GetDirectoryName(running), td = Path.GetDirectoryName(target);
                if (string.IsNullOrEmpty(rd) || string.IsNullOrEmpty(td)) return false;
                rd = rd.TrimEnd('\\') + "\\"; td = td.TrimEnd('\\') + "\\";
                if (!rd.StartsWith(td, StringComparison.OrdinalIgnoreCase) && !td.StartsWith(rd, StringComparison.OrdinalIgnoreCase)) return false;
                string rb = Path.GetFileNameWithoutExtension(running), tb = Path.GetFileNameWithoutExtension(target);
                if (string.IsNullOrEmpty(rb) || string.IsNullOrEmpty(tb)) return false;
                if (string.Equals(rb, tb, StringComparison.OrdinalIgnoreCase)) return true;
                // Same app, different spelling: "Clash Verge.exe" vs "clash-verge.exe", "YY.exe" vs "YYClient.exe".
                // Normalise separators and allow the usual launcher/client suffixes inside the same install folder.
                string rk = FamilyKey(rb), tk = FamilyKey(tb);
                if (rk.Length > 0 && rk == tk) return true;
                if (rk.Length > tk.Length && tk.Length > 0 && rk.StartsWith(tk, StringComparison.Ordinal))
                {
                    string tail = rk.Substring(tk.Length);
                    if (tail == "client" || tail == "launcher" || tail == "app" || tail == "main" || tail == "desktop") return true;
                }
                if (tk.Length > rk.Length && rk.Length > 0 && tk.StartsWith(rk, StringComparison.Ordinal))
                {
                    string tail = tk.Substring(rk.Length);
                    if (tail == "client" || tail == "launcher" || tail == "app" || tail == "main" || tail == "desktop") return true;
                }
                return rb.StartsWith(tb + "_", StringComparison.OrdinalIgnoreCase)
                    || tb.StartsWith(rb + "_", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        // The dock's own launcher can be pinned from a shortcut, a desktop exe, or another
        // install folder. Compare the resolved executable stem, not the raw target text, so
        // those copies collapse to one icon instead of appearing as two purple grapes.
        static string TargetExeStem(string target)
        {
            try
            {
                if (string.IsNullOrEmpty(target)) return null;
                string exe = target;
                if (exe.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) exe = ResolveLnk(exe);
                if (string.IsNullOrEmpty(exe) || exe.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) return null;
                return Path.GetFileNameWithoutExtension(exe);
            }
            catch { return null; }
        }

        static bool IsFeatureShortcut(string target)
        {
            try
            {
                if (string.IsNullOrEmpty(target) || !target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return false;
                string full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(target));
                if (string.Equals(full, Path.GetFullPath(FeatureShortcuts.SettingsLnk), StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(full, Path.GetFullPath(FeatureShortcuts.MirrorLnk), StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        static bool IsSettingsTarget(string target)
        {
            try
            {
                if (string.IsNullOrEmpty(target) || !target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return false;
                return string.Equals(Path.GetFullPath(Environment.ExpandEnvironmentVariables(target)),
                    Path.GetFullPath(FeatureShortcuts.SettingsLnk), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        // Read an .ico file directly instead of asking the shell for it. SHGetFileInfo caches per path, so replacing
        // the file in place kept returning the old artwork. Icon.ToBitmap() is no good here either: the 256px layer
        // of a modern .ico is a PNG stream, and GDI+ decodes it to noise. So walk the directory and decode the
        // largest frame as an image; DIB frames fall back to the Icon API at their own size.
        static Bitmap LoadIcoDirect(string path, int size)
        {
            try
            {
                if (!File.Exists(path)) return null;
                byte[] b = File.ReadAllBytes(path);
                if (b.Length < 6) return null;
                int n = BitConverter.ToUInt16(b, 4);
                int pick = -1, pickW = -1;
                for (int i = 0; i < n; i++)
                {
                    int o = 6 + i * 16;
                    if (o + 16 > b.Length) break;
                    int w = b[o] == 0 ? 256 : b[o];
                    if (w > pickW) { pickW = w; pick = i; }
                }
                if (pick < 0) return null;

                int e = 6 + pick * 16;
                int len = BitConverter.ToInt32(b, e + 8);
                int off = BitConverter.ToInt32(b, e + 12);
                if (off > 0 && len > 0 && off + len <= b.Length && b[off] == 0x89 && b[off + 1] == 0x50)
                {
                    using (var ms = new MemoryStream(b, off, len, false))
                    using (var img = Image.FromStream(ms, false, false))
                        return new Bitmap(img);
                }
                using (var ico = new Icon(path, new Size(pickW, pickW)))
                    return ico.ToBitmap();
            }
            catch { return null; }
        }

        static bool IsMirrorTarget(string target)
        {
            try
            {
                if (string.IsNullOrEmpty(target) || !target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return false;
                return string.Equals(Path.GetFullPath(Environment.ExpandEnvironmentVariables(target)),
                    Path.GetFullPath(FeatureShortcuts.MirrorLnk), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        static void ExcludeDockWindows(Dictionary<string,List<IntPtr>> windows){
            foreach(string key in windows.Keys.Where(IsDockMainTarget).ToArray())windows.Remove(key);
        }
        static bool IsDockMainTarget(string target)
        {
            if(string.IsNullOrEmpty(target))return false;
            if(string.Equals(target,FeatureShortcuts.MainLnk,StringComparison.OrdinalIgnoreCase))return true;
            if (IsFeatureShortcut(target)) return false; // settings/mirror are their own entries, not a second main icon
            if(!target.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase) && !target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return false;
            string stem = TargetExeStem(target);
            return string.Equals(stem, Brand.Slug, StringComparison.OrdinalIgnoreCase)
                || string.Equals(stem, "VineDock.new", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsIslandTarget(string target)
        {
            string stem = TargetExeStem(target);
            return string.Equals(stem, "VineIsland", StringComparison.OrdinalIgnoreCase);
        }

        // Filename stem with spaces, hyphens, underscores and dots removed, so launcher branding differences
        // ("Clash Verge" / "clash-verge") compare equal without matching unrelated executables.
        static string FamilyKey(string stem)
        {
            if (string.IsNullOrEmpty(stem)) return "";
            var sb = new System.Text.StringBuilder(stem.Length);
            foreach (char c in stem.ToLowerInvariant())
                if (char.IsLetterOrDigit(c) || c > 127) sb.Append(c);
            return sb.ToString();
        }

        static string MatchRunning(Dictionary<string, List<IntPtr>> running, string target)
        {
            if (running.Count==0 || string.IsNullOrEmpty(target)) return null;
            List<IntPtr> direct;
            if (running.TryGetValue(target, out direct) && direct.Count > 0) return target;

            string id = Pwa.IdOfTarget(target);
            if (id != null && Pwa.IsWebAppId(id))
                foreach (string k in running.Keys) // a web app whose window id carries a profile suffix still counts as running
                    if (running[k].Count > 0 && k.StartsWith(Pwa.AppsFolder, StringComparison.OrdinalIgnoreCase) && Pwa.SameApp(Pwa.IdOfTarget(k), id)) return k;
            if (id == null)
            {
                string exe = target;
                if (target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) exe = ResolveLnk(target);
                if (exe == null) return null;

                // A pinned launcher can also have an empty fallback entry (process alive, window not enumerated). That
                // empty key must not win over the real executable's key, or the dock thinks the app has no window and
                // the second click launches it again instead of minimizing.
                string emptyExact = null;
                List<IntPtr> exact;
                if (running.TryGetValue(exe, out exact))
                {
                    if (exact.Count > 0) return exe;
                    emptyExact = exe;
                }
                string n = NormPath(exe);
                foreach (string k in running.Keys)
                    if (string.Equals(NormPath(k), n, StringComparison.OrdinalIgnoreCase) && running[k].Count > 0) return k;
                // Launchers often live next to (or above) the real executable: UU's shortcut starts "uu_launcher.exe"
                // while its window belongs to "5256\uu.exe". Match only the same install tree and an underscore-prefixed
                // executable family, so unrelated helpers (chrome_proxy, steamwebhelper) never steal the icon.
                foreach (string k in running.Keys)
                    if (running[k].Count > 0 && SameExecutableFamily(k, exe)) return k;
                if (emptyExact != null) return emptyExact;
                return null;
            }

            foreach (KeyValuePair<string, List<IntPtr>> kv in running)
            {
                if (kv.Key.StartsWith(Pwa.AppsFolder, StringComparison.OrdinalIgnoreCase)) continue; // web apps match by exact key above
                foreach (IntPtr h in kv.Value.Take(4))
                {
                    string a = Pwa.AumidOfWindow(h);
                    if (!string.IsNullOrEmpty(a) && string.Equals(a, id, StringComparison.OrdinalIgnoreCase)) return kv.Key;
                }
            }
            // Store apps: "<Name>_<publisherId>!<App>" matches the exe under WindowsApps\<Name>_<version>_<arch>__<publisherId>.
            int bang = id.IndexOf('!'), us = id.LastIndexOf('_', bang > 0 ? bang : id.Length - 1);
            if (bang > 0 && us > 0)
            {
                string pkg = id.Substring(0, us), pub = id.Substring(us + 1, bang - us - 1);
                foreach (string k in running.Keys)
                    if (running[k].Count > 0 && k.IndexOf("\\WindowsApps\\" + pkg + "_", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        k.IndexOf("__" + pub + "\\", StringComparison.OrdinalIgnoreCase) >= 0) return k;
            }
            int brace = id.IndexOf("}\\", StringComparison.Ordinal);
            if (id.StartsWith("{") && brace > 0)
            {
                string tail = "\\" + id.Substring(brace + 2);
                foreach (string k in running.Keys)
                    if (running[k].Count > 0 && k.EndsWith(tail, StringComparison.OrdinalIgnoreCase)) return k;
            }
            return null;
        }

        static string DefaultLabel(Kind kind, string target)
        {
            if (target == UacTarget) return "User Account Control";
            switch (kind)
            {
                case Kind.Start: return "Start";
                case Kind.Mission: return "Mission Control";
                case Kind.Launchpad: return "All Apps";
                case Kind.Trash: return "Recycle Bin";
                case Kind.Url:
                    Uri uri;
                    return Uri.TryCreate(target, UriKind.Absolute, out uri) && uri.Host.Length > 0 ? uri.Host : target;
                case Kind.Folder:
                    string name = Path.GetFileName(target.TrimEnd('\\', '/'));
                    return name.Length > 0 ? name : target;
                default:
                    if (ShellIcons.IsAppsFolderItem(target)) return AppDirectory.NameFor(target.Substring(ShellIcons.AppsFolderPrefix.Length));
                    if (kind == Kind.App)
                    {
                        // The app's own display name ("Microsoft Edge"), not its file name ("msedge").
                        try
                        {
                            string description = FileVersionInfo.GetVersionInfo(target).FileDescription;
                            // A Store app's exe can carry a raw name ("WhatsApp.Root"): prefer the Start-menu name it contains.
                            if(target.IndexOf("WindowsApps",StringComparison.OrdinalIgnoreCase)>=0){
                                var listed=AppDirectory.Match(!string.IsNullOrWhiteSpace(description)?description:Path.GetFileNameWithoutExtension(target));
                                if(listed!=null)return listed.Value.Key;
                            }
                            if (!string.IsNullOrWhiteSpace(description)) return description.Trim();
                        }
                        catch { }
                    }
                    return Path.GetFileNameWithoutExtension(target);
            }
        }

        static bool IsUri(string t)
        {
            return t.IndexOf("://", StringComparison.Ordinal) > 0
                || t.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                || t.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)
                || t.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsAppFile(string path)
        {
            return HasAppExtension(path) && File.Exists(path);
        }

        static bool HasAppExtension(string path)
        {
            return path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool TryClassify(string target, out Kind kind)
        {
            long unused;
            return InspectTarget(target, out kind, out unused);
        }

        internal static bool InspectTarget(string target, out Kind kind, out long stamp)
        {
            stamp = 0;
            kind = Kind.File;
            if (target == "[start]") { kind = Kind.Start; return true; }
            if (target == "[apps]") { kind = Kind.Launchpad; return true; }
            if (string.Equals(target, IslandApp.ConfigTarget, StringComparison.OrdinalIgnoreCase)) { kind = Kind.App; return true; }
            if (VineWidgetApp.IsTarget(target)) { kind = Kind.App; return true; }
            if (RecycleBin.IsTarget(target)) { kind = Kind.Trash; return true; }
            if (ShellIcons.IsAppsFolderItem(target)) { kind = Kind.App; return true; } // Store apps and other Start menu apps
            if (IsUri(target)) { kind = Kind.Url; return true; }
            // Both properties read one metadata snapshot. Never combine a new
            // timestamp with a cached "missing" classification or the reverse.
            try
            {
                var file = new FileInfo(target);
                var attributes = file.Attributes;
                if (attributes == (FileAttributes)(-1)) return false;
                if ((attributes & FileAttributes.Directory) != 0) kind = Kind.Folder;
                else
                {
                    kind = HasAppExtension(target) ? Kind.App : Kind.File;
                    stamp = file.LastWriteTimeUtc.Ticks;
                }
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
        }

        static bool FanClickMode(Item it) { return it.Kind == Kind.Folder && SetCfg.GetBool("fan-click", false); }

    }
}
