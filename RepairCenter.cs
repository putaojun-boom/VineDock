// One-click repair actions for the Backup & About page. Each action touches only the
// minimal system or config state it is meant to recover and records the outcome in the log.

using System;
using System.Collections.Generic;
using System.IO;

namespace VineDock
{
    static class RepairCenter
    {
        internal static bool RestoreTaskbar()
        {
            try
            {
                SetCfg.SetBool("hide-taskbar", false);
                TaskbarControl.ForceRestore();
                if (DockForm.Instance != null) DockForm.Instance.ApplyHideTaskbar(false);
                Program.Log("REPAIR taskbar restored");
                return !TaskbarControl.IsHidden;
            }
            catch (Exception ex) { Program.Log(ex); return false; }
        }

        internal static bool RestartExplorer()
        {
            bool ok = ShellOpen.RestartExplorer();
            Program.Log("REPAIR explorer restart ok=" + ok);
            return ok;
        }

        internal static bool ClearCursorClip()
        {
            CursorClip.ReleaseAfterExit();
            bool ok = CursorClip.UnrestrictedNow();
            Program.Log("REPAIR cursor clip released ok=" + ok);
            return ok;
        }

        internal static void ResetThemeLayout()
        {
            // 1.0.0: "reset theme and widget layout" restores the shipped 1.0.0 defaults byte-for-byte
            // (theme, widget card sizes/positions, launchpad order/usage, icon map and avatar).
            var originals = new Dictionary<string, byte[]>();
            try
            {
                if (VineWidget.Config.SavePending) throw new IOException("组件布局尚未保存，请稍后再试。");
                string widgets = Path.Combine(AppPaths.DataDir, "widgets.txt");
                if (File.Exists(widgets)) File.Copy(widgets, widgets + ".bak", true);
                foreach (string name in BuiltinDefaults.Names)
                {
                    string p = Path.Combine(AppPaths.DataDir, name);
                    if (File.Exists(p)) originals[name] = File.ReadAllBytes(p);
                }
                try
                {
                    BuiltinDefaults.RestoreAll();
                    if (VineWidget.Config.SavePending) throw new IOException("布局写入失败，已停止重启。");
                }
                catch
                {
                    foreach (var kv in originals) BuiltinDefaults.WriteAtomic(Path.Combine(AppPaths.DataDir, kv.Key), kv.Value);
                    throw;
                }
                LiquidGlass.ClearCaches();
                Program.Log("REPAIR theme and layout reset to builtin defaults");
            }
            catch (Exception ex)
            {
                Program.Log(ex);
                TopMostBox.Show("修复未完成，已取消重启。\n" + ex.Message, "修复中心", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning, System.Windows.Forms.MessageBoxDefaultButton.Button1);
                return;
            }
            SetUi.RestartApp();
        }
    }
}