# VineDock 性能基线采集（方案 G01）
# 只读取进程计数器与系统环境；不模拟输入、不改设置、不结束/启动任何进程。
# 交互类场景由用户手动操作，脚本只负责计时与采样；冷启动需显式 -AllowRestart。
#
# 用法（Windows PowerShell 5.1 或 PowerShell 7）：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\PerfBaseline.ps1 -Scenario Idle -Rounds 3 -RoundSeconds 10
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\PerfBaseline.ps1 -Scenario Sweep -Rounds 3 -RoundSeconds 10
# 场景：Idle 空闲 / Sweep 扫过程序坞图标 / SettingsDrag 设置页拖动滑杆 / Music 播放音乐
#       GameStandby 进入手动游戏模式待机 / GameRestore 恢复 / ColdStart 冷启动（需 -AllowRestart）
# 结果：tests\perf-results\perf-<版本>-<场景>-<时间>.csv 与 .json（原始样本 + 每轮统计 + 环境信息）

param(
    [ValidateSet('Idle','Sweep','SettingsDrag','Music','GameStandby','GameRestore','ColdStart')]
    [string]$Scenario = 'Idle',
    [int]$Rounds = 3,
    [int]$RoundSeconds = 10,
    [int]$IntervalMs = 1000,
    [string]$OutDir = '',
    [string]$Note = '',
    [switch]$AllowRestart
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$OutDir) { $OutDir = Join-Path $env:LOCALAPPDATA 'VineDock-Diagnostics\perf-results' }
New-Item -ItemType Directory -Force $OutDir | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing -ErrorAction SilentlyContinue
if ($Rounds -lt 1) { throw 'Rounds 至少为 1' }
if ($RoundSeconds -lt 2) { throw 'RoundSeconds 至少为 2' }

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class PerfGui {
    [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] public static extern uint GetGuiResources(IntPtr hProcess, uint flags);
    public static int Gdi(IntPtr h) { try { return (int)GetGuiResources(h, 0); } catch { return -1; } }
    public static int User(IntPtr h) { try { return (int)GetGuiResources(h, 1); } catch { return -1; } }
}
'@ -ErrorAction SilentlyContinue

function Get-EnvInfo {
    $os = Get-CimInstance Win32_OperatingSystem
    $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
    $vid = Get-CimInstance Win32_VideoController | Select-Object -First 1
    $scr = [System.Windows.Forms.Screen]::PrimaryScreen
    $dpi = "unknown"
    try { $dpi = [PerfGui]::GetDpiForSystem() } catch { }
    $power = ''
    try { $power = ((powercfg /getactivescheme) -join ' ').Trim() } catch { }
    [pscustomobject]@{
        Time            = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
        OS              = $os.Caption + ' ' + $os.Version
        Cpu             = $cpu.Name.Trim()
        LogicalCpus     = [Environment]::ProcessorCount
        TotalMemoryMB   = [Math]::Round($os.TotalVisibleMemorySize / 1024, 0)
        Gpu             = if ($vid) { $vid.Name } else { '' }
        Screen          = if ($scr) { "$($scr.Bounds.Width)x$($scr.Bounds.Height) @ system DPI $dpi" } else { '' }
        PowerPlan       = $power
        PowerShell      = $PSVersionTable.PSVersion.ToString()
        Scenario        = $Scenario
        Rounds          = $Rounds
        RoundSeconds    = $RoundSeconds
        IntervalMs      = $IntervalMs
        Note            = $Note
    }
}

function Get-VersionInfo {
    $running = Get-Process -Name VineDock -ErrorAction SilentlyContinue | Select-Object -First 1
    $target = if ($running) { $running.Path } else { 'D:\VineDock\VineDock.exe' }
    if (!$target -or !(Test-Path -LiteralPath $target)) { throw "请先确认待测程序的路径及版本" }
    (Get-Item -LiteralPath $target).VersionInfo.FileVersion
}

function Get-Targets {
    $names = @('VineDock','VineIsland','VineDockRecovery')
    $list = @()
    foreach ($n in $names) {
        $ps = @(Get-Process -Name $n -ErrorAction SilentlyContinue)
        foreach ($p in $ps) {
            $gdi = -1; $user = -1
            try { $gdi = [PerfGui]::Gdi($p.Handle); $user = [PerfGui]::User($p.Handle) } catch { }
            $list += [pscustomobject]@{
                Name = $p.ProcessName; Id = $p.Id; Exe = $p.Path
                Cpu = $p.TotalProcessorTime.TotalSeconds
                PrivateMB = [Math]::Round($p.PrivateMemorySize64 / 1MB, 2)
                WorkingSetMB = [Math]::Round($p.WorkingSet64 / 1MB, 2)
                Handles = $p.HandleCount; Threads = $p.Threads.Count
                Gdi = $gdi; User = $user; StartTime = $p.StartTime
            }
        }
    }
    $list
}

