$ErrorActionPreference='Continue'
Set-Location $PSScriptRoot
# exe name comes from Brand.cs so it only lives in one place
$brand = [IO.File]::ReadAllText((Join-Path (Get-Location) "Brand.cs"))
$slug = [regex]::Match($brand, 'const string Slug = "([^"]+)"').Groups[1].Value
if (-not $slug) { $slug = "VineDock" }
New-Item -ItemType Directory -Force scratch | Out-Null
$w=$env:WINDIR; $g="$w\Microsoft.NET\assembly\GAC_MSIL"
# VineWidget is compiled into the same assembly. Its own AssemblyInfo.cs is
# excluded because VineDock already supplies the assembly attributes.
# 1.6.26: scratch-only helpers (screen probes, one-off experiments, the island/mirror entry points that
# build-island.ps1 compiles on its own) used to be swept into the main binary by *.cs. They are kept on
# disk for debugging, but the shipped exe should only contain the reader process.
$toolOnly = @('bigwin.cs','dispmode.cs','f11test.cs','fs.cs','fs2.cs','layoutprobe.cs','nav.cs','postmsg.cs','pw.cs','raise.cs','raise2.cs','rclick.cs','rects.cs','shelfmath.cs','TahoeTheme.cs','MakeMirrorIcon.cs','IslandProgram.cs','MirrorApp.cs')
$mainSources = @(Get-ChildItem -Filter "*.cs" | Where-Object { $toolOnly -notcontains $_.Name } | ForEach-Object { $_.FullName })
$widgetSources = @(Get-ChildItem -LiteralPath "VineWidget" -Filter "*.cs" | Where-Object { $_.Name -ne "AssemblyInfo.cs" } | ForEach-Object { $_.FullName })
$bridgeSources = @(Get-ChildItem -LiteralPath "VineDockWidgets" -Filter "*.cs" | ForEach-Object { $_.FullName })
& "$w\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /main:VineDock.Program /win32icon:vinedock.ico /win32manifest:app.manifest /unsafe /r:System.dll /r:System.Core.dll /r:System.Net.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Data.dll /r:Microsoft.VisualBasic.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Management.dll "/r:$g\WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll" "/r:$g\UIAutomationClient\v4.0_4.0.0.0__31bf3856ad364e35\UIAutomationClient.dll" "/r:$g\UIAutomationTypes\v4.0_4.0.0.0__31bf3856ad364e35\UIAutomationTypes.dll" /resource:assets\power-dock.png,PowerDockArt.png /resource:assets\defaults\dock.txt,Defaults.dock.txt /resource:assets\defaults\widgets.txt,Defaults.widgets.txt /resource:assets\defaults\iconmap.txt,Defaults.iconmap.txt /resource:assets\defaults\avatar.png,Defaults.avatar.png /resource:assets\defaults\launchpad-sort.txt,Defaults.launchpad-sort.txt /resource:assets\defaults\launchpad-usage.txt,Defaults.launchpad-usage.txt /resource:vinedock-island-256.png,IslandIcon.png /resource:VineWidget\assets\VineWidget-256.png,VineWidgetIcon.png "/out:$slug.new.exe" $mainSources $widgetSources $bridgeSources 2>&1 | Out-File -FilePath "scratch\build-health.log" -Encoding UTF8
"csc exit: $LASTEXITCODE" | Out-File -FilePath "scratch\build-health-exit.txt" -Encoding UTF8
if (Test-Path "$slug.new.exe") { (Get-Item "$slug.new.exe").Length | Out-File -Append -FilePath "scratch\build-health-exit.txt" -Encoding UTF8 }

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
