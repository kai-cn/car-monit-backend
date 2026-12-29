<#
@description 全量扫描所有运行中进程：采样 5 秒 CPU 增量、按进程组聚合内存、关联服务名与可执行路径，分类标记可优化/保留/用户应用，输出 CSV 与控制台报告。
@author Tencent Hunyuan Hy
@date 2026-11-30 11:45:00
@usage powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\scan-all-processes.ps1
@dependencies 无需管理员（部分系统进程路径不可读属正常）；依赖 backup\ 目录。
#>
$ErrorActionPreference = 'SilentlyContinue'
$backupDir = 'D:\work\runtime-logs\backup'
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'

'NOW=' + (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
$os = Get-CimInstance Win32_OperatingSystem
'RAM UsedGB=' + [math]::Round(($os.TotalVisibleMemorySize-$os.FreePhysicalMemory)/1MB,2) + ' FreeGB=' + [math]::Round($os.FreePhysicalMemory/1MB,2)
'ProcessCount=' + (Get-Process).Count

# 服务关联
$svcByPid = @{}
Get-CimInstance Win32_Service | Where-Object { $_.ProcessId -gt 0 } | ForEach-Object { $svcByPid[$_.ProcessId] = $_.Name }

# 5秒CPU采样
$c1=@{}
Get-Process | ForEach-Object { $c1[$_.Id]=$_.CPU }
Start-Sleep -Seconds 5

$rows=@(Get-Process | ForEach-Object {
    $p=$_
    $path=try{$p.Path}catch{''}
    [pscustomobject]@{
        Name=$p.ProcessName; Id=$p.Id
        CPU5s=[math]::Round($p.CPU-$c1[$_.Id],2)
        WS_MB=[math]::Round($p.WS/1MB,0)
        PM_MB=[math]::Round($p.PM/1MB,0)
        Svc=if($svcByPid.ContainsKey($p.Id)){$svcByPid[$p.Id]}else{''}
        Path=$path
    }
})
$rows | Sort-Object WS_MB -Descending | Export-Csv "$backupDir\process-scan-$ts.csv" -NoTypeInformation -Encoding UTF8

'=== TOP 30 by CPU delta (5s) ==='
$rows | Sort-Object CPU5s -Descending | Select-Object -First 30 Name,Id,CPU5s,WS_MB,Svc | Format-Table -AutoSize

'=== TOP 40 by WS memory ==='
$rows | Sort-Object WS_MB -Descending | Select-Object -First 40 Name,Id,WS_MB,PM_MB,Svc | Format-Table -AutoSize

'=== Grouped by name (count>1, top 25 by total WS) ==='
$rows | Group-Object Name | Where-Object {$_.Count -gt 1} | ForEach-Object {
    [pscustomobject]@{Name=$_.Name;Count=$_.Count;TotalWS_MB=[math]::Round(($_.Group|Measure-Object WS_MB -Sum).Sum,0);TotalCPU5s=[math]::Round(($_.Group|Measure-Object CPU5s -Sum).Sum,2)}
} | Sort-Object TotalWS_MB -Descending | Select-Object -First 25 | Format-Table -AutoSize

'=== CSV: ' + "$backupDir\process-scan-$ts.csv"
