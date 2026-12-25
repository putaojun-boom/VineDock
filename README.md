# VineDock

A macOS-style desktop shell for Windows 11, written in C# (WinForms). It builds with the compiler that ships with Windows, so no SDK is needed.

完整重建请运行发布包根目录的 `一键重建.cmd`。重建前后会自动比对源码。运行 `验证\源码核查.ps1` 可与随包清单核对。

See the [changelog](CHANGELOG.md) for what's new in v1.0.7: online update now has a standalone prominent button "检查更新 v1.0.7" under Settings → 备份与关于 → 在线更新. Clicking it checks the latest version immediately; when a newer version exists, a single confirmation dialog opens (current version, new version, notes), and confirming downloads the installer (SHA-256 verified when provided), exits VineDock and silently installs it in the current install folder. The old multi-row update setup is collapsed into the button, a status note and a small source row; the first click without a source lets you save the address once and continues automatically. Version unified as 1.0.7; targeted real-device checks only; exes remain unsigned and SHA256 lists are authoritative.

## Built-in VineWidget (1.4.1+)

The VineWidget desktop-card system now runs inside the VineDock process. The fixed dock exposes a `VineWidget` tile that targets the internal `[widgets]` entry; there is no separate VineWidget.exe to install or update. Widget settings live in `%APPDATA%\VineDock\widgets.txt`.

