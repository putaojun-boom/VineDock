#requires -Version 5.1
[CmdletBinding()]
param([string]$DistDir = "")

# 发布后轻量巡检（J10 / J01 / J03 / J05）：只读检查 docs 与发布产物，不联网、不安装、不上传数据。
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$docs = Join-Path $root "docs"
if (-not $DistDir) { $DistDir = Join-Path (Split-Path -Parent (Split-Path -Parent $root)) "outputs" }
$script:fail = 0
function Check([bool]$ok, [string]$name) {
    if ($ok) { Write-Output ("PASS: " + $name) } else { Write-Output ("FAIL: " + $name); $script:fail++ }
}
function Field([string]$text, [string]$name) {
    $q = [string][char]34
    $pat = [regex]::Escape($name) + "\s*:\s*('([^']*)'|" + $q + "([^" + $q + "]*)" + $q + ")"
    $m = [regex]::Match($text, $pat)
    if ($m.Success) {
        if ($m.Groups[2].Success) { return $m.Groups[2].Value }
        return $m.Groups[3].Value
    }
    return ""
}

$indexPath = Join-Path $docs "index.html"
$index = [IO.File]::ReadAllText($indexPath, [Text.Encoding]::UTF8)
$dataPath = Join-Path $docs "site-data.js"
Check (Test-Path -LiteralPath $dataPath) "docs/site-data.js exists"
$data = [IO.File]::ReadAllText($dataPath, [Text.Encoding]::UTF8)

$version = Field $data "version"
$sha = (Field $data "sha256").ToLower()
$installer = "VineDockSetup-$version.exe"
$sizeText = "{0:N1} MiB" -f ([long]([regex]::Match($data,'bytes:\s*(\d+)').Groups[1].Value) / 1MB)
$date = Field $data "date"

Check ($version -match '^\d+\.\d+\.\d+$') ("site-data version = " + $version)
Check ($date -match '^\d{4}-\d{2}-\d{2}$') ("site-data date = " + $date)
Check ($installer -eq ("VineDockSetup-" + $version + ".exe")) "installer name matches version"
Check ($sha -match '^[0-9a-f]{64}$') "site-data sha256 is 64 hex chars"
Check ($index.Contains("VineDock " + $version + " · Windows 11 桌面工具")) "index title version matches site-data"
Check ($index.Contains("releases/download/v" + $version + "/" + $installer)) "index primary download link uses current version"
Check ($index.Contains('data-release="vversion"')) "index uses shared release data fields"
Check ($index.ToLower().Contains($sha)) "index.html sha256 matches site-data"

$refs = [regex]::Matches($index, '(?:src|href)="(assets/[^"#]+|style\.css[^"]*|app\.js[^"]*|dock\.js[^"]*|site-data\.js[^"]*)"')
$missing = @()
foreach ($m in $refs) {
    $rel = ($m.Groups[1].Value -split '\?')[0]
    if (-not (Test-Path -LiteralPath (Join-Path $docs $rel))) { $missing += $rel }
}
Check ($missing.Count -eq 0) ("index.html local assets exist (" + $refs.Count + " refs" + $(if ($missing.Count) { " missing: " + ($missing -join ", ") } else { "" }) + ")")

Check (-not ($index -match 'http://')) "index.html has no plain http links"

$ids = @{}
foreach ($m in [regex]::Matches($index, 'id="([^"]+)"')) { $ids[$m.Groups[1].Value] = $true }
$anchors = [regex]::Matches($index, 'href="#([^"]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
$bad = @()
foreach ($a in $anchors) {
    if ($a -match '^feature-|^theme-') { continue }
    if (-not $ids.ContainsKey($a)) { $bad += $a }
}
Check ($bad.Count -eq 0) ("index.html anchors resolve" + $(if ($bad.Count) { " (missing: " + ($bad -join ", ") + ")" } else { "" }))

$appPath = Join-Path $docs "app.js"
$app = [IO.File]::ReadAllText($appPath, [Text.Encoding]::UTF8)
Check ($app.Contains("#theme-(glass|midnight|mist-day|mist-night|paper|invisible)") -and $app.Contains("featureAliases")) "app.js handles #feature-* and #theme-* deep links"
Check ($index.Contains('id="layoutGrid"') -and $index.Contains('id="standbyToggle"') -and $index.Contains('id="themePreviewImg"')) "index.html contains layout / standby / theme preview demos"
Check ($index.Contains('id="copySha"') -and $index.Contains('class="release-dev"')) "index.html separates maintainer downloads and copy-sha"
Check ($index.Contains('name="twitter:card"') -and $index.Contains('class="vernum">v' + $version)) "index.html has share card and site data"
Check ($index.Contains('id="microDemo"') -and $index.Contains('data-md="progress"')) "index.html contains product micro demo (H11)"
Check ($index.Contains('第一次使用怎么上手')) "index.html contains first-use FAQ (F10)"
$dockJs = [IO.File]::ReadAllText((Join-Path $docs "dock.js"), [Text.Encoding]::UTF8)
Check ($index.Contains('id="dockLive"') -and $dockJs.Contains("dockLive") -and $dockJs.Contains("Home")) "dock demo has keyboard Home/End and live region (C10)"

foreach ($f in @("privacy.html", "license.html", "sitemap.xml", "robots.txt", "site-data.js")) {
    Check (Test-Path -LiteralPath (Join-Path $docs $f)) ("docs/" + $f + " exists")
}

$setup = Join-Path $DistDir $installer
if (Test-Path -LiteralPath $setup) {
    $actual = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLower()
    Check ($actual -eq $sha) ("outputs installer sha256 matches site-data (" + $actual.Substring(0, 12) + "...)")
    $len = (Get-Item -LiteralPath $setup).Length
    $mib = [Math]::Round($len / 1MB, 1)
    Check ($sizeText -eq ("{0} MiB" -f $mib)) ("site-data size " + $sizeText + " matches installer " + $mib + " MiB")
    $changelogPath = Join-Path $root "CHANGELOG.md"
    if (Test-Path -LiteralPath $changelogPath) {
        $changelog = [IO.File]::ReadAllText($changelogPath, [Text.Encoding]::UTF8)
        Check ($changelog.Contains($version)) ("CHANGELOG contains version " + $version)
    }
    $sums = Join-Path $DistDir ("VineDock-" + $version + "-SHA256SUMS.txt")
    if (Test-Path -LiteralPath $sums) {
        $sumText = [IO.File]::ReadAllText($sums, [Text.Encoding]::UTF8).ToLower()
        Check ($sumText.Contains($sha)) "SHA256SUMS.txt lists current installer hash"
    }
} else {
    Write-Output ("SKIP: installer not found in " + $DistDir + " (pass -DistDir)")
}

if ($script:fail -gt 0) { Write-Output ($script:fail.ToString() + " check(s) FAILED"); exit 1 }
Write-Output "ALL SITE CHECKS PASSED"
exit 0