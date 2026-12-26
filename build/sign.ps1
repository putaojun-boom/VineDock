# VineDock 1.0.17 B07：可选的发布者签名脚本。
# 证书不可用时保持“未签名”标识（官网与发布说明照实标注），不放宽 SmartScreen / 杀毒策略。
# 顺序：先签内层（VineDock.new.exe、VineIsland.exe、VineDockRecovery.exe、卸载器），再封包，最后签安装器并生成摘要。
# 用法：
#   $env:VINEDOCK_SIGN_PFX = 'C:\path\to\cert.pfx'; $env:VINEDOCK_SIGN_PASSWORD = '...'; powershell -File build\sign.ps1
#   或使用证书存储指纹：$env:VINEDOCK_SIGN_THUMBPRINT = 'ABCDEF...'; powershell -File build\sign.ps1
param(
    [string[]]$Files,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$pfx = $env:VINEDOCK_SIGN_PFX
$pwd = $env:VINEDOCK_SIGN_PASSWORD
$thumb = $env:VINEDOCK_SIGN_THUMBPRINT

if (-not $Files -or $Files.Count -eq 0) {
    $Files = @(Get-ChildItem -LiteralPath (Join-Path $root 'scratch') -Filter '*.exe' -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^(VineDock\.new|VineIsland|VineDockRecovery|VineUninstall-|VineDockSetup-)' } |
        Sort-Object Name | ForEach-Object { $_.FullName })
}

if ([string]::IsNullOrWhiteSpace($pfx) -and [string]::IsNullOrWhiteSpace($thumb)) {
    Write-Output '未提供签名证书（VINEDOCK_SIGN_PFX / VINEDOCK_SIGN_THUMBPRINT）：保持未签名标识，未修改任何文件。'
    Write-Output '获得受控证书后按脚本头部说明设置环境变量再运行；请先签内层、重新封包、再签安装器并更新 SHA256SUMS。'
    exit 0
}

$signtool = $null
$kits = @("${env:ProgramFiles(x86)}\Windows Kits\10\bin", "$env:ProgramFiles\Windows Kits\10\bin") | Where-Object { $_ -and (Test-Path -LiteralPath $_) }
foreach ($k in $kits) {
    $signtool = Get-ChildItem -LiteralPath $k -Recurse -Filter 'signtool.exe' -File -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1
    if ($signtool) { break }
}
if (-not $signtool) { throw '未找到 signtool.exe（需要 Windows SDK 的签名工具）。' }

foreach ($f in $Files) {
    if (-not (Test-Path -LiteralPath $f)) { Write-Output ('跳过（不存在）：' + $f); continue }
    if (-not [string]::IsNullOrWhiteSpace($pfx)) {
        & $signtool.FullName sign /fd SHA256 /f $pfx /p $pwd /tr $TimestampUrl /td SHA256 $f
    } else {
        & $signtool.FullName sign /fd SHA256 /sha1 $thumb /tr $TimestampUrl /td SHA256 $f
    }
    if ($LASTEXITCODE -ne 0) { throw ('签名失败：' + $f) }
    & $signtool.FullName verify /pa /v $f | Select-Object -Last 3
    if ($LASTEXITCODE -ne 0) { throw ('签名校验失败：' + $f) }
    Write-Output ('已签名：' + (Split-Path -Leaf $f))
}
Write-Output '全部签名与校验完成。如已改动内层文件或重新封包，请重新生成安装器与 SHA256SUMS。'