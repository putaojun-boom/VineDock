# VineDock 从源码重建（一键）
# 用法：双击 一键重建.cmd，或执行
#   powershell -NoProfile -ExecutionPolicy Bypass -File .\重建.ps1
# 产出：源码目录 scratch\VineDockSetup-<版本>.exe 与 VineUninstall-<版本>.exe

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (Test-Path (Join-Path $root 'build-health.ps1')) { $src = $root }
else { $src = Join-Path $root '源码\VineDock-1.0.10-源码' }

if (-not (Test-Path (Join-Path $src 'build-health.ps1'))) { throw "找不到源码目录：$src（请保持压缩包解压后的目录结构）" }

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "找不到 csc.exe：$csc（需要 .NET Framework 4.x）" }

Set-Location $src
$audit = Join-Path $src '验证\源码核查.ps1'
$hasAudit = Test-Path $audit
if ($hasAudit) { $before = & $audit -Snapshot } else { Write-Host '未包含 验证\源码核查.ps1，跳过构建前后源码核查。' }
$steps = @(
    @{ Name = '主程序';   Script = 'build-health.ps1' },
    @{ Name = '灵动岛';   Script = 'build-island.ps1' },
    @{ Name = '安装包+卸载器'; Script = 'build-installer.ps1' }
)

$i = 0
foreach ($s in $steps) {
    $i++
    if (-not (Test-Path (Join-Path $src $s.Script))) { throw "缺少构建脚本 $($s.Script)" }
    Write-Host ("[$i/3] 编译 " + $s.Name + " ...") -NoNewline
    $psExe = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
    & $psExe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $src $s.Script) | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "$($s.Name) 构建失败（脚本返回 $LASTEXITCODE），请查看 scratch 下的日志" }
    Write-Host " 完成"
}

if ($hasAudit) {
    $after = & $audit -Snapshot
    $changed = Compare-Object $before $after -Property Path,SHA256 -CaseSensitive
    if ($changed) { $changed | Format-Table | Out-Host; throw '重建期间发现源码变化' }
    Write-Host "构建前后 $($after.Count) 个源文件一致。"
}
$ver = (Get-Item -LiteralPath (Join-Path $src 'VineDock.new.exe')).VersionInfo.FileVersion
if (!$ver) { throw '主程序缺少版本号' }

Write-Host ""
Write-Host "产物：" -ForegroundColor Green
$setup = Join-Path $src ("scratch\VineDockSetup-$ver.exe")
$unin  = Join-Path $src ("scratch\VineUninstall-$ver.exe")
foreach ($f in @((Join-Path $src 'VineDock.new.exe'), (Join-Path $src 'VineIsland.exe'), (Join-Path $src 'VineDockRecovery.exe'), $setup, $unin)) {
    if (Test-Path $f) {
        $h = (Get-FileHash $f -Algorithm SHA256).Hash
        Write-Host ("  {0,-34} {1,10:N0} 字节  SHA256 {2}" -f (Split-Path $f -Leaf), (Get-Item $f).Length, $h.Substring(0,16))
    } else {
        throw ("  缺失：" + $f)
    }
}
Write-Host ""
Write-Host ("版本号 $ver，安装包目录：" + (Join-Path $src 'scratch')) -ForegroundColor Cyan
Write-Host "安装：VineDockSetup-$ver.exe（向导）或 /S /D=<目录>（静默）"







