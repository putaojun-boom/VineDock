using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    // Entry point for VineIsland.exe. The file is compiled from the same sources as VineDock,
    // but runs only the island window and owns its own single-instance mutex.
    static class IslandProgram
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Any(a => string.Equals(a, "--quit", StringComparison.OrdinalIgnoreCase)))
            {
                try { using (var e = EventWaitHandle.OpenExisting("VineDockIslandQuit")) e.Set(); } catch { }
                return;
            }

            bool created;
            using (var mutex = new Mutex(true, "VineDockIsland", out created))
            {
                if (!created) return;
                Application.EnableVisualStyles();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Program.Log(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Program.Log("ISLAND UNHANDLED " + e.ExceptionObject);
                Appearance.Load();
                Theme.Refresh();
                Motion.Refresh();
                Typography.Configure(AppPaths.Config);

                if (!IslandCfg.Enabled) return;

                IslandForm.Start();
                IslandForm island = IslandForm.Instance;
                if (island == null || island.IsDisposed) return;

                using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, "VineDockIslandQuit"))
                using (var visual = new EventWaitHandle(false, EventResetMode.AutoReset, GameMode.ImmersiveChannel+".changed"))
                using (var game = new EventWaitHandle(false, EventResetMode.AutoReset, GameMode.Channel+".changed"))
                using (var mediaCache = new EventWaitHandle(false, EventResetMode.AutoReset, MediaCache.Signal))
                using (var clear = new EventWaitHandle(false, EventResetMode.AutoReset, Lyrics.ClearSignal))
                using (var reload = new EventWaitHandle(false, EventResetMode.AutoReset, "VineDockIslandReload"))
                {
                    Action syncGame=delegate{
                        if(island.IsDisposed)return;
                        island.SetFullscreenHidden(GameMode.ReadRelay(GameMode.ImmersiveChannel));
                        if(GameMode.ReadRelay(GameMode.Channel))island.SuspendForGame();
                        else if(island.GamePaused)island.ResumeForGame();
                    };
                    island.BeginInvoke(syncGame);
                    var listener = new Thread(delegate()
                    {
                        var handles=new WaitHandle[]{quit,reload,game,visual,clear,mediaCache};
                        while (true)
                        {
                            try
                            {
                                int index=WaitHandle.WaitAny(handles,2500);
                                if(index==WaitHandle.WaitTimeout){
                                    if(island.GamePaused!=GameMode.ReadRelay(GameMode.Channel) || island.FullscreenHidden!=GameMode.ReadRelay(GameMode.ImmersiveChannel))island.BeginInvoke(syncGame);
                                    continue;
                                }
                                if(index==5){MediaCache.Clear(false);continue;}
                                if(index==4){island.BeginInvoke((Action)island.ClearLyricDisplay);continue;}
                                if(index==2 || index==3){island.BeginInvoke(syncGame);continue;}
                                if (index == 0)
                                {
                                    island.BeginInvoke((Action)Application.Exit);
                                    return;
                                }
                                island.BeginInvoke((Action)island.ReloadSettings);
                            }
                            catch { return; }
                        }
                    });
                    listener.IsBackground = true;
                    listener.Start();
                    Application.Run(island);
                }
            }
        }
    }
}
