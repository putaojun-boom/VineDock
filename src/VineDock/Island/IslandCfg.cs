using System;
using System.Collections.Generic;
using System.Globalization;

namespace VineDock
{
    // Shared type scale for the island so every music surface uses the same three roles:
    // primary title / active lyric, body text (artist, time), and captions / status hints.
    static class IslandType
    {
        internal const float Title = 13f;
        internal const float Body = 10.5f;
        internal const float Meta = 9.5f;
    }

    // ---------------------------------------------------------------------------------------------
    // Appearance model (saved as @island-* lines in dock.txt, same file the rest of VineDock uses)
    // ---------------------------------------------------------------------------------------------
    static class IslandCfg
    {
        // Older dock.txt files used "@island off" before the split into island-enabled / island-standalone.
        // Without this migration an upgrade silently reads "island-enabled" as missing and turns the island
        // back on, even though the user had switched it off.
        static bool LegacyOff(string v)
        {
            if (string.IsNullOrWhiteSpace(v)) return false;
            v = v.Trim().ToLowerInvariant();
            return v == "off" || v == "false" || v == "0" || v == "no" || v == "hidden" || v == "hide" || v == "关" || v == "关闭";
        }

        public static bool Enabled
        {
            get
            {
                string v = SetCfg.Get("island-enabled");
                if (string.IsNullOrEmpty(v))
                {
                    string legacy = SetCfg.Get("island");
                    if (!string.IsNullOrEmpty(legacy))
                    {
                        bool on = !LegacyOff(legacy);
                        SetCfg.SetBool("island-enabled", on);
                        return on;
                    }
                }
                return SetCfg.ParseBool(v, true);
            }
        }
        public static bool WordLyrics { get { return SetCfg.GetBool("island-word-lyrics", true); } }
        public static bool PanelLyrics { get { return SetCfg.GetBool("island-panel-lyrics", true); } }
        public static bool CollapsedLyrics { get { return SetCfg.GetBool("island-collapsed-lyrics", true); } }

        public static string Shape
        {
            get
            {
                string v = (SetCfg.Get("island-shape") ?? "notch").Trim().ToLowerInvariant();
                return v == "pill" ? "pill" : "notch";
            }
        }

        public static string Dock
        {
            get
            {
                string v = (SetCfg.Get("island-dock") ?? "top").Trim().ToLowerInvariant();
                // "taskbar" was removed in 3.2.2; legacy configs fall back to the top dock.
                if (v == "bottom" || v == "left" || v == "right") return v;
                return "top";
            }
        }

        public static int OffsetPct
        {
            get
            {
                int n;
                if (!int.TryParse(SetCfg.Get("island-offset"), out n) || n < -100 || n > 100) n = 0;
                return n;
            }
        }

        public static float LyricOffset
        {
            get
            {
                float f;
                string s = SetCfg.Get("island-lyric-offset");
                if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f) || f < -3f || f > 3f) f = 0.35f;
                return f;
            }
        }

        public static bool TopBarFit { get { return SetCfg.GetBool("island-topbar-fit", true); } }
        public static bool UserPinned { get { return SetCfg.GetBool("island-pin", false); } }
        public static string Material
        {
            get
            {
                string v = (SetCfg.Get("island-material") ?? "none").Trim().ToLowerInvariant();
                return v == "matte" || v == "acrylic" ? v : "none";
            }
        }

        public static int SizePct
        {
            get
            {
                int n;
                if (!int.TryParse(SetCfg.Get("island-size"), out n) || n < 80 || n > 140) n = 120;
                return n;
            }
        }

        public static float Scale { get { return SizePct / 100f; } }

        public static void Reset()
        {
            SetCfg.StoreOptions(new Dictionary<string, string>
            {
                {"island-skin", null}, {"island-shape", null}, {"island-size", null},
                {"island-dock", null}, {"island-offset", null}, {"island-topbar-fit", null},
                {"island-material", null}, {"island-panel-lyrics", null}, {"island-word-lyrics", null},
                {"island-collapsed-lyrics", null}, {"island-enabled", null}
            });
        }
    }
}
