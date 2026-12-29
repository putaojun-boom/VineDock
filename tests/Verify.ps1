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
$expected = "VineDockSetup-$v.exe"
if ($PSVersionTable.PSEdition -eq 'Core') {
    # System.Web on .NET Core lacks the desktop JSON parser. Use the actual .NET Framework.
    py -3 (Join-Path $PSScriptRoot 'VerifyRelease.py') $v
    if ($LASTEXITCODE -ne 0) { throw 'Release checks require Python 3 and pythonnet on PowerShell 7.' }
} else {
    $parser = $asm.GetType('VineDock.OnlineUpdate',$true).GetMethod('ParseRelease',$flags)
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
    # --- 1.0.17: update URL must be HTTPS even for GitHub releases ---
    $httpRelease = @{name=$expected; browser_download_url="http://github.com/putaojun-boom/VineDock/releases/download/v$v/$expected"; digest="sha256:$sha"}
    try { $null = Read-VineRelease @($httpRelease); throw 'HTTP update accepted' }
    catch { if ($_.Exception.GetBaseException() -isnot [FormatException]) { throw } }
    Write-Host 'PASS: plain-HTTP update URL rejected'
}
$setup = [Reflection.Assembly]::LoadFile((Resolve-Path $expected).Path)
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$reader = $setup.GetType('InstallerArchive',$true)
$openArchive = $reader.GetMethod('Open',$flags)
$archive = $openArchive.Invoke($null,$null)
$zip = $reader.GetField('zip',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($archive)
$payload = @{
    'VineDockPayload.exe'='VineDock.new.exe'; 'VineIslandPayload.exe'='VineIsland.exe'
    'RecoveryPayload.exe'='VineDockRecovery.exe'; 'UninstallPayload.exe'="VineUninstall-$v.exe"
    'SettingsIcon.ico'='..\assets\App\settings.ico'; 'MirrorIcon.ico'='..\assets\App\mirror.ico'
    'BrandIcon.ico'='..\assets\App\vinedock.ico'; 'AppsIcon.ico'='..\assets\App\apps.ico'
    'DefaultDock.txt'='..\assets\defaults\dock.txt'; 'DefaultWidgets.txt'='..\assets\defaults\widgets.txt'
    'DefaultIconMap.txt'='..\assets\defaults\iconmap.txt'; 'DefaultAvatar.png'='..\assets\defaults\avatar.png'
    'DefaultLaunchpadSort.txt'='..\assets\defaults\launchpad-sort.txt'
    'DefaultLaunchpadUsage.txt'='..\assets\defaults\launchpad-usage.txt'
}
foreach($folder in 'icons','icons-dark') {
    foreach($file in Get-ChildItem "..\assets\$folder" -Filter '*.png' -File) {
        $payload.Add("$folder/$($file.Name)", $file.FullName)
    }
}
$toolRoot = (Resolve-Path '..\tools').Path
foreach($file in Get-ChildItem '..\tools\MirrorDock' -Recurse -File) {
    $payload.Add($file.FullName.Substring($toolRoot.Length+1).Replace('\','/'),$file.FullName)
}
if ($zip.Entries.Count -ne $payload.Count) { throw 'Unexpected file count in installer' }
foreach ($key in $payload.Keys) {
    $entry = $zip.GetEntry($key)
    if (!$entry) { throw "Missing $key" }
    $stream = $entry.Open()
    try { if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $payload[$key]).Hash) { throw "Invalid $key" } }
    finally { $stream.Dispose() }
}
Write-Host "PASS: all $($payload.Count) embedded files match local build byte for byte"
$decode = $reader.GetMethod('Decode',$flags)
$packed = [IO.File]::ReadAllBytes((Resolve-Path 'Payload.lzms').Path)
$info = [IO.File]::ReadAllBytes((Resolve-Path 'Payload.info').Path)
foreach ($buffer in @($packed,$info)) {
    $last = $buffer.Length-1
    $buffer[$last] = $buffer[$last] -bxor 1
    try { $decode.Invoke($null,@($packed,$info)); throw 'Accepted modified installer data' }
    catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
    $buffer[$last] = $buffer[$last] -bxor 1
}
Write-Host 'PASS: rejected changed compressed data and changed archive digest'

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

$valid = $asm.GetType('VineDock.DesktopCommand',$true).GetMethod('IntentStillValid',$flags)
$shellA=[IntPtr]1; $shellB=[IntPtr]2
$g1=[Guid]::NewGuid(); $g2=[Guid]::NewGuid()
$cases=@(@($shellA,$shellA,$true,$true,$g1,$g1,$true),@($shellB,$shellA,$true,$true,$g1,$g1,$false),@($shellA,$shellA,$false,$true,$g1,$g1,$false),@($shellA,$shellA,$true,$true,$g1,$g2,$false),@($shellA,$shellA,$true,$false,$g1,$g2,$true))
foreach($c in $cases){ if($valid.Invoke($null,@($c[0],$c[1],$c[2],$c[3],$c[4],$c[5])) -ne $c[6]){ throw 'Unexpected desktop intent validity' } }
Write-Host 'PASS: desktop restore intent invalidated by desktop switch, window close or Explorer restart'

$check = $asm.GetType('VineDock.ScreenCapture',$true).GetMethod('CheckRecording',$flags)
$tmp = Join-Path (Get-Location) ("perf-video-" + [guid]::NewGuid().ToString("N") + ".mp4")
$args3 = New-Object object[] 3
$args3[0]=[string]$tmp; $args3[1]=$true
$code = $check.Invoke($null,$args3)
if ($code -ne 2 -or [string]$args3[2] -notmatch '失败') { throw 'Missing recording not reported as failed' }
$bytes = New-Object byte[] 2048
$head=[Text.Encoding]::ASCII.GetBytes('0000ftypisom'); [Array]::Copy($head,0,$bytes,0,$head.Length)
[IO.File]::WriteAllBytes($tmp,$bytes)
$args3[0]=[string]$tmp; $args3[1]=$true; $args3[2]=$null
$code = $check.Invoke($null,$args3)
if ($code -eq 0 -or [string]$args3[2] -match '已保存') { throw 'Empty MP4 header was accepted as a video' }
$args3[1]=$false; $args3[2]=$null
$code = $check.Invoke($null,$args3)
if ($code -ne 1 -or [string]$args3[2] -notmatch '未确认') { throw 'Unclean recording should not claim success' }
Remove-Item -LiteralPath $tmp -ErrorAction SilentlyContinue
Write-Host 'PASS: recording outcome checks (missing / fake MP4 / incomplete)'

# Positive control uses the real AVI writer and generated colour frames only.
$aviPath = [IO.Path]::ChangeExtension($tmp,'avi')
$writerType = $asm.GetType('VineDock.AviWriter',$true)
$writer = [Activator]::CreateInstance($writerType,@($aviPath,320,180,10))
$bitmap = [Drawing.Bitmap]::new(320,180)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
try {
    for ($i=0;$i -lt 10;$i++) {
        $graphics.Clear([Drawing.Color]::MidnightBlue)
        $graphics.FillRectangle([Drawing.Brushes]::Turquoise,20+23*$i,55,44,44)
        $frame = [IO.MemoryStream]::new()
        try {
            $bitmap.Save($frame,[Drawing.Imaging.ImageFormat]::Jpeg)
            $writer.WriteFrame($frame.ToArray())
        } finally { $frame.Dispose() }
    }
    $writer.Finish(10)
} finally { $graphics.Dispose(); $bitmap.Dispose(); $writer.Dispose() }
$args3[0]=$aviPath; $args3[1]=$true; $args3[2]=$null
if ($check.Invoke($null,$args3) -ne 0) { throw 'Generated AVI was not readable' }
$args3[1]=$false
if ($check.Invoke($null,$args3) -eq 0) { throw 'Timeout reported success' }
$args3[1]=$true
$partial = [IO.File]::OpenWrite($aviPath)
try { $partial.SetLength($partial.Length - 12) } finally { $partial.Dispose() }
if ($check.Invoke($null,$args3) -eq 0) { throw 'Truncated AVI reported success' }
Remove-Item -LiteralPath $aviPath
Write-Host 'PASS: generated silent AVI / timeout / truncated index'

$ou=$asm.GetType('VineDock.OnlineUpdate', $true)
if(-not $ou.GetMethod('TryBeginUpdate',$flags).Invoke($null,@())){ throw 'first update lock failed' }
if($ou.GetMethod('TryBeginUpdate',$flags).Invoke($null,@())){ throw 'second update lock should be rejected' }
$ou.GetMethod('EndUpdate',$flags).Invoke($null,@())
if(-not $ou.GetMethod('TryBeginUpdate',$flags).Invoke($null,@())){ throw 'lock not released' }
$ou.GetMethod('EndUpdate',$flags).Invoke($null,@())
Write-Host 'PASS: single update task lock'
# Simulate the HTTP status sequence only. These delegates never issue a request.
$replyType = $ou.GetNestedType("Reply", [Reflection.BindingFlags]'NonPublic')
$factory = [Func[object,object]].GetGenericTypeDefinition().MakeGenericType([type[]]@([uri],$replyType))
$reader = [Func[object,object]].GetGenericTypeDefinition().MakeGenericType([type[]]@($replyType,[int]))
$flow = $ou.GetMethod('ReadResponse',$flags).MakeGenericMethod([type[]]@([int]))
$replyFlags = [Reflection.BindingFlags]'NonPublic,Instance'
function Test-VineRedirect([int[]]$codes,[string[]]$destinations,[bool]$expectedOk) {
    $script:requests = 0
    $script:releases = 0
    $send = [Management.Automation.LanguagePrimitives]::ConvertTo({
        param([uri]$requestUri)
        if ($script:requests -ne $script:releases) { throw 'Redirect response was not released' }
        $index = $script:requests
        $script:requests++
        $item = [Activator]::CreateInstance($replyType,$true)
        $replyType.GetField('Status',$replyFlags).SetValue($item,[int]$codes[$index])
        if ($index -lt $destinations.Count) {
            $replyType.GetField('Location',$replyFlags).SetValue($item,[string]$destinations[$index])
        }
        $replyType.GetField('Release',$replyFlags).SetValue($item,[Action]{$script:releases++})
        return $item
    }, $factory)
    $read = [Management.Automation.LanguagePrimitives]::ConvertTo({
        param($item)
        return [int]$replyType.GetField('Status',$replyFlags).GetValue($item)
    }, $reader)
    $start = 'https://github.com/putaojun-boom/VineDock/releases/download/v1.0.16/SHA256SUMS.txt'
    $ok = $false
    try { $ok = $flow.Invoke($null,@($start,$null,$send,$read)) -eq 200 }
    catch { if ($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]) { throw } }
    if ($ok -ne $expectedOk -or $script:requests -ne $script:releases -or $script:requests -gt 6) {
        throw ("Response handling error for " + ($codes -join ","))
    }
}
Test-VineRedirect @(302,200) @('https://release-assets.githubusercontent.com/fixture') $true
Test-VineRedirect @(307,302,200) @('./next','./final') $true
Test-VineRedirect @(302) @('') $false
Test-VineRedirect @(302,200) @('https://example.org/other') $false
Test-VineRedirect @(302,200) @('http://github.com/other') $false
Test-VineRedirect @(302,302,302,302,302,302) @('./1','./2','./3','./4','./5','./6') $false
Test-VineRedirect @(206) @() $false
Write-Host 'PASS: release redirection, final status, boundaries and response cleanup'

