<#
@description 列出用户进程与系统进程中工作集超过 100MB 的进程，按所有者账户分类并聚合。通过 Win32_Process.GetOwner() 区分账户（SYSTEM/LOCAL SERVICE/NETWORK SERVICE 为系统，其余为用户）；系统保护进程无法读取 Owner 时归入系统。
@author Tencent Hunyuan Hy
@date 2026-12-03 20:25:00
@usage powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\process-owner-memory.ps1
@dependencies 无需管理员（部分系统进程 Owner 读取失败属正常，自动归入系统类）。
#>
$ErrorActionPreference='SilentlyContinue'
'NOW='+(Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
$os=Get-CimInstance Win32_OperatingSystem
'RAM UsedGB='+[math]::Round(($os.TotalVisibleMemorySize-$os.FreePhysicalMemory)/1MB,2)+' FreeGB='+[math]::Round($os.FreePhysicalMemory/1MB,2)

$sysAccounts=@('SYSTEM','LOCAL SERVICE','NETWORK SERVICE','NT AUTHORITY\SYSTEM','NT AUTHORITY\LOCAL SERVICE','NT AUTHORITY\NETWORK SERVICE','DWM-1','DWM-2','UMFD-0','UMFD-1')
$rows=@()
Get-CimInstance Win32_Process | ForEach-Object {
    $p=$_
    $owner=''
    try{$o=Invoke-CimMethod -InputObject $p -MethodName GetOwner -ErrorAction SilentlyContinue; $owner="$($o.Domain)\$($o.User)"}catch{$owner='<protected>'}
    $pr=Get-Process -Id $p.ProcessId -ErrorAction SilentlyContinue
    if($pr -and $pr.WS -gt 100MB){
        $isSys = ($owner -in $sysAccounts) -or $p.Name -match '^(svchost|System|Registry|smss|csrss|wininit|services|lsass|winlogon|fontdrvhost|dwm|Memory Compression|TiWorker|audiodg|WUDFHost|conhost|sihost|RuntimeBroker|SearchIndexer|SearchFilterHost|SearchProtocolHost|MsMpEng|MpDefenderCoreService)$' -or $owner -eq '<protected>'
        $rows += [pscustomobject]@{
            Type=if($isSys){'SYSTEM'}else{'USER'}
            Name=$p.ProcessName
            Id=$p.ProcessId
            Owner=$owner
            WS_MB=[math]::Round($pr.WS/1MB,0)
        }
    }
}

'=== USER PROCESSES >100MB ==='
$rows | Where-Object {$_.Type -eq 'USER'} | Sort-Object WS_MB -Descending | Format-Table -AutoSize
'USER_TOTAL_MB='+[math]::Round(($rows|Where-Object {$_.Type -eq 'USER'}|Measure-Object WS_MB -Sum).Sum,0)

'=== SYSTEM PROCESSES >100MB ==='
$rows | Where-Object {$_.Type -eq 'SYSTEM'} | Sort-Object WS_MB -Descending | Format-Table -AutoSize
'SYSTEM_TOTAL_MB='+[math]::Round(($rows|Where-Object {$_.Type -eq 'SYSTEM'}|Measure-Object WS_MB -Sum).Sum,0)
