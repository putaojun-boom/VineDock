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
$mirrorRoot = Join-Path $project 'tools\MirrorDock'
if (!(Test-Path -LiteralPath (Join-Path $mirrorRoot 'mirror_dock.exe'))) { throw '缺少手机镜像引擎，取消打包。' }
$mirrorFiles = @(Get-ChildItem -LiteralPath $mirrorRoot -Recurse -File | Sort-Object FullName)
$mirrorManifest = foreach($file in $mirrorFiles) {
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
    foreach($file in (Get-ChildItem -LiteralPath (Join-Path $project "assets\$folder") -Filter '*.png' -File)) {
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

# Use a single dictionary across both executables and both icon sets.
# Store original file bytes in the ZIP; compress the entire ZIP just once.
$files = [ordered]@{
    'VineDockPayload.exe' = 'scratch\VineDock.new.exe'
    'VineIslandPayload.exe' = 'scratch\VineIsland.exe'
    'RecoveryPayload.exe' = 'scratch\VineDockRecovery.exe'
    'UninstallPayload.exe' = $uninstaller
    'BrandIcon.ico' = 'assets\App\vinedock.ico'
    'SettingsIcon.ico' = 'assets\App\settings.ico'
    'MirrorIcon.ico' = 'assets\App\mirror.ico'
    'AppsIcon.ico' = 'assets\App\apps.ico'
    'DefaultDock.txt' = 'assets\defaults\dock.txt'
    'DefaultWidgets.txt' = 'assets\defaults\widgets.txt'
    'DefaultIconMap.txt' = 'assets\defaults\iconmap.txt'
    'DefaultAvatar.png' = 'assets\defaults\avatar.png'
    'DefaultLaunchpadSort.txt' = 'assets\defaults\launchpad-sort.txt'
    'DefaultLaunchpadUsage.txt' = 'assets\defaults\launchpad-usage.txt'
}
foreach ($folder in 'icons','icons-dark') {
    $pngs = @(Get-ChildItem -LiteralPath "assets\$folder" -Filter '*.png' -File | Sort-Object Name)
    if (!$pngs.Count) { throw "图标目录为空 $folder" }
    foreach ($png in $pngs) { $files.Add("$folder/$($png.Name)", $png.FullName) }
}
foreach ($file in $mirrorFiles) {
    $files.Add($file.FullName.Substring((Join-Path $project 'tools').Length+1).Replace('\','/'), $file.FullName)
}
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
Add-Type -Path (Join-Path $PSScriptRoot 'Pack.cs')
$output = [IO.MemoryStream]::new()
try {
    $zip = [IO.Compression.ZipArchive]::new($output,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($name in $files.Keys) {
            $path = (Get-Item -LiteralPath $files[$name]).FullName
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$path,$name,[IO.Compression.CompressionLevel]::NoCompression)
        }
    } finally { $zip.Dispose() }
    [VinePack]::Create($output.ToArray(), (Join-Path $project 'scratch\Payload.lzms'), (Join-Path $project 'scratch\Payload.info'))
} finally { $output.Dispose() }
Write-Host "Packed $($files.Count) files: $((Get-Item scratch\Payload.lzms).Length) bytes"
$setupArgs = @(
    '/define:SETUP_APP',
    '/resource:scratch\Payload.lzms,Payload.lzms',
    '/resource:scratch\Payload.info,Payload.info',
    '/nologo', '/target:winexe', '/codepage:65001',
    '/main:VineDockSetup', '/optimize+',
    '/win32icon:assets\App\vinedock.ico',
    '/win32manifest:src\installer\Setup.manifest',
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll',
    '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll',
    "/out:$setup",
    'src\VineDock\Core\AssemblyInfo.cs', 'src\installer\InstallationProcesses.cs', 'src\installer\Setup.cs', 'src\installer\InstallerArchive.cs'
)
& $csc @setupArgs
if ($LASTEXITCODE -ne 0) { throw "安装程序编译失败，exit=$LASTEXITCODE" }

Assert-VineVersion $setup
Write-Host "卸载程序：$uninstaller"
Write-Host "安装程序：$setup"
