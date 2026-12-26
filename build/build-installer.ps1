param([string]$Version = "")

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
Set-Location $project
New-Item -ItemType Directory -Force scratch | Out-Null

$assembly = [IO.File]::ReadAllText((Join-Path $project 'src\VineDock\Core\AssemblyInfo.cs'))
$m = [regex]::Match($assembly, '(?m)^\s*internal const string Version = "(\d+\.\d+\.\d+)";')
if (!$m.Success) { throw '无法读取 VineRelease.Version，取消打包。' }
$expected = $m.Groups[1].Value
if ($Version -and $Version -cne $expected) { throw "指定版本与源码版本 $expected 不一致" }
$Version = $expected
function Assert-VineVersion([string]$file) {
    $actual = (Get-Item -LiteralPath $file).VersionInfo.FileVersion
    if ($actual -cne $expected) { throw "$file 版本 $actual 与源码版本 $expected 不一致，请重新构建。" }
}

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "找不到 csc.exe：$csc" }
if (-not (Test-Path 'scratch\VineDock.new.exe')) { throw '缺少 scratch\VineDock.new.exe，请先运行 重建.ps1。' }
if (-not (Test-Path 'scratch\VineIsland.exe')) { throw '缺少 scratch\VineIsland.exe，请先运行 重建.ps1。' }

