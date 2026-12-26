// One palette for both Settings and the in-process VineWidget.
// VineDock's @theme is the dock/menu/settings source; VineWidget has its own
// short ids, so every change is mapped in both directions.

using System;

namespace VineDock
{
    static class VineWidgetTheme
    {
        public static string ToWidget(string dockTheme)
        {
            string id = (dockTheme ?? "").Trim().ToLowerInvariant();
            if (id == "dark") return "graphite";
            if (VineWidget.Themes.Get(id).Id == id && id != "paper") return id;
            if (id == "glass") return "glass";
            if (id == "light") return "paper";
            // "system" and anything unknown follow the current Windows app theme.
            return SetUi.WantDark() ? "graphite" : "paper";
        }

        public static string ToDock(string widgetTheme)
        {
            string id = (widgetTheme ?? "").Trim().ToLowerInvariant();
            if (id == "graphite" || id == "dark") return "dark";
            if (VineWidget.Themes.Get(id).Id == id && id != "paper") return id;
            if (id == "glass") return "glass";
            return "light";
        }

        // Single source of truth: the dock's @theme. Every surface derives from
        // this, so a stale widgets.txt can never leave cards and Settings on
        // different palettes.
        public static string CurrentWidgetTheme()
        {
            return ToWidget(SetUi.ThemeSetting());
        }


        // Called once when the dock starts, before VineWidget.WidgetBoard is created.
        public static void Attach()
        {
            VineWidget.Program.DockThemeChanged = ApplyWidgetChoice;
            ApplyDockChoice(SetUi.ThemeSetting());
        }

        // Settings card -> widget cards and desktop board.
        public static void ApplyDockChoice(string dockTheme)
        {
            string widgetTheme = ToWidget(dockTheme);
            try
            {
                if (!string.Equals(VineWidget.Config.Theme, widgetTheme, StringComparison.OrdinalIgnoreCase))
                    VineWidget.Config.SetTheme(widgetTheme);
            }
            catch (Exception ex) { Program.Log("Widget theme read: " + ex.Message); }
            try { VineWidget.Program.Apply(); } catch (Exception ex) { Program.Log("Widget theme apply: " + ex.Message); }
        }

        // Widget theme card -> @theme, which refreshes Settings and every dock menu.
        public static void ApplyWidgetChoice(string widgetTheme)
        {
            try
            {
                string dockTheme = ToDock(widgetTheme);
                SetCfg.Set("theme", dockTheme, false);
                // Flip the Settings palette in the same tick; ReapplyTheme only defers it.
                SetUi.Apply(dockTheme);
                try { VineWidget.Config.SetTheme(VineWidgetTheme.ToWidget(dockTheme)); } catch { }
                try { VineWidget.Config.Save(); } catch { }
                SettingsForm.ReapplyTheme();
                try { if (DockForm.Instance != null) DockForm.Instance.Invalidate(); } catch { }
                try { VineWidget.Program.Apply(); } catch { }
            }
            catch (Exception ex) { Program.Log("Dock theme apply: " + ex.Message); }
        }
    }
}
