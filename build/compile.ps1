param([Parameter(Mandatory=$true)][ValidateSet('Dock','Island','Tests')][string]$Target)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
New-Item -Path scratch -ItemType Directory -Force | Out-Null
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$gac = "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL"
$island = $Target -eq 'Island'
$files = @(Get-ChildItem 'src\VineDock' -Filter '*.cs' -File -Recurse |
    Where-Object { $island -or $_.Name -notin @('IslandProgram.cs','MirrorApp.cs') })
$files += @(Get-ChildItem src\VineWidget -File -Filter '*.cs' | Where-Object Name -ne 'AssemblyInfo.cs')
$files += @(Get-ChildItem src\VineDockWidgets -File -Filter '*.cs')
$sources = @($files | Sort-Object FullName | ForEach-Object { Resolve-Path -Relative -LiteralPath $_.FullName })
# Legacy /wt-selftest entry point in Program.Main.
$sources += 'tests\WindowThemeTest.cs'
$flags = @('/nologo','/target:winexe','/codepage:65001','/optimize+','/unsafe','/win32manifest:assets\App\app.manifest',
    '/resource:assets\App\vinedock-island-256.png,IslandIcon.png',
    '/resource:src\VineWidget\assets\VineWidget-256.png,VineWidgetIcon.png')
foreach ($name in 'System','System.Core','System.Net','System.Windows.Forms','System.Drawing','System.Data',
        'Microsoft.VisualBasic','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem','System.Management') {
    $flags += "/r:$name.dll"
}
foreach ($name in 'WindowsBase','UIAutomationClient','UIAutomationTypes') {
    $flags += "/r:$gac\$name\v4.0_4.0.0.0__31bf3856ad364e35\$name.dll"
}
if ($island) {
    $flags += '/main:VineDock.IslandProgram','/define:ISLAND_APP','/win32icon:assets\App\island.ico','/out:scratch\VineIsland.exe'
} else {
    $flags += '/main:VineDock.Program','/win32icon:assets\App\vinedock.ico','/out:scratch\VineDock.new.exe',
        '/resource:assets\power-dock.png,PowerDockArt.png'
    foreach ($asset in 'dock.txt','widgets.txt','iconmap.txt','avatar.png','launchpad-sort.txt','launchpad-usage.txt') {
        $flags += "/resource:assets\defaults\$asset,Defaults.$asset"
    }
}
if ($Target -eq 'Tests') {
    $flags = @($flags | Where-Object { $_ -notmatch '^/(out|target|main|win32manifest|win32icon):' })
    $flags += '/target:library','/define:VINE_TESTS','/out:scratch\VineTests.dll'
    $sources += 'tests\Regression.cs'
}
$log = "scratch\build-$Target.log"
[IO.File]::WriteAllText((Join-Path $PSScriptRoot "..\$log"), "")
& $csc @flags @sources | Tee-Object -FilePath $log
if ($LASTEXITCODE -ne 0) { throw "$Target failed ($LASTEXITCODE)" }
