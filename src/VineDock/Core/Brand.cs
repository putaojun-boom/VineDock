// 产品身份：界面上能看到的名称、署名，以及所有带名字的路径 / 计划任务都从这里取。
// 只改这一处就能整体改名（publish.ps1 也从这里读 Slug 来命名 exe）。
namespace VineDock
{
    static class Brand
    {
        public const string Name = "VineDock";              // 显示名
        public const string Slug = "VineDock";              // exe、目录、计划任务（纯 ASCII）
        public const string Author = "葡萄君";
        public const string Copyright = "© 2025 葡萄君";
        public const string Tagline = "macOS 风格的程序坞、顶栏与调度中心";
        public const string DataFolder = "VineDock";        // %APPDATA%\VineDock

        public const string TaskGuard = "VineDockGuard";        // 自启 / 重启用的计划任务
        public const string TaskAutoStart = "VineDockAutoStart";
    }
}
