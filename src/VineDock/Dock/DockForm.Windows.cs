// DockForm — Windows part.
// Split out of VineDockMain.cs. Same class, same members, no logic changes.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using SystemActions = VineWidget.SystemActions;

namespace VineDock
{
    sealed partial class DockForm : Form
    {
        void ShowPreview(Item it)
        {
            hoverSince = DateTime.MaxValue; // once per hover
            if (it.Kind == Kind.Folder)
            {
                Item dt = it;
                DownloadsFan fan = null;
                Program.Mark = "ShowPreview:new-fan"; fan = new DownloadsFan(Environment.ExpandEnvironmentVariables(it.Target), PointToScreen(new Point((int)(it.Rect.Left + it.Rect.Width / 2), CardAnchorY(it))), sp =>
                {
                    // The whole column from the icon down to the screen edge counts, so resting on the icon never closes the fan.
                    Item cur = items.FirstOrDefault(x => x.Key == dt.Key) ?? dt; Rectangle r = RectangleToScreen(Rectangle.Round(cur.Rect));
                    r.Inflate(8, 0);
                    r.Y -= 60; r.Height = Screen.FromPoint(sp).Bounds.Bottom - r.Y + 40;
                    return r.Contains(sp);
                }, () => { if (preview == fan) { preview = null; lastPreviewClose = DateTime.UtcNow; } });
                preview = fan;
                previewItem = it;
                Program.Mark = "ShowPreview:fan.Show"; fan.Show(); Program.Mark = "ShowPreview:fan-shown";
                return;
            }
            if (!SetCfg.GetBool("window-previews", true)) return; // hover previews can be switched off in Settings > Dock
            var live = it.Handles.Where(h => NativeMethods.IsWindow(h) && (NativeMethods.IsWindowVisible(h)||NativeMethods.IsIconic(h))).Distinct().ToList();
            if (live.Count < 1) { if(it.Kind==Kind.App)hoverSince=DateTime.UtcNow;return; }
            Point c = PointToScreen(new Point((int)(it.Rect.Left + it.Rect.Width / 2), CardAnchorY(it)));
            Item target = it;
            string appName = ItemNames.Display(it.Target, it.Label);
            if (string.IsNullOrWhiteSpace(appName)) appName = Path.GetFileNameWithoutExtension(it.Target);
            WindowPreview pv = null;
            pv = new WindowPreview(live, it.Icon, Zh.T(appName), c, FocusWindow, sp =>
            {
                Item current=items.FirstOrDefault(x=>x.Key==target.Key)??target;
                Rectangle r = RectangleToScreen(Rectangle.Round(current.Rect));
                r.Inflate(4, 20);
                return r.Contains(sp);
            }, () => { if (preview == pv) { preview = null; lastPreviewClose = DateTime.UtcNow; } });
            preview = pv;
            previewItem = it;
            pv.Show();
        }

        internal static bool IsWindowVisible(IntPtr h) { return NativeMethods.IsWindowVisible(h); }

        static int LiveWindowCount(Item it)
        {
            if (it == null || it.Handles == null) return 0;
            int n = 0;
            foreach (IntPtr h in it.Handles)
                if (NativeMethods.IsWindow(h) && NativeMethods.IsWindowVisible(h)) n++;
            return n;
        }

        static int MinimizedWindowCount(Item it)
        {
            if (it == null || it.Handles == null) return 0;
            int n = 0;
            foreach (IntPtr h in it.Handles) if (NativeMethods.IsWindow(h) && (NativeMethods.IsIconic(h) || WinUtil.Collapsed(h))) n++;
            return n;
        }

        static void FocusWindow(IntPtr target) { WinUtil.Focus(target); }

        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        // 1.0.0: when the user clicks a dock icon to minimize the foreground app, Windows normally activates
        // the next Z-order window. If that next window is a fullscreen game, the display mode flips, the game
        // recaptures the mouse and it looks like VineDock dragged the game back. Detect that case up front and
        // hand the foreground to the desktop shell before minimizing, so a minimize never pulls a game back.
        internal static bool IsFullscreenLike(IntPtr h)
        {
            if (h == IntPtr.Zero || !NativeMethods.IsWindow(h)) return false;
            if (WindowFullscreen.IsForced(h)) return true;
            if (Fullscreen.IsFullscreenThreat(h)) return true;
            IntPtr active = Fullscreen.ActiveWindow;
            if (active != IntPtr.Zero && (active == h || GetAncestor(active, 2) == GetAncestor(h, 2))) return true;
            return Fullscreen.CoversDisplay(h);
        }

        internal static IntPtr NextActivationCandidate(IntPtr h)
        {
            if (h == IntPtr.Zero || !NativeMethods.IsWindow(h)) return IntPtr.Zero;
            IntPtr root = GetAncestor(h, 2); if (root == IntPtr.Zero) root = h;
            for (IntPtr n = NativeMethods.GetWindow(root, 2); n != IntPtr.Zero; n = NativeMethods.GetWindow(n, 2)) // GW_HWNDNEXT
            {
                if (n == root || !NativeMethods.IsWindowVisible(n) || NativeMethods.IsIconic(n)) continue;
                int ex = NativeMethods.GetWindowLong(n, -20); // GWL_EXSTYLE
                if ((ex & 0x00000080) != 0) continue; // WS_EX_TOOLWINDOW
                if ((ex & 0x08000000) != 0) continue; // WS_EX_NOACTIVATE
                IntPtr owner = NativeMethods.GetWindow(n, 4); // GW_OWNER
                if (owner != IntPtr.Zero) continue;
                if (Fullscreen.IsShellSurface(n)) continue;
                return n;
            }
            return IntPtr.Zero;
        }

