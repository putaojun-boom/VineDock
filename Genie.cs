// Windows minimize handling kept deliberately small: the dock wants the instant "direct disappear"
// behaviour, so the system minimize animation is suppressed and no genie / scale / fade overlay is drawn.
// The only WinEvent work left is telling MinimizedDock to take a thumbnail when a window minimizes.

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VineDock
{
    static class Genie
    {
        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref ANIMATIONINFO info, uint winIni);

        [StructLayout(LayoutKind.Sequential)]
        struct ANIMATIONINFO { public uint cbSize; public int iMinAnimate; }

        const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016;
        const uint WINEVENT_OUTOFCONTEXT = 0, WINEVENT_SKIPOWNPROCESS = 2;

        static IntPtr hook;
        static WinEventProc proc; // kept alive for as long as the hook is installed
        static bool animSuppressed;
        static int animOriginal = 1;

        static void SetSystemAnimation(bool suppress)
        {
            try
            {
                if (suppress == animSuppressed) return;
                ANIMATIONINFO ai = new ANIMATIONINFO { cbSize = (uint)Marshal.SizeOf(typeof(ANIMATIONINFO)) };
                if (suppress)
                {
                    if (!SystemParametersInfo(0x48, ai.cbSize, ref ai, 0)) return; // SPI_GETANIMATION
                    animOriginal = ai.iMinAnimate;
                    if (animOriginal == 0 && SetCfg.GetBool("anim-suppressed", false)) { animOriginal = 1; animSuppressed = false; }
                    if (animOriginal == 0) return; // the user already has it off
                    ai.iMinAnimate = 0;
                    if (SystemParametersInfo(0x49, ai.cbSize, ref ai, 0))
                    {
                        animSuppressed = true;
                        SetCfg.SetBool("anim-suppressed", true); // session only; restored on exit
                    }
                }
                else
                {
                    ai.iMinAnimate = animOriginal;
                    SystemParametersInfo(0x49, ai.cbSize, ref ai, 0);
                    animSuppressed = false;
                    SetCfg.SetBool("anim-suppressed", false);
                }
            }
            catch { }
        }

        public static void Install()
        {
            if (hook != IntPtr.Zero) return;
            SetSystemAnimation(true); // always direct disappear, regardless of old genie-style settings
            proc = OnEvent;
            hook = SetWinEventHook(EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZESTART, IntPtr.Zero, proc, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        }

        public static void Uninstall()
        {
            if (hook != IntPtr.Zero) { UnhookWinEvent(hook); hook = IntPtr.Zero; }
            SetSystemAnimation(false);
        }

        static void OnEvent(IntPtr h, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            try
            {
                if (idObject != 0 || hwnd == IntPtr.Zero || ev != EVENT_SYSTEM_MINIMIZESTART) return;
                if (MinimizedDock.On) MinimizedDock.Capture(hwnd);
                DockForm d = DockForm.Instance;
                if (d != null && d.IsHandleCreated) d.RebuildSoon();
            }
            catch { }
        }
    }
}
