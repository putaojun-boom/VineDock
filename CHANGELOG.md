# Changelog

## 1.2.2 · 2026-12-30

- 在程序坞同一分区内拖动图标，旁边的图标会自动让位。松手后图标回落，快速反向拖动也能稳定排序。
- 在「设置 → 外观」选择液态玻璃、午夜玻璃或雾岛昼夜，按住圆形透镜查看风景细节。开关和数字调节会跟随操作反馈。
- 按 Ctrl + Alt + S 框选，按 P 将选区置顶，按 T 在本机识别文字。Ctrl + Alt + I 打开取色器，用方向键微调，回车复制色值。
- 截图工具栏跟随框选结束的屏幕。轻按两次 Ctrl 定位鼠标。Ctrl + Alt + Shift + P 隐藏 VineDock 消息详情及文件预览，系统和其他软件仍可显示通知。

## 1.0.49 设置图标归属修正

- 固定程序坞“VineDock设置”恢复原来的 settings.ico 图标（②），不再误改成 ③ 表盘。
- 固定程序坞“设置（ms-settings:）”保持原来的 ③ 矢量表盘入口与原图标。
- 程序坞主区的 Windows“设置”应用（与启动台“设置”为同一应用）由 System Settings.png（图二）统一为启动台同款 ③ 矢量表盘，解决启动台与程序坞设置图标不一致。
- 版本统一为 1.0.49。
## 1.0.48 恢复固定设置入口并统一设置图标

- 恢复固定程序坞中的 Windows“设置”入口（旧配置启动时自动补回，仍只保留一个固定项）。
- 程序坞“VineDock设置”图标改为与启动台“设置”、程序坞“设置”相同的 ③ 矢量表盘（20 齿、三辐条、主题强调刻度），所有设置入口视觉统一。
- 版本统一为 1.0.48。
## 1.0.47 安装向导去页眉重排与原生显示确认框

- 安装向导移除页面顶部整块“VineDock / 版本 / 步骤”页眉，只保留标题栏；欢迎、许可协议、安装位置、安装进度、完成五页按 560×366 新窗口重新排版。
- 显示设置确认框按 Windows 原生比例重排为 324×200：标题加粗 20px、说明 14px、底栏 88px、按钮 132×32、左右留白 24px，并启用 Windows 11 圆角窗口。
- 版本统一为 1.0.47。
## 1.0.46 固定程序坞仅保留一个设置入口

- 移除固定程序坞里重复的 Windows“设置（ms-settings:）”入口，只保留 VineDock设置（②）；旧配置启动时自动清理固定区的重复“设置”，不影响用户自行放到主区的入口。
- 默认 dock.txt 同步去掉重复“设置”项，版本统一为 1.0.46。
## 1.0.45 安装向导仅保留标题栏图标

- 安装向导内容区不再显示应用图标，仅保留窗口标题栏左上角系统图标；顶部 VineDock 标题与版本文字左对齐。
## 1.0.44 安装向导精简与原生显示确认框

- 安装向导仅保留顶部左上角的应用图标，移除欢迎页重复的大图标，欢迎标题与副标题改为左对齐。
- 显示设置确认框改为 Windows 原生样式：白底两行提示、浅灰底栏、“保留更改 / 恢复”原生按钮与系统强调色，去掉图标、模式大标题和进度条，保留 15 秒自动还原与 DPI 缩放。

## 1.0.43 显示确认框与安装向导

- 重新设计显示设置确认框：图标、模式大标题、倒计时进度条与圆角双按钮，按目标显示器 DPI 等比缩放，长模式名不截断。
- 精简安装向导文字并重做界面：克制的卡片布局、自绘圆角按钮与复选框、确定进度条；许可协议默认自动勾选，可直接进入下一步。
- 安装向导按当前显示器 DPI 缩放并支持跨屏重排，100%、150%、200% 快照检查无重叠、无文字截断。

## 1.0.42 显示设置

- 修复显示面板快速点击分辨率可能没有响应，以及部分显卡确认后仍保留旧分辨率的问题。
- 在打开面板的显示器上预览分辨率和刷新率。确认后核对当前与保存的显示模式，取消或 15 秒未确认时自动还原。
- 尽量保留当前刷新率，标出当前分辨率，切换后保持选项顺序稳定。
- 增加显示模式预览、确认、还原、驱动拒绝和保存失败的回归测试。

## 1.0.41 双屏缩放与定位

- 程序坞与菜单栏分别记录屏幕和工作区边界，支持副屏在左侧或上方。底部灵动岛以程序坞实际收缩后的高度为准。
- 菜单栏按实际内容宽度收紧间距，在极窄的高缩放屏幕上分行显示性能读数，绘制和点击区域同步调整。
- 灵动岛根据目标屏幕限制展开尺寸，忽略其他屏幕或旧高度的菜单栏间隙。
- 独立小组件按所在屏幕处理缩放和拖动。副屏位置以屏内坐标保存，保留旧布局格式的读取能力。断开副屏时临时回到主屏，再接回同名显示器时恢复。
- 回归测试增加跨屏边界、菜单宽度、灵动岛和组件坐标检查。

## 1.0.40 跨屏显示

- 设置窗口直接处理 Windows 的显示缩放通知，统一更新目标显示器、推荐窗口范围、字号和布局。切换屏幕不再等待普通拖动时的延迟排版。
- 移动和最大化时按目标显示器的工作区限制窗口位置。最小化时保留有效布局，还原时按所在屏幕排版。
- tests\Regression.ps1 -SettingsRestore 增加 100%、125%、150%、175% 和 200% 五档模拟 DPI 首帧及延迟检查。

## 1.0.39 设置窗口还原

- 最小化或客户区没有有效尺寸时暂停排版并取消待处理的缩放。还原、最大化或跨屏切换时在绘制前同步字体与布局。同尺寸还原保留当前页面和滚动位置。
- 从程序坞等入口重新打开设置时先还原窗口，再切换到指定页面。已最大化的窗口保持最大化。
- 运行 tests\Regression.ps1 -SettingsRestore 可单独测试设置窗口在短时、长时最小化后的字号及控件状态。此项测试会实际显示、最小化和还原窗口。

## 1.0.38 主题切换

- 手动切换六款标准主题时复用外观页控件和缩略图，统一刷新预览、选中状态、标题栏、侧栏和强调色，避免重置滚动位置。重复选择时清除临时预览。
- 从定时和跟随系统切回手动时原位更新选项，移除不需要的时间行。设置卡片按实际列宽排版，避免添加每一行时重复测量整张卡片。修复单独预览设置时程序坞页依赖主窗口的问题。
- 主题改变时只重绘可见小组件，避免重复重建桌面布局。液态玻璃采集背景时，合成器同步成功后不再额外等待 16 毫秒。

## 1.0.37 交互响应

- 控制中心过滤重复的亮度与音量输入，保留音量精度和松手确认。拖动期间或拖动前发起的亮度查询不会覆盖新值，关闭后停止后续设备查询。
- 菜单面板统一缩放后的滑块坐标。弹簧、悬停、进度和液态高光同帧变化时集中绘制，复用透明度矩阵，减少重复提交。
- 程序坞复用最近一次提示文字的测量结果，宽度、缩放、字体、提示或 DPI 变化时重新测量。复用网速和内存读数文字，减少同一应用多窗口的重复状态查询。

## 1.0.36 程序坞、菜单栏和液态玻璃

- 程序坞静止且指针在外、系统空闲 5 秒后，每 150 毫秒检查一次。鼠标进入和窗口切换唤醒快速检查。独立限制层级检查与任务栏隐藏操作，动画继续按显示器刷新。
- 菜单栏空闲时每 250 毫秒检查一次，悬停、面板打开、倒计时及临近整分钟时保持 100 毫秒。状态采样按经过的时间调度。
- 保持玻璃折射算法及 320 万像素总预算，最多复用 12 个小镜片。面板和小组件更换背景或释放时，仅回收各自的镜片。高光位置使用矩形键。
- 窗口释放后自动取消层级登记，防止已关闭的截图窗口和启动台长期被引用。

## 1.0.35 后台任务与通知

- 控制中心和玻璃面板仅在显示媒体卡片时按需读取播放状态。独立灵动岛和内置灵动岛继续使用各自原有的播放时钟。通知线程不再等待播放器。
- 通知检查只保留近期编号，跳过已处理的正文，避免重复解析和长期保留历史消息。读取出错时关闭数据库连接并在下一轮重试。
- 删除闲置的通知历史操作、启动参数解析和重复的媒体控制入口。按当前卡片选择播放目标，保留小组件通过反射调用的内存清理功能。

## 1.0.34 配置与后台开销

- 每次配置变化只建立一次选项索引，保持重复键取最后值、大小写兼容及外部修改检测。灵动岛恢复默认只保存一次，保留应用提醒等无关设置。
- 灵动岛停用或由独立进程接管时，内置窗口降低检查频率，释放文件夹监听。通知翻页触及边界时跳过重复绘制。
- 优化程序坞缩略图的连续内存复制与位图解锁。移除旧托盘扫描、未启动的窗口巡检、闲置系统接口和无调用的绘制辅助代码。

## 1.0.33 灵动岛长消息阅读

- 单条预览最多保留 512 个 UTF-16 代码单元。长消息可点「展开」，按字体和缩放分页，支持滚轮或箭头翻页，回列表保留原位置。
- 容许指针暂时移出通知 2 秒，其他面板保持原有收起速度。关闭预览、游戏或锁屏时清理阅读缓存。
- 连续到达的提醒共用一次绘制请求。独立灵动岛的传递队列仅处理最近的通知，空闲时不启动额外计时器。

## 1.0.32 灵动岛通知列表与来电

- 收起时显示可确认的通知数量。只有任务栏闪烁时使用红点，数字不代表微信账户未读总数。
- 展开后分行显示最新 24 条的发件人、摘要和时间，滚轮或箭头翻页。不同通知编号的相同文本保留，跨来源相同提示合并。离开阅读界面清空本批预览。
- 支持识别微信来电邀请窗口与系统通知中的语音、视频邀请，来电优先显示。点击查看来电可切到微信，接听和拒绝由微信处理。只使用通知提供的文字，没有文字时不显示联系人或正文。
- 关闭预览后隐藏发送者和内容，锁屏、游戏或关闭模块时清除缓存。程序不会写入消息日志。

## 1.0.31 灵动岛单次通知

- 移除独立横幅。新消息在灵动岛内提示 5 秒，随后显示未读点。单击查看最新一条，再点返回原面板。鼠标悬停不会消耗提醒。
- “切到微信”和“切到 Outlook”只激活已有窗口。未找到时提示，不运行新程序。右键清除提醒，锁屏和游戏模式清理预览。
- 新增单次展开、迟到预览、窗口筛选和 4 个停靠方向的渲染检查。

## 1.0.30 顶部通知横幅

- 微信和 Outlook 在灵动岛所在屏幕顶部显示横幅，约 5 秒后自动收起。点击打开对应应用，右键收起。支持系统减少动画设置。
- 默认显示通知已有的标题与摘要。可在设置 → 灵动岛 → 应用提醒关闭预览。微信只发闪烁信号或通知文字不可用时保留通用提示，不读取聊天记录。
- 横幅在游戏、专注、全屏、锁屏或关闭灵动岛时停止。新增跨屏、不同缩放、长文本、隐私及点击区域测试。

## 1.0.29 灵动岛应用提醒

- 微信提醒默认开启，Outlook 提醒可单独开启。仅显示应用和提示，不显示联系人或正文。
- 支持系统新通知，微信额外识别任务栏闪烁和右下角提示窗。仅托盘闪动、关闭提醒或窗口特征不符合时可能收不到提示。Outlook 需启用 Windows 通知。
- 相同来源 4 秒内合并，游戏、专注、全屏和锁屏暂停。灵动岛收起时显示提醒。

## 1.0.28 离线安装包瘦身

- 安装包统一无损压缩主程序、灵动岛、恢复工具、卸载程序、图标、默认配置和手机投屏组件。完整保留离线安装能力。
- 安装前校验压缩数据和解压结果。安装包自检完成后清理临时文件。
- 增加逐文件校验、损坏检测、安装回滚及卸载保留用户文件的自动化测试。

## 1.0.27 固定项目与后台资源

- 固定项目的文件类型和修改时间来自同一轮检查。本地固定磁盘上的文件移走、恢复或替换后，下一次扫描即可识别。网络和可移动磁盘降低查询频率。
- 合并托盘应用进程查询，按文件路径区分同名程序。快捷方式指向变化后重新解析。
- 手动隐藏程序坞时释放画布和缩放图标，恢复时绘制最新状态。锁屏和全屏期间跳过灵动岛的多余绘制。
- 液态玻璃保留原有绘制效果，单个进程的镜片缓存最多保留 4 张、共 320 万像素。游戏模式下界面卡顿监测线程等待桌面恢复信号。

## 1.0.26 空闲开销与菜单栏稳定性

- 菜单栏按实际显示的状态决定是否重绘，复用文字宽度、网速标签和按钮顺序，保留原来的刷新频率。
- 修复后台替换头像时可能提前释放图片的问题。头像按菜单栏的实际缩放绘制。
- 游戏模式释放菜单栏画布，关闭窗口时解除事件订阅。程序坞空闲检查不再为每次动画判断创建临时对象。
- 删除未使用的前台应用检查，保留现有程序坞显示、隐藏及全屏行为。

## 1.0.25 程序坞菜单和计时

- 菜单关闭后释放输入控件和鼠标监听。进入游戏模式时收起工具菜单。
- 倒计时输入 60、60:00 或 01:00:00 均为一小时。电源菜单内输入无效时保留输入框，方便修改。倒计时运行时菜单显示“暂停倒计时”。
- 菜单栏、控制中心与程序坞共用 Windows 锁屏操作。

## 1.0.24 精简电源菜单

- 电源菜单保留倒计时、定时关机、睡眠、锁定、重启、关机和退出 VineDock。
- 截图、录像、整理桌面、游戏模式、显示桌面继续使用程序坞工具区。右键“整理桌面”可选择整理方式。紧凑布局仍可左键打开更多工具。

## 1.0.23 启动台图标内存优化

- 启动台在图标加载时准备显示所需的位图，直接用于单栏、双栏和最近使用列表。移除窗口内的重复缩放缓存。
- 合并单栏和双栏重复的图标排版计算，保持原有尺寸和位置。保留 1.0.22 的程序坞右键行为。

## 1.0.22 程序坞工具区右键修复

- 基于 1.0.20。工具区仅右键“整理桌面”时显示整理方式，其他区域右键无操作。保留原有左键和键盘操作。

## 1.0.20 启动台图标修复

- 启动台只缓存完成绘制的图标，避免切换外观、刷新后再次使用已释放的 Windows 应用图标。
- 跳过透明图标，继续查找其他可用来源。加载期间显示名称首字，未找到的图标下次打开时重试。
- 修复鼠标悬停时后台更新的图标未及时显示的问题。保留原有预加载上限和分批绘制。

## 1.0.19 本机维护版

- 修复关闭滚动窗口后动画线程仍持有控件的问题，改为按需启动并在所属控件销毁时退出。
- 启动台共享图标加载逻辑，移除未使用的整屏副本。控制图标预载数量，回收关闭窗口后返回的模糊结果和过大的网格。
- 程序坞停止缩放 30 秒后精简位图缓存，进入游戏模式释放缩放缓存。设置页限制超大滚动快照。
- 新增缓存和线程生命周期测试。保留原投屏引擎二进制及其许可文件。

## 1.0.18 — 2026-12-27

- 恢复自定义桌面时按显示器工作区计算位置。断开外接屏后临时安放图标，接回后可再次恢复。对同名和改名项目优先核对文件身份。
- 窄屏程序坞将工具收进「更多」。按 Ctrl + Alt + Shift + D 聚焦程序坞，方向键选择，Enter 打开，Esc 退出。
- 灵动岛支持固定播放器，来源离线时临时切换。歌词与封面可离线使用，也可在设置中清除缓存。
- 统一常用文档与工作收纳框的标题和按钮间距。编辑小组件时可取消一组位置修改，设置滑杆支持键盘操作与撤销。
- 首次启动可保留 Windows 任务栏、选择完整体验或按需启用组件。已有配置升级时保留原选择。
- 减少锁屏和空闲时的定时器唤醒。将文件信息读取、媒体查询移出界面线程，限制并发搜索并丢弃过期结果。

## 1.0.17 — 2026-12-27

- 显示桌面时记录窗口和桌面状态。进入游戏或资源管理器重启后，清除旧的撤销记录。
- 整理图标和恢复自定义布局后，可在本次会话内短时撤销。图标列表变化后会提示重新检查。
- 在线更新支持连续跳转和取消下载，在下载后和安装前复核 SHA-256。服务器没有提供大小时显示已下载的字节数。
- 录屏结束后检查视频数据。无法确认时保留文件并提示，收尾时避免更新中断录制。
- 改进歌词缓存清除和全屏后的灵动岛恢复，统一常用文档和工作收纳框标题样式。
- 官网可体验显示桌面、布局保护与恢复、键盘排序和六种主题。

本版未签名。曾安装同号测试版的用户，请先核对正式安装包的 SHA-256。遇到系统安全告警请停止安装，保留防护。

## 1.0.16 — 2026-12-26

- 程序坞游戏手柄右侧新增显示器按钮。点击显示桌面，再点恢复窗口。也可以从电源菜单使用，或直接按 Win + D。
- 在「设置 → 程序坞」可隐藏显示桌面按钮。调整按钮不会修改已保存的图标布局。
- 修正工具区连续点击被忽略、鼠标提示与点击位置不一致、旧提示计时器提前清除新提示的问题。
- 复用工具区字体和图标列表，减少连续绘制时的对象分配。
- 升级保留已关闭的登录自启动选项，避免每次安装都重新打开。
- 在线更新仅接受与发布版本匹配的安装包，缺包时停止，避免误选卸载器。
- 源码按模块收纳，主程序和灵动岛使用统一编译脚本。详见 [构建说明](docs/guides/build.md)。

## 1.0.15 — 2026-12-26

- 修复在线更新完成后不自动启动的问题（OnlineUpdate.cs / installer\Setup.cs）：在线更新启动安装器时传入 `/S /LAUNCH /D=<当前安装目录>`；静默升级在安装前检测到已有 `VineDock.exe` 时，安装完成后自动启动新版本，独立静默安装仍可用 `/NOLAUNCH` 关闭自动启动。
- 同步确认框与在线更新说明：安装完成后会自动重新启动 VineDock，无需手动打开；从 1.0.14 及更早版本在线升级到 1.0.15 也能自动重新启动。
- 版本统一 1.0.15（AssemblyInfo.cs、VineWidget\AssemblyInfo.cs、VineWidget\Brand.cs、CHANGELOG、版本清单、README、在线更新说明、重建.ps1）；1.0.12–1.0.14 为仅版本号变化的官网测试版。
## 1.0.11 — 2026-12-26

- 修复在线更新在 .NET Framework 4.x 下报“请求被中止: 未能创建 SSL/TLS 安全通道”（OnlineUpdate.cs）：`FetchText` 与 `DownloadAsync` 创建 `HttpWebRequest` 前统一调用 `EnsureTls12()`，显式执行 `ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12`。
- 移除更新源设置并固定为内置默认源（Settings.cs / OnlineUpdate.cs）：删除“备份与关于 → 在线更新”中的“更新源”卡片行、`EditUpdateSource()` 整个“设置更新源”弹窗，以及 `ConfigKey`/`GetSourceUrl`/`ResolveSourceUrl` 自定义源读取逻辑；`CheckAsync` 固定请求 `DefaultSourceUrl`（`https://api.github.com/repos/putaojun-boom/VineDock/releases/latest`），不再读取旧配置 `@update-url`；错误提示改为“请检查网络后重试”。
- 清理独立源码中不再使用的 `update.json.example`、`Zh.cs` 更新源词条，并重写 `在线更新-更新源说明.md`；版本统一 1.0.11（AssemblyInfo.cs、VineWidget\AssemblyInfo.cs、VineWidget\Brand.cs、重建.ps1、README、CHANGELOG、版本清单、在线更新说明）。保留 1.0.10、1.0.9、1.0.8 旧产物。
- 验证：以独立探针加载 1.0.11 VineDock.exe，在初始 SecurityProtocol=Ssl3,Tls 下调用 OnlineUpdate.CheckAsync，协议自动增加 Tls12 并成功请求 GitHub API（Ok=True，CurrentVersion=1.0.11，LatestVersion=1.0.10）；5 个 exe 在未排除目录由 Defender 逐文件扫描均为 found no threats；已完成本机 D:\VineDock 覆盖安装，version.txt 为 VineDock 1.0.11，六个用户配置哈希安装前后一致，VineDock/VineDockRecovery/VineIsland 三进程 Responding=True。

## 1.0.10 — 2026-12-26

- 重新构建安全版本，解决 1.0.9 的 `VineIsland.exe` 被 Windows Defender 机器学习误报 `Trojan:Win32/Wacatac.H!ml` 的问题：隔离重编译验证同一份 1.0.9 源码两次均判无威胁，确认属特定二进制误报；本版仅递增版本号并干净重建全部 exe（主程序、灵动岛、恢复工具、安装包、卸载器），不改功能。
- 构建后在 Defender 未排除目录逐文件扫描主程序、灵动岛、恢复工具、安装包、卸载包，结果均为无威胁；版本统一 1.0.10（AssemblyInfo.cs、VineWidget\AssemblyInfo.cs、VineWidget\Brand.cs、CHANGELOG、版本清单、README、在线更新说明、update.json 示例与设置页帮助示例）；保留 1.0.9 与 1.0.8 旧产物。
## 1.0.9 — 2026-12-26

- 修复“打开设置时框内内容偶尔先变小再恢复”的缩放/时序缺陷（Settings.cs）：SettingsForm 构造阶段先按初始 ClientSize/FontScale/K 构建默认页，ShowSettingsCore 重算最终 ClientSize 与 SetMetrics.K 后原来只在 page != null 时调用 GoTo，page == null（程序坞/顶栏/快捷键/功能入口）不会重建默认页；原 builtK 校验又在 ForceBlockScale() 之后才取样，无法发现页面早于最终 K 构建；OnResize 在窗口尚未可见时就启动 160ms ScheduleBlock，OnDpiChanged 重建前未重算 K。1.0.9 在 ShowSettingsCore 中始终按最终 ClientSize/K/FontScale 重建目标页并同步搜索框字体；新增 SyncShowMetrics() 在 CreateControl 后与 Show 后（alpha=0 淡入前）重新校验 K/FontScale 并按需重建、停止隐藏阶段的防抖计时器；OnResize 仅在 Visible 时启动防抖；OnDpiChanged 先 ForceBlockScale() 再重建；Shot/ApplyBlock 同步搜索框字体。已核对本机 96 DPI 单屏 2560×1440 下构造 K=最终 K=1、FontScale=1，未能在当前环境触发差异；仅源码审查版，未编译、未运行、未生成安装包，1.0.8 原版与产物保留。
- 版本统一 1.0.9（AssemblyInfo.cs、VineWidget\AssemblyInfo.cs、VineWidget\Brand.cs、CHANGELOG、版本清单、README、在线更新说明与 update.json 示例）。
## 1.0.8 — 2026-12-25

- 在线更新内置默认更新源（OnlineUpdate.cs）：当 dock.txt 未配置 `@update-url` 时默认读取 GitHub 仓库 putaojun-boom/VineDock 的 `https://api.github.com/repos/putaojun-boom/VineDock/releases/latest`，点击设置页“检查更新 v1.0.8”按钮直接检查最新版本，不再需要首次填写更新源。自定义更新源仍可覆盖，设置框留空保存或点“恢复默认”可回到内置默认源。
- 下载超时从 30 秒放宽到 120 秒并更新下载中提示（GitHub 直链慢速网络实测约 109 秒完成 12.7MB 下载），适配 GitHub Releases 附件直链；Settings 更新源行显示“默认更新源/自定义更新源”与实际地址。
- 版本统一 1.0.8（AssemblyInfo.cs、VineWidget\AssemblyInfo.cs、VineWidget\Brand.cs、4 个 exe FileVersion、version.txt、CHANGELOG、版本清单、README、在线更新说明与 update.json 示例）；仅执行必要编译、真实 GitHub API/附件链路与在线更新闭环实测，不运行全量回归与性能验证。
## 1.0.7 — 2026-12-25

- 在线更新入口改为独立大按钮（Settings.cs）：在「设置 → 备份与关于 → 在线更新」新增 HIG 圆角主按钮“检查更新 v1.0.7”（支持悬停/按下/键盘 Enter+Space/焦点环），点击后直接检查最新版本；发现新版本按 1.0.6 的约定弹出唯一确认框，点“确定”自动下载、校验并退出静默安装；取消后再次点击按钮即可继续更新。原有“更新源状态/最新版本/更新说明/检查更新/下载并安装”多行配置收敛为按钮 + 状态说明 + 更新源小入口；未配置更新源时首次点击按钮会在保存地址后自动继续检查。
- 版本统一 1.0.7（AssemblyInfo.cs、VineWidget\AssemblyInfo.cs、VineWidget\Brand.cs、4 个 exe FileVersion、version.txt、CHANGELOG、版本清单、README、在线更新说明与 update.json 示例）；仅执行必要编译与在线更新闭环实测，不运行全量回归与性能验证。
## 1.0.6 — 2026-12-25

- 在线更新改为一键流程（Settings.cs）：设置页点击“检查更新”发现新版本后直接弹出唯一确认框（显示当前版本、新版本与更新说明）；点“确定”自动下载并校验（更新源提供 sha256 时），下载完成后自动退出 VineDock 并在当前安装目录静默安装，不再需要第二次点击“下载并安装”或第二次确认；取消后可点“立即下载并安装”重新触发。下载期间阻止关闭设置窗口，避免自动安装被中断；下载失败或启动安装器失败仍弹窗提示。
- 版本统一 1.0.6（AssemblyInfo.cs、VineWidget\AssemblyInfo.cs、VineWidget\Brand.cs、4 个 exe FileVersion、version.txt、CHANGELOG、版本清单、README、在线更新说明与 update.json 示例）；仅执行必要编译与在线更新闭环实测，不运行全量回归与性能验证。
## 1.0.5 — 2026-12-25

- 修复 Kazumi（Flutter）原生全屏后程序坞与顶栏不避让、仍压在视频上（Win32.cs Fullscreen）：1.0.4 只在 WindowFullscreen.IsNativeFullscreenWindow 里认出了 Kazumi 全屏（style=0x14CA0000、rect=(0,33)-(2560,1473)、IsZoomed=false），但程序坞/顶栏使用的 Fullscreen.Update 仍走旧的 StillCovers（要求无 WS_CAPTION 且覆盖整个显示器），于是点 Kazumi 右下角全屏按钮时 Fullscreen.Active 始终为 false，程序坞和顶栏留在全屏画面上。1.0.5 让 Fullscreen.Update 复用 WindowFullscreen.IsNativeFullscreenWindow 判定；进入原生全屏时 AlignWorkAreaFullscreen 把贴在工作区原点（被顶栏下推 33px）的整屏尺寸窗口一次性对齐到显示器原点，消除顶部露出空隙与底部播放控制条被裁出屏幕；退出全屏后 Kazumi 自行恢复原窗口矩形，程序坞/顶栏/灵动岛照常恢复。仅影响非最大化、覆盖工作区且宽高达到显示器尺寸的全屏窗口，最大化 Chrome/Edge 等不误判。另修复 1.0.5 识别出 Fullscreen.Active 后的 Ctrl+Alt+F 行为（Spotlight.cs HotkeyHook）：非手动游戏模式且原生全屏激活时吞掉 Ctrl+Alt+F 并交给 FullscreenToggle 走“已是原生全屏→跳过”路径，避免透传给 Kazumi 触发其自身 F 快捷键退出全屏；手动游戏模式下仍放行 Ctrl+Alt+F。实机用 Kazumi 窗口右下角全屏按钮（程序坞与顶栏在场）验证进出全屏、Ctrl+Alt+F 跳过与最大化窗口回归。
- 版本统一 1.0.5（AssemblyInfo.cs、VineWidget\AssemblyInfo.cs、VineWidget\Brand.cs、4 个 exe FileVersion、注册表 DisplayVersion、version.txt、CHANGELOG、版本清单、README、更新示例）；仅执行必要编译、定向真机验证与一次静默卸载重装，不运行全量回归与性能验证。
## 1.0.4 — 2026-12-25

- 紧急修复 Kazimi（Flutter）原生全屏后再按 Ctrl+Alt+F 仍被误接管的问题（`WindowFullscreen.cs`）：1.0.3 仅凭“覆盖整个显示器且无标题栏/边框”判断原生全屏，但实测 Kazimi 全屏窗口 class=`FLUTTER_RUNNER_WIN32_WINDOW`、style=`0x14CA0000`（仍含 WS_CAPTION/WS_SYSMENU），rect=(0,33)-(2560,1473)（2560×1440，贴齐被 33px 顶栏推移后的工作区并延伸至屏幕底边外），IsZoomed=false，因此旧判定漏判。1.0.4 的 `IsNativeFullscreenWindow` 改为同时覆盖：a) 覆盖整个 monitor 且无标题栏/边框；b) 非最大化（IsZoomed=false）、窗口矩形覆盖所在显示器工作区（2px 容差）且宽高达到显示器尺寸（4px 容差），即使保留标题栏/系统菜单样式也判为原生全屏；c) 可结合 DWMWA_EXTENDED_FRAME_BOUNDS 可见边界作为附加正向信号。最大化 Chrome/Edge/资源管理器因 IsZoomed=true 或高度未达全屏尺寸不被误判；命中时 Ctrl+Alt+F 直接跳过，不改样式、不 Pin、不加入 saved、不改前台/尺寸；已由 VineDock 接管的窗口仍走全局恢复分支。
- 底部停靠的刘海展开面板改为下沿贴平程序坞容器上沿：`MusicIsland.cs` 的 `DockGap` 从 6 设计像素改为 0（窗底 = `DockAnchor.BottomEdge(dockPillTop)`），消除展开态与程序坞之间约 7px 的间隙；顶部圆角与镜像展开的底边两翼轮廓保留，顶部/左/右/pill 位置不变。
- 反复全局全屏后 Chromium/Electron 顶栏（Chrome 标签栏/地址栏）逐次上移并消失（`WindowFullscreen.cs`）：真实原因不是恢复时多余的 `Pin`，而是对**最大化窗口直接去除/恢复窗口样式**；Chromium 在样式切换时按当时几何缓存自定义边框顶边距，每轮累积几像素，窗口矩形与客户区矩形却完全不变。1.0.4 进入全屏前先对最大化窗口执行 `ShowWindow(SW_RESTORE)` 退出最大化状态（保持原 placement 已保存），再改为无边框 `WS_POPUP` 并铺满显示器；恢复仍按原 placement 还原最大化。Chrome 6 次连续往返后矩形、可见边界、客户区、normal placement、样式与初始完全一致，PrintWindow 截图标签栏/地址栏位置无漂移；普通窗口与 Kazimi 原生全屏跳过逻辑不变。
- 设置窗口首帧偶发小字号闪现：`SettingsForm` 设置 `AutoScaleMode = AutoScaleMode.None`，全部布局由 `SetMetrics.K`/Dpi.UiTextScale/ClientSize 显式控制；`ShowSettings` 在窗口仍不可见时完成目标显示器 DPI、最终 ClientSize/K、最终页面与居中 Bounds、句柄创建与布局；`SetVisibleCore` 在首次可见前强制 `WS_EX_LAYERED` + alpha 0，`Show` 后以 alpha 0 同步 `Refresh/Update` 绘制最终画面，再启动 180ms 淡入与上移；所有入口共用 `ShowSettings`。
- 版本统一 1.0.4（`AssemblyInfo.cs`、`VineWidget\AssemblyInfo.cs`、`VineWidget\Brand.cs`、4 个 exe FileVersion、注册表 `DisplayVersion`、`vversion.txt`、CHANGELOG、版本清单、README）；仅执行必要编译、原生全屏判定/全屏往返定向冒烟与一次静默卸载重装，不运行全量回归与性能验证。

## 1.0.3 — 2026-12-25

- 底部刘海恢复真实轮廓（`MusicIsland.cs`）：去掉 `ShapePath` 中 `dock=="bottom"` 的纯圆角特例，复用 `MapDockPoint` 的底部镜像路径，底边（靠程序坞一侧）向两侧平滑展开两翼并连续填充、向上收窄到主体宽度、顶部保持圆角；锚点保持在 `DockAnchor` 间距（程序坞上沿之上，不被程序坞遮住/切平）；顶部 `attachTop` 连续填充、left/right 刘海与 pill 路径未改（离屏渲染对比 1.0.2 逐字节一致，仅 bottom 刘海改变）。
- 修复 VineDock 设置首帧缩小闪动（`Settings.cs` `ShowSettingsCore`）：先设 `Opacity=0`、最终 `ClientSize` 并 `ForceBlockScale()`，再执行 `GoTo(page)` 构建最终页面、居中 `Bounds`、`PerformLayout/CreateControl`，最后在最终淡入起点位置 `Show` 并启动 `FrameTimer`；首帧即最终尺寸/布局/缩放，保留原有 180ms 淡入与居中体验。
- 修复反复全局全屏后窗口顶栏上移消失（`WindowFullscreen.cs` `RestoreLocked`）：最大化窗口恢复改用 `SetWindowPlacement(SW_SHOWMAXIMIZED)` 后不再追加 `Pin(h, s.Rect)`（避免每次对 DWM 不可见边框/工作区 inset 重新取样造成顶部漂移）；普通窗口、最大化窗口分别做 10 次往返冒烟，窗口矩形、normal placement、视觉顶部、样式与初始完全一致。
- Kazimi 等原生全屏保护（`WindowFullscreen.cs`）：新增 `IsNativeFullscreenWindow`，窗口已覆盖所在显示器且无 `WS_CAPTION`/`WS_THICKFRAME`/`WS_SYSMENU` 时 `Ctrl+Alt+F` 记录日志并无害跳过，不改样式/Pin/不接管；最大化 Chrome/Edge 等保留标题栏/边框的窗口不会误判；已由 VineDock 接管的窗口仍由全局分支正常恢复。
- 在线更新初步闭环：设置 → 备份与关于顶部（当前版本下方）新增“在线更新”区块（更新源状态、设置更新源、最新版本、更新说明、检查更新、下载并安装，按状态启用/禁用）；配置写入 `dock.txt` 的 `@update-url`，默认空并明确显示“未配置更新源”；`OnlineUpdate.cs` 异步 HTTP(S) 拉取（超时/错误提示、不阻塞 UI、不后台轮询），支持 GitHub Releases API 与通用 `update.json`、语义版本比较，下载到 `%TEMP%\VineDockUpdate` 并在提供 `sha256` 时校验，确认后 `/S /D=<当前安装目录>` 静默启动安装器并退出 VineDock；新增 `update.json.example` 与 `在线更新-更新源说明.md`，`Zh.cs` 补充必要文案。
- 版本统一 1.0.3（`AssemblyInfo.cs`、`VineWidget\AssemblyInfo.cs`、`VineWidget\Brand.cs`、4 个 exe FileVersion、注册表 `DisplayVersion`、`vversion.txt`、README、CHANGELOG、版本清单）。仅执行必要编译、定向冒烟（底部刘海离屏渲染、更新源解析/无 URL 状态、全屏往返 10 次与原生全屏跳过、设置备份页截图）和一次静默卸载重装；不运行全量回归与性能验证。
## 1.0.2 — 2026-12-25

- 灵动岛刘海模式（`MusicIsland.cs`，`IslandCfg.Shape == "notch"`）视觉修复：顶部停靠且 `underBar>0` 时，轮廓不再从面板顶部另起翼形或依赖原先 `Color.FromArgb(1,0,0,0)` 的隐形桥接，而是把刘海肩部锚定在屏幕顶边（y=0）、以同一渐变填充与描边连续向下延伸到面板底部，补齐顶栏避让空白带，收起/展开/专注页/工具页/caps 提示与动画过程一致；底部停靠不再套用屏幕边缘翼形（原先底翼与程序坞锚点相撞呈切平状），改为四角圆润的悬浮轮廓，保留原有 `DockAnchor` 间距、尺寸与命中区；`left`/`right` 刘海与胶囊模式路径保持原样。新增 `验证\IslandNotchRender.cs` 离屏渲染工具与修复前后对比图。
- 彻底删除局域网传输（LocalSend）功能：删除 `LocalSend.cs`、`LocalSendPopup.cs`、`LocalSendTest.cs`、`localsend.png` 及构建脚本中的嵌入资源；移除 `--send` / `--ls-selftest` 命令行入口、`VineDockMain` 中 `LocalSend.EnsureStarted`/`EnsureShellIntegrationAsync`/`WatchSends` 启动调用、`NativeStandby` 的 `pendingSend`/`SpoolSend` 与发文件分支（投屏 `--mirror` 保留）、`ControlCenterPanel` 残留注释与 `CcGlyphs` localsend 图标分支、`TopBar` localsend 命中/进程名分支、`Panels` 的 `localsend` 行与 `LocalSendRows`、`DownloadsFan` 右键「Send with LocalSend」、`Settings`「局域网文件传输提示」开关、`MusicIsland` 的 `transfer-status.txt` 提示、`AirDropProbe` 的 `_localsend._tcp.local` 探测及 `Zh` 中专有/无用文案。`IconPack.cs` 的第三方应用图标映射与 `LaunchpadUsage.cs` 的通用第三方应用名列表保留（仅查询表，无功能调用），确认不影响任何功能。
- 升级/卸载兼容清理：`installer\Setup.cs` 安装流程新增 `CleanupLegacyLocalSend()`，`installer\Uninstaller.cs` 扩展 `RemoveShellVerbs()`，清理 `HKCU\Software\Classes\*\shell\VineDockLocalSend`、`Directory\shell\VineDockLocalSend`、`Directory\Background\shell\VineDockLocalSend`、`SendTo\Send with LocalSend.lnk`（及旧 `AirDrop (VineDock).lnk`）、`%APPDATA%\VineDock\localsend.pfx`、`localsend-auto.txt`、`localsend-folder.txt`、`transfer-status.txt`；不删除用户 `Downloads\LocalSend` 中已接收文件；升级后不监听 53317-53326、不创建上述注册表/快捷方式。
- 官网与文档：`outputs\VineDock-官网-1.0.0\index.html`、`sites\vinedock\dist\index.html` 与对应官网 zip 删除「局域网传输」特性卡及图标、修订隐私说明并清除全页 LocalSend/局域网传输/发送文件表述，页面版本统一显示 1.0.2；`README.md` 移除当前功能中的 LocalSend 声明与 AirDrop 磁贴描述；同步新增 `VineDock-1.0.2.md` 发布说明与交付报告。
- 版本统一 1.0.2：`AssemblyInfo.cs`（`VineRelease.Version`）、`VineWidget\AssemblyInfo.cs`(1.0.2.0)、`VineWidget\Brand.cs`、主程序/灵动岛/恢复工具/安装器/卸载器 FileVersion、注册表 `DisplayVersion`、`vversion.txt`、`重建.ps1`/`校验发布包.ps1`、README、CHANGELOG、版本清单、验证脚本与输出名全部为 1.0.2。
- 新增 `验证\Release102Check.cs` 并纳入 `验证\验证.ps1`：断言版本链、源码/程序集无 LocalSend 实现与启动调用、控制中心/下载右键菜单/设置/探测无残留、安装器与卸载器清理项完整且不碰已接收文件，离屏渲染刘海 top/bottom 收起与展开（专注页）并断言顶栏 band 连续填充、无透明空洞、底部圆角、命中区与布局不变，以及 left/right 刘海与胶囊 alpha 掩码对 1.0.1 零差异；已安装模式额外检查旧注册表/SendTo/状态文件已清除、53317-53326 无监听且无新 localsend 日志。全量回归、性能验证、本机静默升级与产物校验结果见 `文档\VineDock-1.0.2-交付报告.md`。
- 历史说明：LocalSend（局域网传输）已于 1.0.2 彻底移除；更早版本记录中涉及 LocalSend 的功能条目仅作历史留存，不再适用于 1.0.2 及之后版本。既有 1.0.0/1.0.1 交付产物与用户文件均保留。
## 1.0.1 — 2026-12-25

- 修复常用文档/工作收纳框文件过多时卡片自动增高遮住下方工作收纳框：`WidgetBoard.Shelf.cs` 改为按行分页模型（`ShelfLine`/`ShelfPage`/`ShelfPlan`），`PlanShelf` 以 `shelf-page-rows` 为每页上限计算可见行数与高度（默认 7 行→298px；3 行→170px；15 行→554px；空→100px；折叠组仅 1 行标题），不再按全部内容累加高度；`shelf-docs` 与 `shelf-work` 共用。
- 新增 `widgets.txt` 键 `shelf-page-rows`：`Config` 常量 `MinShelfPageRows=3`、`MaxShelfPageRows=15`、`DefaultShelfPageRows=7`，缺失/非法回退 7，越界钳制 3..15，`ResetSettings()`/`SetShelfPageRows`/`BuildConfigText` 与 `assets\defaults\widgets.txt` 均写入 7；1.0.0 已有配置文件升级时保留旧字节（运行时按 7 行），默认模板/新装/重置恢复 7。
- 设置 → 我的组件 → 设置 新增“收纳框每页行数”滑块（3–15，显示 `N 行`，Noto Sans SC），修改立即写配置、重置两收纳框到第 1 页并刷新高度与自动列重排。
- 右侧竖向 pager：仅总页数 >1 时在卡片右侧预留 38px gutter 常显上/下箭头（30×28 命中，悬停强调底色、边界禁用态）+ 居中页码（如 `1/3`）；移除旧 header pager 保留搜索/置顶；滚轮在收纳框卡上翻页（仅 Pages>1 消费）；`NextShelfPage`/`SetShelfPage` 做页码钳制，删除/折叠/改行数后不越界；放入新条目仍跳最后页。
- 分页正确处理分组（文档/截图/图片/压缩包）、折叠组、手动收纳条目与空组：空组不占行；展开组在当前页剩余不足 2 行时整体换页，避免页底只剩组标题；组跨页时下一页重复组标题并标注“（续）”；点击打开、拖拽、右键菜单、删除保持原索引与行为。
- 手工布局避让：`WidgetBoard.Render.cs` 的 `SyncCardWindows` 末尾新增 `GuardShelfHandOverlap`，对内容驱动高度收敛后的收纳框按 `card-pos-*` 排序做内存中下移下方相交卡片（不写回 `widgets.txt`，保持配置哈希），超出工作区底部时改为缩小上方收纳框高度；自动列由 `NextAutoCard` 按新高度重排。
- 回归中顺带修复 `Win32.IsFullscreenThreat` 对顶部 appbar/taskbar 场景（`work.Top > monitor.Top`）下已最小化无边框全屏窗口恢复位置偏移的判定：比较前按顶部 inset 还原 `wp.normal`，使 `Release100Check` 在本机工作区 Y=33 环境仍能正确识别已最小化全屏游戏。
- 版本统一 1.0.1：`AssemblyInfo.cs`（`VineRelease.Version`）、`VineWidget\AssemblyInfo.cs`(1.0.1.0)、`VineWidget\Brand.cs`、主程序/灵动岛/恢复工具/安装器/卸载器 FileVersion、注册表 `DisplayVersion`、`vversion.txt`、`重建.ps1`/`校验发布包.ps1`、README、CHANGELOG、版本清单、验证脚本、输出文件名全部为 1.0.1。
- 新增 `验证\Release101Check.cs`（构建 128 项 / 已安装 126 项）并纳入 `验证\验证.ps1`：覆盖 `shelf-page-rows` 缺省/非法/3/15/钳制/保存/重置、设置滑块文案、源码断言、14/30 文档页数与 6+6+2 行分配、续标题、无孤立组标题、折叠组/空组、手动项+文档混排、3/15 行边界高度、右侧 pager 命中与文件名/搜索/置顶不重叠、页码钳制、行数切换回第 1 页、自动列 7/15 行与短工作区不重叠，并输出构建版/已安装版三页核对图；`VisualCheck.cs` 适配新分页（按 `shelfPageCount` 翻完所有页）并补齐 `shelfPageCount` 初始化；`Release100Check.cs` 源码断言同步 `Covers(normal, bounds)`；`Defaults100Check.cs` 已安装版 dock 比较忽略运行期 `@anim-suppressed`/`@island-dock` 两行，48/48 原始字节保真由安装前后哈希清单核对。
- 全量回归 38 份报告（34 构建 + 4 已安装）合计 2320 PASS / 0 FAIL（含 Release101 128/0、Release101Installed 126/0、Defaults100 80/0、Defaults100Installed 97/0、Release100 65/0、Release100Installed 64/0、Release331Installed 210/0）；源码核查 253 文件 89,069 行通过；性能验证 PASS（VineDock 64.0 fps / P95 3.19 ms / CPU 0.1%，VineIsland 64.0 fps / P95 3.62 ms / CPU 0.1%；MainPerformanceCheck Result PASS）；本机 `D:\VineDock` 由 1.0.0 静默升级到 1.0.1，安装前后 48/48 配置哈希一致（`验证\1.0.1-安装前/后配置哈希.txt`），已安装 4 exe 与构建产物一致，注册表 DisplayVersion=1.0.1，vversion.txt 首行 `VineDock 1.0.1`，默认自启动保持（Run + AutostartChoice=1）。
## 1.0.0 — 2026-12-25

- 在 3.3.33 基线之上发布最终 1.0.0；保留 3.3.33 的 LoL 切桌面后最小化任意窗口防拉回全屏修复（`DockForm.MinimizeSafely` 统一入口、全 Z 序 `Fullscreen.IsFullscreenThreat` 扫描、`HandOffToShell` 只交接桌面壳、`StartMinimizeGuard` 900ms 前台守护、`SW_SHOWMINNOACTIVE`，不写鼠标/键盘输入，不激活历史游戏/全屏窗口）。
- 默认自启动：`Setup.cs` 安装流程新增 `EnsureAutostart()`，写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\VineDock = "安装目录\VineDock.exe"` 与 `HKCU\Software\VineDock\AutostartChoice=1`，并删除旧 `VineDockGuard` 计划任务；`Settings.GetAutostart()` 默认值改为 1，`ApplyAutostart()` 统一只写当前用户 Run 键（选择关闭时删除 Run 键与旧任务）；重装、升级与新用户均默认启用自启动。
- 当前用户设置固化为内置默认：新增 `BuiltinDefaults.cs`，嵌入 `dock.txt`、`widgets.txt`、`iconmap.txt`、`avatar.png`、`launchpad-sort.txt`、`launchpad-usage.txt` 六个默认资源；`AppPaths` 静态初始化对缺失文件执行 `EnsureMissing()`（不覆盖已有）；设置页重置配置（`ManageConfig("reset")`）、修复中心主题与布局重置（`RepairCenter.ResetThemeLayout()`）、小组件恢复默认（`VineWidget.Config.RestoreBaseline/Reset -> RestoreBuiltin()`）全部改为还原这组内置字节；`Setup.EnsureDefaultConfig()` 仅对不存在的用户文件写入同名嵌入资源，并展开 `%APPDATA%`/`%LOCALAPPDATA%`/`%USERPROFILE%`/`%PROGRAMS%`、按行过滤在新机器上不存在的绝对路径。升级安装不改写既有配置；安装前后对 `%APPDATA%\VineDock` 的 6 个配置文件与 42 个 `icons\*.png` 逐文件 SHA256 一致（48/48），重置默认值也等于当前用户设置。
- 未固化任何机器临时状态：排除 `dock-anchor.txt`（pid/rect）、`game-mode-log.txt`、`mirror.log`、`widgets.log`、`localsend.pfx`、`*.bak`、`backups\`、`iconcache\` 与 `%LOCALAPPDATA%\VineDock` 日志；当前不存在 `background-locks.txt`/`docksize.txt`/`launchpad-folders.txt`/`shelf` 文件，未伪造。当前 `dock.txt` 中一条指向本机已不存在的 Codex 安装路径原样保留在运行时内置模板中，保证当前用户重置哈希精确一致；安装器全新安装时过滤不存在的绝对路径以避免其他用户出现死图标。
- 版本统一回 1.0.0：`AssemblyInfo.cs`（`VineRelease.Version`）、主程序/灵动岛/恢复工具/安装器/卸载器 FileVersion、注册表 `DisplayVersion`、`vversion.txt`、文档与验证脚本、输出文件名、构建与校验脚本、CHANGELOG/版本清单全部统一为 1.0.0。
- 全盘清理（固定盘 C:、D:）：先输出 `文档\1.0.0-旧版清理清单.txt` 再删除；清除 work 下 881 项旧工作/备份/旧发布包（约 12.7 GB）、D 盘旧 2.x 发布包/归档/配置备份、Downloads/微信/旧 new-chat outputs/旧官网/旧 Local\Programs\VineDock/%TEMP% 测试残留（1031 项，约 5.8 GB）、旧 3.3.33 outputs 与回收站中 14 组 VineDock 旧条目，0 失败；仅保留 `D:\VineDock`（1.0.0 安装）、work `VineDock-1.0.0-发布包`、非 VineDock 的 `work\daozai-ref` 与最终 1.0.0 交付物。
- 新增 `验证\Defaults100Check.cs`（构建 80 项 / 已安装 97 项）：校验内嵌 6 默认文件与基线哈希一致、dock 模板只含 profile token 且不含用户名、展开后与当前设置等长同哈希、隔离目录验证重置/全新账户缺失补齐/已有配置不被覆盖、42 图标一致、自启动默认与安装器/设置/修复/小组件重置路径、版本 1.0.0、注册表 DisplayVersion/InstallLocation/4 个已安装 exe、vversion.txt、HKCU Run 与 AutostartChoice=1。新增 `验证\默认配置与自启动真机验证.ps1`；`验证.ps1` 末尾自动执行 Defaults100Check。
- 全量回归 37 份报告合计 2116 PASS / 0 FAIL（含 Defaults100 80/0、Release100 65/0、Defaults100Installed 97/0、Release100Installed 64/0、Release331Installed 210/0）；性能验证 PASS；源码核查与 `校验发布包.ps1 -Installed` 通过；本机 `D:\VineDock` 由 3.3.33 静默升级到 1.0.0（`vversion.txt` 首行 `VineDock 1.0.0`，注册表 DisplayVersion=1.0.0，HKCU Run 指向 `D:\VineDock\VineDock.exe`，AutostartChoice=1，旧 VineDockGuard 任务不存在，已安装 4 个 exe 与 1.0.0 构建产物 SHA256 一致）。
## 3.3.33 — 2026-12-25

- 修复 3.3.32 实测仍复现的 P0：英雄联盟切到桌面/其他应用后，最小化任意窗口（程序坞图标、标题栏黄色最小化、顶栏窗口菜单/隐藏其他、窗口预览 ✕）会被 Windows 重新激活身后全屏游戏并导致鼠标被重捕的问题：
  - `DockForm.MinimizeSafely` 不再只检查紧邻的 Z 序窗口。新增 `Fullscreen.IsFullscreenThreat(IntPtr)`：识别 `RiotWindowClass` 渲染窗口、`WindowFullscreen.IsForced`、当前原生全屏主窗口、可见且覆盖显示器的无边框全屏窗口，以及已最小化但 `GetWindowPlacement.rcNormalPosition` 仍覆盖显示器的全屏游戏；`MinimizeWouldActivateFullscreen` 改为向下扫描全部 Z 序后继窗口，不会因中间夹了一个普通窗口而漏判。
  - 风险最小化先同步保存最小化预览，再通过 `HandOffToShell` 把前台交给桌面壳：先 `SetForegroundWindow(GetShellWindow())`，被前台锁拒绝时回退 `SwitchToThisWindow(shell, false)`（目标只允许桌面壳，绝不指向游戏/历史全屏窗口），随后用 `SW_SHOWMINNOACTIVE` 最小化，避免 Windows 主动激活 Z 序后继；新增 `StartMinimizeGuard` 在最小化后 900ms 内每 12ms 检查前台，一旦出现全屏威胁立即拉回桌面壳，若用户切到正常窗口则立即结束不抢焦点。
  - 非前台 `MinimizeSafely` 也统一使用 `SW_SHOWMINNOACTIVE`（3.3.32 的 `SW_MINIMIZE` 在最小化同线程/背景窗口时仍可能让 Windows 激活下一位全屏窗口）。
  - 统一最小化入口：`WindowTheme.Perform(hwnd, 1)` 不再 `PostMessage(WM_SYSCOMMAND, SC_MINIMIZE)` 绕过防护，直接调用 `DockForm.MinimizeSafely(hwnd)`；`TopBar` 的隐藏应用、窗口菜单“最小化”与“隐藏其他”全部改走 `DockForm.MinimizeSafely`。
  - 全链路确认无 `mouse_event`/`SetCursorPos`/`SendInput`/`Cursor.Position` 写入，无 `AttachThreadInput`/`BringWindowToTop`；除显式 UAC 点击外，`SwitchToThisWindow` 仅用于桌面壳交接，不激活任何游戏或最小化窗口；最小化过程不合成鼠标/键盘输入。源码核查同时更新到 3.3.33。
- 新增/增强 `验证\Release333Check.cs`（构建/已安装均执行）：静态断言所有最小化入口统一走 `MinimizeSafely`、风险扫描覆盖全部 Z 序后继、图标化全屏游戏仍判为威胁、交接目标只能是桌面壳、无输入注入；真实双窗口 + 全屏模拟断言覆盖：桌面/中性窗为前台时最小化背景应用前台/光标/计数不变，前台应用最小化且身后直接是全屏游戏时交接桌面壳且 0 帧激活游戏，桌面壳前台最小化保持前台，全屏游戏位于中间普通窗口之后/已最小化仍被识别，正常窗口不被误判，标题栏黄色最小化按钮同路径；另把 3.3.32 的 `Release332Check`、`Release330Check`、`Release331Check` 迁移到 3.3.33 并继续全量执行。
- 主验证全量回归、已安装版断言、性能验证、发布包校验全部通过后交付 3.3.33 安装包与卸载器；本机 `D:\VineDock` 由 3.3.32 静默升级到 3.3.33。

## 3.3.32 — 2026-12-25

- 游戏后切回桌面的前台/输入防护：反馈“游戏打开后 Alt+Tab/Win+D 到桌面、最小化其他软件时 VineDock 会移动鼠标并强行切回游戏全屏”。逐路径修复并封堵：
  - `WinUtil.Focus/FocusNow` 不再使用 `SwitchToThisWindow`、`BringWindowToTop`、`AttachThreadInput` 共享输入队列或反复重试；请求增加 1500ms TTL，激活前校验 `focusEpoch` 与 `GetForegroundWindow()==requestedFrom/target`，用户一旦切走即丢弃排队请求。`Focus` 入口计入 `InputAudit.FocusRequests`。
  - `DockForm.RebuildItems` 触发的 `SurfaceUac` 改为严格“仅用户显式点击 UAC 程序坞项”才 `SwitchToThisWindow`；因最小化事件触发的 Rebuild 不再自动恢复/激活任何窗口，避免“最小化后 350ms 自动拉回”的定时激活重试。
  - `WindowFullscreen.GuardTick` 的 HWND 重建 reapply 保持样式/边界重套但全程不激活：移除 `SetForegroundWindow`，改用 `NOACTIVATE` 的 `Pin`；回退最大化仅在目标窗口已在前台时 `SW_MAXIMIZE`，否则用非激活 `Pin` 覆盖显示器；即使游戏在用户切到桌面后重建窗口也不会拉回前台。`RestoreLocked`、`EnterLocked` 只在用户正位于该应用时恢复前台；`TopBar` 的 Esc 恢复仅在强制全屏窗口拥有前台时触发。
  - `Notifications.MediaFeed.SendSpaceToDouyin` 移除 `AttachThreadInput`、`ShowWindow(9)`、`SetForegroundWindow/BringWindowToTop/SwitchToThisWindow` 抢前台与休眠恢复；抖音已在前台时发送一次显式 Space，否则仅向抖音主窗口 `PostMessage(WM_KEYDOWN/UP VK_SPACE)`，不改前台；`Reconcile()` 不再由后台定时器重发 Space，仅清除乐观状态并等待真实状态。
  - `DockForm` 最小化路径统一走 `MinimizeSafely`（含 Split 组合、普通最小化、PWA、窗口预览 ✕）：非前台最小化只 `ShowWindowAsync(SW_MINIMIZE)`；若前台最小化且 Z 序下一位是覆盖显示器的全屏/游戏窗口（`MinimizeWouldActivateFullscreen`），先同步保存最小化预览 `MinimizedDock.CaptureForMinimize`，再把前台交给桌面壳（`GetShellWindow()`）后最小化，并做一次 80ms 非阻塞纠偏，避免 Windows 自动激活身后的全屏游戏、切换显示模式并重捕鼠标。
  - `HotkeyHook.TrackWinTap` 增加纯函数护栏 `ShouldFireWinTap`：Win+D 组合（`winTap=false`）、手势期间前台变化或超过 700ms 均不合成 Win 键/`0xE8`，仅保留用户明确轻点 Win 的搜索入口。
  - 所有 `keybd_event` 统一走 `NativeMethods.keybd_event` 审计包装并计入 `InputAudit.SyntheticKeys`；源码核查确认无 `mouse_event`/`SetCursorPos`/`SendInput`/`SetPhysicalCursorPos` 调用，也无 `Cursor.Position` 写入；`SwitchToThisWindow` 全工程仅保留显式点击 UAC 项一处。
- 新增 `验证\Release332Check.cs`（构建 60 项 / 已安装 59 项）：真机测试窗口校验（全屏游戏紧随应用 Z 序时识别风险；最小化其他软件后前台不变、光标位置不变、合成键/焦点请求/激活尝试计数均为 0；UAC 重建 `userRequested=false` 不恢复不抢前台，显式 `true` 才激活一次并恢复窗口）、Focus TTL/前台切换/代号校验、UAC/Win+D/Win 轻点护栏、MediaFeed.Reconcile 不重发按键，以及上述源码不变量。新增 `验证\强前台防护真机验证.ps1` 对已安装 3.3.32 执行同组 59 项断言。
- 未完成/外部边界：真实英雄联盟/游戏进程内 10 次 Alt+Tab/Win+D 往返、物理鼠标/键盘录像对照与 8 小时长测仍需外部实机完成；代码签名（全部 exe NotSigned）与 3.3.30/3.3.31 登记的历史技术债项本版未改变。

## 3.3.31 — 2026-12-25

- 主题切换图标回归修复：`DockForm.RefreshIcons()` 在主题刷新时会对全部 `items` 发 `IconWorker.Request`；内置合成固定项 `@island`、`@power` 并非 shell 快捷方式，`BuildIcon` 最终回退 `Logo()`，`IconReady` 又按 `IconKey` 回写 `it.Icon`，导致相邻的灵动岛与电源两个位置同时显示相同的品牌占位图（反馈截图中的“四宫格+叶片”与“电源”悬停提示），并表现为切换瞬间闪烁与持续错误图标。现新增 `IsManagedIconTarget`（`@system/@island/@power/@widgets`）：`RefreshIcons` 仅对 `IconRefreshTargets(items)` 请求后台重建，`BuildIcon` 对这些内部 Target 返回 null，`IconReady` 丢弃对应迟到结果，`GetIcon` 直接返回工厂图标；保留现有 items/iconCache 的首帧绘制顺序，不再出现共享占位同图。
- 新增 `验证\Release331Check.cs`（211 项）：覆盖 8 个内置主题（graphite/paper/aurora/glass/invisible/midnight/mist-day/mist-night）× 图标包开/关 × 正反切换顺序，验证 7 个固定位置（启动台/小组件/VineDock设置/设置/Airplay镜像/灵动岛/电源）像素哈希逐主题互不相同、相邻灵动岛与电源首帧即正确且不等于 Logo 占位、`ToolId` 映射严格对应、`IconRefreshTargets`/`BuildIcon`/`IconReady` 护栏生效；输出 `验证\3.3.31-主题图标核对.png`。新增 `验证\主题图标真机验证.ps1`，升级后对 `D:\VineDock\VineDock.exe` 与安装资源执行同一组 211 项断言并输出 `验证\Release331Installed-results.txt` 与 `验证\3.3.31-已安装主题图标核对.png`。
- 验证与发布：主验证 34 份报告 1553 项 PASS、0 FAIL（含 `Release331Check` 211 项；`Release330Check` 50 项继续通过）；性能验证 PASS；`源码核查` 245 个文件 86,512 行；主程序、灵动岛、恢复工具、安装包、卸载器构建 0 错误 0 告警；本机 `D:\VineDock` 由 3.3.30 静默升级到 3.3.31，发布文件与已安装程序哈希核对通过。
- 未完成/外部边界：延续 3.3.30 的外部条件项（真实游戏对局与物理键盘对照、50 次连续切换、8 小时低功耗、真实崩溃/休眠/显示器重连、真实录屏/传输/投屏未完成退出、Riot 全屏特判、歌词偏移 UI、`.lnk` 目标身份消歧、桌面整理撤销栈、TrayIcons 重构、Setup 两步原子回滚、RuntimeMonitor/RepairCenter 聚合自检、失败反馈分级、大文件拆分、代码签名）本版未改变；真实桌面主题切换的逐帧动画建议按核对图验收。

## 3.3.30 — 2026-12-25

- 原生待机交接改为“成功回执 + 失败回退”：旧进程退出前先等待新待机进程 `Local\VineDock.Native.Ready` 回执，5 秒未收到回执或子进程启动异常时直接回到完整桌面并提示“原生待机未响应，已恢复完整桌面”；交接过程中仍保证最多一个常驻实例。
- 待机时打开设置、发送文件、投屏统一改为先说明影响再选择：`--settings` / `--send` / `--mirror` 通过 `Local\VineDock.Native.Action` 与数据目录 `standby-request.txt` 转发到常驻待机进程，先显示 `TopMostBox` 说明“需要临时恢复完整桌面与后台服务，选择否将保持原生桌面”，默认按钮为“否”；取消会清理待发送请求，确认后通过 `--show-mirror` 或 `LocalSend.SpoolSend` 在恢复后执行一次。托盘“完全退出 VineDock”新增确认，说明将移除托盘与恢复快捷键、配置与自启动保留、双击图标可重新打开。
- 专注与手动模式优先级确定：新增 `GameMode.PromoteFocusToManual()`，手动进入原生模式时先释放专注计时器、清空截止时间与令牌，再以手动状态生效，原专注到期回调不会在之后偷偷恢复桌面；专注模式开始前新增确认说明“暂停程序坞、灵动岛动画与通知，不退出进程，到点自动恢复”。
- 窗口激活重写：`WinUtil.Focus/FocusNow` 使用 `focusEpoch` 请求代号与请求时前台窗口 `requestedFrom` 校验，优先 `SetForegroundWindow`，失败时回退 `SwitchToThisWindow`，仍失败且用户未切走时才临时 `AttachThreadInput` + `BringWindowToTop` 重试；移除合成 Alt 按键与三次 `SetWindowPos` 置顶，旧请求或用户切走后自动取消。
- 快捷键冲突可检测、可改键、可归还输入法：`HotkeyHook.Occupied` 用 `RegisterHotKey` + `MOD_NOREPEAT` 试探并注销系统/第三方占用（Win+Space 直接视为系统占用）；设置页录制快捷键时以中文提示 VineDock 内部或系统占用，冲突时不保存；新增“占用 Win + 空格打开搜索”（`search-win-space`，默认开），关闭后 Win+Space 归还中文输入法切换，搜索仍可从顶栏、Alt+Space 或轻点 Win 键进入，键盘区实时显示当前冲突/已归还状态。
- 实例清理不再误杀：`StopOtherDockCopies` 发现其他目录实例只记录 `SKIP separate dock instance`，不再结束进程；`Settings.ForceStop` 先发 `QuitEvent`，只等待同路径同会话进程 800ms，其他实例仅记日志不杀；启动日志参数改为 `argc=N (arguments redacted)`。
- 配置落盘统一为临时写入、校验、替换与回退：`ConfigFile.DataPath` 在数据目录缺失旧版旁路文件时一次性复制迁移；`IconChoice`、`BackgroundLocks`、`LaunchpadPins/Order/Extra/Folders/Groups/Usage`、`FolderColor`、`DownloadsFan` 迁入 `DataDir` 并改走 `ConfigFile.Save/SaveText`；`LaunchpadPins` 增加锁。`IconChoice.Custom` 修复为按 `custom` 模式读取配置路径且用内存字节生成无文件锁位图，坏图/缺图时 `UseOriginal` 返回 true 回退原图标。
- 桌面整理失败回滚：`DesktopIcons.ApplyAndVerify` 在首次定位抛错或三轮校验失败时按 Explorer 实际坐标逆回整理前快照，新增 `TryRestoreDesktop`，状态日志标记 `rolledBack=before` 或 `rollbackFailed`，失败提示区分“已还原/未还原”。
- 媒体与灵动岛播放：`MusicIsland.CommitSeek` 回调校验 `serial + TrackId + PlayerInstance`，同曲目但播放器实例已更换时丢弃旧回调；定位失败时把预览进度、时钟基准与播放状态恢复到拖动前，不再残留假进度或继续走时。`NowPlayingPanel` 上一首/下一首/播放暂停按 `MediaInfo.Supports(MusicAction)` 判定能力，禁用时置灰且不响应点击与悬停。
- 诊断隐私与留存：歌词搜索词、歌名、URL 查询串与异常明细不再明文落盘（`q=<redacted>`、`title=<redacted>`、`SafeUrl` 仅保留协议/主机/路径、`SafeError` 仅保留异常类型）；`VineDockLog` 增加 4 MiB 上限与 `.old` 轮转，`SanitizeLog` 隐藏盘符路径、UNC 路径、URL 参数与标题/搜索词；设置页新增“预览脱敏日志”（只读预览 + 显式保存脱敏副本）与运行摘要导出前预览。
- 联网控制：新增“在线获取歌词（网易云 / LRCLIB）”“在线获取网站图标”“使用 Google favicon 兜底”三个开关（`online-lyrics`、`online-site-icons`、`online-google-favicon`，默认开启）；关闭歌词开关后两套歌词实现都不再发请求，关闭网站图标后仅用本地缓存与默认图标；LocalSend 接收开关持久化到 `localsend-receive`，重启后保持。
- 键盘、读屏与高对比：`MiniConfirm` 增加 `KeyPreview`、Tab/Shift+Tab 在两个按钮间切换、Space/Enter 触发当前按钮、Esc 取消，补充 `AccessibleName/AccessibleDescription/AccessibleRole`，高对比模式下使用系统高对比颜色；设置搜索关键词补齐预览、锁定、布局、保存、冲突、占用、脱敏、隐私、自检、修复、联网、歌词等。
- 编译告警清零：移除 `FlashPanel.querying`（只写未读）与 `ArrangeResult.Restored`（从未赋值/读取）两条死字段，`build-health.ps1` 与 `build-island.ps1` 均 0 错误 0 告警。
- 验证与发布质量：新增 `Release330Check` 50 项定向断言（版本链、日志脱敏、配置迁移、自定义图标无锁、专注转手动、Win+Space 占用、媒体能力、待机回执/恢复动作、桌面回滚、焦点激活、联网开关、无障碍、性能分表、签名声明等）并接入 `验证.ps1`；主验证 33 份报告 1342 项 PASS、0 FAIL（30 份结果报告 1324 项 + scan-2500 18 项）；性能验证 PASS 并新增 `class=simulated/offscreen`、`status`、进程交接与 TTI 未测说明；`校验发布包.ps1` 改为从 `AssemblyInfo.cs` 动态读取版本并汇总代码签名状态（本包全部 exe 为 `NotSigned`，以 SHA256 清单为准）；README 明确 3.3.30 未签名。
- 外部条件未完成项如实标注：真实英雄联盟/训练局对照（每组 10 次往返、20 分钟、切回后 30 秒可操作）、真实对局失焦复现、真实切换途中崩溃/注销/休眠唤醒/显示器重连、50 次连续切换压力、8 小时含锁屏唤醒低功耗长测、录屏/传输/投屏/倒计时未完成时退出的实机交互、真实桌面六种整理/多分辨率模板/同名图标/后台列表/退出/悬停预览/多屏重连等操作验证未在本机自动执行；代码签名因无发布方证书保持 `NotSigned`；49 大文件拆分未在本轮执行，仅登记为技术债（建议顺序 Settings → MusicIsland → Panels）。
- Mac HIG 贴合点：四种模式在进入前有简短说明与确认，默认按钮为否，专注/手动/待机/完全退出语义清晰；设置、预览与确认框继续使用克制留白、圆角与 Noto Sans SC；网络内容可关、诊断默认脱敏、本地桌面离线可用。Windows 习惯保留点：托盘双击、Ctrl+Alt+G 恢复、Win+Space 可归还输入法切换、右键完全退出确认、Tab/Space/Enter/Esc 与高对比配色、资源管理器坐标校验与失败回滚。风险边界：真实游戏对局与物理热键仍需实体键盘按清单复测；待机接手回执为“新进程接受交接即 Ready”，主机完全就绪在随后日志区分；未签名 exe 可能触发 SmartScreen，需核对 SHA256。

## 3.3.29 — 2026-12-25（补记）

- 新增原生桌面待机：手动游戏模式仅保留一个 Idle 优先级 `VineDock.exe` 待机进程，用 Windows `RegisterHotKey` 注册恢复快捷键并响应托盘/退出事件，不加载低级键盘钩子、鼠标钩子、窗口扫描、截图采样或媒体轮询；恢复时重新拉起完整桌面、恢复工具与灵动岛。
- 发布与验证：32 份报告 1292 项通过；本机原生待机→完整桌面→原生待机切换、恢复快捷键注册、任务栏与桌面图标归还 Explorer、升级前后 53 个图标坐标与 `dock.txt`/`widgets.txt`/`iconmap.txt` 哈希一致均有记录；工作集两段 15.1 秒采样由 342.1 MiB 降至 37.8 MiB。
- 真实游戏对照仍待验证：3.3.28 训练局记录显示后段切回后约 1.56–1.84 秒再次失焦，第二局出现 `DXGI_ERROR_INVALID_CALL` 且未见 VineDock 成为前台，先后关系无法确定根因。

## 3.3.28 — 2026-12-24（历史条目缺失）

- 发布包 `CHANGELOG.md` 与 `版本清单.md` 未保留 3.3.28 本版条目；本版不补造变更内容，仅保留版本号与既有实机核验记录。

## 3.3.27 — 2026-12-24

- 从代码层彻底删除自动进入游戏模式的全部逻辑：移除全屏自动进入/退出采样、游戏名单匹配、英雄联盟进程识别与计时、GameCenter、性能监控、HUD 编辑、游戏库、游戏档案/统计、对局记录/报告与 LeagueState/LeagueFocus 等 12 个源文件；`GameMode.cs` 仅保留手动开关、专注计时和静默选项，`LoadOptions()` 只读取 `game-silent` 与 `game-focus-mins`，`SaveOption` 拒绝 `game-trigger`、`game-apps`、`game-return`、`game-league-exe` 等旧自动选项。
- `Win32.cs` 的 `Fullscreen` 改为仅做原生全屏视觉避让：`Update()` 不再调用任何 GameMode 进入逻辑，只维护 `Active`/`StepAside` 并处理显示切换、全屏 owner 切换与关闭恢复；手动按钮、`Ctrl+Alt+G` 与专注计时仍正常切入/退出游戏模式，并保留游戏时静默、空闲优先级与软清理。
- 设置页「游戏与专注模式」收敛为手动模式所需项：仅保留「游戏/专注时完全静默」「专注静默时长」「专注模式 · 定时暂停程序坞与通知」「手动游戏模式」及手动说明，删除自动进入、游戏名单、逐款性能/游戏中心等行；闪搜删除「游戏中心」命令；清理设置搜索索引中的自动游戏关键词。
- 验证脚本同步收敛：删除 TraceCheck/HudStressCheck 与旧的自动游戏/League/HUD 测试，重写 `GameCheck` 覆盖手动开关、专注计时、静默过滤、旧配置忽略/拒绝、原生全屏只避让不进入游戏模式、全屏快捷键与外壳行为；完整回归 32 份报告 1264 项 PASS、0 FAIL；性能验证 PASS；本机 3.3.25 → 3.3.27 卸载后安装校验通过。
- Mac HIG 贴合点：设置分组更克制、只保留真实可用的手动游戏与专注项，原生全屏仍自动隐藏程序坞/顶栏/灵动岛保持沉浸；Windows 习惯保留点：`Ctrl+Alt+G` 与设置页按钮手动开关、专注计时、静默开关、Alt+Tab 切回桌面、原生全屏视觉避让；风险边界：不再自动识别全屏游戏或视频进入游戏模式，需要时请手动点击或按 `Ctrl+Alt+G` 开启。

## 3.3.25 — 2026-12-24

- 修复手动关闭游戏模式后反复自动重入的问题：`Fullscreen.ToggleGame()` 在用户关闭全屏游戏模式时记录当前游戏窗口 `suppressedHwnd`，由 `ApplySample()` 抑制同一窗口的全屏自动进入；Alt+Tab 切出再切回同一全屏游戏仍保持关闭，直到该窗口关闭、另一个全屏应用接管或用户手动重新开启游戏模式（`GameMode.SetManual(true)` / 专注模式会清除抑制）。
- 修复从桌面切回全屏游戏瞬间程序误判“窗口化”并闪回桌面的问题：`Fullscreen.Away()` 在 `leftAt` 存在（刚从 Alt+Tab/切出状态返回）且窗口短暂处于非全屏恢复过程时，先给 1600ms 过渡宽限（`WindowReturnSettleMs`），期间恢复全屏则保持游戏模式不闪烁，持续窗口化才退出；游戏内主动 Alt+Enter 窗口化仍立即退出。
- `GameCheck` 新增 7 项断言：手动退出后同一窗口 Alt+Tab 往返不自动重入、另一个全屏窗口可重新进入、返回游戏途中短暂窗口态保持游戏模式、持续窗口化按过渡宽限退出；完整回归 34 份报告 1451 项 PASS、0 FAIL；性能验证 PASS；本机 3.3.24 → 3.3.25 升级安装校验通过。
- Mac HIG 贴合点：切回游戏不再出现桌面/程序坞闪现，过渡保持完整全屏沉浸；Windows 习惯保留点：Ctrl+Alt+G / 游戏模式按钮手动退出、Alt+Tab 立即查看桌面、游戏内 Alt+Enter 退出全屏即时恢复桌面、普通全屏应用自动进入游戏模式不变；风险边界：手动退出游戏模式后，同一游戏窗口直到关闭或手动重开游戏模式前不会自动进入，换其他全屏游戏/视频或重开游戏窗口仍按原规则自动识别。

## 3.3.24 — 2026-12-24

- 修复切换主题时程序坞出现 1 帧“所有图标完全一样”的问题：`DockForm.RefreshIcons` 不再清空 `iconCache` 与 `items` 后同步重建，改为保留当前图标与条目，由 `IconWorker.ResetEpoch()` 开启新纪元并在后台逐个重建、通过 `IconReady` 原位替换；旧主题/旧图标包的在途任务自动丢弃，分组内成员图标及分组合成图标同步刷新，下一帧不再回退到共享占位 Logo。
- 修复点击程序坞“开始”按钮误弹出启动台/统一搜索的问题：新增 `HotkeyHook.TapWindowsKey()`，程序化发送 Win 键期间设置合成标记与 150ms 抑制窗口，低层键盘钩子不再把该合成单击识别为手动 Win 单击并发送 0xE8 拦截；Windows 原生开始菜单正常打开。
- 桌面图标“居中整理”改为每 4×4（16 个图标）一小组：组内按行优先填充并固定保留 4×4 占位，组间横向、纵向间隔均为 1 个图标格，整个小组网格在可用网格区域水平/垂直居中；显示空间不足以容纳 4×4 小组时回退原居中网格，避免溢出桌面。
- `DesktopArrangeCheck` 更新并新增断言：53 图标下 4 组为 2×2 个 4×4 小组、组间隔恰为 1 格、整体居中；覆盖 1/16/17/32/33/53/80 图标；完整回归 34 份报告 1444 项 PASS、0 FAIL；性能验证 PASS；本机 3.3.23 → 3.3.24 升级安装校验通过。
- Mac HIG 贴合点：切主题图标原位平滑更新，不出现整排占位同图闪烁；居中整理以 4×4 模块与统一留白增强秩序感；Windows 习惯保留点：开始按钮仍打开原生开始菜单，桌面整理右键菜单/左键保存/自定义布局/全部既有整理方式不变；风险边界：桌面可用区域低于 4×4 小组最低尺寸时沿用原居中网格，图标总数超过可用 4×4 小组容量时同样回退，不会写出桌面边界。

## 3.3.18 — 2026-12-24

- 修复程序坞分组弹出面板（如“工具 · 4”）内应用名称与程序坞不一致的问题：新增 `DockForm.BundleMemberName`，与程序坞悬停提示共用 `ItemNames.Display` → `TopBar.DisplayAppName`（自定义名称 → 应用显示名/中文映射 → 通用中文层）管线，`Notepad.exe` 等按程序坞同样显示为“记事本”；分组网格按钮、无障碍名称与“应用分组管理”菜单项统一使用该名称，不再直接读取 `member.Label`。
- 修复分组弹出面板点空白/外部不退出：点击面板背景或标题栏空白立即关闭；`grid.Activate()` 确保键盘焦点；保留 `Deactivate` 与 Esc 关闭，并新增 40ms `GetAsyncKeyState` 轮询，在点击落在程序坞这类 `WS_EX_NOACTIVATE` 不抢焦点表面时也能识别面板外点击或按 Esc 关闭，且不会因打开面板那一次按下误关闭。
- `GameCheck` 新增 3 项断言：`Notepad.exe → 记事本` 名称映射、分组网格/菜单复用程序坞名称管线、空白/外部/不抢焦点表面点击与 Esc 关闭；完整回归 34 份报告 1373 项 PASS、0 FAIL；性能验证 PASS；本机 3.3.17 → 3.3.18 升级安装校验通过。
- Mac HIG 贴合点：分组弹层命名与程序坞悬停气泡一致，点击空白/外部/Esc 立即收起且不残留浮层；Windows 习惯保留点：分组弹层按钮网格、右键“应用分组管理”、左键打开/点击应用启动逻辑与 deck 位置不变；风险边界：外部点击检测使用鼠标全局按键状态，按住打开分组的那次点击在松开前不会误关；若系统禁用输入状态查询则仍保留 Deactivate/Esc/空白点击关闭。

## 3.3.17 — 2026-12-24

- 修复桌面图标“自定义”排序无法保留原始每行数量/列数的问题：新增 `@deskicons-custom-snapshot-v3` 精确布局快照，逐项保存“图标名称 + 像素坐标”以及桌面列表视图画布宽高；恢复时按保存坐标逐点写回（`LVM_SETITEMPOSITION`），不再由 `ResolveCustomLayout` 返回行优先顺序后按 9×6 自动网格重排。
- 自定义模式恢复逻辑重写为 `ResolveCustomPositions`：名称匹配（重名按当前视觉出现顺序队列）、删除图标保留快照不扰动剩余图标、新增图标放到不重叠空闲网格、画布尺寸变化时按比例缩放并夹紧边界；首次无 v3 快照时捕获当前精确布局并只保存一次，之后切到任意整理风格再切回自定义都恢复同一套坐标。
- `CaptureCustomNow` / `SaveCustomSnapshot` 同步写入 v3 精确布局与 v2 名称镜像（降级兼容）；无 v3 快照时不再沿用旧 v2 名称顺序重排，避免旧 9×6 快照覆盖用户当前手工摆放；旧键 `@deskicons-custom-order` 与 `@deskicons-last-layout` 继续不参与判定。
- `DesktopArrangeCheck` 自定义用例按用户桌面截图重建 53 图标 5 排（11/11/9/12/10，最大 12 列）基准，覆盖 v3 编解码/损坏拒绝、异风格打乱后逐点恢复、连续 12 轮切换压力、幂等恢复、新增空闲槽、删除保留、重名按序、画布缩放夹紧与空名校验；完整回归 34 份报告 1370 项 PASS、0 FAIL；性能验证 PASS。
- Mac HIG 贴合点：自定义摆放保持用户原有行列与手工对齐位置，切主题/整理风格不改动布局；Windows 习惯保留点：右键“整理方式”、左键整理、显式“保存当前摆放为自定义”入口与提示不变；风险边界：首次无 v3 快照只捕获当前桌面（旧 v2 快照不会自动迁移为精确坐标，避免误排），分辨率变化时按比例缩放可能带来 1–2px 取整偏差。

## 3.3.16 — 2026-12-24

- 按用户确认的映射修正三处设置图标：启动台「设置」= ③（红点刻度三辐条齿轮），程序坞固定工具 `VineDock设置` = ②（斜杠 8 齿齿轮），程序坞固定工具 `设置（ms-settings:）` = ③（红点刻度三辐条齿轮）。
- 程序坞 `设置` 恢复 `DrawDialTool` 矢量渲染并统一走 `DialToolArtwork`（20 齿、三辐条、主题强调色刻度），各主题仅换底板/描边/墨色，`invisible` 保持透明底板；`VineDock设置` 恢复 `settings.ico` 斜杠齿轮走 `UnifyTool` 主题换色。
- 启动台「设置」新增 `DockForm.LaunchpadSettingsArtwork` / `MissionControl` 覆盖（预载与网格构建两条路径）：图标包启用时使用与程序坞 `设置` 同源的 192px ③ 红点刻度齿轮；主题换色，`invisible` 回退 graphite 不透明底板保证深色启动台上可读；单个应用自定义图标与关闭图标包的回退逻辑保留。
- `GameCheck` 的 3 项设置图标断言更新为：程序坞 `设置` 与启动台「设置」同轮廓、表盘跨主题仅换色、`VineDock设置` 保留斜杠齿轮（共 275 项 PASS）；完整回归 34 份报告 1370 项 PASS、0 FAIL；性能验证 PASS。

## 3.3.15 — 2026-12-24

- 统一三处设置图标：`VineDock设置` 与 Windows `设置（ms-settings:）` 两个程序坞固定工具都改为读取启动台“设置”同源 System Settings 齿轮（`IconPack.ForName("设置")` → 14% 透明留白 → 96–118 提取），与启动台“系统设置”共用同一套 20 齿三辐条轮廓。
- 两个程序坞设置入口共用 `PadLaunchpadSettingsSource` / `UnifyLaunchpadSettingsForTheme` 同一路径，不再一处显示齿轮、一处显示表盘；各主题仅切换底板渐变、描边、墨色与 `invisible` 透明底板/亮暗壁纸墨色。
- `GameCheck` 的 3 项设置图标断言更新为两个设置固定工具共用同源齿轮轮廓、跨主题同形换色、invisible 透明底板（共 275 项 PASS）；完整回归 34 份报告 1370 项 PASS、0 FAIL；性能验证 PASS。

## 3.3.14 — 2026-12-24

- 纠正 3.3.13 改错入口：恢复 Windows `设置（ms-settings:）` 固定工具原有的渲染逻辑；真正需要与启动台一致的是程序坞固定工具 `VineDock设置`。
- `VineDock设置` 改用启动台“设置”同源 System Settings 齿轮轮廓（读取 `IconPack.ForName("设置")` 后留出 14% 透明边距，以 96–118 亮度阈值提取），不再显示 8 齿斜杠图标；不同主题共用同一轮廓，仅切换底板渐变、描边、墨色与 `invisible` 透明底板/亮暗壁纸墨色。
- 主题图标缓存键补入 `IconPack.Enabled` 与 `Theme.Light`，避免切换图标包或亮暗模式后复用旧齿轮；`GameCheck` 的 3 项设置图标断言同步改为 `VineDock设置` 同源齿轮、跨主题同形换色与 `invisible` 透明底板（共 275 项 PASS）。
- 完整回归 34 份报告 1370 项 PASS、0 FAIL；性能验证 PASS；发布包校验通过。

## 3.3.13 — 2026-12-24

- 修复程序坞固定工具“设置”与启动台“设置”图标不一致：不再把 IconPack 的 System Settings 图标重绘成表盘，改为给原图留出 14% 透明边距并直接提取其齿轮轮廓（单独放宽亮度阈值以保留下半圈较暗齿形），与启动台保持同一套 20 齿三辐条图形，不再出现表盘刻度和强调色圆点。
- 程序坞各主题共用同一套“设置”图标轮廓，仅随主题切换底板渐变、描边与图形墨色（`invisible` 保持透明底板与亮/暗壁纸墨色切换）；`VineDock设置` 继续使用独立 8 齿斜杠图标，避免两个设置入口撞图。
- `GameCheck` 新增 3 项断言（设置图标保留启动台齿轮轮廓不重绘表盘、跨主题同形仅换色、invisible 透明底板）；完整回归 34 份报告 1370 项 PASS、0 FAIL；性能验证 PASS。

## 3.3.12 — 2026-12-24

- 桌面图标“自定义”改为不可自动覆盖的 v2 快照（`@deskicons-custom-snapshot-v2`）：已有快照时左键“整理桌面”永远只恢复，绝不重写快照；切换到其他整理风格再切回自定义时，反复恢复第一次保存的摆放，不再重新记录或覆盖。
- 右键“整理方式”菜单（整理桌面磁贴与电源菜单子菜单）和设置页新增“保存当前摆放为自定义 / 保存当前桌面摆放为自定义”：显式读取当前桌面图标顺序并写入快照，不移动图标；快照与选中模式一次原子写入并加跨进程互斥；完成后提示“已保存当前摆放 N 个图标，左键整理”。无快照时首次左键自定义会捕获当前摆放并进入居中网格。
- 新增图标按当前顺序追加到末尾，删除、重命名、DPI 变化不影响已存快照；重名图标按出现次序匹配；读取到空图标名时拒绝保存，避免坏快照；旧 `@deskicons-custom-order` 与 `@deskicons-last-mode` 自动推断不再参与，避免继承旧版误记录数据。
- 修正整理/保存完成回调在组件面板不存在时丢失的问题（改由 UI `SynchronizationContext` 回送并刷新提示）；检测到 Windows“自动排列图标”开启时在整理结果中提示关闭。
- `DesktopArrangeCheck` 覆盖确定性快照用例（首次捕获、两次跨风格恢复不覆盖、幂等恢复、图标新增/删除/重名、空名拒绝、编码往返、右键/设置入口）；完整回归 34 份报告 1367 项 PASS、0 FAIL；性能验证 PASS。

## 3.3.11 — 2026-12-24

## 3.3.10 — 2026-12-24

- 移除启动台“图标列数”设置：右键排序菜单删除“自动 / 4–10 列”整组，设置页“启动台图标”删除“图标列数”选择器与“网格预览”卡片，同时不再读取旧配置 `@launchpad-cols`（旧值留在配置中也完全忽略）。
- 启动台布局固定使用默认自动列数：标准 1480×960 外框右栏 1100px 时固定 8 列（与双栏默认效果一致），单栏 1432px 同样 8 列；窄屏时按默认规则自动减少列数而不是缩小 96px 图标。
- 启动台“全部应用”只保留一个 VineDock 主应用：`MissionControl.IsLaunchpadHelper` 新增过滤 VineDock 自带辅助快捷方式——“VineDock 安全模式”“恢复 Windows 任务栏”“VineDock 设置”“VineDock 镜像（Airplay镜像）”，它们复用同一绿色 VineDock 图标但不再占用启动台、最近使用和闪搜结果；主“VineDock（程序坞）”及第三方应用不受影响。
- 本机真实 `shell:AppsFolder` 核对：`VineDock | 程序坞` 保留，安全模式 / 恢复 Windows 任务栏 / VineDock 镜像 全部隐藏，VineDock 相关保留项 = 1。
- `LaunchpadDualCheck` 从 29 项扩展到 37 项（默认 8 列、宽/窄栏、单栏、无用户列数设置与旧键忽略、设置页无列数/行数/网格预览、主 VineDock 保留、4 个辅助快捷方式隐藏、第三方 AirPlay 不误伤）；完整回归 34 份报告 1369 项 PASS、0 FAIL；性能验证 PASS。

## 3.3.9 — 2026-12-24

- 修复“自定义（当前摆放）”切换到其他整理风格再切回时被重新记录/覆盖：3.2.7 的判定把当前坐标与 `@deskicons-last-layout` 逐项做 12px 容差比较，但 Explorer 会把 `LVM_SETITEMPOSITION` 的坐标吸附到自己的图标网格（实测当前桌面网格与写入槽位偏差 20–26px），导致每次从居中/按名称/Windows 经典切回自定义都被误判为“用户重新拖拽”，日志连续出现 `custom=preserve` 并覆盖 `@deskicons-custom-order`。
- 新增 `@deskicons-last-mode` 记录上次实际执行的整理模式；`DesktopIcons.ResolveCustomLayout` 改为按“上次整理模式 + 当前视觉顺序”判断：上次是其他模式时按保存名称恢复自定义顺序（新增图标追加末尾、被删图标忽略）；上次已是自定义时不移动图标，视觉顺序未变（允许 Explorer 吸附/增删图标）保留原自定义顺序，视觉顺序改变（用户拖拽）才捕获新摆放；升级后缺少 last-mode 时保留并捕获当前摆放，不擅自移动桌面图标。
- 移除 `LayoutMatches` 与绝对坐标 12px 容差逻辑；`@deskicons-last-layout` 仍写入用于诊断，但不再参与是否覆盖自定义顺序的判定；`ArrangeNow` 日志增加 `custom=restore|preserve last=<mode>` 便于排查。
- `DesktopArrangeCheck` 扩展为 22 项断言（新增吸附坐标跨模式恢复、Windows 经典恢复、自定义内同视觉顺序坐标漂移不重记、其他模式/自定义内新增图标、删除图标、旧配置迁移等）；完整回归 34 份报告 1361 项 PASS、0 FAIL；性能验证 PASS。

## 3.3.8 — 2026-12-24

- 启动台外框统一为 1480×960 基准并居中（1080p 工作区高 920、768p 为 608，仅小屏等比收进屏幕），不再随行列数、单栏/双栏或应用数量改变外框尺寸；移除“图标行数”右键菜单项与设置项，仅保留“图标列数”（自动 / 4–10 列），列数只改变每行排布，内容超出时上下滚动。
- 启动台图标统一固定 96px（`TileIcon=96`）：单栏、双栏左栏与右栏、不同列数下全部一致，不再缩放；窄屏空间不足时减少有效列数而不是缩小图标。
- 双栏左侧改为“最近使用”固定栏（2 列 × 5 行共 10 个，标题“最近使用”，右键菜单“双栏显示最近使用”）：独立绘制在右侧滚动缓存之上，不随右侧列表滚动；滚轮位于左栏时不驱动右栏，左栏点击使用固定命中区。
- 最近使用排序改用 `LaunchpadUsage.RecentTicks`（本地启动记录 `Touch` 最近时间与 Windows UserAssist 最近运行时间取最大）降序，旧启动频次作为并列与补位依据，固定应用保留基础优先级。
- `LaunchpadDualCheck` 重写为 29 项断言（固定外框、1080p/768 小屏、自动与 4–10 列、窄屏列数封顶、96px 图标、10 个最近软件 2×5 网格、命中不重叠、最近优先于频次、UserAssist 最近时间、标题带背景从 PanelClip.Top 铺满无透明缝）；完整回归 34 份报告 1355 项 PASS、0 FAIL；性能验证 PASS。

## 3.3.7 — 2026-12-24

- 修复 3.3.6 后“程序坞全屏不隐藏”：3.3.6 为避免强制全屏误触游戏模式，把受控全屏窗口排除了 `Fullscreen.Active`，但程序坞的隐藏判定只认 `Fullscreen.Active`，`VineDockMain` 的 2 秒 watchdog 还会把隐藏的程序坞 `Show()` 回来；现在新增 `Fullscreen.StepAside = Active || WindowFullscreen.AnyOn()`，程序坞主循环、watchdog、`Reassert`、自动恢复和 `GuardResume` 全部统一使用该让位判定，且仍不触发游戏模式，不牺牲 `Ctrl+Alt+F` 与 Esc 的可用性。
- 受控全屏期间程序坞只隐藏窗口、保留底部 AppBar 保留区（原生全屏仍按原逻辑释放），避免撤销 AppBar 改变 WorkArea 导致 Chromium/Electron 把无边框全屏窗口自行缩回工作区（实测 Edge 会从 `0,0,2560,1440` 缩成 `0,24,2560,1392`）；退出全屏后程序坞原地恢复，不再有工作区重排。
- `GameCheck` 新增 5 项断言（`StepAside` 源码与真实窗口状态、程序坞/看门狗/恢复入口统一接入、受控全屏保留 AppBar 工作区），完整回归 34 份报告 1347 项 PASS、0 FAIL；性能验证 PASS；安装器 `/T` 自检通过；真实 Chromium 窗口端到端验证全屏后程序坞持续隐藏、窗口保持 0,0,2560,1440 满屏、退出全屏后程序坞恢复。

## 3.3.6 — 2026-12-24

- 修复“强制全屏把快捷键和 Esc 全部卡死”的整条连锁：`Fullscreen.Update` 通过 `WindowFullscreen.IsForced(fg)` 识别并排除 VineDock 自己保持的全屏窗口，不再误判为原生全屏游戏、不再自动进入游戏模式；游戏模式下 `HotkeyHook` 也始终放行 `Ctrl+Alt+F`，`TopBar.Suspend` 在强制全屏仍激活时不再卸载 Esc 钩子。
- `Esc` 钩子改为在钩子内直接调用 `WindowFullscreen.RestoreAsync()`（线程池执行、不阻塞钩子），不再依赖顶栏可见/消息循环；`HotkeyHook.FullscreenToggle` 同步保证 `TopBar` 在手动游戏模式下也安装 Esc 钩子。
- 去掉 100ms 守护的周期 `SetWindowPos`：进入全屏后用户移动、拉伸或吸附窗口都不会被拉回或闪烁；守护只跟踪 HWND 重建/应用退出全屏/进程退出，并在重建后的新 HWND 上一次性重新应用无边框样式。`WindowFullscreen` 不再保留 `PinQuiet`/拖动判断/持续归位路径。
- 应用临时恢复边框或重建窗口时不会立即丢失恢复信息：样式丢失需连续 700ms 才释放跟踪；进入时若 Electron/Chromium 在样式修改后立即重建 HWND，会先重绑新顶层窗口再继续校验，避免误走最大化回退或丢失恢复状态。
- 恢复流程先把样式、扩展样式、`WINDOWPLACEMENT` 和原矩形还原，再等待最大化状态并校验；最大化和普通窗口均按进入前状态恢复，二次 `Ctrl+Alt+F` 与 `Esc` 走同一恢复状态机。`GameCheck` 改为验证“移动/拉伸后保持并仍可精确还原”，新增 2 项源码断言；完整回归 34 份报告 1342 项 PASS、0 FAIL；性能验证 PASS；安装器 `/T` 退出码 0。真实 Edge Chromium 普通窗口与最大化窗口端到端实测各 9/9 PASS（进入全屏、移动/拉伸不回弹、Esc 与两次 `Ctrl+Alt+F` 精确还原，无自动游戏模式日志）。

## 3.3.5 — 2026-12-24

- 重写 `WindowFullscreen` 全屏状态管理：不再只按 HWND 记录，改为“进程 + 窗口类 + 当前句柄”跟踪。Chromium/Electron 应用（豆包、浏览器、Electron 桌面端等）在改样式后若重建顶层窗口，会自动重绑新 HWND、重新应用无边框全屏，并保留进入前的原始样式与位置。
- `Ctrl+Alt+F` 全局热键改为只记录前台根窗口并异步入队 `WindowFullscreen.ToggleForeground()`；`Esc` 退出路径改用 `RestoreAsync()`。所有 `SetWindowLong` / `SetWindowPos` / `SetWindowPlacement` 都移出低级键盘钩子，避免阻塞超时被系统摘钩导致第二次按键无法退出全屏；无论当前前台是谁，再按一次都会恢复被全屏的窗口。
- 进入全屏时同时移除 `WS_OVERLAPPEDWINDOW`、边框与 `WS_MAXIMIZE`/`WS_MINIMIZE` 状态位，避免 Chromium/Electron 残留最大化状态反复把窗口拉回工作区；退出按保存的 `WINDOWPLACEMENT`、原样式、扩展样式和原矩形精确还原，进入前最大化的恢复最大化、最小化的恢复最小化。
- 100ms 守护改为无 `SWP_FRAMECHANGED`/`SWP_SHOWWINDOW`、带 `SWP_ASYNCWINDOWPOS` 的静默归位；拖动/缩放（鼠标主键按下或线程处于 `GUI_INMOVESIZE`）期间暂停拉回，松手后一次静默归位，消除移动全屏窗口时的闪烁；最小化时不抢回。
- 应用自行恢复边框/退出全屏时自动停止跟踪；UWP 等拒绝样式修改的窗口回退最大化并仍可用同一热键还原；`IsOn`/`AnyOn` 仅短暂锁定列表，UI 绘制、菜单和 `Esc` 钩子不再等待慢速跨进程调用。
- `GameCheck` 新增 20 项全屏断言（含真实子进程窗口：进入/退出、拖动回位、最小化不抢回、HWND 重建重绑恢复、最大化状态还原、快捷键/`Esc` 异步接线、守护无 `SWP_SHOWWINDOW`）；完整回归 34 份报告 1340 项 PASS、0 FAIL；性能验证 PASS；安装器 `/T` 退出码 0。

## 3.3.4 — 2026-12-23

- 程序坞右侧系统条的四个快捷按钮（截图 / 录像 / 整理桌面 / 游戏模式）中，有全局快捷键的功能在悬停气泡名称下方显示快捷键副行：截图 → `快捷键 Ctrl+Alt+S`，游戏模式 → `快捷键 Ctrl+Alt+G`；录屏与整理桌面没有全局快捷键，录屏保持单行提示，整理桌面继续显示 `右键选方式 · 左键整理`。
- `Spotlight.cs` → `HotkeyHook.Label(key, fallback)`：读取 `dock.txt` 当前绑定并复用 `TryParse` / `Format` 输出可读快捷键；未配置或配置无效时回退到默认值，设置中重新录制或重置后悬停提示立即同步。
- `DockForm.Draw.cs` → `StripZoneHint()` 按 `stripZone` 返回副行（1 截图、3 整理桌面、4 游戏模式）；复用 `DrawDockTip` 已有双行气泡（82% 字号、次级文字色），不新增控件、不改系统条宽度与图标布局。
- `GameCheck` 新增 3 项断言（改键后 Label 跟随、未配置/无效配置回退默认、`StripZoneHint` 接入两处快捷键），完整回归 34 份报告 1320 项 PASS、0 FAIL；性能验证 PASS；安装器 `/T` 自检通过。

## 3.3.3 — 2026-12-23

- 全屏判定覆盖所有主流浏览器，不再只依赖 Windows `QUNS_BUSY(2)`：部分国产 Chromium 壳（夸克、360、QQ、搜狗等）全屏视频时可能不向系统标记全屏窗口，导致 `SHQueryUserNotificationState` 不减到 2。现在 `Fullscreen.StillCovers` 传入 `ShellFullscreenForeground() || BrowserHost(h, pid)`。
- `Win32.cs` 新增 `IsBrowserName`（Chrome、Edge、Firefox、Brave、Opera、Vivaldi、Chromium、夸克 quark、360se/360chrome、QQBrowser、SogouExplorer、UCBrowser、2345Explorer、Liebao、Maxthon、Waterfox、LibreWolf、Zen、Arc、Yandex、Whale、Thorium、Mercury、Naver Whale）、`IsBrowserWindowClass`（只认 `Chrome_WidgetWin_1` 与 `MozillaWindowClass` 顶层窗口）与 `BrowserHost(h,pid)`。
- 兜底规则与 3.3.2 同样严格：仅当窗口保留 `SW_SHOWMAXIMIZED`/`WS_MAXIMIZE` 时生效，仍须无 `WS_CAPTION`、无 `WS_THICKFRAME`、无点击穿透、无工具窗标记、精确落在显示器内并覆盖整屏；普通最大化窗口（带标题栏/缩放边框）继续不隐藏程序坞。
- `GameCheck` 新增 3 项断言（主流浏览器进程名白名单、浏览器顶层窗口类范围、`StillCovers` 组合系统全屏与浏览器兜底证据），完整回归 34 份报告 1317 项 PASS、0 FAIL；性能验证 PASS；安装器 `/T` 自检通过。

## 3.3.2 — 2026-12-23

- 修复全屏视频下程序坞仍显示：浏览器从最大化窗口进入 HTML5 视频全屏后，窗口已去掉标题栏与缩放边框、矩形精确铺满整块显示器（实测 Edge：`rect=0,0,2560,1440`、`style=0x170B0000`、`IsZoomed=true`、`showCmd=3`），但仍保留 `SW_SHOWMAXIMIZED`/`WS_MAXIMIZE`，被旧规则 `if (zoomed || maximized) return false` 误判为非全屏。
- `Fullscreen` 新增 `NotificationState()` / `ShellFullscreenForeground()`：读取 Windows 自身的 `SHQueryUserNotificationState`，在 `QUNS_BUSY(2)`（前台全屏应用，实测浏览器全屏视频返回 2）时允许“无标题栏、无缩放边框、完全落在显示器内且覆盖整屏”的最大化风格窗口判为全屏；`QUNS_RUNNING_D3D_FULL_SCREEN(3)` 维持原有独占直通规则。
- 普通最大化窗口（系统未报全屏）、DWM 阴影越出显示器边缘的窗口、带 `WS_THICKFRAME`/`WS_CAPTION` 的窗口仍不算全屏，不回归“最大化不隐藏程序坞”的行为。
- `GameCheck` 新增 4 项断言（Win11/Edge 全屏视频样式放行、无系统全屏证据时同窗口排除、`QUNS_BUSY` 不放行越界最大化框、`QUNS_BUSY` 不放行可缩放边框），完整回归 34 份报告 1314 项 PASS、0 FAIL；性能验证 PASS；安装器 `/T` 自检通过。

## 3.3.1 — 2026-12-23

- 新增全局截图快捷键 **Ctrl+Alt+S**：在任意应用前台按下都会打开 VineDock 现有的冻结屏幕框选浮层（拖动框选、双击整屏、Enter 保存并复制、Esc 取消），与程序坞/顶栏/控制中心的截图按钮走同一条 `ScreenCapture.Screenshot()`。
- `HotkeyHook` 新增第 6 个槽位 `hotkey-screenshot`（`DefaultScreenshot = "Ctrl+Alt+S"`，与 Ctrl+Alt+F/G 同族，避开 Windows 自带的 Win+Shift+S）；命中后吞掉该组合，未命中透传；游戏模式下仍只保留退出游戏模式的热键。
- 设置 → 键盘快捷键新增 **Screenshot** 行，可点击重新录制任意组合（含 Win 组合）、重置默认，并参与现有快捷键冲突检测；`Zh.T("Screenshot")` 显示为“截屏”。
- `GameCheck` 新增 3 项断言（默认 Ctrl+Alt+S、重绑定 Ctrl+Shift+X 并重置回默认、主程序/设置页接线），完整回归 34 份报告 1310 项 PASS、0 FAIL；性能验证 PASS；安装器 `/T` 自检通过。

## 3.3.0 — 2026-12-23

- 底部音乐灵动岛改为悬浮在程序坞胶囊上方：程序坞在主进程每次布局或可见性变化时发布“静止态胶囊上沿”的物理像素坐标（不采用悬停放大时临时上升的 `pillRect`），底部岛以该上沿减去 DPI 缩放间距作为下边界；展开卡片向上生长，收起胶囊与展开态都不会压住程序坞图标。
- 新增 `DockAnchor` 共享锚点：内置岛读取进程内快照，独立 `VineIsland.exe` 读取 `%APPDATA%\VineDock\dock-anchor.txt`（临时文件 + 原子替换写入，校验写入进程 PID/启动时间，显示器矩形不一致、PID 失效或锚点异常时自动回落到屏幕底部）。
- 间距 `DockGap = 6` 为 96-dpi 设计值，乘以灵动岛物理缩放 `S = 显示器 DPI × 尺寸百分比`：100%/125%/150%/175%/200%/250% DPI 下间距分别为 7/9/11/13/14/18px（默认 120%），窗口边界与字体继续使用物理像素；支持混合 DPI 多显示器，程序坞不在灵动岛所在显示器时保持屏幕底部锚定。
- `MusicIsland30Check` 新增 9 项断言（源码接线、6 档 DPI 锚点、回退与跨进程文件/过期写入拒绝），33 项 PASS；完整回归 34 份报告 1307 项 PASS、0 FAIL；性能验证 PASS；安装器 `/T` 自检通过。

## 3.2.9 — 2026-12-23

- 修复顶框音乐灵动岛歌词字体与下方、左、右灵动岛不一致的问题：顶框贴合 30px 顶栏时，胶囊几何仍按 `compactScale`（100%）收拢，但歌词排版改用灵动岛完整字号（默认 120%，`fullScale`）绘制；与下方/左右/展开态使用同一 Noto Sans SC SemiBold 字体、字号与字重。
- 新增 `IslandForm.fullScale`、`TypeScale` 与 `F()` 字号判定；顶框收起态歌词、逐字歌词分词与省略号计算统一按完整字号测量，胶囊仍保持 300×30 不撑破顶栏。
- `MusicIsland30Check` 新增“顶框贴合顶栏收起态仍保持 120% 歌词字号且高度 30px”离屏渲染断言，24 项 PASS；完整回归 34 份报告 1298 项 PASS、0 FAIL；性能验证 PASS。

## 3.2.8 — 2026-12-23

- 调整桌面整理交互：**右键“整理桌面”图标（或电源菜单 → 整理方式）只选择并记住整理方式，不再立刻移动图标**；选择后 toast 提示“已选‘方式名’，点左键整理”。
- 回到程序坞**左键点击“整理桌面”图标**才真正执行整理（使用刚才右键选中的方式）；电源菜单的“整理桌面”项仍可直接执行。
- 悬停双行提示更新为“整理桌面 / 右键选方式 · 左键整理”。
- 回归断言更新为验证两处右键菜单不再调用 `DesktopIcons.Arrange(pickedMode...)`、左键路径保留、提示文案更新；`DesktopArrangeCheck` 仍为 16 项 PASS，完整回归 34 份报告 1297 项 PASS、0 FAIL；性能验证 PASS。

## 3.2.7 — 2026-12-23

- 修复“自定义（当前摆放）”不记住顺序的问题：3.2.6 每次点击都会重新按视觉坐标收拢，切到“Windows 经典”等模式后再点自定义会把已设定的顺序覆盖。
- 新增持久化自定义顺序 `@deskicons-custom-order`（按桌面图标名称保存）与上次整理位置指纹 `@deskicons-last-layout`。
- 行为：手动拖好图标后点“自定义（当前摆放）”只保存当前摆放、**不移动任何图标**（toast“已保存当前摆放 N 个图标”）；重复误点不会改变布局；切换到其他整理方式再切回“自定义”时，按已保存顺序恢复到居中网格（toast“已恢复自定义排序 N 个图标”）；重新手动拖动后再点自定义会以新摆放覆盖保存。
- `ResolveCustomLayout`、自定义顺序/位置编解码加入回归断言；`DesktopArrangeCheck` 增至 **16 项 PASS**；完整回归 34 份报告 1297 项 PASS、0 FAIL；性能验证 PASS。

## 3.2.6 — 2026-12-23

- 桌面整理新增第 6 种方式 **“自定义（当前摆放）”**：先在桌面把图标拖成自己想要的顺序，再右键“整理桌面”图标 → 选择“自定义（当前摆放）”（或电源菜单 / 设置页选择），VineDock 会读取当前每个图标的实际坐标，按“从上到下、每行从左到右”的相对顺序居中重排，不再被名称/类型/时间打乱。
- 同一行允许 24px 的手摆抖动（`SortByVisualPosition`）；重排后的图标仍使用原有居中网格与小组件卡片避让区；重复选择该方式会稳定保持同一顺序。
- 设置页“桌面整理方式”下拉、右键“整理方式”菜单与电源按钮菜单同步出现 6 项；配置键仍为 `@deskicons-arrange-mode`，值 `custom`。
- `DesktopArrangeCheck` 增至 **11 项断言**（新增自定义视觉顺序与居中槽位测试，模式数量 6、标签与索引同步）；完整回归 34 份报告 1292 项 PASS、0 FAIL；性能验证 PASS。

## 3.2.5 — 2026-12-23

- “整理桌面”悬停提示改为双行气泡：第一行“整理桌面”，第二行小字“右键切换方式”居中放在下方，不再把两段文字挤在同一行向左右横向拉长。
- `DrawDockTip` 新增可选的第二行 `hint` 参数（字号约主标签 82%、次级文字色 185 透明度），气泡宽高按两行内容计算并继续避开屏幕边缘；整理中的“正在整理…”与整理结果 toast 仍使用单行提示，不叠加“右键切换方式”。
- `DesktopArrangeCheck` 第 10 项断言扩展到 `StripZoneHint` 与双行 `DrawDockTip(g, zoneText, zoneHint, ...)` 接线；完整回归 34 份报告 1291 项 PASS、0 FAIL；性能验证 PASS。

## 3.2.4 — 2026-12-23

- 修复“整理方式”找不到的问题：此前右键系统栏的“整理桌面”图标会被直接忽略，只有电源按钮菜单里才有“整理方式”。现在直接右键“整理桌面”图标就会弹出 5 种整理方式（居中网格 / 按名称 / 按类型 / 按修改时间 / Windows 经典），当前方式用 `●` 标记，点击即切换并立即整理，完成后底部短提示返回结果。
- 该右键菜单复用 `PowerMenuRenderer` 深色圆角样式与 `StartPowerMenuWatch` 外部点击关闭逻辑；其他系统栏图标（截图 / 录像 / 游戏模式 / 清理内存）右键行为保持不变。
- 系统栏“整理桌面”悬停提示改为“整理桌面（右键切换方式）”，让入口可发现。
- 新增/更新 `DesktopArrangeCheck` 第 10 项断言，覆盖系统栏右键命中、菜单入口与提示文案；完整回归 34 份报告 1291 项 PASS、0 FAIL；性能验证 PASS。

## 3.2.3 — 2026-12-23

- 桌面“整理桌面”扩展为 5 种整理方式：居中网格（默认，保持当前顺序）、按名称、按类型、按修改时间、Windows 经典；全部避开 VineDock 小组件占用区，居中网格行为不变。
- 右键菜单新增“整理方式”子菜单（当前方式用 `●` 标记，点击后切换并立即整理）；设置页“通用 → 桌面偏好”新增“桌面整理方式”下拉项；配置键 `@deskicons-arrange-mode` 持久化，选回“居中网格”时移除该键保持配置干净。
- 排序规则：保留系统项（此电脑/网络/回收站/用户的文件/控制面板）优先；按名称使用 `StrCmpLogicalW` 自然排序；按类型依次为程序/快捷方式 → 文件夹 → 文件 → 未知；按修改时间按最新优先（未知元数据靠后）；Windows 经典按系统项 → 程序 → 文件（文件夹与文件同组）分组后按名称自然排序，并从占用区左上角向下按列填充。
- 新增 `验证/DesktopArrangeCheck.cs` 10 项断言（5 模式与标签、名称/类型/修改时间/经典排序、居中末行与经典列序坐标、默认居中、配置持久化、设置页与右键菜单接线）；完整回归 34 份报告 1291 项 PASS、0 FAIL；性能验证 PASS。

## 3.2.2 — 2026-12-23

- 删除音乐灵动岛“任务栏”停靠形态：移除 `IslandTaskbar.cs`、`TaskbarGap` / `IsTaskbarDock` 以及布局、绘制、命中区中的任务栏分支；旧配置 `@island-dock taskbar` 自动回退为顶部停靠；设置页“停靠”仅保留顶部、底部、左侧、右侧四项，并删除任务栏说明文案。
- 统一音乐灵动岛字体：接入全局 `Typography` 字体家族（本机为 Noto Sans SC，标题走 Semibold 字面），新增三级文字角色 `IslandType.Title=13`、`Body=10.5`、`Meta=9.5`；顶部/底部/左侧/右侧收起与展开态、歌词、时间、提示、歌名/歌手、按钮文字与逐字歌词全部走同一字体解析，移除实例级 `fonts` 缓存。
- 修复字体切换后顶部展开卡片的逐字歌词因 `17*S` 盒高小于 Noto Sans SC 行高而被裁掉的问题：面板逐字行高调整为 `20*S`（收起态保持 `23*S`），并在 `MusicIsland30Check` 增加歌词像素可见性断言。
- `MusicIsland30Check` 更新为 23 项断言（旧配置回退、任务栏实现移除、四项停靠、Typography 角色与字体家族、顶部与左右侧边离屏渲染及命中区）；完整回归 33 份报告、1281 项 PASS、0 FAIL；性能验证 PASS（主程序 63.1 帧/秒、灵动岛 63.3 帧/秒、GDI 19→19）。

## 3.2.1 — 2026-12-22

- 统一启动台双栏图标尺寸与行高：左右栏共用 `DualIconSize`（默认 100px），左栏单元格高改为 160px 与右栏对齐；右栏列数增多时两栏同步按最小可用尺寸收缩（56–100px）。
- `LaunchpadDualCheck` 增加至 21 项断言；完整回归 33 份报告、1281 项 PASS、0 FAIL；性能验证 PASS。

## 3.2.0 — 2026-12-22

- 启动台“所有应用”新增默认开启的双栏布局：左侧“常用应用”（最多 8 个，2 列 × 4 行）按本地启动记录、`Keep` 标记、Windows UserAssist 使用次数、核心应用兜底与程序坞固定加分综合排序，右侧“全部应用 (N)”自适应网格（默认约 5 列，保留行数/列数设置）；
- 顶部新增“双栏开/关”胶囊按钮，排序菜单增加“双栏显示常用应用”勾选项，配置键 `launchpad-two-column` 缺省开启、仅显式 `off` 关闭；搜索/打开文件夹时自动隐藏左栏恢复全宽，分类筛选只影响右栏；
- 常用应用支持悬停高亮、点击启动、右键菜单与滚轮同步滚动，复用现有网格与图标尺寸缓存；
- 新增 `LaunchpadDualCheck` 18 项断言；完整回归 33 份报告、1278 项 PASS、0 FAIL；性能验证 PASS（主程序 63.7 帧/秒、灵动岛 63.3 帧/秒、GDI 19→19）。


## 3.1.0 — 2026-12-22

- 修复 iPhone 镜像报 `未找到镜像引擎: D:\VineDock\tools\MirrorDock\mirror_dock.exe`：内置取自 MacDock 4.2.3 官方安装包的 MirrorDock 1.12.0 引擎、USB 辅助脚本与 9 份许可证（共 11 个文件，12,549,493 字节）；
- 安装器新增 `MirrorDockPayload.zip` 资源与 `ForEachMirrorFile` / `InstallMirrorPack` 目录/大小/路径校验，纳入升级回滚快照、重解析点拒绝与 `/T` 自检；
- 卸载器按 `installed-mirror.txt` 的 SHA-256 只删除匹配的引擎文件并清理空目录；卸载/安装只按目标目录完整路径停止 `mirror_dock.exe`；
- 新增 `MirrorEngine31Check` 16 项断言；构建 250 个源文件一致；完整回归 32 份报告、1260 项 PASS、0 FAIL；性能验证 PASS。

## 3.0.0 — 2026-12-22

- 音乐灵动岛新增“任务栏”形态：`IslandTaskbar` 读取 Windows 底部任务栏与系统托盘几何，收起态胶囊嵌入任务栏并避让托盘，偏移滑块在空白区滑动，展开卡片浮在任务栏上方；任务栏隐藏/置顶/竖排时回退屏幕底边悬浮；
- 左侧/右侧停靠升级为竖排双栏歌词：收起态竖排显示整句前 7 字与律动条，展开态 188×356 卡片按逐字或线性时间高亮歌词并分为两列（每列 9 字、过长省略），内置封面/歌名、进度与时间校准、上一首/播放暂停/下一首；
- 顶部/底部/任务栏收起态保留单行歌词与律动条并补齐整块点击命中区；设置页新增“任务栏”停靠选项和隐藏任务栏回退说明；
- 新增 `MusicIsland30Check` 23 项断言；完整回归 31 份报告、1239 项 PASS。

## 2.9.0 — 2026-12-22

- 日历卡片响应式重排：`CardMetrics` 共享缩放与 `CalendarLayout` 均分日期行/节日栏高度，字号随面积缩放，570×420 等尺寸铺满且底部保持 10px 留白；“平安夜”等三字节日使用紧凑粗体避免省略；
- 统一优化 `Ink.Text` 热路径：线程内复用 `StringFormat` 与画刷、空文本早退；官方性能时钟刷新 P50 2.14→1.97 ms；
- 农历与节日文案按月缓存、农历换算只做一次，字体移出逐格循环，日历重绘耗时多轮实测下降约 25–50%；
- 新增 `CalendarCheck` 6 项断言；完整回归 30 份报告、1216 项 PASS。

## 2.8.4 — 2026-12-22

- 修复 GitHub 热榜卡片调整大小后比例异常：改掉固定 340×312 画布按短边统一缩放并居中绘制的做法，改为响应式布局，标题、字号按卡片面积缩放（0.72–1.55 倍），内容铺满卡片宽度与高度；
- 列表按可用高度动态显示行数（最多 10 行）并均分行高（28–52px），消除放大后底部的大块空白；行悬停与点击热区、滚动条同步适配；
- 扩展 `GithubHotCheck`（新增响应式缩放与行高填充断言），完整回归 1210 项 PASS。

## 2.8.3 — 2026-12-22

- 修复 GitHub 热榜桌面卡片星数显示不全（`★ 570…`）：十万级星数格式化为整数 `k`（如 `570k`），999,500 及以上进位为一位小数 `m`（`1.0m`）；
- 星数列改为按当前可见行最宽标签实测宽度动态布局（上限 84px），不再使用固定 52px 导致截断；仓库名列宽同步适配并保证最小可读宽度；
- 扩展 `GithubHotCheck` 星数格式断言（补充 `570000 → 570k`、`999500 → 1.0m`）；完整回归 1209 项 PASS。

## 2.8.2 — 2026-12-22

- 修复灵动岛与网易云音乐实际进度不一致（中途续播/切歌后像新歌从 0:00 开始）：本地日志解析补充 `loadingSeek`、同曲重载保位、`songDuration`、旧播放实例状态过滤与无标题真实时钟；`MediaFeed` 在短暂切歌空白期延续最后一帧真实时间轴，并在同曲回退时保留云音乐身份与真实时钟（最长 30 秒），网易云发声时优先本地日志时间轴；`AdoptMedia` 对同一首歌不再因 SongId 短暂为 0 而重置时钟/歌词/封面。
- 去掉进度时间前的 `≈` 估算符号，仍保留歌词校准能力与未知时长的 `--:--` 占位。
- 新增 5 项回归断言（SeekCheck 4 项、Release280Check 1 项）；完整回归 1209 项 PASS、Release280Check 88 项。

## 2.8.1 — 2026-12-22

- 修复程序坞中 `Skydive` 等未内嵌图标 exe 显示默认窗口图标的问题：优先读取同目录 `<程序名>AppIcon.ico` 伴生图标，并统一用于程序坞与后台应用面板；新增对应回归检查。

## 2.8.0 — 2026-12-22

- 灵动岛媒体层改为同帧不可变快照（播放器实例、曲目标识、采样时间、速率、位置、状态、能力），固定播放器不被短视频或通知音抢占，拖动时即时预览且松手单次提交，估算源明确标注「歌词校准」；模拟歌词换行误差 P95 8.0ms。
- 英雄联盟游戏模式使用证据状态机区分大厅、实际对局、短暂切出、重连、结束与待确认；新增本地进入原因与恢复耗时日志；统计区分游戏、VineDock 主进程、独立灵动岛与整机，FPS 无准确来源时显示不可用；不读取游戏内存、不注入、不改反作弊。
- 闪搜分源返回并支持文档「仅本机 / 工作收纳框 / 近期修改」、同名父目录与时间、Alt+P 文本/图片/PDF 首页预览、Office/CAD 仅元数据；1 万合成记录筛选 P95 ≤100ms。
- 主题编辑器新增当前桌面只读预览（默认勾选、不截屏、不写配置），隐形主题无底板，固定图标统一六级主题着色，滑块/取消零写盘、应用一次保存。
- 程序坞预览新增斜移走廊与 220ms 宽限、单活预览、延迟缩略图、跨屏工作区夹取；后台退出改为可取消分阶段复核并区分六类退出结果，批量退出先清单确认，禁止超时强杀。
- 新增 MainPerformanceCheck 真实主程序性能报告与 Release280Check（86 项）并接入验证；完整回归 1203 项通过。

## 2.7.0 — 2026-12-22

- 闪搜窗口配对支持 50/50、60/40、70/30 比例、交换与预览；移动后按可见边框 2 像素核验，最大化/最小化异步稳定后摆放，失败只回滚本次移动且仍受控的窗口，保留最近 5 次撤销（输入框为空时 Ctrl+Z 撤销排列）。
- 闪搜新增「保存当前组合」「恢复工作空间」「导入工作空间」：独立版本化数据只存应用标识、分屏比例、显示器偏好与可选组件布局槽位；导入先校验再预览且不执行内容；多候选/缺失窗口有提示，显示器不可用回退可用工作区并保留原方案，恢复支持一步撤销。
- 主程序与灵动岛配置写入改为跨进程互斥锁内读取最新文件并合并本次改动，原子替换并保留未知旧字段；写入失败保留内存改动并延后重试。
- 修复异步排列完成后对同进程窗口误用 Alt 激活导致消息泵卡住的问题；系统夹紧窗口按 constraints 报告并回滚。
- 新增 Release270Check（132 项），完整回归 1117 项通过。

## 2.6.0 — 2026-12-22

- 顶栏新增闪搜，Ctrl + Alt + 空格可切换。支持窗口、应用、文件、常用操作、拼音首字母和计算换算。
- 选中窗口后可左分屏、右分屏、居中或与另一窗口配对。可撤销最近一次排列。
- 本地文档、工作收纳框和系统索引结果合并去重，支持预览、定位和加入工作收纳框。
- 时钟按秒数局部绘制，复用绘图缓冲区。定期文件扫描移到后台，按同一批次更新收纳框与点击位置。

## 2.5.0 — 2026-12-22

- 自动排列时按收纳框的内容高度重排，避免把临时坐标当作手动布局保存。
- 翻页时钟复用数字位图，性能监控分别记录背景、绘制和窗口提交耗时。
- 灵动岛可在进度条上滚轮定位，支持按住 Shift 微调。下载与截图提醒需主动开启。
- 程序坞支持 Shift 拖动分组、重命名和图标网格。启动台增加拼音首字母、设置入口、计算和单位换算。
- 收纳框可筛选同名文件、近七天修改和常见格式，按空格预览。主题编辑器可以先预览再应用。
- 游戏报告支持导出，记录主进程 CPU、专用内存和游戏采样。定时关机检查系统执行结果，保留已有计划。

## 2.4.0 — 2026-12-21

- 备份保留自定义图标和主配置原文，清除临时关机记录，导入预检并在失败时回滚。
- 缩短媒体会话保留期，切歌时核对播放器和控制权限。歌词与进度条共用单调时钟。
- 程序坞支持四类应用分组，改进多屏贴边唤出和游戏退出鼠标恢复。
- 小组件增加三套布局和最多 20 步撤销。隐形主题统一收纳框与热榜标题绘制。
- 热榜支持滚动、悬停详情、刷新冷却、离线缓存和点击目标绑定。升级保留选择。
- 新安装按当前账户查找可选应用。验证覆盖新版本安装包、静音测试音轨、布局和配置恢复。


## 2.3.44 — 2026-12-21

- 新增 VineWidget「GitHub 热榜」桌面卡片（`github-hot`，340×312）：内置「总榜」（`stars:>30000`）与「近 30 天新星」（`stars:>50 created:>今天-30`）两个榜单，经 GitHub Search API 异步拉取，每榜最多 10 条、卡片按高度最多显示 7 条；第一名绿色高亮，显示排名、`owner/repo`、Star 数、语言圆点与简介，点击任意行用系统浏览器打开仓库。简介在解析与绘制时折叠换行并剔除现有字体不支持的 emoji 代理字符，避免出现缺字方块。每 30 分钟自动刷新，内存与 `%APPDATA%\VineDock\github-hot-*.cache` 双层缓存兜底，离线时保留上次结果并显示「离线 · HH:mm」。
- 卡片交互：顶部「总榜 / 近30天」分段标签点击或滚轮切换，右上角按钮手动刷新（后台刷新时显示「更新中…」），右键菜单提供「刷新热榜 / 榜单 → 总榜·近 30 天新星」，双击不弹设置。设置页「我的组件」新增「GitHub 热榜」开关。
- 升级迁移：已有非空桌面的 `widgets.txt` 一次性把 `github-hot` 追加到可见列表，放到现有卡片列右侧（右缘 +46、顶部对齐），尺寸沿用日历/时钟并保证至少 312 高；全关（`visible=` 为空）保持关闭。`github-rank` 记忆上次浏览的榜单。
- 验证更新：新增 `验证\GithubHotCheck.cs` 11 项断言（目录条目、Star 格式化、滚动 30 天查询、JSON 解析清洗、缓存往返、动作 ID 区间、迁移落点、榜单记忆、全关保持）；接入 `验证\验证.ps1`。

## 2.3.43 — 2026-12-20

- 修复切歌瞬间按钮再次消失：当播放器短暂不发布 SMTC 信息时，`ReadMedia` 会回落到窗口标题快照（界面显示 ≈时间 / 只读 / --:--）。该快照原先 `Session == null` 且没有切歌能力，导致上一首/下一首隐藏。现在 `MediaFeed` 缓存最近一次有效 SMTC 会话，回落快照通过 `MediaInfo.SkipSession` 复用该会话并保留 `Previous/Next` 能力；`PollPlayback` 快速路径同步复制 `Actions/SkipSession`；`SkipIsland` 通过 `SkipTarget` 向回落快照的保留会话派发切歌。
- 验证更新：`MusicButtonCheck.cs` 增加 4 项断言（回落无会话不显示切歌、有保留会话显示上一首/下一首、`SkipTarget` 返回保留会话、回落来源与播放器匹配），共 10 项。

## 2.3.42 — 2026-12-20

- 发布流程版本：执行完整卸载 2.3.41 → 干净安装 2.3.42 验证，确认注册表卸载项、程序目录、用户配置恢复正常；源码功能与 2.3.41 一致（含音乐岛屿切歌按钮稳定修复）。

## 2.3.41 — 2026-12-20

- 修复音乐岛屿按「下一首」后「上一首 / 下一首」圆形按钮短暂消失：播放器（网易云音乐等）在切歌加载瞬间会通过 SMTC 上报 `IsPreviousEnabled / IsNextEnabled = false`，现在 `MediaFeed.KeepSkipActions` 对已知音乐播放器稳定保留两个切歌方向，并对其他来源按来源记住已经暴露过的切歌能力；播放/暂停仍严格跟随播放器状态。`MediaFeed.ReadMedia` 使用稳定后的 `Actions`，`SkipIsland` 可正常发切歌命令。
- 验证更新：新增 `验证\MusicButtonCheck.cs`（6 项断言：网易云/QQ 音乐/Spotify 切歌瞬间保持按钮、未知来源首次禁用尊重、已启用后跨曲目保持、不凭空启用播放/暂停）。

## 2.3.40 — 2026-12-20

- 智能自动隐藏：`@auto-hide-dock`（默认关闭）开启后，指针离开程序坞区域并超过 `@auto-hide-delay`（默认 600 ms）时程序坞平滑滑出屏幕底部；指针进入程序坞区域或所选显示器屏幕底边热区（5 px）时立即唤出，弹出菜单/预览/拖拽/键盘导航期间保持显示。自动隐藏期间释放底部 AppBar 预留，最大化窗口使用完整屏幕，隐藏/唤出不再触发 Explorer 重排。
- 多屏增强：设置 → 程序坞 → 显示器新增当前显示器与分辨率信息，以及「把程序坞移到鼠标所在显示器」一键迁移（`DockForm.MoveToCursorScreen`，复用 `ChangeMonitor` 的按显示器尺寸/放大持久化与 AppBar 重注册）；自动隐藏热区按所选显示器 `DockScreen.Bounds` 计算。
- 设置 → 程序坞新增「智能自动隐藏（贴边唤出）」开关与 0.3/0.6/0.9/1.2 秒延迟 Picker，即时生效（`SetAutoHide` / `SetAutoHideDelay`）。
- 验证更新：SettingsCheck 新增程序坞页显示器/自动隐藏行断言与 `AutoHideDock` 默认关闭、`AutoHideDelayMs` 默认 600 断言。

## 2.3.39 — 2026-12-20

- 统一搜索入口：保留 `Win+Space` 打开搜索，新增默认开启的 `Alt+Space` 搜索；轻点 Win 键（无其他按键的短按）也会取消系统开始菜单并打开统一搜索；`Win+1~9` 依次激活程序坞主区的固定项与正在运行的应用。
- `Spotlight` 接入 Everything：自动在程序坞同目录、Everything 安装目录、App Paths 注册表与 PATH 中查找 `es.exe`，也可在设置页手动选择；找到时通过 `es.exe -n 40` 执行文件搜索，超时或失败自动回退 Windows Search 索引。
- 设置 → 通用 → `统一搜索`：新增 `Alt+Space`、轻点 Win 键、`Win+1~9` 三个开关与 Everything `es.exe` 路径选择/重置入口，开关即时调用 `HotkeyHook.Reload()` 生效。
- 验证更新：SettingsCheck 新增统一搜索开关/Everything 行、`BuildEverythingArgs`、热键与槽位映射断言。

## 2.3.38 — 2026-12-20

- 配置备份增强：新增完整配置包 `.vdbackup`，一次导出/导入主配置 `dock.txt`、组件布局 `widgets.txt`、图标映射 `iconmap.txt` 与主题外观（含主题色）；导入前校验条目白名单、清单头与大小上限，恢复时自动保留 `.bak` 并重启。
- 新增「一键修复中心」（设置 → 备份与关于）：恢复 Windows 任务栏（同步写回 `@hide-taskbar off` 并立即恢复）、后台线程重启资源管理器（关闭当前资源管理器窗口后重新拉起外壳）、清除光标裁剪（释放并观察 3.5 秒）、重置主题与组件布局（恢复默认主题并保留 `widgets.txt.bak` 后重启）。
- 修复设置页「运行期间隐藏 Windows 任务栏」开关只写配置、未即时通知 `DockForm` 应用的问题：新增 `DockForm.ApplyHideTaskbar`，开关与修复中心共用同一入口。
- 验证更新：SettingsCheck 新增完整配置包往返/非法包拒绝/条目安全与备份修复入口断言。

## 2.3.37 — 2026-12-20

- 游戏 / 专注模式 2.0：`GameMode` 新增独立定时「专注模式」触发源（25/45/60/90 分钟），与手动、全屏自动模式一样暂停程序坞、顶栏、灵动岛、小组件与后台轮询；倒计时结束自动恢复桌面，热键可提前结束。`GameMode.UserHeld` 统一处理手动与专注两种用户持有的静默状态。
- 设置页「游戏与专注模式」新增「游戏/专注时完全静默」开关（默认开启）与专注模式入口：静默期间通知中心保留记录，但不增加未读红点、不触发新通知提示。
- 退出恢复自检：离开游戏/专注模式后 250 ms 与 1.6 s 各检查一次，若程序坞未恢复且不在全屏应用内则自动补回，并重启刷新/光标守护、恢复被暂停的灵动岛；`CursorClip` 释放窗口从 1 秒延长到 3.5 秒，仅在裁剪区域小于虚拟桌面时释放，避免残留“鼠标只能在一个区域移动”。
- 验证更新：GameCheck 新增光标裁剪判定、静默开关、专注时长/进入/结束/到期、恢复自检条件等断言；SettingsCheck 新增静默开关与专注模式默认值断言。

## 2.3.36 — 2026-12-20

- 清理未在设置页开放的 7 套内部调色板（樱花、深海、星云、薄荷、落日、香槟金、冰川），`VineWidget/Theme.cs` 的 `Themes.All` 从 15 套收敛为 8 套：设置页 6 套可选主题（液态玻璃、午夜玻璃、雾岛·昼、雾岛·夜、雪白、隐形）+ 兼容旧 `@theme dark/aurora` 配置的石墨、极光。
- 预览与发布说明改为只展示设置页真实可选的 6 套主题；`GameCheck` 浅色主题断言由已删除的 `rose` 改为 `mist-day`。

## 2.3.35 — 2026-12-20

- 修正固定快捷按钮底板与程序坞底栏不同色的问题：底板改为直接按 `DrawDock` 的程序坞胶囊取色配方生成（主题 `Window` 底色 + 顶部白色柔光 + 底部强调色微染），不再混入石墨中性底色；极光、深海、星云、午夜玻璃、液态玻璃、樱花、薄荷、落日、香槟金、冰川、雾岛昼/夜等主题分别与各自底栏保持同色系。
- 修复隐形主题（`invisible`）下固定按钮仍显示 6 块不透明深色底板的问题：改为透明底图形，保留主题强调色表盘刻度与轴心点，墨色跟随底部壁纸明暗 `SceneEditor.BrightBottom` 自动切换白色或深色；缓存键加入壁纸明暗状态避免串色。
- 验证更新：GameCheck 新增隐形主题透明底板、强调色表盘、通用图形透明输出与亮壁纸深色墨色切换 4 项断言（共 222 项）。

## 2.3.34 — 2026-12-20

- 固定快捷按钮图标改为跟随主题色盘：不再让所有深色主题共用同一石墨底板、浅色主题固定蓝白配色；按当前主题（`graphite` / `aurora` / `ocean` / `nebula` / `invisible` / `midnight` 等深色主题与 `paper` / `glass` / `rose` / `mint` / `sunset` / `gold` / `ice` / `mist-day` 等浅色主题）的 Surface/Window、Text 与强调色（含 `@theme-color` 自定义色）推导统一底板渐变、柔光描边与图形墨色。
- “设置”矢量表盘同步主题化：齿、环、辐条、轴心环使用主题墨色，12 个刻度与轴心圆点使用主题强调色，46px 下仍保持规整无锯齿。
- 缓存键加入主题 ID 与生效强调色 ARGB，切换主题或修改主题颜色后立即重绘，互不串色；`dock-tool-style=original` 仍保留原图逻辑。
- 强调色可读性校正：深色主题下过暗的自定义强调色（亮度 < 100）向主题文字色提亮 45%，浅色主题下过亮的强调色（亮度 > 175）压暗 45%，色相不变，表盘刻度与轴心点始终可见。
- 验证更新：GameCheck 新增跨主题底板差异、深浅主题墨色对比、表盘强调色 3 项断言（共 218 项）。

## 2.3.33 — 2026-12-20

- 重新设计“设置”固定按钮图标：图标包高光图标不再从原图阈值抠取，改为原生矢量重绘的钟表表盘——20 个等距齿、外齿轮环、内圈、三条 120° 辐条、圆环轴心与 12 个表盘刻度，线宽/齿距全部统一，46px 实际尺寸下无锯齿、无缺齿。
- 删除 2.3.31/2.3.32 的 0.82 缩放、源图边界高光标记、2×2 最亮采样与 92/142 阈值等栅格处理代码；非高光图标的原圆角提取路径保持不变。
- 验证更新：GameCheck 改为校验矢量表盘上下左右四齿对称满亮度、轴心明亮且源图高光不残留（共 215 项）。

## 2.3.32 — 2026-12-20

- 补齐“设置”固定按钮图标底部齿纹：原图标下半部锯齿/刻度亮度较低（约 120–200），2.3.31 阈值 `low=82 / high=196` 会压暗压细；现改为 `low=92 / high=142`（底板实测 ≤89，不会透出），暗齿也输出全亮度浅色 ink。
- 高光图标路径采样由最近邻改为 2×2 源像素取最亮值，1px 细齿在 0.82 缩放下不再丢齿或变细，底部外圈刻度完整保留。
- 验证更新：GameCheck 新增“暗齿提亮保留”回归用例，总数 216 项。

## 2.3.31 — 2026-12-20

- 调整“设置”固定按钮图标比例：图标包高光图标路径改为居中缩放 0.82 绘制，齿轮图形由约 38px 缩到约 31px、四周留白与其余 5 个固定图标一致；细线阈值调为 `low=82 / high=196` 以保持刻度清晰。
- 修正高光过滤判定：缩放后改按源图边界像素标记“接触边界”，仍整块丢弃底板高光连通域，内部细线、刻度、指针全部保留。
- 验证更新：GameCheck 分离图形块断言坐标同步到缩放后的 `(68,47)`。

## 2.3.30 — 2026-12-20

- 修复“设置”固定按钮图标在 Dock 实际尺寸下仍显示不全的问题：`IconPack.Read` 会把图标裁到图标板边界再缩到 96px，高光弧线紧贴图像外圈、齿轮表盘相应放大；现改为 `HasBakedRimArc` 检测外圈 2px 高亮像素，命中后全图提取图形并做连通域过滤，只丢弃接触图像边界的底板高光连通域，保留所有内部细线、刻度与指针等小连通块，其余 5 个固定按钮保持原统一石墨底板。
- 验证更新：GameCheck 的“保留分离细线图形细节 / 丢弃底板高光弧线”用例改为模拟裁边后的运行时图标结构。

## 2.3.29 — 2026-12-20

- 修复深色主题下“设置”固定按钮图标显示不全的问题：2.3.28 为去除图标包 `System Settings.png` 底板左上高光弧线采用连通域过滤，误删了表盘外圈细线与刻度；现改为检测带底板高光弧线的同心图标后，使用居中圆形取图区（半径 0.345×边长）与更低亮度阈值 90 完整保留齿轮表盘，同时跳过底板高光弧线，其余 5 个固定按钮保持统一石墨底板。
- 验证更新：GameCheck 新增“保留分离细线图形细节”“丢弃底板高光弧线”2 项用例。

## 2.3.28 — 2026-12-20

- 修复退出游戏或全屏后鼠标偶尔被限制在屏幕局部矩形内的问题：全屏状态释放、游戏模式退出与桌面恢复时强制调用 `ClipCursor(NULL)` 释放系统光标裁剪，并在 350 毫秒后追加 3 次延迟复释，避免游戏退出过程中重新裁剪。
- 移除设置页外观中的“隐形主题 · 深浅壁纸对照”演示卡片及 `ShelfCompare` 控件，设置页不再显示该对照区域。
- 深色主题下 Dock 固定快捷按钮（应用网格、系统设置、VineDock 设置、Airplay 镜像、灵动岛、电源）改为统一石墨渐变圆角底板描边与统一浅色图形，消除各图标自带底板深浅与色相不一致造成的色差。
- 验证更新：SettingsCheck 改为校验对照演示已移除；GameCheck 新增光标裁剪释放入口与深色工具底板归一化 3 项。

## 2.3.27 — 2026-12-20

- 退出全屏游戏时，显示设置变化触发的布局刷新不再阻止“先显示后占位”快速路径：Windows 任务栏隐藏时先绘制并 Show 停在底部的 Dock，再向 Explorer 注册 AppBar，避免桌面重排期间 Show() 阻塞 180–380 毫秒（正常约 10 毫秒）。
- 主屏分辨率与几何未变时，Dock 与缓存的小组件卡片在布局刷新排队时也立即恢复；只有主屏几何变化才等 225 毫秒后的刷新按新边界重排。
- 手动游戏模式退出采用同样的先显示后占位顺序，恢复日志统一输出 early 标记与绘制/显示耗时。
- 验证更新游戏模式恢复策略用例并新增显示几何匹配 3 项，全部通过。

## 2.3.26 — 2026-12-20

- 游戏模式自动识别 Steam、Epic、Xbox、Riot、WeGame、GOG 安装目录中的游戏：窗口化运行或未加入名单也会按游戏处理（「全屏应用和游戏名单」模式），目录列表缓存两分钟。
- 全屏判定排除自定义标题栏最大化窗口（DWM 边框超出显示器 4 像素）、可调整边框窗口、点击穿透浮层与无任务栏按钮的工具窗口；DWM 隐藏窗口不再视为前台应用。
- SHQueryUserNotificationState 为 3 的独占 Direct3D 全屏状态成为独立信号，快速校验路径同步采用。
- 验证补充全屏几何规则 12 项、启动器游戏目录识别 4 项，全部游戏模式用例通过。

## 2.3.25 — 2026-12-20

- 音乐页保留一个「词」按钮，收起时的单行歌词仍可在灵动岛设置里独立开关。无歌词时自动拓宽进度条。
- 根据播放器支持的动作展示按键，只有窗口标题时不再向其他播放会话发送切歌命令。音量弹层拦截误点，静音后显示「取消静音」。
- 可定位的进度条增加悬停目标时间。封面色用于进度和逐字高亮，手动强调色优先。
- 暂存单个文件时隐藏「下一项」和计数，当前工具标签不重复响应点击，下载路径不可用时隐藏打开按钮。

## 2.3.24 — 2026-12-20

- 灵动岛优先使用逐字时间戳。面板和单行歌词同步高亮，长句自动分段。普通歌词仍按行展示。
- 设置 → 灵动岛 → 音乐新增逐字高亮开关，沿用歌词时间偏移。
- 切歌时封面与标题轻量过渡，减少动态效果时直接切换。缓存轮廓、封面和排版，限制歌词缓存规模。
- 初次自动排布以实际窗口高度为准，避免空收纳框和文档框重叠。
- 增加连续切歌、过期事件、暂停回拖、普通歌词回退和公开曲目时间戳验证。

## 2.3.23 — 2026-12-20

- 灵动岛音量只调当前播放器，滚轮每格 4%，无匹配会话时禁用。合并连续拖动，保留最后的静音操作。
- 顶栏、设备列表和灵动岛共用音频设备枚举，避免调用顺序引起的类型转换失败。
- 仅在播放时展开单行歌词，长句按时间分段，支持前奏、间奏、LRC 时间偏移和重复时间戳。
- 对齐岛仔 0.6.77 的音乐按钮和无封面配色，调整宽进度条与音量弹层间距。保留 VineDock 主题。

## 2.3.22 — 2026-12-20

- 接入网易云音乐的本机播放事件，用当前曲目 ID 获取歌词和封面。可从中途接入并跟随播放、暂停、切歌和播放器内跳转。原生事件不可用时仍保留系统媒体会话及窗口兼容模式。
- 网易云本机模式下，播放、上一首和下一首只发往相应播放器。歌曲切换时分离同名版本的歌词缓存。
- 「岛上歌词」控制收起时的单行歌词，「词」独立开关展开歌词。保留现有主题及停靠。时间偏移未设置时按岛仔配置提前 0.35 秒。
- 参考 [岛仔 v0.6.77](https://github.com/Renly1994/xiaotang-daozai/tree/v0.6.77)，源码附 LICENSE-Daozai.txt。

## 2.3.21 — 2026-12-19

- 灵动岛显示当前播放状态，取消统一 1.4 秒等待。播放器提供系统媒体会话时读取更新时间和播放速率，同步歌词与进度，并直接向当前会话请求播放或暂停。
- 窗口模式合并同一播放器的多条音频流。暂停冻结估算进度，恢复时排除暂停时长。可点击「校时」后拖动进度线对齐歌词，估算时间带有 ≈ 标记。
- 缓存缩小后的专辑图，波形采样移出绘制线程。歌词按时间戳切换，换行时短暂提高刷新频率。
- 新增音乐时钟、歌词及绘制回归测试。

## 2.3.20 — 2026-12-19

- 灵动岛展开后可点击进度条跳转，也可拖动预览时间和歌词，松手后提交。关闭歌词后进度条自动加宽。
- 跳转前复核 Windows 媒体会话和曲目信息。切歌取消拖动，播放器拒绝操作时恢复原进度。缺少时长或播放位置控制权限时显示只读。
- 新增 SeekCheck 交互回归和 SeekLive 静音音轨实测脚本。

## 2.3.19 — 2026-12-19

- 收纳框标题图标、文件日期和类型开关可跨重启保存。关闭日期和类型后，文件名使用释放的宽度。设置示例跟随开关调整。
- 小组件滑块拖动只更新滑块和百分比，释放时提交，失去鼠标捕获时取消。卡片放下、恢复布局和完全重置各自合并保存，备份保留完整的上一次布局。
- 配置暂时无法读写时，暂存在内存中的小组件编辑会在回到桌面后重试。提示按故障和恢复各显示一次，重试优先保留其它未编辑选项。
- 修复切换到桌面后系统面板阻断游戏模式恢复倒计时的问题。短暂查看任务切换器仍保持游戏，分辨率变化导致窗口重建时保留原有等待时间。

## 2.3.18 — 2026-12-19

- 程序坞配置读取失败时保留原件，空图钉列表有效。发现损坏后先查同目录 .bak，再查五份滚动备份。恢复和隔离分别记录结果，替换失败时不覆盖写入。
- 小组件将多次迁移合并到一次保存，持久化迁移标记，保留全部关闭的选择。恢复损坏布局时过滤定时关机项。独占锁释放后由现有桌面检查任务重读。
- 安装时将两套图标纳入程序文件回滚范围，用户目录仅补充缺少的图标。桌面恢复工具验证进程路径及会话，并复查隐藏状态。
- 小组件和主程序共用数据目录。增加配置、安装及恢复专项测试，覆盖文件锁、备份轮换、重复启动和安装中断。

## 2.3.17 — 2026-12-19

- 层级与进程测试直接使用主程序，按测试窗口和实际快照调用核验。取消两处临时改写 C# 源文件的流程。
- 主程序、灵动岛、安装、卸载与恢复工具共用 VineRelease.Version。打包时检查每个产物的版本，拒绝版本混用。
- 安装、卸载仅关闭同一会话和目标路径的组件。写入权限检查独占新临时文件，保留已有同名文件。
- 旧小组件构建入口统一构建集成版。重建前后按路径和哈希比对全部源码，验证目录附逐文件清单。

## 2.3.16 — 2026-12-19

- 灵动岛在同一轮中合并提醒、状态、动画和媒体重绘，按经过时间检查音量、设备与播放进度。固定展开时降低刷新频率，展开、收起和拖动时及时提速。
- 程序坞在快速经过多个图标时不再为每个图标立即创建预览。切换预览需停留约 90 毫秒，初次悬停约 230 毫秒，轻微抖动时仍可触发。
- 后台应用按可关闭、驻留、已保护、仅查看筛选。首次 CPU 采样就绪后按请求排序一次，之后固定行序。后台窗口变化时复查列表，保留退出确认、身份核对和多进程保护。
- 隐形主题的常用文档和工作收纳框统一字重、图标尺寸、留白与取色。设置预览和桌面共用同一套标题绘制代码。

## 2.3.15 — 2026-12-19

- 改进游戏或全屏窗口关闭后的桌面恢复。已确认窗口销毁且不在显示模式切换期时，优先恢复程序坞，避免等待下一个定时检查和全机进程扫描。
- 游戏因分辨率变化重建窗口时，继续保留原有保护时间。需要确认旧进程是否退出时使用零等待检查，访问受限时保留进程快照回退。普通切出沿用每款游戏的等待设置。
- 新增子进程退出、句柄释放、显示切换、刚采样后关闭窗口的验证，并附两版全屏测试的逐项对照脚本。

## 2.3.14 — 2026-12-19

- 全屏识别优先读取当前窗口的进程名，一次采样共用同一份结果。无法读取时沿用进程快照。普通带边框窗口不再仅因标题含“截图”或 Screenshot 而阻止桌面恢复。
- 多个线程遇到同一份过期进程列表时共用一次扫描。一次查询内不重复刷新刚生成的列表。托盘程序和启动器别名合并匹配，保留对新启动程序的复查。
- 新增进程扫描次数、并发查询、旧路径失效和全屏切回截图文档的回归验证。

## 2.3.13 — 2026-12-19

- 每款游戏可在悬浮窗预览里拖动定位，用方向键按可移动范围的 1% 微调。选择任一角即可回到固定位置，删除游戏时同步清理位置。
- 切屏和缩放时按游戏可见区域重新计算位置。只移动窗口时复用画面，缩放变化时用仍有效的读数立即重绘。窗口过小时隐藏，切出或暂停监控后清除旧读数。
- 增加悬浮窗位置、设置持久化、采样过期、缩放切换和窗口句柄回归测试。

## 2.3.12 — 2026-12-18

- 游戏中心新增逐款悬浮窗预览。可选单行或双行、四个位置、三档大小和背景深浅，保存时保留既有监控、切出延时与旧版游戏规则格式。
- 悬浮窗避开游戏标题栏，跟随前台窗口移动。切换到任务视图时隐藏，窗口太小或读数失效时不再显示旧画面。单行样式在显卡读数缺失时显示内存指标。
- 英雄联盟赛后表现新增平均 FPS、平均帧时间、GPU 帧时间三个视图。可点选对局和使用键盘浏览，对比所选局此前五局有效记录的中位数。
- 验证覆盖深浅主题、无显卡读数、跨屏坐标、点击穿透、配置兼容和赛后报告。发布包预览使用模拟数据。

## 2.3.11 — 2026-12-18

- 游戏中心增加整局趋势、最近 60 次、固定采样点及键盘逐点浏览。英雄联盟同一对局的片段按原采样序号合并，避免把跨段间隔误标到末尾。
- 顶栏和程序坞共用后台网卡及磁盘采样，按网卡分别计算速率。切换游戏和休眠恢复后重建基准。顶栏仅根据用户选择显示的数据刷新。
- 网速单位及舍入规则统一。系统内存达到 100% 时如实显示。修正双屏上下排列时顶栏对屏幕纵坐标变化的检查。

## 2.3.10 — 2026-12-18

- 最小化预览先读取内存中的上一次有效画面。新增按进程和线程核对窗口身份、保护状态复查、可见区域和遮挡抽查。关闭预览选项后清空快照，游戏中暂停取图。
- 快照像素预算为 12 MiB，最多 24 张。复用已经缩小的画面并合并同一窗口的并发请求。图标和预览副本的生命周期与缓存分离。
- 自动黑白屏修复依照当前客户区尺寸请求重绘。切换前台应用后取消延迟修复。限制窗口健康记录数量，清理不再固定的项目和已关闭的窗口记录。
- 新增缓存压力、句柄复用、实窗最小化及系统显示保护测试。

## 2.3.9 — 2026-12-18

- 程序坞在应用列表、窗口状态、文件和配置未变时复用扫描结果，保留图标与标题的周期复查。鼠标在坞外且无动画或交互时跳过图标布局。
- 独立小组件直接处理鼠标事件，停用控制面板中重复的鼠标轮询。时钟刷新与悬停检测节奏保留。
- 窗口位置未变时减少全桌面扫描。避让操作前复查最小化、最大化和游戏状态，检查目标显示器，定期复核程序坞工作区。
- 新增空闲资源采样和最大化窗口四边、还原位置实测，覆盖窗口缩放、最小化、启动动画与跨屏判断。

## 2.3.8 — 2026-12-18

- 自动退出全屏后，若显示器和卡片布局未变，先恢复独立卡片，再申请底部工作区。时钟即时刷新，保留原有的延迟布局复查。
- 恢复程序坞第一帧前检查临时应用的窗口句柄，清理窗口已全部销毁的临时图标。保留固定项、仅后台运行的应用和仍有有效窗口的应用。
- 新增全部卡片可见时间、卡片显示与绘制耗时记录，以及临时图标出现后进入全屏的专项测试。

## 2.3.7 — 2026-12-18

- 从自动全屏返回时，若已隐藏系统任务栏、布局稳定且首帧提交成功，程序坞先显示，再向 Explorer 申请工作区。
- 区分系统应用栏注册与工作区预留结果。申请失败后保留目标高度，允许重试，避免重复通知引发密集重排。
- 增加程序坞可见时间、工作区恢复时间、应用栏注册和定位耗时记录，补充全屏期间隐藏、延迟布局和长时全屏验证。

## 2.3.6 — 2026-12-18

- 后台应用新增详情页，显示进程 ID、程序路径、资源用量、只读限制和退出说明。查看详情时取消待确认的退出操作。
- 收到全屏激活通知时提前检查。切出后按游戏配置安排复查，切回时取消待恢复状态。
- 灵动岛可补发 12 小时内错过的计时完成提醒，核对结束时间后再清理旧计时，避免覆盖新任务。

## 2.3.5 — 2026-12-18

- 灵动岛新增 5 至 120 分钟自定义专注、进度和预计结束时间。可在运行或暂停时加 5 分钟，重启后可继续暂停的计时。
- 后台应用支持跨页按 CPU 或内存排序。定时采样保持行位置，手动重排时取消待确认的退出操作。只读应用不开放退出权限。
- 程序坞禁用自身窗口的额外系统过渡。新增已安装版全屏切换对照记录，本轮未测得稳定提速。

## 2.3.4 — 2026-12-18

- 英雄联盟同一游戏进程跨多次切出时合并性能记录，核对 PID 和进程创建时间，按有效样本统计平均值。
- 游戏中心支持悬停查看采样时间、负载和温度。恢复采样处断开折线，显示恢复次数。
- 进入游戏时取消程序坞遗留的置前请求和图标动画。短切换限时复用小型绘图缓冲区，避免桌面状态不变时重复绘制。
- 增加窗口显示、画面绘制和布局准备的计时，补充游戏报告与长全屏测试。

## 2.3.3 — 2026-12-18

- 收到当前游戏窗口销毁或焦点转移通知时，在下一次界面消息处理中立即复查实际前台。保留常规计时器、全屏识别条件、显示器切换保护和逐游戏延时。
- 消除独立小组件显示时的重复绘制。退出游戏模式时先更新时钟，日历和收纳框可以短暂复用相同尺寸的画面，并在布局稳定后刷新内容。
- 游戏过程中暂缓桌面小组件布局，以免按临时分辨率保存卡片位置。收到显示或缩放变化时，在布局更新后再显示小组件。
- 统一常用文档和工作收纳框的内容高度计算，修复首次从游戏返回时列表高度重复缩放的问题，长列表高度不超过主屏可用工作区。
- 增加恢复各阶段的计时记录、焦点判断和绘制策略测试。全屏测试同时检查原有小组件的显示状态、位置和尺寸。

## 2.3.2 — 2026-12-18

- 程序坞重新扫描时保留缩成 1–2 像素的名单内游戏窗口，支持从图标和窗口菜单还原。仅处理有标题、可激活的独立窗口。
- 保留近期有效的游戏窗口位置和尺寸，切换显示器时限制在可见范围内。失去有效前台窗口后按游戏原有延时恢复桌面。
- 退出游戏模式立即取消待执行清理。重新进入后丢弃过期回调，保留程序工作集，交由运行时决定是否回收托管内存。
- 新增跨进程扫描及还原、辅助窗口过滤、窗口位置和快速切换回归测试。

## 2.3.1 — 2026-12-18

- 修复全屏游戏（英雄联盟 WeGame 版）被最小化后窗口缩成 1×1 幽灵窗口、任务栏和程序坞都点不回去的问题：把“可见但宽高 ≤2 像素、未标记最小化”的窗口视为已最小化，程序坞点击、窗口菜单与“还原全部最小化窗口”都会按显示器边界恢复其尺寸并尝试置前。
- 窗口置前逻辑遇到幽灵窗口时先还原尺寸，再走原有的 SwitchToThisWindow 兜底（覆盖以管理员权限运行的游戏）。

## 2.3.0 — 2026-12-17

- 2.3.0 正式版：汇总 2.2.14 – 2.2.17 的游戏模式、性能监控、游戏中心与缓存治理成果，完成 2.2.18 – 2.2.22 计划项的逐项核对（窗口预览、VsyncDriver 每显示器 vblank、高刷新率动画、灵动岛多状态、主题亮度采样、桌面小组件、后台管理与设置项均已有实现与测试覆盖）。
- 全量回归：主程序、灵动岛、安装/卸载、窗口验证、独立层级验证与性能验证脚本统一在 2.3.0 上重跑；交付测试报告与回滚方案。
- 安装包与卸载程序版本号统一为 2.3.0。

## 2.2.17 — 2026-12-17

- 图标磁盘缓存新增容量管理：超过 256 个图标文件时按最近最少使用淘汰，并继续清理 60 天未访问的旧文件。
- 图标时间戳查询表限制为 512 条，过期满后先清过期项、再整体清空，避免长期运行随文件数量增长。
- 被替换或被淘汰的图标位图改为延后一代释放，确定性释放 GDI+ 资源，不再只等垃圾回收。
- 其余计划项中，进程快照与批量查询已有 500ms 缓存和批量接口，本轮未重复改动；动画帧调度与设置窗口打开耗时未做重构。

## 2.2.16 — 2026-12-17

- 游戏配置窗口更名为“游戏中心”，顶部新增三种预设模式：极致性能（默认关闭性能采样）、均衡模式（默认仅记录，英雄联盟默认按均衡方式仅记录）、监控模式（默认悬浮显示并记录）。
- 预设只影响未单独设置的游戏；逐款单独选择仍优先。切回自定义时恢复原来保存的“名单游戏性能监控”选项。
- 设置 → 通用 → 游戏模式入口改为“游戏中心 · 逐款设置与性能记录”；在设置里手动改监控选项会自动退出预设模式。

## 2.2.15 — 2026-12-17

- 游戏性能记录把整机内存占用与游戏进程内存分开统计；浮窗加宽并新增“系统”内存，最近记录的曲线新增系统内存曲线。
- 最近记录摘要新增平均 CPU、平均 GPU、平均温度。
- 英雄联盟赛后表现新增“帧时间波动”：按同一局日志中的帧时间快照计算最高与最低差值。
- 实时 FPS 与 1% Low FPS 需要 PresentMon/ETW 或逐帧数据，本轮未接入；网络延迟在英雄联盟本地日志中没有可靠数据源，未接入。

## 2.2.14 — 2026-12-17

- 进入游戏模式约 1.5 秒后执行一次内存回落（紧凑 GC 并归还工作集），同时清空玻璃折射与光晕缓存，切回桌面后按需重建。
- 全屏识别允许窗口边界比显示器内缩 2 像素，适配分辨率或 DPI 切换后的无边框窗口；当 Windows 报告 Direct3D 独占全屏正在运行时，不再因窗口被记为最大化而漏判。
- 停留在 Alt+Tab 切换器或任务视图（覆盖在运行中的游戏上）时不再暂停对局计时，快速切回不丢计时。
- 游戏进程崩溃或退出时立即恢复桌面，即使残留窗口仍未销毁，也不再等待切出宽限时间。
- 分辨率变化后 3 秒内，游戏窗口因切换分辨率重建不会被误判为“游戏已关闭”；回到桌面时无条件按当前屏幕尺寸重排程序坞、顶栏、组件并重新读取壁纸取色。

## 2.2.13 — 2026-12-16

- 切换窗口或关闭全屏程序时，桌面端会提前复查前台窗口及所属进程，保留常规定时检测与手动游戏模式。切出等待仍按逐款配置生效，检测到窗口销毁时直接恢复。
- 顶栏和程序坞共用屏幕边缘预留逻辑。布局未变时跳过重复申请，去掉顶栏对所有窗口的同步广播。显示变化在稳定后合并处理，游戏期间收到的更新延后到恢复时执行。
- 自动恢复时按当前屏幕尺寸提前绘制程序坞，顶栏同步检查位置。名单游戏在进入、切出和恢复时跳过自动调整窗口及空白窗口重绘。
- 增加桌面恢复耗时记录和已安装版本的全屏切换测试。

## 2.2.12 — 2026-12-16

- 修复部分游戏允许读取性能计数、但拒绝同步查询时 CPU 和内存记录为空的问题。每次采样重新获取进程，核对程序名和启动时间。
- 为已添加实际程序路径的英雄联盟增加前台识别。系统前台连续缺失至少 500 毫秒时，核对会话、程序路径、窗口所属进程、可见性、最小化状态及游戏线程焦点。其他应用位于前台时，保留原切出逻辑。

## 2.2.11 — 2026-12-16

- 英雄联盟新增赛后表现页。点开时从本机读取最近的完整日志，展示平均 FPS 趋势、平均帧时间、GPU 帧时间和日志时长。
- 悬浮面板支持逐款选择四角位置。保留旧配置，默认左上角。
- 按游戏累计本次运行已记录的前台时长，切出后暂停计时，清空记录时同步清零。
- 可从已安装的 Steam 游戏打开对应目录，确认实际程序后加入游戏名单。

## 2.2.10 — 2026-12-16

- 每款名单游戏可以单独选择切出后的桌面恢复时间和监控方式，修改自动保存。调整名单顺序会保留对应配置，移除游戏时一并移除它的独立设置。
- 名单游戏的性能监控默认关闭。可选“仅记录”或“悬浮显示并记录”。切出游戏后暂停采样，返回游戏时重建 CPU 采样基准。
- 悬浮面板显示游戏窗口进程的 CPU、内存，以及首张 NVIDIA 显卡的整卡负载、显存和温度。面板不接收鼠标操作，不主动获取焦点。
- 最近记录展示前台时长、五项采样峰值以及 CPU 和 GPU 的变化曲线。本次运行最多保留 10 条记录，每条曲线最多显示最近 60 个采样点。

## 2.2.9 — 2026-12-16

- 在“设置 → 通用 → 游戏模式”选择自动进入条件，支持全屏应用和游戏名单、仅游戏名单、仅手动开启。可以多选游戏 .exe 文件添加到名单。
- 切出等待时间可选立即、3 秒、8 秒或 20 秒，默认 3 秒。游戏关闭或未列入名单的程序退出全屏时，检测到后立即恢复。短暂切出后返回同一游戏会取消恢复倒计时。
- 游戏模式下程序坞暂停扫描，通知和媒体轮询等待桌面恢复。独立灵动岛同步暂停动画、界面定时器和大小写提示，恢复后沿用原进程。
- 移除手动模式下自动整理桌面图标的操作。按住游戏快捷键不会连续开关，游戏中 Win + 空格不再唤出搜索。

## 2.2.8 — 2026-12-16

- 后台应用发出退出请求后，面板会在约 5 秒和 12 秒时再次核实进程状态。状态变化时自动更新列表。新的刷新或退出确认会取消旧检查，避免操作落在别的进程上。
- 常用文档和工作收纳框按卡片高度分页。标题栏悬停时显示页码和翻页按钮。长列表只绘制当前页，修复超过 100 项时点击目标可能跨组的问题。
- 快速查找支持调整手动添加的条目顺序，支持撤销添加、移除、排序和跨框移动。收纳清单写入失败时回到操作前的顺序。
- 程序坞预览按当前显示器工作区定位，避开侧边和底部任务栏，支持坐标为负的副屏。

## 2.2.7 — 2026-12-16

- 后台面板每两秒更新当前页的 CPU 和内存。按进程去重，核验应用路径，连续两次采样匹配后才显示 CPU 百分比。
- 程序坞多窗口预览按可用空间分页。支持点击翻页、滚轮或左右键选择，选中后按 Enter 切换。取消关闭窗口时保留预览。
- 工作收纳框和常用文档增加快速查找，支持多个关键词和文件类型组合筛选。修正缩放后的拖放位置，避免跨收纳框拖入相同路径时重复添加。
- 灵动岛增加音量条、蓝牙连接提示动画和下载文件增长趋势。开启减少动态效果时简化动画。
- 设置页对齐行内文字和分隔线，选择器增加展开箭头、选中标记、键盘导航和焦点提示。

## 2.2.6 — 2026-12-15

- 程序坞首次构建时整批图标共用 24 毫秒的等待预算。延迟完成的图标会合并重绘，窗口尚未创建时完成的任务也能送达。
- 相同图标沿用已有缩放结果，每项最多保留 24 个尺寸。切换素材或移除项目后释放缩放位图。
- 壁纸按路径、文件长度、修改时间和显示模式复用亮度图及强调色。定期检查轮播和同路径文件变化，支持 Windows 纯色背景。
- 后台退出后核对进程身份，区分仍有其他实例和出现新进程。旧确认不会传递给新进程。

## 2.2.5 — 2026-12-15

- 后台面板先向应用请求退出，再核实目标进程。区分已退出、仍有窗口、后台驻留和无法核实。符合条件的隐藏进程提供单独的强制结束确认。
- 隐形主题支持收纳框字重、深浅壁纸对照和混合背景描边。原壁纸路径失效时尝试读取 Windows 缓存，保留旧主题文件导入。
- 程序坞根据指针移动速度调整跟随与回弹。灵动岛增加横向播放进度、临近提醒，合并重复音量通知。

## 2.2.4 — 2026-12-15

- 隐形主题的常用文档和工作收纳框使用无底板的纸张与公文包图标，统一标题字号、字重和间距，空收纳框显示拖放提示。
- 后台应用改为单列、每页六项，区分可请求关闭、已保护、仅查看。后台异步扫描，点击确认后再核对进程、路径和窗口，保留系统保存提示。
- 菜单栏增加文字颜色和底色浓度选项，程序坞增加固定工具图标样式。默认仍为透明顶栏，固定工具图标跟随主题。
- 释放旧图标缩放缓存，修正弹跳高度计算。灵动岛收起、拖动进度和调音量时暂缓新通知，降低暂停时的重绘频率。

## 2.2.3 — 2026-12-15

- 顶栏与灵动岛按相对层级排列，移除灵动岛每 900 毫秒的主动置顶。顶栏所有主题统一使用透明背景和局部描边。
- 处理器、内存、电池和网速读数预留宽度，空位小幅增大时保持位置。
- 液态玻璃和雪白主题使用浅色内置工具图标。第三方应用和其他主题沿用原图。
- 隐藏 VineDock 主程序固定项、运行项和最小化图标，保留设置、镜像与灵动岛等独立功能入口。

## 2.2.2 — 2026-12-15

- 灵动岛新增文件暂存、下载目录状态、单条日程提醒。工具页可通过右键进入。
- 顶栏按实际绘制边界提供可用空位，收起时选取最近位置，展开空间不足时下移。
- 动画按经过时间推进，首次悬停立即提交首帧，空闲时降低刷新频率。
- 隐形主题根据文字所在位置的静态壁纸亮度调整文字、刻度和折叠箭头。

## 2.2.1 — 2026-12-15

- 灵动岛跟随外观配色和强调色，顶部停靠时默认嵌入顶栏，收起时限制高度，展开时按设置缩放。
- 大小与偏移拖动时只更新数值，松手后应用改动。独立进程复用重载信号，每次配置变化共享同一份读取结果。
- 翻页时钟固定显示时、分、秒。月日与星期移到刻度下方。
- 隐形主题加强文字轮廓，收纳标题使用统一的字体和文件夹图标，正文与点击区域同步定位。

## 2.2.0 — 2026-12-14

- 灵动岛闲置时显示日期时间，展开可专注、短休、暂停继续计时并使用快捷工具。
- 窗口卡片首选 Windows DWM 缩略图。支持独立最小化条目、放大区域命中、尺寸变化和重新绑定。
- 大小和放大滑块改为本地预览、释放后应用。简化两款玻璃的光效与面板背景，新增隐形主题。
- 后台应用按真实窗口归属筛选，不再从通知区历史补条目。请求退出时复查窗口，尊重保存及托盘行为。

## 2.1.9 — 2026-12-14

- 外观页加入五款主题缩略图、指针和键盘预览、选中标记及圆形强调色按钮。
- 程序坞增加前台短条、悬停底光和主题提示框，顶栏使用强调色调和时钟底板。
- 手动模式沿用当前显示的主题。保留 2.1.8 的外壳保护与文件夹打开逻辑。
- 变更详情、验证范围和规划见发布包文档。

## 1.9.26 — 2026-12-14

四张桌面组件卡改成苹果风格的液态玻璃：卡片自己抓取背后的壁纸、强模糊后交给玻璃材质，不再让清晰的光轨从卡片中间穿过去。

- **卡片走真材质**——`LiquidGlass.DrawCard` 以前是轻量合成版（两层半透明渐变 + 焦散 + 描边），完全不接收背景，所以壁纸的光轨原样透上来、文字对比度糊成一片。现在卡片窗口在 `Render()` 前抓自己 Bounds 外扩 64 px 的桌面，`GlassPanel.BlurBitmap(shot, 40)` 模糊后缩放成逻辑像素，连同锐利副本一起交给 `LiquidGlass.Draw`，卡片和 Control Center 走同一条 lens / 白纱 / 焦散 / 内阴影 / 描边链路。
- **苹果那种白**——`Draw` 新增 `body` 厚度参数：卡片传 2.6，白纱和采样色按比例放大，采样色再经 `Whiten` 推到 96% 并向蓝偏 8 点，卡片纸面从 `178,176,183` 提到 `210,211,216`（冷白，不是灰）。边缘再加一道站立高光（`glow 0.95`），没有鼠标也保持 1 px 亮边。
- **删掉共享静态槽**——原来 `CardBackdrop/CardSharp` 是静态字段，四张卡交替渲染时会拿到别人截的背景，`LensCache` 因此每帧重建（日志持续 `slow render shelf-docs 25/27 ms`）。现在背景作为参数从 `WidgetCardWindow` → `DrawCardTo` → `Ink.Card` → `DrawCard` 一路传下去，字段只在 `WidgetCardWindow` 实例上，串背景和重复建 lens 都消失。
- **修好释放**——`Dispose` 与拖动回退统一走 `DropGlassBackdrop()`，不再有"静态槽指向已释放位图"的路径；拖动/缩放期间清掉旧图，松手后第一帧重抓。
- 主程序 1,509,888 字节。

## 1.9.24 — 2026-12-14

左上角时钟按参考图重做成机械翻页牌。

原来三个 tile 是一块渐变玻璃加一条细线当缝，投影只有卡片整体那一层，读起来像"在玻璃上画的矩形"。现在：①**两块叶子**——每个牌的上半比下半亮一档（上半 +10% 白、-6% 黑；下半 -4% / -14% 黑），中间的缝改成 1.6 px 凹陷暗槽 + 下方 1 px 反光，数字仍然整字跨缝，和真实翻页牌一样；②**柔和投影**——牌下叠四层低透明度圆角（偏移 0.7~2.8 px、alpha 4→20），牌像是浮在玻璃上而不是印在上面；③**玻璃高光**——牌顶加一条从 26/74 alpha 渐隐到 0 的短高光带，深色主题淡、浅色主题强；④**日期更简洁**——`12月14日  周一`（日期在前、周几在后、双空格），字号 8.8、alpha 132/120，比原来的"周日 · 12月13日"安静一档；秒关掉时只留周几。

实测截图（4K，150%）：`02 03 07` 三块牌上下分色清楚、缝与反光可见、牌下投影柔和、底部 `12月14日  周一` 不再抢视线。编译 0 错误 0 警告。

## 1.9.23 — 2026-12-14

顶栏声音键不再在"静音 / 正常"之间闪。

根因是把它当成一个状态看了两遍：`DrawVolume` 写的是 `bool muted = Audio.Muted || volumePercent == 0`，而 `volumePercent` 来自每 500 ms 一次采样 `Audio.Volume`。`Audio.Volume` 读不到时返回 `-1`，旧代码把它折算成 `0` → 图标立刻画上静音叉，下一次读成功又变回喇叭。打开声音面板恰好会重建音频端点（`AudioOut.Devices(true)`），顶栏那半秒的采样就容易撞在重建上，所以"点几次"之后看起来一直在闪。

改法三条：①`Audio.Volume` 返回 `-1` 时不再写成 0，保留上一次有效值，只有连续 10 次（约 5 秒）都读不到才落到 0，真拔掉设备仍然会反映；②静音位和音量一起在 `tick % 5` 采样进 `volumeMuted`，绘制只读这两个缓存值，不再每帧调一次 COM；③`DrawVolume` 的静音只看 `volumeMuted`，音量 0% 画"只有喇叭、没有波纹"，不再画叉——0% 不是静音。`volumeMuted` 也进了重绘 key，单点静音键会立刻反映到图标。

验证：`PostMessage` 连点顶栏声音键 6 次（每次 450 ms，面板反复开合），图标一直是"喇叭 + 两条波纹"，没有再出现静音叉。编译 0 错误 0 警告。

## 1.9.22 — 2026-12-14

全屏时顶栏不再"有时闪一下"。

日志里能看到成串的 `FS on` → 2~4 秒后 `FS off (fullscreen window gone)`（21:33、21:34、21:35、21:42 各一轮）。原因是 `Fullscreen.AppAlive()` 只看"可见且未最小化"，游戏在启动器→游戏本体、加载画面、窗口重建这些瞬间会把窗口藏起来一拍，第一次采样就判"全屏应用没了" → `Release` → 游戏模式关 → 顶栏、Dock、任务栏全部回来，半秒后游戏窗口重现又全部收起。玩家看到的就是顶栏闪一下、任务栏冒出来。

改法：①新增 `HandoverOver()`，窗口被销毁立即释放，但"窗口还在、只是暂时隐藏/最小化"给 6 秒宽限（`GoneGraceMs`），加载画面和切换场景不再算退出全屏；`Update()` 的三条释放路径（自身窗口获焦、全屏判据不再成立、仍活跃但前台变了）和 `VerifyStillActive()` 全部改走它。②隐藏/最小化但仍在宽限期内的样本只挂住、不启动 20 秒的 `GraceMs` 长宽限，避免"最小化一次、shell 停摆 20 秒"。③`TopBar.Suspend()` 先 `CloseMenu()` + `ClosePanel()` 再 `Hide()`：原来只隐藏窗口，游戏全屏前一秒点开的面板是 TopMost，timer 已停没人关它，会一直浮在游戏画面上。

验证：进游戏模式后顶栏窗口 `0,0,3840x36 visible=False`，退出后回到 `visible=True`。编译 0 错误 0 警告。

## 1.9.21 — 2026-12-13

「整理桌面」后图标整块现在真的落在屏幕中央。

根因两处，都在"算可用宽度"这一步。`DesktopIcons.ArrangeNow` 拿"卡片右边 → 屏幕右边"这段的中线当网格中心，而 `WidgetBoard.DesktopIconSpan` 报出来的左边界是 1251（卡片实际右边缘只有 603）——`card.Rect.Right × unit` 在"组件大小"不是 100% 时把边界放大了一倍多，9 列图标于是被推到 center=2545，屏幕上明显偏右。

现在：①`DesktopIconSpan` 直接用卡片窗口的真实屏幕矩形 `WidgetCardWindow.Bounds` 算避让边界——只有真在右半区的收纳卡才收缩右边界、只有左侧卡片的右边才抬左边界，窗口尚未建好时才退回旧的 `card.Rect × unit`；②网格改以整张工作区居中（`work.Left + work.Width/2`），仅当最左列会压到左侧卡片时才整体右移，最右列越界时再整体左收，最后一行按同一网格中心对齐。

实测（3840×2160，61 个图标）：`span=0,3840 center=1920`（旧 `1251,3840` / `2545`）；读回桌面图标真实坐标 `x=[1375..2271]`，网格中心 1880 对屏幕中心 1920，左右留白差 81 px（不到屏宽 1%）；四张卡右边缘 603 与首列 1375 之间仍留 772 px，不会压卡。

主程序 1,506,816 bytes，编译 0 错误 0 警告。

## 1.9.20 — 2026-12-13

「常用文档」不再按组截断，桌面上有什么就列什么。

1.9.18 为了压住卡片高度，给每组加了"只留最新 2 个 + 组头写显示最新 2"的帽子。实际用起来是"文件明明在桌面上，卡片里却只有一个"，所以这顶帽子拿掉：`MaxPerGroup` 与截断循环删除，`Get`/`Count`/`TotalOf` 三者重新一致，组头的"显示最新 N"文案一并去掉。

高度仍由 `PlanShelf` 按内容算，卡片自己长高（"工作收纳框"随之下移），所以全显示也不会和下面的卡叠在一起。实测桌面 5 个文件（xlsx、2 个 dwg、docx、zip）：`文档 4 个` + `压缩包 1 个` 全部列出，卡高 314，与下方卡片仍有 43 px 间隙。

主程序 1,506,304 bytes，编译 0 错误 0 警告。

## 1.9.19 — 2026-12-13

钉住之后解不开了：点图钉没反应，点「常用文档」里的文件也打不开。

**根因**：1.9.18 在 `OnMouseDown` 里用 `if (Config.Pinned) return;` 拦住拖动，但鼠标松开那条路开头就是 `if (!dragging) return;` —— 既然按下时没有置 `dragging`，松开时整段动作派发（包括 `PinBase` 的解钉、`ShelfItemBase` 的打开文件）全被跳过。锁定变成了单向阀。

**改法**：钉住的卡按"只点不拖"处理。

- `OnMouseDown`：钉住时记下 `tapOnly = true` 与按下的点，仍然不启动拖动、不启动缩放、不启动收纳重排。
- `OnMouseUp`：`tapOnly` 分支排在 `if (!dragging) return;` 之前，指针位移 ≤6 px 才算一次点击，然后正常派发动作 —— 点钉解锁、点文件打开都回来了；拖出去再松手不会误触。
- 右下角缩放光标同步修：钉住的卡不再显示那双斜箭头，之前它会亮起来但拖不动。

**验证（真实点击，不是推演）**：`PostMessage` 连点时钟卡图钉两次，配置 `card-pin-clock` 走 `1 → 0 → 1`，双向可切；随后把日历 / 常用文档 / 工作收纳框三张卡也点回未固定，四条 `card-pin-*` 现在全 0。主程序 1,506,304 bytes，编译 0 错误 0 警告。

## 1.9.18 — 2026-12-13

小组件角上的控件回到"一枚图钉"，而且这枚图钉真的能锁住卡片。

**之前的三种错**

1. 1.9.14 为了把按钮找回来，往卡片角上塞了"眼睛 + 图钉"两枚图标，并且写成常显（`ShowPins => true`，指针不在卡上时 alpha 140）。桌面静止时两张卡角上一直挂着两个灰色印记。
2. 图钉只是画上去的图标：`WidgetCardWindow.OnMouseDown` 从头到尾没有读过 `Config.Pinned`，点了解锁状态的钉照样能拖、能拉右下角缩放。
3. 时钟和日历因为走 `headerless` 分支，从来没有这两个按钮，四张卡的角落长得不一样。

**改法（源码直改，删掉的东西没有留壳）**

- `DrawCardButtons` 只剩图钉：指针在卡上（`pointerInside`）才画，离开即消失，静止的卡片就是一张干净的画。
- 图钉缩小：图标 14×16（原 22×24），命中区 24×24（原 30×30），位置贴右上角 6px 内边距。
- 四张卡（时钟 / 日历 / 常用文档 / 工作收纳框）统一画这枚钉，不再按 `headerless` 分叉。
- `OnMouseDown` 左键分支开头加 `if (Config.Pinned(def.Id)) return;`：钉住后不启动拖动、不启动右下角缩放、不启动收纳条目重排。钉本身走 mouse-up 的 `PinBase` 分支，所以**点钉仍然能解锁**，右键菜单和点开文件也照旧。
- 眼睛整个删除：`DrawEye` 方法、`WidgetBoard.HideBase` 常量、`WidgetBoard.Input` 里的隐藏分支、`actionHits` 里的眼睛条目，一处不留（全仓 `HideBase|DrawEye|ShowPins` 搜索为 0 命中）。
- 默认值同步：`Config.Reset()` 里的 `SetPinned(id, true)` 改为 `false`，安装器首装模板四行 `card-pin-*=0`。否则"钉住=锁定"上线当天，四张卡会被出厂默认值直接锁死。

**配置迁移**：用户现网 `widgets.txt` 里 `card-pin-clock/calendar/shelf-work` 原本是 1（旧版这三位没有实际作用），升级时一并置 0，否则表现为"卡片突然拖不动"。改动前备份 `scratch\backup-1.9.18-pre-widgets.txt`。

**「常用文档」看清整张桌面**

- 以前扩展名不在 文档/图片/压缩包 三张表里的文件（.dwg 图纸、.psd、.mp4…）在扫描时被直接 `continue` 丢掉，桌面上摆着也看不见。现在桌面根目录上任何非快捷方式文件都会进组，图纸落到「文档」。
- 桌面根目录 `.lnk` / `.url` / `desktop.ini` / Office 锁文件 `~$*` 仍然排除，它们不是"文件内容"。
- **只看桌面这一层，不进子文件夹**：一个素材包（40 张图）或一个源码目录（142 个 .cs）不属于"桌面上摆着的东西"，塞进卡片只会把卡撑到下一张卡身上（实测过：1053 px 高，压住「工作收纳框」）。
- 每组只列最新的 2 个，组头报真实总数并注明「显示最新 2」，卡片高度因此稳定在 375，四张卡不再互相遮挡。

**验证**：4K 实机启动后指针移入/移出卡片截图对比（钉出现/消失）、钉住后拖拽与右下角拉伸无位移、点钉解锁后恢复可拖；「常用文档」实测列出 `文档 4 个 · 显示最新 2`（含 .dwg）+ `压缩包 1 个`，卡高 375，与下方卡片无重叠；主程序 1,506,304 bytes，编译 0 错误 0 警告。

## 1.9.17 — 2026-12-13

控制中心的「桌面收纳」和「小组件」重新变成两个互不相干的开关。

**根因**：`WidgetCfg` 里的「小组件」一直是个**总闸**（`board-off` → `board.Hide()`），而「桌面收纳」在打开时为了让两张卡能被看见，必须先把总闸放开（`SetBoardOff(false)` + `board.Show()`）。板子一回来，所有还标着 visible 的卡就一起回来了——时钟和日历跟着冒出来，「小组件」那盏灯也顺带点亮。灯的显示同样是连着的：`ShelfVisible` 写成 `!IsOn ? false : ShelfOn`，总闸一关，收纳灯就跟着灭。用户看到的就是"点桌面收纳，小组件也被打开了"。

**改法**：把「小组件」从一个"板子总闸"降级成"时钟 + 日历"这一组卡片的开关，两个开关各自编辑不相交的卡片集合，谁也不碰谁：

- `WidgetCfg.IsOn` = 时钟或日历是否在可见集里；`Toggle()` 只增删 `clock` / `calendar`。不再写 `board-off`，也不再 `board.Hide()`。
- `WidgetCfg.ShelfVisible` 直接等于 `ShelfOn`（两张收纳卡自己在不在），不再被总闸压成灭。
- `ToggleShelf()` 只增删 `shelf-work` / `shelf-docs`，不再调用 `SetBoardOff(false)`。
- 新增 `WidgetCfg.AnyVisible`：只要还有任何一张卡要显示，板子就 `Show()` + `Reposition()`，两张开关都能立刻生效。
- `board-off` 这个键整个退役：`Config.BoardOff` / `SetBoardOff` 删除，`Reset()` 不再写、`Save()` 的固定键表里去掉、安装器首装模板去掉。老 `widgets.txt` 里遗留的那一行不再被读取，也不影响任何行为。
- 启动、定时刷新、退出游戏模式三处的"板子要不要显示"从 `IsOn` 改为 `AnyVisible`，否则只开收纳卡的桌面在退出游戏模式后会空着。
- 设置页那行 `桌面小组件` 更名为 `时钟与日历`，避免名字还停在旧语义上。

**验证（离屏渲染三种可见组合，不是推演）**

| 可见集合 | 「桌面收纳」灯 | 「小组件」灯 |
|---|---|---|
| clock, calendar（只有时钟日历） | 灭 | **亮** |
| shelf-work, shelf-docs（只有收纳卡） | **亮** | 灭 |
| 四张全开 | 亮 | 亮 |

两盏灯只反映自己那组卡片，点任意一个都不会改变另一个的卡片集合与灯。启动后配置与操作前逐行一致（`visible`、`shelf-stash`、四张卡的 `card-pos-*` / `card-size-*` 全部未变）。

主程序 1,506,816 bytes，编译 0 错误 0 警告。

## 1.9.16 — 2026-12-13

程序坞越用越卡的根因：一个被误释放的字体对象，加上游戏模式在 UI 线程同步排图标。

**症状与定位**：用户反馈"程序坞又变卡了"。实测进程 CPU 从干净的 8%（单核）爬到 28%，线程 34 → 46、句柄 1053 → 1304，且每次切换分辨率后更明显。日志每屏都在刷 `System.ArgumentException: 参数无效`，栈顶是 `Graphics.MeasureString` → `DockForm.DrawDockTip` → `DrawDock` → `Step()`（dock 的刷新 Timer），也就是**每秒几十次重绘成功走到抛异常**，异常栈写进日志再形成持续 I/O。

**根因**：`Typography.Text()` 返回的是全局字体缓存里的**共享 Font 实例**（缓存按 family|size|weight 复用同一个对象，注释里也写明"must never be disposed"）。但 `VineDockMain.UpdateScale` 在跟随 DPI 重建标签字体时写成：

```
Font old = labelFont;
labelFont = Typography.Text(9.5f * Sc, Weight.Medium);
if (old != null) old.Dispose();   // ← 释放的是缓存里的那个对象
```

切到 2K（150% → 100%）时这一行把缓存里 1.5 倍那份 Font 释放掉，缓存却继续持有并分发它；切回 4K 时 `Typography.Text(9.5f * 1.5f)` 原样返回这个已失效的 Font，于是 `MeasureString` 每次抛"参数无效"，直到重启为止。这也解释了为什么"平时还行、切换过分辨率/换过屏之后越来越卡"。

- `UpdateScale` 不再释放旧字体：缓存自己管理生命周期，这里只换引用。
- `Typography` 的缓存读取加了一层自愈：命中时用一次 `Font.GetHeight()` 验证对象还活着，失效就重建并覆盖缓存条目（`Text` / `Pixel` / `PixelWeighted` 三条路径都加）。以后即使别处再误释放，dock 也只会重建一份字体，不会瘫痪。

**第二处卡顿：游戏模式开启时冻结约 2 秒**。`ApplyGameShell` 里的"像 Windows 那样整理图标"在 UI 线程同步跑 63 次跨进程 `LVM_SETITEMPOSITION` 到 Explorer，实测 `UI STALL ~2047 ms`，期间 dock、小组件、灵动岛全部无响应。这段整理本身要等 Explorer 逐条响应，无法变快，但没必要占着 UI 线程：

- 整理动作改投递到线程池执行，UI 线程立即返回。图标最终落点与之前完全一致（`GAME arrange 63 icons, work area 2052 | grid=113x113 rows=18 cols=4`），但不再冻结界面。
- 实测：开游戏模式 `UI STALL` 从 2 条降为 **0 条**，关游戏模式同为 0 条。

**验证数据（1.9.16 实测）**

| 项目 | 修复前 | 修复后 |
|---|---|---|
| 静置 CPU（单核） | 8% → 28%（切换分辨率后） | 7.6%（稳定） |
| 一次 2K↔4K 往返 | 线程 34→53、句柄 1033→1312 | 线程 34→31、句柄 1038→1035 |
| 两轮往返 | — | 线程 31、句柄 1035、CPU 7.6% |
| MeasureString 异常 | 每秒数十条 | **0 条** |
| 开游戏模式 UI STALL | 2 条（约 2.0 s） | **0 条** |
| 关游戏模式 UI STALL | 0 条 | 0 条 |

主程序 1,506,304 bytes，编译 0 错误 0 警告。

## 1.9.15 — 2026-12-13

2K / 1K 上"布局和 4K 不一样"的最后一处漏网：`handUsable` 判定没乘缩放系数，导致小屏每次启动都放弃手摆坐标、退回自适应单列。

**根因**：1.9.14 把 `card-pos-*` / `card-size-*` 定义成 4K 设计像素，渲染时统一乘 `Config.UiScale()`。但启动时的"这些坐标在当前屏幕上放得下吗"这一段（`WidgetBoard.cs`）还在用**原始 4K 坐标**去跟**当前物理工作区**比：2K 下 `pos.X = 1376`、工作区只有 2560 宽，判据 `1376 + 420 > 2560 - 8` 直接成立，于是整个桌面被判定为"手摆布局放不下"，`hand[i]` 全部清零、退回自适应 rails。日志里那行 `WIDGET hand layout does not fit 2560x1368, using adaptive rails` 就是它打的——这正是 2K / 1K 下卡片位置和 4K 对不上的直接原因，也是上一版只验证了"公式对"却没验证"实际走的哪条分支"留下的缺口。

- 判据改成和渲染同一套换算：位置乘 `UiScale()`、尺寸同样乘 `UiScale()`（有保存尺寸时用保存尺寸，没有才退回栅格估算），两边都落到物理像素再比工作区。4K 下 `UiScale()` 是 1.0，行为与旧版逐字相同；2K 下 1376 → 917、420 → 280，判据通过，走等比布局。
- 这条判据的本意（防止用户在大屏摆的坐标被搬到更小的屏上出界）保留：真正出界的坐标仍然会被接住、切成自适应，只是不再把"只是整体缩小"误判成出界。

**实测（不是公式推演，是真切分辨率跑出来的）**

| 项目 | 4K (3840×2160@150%) | 2K (2560×1440@100%) | 比值 |
|---|---|---|---|
| 卡片宽 | 570 | 380 | 0.667 |
| 时钟 | 570×361 @ 33,80 | 380×241 @ 22,53 | ✓ |
| 日历 | 570×420 @ 33,488 | 380×280 @ 22,325 | ✓ |
| 常用文档 | 570×375 @ 33,952 | 380×250 @ 22,635 | ✓ |
| 工作收纳框 | 570×420 @ 33,1376 | 380×280 @ 22,917 | ✓ |
| 底部是否出屏 | 1796 / 2014 | 1197 / 1368 | 均未出屏 |

- 2K 下 `widgets.log` 不再出现 `hand layout does not fit`，四张卡单列、无重叠、文字完整可见，眼睛 + 图钉两个按钮在正常位置。
- 分辨率往返（4K → 2K → 4K）后 `card-pos-*` 四项逐字不变，`widgets.txt` 与往返前完全一致，没有累积漂移。

**游戏模式与性能（本轮实测）**

- 开：优先级 `AboveNormal → Idle`，内存 195 → 170 MB，dock / 小组件 / 灵动岛隐藏、appbar 释放；关：优先级恢复 `AboveNormal`、全部界面回来。
- 游戏模式空闲 CPU：20 秒累计 62 ms，**单核 0.31%**，内存 169 MB —— 游戏时不会和游戏抢 CPU。
- 常规模式空闲 CPU 约单核 9.8%（时钟秒级重绘 + 卡片描边动画，与 1.9.14 相同，未回退）。

主程序 1,505,792 bytes，编译 0 错误 0 警告。

## 1.9.14 — 2026-12-13

桌面的尺寸单位改成"设计像素"，4K 是 1.0，2K / 1K 整体等比缩小；隐藏与固定按钮回到卡片上。

**根因**：`card-pos-*` / `card-size-*` 存的是 4K 桌面上的绝对像素，读回来时只做"出屏就夹回"和"换屏去重叠"，从来没有按分辨率缩放。所以在 2K / 1K 上，570×420 的卡还是 570×420，而屏幕只剩 2560 宽、1376 的 y 已经接近屏底——四张卡被夹到同一片区域，就叠在一起了（图一里「工作收纳框」压住「常用文档」就是这个）。另外收纳框的宽度原本按"卡当前画出来多宽"去数字节列，2K 下会少算一列，宽高都跟着变，布局自然对不上 4K。

- 新增 `Config.UiScale()`：`min(工作区宽 / 3840, 工作区高 / 2014)`，4K 上是 1.0。所有卡片尺寸与位置都乘它：2K 是 0.667，1080p 是 0.5。
- `card-pos-*` / `card-size-*` 现在明确是**设计像素**（4K 画布），`WidgetBoard.Render` 读的时候乘 `UiScale()`，拖拽和缩放写回时用 `Config.StorePosition` / `Config.StoreSize` 除回去。所以在一台机器上摆好的布局，换到任何分辨率都是同一张图按比例缩放，不会漂、不会越拖越偏。
- 收纳框的列数与高度改在**设计空间**里决定（先把尺寸还原成 4K 像素再判断列数），算完再乘 `UiScale()`。原来拿 2K 下变窄的卡去判断，会少一列，宽高跟着跳。
- 卡片内容本来就是整块缩放（`k = min(卡宽/设计宽, 卡高/设计高)`，标题、字号、行距同一个系数），所以卡缩到 0.5 时文字跟着缩，不用另外改；但收纳框分支原来只认 `lastFit`、忽略卡自身的宽高比，2K 下会把 340 px 宽的内容画进 285 px 的卡里、右边一列被裁掉。现在取 `min(卡比例, lastFit)`。
- 卡片缩放的最小/最大边界（`MinCardW/H`、`MaxCardW/H`）也乘了 `UiScale()`，否则 1080p 下 300 的最小宽度会把等比缩小顶回去。

**隐藏 / 固定按钮回到卡片上**：这两个按钮之前只剩右键菜单，所以看着像"没了"。

- 带标题行的卡片（工作收纳框、常用文档）右上角重新画两个按钮：左边眼睛＝隐藏这张卡片，右边图钉＝固定/取消固定。指针不在卡上时是 140/255 透明度，移上去变实；点击命中区 30×30。
- 眼睛是新画法（两道镜像贝塞尔弧 + 瞳孔），和旁边的图钉同一线条粗细；隐藏走 `Config.SetVisible(id, false)`，和右键菜单同一个入口。
- 时钟与日历不画这两个按钮：它们是通栏画法，按钮会压在自己的文字上；这两张继续从右键菜单隐藏。

**多分辨率复核**（四张卡在三种分辨率下的实际矩形，公式与程序一致）：

| 分辨率 | 卡片尺寸 | 位置 y | 底部 | 结果 |
|---|---|---|---|---|
| 3840×2160 @150% | 570×361 / 570×420 / 570×375 / 570×420 | 80 / 488 / 952 / 1376 | 1796 | 与现在桌面完全一致 |
| 2560×1440 @100% | 380×241 / 380×280 / 380×250 / 380×280 | 53 / 325 / 635 / 917 | 1197 | 等比 66.7%，无重叠 |
| 1920×1080 @100% | 285×181 / 285×210 / 285×188 / 285×210 | 40 / 244 / 476 / 688 | 898 | 等比 50%，无重叠 |

主程序 1,505,792 bytes，编译 0 错误 0 警告。

## 1.9.13 — 2026-12-13

这一版把"现在的桌面"定成出厂默认，并把小组件从 3+2 双轨改成单列。

**默认配置＝现在的配置。** 之前「恢复默认」回到的是一套 3 左 2 右的旧布局（时钟/日历在左、两个收纳框在右），主题还是 glass，卡片尺寸是 876×654 那种大号值。现在把实跑配置整份抄成基线：graphite 主题、四张卡（时钟 570×361、日历 570×420、常用文档 570×375、工作收纳 570×420）、全部钉住、x=33 单列往下排。写入点三处，语义统一：
- `Config.Reset()` 重写：不再写已废弃的 `actions-4-rows`，改为写入完整基线；`board-off=1`、`independent-cards=1`、`free-layout=1` 一并落盘。
- 安装器首装模板 `DefaultWidgetsTxt` 同步：删掉 `actions` 的 visible/order/layout/pos/size 五项，位置从原来"两个收纳框贴在右边 3070/3059"改成左侧单列，主题改 graphite。
- 设置页「恢复默认大小」「重置布局」两个按钮改调 `Config.RestoreBaseline(sizes, positions)`，不再把尺寸/位置清空交给旧的网格算法去猜；菜单里的「恢复默认位置/大小」保持原样，仍是清空单词条。

**默认基线会跟着屏幕走，但不再重叠。** 基线是在 3840×2014 上量的。换到小屏时先按 `min(宽比, 高比)` 缩放，再**用每张卡的真实高度顺序往下堆**——旧写法直接把 y 坐标乘系数，一旦卡片被最小尺寸顶住（高度钳到 280），下一张的 y 还按缩放后的值给，两张就叠在一起了。现在堆叠累加，工作区装不下时再统一缩一次。

**小组件改单列，3+2 相关代码全删。** `WidgetBoard.Rebuild` 原来把 shelf 卡塞进右轨，左轨超过 3 张就往右轨搬，还带「两轨放不下就折叠成一轨」和「把左轨尾部卡挪到右轨」两段搜索。这三段全部删除，四条卡一律进左轨，按自身高度依次往下排；放不下时只做一个动作：整体等比缩小（下限 0.22）。删掉的内容：`KeepScale` 常量、`while (leftRail.Count > 3)` 两处、`FitOf`/`FitForRails` 两轨测量、`WIDGET folded` 与 `WIDGET rebalanced` 两条日志分支、右轨摆放循环、`leftW`/`rightMinX` 两个只为右轨服务的变量，`rightRail` 列表整体移除。

**顺带修掉一个真实的分辨率缺陷。** `DesktopIconSpan` 用来告诉"整理桌面"图标可以占哪一段横向空间，原来只要遇到 shelf 卡就把右边界压到该卡的左边。单列之后四张卡都在左侧，于是右边界被压到 x≈33，图标区宽度接近 0——表现就是所有图标挤在第一列。现在只有 shelf 卡真的位于屏幕右半区时才收缩右边界。

**分辨率适配复核结论**（逐项看过，未失效的不动）：
- dock：`Sc = Dpi.Of(区域)`，`Px(v) = v * Sc`，标签与计数字体也乘 `Sc`；`docksize.txt` 存的是逻辑值（28–88），跨 DPI 视觉大小一致。有效。
- 桌面板：`unit = scale × DpiScale`，逻辑画布 = 工作区 / unit，所有 Rect→像素的换算共用这一个因子。有效。
- 卡片尺寸：存的是 100% DPI 下的物理像素，应用时只乘「组件大小」滑杆、不再乘 DPI（1.6.x 修过的双重放大）。代价是同一块屏把缩放从 150% 调到 100% 时卡片物理尺寸不变、视觉相对变小；这是已知取舍，未改，改它会让现有卡片突变。
- 卡片位置：存物理像素，换分辨率/DPI 时先判断是否出界，出界才丢弃手放坐标回到自动布局；出界但仍在屏内的会在同一次里做去重叠并写回。有效。
- 桌面图标网格：1.9.12 起只读 `SM_CXICONSPACING/SM_CYICONSPACING`（本身随 DPI），不再二次换算，实测 150% 下 113×113。有效。
- 整理图标的间距上限/下限按可用宽度动态收，`48` 是物理像素下限，150% 下等于 32 逻辑像素，偏紧但只在极窄区间触发。

主程序 1,504,256 bytes，编译 0 错误 0 警告。

## 1.9.12 — 2026-12-13

桌面图标整理后"中间空一个图标"的宽度，根因在间距的取法，不在排版本身。

- 之前整理桌面时，网格步长是**从图标当前坐标反推**的（`StepOf`：统计现有坐标里最常见的差值）。桌面一旦被排稀，下一次就按更稀的间距排，越排越散，最后每两列之间空出一整个图标位。
- 现在只认系统网格：`GetSystemMetrics(SM_CXICONSPACING / SM_CYICONSPACING)`，这两个值本身已经跟随显示器 DPI（100% 下 75 px，150% 下 112 px），所以直接使用。
- 同时删掉了一次多余的 DPI 换算。旧代码把 `SPI_ICONHORIZONTALSPACING` 读到的值再乘一遍 `dpi / 96`，150% 缩放下等于把间距放大成两倍多——这是"间距变得特别大"的另一半原因。
- 日常「整理桌面」的 112 px 硬下限一并去掉，改为跟随系统网格；实测本机 150% 缩放：`spacing=113x113`，63 个图标排成 9 列 × 7 行，列与列之间没有空格子。
- 主程序 1,506,304 bytes，编译 0 错误 0 警告。

## 1.9.11 — 2026-12-13

纯结构重构，一行逻辑都没改：把两个巨型类按职责拆成分部文件，编译产物与 1.9.10 字节级一致（1,506,816 bytes），改完之后改代码不用再在七千行里翻。

- `VineDockMain.cs` 里的 `DockForm`（5,999 行）拆成 1 个主文件 + 6 个分部：主文件 1,700 行（字段、尺寸、构造、热键、窗口生命周期），`DockForm.Draw.cs` 758 行（重绘、图标、提示条、游戏模式切换），`DockForm.Items.cs` 920 行（拖拽、条目重建、扫描匹配），`DockForm.Windows.cs` 852 行（窗口预览、系统条、电源菜单），`DockForm.Input.cs` 1,038 行（配置、固定区管理、鼠标、右键菜单、拖放），`DockForm.Icons.cs` 645 行（图标缓存与位图生成），`DockForm.AppRun.cs` 1,104 行（运行中应用枚举、关闭、UWP 处理）。
- `VineWidget/WidgetBoard.cs`（3,034 行）拆成 1 个主文件 + 4 个分部：主文件 874 行（字段、构造、Rebuild、布局），`WidgetBoard.Render.cs` 475 行（渲染入口、卡片窗口同步），`WidgetBoard.Cards.cs` 630 行（卡片外壳、翻页时钟、日历），`WidgetBoard.Shelf.cs` 435 行（收纳框规划与绘制），`WidgetBoard.Input.cs` 620 行（命中测试、拖放、动作、快照）。
- 拆分方式：按成员边界整段平移，类声明加 `partial`，每个新文件补齐同样的 `using` 与命名空间；没有移动、重命名任何方法，也没有调整调用顺序。
- 验证：`csc exit 0`、0 错误 0 警告，exe 字节数与 1.9.10 完全相同；启动后 dock 帧、设置页 4 项、游戏模式 `GAME on/off` 均与上一版一致。

## 1.9.10 — 2026-12-13

这一版只做减法：桌面上看不见的功能，从代码里整块拿掉，不留开关、不留占位、不留兼容层。

- 删除旧控制中心面板 `VineWidget/ControlCenter.cs`（781 行，含 `Hot` 与 `ControlCenter : LayeredForm`）。它从 1.3.96 起就不再显示，却还挂着三处调用：`Program` 的 `--control-shot`、托盘的"打开控制中心/设置"、`VineWidgetApp.ShotControl` 以及 `--vw-control-shot` 命令。四处一起清掉，托盘改为直接切桌面板。
- 删除天气 / 未来天气 / 系统监控 / 网络 / 倒计时 / 通用卡这六类的全部实现：`WeatherService.cs`（580 行）、`GenericWidgets.cs`（706 行，含 `RecycleInfo`/`VolumeInfo`）、`WidgetBoard` 里五个绘制方法（`DrawWeather` 103 行、`DrawForecast` 83 行、`DrawSystem` 32 行、`DrawNetwork` 19 行、`DrawCountdown` 17 行）与它们专用的 `DrawStatRow`/`DrawTransferRow`/`DrawStatRow`/`DrawMiniWeather`/`DrawSpark`/`DrawMetric`/`DrawRate`。`WidgetKind` 枚举同步收窄到 `Clock/Calendar/ShelfWork/ShelfDocs` 四项。
- 删除 5 个已经没人调用的时钟画法（数字/极简/表盘/光环/时辰，共 304 行）。时钟从 1.4.89 起就只有翻页一种，其余画法一直躺着。同时删掉"强制写回 `clock-style=flip`、`clock-24h=1`"的那层兼容补丁与 `ClockStyle/Clock24/ClockZone` 三个恒定属性 —— 现在翻页、24 小时、本地时区直接写在绘制代码里。
- 删除 `TahoeTheme.cs`（零引用）、`Updater.cs`（14 行，只有同名字符串被用到）、`DisplayTint` 之外的暖色残留入口。`Metrics` 采样收窄到系统条真正要画的三项（内存占用、上行、下行），CPU / 磁盘 / 历史数组一并移除，采样开销随之下降。
- 第二波：全仓扫出 26 个零调用的私有方法并删除，共约 520 行 —— 设置页的 `CycleRow`/`RestartRow`/`DoBackup`/`DoRestore`、灵动岛的 `NearCollapsed`/`AddNotch`/`DrawShadow`/`TextRight`/`CurrentLyricDrawText`/`DrawVolumeBars`、dock 的 `SnapshotName`/`KillPid`/`DrawDockSummary`/`AutoHideAway`/`OverTrash`/`IsPhantom`/`AlivePid`、`Config` 的 `IsVisible`/`VisiblePrev`/`SetCorner`、组件设置页的 `HomeSettingSegments`/`DrawThemePage`/`DrawSettingsPage`、`TopBar.ToggleNowPlaying`、`SystemInfo.NativeBatteryRate`、`MirrorForm.FeatureRow`、卸载器的 `SetTaskbarState`。这些方法没有任何调用点，删掉后行为零变化；顺手清掉因此变成孤儿的字段 `revealed`。
- 保留并验证：根目录 `ControlCenter.cs`（亮度/夜间/静音工具集，被显示面板与专注模式使用）、`DisplayTint`（亮度调光层，控制中心「显示器」滑杆在用，不是废弃的暖色遮罩）、`AirDropProbe`、`WindowThemeTest`、`LocalSendTest`、窗口预览、dock 系统条、游戏模式 —— 全部原样未动。
- 主程序 1,506,816 bytes（比 1.9.9 小 78,848 bytes，约 5%），编译 0 错误 0 警告。回归实测：dock 帧正常（系统条 47% 内存 + 上下行实时变化）、设置页仍是 4 项、游戏模式 `GAME on → shell off → GAME off → shell on` 成对、控制中心三块齐全。

## 1.9.9 — 2026-12-13

上一版只把开关的"表"分开了，"里"根本没接上：`board-off` 这个值写进配置以后，全工程没有任何一处拿它去隐藏窗口。点「小组件」，配置变了、图块变色了，桌面上的卡片一动不动 —— 所以你会觉得开关是坏的。

- 现在总开关真的收起/放下桌面板：关的时候 `board.Hide()`，板子可见性一变，挂在它上面的所有卡片窗口随之隐藏；开的时候先 `Show()` 再重排，卡片按当前可见集合重建。
- 「桌面收纳」同理，它不再只是改集合：关掉两张时板子原地不动、只移除这两张卡；打开时若板子被总闸关着，会先把板子放出来再显示卡片。
- 探针实测：`vis/off=False → Toggle → hid/off=True → Toggle → vis/off=False`，板子窗口的 Visible 与配置值现在始终一致。
- 主程序 1,585,664 bytes，编译 0 错误 0 警告，空闲工作集 195 MB / 35 线程。

## 1.9.8 — 2026-12-13

两个开关各管各的，dock 上的点也诚实了。

- 之前「桌面收纳」和「小组件」是同一个开关：两个都翻 `board-off`，所以点一个另一个跟着变，看着像"开关失灵"。现在拆开：「桌面收纳」只管常用文件 / 工作收纳框这两张卡，「小组件」只管桌面板显不显示，互不改写对方。
- 「桌面收纳」会记住关之前是哪几张在显示（新增 `shelf-stash`），再点开就恢复原样 —— 你单独在设置里藏起来的那张不会被顺手放出来。开关显示的是"屏幕上到底看不看得见"：总闸关着时它也是关的，点它会连同桌面板一起打开，不会出现"点了没反应"。
- 总开关去掉了"空集合就补种默认卡片"的兜底。这个兜底正是"点小组件开关，桌面收纳又冒出来"的原因：关到一张不剩时再打开，四张默认卡被整份塞回去。
- dock 图标的运行点改成只认真实可见的窗口：指向 VineDock 自己的两个快捷方式（设置、Airplay 镜像）不再因为"我们的进程正在跑"而亮假点。Windows 11 自带的 shell 表面（小组件面板、搜索、输入浮层）也从 dock 扫描里排除了，不会再冒出一个网格图标挂着消不掉的点。
- 主程序 1,585,664 bytes，编译 0 错误 0 警告。探针实测：`shelfOff=calendar,clock` → `shelfOn=calendar,clock,shelf-docs,shelf-work`（visible 未被总闸改写）；`masterOff/masterOn` 两次切换后 visible 一直不变。

## 1.9.7 — 2026-12-13

1.9.6 删过头了，这一版把该留的还回去，把该走的送走。

- 「桌面收纳」图块回到控制中心：台前调度 + 桌面收纳 + 镜像重新是一行三块，位置和尺寸跟以前一样。点它只切"桌面板显不显示"（`board-off`），不再去改每张卡片的可见标记 —— 所以另一张不会因为点几下就复活，1.9.6 修掉的那个毛病不会回来。
- 设置页「我的组件」里那行没有中文名、只剩 `actions` 的裸条目消失。原因是面板自己硬编码了一份卡片名单，卡片定义删了名单没跟着删；现在名单只留真实存在的四项：时钟、日历、工作收纳框、常用文档。
- 配置里 `actions` 的残渣一次清完：`order` / `layout` 里的这一项去掉，`card-pos-actions` / `card-size-actions` / `card-pin-actions` / `card-park-actions` / `actions-4-rows` 这些键整条删除（不是留空）。同时把 `actions-4-rows` 从"每次保存都要写一行"的固定键表里摘掉，`board-off` 补进固定键表 —— 否则总开关的状态存不下来。
- 主程序 1,584,640 bytes，编译 0 错误 0 警告；空闲工作集 164 MB、53 线程。游戏模式那段逻辑本轮一行未碰。

## 1.9.6 — 2026-12-13

"点几次两张卡片一起冒出来"修掉了，顺手把桌面组件的旧账清干净。

- 病根：小组件总开关借用了「可见集合」本身。关的时候把集合清空，开的时候再把上一次的集合整份恢复，于是你手动藏起来的那张卡片也跟着回来。现在总开关只管"桌面板显不显示"（`board-off`），每张卡片自己的可见标记原地不动。实测：只留工作收纳框 → 开关两次 → 仍然只有工作收纳框，另一张没有出现。
- 控制中心那个蓝色「桌面收纳」图块删掉（它一个开关同时翻转常用文件与工作收纳框，是另一半病根），`ShelfPanel.ToggleWidgets` 一并移除。
- 固定区那个网格小图标删掉：它其实是配置里一行 `[widgets]`，被解析器当成普通条目渲染成了图标，点它就是那个会复活卡片的总开关。现在启动时自动把这行从配置里清掉，三个真实快捷方式（VineDock 设置 / 设置 / Airplay 镜像）留在原处。
- 桌面「系统操作」卡片彻底退役：目录项、绘制方法、尺寸计算、图标映射、设置面板那一行、24 处 `WidgetKind.Actions` 特判全部删除，功能只留在 dock 系统条。常用文件、工作收纳框、时钟、日历不受影响。
- 顺手清死代码：`TimerFieldText`、`TimerButtonText`、`ActionsRequiredWidth/Height`、`ToolDial/ToolBtn` 常量、`actions-4-rows` 迁移、`actions` 的默认排布与种子尺寸。
- 实测：空闲 CPU 0.3%（24 核），工作集 186 MB，编译 0 错误 0 警告，主程序 1,584,128 bytes。

## 1.9.5 — 2026-12-13

设置完不再把电源菜单弹回来。

- 之前点「倒计时 5 分钟」或「30 分钟后关机」，承认之后菜单会自己关掉、150 ms 后又在原位重开一次，用来把那行换成「取消定时关机 00:29:58」。看着像"点了两次"，很烦。
- 现在点完直接收起菜单，不再重建重开；状态交给菜单栏时钟左边那枚蓝底胶囊（右侧 × 取消）和 dock 上方那句 2.6 秒回执。倒计时和定时关机改的是同一处逻辑，一起生效。
- 主程序 1,587,200 bytes，编译 0 错误 0 警告。

## 1.9.4 — 2026-12-13

修掉「定时关机 / 倒计时」子菜单点了没反应。

- 根因在"点菜单外就关菜单"那个低级鼠标钩子：它只认主菜单那一块矩形。子菜单是独立的弹层窗口，点「30 分钟后关机」「5 分钟」时，按下鼠标的那一瞬被判定为"点在菜单外"，菜单先被关掉，菜单项里的代码一次都没跑到（日志里因此没有任何 `Shutdown scheduled` 记录）。现在改成按整棵菜单树判断——主菜单加上所有可见的子菜单，只有落在它们之外才关。
- 顺手清掉一条历史残留的关机时间（配置里存着次日 03:46，系统里其实没有这个计划），否则顶栏会一直挂着一枚假的「定时关机」胶囊。
- 主程序 1,587,712 bytes，编译 0 错误 0 警告。

## 1.9.3 — 2026-12-13

倒计时 / 定时关机的状态做成菜单栏上醒目的常驻胶囊。

- 之前是一圈很淡的白描边，混在深色菜单栏里几乎看不见。现在是实底蓝色胶囊（高 24 px、圆角 12），白字不变，位置仍在时钟左边，只要它还在跑就一直挂着，直到走完或点 × 取消。
- 倒计时最后一分钟胶囊转成橙色，走完前有个"快到了"的视觉提醒；定时关机剩不到两分钟同样转橙。
- dock 上方那句「倒计时 04:59 已开始」「定时关机 00:29:58 已设置」保留，只作 2.6 秒的操作回执，不等于状态本身；状态看胶囊。
- 主程序 1,587,712 bytes，编译 0 错误 0 警告。

## 1.9.2 — 2026-12-13

倒计时和定时关机不再只有菜单栏那一条细缝里的回执：dock 上方直接报一句，胶囊也挪到时钟旁边。

- 位置：菜单栏上的胶囊从「处理器」左侧（最内侧，容易被忽略、被全屏窗口挡住）搬到**时钟左边**，就在时间旁边最显眼的位置。
- 一个真 bug：1.9.0/1.9.1 想让它每拍刷新用的是 `Invalidate()`，但 dock 的画面不是走 WM_PAINT、而是自己 `Redraw()` 到 layered 表面，`Invalidate()` 等于什么也没做 —— 所以环和网速其实一直是停的。现在改成 `Redraw()`，读数真的会动。
- 点完预设或输完时间，dock 上方立刻弹一句「倒计时 04:59 已开始」/「定时关机 00:29:58 已设置」，2.6 秒自己收掉。这样即使你正在全屏看视频、菜单栏被盖住，也能确认它已经在跑。
- 清理内存的结果也走同一条：点环 → 「正在清理…」→「已释放 xxx MB」，居中显示在 dock 上方，不再是挤在条左边的小气泡。
- 主程序 1,587,712 bytes，编译 0 错误 0 警告。

## 1.9.1 — 2026-12-13

系统条这五个按钮有了名字，点内存环也能看见结果。

- 起因：1.9.0 为了不让它放大，把整条从 hover 判定里摘了出去，连带名称气泡一起没了 —— 鼠标停在相机上什么也不显示，自然不知道那是什么。
- 现在 hover 照常记录，只是不放大：环上出「清理内存」，四个按钮分别是「截图 / 录像 / 整理桌面 / 游戏模式」；录像中显示「停止录像」、整理中显示「正在整理…」、游戏模式开着显示「关闭游戏模式」。气泡沿用 dock 原有的名称条（同一个胶囊、同一支小箭头、同一字号），指向光标下的那个按钮而不是整条。
- 清理内存：点环改成后台清理并在完成后报数 —— 「正在清理…」→「已释放 707 MB」，气泡在原地留 2.6 秒自己收掉，鼠标移开也不影响这句结果。此前清理其实跑起来了（本次实测释放 707 MB），但屏幕上没有任何回执，看起来就像没反应。环的点击范围也从环右 1 px 放宽到 4 px，贴边点不漏。
- 主程序 1,587,712 bytes，编译 0 错误 0 警告。

## 1.9.0 — 2026-12-13

系统条不再跟着鼠标放大（那正是它点不动的原因），倒计时和定时关机的状态搬到了菜单栏。

- 为什么点不动：dock 的悬停放大对每条 item 一视同仁，系统条宽 4.35 个图标位也被拉到 1.75 倍，画出来的位置和它自己的命中框就此错开——鼠标落在看得见的按钮上，点下去什么也不会发生。现在系统条固定 1.0 倍、不参与悬停磁吸；邻居的放大范围也按它的真实宽度算，光标刚进条右侧不会再隔空放大第一个固定图标。
- 点完不再弹跳：这条上没有"启动弹一下"的反馈了，点哪个按钮就只有那个按钮的动作。
- 倒计时 / 定时关机终于有回执：跑起来之后，菜单栏右侧（「处理器」左边）出现一枚胶囊——「倒计时 00:29:57」「定时关机 00:29:58」，秒数实时走，右边一个 × 点了直接取消（倒计时是彻底停掉，不是暂停）。此前选完时长弹层就关掉了，屏幕上没有任何东西说明它已经在跑。
- 为此 `SystemActions` 新增 `StopTimer()`（停止并清零），菜单栏的重绘键也带上了这两个文本，秒数才会真的跳动；关机取消仍走 `CancelShutdown`。
- 电源菜单里那两行照旧：跑起来后变成「停止倒计时 04:59」「取消定时关机 00:29:58」。
- 另加 `@barsnap` 调试钩子（把菜单栏当前帧存成 PNG），屏幕截图抓不到 layered 窗口的内容。
- 主程序 1,586,176 bytes，编译 0 错误 0 警告。

## 1.8.9 — 2026-12-13

系统操作卡片不再浮在桌面上，缩成一条横排条，嵌进 dock 固定区的最左端。

- 形态：原来是 76×307 的竖排卡片（内存球 + 上下行网速 + 4 个图标），现在条高和 dock 图标一致，宽度约 4.35 个图标位，内存环、两行网速、4 个功能图标并排在一行里，不再单独占一块桌面。
- 内容不变：最左是内存环（点环清理内存），右侧两行 ↑/↓ 实时网速，再右依次是截图、录像、整理桌面、游戏模式，点击行为与卡片一致（整理中再点不重入、游戏模式切手动挡、截图/录像走同一条 `ScreenCapture`）。
- 卡片从桌面撤掉：`DefaultVisible` 去掉 `actions`，并加一次性迁移 `actions-moved-to-dock`，老配置升级后自动把 `actions` 从 `visible` 移除，不会新旧各留一份。
- 进 dock 后由 dock 自己采样：`refreshTimer` 每拍 `Metrics.Sample()` 再 `Invalidate`，环与网速持续跳动；卡片时代的定时器随卡片一起消失也不影响读数。
- 右键不弹菜单（这是一条读数 + 快捷按钮，没有可配置项），悬停不出提示，避免和左边固定图标的右键菜单打架。
- 顺带加测试钩子 `@snap`：把 dock 当前帧的 layered 位图保存成 `scratch\dock-snap.png`，不用再靠屏幕截图（常被前台视频挡住）。
- 主程序 1,583,616 bytes，编译 0 错误 0 警告。

## 1.8.8 — 2026-12-13

倒计时和定时关机设完之后，状态当场看得见；两个输入框也统一成时:分:秒。

- 以前点完「5 分钟」菜单直接关掉，屏幕上没有任何东西说"已经在走了"，要再点一次电源按钮才看得到「停止倒计时 04:59」。现在点预设或输入框回车之后，菜单会在原位重建：那一行直接变成「停止倒计时 04:59」，定时关机那一行变成「取消定时关机 00:29:58」，再点一下就取消。重建等旧弹层关完（150 ms）再开，不会闪两次。
- 定时关机的输入框从「30」改成「00:30:00」，和倒计时的「00:05:00」同一种写法，都是 时:分:秒。解析仍接受纯数字分钟（打「30」照样是 30 分钟）、也接受「24:00:00」这种一整天的上限。
- 跟着改的三处回写：定时成功后回填、预设分钟回填、输入框应用后回填，全部用 `FormatDuration` 输出同一种格式；`ShutdownFieldText` 不再用 `int.TryParse` 读输入，改走 `TryParseShutdownValue`，否则 `00:30:00` 会被判成无效、退回到 30 分钟默认值。
- 主程序 1,580,032 bytes，编译 0 错误 0 警告。

## 1.8.7 — 2026-12-13

电源按钮换成图标集里的定稿图。

- 之前是代码里手绘的替身：96 px 画布、线性渐变底、7 px 圆头细环绕一圈加一根竖线。
- 现在直接用 `VineDock图标\VineDock-电源按钮-定稿\128.png`：深灰圆角方块配更粗的电源符号，四角本来就是透明（alpha=0），圆角比例和固定图标的 ApplePlate 一致，所以不会被再套一层白盘。图标以嵌入资源 `PowerDockArt.png` 打进 exe，不依赖外部文件，换机器、换目录都不会丢。
- `PowerDockIcon()` 改成先读嵌入资源，读到就返回一份独立副本（`Bitmap` 会持续引用流，必须 Clone，否则流关闭后图就坏了）；读不到才退回原来的手绘，属于兜底，正常不会再走到。
- 走的是和其他固定图标同一条 `Tile()` 管线：`IsFullTile` 认得出这是满铺圆角方块，直接等比铺满槽位，不裁剪、不加白边。
- 主程序 1,579,008 bytes，编译 0 错误 0 警告。

## 1.8.6 — 2026-12-13

两个子菜单拉齐成同一套样式，悬停提示的字号收到和卡片正文一档。

- 倒计时和定时关机这两个子面板此前各长各的：字号、宽度、行高都不一致。原因是 `ToolStripDropDownMenu` 自己继承了默认字体，加上子项文字的宽度不同，两个面板的 AutoSize 结果就不一样。
- 现在两个子面板都显式取主菜单的字体（思源黑体 10 pt）、共用最小宽度 206 px、同一深色渲染器与背色 `(32,38,48)`、同一内边距 `(0,4,0,4)`，行高因此一致。
- 输入框宽度 150 → 186 px，左右各留 6 px；`00:05:00` 这种长文本不再挤在中间一小条。
- 悬停提示从 10.5 pt 降到 9.5 pt（≈12.5 px），胶囊高度 22 → 20 px，宽度不够时依次降到 8.5 pt、8 pt。提示现在和卡片里的正文标签同一档，不会比「KB/s」的读数还抢眼。
- 主程序 1,568,256 bytes，编译 0 错误 0 警告。

## 1.8.5 — 2026-12-13

倒计时 / 定时关机的子菜单左边那条白边去掉。

- 原因：WinForms 给每个子下拉新建的是 `ToolStripDropDownMenu`，`ShowImageMargin` 和 `ShowCheckMargin` 默认是开的，会按默认浅色表在左边画一条图标/勾选留白。主菜单 1.8.2 起就关了这两个 margin，子菜单是后来才加的，没跟着关——于是主菜单深色、子菜单左边竖着一条白。
- 两个子菜单现在统一：关掉 `ShowImageMargin` 与 `ShowCheckMargin`，背色 `(32,38,48)`、文字色 `(238,242,248)`，Renderer 换成同一个 `PowerMenuRenderer`，内边距 `(0,4,0,4)`。
- 输入框与菜单的间距从 2 px 放到 6 px，关掉留白后它不再贴着左边框；字体也从写死的微软雅黑换成 `Typography.Text(9.5f)`，即和全站一致的思源黑体。
- 主程序 1,568,256 bytes，编译 0 错误 0 警告。

## 1.8.4 — 2026-12-13

卡片里的中文粗体换成真字重，不再让 GDI+ 假加粗。

- 原因：思源黑体（Noto Sans SC）这套字体把各个字重做成独立字体族（Medium、Light、Black、DemiLight、Thin），族里没有 Bold。`FontStyle.Bold` 于是被 GDI+ 合成——笔画被描边加粗一遍，字形发糊、字距被挤，看起来像另一套字体（很接近微软雅黑粗体），和设置页的思源黑体对不上。
- 新增 `Typography.PixelWeighted`：按字重去挑真实字体族，先找 SemiBold、再找 Medium，都没有才退回合成粗体。widget 端配一个 `Typo.Strong(px)`。
- 卡片里 17 处 `Typo.UI(x, FontStyle.Bold)` 全部改成 `Typo.Strong(x)`：日历标题与日期、文件分组名、数值、删除 ×、翻页 ‹ ›、悬停提示「截图 / 录像 / 整理桌面 / 游戏模式」等。字宽仍按原字号测量，提示的自适应降字号逻辑不受影响。
- 等宽数字（`Typo.Mono`，Cascadia Mono）本身有真实 Bold，保持原样。
- 主程序 1,567,744 bytes，编译 0 错误 0 警告。

## 1.8.3 — 2026-12-13

电源菜单收口：点哪儿都关、菜单里的输入直接长在菜单里，另外把提示和配色收干净。

- 电源菜单点菜单外任意位置就关，包括点在顶层的 dock 上、点在小组件卡片上。原来靠 55 ms 轮询判断鼠标键，按下到抬起不到一个轮询周期时会漏掉；现在换成低级鼠标钩子，按下那一刻就收到，不再漏。菜单关闭时钩子立即卸载，不吃系统输入。
- 菜单内部的点击不再被 dock 吞掉：之前菜单开着时按在菜单上，会先命中电源按钮的「再点一次关闭」分支，菜单项点不动。现在按在菜单矩形内一律交给菜单处理。
- 倒计时和定时关机改成菜单里的子菜单，就地输入：点「倒计时」向右展开，第一行是 `00:05:00` 这样的输入框（回车生效、Esc 收起），下面是 5/10/15/25/45/60 分钟常用值；「定时关机」同样，下面是 30/60/120 分钟后关机。两者运行中则退化成一行「停止倒计时 mm:ss」「取消定时关机」。不再弹独立的输入窗口。
- 卡片玻璃球下面那条「点一下清理内存」白色提示条删掉了，它原来压在上下行网速上面。球体本身仍是清理按钮。
- 图标悬停提示不再被截断：先量文字再定字号（10.5 → 9 → 8 pt），宽度上限跟着卡片走，pill 高度 24 → 22。四个图标的文案也缩短成「截图 / 录像·停止录像 / 整理桌面·正在整理 / 游戏模式·关闭游戏」。
- 电源按钮的底色和左边启动台、设置、星盘、显示器统一：渐变从 `(46,55,70)→(19,25,33)` 改成 `(62,70,82)→(38,45,56)`，原来明显偏黑一块。
- 主程序 1,567,232 bytes，编译 0 错误 0 警告。

## 1.8.2 — 2026-12-13

常用功能从卡片搬到 dock 的电源按钮，卡片瘦成四个图标，标签卡片可以贴边自动隐藏。

- dock 电源按钮的菜单扩成 11 项：截图、录像、整理桌面、倒计时、定时关机、游戏模式、睡眠、锁定、重启、关机、退出 VineDock。倒计时和定时关机带着当前状态显示（「停止倒计时 08:30」「取消定时关机」），第一次点贴着按钮弹输入框。
- 电源菜单再点一次按钮就关，点桌面空白处也关。关闭后 320 ms 内不再响应同一次点击——弹层被点击关掉时那次按下也会落在按钮上，没有这个时间窗会立刻又弹出来。
- 电源按钮图标重做：深色圆角方块画满整个画布，和 dock 左侧固定图标同一套底色、圆角和尺寸。之前方块只占 80/96，外面套的白盘露出一圈白边，所以看着像另一个 dock 来的。
- 修掉一个开机即崩的问题：图标缓存的位图被 `Tile()` 收走并释放，第二次重建 dock 时读到已释放对象，`Image.get_Width()` 抛「参数无效」。电源图标现在不缓存。
- 小组件只剩四个图标：截图、录像、桌面图标整理、游戏模式。倒计时和「更多」都撤了——它们已经在 dock 菜单里。卡片高度 347 → 307。录像按钮在录制中会用强调色点亮，和游戏模式、整理中一致。
- 图钉整个去掉：不画、不注册命中区、右键「固定」也不再拦住拖动。配置里历史遗留的 `card-pin-*` 不再影响操作，卡片随时能拖。
- 拖动即保存位置，不再要求先开「自由摆放」；没拖过的卡片仍然留在原来的栏位，不会因为别人被拖动就跟着跳。
- 新增贴边自动隐藏：卡片被拖到屏幕左/右边缘（18 px 内）后，会自己滑到屏幕外只留 10 px 的一条边；鼠标指向条边就是滑回来，移开 520 ms 再滑出去。滑动是 15 ms 一步的缓动，不是瞬移。只有真的被拖到边上的卡片才启用，默认布局的卡片不会突然隐身，重启后保持原来的收起状态。
- 配置持久化补上 `card-park-*`：`Save()` 原来只认固定的几个前缀，贴边标记写进去就被丢掉，导致重启后卡片又整个露出来。
- 主程序 1,564,160 bytes，编译 0 错误 0 警告。

## 1.8.1 — 2026-12-13

「系统操作」从横条换成一列，电源挪到了 dock 上。

- 卡片改成 76×347 的竖排工具柱：顶上一枚 54 px 玻璃球（带渐变、高光和进度环，中间是「36%」这样带百分号的读数），下面两段上下行速度（数值一行、↑/↓ 加单位一行），一条分隔线，再往下五个图标——截图、桌面图标整理、倒计时、游戏模式、更多。
- 圆环本身就是清理按钮：点球体直接清理内存，清理中显示「…」并满环。原来的独立清理按钮去掉了，少占一个位置。
- 电源相关的全部搬出卡片：定时关机、退出桌面从按钮列消失，重启和关机从「更多」里消失。
- dock 的灵动岛右边新增一个电源按钮（深色圆角方块加电源符号），点一下在原位弹出睡眠 / 锁定 / 重启 / 关机 / 退出 VineDock。菜单是自绘的深色渲染器，不是系统白底方块；键盘上下键和回车照样可用。
- 修掉一个会吃掉点击的问题：卡片的固定图钉命中区是右上角 30×30，窄卡片下正好压在内存球上，点球会变成切换固定状态。工具栏这张卡片现在不画图钉。
- 工具栏宽度不再迁就旧配置：以前保存过 340 px 横条的机器，卡片会被强制按 76 px 竖条显示，不会留一块空白。
- 主程序 1,560,576 bytes，编译 0 错误 0 警告。

## 1.8.0 — 2026-12-13

「系统操作」不再是一个要悬停才展开的方案，改成一条常驻工具栏。

- 卡片高度由 420 压到 72：左边一枚 40 px 内存圆环（直接读 `Metrics.RamPercent`，清理中显示「…」并满环变强调色），一条竖分隔线，右边 7 个 34×34 圆角按钮：清理内存、定时关机、桌面图标整理、退出桌面、倒计时、游戏模式、更多。按钮有状态时高亮（强调色淡底 + 描边），悬停出中文提示，提示文案随状态变化（如「取消定时关机」「停止倒计时 12:30」「关闭游戏模式」）。
- 「更多」用原生菜单装走其余五项：截图、录制、重启、关机、计算器。菜单对象挂在字段上，下次打开前先释放旧菜单——在 `Closed` 里释放自己会让 WinForms 关闭流程访问已释放对象并崩进程，这是上一版踩到的坑。
- 定时关机和倒计时在工具栏里没有输入位，所以第一次点会贴着按钮弹出输入框，已经设定过就直接取消或开关。
- 修掉常驻桌面时内存/CPU 恒为 0 的问题：`Metrics.Sample()` 原先只有走截图路径才会被调用，现在定时器每 4 秒采一次，只看需要指标的卡片。
- 卡片是 no-activate 窗口，补上 `WM_MOUSEACTIVATE → MA_NOACTIVATE`，点按钮不会把卡片抢到最前；右下缩放手柄和「留白穿透」判定对工具栏不再生效。
- 主程序 1,555,968 bytes，编译 0 错误 0 警告。

## 1.7.29 — 2026-12-13

鼠标移过去展开不再发涩。

- 上一版判断「留白算不算透明」是逐像素扫整张图（340×420 物理约 40 万个像素），而分层窗口每次鼠标移动都要问一次，等于每帧重扫一遍。现在改成几何判定：收起态拿胶囊的宽高比坐标，落在胶囊外就穿透；展开态整块可点。O(1)，不随卡片大小增长。
- 展开那一下原来会连着重绘两遍（展开自己画一次，鼠标进入又画一次），第二遍是同内容重复劳动，去掉。
- 采样期间在收起/展开交界来回划了 36 次，`WIDGET slow render` 零条（阈值 24 ms，即没有一帧超时）。
- 顺手加了慢帧日志：任何一次卡片重绘超过 24 ms 都会写进 `dock.log`，以后再遇到发涩可直接查。
- 主程序 1,556,992 bytes，编译 0 错误 0 警告。

## 1.7.28 — 2026-12-13

胶囊展开的命中测试换成轻量实现（内部版本，未单独发布）。

- 移除分层窗口里的像素掩码缓存，改为虚方法 `HitTransparent(Point)`，由卡片自己按几何回答；`WndProc` 只在 `WM_NCHITTEST` 返回默认值时改写为 `HTTRANSPARENT`。
- 与 1.7.29 合并为一次发布，用户可见变化记在 1.7.29。

## 1.7.27 — 2026-12-13

「系统操作」不再是常驻大框，收成一枚胶囊，鼠标移上去才展开全部功能。

- 收起态是一枚圆角胶囊（高 56、最多 272 宽），里面是齿轮图标、「系统操作」和一行状态：平时显示「6 项功能」，清理中显示「清理中」，定时关机或倒计时在跑时显示对应状态。下方整块留空。
- 鼠标移到胶囊上，面板就地展开成原来的完整功能区（清理内存 / 定时关机 / 桌面图标整理 / 退出桌面 / 倒计时 / 游戏模式 + 底部四个按钮）；移开 420 ms 后自动收回胶囊，短暂划过去不会闪。
- 卡片仍占原来的格子，展开不会挤动旁边任何一张卡片——展开的是它自己的那块区域，不是重新排版。
- 留白部分不再吃掉桌面点击：给分层窗口加了按像素判断的命中测试，表面透明的地方 `WM_NCHITTEST` 返回 `HTTRANSPARENT`，点在空白上等于点在桌面上。实测胶囊内命中 VineDock，胶囊下方空地与右侧空地都落到别的窗口。
- 收起态不画右下角的缩放手柄（那块已经没内容了），悬停展开后照旧可以拖右下角改大小。
- 主程序 1,556,992 bytes，编译 0 错误 0 警告。

## 1.7.26 — 2026-12-13

显示器面板去掉「原彩柔和」。

- 按钮从三个变两个：深色模式、夜景模式，按新的等分宽度铺满一行，图标与文字位置不变。
- 暖色遮罩整层删除：`DisplayTint` 不再为每块屏多建一层暖色窗口，`SetWarm`、`Warm` 属性、暖色遮罩的发送状态一起移除，只剩调光那一层。这功能没有别的入口，删干净比留个空壳好。
- 之前开着原彩柔和的机器，更新后暖色自动消失（新版本根本不会创建那层窗口）。
- 主程序 1,554,944 bytes，编译 0 错误 0 警告。

## 1.7.25 — 2026-12-13

在显示器面板里点「深色模式」，桌面上的小组件也跟着换色了。

- 根因是通知断在中间：`DarkMode.Set` 直接改静态 `Theme.Light` 再广播，广播绕回来时 `DockForm` 比较「变之前/变之后」，两边已经是同一个值，于是整段重绘被跳过；而小组件（工作收纳框、常用文档）本来就要靠这一步刷新，结果只有面板自己变了色。
- 改成一条信号源：`Theme.Refresh()` 真正读一遍当前主题，只有值变了才触发 `Theme.Changed`；`DarkMode.Set` 不再偷跑赋值，改为走 `Refresh()`。
- `DockForm` 订阅这条信号，统一重绘：所有打开着的窗口 `Invalidate`，再调 `VineWidget.Program.Apply()` 让小组件按新主题重建（它们自己缓存着 widget 主题 id，光 `Invalidate` 不够）。信号可能来自后台线程，所以先切回 UI 线程再动控件。
- 外部改动同样生效：用 Windows 自己的设置切深浅，或直接改注册表后广播 `ImmersiveColorSet`，小组件都会跟上，不必重启。
- 实测：浅色下两个小组件是白卡；点面板「深色模式」，系统 `AppsUseLightTheme` 变 0，两块卡片同步转成深灰；再点一次回到白卡；绕过面板从 Windows 侧切换，同样跟随。
- 主程序 1,556,480 bytes，编译 0 错误 0 警告。

## 1.7.24 — 2026-12-13

显示器面板的底色跟着系统主题走，不再永远是浅玻璃。

- 根因：面板的文字、卡片、按钮都按 `Theme.Light` 取色，唯独玻璃底板写死成 `SurfaceLight`。于是深色主题下是「近白的底板 + 近白的字」，整张面板糊成一片——截图里标题和「刷新率」几乎看不见就是这个。
- 底板改成和文字同一个判断：浅色用 `SurfaceLight`，深色用 `SurfaceDark`；顶部高光也按主题减半，深色下不再是一层发白的雾。
- 面板打开时重读一次主题，之后每 1 秒校一次：深色模式在别处被切换（面板里的开关、设置页、Windows 自己）时，面板当场换色，不用关掉重开。
- 实测：`@theme system` + 系统浅色时面板浅底深字；点面板里的「深色模式」，系统 `AppsUseLightTheme` 变 0，面板在同一次动画里转成深底白字；再把系统改回浅色，面板又跟着变回来。
- 顺带把 `@theme` 设成 `system`，壳整体跟随 Windows 深浅，不再固定锁深色。
- 主程序 1,555,968 bytes，编译 0 错误 0 警告。

## 1.7.23 — 2026-12-13

显示器面板的三个开关不再「点一下判成好几次」。

- 根因在轮询里：面板每 33 ms 读一次鼠标左键，判断写成「这一帧按下、上一帧没按下」，但循环里始终没把「这一帧」写回「上一帧」，这个标记永远是「没按下」。于是一次按下之后，只要手还按着，每一帧都被当成新的一次点击——按住 100 ms 就翻转两次，看着就是点了没反应或者乱跳。现在真正做了按下沿检测：这一帧按下且上一帧未按下才算一次，随后立刻回写状态。
- 一次点击只落一次，已实测：原彩柔和点一下变蓝、再点一下变灰，两次点击对应两次翻转，不多不少。同一个缺陷在「正在播放」面板的输入轮询里有同款代码，一并修掉——那是同一个根因，不是单点打补丁。
- 开关切换后有 700 ms（深色模式 900 ms）静默期，期间不回读系统状态：深色模式要写两个注册表值并广播 ImmersiveColorSet，回读窗口里可能还是旧值，会把刚点亮的开关闪回去。
- 移除验证期间临时加的 4 条 `DISP` 调试日志。
- 主程序 1,555,968 bytes，编译 0 错误 0 警告。

## 1.7.22 — 2026-12-13

显示器面板按下沿修复的内部构建（未单独发布，内容并入 1.7.23）。

- `DisplayPanel` 与 `NowPlayingPanel` 的 `PollInput` 补上 `downWas` 回写，一次点击只触发一次。
- 增加 `holdUntil` 冷却，避免系统状态回读把开关闪回。

## 1.7.21 — 2026-12-13

菜单栏新增「显示器」按钮，点开是一张完整的显示器面板。

- 按钮放在 Wi-Fi 与蓝牙之间，图标是一个带底座的显示器轮廓，和那两个状态图标同尺寸同颜色。它也进了「设置 → 菜单栏 → 右侧项目顺序」，可以像别的项一样移动位置。
- 面板按参考图落地：标题行（`3840×2160 · 160Hz`）、亮度卡（太阳 + 常规进度条 + 百分比）、三个等宽开关（深色模式 / 夜景模式 / 原彩柔和）、刷新率按钮组、缩放与分辨率列表（当前项蓝底 + 对勾）。
- 刷新率与分辨率都读当前这块屏：`DisplayModes.Rates(宽, 高)` 是本机该分辨率真正支持的刷新率阶梯（本机 120 / 144 / 160，当前的高亮），分辨率列表同样来自 `EnumDisplaySettings`，所以换一台机器显示的就是那台机器支持的档位，没有写死的清单。切换分辨率后面板自动关闭，因为桌面刚改了形状。
- 「原彩柔和」是新做的暖色滤镜：`DisplayTint` 原来只有一层调暗遮罩，现在多一层独立的暖色遮罩（`SetWarm`），可以和亮度同时生效，状态跟着自己走。
- 深色模式走 `DarkMode.Set`（同时写 AppsUseLightTheme / SystemUsesLightTheme 并广播 ImmersiveColorSet，程序坞图标一起换），夜景模式走 `NightLight.Set`，和设置页、控制中心用的是同一套接口，不会出现两处状态打架。
- 开发中自己修掉一个错：卡片标题与按钮一开始按逻辑坐标又缩放了一次（`rHzCard` 已经是物理像素），标题被推到按钮下面 140 px，现在卡片内所有绘制都用一次缩放。
- 主程序 1,555,968 bytes，编译 0 错误 0 警告。

## 1.7.20 — 2026-12-13

「全部后台应用」：不再重行、UU远程回来了、图标统一用 exe 自带的那张。

- Clash Verge 出现两行：面板原来按名字去重，dock 和托盘把同一个 exe 叫成两个略不同的名字就都进来了。现在第一道去重按可执行文件路径，名字去重只作兜底，一个程序只会占一行。
- 点了「打开软件」没反应的 KuroCat 被当成挂件处理：这类桌面宠物把画面画在桌面上、没有可激活的窗口，进 `RuntimeExes` 后不再占一行。
- 网易UU远程打开了却不显示：它的主程序是 `D:\UU\GameViewer\bin\GameViewer.exe`，而 `gameviewer` 早先被当成"运行库助手"写进了排除名单，主程序本身被误杀。名单里移除这一项，托盘条目（提示「网易UU远程」）正常成行。
- 图标不再用托盘注册表里的 `IconSnapshot`。那是各软件自己最后画上去的那张图（状态徽标、深色变体、主题化字形），换台机器就不一样；现在一律读 exe 自带的图标，新装的机器和开发机显示一致。
- 关于"装到别人机器上对不对"：面板的三个数据源都不依赖本机路径。Win11 走 `HKCU\Control Panel\NotifyIconSettings`（每个托盘图标的公开记录，含 exe 路径与提示文字），Win10 没有这个键就自动跳过，改由顶层窗口 + dock 两条兜底；系统目录、`DriverStore`、`WindowsApps`、`ProgramData` 下的进程统一不算应用。
- 实测面板 5 行：UU加速器、网易UU远程、豆包、微信、Clash Verge，无重复、无挂件，图标均为 exe 自带。
- 主程序 1,541,120 bytes，编译 0 错误 0 警告。

## 1.7.19 — 2026-12-13

「全部后台应用」：点微信不再开新号，右键能「打开软件」，点不动的行自己退场。

- 微信点了会新开一个微信：托盘注册表那一行只有 exe 路径，没有窗口句柄，激活时只能 `Process.Start` 再起一个实例，于是看到的是新的登录界面。现在行里的窗口在点击那一刻按进程补齐（顶层窗口 + 各线程窗口），微信主窗口（`Qt51514QWindowIcon`）能被找到并唤回已登录的那个；实测最小化在 (-21333,-21333) 的窗口被 `SW_SHOW`+`SW_RESTORE` 叫回 (1133,481) 295×387。Qt 对「从未最小化」的窗口不认 `SW_RESTORE`，所以先 `SW_SHOW` 再 `SW_RESTORE`。
- 右键菜单在标题与「退出」之间加了「打开软件」。它同时是体检：既唤不醒窗口、也启不动 exe 的行，说明注册表条目比它的托盘图标活得久，这一行记为幽灵并从面板摘掉（进程重新启动后恢复）。左键点行失败同样处理。
- 用户点名不要的行不再出现：`nvcontainer`（NVIDIA 设置）、`wpscloudsvr`（WPS Office）、`SOGOUSmartAssistant`（AI汪仔）、`MSPCManager`（微软电脑管家）进 `RuntimeExes` 名单，托盘行也过同一道 `IsRuntimeExe` 过滤。
- 没有窗口的托盘常驻程序（KuroCat 这类桌面挂件）在「打开软件」时不再重复启动：exe 已在跑就直接当无事发生，避免同一个图标后面挂两个实例。
- 窗口枚举改为点击时按需执行。原先在每次快照里对每行遍历全部线程，面板刷新时把 UI 卡了 2 秒（日志 `UI STALL ... after ~2016 ms`）。
- 面板实测 5 行：微信、豆包、UU加速器、KuroCat、Clash Verge，图标与任务栏通知区一致。
- 主程序 1,541,120 bytes，编译 0 错误 0 警告。

## 1.7.18 — 2026-08-13

「全部后台应用」补上真正的托盘图标来源。

- Win11 的通知区没有 ToolbarWindow32 可枚举，但每个图标在 `HKCU\Control Panel\NotifyIconSettings` 底下都有一条记录：`ExecutablePath`、`InitialTooltip`、`IconSnapshot`。现在这一路作为第三个数据源接进面板，图标直接用 `IconSnapshot` 里托盘画的那张 PNG，和任务栏里看到的一致。
- 注册表条目会在卸载后长期留存（本机 74 条，绝大多数是历史），所以只保留「可执行文件此刻真的在跑」的那些；驱动与系统组件（`\DriverStore\`、`C:\Windows\` 下的）不算应用。
- 每个可执行文件只占一行；同一条 exe 有多个注册表项时，带提示文字的那条优先给名字。
- 行名三级兜底：托盘提示（去掉「打开…窗口」「 - 正在同步」这类气泡措辞）→ 开始菜单/桌面快捷方式名（所以 `Weixin.exe` 是「微信」）→ 产品名（`wpscloudsvr.exe` 的「WPS服务程序，提供账号登录、云存储等服务」这类描述被拦掉，落到「WPS Office」）。
- 现在面板 12 行：豆包、粤通卡发票助手、KuroCat、UU加速器、MacDock、NVIDIA 设置、WPS Office、网易UU远程、微信、微软电脑管家、Clash Verge、AI汪仔 —— 和托盘里那排图标对得上。
- 主程序 1,539,072 bytes，编译 0 错误 0 警告。

## 1.7.17 — 2026-08-13

「全部后台应用」改成只认屏幕上真的开着的窗口。

- 之前只要进程有一扇 visible 的窗口就算，于是抖音被列出来 —— 它在 (128,24) 挂着一个 2304×590 的窗口，被豆包整个盖住，用户根本没打开过它。现在窗口要「确实露在屏幕上」才算：最小化的算开着；有可见窗口但中心与四分点全被别的应用盖住的不算。
- 遮挡判定用 `WindowFromPoint` 取窗口矩形中点与左右上下四分点，命中的顶层窗口不是自己就算被盖；命中桌面（Progman / WorkerW / SHELLDLL_DefView / 任务栏）不算遮挡 —— KuroCat 那种鼠标穿透的桌面挂件窗口下面就是壁纸，不能因此判它没开。我们自己的面板在检测时也不当遮挡物。
- 结果：面板从 8 行降到 4 行（豆包、粤通卡发票助手、KuroCat、UU加速器），微信、WPS Office、抖音这些只留隐藏窗口的都不再冒充「打开的」应用。
- 主程序 1,537,024 bytes，编译 0 错误 0 警告。

## 1.7.16 — 2026-08-13

后台面板再清两类冒充项，行名改用 Windows 自己的叫法。

- 「文件资源管理器」不是应用，是 shell 本身：explorer.exe 永远在跑，之前因为它有打开的窗口就被算成一行后台应用。现在整体排除。
- 面板里的「默认」原来是一个浏览器配置文件快捷方式（`shell:AppsFolder\MSEdge.browserprofile.Default`）被当成应用钉住了，窗口集合不是程序，带 `browserprofile` 的项一律不进面板。
- 行名补一层短路：exe 自己的描述没有信息量时（douyin.exe 的 FileDescription 就叫 douyin），改用 Windows 显示的名字 —— 开始菜单/桌面上解析出指向同一个 exe 的快捷方式，取它的名字，于是 `douyin` 显示为「抖音」。查找结果按路径缓存，只在第一次遇到时走一遍开始菜单。
- 现在面板 8 行：豆包、微信、粤通卡发票助手、UU加速器、KuroCat、抖音、WPS Office、Clash Verge，逐行都能在任务管理器里对上。
- 主程序 1,536,000 bytes，编译 0 错误 0 警告。

## 1.7.15 — 2026-12-13

后台面板只留真在跑的应用，名字也换成人读的。

- 已固定和托盘两路都过同一套排除：驱动控制台、服务壳、商店包（WindowsApps）、OEM 代理（ProgramData）不再混进列表 —— 之前「ASUS Smart Display Control」这种驱动面板会冒充一个应用出现，根因是名单里 `asussmartdisplaycontrol` 少打了一个 s，大小写不敏感的比较永远不会命中。
- 比较时先去掉空格：快捷方式标签是「ASUS Smart Display Control」，可执行文件是 ASUSSmartDisplayControl.exe，两种写法现在都能拦住。
- 行名不再是文件名：`uu.exe` → 「UU加速器」、`wps.exe` → 「WPS Office」、`clash-verge.exe` → 「Clash Verge」，取自 exe 自带的 FileDescription；KuroCat 这种本来就带大写的品牌名保持原样。`douyin` 因为 exe 没有版本描述仍显示原名。
- VineDock 自己（设置窗口）不再出现在自己的后台列表里。
- 主程序 1,534,976 bytes，编译 0 错误 0 警告。

## 1.7.14 — 2026-12-13

「全部后台应用」不再只认 dock 上钉过的应用。

- 原来这个面板只遍历 dock 图标的运行状态，托盘里常驻的微信、QQ、Steam、KuroCat、Clash Verge、抖音这些都看不到，笔记本上满托盘只显示三两个。现在再加一遍桌面窗口：凡是拥有窗口（可见或隐藏）的非系统进程都进来，按可执行文件归一行。
- 剔除伴生进程：Windows 目录下的全部跳过；崩溃上报（crashpad_handler / WerFault）、显卡与叠加层助手（nvcontainer / nvsphelper64 / NVIDIA Overlay）、WebView2 与浏览器子进程、各类更新器，以及名字以 Service / Helper / Host / Agent / Updater 结尾的；控制台窗口与 shell 自身的窗口类（Progman / WorkerW / Shell_TrayWnd / ApplicationFrameWindow / Windows.UI.*）都不算应用窗口。
- 行名优先用窗口标题，但只在它读起来像人话时（含中文或含空格）；`USER_CENTER_FORM`、`HintWnd`、`wpsoffice` 这类控制面标题改用可执行文件名。
- 面板上限 14 → 32 行，两列排布、高度随行数增长，托盘满的时候不再截断。
- 点一行唤醒：只持有隐藏窗口的托盘程序用 SW_RESTORE 拉起来，不再另起一份进程留下第二个托盘图标。
- 主程序 1,533,952 bytes，编译 0 错误 0 警告。

## 1.7.13 — 2026-12-13

游戏模式的桌面排列改成真正的竖排，并且分组。

- 列优先铺满：第一列从左上角一路填到任务栏上沿，再开第二列。行数 = 工作区高度 ÷ 行距（2052 ÷ 126 = 16 行，61 个图标铺成 4 列：16/16/16/13）。
- 分组顺序：`此电脑 / 网络 / 回收站 / 用户的文件 / 控制面板` 最前，然后**程序快捷方式**，然后**文件夹与文件**，各自内部按 `StrCmpLogicalW` 的自然名称排。分组键改为 0..4 / 10 / 20 / 30，与系统项彻底分开（原来是 1、2 撞车，导致「网络」混进程序堆里）。
- 不再留空洞：之前 `LVM_GETITEMSPACING` 的消息号写成了 0x1033（那是 `LVM_GETSUBITEMRECT`），读回来的间距是垃圾值，被钳到 112×142，与桌面真实的 112×126 网格对不上，每几行就累积错一格，中间空一行。现在改成先从图标已经吸附的格子反推网格（`LVM_GETITEMPOSITION` + 众数步长），系统度量只作兜底，坐标落在真实格点上，吸附不再挪动任何图标。
- 显示名清洗：Explorer 会给个别名字挂不可见格式字符（U+200B..U+200F、U+202A..U+202E、U+FEFF 等），「网络」「回收站」因此匹配不上系统项。读名后统一剔除。
- 行数按工作区算（2052），列表视图自身高度只在取不到工作区时才用，避免抢在 Explorer 交还任务栏条之前算出行数。
- 主程序 1,529,344 bytes，灵动岛 1,518,080 bytes，编译 0 错误 0 警告。

## 1.7.12 — 2026-12-13

进入游戏模式时排一次桌面，按 Explorer 自己的规矩来。

- 新增 `DesktopIcons.ArrangeLikeWindows()`：从左上角起排、**列优先**（填满一列再下一列，和 Windows 桌面「自动排列图标」一致），系统项「此电脑 / 网络 / 回收站 / 用户的文件 / 控制面板」固定在最前，其余按 `StrCmpLogicalW` 排——资源管理器用的自然排序，`10` 在 `9` 之后而不是 `2` 之前。
- 与既有的「整理桌面」完全分开：那个是 VineDock 风格（保持原有顺序、网格居中、避开小组件卡片）。这一个只在进入游戏模式时跑一次，退出时不动任何位置。
- 取名字要跨进程：`LVM_GETITEMTEXTW` + `OpenProcess/VirtualAllocEx/WriteProcessMemory/ReadProcessMemory`，并且**只解码 SendMessage 返回的字符数**——整块 260 字符缓冲解码会把上一个图标残留的名字粘在后面。
- 排列要等工作区真的交还：注销 AppBar 后 Explorer 异步重设列表视图尺寸，抢在前面排会让每列在任务栏上方戛然而止。改为每 150 ms 探一次工作区高度，连续两次相同才排，最多 12 次。
- 主程序 1,527,296 bytes，编译 0 错误 0 警告。

## 1.7.06 — 2026-12-13

游戏模式下还有两处东西跟着按键走：顶栏的 Esc 钩子、灵动岛的 Caps 钩子。低层钩子的代价不是 CPU，是每次按键都要把游戏所在线程之外的这个进程唤醒一次，表现为输入抖动。

- 顶栏 `Suspend()` 里一并卸掉 `escHook`，`Resume()` 不需要装：`Tick()` 每 100 ms 会调 `EnsureEscHotkey`，恢复后的第一个 tick 自己装回来。
- 灵动岛新增 `SuspendForGame()` / `ResumeForGame()`：停 33 ms 的 tick、卸 Caps 钩子、隐藏药丸；退出时一起回来。Caps 提示本来也会盖在游戏画面上。
- 热键钩子 `HotkeyHook` 必须保留（Ctrl+Alt+G 就在里面），但回调在游戏模式下提前返回：除退出游戏模式那一个组合外，不做四次 `GetAsyncKeyState` 与五组组合比较。
- 手动游戏模式不再轮询全屏：`GameMode.Manual` 为真时跳过 `Fullscreen.Update()`，没有窗口可看，每 4 秒一次的窗口枚举就此消失。自动模式照旧。
- 实测同一台机器：正常桌面空闲 17.0% 单核，游戏模式约 1.0% 单核（此前 1.4%）。剩下的部分是消息循环底噪，没有绘制、没有窗口枚举、没有任务栏轮询、没有 GPU 合成。
- 主程序 1,523,200 bytes，编译 0 错误 0 警告。

## 1.7.04 — 2026-12-13

「所有应用」换成用户指定的那枚：深灰圆角方块 + 米白描边面板 + 六格点阵 + 底下一条横栏。

- `apps.ico` 按参考图重绘后重新生成七帧（16/24/32/48/64/128/256，32bpp DIB，圆角 22.25% 裁切，372,526 B），`LaunchpadIcon()` 直读它。
- 启动台图标实际走 `IconPack.ForItem` 的 `Kind.Launchpad → Load("Apps")`，所以 `Apps.png` 才是真正被显示的那张。九份副本一并替换：源码 `icons\` / `icons-dark\`、`scratch\icon-pack\icons(icons-dark)\`、安装目录、`%APPDATA%\VineDock\icons\`（256×256，74,940 B）。
- 品牌图标 `vinedock.ico` 不动，仍是旧版深绿方块。
- 主程序 1,522,688 bytes，编译 0 错误 0 警告；安装包 6,635,520 B。

## 1.7.03 — 2026-12-13

游戏模式原来只藏 dock，任务栏和底部预留都还在，桌面上并没有「没装美化软件」的样子。

- 手动游戏模式（Ctrl+Alt+G / 控制中心按钮）现在整屏还原：关掉右键菜单与窗口缩略图、关闭控制中心面板、`ReleaseBottom()` 注销底部 AppBar（工作区交还 Explorer）、`TaskbarControl.Restore()` 让 Windows 任务栏回来、`DesktopIcons.Show()` 让桌面图标回来、隐藏小组件板、隐藏内置灵动岛并 `IslandApp.Stop()` 结束独立的 VineIsland 进程。
- 退出游戏模式按保存的设置恢复，而不是恢复成固定状态：`@hide-taskbar` 决定任务栏是否再藏、`deskicons-hide` 决定桌面图标是否再隐、`WidgetCfg.IsOn` 决定小组件是否回来、`IslandCfg.Enabled` 决定灵动岛是否重启。
- 自动模式（全屏应用触发）不撤任务栏：无边框全屏游戏会让刚回来的任务栏直接露在画面底部，所以自动进入只保留原来的「藏 dock、停时钟」行为。手动模式优先。
- `shellTakenApart` 记住拆卸状态，手动与全屏同时成立时不会每次都再走一遍 Explorer 的工作区重排。
- 实测：`@game` 触发进入后原生任务栏出现、VineDock 顶栏与 dock 消失；再触发一次全部回来（日志 `GAME shell off` / `GAME shell on` 成对）。
- 主程序 1,522,688 bytes，编译 0 错误 0 警告。

## 1.7.02 — 2026-12-13

桌面收纳连点会把另外三张卡带出来，根子是两个状态源；顺便把品牌图标和应用图标拆开。

- **桌面组件只有一个开关了。** 旧实现里 `@widgets` 偏好单独记录「板子显示与否」，卡片的可见集合又是另一份数据：板子被关掉时四张卡仍标记为可见，此时点「桌面收纳」——它按卡片集合切换并调用 `Rebuild`——`Rebuild` 见到 `cards.Count > 0` 就把板子重新 `Show()`，另外三张卡跟着回来。现在唯一状态是 `Config.VisibleIds()`：主开关、托盘项、控制中心圆按钮、设置页「桌面组件」、单卡开关全部读写这一份集合。
- `WidgetCfg.IsOn` 由可见集合推导；`WidgetCfg.Toggle()` 清空集合时把旧集合记到 `visible-prev`，再打开时原样恢复（没有记录则回到 `DefaultVisible`）。
- `WidgetBoard.Toggle()` 不再自己切窗口，转调 `WidgetCfg.Toggle()`，托盘菜单与控制中心因此不可能各说各话。
- 旧的 `@widgets` 指令退役：`WidgetCfg` 静态构造读到它就按它的值收敛一次卡片集合，然后把该行从 `dock.txt` 删掉。
- **图标拆分。** 之前 `vinedock.ico` 同时充当品牌图标（exe / 窗口 / 快捷方式）和启动台的九宫点阵，换点阵就把品牌图标顶掉了。现在 `vinedock.ico` 恢复旧品牌（深绿底 + 三块米白 + 叶片，108,113 B），九宫点阵独立为 `apps.ico`（40,617 B），`LaunchpadIcon()` 直读 `apps.ico`。`Setup.cs` 新增 `AppsIcon.ico` 释放，`build-installer.ps1` 增加对应 `/resource`。
- 主程序 1,521,664 bytes，编译 0 错误 0 警告；安装包 6,189,056 B。

## 1.7.01 — 2026-12-13

同一块紫色散落在两个地方：控制中心里一套常量，其余面板、弹窗、设置页全读全局 `Palette.Accent`。上一版只改了前者的那份，音量弹窗的滑杆依旧是品牌紫。

- `Palette.Accent` 及其派生色（`AccentHover` / `AccentPressed` / `AccentLight` / `AccentSoftLight` / `AccentSoftDark`）由品牌紫 `(110,75,158)` 改为系统蓝 `(10,132,255)` 一族。菜单栏弹窗（声音、蓝牙、Night Light）、LocalSend、正在播放、架子面板、设置页选中态与强调一并变蓝，不再有「面板蓝、弹窗紫」。
- `ControlCenterPanel` 的 `Accent` / `AccentLight` 不再各自持有字面量，改为读 `Palette.Accent` / `Palette.AccentHover`，同一语义色只有一处定义，避免再次改一处漏一处。
- 声音弹窗滑杆本身就是「灰槽 + 一层填充」，填充色来自 `Palette.Accent`，因此随全局变蓝，槽与 1.7.00 的控制中心滑杆同款。
- 主程序 1,453,568 bytes、灵动岛 1,518,080 bytes，编译 0 错误 0 警告；安装包 5,877,760 B。

## 1.7.00 — 2026-12-13

强调色定为系统蓝，滑杆改回常用进度条的样子。

- 强调色沿用 1.6.98 的 `(10,132,255)`，用户确认就是这个蓝，不再换。
- **滑杆**：上一版为了「不要颜色」把填充做成了 `SliderOff → SliderOn` 的双色渐变（浅色主题深灰、深色主题白），读起来像一条渐隐的灰带，不像进度条。改成一个灰槽 + 一层纯色填充的常规写法：槽 `(214,217,224)` / 深色 58 alpha 白，填充直接用 `Accent` 纯蓝、无渐变。`SliderOff` / `SliderOn` 两个常量随之删除，新增 `SliderGroove`。
- 主程序 1,453,568 bytes、灵动岛 1,518,080 bytes，编译 0 错误 0 警告；安装包 5,877,760 B。

## 1.6.99 — 2026-12-13

修掉「系统操作」卡片里时间输入框悬停时的双层框。

- **现象**：鼠标移到倒计时 `00:05:00`（定时关机的 `00:30:00` 同样）上，字段外面套一圈蓝细边，里面还有一层灰色圆角底，看起来是两个颜色打架的框。
- **根因**：`DrawInputField` 在 hot 时已经给了字段「34 alpha 强调色填充 + 1px 强调色描边」，而行级还有一层 `rowHot` 底板 —— 整行 46pt 高、`18 alpha` 强调色填充。两层都是强调色但透明度不同，叠在玻璃上就成了两种颜色。而且每行的按钮 `Ink.Button` 本来就有自己的悬停态，这层行底板从一开始就是重复反馈。
- **改法**：删掉行级底板，把 `row` 这个只服务于它的局部变量一并去掉。现在悬停哪个控件就只亮哪个：字段是淡填充加细边，按钮是自己那套 tint。
- 主程序 1,454,080 bytes，编译 0 错误 0 警告；安装包 5,878,272 B。

## 1.6.98 — 2026-12-13

修掉「显示/隐藏程序坞」反复点击的卡顿，强调色换成系统蓝。

- **卡顿根因**：`SetDockVisible` 每次切换都调用 `UpdateReservation` / `ReleaseBottom`，那两条路会发 `SHAppBarMessage` 给 Explorer 注册或注销底部预留；Explorer 收到就重排工作区、所有最大化的窗口和桌面图标，一次几百毫秒。来回点几下就是一串这样的重排。
- **改法**：显隐只做可见性，不再碰 AppBar —— 底部预留跟着「dock 是否存在」走，不跟「是否可见」走；`ApplyDockMode` 里那句 `ReleaseBottom()` 一并去掉。全屏 / 游戏模式那两处释放保留，那里必须让位。
- **另一半**：隐藏时不再销毁绘制表面，再显示时如果画布尺寸没变就直接 `Present` 已有表面，跳过全幅玻璃重绘（3840 宽的 lens 一次几十毫秒）。
- **强调色**：不再是随主题翻转的白/石墨，改为 Apple 系统蓝 `(10,132,255)`，亮端 `(64,156,255)`，压在蓝底上的字形统一白。这是 Liquid Glass 自己给「开」状态用的颜色，也是唯一看着像玻璃而不像贴纸的色相。
- **滑杆继续无彩**：新增独立的 `SliderOff` / `SliderOn` 中性一对（浅色深灰、深色白），轨道在深色主题下改成 64 alpha 白，音量条和亮度条都不再借用强调色。
- 主程序 1,454,080 bytes、灵动岛 1,518,592 bytes，编译 0 错误 0 警告；安装包 5,878,784 B。

## 1.6.97 — 2026-12-13

控制中心去掉彩色改用液态玻璃的明暗表达；系统设置图标回到原线稿粗细；清掉未用图标；当前 dock 布局成为默认。

- **液态玻璃配色**：`Accent` / `AccentLight` 从 violet 600 / 400 改成随主题翻转的不透明玻璃 —— 深色面板上为白 `(246,247,250)`、浅色面板上为石墨 `(42,44,50)`，新增 `OnAccent` 作为压在上面的反色内容。激活圆、桌面收纳卡、播放按钮、播放进度、编辑文字全部跟上，强调只靠明度不靠色相。
- **滑杆去色**：声音与显示器滑杆原本一个紫一个黄（`(255,159,10)`），现在都用同一支 `AccentLight → Accent` 玻璃渐变，`Slider()` 里那个 `bool sun` 分支随之删除。
- **系统设置图标**：上一版重绘的线稿齿数过密、线条过细。改成读原图按亮度重映射配色 —— 底压到 `(56..72)` 深灰蓝、线稿提到米白 `(214..240)`，原图的齿形和线宽一像素没动，另加 3% 留白与圆角裁切。
- **未用图标清理**：删除 `settings-dib.ico`、`settings-new.ico`、`vinedock-new.ico`、`vinedock-new-noborder.ico`、`vinedock-icon-2048.png`、`vinedock-island-2048.png`（备份在 `C:\Temp\icon-unused-1696`），工程根目录图片资源从 12 个降到 6 个：`island.ico` / `mirror.ico` / `settings.ico` / `vinedock.ico` / `vinedock-island-256.png` / `localsend.png`。
- **默认 dock 布局**：`DefaultConfig` 按当前布局改写 —— `[apps]`、`[widgets]`、VineDock 设置、Airplay 镜像、`[island]` 段的系统设置，`[start]` 去掉计算器，保留资源管理器 / Edge / 记事本。新装即为这套顺序。
- 主程序 1,454,080 bytes、灵动岛 1,518,080 bytes，编译 0 错误 0 警告；安装包 5,878,272 B。

## 1.6.96 — 2026-12-13

dock 图标配色统一：所有底片改成同一块深灰蓝、所有符号改成同一支米白。

- **VineDock 设置**：上一版恢复的旧图是浅灰白底 + 米白齿轮，压在点阵和仪表盘旁边明显发白。保留八齿齿轮与内圈斜弧的造型，底片换成 `#3E4148` 深灰蓝、齿轮换成 `#EDEAE3` 米白，重新出 16/24/32/48/64/128/256 七帧 ico（110,879 B），`settings.ico` / `settings-new.ico` / `settings-dib.ico` 三份同步。
- **系统设置（dock 第 6 位）**：图标包里的 `System Settings.png` 四份副本（`icons\`、`icons-dark\`、源码两份、`%APPDATA%\VineDock\icons\`）都是同一张浅灰底，`icons-dark` 只是复制品、没有深色变体。按原图的多齿齿轮 + 三辐条造型重出一版暗底米白线稿 256 PNG 替换。
- **结果**：dock 六位全部是深灰蓝圆角底 + 米白符号 —— 点阵 / 仪表盘 / 齿轮 / AirPlay 三角 / 灵动岛药丸 / 线稿齿轮。
- 主程序 1,454,080 bytes、灵动岛 1,518,080 bytes，编译 0 错误 0 警告；安装包 5,969,408 B。

## 1.6.95 — 2026-12-13

图标按用户指定重新分工：灵动岛与 VineDock 设置退回原来的图，投屏换成 AirPlay 屏幕三角。

- **灵动岛**：1.6.91 误把它一并换成了九宫点阵。按要求恢复备份原件 —— `island.ico` 102,337 B、`vinedock-island-256.png` 68,397 B、`vinedock-island-2048.png` 1,385,402 B。
- **VineDock 设置**：同样误换，恢复 `settings.ico` / `settings-new.ico` / `settings-dib.ico` 各 112,940 B 的原图（圆环 + 齿轮 + 白底的旧样式）。
- **投屏镜像**：换成 `01-AirPlay屏幕三角\icon.ico`（AirPlay 显示器 + 屏幕三角），7 帧 16/24/32/48/64/128/256，36,825 B。
- **保持不变**：启动台仍是九宫点阵（`vinedock.ico`，`LaunchpadIcon()` 直读）、小组件仍是仪表盘、dock 第 4 位系统设置仍是图标包的齿轮线稿。
- 主程序 1,454,080 bytes、灵动岛 1,518,080 bytes，编译 0 错误 0 警告；装机 1.6.95 后核对 dock 六位：点阵 / 仪表盘 / 旧设置 / 齿轮 / AirPlay 三角 / 旧灵动岛。

## 1.6.94 — 2026-12-13

补上启动台图标的真实来源，让「所有应用」不再依赖图标包是否开启。

- `LaunchpadIcon()` 读的是安装目录的 `vinedock.ico`，但安装器只释放 `settings.ico` / `mirror.ico`，这个文件在装机后并不存在 —— 1.6.93 里启动台显示正确，其实是图标包里的 `Apps.png` 顶住了，一旦用户关掉图标包就会退回代码绘制的彩色方块。
- 安装器新增 `/resource:vinedock.ico,BrandIcon.ico` 与 `InstallPayload("BrandIcon.ico", TargetDir\vinedock.ico, "品牌图标")`，装机后 `vinedock.ico`（40,617 B，九宫点阵）与另两个 ico 一起就位；卸载器按目录清空，不需要单列。
- 主程序 1,403,904 bytes、灵动岛 1,406,976 bytes，编译 0 错误 0 警告；装机 1.6.94 后截图核对 dock 六位仍是点阵 / 仪表盘 / 点阵 / 齿轮 / 双箭头 / 点阵。

## 1.6.93 — 2026-12-13

dock 上三处图标换成新素材，同时修掉上一版直读 ico 造成的彩色噪点。

- **镜像图标**：`mirror.ico` 换成「09 镜像双箭头」（屏幕框 + 左右双向箭头），暗底米白符号，与仪表盘、点阵同一套视觉。
- **小组件图标**：`VineWidget-256.png` / `VineWidget.ico` 换成「02 仪表盘」，dock 的小组件位与窗口图标同步。
- **启动台 / 所有应用**：原先是 `LaunchpadIcon()` 用代码画的浅灰板 + 彩色小方块 + 放大镜，与图标包里的 PNG 无关，所以上一版替换 `Apps.png` 不生效。改为直接读 `vinedock.ico`（九宫点阵）再交给 `Tile()` 铺满，dock、快捷方式、任务栏三处终于同一张图。
- **彩色噪点**：上一版 `LoadIcoDirect` 用 `new Icon(path, size).ToBitmap()`，Vista ICO 的 256 层是 PNG 流，GDI+ 解出来是噪点。改为手工走 ICO 目录、取最大帧、PNG 帧用 `Image.FromStream` 解码，只有 DIB 帧才回退 `Icon` API。
- **图标包优先级**：`IconPack.Load` 先读 `%APPDATA%\VineDock\icons\*.png`（用户包），那里 12/6 的旧 `Apps.png`（29,571 B）一直压着安装目录的图，同步替换成点阵 256。
- 主程序 1,403,904 bytes，编译 0 错误 0 警告；装机 1.6.93 后截图核对 dock 六位：点阵 / 仪表盘 / 点阵 / 齿轮 / 双箭头 / 点阵。

## 1.6.92 — 2026-12-13

控制中心关闭时的卡顿修掉，激活色换成更亮的紫罗兰。

- **关闭卡顿**：`OnFormClosed` 里有一句 `LiquidGlass.ClearCaches()`。那是**全局**缓存，dock、顶栏、每张卡片、灵动岛的 lens 都在里面，按矩形键控；关一个面板就把整壳的玻璃缓存清空，下一帧到处都要重建 lens，于是"点关闭就卡一下"。面板自己只拥有两张 backdrop 位图，Dispose 已在下面做，全局缓存本来就不该由它清。这句删除。
- 关闭顺序也改了：`BeginClose()` 先 `Hide()` 再 `Close()`。分层窗口销毁要释放两张 1100×1500 的位图并拆窗口，耗时看得见；先隐藏则是瞬时，用户不会再看到"卡一下才消失"。
- **激活色**：品牌紫 `(110,75,158)` 压在玻璃上偏灰，换成 violet 600 `(124,58,237)`，渐变亮端 violet 400 `(167,139,250)`。面板内所有强调一并统一：激活圆、桌面收纳卡、播放进度、声音滑杆的填充、编辑态文字，以及滑杆末尾的高光。白色 glyph 在 violet 600 上对比度 4.5:1 以上，仍然读得清。
- 主程序 1,403,392 bytes，编译 0 错误 0 警告；装机 pid 13760。

## 1.6.91 — 2026-12-13

换成桌面那套三组新图标，全部 16–256 多尺寸。

- **镜像**：`mirror.ico` 换成「09-镜像双箭头」（屏幕 + 左右双向箭头），原 `MakeMirrorIcon.cs` 生成器与它已经不符，删除。
- **小组件**：`VineWidget\assets\VineWidget-256.png` 与 `VineWidget.ico` 换成「02-仪表盘」（大块 + 两小卡 + 长条），资源名 `VineWidgetIcon` 不变，看板与快捷方式同时生效。
- **其余应用图标**：`vinedock.ico`、`vinedock-new.ico`、`vinedock-new-noborder.ico`、`island.ico`、`settings.ico`、`settings-new.ico`、`settings-dib.ico` 统一换成「05-九宫点阵」；`vinedock-island-256.png`（`IslandIcon` 资源）同步换成点阵 256，两张 2048 预览图用点阵 512。
- 三套素材的 ico 都是 16/24/32/48/64/128/256，150% DPI 下不会糊；主程序内嵌图标经 `check-icon.ps1` 校验通过，装机后从 `D:\VineDock\VineDock.exe` 提取得出的是点阵。
- 主程序 1,403,392 bytes（旧图标 108 KB、新图标 40 KB，体积随之下降），灵动岛 1,408,512 bytes，编译 0 错误 0 警告；装机 pid 42128。
- `icons\*.png` / `icons-dark\*.png` 那套 dock 预设的 macOS 应用图标未动。

## 1.6.90 — 2026-12-13

控制中心面板三处操作层修复：收纳不再关面板、点按不再卡、圆按钮改成玻璃灰。

- **桌面收容一点面板就消失**：`Run()` 的 `case "deskorg"` 后面跟着 `BeginClose()`，所以收纳框一开面板就自杀了。`ShelfPanel.ToggleWidgets()` 本身只切两个小组件的可见性并重排看板，不会遮挡面板，删掉 `BeginClose()` 改为 `Invalidate()`，与「桌面图标」一致。
- **来回点、鼠标划过会卡**：`OnMouseMove` 里有一句 `else if (LiquidGlass.Active && !GlassPerf.Degraded) Invalidate();`——只要鼠标在面板上动就一直整窗重绘；`.OnMouseLeave` 同样无条件重绘；`Heartbeat` 里还每帧轮询光标写 `glassPointer`。面板是 1100×1500 的整张玻璃，整窗重绘赶上 15fps 液流刷新就抖。控制中心不是弹出菜单，本来就不该有跟随指针的柔光：`glassPointer` 字段改成常量 `NoPointer`（-4096），三处 `LiquidGlass.Draw` 都用它，指针移动不再触发任何重绘，只在 hover 真的变化、数据变化、液流 tick 时重画。
- **五个圆按钮背景**：原来是 238 alpha 实心纯白，压在玻璃上像五张贴纸。改为半透明冷灰玻璃（浅色 60 / 悬停 84 的 118,126,146；深色 70 / 悬停 92 的 236,241,252），投影 20→12、描边 130→96，激活态仍是紫色渐变。左上 Wi-Fi/蓝牙/截屏/手机镜像的白色图标圆按 macOS 控制中心的惯例保留。
- 主程序 1,510,912 bytes，编译 0 错误 0 警告；装机后 pid 47320，主题仍为 `@theme glass`。

## 1.6.89 — 2026-12-13

控制中心面板的配色统一到全局主题，材质改成真正的液态玻璃。

- `PaintGlass` 里 `LiquidGlass.Draw` 的明暗由硬编码 `true` 改为 `Theme.Light`，强度 0.95 → 1.0，与顶栏菜单面板、Spotlight 用的是同一档玻璃。
- `Card` 原来在玻璃上又压一层 40 alpha 纯白洗色，把折射糊成灰饼；现在浅色主题留 32（悬停 46）的薄奶白，深色主题压 46（悬停 34）的深色层，两版都能读。非玻璃主题的石膏卡片同样跟随明暗。
- `Ink`/`Sub`/`Chev` 从 `readonly` 浅色常量改为按 `Theme.Light` 取 `TextPrimary`/`TextPrimaryDark` 等，深色主题下不再是深字压深玻璃。
- 深色补齐：卡片图标圆底由纯白改为石墨（`IconDisc`）、五个圆按钮底色与字形、编辑态「编辑控制…」与「＋添加」胶囊、播放卡封面占位渐变，全部按明暗分支。
- `--cc-shot` 离屏渲染先调 `Theme.Refresh()`，和真实启动一致；此前它不读配置，渲染出的图沿用深色默认值，不是用户看到的效果。
- 验证：同一份代码渲染浅色（glass）与深色（dark）两版，浅色为白玻璃＋深字、深色为深玻璃＋白字，卡片均透出模糊壁纸。装机后顶栏、dock、五张卡片、游戏模式正常，日志无 UI STALL。主程序 1,510,912 bytes。

## 1.6.88 — 2026-12-13

删掉通知区域「代点」那整段死代码，工程里不再有任何合成鼠标输入。

- `TrayIcons.Click`（两个重载）、`InvokeHidden`、`FlyoutFocused`、`TopWindows`、`FindAppWindow`、`ActivateApp`、`Norm`、`UnderPointIs`、`Find` 以及只为它们存在的 `EnumWindows`/`GetWindowText`/`GetWindow`/`GetWindowLong`/`SetWindowLong`/`SetLayeredWindowAttributes` 声明与 `Log` 全部移除，共 **272 行**；`mouse_event`、`SetCursorPos`、`GetCursorPos` 三个声明也一并删除。全工程调用者为 0，删除后编译 0 错误 0 警告。
- 保留的是顶栏实际在用的部分：`Scan`（UI Automation 读取托盘图标 + 快照）、`Cached`/`Selected`/`BarOn`、`Top`/`Buttons`/`OpenFlyout`/`Press`/`Snap shot`/`Center`。也就是说顶栏图标仍然会被读出来并按需显示，只是不再有任何「把光标移过去点一下再移回来」的路径。
- 主程序体积 1,516,544 → **1,510,400** bytes。装机后顶栏托盘区、控制中心、五张卡片、dock 与游戏模式按钮全部正常。

## 1.6.87 — 2026-12-13

把游戏模式会改动的每一处状态逐个对账，确认退出后没有留下「关不掉的东西」。

审计结论（`GameMode` 只有三类副作用，全部成对）：

- **改了就还原**：进程优先级类（进入时记下原值，退出按原值还原，实测 `32768` = AboveNormal）；`animTimer` 节奏（2000 → 50）；`refreshTimer` 与 `cursorGuard`（Stop → Start，间隔回到静止时的 2000）；dock 底部 AppBar 占位（只在真有全屏应用时释放，退出时若未占位才重新申请）。
- **只是判断，不改状态**：`DockClamp.OnMove` 与 `Tick`、`GlassPerformance` 与 `SystemInfo` 的轮询间隔、`DockScan` 与 `WindowHealth` 的 parked 间隔、灵动岛与顶栏的让位判断、`reassert` 的恢复分支——这些读 `GameMode.On` 决定本次要不要干活，退出后自然恢复，没有需要还原的持久状态。
- **由自己的节奏恢复**：顶栏 `Suspend/Resume`（停 100 ms 轮询并隐藏，恢复时 `lastKey = null`，由 Tick 按设置重新决定显示）；灵动岛（33 ms 心跳自己 `Show()`）；dock 与卡片（`Step` 与 watchdog 各自恢复）。

本轮唯一改动的实现：

- 灵动岛的 33 ms 心跳原来先调用 `Fullscreen.Update()` 再判断 `GameMode.On`，等于游戏模式里每秒仍在枚举三十次全窗口。把这个判断提到 `Fullscreen.Update()` 之前，游戏模式期间该 tick 只做一次 `Hide` 就返回。实测游戏模式单核 **1.46%**（1.6.86 为 1.67%）。
- 回归实测（热键进出后逐项触发）：悬停 dock 400 ms 内放大、相邻图标随波、气泡正确；`Win+Shift+A` 启动台正常打开与关闭；`Win+Space` 搜索就绪；顶栏 CPU 与时间持续刷新；日历、时钟、系统操作、工作收纳框、常用文档五张卡片全部在位；日志内无 `UI STALL` 与 `STUCK`。

## 1.6.86 — 2026-12-13

退出游戏模式后程序坞发木、悬停要等一秒多才放大，实际是整个 UI 被卡住 3.6 秒。三个原因叠在一起，全部从源头改掉。

- **动画节奏没有还原**：`animTimer` 的间隔在游戏模式里被设成 2000 ms，退出时没有任何地方改回去，于是 dock 每一步动画都要等两秒。现在这个间隔的所有权收在 `GameMode.Changed` 一处：进 mode 设 2000，退出设回静止时的 50 ms（真正的运动仍由显示器刷新驱动接管），`Step` 里不再重复设置。
- **切换发生在输入钩子线程上**：`Ctrl+Alt+G` 由低层键盘钩子触发，`GameMode.Changed` 的处理直接在钩子线程里操作 WinForms 定时器和窗口可见性，而这些调用内部要 SendMessage 回 UI 线程，两边互相等——日志里 `UI STALL` 期间 UI 线程只用了 31 ms CPU 却「无响应」1.5 秒就是这个。dock 与顶栏的处理都改为 `BeginInvoke` 投递回 UI 线程，钩子回调立刻返回。
- **进出游戏模式在动桌面工作区**：dock 底部的保留边是真正的 AppBar（`SHAppBarMessage`），进 mode 时 `ReleaseBottom()` 释放、退出时 `UpdateReservation()` 重新申请，每次都会让 Explorer 重排全部桌面图标，同步等到 3.6 秒。手动开游戏模式时屏幕上并没有全屏应用，不需要让出这条边——现在只有 `Fullscreen.Active` 时才释放，`UpdateReservation` 也只在尚未占位时才申请。
- `DockScan.SetParked(false)` 不再强制唤醒：退出瞬间强制全量重扫会和「所有界面同时重现」撞在同一帧，改为由 worker 自己 1 秒的节奏接手。
- 实测（3840×2160@160Hz，热键进出）：退出后日志只有 `GAME off: priority 32768 restored, workers resumed` 与 `READY dock visible`，**无 UI STALL、无 STUCK**；悬停 400 ms 内完成放大，相邻图标随波放大、气泡正常。

## 1.6.82 — 2026-12-12

游戏模式会把 dock、顶栏和所有卡片一起收起来，于是那个开关按钮也跟着不见了——开着游戏模式反而没法用鼠标退出来。补一个独立的快捷键作为唯一出口。

- `HotkeyHook` 新增第五个槽位 `hotkey-gamemode`，默认 **Ctrl+Alt+G**：游戏模式里屏幕上一个 VineDock 界面都没有时，它仍然可用，因为这个键盘钩子不属于任何窗口。
- 设置 → 键盘快捷键新增「Game mode」一行，可按同一套录制方式改成别的组合；冲突检测补齐到全部五个槽位（原来只比对 spotlight 与 launchpad 两个，mission/fullscreen 与别人撞车不会被拦）。
- 热键动作直接走 `GameMode.SetManual(!GameMode.On)`，与面板按钮、全屏自动检测是同一条状态路径，没有第二条退出分支。

## 1.6.81 — 2026-12-12

游戏模式从「禁止弹窗」按钮换成手动开关，并把游戏里剩下的周期唤醒继续压低。

- 「桌面系统操作」面板最后一行由「禁止弹窗」改为「游戏模式」，状态写「开启 / 运行中」，点击直接 `GameMode.SetManual(!GameMode.On)`；手动与全屏自动两条来源并存（`On = manual || auto`），一方退出另一方仍持有就只写一行 `GAME held by ...`，不动任何状态。
- 删除禁止弹窗的全部实现：`SystemActions` 里的 `ToastKey`/`ToastBannerKey`/`ToastBlocked`/`ToggleToastBlock`，以及卸载程序里「还原系统通知设置」的 `RestoreUserSettings`/`SetDwordIfOff`——它不再写用户的通知开关，卸载自然也不该去动。
- 修掉 1.6.76 的「开了游戏模式两秒又自己回来」：watchdog 只看 `Fullscreen.Active`，手动模式下它不是真，于是每 2 秒把 dock、顶栏、卡片全部 Show 回来。现在所有「要不要让位」的判断统一看 `GameMode.On`（watchdog、reassert、`DockClamp.OnMove`、灵动岛）。
- 补上手动模式下的视觉收尾：watchdog 在游戏模式里额外收起灵动岛，`TopBar.Suspend()` 停掉 100 ms 轮询并隐藏顶栏。实测游戏模式中本进程可见窗口为 0。
- `GameMode` 由全屏判定单独驱动改为双来源后，`Win32.cs` 三处 `GameMode.Set` 全部改为 `SetAuto`，一致性检查也只在 auto 那份上做。
- 再压游戏模式成本（同一台 3840×2160@160Hz 机器实测）：

  | 项 | 1.6.73 | 现在 |
  |---|---|---|
  | 游戏全屏单核 | 3.5%–4.1% | **1.67%** |
  | 内存 | 162 MB | 162 MB |

  - 主循环在游戏模式里把 taskbar 巡逻挪到分支之外（隐藏时没人看得见它巡逻），`animTimer` 从 500 ms 放到 2 s，手动模式的全屏探测走「每两轮一次 `Fullscreen.Update`」。
  - watchdog 在游戏模式里直接返回，不再重复做一次全窗口枚举——这份工作交给主循环的探测。
  - `DockScan` parked 间隔 5 s → 20 s（`SetParked(false)` 会立刻唤醒它，退出游戏不会看到过期图标），`SystemInfo` 游戏中间隔 5 s → 15 s。

## 1.6.74 — 2026-12-12


游戏里 Alt-Tab 出去看一眼再切回来，本来会看到 dock 和顶栏「收一次、放一次」，连着切几次就是一路闪。改成离开全屏后先挂一个 20 秒的宽限，期间切回游戏当作什么都没发生。

- `Fullscreen` 新增 `grace`：全屏应用失去前台时不再立刻 `Release`，而是记下 20 秒后的到期时间，这期间 `Active` 保持为真、优先级保持 idle、所有 worker 继续停着。到期才 `Release("FS off (left fullscreen, 20 s grace spent)")`。
- 回到全屏（无论切回原窗口还是另一个全屏应用）立刻把 `grace` 清零，模式从未退出，也就没有任何收放动作。
- 窗口真的没了（关闭、崩溃、被强杀、被最小化）走 `AppAlive` 判断，立即释放，不等宽限——这是唯一不该等的场景。
- 进入路径收敛成一条：删掉原来 `fs ? 2 : 4` 的退出防抖，退出统一由 `Release()` 负责（清标志、还原优先级、写日志），两侧不会再各自维护状态。
- `VerifyStillActive`（游戏模式下 500 ms 一次）加了 `StillCovers` 轻量几何核对：前台确实是它、且矩形仍覆盖整个显示器，就判为「状态未变」；否则才落回完整 `Update()`。这样前台一旦换成别的窗口，宽限计时立刻开始，而不用等下一次全量枚举。
- 实测（3840×2160@160Hz）：进入全屏 → `GAME on`、优先级 `Idle`；切到记事本 5 秒 → 日志 0 行、仍 `Idle`；切回全屏 5 秒 → 日志 0 行、仍 `Idle`（零抖动）；切出 24 秒 → `FS off (left fullscreen, 20 s grace spent)`、优先级还原 `AboveNormal`、dock 回来；再切回全屏 → 重新 `FS on`；强杀全屏进程 → 3 秒内 `FS off (fullscreen window gone)` 并恢复。

## 1.6.73 — 2026-12-12

游戏接管屏幕时，VineDock 不再和它抢 CPU：新增「游戏模式」，由全屏判定直接驱动，进出都是同一套状态。

- 新增 `GameMode.cs`：进程降到 idle 优先级类（进入时记下原优先级，退出时按原值还原），并让所有周期任务同时停下来——窗口扫描、图标刷新、像素采样、窗口吸附、顶栏轮询。这四件事都在进游戏的一刻发生，出游戏的一刻全部反向，没有一处靠延时遮掩。
- 全屏判定成为唯一入口：`Fullscreen.Update` 的进入/退出都走 `GameMode.Set`，并新增 `Fullscreen.Release(why)` 统一负责「清标志、还原优先级、写日志」——原来 `FS off (foreground changed)` 和 `FS off (foreground hidden/minimized)` 两条退路只清了标志，会让进程停在 idle 优先级不回来，这是这次修掉的真 bug。
- 修掉「游戏被强杀后 dock 永远不回来」：`Update` 遇到前台窗口属于自己时原来直接 return，而游戏崩溃、Alt+F4、被任务管理器结束时前台正好会落到自己身上，于是 `Active` 永远为真。现在这条路会检查全屏窗口是否还在（`IsWindow` + 可见 + 未最小化），不在就立即 `Release`。
- 主循环：游戏模式下 `animTimer` 放慢到 500 ms，并且只调用新增的 `Fullscreen.VerifyStillActive()`（四次句柄查询）而不是完整 `Update()`（枚举全部窗口、读 DWM 属性）。同时停掉 `VsyncDriver`——它会在游戏里按显示器刷新率（160 Hz）回推主循环，全屏独占时 `DwmFlush` 还会把 UI 线程挂住，实测就是那次 `UI STALL begin` 的来源。
- 顶栏：`TopBar.Suspend/Resume` 直接停掉 100 ms 轮询表，而不是让 Tick 早退；恢复由 Tick 自己按设置决定要不要显示，不额外决定可见性。
- `DockClamp`：parked 时整个 Tick 直接返回，不再每 350 ms 枚举全部窗口。另外新增一条语义修正——**前台窗口铺满整屏时不再被它挪动或缩小**，这正是「打游戏时窗口被强制缩小」的来源（`OnMove` 与 `Tick` 都按同一条件跳过）。
- `GlassPerformance` 的 GPU 计数探测（每 3 秒读一次 GPU 引擎，跨进程查询）在游戏模式下 30 秒一次：玻璃面板不在屏幕上，没有降级的必要。
- `SystemInfo` 的通知/媒体轮询从 700 ms 放到 5 s，`WindowHealth` 从 3 s 放到 10 s，`DockScan` 从 1 s 放到 5 s。
- 实测（3840×2160@160Hz，全屏窗口 150 秒）：桌面空闲单核 18.4–19.4%，游戏全屏单核 **3.5–4.1%**，内存 162 MB 保持常驻，优先级 `Idle`。进程停在 idle 类意味着游戏满载时这些唤醒根本拿不到 CPU。没有采用 Windows 后台模式（`PROCESS_MODE_BACKGROUND_BEGIN`）：实测它把工作集压到 32 MB 后，每次唤醒都要重新换入页面，省下的内存换来的是更高的 CPU 缺页开销。
- 1.6.64–1.6.72 为本次定位的中间版（逐项验证 `vsync` 驱动、窗口枚举、GPU 探测、内存裁剪各自的份额），未单独发行。

## 1.6.63 — 2026-12-12

按「周期性任务不该白跑」做了一轮审计，五处重复劳动改成按需计算。

- 实测基线：空闲（光标不在坞上）60 秒消耗 12.64 s CPU，单核 21.1%，整机 1.3%。
- `FileStamp`：每轮扫描对 14 个固定目标各做一次 `File.GetLastWriteTimeUtc`，而这些文件几乎从不变化。改成按路径缓存 10 秒（`VineDockMain.FileStamp`），过期后仍能发现被替换的程序。
- 分类缓存：`DockForm.TryClassify` 每轮对每个目标重跑一次 `File.Exists`、目录判断和 Shell 应用列表查询，结果本不会变。`DockScan` 现在按目标缓存 60 秒，新拖入的目标没有缓存、立即分类。
- 回收站：`SHQueryRecycleBin` 会遍历所有驱动器，原来每 3 秒一次，挂着休眠盘或网络盘时会卡住扫描线程。改成 30 秒一次（`DockScan.Scan`）。
- `refreshTimer`：原来每 2 秒无条件重建整个图标列表，而 `DockScan` 在快照变化时已经会立刻重建。现在只在「快照还没被消费」或「有启动/聚焦动画在跑」时重建，其余时间只做最小化跟踪。
- `WindowHealth`：像素采样的后台线程从 1800 ms 放慢到 3000 ms（白屏修复的延迟多 1.2 秒，无感知影响）。
- 实测结果：同样空闲条件下 11.28 s / 60 s，单核 18.8%，比基线降 11%。
- 定位过程用过的临时统计（主循环每秒 tick 率、顶栏 tick 耗时）在定稿里已全部删除，没有留在代码中。测得主循环空闲 15–16 Hz、单次 1.0 ms（约 1.7%），顶栏 10 Hz、单次 1.2 ms（约 1.2%），两者相加仍不足以解释全部占用，剩余部分在 `DockScan` 的全桌面枚举与 Windows 的窗口合成路径上。

## 1.6.62 — 2026-12-12

- 诊断版：给主循环与顶栏 tick 分别加平均耗时统计，用来确认「占用到底来自重绘还是来自空转」。结论见 1.6.63，统计代码已删除。

## 1.6.61 — 2026-12-12

- 诊断版：给主循环加 tick 率与重绘次数的自述日志，确认空闲时 `busy=0`、`redraws=0`。统计代码已删除。

## 1.6.60 — 2026-12-12

- 首轮优化：`FileStamp` 加缓存、回收站查询降频、`refreshTimer` 改为按快照变化重建、`WindowHealth` 放慢。实测 18.5%（当时光标停在坞上，与基线条件不同，数据见 1.6.63）。

## 1.6.59 — 2026-12-12

键盘模式的起点定稿：光标停在哪一项，就从哪一项开始，已实测确认。

- 1.6.55 删掉的那处真补丁（`KbEnter` 里 `Handles.Count > 0 && false` 恒假、再被 `Math.Max(0, …)` 强行拉成 0）之后，1.6.56 改用 `GetWindowRect` 做换算，方向是错的：本进程被系统当作 DPI 无关进程，`GetWindowRect` 给的是虚拟化后的逻辑矩形，而图标矩形 `items[i].Rect` 是绘制用的 device 像素，两者不同源。1.6.57 回到 `PointToClient`——与悬停命中、点击命中完全同一条路径，只保留这一个来源。
- 1.6.58 临时加诊断日志，取到真实数据 `cur=2441,1881 client=1352,-54 at=-1`：光标确实落在程序坞窗口之外，命中失败是没落中图标，不是换算错误。
- 1.6.59 把日志收窄成「只在没命中任何图标时记录」，正常进入不再写日志。
- 实测：光标停在程序坞第 4 个图标中心按 Ctrl+Alt+Shift+D，日志 `at=3`，放大的是该图标、气泡为「设置」，`dock.log` 新增 0 行。

## 1.6.58 — 2026-12-12

- `KbEnter` 加诊断日志（光标、客户区坐标、命中索引、项数、DPI 比例），用于定死命中失败的根因；确认后已收窄（见 1.6.59）。

## 1.6.57 — 2026-12-12

- 撤掉 1.6.56 的 `GetWindowRect` 换算，回到 `PointToClient`：悬停、点击、键盘模式三处命中从此共用同一份坐标。

## 1.6.56 — 2026-12-12

- 尝试用窗口屏幕矩形换算图标坐标，实机验证为错误方向（原因见 1.6.59），当日回退。

## 1.6.55 — 2026-12-12

清掉全工程扫描到的唯一一处硬补丁。

- `kbIndex = Math.Max(0, items.FindIndex(i => i.Handles.Count > 0 && false));`：lambda 恒假，`FindIndex` 永远 -1，再被 `Math.Max` 拉成 0——表面是「从第一项开始」，实际把意图抹掉了。正确意图由同一方法里紧随的 `kbCursor`（记录光标）与绘制端 `baseX[kbIndex]`（按项定位高亮）互相印证：从光标所在图标开始。
- 改为 `PointToClient(kbCursor)` + `IndexAt`，命中哪项从哪项开始；真正没命中（光标在两行之间或托盘条上）才回退第一项。
- 同一轮扫描确认其余可疑写法都不是补丁：`if (true)` / `if (false)` / `|| true` / 单元素数组取 `[0]` 均 0 处；`== true` 10 处、`== false` 6 处、`!= true` 2 处全部是 `bool?` 可空比较；489 处空 `catch` 与 66 处 `Thread.Sleep` 抽查为外部 API 防御、托盘 UI 自动化的必要轮询。

## 1.6.54 — 2026-12-12

修好「程序坞里的记事本点了报系统找不到指定的路径」。

- 根因：`dock.txt` 里的条目是 `%windir%\system32\notepad.exe`。Win11 在 System32 放的是转发桩（notepad、mspaint、snippingtool 等都这样），启动它本身必然失败；真实镜像在 `WindowsApps`，系统通过 `App Paths` 注册表项指向它。面板里的同一条用的是运行进程的真实路径，所以两处行为不一致。
- 修法：`AppPaths.RealExe(target)` —— 只有当路径落在 System32 / SysWOW64 且同名项在 `App Paths`（先 HKCU 后 HKLM）有一个存在的真实镜像、并且与原路径不同才替换；其余路径原样返回。
- 只在唯一入口 `LoadConfig` 解析 dock.txt 那一行时套用，因此启动、运行中窗口匹配、图标提取三处自动同源；历史配置无需手改，用户拖入原始桩路径也会被同一条规则解析。
- `AddPin` 的去重比较同样走 `RealExe`，避免「已有 stub 行」与「新拖入真身」被当成两个不同条目重复添加。
- 实测：点击程序坞记事本，日志 `TRIGGER click notepad -> C:\Program Files\WindowsApps\Microsoft.WindowsNotepad_…\Notepad.exe`，记事本直接打开、无错误对话框，程序坞中只有一条记事本（运行项与 pin 合并），图标为真实记事本图标。

## 1.6.53 — 2026-12-12

把「进程信息」收成一层：全工程不再靠打开目标进程去问它是谁。

- 新增 `Proc.cs`：统一进程信息层。`Pids / Name / Alive / ByName / Path / Kill / MainWindow / WindowTitle / Session` 全部走 Toolhelp 快照与 `PROCESS_QUERY_LIMITED_INFORMATION`，不需要 `PROCESS_QUERY_INFORMATION`，因此对 UU 这类拒绝查询权限的程序照样能取名字、判断存活、算进程家族。
- 快照带 500 ms 缓存和「查不到就刷新一次」的兜底：一次面板构建只走一遍快照，刚启动的进程也不会漏。
- `Program.SnapshotPids / SnapshotName / KillPid` 改为委托 `Proc`，全工程只留一套实现；`DockForm.ProcessPath` 删除，调用点直接用 `Proc.Path`——原来那段 `Process.MainModule` 回退对受保护进程必然抛异常，是只能失败的死分支。
- 逐个替换第三方进程读取点：`AppVolume`（音量会话取进程名）、`TrayIcons`（托盘窗口归属）、`Win32`（截图浮层 / 外壳表面判定）、`IslandApp`（运行检测与重复岛清理）、`Notifications`（前台进程、播放器窗口标题、抖音空格键）、`SystemInfo`（内存整理枚举）、`VineDockMain`（重复副本清理、开始菜单判定、抖音预热进程、强制退出、进程家族、按 exe 找运行实例）。自启动子进程（镜像引擎、录制器）仍用 `Process` 对象——那是我们自己的子进程，句柄本来有效。
- 结束流程改成按结果判断而不是按返回值判断：先 `WM_CLOSE` 等 2.5 秒；仍在则 `TerminateProcess`；再等 1.2 秒看是否真的消失。MSIX 应用（应用容器）在自身退出过程中会拒绝 TERMINATE 并返回 5，旧代码据此报「有自我保护」，其实进程已经走了。现在只在等完之后确实还活着时才提示，文案改为「该应用拒绝结束，请从它自己的菜单退出」。
- 实测：右键记事本 → 退出，日志 `CLOSE done 记事本 closed by WM_CLOSE`，无拒绝、无提示，面板从（5）变（4）；右键 UU 仍 `killed=4 denied=0 alive=0`；右键文件资源管理器仍灰显「Windows 保护进程，无法结束」。

## 1.6.52 — 2026-12-12

找到「UU加速器关不掉」的真正原因并修好：不是权限，是用错了 API。

- 根因：`CloseApp` 用 `Process.GetProcessById(pid)` 取进程再 `Kill()`。这个调用要 `PROCESS_QUERY_INFORMATION`，而 UU 这类受保护进程会拒绝它 —— 于是 `GetProcessById` 自己就抛「拒绝访问」，`Kill()` 从来没有执行过；异常又被空的 `catch { }` 吞掉，界面看起来就是「点了没反应」。上一版把它当成「内核自我保护」是判断错了。
- 修法：换成不需要目标进程句柄的 Toolhelp 快照。`SnapshotPids()` 判断存活与「是否真的死了」、`SnapshotName()` 取进程名（`ProtectedClose` 与 `CanEndApp` 共用），都不再依赖 `GetProcessById`。
- 强制结束改走 Win32：`OpenProcess(PROCESS_TERMINATE)` + `TerminateProcess`，失败时带回真实错误码（5 = 真被拒），不再从 .NET 异常里猜。
- 等待循环与结束后的存活统计都改用同一份快照，避免「一个 pid 一次快照」的开销。
- 实测：右键 UU加速器 → 退出，日志 `CLOSE force pid=… uu / uu_ball / uu_launcher / uu_cloudsyn` → `CLOSE done UU加速器 killed=4 denied=0 alive=0`，四个进程全部结束，面板标题从「全部后台应用（7）」变为（6），UU 行消失。

## 1.6.51 — 2026-12-12

把「结束失败」从沉默改成可见。

- `CloseApp` 逐个环节写日志：请求时的有效窗口数与 pid、`family=n [pids]`、每个 pid 的 `force` / `protected` / `denied err=N`，收尾写 `killed/denied/alive`。
- 失败时用 `ScreenCapture.Toast` 直接告诉用户：有进程拒绝结束 → 「该应用有自我保护，请从它的托盘图标退出」；命中外壳进程 → 「属于 Windows 外壳进程，不能结束」；`family` 为空 → 「没有可结束的进程」。
- 这三条都不再让点击变成静默。

## 1.6.50 — 2026-12-12

两件事：清掉启动台里整块「不常用抽屉」死代码；把「右键退出没反应」这条链路改成看得见原因。

### 抽屉死代码

`DrawerVisible` 恒为 `false`，因此顶部抽屉条从不绘制、也从不接收点击，但它的整套实现还在：拖拽落点、左键打开、悬停高亮、`DropKind.IntoDrawer` 分支。

- 删 `DrawDrawerBar(Graphics)` 整个方法（59 行）与调用点。
- 删 `DrawerVisible`、`DrawerRect` 两个属性，`drawerHover` 字段。
- 删 `DropKind.IntoDrawer` 枚举值，以及它的三处消费者：拖拽落点判定、`OnDragDrop` 的 `case`、`OnDragOver` 里「进抽屉就不滚动」的判断（该判断恒真，块体展开）。
- 删左键打开抽屉的整块、右键空白处条件里的抽屉项、鼠标移动里 `flag != drawerHover` 这一项。
- 行数 4074 → 3898（−176），主程序 1,507,840 bytes。

### 右键退出没反应

日志取证：`CLOSE request C:\Windows\explorer.exe handles=1` 反复出现，后面既没有 `CLOSE force` 也没有任何失败记录 —— 两处都在吞错。

- `CanEndApp` 原来只要「有窗口句柄」就判定可结束，于是 explorer 这种受保护进程也拿到了「退出」；点下去被 `ProtectedClose` 拒绝，界面毫无反馈。现在按窗口所属进程名判断：`explorer` / `dwm` / `winlogon` / `csrss` / 外壳宿主一律视为不可结束。
- 不可结束的行仍给菜单，但「退出」灰显，下面一行写明「Windows 保护进程，无法结束」—— 把「点了没反应」换成「明确告诉你为什么」。
- `CloseApp` 的空 `catch { }` 全部改成记录：请求时写有效窗口数与 pid、算出进程家族后写 `family=n [pids]`、每个进程写 `force` / `protected` / `failed`（含异常类型与消息）。
- 新增 `ProcessNameOf(uint)`，`ProtectedClose` 判定与 `CanEndApp` 共用同一份名单。

实机验证：右键「文件资源管理器」→ 菜单为「文件资源管理器 / 退出（灰）/ Windows 保护进程，无法结束」；右键「记事本」→ 点「退出」，日志依次出现 `valid=2 pids=38220`、`family=1 [38220]`、`force pid=38220 Notepad`，进程随即消失。

### 顺手发现（未改，留给下一轮）

程序坞里「记事本」条目的 target 是 `C:\Windows\system32\notepad.exe`（Win11 的转发桩），启动会弹「系统找不到指定的路径」；而面板里的同一应用 target 是 `WindowsApps\...\Notepad.exe`。两处扫描源不一致。

## 1.6.49 — 2026-12-12

清掉启动台里恒不成立的 `Page.Windows` 分支，`Page` 枚举与 `page` 字段一起删除（不是隐藏，是真的没有了）。

- 取证：`page` 只在构造与 `SwitchPage` 里赋值，而 `SwitchPage` 的唯一调用点本身就传 `Page.Apps`，两处 `new MissionControl(...)` 传的也是 `Page.Apps`，所以 `page` 恒等于 `Page.Apps`。
- 6 处 `if (page == Page.Apps) { … }` 整块展开（块体左移一层、删掉 if 行与配对花括号）：`ContentArea`、`Shot` 的裁剪区、`DrawHeader`、`DrawFooter`、`OnMouseWheel`、`MoveSelection`，文件 4092 → 4074 行。
- 条件里残留的常量项按序剥除（先 `this.page == …` 再 `page == …`）。
- 展开后不可达的第二个 `return new Rectangle(64, 110, …)` 删除；空的 `DrawFooter(Graphics)` 与其两处调用、`pFoot` 计时统计一并删除。
- `Rectangle rectangle = ((page == Page.Apps) ? PanelClip : ContentArea)` 简化为 `PanelClip`；背景色三元简化为固定 `Color.FromArgb(2, 0, 0, 0)`；`flag2` / `backdropForApps` 这段只在换页时才 hide 的逻辑与 `else` 分支整体删除，字段 `backdropForApps` 移除。
- 删 `SwitchPage(Page next)` 整个方法、`private enum Page`、`private Page page`；构造改为 `MissionControl(bool prewarm = false)`；调用点改 `new MissionControl()` / `new MissionControl(true)`；`RefreshLaunchpadGrid` 里的 `current.page != Page.Apps` 条件项去掉。
- 编译 0 错误 0 警告（过程中由 `&&` 替换多出一个右括号，CS1012/CS1525，当场修正）。主程序 1,508,352 bytes（比 1.6.48 小 1,024），安装包 6,142,976 bytes。
- 实机验证：启动台正常打开（标题「应用」、分类行、8 列网格、图标与名称齐全）；键盘输入 `edg` 搜索只剩 Microsoft Edge 并连带文件名结果；关闭再打开后搜索状态正确重置。面板玻璃区采样与 1.6.46 一致，无渲染回归。

## 1.6.48 — 2026-12-12

- 「全部后台应用」的右键菜单补上应用名标题与分隔线，和菜单栏的下拉一致；同时让锁定真正生效：锁定的行右键不再弹「退出」。原来 ✕ 在锁定时会隐藏，改成菜单后这一层保护漏掉了，现在补在 RightClick 闭包里判断。

## 1.6.47 — 2026-12-12

删掉「全部后台应用」面板里所有 ✕ 按钮，结束应用改走右键弹出菜单（原生下拉形式）。

- 标题栏右上角的 ✕（关闭面板）：整个 RowKind.Chip 行与点击代码删除，刷新按钮移到标题栏末端。
- 每张卡片右侧的 ✕：DrawGlassApp 里的删除字形绘制、ExtraRect / ExtraVisible 命中、OnMouseUp 里 AppRow 的 Extra 分支全部移除；PanelRow.ExtraVisible 字段一并删除。
- 新增 PanelRow.RightClick，GlassPanel.OnMouseUp 增加右键分支：右键落在带 RightClick 的行上交给该行处理。
- AppsRows 用 
row.RightClick = () => ShowAppMenu(...) 取代原来的 
ow.Extra；菜单复用 MenuPopup（与顶栏、程序坞同一个下拉），内容为应用名 + 分隔线 + 退出。CanEndApp 仍然决定有没有这个入口：结束不了的进程不给菜单项。

## 1.6.46 — 2026-12-12

清掉三项结构性补丁：z 序不再由各模块各自抢、固定等待改为等真实信号、删掉恒为 false 的死开关。

- 新增 `ZOrder.cs`：z 序的唯一裁决处。窗口只声明自己属于哪一层（`LayerDock` 100 / `LayerPopup` 200 / `LayerOverlay` 300 / `LayerChrome` 400），由 `Settle()` 一次决定并执行，**低层窗口不会被抬到更高层可见窗口之上** —— 这条规则消掉了两个模块互踢，而不是用定时器把互踢盖住。`DockForm.KeepOnTop` 改为 `Need + Settle`。
- 顶栏归 `LayerChrome`：它必须压住启动台（既有设计），程序坞则被启动台压住；两者不再同层。
- 启动台打开时删掉 `TopMost = true` 之后重复的 `KeepOnTop(current)`（同一窗口抬两次，每次都让整屏重新合成一次）。
- `Raise` 增加 `WS_EX_TOPMOST` 校验：原来只看 `GW_HWNDPREV`，一个非 TOPMOST 窗口也会被判成「已在最上」而漏抬。
- 音岛 `ForceTopMost()` 由裸 `SetWindowPos` 改为走 `ZOrder`（原来每 900 ms 无条件重排一次），5 个调用点语义不变。
- 三处「蒙时间」改为等真实信号：面板预览快照等首帧 `Paint` 而非固定 120 ms；LocalSend 多播收集改为「对端数量不再增长即继续」（上限 1.2 s）；`--wait` 改为等单实例锁真正释放（上限 8 s），不再固定 2500 ms。
- 删除恒为 false 的死开关 `AutoHideOn`（两处赋值都是 `= false`，5 处 `ShowDockOn && !AutoHideOn` 等价于 `ShowDockOn`）。
- 修 `IslandApp.Start()` 的真隐患：原来先置 `SuppressBuiltIn = true` 再启动外部岛，若 exe 不存在或启动失败就直接返回 —— 内置岛被抑制、外部岛没起来，结果没有音岛。现改为「确实要启动时置位、`Available` 为假直接返回、`Process.Start` 失败回滚」。

## 1.6.45 — 2026-12-12

- z 序收口的中间版，代码并入 1.6.46 一并验收；对外以 1.6.46 为准。

## 1.6.44 — 2026-12-12

修「截图时程序坞和顶栏一直闪」，改的是判定与 z 序归属，不是延迟或隐藏之类的遮掩。

- 先取证再动手：日志里 `FS on` / `FS off` 每次截图各出现一次；用探针打印前台窗口，拿到真正的前台是 **VineDock 自己的截图遮罩**（`proc=VineDock`、`title=VineDock 截图`、全屏 2560×1440）。遮罩与程序坞、顶栏同为 TOPMOST，而遮罩每 450 ms 调一次 `ScreenCapture.RaiseTopmost`、程序坞看门狗每秒调一次 `DockForm.KeepOnTop`，两边互相把对方抬到自己上面，每抬一次 DWM 就要把半透明遮罩和它下面的层重新合成一遍 —— 这就是「一直闪」。
- 修法一：`Capture.EnterCapture()` / `LeaveCapture()` 在遮罩出现时，把本进程所有仍在 TOPMOST 的窗口（程序坞、顶栏、灵动岛面板、菜单）用 `SetWindowPos(HWND_NOTOPMOST)` 降到遮罩之下；遮罩自己按标题排除，保持在最上。遮罩关闭后由每秒看门狗自动把它们抬回，不需要额外的恢复清单。
- 修法二：`DockForm.KeepOnTop` 在截图期间直接返回，不再与遮罩争顶。闸门用 `Capture.Capturing` 实时查询「是否存在可见的 ScreenshotOverlayForm」，不用一次性标志 —— 万一某次截图没走到关闭路径，也不会让顶栏永久沉到别的窗口下面。
- 顺带修正 `Win32.Fullscreen.Update`：截图 UI 与外壳表面（通知中心）被识别时改为**保持现状**，不再强制把 `AppInFront` / `Active` 置 false。原来那样会在前台窗口于遮罩与工具条之间切换时反复翻转，程序坞跟着一收一放。
- 新增 `Win32.Fullscreen.IsCaptureOverlay`：`WS_EX_LAYERED|WS_EX_TRANSPARENT` 且覆盖整屏的窗口视为捕获覆盖层。这是第三方截图工具（Snipaste、PixPin）的通用特征，不依赖随时会变的进程名单。
- 编译 0 错误 0 警告；主程序 1,505,792 → 1,506,816 bytes，安装包 6,139,904。实机 1.6.44 已装，启动、程序坞、顶栏、灵动岛正常。

## 1.6.41 — 2026-12-12

第四轮：把三个「从未实现、却散落在二十多处判断里」的 Launchpad 半成品整体摘除，不留空壳、不留恒真恒假分支。MissionControl.cs 4,729 → 4,093 行（-636 行），编译警告 7 → 0。

- 窗口卡片页（Page.Windows + List<Card> cards + LayoutCards / QueueCapture / DrawCards / ActivateCard + cardShot 预抓图）：cards 全文件没有一处 Add、没有一处 new Card，这一页永远空白。整页连同分页状态 Page/page、SwitchPage、两段分页控件（segments / segmentHover / segmentFont，命中区恒为空矩形、从未绘制）一起删除，DrawTiles / LayoutTiles / HitTest / OnMouseUp / OnMouseDown / ProcessCmdKey / OnMouseWheel 里的 page 判断逐处展平到唯一分支。
- Launchpad 文件夹（Tile.Folder / Tile.Members + DrawFolderIcon / DissolveFolder + TileDate 聚合、网格指纹聚合、图标缓存 folder 分支）：Folder 从未赋值，因此「拖两个图标叠成文件夹」只往 LaunchpadFolders 表写数据、界面上永远看不到文件夹，属「数据层通了、显示层没接」。聚合图标、文件夹右键组（Open Folder / Rename / Dissolve Folder）、拖拽 IntoFolder / MakeFolder 落点与提示框、拖拽幽灵图、ReorderTiles 的成员展开一并删除；拖到另一个图标中心区现在与拖到边缘一致，都是插到它前面或后面。
- 置顶行（Tile.PinRow + pinBand / pinNoIcon + DropKind.Pin / PinBefore / PinAfter / Unpin + TogglePinRow + 右键 Pin to Top Row）：PinRow 从未赋值，置顶带恒为空矩形，那三条落点与分隔线永远画不出来。置顶带布局、命中、高亮、右键项全部删除，LayoutTiles 简化为单一网格。
- 保留并明确接线的是「不常用」抽屉：它复用 LaunchpadFolders 存 "不常用"，靠 ShowFolder / DrawFolderPanel / CommitRename / InFolder 实现，属于真功能，本轮把这 6 个方法从备份原样恢复，没有跟着删。
- 版本一致性：AssemblyInfo 与安装器 / 卸载器版本串同步到 1.6.41。
- 编译 0 错误 0 警告；主程序 1,514,496 → 1,505,792 bytes，灵动岛 1,513,984 → 1,505,280 bytes，安装包 6,155,264 → 6,137,856。
- 实机 1.6.41：vversion.txt 正确；启动台标题「应用」、8 列网格、右上排序菜单，标题栏不再有分页控件；三卡与程序坞正常。

## 1.6.40 — 2026-12-12

第三轮：清掉 6 条「开关没接线」的界面残留，编译警告 13 → 7。

- 顶栏菜单的 MenuEntry.TextColor：注释写着「fulfilled by the island power menu」，但全项目没有任何一处给它赋值，绘制时永远走 `?? text` 的兜底。字段与其兜底一起删掉，行文字色直接取主题色。
- MenuPopup.dark：注释写着「island power menu forces dark」，实际只有 Redraw 里 `!dark && Theme.Light` 一处读取、从未置位 —— 也就是说所谓「强制深色」从来没有生效。删掉字段与该条件，菜单明暗如实跟随主题。
- TopBar.Hit.RightClick / DoubleClick：两个 Action 从未被任何调用方赋值，OnMouseUp / OnMouseDoubleClick 里 `!= null` 的判断永远不成立。删掉两个字段与两处分支，右键在顶栏直接返回、双击只剩「空白处最大化前台窗口」这条真逻辑。
- 控制中心 CcTile.Tall：注释「spans two rows (Now Playing)」，但从未赋值，四处判断（循环尺寸 / 拖动改高 / 绘制取高 / 编辑标签）恒走「不跨行」。四处改成按 size 位判定（`size & 2`），行为与之前完全一致，字段删除。实测控制中心「未在播放」高磁贴仍正常跨两行。
- DownloadsFan 的 CS1690：性能统计里 `f.drawMax.ToString()` 触发「引用封送类字段」警告，改为先取局部副本再格式化，统计值不变、警告消失。
- 编译 0 错误，警告 13 → 7；主程序 1,515,008 → 1,514,496 bytes。
- 实机 1.6.40：vversion.txt 正确、桌面三卡与程序坞正常、控制中心磁贴与滑杆正常、驻留 192 MB。
- 剩下 7 条全部在 MissionControl 的对象模型上，且不是「忘记赋值」而是「功能从未实现」：`List<Card> cards` 在整个文件里没有任何 `cards.Add`、也没有任何 `new Card`，窗口卡片列表永远为空；Tile.Folder / Members / PinRow 是 Launchpad 的「文件夹 / 置顶行」，同样没有任何赋值点，却散落在 20 多处拖拽与绘制判断里（其中三处 `foreach (tile.Members)` 一旦执行就是空引用）。删这三项等于把「窗口卡片页 / Launchpad 文件夹 / 置顶行」三个未完成功能整体摘除，需要你定是「删掉」还是「补全」，我不擅自动手。

## 1.6.39 — 2026-12-11

第二轮死代码清理：不再靠正则猜，改成从编译产物反射拿真实方法表，再回源码核对引用，逐个确认后删除。

- 死方法 48 个（546 行）：AudioOut.DefaultInputName、DockForm.AverageLuminance、DockScan.ScanNow、DownloadsFan.IsDownloads、Win32.Fullscreen.Quns、IconChoice.AddMenu / CustomPath、IconPack.InstallPack / RemovePack、IconWorker.IsPending、LyricsService.IsPending、LaunchpadFolders.SetMany、LaunchpadUsage.ShouldAutoFile、LiquidGlass.DrawCardHighlightAndRim、MediaFeed.DouyinInfo / DouyinRunning、Mirror.SinceStartSeconds、MissionControl.PrewarmSoon、Pwa.ActivateWithArguments / IsSafeLink、ScreenCapture.HideGameBarStatusWidget、SetThemePicker.Third、SettingsForm.IsSettingsWindow、ShelfPanel.CloseWidgets、SystemInfo.BatteryPowerText / UpdateBatteryRate、TaskbarControl.PeekShow、Tokens.Linear / EaseOut / EaseInOut、TrayIcons.SetSelected、Typography.DrawTabular、VineWidgetApp.ToggleBoard、WindowFullscreen.IsDisplayFullscreen、Config.KnownClockStyle、Ink.DrawRound / MeasureWrap / WrapExact、LayoutFit.StackHeight / TwoColumns、LunarCalendar.DateText、Metrics.FormatGb、VineWidget.Program.SetStartup、SystemActions.LockSession / SleepComputer、WidgetBoard.DrawResizeGrip / ShelfRequiredHeight / ShelfRowsFit。全部核对过：源码里除定义外零引用，也没有字符串反射调用。
- 连带清掉 12 个因上面删除而变成孤儿的字段：Capture.recSession、MissionControl.spareTimer、Notifications.lastDouyinShown、SystemInfo.BatteryRateMw / BatteryRateKnown / batteryRateBusy / batteryRateAt、TaskbarControl.peek / peekTimer。
- 删掉整条「Ctrl+Alt+T 窥视任务栏」死链：常量 DefaultTaskbar、字段 TaskbarPeek（从未赋值，热键按下去没有任何动作）、taskMods / taskVk 解析与分支，主循环里 !peek 这个恒 true 的条件也去掉。
- 删掉 MouseHookHost.cs 整个文件（210 行）：它唯一的调用方是老看板，老看板 1.6.38 已删，全项目零引用。全局鼠标钩子 WH_MOUSE_LL 的代码彻底不在工程里了。
- 删掉 Spotlight 的空 Dispose 与它的调用行：这个类没有持有任何需要释放的资源。
- 编译警告 17 → 13，主程序 1,529,856 → 1,515,008 bytes（-14,848），安装包 6,185,984 → 6,156,288。
- 实机 1.6.39：vversion.txt 正确、桌面三卡与程序坞正常、widgets-shown 7.7 秒、驻留 188 MB。
- 剩下 13 条警告是模型字段从未赋值（MissionControl.Card / Tile、MenuEntry.TextColor、MenuPopup.dark、TopBar.Hit.RightClick / DoubleClick、Panels.CcTile.Tall、DownloadsFan.drawMax），删它们要连带改跨文件的读取逻辑，属于下一轮的结构性清理。

## 1.6.38 — 2026-12-11

把上一版留的「开关没接线」和 2,056 行死代码一次清掉，全部按原生实现改，不留补丁。

- 删 VineWidget.WidgetBoard.suppressActionHits：这个字段从定义到删除没有一处置为 true，10 处判断（2 处 return、2 处 continue、3 处 if 包装、1 处单行 if、2 处复合块）恒走「不抑制」分支。逐处解包后字段与判断全部消失，点击热区登记逻辑保持原行为。
- 修 NightLight 的开关没接线：sRunning 从不置位，导致 NeedsRead 恒 true，控制中心每打开一次就排一次后台注册表读。改成三条真条件——用户存过本地值不读、已经从 Windows 读到过不读、正在读不读；ReadActual 加真正的防重入（进入置位、finally 复位）。
- 删老看板 VineDock.WidgetBoard（1,357 行）：整块 Form 已不在启动路径，却还挂着 WH_MOUSE_LL 全局鼠标钩子、40ms 轮询、恒 true 的 ShelfIsList、两个从不被调用的 DrawResizeGrip / ShelfRequiredHeight，以及 --widgets-shot 的旧实现（实际入口早已换成 VineWidgetApp.Shot）。连 ClockOverlay 一起删。
- 把仍被活代码使用的桌面小组件总开关从窗口类里搬出来：WidgetCfg.IsOn / WidgetCfg.Toggle（原先挂在这块老看板的静态成员上，控制中心与控制面板共 4 处调用），语义不变，只换归属。
- 再删 5 个零实例化类型：CountdownItem / CountdownCfg / HolidayCountdown / CountdownEditor / ShutdownTimeForm（全项目只有定义，没有任何 new），以及 WidgetCfg 里 20 多个无引用的顺序 / 角落 / 可见性 / 缩放成员。
- Widgets.cs：2,187 行 → 130 行，只留 WidgetCfg（开关）与 Lunar（月历农历，仍被月历卡片使用）。
- 编译 0 错误；主程序 1,566,208 → 1,529,856 bytes（-36,352），安装包 6,257,664 → 6,185,984。
- 实机 1.6.38：vversion.txt 正确、桌面三卡（23:54 时钟 / 2026 年 12 月月历 / 系统操作六行加托盘）与程序坞正常、widgets-shown 7.7 秒、驻留 192 MB。
- 仍留待处理：49 个从未被引用的静态方法（其中 SetCfg / SetUi / SystemInfo 走反射调用，不能盲删）、Spotlight 的空 Dispose 是否泄漏。

## 1.6.37 — 2026-12-11

自查一遍代码，把上一轮改名留下的「补丁写法」换成原生实现，并修掉一个真 BUG。

- 真 BUG：设置窗口最小化后不会留在程序坞。判断用的是标题「完全相等」，而实际标题是 VineDock Settings + 两个空格 + 版本号，永远不相等，于是这张窗口被当成「不该出现在程序坞的自家窗口」直接排除。改成前缀匹配（中英文两种标题都认）。
- 上一轮全局替换是大小写不敏感的，把 MacDock 全替换成了**全大写** VINEDOCK，连根命名空间都变成了 
amespace VINEDOCK（292 处 / 110 个文件），只是靠 Brand.Fix 在显示时把 VINEDOCK 换回 VineDock 兜住。现在按大小写敏感把 382 处恢复成正常驼峰（VineDock），环境变量 VINEDOCK_UNINSTALL_DRYRUN 保留全大写习惯。
- 删掉 Brand.Fix：它存在的唯一理由就是兜上面那个大小写，现在字面量本身正确，它成了恒等函数。4 处调用一并去掉。
- 删掉 IsLegacyDockTarget：旧名去掉后它只会 
eturn false，却还挡在程序坞图标过滤的路径上。方法与其调用一起删除。
- 删掉 Genie.Abort() / Genie.Warm()：两个空方法（精灵动画已移除，只剩壳），连两处调用一起清，省掉每次启动一次无意义的 BeginInvoke。
- StopOtherDockCopies 里的 oreach (string name in new[] { Brand.Slug }) 单元素数组还原成直接遍历 Brand.Slug。
- 体积：主程序 1,566,720 → 1,566,208 bytes（少 512），功能不变。
- 顺带记录两处「开关没接线」但不是 BUG 的地方，留待下一轮：NightLight.sRunning 从不置位（NeedsRead 恒 true，只在未设本地值时多读一次注册表）、VineWidget.WidgetBoard.suppressActionHits 从不置位（10 处判断恒为「不抑制」，删掉可省 10 个分支）。还有两个同名的 WidgetBoard 类（老的整块看板约 1400 行已不在启动路径上）待清理。

## 1.6.36 — 2026-12-11

把「MacDock」这个老名字从整个工程里彻底去掉，不留一处。

- 全量改名：120 个文件、384 处，根命名空间 MacDock → VineDock，构建脚本入口同步为 /main:VineDock.Program 与 /main:VineDock.IslandProgram；两个名字同为 8 个字符，所以主程序 / 灵动岛的体积与改动前一个字节不差。
- 界面文案：设置窗口标题「VineDock 设置 1.6.36」、菜单「退出 VineDock」「关于 VineDock」「登录时打开 VineDock」以及各类提示里的旧名全部跟着换（中文表 57 条、设置页 15 条）。实测截图核对通过。
- 删掉所有旧名兼容代码，不再有任何「去清理老名字」的分支：安装器的 RemoveLegacyMacDock、卸载器的旧名进程 / Run 值 / 计划任务 / Uninstall 键 / 快捷方式 / 托盘匹配、AppPaths 的一次性配置迁移，以及 Brand 里的 OldName / OldFolder / OldTaskGuard / OldTaskAutoStart 四个常量和取用它们的进程名、图标识别判断。
- 系统可见的名字一并对齐：LocalSend 右键菜单键 MacDockLocalSend → VineDockLocalSend，「发送到」里的 AirDrop (MacDock).lnk → AirDrop (VineDock).lnk，调试用环境变量 MACDOCK_UNINSTALL_DRYRUN → VINEDOCK_UNINSTALL_DRYRUN。
- 一次性清掉本机旧名残留（不进代码）：注册表里的 MacDockLocalSend 键、SendTo 里的旧 lnk。
- 复查：代码、构建脚本、清单、README 里 MacDock / macdock / MACDOCK 均为 0 处。中文表里那 17 组「看起来重复」的键经核对是大小写不同的两条（Auto-hide Dock 与 Auto-hide dock），字典用 Ordinal 比较，互不冲突。
- 实测：静默安装 1.6.36 → vversion.txt 正确，主程序常驻约 194 MB，时钟 / 日历 / 系统操作 / 工作收纳框 / 常用文档五张卡全部在位，配置（dock.txt、widgets.txt、液态玻璃主题）保留。

## 1.6.33 — 2026-12-11

把「卸载后还留着的东西」逐项查完并清掉。

- 托盘幽灵记录：Windows 会给每个出现过的托盘图标留一条登记（HKCU\Control Panel\NotifyIconSettings），exe 删了登记还在，缩进托盘「隐藏的图标」里成了死条目。卸载器现在删除指向 VineDock / MacDock / VineWidget 且文件已不存在的记录；路径仍真实存在的条目保留（可能在别的目录还有一份）。
- 开始菜单死链接：安装器把「VineDock 设置.lnk」「VineDock 镜像.lnk」直接建在 Programs 根目录，不在 VineDock 文件夹里，所以以前按文件夹清理时永远删不到。现在连「设置 / 镜像 / 卸载」三个后缀的桌面版与开始菜单版一起清。
- 老版本目录：改名前的 MacDock 4.0.8 装在同用户目录 %LOCALAPPDATA%\Programs\MacDock（约 46 MB，含能独立运行的 MacDock.exe）。卸载器检测到 MacDock.exe 时一并删除。
- 实测（真跑了一遍 1.6.33 的静默卸载）：开始菜单残留 0 条（卸载前 5 条）、D:\VineDock 已删、Uninstall 登记已删、进程 0；托盘 2 条里删掉 1 条幽灵记录，保留那条 exe 仍真实存在的记录（正确行为）。核完已重装 1.6.33。
- 说明：正常退出不留下任何东西（钩子、热键随进程释放，任务栏与桌面图标由退出流程还原）；只有「任务管理器强杀 / 崩溃」这种情况会留下任务栏保留区，重启资源管理器即可恢复。

## 1.6.32 — 2026-12-11

查清并关掉「抢鼠标 / 抢焦点」的系统级来源，卸载程序补齐还原项。

- 全局鼠标钩子（WH_MOUSE_LL）定位与加固：确认它只在老看板 MacDock.WidgetBoard 里安装，正常启动路径（VineWidget.WidgetBoard）根本不装；控制中心与面板的「桌面小组件」开关也早已改为操作新看板，不再创建老看板。钩子本身加三道护栏：全屏检测——有别家进程的无边框全屏窗口在前台时自动卸载、离开即装回（最大化窗口与带标题栏窗口排除在外，避免误判把卡片点死）；线程优先级 AboveNormal → Normal，不再和游戏抢 CPU；回调内异常日志改为 5 秒最多一条，避免异常风暴在输入路径上反复写盘。
- 卡片轮询与钩子同一判定：全屏应用在前台时 PollMouse 直接返回且不再置 hover，游戏里不会因为轮询把一次点击变成卡片弹窗。
- 卸载程序补上两处一直没还原的系统改动：一是「禁止弹窗」卡写下的 Windows 通知开关（PushNotifications\ToastEnabled、Notifications\Settings\NOC_GLOBAL_SETTING_TOASTS_ENABLED），值为 0 时写回 1，原本为 1 或该值不存在则不动；二是 LocalSend 右键菜单项（HKCU\Software\Classes\*\shell\MacDockLocalSend，兼容 Directory / Directory\Background 位置与 VineDockLocalSend 旧名），以前完全没删。卸载流程新增「正在还原系统通知设置…」「正在清理右键菜单…」两步。
- 版本号 1.6.32，主程序 / 灵动岛 / 安装器 / 卸载器四处同步。实测：静默安装后 vversion.txt = 1.6.32，主程序常驻约 190 MB，启动到 run-loop 7.4 秒，dock.log 无 mouse hook 记录（钩子未安装，与设计一致）。

## 1.6.31 — 2026-12-11

安装 / 卸载界面重做成完整的传统向导。

- 安装向导由三页改成四步：欢迎 → 许可协议 → 安装位置 → 完成，顶部加步骤条（已完成打勾、当前步实心高亮、未到灰色），窗口 640×502。
- 新增许可协议页：可滚动的中文条款（授权范围、允许与不允许、第三方组件、数据与隐私、免责声明），必须勾选「我已阅读并接受」才能继续；未勾选时「下一步」禁用，按钮同时按禁用配色变灰（以前只是文字变灰、底色仍是紫的）。
- 新增独立完成页：绿色对勾 + 「安装完成」+ 实际安装路径 + 「立即启动 VineDock」勾选。以前是在进度页上把按钮文字改成「完成」蒙过去。
- 按钮回到传统排布：取消在左下角，上一步 / 下一步（安装 / 完成）在右下角；底栏左侧一行小字「安装到 <路径> · 版本」，窗口底边不再压字。
- 卸载界面同规格重做：三步（确认卸载 → 正在卸载 → 完成），同一套横幅、步骤条与按钮位；勾选「同时删除个人设置」时说明文字转橙色警示；卸载成功后给独立完成页并说明设置是否保留，替换原来的「卸载完成」弹框。
- 两个程序都加了 /SNAP=<目录> 无头快照参数：把每一步窗口画成 PNG 做界面回归，不需要把窗口摆到用户面前。
- 实测：/SNAP 生成 5 张安装页 + 3 张卸载页逐张核对（步骤条状态、禁用按钮、底栏文字均正确）；静默 /S 安装仍照旧可用，vversion.txt = 1.6.31，主程序 1,565,184 bytes / 灵动岛 1,564,672 bytes。
- 主程序逻辑未改动，只改版本号字符串。

## 1.6.30 — 2026-12-11

修「文件拖到程序坞垃圾桶上没反应、拖不进去」。

- 先查通道：确认不是权限或窗口样式问题——手工发起一次真实 DoDragDrop 到垃圾桶，图标放大、出高亮框、显示「回收站」，松手文件进回收站。真因是垃圾桶排在胶囊最末端，右侧还留一段空玻璃，文件释放在这段空白里时命中判定返回 -1，程序坞当成「没拖到东西」静默忽略，看起来就是垃圾桶不收文件。
- 宽容命中：新增 TrashLooseHit，落在垃圾桶右侧、同一高度的空玻璃区也算垃圾桶（左边界留 24 px 余量，垂直上下各半个图标高）。
- 兜底通道：给程序坞窗口挂 DragAcceptFiles + WM_DROPFILES。OLE 拖放遇到 layered + no-activate 窗口时，个别机器上 Explorer 会直接拒绝，这条老式通道不挑窗口样式，落点同样走垃圾桶判定。
- OnDragDrop 取不到落点时回落最后一次悬停项，避免「中途报 Leave、松手落在空处」被当成无效拖放。
- 实测：从资源管理器拖 20 字节 txt 到垃圾桶图标 → 图标放大 + 高亮框 + 「回收站」提示，松手文件进回收站（DeletedFrom 记录正确）；再拖到垃圾桶右侧空玻璃 → 同样进回收站（旧版此处无反应）。
- 图标尺寸、主题配色、卡片布局均未改动。主程序 1,565,184 bytes / 灵动岛 1,563,136 bytes。

## 1.6.28 — 2026-12-11

修「换台电脑装，程序坞里的 Airplay 镜像 / VineDock 设置变成白纸图标」。

- 真因一：安装器写出的默认 dock.txt 把开始菜单路径写死成 `%APPDATA%\Microsoft\Windows\Start Menu\Programs\…`。开始菜单被重定向过的电脑（OneDrive 接管、组策略、另一套用户配置）那条路径根本不成立，坞里只剩一张空白页图标。现在安装时用 SpecialFolder.Programs 求出真实路径再写进 dock.txt。
- 真因二：这两个 .lnk 以前只由主程序首次启动时补建，安装完立刻看程序坞、或 WScript.Shell 被拦的机器上就是空的。现在安装器自己就把 `VineDock 设置.lnk`（--settings）与 `VineDock 镜像.lnk`（--mirror）写好，图标分别指向安装目录的 settings.ico / mirror.ico。
- 真因三：FeatureShortcuts 以前优先用 `%LOCALAPPDATA%\VineDock\bin\VineDock.exe`（1.5 之前的老装法），从旧版升级上来的机器上那里可能只剩空壳，快捷方式被指到不存在的文件 → 白纸。现在优先用当前正在运行的 exe；并且在「快捷方式已一致」的判断里加上目标文件必须存在，不存在就重建。
- 另外：默认 dock.txt 里原本写死了一条本机豆包路径，装到别人电脑上必然是无效条目、也是一张白纸，现在安装时按行检查，不存在的绝对路径直接不写。
- 实测：删掉 dock.txt 再静默安装 1.6.28，生成的 dock.txt 里两条面板项的路径已展开为真实路径；两个 .lnk 由安装器直接产出，target=D:\VineDock\VineDock.exe、args=--settings/--mirror、icon=安装目录 ico，全部存在；程序坞固定区镜像图标正常显示，无白纸。测试后已还原原 dock.txt。
- 主程序 1,563,648 bytes（与 1.6.27 相同，本版只改安装器与快捷方式逻辑）。

## 1.6.27 — 2026-12-11

桌面「系统操作」卡新增「禁止弹窗」一行。

- 卡片第六行：左边标签「禁止弹窗」，右边是同一套 pill 按钮，状态直接读系统真值 —— 关闭通知横幅时显示「已开启」，通知横幅开着时显示「开启」，点一下就在两者之间切换并立刻重绘。
- 生效方式写的是 Windows 自己的开关：HKCU 下 PushNotifications\ToastEnabled 与 Notifications\Settings\NOC_GLOBAL_SETTING_TOASTS_ENABLED 同时置 0/1，横幅不再弹出、通知仍进操作中心，不动用户原有的专注助手设置；因为注册表是唯一真值，在系统设置里改过、重装之后卡片显示的仍然是真实状态。
- 布局：卡片行距仍是 52 逻辑、电源托盘从 328 下移到 380，卡片需求高度 410 → 462，六行加托盘在 4K 实测不重叠、不压托盘。
- 实测（3840×2160）：ToastEnabled=1 时按钮显示「开启」、=0 时显示「已开启」，两态截图像素核对一致；点击分发 Id 5 已接入 SystemActions.ToggleToastBlock。
- 已知遗留（非本版引入）：1080p 下系统卡缩放后，除两个输入框外的普通按钮不可见（清理 / 整理 / 退出 / 禁止弹窗），4K 正常。判断是卡片 fit 缩放后按钮区域被 bodyClip 收掉，需单独一轮改卡片缩放，与本次新增行无关。

## 1.6.26 — 2026-12-11

代码清理（只动无用代码，功能零变化）。

- 删除 10 个从未被调用的私有方法，共 174 行：MissionControl.cs 的 AutoFileUnused、BuildCards、IsSystemApp、MoveToFolder、PinnedTiles、ZOrder；ShelfPanel.cs 的 DrawGrip；TopBar.cs 的 OpenSoundPanel、ShowNowPlaying；VineDockMain.cs 的 TryIconCenter。其中 ZOrder 是 BuildCards 的连带死代码（后者删除后它再无调用者）。
- 构建脚本 build-health.ps1 不再用通配 *.cs 把调试工具扫进主程序，改为显式排除 18 个 scratch 文件与独立入口（屏幕探测 bigwin / dispmode / f11test / fs / fs2 / layoutprobe / nav / postmsg / pw / raise / raise2 / rclick / rects / shelfmath、主题实验 TahoeTheme、独立进程入口 IslandProgram 与 MirrorApp、图标工具 MakeMirrorIcon）。源码全部保留在磁盘，需要时仍可单独编译，只是不再进入安装包里的 exe。
- 主程序 1,571,328 → 1,562,624 字节；安装包 6,236,160 字节。
- 已核对：这 18 个文件里的类在主程序中引用数为 0，排除后编译通过；桌面五卡、程序坞、菜单栏、灵动岛、设置页（含异步系统页）、右键面板实测正常。
- 没有动的地方：注释掉的历史代码（保留作设计记录）、重复的 P/Invoke 声明（9–15 份 SetWindowPos 等，合并要靠逐文件试编译，风险大于收益）、using 清理（命名空间名不出现在正文，静态判定误报率高）。调试钩子 --settings-shot 与 click.trigger 仍然保留，它们是无头验收的唯一手段。

## 1.6.25 — 2026-12-11

设置窗口也做成「一个块」：窗口变小，字号、行高、卡片、开关、侧栏宽一起缩小，内容不再被窗口底边切掉。

- 块系数 `SetMetrics.K`：`1.0` = 4K 设计尺寸（也就是你定的基准 1），按 `min(客户宽/1560, 客户高/1060)` 取，**只缩不放**（上限 1.0、下限 0.68，再小就交给滚动条）。所有行高、圆角、卡间距、组标题高、左右留白、阅读列上限都改成经 `S()` 换算的属性，`SetCard.RowH` 同步改为跟随。
- 字体统一缩放：设置页所有文字原本就只走 `SetFont.Text` 一条通路，把块系数并进去，字号按实际点数重新生成，是矢量缩放，不是位图拉伸，缩到 0.68 倍仍然清晰、不会糊字。
- 小控件同比：开关 46×28、步进器 168×30、滑块 230×28、选择器 210×30 全部乘系数，卡片里不再出现「框缩了、控件没缩」。
- 外壳重排：侧栏宽、标题栏高、搜索框、内容视口统一收进 `ShellLayout()`，K 一变就重排；这是之前「侧栏还是 300 宽、内容却按 0.68 排」的根因。
- 重建去抖：窗口拖动时不会每帧重建页面，停手 160 ms 后按新 K 重建一次；异步页（显示器/网络）在数据没回来前跳过重建，避免闪一下空白。
- 窗口变小时不再把内容截断：实机 1055×744 打开设置，侧栏 208、内容列 720、字号 0.68 倍，整页内容一次看全；最大化 2340×1590 时 K=1，比例与 4K 设计完全一致，不再出现「侧栏挤成一条 + 右侧一片空玻璃」。
- 编译 0 error，主程序 1,571,328，安装包 6,243,840，vversion.txt=1.6.25。

## 1.6.24 — 2026-12-11

安装器默认值改成当前这台机器的真实配置；设置页补可见滚动条与最大化上限；全屏热键不再吃掉自家窗口。

- 安装默认值：`installer/Setup.cs` 新增 `EnsureDefaultConfig()`，全新安装时按模板写出 `dock.txt`（1,285 B）与 `widgets.txt`（1,038 B），内容就是参考机的实际配置——glass 主题、独立卡片、左 3 右 2 的五卡位置与尺寸、程序坞 pins、`@island-standalone on` 等全部照搬；用户已有的配置文件不覆盖。`EnsureLightThemeDefault` 兜底值由 light 改为 glass，`VineDockMain.DefaultConfig` 与 `VineWidget/Config.cs` 三处默认 theme 同步改为 glass。实测：把两份配置改名移走后跑静默安装，写出文件与备份逐字节一致（dock 1,285 B / widgets 1,038 B，零差异行）。
- 设置窗口滚动条：页面本来就能滚（滚轮），但没有任何可见提示，窗口一缩就以为内容没了。新增 `ScrollThin` 细滚动条，叠在内容视口右缘，只在页面高于窗口时出现，可拖动、可配合滚轮，颜色跟随文字色。实测 1040×800 窗口下出现细条，滚轮下滚到底后「静音」整行完整、无半行截断。
- 设置窗口最大化：原来最大化直接铺满工作区，但设置页是按固定像素画的（侧栏 300、内容列 1080），铺到 3840 宽就变成「侧栏挤成一条、右侧一大片空玻璃」，看起来像坏了。现在把最大化尺寸限制在设计尺寸的 1.5 倍并居中（4K 下 2340×1590），所有比例保持设计值。
- 全屏热键：`Ctrl+Alt+F` 以前会把前台窗口无条件全屏化，包括 VineDock 自己的设置窗口、程序坞、面板——这些自绘无边框窗口被改成 `WS_POPUP` 会丢边框、内容重排，退出后也难还原。现在 `WindowFullscreen.Toggle` 加了进程判断，属于本进程的窗口直接忽略。实测：设置窗口上按热键尺寸不变（1055×744）；记事本上按热键正常全屏到 2560×1440。
- 编译 0 error，主程序 1,569,280，安装包 6,241,792，vversion.txt=1.6.24。

## 1.6.23 — 2026-12-11

音频轮询在真正静音时降频；顺带给出空闲 CPU 的实测账本。

- `AudioTick`（ClockOverlay 与 WidgetBoard 两处）：连续静音超过 10 拍后把 `audioTimer` 从 80 ms 放到 300 ms（12.5 Hz → 3.3 Hz），一旦出现声音立刻回到 80 ms，音量条仍即时响应。
- 实测（24 核，4K@160Hz，安装版，启动 38 秒后采样）：1.6.22 空闲 20.6% 单核 / 0.86% 全机；1.6.23 为 20.9% / 0.87%。未下降的原因已查明——本机存在 Active 音频会话（`AppVolume.List()` 只统计 state=1），降频条件不成立，该分支只在真的没有声音时生效。
- 隔离测量结论（供以后参考）：关音频轮询省 3.4 点、关 2 秒窗口重建省 2.4 点、部件心跳 250 ms→5 s 只省 1.4 点；控制中心面板打开时另加约 13 点（16 ms 毛玻璃重绘）。即空闲开销是分散的，没有单点能砍掉一半。
- 顺手清掉了 1.6.22 里为定位临时加的三个环境变量开关（VD_TICK / VD_NOAUDIO / VD_NOREFRESH）。编译 0 error，主程序 1,566,720，vversion.txt=1.6.23。

## 1.6.21 — 2026-12-11

控制中心的缩放改成矢量：字号和尺寸本身乘系数后重建行，低分辨率下不再糊字。

- 1.6.20 的做法是把整张面板当位图缩放（`ScaleTransform`），到 0.6 倍时细笔画会粘连、字符发糊，等于「字体显示不完整」。现在改为把系数乘进 `PanelRow.Scale` 并**重建行**：字号、行高、圆角、间距、图标全部按真实尺寸重新排版，文字由 GDI+ 按实际字号光栅化，缩到 0.6 倍依旧清晰。
- 重建时同步重算面板宽度（`panelWidth = 逻辑宽 × 缩放`），不再出现「行缩了、面板没缩、右侧空一条」。
- 兜底：重建若返回近乎空的面板（行数骤减），自动回退原比例并交给位图保险路径，不会出现空白面板。
- 位图缩放只保留为「四舍五入差几像素」的保险，正常情况下不触发。
- 验证矩阵（无头渲染，物理分辨率真实切换）：4K 基准 580×1234 共 17 行与 1.6.20 完全一致；1080p + 150% 缩放 → 478×1005；1080p + 200% → 477×1006；1080p + 150% + 锚点 300 → 378×786；0.62 倍下 17 行标签（台前调度 / 镜像 / 编辑控制项）全部清晰完整、零截断。编译 0 error，主程序 1,566,720 / 安装包 6,229,504，vversion.txt=1.6.21。

## 1.6.20 — 2026-12-11

控制中心也当成一个块来缩，不再被屏幕底边切掉半行。

- 面板内容总高超过桌面可用高度时，按**单一比例**把整张玻璃面板一起缩小：标题字号、磁贴、图标、行距、圆角、滑块轨道、底部按钮全部乘同一个系数，比例下限 0.3。改的是 `LayoutFinish` 里新算的 `layoutFit`，配 `RenderGlass` 的 `ScaleTransform`。
- 命中测试跟着换算：鼠标悬停、点击、拖动磁贴、拉滑块都把窗口坐标除以同一系数，缩放后点哪个位置就中哪个位置。
- 只对玻璃面板（控制中心 / 全部应用）生效：Wi-Fi、声音、电池这类普通弹出面板本来就矮，不会被误缩。
- 4K 下比例为 1，控制中心外观与 1.6.19 逐像素一致（580×1234，17 行完整）；压到 1080p 高度不足的场景实测按 0.678 整体缩小，16 行全部完整、无裁切。编译 0 error，主程序 1,566,208 / 安装包 6,227,968，vversion.txt=1.6.20。

## 1.6.19 — 2026-12-11

字体回到原样。1.6.18 有两个把字缩小的错误，都是我自己引入的。

- 缩放比的 DPI 口径错了：系统操作卡拿 `needW × DPI` 当分母，4K 满尺寸卡片被判成「太大了 23%」，整张卡连标题一起缩到 0.77。改回与绘制同单位比较（物理宽度直比），4K 恢复 `k = 1`。
- `lastFit` 会跨分辨率残留：手摆布局不进适配分支，从 1080p 切回 4K 后 `lastFit` 还是上次的 0.623，收纳框就按 62% 画，字明显偏小、行距变密。现在手摆路径显式把 `lastFit` 归 1。
- 收纳框的正文高度改回整卡高度：上一版先扣掉 58 标题，1080p 下行预算被砍掉一截，工作收纳框只剩 5 项，现在恢复 8 项。
- 验收方式改为**与 1.6.14 逐像素对照**（同区域裁剪后比对），不再只看「有没有重叠」：4K 系统操作卡、工作收纳框的字号、行距、位置与 1.6.14 一致；1080p 五行 + 托盘、8 项全在。编译 0 error，主程序 1,565,696 / 安装包 6,227,456，vversion.txt=1.6.19。

## 1.6.18 — 2026-12-11

回到原来那个样子：整块从卡片上沿往下排，空白留在底部。1.6.17 把整块改成垂直居中，满尺寸卡片的五行被往下推了 100 多像素，看着不像以前了。

- `contentY` 改回卡片上沿（`r.Y`），标题贴顶、内容紧接、剩余空白落底，与 1.6.14 一致。
- 标题与正文仍是同一变换、同一比例（1.6.17 的块缩放保留），只是不再整体下移。
- 副产物：1080p 的适配比例从 0.553 提到 0.623，字比上一版更大更清楚。
- 真机验收：4K 3840×2160@150% 系统操作卡标题贴顶、五行紧跟、托盘在下，与改造前逐像素一致；1080p 五行 + 托盘完整、标题在顶；回 4K 五卡位置复原（22,53 / 22,331 / 22,795 / 2047,43 / 2039,459）。编译 0 error，主程序 1,565,696 / 安装包 6,227,456，vversion.txt=1.6.18。

## 1.6.17 — 2026-12-11

把卡片当成一个整体来缩放：标题栏、图标、标题字以前是固定 58px 不参与缩放，现在是同一块里的东西，块缩小它们跟着缩小。

- 标题进入缩放变换：原来标题在缩放之外单独按物理像素绘制，卡片缩小到 55% 时标题还是原大，等于白占了 58px，正文被挤掉一截。现在标题和正文共用同一个 transform，比例完全一致。
- 缩放比例改为按整块算：`k = min(卡片宽/设计宽, 卡片高/设计高)`，不再先扣掉 58px 标题。刻度只跟卡片大小有关，和里面有多少内容无关。
- 整块垂直居中：宽度成为约束时，上下余量平分，不再把所有空白堆在最后一行下面。
- 正文裁剪线跟着标题走：`bodyTop = 内容顶 + 标题高 × k`，标题缩放后正文不会画到标题上，也不会被多裁一条。
- 真机验收：4K 3840×2160@150% → 1080p 1920×1080 → 回 4K。1080p 下系统操作卡的标题、五行标签、输入框、按钮、电源托盘一起缩到 0.553，五行全在；工作收纳框标题连同 8 个条目一起缩，一条不少；回 4K 五卡位置与尺寸逐像素复原，系统操作 k=1 完全不变。编译 0 error，主程序 1,565,696 / 岛 1,559,552 / 安装包 6,227,456，vversion.txt=1.6.17。

## 1.6.16 — 2026-12-11

小屏不再重排：切到 2K / 1080p 时保住「左 3 右 2」的排布，整套卡片等比缩小，卡片里面的字和行也跟着缩，框里不再有东西被切掉。

- 排布优先保结构：以前只要缩放比例略小于 1，就把左列最下面几张卡挪到右列，2K 下「左 3 右 2」会变成「左 2 右 3」。现在先把整套等比缩小，排布原样保留；只有缩到 0.45 以下（字已经看不清）才允许折单列或重排。1080p 实测 `fit 0.553` 仍是左 3 右 2。
- 收纳框宽度改为跟其他卡同源：宽度取自 `card-size`，不再取网格 5 列（346）。2K 下右列从 267 宽恢复到 509，与左列 494 基本对齐，不再是一条窄柱。
- 卡片内容跟着卡片缩：字号下限原来卡在 0.86，卡片缩到 0.55 时内容仍按 86% 绘制，底部被裁。现在下限降到 0.45，随卡片一起缩。
- 系统操作卡整体缩放：五行的 52px 行距原来固定，卡片变矮就只剩 3 行（清理内存 / 定时关机 / 桌面图标整理），退出桌面和倒计时直接消失。现在按卡片可用高度算出缩放比，标题、字段、按钮、电源托盘一起缩，1080p 下五行和托盘全部完整。
- 收纳框列表跟着缩：行高固定 30px，卡片矮一半就会丢掉末尾的文件。现在列表也按同一比例缩，文件一条不少。
- 收纳框高度补偿标题：标题行 58px 不缩放，原来的高度补偿少算了这一个标题，导致「压缩包」分组总被裁。改为「标题固定 + 内容按比例」，1080p 下常用文档 138→164、工作收纳框 188→214。
- 真机验收（`dispmode.exe` 实际改分辨率，`rects.exe` 枚举窗口）：4K 3840×2160@150% → 2K 2560×1440 → 1080p 1920×1080 → 回 4K。2K `fit 0.773`、1080p `fit 0.553`，两态都是左 3 右 2、0 重叠 0 越界；回 4K 五卡位置与尺寸逐像素复原（22,53 / 22,331 / 22,795 / 2047,43 / 2039,459），收纳框仍是 340 / 250。编译 0 error，主程序 1,565,696 / 岛 1,559,552 / 安装包 6,226,944，vversion.txt=1.6.16。

## 1.6.14 — 2026-12-11

修掉「换分辨率后小组件重叠」的真因：手摆坐标在新屏幕上越界后又被夹回屏内，以及 DPI 读错导致逻辑画布整整差一倍。这次是真机切分辨率验证的，不是算法推演。

- 根因一（1.6.13 没覆盖到）：卡片位置存在 `card-pos-*`，`free-layout` 默认视为开启，所以五张卡走的是「手摆像素坐标」路径，1.6.13 加的自动排布根本没被使用。换到小屏后 `3070,64` 这类坐标越界，被 `work.Right/​Bottom` 夹回屏内，两张卡就叠在一起。
- 根因二：`Native.GetDpiScale` 用 `GetDpiForWindow`，它跟随窗口创建时的 DPI 上下文，切完分辨率会返回 96，而显示器实际是 144 —— 逻辑画布因此翻倍，位置与尺寸两套坐标系对不上。
- 修法一：`Arrange` 每次先检查手摆坐标在当前画布是否放得下；任一张越界就把本次会话切到自适应轨道排布。**坐标不写回、不清空**，切回大屏立刻复原原布局。
- 修法二：`Native.GetDpiScale` 改为优先 `GetDpiForMonitor(MDT_EFFECTIVE_DPI)`，不受进程 DPI 感知影响，`GetDpiForWindow` 只作兜底。
- 修法三：`de-overlap` 只作用于手摆卡。之前它对所有卡生效，把已经排好的收纳框推到屏幕左下（`681,1018`）。
- 修法四：`ShelfCardHeight` 的内容高度随 `lastFit` 一起缩放，否则桌面文件扫描会把收纳框长回未缩放高度、从底部溢出（1080p 实测溢出 41 px）。
- 真机验收（`scratch\dispmode.exe` 实际改分辨率）：4K 3840×2160@150% → 2K 2560×1440 → 1080p 1920×1080 → 回 4K，四态逐一枚举窗口矩形，全部 0 重叠 0 越界；回 4K 后五卡位置与基线逐像素相同（时钟 22,53 / 日历 22,331 / 系统操作 22,795 / 工作收纳框 2047,43 / 常用文档 2039,459），日志 `dpi=1.50` 恢复、且没有再触发自适应。2K 下自动变「左 2 右 3」，1080p 下 `fit 0.756`。编译 0 error，主程序 1,565,696 bytes / 岛 1,560,064 bytes，安装包 6,227,456 bytes，已静默安装，vversion.txt=1.6.14。

## 1.6.13 — 2026-12-11

把当前这套「左列时钟 / 日历 / 系统操作、右列两个收纳框」的排布固化成新安装的默认布局，同时把「换分辨率会不会重叠」这件事从根上修掉——16 种常见屏幕 × 缩放组合全部零重叠、零越界。

- 新装默认布局：`Config.DefaultLayout` 补上 `calendar`（旧值只有 clock / actions / 两个收纳框，日历被丢到第一个空格），并把 `Config.Load()` 首次运行（配置文件原本不存在）写入审定尺寸——时钟 640×376、日历 876×654、系统操作 640×605，收纳框仍按内容自动贴合。**只对全新安装生效，已有配置一个字节都不动**。
- 重叠根因一（尺寸与位置不同源）：`WidgetBoard.Arrange` 的左/右轨堆叠一直用「网格尺寸」算步进，而卡片窗口实际用的是 `card-size-*` 保存尺寸；手调过的卡一大，下一张就会压在它身上。现在有保存尺寸的卡直接用保存尺寸换算逻辑尺寸，位置与窗口同一份数据。
- 重叠根因二（两列互不知情）：`AvoidY` 只在本轨内避让，左轨放完也没登记到 `occupied`，右轨看不见左边。现在两条轨双向登记。
- 窄屏 / 矮屏策略：新增 `VineWidget/LayoutFit.cs`（纯几何，无 WinForms 依赖）。两列放不下就折成单列；仍然放不下就整体等比缩小（下限 0.22），卡片间距按固定像素预留而不是跟着缩，避免总高溢出一点点。
- 小屏不白缩：放不下时先尝试把左列最低的 1–2 张卡挪到右列再比较缩放比，1080p@100% 因此从 0.56 提升到 0.79，1440p 级别直接 1.00 不缩放。
- 手摆布局换分辨率不再撞车：`widgets-metrics` 变化后的那一次 `SyncCardWindows` 才做避让（只挪真正相交的卡并写回新位置），平时启动不动你的布局；同时补了上 / 左两边的工作区钳制（以前只钳右下）。
- 验收：探针 `scratch/layoutprobe.cs` 直接编译同一份 `LayoutFit.cs`，1024×768 / 1281×720 / 1366×768 / 1440×900 / 1600×900 / 1920×1080@100·125·150% / 2560×1440@100·150% / 2560×1600@150% / 2880×1800@200% / 3440×1440 / 3840×2160@100·150·200% 共 16 组，`overlap 0 / outside 0`，ALL CLEAR。实机（3840×2052@150%）无 fit 日志、五卡位置与改造前逐像素一致（时钟 22,53 / 日历 22,331 / 系统操作 22,795 / 工作收纳框 2047,43 / 常用文档 2039,459）。删掉 `widgets.txt` 模拟全新安装，生成的就是这套默认排布。编译 0 error，主程序 1,564,672 bytes / 岛 1,558,528 bytes，安装包 6,224,896 bytes，已静默安装，vversion.txt=1.6.13。

## 1.6.12 — 2026-12-11

「工作收纳框」也改成一行一条的列表，和「常用文档」共用同一套几何，长应用名不再被省略成「虎牙英雄联…」。

- 起因：这张卡还是 92 px 方块网格，名字宽度被格子卡死（「虎牙英雄联盟助手」只能显示「虎牙英雄联…」），正是「常用文档」在 1.6.5 之前的老问题。
- `WidgetBoard.cs`：`ShelfIsList(shelf)` 由 `shelf == DocsShelf` 改为恒真，两张卡共用同一套列表几何（`ShelfColsFor` 单列、行高 30、行距 2；`ShelfRowsHeight` / `ShelfRowsFitFor` 早就按 shelf 参数化），卡片高度仍由 `PlanShelf` 按内容自动贴合。
- 列表行新增右侧类型列：工作收纳框显示「应用 / 文件夹 / 文件」（新 `ShelfKindLabel`），常用文档仍显示修改日期。
- 手动项补回移除入口：`DrawShelfRow` 增加 `removeId`，行悬停时右侧出现 15 px 的 ×（与原来方块上的 × 同款），点击走 `ShelfRemoveBase` → `RemoveWidgetItem`；常用文档的桌面文件行仍不带 ×（删除走右键菜单）。
- 宽度不再锁网格：`ShelfCardWidth` 的豁免从 `ShelfDocs` 扩到两张收纳卡，拖到多宽就是多宽，不再被吸附到 3 列。
- 验收（实拍）：工作收纳框 8 项全部一行一条、名字完整（YY语音 / UU加速器 / 虎牙英雄联盟助手 / UU远程 / 豆包 / Microsoft Edge / Google Chrome / 夸克），右侧显示「应用」，卡片 439×340 逻辑自动贴合。编译 0 error，主程序 1,559,552 bytes / 岛 1,553,920 bytes，已静默安装，vversion.txt=1.6.12，pid 30436。

## 1.6.11 — 2026-12-11

镜像面板的强调色改为跟随通用四主题，切主题即时生效，不用重开面板。

- 起因：1.6.10 把三页统一成同一个紫，但那是写死的 `Palette.Accent`（110,75,158）。设置页、小组件、控制中心早就是四主题（石墨 / 雪白 / 极光 / 液态玻璃），只有这个面板不跟。
- `MirrorForm.cs`：`static readonly Color Accent = Palette.Accent` 改为 `static Color Accent => SetUi.Accent`（实时读、不缓存），页签、质量三档、主按钮、开关轨道、手机描边、悬停高亮、输入框光标全部跟着主题走。
- 自动字色：新增 `OnAccent`，按强调色的感知亮度（`R*299+G*587+B*114`）判断，>150 用深色字。石墨薄荷 `125,226,196`、极光青 `113,212,219` 自动换深字；雪白 / 玻璃的 iOS 蓝 `0,122,255` 仍是白字——否则薄荷底上的白字会糊成一片。停止态的红按钮固定白字不变。
- 实时刷新：`Poll()` 的状态 hash 掺入 `Theme.Light` 与 `Accent.ToArgb()`，主题一变下一帧就重绘；外部状态由 `SyncTheme()`（`SetUi.Apply(SetUi.ThemeSetting())` + `Theme.Refresh()`）在打开面板时同步一次、运行中每 8 次轮询同步一次。刻意不放进 `ApplyTheme()`——那条是每帧路径，读注册表会拖帧。
- 顺带修掉：`Theme.Light` 只由菜单栏刷新，`--mirror-shot` 或手改 `@theme` 之后打开面板会一直用暗底。现在面板打开时自己刷一次，浅色主题不会再出现深色底。
- 验收：临时改 `@theme` 四态各截一张（截完已还原 `@theme glass`）——石墨薄荷深字、雪白蓝白字、极光青深字、液态玻璃蓝白字，三页同步生效。编译 0 error，主程序 1,559,040 bytes / 岛 1,553,408 bytes，已静默安装，vversion.txt=1.6.11，pid 34856。

## 1.6.10 — 2026-12-11

镜像面板三个页签（iPhone / 安卓 120Hz / 鸿蒙）统一成同一套尺寸与同一主色：切页不再换皮、也不跳位。

- 起因：三页共用一个 `MirrorForm`，但 iPhone 页是老的窄卡片硬编码（212×228 卡、66×108 手机占位、10.6f 字号），另两页是后来的全宽卡片（426×250 卡、172×214 手机占位、9.6f 字号）；配色还按页切——安卓用 green、其余用紫，同一个窗口看起来像三个软件。
- 配色归一：`PaintTabs` 的 `tabAccent`、`PaintQuality` 的 `sel`、`PaintMobileTab` 的 `accent` 三处 `android ? Green : Accent` 全部改为 `Accent`；`Green` 只保留「已连接 / 广播中」状态点语义（`dotColor`、`DeviceCore` 未动）。
- 度量归一：iPhone 页卡片改为与另两页同一尺寸（`Pad` 起、`DW-2*Pad` 宽、`MockH=250`）、圆角 26→20、描边改用 `Stroke`；手机占位 66×108 → 172×214、圆角 13→22；刘海 26×4→44×5；状态环补上与另两页同一枚 52px 空心环（`V(10)` 环宽、`40,46,60`）；状态文字 10.6f→9.8f、设备名 8.8f→7.4f。
- 窗口高度归一：iPhone 页 `620` → `BodyH=858`，与另两页同高（150% DPI 下物理 1287px）；质量三档、主按钮、两个副按钮、①②③ 说明全部改用与另两页相同的 `QualityY / CTAY / SecondaryY / NotesY`。
- 补齐缺行：iPhone 页原先少了另两页的 IP 行与开关行，现补两条只读信息行（`AirPlay 设备名`、`本机地址`，样式与 `Field` 同）占 `IPY / PairY`，补两条只读状态条（`接收服务`、`上屏方式`，样式与 `ToggleRow` 同）占 `Toggle1Y / Toggle2Y`，底部补 ①②③ AirPlay 步骤说明——三页从卡片到说明完全同骨架。
- 命中区同步：`BuildIphoneHits` 的 `name`、质量三档、主按钮、两个副按钮改用新 Y 与同一套宽度算法，点击不漂。
- 验收（`--mirror-shot` 三页实拍）：三页均 705×1287 物理像素（470×858 逻辑），选中页签 / 质量档 / 主按钮同为品牌紫 `110,75,158`，主按钮与说明区三页同 Y。编译 0 error，主程序 1,558,528 bytes / 岛 1,552,896 bytes，已静默安装，vversion.txt=1.6.10，pid 9004（主）/ 46180（岛）。

## 1.6.9 — 2026-12-11

新增「全屏切换」全局快捷键 `Ctrl+Alt+F`，任何窗口都能用，不再依赖应用自己是否实现 F11。

- 起因：F11 一直是透传给应用的，VineDock 从不拦截。所以豆包、Electron/Qt 桌面端、多数播放器里按 F11 没有任何反应——不是按键坏了，是那些应用没实现 F11。
- `Spotlight.cs`（`HotkeyHook`）：新增 `DefaultFullscreen = "Ctrl+Alt+F"`、`FullscreenToggle` 动作与 `hotkey-fullscreen` 配置解析；命中后吞掉这一组合，其余按键照常透传。
- `VineDockMain.cs`：动作实现为「已有强制全屏 → `WindowFullscreen.RestoreAll()`；否则把前台窗口 `WindowFullscreen.Toggle()` 切成无边框全屏」。
- `Settings.cs`：控制中心页 Keyboard shortcuts 增加一行 `Fullscreen`，可在界面里改成别的组合（包括 `F11`——想接管 F11 就填 `F11`，钩子只吞被设定的那个组合）。
- 默认值刻意不是 F11：全局吞 F11 会毁掉浏览器/播放器自己的全屏，Visual Studio 的 F11 还是逐语句调试。
- 验收（真实按键注入 + AttachThreadInput 抢前台）：豆包窗口 `936,388,2851,1856 caption=True` → `-10,0,3850,2170 caption=False`（无边框全屏）→ 再按一次回到 `caption=True` 的普通窗口。编译 0 error，主程序 1,556,992 bytes，已装，vversion.txt=1.6.9，pid 16380。

## 1.6.8 — 2026-12-11

进入全屏时灵动岛也一起隐藏，不再压在视频/游戏上面。

- `MusicIsland.cs`：`IslandForm.Step()` 里 `Fullscreen.Update()` 之后加判定——`Fullscreen.Active` 为真时 `Hide()` 并跳过本帧，岛的 33 ms 心跳照常跑，退出全屏下一帧 `Show()` 自己回来。原先这行代码的注释正好相反（「岛是最高优先级表面，全屏也保持可见」），注释已同步改掉。
- 独立进程 `VineIsland.exe` 与主程序内置副本走同一个 `Step()`，两种模式一并生效；判定用的 `Fullscreen` 类本就在同一程序集内，不需要新的进程间通信。
- 验收（自建无边框全屏探针 `scratch\fs2.exe` 抢占前台）：全屏前岛 `visible=True` → 全屏中 `visible=False` → 探针退出后 `visible=True`。编译 0 error，主程序 1,556,480 bytes / 岛 1,550,848 bytes，已装，vversion.txt=1.6.8，pid 45876 / 41920。

## 1.6.7 — 2026-12-11

修「常用文档卡浮在所有软件上面」：右键菜单或确认框关掉之后，卡片被留在了 z 序最前。

- 根因：WinForms 弹层（`ContextMenuStrip` / 对话框的置顶 owner）关闭时会把 owner 窗提到 z 序顶部。卡片是「桌面层」窗口（`Native.LowerToBottom` + 桌面 owner），被顶上去后就一直压在别的软件上。
- `VineWidget\WidgetCardWindow.cs`：`menu.Closed` 里把卡片重新 `Native.LowerToBottom(Handle)`；`TopMostBox.Show` 返回后同样下沉一次（确认「否」的路径也覆盖）。
- 验收：资源管理器窗口压到卡片位置，卡片完整被遮住、不透明地浮在上面；五张卡 `EX_TOPMOST` 全为 False；编译 0 error，主程序 1,556,480 bytes，已装，vversion.txt=1.6.7，pid 3652。

## 1.6.6 — 2026-12-11

「移到回收站」改成先确认再删。

- `VineWidget\WidgetCardWindow.cs`：右键菜单的「移到回收站」项先弹确认框「要把「文件名」移到回收站吗？」，选「是」才删，默认按钮落在「是」上，可用回车确认、Esc 取消。
- 确认框改用项目里既有的 `MacDock.TopMostBox`（一个 1×1 的置顶不可见窗体做 owner），而不是 `MessageBox.Show(this, …)`：卡片是 `WS_EX_NOACTIVATE` 的分层窗，挂在它下面的对话框会被用户当前的前台窗口盖住，看起来像「点了没反应」。同一套路已在「系统操作」卡的确认框上用了很久。
- 编译 0 error，主程序 1,556,480 bytes，已装，vversion.txt=1.6.6，pid 27348。

## 1.6.5 — 2026-12-11

「常用文档」从方块格子改成一行一条的列表（20 px 类型图标 + 完整文件名 + 修改日期），新增「压缩包」分组，右键把桌面文件移到回收站。

- `VineWidget\WidgetBoard.cs`：新增 `ShelfIsList` / `ShelfColsFor` / `ShelfStepFor` / `ShelfRowHFor` / `ShelfRowsHeight` / `ShelfRowsFitFor`，行高 30、行距 2（步进 32）；`PlanShelf` 与 `DrawShelf` 按「列表 / 方格」两条通路分别度量与绘制；新增 `DrawShelfRow`（hover 圆角 7 淡高亮、图标 20 px、名字按可用宽 `FitText`、日期右对齐 `M/d`）；「常用文档」不再按格子列宽吸附（`ShelfCardWidth` 返回 0），卡片宽度随心拉、高度随行数长。
- `VineWidget\ShellThumb.cs`：新增 `GetIcon(path, px)`，只取 `SHGetFileInfo` 的类型图标，不解码图片（照片与 Explorer 列表一致显示图片类型图标），缓存 key 带 `|type-icon|`，与缩略图缓存分开但共用上限与 misses。
- `VineWidget\DesktopFiles.cs`：分组 3 → 4，新增 `ZipGroup` 与 `ZipExt`（zip/rar/7z/tar/gz/tgz/bz2/xz/zst/iso/cab）；新增 `Invalidate()`，让缓存立即失效。
- 右键删除：`WidgetCardWindow` 在「常用文档」卡上接右键（`ActionAtLocalPoint` → `DeskItemPath`），菜单「打开 / 在文件夹中显示 / 移到回收站」；`WidgetBoard.DeleteDeskFile` 走 `FileSystem.DeleteFile(..., RecycleOption.SendToRecycleBin)`，不弹确认，删完立即 `Invalidate` + `FitShelfCard`，卡片当场缩回。
- `TuneDesktopShelf` 指纹扩到 4 组（7919 / 193 / 31 / 7），桌面新增或删掉压缩包同样触发行数重算。
- 实测：卡片 681×423 → 681×375，列表显示 `.xlsx`「模具设计部项目计划与进度 11/2」、`.docx`「焊接问题 7/25」、`.zip`「VineDock-1.4.92-完整包 12/11」全部完整不被截断；右键菜单三项正常；对自建测试文件点「移到回收站」后桌面消失、回收站出现、卡片 681×423 → 681×375 即时收缩；编译 0 error，已装，vversion.txt=1.6.5，主程序 1,556,480 bytes，pid 43632。

## 1.6.4 — 2026-12-11
### Fixed
- 最大化窗口与程序坞之间那条空壁纸（约 107 px）没有了。根因：`DockReserve` 把底部条带交给 `ABM_QUERYPOS` 之后按它的返回值摆放，而已经隐藏的任务栏（`@hide-taskbar on` 只裁窗口区域，AppBar 仍在）还占着 72 px，shell 就把程序坞的条带**叠在任务栏上方**——于是「任务栏的死条带」夹在窗口与胶囊之间，工作区底只到 1942，而胶囊上沿在 2045。
- 改为把条带钉在屏幕底边（`rc.Bottom = screen.Bottom`），与顶栏钉 `screen.Top` 的做法完全对称，不再理会任务栏的残留预留。工作区底 1942 → 2050（多出 108 px），最大化窗口贴到胶囊上沿。
### Verified
- `build-health.ps1` / `build-island.ps1` 均 0 error；`VineDock.exe` 1,552,384 bytes、`VineIsland.exe` 1,546,752 bytes；安装包 6,200,832 bytes、卸载程序 128,000 bytes；已静默安装，`vversion.txt` = VineDock 1.6.4，进程 VineDock 45148。
- 用自建 `scratch\bigwin.exe`（普通带边框 WinForms 窗口，最大化）验收：工作区 0,36–3840,2050，窗口外框 -11,25–3851,2061（可见底边 2050），像素扫描确认窗口白色底边止于 y=2049、胶囊上沿 y=2070，**缝隙 107 → 21 px**；实拍 3840×2160 中胶囊完整浮在壁纸上。
- 「工作收纳框 / 常用文档 / 时钟 / 日历」等小组件按新工作区重排后位置正常，未被切。
### Note
- 无边框全屏类应用（实测 Electron 的 toolkit-desktop）本来就不理工作区，会盖住整屏；这种情况按既有设计走「真全屏自动隐藏程序坞」，退出全屏后程序坞自己回来，本条不改。
- 桌面图标会按新工作区再重排一次（工作区从 1942 变成 2050），之后稳定。

## 1.6.3 — 2026-12-11
### Added
- 程序坞占位改为真 Windows AppBar。新增 `DockReserve.cs`（照 `TopBarReserve` 的写法，`ABE_BOTTOM` + `ABM_NEW/QUERYPOS/SETPOS`，回调消息 `VineDockDockAppBar`）。程序坞所在显示器的底部条带（胶囊高 + 下边距 + 2）被登记为 appbar，工作区随之下移，**最大化窗口止于程序坞上沿**，不再钻到半透明胶囊下面。
- `ReserveBottom` / `ReleaseBottom` 接管注册与注销：显示程序坞即登记、隐藏或 `@show-dock off` 即 `ABM_REMOVE` 交还工作区；`WndProc` 接 `DockReserve.Message` 的 `ABN_POSCHANGED`，显示器变化或别的 appbar 挪位后自动重贴。
- 找回两个一直是 0 的字段：`dockReserved` / `dockReservedHeight` 现在真的被赋值，`FitCanvas` 里「自身预留不能把自己顶上去」那段补偿终于生效（任务栏可见时程序坞仍贴屏幕底边）。
### Changed
- 同一显示器上重复调用 `DockReserve.Set` 会先比对条带矩形，没变就不重复 `ABM_SETPOS`，避免每条 `WM_SETTINGCHANGE` 都让 Explorer 重排一次图标。
- 底部条带的底边取 `ABM_QUERYPOS` 的返回值，任务栏可见时程序坞的占位条带挂在任务栏上沿而不是压住它。
### Verified
- `build-health.ps1` / `build-island.ps1` 均 0 error；`VineDock.exe` 1,552,384 bytes、`VineIsland.exe` 1,546,752 bytes；安装包 6,200,832 bytes、卸载程序 128,000 bytes；已静默安装，`vversion.txt` = VineDock 1.6.3，进程 VineDock 11912。
- 工作区实测：屏 3840×2052、工作区底 1942（让出 110 px）；WPS 最大化后窗口矩形止于 1938，程序坞窗口仍在 1290–1440 那条，实拍 3840×2160 里胶囊完整浮在壁纸上方、玻璃透出壁纸而不是应用的白底。
### Note
- 代价与顶栏一致：工作区真的变小，桌面图标会按新工作区重排一次（启动/关闭程序坞各一次），不会再反复重排。这是 SHAppBar 机制本身决定的。
- 应用若在程序坞启动前就已经最大化，它保持原高度，重新最大化一次即贴合；不主动去改别人的窗口矩形（改 zoomed 窗口会让 Chromium/CEF 应用留下黑块或白块）。

## 1.6.2 — 2026-12-11
### Changed
- 设置窗口全页统一度量。新增 `SetMetrics`（RowH 64 / Radius 18 / CardGap 16 / HeadH 36 / HeadGapAbove 26 / HeadGapBelow 10 / RowInset 18 / OuterMargin 44 / ColumnMax 1080），`SetCard`、`SetHead`、`Relayout` 全部读这份值，行高由 56 抬到 64，组标题前后留白 18/6 → 26/10，行与行不再挤在一起。
- 「小组件」页不再是另一套数字。`WidgetSettingsPanel.DrawMyPage` 重写为读同一份 `SetMetrics`：页边 44、列宽上限 1080 居中、组标题（「我的组件」/「设置」）提到卡片之外独立成行、行高 64、圆角 18、卡间距 16，与「通用」「灵动岛」页对齐。
- 卡片不再盖掉液态玻璃渐变。`SetCard` / `SetHead` 原来 `BackColor = SetUi.Content` 且 `OnPaint` 里 `g.Clear(SetUi.Content)`，把内容区一大块矩形刷成不透明底色，渐变到卡片位置就被抹平；现改为 `SupportsTransparentBackColor` + `Color.Transparent` 并删掉 `Clear`，卡片只画圆角底与分隔线，让 `SmoothPanel` 的渐变透上来。`WidgetSettingsPanel` 同样去掉 `g.Clear(BgColor)`。
- 卡片配色统一到 `SetUi.Card` / `SetUi.CardLine` / `SetUi.RowLine`（小组件页原来吃的是 widget 主题的 `t.Surface`，同主题下与设置页不同色）。
### Removed
- 「通用」页「文字大小」整组（标题 + 「界面文字大小」下拉）按用户要求删除。`text-gain` 配置键仍会被读取，只是不再有 UI 入口。
### Verified
- `build-health.ps1` / `build-island.ps1` 均 0 error；`VineDock.exe` 1,551,360 bytes、`VineIsland.exe` 1,545,728 bytes；安装包 6,198,784 bytes、卸载程序 128,000 bytes；已静默安装，`vversion.txt` = VineDock 1.6.2，进程 VineDock 33684。
- 实拍「通用」页 1582×1116：卡片区外能看到粉紫渐变一直延伸，标题在卡片之外，「文字大小」组已消失。
- 实拍「小组件」页 1582×1116：组标题「我的组件」「设置」在卡片外，行高与通用页一致，渐变透出，右侧「桌面上有 5 个」计数正常。
- 实拍「灵动岛」页 1582×1116：组标题「外观」「位置」「独立 App」在卡片外，卡片样式与其余两页完全一致。
### Note
- `SetCard` 由「自刷不透明底」改为透明后，重绘改由父面板负责；静态实拍已确认无残影，滚动时的重绘依赖 `SmoothPanel` 的 `OnPaintBackground`，如后续出现拖影需在 `SetCard.OnPaintBackground` 里改成 `base` 透传。
- `WidgetSettingsPanel` 的滚动条仍画在 `Width-12`，与设置页自带滚动条位置略有差异，尚未统一。

## 1.6.1 — 2026-12-11
### Added
- 「常用文档」小组件自动识别桌面上的文件，并按「文档 / 截图 / 图片」折成三组。新增 `VineWidget\DesktopFiles.cs`：扫桌面顶层（跳过 `.lnk/.url/.ini/.tmp/.dat/.db` 与 `~$` Office 锁文件），按扩展名分文档组与图片组，文件名带 `Screenshot / 截屏 / 截图 / Snipaste / 屏幕截图` 等字样的图归「截图」组，各组按修改时间倒序，4 秒缓存避免每帧读盘。
- 分组标题可点击收起/展开：收起只留标题行（右侧显示「2 个 · 已折叠」与右向箭头），展开显示该组全部文件。折叠状态写 `widgets.txt` 的 `shelf-fold-<棚号>-<组号>`，重启保留。
- 桌面文件格子点击用系统默认程序打开；**没有删除按钮**——这张卡是桌面的镜像，不给误删的机会。
- 卡片高度改成由内容一次算清（`ShelfPlan` / `PlanShelf`）：手动钉住的条目行数 + 未折叠组的行数 + 各组标题，绘制与定高共用同一份计划，不再出现「说 3 行只画 2 行」这类两处各算一遍的偏差。
- 桌面增减文件时卡片自己长高/缩回：每个 tick 比对三组条目数，变化即 `FitShelfCard`，新截图存到桌面马上就能看见，不用重启。
### Fixed
- 卡片底部那条 58 px 空白。`ShelfRequiredHeight`/计划高是从卡片顶端量起的（`ShelfTopPad` 72 已含 58 的标题栏），窗口高却又加了一遍 `HeaderH`，于是最后一行下面永远空出一条。三处定高（`SyncCardWindows`、`ShelfCardHeight`、缩放）去掉多余的 `HeaderH`；`DrawShelf` 的分页判断反向补回（`ShelfRowsFit(r.Height + HeaderH)`），因为 `r` 是从标题栏下沿开始的正文矩形。
- `Config.Save` 的键白名单漏了 `shelf-fold-`，折叠状态写进内存却没落到 `widgets.txt`，重启即丢。白名单补该前缀。
- 绘制行距与计划行距对齐（都用 `ShelfRowStep - 8`），避免每组末尾累积 8 px 溢出吃掉底部内边距。
### Verified
- `build-health.ps1` / `build-island.ps1` 均 0 error；`VineDock.exe` 1,551,872 bytes、`VineIsland.exe` 1,545,728 bytes，两者 FileVersion 1.6.1；安装包 6,199,296 bytes、卸载程序 128,000 bytes；已静默安装，`vversion.txt` = VineDock 1.6.1，进程 VineDock 7260 / VineIsland 44212。
- 实拍「常用文档」681×513 物理像素（= 342 逻辑，正好等于计划高）：文档 2（.docx 真图标）、截图 1（`截屏2026-…`），底部无空白余料。
- 实拍折叠：点「文档」标题后卡片 541→403，标题行显示「2 个 · 已折叠」+ 右向箭头；再点回展开回到 541。
- 实拍启动即折叠（`shelf-fold-1-0=1`、`1-1=1`）：卡片 681×265，两组都只留标题行，证明启动路径的高度与绘制一致。
- 「工作收纳框」681×267 不变形，3 个图标（YY语音/WeGame/UU加速器）正常。
### Note
- 图片名的「截屏」与「截图」是两个词，最初的 `ShotWords` 只有「截图」，导致 macOS 习惯命名的 `截屏2026-…` 落到「图片」组；已补「截屏」「capture」。
- 三组只出现在「常用文档」；「工作收纳框」仍只显示手动钉住的条目（那是用户自己挑的，不该被桌面文件淹没）。

## 1.6.0 — 2026-12-11
### Changed
- 灵动岛去掉播放进度条。它画出来却没法可靠拖动（分层 + 不激活窗口会丢失拖动），只留下一条不会响应的装饰。删除绘制、`AddHit("seek")` 点击区、`ProgressHit()` 与 `lookingAtProgress()`；`OnMouseDown` 里对应的 seek 分支一并去掉，避免留一块看不见的点击热区吞掉点击。两个时间标签从「贴左右两端」改成在控件正上方居中成对显示（`00:11 -03:08`），否则抽出进度条后中间空一大片。
- 灵动岛皮肤改为跟随通用主题。原来它有自己的 `island-skin`（经典/奶油/毛玻璃浅/毛玻璃深/悬浮云），和外观主题完全脱钩。现在 `IslandCfg.Skin` 直接由 `SetUi.ThemeSetting()` 推导：浅色→毛玻璃·浅、深色→经典、极光→毛玻璃·深、液态玻璃→毛玻璃·浅（`PaletteFor` 里再把 alpha 压到 214，让玻璃真的透）、跟随系统按 `WantDark()` 取值。
- 设置 → 灵动岛 → 外观 的「皮肤」选择器改为只读提示「跟随外观主题」。
- 切主题时主动通知独立进程：`SetThemePicker.Picked` 与「个性化 → 浅色」开关都加上 `IslandApp.ApplySettings()`（走 `VineDockIslandReload` 事件 → `ReloadSettings()` → `Reposition()` + `Invalidate()`）。
### Verified
- `build-health.ps1` 与 `build-island.ps1` 均 0 error；`VineDock.exe` 1,546,240 bytes / `VineIsland.exe` 1,540,608 bytes，两者 FileVersion 1.6.0；已静默安装，`vversion.txt` = VineDock 1.6.0，进程 VineDock 9656 / VineIsland 23736。
- 实拍三态：液态玻璃下岛为半透明浅灰、壁纸透出、无进度条、时间居中；临时把 `@theme` 改 `dark` 重启岛后变不透明深黑、白字（经典皮肤），恢复 `glass` 后回到浅玻璃。`dock.txt` 已按备份还原。
### Note
- 旧的 `island-skin` 配置项不再读取，留在 dock.txt 里不影响任何东西。

## 1.5.9 — 2026-12-11
### Fixed
- 收纳框有 9 个条目时只能看到 8 个，第 9 个必须把卡片拉大才出现。列数存在两套算法：定宽用的 `ShelfColsForWidth` 是四舍五入、绘制用的 `ShelfColumns` 是向下取整，某个宽度区间里前者多算一列（说 5 列、只画得出 4 列），于是高度按「少一行」算（9 个 → 4×2 = 8），最后一个被推去第二页。
  - `ShelfColsForWidth` 改为复用 `ShelfColumns`（`Math.Max(ShelfMinColumns, ShelfColumns(w))`），两者同源。代入 `ShelfExactWidth(n) = 102n + 46` 可验证恰好得回 n。
  - `DrawShelf` 改用 `card.Rect.Width`（卡片真实宽度）算列数：`r` 已是减去 20 px 内缩的正文矩形，再交给 `ShelfColumns` 会二次内缩、少算一列，与 `ShelfRequiredHeight`/定宽不同源（9 个碰巧同为 3 行没暴露，10 个就会差一行）。
### Verified
- 穷举校核（独立探针）：条目数 7/8/9/10/12/13/16 × 卡宽 300–1200 逻辑像素，定宽列数与绘制列数一致、所需高度的 `rowsFit` 恒等于 `rowsNeed`，从不进入分页，输出 `ALL OK`。
- `csc exit 0`；`VineDock.exe` 1,547,776 bytes / FileVersion 1.5.9；已静默安装，`vversion.txt` = VineDock 1.5.9，pid 20796。
- 实拍「常用文档」（`shelf.txt` 里 9 条）：681×654 物理像素，4 列 3 行，SayAll／云析／toolknit／UU远程／Clash Verge／Kazumi／KuroCat／VineDock／豆包 全部可见。

## 1.5.8 — 2026-12-11
### Fixed
- 「工作收纳框 / 常用文档」里部分应用显示成文件夹字形（实测 Kazumi）。`ShellThumb.PackagedId` 用 `Encoding.Unicode` 读整个 .lnk，而包标识在链接的 IDList 里是单字节 ANSI 存储，读出来变成「昀氀甀琀琀攀爀」式乱码，正则永远匹配不到；Kazumi 这类 MSIX/打包应用的快捷方式 `TargetPath` 又为空，于是 `IconSource` 返回空、`LoadIcon` 直接给 null，卡片只能画兜底文件夹。
  - `PackagedId` 改为按字节扫描（`ByteWide`），并保留 UTF-16 作为第二遍；实测能取出 `com.flutter.kazumi_wbnnev551gwxy!kazumi`。
  - 新增 `LoadShellItem`：用 `IShellItemImageFactory` 打开 `shell:AppsFolder\<AUMID>` 渲染包图标，与资源管理器一致且不带快捷方式角标。
  - `LoadIcon` 重排为三级：包标识取图 → `SHGetFileInfo` → 最后用系统渲染 .lnk 本身（可能带角标，但真图标优于文件夹）。
### Verified
- `csc exit 0`；`VineDock.exe` 1,547,776 bytes / FileVersion 1.5.8；已静默安装，`vversion.txt` = VineDock 1.5.8，pid 24288。
- 实拍「工作收纳框」：Kazumi 显示其包图标（白底 44×44 原始素材，资源管理器同款），YY语音、WeGame 不受影响；`widgets.log` 无异常。
- 另用独立探针程序验证两条取图路径都可用（包标识 44×44、lnk 32×32），再改主程序。

## 1.5.7 — 2026-12-11
### Fixed
- 「常用文档 / 工作收纳框」缩放时只剩一个图标。`ShelfPageToLast` 在添加条目时把页码写成 `int.MaxValue`，`ShelfPageIndex` 夹到最后一页后**又把夹取值写回**，于是页码长期停在尾页；缩小卡片进入分页时尾页只剩最后 1 个条目（实测 7 个条目、3 列 2 行、`perPage=6`，第 2 页只有 VineDock），放大过程中每一档都在分页，看起来就是「突然只剩一个应用」。
  - 新增 `shelfPageFit` 记录每张卡「一页装得下几个」。`ShelfPageIndex(shelf, pageCount, perPage)` 发现容量变化即把页码归零，缩放后总从第一个条目开始排。
  - `DrawShelf` 只在真正需要分页（`pageCount > 1`）时才用页码，`visible` 加 `Math.Max(0, …)` 兜底，起始下标越界也不会画出空卡。
### Verified
- `csc exit 0`；`VineDock.exe` 1,546,752 bytes / FileVersion 1.5.7；已静默安装，`vversion.txt` = VineDock 1.5.7，pid 44116，主题仍为 glass。
- 实拍「常用文档」卡 528×567 物理像素：7 个条目 3 列 3 行全部显示，列表从「无线麦 SayAll」开始，末尾 VineDock 不再被吞。
### Note
- 过程中曾误判 `ShelfRequiredHeight` 重复计算了 `HeaderH` 并去掉它，实测正文只剩 300，3 行退化为 2 行、第 7 个条目被分页隐藏，已回滚并补注释：「该函数返回正文高，窗口高度仍需加 `HeaderH`」。

## 1.5.6 — 2026-12-11
### Fixed
- 「倒计时 / 定时关机」两个时间框看上去仍是一块白底、不透壁纸。1.5.5 把 `theme.Surface` 从全透明改成 112 alpha 白，在亮壁纸上还是像贴纸。现在改成和同行按钮同一级别的淡色（浅色主题 26 alpha 文字色 / 深色 34），整块底几乎透明，只靠 1px 细描边标出输入区，壁纸直接穿过去。
### Verified
- `csc exit 0`；`VineDock.exe` 1,546,752 bytes / FileVersion 1.5.6；安装包 `VineDockSetup-1.5.6.exe`；已静默安装，`vversion.txt` = VineDock 1.5.6，pid 10996 正常。
- 实拍「系统操作」卡：两个时间框内可见壁纸纹理，与「清理 / 设置 / 整理 / 退出 / 开始」按钮同一材质观感，不再有独立白底。
### Known
- 验证期间把桌面壁纸换成过冷色渐变（`图片\VineDock-壁纸-冷色渐变.png`，原壁纸记录在 `图片\VineDock-壁纸备份.txt`）。当前系统壁纸已回到用户自己的山景照片（注册表指向 `TranscodedWallpaper`），本版未再改动壁纸。

## 1.5.5 — 2026-12-11
### Fixed
- 「系统操作」卡的两个时间框（`00:30:00`、`00:05:00`）是纯白不透明板：`DrawInputField` 用的是 `theme.Surface`，玻璃主题下就是 `255,255,255` 全不透明，贴在半透明卡片上像两张白纸。改为半透明内凹底（浅色 112 / 深色 110 alpha），保留 1px 描边，字段仍读得出是输入框，但底下的壁纸能透上来。
- 时钟数字底板（三块翻页牌）在玻璃主题下原来是 alpha 132、且向白色混 55%，比卡片本身还亮，等于第二层白卡。改为 alpha 104、向白混 42%，牌子和卡片变成同一种材质。
- 卡片白度再降一档：两层白 `96 / 62` → `78 / 50`，可见不透明度约 53% → 45%，雪山、海面、树影都能穿过来。
### Verified
- `csc exit 0`；`VineDock.exe` 1,546,752 bytes / FileVersion 1.5.5；安装包 `VineDockSetup-1.5.5.exe` 6,189,568 bytes；已静默安装，`vversion.txt` = VineDock 1.5.5，pid 42560 正常，主题仍为 glass。
- 实拍：左侧列放大图里两个时间框已不是纯白块，卡片背面能看到山体、树林与水面；时钟三块牌也不再比卡片更亮。
### Known
- 桌面卡片是分层窗口（`UpdateLayeredWindow`），没有 DWM 背景模糊可用，所谓「玻璃」是半透明白纱 + 焦散 + 边缘透镜的合成效果，不是真实的折射模糊。要继续加透明只能继续降白纱，代价是日历里的灰色小字（廿三/初四）对比下降；目前停在 45%。

## 1.5.4 — 2026-12-11
### Fixed
- 同 1.5.5 的输入框问题（先做字段，随后补时钟底板与卡片白度，1.5.5 为最终形态）。
### Verified
- `csc exit 0`；已装到 D:\VineDock，vversion.txt=1.5.4，pid 24812 正常。

## 1.5.3 — 2026-12-11
### Fixed
- 「系统操作」卡的行标签被省略号截断（定时关…）：标签可用宽度 = 卡宽 − 250，而「定时关机」在 14px 粗体下约 62px，`ActionsRequiredWidth()` 只留 44 的侧边垫，字体度量差几像素就触发了 `FitText`。侧边垫改为 58，同一张卡现在宽 346 逻辑像素、标签列有 96px 可用，五条行标签全部完整显示（`清理内存 / 定时关机 / 桌面图标整理 / 退出桌面 / 倒计时`），两个时间字段 `00:30:00`、`00:05:00` 也不再被切。
- 这一处同样解决了「不同分辨率下显示不全」：卡片宽度由 `ActionsRequiredWidth() × scale × DPI` 计算，任何 DPI/分辨率下都会自动长到文字所需的宽度，而不是死守 300 的最小值。
### Changed
- 1.5.2 曾把默认卡片整体放大约 18%（按桌面面积开方），实测在自动排布下会超出固定网格槽位、导致卡片互相压住，已撤回。现在只按文字实际需要加宽，不整体缩放。
### Verified
- `csc exit 0`；`VineDock.exe` 1,546,752 bytes / FileVersion 1.5.3；安装包 `VineDockSetup-1.5.3.exe` 6,189,568 bytes；已静默安装，`vversion.txt` = VineDock 1.5.3，pid 37476 正常。
- 实拍 + 窗口矩形核对：时钟 `33,48 519×447`、日历 `33,537 735×564`（到 1101）、系统操作 `33,1143 519×615`，卡与卡之间不重叠；`--widgets-shot` 渲染里「定时关机」完整显示、`00:30:00` 不被裁。
### Known
- `widgets.txt` 里保存的 `layout` 有历史脏值（`clock:0,0,5,4;actions:0,0,5,4;calendar:0,0,7,5` 三张卡全在 0,0），手工布局不受影响，但一旦切到「排列模式」自动排布，这三张会叠在同一点。需要的话下一版单独清一次 layout。
- 验证过程中跑 `--widgets-shot` 会真实创建一次 WidgetBoard 并 `Reposition()` 落盘，曾把 `@theme`/`theme` 带到 dark/graphite；已恢复为 glass 并二次核对，当前 `dock.txt @theme glass`、`widgets.txt theme=glass`。

## 1.5.1 — 2026-12-11
### Changed
- 外观里的主题卡去掉预览小图。原来每张卡上半部都画着一个手绘迷你预览（09:41 / 周一 / 三条色条），液态玻璃那张还跑实时虹彩；现在整块删掉，卡片只留主题名，高度从 208 压到 58，四张并排成一行名称胶囊。选中态改由整张卡表示（20 alpha 强调色底 + 2.5px 强调色描边 + 强调色文字），因为这个状态原来靠预览图右上角那颗小圆点。
- 随之停用只为预览存在的 25fps 重绘定时器（`liquidTimer` 仍创建但不再 `Start()`），设置页在这块上不再空转。
### Fixed
- 液态玻璃「看不出透明」。桌面小组件卡片的底色只有 `LiquidGlass.DrawCard` 这一处，两层白叠出约 76% 的奶白，壁纸被糊成一片灰白。两层白从 `150 / 108` 降到 `96 / 62`（暗色 `104 / 80` → `74 / 52`），合成后约 53%，壁纸的雪山、海面能直接透过来；焦散、高光、边缘透镜三层保留，所以仍然是一整块玻璃而不是一层雾。
### Verified
- `csc exit 0`；`VineDock.exe` 1,546,752 bytes / FileVersion 1.5.1；安装包 `VineDockSetup-1.5.1.exe` 6,189,568 bytes；已静默安装，`vversion.txt` = VineDock 1.5.1，pid 33456 正常。
- 实拍：`--settings-shot` 渲染设置页，外观里只剩 石墨 / 雪白 / 极光 / 液态玻璃 四个名称胶囊，液态玻璃为选中态（蓝框蓝字），标题栏显示 1.5.1；桌面截图里日历卡与时钟卡背后的雪山、海面明显透出，对比 1.5.0 的奶白明显更透。
### Known
- 面板类表面（状态弹出、菜单、设置窗体主体）走的还是 `ThemePalette.Glass` 的 `Card = 214`，这一版没动：它们的文字密度高，继续降会先伤可读性。想让面板也更透，下一版单独调那组值。

## 1.5.0 — 2026-12-11
### Fixed
- 修「软件最大化会把程序坞和顶栏一起弄没」。根因不在程序坞，而在全屏判定：`Fullscreen.Update()` 只看几何，一个被应用自己最大化的无边框窗口同样铺满监视器，几何上无法与 F11 区分，于是被判成全屏；程序坞一隐藏又释放了底部预留条，反而让这个窗口更容易继续被判成全屏，形成自锁（日志里 `FS on/FS off` 长时间高频来回就是它）。
### Changed
- 全屏判定加硬门槛：`GetWindowPlacement().showCmd == SW_SHOWMAXIMIZED` 的窗口永不算全屏（新增 `WINDOWPLACEMENT` / `SW_SHOWMAXIMIZED` / `WasMaximized()`）。F11、视频、游戏都是从普通状态进全屏，showCmd 不是最大化，不受影响。
- 程序坞改为跟随真全屏信号：`Step()` 里 `bool away = Fullscreen.Active;`（原为 `false`，码头从不自己隐藏）。进入真全屏时胶囊下滑隐藏、并 `ReleaseBottom()` 让出最底一行像素；退出全屏由 `!Visible` 分支 `Show()` + `UpdateReservation()` 自动回来。
- 顶栏本来就是 `immersive = nativeFs || Fullscreen.Active`，本次未改；改完后程序坞与顶栏用的是同一个判定，行为一致：最大化时两者都留，真全屏时两者一起收。
### Verified
- `csc exit 0`；`VineDock.exe` 1,547,776 bytes / FileVersion 1.5.0；安装包 `VineDockSetup-1.5.0.exe` 6,190,592 bytes；已静默安装，`vversion.txt` = VineDock 1.5.0，pid 11916 进 run-loop。
- 实拍验证：把记事本去边框（去掉 WS_CAPTION/WS_THICKFRAME）后强制最大化（`IsZoomed`=true、窗口宽 3851 越过屏幕），截屏确认程序坞胶囊仍完整显示在屏幕底部，日志无 `FS on`。
### Known
- 真全屏那一段（窗口精确铺满整块监视器）在本轮自动化里没能稳定复现（合成 SetWindowPos 未生效），这一侧是靠与顶栏共用同一判定来保证的；若某些应用的自定义全屏不设 showCmd 也能被判到，仍会正常收起。

## 1.4.99 — 2026-12-11
### Fixed
- 1.4.98 把图标排的悬停名称一起删掉了，属于改过头：需求只是去掉**图钉**那个按钮上的文字，其它按钮的名称要保留。本版恢复图标排的悬停名称，并且按新图标重新命名：`截图 / 录制 / 重启 / 关机 / 计算器`（`PowerTrayNames` 重新加回，顺序与字形一一对应）。
- 图钉恢复显示（`ShowPins` 回到 true），但只画图钉本身、不再画「固定 / 取消固定」这行字。图钉的点击热区照旧（`PinBase`），点一下仍是切换固定，只是没有文字提示。
### Verified
- `csc exit 0`；`VineDock.exe` 1,547,776 bytes；安装包 `VineDockSetup-1.4.99.exe`；已静默安装，`vversion.txt` = VineDock 1.4.99，pid 28932 正常进 run-loop。
### Known
- 图钉没有文字后，是否“已固定”只能靠图钉本身的填充色区分（固定为强调色实心），想要文字回来只需把 `DrawPin` 里那行 `DrawTip` 取消注释。

## 1.4.98 — 2026-12-11
### Changed
- 「系统操作」卡底部图标排的前两格换成**截图**和**录制**：第 1 格（原锁定）现在直接调 `ScreenCapture.Screenshot()`，第 2 格（原睡眠）调 `ScreenCapture.ToggleRecord()`，与菜单栏那两个按钮走同一个入口，行为完全一致。后三格不变：重启 / 关机 / 计算器。
- 新增两个字形 `GlyphKind.Camera`（机身 + 取景凸起 + 镜头环）与 `GlyphKind.Record`（开口圆环 + 实心点），线条风格与原有图标一致（1.6 px 圆头描边，悬停才转强调色）。
- 图标排不再显示悬停名称（1.4.96 加的胶囊气泡只保留给图钉那条路径），`PowerTrayNames` 一并删除，避免名字和图标再对不上。
- 卡片右上角的固定图钉整体下线：`DrawPin` 前面加 `ShowPins` 开关（当前 false），不画图钉、也不注册点击热区，卡片右上角重新变成可拖动区域。配置里的固定状态没有被改动，把 `ShowPins` 改成 true 即可原样恢复。
### Verified
- `csc exit 0`；`VineDock.exe` 1,547,776 bytes（较 1.4.97 的 1,547,264 增加 512 bytes）；安装包 `VineDockSetup-1.4.98.exe` 6,190,592 bytes；已静默安装，`vversion.txt` = VineDock 1.4.98，pid 37144 正常进 run-loop，日志无异常。
### Known
- 截图与录制沿用菜单栏按钮的实现：截图保存到设置里的截图目录，录制按同一套开始/停止逻辑，状态提示也用同一套 Toast。
- 图钉下线的代价：卡片右上角不再有“固定/取消固定”入口。若之后需要锁死某张卡的位置，把 `ShowPins` 改回 true 即可。

## 1.4.97 — 2026-12-11
### Fixed
- 「全部后台应用」里的 ✕ 点了没反应：面板对**每一行**都画了结束按钮，但 `CloseApp` 里 `ProtectedClose` 明确保护 `explorer`（还有 dwm / csrss / winlogon / VineDock 自身等），而「文件资源管理器」那一行在没有文件夹窗口时只代表 Windows 外壳，连 `WM_CLOSE` 都没有可投递的窗口。结果是按钮画出来了、点下去什么也不发生。
- 新增 `DockForm.CanEndApp()`：有真实窗口句柄、或目标进程族里存在非受保护进程，才算「能结束」。面板只给能结束的行画 ✕，结束不了的（外壳 explorer 这类）不再出现无效按钮。
- 结束后的刷新从一次（600 ms）改为两拍（700 ms + 1200 ms）：会自己退出的应用第一拍就从列表消失，硬撑着不退的被强制结束后第二拍再收一次；此前只刷一次，顽固应用还留在列表里，看起来就像按钮没生效。
- `CloseApp` 开头补一条 `CLOSE request <target> handles=<n>` 日志，以后再有“点了没反应”可以直接从 `dock.log` 判断是没命中窗口还是被保护拦住。
### Verified
- `csc exit 0`；`VineDock.exe` 1,547,264 bytes（较 1.4.96 的 1,546,752 增加 512 bytes）；`FileVersion` = 1.4.97；安装包 `VineDockSetup-1.4.97.exe` 6,190,080 bytes；已静默安装，`vversion.txt` = VineDock 1.4.97，启动后 pid 42068 正常进 run-loop。
### Known
- 受保护进程（explorer / dwm / csrss / winlogon / SearchHost / TextInputHost / VineDock 自身）永远不能被结束，这属于安全底线，不是 bug；1.4.97 起它们不会再出现 ✕。
- 打开着文件夹窗口的「文件资源管理器」仍有 ✕，点击效果是关闭这些窗口（`WM_CLOSE`），不会杀掉 explorer 进程。

## 1.4.96 — 2026-12-11
### Changed
- 「系统操作」卡底部的纯图标操作排（锁定 / 睡眠 / 重启 / 关机 / 计算器）**鼠标移上去即显示中文名称**。新增 `WidgetBoard.DrawTip()`：24 px 圆角胶囊（圆角 7、`theme.Surface` 填充、1 px `SoftBorder` 描边、黑色 alpha 38 的 1.5 px 投影、10.5 px 加粗居中），宽度按文字实测且不小于 34 px，默认画在图标上方 6 px，越界自动翻到下方并夹在卡片内。
- 右上角固定图钉同样带名称：未固定显示「固定」，已固定显示「取消固定」。
- 名称表 `PowerTrayNames` 与托盘共用一套 id（6–10）；悬停态沿用既有的 `SetHoverAction` → `Render()` 链路，不引入原生 ToolTip（原生 ToolTip 在这类 no-activate 分层窗口上会闪烁、抢 z-order）。
### Verified
- `csc exit 0`，无 error CS；`VineDock.new.exe` 1,546,752 bytes。
- 安装包自检 `ok payload=1546752 island=1541120 uninstall=128100 uver=1.4.96.0 mirror=115101 shortcut=True path=True version=1.4.96`；已静默安装到 D:\VineDock，`vversion.txt` = VineDock 1.4.96。
### Known
- 实拍验证受限：用户桌面「系统操作」卡默认位置被上方「日历」卡整块覆盖，且图标托盘在 150% DPI 下落到屏幕外（卡顶物理 y≈1143，托盘约在 1440 屏高之外），合成鼠标难以稳定取到悬停证据。
- 排查补充：PowerShell 侧必须先 `SetProcessDPIAware()`，否则 `GetWindowRect` / `WindowFromPoint` / `SetCursorPos` 全被 1.5 倍虚拟化，坐标判断会整体偏移。

## 1.4.95 — 2026-12-11
### Changed
- 桌面组件的固定图钉统一到**卡片右上角**。`WidgetBoard.DrawPin()` 原来给翻盖时钟单独留了一条"右下角日期行旁"的分支（为了避开秒牌），其余卡片画在表头右上角，同一块桌面出现两种位置。现在只剩一套坐标：`r.Right-40, r.Y+7`，30 px 透明热区套 22 px 图钉。
- 图钉改为**悬停才出现**。`DrawCardTo` / `DrawCard` 增加 `showPin` 参数；`WidgetCardWindow` 新增 `pointerInside` 状态，鼠标进入卡片立刻 `Render()` 画上图钉，离开立刻 `Render()` 抹掉（卡片是分层窗口，必须显式重绘，`Invalidate()` 不会触发 `WM_PAINT`）。不悬停时不绘制，也不注册点击热区，角落里的一点误点仍然只是拖动卡片。
### Verified
- `csc exit 0`，无 error CS；`VineDock.new.exe` 1,545,728 bytes，SHA256 前缀 F9A83017，与 1.4.94 的 E758B8C4 不同。
- 安装包自检 `ok payload=1545728 island=1540096 uninstall=128100 uver=1.4.95.0 mirror=115101 shortcut=True path=True version=1.4.95`；已静默安装到 D:\VineDock，`vversion.txt` = VineDock 1.4.95。
- 实拍两态：光标在卡外（11:04:03）时钟卡右上角干净；光标进入卡片右上区（11:03:48）图钉出现在右上角；光标移出后（11:04:03）再次消失。
### Known
- 已固定的卡片在不悬停时也看不到图钉（按"全部自动隐藏"实现）。若要"已固定常显"，把 `DrawPin` 里的 `if (!showPin) return;` 改成 `if (!showPin && !Config.Pinned(def.Id)) return;`。
- 排查记录：卡片是 150% DPI 的分层窗口，`GetWindowRect` 返回 DIP、`WindowFromPoint` 用物理像素；测悬停必须用 `SendInput` 发真实移动（`SetCursorPos` 不产生 `WM_MOUSEMOVE`），且要避开卡片圆角的透明缺口。

## 1.4.94 — 2026-12-11
### Fixed
- 「装完/重启后鼠标一直繁忙转圈」：启动后 2.5 s、8 s、20 s 三次强制压缩 GC 的定时器（`VineDockMain` startupTrims）在程序坞还在铺面时就跑了第三次，UI 线程实测冻结 4.2 s；Explorer 在这 4.2 s 里一直显示 IDC_APPSTARTING，看起来就是"鼠标一直繁忙"。改为只在启动后 20 s 做一次后台 GC，取消 2.5 s / 8 s 两轮。
- 同时去掉启动阶段的 `EmptyWorkingSet`（8 s / 20 s 两处）：它把下一帧要绘制的位图页换出去，日志里 `UI STALL ... page faults 21710`～`48292` 的缺页暴增就是它。工作集修剪只保留在面板关闭、设置关闭这类"重面确实没了"的时机。
### Verified
- 1.4.94 启动（9:57:13）：`T switches 234 ms` → `T run-loop 1836 ms` → 直接进 idle，日志中**没有任何 STUCK / UI STALL**；对照 1.4.93 同一台机器稳定 `STUCK 4204ms in idle`。
- 编译 exit 0；主程序 1,545,728 bytes、独立岛 1,540,096 bytes；安装包自检 `ok payload=1545728 island=1540096 uninstall=128100 uver=1.4.94.0 mirror=115101 shortcut=True path=True version=1.4.94`。
### Known
- 取消启动期工作集修剪后，工作集读数变高（实测 168.7 MB，私有仍是 104.8 MB）——那是常驻页，不是泄漏；必要时可以加"闲置 3 分钟后修剪一次"。

## 1.4.93 — 2026-12-11
### Changed
- 内置图标包从 1024 级降到 256 px（`icons\` 14 张大图重采样，`icons-dark\` 同步）：图标目录 7.11 MB → 2.49 MB，安装包 10.42 MB → 5.90 MB。程序坞图标按 96 px 缓存、200% 缩放下实际用到 192 px，256 px 仍有余量，实拍无糊边。
- `LiquidGlass` 透镜缓存上限 10 → 4，且不再强引用背景位图（改 `WeakReference`）：此前每开一次面板就留下一条记录，把 4K 整屏背景（约 33 MB/张）钉在内存里，面板关了也回收不掉。
### Verified
- 编译 exit 0；主程序 1,545,728 bytes、独立岛 1,540,096 bytes；安装包 6,187,520 bytes；卸载程序 128,000 bytes；安装包自检 `ok payload=1545728 island=1540096 uninstall=128100 uver=1.4.93.0 mirror=115101 shortcut=True path=True version=1.4.93`。
- 装 1.4.93 后实测：VineDock 工作集 95.5 MB / 私有 107.6 MB，VineIsland 58.3 MB / 33.3 MB；面板开合一次私有内存只涨 1.7 MB（旧版每次开合会累积整屏背景）。
- 程序坞实拍：18 个图标边缘清晰，无缩放糊边。
### Known
- 启动 `STUCK 4203ms in idle` 仍偶发（1.4.90 起的旧问题），未定位。
- VineDock 私有内存仍在 105–108 MB，主要来自整屏双缓冲位图，尚未做脏区重绘改造。

## 1.4.92 — 2026-12-11
### Fixed
- 「打开软件一直转圈、点不动、拖不动」的根因不在 VineDock 绘制：Windows 开始菜单宿主 StartMenuExperienceHost 被顶死，桌面整体挂在系统 IDC_APPSTARTING（箭头+转圈）光标上。VineDock 用清空 `Shell_TrayWnd` 窗口区域的方式隐藏任务栏，开始菜单与它抢同一条任务栏时会把宿主压死。
- 新增开始菜单放行看护（`TaskbarControl` 内 StartWatch，400ms 计时器）：检测到 `StartMenuExperienceHost` 有可见窗口时清掉任务栏区域、把它交还系统，开始菜单关闭后再清空区域恢复隐藏。判定只看窗口所属进程名，不依赖 Win11 会变的窗口类名（同一表面在不同版本上是 `Windows.UI.Core.CoreWindow` / `XamlExplorerHostIslandWindow(_WASDK)`）。
- 放行期间 `EnsureHidden` 不再把区域压回去（此前刷新循环会在同一帧内重新隐藏任务栏，导致放行无效）。
### Changed
- 灵动岛空闲省电：删除每 tick 检查 `island_open.flag` 的调试钩子；媒体对账由每 10 帧改为墙钟 4 秒；媒体轮询有媒体时 900ms、无媒体时 5 秒（WinRT 会话查询是空闲期主要开销）；空闲 tick 由 33ms 降到 150ms。
- `MemTrim.Now` 的 `GC.Collect` 改为后台非阻塞。
### Verified
- 逐窗口 `WM_NULL` + `SendMessageTimeout`：27 个窗口全部及时响应，无挂起窗口；GDI=118/USER=96、句柄 841，无泄漏。
- 结束 `StartMenuExperienceHost`（pid 19880）后转圈光标立即消失：时钟卡 arrow 8/8、桌面 arrow 8/8。
- 放行逻辑受控实测：任务栏窗口区域 `1`（空区域=隐藏）→ 开始菜单在屏 `0`（区域已清、交还系统）→ 关闭后 `1`（重新隐藏）；`dock.log` 成对出现 `START open` / `START closed`。
- CPU（空闲，单核百分比）：VineIsland 40.8% → 21.1% → 14.8% → **11.9%**；VineDock 空闲 16–24%（随桌面组件刷新波动）。
- 编译 exit 0；主程序 1,545,728 bytes、独立岛 1,540,096 bytes；安装包 10,928,640 bytes；卸载程序 128,000 bytes；安装包自检 `ok payload=1545728 island=1540096 uninstall=128100 uver=1.4.92.0 mirror=115101 shortcut=True path=True version=1.4.92`。
- SHA256：主程序 `ADBA0DD7AF69360964DCFE2E5B72EEFBEEC560946DAD44E0DA72EFA3BF247358`；独立岛 `BE1E2E4A84E0DF2E4AD0B96189B7849D6B8B4426417A39F62F3994DB41B67F4B`；安装包 `A2AE4255176CE5FBEBC5AA8732E067A2AA75CB70B385DCCC6220B014E3EE3E4C`；卸载程序 `6C4EE1D759328B118DCFE2F01EBA086E9309E4C2F0FCE13CD60C13602768D30A`。
### Known
- 启动时 `STUCK 4203ms in idle` 在 1.4.90–1.4.92 早期构建上仍有出现；1.4.92 最后三次启动（9:24 / 9:26 / 9:28 起）未再记录，尚未确认彻底消失。

## 1.4.91 — 2026-12-11
### Changed
- 桌面时钟固定 24 小时制：小时牌只显示 00–23，删除 AM/PM 角标；旧 `widgets.txt` 里的 `clock-24h=0` 不再生效，12 小时制无法被配置切回。
- 秒数改用与小时、分钟完全相同的翻页数字（`DrawFlipDigits`），`00:00:00` 三组数字同号同高，不再用 35 × sy 的小字单独绘制；关闭秒数时右牌继续显示日期和月份。
- 时钟卡片的固定图钉从卡面右上角移到日期行右侧，右侧秒数牌不再被图钉压住；其余卡片图钉位置不变。
### Verified
- 桌面实拍：时钟显示 `08:43:15`，无 AM/PM，三组数字同高；图钉位于日期行右侧，与秒数牌无重叠。
- 编译 exit 0；主程序 1,544,192 bytes、独立岛 1,538,560 bytes；安装包自检 `ok payload=1544192 island=1538560 uninstall=128100 uver=1.4.91.0 mirror=115101 shortcut=True path=True version=1.4.91`。
- SHA256：主程序 `F205711B41991A71FBC93E46C3C15F1066493A9F2BC1C2AB7517BCDE17653A98`；安装包 `DFA35C60B2D2977B114220D639C60AAA8EED890E0EDF63BE770460FFE985A3F8`；卸载程序 `CA44806A06C7FBEAF51AF7CC33D7333B54CC09156DA2C1072FEF63CE2BF9C557`。

## 1.4.90 — 2026-12-11
### Added
- 截图改为 macOS 风格框选浮层：冻结整屏后拖拽框选，8 个手柄可拖动/缩放，选框可整体移动，尺寸徽标实时显示像素。
- 浮层工具条提供「保存 / 复制 / 取消」；Enter 保存并复制、Ctrl+C 仅复制、Ctrl+S 仅保存、Ctrl+A 全选、Esc 退出，双击空白处整屏截图。
- 保存仍写入「图片\VineDock Captures」，文件名 `Screenshot yyyy-MM-dd HH.mm.ss.png`，同名自动加序号。
### Changed
- 顶栏截图按钮、控制中心「截屏」卡片和截图面板行统一调用新浮层；点击后延迟 280ms 再冻结画面，避免菜单/面板收起动画进入截图。
### Fixed
- 浮层窗口标题标记为「VineDock 截图」，全屏监视不会因浮层铺满屏幕而收起程序坞和顶栏。

## 1.4.89 — 2026-12-11
### Changed
- 时钟只保留机械翻页钟：删除设置页「时钟款式」选择，旧配置里的 digital/minimal/analog/ring/shichen 统一回落到 flip，默认也是 flip。
- 翻页钟改为跟随主题：浅色主题用浅色机械面与深色数字，深色主题用深色机械面与浅色数字；外壳、牌面、铰链、日期条和强调色都取自当前主题。
- 去掉翻页钟右侧的「惠东县 / 26°」定位和固定天气占位；有秒时显示真实秒数，无秒时显示日期，时间读取本地墙钟。
- 翻页钟最小尺寸从 300×150 降到 240×120，可继续拖动和右下角缩放；升级时自动解除旧的时钟固定状态，顶部固定键仍可一键锁住移动/缩放。

## 1.4.88 — 2026-12-10
### Changed
- 状态弹窗、控制中心整页和控制中心卡片统一走 Liquid Glass：模糊背景 + 边缘透镜折射 + 自适应底色 + 冷暖边缘光 + 内部厚度阴影 + 缓慢流动高光。
- 鼠标在面板内移动时边缘高光跟随指针；控制中心和状态弹窗都在指针静止时保留轻微流动，不闪、不跳。
- 控制中心补上鼠标位置轮询，分层窗口收不到 `WM_MOUSEMOVE` 时高光仍能跟随；控制中心窗口按圆角裁切并关闭 DWM 黑色描边。
- 性能守卫只统计玻璃层绘制耗时（不再把文字/控件绘制算进去），避免首次打开时因一次透镜缓存构建误判降级；持续超过 30ms 才回退静态磨砂。
- 玻璃层缓存按面板关闭/降级主动清理；状态面板内容位图复用，减少每帧分配。
- 状态面板打开/收起改为弹簧缓动；控制中心保持原有显隐节奏，只替换材质，不改布局和交互。

## 1.4.86 — 2026-12-10
### Changed
- 翻页钟按参考图重做为三卡机械翻牌：左侧 AM/PM 与小时、中间分钟、右侧地区/温度/日期，底部七天日期条和橙色指针。
- 卡片默认 300×150（参考图比例 2:1，可放大到 380×190），圆角只保留卡片本体，窗口四角透明；去掉矩形底和灰色光晕。
- 翻牌数字缩小并下移，给 AM/PM 留出位置；三块牌保留真实中缝、铰链螺钉和上下明暗。
- 时间改为 12 小时制（`clock-24h=0`），默认选中翻页钟。

## 1.4.85 — 2026-12-10
### Changed
- 圆形表盘改用当前主题材质：glass 主题走 LiquidGlass，不再用平涂白色；urora / graphite 等深色主题保持深色表盘。
- 透明圆盘不再绘制右下角缩放角标，避免在壁纸上留下三条灰线；右下角仍保留不可见的拖拽缩放命中区。

## 1.4.83 — 2026-12-10
### Changed
- 时辰钟改为单盘布局：去掉左侧大字、初/正胶囊、右侧时辰雅称、亥时·正一刻、分隔线和数字时间列，只保留可旋转刻度、当前地支、时间与秒点。
- 时钟不再绘制矩形卡面，改为圆形浮盘；窗口四角透明，视觉上窗口大小与表盘一致。
- 新增真实秒点：按系统墙钟每秒跳 6°，数字秒同步显示；整点刷新严格每墙钟秒一次。
- 时钟卡默认尺寸改为 300×300，最小可缩到 200×180；不再受通用卡片 300×280 下限限制，右键「恢复默认大小」也会回到紧凑方形。
- 干支刻度仍按当前时辰连续旋转，顶部指针固定；保留 96 个一刻刻度与当前时辰 30° 高亮弧。

## 1.4.81 — 2026-12-10
### Fixed
- 全屏识别收紧：只有无标题栏且窗口矩形覆盖整个显示器才算全屏；仅铺满工作区的最大化窗口不再隐藏顶栏、程序坞和桌面小组件。
- 全屏状态更新加锁并保留 2 次开启 / 4 次关闭去抖，避免 watchdog、顶栏、灵动岛多线程重复触发 `FS on/off` 导致覆盖层抖动。
- 原生全屏按 ESC 后立即重新采样；程序坞在约 150ms 内重新置顶，不再等 2 秒 watchdog。
- 移除全局 F11 拦截、强制样式切换和 500ms 自动 ESC 回退，F11 交还应用；修复 Kazumi 一类 Flutter 窗口被反复 `SetWindowPos` 导致的持续闪烁。
- `FillActive` 改为每个全屏窗口延迟 220ms 只执行一次，避免每 100ms 重设前台窗口客户区。

## 1.4.79 — 2026-12-10
### Changed
- 设置页接入液态玻璃：侧栏与内容区使用背景色采样的冷白渐变、漂移焦散和边缘光，设置卡片保留不透明白底保证可读。
- 内容区改为透明承载，渐变只在视口绘制一次，消除面板边界横向色带；滚动时背景连续。
- 奶白遮罩继续按背景亮度自适应，暗背景保证文字可读、亮背景保留环境色。

## 1.4.78 — 2026-12-10
### Changed
- 液态玻璃的奶白遮罩改为按背景亮度自适应：背景较暗时提高遮罩保证深色文字可读，背景较亮时降低遮罩保留更多环境色；玻璃色调仍从背景像素采样。
- 校正控制中心与玻璃卡片的透明度，减少高对比视频字幕透出后对标题的干扰。
- 玻璃面板的高光刷新固定为约 5 fps，控制中心约 15 fps。

## 1.4.77 — 2026-12-10
### Added
- 新增 `LiquidGlass` 材质层：主题预览、控制中心与玻璃面板改用真正的液态玻璃绘制，包括边缘透镜放大、冷色边缘光、缓慢漂移的焦散亮斑、跟随鼠标的镜面高光，以及从背景像素采样的玻璃色调。
- 玻璃面板额外保留未模糊背景裁剪，边缘透镜直接放大原始像素，壁纸线条会在边框处产生可见折射，而不是只显示一层均匀模糊。
- 桌面小组件玻璃主题新增半透明液态卡面与流动高光。
### Changed
- 液态玻璃改为浅色材质（`Theme.Light=true`），避免系统深色模式下设置页浅色、面板深色文字发灰。
- 控制中心打开时约 15 fps、玻璃面板约 5 fps 更新高光；背景模糊仍只抓取一次，优先控制 CPU 开销。

## 1.4.76 — 2026-12-10
### Removed
- 删除「全部后台应用」面板底部 3×2 快捷按钮：Wi‑Fi 网络、蓝牙设备、控制中心、通知中心、活动监视器、系统设置；面板在最后一行应用后直接结束，高度随内容收缩。
- 同时删除只服务于这组按钮的 `GlassButton` 行类型、`DrawGlassButton` 绘制方法与 `AccentFill` 字段。
### Changed
- 保留顶部「刷新」与「✕」两个按钮；对应功能仍可从菜单/控制中心进入。

## 1.4.75 — 2026-12-10
### Added
- 新增第六款时钟「时辰」：十二地支刻度环 + 当前时辰大字 + 时辰雅称 + 初/正刻 + 数字时间；刻度环随时辰连续旋转，当前时辰在时辰起点对准顶部指针，两小时内缓慢走过 30°。
- 新增 `Typo.Serif`（Noto Serif SC Medium / Noto Serif SC / SimSun 回退），用于时辰钟的宋体字面。
### Changed
- 时钟款式选择增加到六档（数字/极简/表盘/翻页/光环/时辰），设置页自动切换为“标签一行 + 六枚等宽 chip 下一行”。

## 1.4.74 — 2026-12-10
### Changed
- 彻底移除时钟动漫皮肤：删除 `AnimeSkin`、`DrawAnimeBackdrop`、`AnimeGlowText`、`DrawSparkle` 与 `Typo.Anime`；五款时钟（数字/极简/表盘/翻页/光环）改为直接用主题色绘制。
- 时钟卡改为无标题全幅：去掉外层卡片、标题栏、时钟图标、图钉图形和 `24H` meta，时钟本体铺满整个窗口；图钉只保留不可见命中区，固定功能仍在。
- 「翻页」重做为机械翻牌钟：深灰金属壳、两张黑色大翻牌、横向中缝、左右铰链圆钉、底部橙色三角指示；只显示 HH/MM，不显示日期、星期、AM/PM、天气或 24H。
- 翻牌数字改用矢量路径绘制（DIN Next LT Pro Medium / Bahnschrift SemiBold Condensed 回退），按牌面高度铺满并水平收窄，解决普通 DrawString 下方大片留白。
### Added
- 灵动岛 Caps Lock 提醒：全局键盘钩子捕获大小写切换，在岛上弹出约 1.6 秒的「A + 大写锁定 已开启/已关闭」胶囊，随后自动恢复音乐岛。
### Fixed
- 极简时钟右侧星期/日期/秒改为垂直居中，不再挤在顶部。
- 组件目录删除“（动漫皮肤）”与 `24H` 文案。

## 1.4.73 — 2026-12-10
### Changed
- 全软件去除说明性文字：设置页/桌面小组件设置页删除 Note、说明段、关于段与设置行副标题；主控制中心与 VineWidget 控制中心删除 Wi‑Fi/蓝牙/截屏/手机镜像/台前调度/正在播放副标题及“使用中/点击隐藏/点击开启”状态。
- 收纳框空状态、翻页页码、组件头部 `24H/月历/实时` meta、通用信息卡说明、RSS/便签/环境声占位说明全部删除。
- iPhone/安卓/鸿蒙镜像页删除能力罗列、三步引导、引擎版本与重命名提示；iPhone 面板高度 712→620，按钮区收紧。
### Fixed
- 正在播放无媒体时不再绘制空进度条；无歌词时不再绘制“暂无歌词”占位。

## 1.4.72 — 2026-12-10
### Added
- 第四套整体主题「液态玻璃」(`glass`)：冷白半透明底、白边玻璃卡片、iOS 系统蓝强调色，青色/紫色作次级光；设置壳、Dock、菜单、控制中心与桌面卡片共用同一调色板。
- 外观主题卡改为四列（石墨/雪白/极光/液态玻璃），玻璃卡预览为冰蓝→淡紫渐变。
### Fixed
- 主题卡字体显示不全：删除副标题与「使用中/点击应用」状态行，名称区高度随卡片剩余空间计算；卡高 248→208，字体选择器不再被挤出视口。
### Changed
- 删除外观页与文字大小页的说明文字。

## 1.4.71 — 2026-12-10
### Fixed
- 时钟秒数冻结：`RenderTick` 对非系统操作卡固定 30 秒才重绘，秒数实际不动；主计时器改为 250 ms，按墙钟秒变化只重绘一次，秒数/秒针每秒走一格。
### Changed
- 动漫皮肤并入五款时钟（数字/极简/表盘/翻页/光环），移除独立的「动漫」档；旧 `clock-style=anime` 自动映射数字款。
- 设置页时钟款式恢复五档单行。

## 1.4.70 — 2026-12-10
### Changed
- 默认布局改为整屏两列：时钟/日历/系统操作贴左，工作收纳框/常用文档贴右，中间留桌面图标；已有 `card-pos-*` 的个人位置不受影响。
- 两列各自按卡片高度独立堆叠，去掉共用行高造成的空洞与错位。

## 1.4.69 — 2026-12-10
### Added
- 第六款时钟「动漫」：浅色为樱粉→淡紫面板 + 深梅数字粉光 + 金色月牙 + 日期/秒胶囊；深色为深靛→梅紫夜空 + 粉色星云 + 四角星闪光 + 奶油月牙。
- `Typo.Anime`（Yu Gothic UI Semibold，回退 Segoe UI Semibold）、`DrawAnimeClock`、`DrawSparkle`；`FitText` 增加指定字体探针的重载，修掉动漫数字被截成白方块。
- 设置页「时钟款式」六档改两行：标签一行 + 六枚等宽 chip 整行，不再把「数字/极简/表盘/翻页/光环/动漫」截成单字。

## 1.4.68 — 2026-12-10
### Fixed
- “排列模式”无效果：关闭后网格坐标算好，却被 `SyncCardWindows` 里的 `card-pos-*` 手摆坐标覆盖；现在非手摆布局只使用计算坐标，拖拽也不再回写手摆坐标。
- “组件大小”滑块无效果：`Rebuild()` 内 `float scale = Config.Scale;` 遮蔽字段 `scale`，同步窗口/命中映射/缩放全部固定 1.00；改为字段赋值。实测 100% 346×298、130% 450×387、199% 689×593。
- 手调尺寸卡片的 DPI 二次放大：尺寸改为按“100% 物理像素”保存，读取仅乘组件大小比例。

## 1.4.66 — 2026-12-10
### Changed
- 五款时钟面板全部重画，改为按卡片实际可见高度（`bodyVisibleUnits`）排版；1×1 卡片 346×298 下五款均完整，不再被标题栏裁切。
- 大字款：日期 + 超细 Segoe UI Light 时间 + 小号等宽秒 + 当日进度细线。
- 极简款：左侧上下时/分超细大字，竖线分隔，右侧周四 / 日期 / 秒。
- 表盘款：60 根发丝刻度（整点加粗）+ 12/3/6/9 数字 + 细时分针 + 橙色秒针。
- 翻页款：日期移到牌上，双牌吃满高度，去掉牌下被裁的那行日期/秒。
- 光环款：细环 + 日进度弧 + 秒点，中心细体时间。
### Added
- `FitText`（100 px 探针实测宽高回算字号）与 `Typo.Thin`（Segoe UI Light），避免 `Ink.Text` 在窄框内截字成方块。

## 1.4.65 — 2026-12-10
### Fixed
- 小组件位置在每次更新/重启后被重排：`card-pos-*` 一直在写，但 `free-layout` 默认关闭，布局阶段把所有卡片当自动网格，`SyncCardWindows` 又把网格坐标写回配置，覆盖用户摆放的位置。
- `Config.FreeLayout` 默认改为开启；`SyncCardWindows` 仅在手工布局下持久化初始位置，自动排列不再改写 `card-pos-*`。
- 验证：时钟坐标设为 (1200,900)，两次冷启动后窗口都在 800,600（DPI 150%）；恢复原值后回到 1806,32。

## 1.4.64 — 2026-12-10
### Added
- 时钟第五款：设置页“时钟款式”由四档补齐为五档（数字 / 极简 / 表盘 / 翻页 / 光环），`Config.ClockStyle` 白名单加入 `flip`、`ring`。
- “翻页”面板：两块大号翻页牌显示时与分，铰链只在牌面左右边缘画刻度，避免横线压住数字；日期与秒数在牌下同一行。
- “光环”面板：环形轨道 + 当日进度弧，弧端随秒推进，中心大号时间，底部日期。
- `--clock-shot <style> <png>`：用生产绘制代码离屏渲染单张时钟卡，便于逐款核对。
### Fixed
- 两款新面板按“标题栏 58 px 以下”的可绘制区排版：牌面与圆环居中，1×1 卡片下不再被标题栏裁掉、日期不会被顶出底边。

## 1.4.63 — 2026-12-10
### Fixed
- “音响音量老是自己变小”：灵动岛音量轨的 `volumeDrag` 在无激活分层窗口丢掉 `WM_LBUTTONUP` 后不会失效，`Control.MouseButtons` 一直报“左键按住”，于是每 3 帧按鼠标位置重写一次主音量；指针停在轨道下半区就越写越小。
- `MusicIsland` 新增 `LeftHeld()`（`Win32.GetAsyncKeyState(VK_LBUTTON)`）：音量轨按压沿、释放、进度条 seek 释放三处全部改用它；`OnMouseMove` 的跟随加左键守卫；`OnMouseCaptureChanged` 只在左键确实松开时结束拖动（捕获被拒不再打断真实拖动）。
- `Panels` 的按压沿检测同步改用 `LeftHeld()`。

## 1.4.62 — 2026-12-10
### Changed
- 收纳框宽度按图标网格量化：`w = 列数 × 102 + 46`（18 px 左右留白 + 92 px 图标 + 10 px 间隙）。拖动只落在整列上，因此右侧不会再出现“差一个图标”的整条黑边。
- 最窄 3 列（352 逻辑像素）：再窄也放得下整列图标，不会挤压或裁切。
- `DrawShelf` 兜底：非整列宽度（旧配置、DPI 或缩放变化）把多余像素均摊进列间距，最后一个图标始终贴住右侧留白，而不是把黑边留在右边。
- `SyncCardWindows` 新增整卡回移：列数变多、卡片变宽后如果右边缘越界，整卡往左挪，最后一列不会被切在屏幕外。
### Verified
- 运行中窗口矩形：工作收纳框 760×336（7 列 × 2 行）、常用文档 658×436（6 列 × 3 行）；工作收纳框右移后完整落在工作区内。
- 安装包 `/T` 自检 exit 0（ok payload=1508352 island=1502720 uninstall=128100 uver=1.4.62.0）；主程序 1,508,352 bytes / 独立岛 1,502,720 bytes，FileVersion 1.4.62；静默安装后 `vversion.txt = VineDock 1.4.62`。
### Note
- 1.4.60 / 1.4.61 是同一修复的中间构建（宽度多算 10 px、未处理越界），已由本版取代。

## 1.4.59 — 2026-12-10
### Fixed
- 音量滑块“点一次就一直跟手”：释放检测改用 `LeftHeld()`（`Win32.GetAsyncKeyState(VK_LBUTTON)`）。`Control.MouseButtons` 取自窗口消息队列，无激活分层窗口丢掉 `WM_LBUTTONUP` 后会一直报告左键按住，滑块松手后仍在跟随指针。
- 声音面板与控制中心滑块补 `OnMouseCaptureChanged`：捕获丢失且左键确实已松开时立即结束拖动并落地一次精确音量，不再依赖下一次心跳。
### Kept
- 点击轨道直接跳到该位置；右键与松手后的指针移动都不再改音量，拖动仍只认左键按住。

## 1.4.58 — 2026-12-10
### Changed
- 收纳框改成“实时按内容定高”：拖动缩放时每一帧都用当前宽度重算 `标题 58 + 条目所需行数`，纵向拖动不再能拉出一块空白卡体。
- 缩放结束调用 `FitShelfCard`，把卡片贴回内容高度并存进 `card-size-*`，重启后不会复活旧的大尺寸。
- 最小高度 = 图标数量所需高度：拉宽列数变多、卡片变矮；拉窄行数变多、卡片长高，底边永远贴着最后一行。
### Verified
- 实机窗口矩形：常用文档 802×336（原 802×636）、工作收纳框 689×336（原 689×478），均为 58 + 278（2 行）。
- 安装包 `/T` 自检 exit 0（ok payload=1507328 island=1501696 uninstall=128100 uver=1.4.58.0）；主程序 1,507,328 bytes / 独立岛 1,501,696 bytes，FileVersion 1.4.58；静默安装后 `vversion.txt = VineDock 1.4.58`。

## 1.4.57 — 2026-12-10
### Changed
- 收纳框卡片改为按内容定高：`高度 = HeaderH(58) + ShelfRequiredHeight(条目数, 卡片宽)`，条目多就长高、条目少就收回去，手动拉高留下的整片空卡体不再保留。
- 彻底移除翻页控件：`DrawShelf` 不再绘制 `‹ 1 / 2 ›`；卡片按内容收缩到一页放得下，底部不再出现页码条。
- 卡体高度口径修正：`DrawCard` 的 `bodyHeight` 改用卡片真实高度，不再以 312 设计基准高兜底，使“卡片高 → 可排行数 → 是否裁切”自洽，最后一行不会被裁。
- board 内嵌卡与独立卡两条布局路径同时改为直接赋值内容所需高度。
### Verified
- 离屏复核：工作收纳框 12 项 3 列 × 4 行全部显示、无页码；常用文档 14 项 3 列 × 5 行全部显示、无页码，卡片底边贴合最后一行。
- 安装包 `/T` 自检 exit 0（ok payload=1506816 island=1500672 uninstall=128100 uver=1.4.57.0）；主程序 1,506,816 bytes / 独立岛 1,500,672 bytes，FileVersion 1.4.57；静默安装后 `vversion.txt = VineDock 1.4.57`。

## 1.4.56 — 2026-12-10
### Fixed
- 音量“乱跑”：拖动过程中不再读回端点电平去覆盖旋钮位置——端点慢一帧回复旧值时，旋钮会被拽回去，看起来像音量自己乱跳。
- 新增 `Audio.SetVolumeQuick`：只写一次 `SetMasterVolumeLevelScalar`，不重试、不重建端点，拖动每帧走这条轻量路径；松手时再用带校验的 `Audio.SetVolume` 落地一次。
- 控制中心 `SyncQuick` 在按住滑块期间跳过音量轮询；鼠标抬起、指针检测到左键已松开、面板关闭三条路径都会补一次精确写入。
- `PanelRow` 增加 `Committed` 回调，声音面板主滑块拖动用 Quick 跟手、松手精确校正。
### Verified
- 编译 exit 0；`/T` 自检 ok payload=1506816 island=1501184 uninstall=128100 uver=1.4.56.0 version=1.4.56；静默安装后 `vversion.txt = VineDock 1.4.56`。
- 拖动链路复核：`SetSlider` → `SetVolumeQuick`（每移动一次一次 COM 写）→ `OnMouseUp` / tick 释放 / `BeginClose` 三处 `Committed` → `SetVolume` 精确落地。

## 1.4.55 — 2026-12-10
### Fixed
- 工作收纳框 / 常用文档不再显示快捷方式角标（Windows 11 的蓝色 ↗）：`ShellThumb.LoadIcon` 先解析 `.lnk`，优先取 `IconLocation` 指向的图标文件，其次取 `TargetPath` 指向的程序图标，不再直接把链接文件交给 shell 合成。
- 打包应用（UWP/MSIX）链接没有目标文件：从 lnk 里解析 AppUserModelID，改用 `shell:AppsFolder\<AUMID>` 取图标；两条路都失败时返回“无图标”，由卡片画占位图，不会再把白底蓝箭头画上去。
- 无图标结果加入缺失缓存（上限 300），避免每帧重跑 shell 解析。
### Verified
- 逐个核对 26 个 Shelf 条目：24 项命中 `.ico` / exe 图标（爱奇艺、豆包、LibreTV、抖音、ROG 应用商店等使用自定义 ico，其余用目标 exe）；Kazumi 与电脑管家是打包/失效链接，走 AUMID 或占位。
- 离屏快照复核：工作收纳框 9 个可见图标均为真实应用图标，无角标。
- 安装包 `/T` 自检 exit 0（ok payload=1506304 island=1500160 uninstall=128100 uver=1.4.55.0）；主程序 1,506,304 bytes / 独立岛 1,500,160 bytes，FileVersion 1.4.55；静默安装后 `vversion.txt = VineDock 1.4.55`。

## 1.4.54 — 2026-12-10
### Fixed
- 声音 / 亮度滑块不再“不按住也能拖”：`GlassPanel.OnMouseMove` 与 `ControlCenterPanel.OnMouseMove` 只在左键按下时推进滑块，左键一抬立即解除。
- `GlassPanel.BeginClose`、`ControlCenterPanel.BeginClose` 关闭时清空 `dragging / resizeRow / dragRow / dragActive` 与鼠标捕获，拖拽状态不再跨面板复用残留。
- 心跳里的释放检测取消对淡入淡出状态的依赖：`dragging != null` 且左键已抬起就解除，面板在拖拽中途开始关闭也不会留下悬挂状态。
- 控制中心滑块热区只响应左键，右键 / 中键按在轨道上不再进入拖拽。
### Verified
- 代码路径复核：滑块跟随、抬起解除、关闭清理三处都有左键守卫；`OnMouseDown` 的左键判断移到热区循环之前。
- 安装包 `/T` 自检 exit 0（ok payload=1505280 island=1499648 uninstall=128100 uver=1.4.54.0）；主程序 1,505,280 bytes / 独立岛 1,499,648 bytes，FileVersion 1.4.54；静默安装后 `vversion.txt = VineDock 1.4.54`，进程正常启动。

## 1.4.53 — 2026-12-10
### Changed
- 工作收纳框 / 常用文档取消翻页：卡片改用自身真实高度计算可容纳行数，不再固定按 312 设计基准高只排 2 行；条目能一次放下就完全不出 `‹ 1 / 2 ›`。
- 卡片高度按条目数自动增高（`ShelfRequiredHeight = 行数 × 100 + 78`）；独立卡与 board 内嵌卡两条布局路径共用同一套几何常量（`ShelfCellW 92 / ShelfCellH 92 / ShelfGap 10 / ShelfRowStep 100 / ShelfTopPad 72 / ShelfBottomPad 14`）。
- 分页退化为极端兜底：只有条目多到卡片高于屏幕可用高度时才裁页并显示翻页条。
### Verified
- 常用文档卡片 689×578 逻辑像素可排 5 行 × 6 列 = 30 格，14 项一次显示完；工作收纳框 12 项无翻页条。
- 离屏渲染复核：格子间距、卡片背景与行对齐正常；系统操作卡（五行 + 电池托盘）仍按原基准高渲染，未受本次改动影响。
- 安装包 `/T` 自检 exit 0（ok payload=1505280 island=1499648 uninstall=128100 uver=1.4.53.0）；主程序 1,505,280 bytes / 独立岛 1,499,648 bytes，FileVersion 1.4.53。

## 1.4.52 — 2026-12-10
### Fixed
- 工作收纳框 / 常用文档不再显示 `.lnk`、`.url`、`.exe`、`.appref-ms` 后缀，只显示软件名；普通文档保留扩展名以区分 `.docx` / `.pdf`。
- 收纳框按卡片网格容量分页：当前每页 6 列 × 2 行，超过 12 项时显示 `‹ 1 / 2 ›`，翻页可继续查看、打开和删除后续条目；新增条目自动跳到最后一页。
- 双击收纳框条目只启动对应软件，不再误开 VineDock 小组件设置；双击卡片空白区域仍打开设置；双击的第二次 MouseUp 不会重复启动条目。
### Verified
- 工作收纳框 12 项、常用文档 14 项；常用文档第 2 页显示 QQ、UU远程，页码 2/2，名称无 `.lnk`。
- 双击 Notepad 测试条目只打开记事本，未弹出 VineDock 小组件设置；测试条目已移除并恢复原 `shelf.txt`。
- 安装包 `/T` 自检 exit 0（payload=1504256 island=1498624 uninstall=128100 uver=1.4.52.0）；主程序 1,504,256 bytes / 独立岛 1,498,624 bytes，FileVersion 1.4.52。

## 1.4.51 — 2026-12-10
### Fixed
- 灵动岛悬停展开提速：鼠标进入岛中心后，展开动画速率从 15/s 提升到 26/s，120 ms 内已可见完整内容；收起等待从 380 ms 调整为 300 ms，收起动画速率 18/s。
- 增加悬停命中兜底：分层无激活窗口在部分合成器状态下可能漏发 `WM_MOUSEENTER` / `WM_MOUSEMOVE`，现在每个 33 ms tick 用实际光标位置对已绘制的岛胶囊做一次命中检查，不再等鼠标事件或点击才展开。
### Verified
- 实机验收（网易云《晚风心里吹》）：鼠标移到岛中心后 120 ms 截图已展开，500 ms 完全展开；安装版 1.4.51 同样在 120 ms 内展开。
- 安装包 `/T` 自检 exit 0（payload=1502720 island=1497088 uninstall=128100 uver=1.4.51.0）；主程序 1,502,720 bytes / 独立岛 1,497,088 bytes，FileVersion 1.4.51。

## 1.4.50 — 2026-12-09
### Fixed
- 把 `clock-widget-migrated` 加入配置保存白名单，避免用户单独关闭时钟后，下次启动又被旧配置迁移逻辑自动加回来。
### Verified
- 临时把 `visible` 去掉 `clock` 并重启，配置保持四个组件、`clock-widget-migrated=1`；恢复备份后五个组件正常回来。
- 安装包 `/T` 自检 exit 0（uver=1.4.50.0）；主程序 1,502,720 bytes / 独立岛 1,496,576 bytes，FileVersion 1.4.50。

## 1.4.49 — 2026-12-09
### Added
- 新增可切换款式的时钟小组件：`数字 / 极简 / 表盘` 三种款式，桌面卡片与设置页共用 `clock-style` 配置，切换后立即同步。
- 设置页「我的组件」增加时钟开关与「时钟款式」分段控件；已有非空组件配置一次性迁移并加入时钟，`visible=` 空值仍保持全部关闭。
- 时钟沿用现有卡片的位置、固定、缩放、主题与独立窗口体系；新建时钟默认放在日历右侧，避免压住已手动摆放的系统操作卡。
### Fixed
- 表盘中心下移到标题栏以下，修复表盘顶部被卡片标题栏裁切。
### Verified
- 实机验收：数字款显示 `00:00` + 秒环 + 日期 + 24 小时刻度；极简款居中显示时间与日期；表盘款完整圆形表盘、刻度、指针和日期，无裁切。
- 编译 exit 0；主程序 1,502,720 bytes / 独立岛 1,496,576 bytes，FileVersion 1.4.49；安装包 `/T` 自检 exit 0（uver=1.4.49.0）。

## 1.4.48 — 2026-12-09
### Fixed
- 灵动岛播放/暂停按钮快速点击不跟手：点击时立即翻转显示状态并重绘，不再等 `AdoptMedia` 的 1.4 s 防抖；快速连点会按点击瞬间的图标状态发送相反命令，不会重复发送同一方向。
- 点击后锁定显示 900 ms，等播放器回报目标状态即解除；超时未回报则立即回落到真实状态，不叠加第二个防抖。
### Verified
- 23:42 单击暂停：80 ms 截图已变播放三角，2 秒后仍为播放三角，进度冻结在 02:43。
- 23:43 快速连点两次：两次日志均为 `hit=play`，最终回到播放三角（暂停状态）。
- 编译 exit 0；主程序 1,498,112 bytes / 独立岛 1,492,480 bytes，FileVersion 1.4.48；安装包 `/T` 自检 exit 0。

## 1.4.47 — 2026-12-09
### Changed
- 清理确认无调用的私有/内部代码：`MusicIsland` 的 `searchUrl` 与 `regionBounds`、`WidgetDef.Custom/PackagePath`、`PanelRow.ConfirmExtra`、`DownloadsFan.Margin`、`TopBar.desktopBarShown` 及三处赋值。
- `SettingsForm.Margin` 更名为 `OuterMargin`；`DownloadsFan.Layout`、`WindowPreview.Layout/Paint`、`SetRow.Click` 补齐 `new` 修饰，消除成员隐藏警告。
- 对“从未赋值但被运行时读取”的字段不做盲删，避免改变播放器、调度中心、控制中心和工作区行为。
### Verified
- 编译 exit 0；主程序 1,498,112 bytes / 独立岛 1,492,480 bytes，FileVersion 1.4.47；编译警告由 25 条降至 13 条。
- 1.4.47 实机启动正常，顶栏、Dock、日历卡、系统操作卡和桌面小组件均正常显示；安装包 `/T` 自检 exit 0。

## 1.4.46 — 2026-12-09
### Fixed
- 四个小组件全部关闭后重启又自动打开四个：`Config.VisibleIds()` 把 `visible=` 空值当成“键不存在”并回填默认四项，`Config.Save()` 也会把空值改回默认列表。现在区分“未配置（首次运行）”与“用户明确全部关闭”，空值保持 0 个组件。
- `Load()` 在 `visible` 键缺失时才写入默认四项，旧配置和新安装行为不变。
### Verified
- 临时把 `widgets.txt` 的 `visible=` 置空，连续重启两次均保持 `visible=`，桌面无小组件，设置页显示“桌面上有 0 个”；恢复原配置后 `visible=actions,calendar` 正常显示两个组件。
- 编译 exit 0；主程序 1,498,112 bytes / 独立岛 1,492,480 bytes，FileVersion 1.4.46；安装包 `/T` 自检 exit 0。

## 1.4.45 — 2026-12-09
### Changed
- 网易云无 SMTC 的显示适配：枚举播放器进程的全部顶层窗口，优先可见窗口的“歌名 - 歌手”；跳过桌面歌词、迷你播放器、GDI+、`Default IME` 与页面标题。标题短暂消失时保留上一首 3 分钟，避免灵动岛闪空。
- 同一歌名/歌手轮询保留已有封面与时长，封面异步返回前不退回音符占位，时长未就绪时不会把进度条画成 0。
- `SyncClock` 在暂停态忽略窗口标题估算位置的前进，暂停进度保持冻结。
- `ParseTitle` 用最后一个“ - ”分隔，兼容歌名含横线；补充 `NetEase CloudMusic` 英文窗口后缀。
### Verified
- 实机连续显示“沉默是金 / 张国荣”+封面，`00:04 / -04:06` 至 `00:06 / -04:04`；窗口枚举 PID 33672 返回 `沉默是金 - 张国荣`；反射解析 `GDI+ Window`、`桌面歌词`、`发现音乐` 均为空。
- 编译 exit 0；主程序 1,498,112 bytes / 独立岛 1,492,480 bytes，FileVersion 1.4.45；安装包 `/T` 自检 exit 0。
### Limitation
- 网易云原生 Windows 版不提供 SMTC timeline，岛内拖动仍只更新本地预览，不能真实改变播放器位置。

## 1.4.44 — 2026-12-09
### Changed
- 小组件页「我的组件 / 设置」的卡片、文字、分隔线、开关、滑杆全部改用 `ThemePalette`：深色石墨/极光不再出现白色卡片，浅色雪白保持白卡片。
- `SettingsForm` 增加 `WM_SETTINGCHANGE` 处理：`@theme=system` 时 Windows 应用主题切换会即时重建设置页并重绘，避免主题已变但小组件页仍是旧色。
### Verified
- 深色 1.4.44 截图：卡片为石墨色、文字浅色、开关薄荷色；浅色截图：雪白卡片、深色文字、蓝色滑杆；`--settings-shot` exit 0。
- 编译 exit 0，主程序 1,496,064 bytes / 独立岛 1,490,432 bytes，FileVersion 1.4.44；安装包 `/T` 自检 exit 0。

## 1.4.43 — 2026-12-09
### Changed
- 系统操作「倒计时」上限由 24 小时收紧到 60 分钟；输入 90 分钟等超限值时自动按 `01:00:00` 封顶，开始/暂停/继续仍沿用原有按钮。
- 「定时关机」不再显示按分钟取整的静态时间，改为从当前时刻实时递减的剩余 `HH:MM:SS`；关机卡在倒计时期间每 0.5 秒刷新，避免只每 30 秒跳一次。
### Verified
- 反射调用 `SetTimer(90 分钟)` 输出 `01:00:00`，确认 60 分钟上限生效。
- 实机设置 10 分钟后关机，卡片显示 `00:09:47` 并持续递减；清除测试计划后配置为空。编译 exit 0，主程序 1,496,064 bytes / 独立岛 1,489,920 bytes，FileVersion 1.4.43。

## 1.4.42 — 2026-12-09
### Changed
- 灵动岛顶栏的日期、星期与时间统一为时间当前使用的 `Microsoft YaHei UI` 11 px Bold 与全不透明墨色；原先日期/星期为 9.5 px Regular、185 透明度灰色，现三处字号、字重、颜色一致，整体居中位置不变。
### Verified
- 实机截图核对：`12月9日 周三` 与 `18:50` 字号、字重、颜色一致，未出现截断或偏移。编译 exit 0，主程序 1,495,552 bytes / 独立岛 1,489,920 bytes，FileVersion 1.4.42。

## 1.4.41 — 2026-12-09
### Fixed
- 灵动岛暂停按钮不再自行翻转：`Feed` 与灵动岛自身轮询会在短时内给出不同的 `Playing`，现在显示状态需连续 1.4 秒一致才切换；轮询抖动不再直接改图标。
- 点击暂停按钮改为以屏幕当前显示的播放状态为准，不再用瞬时原始状态反推目标；未匹配到播放器会话时不再回退到 Windows“当前会话”，避免误控其他后台播放器。
- 网易云无 SMTC 会话时，旧 `Ctrl+Alt+P` 快捷键实测无效；回退改为系统媒体键 `VK_MEDIA_PLAY_PAUSE`，实测可真实暂停/恢复。
- 播放判定增加音频会话峰值：暂停后网易云仍保留 Active 会话但峰值归零，`Audible` 为假时显示为暂停态。
### Verified
- 播放中暂停按钮区域连续 40 帧（20 秒）采样全部为 83，未再出现播放三角形（122）与暂停双竖条（83）交替。
- 点击暂停后峰值归零、图标变为播放三角形；再点击恢复播放、图标变回双竖条。编译 exit 0，主程序 1,495,552 bytes / 独立岛 1,489,920 bytes，FileVersion 1.4.41。

## 1.4.40 — 2026-12-09
### Fixed
- 系统操作卡“睡眠”按钮改为走 `MacDock.PowerActions.Sleep()`：先启用 `SeShutdownPrivilege`，再调用原生 `SetSuspendState`；Modern Standby 下原生调用快速返回时，记日志并关闭显示器进入 S0 低功耗空闲，不再像旧实现那样只调用一次 `Application.SetSuspendState` 后静默失败。
- 重启/关机的确认框改为 `MacDock.TopMostBox` 承载：确认框临时置于最上层，避免从桌面卡片弹出后被前台应用压住、看起来像按钮没反应；按 Esc / 取消不会执行重启或关机。
- 定时关机、倒计时的临时输入框不再强制 `TopMost`，改为归属当前系统操作卡（`Form.Show(owner)`），保持在卡片之上、普通应用之下；关闭输入框不影响已排程任务。

### Verified
- 实机点击睡眠按钮：`widgets.log` 记录 `17:45:35 Sleep requested via PowerActions`；`dock.log` 依次记录 `SLEEP: requested`、`SLEEP: native SetSuspendState accepted in 0 ms`、`SLEEP: native returned immediately; treating as Modern Standby no-op`、`SLEEP: monitor off message sent=True`；系统实际休眠约 409.8 秒（`StallWatch: system resume gap 409796 ms`），17:52:25 恢复，说明睡眠按钮已生效。
- 实机点击重启按钮：确认框 `重启电脑` 在豆包前台窗口之上可见，文案为“确定要立即重启电脑吗？未保存的内容会丢失。”；按 Esc 取消，未执行重启。
- 点击定时关机字段：输入框窗口 `9439870`（`148,710,284,749`）出现，字段可编辑；测试产生的 18:10 排程已通过“取消”清除，`widgets.txt` 的 `shutdown-at` 为空。
- 编译 exit 0；主程序 1,422,848 bytes，FileVersion 1.4.40；独立岛 1,417,216 bytes，FileVersion 1.4.40。安装包 10,682,880 bytes；卸载程序 128,000 bytes；安装包 `/T` 内嵌资源自检 exit 0。SHA256：安装包 `891CB5FC2D23AFAEDE1A62CA8E0527B3E2D2E9B87C7B9C4FCFD32AE9C0267C24`；卸载程序 `571650E549A7E6C88E5E8D4BCDC2D50DD99BA9132A70EEF7957A07DAB64B10B9`；主程序 `694444FE5FE7ED5C0ABDA9E9F75FAACE1464224CED665F8D0D387AC512C45EE8`；独立岛 `3719117E64BC790920D8D0F33FD6546C83351C0488A96CC5C948D7982C6A4BC8`。

### Note
- 为适配系统自带 csc（无需 Windows SDK/WinMD），`BtScan.Hook` 改为 `DynamicMethod` + 直接调用 WinRT 事件的 add 方法；蓝牙扫描/配对回调尚未本轮实机验证。

## 1.4.39 — 2026-12-09
### Fixed
- 灵动岛歌曲封面：`FetchWindowArt` 改为读取歌曲详情里的 `album.picUrl` / `blurPicUrl`，不再只匹配旧版 `al.picUrl`；同时按标题与歌手评分选择搜索结果，避免把《泪桥（钢琴版）》当作原曲。封面失败重试由 120 秒缩短到 30 秒。
- 灵动岛进度条：点击热区由 14 px 扩到 22 px；`CommitSeek` 立即写入岛内时钟，并锁定当前曲目的本地时钟，直到播放器报告接近目标或切歌，拖动后不再被旧时间回跳。网易云当前无 SMTC 会话，真实播放器跳转仍依赖其系统媒体控制；岛内进度/预览已正常。
- 灵动岛卡顿：展开态重绘改为每 3 帧（10 fps），收起态 3 fps；媒体轮询改为 30 帧（约 1 秒）；`FromPlayerWindow` 优先读主窗口标题，失败才枚举顶层窗口；暂停状态由活跃音频会话修正。

### Verified
- 实机网易云《岁岁》《泪桥》《暮野荒原》《我想更懂你》封面正确；《暮野荒原》显示 `00:12 / -03:58`。
- 点击岛内进度条日志 `SEEK local 151.2 (no session)`；0.5 秒为 `02:31 / -01:57`，3 秒后为 `02:35 / -01:53`，未回跳。
- 10 秒 CPU 采样 46.9%（旧版约 50.3%）；编译 exit 0；主程序 1,494,016 bytes，FileVersion 1.4.39。安装包 10,825,216 bytes；卸载程序 128,000 bytes。SHA256：安装包 `6D07BED567F94BC1FE7C48AF960E6E938970EA1A02567FC3763F9C4B8145444A`；卸载程序 `23A1B3D87404C653EA2C848282B8FC59FAF5131AAA326946B0E49BABC49B6825`；主程序 `C9541BA69E42B3BF28FC6DC81464A22F78E60BC3F68D8AE75496CFF2DD3E36AA`。

## 1.4.38 — 2026-12-09
### Fixed
- 定时关机不再只能输入最多 4 位纯分钟：编辑框现支持 `30`（分钟）、`01:40` / `01:40:00`（时:分[:秒]）和 `1440`（24 小时）三种写法，统一限制在 24 小时内；`1441`、`25:00` 会被拒绝，不会排程。
- 定时关机编辑框由 96 px 临时扩到 104 px，字体改为设置页同族 Noto Sans SC 10.5，`24:00:00` 八位可完整显示，不再出现 `24:0:0` 被裁切。
- 倒计时输入同步限制为最长 24 小时，超过 24 小时的输入不再接受。

### Verified
- 反射解析测试：`24:00:00`→1440、`24:00`→1440、`1440`→1440、`01:40`→100、`30`→30；`1441`、`25:00`、`0`、`abc` 均拒绝。
- 实机输入 `24:00:00` 后卡片显示 `24:00:00`、按钮变为“取消”，说明 24 小时排程成功；随后点击“取消”，待执行关机已清除，卡片恢复为“设置”。
- 编译 exit 0；主程序 1,492,992 bytes，FileVersion 1.4.38。安装包 10,781,184 bytes；卸载程序 128,000 bytes。SHA256：安装包 `6E353EA2252C5FF5D5167093AA717120219D85B7E09565A9721F0FD02A712519`；卸载程序 `728790328A3E8CAB00707295DAB9A9A4532E6099FD31801284D971C20C004FE6`；主程序 `5378F180AF6681809FE3E1454458935173D5345FE802A90C61F33F9A7A53BA91`。

## 1.4.37 — 2026-12-09
### Changed
- 系统操作卡底部电源托盘的睡眠图标从线描半圆改为实心月牙，按 `03-睡眠-月牙` 的形态在 26 px 下重绘；锁、重启、电源、计算器四个图标不变。
- VineDock 小组件的 Dock 图标改为深色圆角底 + 单个薄荷色 V，移除原来的蓝/紫/黄/绿四个彩点；`VineWidget-256.png` 与 `VineWidget.ico` 同步更新，仍为 256 px RGBA 资源。
- 小组件默认名称与 Dock 悬停提示改为 `VineDock小组件`，设置页“关于”同名；用户配置中没有旧标签残留。
- 设置页字体保持 Noto Sans SC（思源黑体）：当前 `%APPDATA%\VineDock\dock.txt` 的 `@font` 已是 `Noto Sans SC`，源码中文首选字体也是 Noto Sans SC，不再回退到 Inter 或微软雅黑。

### Verified
- 编译 exit 0；主程序 1,492,480 bytes，FileVersion 1.4.37。安装包 10,780,672 bytes；卸载程序 128,000 bytes。SHA256：安装包 `A58020008A447FF28A92C7FDEAF99FC38D78BB6CCF53F2A868ACB0F5A0BC05C2`；卸载程序 `BDEB68FB5D9FA1666A040B7C419FB8D33888ADDB8902C430DCDD7D040E489785`；主程序 `EF7EE923292CFE38121F0BDDBACE3440F955D285225FA2E52F3A5E8C52D1C7AE`。
- 实机截图核对：电源托盘第二个按钮为实心月牙，开口朝右，26 px 下不糊成半圆；Dock 的 V 图标无四色点，悬停提示显示 `VineDock小组件`。

## 1.4.36 — 2026-12-09
### Changed
- 系统操作卡右侧五个按钮的底色从接近白底的 `#F1F1F1` 调整为常规浅灰按钮底约 `#E7E8EA`，和白色输入框的区分更清楚；按钮尺寸、圆角、字体、边距均不变。
- 五个按钮继续共用同一填充色，悬停色仍沿用主题 `SurfaceHover`，文字仍为 `theme.Text`。

### Verified
- 编译 exit 0；主程序 1,485,824 bytes，FileVersion 1.4.36。安装包 10,774,016 bytes；卸载程序 128,000 bytes。SHA256：安装包 `3933A6411D73CBFB8C06EDA729B2D4EE6F5AEB800DC31E2E35EC13AA3BBD85D9`；卸载程序 `D7A577CE2D2AD14B8693C9F1D4CE3E54D04CDE7CA696458DB2615D47B8E0A3DA`；主程序 `66B31BB1A5B3E052A55B5947F3ECF62A3FB0D79F2F2445E2FA70B0A331D516D0`。
- 实机截图核对：清理、设置、整理、退出、开始五个按钮均为同一浅灰底，深色文字对比清楚，未出现文字裁切。

## 1.4.35 — 2026-12-09
### Added
- 小组件拖动和右下角缩放新增对齐辅助线：靠近其他卡片的左/中/右、上/中/下边缘 9 px 内自动吸附，并显示蓝色细辅助线。
- 辅助线由两条 2 px 置顶、无激活、点击穿透的线窗口绘制，不会挡住卡片按钮、输入框和桌面操作；吸附轴保留精确对齐位置，未吸附轴仍按 8 px 网格收齐。

### Verified
- 编译 exit 0；主程序 1,485,824 bytes，FileVersion 1.4.35。安装包 10,774,016 bytes；卸载程序 128,000 bytes。SHA256：安装包 `0D283C885DE3AEF0CE7D07ED1AF096936E1183F1942EF3CEFA181E307F0524C1`；卸载程序 `92A13F13BA38B22836EC29C1230F2194B88B4C05CDB1512A9985602E07246D22`；主程序 `AE78433597A1F7D1E9DBB5E82E2E3BD474922C70CED91A3753DDCEA7565FFEE9`。
- 实机拖动“系统操作”卡靠近“日历”卡：竖向辅助线落在 x=522（两卡右边缘），横向辅助线落在 y=688（日历下边缘），线条贯穿桌面；辅助线窗口扩展样式 `0x080900A8` 包含 `WS_EX_TRANSPARENT`，确认点击穿透。

## 1.4.34 — 2026-12-09
### Changed
- 系统操作卡内容改为左对齐排布：五个功能名称统一靠到卡片左侧，与标题图标同一条左边线；“定时关机”等长标签完整显示，不再出现 `定时…` 截断。
- 右侧五个按钮统一为 96×30，输入框也为 96×30，按钮与输入框共用同一粗体字体；按钮增加浅灰背景色，与白色输入框区分，并整体靠到卡片右侧。
- 修正内容区域在宽卡片里被居中的问题，Actions 卡不再右侧留出一大段空白。

### Verified
- 编译 exit 0；主程序 1,482,752 bytes，FileVersion 1.4.34。安装包 10,770,944 bytes；卸载程序 128,000 bytes。SHA256：安装包 `DA476BCDDD1B9A6A2227DBB17324F77FBF54DB85BCC26B4F480A8BFF5ADA8324`；卸载程序 `E4B7BB4A05600AABC8218691C78B3B56F03AB2D93B966B508BED48DFB17D2DE9`；主程序 `52DD6B44F93D59834B51B8E3093D1CF7B69AC768E1D3E7C27D4045C4849EA0DB`。
- 实机截图验收：五个标签全部完整，按钮/输入框同宽同高，按钮浅灰底靠右，输入框白色。

## 1.4.32 — 2026-12-09
### Changed
- 系统操作卡“定时关机”和“倒计时”两行输入框统一为同一左边界、104 px 宽度，`设置` / `开始` 按钮统一为 64 px，不再因为按钮宽度和 82 px 小框而左右错位。
- 定时关机显示改为和倒计时相同的 `HH:MM:SS` 数字格式：`30` 分钟显示为 `00:30:00`，进行中按剩余分钟显示 `00:29:00`；两行都使用同一等宽粗体数字字体。

### Verified
- 编译 exit 0；主程序 1,482,752 bytes，FileVersion 1.4.32。安装包 10,770,944 bytes；卸载程序 128,000 bytes。SHA256：安装包 `4757D95CBE3DE389B669DF50EFF246E6E6AA3FD86A39862290905AC773695EE2`；卸载程序 `20EEFB2E6F6ABB7BB3C72937B7C4F5F838F6C551C189DE5A36E8328D758B3808`；主程序 `78B9E3F19524FA822D244D13DFD1ABEC51C9C984BD9F3B89A50DF40E133AE5C7`。
- 实机截图验收：`00:30:00` 与 `00:05:00` 两框左边界相同、宽度相同，`设置` 和 `开始` 按钮同宽。

## 1.4.31 — 2026-12-08
### Fixed
- Dock 上“转圈圈”等待光标：`GetCursorInfo` 在图标区实测为 `65543`（`Cursors.WaitCursor`），边缘为 `65539`（Arrow）。新增 100 ms 独立光标守卫，并在 `Step()` 中每帧重设普通箭头；实测 x=1000–1550 全部恢复 Arrow，Dock 为纯启动器，悬停不再用抓手光标（与 macOS Dock 一致）。
- 启动前几秒卡顿：移除 DockForm 构造里的 `warm` UI 定时器（不再在 UI 线程预热 Downloads 扇面）；`LocalSend.EnsureVerb()` / `EnsureSendTo()` 从 4 秒 UI 定时器改为后台 STA 线程（`BelowNormal`），避免 WScript.Shell/CreateShortcut 阻塞 UI。
- 空闲轮询减负：`Fullscreen.Update()` 从每帧改为每 3 帧（约 150 ms），`TaskbarControl.EnsureHidden()` 从每帧改为每 4 帧；悬停/拖动仍走 16 ms + vsync 路径。

### Verified
- 编译 exit 0；主程序 1,482,752 bytes，FileVersion 1.4.31。安装包 10,770,944 bytes；卸载程序 128,000 bytes。安装包 SHA256 `C027D6C89511BDBB0A551ABECA8BAF142023065A9267F43C7B502F5703C1A7BE`；卸载程序 `9A6302AB7A0B5D9E9F094E37F95F45F57093BAC7F26E782FECFA58E02B59E633`；主程序 `12E335A53C8EC19020CC3EF63ED286FD5218613DD73BA2D803094817DB7FB75F`。
- 光标实测：Dock 图标区 x=1000/1150/1270/1400/1550 全部 `65539`（Arrow），不再出现 `65543`（Wait）；Dock 窗口 `Responding=True`。

## 1.4.30 — 2026-12-08
### Changed
- 移除逐小时天气、七日天气、系统监控三张持续轮询的信息卡；内置组件只剩农历月历、工作收纳框、常用文档、系统操作。桌面底板不再启动天气/汇率/指标采样，待机卡顿明显降低。
- 工作收纳框、常用文档去掉右上角 `＋` 加号；文件仍可从资源管理器直接拖入，空收纳框只显示居中的文件夹提示。

### Fixed
- 定时关机改为“多少分钟后关机”的分钟输入：卡片字段加宽到 104 px，`30 分钟后`、`1440 分钟后` 完整显示；点击字段弹出无边框数字输入框，只接受 1–1440 分钟，不再输入 `23:00` 时间点。已排程时字段显示剩余分钟，按钮变为「取消」。
- 倒计时改为卡片内输入 `00:05:00`，去掉「清零」；运行刷新间隔从 1 秒阈值改为 0.5 秒，避免 1.0 秒边界抖动造成两秒一跳。实测 `00:05:00 → 00:04:59` 逐秒递减。
- 电源与工具托盘去掉「锁定 / 睡眠 / 重启 / 关机 / 计算器」中文标签，只保留 26 px 图标；睡眠图标由半圆改为线稿月牙。
- 修复固定卡点击失效：`WidgetCardWindow.OnMouseDown` 不再在 `Config.Pinned` 时直接 return；固定卡仍不可拖动/缩放，但清理、设置、开始、电源按钮和两个输入框均可点击。这是此前“点了没反应”的根因。
- 切换任意操作时先关闭上一个内联输入框，避免旧输入框叠在新内容上。

### Verified
- 编译 exit 0；主程序 1,482,752 bytes，FileVersion 1.4.30。安装包 10,770,944 bytes；卸载程序 128,000 bytes。安装包 SHA256 `EB48A75DABB026E9DC2E82CECF1EFB05A858BB523B3566BD4331D9FC505730D1`；卸载程序 `340EEDC6B18607B095E77ACC29CEF6B20EB801B5E3DECF2457739189940429B1`；主程序 `F960189368CAE9A3703319076F32EFFB9B078D45044E6A9C3C0B75D0A22B4E2E`。
- 离屏整板验收：只剩四张卡，收纳框无加号；关机字段 `30 分钟后` 不省略；电源托盘仅图标，睡眠为月牙。
- 实机点击回归：固定卡倒计时字段、关机字段均可弹出输入框；倒计时 `00:05:00 → 00:04:59` 每秒递减。

## 1.4.28 — 2026-12-08
### Fixed
- 固定图钉缩小：视觉尺寸从 28×30 缩到 22×24，点击热区保留 30×30；头帽、钉身、法兰和针尖按同一比例缩放，不再压住标题。
- 白/银白未固定、点击变主题强调色的固定逻辑不变。

## 1.4.27 — 2026-12-08
### Fixed
- 固定按钮重做为竖版白色推钉：去掉旧灰色圆底与地图针，按参考图绘制头帽、锥形钉身、宽法兰和细针尖；未固定为白/银白色，点击后整枚钉变主题强调色，再点恢复。
- 固定热区从 22×22 扩大到 34×34，钉本身 28×30；固定后仍禁止拖动，解锁只点钉子本身。
- 去掉卡片上的数量说明文字：收纳框 `0 项 / N 项`、系统操作 `10 项 / 4 项`、收纳框底部「还有 N 项」不再绘制；收纳框头部的「文件 / 文档」小字也移除。
- 设置页「显示数量」改为「显示标签」，保留其他有用标签的开关；卡片固定、位置和开关记忆逻辑不变。

## 1.4.26 — 2026-12-08
### Fixed
- 倒计时点「开始」无反应：定时弹层不再使用会在 no-activate 桌面卡片上瞬间关闭的 `ContextMenuStrip`，改为自定义 `TopMost Form`；5/10/15/25/45/60 分钟、自定义、暂停/继续、清零均可点击，实测点 5 分钟后计时启动。
- 定时弹层遮挡卡片：优先放卡片右侧，右侧空间不足时放到卡片下方；实测系统操作卡在屏幕右边缘，弹层落到卡外 `2057,450`，物理 `220×270`，所有按钮完整露出。定时关机菜单同步按卡片边界外定位。
- 桌面卡顿：主定时器 `Render()` 拆为 `RenderTick()`，每秒只重绘非收纳框卡片；收纳框不再每秒 `ShellThumb.Get`，缩略图固定 48×48，避免随卡片宽度改 key、反复解码。
- 清理内存无反馈：`CleanText` / “正在清理…”绘制在「清理内存」按钮左侧。
- 不记住位置与开关：修正 `info-widgets-migrated` 迁移，旧 `order/layout` 已有天气等组件时只补 marker，不把用户隐藏的卡重新加入 `visible`；`card-pos-*` 不再因指标变化被清空，重启恢复退出前位置。
- 缩小组件压内容：独立卡片记录 `baseWidth/baseHeight` 并设 `SetMinimumSize`，收纳框/常用文档最小到 `339×293` 级别，缩小不能压扁图标和文字。
- 收纳框图标大小不一致：固定 92×92 单元格、48×48 缩略图，左起排列，满行换行；卡片加宽只增加列数，不拉伸单个图标。
- 系统监控圆环过细：线宽 7.5/6.5/5.5 改为 14/12/10，按占用百分比覆盖；下载/上传保持上下两行。

### Added
- 7 张卡片右上角均可固定；固定后禁止拖动，状态写 `card-pin-<id>`，重启保持。
- 用户隐藏的组件在退出、重启后保持隐藏；打开状态随 `visible` 恢复。

### Changed
- 天气卡「最高/最低」左移 26 px，收纳框加号左移 30 px，为右上角固定按钮让位。

### Verified
- 编译 exit 0；主程序 1,483,776 bytes，FileVersion 1.4.26。
- 重启回归：7 张卡位置与退出前一致；固定天气后拖动尝试窗口坐标不变，`card-pin-weather=1` 写盘；常用文档 `card-size-shelf-docs=339.3,380.7` 写盘。
- 离屏 `--widgets-shot`：常用文档 4 个文件为 2×2、图标同为 48×48、左对齐；系统监控三粗环、上传/下载两行；7 张卡固定针均可见。
- 计时弹层 `PrintWindow` 验收：物理 `220×270`，倒计时、6 个预设、自定义、清零完整无裁切。
- 安装包 10,771,968 bytes，卸载程序 128,000 bytes；安装包内嵌主程序 SHA256 `27F79A03369CEE576B8C860373D17261DC77B812BCDAC6294D69FDCE133D4C5E`。

## 1.4.25 — 2026-12-08
### Fixed
- 图3白卡：独立卡片模式下 `WidgetBoard.PollActions()` 不再全局轮询鼠标。拖动资源管理器 / 微信等外部窗口经过卡片时，底板不会再把卡片当成拖拽对象；卡片自身拖动由 `WidgetCardWindow` 处理。实测外部窗口跨过收纳框后卡片坐标不变。
- 收纳框重新加载时不再出现 1.4.24 的空白和持续闪烁；缩略图改为同步 Shell / 图片解码，避免异步队列回填造成整卡反复重绘。

### Added
- 工作收纳框 / 常用文档支持真实缩略图：图片显示缩略图，其他文件显示系统关联图标；两项时按两列大图排列。
- 收纳框条目支持拖动排序、跨框移动；悬停时右上角出现 `×` 可直接删除，删除和排序都写回 `shelf.txt`。
- 倒计时支持 5/10/15/25/45/60 分钟预设和自定义分钟；点击时间区可重新设定，运行中暂停/继续，清零归零。

### Changed
- 系统监控：三个圆环同心覆盖；CPU / 内存 / C盘标签、数值、详情统一字号并右对齐；下载、上传拆成上下两行。
- 系统操作：卡片高度下限 410，倒计时行和电源托盘不再裁切；按钮字号 11.5；托盘五个标签常显、字号 10.5。
- 定时关机右键菜单字体由 10.5 px 改为 9.5 pt，右侧选项不再过小。

### Verified
- 编译 exit 0；主程序 1,479,680 bytes，FileVersion 1.4.25。
- 离屏 `--widgets-shot` 核对系统监控、系统操作和收纳框缩略图；收纳框排序日志 `0:0 -> 0:1` 且 `shelf.txt` 顺序变化，删除后条目数量同步减少。
- 安装包内嵌 payload 与源码主程序版本一致；安装包 10,767,872 bytes，卸载程序 128,000 bytes。

## 1.4.23 — 2026-12-08
### Fixed
- Dock 悬停提示不再对「自定义名称」做二次翻译。此前把 Edge 重命名为 `Microsoft Edge` 后，提示仍显示 `微软 Edge 浏览器`，看起来像改名没有生效。
- 重命名确认逻辑修正：没有自定义名称时，即使输入框里的文字和当前自动名称相同，点「好」也会把该名称写入 `itemnames.txt`，从而固定英文名；已有自定义名称且未改字时仍然直接返回，不重复写盘。
- 自动名称仍走原来的中文映射；自定义名称按用户输入原样显示，其余菜单标题、辅助功能名称和运行列表同步读取同一份自定义名称。
### Verified
- 反射验证：自动名称 `Microsoft Edge`，旧逻辑翻译为 `微软 Edge 浏览器`；写入自定义名称后 `ItemNames.Display` 返回原样 `Microsoft Edge`；测试后已删除临时 `itemnames.txt`，未改动用户配置。
- 编译 exit 0；主程序 1,472,512 bytes，FileVersion 1.4.23；安装包内嵌 payload 与源码主程序 SHA256 一致。
- 本次只改名称显示与重命名持久化，未改动 1.4.22 的电源托盘和倒计时布局。

## 1.4.22 — 2026-12-08
### Added
- 系统操作卡底部新增电源与工具托盘：锁定、睡眠、重启、关机、计算器 5 个图标按钮。
- 默认只显示线性图标；鼠标移入对应按钮才显示文字标签，并显示强调色描边和底色；移出后文字隐藏。
- 「计算器」打开 Windows `calc.exe`；「锁定」调用 `LockWorkStation`；「睡眠」调用 `SetSuspendState`；「重启 / 关机」走 `shutdown.exe`。
- 重启与关机前弹出确认框，默认焦点在「取消」，避免误点直接丢失未保存内容。
### Changed
- 系统操作卡基类尺寸由 `340×350` 调整为 `340×420`，元信息从「5 项」改为「10 项」；高度下限提高到 410，手动缩放也不允许压到托盘。
- 底部托盘宽 304、高 64，5 个 50 高圆角图标块等宽排布；浅色 / 石墨 / 极光均取 `ThemePalette` 的强调色、文字色和描边色。
- 独立卡片窗口补上鼠标悬停回写：`WidgetCardWindow.OnMouseMove` 把 `hoverAction` 交回 `WidgetBoard` 并重绘，鼠标移出清空；独立窗口模式下图标文字也能正常出现和消失。
### Fixed
- 睡眠图标改为月牙路径，不再是空白块或实心椭圆；锁定、重启、关机、计算器图标均按 20 px 线框核对。
### Verified
- 雪白 / 石墨 / 极光三套主题截图核对：图标、文字、托盘边框和卡片底色均正常。
- 悬停截图核对：未悬停时 5 个按钮只有图标；悬停计算器时出现「计算器」文字和强调色描边。
- 未实机执行重启 / 关机 / 锁定 / 睡眠，避免中断当前桌面会话；这些入口只做编译和确认框接线验证。

## 1.4.21 — 2026-12-08
### Added
- 系统操作卡新增第 5 行「倒计时」：初始显示 `00:00:00`，点击「开始」后按秒计时，按钮随状态切换为「暂停 / 继续」。
- 右侧新增「清零」按钮，停止计时并把显示归零；计时状态放在 `SystemActions` 静态计时器中，桌面卡片与独立卡片窗口共用同一份时间。
- 卡片每 1 秒重绘一次，计时数字按 `HH:MM:SS` 更新，小时字段最大显示 99。
### Changed
- 系统操作卡基类尺寸由 `340×298` 调整为 `340×350`，元信息从「4 项」改为「5 项」；布局高度下限提高到 338，第 5 行不再被旧槽位裁掉。
- 倒计时行按实测文字宽度重排：标签、等宽时间、52 px 主按钮和 44 px 清零按钮同排；时间区宽度预留 14 px，避免 `00:00:00` 被省略。
### Verified
- 反射调用验证：初始 `00:00:00 / 开始`；3 秒后 `00:00:03 / 暂停`；暂停 2 秒保持 `00:00:03 / 继续`；继续后到 `00:00:05`；清零回 `00:00:00 / 开始`。
- 桌面截图核对：5 行均完整显示，时间与两个按钮无截断，卡片随内容加高，未与上方组件重叠。
- 雪白 / 石墨 / 极光三套主题各渲染一次：倒计时文字取 `ThemePalette.Text`，主按钮取强调色，清零按钮为描边样式，切换全局主题时配色同步。

## 1.4.20 — 2026-12-08
### Added
- 新增四张信息组件：逐小时天气、七日天气、系统监控、农历月历 + 节日倒数，全部加入「我的组件」列表并默认显示。
- 逐小时天气：当前温度大字、7 个小时点折线、渐变面积、最高/最低温度和未来三小时补齐；末尾小时按 3 小时间隔递推，不再出现 16/17 之类错误标签。
- 七日天气：接入 Open-Meteo 补齐 7 天真实高低温与降雨概率；中间为高低温渐变竖柱，底部为降雨概率，星期标签按真实日期生成。
- 系统监控：CPU / 内存 / C 盘三同心圆环，右侧百分比与已用/总量/剩余，底部实时上传下载速率与流量柱；C 盘优先取 `C:` 分区。
- 农历月历：7 列公历 + 农历小字，冬至/平安夜/圣诞等节日高亮，右侧农历“十月三十”和圣诞/元旦/春节倒数。
### Changed
- 四张信息卡改为无标题栏绘制，整卡内容从顶部开始，不再保留 VineDock 标题行；卡片颜色全部取自当前 `ThemePalette`，随石墨 / 雪白 / 极光全局外观主题切换。
- 组件放大流程修复：独立窗口右下缩放热区由 14 px 扩大到 26 px，并显示三条 Windows 风格缩放标记；卡片保存尺寸会随全局「组件大小」滑块一起缩放，不再被旧 `card-size-<id>` 绝对值锁死。
- 信息卡正文允许放大到 2.0 倍，拖大卡片时曲线、圆环、日历和文字一起变大，不再只增加空白外框。
### Fixed
- 设置页在 125% / 150% 缩放下不再把末行设置裁在窗口外：按 7 项组件计算 `contentHeight`，让页面可滚轮滚动到「重置布局」和说明区，并补上浅色主题可见的滚动条。
### Docs
- 设置页「我的组件」扩为 7 项，标题 12 pt Semibold、行文本 11.2 pt Regular，与程序坞页同一字体角色；组件卡与设置卡仍同宽、直接上下相连。

## 1.4.19 — 2026-12-08
### Changed
- 删除「小组件」页的独立修改区：组件名标题行、重新加载/关闭/移除三个文字按钮、内容/外观/位置与行为分段控件及整块详情卡全部移除。
- 同步删除其代码：`DrawHomeEditor`、`TextAction`、`selectedId`、`detailTab`、`FirstVisible`，以及旧版 `DrawMyEditor`、`DrawContentTab`、`DrawAppearanceTab`、`DrawPositionTab`、`DrawStepper` 等无调用残留。
- 原本只在该修改区里的“组件大小 / 显示图标 / 显示数量 / 独立窗口 / 恢复默认大小”迁入下方「设置」卡，改为全局设置；页面只剩「我的组件」和「设置」两张卡，设置卡直接接在组件卡下方。

## 1.4.18 — 2026-12-08
### Changed
- 删除「小组件」页顶部整块预览卡：渐变底、三张缩略卡、`DrawHomePreview`、`DrawMiniCard` 与 `VisibleOrdered` 辅助方法全部移除，页面直接从「我的组件」卡开始。
- 删除预览后整体内容上移 120，详情卡紧接组件卡，设置卡仍延伸到窗口底部，不再留出预览占位。

## 1.4.17 — 2026-12-08
### Changed
- 删除“＋ 添加组件”按钮及整套添加组件页代码：在线/已安装分段、搜索、`.fwz` 导入、分类胶囊、画廊、缩略图缓存和 `ImportPackage` 全部移除；只保留工作收纳框、常用文档、系统操作三张内置卡。
- 控制中心导航从四项收为「我的组件 / 外观主题 / 设置」，删除“添加组件”页与“已添加”状态；托盘菜单不再出现“添加组件”，组件包扫描、清单解析代码同步删除。
- 详情“外观”页删除“主题”一行，组件配色只跟随系统“外观主题”；外观页回到两行，详情卡高度回落 220。
- 顶部预览改为 96 高、圆角 12 深色渐变块，三张等宽缩略卡在 760 宽舞台内水平居中，左右留白对称，不再偏左或右侧大片死黑。
- 独立窗口卡片补上右下角缩放：14 px 热区、`SizeNWSE` 光标，按下拖动直接改窗口宽高；尺寸按逻辑单位写入 `card-size-<id>`，DPI 变化后按比例还原。热区不画斜线标记。
- 卡片最小尺寸锁到 300×280 逻辑单位，正文缩放系数不低于 0.86，放大只加外框空间、不拉伸字号；全局“大小”上限由 125% 提到 200%，仍保留最小可读尺寸。
- “重置布局”改为只清卡片位置和尺寸，不再调用 `Config.Reset()` 清空全部组件配置。

## 1.4.16 — 2026-12-08
### Changed
- “小组件”设置页字体统一到程序坞/启动台同一套角色：`Typography.Text` + `SetFont`，卡片标题 12 pt Semibold、设置行 11.2 pt Regular、说明与按钮 10.5 pt Regular。
- 删除该页所有 `FontStyle.Bold` 合成粗体，改用真实 Medium/SemiBold 字族；标题不再因多级字号而呈现不同字形。
- 字体变大后，标题行“桌面上有 N 个 / ＋ 添加组件”、分段控件、安装 .fwz、卡片“放到桌面 / 已添加”改为按 `TextWidth` 实测自适应，不再省略或裁切。
- 添加组件页返回入口、页标题、搜索框、已安装/在线分段同步重排；1281、1440、1920 宽度均无文字截断。

## 1.4.15 — 2026-12-08
### Changed
- “小组件”页从三栏改为两栏：删除内层“我的组件 / 添加组件 / 主题 / 设置”导航列，右侧内容区左/右各留 32，内容宽至少 640。
- 顶部 120 px 深色预览卡（#1C1C1E、圆角 12、预览高 88），显示三张桌面包的实际排布缩略。
- “我的组件”改为分组卡片：标题行左侧标题、右侧“桌面上有 N 个”和“＋ 添加组件”；每行 20 px 图标 + 名称 + #34C759 开关（关闭 #E5E5EA），行高 56，行内分隔 #EFEFF4，首末各留 4。
- 详情卡紧接其下、同宽：标题行含组件名与“重新加载 / 关闭 / 移除”文字按钮；分段控件切换内容 / 外观 / 位置与行为，行高 56、组内分隔、组间 24。
- 设置并入内容区底部卡片：排列模式、数据目录、重置布局，卡片自动延伸到窗口底部，消除大片空白。
- 无可见组件时，预览显示“桌面暂无组件”，下方显示整高空状态卡和添加按钮。
- 添加组件页补回“‹ 我的组件”返回入口；已安装列表在分类字段清空后仍能显示全部组件，并去掉卡片上的说明小字。
- 设置卡片的圆角 18、描边 #E2E9F2、行高 56 与程序坞页一致；组件行图标、名称与设置行 label 全部垂直居中，字号统一 14。

## 1.4.14 — 2026-12-08
### Changed
- “我的组件”页按线框稿重排为单列：顶部 120 px 桌面三卡预览、标题与「+ 添加组件」同行、三行开关列表、选中项标题、内容/外观/位置与行为分段设置卡。
- 外观页提供主题下拉、大小滑块和「显示图标」开关；主题切换同时写入组件主题与系统主题。
- 新增全局 `show-widget-icons`，关闭后桌面卡片标题左移并占满图标位置。
- 内层导航收窄到 196 逻辑单位并去掉数字角标，页面内容获得更多横向空间，最大内容宽 960。

### Fixed
- 所有 `Ink.Text` 改用 `NoWrap | NoClip`，绘制矩形上下扩 4 px，字形不再被布局框裁掉，中文笔画顶部/底部完整显示。
- 桌面卡片标题在隐藏图标时重新计算可用宽度，不再用旧的固定 56 px 左右偏移。

## 1.4.13 — 2026-12-08
### Removed
- The three built-in widget definitions no longer carry any subtitle / description / category copy; the strings are physically empty, not just skipped at paint time.
- Control centre widget tiles no longer paint the category · subtitle line, the description paragraph or the bottom category tag.

## 1.4.12 — 2026-12-08
### Changed
- System-actions card layout is now measured before drawing: button width = measured label + padding, clamped 64–110 logical units; the title column gets the measured remainder.
- Overflow chain: the card auto-widens to the measured requirement first (grid units up to the desktop width); then a short label is used; only then an ellipsis plus a hover tooltip showing the full text.
- Minimum card width for the actions card is locked to the measured requirement, so shrinking can never squeeze or cut the label text. Measurements are cached by text + font size, and the whole layout re-measures on DPI / scale / card-size changes.
- Free-layout cards no longer hide auto-placed cards: auto positions now step below any hand-positioned card instead of overlapping it.

## 1.4.10 — 2026-12-08
### Changed
- The diagonal resize grip no longer paints on every card (the corner hot zone still resizes), so the mark stops sitting on top of the artwork.
- Widget size ceiling raised from 6×6 to 16×16 grid units, so a card can be pulled much wider/taller before it meets the desktop edge.

## 1.4.9 — 2026-12-08
### Changed
- Widget catalogue trimmed to the three keepers: 系统操作 / 工作收纳框 / 常用文档. All other built-in widget definitions and gallery entries are removed; old configs are pruned to the three ids.
- Cards now render at 1:1 on every DPI. Resizing changes only the card box: body text keeps its designed size, only clips below a readable floor; the header never scales.
- Corner radius is fixed at 18px and the radius sliders (appearance tab and theme fine-tune) are gone.
- Desktop cards drop the remaining hint copy: action descriptions and the empty-shelf guidance are no longer drawn.
- Widget settings page uses grouped rows inside one rounded panel per section (桌面 / 数据 / 关于), matching the dock settings layout.

## 1.4.8 — 2026-12-08
### Changed
- Desktop widget cards: removed every explanatory subtitle / hint line; titles are vertically centred and the typography now uses the same Noto Sans SC / Inter family as the settings UI, with larger sizes across clock, weather and system cards.
- Widget theme is now single-sourced from the dock `@theme`: settings shell, widget pages, desktop cards and control centre all read `CurrentWidgetTheme()`. Choosing a theme in either the widget page or the dock writes both `@theme` and the widget `theme` in the same tick, so the two never diverge.
- Layout: ≤6 cards keep the aligned two-rail layout; >6 cards switch to a dense five-column grid where every visible widget stays on screen, rows share top lines, and the whole grid shrinks uniformly on narrower desktops.

## 1.4.7 — 2026-12-08
### Changed
- Desktop card header typography: title 13 → 14.5 px, subtitle 9.5 → 10.5 px, subtitle line height 14 → 16 px. Subtitles stay on one line at both the 4-column and 5-column card widths.
- Ships the 1.4.6 two-rail desktop layout (clock / weather / system on the left, the two shelf cards beside them) with automatic re-packing on any work-area / DPI / scale / zoom change.

## 1.4.6 — 2026-12-08
### Fixed
- Desktop cards now pack into two aligned rails: clock / weather / system on the left, the two shelf cards beside them. Never-dragged cards no longer honour stale grid cells, so a fresh layout cannot overlap or strand a card in the middle of the desktop icons.
- Rail spacing advances by the visible card height (`h * cardZoom`) instead of a full grid slot, removing the 100 px+ gaps between stacked cards.
- `widgets-metrics` now drives a one-shot relayout: any work-area / DPI / scale / card-zoom change clears every `card-pos-*` and re-packs, then manual drags are saved and honoured again.
- `free-layout` only applies to cards with a saved `card-pos-*`; grid coordinates alone cannot stack two cards on top of each other.
- Verified by rewriting metrics to 1920x1080@1.00 on a 4K/150% display: positions were cleared, cards re-packed into the two rails, no overlap and no clipping.

## 1.4.5 — 2026-12-08
### Added
- FullWidget-style widget control centre: four-item nav (mine / add / themes / settings), category chips, search field, responsive 4–5 column gallery, two-pane detail editor and three theme cards with live mock previews.
### Fixed
- Preview thumbnails render the real card in-process instead of a glyph placeholder; theme mocks distinguish graphite / paper / aurora.
- Corrected a doubled scale factor that made "mine" collapse into a stair-step stack and cut the last row.
- Fixed the yellow `已添加` badge (`FromArgb` alpha/colour order), search placeholder hidden behind the empty TextBox, the last category chip clipped at the right edge, and the 316 px card height leaving a blank band.
- Panel now spans the full content width (`Tag=full`) and chooses 2–5 gallery columns from a 238 px minimum card width.

## 1.4.4 — 2026-12-08
### Changed
- Removed the duplicated "桌面组件" heading from the settings page; default visible cards are clock / weather / system.

## 1.4.3 — 2026-12-08
### Fixed
- Settings > 小组件: every card description now measures its wrapped height and draws with trimming disabled, so no explanation is cut by `EllipsisCharacter` or a fixed-height text box.
- The settings card list switches to one column when the panel is narrower than 900 logical px, preventing two narrow columns from crushing the text on 1K and minimum-width windows.
- Built-in cards no longer repeat the subtitle as a second description line when both strings are identical.
- The `已添加` badge has enough width for its larger font instead of rendering as `已…`.

### Changed
- Card titles use 16 px, descriptions/subtitles 11 px and badges 10 px; card height is derived from the measured text instead of a fixed 190 px block.
- The widget panel now fills the remaining viewport height (`Tag = fill`) and scrolls its own card list, removing the large blank band under the page.

## 1.4.2 — 2026-12-08
### Fixed
- Settings > 小组件: the embedded card list now receives mouse-wheel input before the Settings page's outer scroll filter. The list scrolls to cards below the viewport instead of leaving the wheel inert.

## 1.4.1 — 2026-12-08
### Fixed
- Single-card drag positions are now persisted: `Config.Save()` writes `independent-cards` and every `card-pos-*` key, so a card returns to the same physical position after restart.
- Card action hit-testing converts physical mouse coordinates to the card's logical coordinate space on high-DPI displays.
- Shelf cards now write Explorer file drops into the existing `shelf.txt` store instead of only logging them.

## 1.4.0 — 2026-12-08
### Added
- Every visible desktop card is now a separate native layered window, with per-card drag, 8 px snap, context menu, double-click settings and saved `card-pos-<id>` positions.
- 42-card catalogue covering all 38 FullWidget component ids, plus the four VineDock cards (`shelf-work`, `shelf-docs`, `system`, `actions`).
- `.vwz/.fwz/.zip` package import with `widget.json` manifest parsing, duplicate-id protection and `%APPDATA%\VineDock\widgets-packages` storage.
- Real weather (wttr.in), air quality (Open-Meteo) and USD/CNY exchange-rate (open.er-api) data with disk cache and offline fallback.
- Shelf cards accept Explorer file drops and write to the existing `shelf.txt` store.
- Settings > 小组件 now includes an independent-card-window switch and a package-import button.

### Fixed
- Weather parsing handles the `ArrayList` shape returned by `JavaScriptSerializer`.
- Card action hit-testing converts physical mouse coordinates to logical card coordinates on high-DPI displays.

## 1.3.87 — 2026-12-07
### Added
- VineWidget is now built into VineDock: six desktop cards, three themes, and the four-page control centre run in the main process.
- A `VineWidget` fixed-dock tile targets the internal `[widgets]` entry; no separate exe is installed or updated.
- Widget settings are stored in `%APPDATA%\VineDock\widgets.txt`.

## v3.0
### Fixed
- **Explorer restarts** (Fixes #7): the dock and menu bar screen space and the taskbar auto-hide are registered again.
- **Genie effect** (Fixes #8): the Windows minimize animation is suppressed while the genie effect is on (for the session only; restored on exit and at the next start). Not yet verified on a second display.
- **Dynamic Island at startup** (Fixes #9): it stays hidden when switched off. The startup case is not yet verified.
- **Auto-hide** (Fixes #19): a 0.4 s grace period before the dock slides away.
- **Start at sign-in is now opt-in.** Answering *No* in setup, silent installs and zip installs no longer turn autostart on. The every-minute scheduled task is gone: when enabled, a single at-logon task (`MacDockGuard`) is used; older minute-only tasks are replaced or removed.
- **Status bar popups.** Opening a menu or status panel closes the island, and a closing panel no longer disturbs the newer one.
- **Night Light slider.** Strength is applied silently through Windows' own settings handler, with no hidden Settings window; the current value is re-read when the panel opens and failed changes are retried.
- **Freezes and lag.** MacDock no longer waits on other apps' windows: focusing, minimizing, restoring and window repositioning are asynchronous, and window scanning runs on its own thread.
- **Memory paging stalls.** The dock no longer trims its own working set. It keeps itself resident and runs at above-normal priority, so it stays responsive under heavy load.
- **Screen flashing.** The menu bar and island are no longer re-raised when they are already on top.
- **Wi-Fi panel.** Rebuilt on the native Windows Wi-Fi API: names with special characters display and connect correctly.
- Clicking empty menu bar space closes menus, and quick taps outside are picked up.

### Added
- **Menu bar and island display** setting (Fixes #10). Not yet verified on a second display.
- **Show Launchpad button in Dock** switch (Fixes #13).
- **Space reserved under the menu bar** setting (Fixes #14).
- **What's new popup:** shown once after an update.
- **Support card** (UPI QR) in the welcome tour's new *Follow and support* page and in Settings > About This PC.
- **Bluetooth scanning.** The Bluetooth panel finds and pairs new devices, with an activity spinner and a *Bluetooth Settings...* link.
- **Bluetooth status icon** in the menu bar shows off, on or connected.
- **Control Center icons** redrawn in the macOS 27 style: sharp vector glyphs and accent-coloured active toggles.
- Wi-Fi password prompt for new networks, and again when a saved password no longer works.
- The Wi-Fi panel shows the cached list at once, then a fresh scan; saved networks are marked, with a *Wi-Fi Settings...* link and a hint when Location access is off.
- "What's new in 3.0" page in the welcome tour.

### Changed
- Per-user installer asks before enabling start at sign-in, writes `install.log` and has a cleaner uninstaller.
- Long status text in menu bar panels gets the width it needs.

## v2.0
### Added
- **Use original app icons** toggle (Settings > Icons): show each app's own icon instead of the MacDock icon pack; per-app choice and custom icons from the right-click menu.
- **Folders dropped on a dock icon are pinned** instead of being opened with the app; hold Shift or Ctrl to move or copy into a folder icon.

### Changed
- **Smoother scrolling** in Settings and Mission Control: a critically damped spring glides wheel notches together, and the page snapshot is reused instead of re-taken per notch.
- Window previews refresh when the exe changes, an entry is 10 minutes old, or a new window appears.
- Taskbar sync: owned windows (dialogs, pop-ups) are no longer shown as taskbar buttons, and UWP windows hosted by ApplicationFrameHost resolve to the real app.
- Mission Control: closing a window drops its tile and relayouts; thumbnails re-place correctly when cells move.
- Frame-time logging is off outside profiling, removing needless frame drops.

### Updating
- Apple menu > **Check for Updates...** downloads this release's zip and swaps in the new MacDock.exe automatically.

## v1.9
### Added
- **Tray icons in the status bar**, with a collapsible tray and an arrow toggle; sharper tray icons and fixed click routing.
- **Apple menu**: Auto-hide Dock and Check for Updates.
- **Battery saver** toggle.
- **CPU and RAM** status bar toggles.
- **Profile picture** support.
- New **iOS-style Settings sidebar icons**.

### Changed
- Settings: fade, tidier spacing, smooth scrolling and a consistent Inter type scale.
- Dark dock icons.
- Faster startup via an icon cache.
- Smoother dock hover magnify.
- Second click closes status bar menus.

### Fixed
- Idle Dynamic Island circle.
- Launchpad issue with dark icons.
- Web apps show their own icon in the running dock.

## v1.8
### Added
- **Screenshot and screen record** buttons, in the menu bar and as Control Center tiles. The status bar buttons and the Control Center tiles are independent toggles in Settings.
- **Launchpad sort by install date** (newest first).
- **Control Center dark mode tile.**
- **Customizable Control Center**: tiles can be edited, removed and added, reordered by drag and drop, and resized.
- **Hide Start icon** option in Settings.
- **Dock corner radius** setting.
- New **Recycle Bin icon**.

### Fixed
- Scrolling in folder fans and in Settings.
- Launchpad context menu now flips to stay on screen.

## v1.7
### Added
- **Folder fan redesign**: labels lean along the arc and thumbnails tilt like the macOS Dock; an "Open in Explorer" arrow sits at the top of the fan.
- **Click-to-pin folder fans**: clicking a folder stack opens its fan and keeps it open; click the folder or the chevron tile to fold it back.
- **Dock tile chevron**: while a fan is open its dock slot becomes a dark tile with a chevron, fading and scaling smoothly in and out.
- **Emoji in Dynamic Island** notifications (rendered with Segoe UI Emoji).
- **Uninstall from Launchpad** now finds uninstallers shipped next to apps that don't register one.

### Changed
- LocalSend uses TLS 1.2 and 1.3 and disables Expect: 100-continue for better compatibility with newer peers.
- Icons are never blank: fully transparent icons fall back to a rounded tile with the app's initial (also in Mission Control).

## v1.6
### Added
- **Show Dynamic Island** toggle in Settings (Menu Bar & Island): hide or show the Island pill live.
- **Admin apps in the dock**: elevated (run as administrator) apps now appear and show as running.
- **Dock clamp**: maximized windows no longer reach below the dock's top edge, even for apps that ignore the work area.
- **Settings fade**: the Settings window fades out when closed.

### Changed
- Smoother icon glide when apps open or close; running-only apps keep a stable order.
- Hover previews wait for the cursor to rest, so fast sweeps across the dock stay smooth.
- Preview card sits above the icon label, with a larger red close button in its corner.
- No icon magnify, preview pop-up or auto-hide reveal while dragging or resizing a window past the dock.
- The hovered icon in a folder fan now draws on top of its neighbours.

## v1.5
### Added
- **Close all windows** option in the dock icon context menu: closes every window of an app in one go.
- **Taskbar restore on exit**: quitting MacDock (or `MacDock.exe /restore`) brings the Windows taskbar back automatically, so it can no longer stay hidden after the dock exits.
- **Launchpad search pill**: the Launchpad search field is now a glass pill, with the sort button matched to it.
- **Dynamic Island text**: crisper, better-fitted text in the Island pill.
- **Auto-hide dock** option (`@auto-hide-dock on` in `dock.txt`).

### Changed
- **Sharper dock icons at high DPI**: icons are rendered at a size that follows the dock size, zoom and display scale (125%+) instead of being stretched, which removes the blurriness.
- **LocalSend panel blur**: the LocalSend panel uses the same background blur as the other panels.

### Fixed
- **Auto-hide dock**: the dock reliably slides back in/out and no longer gets stuck hidden after toggling.
- **Never quits**: closing or force-closing any app, including Claude, can no longer take MacDock down. Force quit only kills the target app's own processes, and a guard task relaunches the dock if it is ever killed.
- Every build embeds the MacDock logo icon (a build check fails if it is missing).

### Memory use (measured, v1.5 on Windows 11, 1920x1080)
About 7-43 MB working set while idle (average ~24 MB over a minute, because Windows trims it), ~92-103 MB private bytes, and a peak working set of ~140 MB since launch (start-up and opening Launchpad). Your numbers will vary with the number of pinned apps and icon packs.

## v1.4
### Added
- **Reworked Genie minimize**: slice-based effect with a bottom-first pull, an accelerating curve and even frame pacing, so windows are sucked into (and restored from) the dock icon more smoothly.
- **LocalSend from Explorer**: a "Send to > MacDock LocalSend" shortcut and `MacDock.exe --send <file>` queue files for the LocalSend panel; optional autosave to accept incoming files without a prompt.
- **Keyboard access**: `Ctrl+Alt+Shift+D` puts the keyboard on the dock (arrows, Home/End, Enter to open, Menu key for the context menu, Esc to leave).
- **Multi-monitor and DPI**: choose the dock monitor (`monitor=` in `docksize.txt`); layout and fonts follow the monitor's DPI (per-monitor DPI manifest).
- **Windows theme and Reduce Motion**: follows the Windows colour mode and "Animation effects" switch; with animations off the bounce and open/close effects are instant.
- **Start-menu style Launchpad/All Apps motion**: short rise-and-fade open/close, prewarmed hidden copy, background-blurred backdrop.
- **Uninstall from Launchpad**: uses the program's own uninstaller (UAC when needed) and hides leftovers of programs that no longer exist.
- Window preview close button and an updated app logo used for every MacDock window.

### Changed
- Launched apps are brought to the front once their window appears; a single short bounce acknowledges a launch.
- Dragging a dock icon starts immediately (no long press).
- Settings window stays above the dock and maximizes into the area above it.
- Popup menus capture a margin around them so the glass blur is correct at the edges.
- MacDock relaunches itself through Explorer when started from a terminal or another app, so it is never tied to that process.
- Notifications and window-preview improvements, Win32 interop cleanups.

### Fixed
- Window previews and focus helpers when a window is minimized or topmost.
- Stale or missing icons in Launchpad.

## v1.3### Added
- **Drag and drop**: drop files onto dock apps to open them with that app.
- **Launchpad sort icon** for ordering apps.
- Executable metadata (version info) and an application manifest.

### Changed
- **Antivirus hardening** to reduce false positives: the optional guard task is now opt-in; restarts no longer go through `cmd`/`ping`; the installer no longer uses PowerShell with `ExecutionPolicy Bypass`; installer output is transparent about what it does.
- Faster folder hover.
- Win32 interop cleanups and window preview improvements.

### Fixed
- Build error from missing keyboard-hook declarations in `Win32.cs`.

## v1.2
### Added
- **LocalSend**: AirDrop-style file sharing with nearby devices (LocalSend v2 protocol), with a built-in loopback self-test (`MacDock.exe --ls-selftest`).
- **Downloads and folder fan**: folders on the dock open as a Fan, Grid or List. Includes curve and grow options, hover grow, a right-click menu, and drag-to-Recycle-Bin.
- **Folder colors** and **rename** for dock folders (rename also works in Launchpad).
- **Media tile** in Control Center showing artwork and the current title.
- **New Control Center tiles**: Night light, Project, Battery saver and Airplane mode.
- **Dock size and magnification** sliders in Settings > Dock.
- **Fullscreen handling**: the dock, top bar and Dynamic Island step aside while a fullscreen app owns the display.
- **Settings open animation** and hover glyphs on the traffic-light buttons.

### Changed
- Menus now open above the title.
- Window preview and Win32 helper cleanups.

### Fixed
- Frosted-glass background on popup menus.
- Dock, bar and island visibility after sleep, unlock and display changes.

## v1.1
- Window previews on dock icon hover (DWM thumbnails, click to focus) and a jitter fix.
- Dynamic Island clipboard history.
- Pinned apps match running windows by shortcut target, AppUserModelID and Store package.
- `Install.bat` / `Uninstall.bat` and an install guide in the README.

## v1.0
- Initial release: dock with magnification and genie minimize, top menu bar, Dynamic Island, Control Center, Mission Control, Launchpad, Spotlight, Settings app, icon packs and notification capture.
