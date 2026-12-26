# VineWidget 的字体、外观、网速和收纳框均由主项目提供。
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Write-Host '小组件已集成到 VineDock，将编译包含小组件的主程序。'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $project 'build\compile.ps1') -Target Dock
if ($LASTEXITCODE -ne 0) { throw '主程序编译失败，请查看 scratch\build-Dock.log' }
Get-Item -LiteralPath (Join-Path $project 'scratch\VineDock.new.exe') | Select-Object Name, Length, LastWriteTime
