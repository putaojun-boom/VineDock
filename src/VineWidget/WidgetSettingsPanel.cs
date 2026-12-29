// VineWidget control centre embedded in the VineDock Settings window.
// The visual language follows FullWidget's "instrument" theme: graphite surfaces,
// one mint accent, monospaced figures, 216 px side rail and 232 px gallery cards.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineWidget
{
    class WidgetSettingsPanel : Control
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        // Set by VineWidgetApp.OpenPage before the Settings page is built.
        public static int OpenTab;

        // FullWidget style tokens (ui/control-center/style.css :root), resolved from
        // the active widget theme so the control centre follows 石墨 / 雪白 / 极光
        // instead of staying dark while the rest of Settings turns white.
        static Color BgColor = Color.FromArgb(14, 16, 19);       // #0e1013
        static Color SideColor = Color.FromArgb(11, 13, 16);     // #0b0d10
        static Color PanelColor = Color.FromArgb(20, 23, 28);    // #14171c
        static Color RaiseColor = Color.FromArgb(27, 31, 38);    // #1b1f26
        static Color LineColor = Color.FromArgb(18, 255, 255, 255);
        static Color LineStrong = Color.FromArgb(31, 255, 255, 255);
        static Color FgColor = Color.FromArgb(233, 236, 239);    // #e9ecef
        static Color MutedColor = Color.FromArgb(149, 156, 166); // #959ca6
        static Color FaintColor = Color.FromArgb(106, 113, 123);// #6a717b
        static Color AccentColor = Color.FromArgb(125, 226, 196);// #7de2c4
        static Color AccentInk = Color.FromArgb(11, 21, 18);    // #0b1512
        static Color AccentSoft = Color.FromArgb(31, 125, 226, 196);
        static Color DangerColor = Color.FromArgb(255, 123, 110);

        // The "我的组件" page predates the palette work and used fixed snow colours;
        // it is now driven by the same ThemePalette as the rest of Settings so a
        // Windows light/dark switch cannot leave white cards and black ink behind.
        static Color HomeGreen = Color.FromArgb(52, 199, 89);
        static Color HomeOff = Color.FromArgb(229, 229, 234);
        static Color HomeSep = Color.FromArgb(239, 239, 244);
        static Color HomeGray = Color.FromArgb(110, 110, 115);
        static Color HomeInk = Color.FromArgb(28, 28, 30);

        static void SyncPalette()
        {
            ThemePalette t = Themes.Get(VineDock.VineWidgetTheme.CurrentWidgetTheme());
            BgColor = t.Window;
            SideColor = t.Rail;
            PanelColor = t.Surface;
            RaiseColor = t.SurfaceHover;
            LineColor = t.Border;
            LineStrong = t.SoftBorder;
            FgColor = t.Text;
            MutedColor = t.Muted;
            FaintColor = t.Light ? Color.FromArgb(140, 146, 156) : Color.FromArgb(106, 113, 123);
            AccentColor = t.Accent;
            AccentSoft = Color.FromArgb(31, t.Accent);
            DangerColor = t.Danger;
            HomeGreen = t.Green;
            HomeOff = t.Light ? Color.FromArgb(229, 229, 234) : Color.FromArgb(60, 255, 255, 255);
            HomeSep = Color.FromArgb(t.Light ? 40 : 26, t.Text);
            HomeGray = t.Muted;
            HomeInk = t.Text;
        }

        class Hot
        {
            public RectangleF Rect;
            public Action Action;
            public float Min, Max;
            public Action<float> Slide;
            public Action Commit;
            // 1.0.1: optional preview formatter so an integer row slider can read “7 行”
            // while dragging instead of being formatted as a percentage.
            public Func<float, string> Format;
        }

        readonly List<Hot> hots = new List<Hot>();
        int hover = -1;
        int pressed = -1;
        int dragging = -1;
        Hot activeSlider;
        float previewValue;
        float scroll;
        float maxScroll;
        float contentHeight;
        // Row pitch for this page, resolved once per paint from the shared Settings metrics so a
        // change there moves this page too.
        float U = VineDock.SetMetrics.RowH;

        public WidgetSettingsPanel()
        {
            // SettingsForm computes one resolution-based type scale for the whole window.
            Typo.ExtraScale = VineDock.SetUi.FontScale;
            OpenTab = 0;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = B(10.5f);
            Height = 700;
        }

        // 1 CSS px of the FullWidget layout. Typo.UI already carries the historical
        // 1.32 widget scale and the Settings window's screen scale, so F() cancels the
        // former and follows the latter; metrics use the same factor.
        Font F(float cssPx, FontStyle style)
        {
            // Use the same type roles as the dock and launchpad pages: real family
            // weights (Medium/SemiBold) instead of GDI+ synthetic bold, and points
            // instead of raw pixels so DPI is handled by the same path.
            float points = cssPx * 0.75f * S;
            VineDock.Weight weight = ((style & FontStyle.Bold) != 0) ? VineDock.Weight.Semibold : VineDock.Weight.Regular;
            return VineDock.Typography.Text(points, weight);
        }

        // Dock card headings (SetCard group title) and row labels, exactly the sizes
        // used by Settings.cs so the widget page reads as the same product.
        Font H(float points) { return VineDock.SetFont.Text(points, VineDock.Weight.Semibold); }
        Font B(float points) { return VineDock.SetFont.Text(points, VineDock.Weight.Regular); }

        // The reference layout is a 1560 px control centre at its own scale. S is 1.0
        // there and grows only when Settings raises the type scale for bigger screens.
        float S { get { return Math.Max(1f, Typo.ExtraScale / 1.32f); } }

        float M(float cssPx) { return cssPx * S; }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Typo.ExtraScale = 1f;
            }
            base.Dispose(disposing);
        }

        ThemePalette Theme { get { return Themes.Get(VineDock.VineWidgetTheme.CurrentWidgetTheme()); } }

        // ---------------------------------------------------------------- paint

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            SyncPalette();
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            // No flat fill: the pane behind already paints the liquid-glass sheet, and wiping it here
            // was the difference between this page and the ones built from SetCard.
            hots.Clear();

            RectangleF view = new RectangleF(0, 0, Width, Height);
            GraphicsState state = g.Save();
            g.SetClip(view);
            scrollActivity(g, view);
            DrawMyPage(g, view);
            hoverReset();
            g.Restore(state);
            DrawScrollBar(g, view);
        }

        void hoverReset()
        {
            // hots is rebuilt every paint; keep the hovered index only when still valid.
            if (hover >= hots.Count) hover = -1;
        }

        void scrollActivity(Graphics g, RectangleF view)
        {
            contentHeight = 0;
        }

        // ------------------------------------------------------------- my page

        static readonly string[] HomeIds =
        {
            "clock", "calendar", "shelf-work", "shelf-docs", "github-hot"
        };

        void DrawMyPage(Graphics g, RectangleF view)
        {
            // Same reading column as every other Settings page (44 px gutters, 1080 cap, centred).
            // This page paints itself instead of using SetCard, so it has to read the shared numbers
            // rather than keep its own: it used to start 32 px in with a narrower gutter and put the
            // group title inside the card, which made it look like a different app.
            float pad = M(VineDock.SetMetrics.OuterMargin);
            float contentW = Math.Min(Math.Max(M(640f), view.Width - pad * 2f), M(VineDock.SetMetrics.ColumnMax));
            float x = view.X + Math.Max(pad, (view.Width - contentW) / 2f);
            float top = view.Y + M(12f);
            U = M(VineDock.SetMetrics.RowH);
            float headH = M(VineDock.SetMetrics.HeadH);
            float gapAbove = M(VineDock.SetMetrics.HeadGapAbove);
            float gapBelow = M(VineDock.SetMetrics.HeadGapBelow);
            float cardGap = M(VineDock.SetMetrics.CardGap);
            float listH = HomeIds.Length * U;
            // 1.0.1: one more settings row — 收纳框每页行数.
            float settingsH = 9 * U;

            contentHeight = gapAbove + headH + gapBelow + listH + cardGap +
                            headH + gapBelow + settingsH + M(16f);
            maxScroll = Math.Max(0, contentHeight - view.Height);
            if (scroll < 0) scroll = 0;
            if (scroll > maxScroll) scroll = maxScroll;

            float y = top - scroll;
            DrawHomeHead(g, "我的组件", "桌面上有 " + Config.VisibleIds().Count.ToString(CultureInfo.InvariantCulture) + " 个",
                x, y, contentW, headH);
            y += headH + gapBelow;
            DrawHomeList(g, new RectangleF(x, y, contentW, listH));
            y += listH + cardGap;
            DrawHomeHead(g, "设置", null, x, y, contentW, headH);
            y += headH + gapBelow;
            DrawHomeSettings(g, new RectangleF(x, y, contentW, settingsH));
        }

        // Group heading, drawn outside the card exactly like Settings.Head() + its card.
        void DrawHomeHead(Graphics g, string title, string right, float x, float y, float w, float h)
        {
            Ink.Text(g, title, H(12f), VineDock.SetUi.Text,
                new RectangleF(x, y, w, h), StringAlignment.Near, StringAlignment.Center);
            if (string.IsNullOrEmpty(right)) return;
            Font f = B(10f);
            float rw = Math.Min(M(220f), TextWidth(g, right, f) + M(4f));
            Ink.Text(g, right, f, VineDock.SetUi.Dim,
                new RectangleF(x + w - rw, y, rw, h), StringAlignment.Far, StringAlignment.Center);
        }

        void DrawHomeSettings(Graphics g, RectangleF rect)
        {
            DrawCardShell(g, rect);
            float left = rect.X + M(VineDock.SetMetrics.RowInset);
            float right = rect.Right - M(VineDock.SetMetrics.RowInset);
            float w = right - left;
            float rowY = rect.Y;
            if (rowY + U > rect.Bottom) return;
            rowY = HomeSettingToggle(g, "排列模式", Config.FreeLayout, left, rowY, w, delegate(bool v)
            {
                Config.Set("free-layout", v ? "1" : "0");
                Program.Apply();
            });
            if (rowY + U > rect.Bottom) return;
            rowY = HomeSettingSlider(g, "组件大小", left, rowY, w, Config.Scale, 0.70f, Config.MaxScale,
                (Config.Scale * 100f).ToString("0", CultureInfo.InvariantCulture) + "%",
                delegate(float v) { Config.SetScale(v); },
                delegate { Program.Apply(); });
            if (rowY + U > rect.Bottom) return;
            rowY = HomeSettingSlider(g, "收纳框每页行数", left, rowY, w, Config.ShelfPageRows,
                Config.MinShelfPageRows, Config.MaxShelfPageRows,
                Config.ShelfPageRows.ToString(CultureInfo.InvariantCulture) + " 行",
                delegate(float v)
                {
                    int rows = Math.Max(Config.MinShelfPageRows, Math.Min(Config.MaxShelfPageRows, (int)Math.Round(v)));
                    Config.SetShelfPageRows(rows);
                    if (Program.Board != null) Program.Board.ResetShelfPaging(rows);
                },
                delegate { Program.Apply(); Invalidate(); },
                delegate(float v)
                {
                    int rows = Math.Max(Config.MinShelfPageRows, Math.Min(Config.MaxShelfPageRows, (int)Math.Round(v)));
                    return rows.ToString(CultureInfo.InvariantCulture) + " 行";
                });
            if (rowY + U > rect.Bottom) return;
            rowY = HomeSettingToggle(g, "收纳框标题图标", Config.ShowWidgetIcons, left, rowY, w, delegate(bool v)
            {
                Config.SetShowWidgetIcons(v);
                Program.Apply();
            });
            if (rowY + U > rect.Bottom) return;
            rowY = HomeSettingToggle(g, "文件日期和类型", Config.ShowWidgetMeta, left, rowY, w, delegate(bool v)
            {
                Config.SetShowWidgetMeta(v);
                Program.Apply();
            });
            if (rowY + U > rect.Bottom) return;
            rowY = HomeSettingToggle(g, "独立窗口", Config.IndependentCards, left, rowY, w, delegate(bool v)
            {
                Config.Set("independent-cards", v ? "1" : "0");
                Program.Apply();
            });
            if (rowY + U > rect.Bottom) return;
            rowY = HomeSettingAction(g, "数据目录", "打开", left, rowY, w, delegate
            {
                VineDock.ShellOpen.Open(Config.DataDir);
            });
            if (rowY + U > rect.Bottom) return;
            rowY = HomeSettingAction(g, "恢复默认大小", "重置", left, rowY, w, delegate
            {
                Config.RestoreBaseline(true, false);
                Program.Apply();
                Invalidate();
            });
            if (rowY + U > rect.Bottom) return;
            rowY = HomeSettingAction(g, "重置布局", "重置", left, rowY, w, delegate
            {
                Config.RestoreBaseline(true, true);
                Program.Apply();
                Invalidate();
            }, true);
        }

        // One card shell for both pages: identical fill, rim and corner radius to SetCard so the
        // widget page and the rest of Settings cannot drift apart again.
        void DrawCardShell(Graphics g, RectangleF rect)
        {
            using (SolidBrush fill = new SolidBrush(VineDock.SetUi.Card))
            {
                Ink.FillRound(g, fill, rect, M(VineDock.SetMetrics.Radius));
            }
            using (Pen line = new Pen(VineDock.SetUi.CardLine, 1f))
            {
                g.DrawPath(line, Ink.Round(rect, M(VineDock.SetMetrics.Radius)));
            }
        }

        void DrawHomeList(Graphics g, RectangleF rect)
        {
            DrawCardShell(g, rect);
            HashSet<string> visible = Config.VisibleIds();
            float left = rect.X + M(VineDock.SetMetrics.RowInset);
            float right = rect.Right - M(VineDock.SetMetrics.RowInset);

            float rowY = rect.Y;
            for (int i = 0; i < HomeIds.Length; i++)
            {
                string id = HomeIds[i];
                WidgetDef def = Catalog.ById(id);
                bool on = visible.Contains(id);
                RectangleF row = new RectangleF(left, rowY, right - left, U);
                RectangleF icon = new RectangleF(row.X, row.Y + (U - M(20f)) / 2f, M(20f), M(20f));
                Glyph.Draw(g, def == null ? GlyphKind.Widgets : GlyphFor(def), icon,
                    on ? VineDock.SetUi.Text : VineDock.SetUi.Dim, 1.5f);
                Ink.Text(g, def == null ? id : def.Name, B(11.2f), VineDock.SetUi.Text,
                    new RectangleF(row.X + M(32f), row.Y, row.Width - M(104f), row.Height), StringAlignment.Near, StringAlignment.Center);
                RectangleF sw = new RectangleF(row.Right - M(44f), row.Y + (U - M(24f)) / 2f, M(44f), M(24f));
                DrawGreenSwitch(g, sw, on);
                AddHot(sw, delegate
                {
                    Config.SetVisible(id, !on);
                    Program.Apply();
                    Invalidate();
                });
                if (i < HomeIds.Length - 1)
                {
                    using (Pen line = new Pen(VineDock.SetUi.RowLine, 1f))
                    {
                        g.DrawLine(line, row.X, row.Bottom, row.Right, row.Bottom);
                    }
                }
                rowY += U;
            }
        }

        void DrawGreenSwitch(Graphics g, RectangleF rect, bool on)
        {
            using (GraphicsPath path = Ink.Round(rect, rect.Height / 2f))
            using (SolidBrush fill = new SolidBrush(on ? HomeGreen : HomeOff))
            {
                g.FillPath(fill, path);
            }
            float knob = rect.Height - 6f;
            float kx = on ? rect.Right - knob - 3f : rect.X + 3f;
            using (SolidBrush knobBrush = new SolidBrush(Color.White))
            {
                g.FillEllipse(knobBrush, kx, rect.Y + 3f, knob, knob);
            }
        }

        float HomeSettingToggle(Graphics g, string label, bool value, float x, float y, float w, Action<bool> set, bool last = false)
        {
            Ink.Text(g, label, B(11.2f), VineDock.SetUi.Text, new RectangleF(x, y, w - M(70f), U), StringAlignment.Near, StringAlignment.Center);
            RectangleF sw = new RectangleF(x + w - M(44f), y + (U - M(24f)) / 2f, M(44f), M(24f));
            DrawGreenSwitch(g, sw, value);
            AddHot(sw, delegate { set(!value); Invalidate(); });
            if (!last)
            {
                using (Pen line = new Pen(VineDock.SetUi.RowLine, 1f))
                {
                    g.DrawLine(line, x, y + U, x + w, y + U);
                }
            }
            return y + U;
        }

        float HomeSettingSlider(Graphics g, string label, float x, float y, float w, float value,
            float min, float max, string text, Action<float> set, Action commit,
            Func<float, string> format = null, bool last = false)
        {
            Ink.Text(g, label, B(11.2f), VineDock.SetUi.Text, new RectangleF(x, y, M(160f), U), StringAlignment.Near, StringAlignment.Center);
            float trackX = x + M(180f);
            float trackW = Math.Max(M(80f), w - M(180f) - M(96f));
            RectangleF track = new RectangleF(trackX, y + U / 2f - M(2f), trackW, M(4f));
            int hot = AddSlider(track, min, max, value, set, commit, format);
            if (dragging == hot) Preview(out value, out text);
            float p = (value - min) / Math.Max(0.0001f, max - min);
            using (SolidBrush fill = new SolidBrush(HomeOff))
            {
                Ink.FillRound(g, fill, track, M(2f));
            }
            using (SolidBrush fill = new SolidBrush(AccentColor))
            {
                Ink.FillRound(g, fill, new RectangleF(track.X, track.Y, track.Width * p, track.Height), M(2f));
            }
            float knob = M(16f);
            float kx = track.X + track.Width * p - knob / 2f;
            using (SolidBrush fill = new SolidBrush(Color.White))
            {
                g.FillEllipse(fill, kx, y + U / 2f - knob / 2f, knob, knob);
            }
            using (Pen ring = new Pen(LineStrong, 1f))
            {
                g.DrawEllipse(ring, kx, y + U / 2f - knob / 2f, knob, knob);
            }
            Ink.Text(g, text, B(10f), VineDock.SetUi.Dim,
                new RectangleF(x + w - M(80f), y, M(80f), U), StringAlignment.Far, StringAlignment.Center);

            if (!last)
            {
                using (Pen line = new Pen(VineDock.SetUi.RowLine, 1f))
                {
                    g.DrawLine(line, x, y + U, x + w, y + U);
                }
            }
            return y + U;
        }


        float HomeSettingAction(Graphics g, string label, string action, float x, float y, float w, Action run, bool last = false)
        {
            Ink.Text(g, label, B(11.2f), VineDock.SetUi.Text, new RectangleF(x, y, w - M(100f), U), StringAlignment.Near, StringAlignment.Center);
            RectangleF button = new RectangleF(x + w - M(76f), y + (U - M(26f)) / 2f, M(76f), M(26f));
            DrawButton(g, button, action, false, false, M(6f));
            AddHot(button, run);
            if (!last)
            {
                using (Pen line = new Pen(VineDock.SetUi.RowLine, 1f))
                {
                    g.DrawLine(line, x, y + U, x + w, y + U);
                }
            }
            return y + U;
        }

        // ------------------------------------------------------------- widgets

        void DrawButton(Graphics g, RectangleF rect, string label, bool primary, bool danger, float radius)
        {
            DrawButton(g, rect, label, primary, danger, radius, false);
        }

        void DrawButton(Graphics g, RectangleF rect, string label, bool primary, bool danger, float radius, bool disabled)
        {
            int hotIndex = hots.Count;
            bool hovered = !disabled && hover == hotIndex;
            Color fill, text, outline;
            if (disabled)
            {
                fill = Color.FromArgb(12, 255, 255, 255);
                text = FaintColor;
                outline = LineColor;
            }
            else if (danger)
            {
                fill = hovered ? Color.FromArgb(40, DangerColor) : Color.FromArgb(0, DangerColor);
                text = DangerColor;
                outline = Color.FromArgb(70, DangerColor);
            }
            else if (primary)
            {
                fill = hovered ? Color.FromArgb(255, 138, 233, 203) : AccentColor;
                text = AccentInk;
                outline = AccentColor;
            }
            else
            {
                fill = hovered ? Color.FromArgb(26, 255, 255, 255) : Color.FromArgb(0, 255, 255, 255);
                text = hovered ? FgColor : FgColor;
                outline = LineStrong;
            }
            using (GraphicsPath path = Ink.Round(rect, radius))
            {
                using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                using (Pen pen = new Pen(outline, 1f)) g.DrawPath(pen, path);
            }
            Ink.Text(g, label, B(10.5f), text, rect,
                StringAlignment.Center, StringAlignment.Center);
        }

        float SliderRow(Graphics g, string label, string sub, float x, float y, float w, float value,
            float min, float max, string text, Action<float> set, Action commit)
        {
            if (sub == null)
            {
                Ink.Text(g, label, B(10.5f), FgColor, x, y + M(12f), Math.Min(M(190f), w * 0.4f), M(20f));
            }
            else
            {
                Ink.Text(g, label, B(10.5f), FgColor, x, y + M(4f), Math.Min(M(220f), w * 0.4f), M(20f));
                Ink.Text(g, sub, B(10f), MutedColor, x, y + M(24f), Math.Min(M(220f), w * 0.4f), M(18f));
            }
            float trackX = x + Math.Min(M(260f), w * 0.42f);
            float trackW = w - (trackX - x) - M(90f);
            RectangleF track = new RectangleF(trackX, y + M(16f), Math.Max(M(80f), trackW), M(4f));
            int hotIndex = AddSlider(track, min, max, value, set, commit);
            if (dragging == hotIndex) Preview(out value, out text);
            float p = (value - min) / Math.Max(0.0001f, max - min);
            using (SolidBrush rail = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
            {
                Ink.FillRound(g, rail, track, track.Height / 2f);
            }
            using (SolidBrush fill = new SolidBrush(AccentColor))
            {
                Ink.FillRound(g, fill, new RectangleF(track.X, track.Y, track.Width * p, track.Height), track.Height / 2f);
            }
            float knob = M(16f);
            float kx = track.X + track.Width * p - knob / 2f;
            using (SolidBrush brush = new SolidBrush(FgColor))
            {
                g.FillEllipse(brush, kx, track.Y + track.Height / 2f - knob / 2f, knob, knob);
            }
            using (Pen ring = new Pen(LineStrong, 1f))
            {
                g.DrawEllipse(ring, kx, track.Y + track.Height / 2f - knob / 2f, knob, knob);
            }
            Ink.Text(g, text, B(10.5f), MutedColor,
                new RectangleF(x + w - M(80f), y, M(80f), M(36f)), StringAlignment.Far, StringAlignment.Center);
            using (Pen line = new Pen(LineColor, 1f))
            {
                g.DrawLine(line, x, y + M(44f), x + w, y + M(44f));
            }
            return y + M(45f);
        }

        void DrawScrollBar(Graphics g, RectangleF view)
        {
            if (maxScroll <= 0.5f) return;
            float top = M(64f);
            float railH = Math.Max(M(40f), Height - top - M(16f));
            float thumbH = Math.Max(M(36f), railH * (railH / Math.Max(railH, contentHeight)));
            float travel = Math.Max(0, railH - thumbH);
            float thumbY = top + travel * Math.Min(1, scroll / maxScroll);
            using (SolidBrush rail = new SolidBrush(Theme.Light ? Color.FromArgb(24, 0, 0, 0) : Color.FromArgb(18, 255, 255, 255)))
            {
                Ink.FillRound(g, rail, new RectangleF(Width - M(12f), top, M(4f), railH), M(2f));
            }
            using (SolidBrush thumb = new SolidBrush(Theme.Light ? Color.FromArgb(92, 0, 0, 0) : Color.FromArgb(56, 255, 255, 255)))
            {
                Ink.FillRound(g, thumb, new RectangleF(Width - M(12f), thumbY, M(4f), thumbH), M(2f));
            }
        }

        static GlyphKind GlyphFor(WidgetDef def)
        {
            if (def != null && def.Glyph != GlyphKind.Widgets) return def.Glyph;
            if (def == null) return GlyphKind.Widgets;
            switch (def.Kind)
            {
                case WidgetKind.Clock: return GlyphKind.Clock;
                case WidgetKind.Calendar: return GlyphKind.Calendar;
                case WidgetKind.ShelfWork:
                case WidgetKind.ShelfDocs: return GlyphKind.Folder;
                default: return GlyphKind.Widgets;
            }
        }

        float TextWidth(Graphics g, string text, Font font)
        {
            return g.MeasureString(text, font).Width;
        }

        // ------------------------------------------------------------- input

        int AddHot(RectangleF rect, Action action)
        {
            Hot hot = new Hot();
            hot.Rect = rect;
            hot.Action = action;
            hots.Add(hot);
            return hots.Count - 1;
        }

        int AddSlider(RectangleF rect, float min, float max, float value, Action<float> slide, Action commit,
            Func<float, string> format = null)
        {
            RectangleF hit = rect;
            hit.Y -= M(12f);
            hit.Height += M(24f);
            Hot hot = new Hot();
            hot.Rect = hit;
            hot.Min = min;
            hot.Max = max;
            hot.Slide = slide;
            hot.Commit = commit;
            hot.Format = format;
            hots.Add(hot);
            return hots.Count - 1;
        }

        int FindHot(PointF point)
        {
            for (int i = hots.Count - 1; i >= 0; i--)
            {
                if (hots[i].Rect.Contains(point)) return i;
            }
            return -1;
        }

        void Preview(out float value, out string text)
        {
            value = previewValue;
            if (activeSlider != null && activeSlider.Format != null)
            {
                text = activeSlider.Format(value);
                return;
            }
            text = (value * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        void ApplySlider(PointF point, bool commit)
        {
            // Painting rebuilds hots. Use the track and callbacks from mouse-down.
            Hot hot = activeSlider;
            if (hot == null) return;
            float p = (point.X - hot.Rect.X) / Math.Max(1f, hot.Rect.Width);
            float value = hot.Min + (hot.Max - hot.Min) * Math.Max(0f, Math.Min(1f, p));
            if (!commit)
            {
                if (previewValue == value) return;
                previewValue = value;
                Invalidate();
                return;
            }
            EndSlide();
            hot.Slide(value);
            if (hot.Commit != null) hot.Commit();
        }

        void EndSlide()
        {
            dragging = pressed = -1;
            activeSlider = null;
            previewValue = 0;
            if (Capture) Capture = false;
            Invalidate();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && activeSlider != null) EndSlide();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging >= 0)
            {
                ApplySlider(e.Location, false);
                return;
            }
            int found = FindHot(e.Location);
            if (found != hover)
            {
                hover = found;
                Cursor = found >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int found = FindHot(e.Location);
            pressed = found;
            if (found >= 0 && hots[found].Slide != null)
            {
                dragging = found;
                activeSlider = hots[found];
                Capture = true;
                ApplySlider(e.Location, false);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            if (dragging >= 0)
            {
                ApplySlider(e.Location, true);
                return;
            }
            int found = FindHot(e.Location);
            if (pressed >= 0 && pressed == found && found < hots.Count)
            {
                Action action = hots[pressed].Action;
                pressed = -1;
                if (action != null) action();
            }
            else
            {
                pressed = -1;
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1)
            {
                hover = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            WheelBy(e.Delta);
        }

        internal void WheelBy(int delta)
        {
            if (dragging >= 0 || maxScroll <= 0.5f) return;
            float next = scroll - delta / 120f * M(56f);
            next = Math.Max(0, Math.Min(maxScroll, next));
            if (Math.Abs(next - scroll) < 0.1f) return;
            scroll = next;
            hover = -1;
            Invalidate();
        }

    }
}
