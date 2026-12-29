# 本地构建

使用 Windows x64、Windows PowerShell 5.1 和 .NET Framework 4.x。在仓库根目录依次运行以下命令。

```powershell
powershell.exe -NoProfile -File .\重建.ps1
powershell.exe -NoProfile -File .\tests\Verify.ps1
powershell.exe -NoProfile -File .\tests\Regression.ps1
```

PowerShell 7 运行 tests/Verify.ps1 时，需要 Python 3 与 pythonnet。更新元数据测试会使用项目原生的 .NET Framework 解析器。其他组件不依赖 Python。

构建产物在 scratch 下。发布时只需提供单个 VineDockSetup-版本号.exe，卸载程序已包含在内。

从 1.0.28 起，build/Pack.cs 调用 Windows 自带的 LZMS 压缩器，在内存中把整个文件集一起压缩。主程序和灵动岛共用的数据、明暗图标中的重复内容都能被一起压缩。安装时无需联网或额外解压软件。src/installer/InstallerArchive.cs 在关闭旧版本前校验压缩数据与展开内容，读取成功后再进入原安装流程。校验用于检测损坏，发布签名另见 build/sign.ps1。

验证脚本逐个比对所有内置文件与原始构建文件的 SHA-256，同时检查按钮位置、更新选择和损坏检测。在 scratch 的独立目录演练文件安装、回滚与卸载，不改用户配置或系统注册表。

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
