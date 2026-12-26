// Left-side desktop widgets: only exist while VineDock is running, so the real desktop is untouched.
// The board is a no-activate layered window owned by the desktop; ordinary windows stay above it.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    // Everything the Settings > Widgets page changes is stored as ordinary dock.txt directives, so the
    // board can pick it up without rebuilding the window and the choice survives a restart.
    static class WidgetCfg
    {
        // Carry a dock.txt written by an older build over to the card set: while the retired
        // "@widgets off" switch said the board was hidden, the cards themselves were still
        // marked visible, which is exactly the split that produced the ghost cards. If that
        // key says off, the board keeps starting empty; either way the key is retired.
        static WidgetCfg()
        {
            try
            {
                if (SetCfg.Get("widgets") == null) return;
                if (!SetCfg.GetBool("widgets", true) &&
                    global::VineWidget.Config.VisibleIds().Count > 0)
                    global::VineWidget.Config.SetVisibleAll(null);
                SetCfg.Set("widgets", null, false);
            }
            catch { }
        }

        // 「小组件」tile owns the clock and the calendar, and nothing else. It used to be a master
        // switch over the whole board, which is exactly why switching the shelves back on also lit
        // this tile: showing the board again revealed every card that was still marked visible,
        // clock and calendar included. Each tile now edits its own cards, so neither can move the
        // other one's state or its lamp.
        static readonly string[] WidgetIds = { "clock", "calendar" };

        public static bool IsOn
        {
            get
            {
                try
                {
                    HashSet<string> visible = global::VineWidget.Config.VisibleIds();
                    for (int i = 0; i < WidgetIds.Length; i++) if (visible.Contains(WidgetIds[i])) return true;
                }
                catch { }
                return false;
            }
        }

        public static bool AnyVisible
        {
            get
            {
                try { return global::VineWidget.Config.VisibleIds().Count > 0; }
                catch { return false; }
            }
        }

        public static void Toggle()
        {
            try
            {
                HashSet<string> visible = global::VineWidget.Config.VisibleIds();
                bool on = IsOn;
                for (int i = 0; i < WidgetIds.Length; i++)
                {
                    if (on) visible.Remove(WidgetIds[i]);
                    else visible.Add(WidgetIds[i]);
                }
                global::VineWidget.Config.SetVisibleAll(new List<string>(visible));
                var board = global::VineWidget.Program.Board;
                if (board == null) return;
                // The board itself always exists; it only needs a Reposition to pick the new card
                // set up. Cards are separate windows, so hiding one card never touches another.
                if (!board.Visible) board.Show();
                board.Reposition();
            }
            catch { }
        }

        // The two shelf cards are their own switch ("桌面收纳" tile). It only ever touches these two
        // ids, so the clock and the calendar keep whatever the user chose for them.
        static readonly string[] ShelfIds = { "shelf-work", "shelf-docs" };

        public static bool ShelfOn
        {
            get
            {
                try
                {
                    HashSet<string> visible = global::VineWidget.Config.VisibleIds();
                    for (int i = 0; i < ShelfIds.Length; i++) if (visible.Contains(ShelfIds[i])) return true;
                }
                catch { }
                return false;
            }
        }

        // What the "桌面收纳" tile should look like: the two shelf cards themselves. There is no
        // master switch above them any more, so this reads the cards' own state and can never be
        // dragged off by another tile.
        public static bool ShelfVisible
        {
            get { return ShelfOn; }
        }

        public static void ToggleShelf()
        {
            try
            {
                HashSet<string> visible = global::VineWidget.Config.VisibleIds();
                bool on = ShelfOn;
                if (on)
                {
                    // Remember which of the two were showing, so switching the tile back on restores
                    // exactly that instead of revealing the one the user had hidden on purpose.
                    List<string> keep = new List<string>();
                    for (int i = 0; i < ShelfIds.Length; i++) if (visible.Contains(ShelfIds[i])) keep.Add(ShelfIds[i]);
                    if (keep.Count > 0) global::VineWidget.Config.SetShelfStash(string.Join(",", keep.ToArray()));
                    for (int i = 0; i < ShelfIds.Length; i++) visible.Remove(ShelfIds[i]);
                }
                else
                {
                    string stash = global::VineWidget.Config.ShelfStash();
                    List<string> back = new List<string>();
                    if (stash.IndexOf("shelf-work", StringComparison.OrdinalIgnoreCase) >= 0) back.Add("shelf-work");
                    if (stash.IndexOf("shelf-docs", StringComparison.OrdinalIgnoreCase) >= 0) back.Add("shelf-docs");
                    if (back.Count == 0) back.Add("shelf-work"); // never stashed: bring back one, not both
                    for (int i = 0; i < back.Count; i++) visible.Add(back[i]);
                }
                global::VineWidget.Config.SetVisibleAll(new List<string>(visible));
                var board = global::VineWidget.Program.Board;
                if (board != null)
                {
                    // Only this tile's own cards change. The clock and the calendar keep whatever
                    // the 「小组件」tile left them as, and that tile's lamp is not touched either.
                    if (!board.Visible) board.Show();
                    board.Reposition();
                }
            }
            catch { }
        }
    }
    static class Lunar
    {
        static readonly System.Globalization.ChineseLunisolarCalendar Cal = new System.Globalization.ChineseLunisolarCalendar();
        static readonly string[] DayNames =
        {
            "初一","初二","初三","初四","初五","初六","初七","初八","初九","初十",
            "十一","十二","十三","十四","十五","十六","十七","十八","十九","二十",
            "廿一","廿二","廿三","廿四","廿五","廿六","廿七","廿八","廿九","三十"
        };
        static readonly string[] MonthNames = { "正", "二", "三", "四", "五", "六", "七", "八", "九", "十", "冬", "腊" };

        internal static string Full(DateTime dt)
        {
            int ly, lm, ld;
            try
            {
                ly = Cal.GetYear(dt);
                lm = Cal.GetMonth(dt);
                ld = Cal.GetDayOfMonth(dt);
            }
            catch { return null; }

            int leap = Cal.GetLeapMonth(ly);
            bool isLeap = leap > 0 && lm == leap;
            int real = (leap > 0 && lm >= leap) ? lm - 1 : lm;
            string m = MonthNames[Math.Max(0, Math.Min(11, real - 1))] + "月";
            string d = ld >= 1 && ld <= 30 ? DayNames[ld - 1] : "";
            return (isLeap ? "闰" : "") + m + d;
        }

        internal static string Sub(DateTime dt, out bool festival)
        {
            festival = false;
            string solar = SolarFestival(dt);
            if (solar != null) { festival = true; return solar; }

            int ly, lm, ld;
            try
            {
                ly = Cal.GetYear(dt);
                lm = Cal.GetMonth(dt);
                ld = Cal.GetDayOfMonth(dt);
            }
            catch { return null; }

            int leap = Cal.GetLeapMonth(ly);          // 0 when the year has no leap month
            bool isLeap = leap > 0 && lm == leap;
            int real = (leap > 0 && lm >= leap) ? lm - 1 : lm;

            string f = LunarFestival(real, ld, isLeap);
            if (f != null) { festival = true; return f; }
            if (ld == 1) return MonthNames[Math.Max(0, Math.Min(11, real - 1))] + "月";
            return ld >= 1 && ld <= 30 ? DayNames[ld - 1] : null;
        }

        static string LunarFestival(int month, int day, bool leapMonth)
        {
            if (leapMonth) return null;
            if (month == 1 && day == 1) return "春节";
            if (month == 1 && day == 15) return "元宵";
            if (month == 5 && day == 5) return "端午";
            if (month == 7 && day == 7) return "七夕";
            if (month == 8 && day == 15) return "中秋";
            if (month == 9 && day == 9) return "重阳";
            if (month == 12 && day == 8) return "腊八";
            if (month == 12 && day == 23) return "小年";
            return null;
        }

        static string SolarFestival(DateTime dt)
        {
            int m = dt.Month, d = dt.Day, y = dt.Year % 100;
            if (m == 1 && d == 1) return "元旦";
            if (m == 2 && d == 14) return "情人节";
            if (m == 3 && d == 8) return "妇女节";
            if (m == 4 && d == Qingming(y)) return "清明";
            if (m == 5 && d == 1) return "劳动节";
            if (m == 6 && d == 1) return "儿童节";
            if (m == 9 && d == 10) return "教师节";
            if (m == 10 && d == 1) return "国庆节";
            if (m == 11 && d == 11) return "双十一";
            if (m == 12 && d == 25) return "圣诞";
            if (m == 12 && d == Dongzhi(y)) return "冬至";
            return null;
        }

        // 21st-century solar-term approximation (寿星公式)
        static int Qingming(int y) { return (int)(y * 0.2422 + 4.81) - (int)(y / 4); }
        static int Dongzhi(int y) { return (int)(y * 0.2422 + 21.94) - (int)(y / 4); }
    }
}
