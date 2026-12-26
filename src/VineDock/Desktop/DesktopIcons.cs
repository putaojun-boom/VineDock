using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    // Hides the Explorer desktop icon list without touching the files, the wallpaper or any icon coordinate.
    // It is a visual state of the desktop list view only, so a right-click on the desktop still works.
    static class DesktopIcons
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool erase);
        [DllImport("user32.dll")] static extern bool UpdateWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern IntPtr GetWindowLong32(IntPtr hWnd, int nIndex);

        struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        const int SW_HIDE = 0, SW_SHOW = 5;
        const int LVM_GETITEMCOUNT = 0x1004;
        const int LVM_GETITEMSPACING = 0x1033;

        public static volatile bool Arranging;
        public static volatile bool Capturing;
        public static string ArrangeText = "";
        public static string LastArrangeInfo = "";
        public static bool LastAutoArrange;
        const string CustomOrderKey = "deskicons-custom-snapshot-v2";
        const string CustomLayoutKey = "deskicons-custom-snapshot-v3";
        const string LastLayoutKey = "deskicons-last-layout";
        const string ArrangeModeKey = "deskicons-arrange-mode";

        // 1.0.17 C04: positions captured right before the last successful arrange, kept in memory only.
        // Undo is offered for a short window after the operation; after a restart it is explicitly unavailable.
        static string[] undoArrangeNames;
        static Point[] undoArrangePositions;
        static long undoArrangeAtTicks;
        public static readonly TimeSpan ArrangeUndoWindow = TimeSpan.FromSeconds(120);
        public static bool CanUndoArrange
        {
            get
            {
                if (undoArrangeNames == null || undoArrangePositions == null || undoArrangeNames.Length == 0 || undoArrangeNames.Length != undoArrangePositions.Length) return false;
                long age = DateTime.UtcNow.Ticks - System.Threading.Interlocked.Read(ref undoArrangeAtTicks);
                return age >= 0 && age <= ArrangeUndoWindow.Ticks;
            }
        }
        static void RememberArrangeUndo(string[] names, Point[] positions)
        {
            if (names == null || positions == null || names.Length != positions.Length) return;
            undoArrangePositions = (Point[])positions.Clone();
            undoArrangeNames = (string[])names.Clone();
            System.Threading.Interlocked.Exchange(ref undoArrangeAtTicks, DateTime.UtcNow.Ticks);
        }
        static void ClearArrangeUndo()
        {
            undoArrangeNames = null;
            undoArrangePositions = null;
            System.Threading.Interlocked.Exchange(ref undoArrangeAtTicks, 0);
        }

        // 3.3.17: exact custom layout snapshot (name + point + canvas size for every icon).
        // Restoring writes every icon back to its saved coordinate instead of reflowing the
        // row-major order into an auto-computed grid, so a hand-made 5-row / 12-column layout
        // survives switching to any other style and back.
        internal sealed class CustomLayout
        {
            public string[] Names;
            public Point[] Points;
            public int Width;
            public int Height;
        }

        // A restore is read-only with respect to the user's saved snapshot.
        public static readonly string[] Modes = { "center", "custom", "name", "type", "recent", "classic" };
        public static readonly string[] ModeLabels = { "居中网格", "自定义", "按名称 · 顶部横排", "按类型 · 对称分区", "按修改时间 · 右下最新", "Windows 经典 · 右侧竖排" };

        public static string NormalizeMode(string mode)
        {
            if (!string.IsNullOrEmpty(mode))
            {
                string probe = mode.Trim();
                for (int i = 0; i < Modes.Length; i++)
                    if (string.Equals(Modes[i], probe, StringComparison.OrdinalIgnoreCase)) return Modes[i];
            }
            return "center";
        }

        public static string ModeLabel(string mode)
        {
            return ModeLabels[Array.IndexOf(Modes, NormalizeMode(mode))];
        }

        public static string SelectedMode
        {
            get { try { return NormalizeMode(SetCfg.Get("deskicons-arrange-mode")); } catch { return "center"; } }
        }

        public static int ModeIndex
        {
            get { return Math.Max(0, Array.IndexOf(Modes, SelectedMode)); }
        }

        public static bool SetMode(string mode)
        {
            if(Arranging || Capturing)return false;
            return StoreMode(NormalizeMode(mode));
        }

        static bool StoreMode(string m)
        {
            try {
                SetCfg.StoreOptions(new Dictionary<string,string>{{ArrangeModeKey,m=="center"?null:m}});
                return SelectedMode==m;
            } catch(Exception ex){VineWidget.Config.Log("Icon mode save failed "+ex.GetType().Name);return false;}
        }

        sealed class LayoutError : Exception {internal LayoutError(string text):base(text){}}
        internal static CustomLayout LoadSavedLayout()
        {
            SetCfg.ForgetMemo();
            string raw=SetCfg.Get(CustomLayoutKey);
            if(string.IsNullOrWhiteSpace(raw))
                throw new LayoutError("没有可用的布局，请先保存当前摆放");
            var layout=DecodeCustomLayout(raw);
            if(layout==null || layout.Width<1 || layout.Height<1)
                throw new LayoutError("无法读取已保存的布局，未改动桌面");
            return layout;
        }
        internal static string RestoreLabel(){
            var saved=DecodeCustomLayout(SetCfg.Get(CustomLayoutKey));
            return saved==null?"恢复自定义布局（暂无可用记录）":"恢复自定义布局（"+saved.Names.Length+" 个图标）";
        }
        internal static bool SameLayout(string[] names, Point[] expected,string[] actualNames,Point[] actual){
            if(names==null || actualNames==null || actual==null || expected==null ||
               names.Length!=expected.Length || names.Length!=actualNames.Length || names.Length!=actual.Length)return false;
            var slots=new Dictionary<string,List<Point>>(StringComparer.Ordinal);
            for(int i=0;i<names.Length;i++){
                if(string.IsNullOrWhiteSpace(names[i]))return false;
                List<Point> points;
                if(!slots.TryGetValue(names[i],out points))slots[names[i]]=points=new List<Point>();
                points.Add(expected[i]);
            }
            for(int i=0;i<actual.Length;i++){
                List<Point> points;
                if(actualNames[i]==null || !slots.TryGetValue(actualNames[i],out points) || !points.Remove(actual[i]))return false;
            }
            return true;
        }
        static bool IsAutoArrange(IntPtr list)
        {
            try
            {
                const int GWL_STYLE = -16;
                const int LVS_AUTOARRANGE = 0x0100;
                long style = IntPtr.Size == 8
                    ? GetWindowLongPtr64(list, GWL_STYLE).ToInt64()
                    : GetWindowLong32(list, GWL_STYLE).ToInt64();
                return (style & LVS_AUTOARRANGE) != 0;
            }
            catch { return false; }
        }

        // The card must reflect the user's choice even on a desktop where Explorer switches
        // SHELLDLL_DefView between Progman and WorkerW while we repaint.
        static bool hiddenChoice;

        static IntPtr DefView()
        {
            IntPtr p = FindWindow("Progman", null);
            IntPtr d = FindWindowEx(p, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (d != IntPtr.Zero) return d;
            IntPtr w = IntPtr.Zero;
            while ((w = FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero)
            {
                IntPtr x = FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (x != IntPtr.Zero) return x;
            }
            return IntPtr.Zero;
        }

        static IntPtr ListView()
        {
            IntPtr d = DefView();
            return d == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(d, IntPtr.Zero, "SysListView32", null);
        }

        public static bool Hidden
        {
            get
            {
                if (hiddenChoice) return true;
                IntPtr l = ListView();
                return l != IntPtr.Zero && !IsWindowVisible(l);
            }
        }

        public static void Hide()
        {
            hiddenChoice = true;
            IntPtr l = ListView();
            if (l == IntPtr.Zero) return;
            // Do not ShowWindow(SW_HIDE) the Explorer list view: hiding/re-showing it can make
            // Explorer rebuild the item layout and move the user's desktop icons. An empty
            // window region removes it from painting and hit-testing without touching layout.
            IntPtr empty = CreateRectRgn(0, 0, 0, 0);
            if (empty == IntPtr.Zero) return;
            if (SetWindowRgn(l, empty, true) == 0) DeleteObject(empty);
        }

        public static void Show()
        {
            hiddenChoice = false;
            IntPtr l = ListView();
            if (l == IntPtr.Zero) return;
            // Remove the empty region; Explorer keeps every icon at its existing coordinate.
            SetWindowRgn(l, IntPtr.Zero, true);
        }

        // A user request moves shell items in one batch. It never moves files.
        public static void Arrange(Action<string> done)
        {
            Arrange(SelectedMode, done);
        }

        public static void Arrange(string mode, Action<string> done)
        {
            QueueArrange(mode,false,done);
        }

        public static void PickAndArrange(string mode, Action<string> done)
        {
            QueueArrange(mode,true,done);
        }

        static void QueueArrange(string mode, bool remember, Action<string> done)
        {
            if (Arranging || Capturing) { if (done != null) done("正在处理桌面图标，请稍候"); return; }
            mode = NormalizeMode(mode);
            SynchronizationContext ui = SynchronizationContext.Current;
            Arranging = true;
            ArrangeText = "正在整理…";
            if (done != null) done(ArrangeText);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string result;
                try
                {
                    int count = ArrangeNow(mode);
                    if (count <= 0) result = "桌面上没有图标";
                    else if (mode == "center") result = "已整理 " + count + " 个图标";
                    else if (mode == "custom") result = "已恢复自定义布局，已核对 " + count + " 个图标";
                    else result = "已按“" + ModeLabel(mode) + "”整理 " + count + " 个图标";
                    // Only commit a choice that was actually applied. Reselecting a
                    // mode must still run ArrangeNow, even if the preference is unchanged.
                    if(count>0 && remember && SelectedMode!=mode && !StoreMode(mode))
                        result+="（未能记住本次选择）";
                }
                catch (Exception ex)
                {
                    try { VineWidget.Config.Log("Arrange desktop icons failed: " + ex); } catch { }
                    result = ex is LayoutError ? ex.Message : "整理未完成，请检查桌面状态";
                }
                Arranging = false;
                ArrangeText = result;
                PostResult(ui, done, result);
            });
        }

        // 1.0.17 C04: undo the last arrange by writing every icon back to its pre-arrange coordinate.
        // Only available within ArrangeUndoWindow and only in this run (never persisted across restarts).
        public static void UndoLastArrange(Action<string> done)
        {
            if (Arranging || Capturing) { if (done != null) done("正在处理桌面图标，请稍候"); return; }
            if (!CanUndoArrange) { if (done != null) done("没有可撤销的整理（仅整理后 2 分钟内、重启前可撤销）"); return; }
            string[] names0 = undoArrangeNames;
            Point[] positions0 = undoArrangePositions;
            SynchronizationContext ui = SynchronizationContext.Current;
            Arranging = true;
            ArrangeText = "正在撤销整理…";
            if (done != null) done(ArrangeText);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string result;
                try
                {
                    IntPtr l = ListView();
                    if (l == IntPtr.Zero) throw new LayoutError("未找到桌面图标区域，未撤销");
                    int count = (int)SendMessage(l, LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero);
                    if (count <= 0) throw new LayoutError("桌面上没有图标，未撤销");
                    string[] names; Point[] current;
                    ReadCustomInputs(l, count, out current, out names);
                    ValidateSnapshotNames(names);
                    if (names0.Length != count) throw new LayoutError("图标数量已变化，无法撤销上次整理");
                    var map = new Dictionary<string, Point>(StringComparer.Ordinal);
                    for (int i = 0; i < names0.Length; i++) map[names0[i]] = positions0[i];
                    var targets = new Point[count];
                    for (int k = 0; k < count; k++)
                    {
                        Point p;
                        if (!map.TryGetValue(names[k], out p)) throw new LayoutError("桌面图标已发生变化（新增或改名），无法撤销上次整理");
                        targets[k] = p;
                    }
                    int applied = ApplyAndVerify(l, names, current, targets, true, true);
                    ClearArrangeUndo();
                    LastArrangeInfo += " undo=1";
                    try { VineWidget.Config.Log("UndoLastArrange " + LastArrangeInfo); } catch { }
                    result = "已撤销整理，恢复 " + applied + " 个图标到整理前的位置";
                }
                catch (Exception ex)
                {
                    try { VineWidget.Config.Log("Undo arrange failed: " + ex); } catch { }
                    result = ex is LayoutError ? ex.Message : "撤销整理未完成，请检查桌面状态";
                }
                Arranging = false;
                ArrangeText = result;
                PostResult(ui, done, result);
            });
        }

        // One lock for the running dock. Closing a menu must not consume an
        // unlock. The writer requires a separate, single-use confirmation.
        internal static readonly SavePermit.Lock LayoutLock=new SavePermit.Lock();
        internal sealed class SavePermit
        {
            readonly string baseline;
            int used;
            SavePermit(string value) { baseline=value; }

            internal sealed class Lock
            {
                bool unlocked;
                internal event Action<bool> Changed;
                internal bool Unlocked
                {
                    get { return unlocked; }
                    set
                    {
                        if(unlocked==value)return;
                        unlocked=value;
                        var changed=Changed;
                        if(changed!=null)changed(value);
                    }
                }
                internal SavePermit Request(Action relock,Func<string,bool> confirm)
                {
                    if(!Unlocked)return null;
                    Unlocked=false;
                    relock();
                    if(Arranging || Capturing)throw new LayoutError("正在处理桌面图标，请稍候");
                    SetCfg.ForgetMemo();
                    string raw=SetCfg.Get(CustomLayoutKey);
                    if(!string.IsNullOrEmpty(raw) || !string.IsNullOrEmpty(SetCfg.Get(CustomOrderKey))){
                        var layout=DecodeCustomLayout(raw);
                        string details=layout==null?"":("（"+layout.Names.Length+" 个图标）");
                        string text="用桌面当前的摆放覆盖已保存的自定义布局"+details+"？\r\n\r\n选择“否”保留原布局。";
                        if(!confirm(text))return null;
                    }
                    return new SavePermit(raw);
                }
            }

            internal void Use()
            {
                if(Interlocked.Exchange(ref used,1)!=0)
                    throw new LayoutError("本次解锁已使用，请重新解锁");
                SetCfg.ForgetMemo();
                if(!string.Equals(baseline,SetCfg.Get(CustomLayoutKey),StringComparison.Ordinal))
                    throw new LayoutError("自定义布局已变化，未覆盖，请重新确认");
            }
        }

        internal static void CaptureCustom(IWin32Window owner, SavePermit.Lock gate, Action relock, Action<string> done)
        {
            SavePermit permit;
            try
            {
                permit=gate.Request(relock, question =>
                    MessageBox.Show(owner,question,"确认覆盖自定义布局",MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes);
            }
            catch(LayoutError error){ if(done!=null)done(error.Message);return; }
            if(permit==null || Arranging || Capturing)return;
            SynchronizationContext ui = SynchronizationContext.Current;
            Capturing = true;
            ArrangeText = "正在保存摆放…";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string result;
                try
                {
                    int count = CaptureCustomNow(permit);
                    result = count <= 0 ? "保存失败：桌面上没有图标" : "已保存并核对 " + count + " 个图标的位置";
                    if (count > 0 && LastAutoArrange)
                        result += "；Windows“自动排列图标”已开启，请在桌面右键关闭";
                }
                catch (Exception ex)
                {
                    try { VineWidget.Config.Log("Capture custom layout failed: " + ex); } catch { }
                    result = ex is LayoutError ? ex.Message : "保存失败，请重试";
                }
                Capturing = false;
                ArrangeText = result;
                PostResult(ui, done, result);
            });
        }

        static int CaptureCustomNow(SavePermit permit)
        {
            IntPtr l = ListView();
            if (l == IntPtr.Zero) throw new InvalidOperationException("desktop list view not found");
            int count = (int)SendMessage(l, LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero);
            if (count <= 0) return 0;
            Point[] current;
            string[] names;
            ReadCustomInputs(l, count, out current, out names);
            int[] visual = SortByVisualPosition(current, 24);
            string[] snapshot = new string[count];
            Point[] snapshotPoints = new Point[count];
            for (int i = 0; i < count; i++)
            {
                int index = visual[i];
                snapshot[i] = index >= 0 && index < names.Length ? (names[index] ?? "") : "";
                snapshotPoints[i] = index >= 0 && index < current.Length ? current[index] : Point.Empty;
            }
            ValidateSnapshotNames(snapshot);
            RECT captureView;
            if (!GetWindowRect(l,out captureView) || captureView.Right<=captureView.Left || captureView.Bottom<=captureView.Top)
                throw new LayoutError("无法确认桌面尺寸，未保存");
            if((int)SendMessage(l,LVM_GETITEMCOUNT,IntPtr.Zero,IntPtr.Zero)!=count)
                throw new LayoutError("桌面正在变化，请稍后再保存");
            Point[] check;string[] checkNames;
            ReadCustomInputs(l,count,out check,out checkNames);
            if(!SameLayout(snapshot,snapshotPoints,checkNames,check))
                throw new LayoutError("图标仍在移动，请稍后再保存");
            SaveCustomSnapshot(snapshot,snapshotPoints,captureView.Right-captureView.Left,captureView.Bottom-captureView.Top,true,permit);
            LastAutoArrange = IsAutoArrange(l);
            LastArrangeInfo = "capture count=" + count + " autoArrange=" + (LastAutoArrange ? 1 : 0);
            try { VineWidget.Config.Log("CaptureCustom " + LastArrangeInfo); } catch { }
            return count;
        }

        static void PostResult(SynchronizationContext ui, Action<string> done, string text)
        {
            if (done == null) return;
            try
            {
                if (ui != null)
                {
                    ui.Post(delegate { try { done(text); } catch { } }, null);
                    return;
                }
                VineWidget.WidgetBoard board = VineWidget.Program.Board;
                if (board != null)
                {
                    if (board.InvokeRequired)
                        board.BeginInvoke(new Action(delegate { try { done(text); } catch { } }));
                    else
                        done(text);
                    return;
                }
                done(text);
            }
            catch { }
        }

        public static int ArrangeNow()
        {
            return ArrangeNow(SelectedMode);
        }

        public static int ArrangeNow(string mode)
        {
            mode = NormalizeMode(mode);
            IntPtr l = ListView();
            if (l == IntPtr.Zero) throw new InvalidOperationException("desktop list view not found");
            int count = (int)SendMessage(l, LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero);
            if (count <= 0) return 0;

            RECT view;
            if (!GetWindowRect(l,out view)) throw new LayoutError("无法获取桌面尺寸");
            LastArrangeInfo="count="+count+" mode="+mode;
            LastAutoArrange = IsAutoArrange(l);
            LastArrangeInfo += " autoArrange=" + (LastAutoArrange ? 1 : 0);
            if(LastAutoArrange)throw new LayoutError("请先关闭 Windows 桌面的自动排列图标");
            if (mode == "custom")
            {
                CustomLayout savedLayout=LoadSavedLayout();
                Point[] current;
                string[] names;
                ReadCustomInputs(l,count,out current,out names);
                ValidateSnapshotNames(names);
                var known=new HashSet<string>(savedLayout.Names,StringComparer.Ordinal);
                if(!Array.Exists(names,n=>known.Contains(n)))
                    throw new LayoutError("没有匹配的图标，未改动桌面");
                bool capture;CustomLayout snapshot;
                Point[] customTargets=ResolveCustomPositions(current,names,savedLayout,view.Right-view.Left,view.Bottom-view.Top,out capture,out snapshot);
                if(capture || customTargets==null || snapshot==null || customTargets.Length!=count)
                    throw new LayoutError("布局不可用，未改动桌面");
                LastArrangeInfo+=" custom=restore v3";
                return ApplyAndVerify(l,names,current,customTargets,true);
            }
            Rectangle work=Screen.PrimaryScreen.WorkingArea;
            int left=work.Left,right=work.Right;
            var board=VineWidget.Program.Board;
            if(board!=null && !board.IsDisposed)
            {
                Action measure=delegate {
                    int start,end;
                    board.DesktopIconSpan(out start,out end);
                    left=Math.Max(left,start);
                    right=Math.Min(right,end);
                };
                if(board.InvokeRequired)board.Invoke(measure);else measure();
            }
            work.Offset(-view.Left,-view.Top);
            left-=view.Left;
            right-=view.Left;
            int spacingX,spacingY;
            GridSpacing(out spacingX,out spacingY);
            int[] order=new int[count];
            int[] groups=new int[count];
            for(int i=0;i<count;i++)order[i]=i;
            Point[] prior;
            string[] labels;
            ReadCustomInputs(l,count,out prior,out labels);
            ValidateSnapshotNames(labels);
            if (mode != "center")
            {
                int[] kinds = new int[count];
                long[] ticks = new long[count];
                int[] systemRanks = new int[count];
                var metadata=DesktopMetadata();
                for(int i=0;i<count;i++)
                {
                    systemRanks[i]=SystemRank(labels[i]);
                    DesktopMeta meta;
                    if(metadata.TryGetValue(labels[i].Trim(),out meta)){
                        kinds[i]=meta.Kind;
                        ticks[i]=meta.ModifiedUtc;
                    }
                }
                order = BuildOrder(mode, labels, kinds, ticks, systemRanks);
                if(mode=="type"){
                    for(int i=0;i<count;i++){
                        int rank=GroupRank(mode,order[i],kinds,systemRanks);
                        groups[i]=rank<=4?0:rank;
                    }
                }
            }
            Point[] slots=DesktopGrid.Layout(mode,prior,groups,work,left,right,spacingX,spacingY);
            if(slots==null)throw new LayoutError("可用空间不足，请移开部分小组件或缩小图标");
            Point[] written=new Point[count];
            for(int i=0;i<count;i++)written[order[i]]=slots[i];
            LastArrangeInfo+=" span="+left+","+right+" grid="+spacingX+"x"+spacingY;
            return ApplyAndVerify(l,labels,prior,written,false);
        }

        static int ApplyAndVerify(IntPtr l,string[] names,Point[] current,Point[] targets,bool custom,bool undo = false)
        {
            int count=names.Length;
            if((int)SendMessage(l,LVM_GETITEMCOUNT,IntPtr.Zero,IntPtr.Zero)!=count)
                throw new LayoutError("桌面发生变化，请重试");
            if(new HashSet<Point>(targets).Count!=count)
                throw new LayoutError("目标位置有重叠，请检查桌面分辨率");
            bool moved = !SameLayout(names,targets,names,current);
            if(moved){
                try
                {
                    DesktopPositioner.Position(current,targets);
                    InvalidateRect(l,IntPtr.Zero,true);
                    UpdateWindow(l);
                }
                catch
                {
                    bool restored=TryRestoreDesktop(l,names,current,count);
                    LastArrangeInfo+=restored?" rolledBack=before":" rollbackFailed";
                    throw new LayoutError(restored?"整理失败，已恢复原摆放":"整理失败，部分图标位置可能未还原，请手动检查");
                }
            }
            // Let Explorer apply grid snapping before acknowledging success.
            for(int attempt=0;attempt<3;attempt++){
                Thread.Sleep(attempt==0?110:160);
                if(ListView()!=l || (int)SendMessage(l,LVM_GETITEMCOUNT,IntPtr.Zero,IntPtr.Zero)!=count)break;
                Point[] actual;string[] actualNames;
                ReadCustomInputs(l,count,out actual,out actualNames);
                if(!SameLayout(names,targets,actualNames,actual))continue;
                LastArrangeInfo+=" verified="+count;
                try { VineWidget.Config.Log("ArrangeNow "+LastArrangeInfo); } catch { }
                if(moved && !undo) RememberArrangeUndo(names,current);
                if(moved && !custom) SaveLastLayout(targets);
                return count;
            }
            bool rolledBack=TryRestoreDesktop(l,names,current,count);
            LastArrangeInfo+=rolledBack?" rolledBack=before":" rollbackFailed";
            throw new LayoutError(custom
                ? (rolledBack?"位置未完全恢复，已还原整理前摆放。已保存的布局仍保留":"位置未完全恢复，且未能自动还原，请检查网格对齐。已保存的布局仍保留")
                : (rolledBack?"Windows 调整了图标位置，未能按选定方式排列，已还原整理前摆放":"Windows 调整了图标位置，且未能自动还原，请手动检查桌面"));
        }

        // Best-effort inverse using the positions Explorer actually reports now.
        // A half-applied arrange is mapped from its real coordinates back to the
        // snapshot captured before the operation started.
        static bool TryRestoreDesktop(IntPtr l,string[] names,Point[] original,int count)
        {
            try
            {
                if(ListView()!=l || (int)SendMessage(l,LVM_GETITEMCOUNT,IntPtr.Zero,IntPtr.Zero)!=count)return false;
                Point[] actual;string[] actualNames;
                ReadCustomInputs(l,count,out actual,out actualNames);
                if(SameLayout(names,original,actualNames,actual))return true;
                if(actualNames.Length!=names.Length)return false;
                for(int i=0;i<names.Length;i++)if(!string.Equals(actualNames[i],names[i],StringComparison.Ordinal))return false;
                DesktopPositioner.Position(actual,original);
                InvalidateRect(l,IntPtr.Zero,true);
                UpdateWindow(l);
                Thread.Sleep(140);
                Point[] check;string[] checkNames;
                ReadCustomInputs(l,count,out check,out checkNames);
                return SameLayout(names,original,checkNames,check);
            }
            catch(Exception ex)
            {
                try { VineWidget.Config.Log("Desktop rollback failed: "+ex.Message); } catch { }
                return false;
            }
        }

        // Reads display names and file metadata for the non-default modes. Center mode never
        // opens Explorer's process, so its existing fast path stays untouched.
        static void ReadCustomInputs(IntPtr list, int count, out Point[] positions, out string[] names)
        {
            positions = new Point[count];
            names = new string[count];
            int pid;
            GetWindowThreadProcessId(list, out pid);
            if (pid == 0) throw new InvalidOperationException("desktop process not available");
            IntPtr proc = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE, false, pid);
            if (proc == IntPtr.Zero) throw new InvalidOperationException("desktop process not accessible");
            IntPtr remote = VirtualAllocEx(proc, IntPtr.Zero, new IntPtr(4096), MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
            if (remote == IntPtr.Zero) { CloseHandle(proc); throw new InvalidOperationException("desktop position buffer unavailable"); }
            try
            {
                IntPtr remoteText = new IntPtr(remote.ToInt64() + 512);
                IntPtr remoteCell = new IntPtr(remote.ToInt64() + 1200);
                byte[] cell = new byte[8];
                for (int i = 0; i < count; i++)
                {
                    names[i] = ItemText(list, proc, remote, remoteText, i) ?? "";
                    SendMessage(list, LVM_GETITEMPOSITION, new IntPtr(i), remoteCell);
                    IntPtr got;
                    if (!ReadProcessMemory(proc, remoteCell, cell, new IntPtr(cell.Length), out got))
                        throw new InvalidOperationException("desktop position read failed");
                    positions[i] = new Point(BitConverter.ToInt32(cell, 0), BitConverter.ToInt32(cell, 4));
                }
            }
            finally
            {
                VirtualFreeEx(proc, remote, IntPtr.Zero, MEM_RELEASE);
                CloseHandle(proc);
            }
        }

        // 3.3.12 deterministic custom snapshot resolution. Returns the slot->item order for the grid.
        // capture==true means no snapshot existed yet: snapshot is the current visual order to save.
        // capture==false means an existing snapshot exists: it is returned unchanged and the
        // returned order restores it (unknown/new names are appended in current visual order).
        // No last-mode or coordinate heuristic is involved, so arranging never overwrites a snapshot.
        internal static int[] ResolveCustomLayout(Point[] positions, string[] names, string[] savedOrder, out bool capture, out string[] snapshot)
        {
            int n = positions == null ? 0 : positions.Length;
            int[] visual = SortByVisualPosition(positions, 24);
            string[] safeNames = new string[n];
            for (int i = 0; i < n; i++) safeNames[i] = names != null && i < names.Length && names[i] != null ? names[i] : "";
            string[] visualNames = new string[n];
            for (int i = 0; i < n; i++) visualNames[i] = safeNames[visual[i]];

            capture = savedOrder == null || savedOrder.Length == 0;
            if (capture)
            {
                snapshot = visualNames;
                return visual;
            }
            snapshot = (string[])savedOrder.Clone();
            return OrderBySavedNames(visual, safeNames, savedOrder);
        }

        internal static void ValidateSnapshotNames(string[] names)
        {
            if (names == null || names.Length == 0)
                throw new InvalidOperationException("desktop has no icons");
            for (int i = 0; i < names.Length; i++)
                if (string.IsNullOrWhiteSpace(names[i]))
                    throw new InvalidOperationException("desktop item name unavailable");
        }

        static int[] OrderBySavedNames(int[] visual, string[] names, string[] savedOrder)
        {
            int n = visual.Length;
            Dictionary<string, Queue<int>> pools = new Dictionary<string, Queue<int>>(StringComparer.Ordinal);
            for (int slot = 0; slot < n; slot++)
            {
                int idx = visual[slot];
                string key = names[idx] ?? "";
                Queue<int> q;
                if (!pools.TryGetValue(key, out q)) { q = new Queue<int>(); pools[key] = q; }
                q.Enqueue(idx);
            }
            bool[] used = new bool[n];
            List<int> order = new List<int>(n);
            foreach (string raw in savedOrder)
            {
                Queue<int> q;
                if (!pools.TryGetValue(raw ?? "", out q)) continue;
                while (q.Count > 0)
                {
                    int idx = q.Dequeue();
                    if (used[idx]) continue;
                    used[idx] = true;
                    order.Add(idx);
                    break;
                }
            }
            for (int slot = 0; slot < n; slot++)
            {
                int idx = visual[slot];
                if (used[idx]) continue;
                used[idx] = true;
                order.Add(idx);
            }
            return order.ToArray();
        }

        // 3.3.17 exact-layout resolver. When saved == null the current visual layout is captured
