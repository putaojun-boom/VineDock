# VineDock 1.0.17 G03/G04：运行时资源采样脚本（只读，不修改系统或配置）。
# 记录 VineDock / VineIsland / VineDockRecovery 的私有内存、工作集、句柄、GDI、USER 对象、线程数，
# 用于长时间运行、反复开关面板、空闲/待机/播放状态的资源增长对比。
# 用法：powershell -NoProfile -ExecutionPolicy Bypass -File tests\ResourceProbe.ps1 [-Samples 10] [-IntervalSeconds 30] [-Label Idle]
param(
    [string[]]$Names = @('VineDock', 'VineIsland', 'VineDockRecovery'),
    [int]$Samples = 3,
    [int]$IntervalSeconds = 5,
    [string]$Label = 'Idle',
    [string]$OutDir = (Join-Path $env:LOCALAPPDATA 'VineDock-Diagnostics\perf-results')
)
$ErrorActionPreference = 'Stop'
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class ResourceNative {
    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);
}
'@
if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir -Force | Out-Null }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$csv = Join-Path $OutDir ("resources-$Label-$stamp.csv")
$rows = New-Object System.Collections.Generic.List[object]
$header = 'Time,Label,Process,PID,PrivateMB,WorkingSetMB,Handles,GDI,USER,Threads'
[IO.File]::WriteAllText($csv, $header + "`n", (New-Object Text.UTF8Encoding($false)))
Write-Output ("采样开始：目标=" + ($Names -join ', ') + " 次数=" + $Samples + " 间隔=" + $IntervalSeconds + "s 标签=" + $Label)
for ($i = 1; $i -le $Samples; $i++) {
    $time = (Get-Date).ToString('HH:mm:ss')
    foreach ($n in $Names) {
        $p = Get-Process -Name $n -ErrorAction SilentlyContinue | Select-Object -First 1
        if (-not $p) { Write-Output ("[{0}/{1}] {2}: 未运行" -f $i, $Samples, $n); continue }
        $gdi = 0; $user = 0
        try { $gdi = [ResourceNative]::GetGuiResources($p.Handle, 0); $user = [ResourceNative]::GetGuiResources($p.Handle, 1) } catch { }
        $row = [pscustomobject]@{
            Time = $time; Label = $Label; Process = $n; PID = $p.Id
            PrivateMB = [Math]::Round($p.PrivateMemorySize64 / 1MB, 2)
            WorkingSetMB = [Math]::Round($p.WorkingSet64 / 1MB, 2)
            Handles = $p.HandleCount; GDI = $gdi; USER = $user; Threads = $p.Threads.Count
        }
        $rows.Add($row)
        Add-Content -LiteralPath $csv -Value ("{0},{1},{2},{3},{4},{5},{6},{7},{8},{9}" -f $row.Time, $row.Label, $row.Process, $row.PID, $row.PrivateMB, $row.WorkingSetMB, $row.Handles, $row.GDI, $row.USER, $row.Threads) -Encoding UTF8
        Write-Output ("[{0}/{1}] {2} pid={3} 私有={4}MB 工作集={5}MB 句柄={6} GDI={7} USER={8} 线程={9}" -f $i, $Samples, $n, $p.Id, $row.PrivateMB, $row.WorkingSetMB, $row.Handles, $row.GDI, $row.USER, $row.Threads)
    }
    if ($i -lt $Samples) { Start-Sleep -Seconds $IntervalSeconds }
}
Write-Output ("已写入：" + $csv)
if ($rows.Count -gt 0) {
    Write-Output '--- 汇总（每进程 最小→最大） ---'
    foreach ($group in ($rows | Group-Object Process)) {
        $pm = $group.Group | ForEach-Object PrivateMB
        $h = $group.Group | ForEach-Object Handles
        Write-Output ("{0}: 私有 {1}→{2} MB，句柄 {3}→{4}（采样 {5} 次）" -f $group.Name, ($pm | Measure-Object -Minimum).Minimum, ($pm | Measure-Object -Maximum).Maximum, ($h | Measure-Object -Minimum).Minimum, ($h | Measure-Object -Maximum).Maximum, $group.Count)
    }
}