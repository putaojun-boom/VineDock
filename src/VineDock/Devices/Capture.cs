// One-click screenshot and screen recording for the menu bar and Control Center.
// Screenshot: whole screen -> clipboard + Pictures\VineDock Captures. Record: ffmpeg (if installed) -> mp4, otherwise built-in MJPEG AVI.

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    static class ScreenCapture
    {
        static Process rec;
        static string recPath;
        static AviRecorder aviRec;
        enum RecordingPhase { Idle, Starting, Active, Finishing }
        static volatile RecordingPhase phase;
        static DateTime recStartedAt;
        static RecordingBadge badge;

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
        const uint SwpNoSize = 0x0001, SwpNoMove = 0x0002, SwpNoActivate = 0x0010;

        // Four independent toggles. Each defaults to the legacy shared @capture-buttons value so existing users see no change.
        static bool Flag(string key) { return SetCfg.GetBool(key, SetCfg.GetBool("capture-buttons", true)); }
        public static bool BarShot { get { return Flag("capture-bar-shot"); } set { SetCfg.SetBool("capture-bar-shot", value); } }
        public static bool BarRec { get { return Flag("capture-bar-rec"); } set { SetCfg.SetBool("capture-bar-rec", value); } }
        public static bool TileShot { get { return Flag("capture-tile-shot"); } set { SetCfg.SetBool("capture-tile-shot", value); } }
        public static bool TileRec { get { return Flag("capture-tile-rec"); } set { SetCfg.SetBool("capture-tile-rec", value); } }

        // Keep the update interlock until the encoder has closed its file and validation completes.
        public static bool Recording { get { return phase != RecordingPhase.Idle; } }

        public static string RecordingTime
        {
            get
            {
                if (recStartedAt == DateTime.MinValue) return "00:00";
                TimeSpan t = DateTime.Now - recStartedAt;
                if (t.TotalHours >= 1) return string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
                return string.Format("{0:00}:{1:00}", t.Minutes, t.Seconds);
            }
        }

        static void StartRecordingUi()
        {
            recStartedAt = DateTime.Now;
            try
            {
                if (badge == null || badge.IsDisposed) badge = new RecordingBadge();
                if (!badge.Visible) badge.Show();
                RaiseTopmost(badge.Handle);
                badge.Invalidate();
            }
            catch { }
        }

        static void StopRecordingUi()
        {
            recStartedAt = DateTime.MinValue;
            RecordingBadge old = badge;
            badge = null;
            if (old != null && !old.IsDisposed)
            {
                try { old.Close(); } catch { }
            }
        }

        // ---- capture mode -------------------------------------------------------------------------
        // The screenshot overlay is a translucent window covering the display. While it is up, the dock,
        // the menu bar and the island must stop competing for the top of the z-order: each re-assertion
        // re-composes the overlay together with everything under it (UpdateLayeredWindow surfaces), and
        // the user sees the dock and the bar blinking. Hold them below the overlay; the one-second
        // watchdog puts them back once the shot is taken.
        internal static bool HoldTopMost;

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr param);
        delegate bool EnumProc(IntPtr hwnd, IntPtr param);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int ExStyleOf(IntPtr hwnd, int index);

        // True while a capture overlay is up. Asked of the live form list instead of trusting a flag:
        // if a shot ever ended without its OnFormClosed, a stale flag would leave the bar and the
        // dock permanently below other windows.
        internal static bool Capturing
        {
            get
            {
                try
                {
                    foreach (Form f in Application.OpenForms)
                    {
                        if (f is ScreenshotOverlayForm && f.Visible) return true;
                    }
                }
                catch { }
                return false;
            }
        }

        internal static void EnterCapture()
        {
            HoldTopMost = true;
            uint self = (uint)Process.GetCurrentProcess().Id;
            try
            {
                EnumWindows(delegate(IntPtr h, IntPtr param)
                {
                    try
                    {
                        if (!IsWindowVisible(h)) return true;
                        uint pid;
                        GetWindowThreadProcessId(h, out pid);
                        if (pid != self) return true;
                // The overlay itself is already created with TopMost by the time this runs: it must
                // stay on top, everything else steps behind it.
                if ((WinUtil.TitleOf(h) ?? "").StartsWith("VineDock 截图")) return true;
                        if ((ExStyleOf(h, -20) & 0x00000008) == 0) return true; // WS_EX_TOPMOST
                        SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate); // HWND_NOTOPMOST
                    }
                    catch { }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
        }

        internal static void LeaveCapture()
        {
            HoldTopMost = false;
        }

        internal static void RaiseTopmost(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try { SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate); } catch { }
        }

        internal static string Dir()
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Brand.Name + " Captures");
            Directory.CreateDirectory(d);
            return d;
        }

        // The menu bar, Control Center and panel row all land here: freeze the desktop first,
        // then let the user drag a selection, resize it, or double-click for the whole screen.
        public static void Screenshot()
        {
            ScreenshotTool.Begin();
        }

        static string FindFfmpeg()
        {
            string[] fixedDirs = new string[]
            {
                AppDomain.CurrentDomain.BaseDirectory,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Brand.Slug, "bin")
            };
            foreach (string d in fixedDirs)
            {
                try { string p = Path.Combine(d, "ffmpeg.exe"); if (File.Exists(p)) return p; } catch { }
            }
            string[] dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';');
            foreach (string d in dirs)
            {
                try { string p = Path.Combine(d.Trim(), "ffmpeg.exe"); if (File.Exists(p)) return p; } catch { }
            }
            return null;
        }

        // Game Bar's floating capture-status widget may be pinned anywhere on
        // screen, and it can appear a few seconds after recording starts. Count
        // bright red pixels on the whole screen as a location-independent marker.
        static unsafe int RedPixels()
        {
            try
            {
                Rectangle wa = Screen.PrimaryScreen.Bounds;
                using (Bitmap bmp = new Bitmap(wa.Width, wa.Height, PixelFormat.Format24bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                        g.CopyFromScreen(wa.Left, wa.Top, 0, 0, bmp.Size);
                    BitmapData data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height),
                        ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                    try
                    {
                        byte* basePtr = (byte*)data.Scan0;
                        int stride = data.Stride;
                        int n = 0;
                        for (int y = 0; y < bmp.Height; y += 2)
                        {
                            byte* row = basePtr + y * stride;
                            for (int x = 0; x < bmp.Width; x += 2)
                            {
                                byte* p = row + x * 3;
                                if (p[2] > 170 && p[1] < 80 && p[0] < 80) n++;
                            }
                        }
                        return n;
                    }
                    finally { bmp.UnlockBits(data); }
                }
            }
            catch { return -1; }
        }


        // All start/stop transitions happen on the Forms thread. The worker owns the
        // detached process until it has finished writing, even if the user clicks again.
        public static void ToggleRecord()
        {
            if (phase == RecordingPhase.Finishing || phase == RecordingPhase.Starting)
            {
                Toast("录制状态正在切换，请稍候。");
                return;
            }
            if (phase == RecordingPhase.Active) { FinishRecording(true); return; }
            phase = RecordingPhase.Starting;
            try
            {
                string ff = FindFfmpeg();
                var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
                string path = Path.Combine(Dir(), "Recording " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss.fff")
                    + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + (ff == null ? ".avi" : ".mp4"));
                recPath = path;
                if (ff == null)
                {
                    var a = aviRec = new AviRecorder(path, 8);
                    a.Completed += delegate { PostEnded(ui, a); };
                    a.Start();
                }
                else
                {
                    var psi = new ProcessStartInfo(ff, "-n -f gdigrab -framerate 30 -i desktop -c:v libx264 -preset ultrafast -pix_fmt yuv420p \"" + path + "\"")
                    { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
                    var p = rec = new Process { StartInfo = psi, EnableRaisingEvents = true };
                    p.Exited += delegate { PostEnded(ui, p); };
                    if (!p.Start()) throw new IOException("录制器未能启动。");
                }
                phase = RecordingPhase.Active;
                StartRecordingUi();
                Toast("已开始录制");
            }
            catch (Exception e)
            {
                if (rec != null) rec.Dispose();
                rec = null; aviRec = null; recPath = null;
                StopRecordingUi();
                phase = RecordingPhase.Idle;
                Toast("录制失败。" + e.Message);
            }
        }

        static void PostEnded(SynchronizationContext ui, object owner)
        {
            try
            {
                ui.Post(delegate
                {
                    if (phase == RecordingPhase.Active && (ReferenceEquals(owner, rec) || ReferenceEquals(owner, aviRec)))
                        FinishRecording(false);
                }, null);
            }
            catch (InvalidOperationException) { } // application is closing
        }

        static void FinishRecording(bool requested)
        {
            phase = RecordingPhase.Finishing;
            var a = aviRec; var p = rec; string path = recPath;
            rec = null; aviRec = null; recPath = null;
            StopRecordingUi();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    bool clean;
                    if (a != null)
                    {
                        a.Stop();
                        clean = requested && a.StoppedCleanly && a.Error == null;
                        if (!a.StoppedCleanly)
                        {
                            Toast("录制仍在收尾，完成前不会启动更新。");
                            a.WaitForClose();
                        }
                    }
                    else
                    {
                        if (requested && !p.HasExited)
                            try { p.StandardInput.Write("q"); p.StandardInput.Flush(); } catch (IOException) { }
                        bool exited = p.WaitForExit(8000);
                        if (!exited)
                        {
                            try { p.Kill(); } catch (InvalidOperationException) { }
                            p.WaitForExit();
                        }
                        clean = requested && exited && p.ExitCode == 0;
                    }
                    string message;
                    CheckRecording(path, clean, out message);
                    Toast(message);
                }
                catch (Exception ex) { Toast("录制收尾失败。" + ex.Message); }
                finally
                {
                    if (p != null) p.Dispose();
                    phase = RecordingPhase.Idle;
                }
            });
        }

        internal static int CheckRecording(string path, bool cleanExit, out string message)
        {
            return RecordingResult.Check(path, cleanExit, out message);
        }

        // Small self-closing label at the top centre of the screen.
        internal static void Toast(string text)
        {
            var t = new Thread(() =>
            {
                try
                {
                    var f = new ToastForm
                    {
                        FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, TopMost = true, StartPosition = FormStartPosition.Manual,
                        BackColor = Color.FromArgb(32, 32, 36), Opacity = 0.96, Size = new Size(320, 40)
                    };
                    var l = new ToastLabel { Text = text, Font = Typography.Body(), Dock = DockStyle.Fill };
                    using (var mg = f.CreateGraphics()) { int w = (int)Math.Ceiling(mg.MeasureString(text, l.Font, 2000, StringFormat.GenericTypographic).Width) + 48; f.Width = Math.Max(240, Math.Min(w, 640)); }
                    f.Region = new Region(SetUi.Round(new RectangleF(0, 0, f.Width, f.Height), 12));
                    f.Controls.Add(l);
                    Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                    f.Location = new Point(wa.Left + (wa.Width - f.Width) / 2, wa.Top + 46);
                    var tm = new System.Windows.Forms.Timer { Interval = 2600 };
                    tm.Tick += (s, e) => { tm.Stop(); f.Close(); };
                    f.Shown += (s, e) => { RaiseTopmost(f.Handle); tm.Start(); };
                    Application.Run(f);
                }
                catch { }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
        }
    }

    // Toast text: grayscale anti-aliasing, centred, ellipsis instead of clipping.
    sealed class ToastLabel : Control
    {
        public ToastLabel() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true); BackColor = Color.FromArgb(32, 32, 36); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            using (var b = new SolidBrush(Color.FromArgb(245, 245, 247)))
                Gfx.DrawString(g, Text, Font, b, new RectangleF(16, 0, Width - 32, Height), sf);
        }
    }

    // A toast must never take focus from the app the user is working in, and must stay above the top bar.
    sealed class ToastForm : Form
    {
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x80; // no-activate, tool window
                return cp;
            }
        }
    }

    // Persistent recording badge: red dot + elapsed time, top right below the menu bar.
    sealed class RecordingBadge : Form
    {
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        bool hoverStop;

        public RecordingBadge()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(24, 24, 28);
            Opacity = 0.96;
            Size = new Size(286, 38);
            Region = new Region(SetUi.Round(new RectangleF(0, 0, Width, Height), 11));

            timer.Interval = 500;
            timer.Tick += (s, e) =>
            {
                if (!ScreenCapture.Recording) { Close(); return; }
                ScreenCapture.RaiseTopmost(Handle);
                Invalidate();
            };
            timer.Start();
        }

        RectangleF StopRect { get { return new RectangleF(Width - 70f, 7f, 62f, Height - 14f); } }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80; // tool window; clicking the stop button may activate it
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Position();
            ScreenCapture.RaiseTopmost(Handle);
        }

        void Position()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 18, wa.Top + 44);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool over = StopRect.Contains(e.Location);
            if (over != hoverStop)
            {
                hoverStop = over;
                Cursor = over ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hoverStop)
            {
                hoverStop = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && StopRect.Contains(e.Location))
            {
                // This badge is a no-activate topmost window; the click still arrives
                // here and stopping closes the badge from inside the click handler.
                ScreenCapture.ToggleRecord();
                return;
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using (var border = new Pen(Color.FromArgb(60, 255, 255, 255), 1f))
            using (var path = SetUi.Round(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 11))
                g.DrawPath(border, path);

            float cy = Height / 2f;
            using (var dot = new SolidBrush(Color.FromArgb(255, 69, 58)))
                g.FillEllipse(dot, 14f, cy - 5f, 10f, 10f);

            using (var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var text = new SolidBrush(Color.FromArgb(245, 245, 247)))
                Gfx.DrawString(g, "录制中  " + ScreenCapture.RecordingTime, Typography.Text(10.5f, Weight.Semibold), text,
                    new RectangleF(34f, 0f, Width - 106f, Height), sf);

            RectangleF sr = StopRect;
            using (var buttonPath = SetUi.Round(sr, 7))
            using (var fill = new SolidBrush(hoverStop ? Color.FromArgb(255, 96, 82) : Color.FromArgb(255, 69, 58)))
                g.FillPath(fill, buttonPath);
            using (var icon = new SolidBrush(Color.White))
                g.FillRectangle(icon, sr.X + 9f, cy - 4f, 8f, 8f);
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var text = new SolidBrush(Color.White))
                Gfx.DrawString(g, "停止", Typography.Text(8.5f, Weight.Semibold), text,
                    new RectangleF(sr.X + 21f, sr.Y, sr.Width - 23f, sr.Height), sf);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            timer.Dispose();
            base.OnFormClosed(e);
        }
    }
}
