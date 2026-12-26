using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace VineWidget
{
    static class Config
    {
        static readonly Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static bool loaded;

        // The dock and its integrated widgets always use the same profile.
        public static string DataDir { get { return VineDock.AppPaths.DataDir; } }
        public static string FilePath { get { return Path.Combine(DataDir, "widgets.txt"); } }
        public static string LogPath { get { return Path.Combine(DataDir, "widgets.log"); } }
        public static readonly string[] DefaultVisible =
        {
            "clock", "shelf-work", "shelf-docs", "calendar"
        };
        // 1.8.9: the system-actions card became the fixed strip inside the dock and 1.9.6 retired
        // its definition entirely, so "actions" is no longer a member of the desktop set. The
        // once-only migration below still scrubs it out of configs written by older builds.
        public static readonly string[] DefaultOrder =
        {
            "clock", "calendar", "shelf-work", "shelf-docs"
        };
        // One desktop-icon cell is the placement unit. A card may occupy 1–6 cells
        // horizontally and vertically; the compact default keeps the familiar two columns.
        public const int MaxUnits = 16;
        public const string ShelfWorkId = "shelf-work";
        public const string ShelfDocsId = "shelf-docs";
        // 1.6.13: the approved stock composition — clock, calendar and the actions card on
        // the left rail, the two shelves on the right. The calendar used to be missing here,
        // so a fresh install dropped it into the first free cell next to the clock.
        const string DefaultLayout = "clock:0,0,5,4;calendar:0,0,7,5;shelf-work:6,0,5,4;shelf-docs:6,4,5,4";
        // 1.9.13: the shipped baseline is the desk the user actually runs — one column of
        // four cards on the left edge, mist-night theme, pinned, 570-wide cards. Every value
        // below was read from the live widgets.txt, so "恢复默认" and a clean install both
        // produce this desk instead of the retired 3+2 two-rail one.
        // The column starts at BaselineX / BaselineTop on a 3840x2014 desktop; the order and
        // the card sizes below are what the user runs today.
        const float BaselineX = 33f;
        const float BaselineTop = 80f;
        // id, width,height (physical pixels at 150% on the baseline desktop)
        static readonly string[][] BaselineCards =
        {
            new string[] { "clock",      "570.0,361.0" },
            new string[] { "calendar",   "570.0,420.0" },
            new string[] { "shelf-docs", "570.0,375.0" },
            new string[] { "shelf-work", "570.0,420.0" }
        };

        // Places the baseline column on whatever desktop is running. The signed-off desktop
        // is 3840x2014, so a smaller screen scales the cards down; the cards are then stacked
        // one under the next from their real heights, because scaling the old y coordinates
        // alone left the stack overlapping as soon as a minimum card size kicked in.
        static void SeedBaselineCards(float factor, bool sizes, bool positions)
        {
            if (factor <= 0f) factor = 1f;
            int n = BaselineCards.Length;
            float[] w = new float[n];
            float[] h = new float[n];
            float top = Math.Max(8f, BaselineTop * factor);
            float gap = Math.Max(8f, 46f * factor);
            float total = gap * (n - 1);
            for (int i = 0; i < n; i++)
            {
                string[] size = BaselineCards[i][1].Split(',');
                w[i] = float.Parse(size[0], CultureInfo.InvariantCulture) * factor;
                h[i] = float.Parse(size[1], CultureInfo.InvariantCulture) * factor;
                total += h[i];
            }
            // A short work area gets one more uniform pass so the whole column stays visible;
            // the minimums below are what a real card cannot go under.
            Rectangle work = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            float avail = Math.Max(60f, work.Height - top - 8f);
            if (total > avail)
            {
                float k = avail / total;
                total = gap * (n - 1);
                for (int i = 0; i < n; i++)
                {
                    w[i] = Math.Max(MinWidthFor(BaselineCards[i][0]) * 0.7f, w[i] * k);
                    h[i] = Math.Max(140f, h[i] * k);
                    total += h[i];
                }
            }
            float y = top;
            for (int i = 0; i < n; i++)
            {
                string id = BaselineCards[i][0];
                if (positions)
                {
                    SetCardPosition(id, new Point((int)Math.Round(BaselineX * factor), (int)Math.Round(y)));
                    // 1.9.18: the pin now locks the card, so a reset must leave cards free to
                    // move. Pinning is a choice the user makes per card, never a default.
                    SetPinned(id, false);
                    map["card-park-" + id] = "0";
                }
                if (sizes) SetCardSize(id, new SizeF(w[i], h[i]));
                y += h[i] + gap;
            }
        }

        // The settings page buttons: "恢复默认大小" writes the signed-off sizes back and
        // "重置布局" writes the signed-off column, so neither falls back to the retired
        // grid calculation any more.
        public static void RestoreBaseline(bool sizes, bool positions)
        {
            // 1.0.0: the full layout reset restores the shipped widgets.txt byte-for-byte;
            // partial size-only adjustments keep the existing signed-off baseline column.
            if (sizes && positions) { RestoreBuiltin(); return; }
            Ensure();
            Batch(delegate {
                SeedBaselineCards(BaselineFactor(), sizes, positions);
                Save();
            });
        }

        // Writes the baked 1.0.0 widgets.txt verbatim and reloads the in-memory map so a
        // reset default is byte-identical to the signed-off user configuration.
        static void RestoreBuiltin()
        {
            Ensure();
            byte[] bytes = VineDock.BuiltinDefaults.FileBytes("widgets.txt");
            if (bytes == null || bytes.Length == 0) { ResetSettings(); return; }
            string text = Encoding.UTF8.GetString(bytes);
            var next = ParseFlatConfig(text);
            WriteAtomic(FilePath, text);
            map.Clear();
            foreach (var kv in next) map[kv.Key] = kv.Value;
            committed = new Dictionary<string, string>(map, map.Comparer);
            savePending = false;
            readBlocked = false;
        }

        // Column height and width of the baseline desk, used to pick the fit factor.
        public static float BaselineFactor()
        {
            Rectangle work = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            float h = work.Height / 2014f;
            float w = work.Width / 3840f;
            float f = Math.Min(h, w);
            return f > 1f ? 1f : Math.Max(0.45f, f);
        }

        // 1.9.14: 4K is the design canvas and 1.0. `card-pos-*` and `card-size-*` are stored
        // against it, and everything is multiplied by this factor on the way to the screen,
        // so 2K and 1K keep the 4K composition instead of clamping a 4K card into a corner.
        // The card painter already scales its whole block (title, type, body) by the ratio
        // between the card and its design size, so scaling the card is enough for the text
        // and the spacing to follow.
        public const float DesignWidth = 3840f;
        public const float DesignHeight = 2014f;

        public static float UiScale()
        {
            Rectangle work = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            float s = Math.Min(work.Width / DesignWidth, work.Height / DesignHeight);
            if (s <= 0f) return 1f;
            return s;
        }

        // Design pixels from a screen point. Dragging and resizing both come back through here,
        // so a layout arranged on one monitor restores the same composition on another. The
        // stored value stays an absolute screen coordinate (not relative to the work area), so
        // 4K — where UiScale() is 1 — round-trips a card to the exact pixel it was on.
        public static void StorePosition(string id, Point screen)
        {
            float ui = UiScale();
            if (ui <= 0f) ui = 1f;
            SetCardPosition(id, new Point(
                (int)Math.Round(screen.X / ui),
                (int)Math.Round(screen.Y / ui)));
        }

        static readonly Stack<Dictionary<string,string>> history = new Stack<Dictionary<string,string>>();
        static Dictionary<string,string> editStart;
        internal static bool EditingLayout { get { return editStart!=null; } }
        internal static bool CanUndo { get { return !EditingLayout && history.Count>0; } }
        internal static void BeginLayoutEdit()
        {
            if(!EditingLayout)editStart=CaptureLayout();
        }
        internal static void EndLayoutEdit(bool accept)
        {
            if(!EditingLayout)return;
            var before=editStart;
            editStart=null;
            if(accept){PushLayout(before);Save();}
            else ApplyLayout(before);
        }

        // A card drag is a preview while editing. Other preferences still save normally.
        static void OverlayLayout(Dictionary<string,string> target,Dictionary<string,string> values)
        {
            if(values==null)return;
            foreach(var pair in values)
                if(string.IsNullOrEmpty(pair.Value))target.Remove(pair.Key);
                else target[pair.Key]=pair.Value;
        }
        static Dictionary<string,string> CaptureLayout()
        {
            Ensure();
            var snapshot=new Dictionary<string,string>();
            foreach(var card in Catalog.All)
                foreach(string prefix in new[]{"card-pos-","card-size-","card-park-","card-pin-"}) {
                    string key=prefix+card.Id;
                    snapshot[key]=Get(key,"");
                }
            snapshot["free-layout"]=Get("free-layout","1");
            return snapshot;
        }
        internal static void RememberLayout()
        {
            if(!EditingLayout)PushLayout(CaptureLayout());
        }
        static void PushLayout(Dictionary<string,string> snapshot)
        {
            if(history.Count>=20) {
                var recent=history.ToArray();
                history.Clear();
                for(int i=18;i>=0;i--) history.Push(recent[i]);
            }
            history.Push(snapshot);
        }
        internal static void UndoLayout()
        {
            if(!CanUndo) return;
            ApplyLayout(history.Pop());
        }
        static void ApplyLayout(Dictionary<string,string> snapshot)
        {
            Batch(delegate {
                foreach(var p in snapshot) { if(p.Value=="") RemoveKey(p.Key); else Set(p.Key,p.Value); }
                Save();
            });
        }
        // Layout slots contain geometry and locks only. Do not silently enable a network card.
        static string Slot(int slot)
        {
            if(slot<0 || slot>2) throw new ArgumentOutOfRangeException("slot");
            return "layout-slot-"+slot+"-";
        }
        internal static bool HasLayout(int slot) { return Get(Slot(slot)+"free-layout","")!=""; }
        internal static void SaveLayout(int slot)
        {
            string prefix=Slot(slot);
            var values=CaptureLayout();
            Batch(delegate {
                foreach(var kv in values) {
                    if(kv.Value=="") RemoveKey(prefix+kv.Key);
                    else Set(prefix+kv.Key,kv.Value);
                }
            });
        }
        internal static void LoadLayout(int slot)
        {
            if(!HasLayout(slot)) return;
            string prefix=Slot(slot);
            var next=new Dictionary<string,string>();
            foreach(var key in CaptureLayout().Keys) next[key]=Get(prefix+key,"");
            RememberLayout();
            ApplyLayout(next);
        }
        internal static void PinVisible(bool value)
        {
            RememberLayout();
            Batch(delegate { foreach(string id in VisibleIds()) SetPinned(id,value); });
        }
        public static void StoreDrop(string id, Point screen, bool parked)
        {
            Ensure();
            Batch(delegate {
                Set("card-park-" + id, parked ? "1" : "0");
                FreeLayout = true;
                StorePosition(id, screen);
            });
        }

        public static void StoreSize(string id, int screenW, int screenH, float scale)
        {
            float ui = UiScale();
            if (ui <= 0f) ui = 1f;
            float k = scale <= 0.01f ? 1f : scale;
            SetCardSize(id, new SizeF(screenW / (k * ui), screenH / (k * ui)));
        }

        public struct WidgetPlacement
        {
            public int Col;
            public int Row;
            public int Cols;
            public int Rows;

            public WidgetPlacement(int col, int row, int cols, int rows)
            {
                Col = col; Row = row; Cols = cols; Rows = rows;
            }
        }

        internal static bool SavePending { get { return savePending; } }
        static bool batching, batchChanged, readBlocked, savePending, warned;
        static Dictionary<string,string> committed = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

        // Keep the last disk snapshot separate from edits made while the file is busy.
        // On retry only locally changed keys take precedence over a newer disk version.
        static void MergePending(Dictionary<string,string> edited, Dictionary<string,string> previous)
        {
            string old;
            foreach (var pair in edited)
                if (!previous.TryGetValue(pair.Key, out old) || old != pair.Value)
                    map[pair.Key] = pair.Value;
            foreach (string key in previous.Keys)
                if (!edited.ContainsKey(key)) map.Remove(key);
        }

        internal static string TakeSaveNotice()
        {
            if (savePending == warned) return null;
            warned = savePending;
            return warned ? "小组件更改尚未保存，将自动重试。请暂勿退出。" : "小组件更改已保存";
        }

        static void Batch(Action edit)
        {
            if (batching) { edit(); return; }
            batchChanged = false;
            batching = true;
            try { edit(); }
            finally { batching = false; }
            if (batchChanged) Save();
        }
        internal static bool RetryLoad()
        {
            if (!readBlocked && !savePending) return false;
            Load();
            return !readBlocked && !savePending;
        }

        public static void Load()
        {
            string text;
            try
            {
                Directory.CreateDirectory(DataDir);
                text = VineDock.ConfigFile.ReadWidgets(FilePath);
            }
            catch (Exception ex)
            {
                // Preserve the last known layout and never save defaults over a locked file.
                if (!readBlocked) Log("Load config deferred: " + ex.Message);
                readBlocked = true;
                loaded = true;
                return;
            }
            readBlocked = false;
            var preview=EditingLayout?CaptureLayout():null;
            var previous = committed;
            var edited = savePending ? new Dictionary<string,string>(map, map.Comparer) : null;
            map.Clear();
            using (var reader = new StringReader(text ?? ""))
            {
                string raw;
                while ((raw = reader.ReadLine()) != null)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int split = line.IndexOf('=');
                    if (split <= 0) continue;
                    map[line.Substring(0, split).Trim()] = line.Substring(split + 1).Trim();
                }
            }
            loaded = true;
            committed = new Dictionary<string,string>(map, map.Comparer);
            if (edited != null) MergePending(edited, previous);
            OverlayLayout(map,preview);
            Batch(delegate {
                Migrate(text != null);
                if (edited != null) Save();
            });
        }

        static void Migrate(bool existed)
        {
            if (!map.ContainsKey("layout-default"))
            {
                // 1.3.96: the requested defaults are 100% size and 100% opacity. Migrate the
                // old 1.20 / 0.96 pair once, without touching a value the user changed later.
                string scaleValue, opacityValue;
                if (!map.TryGetValue("scale", out scaleValue) || scaleValue == "1.20") map["scale"] = "1.00";
                if (!map.TryGetValue("opacity", out opacityValue) || opacityValue == "0.96") map["opacity"] = "1.00";
                map["layout-default"] = "100";
                Save();
            }
            if (!map.ContainsKey("layout"))
            {
                map["layout"] = DefaultLayout;
                Save();
            }
            // 1.9.13: a clean install starts on the signed-off column at the sizes the four
            // cards are actually run at. Only a config file that did not exist yet is
            // touched — an upgraded install keeps every size the user dragged themselves.
            if (!existed)
            {
                SeedBaselineCards(BaselineFactor(), true, true);
                Save();
            }
            // A missing visible key is first-run state. An existing but empty value is a real
            // user choice ("all widgets off") and must not be turned back into the defaults.
            if (!map.ContainsKey("visible"))
            {
                map["visible"] = string.Join(",", DefaultVisible);
                Save();
            }
            // 1.3.116: the two former standalone shelf windows become real widget cards.
            // Add them once to existing configs, preserving every other visible/order/layout
            // value the user has already arranged.
            if (!map.ContainsKey("shelf-widgets-migrated"))
            {
                HashSet<string> visible = VisibleIds();
                if (visible.Count > 0)
                {
                    visible.Add(ShelfWorkId);
                    visible.Add(ShelfDocsId);
                }
                List<string> ordered = new List<string>();
                for (int i = 0; i < Catalog.All.Length; i++)
                    if (visible.Contains(Catalog.All[i].Id)) ordered.Add(Catalog.All[i].Id);
                map["visible"] = string.Join(",", ordered.ToArray());
                map["order"] = string.Join(",", OrderIds().ToArray());

                string layout = Get("layout", DefaultLayout);
                if (layout.IndexOf(ShelfWorkId + ":", StringComparison.OrdinalIgnoreCase) < 0)
                    layout += ";" + ShelfWorkId + ":30,0,5,4";
                if (layout.IndexOf(ShelfDocsId + ":", StringComparison.OrdinalIgnoreCase) < 0)
                    layout += ";" + ShelfDocsId + ":30,4,5,4";
                map["layout"] = layout;
                map["shelf-widgets-migrated"] = "1";
                Save();
            }
            // Keep the old right-side anchor on the first 1.3.116 run. Marker 3 also catches
            // configs written by the first preview build, which already had marker 2 but
            // still stored the old 20-column position.
            if (Get("shelf-widgets-migrated", "") != "3")
            {
                string layout = Get("layout", DefaultLayout);
                layout = layout.Replace(ShelfWorkId + ":20,", ShelfWorkId + ":30,");
                layout = layout.Replace(ShelfDocsId + ":20,", ShelfDocsId + ":30,");
                map["layout"] = layout;
                map["shelf-widgets-migrated"] = "3";
                Save();
            }
            // 1.4.29: retire the hourly-weather, seven-day-forecast and system-monitor
            // cards. Strip their ids from existing visible/order lists so the settings
            // count and arrangement stay accurate; unused card-pos/layout entries are
            // ignored by the board because their catalog definitions are gone.
            if (Get("info-widgets-removed", "") != "1")
            {
                RemoveIdsFromList("visible", "weather", "forecast", "system");
                RemoveIdsFromList("order", "weather", "forecast", "system");
                map["info-widgets-removed"] = "1";
                Save();
            }
            // 1.8.9: the system-actions card became the fixed strip inside the dock. Drop it from
            // saved visibility once, so an upgraded desktop does not keep a duplicate floating card.
            if (Get("actions-moved-to-dock", "") != "1")
            {
                RemoveIdsFromList("visible", "actions");
                map["actions-moved-to-dock"] = "1";
                Save();
            }
            // 1.9.7: the card definition itself is gone, so its bookkeeping keys are dead weight.
            // Strip the id out of order/layout and drop every per-card key that belonged to it;
            // otherwise the settings page and the board keep reading a card that no longer exists.
            if (Get("actions-retired", "") != "1")
            {
                RemoveIdsFromList("order", "actions");
                string layout = Get("layout", "");
                if (layout.IndexOf("actions:", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    List<string> kept = new List<string>();
                    string[] parts = layout.Split(';');
                    for (int i = 0; i < parts.Length; i++)
                    {
                        string part = parts[i].Trim();
                        if (part.Length == 0) continue;
                        if (part.StartsWith("actions:", StringComparison.OrdinalIgnoreCase)) continue;
                        kept.Add(part);
                    }
                    layout = string.Join(";", kept.ToArray());
                    map["layout"] = layout;
                }
                RemoveKey("card-pos-actions");
                RemoveKey("card-size-actions");
                RemoveKey("card-pin-actions");
                RemoveKey("card-park-actions");
                RemoveKey("actions-4-rows");
                map["actions-retired"] = "1";
                Save();
            }
            // 1.4.49: the clock returns as a real card with switchable faces. Add it once
            // to existing non-empty desktops; an intentional all-off configuration stays
            // all-off, and the settings page can still switch it on later.
            if (Get("clock-widget-migrated", "") != "1")
            {
                // Keep existing selections intact. Network cards require an explicit choice.
                map["github-hot-migrated"] = "1";
                Save();
            }
        }

        static void RemoveIdsFromList(string key, params string[] ids)
        {
            string raw;
            if (!map.TryGetValue(key, out raw) || string.IsNullOrEmpty(raw)) return;
            List<string> kept = new List<string>();
            string[] parts = raw.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string id = parts[i].Trim();
                bool drop = false;
                for (int j = 0; j < ids.Length; j++)
                {
                    if (string.Equals(id, ids[j], StringComparison.OrdinalIgnoreCase))
                    {
                        drop = true;
                        break;
                    }
                }
                if (!drop && id.Length > 0) kept.Add(id);
            }
            map[key] = string.Join(",", kept.ToArray());
        }

        static void Ensure()
        {
            if (!loaded) Load();
        }

        public static string Get(string key, string fallback)
        {
            Ensure();
            string value;
            if (map.TryGetValue(key, out value) && value != null && value.Length > 0) return value;
            return fallback;
        }

        public static void Set(string key, string value)
        {
            Ensure();
            map[key] = value == null ? "" : value;
            Save();
        }

        // Drops a key entirely instead of blanking it: a retired card must not leave "key="
        // lines behind in a config the user may open by hand.
        static void RemoveKey(string key)
        {
            Ensure();
            if (map.Remove(key)) Save();
        }

        public static bool GetBool(string key, bool fallback)        {
            string value = Get(key, fallback ? "1" : "0").Trim();
            return value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "on", StringComparison.OrdinalIgnoreCase);
        }

        // Once the user drags a widget by hand, saved grid coordinates are authoritative:
        // a card may sit on any cell, including on top of another card. Fresh layouts keep
        // the automatic free-cell search so newly added widgets do not pile up at 0,0.
        public static bool FreeLayout
        {
            // Hand placement is the default: card-pos-* is written on every drag, so a
            // restart or an update has to restore the desktop the user left behind instead
            // of re-flowing every card onto the grid.
            get { return GetBool("free-layout", true); }
            set { Set("free-layout", value ? "1" : "0"); }
        }

        // 1.4.1: each card is its own native layered window. The old single board
        // remains as the layout controller so existing grid coordinates keep working.
        public static bool IndependentCards
        {
            get { return GetBool("independent-cards", true); }
            set { Set("independent-cards", value ? "1" : "0"); }
        }

        public static Point CardPosition(string id, Point fallback)
        {
            string raw = Get("card-pos-" + id, "");
            if (!string.IsNullOrEmpty(raw))
            {
                string[] parts = raw.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                int x, y;
                if (parts.Length == 2 && int.TryParse(parts[0], out x) && int.TryParse(parts[1], out y))
                    return new Point(x, y);
            }
            return fallback;
        }

        public static void SetCardPosition(string id, Point value)
        {
            Set("card-pos-" + id, value.X.ToString(CultureInfo.InvariantCulture) + "," +
                value.Y.ToString(CultureInfo.InvariantCulture));
        }

        public static bool Pinned(string id)
        {
            return GetBool("card-pin-" + id, false);
        }

        public static void SetPinned(string id, bool value)
        {
            Set("card-pin-" + id, value ? "1" : "0");
        }

        // Logical (DIP) size of an independently placed card. The board converts it to
        // physical pixels with the monitor DPI, so a resized card keeps its apparent
        // size when Windows scaling changes.
        public static SizeF CardSize(string id, SizeF fallback)
        {
            string raw = Get("card-size-" + id, "");
            if (!string.IsNullOrEmpty(raw))
            {
                string[] parts = raw.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                float w, h;
                if (parts.Length == 2 &&
                    float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out w) &&
                    float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out h))
                {
                    return new SizeF(Clamp(w, MinWidthFor(id), MaxCardW), Clamp(h, MinHeightFor(id), MaxCardH));
                }
            }
            return fallback;
        }

        public static void SetCardSize(string id, SizeF value)
        {
            Set("card-size-" + id,
                Clamp(value.Width, MinWidthFor(id), MaxCardW).ToString("0.0", CultureInfo.InvariantCulture) + "," +
                Clamp(value.Height, MinHeightFor(id), MaxCardH).ToString("0.0", CultureInfo.InvariantCulture));
        }

        static float MinWidthFor(string id)
        {
            // A clock has no text block to protect; letting it shrink keeps the dial
            // useful on small desktops instead of forcing a 300-DIP slab.
            return string.Equals(id, "clock", StringComparison.OrdinalIgnoreCase) ? 300f : MinCardW;
        }

        static float MinHeightFor(string id)
        {
            return string.Equals(id, "clock", StringComparison.OrdinalIgnoreCase) ? 150f : MinCardH;
        }

        public const float MinCardW = 300f;
        public const float MinCardH = 280f;
        public const float MaxCardW = 1200f;
        public const float MaxCardH = 900f;

        public static float GetFloat(string key, float fallback)
        {
            float value;
            if (float.TryParse(Get(key, fallback.ToString("0.00", CultureInfo.InvariantCulture)),
                NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return value;
            return fallback;
        }

        public static string Theme
        {
            get { return Get("theme", "mist-night"); }
        }

        public static string Corner
        {
            get
            {
                string corner = Get("corner", "tl").ToLowerInvariant();
                if (corner != "tl" && corner != "tr" && corner != "bl" && corner != "br") return "tl";
                return corner;
            }
        }

        public const float MaxScale = 2.00f;

        public static float Scale
        {
            get { return Clamp(GetFloat("scale", 1.00f), 0.70f, MaxScale); }
        }

        public static float Opacity
        {
            get { return Clamp(GetFloat("opacity", 1.00f), 0.65f, 1.00f); }
        }

        // Header glyph on each desktop card. Applies to every widget at once so the
        // three cards keep a consistent rhythm.
        public static bool ShowWidgetIcons
        {
            get { return GetBool("show-widget-icons", true); }
        }

        public static void SetShowWidgetIcons(bool value)
        {
            Set("show-widget-icons", value ? "1" : "0");
        }

        public static bool ShowWidgetMeta
        {
            get { return GetBool("show-widget-meta", true); }
        }

        public static void SetShowWidgetMeta(bool value)
        {
            Set("show-widget-meta", value ? "1" : "0");
        }

        // 1.0.1: rows per page for both shelf cards. The card height is capped to this
        // many rows and the overflow is reachable from the vertical pager on the right.
        public const int MinShelfPageRows = 3;
        public const int MaxShelfPageRows = 15;
        public const int DefaultShelfPageRows = 7;

        public static int ShelfPageRows
        {
            get
            {
                int rows;
                if (!int.TryParse(Get("shelf-page-rows", "").Trim(), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out rows))
                    return DefaultShelfPageRows;
                return Math.Max(MinShelfPageRows, Math.Min(MaxShelfPageRows, rows));
            }
        }

        public static void SetShelfPageRows(int rows)
        {
            rows = Math.Max(MinShelfPageRows, Math.Min(MaxShelfPageRows, rows));
            Set("shelf-page-rows", rows.ToString(CultureInfo.InvariantCulture));
        }

        // Corner radius is fixed by the design system: widgets all share one 18px radius.
        public static float CardRadius
        {
            get { return 18f; }
        }

        // The clock is a single mechanical flip face, 24-hour, local time. There is no
        // style or timezone switch any more; the face reads nothing from config.
        public static bool ClockSeconds
        {
            get { return GetBool("clock-seconds", true); }
        }

        public static bool ClockDate
        {
            get { return GetBool("clock-date", true); }
        }

        public static string GithubRank
        {
            get
            {
                string value = Get("github-rank", "top").Trim().ToLowerInvariant();
                return value == "new" ? "new" : "top";
            }
            set
            {
                string normalized = string.Equals(value, "new", StringComparison.OrdinalIgnoreCase) ? "new" : "top";
                Set("github-rank", normalized);
            }
        }

        public static bool Startup
        {
            get { return GetBool("startup", false); }
        }

        public static DateTime ShutdownAt
        {
            get
            {
                DateTime value;
                if (DateTime.TryParse(Get("shutdown-at", ""), CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out value)) return value;
                return DateTime.MinValue;
            }
        }

        public static void SetShutdownAt(DateTime value)
        {
            Set("shutdown-at", value == DateTime.MinValue ? "" :
                value.ToString("o", CultureInfo.InvariantCulture));
        }

        // 1.9.17: the board-wide "board-off" switch is gone. It was the only thing that could hide
        // every card at once, and that is exactly what made the 「桌面收纳」tile light up the
        // 「小组件」tile: showing the shelves had to un-hide the board, which brought the clock and
        // the calendar back too. Each card owns its own visible flag now, and the two Control
        // Center tiles edit disjoint card sets, so nothing has to be coordinated here.
        // An old widgets.txt may still carry a board-off line; it is simply not read any more.

        public static HashSet<string> VisibleIds()
        {
            Ensure();
            HashSet<string> result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string raw;
            if (!map.TryGetValue("visible", out raw))
            {
                // No visible key at all: a fresh or pre-visible-field config. Use the default
                // four cards once; Load() persists this key immediately.
                for (int i = 0; i < DefaultVisible.Length; i++) result.Add(DefaultVisible[i]);
                return result;
            }
            // The key exists with an empty value: the user deliberately switched every card
            // off. Keep the set empty instead of re-opening the four default widgets.
            if (string.IsNullOrEmpty(raw) || raw.Trim().Length == 0) return result;
            string[] parts = raw.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string id = parts[i].Trim();
                if (id.Length > 0) result.Add(id);
            }
            return result;
        }


        // Visible cards in draw order. The master switch, the tray item and every single-card
        // toggle work on this one list, so a card can never be "visible" while the board is
        // told it is off -- that split let one card's toggle rebuild the board and bring the
        // other cards back.
        public static List<string> VisibleList()
        {
            HashSet<string> set = VisibleIds();
            List<string> order = OrderIds();
            List<string> result = new List<string>();
            for (int i = 0; i < order.Count; i++)
                if (set.Contains(order[i])) result.Add(order[i]);
            return result;
        }

        // Replaces the whole visible set in one write. A non-empty previous set is remembered
        // under "visible-prev", which is what the master switch restores.
        public static void SetVisibleAll(List<string> ids)
        {
            Ensure();
            List<string> current = VisibleList();
            if (current.Count > 0) map["visible-prev"] = string.Join(",", current.ToArray());
            HashSet<string> want = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ids != null)
                for (int i = 0; i < ids.Count; i++)
                    if (!string.IsNullOrEmpty(ids[i])) want.Add(ids[i]);
            List<string> ordered = new List<string>();
            for (int i = 0; i < Catalog.All.Length; i++)
                if (want.Contains(Catalog.All[i].Id)) ordered.Add(Catalog.All[i].Id);
            map["visible"] = string.Join(",", ordered.ToArray());
            Save();
        }


        // Which of the two shelf cards were on screen when the "桌面收纳" tile was switched off.
        // Switching it back on restores exactly these, so a card the user had hidden stays hidden.
        public static string ShelfStash()
        {
            Ensure();
            return Get("shelf-stash", "");
        }

        public static void SetShelfStash(string value)
        {
            Ensure();
            map["shelf-stash"] = value ?? "";
            Save();
        }

        public static void SetVisible(string id, bool visible)
        {
            Ensure();
            HashSet<string> ids = VisibleIds();
            if (visible) ids.Add(id);
            else ids.Remove(id);
            List<string> ordered = new List<string>();
            for (int i = 0; i < Catalog.All.Length; i++)
            {
                if (ids.Contains(Catalog.All[i].Id)) ordered.Add(Catalog.All[i].Id);
            }
            map["visible"] = string.Join(",", ordered.ToArray());
            Save();
        }

        // Full widget order, including hidden cards. Dragging a card on the desktop swaps two
        // entries here, so cards never overlap and the change survives a restart.
        public static List<string> OrderIds()
        {
            Ensure();
            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string raw;
            if (map.TryGetValue("order", out raw) && !string.IsNullOrEmpty(raw))
            {
                string[] parts = raw.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    string id = parts[i].Trim();
                    if (id.Length == 0 || seen.Contains(id) || Catalog.ById(id) == null) continue;
                    seen.Add(id);
                    result.Add(id);
                }
            }
            for (int i = 0; i < DefaultOrder.Length; i++)
            {
                if (!seen.Contains(DefaultOrder[i])) { seen.Add(DefaultOrder[i]); result.Add(DefaultOrder[i]); }
            }
            for (int i = 0; i < Catalog.All.Length; i++)
            {
                if (!seen.Contains(Catalog.All[i].Id)) { seen.Add(Catalog.All[i].Id); result.Add(Catalog.All[i].Id); }
            }
            return result;
        }

        public static void SetOrder(List<string> ids)
        {
            Ensure();
            if (ids == null) return;
            map["order"] = string.Join(",", ids.ToArray());
            Save();
        }

        public static WidgetPlacement Placement(string id)
        {
            Ensure();
            Dictionary<string, WidgetPlacement> all = ParseLayout(Get("layout", DefaultLayout));
            WidgetPlacement p;
            if (all.TryGetValue(id, out p)) return p;
            return DefaultPlacement(id);
        }

        public static void SetPlacement(string id, WidgetPlacement p)
        {
            Ensure();
            Dictionary<string, WidgetPlacement> all = ParseLayout(Get("layout", DefaultLayout));
            p.Cols = Math.Max(1, Math.Min(MaxUnits, p.Cols));
            p.Rows = Math.Max(1, Math.Min(MaxUnits, p.Rows));
            p.Col = Math.Max(0, p.Col);
            p.Row = Math.Max(0, p.Row);
            all[id] = p;
            map["layout"] = JoinLayout(all);
            Save();
        }

        public static WidgetPlacement DefaultPlacement(string id)
        {
            Dictionary<string, WidgetPlacement> all = ParseLayout(DefaultLayout);
            WidgetPlacement p;
            if (all.TryGetValue(id, out p)) return p;
            // New catalogue cards keep their designed aspect ratio instead of all
            // collapsing into a 4x2 slot. This is what lets the calculator, todo and
            // photo cards use their natural height when first added.
            WidgetDef def = Catalog.ById(id);
            if (def != null)
            {
                int cols = (int)Math.Ceiling((def.Width + 14f) / 72f);
                int rows = (int)Math.Ceiling((def.Height + 14f) / 78f);
                return new WidgetPlacement(0, 0,
                    Math.Max(1, Math.Min(MaxUnits, cols)),
                    Math.Max(1, Math.Min(MaxUnits, rows)));
            }
            return new WidgetPlacement(0, 0, 4, 2);
        }

        static Dictionary<string, WidgetPlacement> ParseLayout(string raw)
        {
            Dictionary<string, WidgetPlacement> result =
                new Dictionary<string, WidgetPlacement>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(raw)) return result;
            string[] records = raw.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < records.Length; i++)
            {
                string record = records[i].Trim();
                int colon = record.IndexOf(':');
                if (colon <= 0) continue;
                string id = record.Substring(0, colon).Trim();
                string[] values = record.Substring(colon + 1).Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                int col, row, cols, rows;
                if (values.Length != 4) continue;
                if (!int.TryParse(values[0], out col)) continue;
                if (!int.TryParse(values[1], out row)) continue;
                if (!int.TryParse(values[2], out cols)) continue;
                if (!int.TryParse(values[3], out rows)) continue;
                result[id] = new WidgetPlacement(col, row,
                    Math.Max(1, Math.Min(MaxUnits, cols)), Math.Max(1, Math.Min(MaxUnits, rows)));
            }
            return result;
        }

        static string JoinLayout(Dictionary<string, WidgetPlacement> all)
        {
            List<string> parts = new List<string>();
            for (int i = 0; i < Catalog.All.Length; i++)
            {
                string id = Catalog.All[i].Id;
                WidgetPlacement p;
                if (!all.TryGetValue(id, out p)) p = DefaultPlacement(id);
                parts.Add(id + ":" + p.Col.ToString(CultureInfo.InvariantCulture) + "," +
                    p.Row.ToString(CultureInfo.InvariantCulture) + "," +
                    p.Cols.ToString(CultureInfo.InvariantCulture) + "," +
                    p.Rows.ToString(CultureInfo.InvariantCulture));
            }
            return string.Join(";", parts.ToArray());
        }

        public static void SetScale(float value)
        {
            Set("scale", Clamp(value, 0.70f, MaxScale).ToString("0.00", CultureInfo.InvariantCulture));
        }

        public static void SetOpacity(float value)
        {
            Set("opacity", Clamp(value, 0.65f, 1.00f).ToString("0.00", CultureInfo.InvariantCulture));
        }

        public static void SetTheme(string id)
        {
            Set("theme", id);
        }


        public static void Reset()
        {
            Ensure();
            RestoreBuiltin();
        }

        static void ResetSettings()
        {
            map.Clear();
            // 1.9.13: the defaults are the user's signed-off desk, not the retired stock one.
            map["theme"] = "mist-night";
            map["corner"] = "tl";
            map["scale"] = "1.00";
            map["opacity"] = "1.00";
            map["card-radius"] = "18";
            map["clock-style"] = "flip";
            map["clock-24h"] = "1";
            map["clock-seconds"] = "1";
            map["clock-date"] = "1";
            map["clock-zone"] = "local";
            map["clock-flip-only"] = "1";
            map["visible"] = string.Join(",", DefaultVisible);
            map["order"] = string.Join(",", DefaultOrder);
            map["shelf-stash"] = ShelfWorkId + "," + ShelfDocsId;
            map["startup"] = "0";
            map["shutdown-at"] = "";
            map["layout-default"] = "100";
            map["layout"] = DefaultLayout;
            map["layout-base"] = "";
            map["shelf-widgets-migrated"] = "3";
            map["clock-widget-migrated"] = "1";
            map["github-hot-migrated"] = "1";
            map["info-widgets-migrated"] = "1";
            map["info-widgets-removed"] = "1";
            map["actions-moved-to-dock"] = "1";
            map["actions-retired"] = "1";
            map["independent-cards"] = "1";
            map["free-layout"] = "1";
            map["shelf-page-rows"] = DefaultShelfPageRows.ToString(CultureInfo.InvariantCulture);
            map["shelf-fold-1-0"] = "0";
            map["widgets-metrics"] = "";
            SeedBaselineCards(BaselineFactor(), true, true);
            Save();
        }

        internal static void WriteAtomic(string target,string value)
        {
            VineDock.ConfigFile.SaveWidgets(target, value);
        }

        static Dictionary<string,string> ParseFlatConfig(string text)
        {
            var result = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(text)) return result;
            using (var reader = new StringReader(text))
            {
                string raw;
                while ((raw = reader.ReadLine()) != null)
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int split = line.IndexOf('=');
                    if (split <= 0) continue;
                    result[line.Substring(0, split).Trim()] = line.Substring(split + 1).Trim();
                }
            }
            return result;
        }

        static string BuildConfigText(Dictionary<string,string> values)
        {
            string[] keys = { "theme", "corner", "scale", "opacity", "card-radius", "clock-style", "clock-24h", "clock-seconds", "clock-date", "clock-zone", "clock-flip-only", "show-widget-icons", "show-widget-meta", "shelf-page-rows", "visible", "visible-prev", "order", "shelf-stash", "startup", "shutdown-at", "layout-default", "layout", "layout-base", "shelf-widgets-migrated", "info-widgets-migrated", "info-widgets-removed", "actions-moved-to-dock", "actions-retired", "clock-widget-migrated", "github-hot-migrated", "github-rank", "independent-cards", "free-layout", "widgets-metrics" };
            List<string> allKeys = new List<string>(keys);
            foreach (string key in values.Keys)
            {
                if ((key.StartsWith("layout-slot-", StringComparison.OrdinalIgnoreCase) ||
                     key.StartsWith("card-pos-", StringComparison.OrdinalIgnoreCase) ||
                     key.StartsWith("card-size-", StringComparison.OrdinalIgnoreCase) ||
                     key.StartsWith("shelf-fold-", StringComparison.OrdinalIgnoreCase) ||
                     key.StartsWith("card-park-", StringComparison.OrdinalIgnoreCase) ||
                     key.StartsWith("card-pin-", StringComparison.OrdinalIgnoreCase)) &&
                    !allKeys.Contains(key))
                    allKeys.Add(key);
            }
            List<string> lines = new List<string>();
            lines.Add("# VineWidget configuration");
            for (int i = 0; i < allKeys.Count; i++)
            {
                string key = allKeys[i];
                string value;
                if (!values.TryGetValue(key, out value) || value == null || value.Length == 0)
                {
                    if (key == "visible" && values.ContainsKey("visible")) value = "";
                    // 板子在的时候就别往文件里写一行空开关，读的人只会以为坏了。
                    else if (key == "shelf-stash" || key == "visible-prev") continue;
                    else if (key == "show-widget-icons" || key == "show-widget-meta") value = "1";
                    else if (key == "shelf-page-rows") value = DefaultShelfPageRows.ToString(CultureInfo.InvariantCulture);
                    else if (key == "theme") value = "mist-night";
                    else if (key == "corner") value = "tl";
                    else if (key == "scale") value = "1.00";
                    else if (key == "opacity") value = "1.00";
                    else if (key == "card-radius") value = "18";
                    else if (key == "clock-style") value = "flip";
                    else if (key == "clock-24h") value = "1";
                    else if (key == "clock-seconds") value = "1";
                    else if (key == "clock-date") value = "1";
                    else if (key == "clock-zone") value = "local";
                    else if (key == "visible") value = string.Join(",", DefaultVisible);
                    else if (key == "order") value = string.Join(",", DefaultOrder);
                    else if (key == "layout-default") value = "100";
                    else if (key == "layout") value = DefaultLayout;
                    else if (key == "startup") value = "0";
                    else if (key == "independent-cards") value = "1";
                    else value = "";
                }
                lines.Add(key + "=" + value);
            }
            // Keep settings written by newer or older builds even when this build
            // does not know them. Unknown keys are never executed or reinterpreted.
            var extras = new List<string>();
            var known = new HashSet<string>(allKeys, StringComparer.OrdinalIgnoreCase);
            foreach (string key in values.Keys)
            {
                if (known.Contains(key)) continue;
                string clean = key.Trim();
                if (clean.Length == 0 || clean.IndexOfAny(new[] { '\r', '\n', '=', '\0' }) >= 0) continue;
                extras.Add(clean);
            }
            extras.Sort(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < extras.Count; i++)
            {
                string key = extras[i];
                string value;
                if (!values.TryGetValue(key, out value) || value == null) continue;
                if (value.IndexOfAny(new[] { '\r', '\n', '\0', '\uFFFD' }) >= 0) continue;
                lines.Add(key + "=" + value);
            }
            return string.Join("\r\n", lines.ToArray()) + "\r\n";
        }

        public static void Save()
        {
            if (batching) { batchChanged = true; return; }
            if (readBlocked) { savePending = true; return; }
            try
            {
                Directory.CreateDirectory(DataDir);
                // Main dock and the standalone island may both be running. Lock around
                // latest-disk + locally-changed-key merge + atomic replace so each
                // process only writes the keys it actually changed.
                using (VineDock.ConfigFile.Lock(FilePath))
                {
                    string diskText = VineDock.ConfigFile.ReadForMerge(FilePath);
                    Dictionary<string,string> disk = ParseFlatConfig(diskText);
                    var apply = new Dictionary<string,string>(disk, StringComparer.OrdinalIgnoreCase);
                    foreach (var pair in map)
                    {
                        string old;
                        if (!committed.TryGetValue(pair.Key, out old) || old != pair.Value)
                            apply[pair.Key] = pair.Value;
                    }
                    foreach (var pair in committed)
                    {
                        if (map.ContainsKey(pair.Key)) continue;
                        string current;
                        if (apply.TryGetValue(pair.Key, out current) && current == pair.Value)
                            apply.Remove(pair.Key);
                    }
                    var preview=EditingLayout?CaptureLayout():null;
                    if(EditingLayout)foreach(var key in editStart.Keys){
                        string value;
                        if(disk.TryGetValue(key,out value))apply[key]=value;else apply.Remove(key);
                    }
                    string text = BuildConfigText(apply);
                    map.Clear();
                    foreach (var pair in apply) map[pair.Key] = pair.Value;
                    committed = new Dictionary<string,string>(disk, map.Comparer);
                    OverlayLayout(map,preview);
                    WriteAtomic(FilePath, text);
                    committed = new Dictionary<string,string>(apply, map.Comparer);
                    savePending = false;
                }
            }
            catch (Exception ex)
            {
                if (!savePending) Log("Save config deferred: " + ex.Message);
                savePending = true;
                readBlocked = true;
            }
        }

        public static void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                File.AppendAllText(LogPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + message + "\r\n",
                    new UTF8Encoding(false));
            }
            catch { }
        }

        static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