- 2.3.44 adds the `GitHub 热榜` card: a 340×312 card with ranked repos (总榜 / 近 30 天新星), language dot and description, click to open on GitHub, wheel or segmented tabs to switch lists, right-click refresh, 30-minute background refresh with on-disk cache fallback for offline use. Existing non-empty desktops get it once, placed to the right of the current card column; `GitHub 热榜` is also available as a switch in 设置 → 我的组件.
- 1.4.30 introduced four built-in cards; 1.4.49 adds the fifth switchable clock card (数字 / 极简 / 表盘): the 农历月历 + 节日倒数、工作收纳框、常用文档、系统操作（5 行 + 锁定/睡眠/重启/关机/计算器图标托盘）and the clock now share the same card frame. 逐小时天气、七日天气、系统监控三张信息卡已移除，组件包导入和“添加组件”页也不再提供。右上角固定按钮为 22×24 白色竖版推钉，点击后在白/银白与主题强调色间切换；固定后卡片不可拖动/缩放，但按钮和输入框仍可点击。工作收纳框与常用文档已去掉 `＋` 加号，文件仍可直接拖入。
- 1.4.31 fixes the Dock wait cursor / spinner: a 100 ms cursor guard plus per-tick reset keeps the normal arrow across the strip. Startup no longer warms the Downloads fan on the UI thread, and idle fullscreen/taskbar polling is throttled to ~150 ms.
- 1.4.32 aligns the shutdown and countdown fields in the system-actions card to one 104 px column, with 64 px `设置` / `开始` buttons. Shutdown now uses the same `HH:MM:SS` format as the countdown (`30` minutes shows `00:30:00`).
- 1.4.34 left-aligns the five action labels, makes every action button and both fields 96×30 with one bold control font, and gives the buttons a faint neutral fill so they read separately from the white input boxes.
- 1.4.35 adds magnetic alignment guides while dragging or resizing a card: edges and centres snap within 9 px to another visible card, and two thin top-most click-through blue strips mark the active vertical/horizontal guide without blocking clicks.
- 1.4.36 deepens the five system-action button fills from near-white `#F1F1F1` to a standard light-neutral `#E7E8EA`, so they read as buttons next to the white inline fields; size, radius, font and spacing are unchanged.
- 1.4.37 replaces the power-tray sleep semicircle with a solid crescent moon from the supplied `03-睡眠-月牙` reference, and switches the VineDock widget Dock icon to a single mint V on a dark rounded tile with no colour dots. The default tile name/tooltip is now `VineDock小组件`; Settings keeps Noto Sans SC as its Chinese face.
- 1.4.38 fixes the 24-hour limit in the shutdown field: it now accepts minutes (`30`, `1440`) or `HH:MM` / `HH:MM:SS` (`01:40`, `24:00:00`), caps both shutdown and countdown at 24 hours, and widens the inline editor so the eight-character value is fully visible.
- 1.4.39 fixes the island's missing album art and seek bar: song-detail parsing now uses `album.picUrl` / `blurPicUrl` and scores title+artist so piano covers don't win; the seek hit box grows from 14 px to 22 px and commits the island clock immediately so it no longer snaps back. Expanded redraw is throttled to 10 fps, polling to about 1 s, and paused state follows the active audio session.
- 1.4.40 fixes the system-actions sleep button by routing it through `PowerActions.Sleep()` (shutdown privilege + native `SetSuspendState`, with a monitor-off fallback for Modern Standby). Restart/shutdown confirmations now use a temporary top-most owner so they stay visible above the foreground app; the timer/shutdown inline editors remain owned by the active card and no longer force `TopMost`.
- 1.4.41 stabilises the island play/pause glyph: the two media pollers can disagree for a frame or two, so the shown state now has to hold for 1.4 s before it changes. The click target follows the glyph instead of an instantaneous raw flag, and NetEase no longer falls back to Windows' unrelated current session. When NetEase has no SMTC session the button sends `VK_MEDIA_PLAY_PAUSE` (its old `Ctrl+Alt+P` did nothing here), and playback state also checks the session peak so a paused-but-Active session shows the play glyph.
- 1.4.42 unifies the island's top bar typography: the date, weekday and clock now all use the clock's `Microsoft YaHei UI` 11 px Bold face and full-opacity ink, instead of a 9.5 px Regular muted date; the centred pair keeps its position and avoids truncation.
- 1.4.43 caps the system-actions countdown at 60 minutes (over-range input is clamped to `01:00:00`) and turns the shutdown field into a live remaining `HH:MM:SS` countdown from the current time, refreshed every 0.5 s instead of once every 30 s.
- 1.4.44 moves the widget settings page off its fixed snow palette: cards, ink, separators, switches and slider now come from `ThemePalette`, so graphite/aurora render dark and paper stays light; `SettingsForm` also rebuilds on `WM_SETTINGCHANGE` when `@theme=system` follows Windows.
- 1.4.45 stabilizes NetEase's no-SMTC island display: it enumerates all top-level player windows instead of trusting `MainWindowTitle`, prefers the visible `song - artist` title, skips desktop-lyrics/mini-player/IME helper titles, keeps the last real track through short title gaps, preserves cover and duration across polls, and freezes the local playhead while paused. Real seek still remains unavailable without a NetEase SMTC session.
- 1.4.46 preserves an intentional all-off widget state: `visible=` is now distinguished from a missing `visible` key, so switching all four cards off survives a restart instead of restoring the default four. A missing key still seeds the default set on first run.
- 1.4.48 makes the island play/pause glyph respond on the click: the displayed state flips immediately, a 900 ms command window keeps stale polls from restarting the 1.4 s anti-flicker hold, and rapid clicks alternate against the just-shown glyph instead of resending the same direction. If the player has not confirmed by the end of the window, the glyph falls back to the real state without a second debounce.
- 1.4.51 makes the island's hover entry immediate: the expand ease rises from 15/s to 26/s, the collapse wait drops from 380 ms to 300 ms, and a per-tick cursor hit test against the painted pill covers layered windows that miss `WM_MOUSEENTER` / `WM_MOUSEMOVE`. Verified expanded at 120 ms after the pointer reaches the island.
- 1.4.63 stops the island's volume rail from being armed by a click: the press and release are read from `GetAsyncKeyState`, and the rail only follows the pointer while the left button is physically held, so a missed `WM_LBUTTONUP` can no longer keep writing the volume down as the mouse moves.
- 1.4.62 snaps a shelf card's width to the tile grid (`columns × 102 + 46` logical px) so the tiles always end on the right padding instead of leaving a whole empty column behind — and any off-grid width, from an old config or a DPI change, spreads the leftover into the gaps rather than into a black strip.
- 1.4.59 reads the volume slider's left button from the OS (`GetAsyncKeyState`) instead of `Control.MouseButtons`, and ends a drag the moment the window loses capture — a click no longer leaves the knob following a pointer that is not holding the button.
- 1.4.58 makes that a live rule rather than a startup one: a shelf re-measures its content height on every resize frame and again when the drag ends, so the frame can never be pulled taller than its last row of tiles and the saved size matches what you see.
- 1.4.57 sizes a shelf card to its contents — `HeaderH + ShelfRequiredHeight(items, width)` — so it grows for more apps and shrinks back when they are removed, and the `‹ 1 / 2 ›` pager is gone for good: no page control can appear at the bottom of the card.
- 1.4.56 keeps the volume knob under the pointer: a drag no longer reads the endpoint level back mid-move (a one-frame stale reply used to yank the knob backwards), writes through the new `Audio.SetVolumeQuick`, and settles once with the verified `Audio.SetVolume` on release. The control centre skips its volume poll while the knob is held.
- 1.4.55 strips the Windows shortcut badge from shelf icons: a `.lnk` is resolved to its `IconLocation` or `TargetPath` before the shell icon is read, packaged links fall back to their `AppUserModelID`, and a link that resolves to nothing shows a placeholder instead of the blue arrow.
- 1.4.54 stops the sound / brightness sliders from following a bare pointer: the panel only advances a slider while the left button is held, releases the drag on button-up (including a lost `WM_LBUTTONUP` on a no-activate layered window), and clears any leftover drag state when the panel closes.
- 1.4.53 drops shelf paging: the work shelf and common-documents card now measure their real height instead of the 312 px design baseline, so the `‹ 1 / 2 ›` pager disappears whenever every item fits, and the card grows to `rows × 100 + 78` logical pixels when it needs more room. Paging survives only as a fallback for shelves taller than the screen.
- 1.4.52 hides `.lnk` / `.url` / `.exe` / `.appref-ms` suffixes in the work shelf and common-documents card, pages the shelves by the current 6×2 grid (`‹ 1 / 2 ›` when there are more than 12 items, with absolute item indices), and stops a double-click on a shelf item from opening widget settings: the item launches once, while a double-click on empty card space still opens settings.
- 1.4.49 adds the switchable clock card: `clock-style=digital|minimal|analog` is shared by the desktop card and Settings, and the “时钟款式” segmented control switches all three faces immediately. The card keeps the existing pin, drag, resize and theme behaviour; existing non-empty desktops get the clock once, while an intentional all-off `visible=` stays off.
- 1.4.50 persists the `clock-widget-migrated` marker, so turning the clock card off while other cards stay visible no longer re-adds it on the next launch.
- 1.4.47 removes confirmed-dead private/internal code (`searchUrl`, `regionBounds`, `WidgetDef.Custom/PackagePath`, `PanelRow.ConfirmExtra`, `DownloadsFan.Margin`, `TopBar.desktopBarShown`) and clears member-hiding warnings on `SettingsForm.Margin`, `DownloadsFan.Layout`, `WindowPreview.Layout/Paint` and `SetRow.Click`. Fields that are never assigned but still read by runtime branches are kept to avoid behaviour changes.
- 工作收纳框 / 常用文档按 `shelf.txt` 列出条目，显示图片缩略图或系统图标；条目可拖动排序、跨框移动，悬停 `×` 删除，点击条目打开文件。拖入资源管理器文件即可加入收纳框。
- Every visible card is its own framed-less native layered window; drag one card without moving the others. Positions are saved as `card-pos-<id>`.
- Component colours follow the global appearance theme (石墨 / 雪白 / 极光). There is no per-widget theme switcher.
- Weather uses wttr.in plus Open-Meteo; weather is cached under `%APPDATA%\VineDock\weather.json`.


