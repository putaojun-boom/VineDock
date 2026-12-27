#requires -Version 5.1
# Read-only postflight. Does not start the application or the downloaded file.
param([switch]$AssetsOnly,[string]$Client='')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if(!$Client){$Client=Join-Path $root 'scratch\VineDock.new.exe'}
$data=[IO.File]::ReadAllText((Join-Path $root 'docs\site-data.js'))
$v=[regex]::Match($data,"version: '([\d.]+)'").Groups[1].Value
$sha=[regex]::Match($data,"sha256: '([a-f0-9]{64})'").Groups[1].Value
$size=[long][regex]::Match($data,'bytes: (\d+)').Groups[1].Value
$setup="VineDockSetup-$v.exe"
$source='https://api.github.com/repos/putaojun-boom/VineDock/releases/latest'
$base="https://github.com/putaojun-boom/VineDock/releases/download/v$v/"
$hostUrl='https://vinedock.largepopcorn1024.chatgpt.site/'
$mirror=$hostUrl+'downloads/'+$setup
function Check([bool]$value,[string]$what){
    if(!$value){throw "FAIL $what"}
    Write-Output "PASS $what"
}
$web=New-Object Net.WebClient
$web.Encoding=[Text.Encoding]::UTF8
$web.Headers['User-Agent']='VineDock-ReleaseCheck'
$hash=[Security.Cryptography.SHA256]::Create()
function Check-Setup([string]$url){
    $bytes=$web.DownloadData($url)
    $actual=[BitConverter]::ToString($hash.ComputeHash($bytes)).Replace('-','')
    Check ($bytes.Length -eq $size -and $actual -eq $sha) "$url $($bytes.Length) $actual"
}
try {
    $json=$web.DownloadString($source)
    $release=$json|ConvertFrom-Json
    Check ($release.tag_name -eq "v$v" -and !$release.draft -and !$release.prerelease) "latest v$v"
    $parser=[Reflection.Assembly]::LoadFile((Resolve-Path $Client).Path).GetType('VineDock.OnlineUpdate',$true)
    $r=$parser::ParseRelease($json,$source)
    Check ($r.Official -and $r.Version -eq $v -and $r.Url -eq ($base+$setup) -and $r.Sha256 -eq $sha -and $r.Size -eq $size) 'client metadata'
    $prev=([regex]::Matches([IO.File]::ReadAllText((Join-Path $root 'CHANGELOG.md')),'(?m)^## ([\d.]+)'))[1].Groups[1].Value
    Check ($parser::CompareVersions($r.Version,$prev) -gt 0 -and $parser::CompareVersions($r.Version,$v) -eq 0) "upgrade from $prev, no duplicate update"
    $sums=$web.DownloadString($base+'SHA256SUMS.txt')
    foreach($name in @($setup,"VineUninstall-$v.exe","VineDock-$v-source.zip","VineDock-$v-release.zip","SHA256SUMS.txt")){
        $asset=@($release.assets|Where-Object {$_.name -eq $name})
        Check ($asset.Count -eq 1 -and $asset[0].state -eq 'uploaded' -and $asset[0].browser_download_url -eq ($base+$name) -and $asset[0].digest -match '^sha256:[0-9a-f]{64}$') $name
        if($name -ne 'SHA256SUMS.txt'){
            Check ($sums -match ('(?im)^'+$asset[0].digest.Substring(7)+' +\*?'+[regex]::Escape($name)+'\r?$')) "checksum $name"
        }
    }
    Check-Setup $r.Url
    if(!$AssetsOnly){
        foreach($url in @($hostUrl,'https://putaojun-boom.github.io/VineDock/')){
            $html=$web.DownloadString($url)
            Check ($html.Contains("<title>VineDock $v ") -and $html.Contains($sha) -and $html.Contains($mirror) -and $html.Contains($base+$setup)) $url
            foreach($file in @('app.js','dock.js','style.css')){
                $expected=(Get-FileHash (Join-Path $root "docs\$file")).Hash
                $path=$file+'?v='+$expected.Substring(0,12).ToLower()
                Check ($html.Contains($path) -and [BitConverter]::ToString($hash.ComputeHash($web.DownloadData($url+$path))).Replace('-','') -eq $expected) $path
            }
        }
        Check-Setup $mirror
    }
} finally { $web.Dispose();$hash.Dispose() }
