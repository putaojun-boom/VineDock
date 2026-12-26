// DockForm — Input part.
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
        bool configReadDeferred;
        void MigrateDockConfig()
        {
            EnsureFixedDock(); Program.T("ctor-fixed-dock");
            EnsureDockCleanup(); Program.T("ctor-dock-cleanup");
            EnsureSettingsInFixed(); Program.T("ctor-settings-fixed");
            EnsureSystemSettingsInFixed(); Program.T("ctor-system-settings");
            RemoveWidgetPin(); Program.T("ctor-widget-pin");
        }

        internal void RetryConfig()
        {
            if (!configReadDeferred) return;
            LoadConfig();
            if (configReadDeferred) return;
            SetCfg.ForgetMemo();
            MigrateDockConfig();
            ApplyTaskbarSetting();
            ApplyDockMode();
            RebuildItems();
        }
        void LoadConfig()
        {
            string[] contents;
            try
            {
                if (configReadDeferred)
                {
                    string recovered = ConfigFile.RecoverIfBroken(configPath);
                    if (recovered != null) Program.Log("config: " + recovered);
                }
                if (!File.Exists(configPath)) ConfigFile.Save(configPath, DefaultConfig);
                DateTime stamp = File.GetLastWriteTime(configPath);
                contents = File.ReadAllLines(configPath);
                configStamp = stamp;
                configReadDeferred = false;
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                if (!configReadDeferred) Program.Log("dock configuration read deferred: " + ex.Message);
                configReadDeferred = true;
                configStamp = DateTime.MinValue;
                if (entries != null && entries.Count != 0) return;
                contents = DefaultConfig;
            }

            entries = new List<Entry>();
            hideTaskbar = true;
            int section = 0;
            bool pendingSep = false;

            foreach (string raw in contents)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (string.Equals(line, "[fixed]", StringComparison.OrdinalIgnoreCase)) { section = -1; pendingSep = false; continue; }
                if (string.Equals(line, "[main]", StringComparison.OrdinalIgnoreCase)) { section = 0; pendingSep = false; continue; }
                if (line == "---") { section = 2; pendingSep = false; continue; }
                if (line == "===") { pendingSep = true; continue; } // user divider before the next item

                if (line.StartsWith("@"))
                {
                    string opt = line.Substring(1).Trim().ToLowerInvariant();
                    if (opt.StartsWith("hide-taskbar"))
                        hideTaskbar = !(opt.EndsWith("off") || opt.EndsWith("false") || opt.EndsWith("no"));
                    continue;
                }

                string label = null, target = line;
                int bar = line.IndexOf('|');
                if (bar > 0)
                {
                    label = line.Substring(0, bar).Trim();
                    target = line.Substring(bar + 1).Trim();
                }
                target = Environment.ExpandEnvironmentVariables(target.Trim('"'));
                // A pinned System32 stub (notepad.exe, mspaint.exe...) has no launchable image of its
                // own; resolve it once here so every later step — launch, running-window match, icon —
                // uses the same real executable the Start menu and the panel use.
                target = AppPaths.RealExe(target);
                entries.Add(new Entry { Section = section, Label = label, Target = target, Raw = raw, SepBefore = pendingSep });
                pendingSep = false;
            }
            if (configReadDeferred) hideTaskbar = false;
        }

        // Startup path: the appbar call blocks for a few hundred milliseconds, so keep it off the
        // UI thread and let the dock/bar paint first. ApplyTaskbarSetting() below remains the
        // synchronous path used when the setting changes.
        internal void BeginTaskbarHide()
        {
            bool hide = hideTaskbar;
            if (!hide) return;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try { TaskbarControl.Hide(); }
                catch (Exception ex) { Program.Log("taskbar hide: " + ex.Message); }
            });
        }

        void ApplyTaskbarSetting()
        {
            if (hideTaskbar && !TaskbarControl.IsHidden) TaskbarControl.Hide();
            else if (!hideTaskbar && TaskbarControl.IsHidden) TaskbarControl.Restore();
        }

        internal void ApplyHideTaskbar(bool on)
        {
            hideTaskbar = on;
            ApplyTaskbarSetting();
        }

        // One-time: the fixed dock is a normal dock.txt section now, so it can be reordered
        // inside its own rail while remaining impossible to drag into the normal dock.
        // Old configs only had loose settings/mirror/island lines; move them into [fixed].
        void EnsureFixedDock()
        {
            try
            {
                if (SetCfg.Get("fixed-dock-v1") == "1") return;
                List<string> lines = File.Exists(configPath) ? File.ReadAllLines(configPath).ToList() : new List<string>();
                bool changed = false;
                int fixedAt = lines.FindIndex(l => string.Equals(l.Trim(), "[fixed]", StringComparison.OrdinalIgnoreCase));
                if (fixedAt < 0)
                {
                    for (int i = lines.Count - 1; i >= 0; i--)
                    {
                        string t = lines[i].Trim();
                        if (t.Length == 0 || t.StartsWith("#") || t.StartsWith("@") || t == "---" || t == "===") continue;
                        int bar = t.IndexOf('|');
                        string target = bar > 0 ? t.Substring(bar + 1).Trim() : t;
                        target = Environment.ExpandEnvironmentVariables(target.Trim('"'));
                        if (IsDefaultFixedTarget(target)) { lines.RemoveAt(i); changed = true; }
                    }
                    int insertAt = 0;
                    for (int i = 0; i < lines.Count; i++)
                    {
                        string t = lines[i].Trim();
                        if (t.Length == 0 || t.StartsWith("#") || t.StartsWith("@")) continue;
                        insertAt = i;
                        break;
                    }
                    var block = new List<string>
                    {
                        "[fixed]",
                        "[apps]",
                        "VineDock设置 | " + FeatureShortcuts.SettingsLnk,
                        "Airplay镜像 | " + FeatureShortcuts.MirrorLnk,
                        IslandApp.ConfigTarget,
                        "[main]"
                    };
                    lines.InsertRange(insertAt, block);
                    changed = true;
                }
                else if (lines.FindIndex(l => string.Equals(l.Trim(), "[main]", StringComparison.OrdinalIgnoreCase)) < 0)
                {
                    int sep = lines.FindIndex(fixedAt + 1, l => l.Trim() == "---");
                    lines.Insert(sep >= 0 ? sep : lines.Count, "[main]");
                    changed = true;
                }
                if (changed) ConfigFile.Save(configPath, lines);
                SetCfg.Set("fixed-dock-v1", "1", false);
                if (changed) LoadConfig();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        static bool IsDefaultFixedTarget(string target)
        {
            return string.Equals(target, "[apps]", StringComparison.OrdinalIgnoreCase)
                || string.Equals(target, "ms-settings:", StringComparison.OrdinalIgnoreCase)
                || string.Equals(target, IslandApp.ConfigTarget, StringComparison.OrdinalIgnoreCase)
                || IsFeatureShortcut(target);
        }

        // One-time: the [widgets] tile used to be pinned into the fixed dock as the widget
        // settings entrance, and its click ran the board's master switch, which is what made a
        // hidden card reappear next to its neighbour. The tile is retired; strip it out of saved
        // configs once so an upgraded dock does not keep a dead icon.
        void RemoveWidgetPin()
        {
            try
            {
                if (SetCfg.Get("widget-pin-removed-1") == "1") return;
                SetCfg.Set("widget-pin-removed-1", "1", false);
                List<string> lines = File.Exists(configPath) ? File.ReadAllLines(configPath).ToList() : new List<string>();
                bool changed = false;
                for (int i = lines.Count - 1; i >= 0; i--)
                {
                    string t = lines[i].Trim();
                    if (t.Length == 0 || t.StartsWith("#") || t.StartsWith("@") || t == "---" || t == "===") continue;
                    // "[widgets]" is not a section header to this parser: unknown bracket lines
                    // become ordinary items, which is exactly why that line drew the tile. Only
                    // the retired tile's own target is removed here.
                    int bar = t.IndexOf('|');
                    string target = bar > 0 ? t.Substring(bar + 1).Trim() : t;
                    if (string.Equals(target, VineWidgetApp.ConfigTarget, StringComparison.OrdinalIgnoreCase))
                    {
                        lines.RemoveAt(i);
                        changed = true;
                    }
                }
                if (changed) { ConfigFile.Save(configPath, lines); LoadConfig(); }
            }
            catch (Exception ex) { Program.Log("widget pin removal: " + ex.Message); }
        }

        // One-time cleanup for the old default right-hand folders. They are no longer
        // shipped in DefaultConfig, and existing installs should lose them too.
        void EnsureDockCleanup()
        {
            try
            {
                if (SetCfg.Get("dock-cleanup-1") == "1") return;
                List<string> lines = File.Exists(configPath) ? File.ReadAllLines(configPath).ToList() : new List<string>();
                string downloads = Environment.ExpandEnvironmentVariables(@"%USERPROFILE%\Downloads");
                string documents = Environment.ExpandEnvironmentVariables(@"%USERPROFILE%\Documents");
                bool changed = false;
                for (int i = lines.Count - 1; i >= 0; i--)
                {
                    string t = lines[i].Trim();
                    if (t.Length == 0 || t.StartsWith("#") || t.StartsWith("@") || t == "---" || t == "===") continue;
                    int bar = t.IndexOf('|');
                    string target = bar > 0 ? t.Substring(bar + 1).Trim() : t;
                    target = Environment.ExpandEnvironmentVariables(target.Trim('"'));
                    if (string.Equals(target, downloads, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(target, documents, StringComparison.OrdinalIgnoreCase))
                    {
                        lines.RemoveAt(i);
                        changed = true;
                    }
                }
                if (changed) ConfigFile.Save(configPath, lines);
                SetCfg.Set("dock-cleanup-1", "1", false);
                if (changed) LoadConfig();
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        // Two settings entries are intentional now: VineDock Settings and Windows Settings,
        // both in the fixed dock. Older configs removed one or kept Windows Settings in the
        // normal section; normalise them into [fixed] and drop duplicates.
        void EnsureSystemSettingsInFixed()
        {
            try
            {
                if (SetCfg.Get("settings-pair-1") == "1") return;
                List<string> lines = File.Exists(configPath) ? File.ReadAllLines(configPath).ToList() : new List<string>();
                int fixedAt = lines.FindIndex(l => string.Equals(l.Trim(), "[fixed]", StringComparison.OrdinalIgnoreCase));
                if (fixedAt < 0) { lines.Insert(0, "[fixed]"); fixedAt = 0; }
                int mainAt = lines.FindIndex(l => string.Equals(l.Trim(), "[main]", StringComparison.OrdinalIgnoreCase));
                var hits = new List<int>();
                for (int i = 0; i < lines.Count; i++)
                {
                    string t = lines[i].Trim();
                    if (t.Length == 0 || t.StartsWith("#") || t.StartsWith("@") || t == "---" || t == "===") continue;
                    int bar = t.IndexOf('|');
                    string target = bar > 0 ? t.Substring(bar + 1).Trim() : t;
                    target = Environment.ExpandEnvironmentVariables(target.Trim('"'));
                    if (string.Equals(target, "ms-settings:", StringComparison.OrdinalIgnoreCase)) hits.Add(i);
                }
                int keep = -1;
                foreach (int i in hits)
                {
                    if (i > fixedAt && (mainAt < 0 || i < mainAt)) { keep = i; break; }
                }
                bool changed = false;
                if (keep >= 0)
                {
                    for (int h = hits.Count - 1; h >= 0; h--)
                        if (hits[h] != keep) { lines.RemoveAt(hits[h]); changed = true; }
                }
                else
                {
                    for (int h = hits.Count - 1; h >= 0; h--) { lines.RemoveAt(hits[h]); changed = true; }
                    mainAt = lines.FindIndex(l => string.Equals(l.Trim(), "[main]", StringComparison.OrdinalIgnoreCase));
                    int insertAt = mainAt >= 0 ? mainAt : lines.Count;
                    int settAt = lines.FindIndex(l => l.IndexOf("VineDock设置", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("VineDock 设置", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (settAt >= 0 && settAt < insertAt) insertAt = settAt + 1;
                    lines.Insert(insertAt, "设置 | ms-settings:");
                    changed = true;
                }
                if (changed)
                {
                    ConfigFile.Save(configPath, lines);
                    LoadConfig();
                }
                SetCfg.Set("settings-pair-1", "1", false);
            }
            catch (Exception ex) { Program.Log("system settings fixed: " + ex); }
        }

        // VineDock Settings belongs in the fixed Dock. Older configs kept it in the normal
        // section, and a config edited by hand could lose it entirely; put it back once,
        // before [main], so it cannot be dragged out of the fixed rail.
        void EnsureSettingsInFixed()
        {
            try
            {
                if (SetCfg.Get("settings-fixed-1") == "1") return;
                List<string> lines = File.Exists(configPath) ? File.ReadAllLines(configPath).ToList() : new List<string>();
                string settings = Environment.ExpandEnvironmentVariables(FeatureShortcuts.SettingsLnk);
                int fixedAt = lines.FindIndex(l => string.Equals(l.Trim(), "[fixed]", StringComparison.OrdinalIgnoreCase));
                int mainAt = lines.FindIndex(l => string.Equals(l.Trim(), "[main]", StringComparison.OrdinalIgnoreCase));
                if (fixedAt < 0)
                {
                    lines.Insert(0, "[fixed]");
                    fixedAt = 0;
                    if (mainAt >= 0) mainAt++;
                }
                int lineAt = -1;
                for (int i = 0; i < lines.Count; i++)
                {
                    string t = lines[i].Trim();
                    if (t.Length == 0 || t.StartsWith("#") || t.StartsWith("@") || t.StartsWith("[")) continue;
                    int bar = t.IndexOf('|');
                    string target = bar > 0 ? t.Substring(bar + 1).Trim() : t;
                    target = Environment.ExpandEnvironmentVariables(target.Trim('"'));
                    if (string.Equals(target, settings, StringComparison.OrdinalIgnoreCase)) { lineAt = i; break; }
                }
                bool inFixed = lineAt > fixedAt && (mainAt < 0 || lineAt < mainAt);
                if (!inFixed)
                {
                    if (lineAt >= 0)
                    {
                        lines.RemoveAt(lineAt);
                        if (mainAt > lineAt) mainAt--;
                    }
                    int insertAt = mainAt >= 0 ? mainAt : lines.Count;
                    lines.Insert(insertAt, "VineDock设置 | " + FeatureShortcuts.SettingsLnk);
                    ConfigFile.Save(configPath, lines);
                    LoadConfig();
                }
                SetCfg.Set("settings-fixed-1", "1", false);
            }
            catch (Exception ex) { Program.Log("settings fixed: " + ex); }
        }

        // Adds a line to dock.txt. Section -1 is the fixed dock (before [main]),
        // 0 is the normal dock (before ---), everything else is the right-hand section.
        void AddPin(string line, string target, int section, bool atStart = false)
        {
            try
            {
                List<string> lines = File.ReadAllLines(configPath).ToList();
                string want = AppPaths.RealExe(target);
                foreach (string l in lines)
                {
                    string t = l.Trim();
                    int bar = t.IndexOf('|');
                    string existing = bar > 0 ? t.Substring(bar + 1).Trim() : t;
                    if (string.Equals(AppPaths.RealExe(Environment.ExpandEnvironmentVariables(existing)), want, StringComparison.OrdinalIgnoreCase)) return;
                }

                int sep = lines.FindIndex(l => l.Trim() == "---");
                if (section < 0)
                {
                    int fixedAt = lines.FindIndex(l => string.Equals(l.Trim(), "[fixed]", StringComparison.OrdinalIgnoreCase));
                    if (fixedAt < 0)
                    {
                        int insertAt = 0;
                        for (int i = 0; i < lines.Count; i++)
                        {
                            string t = lines[i].Trim();
                            if (t.Length == 0 || t.StartsWith("#") || t.StartsWith("@")) continue;
                            insertAt = i;
                            break;
                        }
                        lines.Insert(insertAt, "[main]");
                        lines.Insert(insertAt, "[fixed]");
                        fixedAt = insertAt;
                    }
                    int mainAt = lines.FindIndex(l => string.Equals(l.Trim(), "[main]", StringComparison.OrdinalIgnoreCase));
                    int end = mainAt >= 0 ? mainAt : (sep >= 0 ? sep : lines.Count);
                    if (atStart) end = fixedAt + 1;
                    lines.Insert(end, line);
                }
                else if (section == 0)
                {
                    int start = atStart ? lines.FindIndex(l => l.Trim() == "[start]") : -1;
                    if (start >= 0) lines.Insert(start + 1, line);
                    else if (atStart)
                    {
                        int apps = lines.FindIndex(l => l.Trim() == "[apps]");
                        int mainAt = lines.FindIndex(l => string.Equals(l.Trim(), "[main]", StringComparison.OrdinalIgnoreCase));
                        if (apps >= 0) lines.Insert(apps, line);
                        else if (mainAt >= 0) lines.Insert(mainAt + 1, line);
                        else if (sep >= 0) lines.Insert(sep, line);
                        else lines.Add(line);
                    }
                    else if (sep >= 0) lines.Insert(sep, line);
                    else lines.Add(line);
                }
                else
                {
                    if (sep < 0) lines.Add("---");
                    lines.Add(line);
                }
                ConfigFile.Save(configPath, lines);
            }
            catch { }
            LoadConfig();
            RebuildItems();
        }

        void RemoveRawLine(string raw)
        {
            try
            {
                List<string> lines = File.ReadAllLines(configPath).ToList();
                int i = lines.FindIndex(l => l == raw);
                if (i < 0) return;
                lines.RemoveAt(i);
                ConfigFile.Save(configPath, lines);
            }
            catch { }
        }

        // Right-click action: put a normal item at the far right of the fixed dock.
        void MoveToFixed(Item it)
        {
            if (it == null || it.Fixed) return;
            string raw = it.Entry != null
                ? it.Entry.Raw
                : ((string.IsNullOrEmpty(it.Label) ? DefaultLabel(it.Kind, it.Target) : it.Label) + " | " + it.Target);
            if (it.Entry != null) RemoveRawLine(raw);
            string target = string.Equals(it.Target, "@island", StringComparison.OrdinalIgnoreCase) ? IslandApp.ConfigTarget
                : VineWidgetApp.IsTarget(it.Target) ? VineWidgetApp.ConfigTarget : it.Target;
            AddPin(raw, target, -1);
        }

        // Right-click action: take an item out of the fixed dock and put it at the far left
        // of the normal dock, immediately after the Start icon when one is present.
        void MoveOutOfFixed(Item it)
        {
            if (it == null || !it.Fixed || it.Entry == null) return;
            string raw = it.Entry.Raw;
            RemoveRawLine(raw);
            string target = string.Equals(it.Target, "@island", StringComparison.OrdinalIgnoreCase) ? IslandApp.ConfigTarget
                : VineWidgetApp.IsTarget(it.Target) ? VineWidgetApp.ConfigTarget : it.Target;
            AddPin(raw, target, 0, true);
        }

        // User separators are "===" lines in dock.txt; they stay put when icons are reordered and survive restarts and updates.
        void AddSeparatorAfter(Entry e)
        {
            try
            {
                List<string> lines = File.ReadAllLines(configPath).ToList();
                int i = lines.FindIndex(l => l == e.Raw);
                if (i < 0) return;
                if (i + 1 < lines.Count && lines[i + 1].Trim() == "===") return;
                lines.Insert(i + 1, "===");
                ConfigFile.Save(configPath, lines);
            }
            catch { }
            LoadConfig();
            RebuildItems();
        }

        void RemoveSeparatorBefore(Entry e)
        {
            try
            {
                List<string> lines = File.ReadAllLines(configPath).ToList();
                int i = lines.FindIndex(l => l == e.Raw);
                for (i--; i >= 0; i--)
                {
                    string t = lines[i].Trim();
                    if (t == "===") { lines.RemoveAt(i); break; }
                    if (t.Length > 0 && !t.StartsWith("#")) break;
                }
                ConfigFile.Save(configPath, lines);
            }
            catch { }
            LoadConfig();
            RebuildItems();
        }

        void RemovePin(string raw)
        {
            try
            {
                List<string> lines = File.ReadAllLines(configPath).ToList();
                int index = lines.FindIndex(l => l == raw);
                if (index >= 0)
                {
                    lines.RemoveAt(index);
                    ConfigFile.Save(configPath, lines);
                }
            }
            catch { }
            LoadConfig();
            RebuildItems();
        }

        // Re-reads every icon, e.g. after the theme or icon pack changed. Keep the current items and
        // bitmaps on screen: each replacement is built in the background and swapped in through IconReady.
        // Never clear iconCache or blank the item list first, or the next paint shows the shared placeholder
        // logo on every slot (the one-frame "all icons identical" flash on theme switches).
        public void RefreshIcons()
        {
            IconWorker.ResetEpoch();
            if (items == null || items.Count == 0) { RebuildItems(); return; }
            foreach (Item it in items)
            {
                it.ReleaseSizes();
                if (it.Kind == Kind.Bundle && it.Members != null)
                    foreach (Item member in it.Members) member.ReleaseSizes();
            }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Item it in IconRefreshTargets(items))
            {
                string key = IconKey(it);
                if (!seen.Add(key)) continue;
                bool disk = it.Kind != Kind.Trash && it.Kind != Kind.Folder && !(it.Kind == Kind.Url && it.Target.StartsWith("http", StringComparison.OrdinalIgnoreCase));
                iconStamp[key] = new KeyValuePair<long, DateTime>(DockScan.Stamp(it.Target), DateTime.UtcNow);
                IconWorker.Request(this, key, it, disk, true, 0);
            }
            Invalidate();
            Redraw();
        }

        // The worker only rebuilds shell/url/folder icons. Island, power, widgets and the system strip are
        // painted from their own artwork or factories, so they must stay out of the refresh request list.
        internal static List<Item> IconRefreshTargets(IEnumerable<Item> source)
        {
            var refresh = new List<Item>();
            if (source == null) return refresh;
            foreach (Item it in source)
            {
                if (it == null || IsManagedIconTarget(it.Target)) continue;
                if (it.Kind == Kind.Bundle && it.Members != null)
                {
                    foreach (Item member in it.Members)
                        if (member != null && !IsManagedIconTarget(member.Target)) refresh.Add(member);
                }
                else refresh.Add(it);
            }
            return refresh;
        }

        // The three "add to Dock" prompts. Also reachable from the top bar's logo menu.
        public void PromptAddFolder()
        {
            using (var d = new FolderBrowserDialog { Description = Zh.T("Choose a folder to add to the Dock") })
                if (d.ShowDialog(this) == DialogResult.OK) AddPin(d.SelectedPath, d.SelectedPath, 2);
        }

        public void PromptAddApp()
        {
            using (var d = new OpenFileDialog { Title = Zh.T("Add an app or file to the Dock"), DereferenceLinks = false })
                if (d.ShowDialog(this) == DialogResult.OK) AddPath(d.FileName);
        }

        public void PromptAddWebsite()
        {
            AddWebsite(TextPrompt.Show(Zh.T("Add website to the Dock"), Zh.T("Website address:"), "https://"));
        }

        // Used by Mission Control's All Apps view (drag an app onto the dock, or press its + button).
        public const string AppDragFormat = Brand.Slug + "App";

        public void AddApp(string name, string target)
        {
            AddPin(name + " | " + target, target, 0);
        }

        public bool IsPinned(string target)
        {
            return entries.Any(e => string.Equals(e.Target, target, StringComparison.OrdinalIgnoreCase));
        }

        public void RemoveApp(string target)
        {
            Entry entry = entries.FirstOrDefault(e => string.Equals(e.Target, target, StringComparison.OrdinalIgnoreCase));
            if (entry != null) RemovePin(entry.Raw);
        }

        void AddPath(string path)
        {
            AddPin(path, path, IsAppFile(path) ? 0 : 2);
        }

        void AddWebsite(string url)
        {
            url = url.Trim();
            if (!IsUri(url)) return;
            AddPin(DefaultLabel(Kind.Url, url) + " | " + url, url, 2);
        }

        // ---------- input ----------

        // The running dots sit below the icon's Rect, so they need their own hit strip; otherwise clicking the dot
        // (the indicator the user naturally reaches for) does nothing at all.
        RectangleF DotHitRect(Item it)
        {
            float w = Math.Max(it.Rect.Width, Px(26));
            return new RectangleF(it.Rect.Left + it.Rect.Width / 2f - w / 2f, pillRect.Bottom - Px(11), w, Px(11));
        }

        bool IsDotHit(Item it, Point p)
        {
            return it != null && it.Kind != Kind.Minimized && it.Handles.Count > 0 && DotHitRect(it).Contains(p.X, p.Y);
        }

        int IndexAt(int x, int y)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i].Rect.Contains(x, y)) return i;
            for (int i = 0; i < items.Count; i++)
                if (IsDotHit(items[i], new Point(x, y))) return i;
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            // Only pinned items can be rearranged (running apps that aren't pinned have no place in dock.txt).
            int index = IndexAt(e.X, e.Y);
            if (index >= 0 && items[index].Entry != null && !IsDotHit(items[index], e.Location))
            {
                pressItem = items[index];
                pressPoint = e.Location;
                pressTime = DateTime.Now;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragItem != null) { EndDrag(); return; } // dropping after a long press is not a click
            pressItem = null;

            int index = IndexAt(e.X, e.Y);
            bool dotHit = index >= 0 && IsDotHit(items[index], e.Location);

            if (e.Button == MouseButtons.Right)
            {
                // The system strip tiles are direct buttons; 整理桌面 additionally offers its
                // five arrange modes on right-click (the other tiles keep their no-menu behavior).
                if (index >= 0 && string.Equals(items[index].Target, "@system", StringComparison.OrdinalIgnoreCase))
                {
                    if (StripZoneAt(items[index], e.X, e.Y) == 3) ShowArrangeModeMenu(items[index], e.X, e.Y);
                    else ShowToolMenu(items[index]);
                    return;
                }
                if (dotHit) ShowWindowsMenu(items[index], e.Location); else ShowMenu(index >= 0 ? items[index] : null, e.Location);
            }
            else if (e.Button == MouseButtons.Middle && index >= 0 && items[index].Kind == Kind.Trash) RecycleBin.Empty(); // middle-click empties the bin
            else if (e.Button == MouseButtons.Left && index >= 0 && items[index].Kind == Kind.Trash && (ModifierKeys & (Keys.Control | Keys.Shift)) != 0) RecycleBin.Empty();
            else if (e.Button == MouseButtons.Left && index >= 0)
            {
                Item it = items[index];
                // System buttons are independent, never deduplicate them as one cold app.
                if (string.Equals(it.Target, "@system", StringComparison.OrdinalIgnoreCase))
                {
                    ActivateSystemStrip(it, e.X, e.Y);
                    return;
                }
                // A double-click must behave like one dock activation. Without this the second
                // press launches the app a second time (or minimizes the window that just opened).
                if (!dotHit)
                {
                    // Only collapse the second press of a double-click that is starting a cold app.
                    // Clicking an already-running app twice must still toggle it twice (minimize/restore).
                    bool coldLaunch = it.Kind == Kind.App && it.Handles.Count == 0;
                    if (coldLaunch && it.Key == lastActKey && (DateTime.Now - lastActAt).TotalMilliseconds < 420) return;
                    lastActKey = it.Key;
                    lastActAt = DateTime.Now;
                }
                if (dotHit)
                {
                    int mins = MinimizedWindowCount(it);
                    if (mins == 1) RestoreMinimized(it); // one minimized window: the dot is a direct restore button
                    else if (LiveWindowCount(it) > 1) ShowWindowsMenu(it, e.Location); // several windows: pick the one to bring forward
                    else
                    {
                        foreach (IntPtr h in it.Handles)
                            if (NativeMethods.IsWindow(h)) { WinUtil.Focus(h); break; }
                    }
                }
                else Activate(it);
            }
        }

        // Shows or hides the Windows Start icon. Stored as show-start-icon in the settings; the "[start]" pin stays in dock.txt.
        internal void SetStartIcon(bool on)
        {
            SetCfg.SetBool("show-start-icon", on);
            RebuildItems();
        }

        // Launchpad (All Apps) button: the "[apps]" pin in dock.txt, switched from Settings.
        internal bool LaunchpadPinned { get { return IsPinned("[apps]"); } }
        internal void SetLaunchpadButton(bool on)
        {
            SetCfg.SetBool("launchpad-hidden", !on);
            if (on && !IsPinned("[apps]")) AddPin("[apps]", "[apps]", -1, true);
            else if (!on) RemoveApp("[apps]");
        }

        // A small window picker for one dock icon. It shows every live window (including minimized ones), and choosing
        // a row restores that exact window. This is the reliable way out when an app has several windows and only a
        // latter one is minimized.
        void ShowWindowsMenu(Item it, Point at)
        {
            if (it == null || it.Handles == null) return;
            var live = new List<IntPtr>();
            foreach (IntPtr h in it.Handles) if (NativeMethods.IsWindow(h)) live.Add(h);
            if (live.Count == 0) return;

            if (popup != null) popup.Close();
            var list = new List<MenuEntry>();
            string name = ItemNames.Display(it.Target, it.Label);
            if (string.IsNullOrWhiteSpace(name)) name = it.Label;
            list.Add(MenuEntry.Item((name ?? "") + " · 窗口", null, null)); // grey header

            int mins = 0, n = 0;
            foreach (IntPtr h in live)
            {
                n++;
                string title = WinUtil.TitleOf(h).Trim();
                if (title.Length == 0) title = "窗口 " + n;
                if (title.Length > 56) title = title.Substring(0, 56) + "…";
                bool min = NativeMethods.IsIconic(h) || WinUtil.Collapsed(h);
                IntPtr wh = h;
                list.Add(MenuEntry.Item((min ? "还原  " : "切换到  ") + title, min ? "已最小化" : "", () => { WinUtil.Focus(wh); RebuildSoon(); }));
                if (min) mins++;
            }
            if (mins > 1)
            {
                list.Add(MenuEntry.Sep());
                list.Add(MenuEntry.Item("还原全部最小化窗口", null, () =>
                {
                    foreach (IntPtr h in live)
                        if (NativeMethods.IsWindow(h) && (NativeMethods.IsIconic(h) || WinUtil.Collapsed(h))) WinUtil.Focus(h);
                    RebuildSoon();
                }));
            }

            Point screenAt = PointToScreen(at);
            MenuPopup menu = null;
            menu = new MenuPopup(list, screenAt, 0, () => { if (popup == menu) popup = null; });
            menu.launchpadGlass = true;
            Rectangle area = Screen.FromPoint(screenAt).Bounds;
            int clearTop = Top + (int)Math.Round(it.Rect.Top) - 36;
            menu.Top = Math.Max(area.Top + 4, clearTop - menu.Height - 8);
            popup = menu;
            menu.Show();
        }

        void ShowMenu(Item it, Point at)
        {
            if(it!=null && it.Kind==Kind.Bundle) { ShowBundle(it,at,true); return; }
            if (popup != null) popup.Close();
            Program.Mark = "Activate:closing-preview"; if (preview != null) preview.Close(); Program.Mark = "Activate:preview-closed";
            var list = new List<MenuEntry>();

            // Keep the recovery path reachable even when the dock has no visible blank area:
            // right-clicking any item (or the background) offers to bring the Start icon back.
            if (!SetCfg.GetBool("show-start-icon", true))
            {
                list.Add(MenuEntry.Item("Show Start Icon", null, () => SetStartIcon(true)));
                list.Add(MenuEntry.Sep());
            }

            if (it != null && it.Kind == Kind.Trash)
            {
                list.Add(MenuEntry.Item("Open", null, () => RecycleBin.Open()));
                list.Add(MenuEntry.Item("Empty Recycle Bin", null, DockScan.TrashFull() ? (Action)(() => RecycleBin.Empty()) : null));
                list.Add(MenuEntry.Sep());
            }
            else if (it != null)
            {
                // App/URL/All Apps menus don't repeat the item name as a grey title.
                // Folder and window menus keep their title because it identifies the contents.
                if (it.Kind == Kind.Folder || it.Kind == Kind.File || it.Kind == Kind.Minimized || it.Kind == Kind.Split)
                    list.Add(MenuEntry.Item(ItemNames.Display(it.Target, it.Label), null, null)); // header, greyed out

                if (it.Handles != null && it.Handles.Count > 0)
                {
                    Item targetItem = it;
                    list.Add(MenuEntry.Item("Close", null, () => CloseItem(targetItem)));
                    if (it.Handles.Count >= 2) list.Add(MenuEntry.Item("Close all windows", null, () => CloseItem(targetItem))); // WM_CLOSE to each window only; never touches VineDock
                    // Explorer 不是普通应用：它的进程同时承载任务栏和桌面。Force Close 一旦
                    // 结束这个进程就会整屏黑掉（2.1.8 修复），所以这里只保留安全的窗口关闭。
                    if (it.Kind != Kind.Split && it.Kind != Kind.Minimized && !IsExplorerItem(it))
                        list.Add(MenuEntry.Item("Force Close", null, () => ForceCloseItem(targetItem)));
                    list.Add(MenuEntry.Sep());
                }

                if (it.Kind == Kind.Start)
                    list.Add(MenuEntry.Item("Hide Start Icon", null, () => SetStartIcon(false)));
                if (it.Kind == Kind.Split && it.Members != null)
                {
                    var toPin = it.Members.Where(m => m.Entry == null && m.Kind == Kind.App).Select(m => m.Target).ToList();
                    if (toPin.Count > 0) list.Add(MenuEntry.Item("Keep Group Apps in Dock", null, () => { foreach (string p in toPin) AddPin(p, p, 0); }));
                    else list.Add(MenuEntry.Item("Group Apps Are in Dock", null, null)); // greyed: every app in the group is already pinned
                }
                if (it.Fixed && it.Entry != null && it.Kind != Kind.Start)
                {
                    Item moveOut = it;
                    list.Add(MenuEntry.Item("移出固定程序坞", null, () => MoveOutOfFixed(moveOut)));
                }
                else if (it.Entry != null && !it.Fixed && it.Kind != Kind.Start)
                {
                    Entry entry = it.Entry;
                    Item moveIn = it;
                    list.Add(MenuEntry.Item("添加到固定程序坞", null, () => MoveToFixed(moveIn)));
                    list.Add(MenuEntry.Item("Remove from Dock", null, () => RemovePin(entry.Raw)));
                    list.Add(MenuEntry.Item("Add Separator After", null, () => AddSeparatorAfter(entry)));
                    int ix = items.IndexOf(it);
                    Entry sepFor = entry.SepBefore ? entry : (ix >= 0 && ix + 1 < items.Count && items[ix + 1].Entry != null && items[ix + 1].Entry.SepBefore ? items[ix + 1].Entry : null);
                    if (sepFor != null) list.Add(MenuEntry.Item("Remove Separator", null, () => RemoveSeparatorBefore(sepFor)));
                }
                else if (it.Entry == null && !it.Fixed && it.Kind == Kind.App)
                {
                    Item moveIn = it;
                    string path = it.Target;
                    list.Add(MenuEntry.Item("添加到固定程序坞", null, () => MoveToFixed(moveIn)));
                    list.Add(MenuEntry.Item("Keep in Dock", null, () => AddPin(path, path, 0)));
                }
                list.Add(MenuEntry.Sep());
            }

            if (it != null && it.Kind == Kind.App)
            {
                if(CanBundle(it)) {
                    var app=it;
                    list.Add(MenuEntry.Item("应用分组…  ·  Shift 拖入",null,()=>BeginInvoke((Action)(()=>ChooseBundle(app,at)))));
                }
                list.Add(MenuEntry.Sep());
            }
            if (it != null && !it.Fixed && (it.Kind == Kind.App || it.Kind == Kind.Folder || it.Kind == Kind.Url || it.Kind == Kind.File))
            {
                Item rn = it;
                list.Add(MenuEntry.Item("Rename...", null, () => BeginInvoke((Action)(() =>
                {
                    string curName = ItemNames.Display(rn.Target, rn.Label);
                    bool canReset = ItemNames.Get(rn.Target) != null;
                    RenameResult rr = RenameBox.Show(curName, canReset);
                    if (rr == null) return;
                    // Without an existing custom name the text in the box is only the automatic
                    // label. Confirming it must still save it, otherwise a user cannot pin the
                    // English name ("Microsoft Edge") over the translated tooltip.
                    if (!rr.Reset && canReset && string.Equals(rr.Text ?? "", curName, StringComparison.Ordinal)) return;
                    if (!ItemNames.Set(rn.Target, rr.Reset ? null : rr.Text))
                    {
                        MessageBox.Show(Zh.T("Could not save the name."), Zh.T("Rename"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    RebuildItems(); // refresh the tooltip and every menu/header that reads the display name
                    Invalidate();
                }))));
                list.Add(MenuEntry.Sep());
            }

            if (it != null && it.Kind == Kind.Folder)
            {
                string cur = DownloadsFan.GetStyle();
                list.Add(MenuEntry.Item((cur == "fan" ? "✓ " : "    ") + "View as Fan", null, () => DownloadsFan.SetStyle("fan")));
                list.Add(MenuEntry.Item((cur == "grid" ? "✓ " : "    ") + "View as Grid", null, () => DownloadsFan.SetStyle("grid")));
                list.Add(MenuEntry.Item((cur == "list" ? "✓ " : "    ") + "View as List", null, () => DownloadsFan.SetStyle("list")));
                list.Add(MenuEntry.Item((SetCfg.GetBool("fan-click", false) ? "✓ " : "    ") + "Open on Click (not Hover)", null, () => SetCfg.SetBool("fan-click", !SetCfg.GetBool("fan-click", false))));
                list.Add(MenuEntry.Sep());
                string folderPath = it.Target;
                string curColor = FolderColor.Get(folderPath);
                foreach (var fc in FolderColor.Choices)
                {
                    string cname = fc.Key;
                    var me = MenuEntry.Item((curColor == cname ? "✓ " : "    ") + Zh.F("Folder Color: {0}", cname), null, () => { FolderColor.Set(folderPath, cname); RefreshIcons(); });
                    me.Dot = fc.Value;
                    list.Add(me);
                }
                list.Add(MenuEntry.Item("    Folder Color: Reset", null, () => { FolderColor.Set(folderPath, null); RefreshIcons(); }));
                list.Add(MenuEntry.Sep());
            }
            bool iconsHidden = DesktopIcons.Hidden;
            if (iconsHidden) list.Add(MenuEntry.Item("显示桌面图标", null, DesktopIcons.Show));
            else list.Add(MenuEntry.Item("隐藏桌面图标", null, DesktopIcons.Hide));
            list.Add(MenuEntry.Sep());
            list.Add(MenuEntry.Item(ShowDockOn ? "Hide Dock" : "Show Dock", null, () => SetDockVisible(!ShowDockOn)));
            list.Add(MenuEntry.Sep());
            list.Add(MenuEntry.Item("Add folder to Dock...", null, () => PromptAddFolder()));
            list.Add(MenuEntry.Item("Add app or file to Dock...", null, () => PromptAddApp()));
            list.Add(MenuEntry.Item("Add website to Dock...", null, () => PromptAddWebsite()));
            list.Add(MenuEntry.Sep());

            // The same frosted popup as the top bar's menus; it opens upward from the click, above the dock.
            Point screenAt = PointToScreen(at);
            MenuPopup menu = null;
            menu = new MenuPopup(list, screenAt, 0, () => { if (popup == menu) popup = null; });
            menu.launchpadGlass = true;
            Rectangle area = Screen.FromPoint(screenAt).Bounds;
            int pillTop = Top + (int)Math.Round(pillRect.Top);
            int clearTop = pillTop; // clear the hover title label (drawn 36px above the icon) with a gap
            if (it != null) clearTop = Math.Min(clearTop, Top + (int)Math.Round(it.Rect.Top) - 36);
            menu.Top = Math.Max(area.Top + 4, clearTop - menu.Height - 8);
            popup = menu;
            menu.Show();
        }

        // Screen-space-relative Y above the hover title label (top = Rect.Top - 36px) plus an 8px gap; shared by the folder fan and preview card.
        int CardAnchorY(Item it)
        {
            // Use the icon's fully magnified (and bounced) top, not its current one, so the card stays above the label
            // even if the icon is still growing when the card opens. Label top = icon top - 36px.
            double full = it.Rect.Bottom + it.BounceHeight - BasePx * Math.Max(1.0, MaxScale);
            double top = Math.Min(it.Rect.Top, full);
            return (int)Math.Round(top - Px(36)) - Px(8);
        }

        static void CloseItem(Item it)
        {
            if (it == null || it.Handles == null) return;
            foreach (IntPtr h in it.Handles.ToList())
            {
                try { Win32.PostMessage(h, WinUtil.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }
                catch { }
            }
        }

        // A "File Explorer" dock item, or any item whose windows belong to explorer.exe.
        // Force Close must never kill this shell: taskbar + desktop live in the same process.
        static bool IsExplorerItem(Item it)
        {
            if (it == null) return false;
            if (ShellOpen.IsExplorerTarget(it.Target)) return true;
            if (it.Handles != null)
            {
                foreach (IntPtr h in it.Handles)
                {
                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(h, out pid);
                    if (pid != 0 && string.Equals(Proc.Name(pid), "explorer", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        static void ForceCloseItem(Item it)
        {
            if (it == null) return;

            // 资源管理器只做 WM_CLOSE：关掉文件夹窗口，外壳进程本身留着。
            // 旧实现把三个 explorer.exe（含任务栏/桌面宿主）全部 Kill，黑屏就是这么来的。
            if (IsExplorerItem(it))
            {
                Program.Log("FORCECLOSE explorer protected: closing windows only");
                CloseItem(it);
                return;
            }

            var pids = new HashSet<uint>();

            if (it.Handles != null)
            {
                foreach (IntPtr h in it.Handles)
                {
                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(h, out pid);
                    if (pid != 0) pids.Add(pid);
                }
            }

            if (pids.Count == 0 && it.Kind == Kind.App && !string.IsNullOrEmpty(it.Target))
            {
                string exeName = Path.GetFileNameWithoutExtension(it.Target);
                foreach (uint pid in Proc.ByName(exeName))
                    if (!string.Equals(Proc.Name(pid), Brand.Slug, StringComparison.OrdinalIgnoreCase)) pids.Add(pid);
            }

            pids.Remove((uint)Process.GetCurrentProcess().Id); // force quit must never take the dock down with it
            Program.Log("FORCECLOSE " + it.Label + " pids=" + string.Join(",", pids));
            foreach (uint pid in pids)
            {
                // Adopt the same protected-process rule as the background-apps panel:
                // explorer / dwm / winlogon / csrss / shell hosts are never killed.
                string pname = Proc.Name(pid);
                if (ProtectedClose(pname))
                {
                    Program.Log("FORCECLOSE protected " + pname + " pid=" + pid + " skipped");
                    continue;
                }
                int err;
                if (!Proc.Kill(pid, out err)) Program.Log("FORCECLOSE denied pid=" + pid + " err=" + err);
            }
        }
        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            bool ok = e.Data.GetDataPresent(AppDragFormat) || e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText);
            e.Effect = ok ? DragDropEffects.Copy : DragDropEffects.None;
            UpdateDropTarget(e);
        }

        int ItemAtDrag(DragEventArgs e)
        {
            Point c = PointToClient(new Point(e.X, e.Y));
            int i = IndexAt(c.X, c.Y);
            return i >= 0 ? i : TrashLooseHit(c.X, c.Y);
        }

        // 1.6.30: the bin sits at the very end of the capsule with empty glass to its right; a file
        // let go just beside it was silently ignored, which read as "the bin will not take a file".
        // Anything to the right of the bin, at bin height, counts as the bin.
        int TrashLooseHit(int x, int y)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Kind != Kind.Trash) continue;
                RectangleF r = items[i].Rect;
                if (x >= r.Left - 24 && y >= r.Top - r.Height / 2 && y <= r.Bottom + r.Height / 2) return i;
            }
            return -1;
        }


        // Folders dropped on a dock icon are pinned (not opened with the app or moved into a folder icon); hold Shift/Ctrl to move/copy into a folder icon instead.
        static bool PinsFolders(string[] files, Item target, int keyState)
        {
            if (files == null || files.Length == 0) return false;
            foreach (string f in files) if (!Directory.Exists(f)) return false;
            if (target.Kind == Kind.Folder && (keyState & 12) != 0) return false;
            return true;
        }

        static DragDropEffects Pick(DragDropEffects allowed, params DragDropEffects[] prefer)
        {
            foreach (DragDropEffects p in prefer) if ((allowed & p) != 0) return p;
            return DragDropEffects.None;
        }

        // Which effect (cursor) the icon under a file drag offers; also tracks the highlight and the hover dwell.
        void UpdateDropTarget(DragEventArgs e)
        {
            int i = ItemAtDrag(e);
            string[] files = e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
            if (i != dropIndex) { dropIndex = i; dropSince = DateTime.UtcNow; }
            Item hot = null;
            if (files != null && i >= 0)
            {
                Item it = items[i];
                DragDropEffects eff = DragDropEffects.None;
                if (it.Kind == Kind.Trash) eff = Pick(e.AllowedEffect, DragDropEffects.Move, DragDropEffects.Copy);
                else if (PinsFolders(files, it, e.KeyState)) eff = Pick(e.AllowedEffect, DragDropEffects.Copy, DragDropEffects.Link, DragDropEffects.Move);
                else if (it.Kind == Kind.Folder) eff = DockDrop.Choose(files, Environment.ExpandEnvironmentVariables(it.Target), e.KeyState, e.AllowedEffect);
                else if (it.Kind == Kind.App && DockDrop.CanOpenWith(it.Target)) eff = Pick(e.AllowedEffect, DragDropEffects.Copy, DragDropEffects.Link, DragDropEffects.Move);
                else eff = Pick(e.AllowedEffect, DragDropEffects.Copy, DragDropEffects.Link, DragDropEffects.Move); // anything else just pins the file
                if (it.Kind != Kind.Trash && PinsFolders(files, it, e.KeyState)) e.Effect = eff;
                else if (it.Kind == Kind.Trash || it.Kind == Kind.Folder || it.Kind == Kind.App && DockDrop.CanOpenWith(it.Target))
                {
                    e.Effect = eff;
                    if (eff != DragDropEffects.None) hot = it;
                }
                else e.Effect = eff;
            }
            else if (files != null) e.Effect = Pick(e.AllowedEffect, DragDropEffects.Copy, DragDropEffects.Link, DragDropEffects.Move);
            if (hot != dropHot) { dropHot = hot; Redraw(); }
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);
            UpdateDropTarget(e);
        }

        protected override void OnDragLeave(EventArgs e)
        {
            base.OnDragLeave(e);
            // The cursor may be moving onto a window preview: that closes itself, so leave it alone.
            dropIndex = -1; dropSince = DateTime.MaxValue;
            if (dropHot != null) { dropHot = null; Redraw(); }
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            int di = ItemAtDrag(e);
            if (di < 0) di = dropIndex; // a drag that reported a leave mid-way still lands where it was hovering
            Item target = di >= 0 && di < items.Count ? items[di] : null;
            dropIndex = -1; dropSince = DateTime.MaxValue;
            if (dropHot != null) { dropHot = null; Redraw(); }

            string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (dropped != null && target != null)
            {
                if (target.Kind == Kind.Trash)
                {
                    // Deferred so the drag source (Explorer) isn't blocked while confirmation/progress UI shows.
                    BeginInvoke((Action)(() => { RecycleBin.Delete(dropped); RebuildItems(); }));
                    return;
                }
                if (target.Kind != Kind.Trash && PinsFolders(dropped, target, e.KeyState))
                {
                    foreach (string f in dropped) AddPath(f);
                    return;
                }
                if (target.Kind == Kind.Folder)
                {
                    string dest = Environment.ExpandEnvironmentVariables(target.Target);
                    DragDropEffects eff = DockDrop.Choose(dropped, dest, e.KeyState, e.AllowedEffect);
                    if (eff != DragDropEffects.None) DockDrop.Transfer((string[])dropped.Clone(), dest, eff, null);
                    return;
                }
                if (target.Kind == Kind.App && DockDrop.CanOpenWith(target.Target))
                {
                    string[] files = (string[])dropped.Clone();
                    Program.Mark = "Activate:closing-preview"; if (preview != null) preview.Close(); Program.Mark = "Activate:preview-closed";
                    if (DockDrop.OpenWith(target.Target, files) && target.Handles.Count == 0)
                    {
                        target.LaunchStart = DateTime.Now;
                        target.BounceVelocity = LaunchSpeed;
                        refreshTimer.Interval = 500;
                    }
                    return;
                }
            }

            // From Mission Control: "name\ntarget".
            string app = e.Data.GetData(AppDragFormat) as string;
            if (app != null)
            {
                string[] parts = app.Split('\n');
                if (parts.Length == 2) AddApp(parts[0], parts[1]);
                return;
            }

            if (dropped != null)
            {
                foreach (string f in dropped) AddPath(f);
                return;
            }
            string text = e.Data.GetData(DataFormats.UnicodeText) as string;
            if (text != null) AddWebsite(text);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ReleaseStripResources();
                Genie.Uninstall();
                WindowTheme.Uninstall();
                DockAnchor.Clear();
                ReleaseBottom();
                TaskbarControl.Restore();
                foreach(var it in items)it.ReleaseSizes();
                if(powerTile!=null){powerTile.Dispose();powerTile=null;}
                foreach (Bitmap b in iconCache.Values) b.Dispose();
                if (surface != null) surface.Dispose();
                if (lensStrip != null) lensStrip.Dispose();
                if (popup != null) popup.Close();
                vsync.Dispose();
                focusTimer.Dispose();
                layoutTimer.Dispose();
                animTimer.Dispose();
                refreshTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---------- icons ----------

    }
}