function Get-Percentile([double[]]$values, [double]$p) {
    if (!$values -or $values.Count -eq 0) { return 0 }
    $sorted = $values | Sort-Object
    $idx = [Math]::Min($sorted.Count - 1, [Math]::Max(0, [Math]::Ceiling($p / 100.0 * $sorted.Count) - 1))
    [Math]::Round($sorted[$idx], 3)
}

function Invoke-ScenarioRound([string]$scenario, [int]$round, [int]$seconds, [int]$intervalMs, [datetime]$startedAt) {
    $samples = New-Object System.Collections.Generic.List[object]
    $prev = @{}
    $stopAt = (Get-Date).AddSeconds($seconds)
    $first = $true
    while ((Get-Date) -lt $stopAt) {
        $t0 = Get-Date
        $targets = Get-Targets
        foreach ($t in $targets) {
            $cpuPct = $null
            $key = "$($t.Name)#$($t.Id)"
            if ($prev.ContainsKey($key)) {
                $pp = $prev[$key]
                $dWall = ($t0 - $pp.At).TotalSeconds
                $dCpu = $t.Cpu - $pp.Cpu
                if ($dWall -gt 0) { $cpuPct = [Math]::Round(($dCpu / $dWall) / [Environment]::ProcessorCount * 100, 3) }
            }
            $samples.Add([pscustomobject]@{
                Round = $round; ElapsedSec = [Math]::Round(($t0 - $startedAt).TotalSeconds, 2); Time = $t0.ToString('HH:mm:ss.fff')
                Process = $t.Name; Pid = $t.Id; CpuPercent = $cpuPct
                PrivateMB = $t.PrivateMB; WorkingSetMB = $t.WorkingSetMB; Handles = $t.Handles
                Threads = $t.Threads; Gdi = $t.Gdi; User = $t.User
            })
            $prev[$key] = [pscustomobject]@{ At = $t0; Cpu = $t.Cpu }
        }
        if ($first) { $first = $false }
        $sleep = $intervalMs - [int]((Get-Date) - $t0).TotalMilliseconds
        if ($sleep -gt 0) { Start-Sleep -Milliseconds $sleep }
    }
    $samples
}

$envInfo = Get-EnvInfo
$verInfo = Get-VersionInfo

if ($Scenario -eq 'ColdStart' -and !$AllowRestart) {
    Write-Host '冷启动场景需要 -AllowRestart（需要手动退出后再启动 VineDock）。'
    Write-Host '如已获授权，请先退出所有工作并运行：tests\PerfBaseline.ps1 -Scenario ColdStart -AllowRestart'
    exit 2
}

switch ($Scenario) {
    'Idle'         { Write-Host '场景 Idle：请保持桌面自然空闲，不要操作鼠标键盘。' }
    'Sweep'        { Write-Host '场景 Sweep：采样期间请反复用鼠标扫过程序坞图标。' }
    'SettingsDrag' { Write-Host '场景 SettingsDrag：采样期间请打开设置页并反复拖动滑杆。' }
    'Music'        { Write-Host '场景 Music：采样期间请播放测试音轨（静音轨），不要使用私人媒体。' }
    'GameStandby'  { Write-Host '场景 GameStandby：采样期间请先进入手动游戏模式待机。' }
    'GameRestore'  { Write-Host '场景 GameRestore：采样期间请从手动游戏模式恢复。' }
    'ColdStart'    { Write-Host '场景 ColdStart：需要先正常退出 VineDock，再开始计时。' }
}

$allSamples = New-Object System.Collections.Generic.List[object]
$startedAt = Get-Date

