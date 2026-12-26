using System;
using System.Threading;

namespace VineDock
{
// UI-thread breadcrumbs: the UI thread stamps what it is doing, a background
// thread reports when the stamp has not moved for seconds. A frozen app then
// leaves a "STUCK ... in <phase>" line instead of silence.
static class Beat
{
    static string phase = "boot";
    static int stamp = Environment.TickCount;
    static Thread th;
    static string lastStuck;

    public static void Set(string p)
    {
        phase = p;
        stamp = Environment.TickCount;
        lastStuck = null;
    }

    public static void Start()
    {
        if (th != null) return;
        th = new Thread(() =>
        {
            while (true)
            {
                Thread.Sleep(700);
                try
                {
                    int ms = Environment.TickCount - stamp;
                    string p = phase;
                    if (ms > 3500 && p != lastStuck)
                    {
                        lastStuck = p;
                        Program.Log("STUCK " + ms + "ms in " + p);
                    }
                }
                catch { }
            }
        });
        th.IsBackground = true;
        th.Priority = ThreadPriority.Lowest;
        th.Start();
    }
}
}
