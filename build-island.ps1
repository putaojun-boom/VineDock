$ErrorActionPreference='Continue'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force scratch | Out-Null
$w=$env:WINDIR; $g="$w\Microsoft.NET\assembly\GAC_MSIL"
$widgetSources = @(Get-ChildItem -LiteralPath "VineWidget" -Filter "*.cs" | Where-Object { $_.Name -ne "AssemblyInfo.cs" } | ForEach-Object { $_.FullName })
$bridgeSources = @(Get-ChildItem -LiteralPath "VineDockWidgets" -Filter "*.cs" | ForEach-Object { $_.FullName })
& "$w\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /main:VineDock.IslandProgram /define:ISLAND_APP /optimize+ /win32icon:island.ico /win32manifest:app.manifest /unsafe /r:System.dll /r:System.Core.dll /r:System.Net.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Data.dll /r:Microsoft.VisualBasic.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Management.dll "/r:$g\WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll" "/r:$g\UIAutomationClient\v4.0_4.0.0.0__31bf3856ad364e35\UIAutomationClient.dll" "/r:$g\UIAutomationTypes\v4.0_4.0.0.0__31bf3856ad364e35\UIAutomationTypes.dll" /resource:vinedock-island-256.png,IslandIcon.png /resource:VineWidget\assets\VineWidget-256.png,VineWidgetIcon.png "/out:VineIsland.exe" *.cs $widgetSources $bridgeSources 2>&1 | Out-File -FilePath "scratch\build-island.log" -Encoding UTF8
"csc exit: $LASTEXITCODE" | Out-File -FilePath "scratch\build-island-exit.txt" -Encoding UTF8
if (Test-Path "VineIsland.exe") { (Get-Item "VineIsland.exe").Length | Out-File -Append -FilePath "scratch\build-island-exit.txt" -Encoding UTF8 }

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
