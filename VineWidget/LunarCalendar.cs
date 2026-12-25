using System;
using System.Globalization;

namespace VineWidget
{
    // Chinese lunisolar helpers built on the .NET ChineseLunisolarCalendar.
    // The calendar already covers 1900-2100, so no hand-maintained lunar table
    // is needed for the date strip or the Spring Festival countdown.
    static class LunarCalendar
    {
        static readonly ChineseLunisolarCalendar Cal = new ChineseLunisolarCalendar();
        static readonly string[] MonthNames =
        {
            "", "正月", "二月", "三月", "四月", "五月", "六月",
            "七月", "八月", "九月", "十月", "冬月", "腊月"
        };
        static readonly string[] DayNames =
        {
            "", "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
            "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
            "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十"
        };

        public struct LunarDate
        {
            public int Year;
            public int Month;
            public int Day;
            public bool Leap;
        }

        public static LunarDate FromSolar(DateTime date)
        {
            LunarDate value = new LunarDate();
            value.Year = Cal.GetYear(date);
            int month = Cal.GetMonth(date);
            int leapMonth = Cal.GetLeapMonth(value.Year);
            if (leapMonth > 0)
            {
                if (month == leapMonth)
                {
                    value.Leap = true;
                    month--;
                }
                else if (month > leapMonth)
                {
                    month--;
                }
            }
            value.Month = month;
            value.Day = Cal.GetDayOfMonth(date);
            return value;
        }

        public static string MonthName(int month)
        {
            if (month < 1) month = 1;
            if (month > 12) month = 12;
            return MonthNames[month];
        }

        public static string DayName(int day)
        {
            if (day < 1) day = 1;
            if (day > 30) day = 30;
            return DayNames[day];
        }


        // Cell subtitle: the first lunar day shows the month name, the others show
        // the day name, matching the compact calendar in the reference.
        public static string CellText(DateTime date)
        {
            return CellText(FromSolar(date));
        }

        public static string CellText(LunarDate lunar)
        {
            if (lunar.Day == 1)
                return (lunar.Leap ? "闰" : "") + MonthName(lunar.Month);
            return DayName(lunar.Day);
        }

        public static DateTime SpringFestival(int lunarYear)
        {
            try { return Cal.ToDateTime(lunarYear, 1, 1, 0, 0, 0, 0); }
            catch { return new DateTime(lunarYear, 2, 6); }
        }

        public static string Festival(DateTime date)
        {
            return Festival(date, FromSolar(date));
        }

        public static string Festival(DateTime date, LunarDate lunar)
        {
            int month = date.Month;
            int day = date.Day;
            if (month == 1 && day == 1) return "元旦";
            if (month == 1 && day == 28) return "小年";
            if (month == 2 && day == 14) return "情人节";
            if (month == 3 && day == 8) return "妇女节";
            if (month == 5 && day == 1) return "劳动节";
            if (month == 5 && day == 4) return "青年节";
            if (month == 6 && day == 1) return "儿童节";
            if (month == 9 && day == 10) return "教师节";
            if (month == 10 && day == 1) return "国庆节";
            if (month == 12 && day == 24) return "平安夜";
            if (month == 12 && day == 25) return "圣诞";
            if (month == 12 && day == 22) return "冬至";

            if (lunar.Month == 1 && lunar.Day == 1) return "春节";
            if (lunar.Month == 1 && lunar.Day == 15) return "元宵";
            if (lunar.Month == 5 && lunar.Day == 5) return "端午";
            if (lunar.Month == 8 && lunar.Day == 15) return "中秋";
            if (lunar.Month == 9 && lunar.Day == 9) return "重阳";
            if (lunar.Month == 12 && lunar.Day == 8) return "腊八";
            return "";
        }

        public static int DaysUntil(DateTime target, DateTime today)
        {
            return Math.Max(0, (target.Date - today.Date).Days);
        }
    }
}
