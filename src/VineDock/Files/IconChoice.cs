// Per-app icon choices: custom icon file, original app icon, or VineDock's pack icon; plus the global "use original icons".
// Order: custom icon, then per-app choice, then the global setting. Stored in %APPDATA%\VineDock\iconchoice.txt as key|mode|path.
// An app is keyed by its target (exe path / shell:AppsFolder id) and by its name ("n:<name>"), so the dock and the Launchpad agree.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VineDock
{
    static class IconChoice
    {
        static string FilePath { get { return ConfigFile.DataPath("iconchoice.txt"); } }
        static Dictionary<string, string[]> map; // key -> [mode, path]  (mode: orig | pack | custom)
        static readonly object gate = new object();
        public static int Version;

        static Dictionary<string, string[]> Load()
        {
            lock (gate)
            {
                if (map != null) return map;
                map = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (string l in File.ReadAllLines(FilePath))
                    {
                        string[] p = l.Split('|');
                        if (p.Length >= 2 && p[0].Length > 0) map[p[0]] = new[] { p[1], p.Length > 2 ? p[2] : "" };
                    }
                }
                catch { }
                return map;
            }
        }

        static void Save()
        {
            string[] lines;
            lock (gate) lines = Load().Select(kv => kv.Key + "|" + kv.Value[0] + "|" + kv.Value[1]).ToArray();
            try { ConfigFile.Save(FilePath, lines); }
            catch (Exception ex) { Program.Log("icon choice save: " + ex.Message); }
        }

        // The whole shell now defaults to the macOS artwork. A per-app "Original Icon" choice
        // still wins, but there is no global "keep Windows icons" mode any more.
        public static bool GlobalOriginal { get { return false; } }

        static string[] Find(string target, string label)
        {
            var m = Load();
            string[] v;
            lock (gate)
            {
                if (!string.IsNullOrEmpty(target) && m.TryGetValue(target, out v)) return v;
                if (!string.IsNullOrEmpty(label) && m.TryGetValue("n:" + label.Trim(), out v)) return v;
            }
            return null;
        }

        // "custom", "orig", "pack" or null (default = follow the global setting).
        internal static string CacheIdentity(string target,string label)
        {
            var v=Find(target,label);
            if(v==null)return "";
            if(v[0]!="custom")return v[0];
            return v[0]+"|"+v[1]+"|"+DockForm.FileStamp(v[1]);
        }
        public static string Mode(string target, string label) { var v = Find(target, label); return v == null ? null : v[0]; }


        // True when the app should show its own icon instead of the VineDock pack icon.
        public static bool UseOriginal(string target, string label)
        {
            // The calculator is a UWP/Store app whose own icon is the flat Windows glyph.
            // The shipped pack carries the macOS-style calculator, so let the pack win here.
            string key = (target ?? "") + " " + (label ?? "");
            if (key.IndexOf("calc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                key.IndexOf("计算器", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            // The VineDock Settings shortcut carries its own hand-made settings.ico (the final
            // four-icon set). Keep that artwork instead of replacing it with the generic pack gear.
            if (key.IndexOf("vinedock 设置", StringComparison.OrdinalIgnoreCase) >= 0 ||
                key.IndexOf("vinedock设置", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            // Windows Settings is a UWP/Store app too. Keep the pack's System Settings gear
            // (and the Chinese "设置" label) so the right-hand gear matches macOS instead of
            // showing the flat blue Windows glyph.
            if (key.IndexOf("systemsettings", StringComparison.OrdinalIgnoreCase) >= 0 ||
                key.IndexOf("system settings", StringComparison.OrdinalIgnoreCase) >= 0 ||
                key.IndexOf("settings", StringComparison.OrdinalIgnoreCase) >= 0 ||
                key.IndexOf("设置", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            // Respect an explicit per-app choice from the right-click menu; otherwise use the
            // Apple pack for every app so Launchpad and the dock look consistent.
            string mode = Mode(target, label);
            if (mode == "custom" || mode == "orig") return true;
            if (mode == "pack") return false;
            return false;
        }

        // The custom icon (not tiled), or null when unset / missing / unreadable.
        public static Bitmap Custom(string target, string label)
        {
            if (Mode(target, label) != "custom") return null;
            string[] v = Find(target, label);
            string path = v != null && v.Length > 1 ? v[1] : null;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            try
            {
                // Copy into memory so the selected image is not kept locked for the
                // entire session (users can move or replace it safely).
                byte[] bytes = File.ReadAllBytes(path);
                using (var ms = new MemoryStream(bytes)) return new Bitmap(ms);
            }
            catch (Exception ex) { Program.Log("custom icon load: " + ex.Message); return null; }
        }

        static void Put(string target, string label, string mode, string path)
        {
            var m = Load();
            lock (gate)
            {
                foreach (string k in new[] { target, string.IsNullOrWhiteSpace(label) ? null : "n:" + label.Trim() })
                {
                    if (string.IsNullOrEmpty(k)) continue;
                    if (mode == null) m.Remove(k); else m[k] = new[] { mode, path ?? "" };
                }
            }
            Save();
            Changed();
        }

        // Drops every cached icon and redraws the dock and the Launchpad.
        public static void Changed()
        {
            Version++;
            try
            {
                DockForm d = DockForm.Instance;
                Action a = () => { try { IconPack.Reset(); MissionControl.IconsChanged(); d.RefreshIcons(); } catch (Exception ex) { Program.Log(ex); } };
                if (d != null && d.IsHandleCreated) d.BeginInvoke(a);
            }
            catch { }
        }


        static void Pick(string target, string label)
        {
            using (var owner = new Form { TopMost = true, ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), Size = new Size(1, 1), FormBorderStyle = FormBorderStyle.None })
            using (var dlg = new OpenFileDialog { Title = Zh.T("Choose icon"), Filter = "图标和图片|*.ico;*.png;*.jpg;*.jpeg;*.bmp|所有文件|*.*" })
            {
                owner.Show();
                if (dlg.ShowDialog(owner) == DialogResult.OK) Put(target, label, "custom", dlg.FileName);
            }
        }
    }
}