// (names + coordinates in row-major visual order) and returned unchanged. When saved exists,
// every name occurrence is mapped to its saved coordinate; new icons are placed into free
// grid cells without disturbing saved icons; removed icons leave the snapshot untouched;
// a changed canvas scales positions proportionally (same canvas keeps exact coordinates).
        internal static Point[] ResolveCustomPositions(Point[] positions, string[] names, CustomLayout saved, int viewWidth, int viewHeight, out bool capture, out CustomLayout snapshot)
        {
            int n = positions == null ? 0 : positions.Length;
            capture = false;
            snapshot = null;
            if (n <= 0) return null;
            int width = Math.Max(1, viewWidth);
            int height = Math.Max(1, viewHeight);
            string[] safeNames = new string[n];
            for (int i = 0; i < n; i++)
                safeNames[i] = names != null && i < names.Length && names[i] != null ? names[i] : "";
            if (saved == null || saved.Names == null || saved.Points == null ||
                saved.Names.Length == 0 || saved.Names.Length != saved.Points.Length)
            {
                int[] visual = SortByVisualPosition(positions, 24);
                snapshot = new CustomLayout { Names = new string[n], Points = new Point[n], Width = width, Height = height };
                Point[] captured = new Point[n];
                for (int slot = 0; slot < n; slot++)
                {
                    int idx = visual[slot];
                    snapshot.Names[slot] = safeNames[idx];
                    Point point = ClampCustomPoint(positions[idx], width, height);
                    snapshot.Points[slot] = point;
                    captured[idx] = point;
                }
                capture = true;
                return captured;
            }
            snapshot = saved;
            Point[] targets = new Point[n];
            bool[] assigned = new bool[n];
            int[] visualOrder = SortByVisualPosition(positions, 24);
            Dictionary<string, Queue<int>> pools = new Dictionary<string, Queue<int>>(StringComparer.Ordinal);
            for (int k = 0; k < visualOrder.Length; k++)
            {
                int idx = visualOrder[k];
                string key = safeNames[idx];
                Queue<int> q;
                if (!pools.TryGetValue(key, out q)) { q = new Queue<int>(); pools[key] = q; }
                q.Enqueue(idx);
            }
            float scaleX = saved.Width > 0 ? width / (float)saved.Width : 1f;
            float scaleY = saved.Height > 0 ? height / (float)saved.Height : 1f;
            bool scaled = saved.Width > 0 && saved.Height > 0 && (width != saved.Width || height != saved.Height);
            for (int slot = 0; slot < saved.Names.Length; slot++)
            {
                string key = saved.Names[slot] ?? "";
                Queue<int> q;
                if (!pools.TryGetValue(key, out q)) continue;
                int idx = -1;
                while (q.Count > 0)
                {
                    int candidate = q.Dequeue();
                    if (!assigned[candidate]) { idx = candidate; break; }
                }
                if (idx < 0) continue;
                assigned[idx] = true;
                Point point = saved.Points[slot];
                if (scaled)
                    point = new Point((int)Math.Round(point.X * scaleX), (int)Math.Round(point.Y * scaleY));
                targets[idx] = ClampCustomPoint(point, width, height);
            }
            List<Point> occupied = new List<Point>();
            for (int i = 0; i < n; i++) if (assigned[i]) occupied.Add(targets[i]);
            int spacingX, spacingY;
            GridSpacing(out spacingX, out spacingY);
            for (int k = 0; k < visualOrder.Length; k++)
            {
                int idx = visualOrder[k];
                if (assigned[idx]) continue;
                Point free = NextFreeCustomPoint(occupied, width, height, spacingX, spacingY);
                targets[idx] = free;
                occupied.Add(free);
                assigned[idx] = true;
            }
            return targets;
        }

        static Point ClampCustomPoint(Point point, int width, int height)
        {
            int maxX = Math.Max(0, width - 1);
            int maxY = Math.Max(0, height - 1);
            return new Point(Math.Max(0, Math.Min(maxX, point.X)), Math.Max(0, Math.Min(maxY, point.Y)));
        }

        static Point NextFreeCustomPoint(List<Point> occupied, int width, int height, int spacingX, int spacingY)
        {
            int stepX = Math.Max(48, spacingX);
            int stepY = Math.Max(48, spacingY);
            int maxX = Math.Max(0, width - stepX);
            int maxY = Math.Max(0, height - stepY);
            int cols = maxX / stepX + 2;
            int rows = maxY / stepY + 2;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Point candidate = new Point(Math.Min(maxX, c * stepX), Math.Min(maxY, r * stepY));
                    bool clash = false;
                    for (int i = 0; i < occupied.Count; i++)
                    {
                        if (Math.Abs(occupied[i].X - candidate.X) < stepX * 0.75f &&
                            Math.Abs(occupied[i].Y - candidate.Y) < stepY * 0.75f)
                        {
                            clash = true;
                            break;
                        }
                    }
                    if (!clash) return candidate;
                }
            }
            if (occupied.Count > 0)
            {
                Point last = occupied[occupied.Count - 1];
                return new Point(Math.Min(maxX, Math.Max(0, last.X + stepX)), Math.Min(maxY, Math.Max(0, last.Y)));
            }
            return new Point(0, 0);
        }

        internal static string EncodeCustomLayout(string[] names, Point[] points, int width, int height)
        {
            if (names == null || points == null || names.Length != points.Length) return null;
            StringBuilder sb = new StringBuilder();
            sb.Append("v3;").Append(width).Append(';').Append(height).Append(';').Append(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(names[i] ?? ""));
                sb.Append(';').Append(points[i].X).Append(',').Append(points[i].Y).Append(',').Append(b64);
            }
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        internal static CustomLayout DecodeCustomLayout(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            try
            {
                string text = Encoding.UTF8.GetString(Convert.FromBase64String(value));
                string[] parts = text.Split(';');
                if (parts.Length < 4 || parts[0] != "v3") return null;
                int width, height, count;
                if (!int.TryParse(parts[1], out width) || !int.TryParse(parts[2], out height) ||
                    !int.TryParse(parts[3], out count)) return null;
                if (width < 0 || height < 0 || count <= 0 || count > 5000 || parts.Length != count + 4) return null;
                string[] names = new string[count];
                Point[] points = new Point[count];
                for (int i = 0; i < count; i++)
                {
                    string[] fields = parts[i + 4].Split(',');
                    if (fields.Length != 3) return null;
                    int x, y;
                    if (!int.TryParse(fields[0], out x) || !int.TryParse(fields[1], out y)) return null;
                    string name = Encoding.UTF8.GetString(Convert.FromBase64String(fields[2]));
                    if (string.IsNullOrWhiteSpace(name)) return null;
                    names[i] = name;
                    points[i] = new Point(x, y);
                }
                return new CustomLayout { Names = names, Points = points, Width = width, Height = height };
            }
            catch { return null; }
        }

        internal static string EncodeCustomNames(string[] names)
        {
            if (names == null) return null;
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\u001f", names)));
        }

        internal static string[] DecodeCustomNames(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            try
            {
                string joined = Encoding.UTF8.GetString(Convert.FromBase64String(value));
                return joined.Length == 0 ? new string[0] : joined.Split('\u001f');
            }
            catch { return null; }
        }

        internal static string EncodeCustomPoints(Point[] points)
        {
            if (points == null) return null;
            StringBuilder sb = new StringBuilder();
            sb.Append(points.Length);
            for (int i = 0; i < points.Length; i++) sb.Append(';').Append(points[i].X).Append(',').Append(points[i].Y);
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        internal static Point[] DecodeCustomPoints(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            try
            {
                string text = Encoding.UTF8.GetString(Convert.FromBase64String(value));
                string[] parts = text.Split(';');
                int n;
                if (!int.TryParse(parts[0], out n) || n < 0 || n > 5000 || parts.Length != n + 1) return null;
                Point[] points = new Point[n];
                for (int i = 0; i < n; i++)
                {
                    string[] xy = parts[i + 1].Split(',');
                    int x, y;
                    if (xy.Length != 2 || !int.TryParse(xy[0], out x) || !int.TryParse(xy[1], out y)) return null;
                    points[i] = new Point(x, y);
                }
                return points;
            }
            catch { return null; }
        }

        // One atomic config save (v3 exact layout + v2 names mirror + optionally custom mode) under a
        // cross-process mutex, so the dock and the settings window cannot interleave a half-written
        // custom state.
        static void SaveCustomSnapshot(string[] names,Point[] points,int width,int height,bool selectCustomMode,SavePermit permit)
        {
            ValidateSnapshotNames(names);
            string raw=EncodeCustomLayout(names,points,width,height);
            if(width<1 || height<1 || DecodeCustomLayout(raw)==null)
                throw new LayoutError("图标数据不完整，未保存");
            var unique=new HashSet<Point>(points);
            if(unique.Count!=points.Length)throw new LayoutError("有图标位置重叠，请分开后再保存");
            using(var mutex=new Mutex(false,@"Local\VineDock.DesktopArrange")){
                bool locked=false;
                try{
                    try{locked=mutex.WaitOne(500);}catch(AbandonedMutexException){locked=true;}
                    if(!locked)throw new LayoutError("布局正被占用，请稍后再保存");
                    if(permit==null)throw new LayoutError("自定义布局已锁定");
                permit.Use();
                var values=new Dictionary<string,string>{{CustomLayoutKey,raw},{CustomOrderKey,EncodeCustomNames(names)}};
                    if(selectCustomMode)values[ArrangeModeKey]="custom";
                    SetCfg.StoreOptions(values);
                    var check=LoadSavedLayout();
                    if(check.Width!=width || check.Height!=height || !SameLayout(names,points,check.Names,check.Points) ||
                        (selectCustomMode && SelectedMode!="custom"))
                        throw new LayoutError("布局写入后核对失败，请重试");
                }finally{if(locked)mutex.ReleaseMutex();}
            }
        }

        static void SaveLastLayout(Point[] points)
        {
            try { SetCfg.Set(LastLayoutKey, EncodeCustomPoints(points), false); }
            catch (Exception ex) { try { VineWidget.Config.Log("SaveLastLayout failed: " + ex.Message); } catch { } }
        }

        // Turns current icon positions into a row-major order: sort rows by Y (icons within
        // rowTolerance px count as the same row), then left to right by X, then by exact Y.
        internal static int[] SortByVisualPosition(Point[] positions, int rowTolerance)
        {
            int n = positions == null ? 0 : positions.Length;
            int[] order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            if (n < 2) return order;
            int tol = Math.Max(8, rowTolerance);
            int[] byY = new int[n];
            for (int i = 0; i < n; i++) byY[i] = i;
            Array.Sort(byY, delegate(int a, int b)
            {
                if (a == b) return 0;
                if (positions[a].Y != positions[b].Y) return positions[a].Y.CompareTo(positions[b].Y);
                if (positions[a].X != positions[b].X) return positions[a].X.CompareTo(positions[b].X);
                return a.CompareTo(b);
            });
            int[] rowOf = new int[n];
            int row = -1;
            int rowAnchorY = 0;
            for (int k = 0; k < byY.Length; k++)
            {
                int idx = byY[k];
                if (row < 0 || positions[idx].Y - rowAnchorY > tol)
                {
                    row++;
                    rowAnchorY = positions[idx].Y;
                }
                rowOf[idx] = row;
            }
            Array.Sort(order, delegate(int a, int b)
            {
                if (a == b) return 0;
                if (rowOf[a] != rowOf[b]) return rowOf[a].CompareTo(rowOf[b]);
                if (positions[a].X != positions[b].X) return positions[a].X.CompareTo(positions[b].X);
                if (positions[a].Y != positions[b].Y) return positions[a].Y.CompareTo(positions[b].Y);
                return a.CompareTo(b);
            });
            return order;
        }

        static int CompareName(string a, string b)
        {
            bool emptyA = string.IsNullOrWhiteSpace(a);
            bool emptyB = string.IsNullOrWhiteSpace(b);
            if (emptyA != emptyB) return emptyA ? 1 : -1;
            if (emptyA) return 0;
            return StrCmpLogicalW(a, b);
        }

        static int GroupRank(string mode, int index, int[] kinds, int[] systemRanks)
        {
            int sys = systemRanks != null && index < systemRanks.Length ? systemRanks[index] : 50;
            if (sys <= 4) return mode=="recent" ? 5000+sys : sys;
            if (sys >= 90) return mode == "recent" ? 6000 : 90;
            int kind = kinds != null && index < kinds.Length ? kinds[index] : 0;
            if (mode == "classic") return kind == 1 ? 10 : (kind == 2 || kind == 3 ? 20 : 30);
            if (mode == "recent") return kind==0 ? 6000 : 1000;
            if (kind == 1) return 10;   // 程序与快捷方式
            if (kind == 2) return 15;   // 文件夹
            if (kind == 3) return 20;   // 文件
            return 30;
        }

        internal static int[] BuildOrder(string mode, string[] names, int[] kinds, long[] modifiedUtc, int[] systemRanks)
        {
            mode = NormalizeMode(mode);
            int n = names == null ? 0 : names.Length;
            int[] order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            if (mode == "center" || n < 2) return order;
            Array.Sort(order, delegate(int a, int b)
            {
                if (a == b) return 0;
                string na = (a < names.Length ? names[a] : null) ?? "";
                string nb = (b < names.Length ? names[b] : null) ?? "";
                if (mode == "name")
                {
                    // Shell items (This PC, Recycle Bin...) stay ahead of ordinary files, then
                    // everything else follows Explorer's natural name collation.
                    int sa = systemRanks != null && a < systemRanks.Length ? systemRanks[a] : 50;
                    int sb = systemRanks != null && b < systemRanks.Length ? systemRanks[b] : 50;
                    int ga = sa <= 4 ? sa : (sa >= 90 ? 90 : 10);
                    int gb = sb <= 4 ? sb : (sb >= 90 ? 90 : 10);
                    if (ga != gb) return ga.CompareTo(gb);
                    int byNameOnly = CompareName(na, nb);
                    return byNameOnly != 0 ? byNameOnly : a.CompareTo(b);
                }
                int ra = GroupRank(mode, a, kinds, systemRanks);
                int rb = GroupRank(mode, b, kinds, systemRanks);
                if (ra != rb) return ra.CompareTo(rb);
                if (mode == "recent" && ra < 6000)
                {
                    long ta = modifiedUtc != null && a < modifiedUtc.Length ? modifiedUtc[a] : 0;
                    long tb = modifiedUtc != null && b < modifiedUtc.Length ? modifiedUtc[b] : 0;
                    if (ta != tb) return tb.CompareTo(ta);
                }
                int byName = CompareName(na, nb);
                if (byName != 0) return byName;
                return a.CompareTo(b);
            });
            return order;
        }

        const int LVM_GETITEMTEXTW = 0x1073;
        const int LVIF_TEXT = 0x0001;
        const int PROCESS_VM_OPERATION = 0x0008, PROCESS_VM_READ = 0x0010, PROCESS_VM_WRITE = 0x0020;
        const int MEM_COMMIT = 0x1000, MEM_RESERVE = 0x2000, MEM_RELEASE = 0x8000, PAGE_READWRITE = 0x04;

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr VirtualAllocEx(IntPtr proc, IntPtr addr, IntPtr size, int type, int protect);
        [DllImport("kernel32.dll")] static extern bool VirtualFreeEx(IntPtr proc, IntPtr addr, IntPtr size, int type);
        [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr proc, IntPtr addr, byte[] buffer, IntPtr size, out IntPtr read);
        [DllImport("kernel32.dll")] static extern bool WriteProcessMemory(IntPtr proc, IntPtr addr, byte[] buffer, IntPtr size, out IntPtr written);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr wnd, out int pid);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int param, out RECT rect, int winIni);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int param, ref POINT point, int winIni);
        const int SPI_GETWORKAREA = 0x0030;
        const int SPI_ICONHORIZONTALSPACING = 0x000D;
        const int SPI_ICONVERTICALSPACING = 0x0018;

        struct POINT
        {
            public int X;
            public int Y;
        }

        // Prefer Explorer's actual cell size including the multi-line label.
        static void GridSpacing(out int horizontal, out int vertical)
        {
            IntPtr list=ListView();
            if(list!=IntPtr.Zero){
                long packed=SendMessage(list,LVM_GETITEMSPACING,IntPtr.Zero,IntPtr.Zero).ToInt64();
                horizontal=(int)(packed&65535);
                vertical=(int)((packed>>16)&65535);
                if(horizontal>=32 && vertical>=32 && horizontal<=2048 && vertical<=2048)return;
            }
            horizontal = GetSystemMetrics(SM_CXICONSPACING);
            vertical = GetSystemMetrics(SM_CYICONSPACING);
            if (horizontal <= 0 || vertical <= 0)
            {
                POINT point = new POINT();
                if (SystemParametersInfo(SPI_ICONHORIZONTALSPACING, 0, ref point, 0) && point.X > 0) horizontal = point.X;
                point = new POINT();
                if (SystemParametersInfo(SPI_ICONVERTICALSPACING, 0, ref point, 0) && point.Y > 0) vertical = point.Y;
            }
            if (horizontal < 64) horizontal = 64;
            if (vertical < 64) vertical = 64;
        }

        // LVITEMW as Explorer declares it on x64: the two IntPtr fields force the 8-byte alignment that
        // makes a plain sequential layout match the native struct (88 bytes).
        [StructLayout(LayoutKind.Sequential)]
        struct LVITEMW
        {
            public int mask;
            public int iItem;
            public int iSubItem;
            public int state;
            public int stateMask;
            public IntPtr pszText;
            public int cchTextMax;
            public int iImage;
            public IntPtr lParam;
            public int iIndent;
            public int iGroupId;
            public int cColumns;
            public IntPtr puColumns;
            public IntPtr piColFmt;
            public int iGroup;
        }

        static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        // Explorer keeps its namespace items (This PC, Network, Recycle Bin, the user's own folder, Control
        // Panel) ahead of ordinary files. They are matched by their display names because that is the only
        // thing the desktop list view hands out across processes, and the names are localised, so every
        // variant the shell uses is listed.
        static int SystemRank(string name)
        {
            string n = (name ?? "").Trim();
            if (n.Length == 0) return 90;
            if (Same(n, "此电脑") || Same(n, "我的电脑") || Same(n, "计算机") ||
                Same(n, "This PC") || Same(n, "My Computer") || Same(n, "Computer")) return 0;
            if (Same(n, "网络") || Same(n, "Network")) return 1;
            if (Same(n, "回收站") || Same(n, "Recycle Bin")) return 2;
            if (Same(n, "用户的文件") || Same(n, "User's Files") || Same(n, Environment.UserName)) return 3;
            if (Same(n, "控制面板") || Same(n, "Control Panel")) return 4;
            return 50;
        }

        // The desktop holds two things the user wants kept apart: shortcuts that start a program, and
        // everything else (folders, project files, documents). The list view only gives up display names, so
        // the two folders Explorer merges are indexed by name -- both the full name and the name without its
        // extension, because a display name may or may not carry one.
        sealed class DesktopMeta
        {
            public int Kind;          // 1 程序/快捷方式, 2 文件夹, 3 其他文件
            public long ModifiedUtc;  // 文件夹取目录本身的修改时间
        }

        static Dictionary<string, DesktopMeta> DesktopMetadata()
        {
            Dictionary<string, DesktopMeta> map = new Dictionary<string, DesktopMeta>(StringComparer.OrdinalIgnoreCase);
            string[] roots = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };
            foreach (string candidate in new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop"),
                @"C:\Users\Public\Desktop"
            })
            {
                bool known = false;
                foreach (string root in roots) if (string.Equals(root, candidate, StringComparison.OrdinalIgnoreCase)) known = true;
                if (!known && Directory.Exists(candidate))
                {
                    string[] widened = new string[roots.Length + 1];
                    Array.Copy(roots, widened, roots.Length);
                    widened[roots.Length] = candidate;
                    roots = widened;
                }
            }
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                try
                {
                    foreach (string path in Directory.GetFileSystemEntries(root))
                    {
                        bool isFolder = Directory.Exists(path);
                        int kind = 3;
                        if (isFolder) kind = 2;
                        else
                        {
                            string ext = Path.GetExtension(path);
                            if (string.Equals(ext, ".lnk", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(ext, ".url", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(ext, ".appref-ms", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(ext, ".bat", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(ext, ".cmd", StringComparison.OrdinalIgnoreCase)) kind = 1;
                        }
                        long ticks = 0;
                        try
                        {
                            ticks = (isFolder ? Directory.GetLastWriteTimeUtc(path) : File.GetLastWriteTimeUtc(path)).Ticks;
                        }
                        catch { }
                        DesktopMeta meta = new DesktopMeta();
                        meta.Kind = kind;
                        meta.ModifiedUtc = ticks;
                        string full = Path.GetFileName(path);
                        string bare = Path.GetFileNameWithoutExtension(path);
                        if (!map.ContainsKey(full)) map[full] = meta;
                        if (bare.Length > 0 && !map.ContainsKey(bare)) map[bare] = meta;
                    }
                }
                catch { }
            }
            return map;
        }

        static string ItemText(IntPtr list, IntPtr proc, IntPtr remoteItem, IntPtr remoteText, int index)
        {
            LVITEMW item = new LVITEMW();
            item.mask = LVIF_TEXT;
            item.iItem = index;
            item.iSubItem = 0;
            item.pszText = remoteText;
            item.cchTextMax = 260;
            int size = Marshal.SizeOf(typeof(LVITEMW));
            byte[] raw = new byte[size];
            IntPtr local = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(item, local, false);
                Marshal.Copy(local, raw, 0, size);
            }
            finally { Marshal.FreeHGlobal(local); }

            IntPtr written;
            if (!WriteProcessMemory(proc, remoteItem, raw, new IntPtr(size), out written)) return "";
            // Explorer writes only the characters it returns, not the whole 260-char buffer, so the length it
            // hands back is what may be decoded -- the rest is whatever the previous item left there.
            int chars = SendMessage(list, LVM_GETITEMTEXTW, new IntPtr(index), remoteItem).ToInt32();
            if (chars <= 0) return "";
            byte[] text = new byte[520];
            IntPtr read;
            if (!ReadProcessMemory(proc, remoteText, text, new IntPtr(text.Length), out read)) return "";
            int bytes = Math.Min(chars * 2, text.Length);
            // The shell decorates some display names with invisible formatting marks, which would break every
            // name comparison done later (a "网络" that is really "网络"+U+200E never equals "网络").
            StringBuilder clean = new StringBuilder(bytes / 2);
            string decoded = Encoding.Unicode.GetString(text, 0, bytes);
            foreach (char c in decoded)
            {
                if (c == '\0' || c == '\uFEFF' || c < ' ') continue;
                if (c >= '\u200B' && c <= '\u200F') continue;
                if (c >= '\u202A' && c <= '\u202E') continue;
                if (c >= '\u2066' && c <= '\u2069') continue;
                clean.Append(c == '\u00A0' ? ' ' : c);
            }
            return clean.ToString().Trim();
        }

        // Live work-area height in physical pixels. Reading it here (instead of trusting the list view rect)
        // is what lets the caller wait until Explorer has actually taken the reserved strip back.
        public static int WorkAreaHeight()
        {
            RECT wa;
            if (!SystemParametersInfo(SPI_GETWORKAREA, 0, out wa, 0)) return 0;
            return wa.Bottom - wa.Top;
        }

        public static int WorkAreaWidth()
        {
            RECT wa;
            if (!SystemParametersInfo(SPI_GETWORKAREA, 0, out wa, 0)) return 0;
            return wa.Right - wa.Left;
        }

        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr wnd);
        const int SM_CXSCREEN = 0, SM_CYSCREEN = 1;
        const int SM_CXICONSPACING = 38, SM_CYICONSPACING = 39;
        const int LVM_GETITEMPOSITION = 0x1010;

        public static int ArrangeLikeWindows() { return ArrangeNow("classic"); }

        // The choice belongs to the user: remember it, and never hide the icons on launch unless asked.
        public static void SetHidden(bool hide)
        {
            if (hide) Hide(); else Show();
            try { SetCfg.Set("deskicons-hide", hide ? "1" : null, false); } catch { }
        }
    }
}