        // 1.0.0: do not stop at the first Z-order sibling. Windows' own activation picker skips
        // tool/owned/hidden windows with rules that can differ from ours; if ANY window behind the
        // one being minimized is a fullscreen/game window (including one currently minimized by an
        // exclusive-focused game), hand the foreground to the desktop shell before minimizing.
        internal static bool MinimizeWouldActivateFullscreen(IntPtr h)
        {
            if (h == IntPtr.Zero || !NativeMethods.IsWindow(h)) return false;
            IntPtr root = GetAncestor(h, 2); if (root == IntPtr.Zero) root = h;
            for (IntPtr n = NativeMethods.GetWindow(root, 2); n != IntPtr.Zero; n = NativeMethods.GetWindow(n, 2))
            {
                if (n == root) continue;
                if (Fullscreen.IsShellSurface(n)) continue;
                if (Fullscreen.IsFullscreenThreat(n)) return true;
            }
            IntPtr next = NextActivationCandidate(root);
            return next != IntPtr.Zero && IsFullscreenLike(next);
        }

        const int SW_SHOWMINNOACTIVE = 7;

        // 1.0.0: move the foreground to the desktop shell without injecting mouse/keyboard input.
        // SetForegroundWindow is tried first; if Windows refuses it because the shell is not an
        // allowed target from this process, SwitchToThisWindow(shell) is the fallback (the target is
        // always the desktop shell, never the game). Returns true when the shell owns the foreground.
        static bool HandOffToShell(IntPtr shell)
        {
            if (shell == IntPtr.Zero) shell = GetShellWindow();
            if (shell == IntPtr.Zero) return false;
            try { SetForegroundWindow(shell); } catch { }
            if (Win32.GetForegroundWindow() == shell) return true;
            try { SwitchToThisWindow(shell, false); } catch { }
            return Win32.GetForegroundWindow() == shell;
        }