if ($Scenario -eq 'ColdStart') {
    $target = 'D:\VineDock\VineDock.exe'
    if (!(Test-Path -LiteralPath $target)) { throw "找不到 $target" }
    if (Get-Process -Name VineDock,VineIsland -ErrorAction SilentlyContinue) {
        throw "冷启动前请先正常退出程序，测试不会强制结束进程。"
    }
    $sw = [Diagnostics.Stopwatch]::StartNew()
    Start-Process -FilePath $target | Out-Null
    $firstSeen = $null
    while ($sw.ElapsedMilliseconds -lt 15000) {
        $p = Get-Process -Name 'VineDock' -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($p -and !$firstSeen) { $firstSeen = $sw.ElapsedMilliseconds }
        Start-Sleep -Milliseconds 50
        if ($p -and $p.MainWindowHandle -ne [IntPtr]::Zero) { break }
    }
    $readyMs = $sw.ElapsedMilliseconds
    $coldInfo = [pscustomobject]@{ Scenario = 'ColdStart'; FirstProcessSeenMs = $firstSeen; FirstWindowOrTimeoutMs = $readyMs; Rounds = 1 }
    $coldInfo | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $OutDir ("perf-$verInfo-coldstart-start-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.json')) -Encoding UTF8
    $Rounds = 1
}

$result = @()
for ($r = 1; $r -le $Rounds; $r++) {
    $startedAt = Get-Date
    $s = Invoke-ScenarioRound $Scenario $r $RoundSeconds $IntervalMs $startedAt
    foreach ($x in $s) { $allSamples.Add($x) }
    $result += [pscustomobject]@{ Round = $r; Samples = $s.Count; StartedAt = $startedAt.ToString('HH:mm:ss') }
    Write-Host ("第 {0}/{1} 轮完成：{2} 个样本" -f $r, $Rounds, $s.Count)
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$base = Join-Path $OutDir ("perf-v" + ($verInfo -replace '[^\d\.]', '') + "-$Scenario-$stamp")
$allSamples | Export-Csv -LiteralPath ($base + '.csv') -NoTypeInformation -Encoding UTF8

$summary = @()
foreach ($proc in ($allSamples | Group-Object Process)) {
    $rows = @($proc.Group)
    $cpu = @($rows | Where-Object { $null -ne $_.CpuPercent } | ForEach-Object { [double]$_.CpuPercent })
    $pm = @($rows | ForEach-Object { [double]$_.PrivateMB })
    $ws = @($rows | ForEach-Object { [double]$_.WorkingSetMB })
    $hd = @($rows | ForEach-Object { [double]$_.Handles })
    $gs = @($rows | ForEach-Object { [double]$_.Gdi } | Where-Object { $_ -ge 0 })
    $us = @($rows | ForEach-Object { [double]$_.User } | Where-Object { $_ -ge 0 })
    function Stat($arr) {
        if ($arr.Count -eq 0) { return $null }
        $srt = $arr | Sort-Object
        [pscustomobject]@{
            Count = $arr.Count; Median = [Math]::Round($srt[[int][Math]::Floor(($srt.Count - 1) / 2)], 3)
            Min = [Math]::Round(($srt | Measure-Object -Minimum).Minimum, 3); Max = [Math]::Round(($srt | Measure-Object -Maximum).Maximum, 3)
            Mean = [Math]::Round(($arr | Measure-Object -Average).Average, 3)
            P95 = Get-Percentile $arr 95
        }
    }
    $summary += [pscustomobject]@{
        Process = $proc.Name
        Samples = $rows.Count
        CpuPercent = Stat $cpu
        PrivateMB = Stat $pm
        WorkingSetMB = Stat $ws
        Handles = Stat $hd
        Gdi = Stat $gs
        User = Stat $us
    }
}

$doc = [pscustomobject]@{
    Tool = 'VineDock PerfBaseline (G01)'
    Version = $verInfo
    Environment = $envInfo
    Rounds = $result
    Summary = $summary
    RawCsv = (Split-Path -Leaf ($base + '.csv'))
    Note = '交互类场景由用户手动操作；脚本不驱动输入、不改设置。没有基线前不写提升百分比。'
}
$doc | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath ($base + '.json') -Encoding UTF8
Write-Host ("已保存：{0}.csv / .json" -f $base)

# 简洁汇总输出
foreach ($s in $summary) {
    Write-Host ("[{0}] CPU% 中位 {1} 最大 {2} | 私有内存MB 中位 {3} 最大 {4} | 句柄 {5}→{6} | GDI 最大 {7}" -f `
        $s.Process, $s.CpuPercent.Median, $s.CpuPercent.Max, $s.PrivateMB.Median, $s.PrivateMB.Max, $s.Handles.Min, $s.Handles.Max, `
        $(if ($s.Gdi) { $s.Gdi.Max } else { '-' }))
}