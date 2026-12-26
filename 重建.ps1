# Windows PowerShell 5.1 / .NET Framework 4.x
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $shell = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
    foreach ($target in 'Dock','Island') {
        Write-Host "Building $target ..."
        & $shell -NoProfile -ExecutionPolicy Bypass -File .\build\compile.ps1 -Target $target
        if ($LASTEXITCODE) { throw "$target failed ($LASTEXITCODE)" }
    }
    & $shell -NoProfile -ExecutionPolicy Bypass -File .\build\build-installer.ps1
    if ($LASTEXITCODE) { throw 'Installer build failed' }
    $v = (Get-Item scratch\VineDock.new.exe).VersionInfo.FileVersion
    foreach ($file in 'VineDock.new.exe','VineIsland.exe','VineDockRecovery.exe',"VineDockSetup-$v.exe","VineUninstall-$v.exe") {
        if ((Get-Item "scratch\$file").VersionInfo.FileVersion -ne $v) { throw "Version mismatch: $file" }
        Get-FileHash -LiteralPath "scratch\$file" -Algorithm SHA256
    }
} finally { Pop-Location }