Assert-VineVersion 'scratch\VineDock.new.exe'
Assert-VineVersion 'scratch\VineIsland.exe'
$iconStaging = Join-Path $project 'scratch\icon-pack'
$iconZip = Join-Path $project 'scratch\IconPack.zip'
if (Test-Path $iconStaging) { Remove-Item -LiteralPath $iconStaging -Recurse -Force }
New-Item -ItemType Directory -Force (Join-Path $iconStaging 'icons'), (Join-Path $iconStaging 'icons-dark') | Out-Null
Copy-Item -Path 'assets\icons\*.png' -Destination (Join-Path $iconStaging 'icons') -Force
Copy-Item -Path 'assets\icons-dark\*.png' -Destination (Join-Path $iconStaging 'icons-dark') -Force
if (Test-Path $iconZip) { Remove-Item -LiteralPath $iconZip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($iconStaging, $iconZip, [IO.Compression.CompressionLevel]::Optimal, $false)

$mirrorRoot = Join-Path $project 'tools\MirrorDock'
$mirrorExe = Join-Path $mirrorRoot 'mirror_dock.exe'
if (-not (Test-Path -LiteralPath $mirrorExe)) { throw '缺少手机镜像引擎 tools\MirrorDock\mirror_dock.exe，取消打包。' }
$mirrorStaging = Join-Path $project 'scratch\mirror-pack'
$mirrorZip = Join-Path $project 'scratch\MirrorDockPayload.zip'
if (Test-Path -LiteralPath $mirrorStaging) { Remove-Item -LiteralPath $mirrorStaging -Recurse -Force }
New-Item -ItemType Directory -Force $mirrorStaging | Out-Null
Copy-Item -Path (Join-Path $project 'tools\*') -Destination $mirrorStaging -Recurse -Force
if (Test-Path -LiteralPath $mirrorZip) { Remove-Item -LiteralPath $mirrorZip -Force }
[IO.Compression.ZipFile]::CreateFromDirectory($mirrorStaging, $mirrorZip, [IO.Compression.CompressionLevel]::Optimal, $false)
$mirrorManifest = foreach($file in (Get-ChildItem -LiteralPath $mirrorRoot -Recurse -File | Sort-Object FullName)) {
    $rel = $file.FullName.Substring((Join-Path $project 'tools').Length + 1).Replace('\','/')
    $rel + '|' + (Get-FileHash -LiteralPath $file.FullName).Hash
}
[IO.File]::WriteAllLines((Join-Path $project 'scratch\installed-mirror.txt'),[string[]]$mirrorManifest)

$uninstaller = "scratch\VineUninstall-$Version.exe"
$setup = "scratch\VineDockSetup-$Version.exe"

& $csc /nologo /target:winexe /codepage:65001 /optimize+ /win32icon:assets\App\vinedock.ico /r:System.Windows.Forms.dll /out:scratch\VineDockRecovery.exe /define:RECOVERY_APP src\VineDock\Core\AssemblyInfo.cs src\installer\Recovery.cs
if ($LASTEXITCODE -ne 0) { throw "恢复工具编译失败" }
Assert-VineVersion 'scratch\VineDockRecovery.exe'
$icons = foreach($folder in 'icons','icons-dark') {
    foreach($file in (Get-ChildItem -LiteralPath (Join-Path $iconStaging $folder) -Filter '*.png' -File)) {
        $folder+'|'+$file.Name+'|'+(Get-FileHash -LiteralPath $file.FullName).Hash
    }
}
[IO.File]::WriteAllLines((Join-Path $project 'scratch\installed-icons.txt'),[string[]]$icons)
$uninstallArgs = @(
    '/define:UNINSTALL_APP',
    '/resource:scratch\installed-icons.txt,installed-icons.txt',
    '/resource:scratch\installed-mirror.txt,installed-mirror.txt',
    '/nologo', '/target:winexe', '/codepage:65001',
    '/main:VineDockUninstaller.Program', '/optimize+',
    '/win32icon:assets\App\vinedock.ico',
    '/win32manifest:src\installer\Setup.manifest',
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll',
    "/out:$uninstaller",
    'src\VineDock\Core\AssemblyInfo.cs', 'src\installer\InstallationProcesses.cs', 'src\installer\Uninstaller.cs'
)
& $csc @uninstallArgs
if ($LASTEXITCODE -ne 0) { throw "卸载程序编译失败，exit=$LASTEXITCODE" }

Assert-VineVersion $uninstaller
$setupArgs = @(
    '/define:SETUP_APP',
    '/resource:scratch\VineDockRecovery.exe,RecoveryPayload.exe',
    '/nologo', '/target:winexe', '/codepage:65001',
    '/main:VineDockSetup', '/optimize+',
    '/win32icon:assets\App\vinedock.ico',
    '/win32manifest:src\installer\Setup.manifest',
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll',
    '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll',
    '/resource:scratch\VineDock.new.exe,VineDockPayload.exe',
    '/resource:scratch\VineIsland.exe,VineIslandPayload.exe',
    "/resource:$uninstaller,UninstallPayload.exe",
    '/resource:assets\App\settings.ico,SettingsIcon.ico',
    '/resource:assets\defaults\dock.txt,DefaultDock.txt',
    '/resource:assets\defaults\widgets.txt,DefaultWidgets.txt',
    '/resource:assets\defaults\iconmap.txt,DefaultIconMap.txt',
    '/resource:assets\defaults\avatar.png,DefaultAvatar.png',
    '/resource:assets\defaults\launchpad-sort.txt,DefaultLaunchpadSort.txt',
    '/resource:assets\defaults\launchpad-usage.txt,DefaultLaunchpadUsage.txt',
    '/resource:assets\App\mirror.ico,MirrorIcon.ico',
    '/resource:assets\App\vinedock.ico,BrandIcon.ico',
    '/resource:assets\App\apps.ico,AppsIcon.ico',
    "/resource:$iconZip,IconPack.zip",
    "/resource:$mirrorZip,MirrorDockPayload.zip",
    "/out:$setup",
    'src\VineDock\Core\AssemblyInfo.cs', 'src\installer\InstallationProcesses.cs', 'src\installer\Setup.cs'
)
& $csc @setupArgs
if ($LASTEXITCODE -ne 0) { throw "安装程序编译失败，exit=$LASTEXITCODE" }

Assert-VineVersion $setup
Write-Host "卸载程序：$uninstaller"
Write-Host "安装程序：$setup"