        // 1.0.0: after an explicit minimize, watch the foreground for ~900 ms. Windows normally
        // activates the Z-order successor synchronously inside ShowWindow; if that successor is a
        // fullscreen game, pull the foreground back to the desktop shell immediately. A non-fullscreen
        // app that becomes foreground (e.g. the user Alt+Tabs during the window) ends the guard.
        static void StartMinimizeGuard(IntPtr root, IntPtr shell)
        {
            var t = new System.Threading.Thread(() =>
            {
                try
                {
                    int end = Environment.TickCount + 900;
                    int fixes = 0;
                    while (Environment.TickCount < end)
                    {
                        System.Threading.Thread.Sleep(12);
                        IntPtr cur = Win32.GetForegroundWindow();
                        if (cur == IntPtr.Zero) continue;
                        if (cur == shell || Fullscreen.IsShellSurface(cur)) return;
                        IntPtr curRoot = GetAncestor(cur, 2); if (curRoot == IntPtr.Zero) curRoot = cur;
                        if (curRoot == root)
                        {
                            // The minimized window itself is still foreground for a tick: move to desktop
                            // before Windows' async minimize picks the fullscreen successor.
                            if (NativeMethods.IsIconic(curRoot) || !NativeMethods.IsWindowVisible(curRoot))
                                HandOffToShell(shell);
                            continue;
                        }
                        if (Fullscreen.IsFullscreenThreat(curRoot) || IsFullscreenLike(curRoot))
                        {
                            Program.Log("MIN guard pullback " + fixes);
                            HandOffToShell(shell);
                            fixes++;
                            continue;
                        }
                        if (NativeMethods.IsWindowVisible(curRoot) && !NativeMethods.IsIconic(curRoot) && !WinUtil.Collapsed(curRoot))
                            return; // a normal app is in front: this was the intended successor
                    }
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        internal static bool ShouldHandoffBeforeMinimize(bool isForeground, bool gameModeOn, bool riskySuccessor)
        {
            return isForeground && !gameModeOn && riskySuccessor;
        }

        internal static int MinimizeSafeHandoffs;
        internal static int MinimizeSafeGuards;
        internal static int MinimizeSafeHandoffCount { get { return MinimizeSafeHandoffs; } }
        internal static int MinimizeSafeGuardCount { get { return MinimizeSafeGuards; } }

        internal static void MinimizeSafely(IntPtr h) { MinimizeSafely(h, false); }

        // Test seam: behaves as if the window owns the foreground even in a headless automation
        // session where GetForegroundWindow() returns 0. Production callers use the overload above.
        internal static void MinimizeSafelySimulatedForeground(IntPtr h) { MinimizeSafely(h, true); }

        static void MinimizeSafely(IntPtr h, bool assumeForeground)
        {
            if (h == IntPtr.Zero || !NativeMethods.IsWindow(h)) return;
            IntPtr root = GetAncestor(h, 2); if (root == IntPtr.Zero) root = h;
            IntPtr fg = Win32.GetForegroundWindow();
            IntPtr fgRoot = fg == IntPtr.Zero ? IntPtr.Zero : GetAncestor(fg, 2);
            bool isForeground = assumeForeground || fgRoot == root;
            if (!ShouldHandoffBeforeMinimize(isForeground, GameMode.On, MinimizeWouldActivateFullscreen(root)))
            {
                // 1.0.0: a background window must never ask Windows to pick a successor (SW_MINIMIZE can
            // activate the next Z-order window on the same thread). A foreground window with no
            // fullscreen threat keeps the normal Windows minimize transition so focus moves to the
            // ordinary next window as users expect; risky foreground minimizes were handled above.
                NativeMethods.ShowWindowAsync(root, isForeground ? SW_MINIMIZE : SW_SHOWMINNOACTIVE);
                return;
            }
            System.Threading.Interlocked.Increment(ref MinimizeSafeHandoffs);
            // Preview first (the window still owns the foreground), then move to the desktop shell before minimizing.
            MinimizedDock.CaptureForMinimize(root);
            IntPtr shell = GetShellWindow();
            bool handed = HandOffToShell(shell);
            Program.Log("MIN safe handoff=" + handed + " successor=" + MinimizeWouldActivateFullscreen(root));
            // SW_SHOWMINNOACTIVE avoids asking Windows to activate a Z-order successor; combined with the
            // foreground handoff above the desktop keeps focus even if the shell handoff was refused.
            NativeMethods.ShowWindowAsync(root, SW_SHOWMINNOACTIVE);
            System.Threading.Interlocked.Increment(ref MinimizeSafeGuards);
            StartMinimizeGuard(root, shell);
        }

        internal static void MinimizeSafely(IEnumerable<IntPtr> handles)
        {
            if (handles == null) return;
            var list = handles.Where(x => x != IntPtr.Zero && NativeMethods.IsWindow(x)).Distinct().ToList();
            if (list.Count == 0) return;
            IntPtr fg = Win32.GetForegroundWindow();
            IntPtr fgRoot = fg == IntPtr.Zero ? IntPtr.Zero : GetAncestor(fg, 2);
            foreach (IntPtr h in list) { IntPtr r = GetAncestor(h, 2); if (r != fgRoot && h != fgRoot) MinimizeSafely(h); }
            foreach (IntPtr h in list) { IntPtr r = GetAncestor(h, 2); if (r == fgRoot || h == fgRoot) MinimizeSafely(h); }
        }

        // Is the foreground window one of these handles (or a child / owned dialog of one)? Comparing only the
        // exact HWND misses Chromium child windows, modal dialogs and UWP frames, so the second Dock click used
        // to fall through to "bring forward" and never minimized those apps.
        static bool FrontMatchesHandles(IEnumerable<IntPtr> handles, IntPtr front)
        {
            if (front == IntPtr.Zero || handles == null) return false;
            IntPtr root = GetAncestor(front, 2);   // GA_ROOT
            IntPtr owner = GetAncestor(front, 3);  // GA_ROOTOWNER
            uint frontPid = 0;
            NativeMethods.GetWindowThreadProcessId(front, out frontPid);
            foreach (IntPtr h in handles)
            {
                if (!NativeMethods.IsWindow(h)) continue;
                if (h == front || h == root || h == owner) return true;
                if (frontPid != 0)
                {
                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(h, out pid);
                    if (pid == frontPid) return true; // a child window of the same app process
                }
            }
            return false;
        }

        static bool FrontMatchesItem(Item it, IntPtr front)
        {
            if (it == null) return false;
            if (front == IntPtr.Zero || front == GetShellWindow()) return false; // the desktop is not an app window
            if (FrontMatchesHandles(it.Handles, front)) return true;

            // Handles can be one refresh behind (especially right after launching). Fall back to the app identity
            // so a quick second click still minimizes instead of launching another instance.
            if (it.Kind != Kind.App || front == IntPtr.Zero) return false;
            uint pid = 0;
            NativeMethods.GetWindowThreadProcessId(front, out pid);
            string target = it.Target ?? "";
            if (target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) target = ResolveLnk(target);
            if (target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                string path = Proc.Path(pid);
                if (!string.IsNullOrEmpty(path) &&
                    (string.Equals(NormPath(path), NormPath(target), StringComparison.OrdinalIgnoreCase) ||
                     SameExecutableFamily(path, target))) return true;
            }
            string id = Pwa.IdOfTarget(it.Target);
            if (!string.IsNullOrEmpty(id))
            {
                string aumid = Pwa.AumidOfWindow(front);
                if (!string.IsNullOrEmpty(aumid) && string.Equals(aumid, id, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static List<IntPtr> VisibleUsableWindows(Item it)
        {
            var live = new List<IntPtr>();
            foreach (IntPtr h in it.Handles)
                if (IsUsableAppWindow(h) && NativeMethods.IsWindowVisible(h) && !NativeMethods.IsIconic(h) && !WinUtil.Collapsed(h))
                    live.Add(h);
            return live;
        }

        static IntPtr FirstMinimizedWindow(Item it)
        {
            foreach (IntPtr h in it.Handles)
                if (IsUsableAppWindow(h) && (NativeMethods.IsIconic(h) || WinUtil.Collapsed(h))) return h;
            return IntPtr.Zero;
        }

        static void RestoreMinimized(Item it)
        {
            IntPtr h = FirstMinimizedWindow(it);
            if (h != IntPtr.Zero) { NativeMethods.ShowWindowAsync(h, SW_RESTORE); FocusWindow(h); }
        }

        // A dock-side power button (1.8.1). It sits immediately right of the island and opens a
        // small menu instead of a window, so sleep / lock / restart / shut down are one click
        // away without keeping a power strip pinned on the desktop.
        ContextMenuStrip powerMenu;

        // ---- system strip: a wide slot inside the fixed dock ----
        void ShowArrangeModeMenu(Item it, int px, int py)
        {
            try
            {
                var menu = CreateToolMenu();
                ToolStripMenuItem header = new ToolStripMenuItem("整理方式");
                header.Enabled = false;
                header.Padding = new Padding(2, 3, 2, 3);
                menu.Items.Add(header);
                menu.Items.Add(new ToolStripSeparator());
                PopulateArrangeModes(menu,menu.Items,ShowArrangeResult,this);
                Point screen = PointToScreen(new Point(px, py));
                Size size = menu.PreferredSize;
                Rectangle area = Screen.FromPoint(screen).Bounds;
                int x = Math.Max(area.Left + 8, Math.Min(screen.X, area.Right - size.Width - 8));
                int y = screen.Y - size.Height - 8;
                if (y < area.Top + 8) y = screen.Y + 8;
                menu.Show(this, PointToClient(new Point(x, y)));
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        class LayoutActionItem : ToolStripMenuItem
        {
            protected override bool DismissWhenClicked { get { return false; } }
        }

        sealed class LayoutLockItem : LayoutActionItem
        {
            internal bool Unlocked;
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                var g=e.Graphics;
                var state=g.Save();
                try
                {
                    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    float u=Font.GetHeight(g)/16f;
                    g.TranslateTransform(10*u,Height/2f);
                    g.ScaleTransform(u,u);
                    using(var pen=new Pen(Unlocked?Color.FromArgb(114,223,190):Color.FromArgb(192,205,222),1.45f))
                    {
                        g.DrawRectangle(pen,0,-1,10,7);
                        g.DrawArc(pen,Unlocked?8:2,-7,6,7,180,180);
                        g.DrawLine(pen,8,-3.5f,8,-1);
                        if(!Unlocked)g.DrawLine(pen,2,-3.5f,2,-1);
                        g.DrawLine(pen,5,2,5,3.5f);
                    }
                }
                finally { g.Restore(state); }
            }
        }

        static void PopulateArrangeModes(ContextMenuStrip menu, ToolStripItemCollection items, Action<string> done, IWin32Window owner)
        {
            string current=DesktopIcons.SelectedMode;
            foreach(string mode in DesktopIcons.Modes)
            {
                string pickedMode=mode;
                items.Add(PowerItem((pickedMode==current ? "● " : "○ ")+DesktopIcons.ModeLabel(pickedMode),delegate
                {
                    menu.Close();
                    DesktopIcons.PickAndArrange(pickedMode,done);
                }));
            }
            items.Add(new ToolStripSeparator());
            items.Add(PowerItem(DesktopIcons.RestoreLabel(),delegate
            {
                menu.Close();
                DesktopIcons.Arrange("custom",done);
            }));
            if(DesktopIcons.CanUndoArrange)
            {
                items.Add(PowerItem("↶ 撤销上次整理（恢复整理前位置）",delegate
                {
                    menu.Close();
                    DesktopIcons.UndoLastArrange(done);
                }));
            }
            var gate=DesktopIcons.LayoutLock;
            var toggle=new LayoutLockItem { Padding=new Padding(2,3,2,3) };
            var save=new LayoutActionItem { Text="保存当前摆放为自定义", Padding=new Padding(2,3,2,3) };
            Action<bool> update=unlocked=>{
                if(toggle.IsDisposed || save.IsDisposed)return;
                toggle.Unlocked=unlocked;
                toggle.Text=unlocked?"　　 自定义布局已解锁 · 上锁":"　　 自定义布局已锁定 · 解锁";
                save.Enabled=unlocked;
                save.Invalidate();
                toggle.Invalidate();
            };
            items.Add(toggle);
            items.Add(save);
            var drop=(ToolStripDropDown)toggle.Owner;
            // WinForms raises ItemClicked then Closing before invoking Click for
            // a leaf item. Keep only the lock toggle open, including submenus.
            bool toggling=false;
            drop.ItemClicked+=(s,e)=>{ toggling=e.ClickedItem==toggle; };
            ToolStripDropDownClosingEventHandler keepOpen=(s,e)=>{
                if(toggling && e.CloseReason==ToolStripDropDownCloseReason.ItemClicked)
                    e.Cancel=true;
            };
            drop.Closing+=keepOpen;
            if(drop!=menu)menu.Closing+=keepOpen;
            toggle.Click+=delegate {
                toggling=false;
                gate.Unlocked=!gate.Unlocked;
            };
            save.Click+=delegate {
                DesktopIcons.CaptureCustom(owner,gate,delegate { menu.Close(); },done);
            };
            gate.Changed+=update;
            toggle.Disposed+=delegate {
                gate.Changed-=update;
                drop.Closing-=keepOpen;
                if(drop!=menu)menu.Closing-=keepOpen;
            };
            update(gate.Unlocked);
        }

        void ShowArrangeResult(string status)
        {
            if (IsDisposed || DesktopIcons.Arranging) return;
            ShowActionToast(status);
            RebuildSoon();
        }

        Timer toastTimer;
        internal void ShowActionToast(string text)
        {
            if (IsDisposed || string.IsNullOrEmpty(text)) return;
            if (toastTimer == null)
            {
                toastTimer = new Timer { Interval = 2700 };
                toastTimer.Tick += delegate {
                    toastTimer.Stop();
                    stripToast = null;
                    if (!IsDisposed && IsHandleCreated) Redraw();
                };
            }
            toastTimer.Stop();
            stripToast = text;
            stripToastUntil = DateTime.Now.AddSeconds(2.6);
            toastTimer.Start();
            Redraw();
        }

        Bitmap powerTile;
        Item PowerDockItem()
        {
            return new Item
            {
                Kind = Kind.App,
                Target = "@power",
                Section = -1,
                Label = "电源",
                // Same plate pipeline as every other fixed icon, so the button matches the row.
                Icon = powerTile ?? (powerTile=AppTileFor("@power",PowerDockIcon())),
                Fixed = true
            };
        }

        static Bitmap PowerDockIcon()
        {
            // 1.8.7: the button wears the finished artwork from the icon set (128 px, transparent
            // corners, already a full rounded square) instead of the hand-drawn stand-in. Tile()
            // detects a full tile and scales it edge to edge, so it lines up with the fixed row.
            try
            {
                using (Stream art = typeof(DockForm).Assembly.GetManifestResourceStream("PowerDockArt.png"))
                {
                    if (art != null)
                    {
                        // Bitmap keeps the stream alive internally, so hand back a detached copy.
                        using (var loaded = new Bitmap(art)) return new Bitmap(loaded);
                    }
                }
            }
            catch { }
            // Fallback: the drawn mark, used only if the embedded artwork is missing.
            // No cached instance: Tile() takes ownership and disposes what it is handed, so a cached
            // bitmap came back already dead on the next rebuild and killed the dock. This runs once
            // per dock rebuild, which is far too rare to be worth caching.
            var bmp = new Bitmap(96, 96);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                var box = new RectangleF(2f, 2f, 92f, 92f);
                float radius = 21f;
                using (var path = new GraphicsPath())
                {
                    path.AddArc(box.X, box.Y, radius, radius, 180f, 90f);
                    path.AddArc(box.Right - radius, box.Y, radius, radius, 270f, 90f);
                    path.AddArc(box.Right - radius, box.Bottom - radius, radius, radius, 0f, 90f);
                    path.AddArc(box.X, box.Bottom - radius, radius, radius, 90f, 90f);
                    path.CloseFigure();
                    using (var bg = new LinearGradientBrush(new Rectangle(0, 0, 96, 96),
                        Color.FromArgb(255, 62, 70, 82), Color.FromArgb(255, 38, 45, 56), 90f))
                        g.FillPath(bg, path);
                    using (var edge = new Pen(Color.FromArgb(40, 255, 255, 255), 1f))
                        g.DrawPath(edge, path);
                }
                // The same power mark the widget uses: a ring with a gap at the top and a stem
                // through it, drawn thick enough to read at 48 px.
                using (var pen = new Pen(Color.FromArgb(255, 236, 242, 248), 7f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, new RectangleF(30f, 30f, 36f, 36f), -50f, 280f);
                    g.DrawLine(pen, 48f, 24f, 48f, 47f);
                }
            }
            return bmp;
        }

        DateTime powerMenuClosedAt = DateTime.MinValue;
        IntPtr powerMouseHook;
        LowLevelMouseProc powerMouseProc;

        delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        static extern IntPtr GetModuleHandle(string lpModuleName);

        // A drop-down opens as its own popup window, so testing the parent's rectangle alone
        // treated every press on a sub menu as a press outside the menu: the hook closed the
        // menu on the mouse-down, the item never got its click, and the countdown / shutdown
        // presets and the typed fields looked like dead buttons. The whole visible tree has to
        // be consulted before a press counts as "outside".
        static bool InsideMenuTree(ToolStripDropDown menu, Point pt)
        {
            if (menu == null || menu.IsDisposed || !menu.Visible) return false;
            if (menu.RectangleToScreen(menu.ClientRectangle).Contains(pt)) return true;
            foreach (ToolStripItem item in menu.Items)
            {
                if (item == null || item.IsDisposed) continue;
                ToolStripDropDownItem di = item as ToolStripDropDownItem;
                if (di == null || !di.HasDropDownItems) continue;
                if (InsideMenuTree(di.DropDown, pt)) return true;
            }
            return false;
        }

        // Any press outside the menu closes it, including presses that land on the topmost dock or
        // on a widget card. A low level mouse hook fires on the press itself, so the popup cannot
        // swallow the click the way a polling timer can.
        void StartPowerMenuWatch()
        {
            if (powerMouseHook != IntPtr.Zero) return;
            powerMouseProc = delegate(int nCode, IntPtr wParam, IntPtr lParam)
            {
                if (nCode >= 0 && (int)wParam == 0x0201) // WM_LBUTTONDOWN
                {
                    var watched = powerMenu;
                    int mx = System.Runtime.InteropServices.Marshal.ReadInt32(lParam, 0);
                    int my = System.Runtime.InteropServices.Marshal.ReadInt32(lParam, 4);
                    try
                    {
                        BeginInvoke((Action)delegate
                        {
                            if (watched == null || watched != powerMenu || !watched.Visible) return;
                            if (InsideMenuTree(powerMenu, new Point(mx, my))) return;
                            powerMenu.Close();
                        });
                    }
                    catch { }
                }
                return CallNextHookEx(powerMouseHook, nCode, wParam, lParam);
            };
            powerMouseHook = SetWindowsHookEx(14, powerMouseProc, GetModuleHandle(null), 0);
        }

        void StopPowerMenuWatch()
        {
            if (powerMouseHook == IntPtr.Zero) return;
            UnhookWindowsHookEx(powerMouseHook);
            powerMouseHook = IntPtr.Zero;
            powerMouseProc = null;
        }

        // All three dock menus share one owner and one outside-click watcher.
        ContextMenuStrip CreateToolMenu()
        {
            var previous = powerMenu;
            if (previous != null && !previous.IsDisposed)
            {
                if (previous.Visible) previous.Close();
                else previous.Dispose();
            }
            var menu = new ContextMenuStrip {
                ShowImageMargin = false, ShowCheckMargin = false,
                Font = Typography.Text(10f), Padding = new Padding(0, 6, 0, 6)
            };
            if (!SystemInformation.HighContrast)
            {
                menu.BackColor = Color.FromArgb(32, 38, 48);
                menu.ForeColor = Color.FromArgb(238, 242, 248);
                menu.Renderer = new PowerMenuRenderer();
            }
            powerMenu = menu;
            menu.Opened += delegate { StartPowerMenuWatch(); };
            menu.Closed += delegate {
                if (powerMenu == menu)
                {
                    powerMenu = null;
                    powerMenuClosedAt = DateTime.Now;
                    StopPowerMenuWatch();
                }
                // The click handler can still run after Closed. Dispose this instance next turn.
                if (IsHandleCreated && !Disposing && !IsDisposed)
                    BeginInvoke((Action)menu.Dispose);
                else menu.Dispose();
            };
            return menu;
        }

        static ToolStripMenuItem PowerItem(string text, EventHandler onClick)
        {
            var item = new ToolStripMenuItem(text, null, onClick);
            item.Padding = new Padding(2, 3, 2, 3);
            return item;
        }

        static readonly int[] CountdownMinutes = { 5, 10, 15, 25, 45, 60 };
        static readonly int[] ShutdownMinutes = { 30, 60, 120 };

        ToolStripMenuItem TimeMenu(ContextMenuStrip menu, bool shutdown)
        {
            if (shutdown && SystemActions.ShutdownRunning)
                return PowerItem("取消定时关机 " + SystemActions.ShutdownFieldText, delegate { SystemActions.CancelShutdown(null); });
            if (!shutdown && SystemActions.TimerRunning)
                return PowerItem("暂停倒计时 " + SystemActions.TimerText, delegate { SystemActions.PauseTimer(); });

            var item = PowerItem(shutdown ? "定时关机" : "倒计时", null);
            var drop = (ToolStripDropDownMenu)item.DropDown;
            drop.ShowImageMargin = drop.ShowCheckMargin = false;
            drop.BackColor = menu.BackColor;
            drop.ForeColor = menu.ForeColor;
            drop.Renderer = menu.Renderer;
            drop.Font = menu.Font;
            drop.Padding = new Padding(0, 4, 0, 4);
            drop.MinimumSize = new Size(206, 0);

            var input = new TextBox {
                BorderStyle = BorderStyle.FixedSingle, Font = Typography.Text(9.5f),
                Text = shutdown ? SystemActions.ShutdownInput : SystemActions.TimerInput,
                TextAlign = HorizontalAlignment.Center, MaxLength = 8,
                AccessibleName = shutdown ? "定时关机时长" : "倒计时时长"
            };
            if (!SystemInformation.HighContrast)
            {
                input.BackColor = Color.FromArgb(48, 56, 70);
                input.ForeColor = menu.ForeColor;
            }
            Color normal = input.ForeColor;
            input.TextChanged += delegate { input.ForeColor = normal; };
            input.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Escape) return;
                e.SuppressKeyPress = true;
                if (e.KeyCode == Keys.Escape || ApplyTimeInput(shutdown, input.Text))
                {
                    menu.Close();
                    return;
                }
                if (!SystemInformation.HighContrast) input.ForeColor = Color.LightSalmon;
                input.SelectAll();
            };
            drop.Items.Add(new ToolStripControlHost(input) {
                AutoSize = false, Margin = new Padding(6, 4, 6, 4), Size = new Size(186, 28)
            });
            drop.Items.Add(new ToolStripSeparator());
            foreach (int minutes in shutdown ? ShutdownMinutes : CountdownMinutes)
            {
                string value = minutes.ToString(System.Globalization.CultureInfo.InvariantCulture);
                drop.Items.Add(PowerItem(value + (shutdown ? " 分钟后关机" : " 分钟"),
                    delegate { ApplyTimeInput(shutdown, value); }));
            }
            return item;
        }

        bool ApplyTimeInput(bool shutdown, string text)
        {
            if (shutdown)
            {
                int minutes;
                if (!SystemActions.TryParseShutdownValue(text, out minutes))
                {
                    ShowActionToast("定时关机请输入 1 至 1440 分钟");
                    return false;
                }
                if (!SystemActions.ApplyShutdownForMinutes(minutes)) return false;
                ShowActionToast("定时关机 " + SystemActions.ShutdownFieldText + " 已设置");
            }
            else
            {
                TimeSpan duration;
                if (!SystemActions.TryParseDuration(text, out duration))
                {
                    ShowActionToast("倒计时请输入 1 秒至 60 分钟");
                    return false;
                }
                SystemActions.SetTimer(duration);
                ShowActionToast("倒计时 " + SystemActions.TimerText + " 已开始");
            }
            return true;
        }

        void ShowPowerMenu(Item it)
        {
            try
            {
                Point screen = PointToScreen(new Point((int)(it.Rect.X + it.Rect.Width / 2f), (int)it.Rect.Y));
                var menu = CreateToolMenu();
                menu.Items.Add(TimeMenu(menu, false));
                menu.Items.Add(TimeMenu(menu, true));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(PowerItem("睡眠", delegate { PowerActions.Sleep(); }));
                menu.Items.Add(PowerItem("锁定", delegate { SystemActions.LockScreen(); }));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(PowerItem("重启", delegate { SystemActions.RestartComputer(); }));
                menu.Items.Add(PowerItem("关机", delegate { SystemActions.ShutdownComputer(); }));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(PowerItem("退出 VineDock", delegate { SystemActions.ConfirmExit(); }));

                Size size = menu.PreferredSize;
                Rectangle area = Screen.FromPoint(screen).Bounds;
                int x = screen.X - size.Width / 2;
                if (x + size.Width > area.Right - 8) x = area.Right - size.Width - 8;
                if (x < area.Left + 8) x = area.Left + 8;
                // The dock itself is topmost, so an ownerless popup ends up underneath it. Owning the
                // menu by the dock is what makes it actually visible.
                Point at = new Point(x, Math.Max(area.Top + 8, screen.Y - size.Height - 8));
                menu.Show(this, PointToClient(at));
            }
            catch (Exception ex) { Program.Log(ex); }
        }

        // Win+1..9: the first nine normal pinned dock entries, then running-only apps. Mirrors Windows'
        // taskbar numbering without counting the fixed system strip / island / power cluster.
        internal bool ActivateSlot(int index)
        {
            if (index < 0 || index > 8) return false;
            var slots = new List<Item>();
            foreach (Item it in items)
                if (it.Entry != null && it.Section == 0 && it.Kind != Kind.Start && it.Kind != Kind.Launchpad && it.Kind != Kind.Mission)
                    slots.Add(it);
            foreach (Item it in items)
                if (it.Section == 4 && it.Kind == Kind.App) slots.Add(it);
            if (index >= slots.Count) return false;
            Item target = slots[index];
            lastActKey = target.Key;
            lastActAt = DateTime.Now;
            Program.Log("Win+" + (index + 1) + " -> " + target.Target);
            Activate(target);
            return true;
        }

        void Activate(Item it)
        {
            Program.Mark = "Activate";
            if(it.Kind==Kind.Bundle) { ShowBundle(it,new Point((int)(it.Rect.Left+it.Rect.Width/2),(int)it.Rect.Top),false); return; }
            if (string.Equals(it.Target, "@power", StringComparison.OrdinalIgnoreCase))
            {
                // Second press closes it; the press that already dismissed it must not reopen it.
                if (powerMenu != null && powerMenu.Visible)
                {
                    // A press that lands inside the open menu belongs to the menu. Closing here would
                    // swallow the row click, so the menu would look dead.
                    Point cursorNow = Cursor.Position;
                    if (powerMenu.RectangleToScreen(powerMenu.ClientRectangle).Contains(cursorNow)) return;
                    powerMenu.Close();
                    return;
                }
                if ((DateTime.Now - powerMenuClosedAt).TotalMilliseconds < 320) return;
                it.BounceVelocity = LaunchSpeed * 0.45;
                ShowPowerMenu(it);
                return;
            }
            if (string.Equals(it.Target, "@system", StringComparison.OrdinalIgnoreCase))
            {
                // The strip is split by x in OnMouseUp; a command-line/trigger activation carries no
                // position, so it does nothing rather than guessing a tile.
                return;
            }
            if (string.Equals(it.Target, "@island", StringComparison.OrdinalIgnoreCase))
            {
                IslandApp.Toggle();
                it.BounceVelocity = LaunchSpeed * 0.45;
                RebuildSoon();
                return;
            }
            if (VineWidgetApp.IsTarget(it.Target))
            {
                VineWidgetApp.Open();
                it.BounceVelocity = LaunchSpeed * 0.45;
                RebuildSoon();
                return;
            }
            // The dock's own icon must never launch a second VineDock.exe. That used to trigger
            // the duplicate-instance cleanup, which killed the visible dock and left the new copy
            // hidden behind the single-instance mutex. Treat it as "bring the dock forward".
            if (IsDockMainTarget(it.Target))
            {
                if (!ShowDockOn) SetDockVisible(true);
                try
                {
                    if (!Visible) Show();
                    FitCanvas();
                    KeepOnTop(this);
                    Redraw();
                }
                catch { }
                it.BounceVelocity = LaunchSpeed * 0.45;
                RebuildSoon();
                return;
            }
            if (it.Target == UacTarget)
            {
                // Surface only on an explicit click of the "User Account Control" dock item.
                SurfaceUac(new Dictionary<string, List<IntPtr>> { { UacTarget, it.Handles ?? new List<IntPtr>() } }, true);
                it.BounceVelocity = LaunchSpeed * 0.45;
                RebuildSoon();
                return;
            }
            if (it.Kind == Kind.Minimized)
            {
                IntPtr mh = it.Handles.Count > 0 ? it.Handles[0] : IntPtr.Zero;
                if (mh != IntPtr.Zero && NativeMethods.IsWindow(mh)) { NativeMethods.ShowWindowAsync(mh, SW_RESTORE); FocusWindow(mh); }
                RebuildSoon();
                return;
            }
            if (it.Kind == Kind.Folder)
            {
                // Clicking a folder stack opens its fan (or folds it back when it is already open); "Open in Explorer" sits at the fan's top.
                bool wasOpen = preview is DownloadsFan && previewItem != null && previewItem.Key == it.Key;
                Program.Mark = "Activate:closing-preview"; if (preview != null) preview.Close(); Program.Mark = "Activate:preview-closed";
                if (!wasOpen) { ShowPreview(it); if (preview is DownloadsFan) ((DownloadsFan)preview).Pinned = true; }
                return;
            }
            Program.Mark = "Activate:closing-preview"; if (preview != null) preview.Close(); Program.Mark = "Activate:preview-closed";
            // Clicking a dock item while Launchpad or Mission Control is open closes it, then the item opens as usual.
            if (it.Kind != Kind.Mission && it.Kind != Kind.Launchpad) MissionControl.DismissForLaunch();

            if (it.Kind == Kind.Start)
            {
                HotkeyHook.TapWindowsKey();
                return;
            }
            if (it.Kind == Kind.Launchpad) { MissionControl.Toggle(true); return; }
            if (it.Kind == Kind.Trash) { RecycleBin.Open(); it.BounceVelocity = LaunchSpeed * 0.7; return; }
            // Settings and Mirror are built-in panels, not normal apps. Never let the generic
            // app click path minimize them or the dock when they share VineDock.exe as target.
            if (IsSettingsTarget(it.Target))
            {
                SettingsForm.ShowSettings();
                it.BounceVelocity = LaunchSpeed * 0.45;
                return;
            }
            if (IsMirrorTarget(it.Target))
            {
                MirrorForm.Open();
                it.BounceVelocity = LaunchSpeed * 0.45;
                return;
            }
            if (it.Kind == Kind.Split)
            {
                // Bring the whole split-view forward together; clicking it again while it is in front minimizes it.
                var live = it.Handles.Where(h => NativeMethods.IsWindow(h)).ToList();
                bool frontSplit = FrontMatchesHandles(live, Win32.GetForegroundWindow());
                bool showing = live.Any(h => !NativeMethods.IsIconic(h));
                if (frontSplit && showing) { MinimizeSafely(live); }
                else WinUtil.Focus(Enumerable.Reverse(live).ToArray()); // restores each to its snapped slot
                return;
            }

            // Clicking the icon of the app that is in front minimizes its visible windows (the genie effect plays);
            // otherwise the app's window is restored if needed and brought forward. Check the front window *before*
            // restoring a minimized second window: otherwise an app with one visible + one minimized window would
            // restore the minimized one on every click instead of minimizing the visible app.
            Program.Mark = "Activate:minimize-check " + it.Target;
            IntPtr front = Win32.GetForegroundWindow();
            bool frontIsItem = FrontMatchesItem(it, front);
            if (frontIsItem)
            {
                var live = VisibleUsableWindows(it);
                IntPtr frontRoot = front == IntPtr.Zero ? IntPtr.Zero : GetAncestor(front, 2); // GA_ROOT
                if (frontRoot != IntPtr.Zero && NativeMethods.IsWindow(frontRoot) &&
                    NativeMethods.IsWindowVisible(frontRoot) && !NativeMethods.IsIconic(frontRoot) && !WinUtil.Collapsed(frontRoot) && !live.Contains(frontRoot))
                    live.Add(frontRoot);
                if (live.Count > 0)
                {
                    Program.Mark = "Activate:minimize " + it.Target;
                    MinimizeSafely(live);
                    return;
                }
                if (front != IntPtr.Zero && NativeMethods.IsWindow(front) && !NativeMethods.IsIconic(front) && !WinUtil.Collapsed(frontRoot != IntPtr.Zero ? frontRoot : front))
                {
                    MinimizeSafely(frontRoot != IntPtr.Zero ? frontRoot : front);
                    return;
                }
            }

            IntPtr target = IntPtr.Zero;
            foreach (IntPtr h in it.Handles)
            {
                if (IsUsableAppWindow(h) && NativeMethods.IsWindowVisible(h) && !NativeMethods.IsIconic(h) && !WinUtil.Collapsed(h)) { target = h; break; }
            }

            // A web app whose window was not matched to this icon: find it by id so a second click still minimizes.
            if (target == IntPtr.Zero && it.Kind == Kind.App && Pwa.IsWebAppId(Pwa.IdOfTarget(it.Target)))
            {
                IntPtr w = Pwa.FindWindow(Pwa.IdOfTarget(it.Target));
                if (w != IntPtr.Zero)
                {
                    if (FrontMatchesHandles(new[] { w }, front) && !NativeMethods.IsIconic(w)) { MinimizeSafely(w); return; }
                    target = w;
                }
            }

            if (target != IntPtr.Zero)
            {
                Program.Mark = "Activate:focus " + it.Target;
                WinUtil.Focus(target);
                return;
            }

            // No visible window: a minimized window is the only usable target, so restore it.
            IntPtr restore = FirstMinimizedWindow(it);
            if (restore != IntPtr.Zero)
            {
                Program.Mark = "Activate:restore-minimized " + it.Target;
                WinUtil.Focus(restore);
                RebuildSoon();
                return;
            }

            if (it.Kind == Kind.App && it.BackgroundOnly)
            {
                // Douyin can keep a title-less black warm-up skeleton alive after its real window is gone. Clicking
                // the dot must start the real app instead of silently doing nothing.
                if (IsDouyinTarget(it.Target))
                {
                    Program.Mark = "Activate:douyin-warmup-relaunch " + it.Target;
                    KillBlankDouyin();
                    if (Pwa.Launch(it.Target))
                    {
                        it.LaunchStart = DateTime.Now;
                        it.BounceVelocity = LaunchSpeed;
                        refreshTimer.Interval = 500;
                    }
                    return;
                }
                // The process is alive but all of its windows were filtered as helper/skeleton windows. Clicking the icon
                // must open the app again (single-instance apps reveal their real window) instead of doing nothing.
                Program.Mark = "Activate:background-relaunch " + it.Target;
                if (Pwa.Launch(it.Target))
                {
                    it.LaunchStart = DateTime.Now;
                    it.BounceVelocity = LaunchSpeed * 0.7;
                    refreshTimer.Interval = 500;
                }
                return;
            }

            if (IsDouyinTarget(it.Target))
            {
                Program.Mark = "Activate:douyin-warmup-clear " + it.Target;
                KillBlankDouyin();
            }

            Program.Mark = "Activate:launch " + it.Target;
            if (!Pwa.Launch(it.Target)) return; // a web app that is already open is raised, not started again

            // Only apps get the launch bounce; folders and links just open.
            if (it.Kind == Kind.App)
            {
                it.LaunchStart = DateTime.Now;
                it.BounceVelocity = LaunchSpeed;
                refreshTimer.Interval = 500; // notice the new window quickly so the bounce stops on time
            }
            else
            {
                it.BounceVelocity = LaunchSpeed * 0.7; // one short acknowledgement bounce
            }
        }


    }
}
