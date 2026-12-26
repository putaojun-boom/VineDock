using System;
using System.Drawing;

namespace VineWidget
{
    enum WidgetKind
    {
        Clock,
        Calendar,
        ShelfWork,
        ShelfDocs,
        GithubHot
    }

    class WidgetDef
    {
        public string Id;
        public string Name;
        public WidgetKind Kind;
        public float Width;
        public float Height;
        public GlyphKind Glyph;
        public Color AccentColor;

        public WidgetDef(string id, string name, WidgetKind kind,
            float width, float height, GlyphKind glyph = GlyphKind.Widgets, string accentHex = null)
        {
            Id = id;
            Name = name;
            Kind = kind;
            Width = width;
            Height = height;
            Glyph = glyph;
            AccentColor = ParseColor(accentHex);
        }

        static Color ParseColor(string value)
        {
            if (string.IsNullOrEmpty(value)) return Color.Empty;
            try { return ColorTranslator.FromHtml(value); }
            catch { return Color.Empty; }
        }
    }

    static class Catalog
    {
        static WidgetDef[] all;

        static readonly WidgetDef[] Builtins =
        {
            new WidgetDef("clock", "时钟", WidgetKind.Clock, 300f, 150f, GlyphKind.Clock),
            new WidgetDef("shelf-work", "工作收纳框", WidgetKind.ShelfWork, 340f, 312f, GlyphKind.Folder),
            new WidgetDef("shelf-docs", "常用文档", WidgetKind.ShelfDocs, 340f, 312f, GlyphKind.Folder),
            new WidgetDef("calendar", "日历", WidgetKind.Calendar, 470f, 310f, GlyphKind.Calendar),
            new WidgetDef("github-hot", "GitHub 热榜", WidgetKind.GithubHot, 340f, 312f, GlyphKind.Branch, "#2EA44F")
        };

        static Catalog()
        {
            all = BuildAll();
        }

        public static WidgetDef[] All
        {
            get { return all; }
        }

        public static WidgetDef ById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < all.Length; i++)
            {
                if (string.Equals(all[i].Id, id, StringComparison.OrdinalIgnoreCase)) return all[i];
            }
            return null;
        }

        public static void Reload()
        {
            all = BuildAll();
        }

        static WidgetDef[] BuildAll()
        {
            return (WidgetDef[])Builtins.Clone();
        }
    }
}
