<div align="center">
  <img src="docs/assets/logo.png" width="88" alt="VineDock">
  <h1>VineDock</h1>
  <p><strong>把 macOS 风格的桌面体验带到 Windows 11。</strong></p>
  <p>基于 C# WinForms 的开源桌面壳，内置程序坞、顶栏、灵动岛与桌面小组件。</p>

  <p>
    <a href="https://github.com/putaojun-boom/VineDock/releases/download/v1.0.15/VineDockSetup-1.0.15.exe"><strong>⬇️ 下载安装包（v1.0.15）</strong></a>
    <br>
    <a href="https://putaojun-boom.github.io/VineDock/">🌐 官网</a>
    ·
    <a href="https://github.com/putaojun-boom/VineDock/releases">📦 所有版本</a>
    ·
    <a href="https://github.com/putaojun-boom/VineDock/releases/latest">🚀 最新 Release</a>
  </p>
</div>

<img src="docs/assets/cover-1011.jpg" alt="VineDock 界面预览" width="100%">

> **找不到安装包？** 点击上面的 **下载安装包（v1.0.15）** 即可直接下载 `VineDockSetup-1.0.15.exe`。也可以打开 [Releases](https://github.com/putaojun-boom/VineDock/releases) → 选择最新版本 → 在 **Assets** 中下载。安装包、卸载器、源码包和 SHA-256 校验清单都在那里。

## 简介

VineDock 是一个为 Windows 11 打造的开源桌面壳，让 Windows 也能拥有类似 macOS 的程序坞、顶栏和桌面组件。整个项目用 C# WinForms 编写，体积小、配置简单。

## 功能

- **程序坞**：居中停靠常用应用，支持图标放大、窗口预览、桌面图标整理与多种布局方式。
- **灵动岛**：音乐播放、专注倒计时、提醒与系统状态，常驻程序坞上方。
- **顶栏与控制中心**：状态读数、音量、快捷开关与自定义排序。
- **桌面小组件**：时钟、日历、常用文档、工作收纳框、系统操作与 GitHub 热榜。
- **主题**：液态玻璃、午夜玻璃、雾岛（昼 / 夜）、雪白、隐形六种外观。
- **在线更新**：内置 GitHub Releases 更新源，在设置中一键检查、校验并安装新版本。

## 下载

| 文件 | 说明 |
| --- | --- |
| [VineDockSetup-1.0.15.exe](https://github.com/putaojun-boom/VineDock/releases/download/v1.0.15/VineDockSetup-1.0.15.exe) | Windows 安装 / 升级程序（推荐） |
| [VineUninstall-1.0.15.exe](https://github.com/putaojun-boom/VineDock/releases/download/v1.0.15/VineUninstall-1.0.15.exe) | 独立卸载程序 |
| [VineDock-1.0.15-source.zip](https://github.com/putaojun-boom/VineDock/releases/download/v1.0.15/VineDock-1.0.15-source.zip) | 完整源代码 |
| [SHA256SUMS.txt](https://github.com/putaojun-boom/VineDock/releases/download/v1.0.15/SHA256SUMS.txt) | 附件 SHA-256 校验值 |

- **官网**：[https://putaojun-boom.github.io/VineDock/](https://putaojun-boom.github.io/VineDock/)
- **系统要求**：Windows 11 / Windows 10 x64
- 安装包尚未进行代码签名。若 SmartScreen 提示未知发布者，请选择「更多信息 → 仍要运行」，并用 SHA-256 核对文件。

## 从源码构建

源码使用 Windows 自带的 .NET Framework 4.x 编译器构建，无需安装 SDK。运行根目录的 `重建.ps1` 即可一键重建主程序、灵动岛、安装包与卸载器；详细版本记录见 [CHANGELOG.md](CHANGELOG.md)。

## 开源协议

[MIT](LICENSE-Daozai.txt)