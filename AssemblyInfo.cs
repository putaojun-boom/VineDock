using System.Reflection;
using System.Runtime.InteropServices;

#if SETUP_APP
[assembly: AssemblyTitle("VineDock 安装程序")]
[assembly: AssemblyDescription("安装 VineDock")]
#elif UNINSTALL_APP
[assembly: AssemblyTitle("VineDock 卸载程序")]
[assembly: AssemblyDescription("卸载 VineDock")]
#elif RECOVERY_APP
[assembly: AssemblyTitle("VineDock 恢复工具")]
[assembly: AssemblyDescription("恢复 Windows 桌面环境")]
#elif ISLAND_APP
[assembly: AssemblyTitle("VineIsland")]
[assembly: AssemblyDescription("VineDock 独立灵动岛")]
#else
[assembly: AssemblyTitle("VineDock")]
[assembly: AssemblyDescription("macOS 风格的程序坞、顶栏、调度中心与内置 VineWidget 桌面组件")]
#endif
#if ISLAND_APP
[assembly: AssemblyProduct("VineIsland")]
#else
[assembly: AssemblyProduct("VineDock")]
#endif
#if SETUP_APP || UNINSTALL_APP
[assembly: AssemblyCompany("葡萄君")]
[assembly: AssemblyCopyright("© 2025 葡萄君")]
#else
[assembly: AssemblyCompany("葡萄坞")]
[assembly: AssemblyCopyright("© 2025 葡萄坞")]
#endif
[assembly: ComVisible(false)]
[assembly: AssemblyVersion(VineRelease.Version)]
[assembly: AssemblyFileVersion(VineRelease.Version)]
[assembly: AssemblyInformationalVersion(VineRelease.Version)]

internal static class VineRelease
{
    internal const string Version = "1.0.15";
}