# Exercise the streaming helper without a server or an executable payload.
function Test-VineBoundedCopy([long]$limit,[bool]$cancel,[type]$expectedException) {
    $from = [IO.MemoryStream]::new([byte[]]::new(70000))
    $to = [IO.MemoryStream]::new()
    $script:copiedBytes = 0L
    $progress = [Action[long]]{
        param([long]$bytes)
        $script:copiedBytes = $bytes
        if ($cancel) { throw [OperationCanceledException]::new() }
    }
    try {
        $caught = $null
        try { $n = $ou.GetMethod('CopyBounded',$flags).Invoke($null,@($from,$to,$limit,$progress)) }
        catch { $caught = $_.Exception.GetBaseException() }
        if ($null -eq $expectedException) {
            if ($caught) { throw $caught }
            if ($n -ne 70000 -or $script:copiedBytes -ne 70000 -or $to.Length -ne 70000) {
                throw 'Wrong byte count without a declared content length'
            }
        } elseif ($null -eq $caught -or -not $expectedException.IsInstanceOfType($caught) -or $to.Length -ge 70000) {
            throw 'Transfer was not stopped as expected'
        }
        if ($to.Length -gt $limit) { throw 'Transfer exceeded limit' }
    } finally { $from.Dispose(); $to.Dispose() }
}
Test-VineBoundedCopy 100000 $false $null
Test-VineBoundedCopy 69999 $false ([IO.InvalidDataException])
Test-VineBoundedCopy 100000 $true ([OperationCanceledException])
$digestCheck = $ou.GetMethod('MatchesDigest',$flags)
$sample = [IO.Path]::GetTempFileName()
try {
    [IO.File]::WriteAllBytes($sample,[Text.Encoding]::ASCII.GetBytes('abc'))
    $sha = (Get-FileHash -LiteralPath $sample -Algorithm SHA256).Hash
    if (-not $digestCheck.Invoke($null,@($sample,$sha))) { throw 'Rejected matching digest' }
    [IO.File]::WriteAllBytes($sample,[Text.Encoding]::ASCII.GetBytes('abd'))
    if ($digestCheck.Invoke($null,@($sample,$sha))) { throw 'Accepted changed bytes' }
} finally { Remove-Item -LiteralPath $sample }
Write-Host 'PASS: unknown-length copy, limit, cancellation and changed content'