## Installation guide
**Requirements:** Windows 11 (Windows 10 mostly works), x64, .NET Framework 4.x (already part of Windows). No admin rights and no SDK needed.

1. 本发行版为自用版本，直接运行 `VineDock.exe`（或解压后用 `Install.bat` 安装到本机），不需要联网下载。
2. Extract the zip to any folder (right-click > Extract All).
3. Double-click `Install.bat`. If SmartScreen says "Windows protected your PC", click **More info > Run anyway**.
4. VineDock is copied to `%LOCALAPPDATA%\VineDock`, a Start Menu shortcut is created, and the dock starts. It does not start at login until you turn that on in VineDock Settings.

If Defender blocks or quarantines it, see [Why does Windows Defender flag VineDock?](#why-does-windows-defender-flag-VINEDOCK).

**Quitting:** quitting VineDock from its menu restores the Windows taskbar automatically. If VineDock is killed while the taskbar is hidden, run `VineDock.exe /restore`.

**Start / restart:** open *VineDock* from the Start Menu, or run `%LOCALAPPDATA%\VineDock\bin\VineDock.exe`. To restart it, exit VineDock and start it again from the Start Menu. If the taskbar stays hidden after a crash, run `VineDock.exe /restore` (or `mac-dock\restore-taskbar.bat` from the repo).

**Uninstall:** run `Uninstall.bat` from the extracted folder (or `%LOCALAPPDATA%\VineDock\Uninstall.bat`). It restores the taskbar, stops VineDock, removes autostart, the `VineDockGuard` task and the shortcut, and deletes the install folder. Pins and settings in `%APPDATA%\VineDock` are kept until you delete that folder.

## Why does Windows Defender flag VineDock?
Short version: **it is a false positive**, but it is understandable why it happens.

- **Unsigned, new, self-built.** The exe is built with the C# compiler that ships with Windows and has no code-signing certificate. In particular, version 3.3.30's installer, uninstaller and all included executables are **NotSigned**; verify the SHA256 lists (`SHA256.txt`, `发布文件.sha256`) instead. Unsigned executables with few downloads have no reputation, so SmartScreen and Defender's cloud heuristics treat them cautiously.
- **It does the things a shell does.** VineDock uses global/low-level Windows hooks (keyboard, gestures), enumerates and thumbnails other apps' windows (window enumeration, DWM), applies glass effects with `SetWindowCompositionAttribute`, simulates input, hides or replaces taskbar behavior, and registers startup entries. Heuristic engines associate that combination with keyloggers and droppers, even though here it is used for the dock, menu bar and window previews.
- **What it does not do:** VineDock has no account and no analytics or telemetry code. Its network use is limited to optional online features you enable, such as fetching favicons for website pins.

You do not have to take our word for it:
- The source is fully open in this repo. Read it, or build it yourself: `mac-dock\build.bat` (run it from a folder path without a `#` in it).
- Check the zip's SHA256 (listed in each release) and upload the file to [VirusTotal](https://www.virustotal.com/); a few engines may flag it heuristically.

**If Defender quarantined it:** Windows Security > Virus & threat protection > Protection history > select the item > Actions > **Restore** (or Allow on device). To stop it being re-flagged, add an exclusion: Virus & threat protection > Manage settings > Exclusions > Add or remove exclusions > Add an exclusion > Folder > `%LOCALAPPDATA%\VineDock`. Then re-run `Install.bat`.

**Help us:** you can report the false positive to Microsoft at <https://www.microsoft.com/en-us/wdsi/filesubmission> (choose "Software developer", upload the exe). Each accepted report improves detection for everyone.
## Features
- **Dock**: magnification, running indicators, drag to reorder, drop files on apps, and a working Recycle Bin. Pins live in `dock.txt` (apps, folders, files, websites, `ms-settings:` links).
- **Genie minimize**: windows are sucked into their dock icon and flow back out, drawn from live window thumbnails.
- **Top menu bar**: Apple-style menu, per-app menus, CPU/RAM readout, Wi-Fi, Bluetooth, volume, battery, clock, and optional hiding of the Windows taskbar.
- **Dynamic Island**: a small pill at the top that springs open for notifications, power events, now-playing media and a hover peek.
- **Window previews**: hover a dock icon to see live thumbnails of its windows (DWM); click one to focus it.
- **Clipboard history**: the Dynamic Island keeps recent copied items so you can peek and re-copy them.
- **Notifications**: Windows notifications are read straight from the system database, so they show up instantly.
- **Control Center**: Wi-Fi, Bluetooth, Focus, display brightness and sound sliders, using real Windows APIs.
- **Mission Control and Launchpad**: overview of every open window plus an All Apps page; add apps to the dock by dragging.
- **Touchpad gestures**: 4- or 5-finger swipe up/down on a Precision Touchpad opens and closes Mission Control.
- **Spotlight**: global hotkey search.
- **Settings app**: dock, theme and icon options.
- **App icons**: every app shows its own original icon.
- **Web apps**: Brave, Edge and Chrome "Install as app" windows are treated as their own apps.
- **Downloads and folder fan**: dock folders open as a Fan, Grid or List, with folder colors, rename and drag to the Recycle Bin.
- **Media tile and more Control Center tiles**: now-playing artwork and title, Night light, Project, Battery saver, Airplane mode.
- **Fullscreen aware**: the dock, bar and island hide for fullscreen apps.
- **Native glass**: DWM background blur on the dock, bar, menus and panels.

## Screenshots (v1.5)
完整重建请运行发布包根目录的 `一键重建.cmd`。重建前后会自动比对源码。运行 `验证\源码核查.ps1` 可与随包清单核对。

![Dock magnification](screenshots/v1.5/dock-magnify.jpg)

![Launchpad with the search pill](screenshots/v1.5/launchpad.jpg)

![Control Center](screenshots/v1.5/control-center.jpg)

![VineDock Settings](screenshots/v1.5/settings.jpg)

![Apple menu](screenshots/v1.5/apple-menu.jpg)

Screenshots were taken on dark mode only; light mode was not captured for this release.

## Memory use
Measured on the v1.5 build on Windows 11 (1920x1080) with the dock idle: **~7-43 MB working set** (about 24 MB average over a minute; Windows trims it), **~92-103 MB private bytes**, and a **peak working set of ~140 MB** since launch (start-up and opening Launchpad). Numbers vary with how many apps you pin and which icon packs you load.
## Videos
- [Demo 1](docs/demo-1.mp4)
- [Demo 2](docs/demo-2.mp4)

## Build from source
Requires only Windows 10/11:

```
cd mac-dock
build.bat
```

`build.bat` builds and deploys the live copy to `%LOCALAPPDATA%\VineDock\VineDock.exe` (flat folder, started by the `VineDockGuard` task); no exe stays in `mac-dock/`. To package your own build, put it in `bin/` next to `icons/` and `dark-icons/` and run `Install.bat`. Run `restore-taskbar.bat` if the taskbar stays hidden.

## Configuration
Edit `mac-dock/dock.txt`. Lines starting with `#` are ignored; `Label | target` sets a custom name; `---` starts the right-hand section; `@hide-taskbar on|off` toggles the taskbar.

## Credits
Fonts: Inter (SIL Open Font License). Icons in `icons/` and `dark-icons/` belong to their respective authors.

