using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VineWidget
{
    static class Program
    {
        public static bool Exiting;
        public static WidgetBoard Board;
        // Set by VineDock when the widget panel runs inside the main app. A theme chosen
        // here is mirrored into VineDock's @theme so both surfaces stay on the same palette.
        public static Action<string> DockThemeChanged;
        public static void SyncDockTheme(string widgetTheme)
        {
            Action<string> changed = DockThemeChanged;
            if (changed != null) changed(widgetTheme);
        }
        static NotifyIcon tray;

        [STAThread]
        static void Main(string[] args)
        {
            Config.Load();

            if (HasArg(args, "--shot"))
            {
                string path = ArgValue(args, "--shot");
                if (path.Length > 0)
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (WidgetBoard board = new WidgetBoard())
                    {
                        board.Show();
                        Application.DoEvents();
                        board.Render();
                        board.SaveSnapshot(path);
                    }
                    return;
                }
            }

            bool created;
            using (Mutex mutex = new Mutex(true, "VineWidget.SingleInstance", out created))
            {
                if (!created) return;

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    Config.Log("Thread exception: " + e.Exception);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                {
                    Config.Log("Unhandled exception: " + e.ExceptionObject);
                };

                Board = new WidgetBoard();
                BuildTray();
                ApplyStartup();
                Board.Rebuild();

                Application.ApplicationExit += delegate
                {
                    if (tray != null)
                    {
                        tray.Visible = false;
                        tray.Dispose();
                        tray = null;
                    }
                };
                Application.Run();
            }
        }

        public static void Apply()
        {
            if (Board != null) Board.Rebuild();
        }


        public static void ApplyStartup()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (Config.Startup) key.SetValue(Brand.Name, "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue(Brand.Name, false);
                }
            }
            catch (Exception ex)
            {
                Config.Log("Apply startup failed: " + ex.Message);
            }
        }

        static void BuildTray()
        {
            tray = new NotifyIcon();
            tray.Text = Brand.Name;
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                tray.Icon = icon != null ? icon : SystemIcons.Application;
            }
            catch { tray.Icon = SystemIcons.Application; }
            tray.Visible = true;

            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem toggle = new ToolStripMenuItem("显示桌面组件");
            toggle.Click += delegate
            {
                if (Board != null) Board.Toggle();
            };
            menu.Items.Add(toggle);

            ToolStripMenuItem themeMenu = new ToolStripMenuItem("主题");
            for (int i = 0; i < Themes.All.Length; i++)
            {
                ThemePalette item = Themes.All[i];
                ToolStripMenuItem themeItem = new ToolStripMenuItem(item.Name);
                themeItem.Tag = item.Id;
                themeItem.Click += delegate
                {
                    Config.SetTheme(item.Id);
                    SyncDockTheme(item.Id);
                    Apply();
                };
                themeMenu.DropDownItems.Add(themeItem);
            }
            menu.Items.Add(themeMenu);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem quit = new ToolStripMenuItem("退出");
            quit.Click += delegate
            {
                Exiting = true;
                Application.Exit();
            };
            menu.Items.Add(quit);

            menu.Opening += delegate
            {
                toggle.Text = Board != null && Board.Visible ? "隐藏桌面组件" : "显示桌面组件";
                toggle.Checked = Board != null && Board.Visible;
                for (int i = 0; i < themeMenu.DropDownItems.Count; i++)
                {
                    ToolStripMenuItem item = themeMenu.DropDownItems[i] as ToolStripMenuItem;
                    if (item == null) continue;
                    item.Checked = string.Equals(VineDock.VineWidgetTheme.CurrentWidgetTheme(), item.Tag as string, StringComparison.OrdinalIgnoreCase);
                }
            };

            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { if (Board != null) Board.Toggle(); };
        }

        static bool HasArg(string[] args, string name)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static string ArgValue(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }
            return "";
        }
    }
}
