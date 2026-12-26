# Windows PowerShell 5.1. Inspect the build without starting the desktop shell or installer.
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path (Split-Path -Parent $PSScriptRoot) scratch)
Add-Type -AssemblyName System.Drawing,System.Windows.Forms
$asm = [Reflection.Assembly]::LoadFile((Resolve-Path VineDock.new.exe).Path)
$v = (Get-Item VineDock.new.exe).VersionInfo.FileVersion
$flags = [Reflection.BindingFlags]'Static,Public,NonPublic'
$dock = $asm.GetType('VineDock.DockForm',$true)
$item = [Activator]::CreateInstance($asm.GetType('VineDock.Item',$true),$true)
$layout = $dock.GetMethod('SystemStripLayout',$flags)
$hit = $dock.GetMethod('StripZoneAt',$flags)
$checks = 0
foreach ($shown in $true,$false) {
    $item.HasDesktopTile = $shown
    $count = $dock.GetMethod('TileCount',$flags).Invoke($null,@($item))
    if ($count -ne (4 + [int]$shown)) { throw 'Wrong button count' }
    foreach ($scale in 1,1.25,1.5,1.75,2,2.5) {
        $dock.GetField('Sc',$flags).SetValue($null,[single]$scale)
        foreach ($size in 24,32,48,64,96) {
            $width = $dock.GetMethod('StripUnits',$flags).Invoke($null,@($shown))
            $h = $scale*$size
            $item.Rect = [Drawing.RectangleF]::new(23,12,$h*$width,$h)
            $areas = @($item.Rect,$null,$null,$null)
            $layout.Invoke($null,$areas)
            $tiles = $areas[3]
            for ($i=0;$i -lt $count;$i++) {
                foreach($offset in .01,.5,.99) {
                    $x = $tiles.X + ($i + $offset)*$tiles.Width/$count
                    $zone = $hit.Invoke($null,@($item,[single]$x,[single](12+$h/2)))
                    if ($zone -ne $i+1) { throw "Incorrect tile $i at $size / $scale" }
                    $checks++
                }
            }
            if ($hit.Invoke($null,@($item,[single]$x,[single]11)) -ne -1) { throw 'Hit outside strip' }
            if ($hit.Invoke($null,@($item,[single]($areas[2].X+5),[single](12+$h/2))) -ne -1) { throw 'Network readout should not be clickable' }
            if ($hit.Invoke($null,@($item,[single]($areas[1].X+5),[single](12+$h/2))) -ne 0) { throw 'Memory ring' }
            $checks += 3
        }
    }
}
Write-Host "PASS: $checks hit tests, 6 DPI scales, desktop button on/off"
$parser = $asm.GetType('VineDock.OnlineUpdate',$true).GetMethod('ParseRelease',$flags)
$expected = "VineDockSetup-$v.exe"
$sha = (Get-FileHash $expected).Hash
$good = @{name=$expected; browser_download_url="https://github.com/putaojun-boom/VineDock/releases/download/v$v/$expected"; digest="sha256:$sha"}
$uninstall = @{name="VineUninstall-$v.exe"; browser_download_url="https://example.org/VineUninstall-$v.exe"}
$old = @{name='VineDockSetup-0.1.exe';browser_download_url='https://example.org/VineDockSetup-0.1.exe'}
$mismatch = @{name=$expected;browser_download_url=$uninstall.browser_download_url}
$badHash = @{name=$expected;browser_download_url=$good.browser_download_url;digest='sha256:0000'}
function Read-VineRelease([object[]]$files) {
    $json = @{tag_name="v$v"; assets=$files} | ConvertTo-Json -Depth 5 -Compress
    $parser.Invoke($null,@($json.ToString(),'https://api.github.com/repos/putaojun-boom/VineDock/releases/latest'))
}
foreach ($bad in $uninstall,$old,$mismatch,$badHash) {
    try { $null = Read-VineRelease @($bad); throw 'Invalid update accepted' }
    catch { if ($_.Exception.GetBaseException() -isnot [FormatException]) { throw } }
}
$release = Read-VineRelease @($uninstall,$old,$good)
if ($release.Url -ne $good.browser_download_url -or $release.Sha256 -ne $sha) { throw 'Wrong installer selected' }
Write-Host 'PASS: GitHub release selection and validation'
$setup = [Reflection.Assembly]::LoadFile((Resolve-Path $expected).Path)
$payload = @{'VineDockPayload.exe'='VineDock.new.exe';'VineIslandPayload.exe'='VineIsland.exe';'RecoveryPayload.exe'='VineDockRecovery.exe';'UninstallPayload.exe'="VineUninstall-$v.exe";'IconPack.zip'='IconPack.zip';'MirrorDockPayload.zip'='MirrorDockPayload.zip'}
foreach ($key in $payload.Keys) {
    $stream = $setup.GetManifestResourceStream($key)
    if (!$stream) { throw "Missing $key" }
    try { if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash $payload[$key]).Hash) { throw "Invalid $key" } }
    finally { $stream.Dispose() }
}
Write-Host 'PASS: 6 installer payloads match local build'

$choice = $setup.GetType('VineDockSetup',$true).GetMethod('StartupEnabled',$flags)
foreach ($value in 0,1,$null) {
    $args1 = New-Object object[] 1
    $args1[0] = $value
    if ($choice.Invoke($null,$args1) -ne ($value -ne 0)) { throw "Startup preference changed" }
}
Write-Host 'PASS: installer respects existing startup choice'

$restore = $asm.GetType('VineDock.DesktopCommand',$true).GetMethod('ShouldRestore',$flags)
foreach ($check in @(@($false,'Progman',$false,$false),@($true,'WorkerW',$false,$true),@($true,'Progman',$false,$true),@($true,'Notepad',$false,$false),@($true,'WinForms',$true,$true))) {
    if ($restore.Invoke($null,$check[0..2]) -ne $check[3]) { throw 'Unexpected desktop action' }
}
Write-Host 'PASS: desktop restore and switching back into an application'
