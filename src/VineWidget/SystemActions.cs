using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineWidget
{
    // The actions in the desktop system card: clean memory, schedule a shutdown,
    // arrange desktop icons (delegated to VineDock.DesktopIcons), and leave the desktop.
    static class SystemActions
    {
        static Form activeInlineEditor;

        public static void CloseInlineEditor()
        {
            if (activeInlineEditor == null) return;
            try { activeInlineEditor.Close(); } catch { }
            activeInlineEditor = null;
        }

        public static bool Cleaning;
        public static string CleanText = "";
        // Inline fields replaced the old chooser windows in 1.4.29. The stored strings
        // are what the card draws when neither action is currently active.
        public static string TimerInput = "00:05:00";
        // Shutdown is now a delay in minutes, not a wall-clock time.
        public static string ShutdownInput = "00:30:00";
        // The countdown row is deliberately short-range: one hour is the most it
        // accepts, while the shutdown row keeps its own 24-hour delay range.
        const int TimerMaxMinutes = 60;

        public static void StartClean(Action<string> done)
        {
            if (Cleaning) return;
            Cleaning = true;
            CleanText = "正在清理…";
            if (done != null) done(CleanText);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string result;
                try
                {
                    int mb = CleanMemory();
                    if (mb >= 1024) result = "已释放 " + (mb / 1024.0).ToString("0.0") + " GB";
                    else result = "已释放 " + mb + " MB";
                }
                catch (Exception ex)
                {
                    Config.Log("Clean memory failed: " + ex.Message);
                    result = "清理失败";
                }
                Cleaning = false;
                CleanText = result;
                if (done != null)
                {
                    try
                    {
                        if (Program.Board != null && Program.Board.InvokeRequired)
                            Program.Board.BeginInvoke(new Action(delegate { done(result); }));
                        else done(result);
                    }
                    catch { }
                }
            });
        }

        internal static int ShutdownDelay(DateTime at,DateTime now)
        {
            return (int)Math.Max(60,Math.Min(86400,Math.Ceiling((at-now).TotalSeconds)));
        }
        public static bool Schedule(DateTime at, Action changed)
        {
            DateTime now=DateTime.Now;
            int seconds=ShutdownDelay(at,now);
            if(!RunShutdown("/s /t "+seconds)) return false;
            Config.SetShutdownAt(now.AddSeconds(seconds));
            ShutdownInput=FormatDuration(TimeSpan.FromSeconds(seconds));
            Config.Log("Shutdown scheduled by Windows");
            if(changed!=null) changed();
            return true;
        }

        public static void CancelShutdown(Action changed)
        {
            if(!ShutdownRunning || !ConfirmPower("取消定时关机","将取消 Windows 当前的关机计划。如果其他程序已替换该计划，也会受影响。确定取消？")) return;
            if(!RunShutdown("/a")) return;
            Config.SetShutdownAt(DateTime.MinValue);
            Config.Log("Shutdown cancelled");
            if(changed!=null) changed();
        }

        static DateTime timerEndsAt = DateTime.MinValue;
        static TimeSpan timerRemaining = TimeSpan.Zero;

        public static bool TimerRunning
        {
            get { return timerEndsAt > DateTime.Now; }
        }

        public static TimeSpan TimerRemaining
        {
            get
            {
                if (timerEndsAt != DateTime.MinValue)
                {
                    TimeSpan left = timerEndsAt - DateTime.Now;
                    if (left.TotalSeconds > 0) return left;
                    timerEndsAt = DateTime.MinValue;
                    timerRemaining = TimeSpan.Zero;
                }
                return timerRemaining;
            }
        }

        public static string TimerText
        {
            get
            {
                long total = (long)Math.Ceiling(TimerRemaining.TotalSeconds);
                if (total < 0) total = 0;
                long h = total / 3600;
                if (h > 99) h = 99;
                long m = total / 60 % 60;
                long s = total % 60;
                return string.Format("{0:00}:{1:00}:{2:00}", h, m, s);
            }
        }

        public static string ShutdownFieldText
        {
            get
            {
                DateTime at = Config.ShutdownAt;
                if (at > DateTime.Now)
                {
                    // Show the live delayed countdown, not a wall-clock point. The
                    // actions card repaints while this is running, so seconds advance.
                    return FormatDuration(at - DateTime.Now);
                }
                int minutes;
                if (!TryParseShutdownValue(ShutdownInput, out minutes))
                    minutes = 30;
                if (minutes < 1) minutes = 1;
                if (minutes > 1440) minutes = 1440;
                return FormatDuration(TimeSpan.FromMinutes(minutes));
            }
        }

        public static bool ShutdownRunning
        {
            get { return Config.ShutdownAt > DateTime.Now; }
        }

        public static void ToggleTimer()
        {
            if (TimerRunning)
            {
                PauseTimer();
                return;
            }
            StartTimerFromInput();
        }

        public static void PauseTimer()
        {
            if (!TimerRunning) return;
            timerRemaining = TimerRemaining;
            timerEndsAt = DateTime.MinValue;
            TimerInput = FormatDuration(timerRemaining);
        }

        // Cancel (the × on the menu bar chip): drop the countdown entirely instead of pausing it,
        // so the row goes back to plain「倒计时」with the usual default duration.
        public static void StopTimer()
        {
            timerEndsAt = DateTime.MinValue;
            timerRemaining = TimeSpan.Zero;
        }

        public static bool StartTimerFromInput()
        {
            TimeSpan duration;
            if (!TryParseDuration(TimerInput, out duration)) return false;
            SetTimer(duration);
            return true;
        }

        public static void SetTimer(TimeSpan duration)
        {
            duration = ClampTimer(duration);
            timerRemaining = duration;
            timerEndsAt = DateTime.Now + duration;
            TimerInput = FormatDuration(duration);
        }

        static TimeSpan ClampTimer(TimeSpan duration)
        {
            if (duration.TotalMinutes > TimerMaxMinutes) duration = TimeSpan.FromMinutes(TimerMaxMinutes);
            if (duration.TotalSeconds < 1) duration = TimeSpan.FromSeconds(1);
            return duration;
        }

        public static bool ScheduleShutdownFromInput(Action changed)
        {
            return ApplyShutdownMinutes(ShutdownInput, changed);
        }

        public static void EditTimerInline(Rectangle screenRect, Action changed, IWin32Window owner = null)
        {
            if (TimerRunning) PauseTimer();
            ShowInlineEditor(screenRect, TimerInput, 8, false, delegate(string text)
            {
                TimeSpan duration;
                if (TryParseDuration(text, out duration)) TimerInput = FormatDuration(ClampTimer(duration));
                if (changed != null) changed();
            }, owner);
        }

        public static void EditShutdownInline(Rectangle screenRect, Action changed, IWin32Window owner = null)
        {
            string value = ShutdownFieldText;
            ShowInlineEditor(screenRect, value, 8, false, delegate(string text)
            {
                if (!ApplyShutdownMinutes(text, changed) && changed != null) changed();
            }, owner, 104);
        }

        // 1.8.3: the dock's power menu edits in place, inside the menu row, so the two parsers have
        // to be reachable from there. No floating editor any more: a separate window over a dock
        // button at the bottom of the screen never looked like part of the menu.
        public static bool ApplyTimerText(string text, bool start)
        {
            TimeSpan duration;
            if (!TryParseDuration(text, out duration)) return false;
            TimerInput = FormatDuration(ClampTimer(duration));
            if (start && !TimerRunning) ToggleTimer();
            return true;
        }

        public static bool ApplyShutdownText(string text)
        {
            int minutes;
            if (!TryParseShutdownValue(text, out minutes)) return false;
            return Schedule(DateTime.Now.AddMinutes(minutes), null);
        }

        public static void ApplyTimerMinutes(int minutes)
        {
            SetTimer(TimeSpan.FromMinutes(Math.Max(1, minutes)));
        }

        public static bool ApplyShutdownForMinutes(int minutes)
        {
            int value = Math.Max(1, minutes);
            return Schedule(DateTime.Now.AddMinutes(value), null);
        }

        static bool ApplyShutdownMinutes(string text, Action changed)
        {
            int minutes;
            if (!TryParseShutdownValue(text, out minutes)) return false;
            return Schedule(DateTime.Now.AddMinutes(minutes), changed);
        }

        // Shutdown accepts either a plain minute count ("30", "1440") or a
        // duration with colons ("24:00:00", "01:40:00"). Both forms stop at
        // 24 hours, so a full day is the most that can be queued.
        static bool TryParseShutdownValue(string text, out int minutes)
        {
            minutes = 0;
            if (string.IsNullOrEmpty(text)) return false;
            string value = text.Trim().Replace('：', ':');
            if (value.IndexOf(':') >= 0)
            {
                TimeSpan span;
                if (!TryParseShutdownClock(value, out span)) return false;
                if (span.TotalMinutes > 1440) return false;
                minutes = (int)Math.Ceiling(span.TotalMinutes);
                return minutes >= 1 && minutes <= 1440;
            }
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes)) return false;
            return minutes >= 1 && minutes <= 1440;
        }

        // Two colon-separated parts are read as HH:MM for shutdown (24:00 =
        // one day), while three parts are HH:MM:SS. Plain digits stay minutes.
        static bool TryParseShutdownClock(string value, out TimeSpan span)
        {
            span = TimeSpan.Zero;
            string[] parts = value.Split(':');
            if (parts.Length < 2 || parts.Length > 3) return false;
            long h = 0, m = 0, s = 0;
            try
            {
                h = long.Parse(parts[0], CultureInfo.InvariantCulture);
                m = long.Parse(parts[1], CultureInfo.InvariantCulture);
                if (parts.Length == 3) s = long.Parse(parts[2], CultureInfo.InvariantCulture);
            }
            catch { return false; }
            if (h < 0 || h > 24 || m < 0 || m > 59 || s < 0 || s > 59) return false;
            long total = h * 3600 + m * 60 + s;
            if (total < 1 || total > 86400) return false;
            span = TimeSpan.FromSeconds(total);
            return true;
        }

        static string FormatDuration(TimeSpan span)
        {
            long total = (long)Math.Ceiling(span.TotalSeconds);
            if (total < 0) total = 0;
            long h = total / 3600;
            if (h > 99) h = 99;
            long m = total / 60 % 60;
            long s = total % 60;
            return string.Format("{0:00}:{1:00}:{2:00}", h, m, s);
        }

        static bool TryParseDuration(string text, out TimeSpan span)
        {
            span = TimeSpan.Zero;
            if (string.IsNullOrEmpty(text)) return false;
            string value = text.Trim().Replace('：', ':');
            string[] parts = value.Split(':');
            if (parts.Length < 1 || parts.Length > 3) return false;
            long h = 0, m = 0, s = 0;
            try
            {
                if (parts.Length == 1)
                {
                    m = long.Parse(parts[0], CultureInfo.InvariantCulture);
                }
                else if (parts.Length == 2)
                {
                    m = long.Parse(parts[0], CultureInfo.InvariantCulture);
                    s = long.Parse(parts[1], CultureInfo.InvariantCulture);
                }
                else
                {
                    h = long.Parse(parts[0], CultureInfo.InvariantCulture);
                    m = long.Parse(parts[1], CultureInfo.InvariantCulture);
                    s = long.Parse(parts[2], CultureInfo.InvariantCulture);
                }
            }
            catch { return false; }
            if (h < 0 || h > 24 || m < 0 || m > 59 || s < 0 || s > 59) return false;
            long total = h * 3600 + m * 60 + s;
            if (total < 1 || total > 86400) return false;
            span = TimeSpan.FromSeconds(total);
            return true;
        }

        static void ShowInlineEditor(Rectangle screenRect, string value, int maxLength, bool digitsOnly, Action<string> done, IWin32Window owner = null, int minWidth = 0)
        {
            if (activeInlineEditor != null)
            {
                try { activeInlineEditor.Close(); } catch { }
                activeInlineEditor = null;
            }

            ThemePalette theme = Themes.Get(VineDock.VineWidgetTheme.CurrentWidgetTheme());
            Form form = new Form();
            form.FormBorderStyle = FormBorderStyle.None;
            form.StartPosition = FormStartPosition.Manual;
            form.ShowInTaskbar = false;
            // Desktop cards and their popups live in the desktop layer. Keeping the
            // editor owned by the card stops it from jumping above normal apps while
            // still letting the field receive keyboard focus.
            form.TopMost = false;
            form.AutoScaleMode = AutoScaleMode.None;
            int width = Math.Max(Math.Max(72, screenRect.Width), minWidth);
            int height = Math.Max(30, screenRect.Height);
            Rectangle bounds = new Rectangle(screenRect.X, screenRect.Y, width, height);
            // Expand the temporary editor leftwards over the empty label area,
            // keeping its right edge on the field so it never covers the button.
            bounds.X -= (width - screenRect.Width);
            Rectangle work = Screen.FromRectangle(bounds).WorkingArea;
            if (bounds.Right > work.Right) bounds.X = Math.Max(work.Left + 4, work.Right - width - 4);
            if (bounds.Bottom > work.Bottom) bounds.Y = Math.Max(work.Top + 4, work.Bottom - height - 4);
            form.Bounds = bounds;
            form.BackColor = theme.Surface;
            form.ForeColor = theme.Text;

            using (GraphicsPath path = Ink.Round(new RectangleF(0f, 0f, width, height), 8f))
            {
                form.Region = new Region(path);
            }
            form.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (GraphicsPath path = Ink.Round(new RectangleF(0f, 0f, width - 0.5f, height - 0.5f), 8f))
                {
                    using (SolidBrush fill = new SolidBrush(theme.Surface)) e.Graphics.FillPath(fill, path);
                    using (Pen pen = new Pen(theme.Accent, 1.4f)) e.Graphics.DrawPath(pen, path);
                }
            };

            TextBox box = new TextBox();
            box.BorderStyle = BorderStyle.None;
            box.BackColor = theme.Surface;
            box.ForeColor = theme.Text;
            box.Font = VineDock.Typography.Text(10.5f, VineDock.Weight.Semibold);
            box.TextAlign = HorizontalAlignment.Center;
            box.MaxLength = maxLength;
            box.Text = value;
            box.Location = new Point(4, Math.Max(2, (height - 22) / 2));
            box.Width = Math.Max(40, width - 8);
            box.KeyPress += delegate(object sender, KeyPressEventArgs e)
            {
                bool allowed = char.IsControl(e.KeyChar) || char.IsDigit(e.KeyChar) ||
                    (!digitsOnly && (e.KeyChar == ':' || e.KeyChar == '：'));
                if (!allowed) e.Handled = true;
            };
            form.Controls.Add(box);
            form.KeyPreview = true;

            bool finished = false;
            Action<bool> finish = delegate(bool commit)
            {
                if (finished) return;
                finished = true;
                string text = box.Text == null ? "" : box.Text.Trim();
                try { form.Close(); } catch { }
                if (commit && done != null && text.Length > 0) done(text);
            };
            box.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; finish(true); }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; finish(false); }
            };
            form.Deactivate += delegate { finish(true); };
            form.FormClosed += delegate
            {
                if (ReferenceEquals(activeInlineEditor, form)) activeInlineEditor = null;
                form.Dispose();
            };

            activeInlineEditor = form;
            try
            {
                if (owner != null) form.Show(owner);
                else form.Show();
                form.Activate();
                box.Focus();
                box.SelectAll();
            }
            catch (Exception ex) { Config.Log("Show inline input failed: " + ex.Message); }
        }

        [DllImport("user32.dll")]
        static extern bool LockWorkStation();



        public static void RestartComputer()
        {
            if (!ConfirmPower("重启电脑", "确定要立即重启电脑吗？未保存的内容会丢失。")) return;
            if(!RunShutdown("/r /t 0")) return;
            Config.Log("Restart requested");
        }

        public static void ShutdownComputer()
        {
            if (!ConfirmPower("关机", "确定要立即关机吗？未保存的内容会丢失。")) return;
            if(!RunShutdown("/s /t 0")) return;
            Config.SetShutdownAt(DateTime.MinValue);
            Config.Log("Shutdown requested");
        }

        public static void OpenCalculator()
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo("calc.exe");
                info.UseShellExecute = true;
                Process.Start(info);
            }
            catch (Exception ex) { Config.Log("Open calculator failed: " + ex.Message); }
        }

        static bool ConfirmPower(string title, string message)
        {
            // A confirmation raised from a desktop card must be temporarily above
            // normal apps, otherwise it opens behind the foreground window and the
            // restart/shutdown button looks dead.
            return VineDock.TopMostBox.Show(message, title, MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.OK;
        }

        public static void Watch(Action changed)
        {
            DateTime at = Config.ShutdownAt;
            if (at == DateTime.MinValue || at > DateTime.Now) return;
            // Windows owns the scheduled operation. A persisted timestamp is display-only.
            Config.SetShutdownAt(DateTime.MinValue);
            if (changed != null) changed();
        }

        public static void ConfirmExit()
        {
            try
            {
                Type type = Type.GetType("VineDock.SetUi");
                if (type == null) return;
                MethodInfo method = type.GetMethod("ForceStop", BindingFlags.Public | BindingFlags.Static);
                if (method != null) method.Invoke(null, null);
            }
            catch (Exception ex) { Config.Log("Exit desktop failed: " + ex.Message); }
        }

        static int CleanMemory()
        {
            try
            {
                Type type = Type.GetType("VineDock.SystemInfo");
                if (type == null) return 0;
                MethodInfo method = type.GetMethod("CleanMemoryMb", BindingFlags.Public | BindingFlags.Static);
                if (method == null) return 0;
                object value = method.Invoke(null, null);
                return value is int ? (int)value : 0;
            }
            catch (Exception ex)
            {
                Config.Log("Clean memory failed: " + ex.Message);
                return 0;
            }
        }

        internal static string ShutdownError(int code)
        {
            if(code==0) return "";
            if(code==1190 || code==1115) return "已有 Windows 关机计划，已保留原计划。";
            if(code==1116) return "Windows 没有可取消的关机计划。";
            if(code==5) return "Windows 拒绝了电源操作，请检查权限。";
            return "Windows 未确认操作成功，错误码 "+code+"。";
        }
        static bool RunShutdown(string arguments)
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory,"shutdown.exe"), arguments);
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                using(var task=Process.Start(info)) {
                    if(task==null || !task.WaitForExit(2500)) throw new System.IO.IOException("Windows 未及时响应，请先确认系统关机状态。");
                    if(task.ExitCode==0) return true;
                    if(arguments=="/a" && task.ExitCode==1116) Config.SetShutdownAt(DateTime.MinValue);
                    throw new System.IO.IOException(ShutdownError(task.ExitCode));
                }
            }
            catch (Exception ex)
            {
                Config.Log("Power request failed: "+ex.Message);
                VineDock.TopMostBox.Show(ex.Message,"电源操作",MessageBoxButtons.OK,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button1);
                return false;
            }
        }
    }
}
