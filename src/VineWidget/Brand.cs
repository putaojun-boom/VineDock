using System.Reflection;

namespace VineWidget
{
    static class Brand
    {
        public const string Name = "VineWidget";
        public const string Slug = "VineWidget";
        public const string Version = "1.0.16";
        public const string Author = "VineWidget";
        public const string Tagline = "桌面小组件，安静地待在壁纸上";
        public const string DataFolder = "VineDock";

        // Inside VineDock the assembly version is the product version (1.0.16);
        // the standalone preview fallback is kept on the same product version.
        public static string DisplayVersion
        {
            get
            {
                try
                {
                    System.Version version = Assembly.GetExecutingAssembly().GetName().Version;
                    if (version != null) return version.ToString(3);
                }
                catch { }
                return Version;
            }
        }
    }
}