# Entirely local rollback fixture. No installer entry point, registry calls or desktop changes.
$transaction=$setup.GetType('VineDockSetup',$true).GetMethod('WithRollback',$flags)
$dir=Join-Path (Get-Location).Path ('回滚 演练 '+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
try {
    $oldFile=Join-Path $dir 'version.txt'
    $extra=Join-Path $dir '用户文档.txt'
    [IO.File]::WriteAllText($oldFile,'previous')
    [IO.File]::WriteAllText($extra,'keep')
    $script:injected=$false
    $action=[Action]{
        [IO.File]::WriteAllText($oldFile,'new')
        [IO.File]::WriteAllText((Join-Path $dir 'apps.ico'),'temporary')
        $script:injected=$true
        throw 'fixture interrupted'
    }
    try { $transaction.Invoke($null,@([string]$dir,$archive,$action)) } catch { if(!$script:injected){throw} }
    if(!$script:injected -or [IO.File]::ReadAllText($oldFile) -ne 'previous' -or [IO.File]::ReadAllText($extra) -ne 'keep' -or (Test-Path (Join-Path $dir 'apps.ico'))) {
        throw 'Rollback did not preserve original content'
    }
    Write-Host 'PASS: interrupted setup transaction, Unicode path and unrelated file'

    # Exercise only program file installation and manifest-based removal in this
    # temporary folder. Never stop a running app or touch shell settings.
    $write = $setup.GetType('VineDockSetup',$true).GetMethod('InstallFiles',$flags)
    $write.Invoke($null,@([string]$dir,$archive,$null))
    $installed = @{
        'VineDockPayload.exe'='VineDock.exe'; 'VineIslandPayload.exe'='VineIsland.exe'
        'RecoveryPayload.exe'='VineDockRecovery.exe'; 'UninstallPayload.exe'='Uninstall.exe'
        'SettingsIcon.ico'='settings.ico'; 'MirrorIcon.ico'='mirror.ico'
        'BrandIcon.ico'='vinedock.ico'; 'AppsIcon.ico'='apps.ico'
    }
    foreach ($name in $payload.Keys) {
        if ($name -like 'Default*') { continue }
        $rel = if ($name -like 'MirrorDock/*') { "tools/$name" } elseif ($installed.ContainsKey($name)) { $installed[$name] } else { $name }
        if ((Get-FileHash -LiteralPath (Join-Path $dir $rel)).Hash -ne (Get-FileHash -LiteralPath $payload[$name]).Hash) {
            throw "File changed during installation: $name"
        }
    }
    $uninstaller = [Reflection.Assembly]::LoadFile((Resolve-Path "VineUninstall-$v.exe").Path)
    $remove = $uninstaller.GetType('VineDockUninstaller.Program',$true).GetMethod('DeleteInstallDir',$flags)
    $remove.Invoke($null,@([string]$dir))
    if (@(Get-ChildItem -LiteralPath $dir -Force).Count -ne 1 -or [IO.File]::ReadAllText($extra) -ne 'keep') {
        throw 'File uninstall left application files or removed unrelated content'
    }
    Write-Host 'PASS: installed all program files, verified hashes and removed only installed content' 
} finally {
    $archive.Dispose()
    foreach($file in @($oldFile,$extra,(Join-Path $dir 'apps.ico'))){
        if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file}
    }
    [IO.Directory]::Delete($dir,$false)
}
