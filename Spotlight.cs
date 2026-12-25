// Spotlight-style search overlay (Win+Space / Alt+Space / Win key). Searches apps from the Launchpad
// and files through Everything (es.exe) when available, otherwise the Windows Search index.
// Arrow keys move the selection, Enter opens, Escape closes.

using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VineDock
{
    // Win+Space is reserved by Windows for switching input language, so RegisterHotKey can't have it.
    // A low-level keyboard hook sees the key first and swallows it.
    static class HotkeyHook
    {
        const int WH_KEYBOARD_LL = 13;
        const int WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104, WM_KEYUP = 0x101, WM_SYSKEYUP = 0x105;
        const int VK_SPACE = 0x20, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
        public const int ModWin = 1, ModCtrl = 2, ModAlt = 4, ModShift = 8;

        public const string DefaultSpotlight = "Win+Space";
        public const string DefaultMission = "Win+Tab";
        public const string DefaultLaunchpad = "Win+Shift+A";

        // Fullscreen for the app that has focus. F11 is deliberately not the default: plenty of
        // desktop apps (Electron, Qt, players) never implemented it, and taking F11 globally would
        // break the apps that did — Visual Studio's F11 is step-into. Anyone who wants F11 can bind
        // it here; the hook only swallows the combination it was given.
        public const string DefaultFullscreen = "Ctrl+Alt+F";

        // Every other in-shell surface can be reached with the mouse. Game mode hides all of them, so it
        // needs a shortcut that works while the screen belongs to a game — this is its only way back.
        public const string DefaultGameMode = "Ctrl+Alt+G";

        // Global screenshot shortcut: opens VineDock's frozen-screen selection overlay from any app.
        // Windows already owns Win+Shift+S (Snipping Tool); Ctrl+Alt+S matches the Ctrl+Alt+F/G family.
        public const string DefaultScreenshot = "Ctrl+Alt+S";

        // Ctrl+Alt+S: capture a region (or double-click for the whole screen).
        public static Action Screenshot;
        // Ctrl+Alt+F: put the focused window into borderless fullscreen, or take it back out.
        public static Action FullscreenToggle;
        // Ctrl+Alt+G: enter or leave game mode without touching the mouse.
        public static Action GameModeToggle;
        // Win+1..9: activate the matching pinned/running Dock slot.
        public static Action<int> WinDigitSlot;

        static Win32.HookProc proc; // kept in a field so the delegate isn't garbage collected
        static IntPtr hook;
        static Action onWinSpace, onMission, onLaunchpad;
        static int spotMods, spotVk, missionMods, missionVk, launchMods, launchVk;
        static int fullMods, fullVk, gmMods, gmVk, shotMods, shotVk;
        static DateTime last = DateTime.MinValue;
        static bool spaceSwallowed;
        static bool altSpaceEnabled, winKeyEnabled, winDigitsEnabled, winSpaceEnabled;
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        const int ProbeHotkeyId = 0x7A39;
        // True when Windows or another app already owns this combination. Win+Space is
        // reserved for the input-language switcher and handled by the explicit option.
        internal static bool Occupied(int mods, int vk)
        {
            if (mods == 0 || vk == 0) return false;
            if (mods == ModWin && vk == VK_SPACE) return true;
            uint native = SystemModsPublic(mods);
            try
            {
                if (RegisterHotKey(IntPtr.Zero, ProbeHotkeyId, native, (uint)vk))
                {
                    UnregisterHotKey(IntPtr.Zero, ProbeHotkeyId);
                    return false;
                }
                return true;
            }
            catch { return false; }
        }
        static uint SystemModsPublic(int mods)
        {
            return 0x4000u |
                ((mods & ModCtrl) != 0 ? 2u : 0u) |
                ((mods & ModAlt) != 0 ? 1u : 0u) |
                ((mods & ModShift) != 0 ? 4u : 0u) |
                ((mods & ModWin) != 0 ? 8u : 0u);
        }
        static bool winTap, winIsDown, winSynthetic;
        static DateTime winSyntheticUntil = DateTime.MinValue;
        static int winTapVk;
        static DateTime winDownAt = DateTime.MinValue;
        static IntPtr winDownFg;

        // 1.0.0: a bare Win tap may open Spotlight, but never after a combo (Win+D sets winTap=false),
        // after the foreground changed while Win was held, or after the 700 ms gesture window. That guarantees
        // Alt+Tab / Win+D / minimize never triggers synthetic input through this hook.
        internal static bool ShouldFireWinTap(bool winTap, bool winIsDown, int vk, int winTapVk, bool enabled,
            double elapsedMs, bool foregroundChanged)
        {
            return winTap && winIsDown && vk == winTapVk && enabled && elapsedMs <= 700 && !foregroundChanged;
        }

        // The Dock's Start button asks Windows to open the real Start menu by tapping Win.
        // Our own hook must not see that synthetic tap as the user's bare Win tap: doing so cancelled
        // Start with 0xE8 and opened the unified search / Launchpad instead.
        internal static void TapWindowsKey()
        {
            winTap = false; winIsDown = false;
            bool prev = winSynthetic;
            winSynthetic = true;
            winSyntheticUntil = DateTime.UtcNow.AddMilliseconds(150);
            try
            {
                NativeMethods.keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
                NativeMethods.keybd_event(VK_LWIN, 0, 2, UIntPtr.Zero);
            }
            finally { winSynthetic = prev; winTap = false; winIsDown = false; }
        }

        // While set, the next non-modifier key press (with its modifiers) goes here instead of triggering anything.
        // The settings window uses it to record a shortcut, including Win combos that Windows would otherwise eat.
        public static Action<int, int> Capture;

        // Win+Space opens search. Launchpad uses the shortcut from dock.txt (Win+Tab by default,
        // replacing Windows' Task View).
        public static void Install(Action winSpace, Action mission)
        {
            onWinSpace = winSpace;
            onMission = mission;
            onLaunchpad = () => MissionControl.Toggle(true);
            Reload();
            proc = Callback;
            hook = Win32.SetWindowsHookEx(WH_KEYBOARD_LL, proc, Win32.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) Program.Log("Keyboard hook failed, error " + Marshal.GetLastWin32Error());
        }

        public static void Uninstall()
        {
            if (hook != IntPtr.Zero) Win32.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }

        // Re-reads hotkeys and unified-search options from dock.txt; takes effect immediately.
        public static void Reload()
        {
            if (!TryParse(SetCfg.Get("hotkey-spotlight") ?? DefaultSpotlight, out spotMods, out spotVk)) TryParse(DefaultSpotlight, out spotMods, out spotVk);
            if (!TryParse(SetCfg.Get("hotkey-mission") ?? DefaultMission, out missionMods, out missionVk)) TryParse(DefaultMission, out missionMods, out missionVk);
            if (!TryParse(SetCfg.Get("hotkey-launchpad") ?? DefaultLaunchpad, out launchMods, out launchVk)) TryParse(DefaultLaunchpad, out launchMods, out launchVk);
            if (!TryParse(SetCfg.Get("hotkey-fullscreen") ?? DefaultFullscreen, out fullMods, out fullVk)) TryParse(DefaultFullscreen, out fullMods, out fullVk);
            if (!TryParse(SetCfg.Get("hotkey-gamemode") ?? DefaultGameMode, out gmMods, out gmVk)) TryParse(DefaultGameMode, out gmMods, out gmVk);
            if (!TryParse(SetCfg.Get("hotkey-screenshot") ?? DefaultScreenshot, out shotMods, out shotVk)) TryParse(DefaultScreenshot, out shotMods, out shotVk);
            altSpaceEnabled = SetCfg.GetBool("search-alt-space", true);
            winKeyEnabled = SetCfg.GetBool("search-win-key", true);
            winDigitsEnabled = SetCfg.GetBool("search-win-digits", true);
            winSpaceEnabled = SetCfg.GetBool("search-win-space", true) && spotMods == ModWin && spotVk == VK_SPACE;
        }

        public static bool TryParse(string text, out int mods, out int vk)
        {
            mods = 0; vk = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            foreach (string raw in text.Split('+'))
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                string l = t.ToLowerInvariant();
                if (l == "win" || l == "windows") mods |= ModWin;
                else if (l == "ctrl" || l == "control") mods |= ModCtrl;
                else if (l == "alt") mods |= ModAlt;
                else if (l == "shift") mods |= ModShift;
                else
                {
                    if (vk != 0) return false;
                    if (t.Length == 1 && t[0] >= '0' && t[0] <= '9') t = "D" + t;
                    try { vk = (int)(Keys)Enum.Parse(typeof(Keys), t, true) & 0xFF; } catch { return false; }
                }
            }
            // A bare letter would hijack typing; only function keys may go without a modifier.
            return vk != 0 && (mods != 0 || (vk >= 0x70 && vk <= 0x87));
        }

        public static string Format(int mods, int vk)
        {
            var parts = new List<string>();
            if ((mods & ModWin) != 0) parts.Add("Win");
            if ((mods & ModCtrl) != 0) parts.Add("Ctrl");
            if ((mods & ModAlt) != 0) parts.Add("Alt");
            if ((mods & ModShift) != 0) parts.Add("Shift");
            string key = ((Keys)vk).ToString();
            if (key.Length == 2 && key[0] == 'D' && char.IsDigit(key[1])) key = key.Substring(1);
            parts.Add(key);
            return string.Join("+", parts.ToArray());
        }

        // Human-readable current binding for tooltips (system strip / hints). Uses the same parser and
        // formatter as the hook so a rebound shortcut shows up immediately without re-reading flags.
        public static string Label(string key, string fallback)
        {
            string text = SetCfg.Get(key) ?? fallback;
            int mods, vk;
            if (!TryParse(text, out mods, out vk))
            {
                text = fallback;
                if (!TryParse(text, out mods, out vk)) return fallback;
            }
            return Format(mods, vk);
        }

        static bool Down(int vk) { return (Win32.GetAsyncKeyState(vk) & 0x8000) != 0; }

        static int CurrentMods()
        {
            int m = 0;
            if (Down(VK_LWIN) || Down(VK_RWIN)) m |= ModWin;
            if (Down(0x11)) m |= ModCtrl;
            if (Down(0x12)) m |= ModAlt;
            if (Down(0x10)) m |= ModShift;
            return m;
        }

        static bool gameKeyHeld;
        internal static bool ConsumeGamePress(bool release){
            if(release){gameKeyHeld=false;return false;}
            if(gameKeyHeld)return false;
            gameKeyHeld=true;return true;
        }

        // Track the Win key even though Windows still receives it: a bare tap cancels Start with the
        // unassigned 0xE8 key and opens unified search, while Win+<key> combos keep their native meaning
        // except the handful VineDock owns.
        static void TrackWinTap(int vk, bool isDown, bool isUp)
        {
            if (GameMode.On || Capture != null) { winTap = false; winIsDown = false; return; }
            bool isWin = vk == VK_LWIN || vk == VK_RWIN;
            if (isDown && isWin)
            {
                if (!winIsDown) { winIsDown = true; winTap = true; winTapVk = vk; winDownAt = DateTime.UtcNow; winDownFg = Win32.GetForegroundWindow(); }
            }
            else if (isDown) winTap = false;
            else if (isUp && isWin)
            {
                bool fire = ShouldFireWinTap(winTap, winIsDown, vk, winTapVk, winKeyEnabled,
                    (DateTime.UtcNow - winDownAt).TotalMilliseconds, Win32.GetForegroundWindow() != winDownFg);
                winIsDown = false; winTap = false;
                if (!fire) return;
                winSynthetic = true;
                try
                {
                    NativeMethods.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
                    NativeMethods.keybd_event(0xE8, 0, 2, UIntPtr.Zero);
                }
                finally { winSynthetic = false; }
                if ((DateTime.Now - last).TotalMilliseconds > 250)
                {
                    last = DateTime.Now;
                    if (onWinSpace != null) onWinSpace();
                }
            }
        }

        internal static bool NativeInput(bool manual, bool fullscreen, int key, int mods)
        {
            return (manual || fullscreen) && !(key == gmVk && mods == gmMods);
        }

        static IntPtr Callback(int code, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (code >= 0)
                {
                    int rawVk = Marshal.ReadInt32(lParam);
                    bool rawDown = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
                    bool rawUp = wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP;
                    if (GameMode.On || Fullscreen.Active)
                    {
                        winTap = winIsDown = spaceSwallowed = false;
                        if (rawUp && rawVk == gmVk) ConsumeGamePress(true);
                        // 1.0.5: a native full-screen app (not manual game mode) owns normal input, but VineDock's own
                        // full-screen hotkey must still be swallowed and skipped; passing F through lets players
                        // such as Kazumi treat it as their own shortcut and drop out of native full screen.
                        if (rawDown && !GameMode.On && Fullscreen.Active && rawVk == fullVk && CurrentMods() == fullMods)
                        {
                            if ((DateTime.Now - last).TotalMilliseconds > 250)
                            {
                                last = DateTime.Now;
                                if (FullscreenToggle != null) FullscreenToggle();
                            }
                            return (IntPtr)1;
                        }
                        if (!rawDown || NativeInput(GameMode.On, Fullscreen.Active, rawVk, rawVk == gmVk ? CurrentMods() : 0))
                            return Win32.CallNextHookEx(hook, code, wParam, lParam);
                        if (ConsumeGamePress(false) && GameModeToggle != null) GameModeToggle();
                        return (IntPtr)1;
                    }
                    if (!winSynthetic && rawVk != 0xE8 && !((rawVk == VK_LWIN || rawVk == VK_RWIN) && DateTime.UtcNow < winSyntheticUntil)) TrackWinTap(rawVk, rawDown, rawUp);
                }
                if(code>=0 && (wParam==(IntPtr)0x101 || wParam==(IntPtr)0x105) && Marshal.ReadInt32(lParam)==gmVk)
                    ConsumeGamePress(true);
                // Win+Space must never reach Windows' input-language switcher: swallow Space (down, repeat and up)
                // whenever a Win key is held, with any other modifiers, unless a shortcut is being recorded.
                if (code >= 0 && !GameMode.On && Capture == null && winSpaceEnabled && Marshal.ReadInt32(lParam) == VK_SPACE)
                {
                    bool isDown = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
                    bool isUp = wParam == (IntPtr)0x101 || wParam == (IntPtr)0x105;
                    if (isDown && (Down(VK_LWIN) || Down(VK_RWIN)))
                    {
                        if (!spaceSwallowed)
                        {
                            spaceSwallowed = true;
                            // Stops the Win key release from opening Start.
                            NativeMethods.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
                            NativeMethods.keybd_event(0xE8, 0, 2, UIntPtr.Zero);
                            if ((CurrentMods() == spotMods && spotVk == VK_SPACE) && (DateTime.Now - last).TotalMilliseconds > 250)
                            {
                                last = DateTime.Now;
                                onWinSpace();
                            }
                        }
                        return (IntPtr)1;
                    }
                    if (isUp && spaceSwallowed) { spaceSwallowed = false; return (IntPtr)1; }
                }
                if (code >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
                {
                    int vk = Marshal.ReadInt32(lParam);
                    // Our own 0xE8 "unassigned key" (sent below to stop the Win key opening Start) can come back through the
                    // hook; it must never be recorded as a shortcut.
                    if (vk == 0xE8) return Win32.CallNextHookEx(hook, code, wParam, lParam);
                    bool isModifier = vk == VK_LWIN || vk == VK_RWIN || (vk >= 0x10 && vk <= 0x12) || (vk >= 0xA0 && vk <= 0xA5);

                    int mods = isModifier ? 0 : CurrentMods();
                    if (!isModifier && Capture != null)
                    {
                        Action<int, int> cap = Capture;
                        if ((mods & ModWin) != 0)
                        {
                            NativeMethods.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
                            NativeMethods.keybd_event(0xE8, 0, 2, UIntPtr.Zero);
                        }
                        cap(mods, vk);
                        return (IntPtr)1;
                    }

                    Action action = null;
                    if (!isModifier)
                    {
                        if(mods==gmMods && vk==gmVk){
                            if(!ConsumeGamePress(false))return (IntPtr)1;
                            action=GameModeToggle;
                        }
                        else if (mods == spotMods && vk == spotVk)
                        {
                            // When Win+Space is handed back to the input method, the normal
                            // key path must not trigger Spotlight either.
                            if (!(mods == ModWin && vk == VK_SPACE && !winSpaceEnabled)) action = onWinSpace;
                        }
                        else if (altSpaceEnabled && mods == ModAlt && vk == VK_SPACE) action = onWinSpace;
                        else if (winDigitsEnabled && mods == ModWin && vk >= 0x31 && vk <= 0x39 && WinDigitSlot != null)
                        {
                            int slot = vk - 0x31;
                            action = () => WinDigitSlot(slot);
                        }
                        else if (mods == missionMods && vk == missionVk) action = onMission;
                        else if (mods == launchMods && vk == launchVk) action = onLaunchpad;
                        else if (mods == fullMods && vk == fullVk) action = FullscreenToggle;
                        else if (mods == shotMods && vk == shotVk) action = Screenshot;
                    }
                    if (action != null)
                    {
                        // An unassigned key press stops Windows from treating the Win key release as "open Start".
                        if ((mods & ModWin) != 0)
                        {
                            NativeMethods.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
                            NativeMethods.keybd_event(0xE8, 0, 2, UIntPtr.Zero);
                        }
                        if (action==GameModeToggle || (DateTime.Now - last).TotalMilliseconds > 250)
                        {
                            last = DateTime.Now;
                            action();
                        }
                        return (IntPtr)1;
                    }
                }
            }
            catch (Exception ex) { Program.Log(ex); }
            return Win32.CallNextHookEx(hook, code, wParam, lParam);
        }
    }

    // Spotlight shares the Launchpad's UI: Win+Space opens it with search ready, and typing filters apps and files into the grid.
    sealed class Spotlight
    {
        public sealed class Result
        {
            public string Name;
            public string Path;
            public string Kind;
        }

        public void Toggle() { MissionControl.Toggle(true); }

        // 0 = starts with the query, 1 = a word starts with it, 2 = contains it, 3 = no match.
        static int Rank(string name, string query)
        {
            if (name.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 0;
            if (name.IndexOf(" " + query, StringComparison.OrdinalIgnoreCase) >= 0) return 1;
            return name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ? 2 : 3;
        }

        static bool IsExe(string path)
        {
            try { return !string.IsNullOrWhiteSpace(path) && File.Exists(path.Trim().Trim('"')); }
            catch { return false; }
        }

        // Finds Everything's command-line client (es.exe): explicit setting first, then next to VineDock,
        // common install locations, the App Paths registry entry and PATH. Everything itself may live in
        // a portable folder, which is why the manual picker in Settings is the final fallback.
        public static string FindEverythingExe()
        {
            try
            {
                string configured = SetCfg.Get("everything-exe");
                if (IsExe(configured)) return configured.Trim().Trim('"');

                var dirs = new List<string>();
                string appDir = Path.GetDirectoryName(Application.ExecutablePath);
                if (!string.IsNullOrEmpty(appDir)) dirs.Add(appDir);
                dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Everything"));
                string pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
                if (!string.IsNullOrEmpty(pf86)) dirs.Add(Path.Combine(pf86, "Everything"));
                dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Everything"));
                foreach (string dir in dirs)
                {
                    string candidate = Path.Combine(dir, "es.exe");
                    if (IsExe(candidate)) return candidate;
                }

                foreach (RegistryKey root in new[] { Registry.CurrentUser, Registry.LocalMachine })
                {
                    using (RegistryKey key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\Everything.exe"))
                    {
                        if (key == null) continue;
                        string exe = key.GetValue(null) as string;
                        if (!IsExe(exe)) continue;
                        string dir = Path.GetDirectoryName(exe.Trim().Trim('"'));
                        string sibling = string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, "es.exe");
                        if (IsExe(sibling)) return sibling;
                    }
                }

                string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
                foreach (string dir in pathEnv.Split(';'))
                {
                    string d = dir.Trim().Trim('"');
                    if (d.Length == 0) continue;
                    string candidate = Path.Combine(d, "es.exe");
                    if (IsExe(candidate)) return candidate;
                }
            }
            catch { }
            return null;
        }

        public static string BuildEverythingArgs(string query)
        {
            string q = (query ?? "").Trim().Replace("\"", " ");
            if (q.Length == 0) return null;
            if (q.StartsWith("-")) q = "*" + q; // never let a filename look like an es.exe option
            return "-n 40 \"" + q + "\"";
        }

        // Returns null when es.exe could not be started/timed out (fall back to Windows Search);
        // returns an empty list when Everything answered with no matches.
        static List<Result> SearchEverything(string exe, string query, CancellationToken cancel = default(CancellationToken))
        {
            string args = BuildEverythingArgs(query);
            if (args == null || cancel.IsCancellationRequested) return null;
            var lines = new List<string>();
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (var process = new Process())
            {
                process.StartInfo = psi;
                process.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrEmpty(e.Data)) { lock (lines) lines.Add(e.Data); }
                };
                try
                {
                    if (!process.Start()) return null;
                    process.BeginOutputReadLine();
                    var watch = Stopwatch.StartNew();
                    while (!process.WaitForExit(40))
                    {
                        if (cancel.IsCancellationRequested || watch.ElapsedMilliseconds > 2500)
                        {
                            try { process.Kill(); } catch { }
                            return null;
                        }
                    }
                    if (cancel.IsCancellationRequested) return null;
                    process.WaitForExit();
                }
                catch { return null; }
            }

            var found = new List<Result>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            lock (lines)
            {
                foreach (string raw in lines)
                {
                    string path = raw.Trim();
                    if (path.Length == 0 || !seen.Add(path)) continue;
                    bool dir = Directory.Exists(path);
                    if (!dir && !File.Exists(path)) continue;
                    string name = Path.GetFileName(path.TrimEnd('\\', '/'));
                    if (string.IsNullOrEmpty(name)) name = path;
                    found.Add(new Result { Name = name, Path = path, Kind = dir ? "Folder" : "File" });
                    if (found.Count >= 40) break;
                }
            }
            return found.OrderBy(r => Rank(r.Name, query)).ToList();
        }

        public static List<Result> SearchFiles(string query)
        {
            return SearchFiles(query, CancellationToken.None);
        }

        // Files and folders through Everything (es.exe) when available, otherwise the Windows Search index limited to the user's profile.
        // A superseded query is cancelled; the slow provider must stop before the newest query's result is applied.
        public static List<Result> SearchFiles(string query, CancellationToken cancel)
        {
            var empty = new List<Result>();
            if (cancel.IsCancellationRequested) return empty;
            string exe = FindEverythingExe();
            if (exe != null)
            {
                List<Result> fast = SearchEverything(exe, query, cancel);
                if (cancel.IsCancellationRequested) return empty;
                if (fast != null) return fast;
            }

            var found = new List<Result>();
            try
            {
                string safe = new string(query.Where(c => c != '%' && c != '_' && c != '[' && c != ']').ToArray()).Replace("'", "''");
                string profile = Environment.GetEnvironmentVariable("USERPROFILE").Replace("'", "''");
                string sql = "SELECT TOP 40 System.ItemNameDisplay, System.ItemPathDisplay FROM SystemIndex " +
                             "WHERE SCOPE='file:" + profile + "' AND System.ItemNameDisplay LIKE '%" + safe + "%' " +
                             "AND System.ItemPathDisplay NOT LIKE '%\\AppData\\%' ORDER BY System.DateModified DESC";

                using (var connection = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';"))
                {
                    connection.Open();
                    using (var command = new OleDbCommand(sql, connection))
                    {
                        using (cancel.Register(delegate { try { command.Cancel(); } catch { } }))
                        using (OleDbDataReader reader = command.ExecuteReader())
                        {
                            while (!cancel.IsCancellationRequested && reader.Read())
                            {
                                string name = reader[0] as string, path = reader[1] as string;
                                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(path)) continue;
                                found.Add(new Result { Name = name, Path = path, Kind = Directory.Exists(path) ? "Folder" : "File" });
                            }
                        }
                    }
                }
            }
            catch { }
            if (cancel.IsCancellationRequested) return empty;

            return found.OrderBy(r => Rank(r.Name, query)).ToList();
        }
    }
}