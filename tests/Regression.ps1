param([ValidateRange(0,10)][int]$Rounds=0,[ValidateRange(0,3600)][int]$SettleSeconds=0,[switch]$SettingsRestore)
$ErrorActionPreference="Stop"
Set-Location (Split-Path -Parent $PSScriptRoot)
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build\compile.ps1 -Target Tests
if($LASTEXITCODE){throw "Regression build failed"}
$lib=[Reflection.Assembly]::LoadFile((Resolve-Path scratch\VineTests.dll).Path)
try{
    if($SettingsRestore){[VineDock.Regression]::SettingsRestore()}
    else{[VineDock.Regression]::Run($Rounds,$SettleSeconds)}
}
catch{ Write-Host $_.Exception.GetBaseException().ToString();throw }
