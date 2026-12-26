# 本地构建

使用 Windows x64、Windows PowerShell 5.1 和 .NET Framework 4.x。在仓库根目录依次运行以下命令。

```powershell
powershell.exe -NoProfile -File .\重建.ps1
powershell.exe -NoProfile -File .\tests\Verify.ps1
```

构建产物在 scratch 下。验证脚本检查按钮位置、更新选择和内嵌文件，不会安装程序或最小化用户窗口。

| 目录 | 内容 |
| --- | --- |
| src/VineDock | 主程序。Dock、Desktop、Island、Settings 分别对应程序坞、桌面、灵动岛与设置 |
| src/VineWidget 与 src/VineDockWidgets | 小组件和主程序的连接代码 |
| src/installer | 安装、卸载和桌面恢复工具 |
| build | 主程序与灵动岛的共享编译脚本、安装打包脚本 |
| assets 与 tools | 默认配置、图标、字体、镜像工具和相关许可 |
| tests | 离线验证脚本与窗口主题测试 |
| docs | GitHub Pages 站点及使用说明 |

版本号由 src/VineDock/Core/AssemblyInfo.cs 中的 VineRelease.Version 提供。发布时请同步独立小组件的版本信息。安装器和卸载器需要在同一次构建中生成。发布附件名必须是 VineDockSetup-版本号.exe，使用正式发布标签 v版本号。
