# VineWidget（VineDock 桌面小组件模块）

> 当前版本不再提供独立 `VineWidget.exe` 入口，也不再显示独立控制中心。
> 桌面小组件由 `VineDock.exe` 主进程统一创建，唯一管理入口是：
> `VineDock 设置 → 小组件`。

完整的位置、拖拽、交换、缩放、收纳框、设置项和 DPI 规则，以
`说明\桌面小组件设计规范.md` 为准。

## 当前组件

共 9 个：

- 工作收纳框 `shelf-work`
- 常用文档 `shelf-docs`
- 时钟 `clock`
- 日历 `calendar`
- 系统 `system`
- 天气 `weather`
- 网络 `network`（默认隐藏）
- 倒数日 `countdown`
- 系统操作 `actions`

所有组件共用 `WidgetBoard` 卡片模型，单组件最大 6×6，单组件面积必须 `列数 × 行数 ≥ 4` 格，可拖动、缩放、显示/隐藏、互相交换位置。

## 布局规则

- 网格单位：X=72，Y=78，间距 14，起点 22,8。
- 位置只认最后一次落位，保存到 `%APPDATA%\VineDock\widgets.txt` 的 `layout`。
- 拖到空格：吸附到当前网格，校验面积 ≥4 和边界，通过后固定；允许用户主动叠放。
- 拖到另一张组件：两张卡片的左上角位置互换；保持各自尺寸，允许重叠，不自动避让。
- 不再自动寻找最近空位、不再固定两列、不再提供桌面四角位置设置。
- 不再提供“自由布局”开关；保存坐标始终生效。
- 非法尺寸统一归一化；`1×1`、`1×2`、`1×3` 等小于 4 格的尺寸不允许保存。
- 默认布局、重置布局、自动补位不得重叠。

## 全局样式

- 所有组件共用 `radius.card=18`、`shadow.card`、`font.*`、`icon.*`、`space.*`、`ThemePalette` 语义色。
- 组件只实现内容绘制；卡片外壳、Header、阴影、圆角、缩放手柄和交互态由 `WidgetBoard` 统一提供。
- 新增组件不写自己的圆角、字体、颜色、阴影或间距；只注册目录项和 `DrawContent`。
- 主题切换一处生效，桌面组件和设置页同步刷新。

## 设置页

`WidgetSettingsPanel` 内嵌在 `VineDock 设置 → 小组件`，四页：

1. 我的组件：显示全部组件，右上角开关控制单卡显示/隐藏。
2. 添加组件：点击整卡添加，已添加显示“已添加”。
3. 外观主题：石墨 / 纸感 / 极光；尺寸 70%–125%；不透明度 65%–100%；恢复默认。
4. 设置：桌面组件总开关、打开数据目录、重置布局、关于。

已删除：

- 桌面位置左上/右上/左下/右下；
- 自动排列 / 自由布局开关；
- 独立控制中心入口；
- 独立 `VineWidget.exe --settings` 入口。

## 数据目录

`%APPDATA%\VineDock\`

- `widgets.txt`：主题、尺寸、不透明度、可见项、绘制顺序、网格布局。
- `shelf.txt`：两个收纳框的文件路径，格式 `0|路径` 或 `1|路径`。
- `widgets.log`：运行日志。

## DPI

- 清单声明 `PerMonitorV2,PerMonitor`。
- 卡片几何 = 设计值 × 用户尺寸比例 × 当前显示器 DPI。
- 可见内容再乘 `CardZoomFor(DPI)`：≥190% 0.70；≥160% 0.71；≥140% 0.72；≥120% 0.76；其余 0.78。
- 只按 DPI 分档，不按 1K/2K/4K 分辨率写字号或控件尺寸分支。
- 设置页文字按 `UiTextScale` 计算，夹在 1.00–1.20，最小字号 9pt。

## 主要源文件

| 文件 | 作用 |
|---|---|
| `WidgetBoard.cs` | 桌面层窗口、卡片绘制、拖拽、缩放、交换、收纳框 |
| `WidgetSettingsPanel.cs` | 设置页四个页签与组件列表 |
| `Catalog.cs` | 9 个组件定义与默认布局 |
| `Config.cs` | `widgets.txt` 读写 |
| `ShelfPanel.cs` | 收纳数据与文件打开；独立窗口逻辑仅保留兼容 |
| `LayeredForm.cs` | 分层窗口基类、DPI 变化处理 |
| `Theme.cs` | 主题、字体、圆角、开关等绘制 |
| `Metrics.cs` | 内存采样、共享网速请求及格式化 |
| `SystemActions.cs` | 清理内存、关机、桌面图标整理、退出 |


## 编译

小组件和主程序共用源码。`VineWidget\build.ps1` 与下列命令均构建含小组件的主程序，完整安装包请在发布包根目录运行 `重建.ps1`。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-health.ps1
```

构建产物和安装包由 VineDock 主项目统一生成。
