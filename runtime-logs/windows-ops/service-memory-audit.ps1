<#
@description 系统服务内存占用与禁用生效综合审计：关联 svchost 进程与服务、统计运行中自动服务、按服务宿主进程聚合内存，列出可进一步优化项与反弹项。
@author Tencent Hunyuan Hy
@date 2026-12-03 20:22:45
@usage powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\service-memory-audit.ps1
@dependencies 无需管理员（读取状态）；依赖 Get-CimInstance 与 Get-Process。
#>
$ErrorActionPreference='SilentlyContinue'
'NOW='+(Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
$os=Get-CimInstance Win32_OperatingSystem
'RAM UsedGB='+[math]::Round(($os.TotalVisibleMemorySize-$os.FreePhysicalMemory)/1MB,2)+' FreeGB='+[math]::Round($os.FreePhysicalMemory/1MB,2)

'=== Auto-running services count ==='
$auto=Get-CimInstance Win32_Service | Where-Object {$_.State -eq 'Running' -and $_.StartMode -eq 'Auto'}
'COUNT='+$auto.Count
$auto | Group-Object PathName | ForEach-Object {
    $ws=0
    foreach($p in $_.Group){ if($p.ProcessId -gt 0){ $pr=Get-Process -Id $p.ProcessId -ErrorAction SilentlyContinue; if($pr){$ws+=$pr.WS} } }
    [pscustomobject]@{Services=($_.Group.Name -join ',');PIDs=(($_.Group.ProcessId|Select-Object -Unique) -join ',');WS_MB=[math]::Round($ws/1MB,0)}
} | Sort-Object WS_MB -Descending | Select-Object -First 20 | Format-Table -AutoSize -Wrap

'=== svchost hosts memory ==='
$svcByPid=@{}
Get-CimInstance Win32_Service | Where-Object {$_.ProcessId -gt 0} | ForEach-Object {$svcByPid[$_.ProcessId]+="$($_.Name),"}
Get-Process svchost | Sort-Object WS -Descending | Select-Object -First 15 Id,@{n='WS_MB';e={[math]::Round($_.WS/1MB,0)}},@{n='Services';e={if($svcByPid.ContainsKey($_.Id)){$svcByPid[$_.Id].TrimEnd(',')}else{''}}} | Format-Table -AutoSize -Wrap

'=== disabled services summary ==='
$dis=Get-Service | Where-Object {$_.StartType -eq 'Disabled'}
'DISABLED_COUNT='+$dis.Count
$dis | Select-Object Name,DisplayName | Sort-Object Name | Format-Table -AutoSize
