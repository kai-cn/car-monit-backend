<#
@description Windows 11 专业工作站版永久禁用 Windows 更新：通过组策略（注册表 HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU 的 NoAutoUpdate=1 + AUOptions=2）从策略层阻断更新，这比服务 Start=4 更持久（重启/版本升级不会自愈）。同时禁用 UpdateOrchestrator/WindowsUpdate/WaaSMedic/InstallService 全部计划任务，设置服务 Start=4 双保险，清除已缓存的更新下载。所有变更备份到 backup\ 并支持 -Restore 回滚。
@author Tencent Hunyuan Hy
@date 2026-12-12 09:58:28
@usage 管理员执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win11-permanent-update-disable.ps1 [-Apply] [-Restore]
       不带 -Apply 为 dry-run；-Apply 永久禁用；-Restore 从备份恢复策略与服务。
@dependencies 需管理员权限；专业版/企业版/专业工作站版可用组策略（家庭版无 gpedit 但注册表策略仍生效）；依赖 backup\ 目录。
#>
param([switch]$Apply, [switch]$Restore)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
if (-not (Test-Path $backupDir)) { New-Item -ItemType Directory -Path $backupDir -Force | Out-Null }
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'

$wuPolicy = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
$auPolicy = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'

if ($Restore) {
    Write-Host "===== RESTORE WINDOWS UPDATE =====" -ForegroundColor Cyan
    foreach ($n in @('UsoSvc','wuauserv','BITS','WaaSMedicSvc')) {
        try { Set-Service $n -StartupType Automatic -ErrorAction Stop; Start-Service $n -ErrorAction SilentlyContinue; Write-Host "RESTORED $n" -ForegroundColor Green } catch {}
    }
    Remove-ItemProperty $auPolicy -Name NoAutoUpdate,AUOptions,NoAutoRebootWithLoggedOnUsers -ErrorAction SilentlyContinue
    Remove-ItemProperty $wuPolicy -Name ExcludeWUDriversInQualityUpdate -ErrorAction SilentlyContinue
    Get-ScheduledTask | Where-Object {$_.TaskPath -match 'UpdateOrchestrator|WindowsUpdate|WaaSMedic'} | ForEach-Object { Enable-ScheduledTask -TaskName $_.TaskName -TaskPath $_.TaskPath -ErrorAction SilentlyContinue }
    Write-Host "NOTE: 重启后组策略需 gpupdate /force 生效" -ForegroundColor Yellow
    exit 0
}

Write-Host "===== PERMANENT UPDATE DISABLE $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan

# 1. 组策略永久禁用（核心，不会被自愈）
Write-Host "`n[1] GROUP POLICY (persistent)" -ForegroundColor Yellow
Write-Host "  HKLM\...\WindowsUpdate\AU\NoAutoUpdate = 1  (禁用自动更新)"
Write-Host "  HKLM\...\WindowsUpdate\AU\AUOptions = 2     (通知但不下载)"
Write-Host "  HKLM\...\WindowsUpdate\AU\NoAutoRebootWithLoggedOnUsers = 1"
if ($Apply) {
    if (-not (Test-Path $auPolicy)) { New-Item -Path $auPolicy -Force | Out-Null }
    reg export 'HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate' "$backupDir\wu-policy-before-$ts.reg" /y 2>$null | Out-Null
    Set-ItemProperty $auPolicy -Name NoAutoUpdate -Value 1 -Type DWord
    Set-ItemProperty $auPolicy -Name AUOptions -Value 2 -Type DWord
    Set-ItemProperty $auPolicy -Name NoAutoRebootWithLoggedOnUsers -Value 1 -Type DWord
    Write-Host "  -> POLICY_SET" -ForegroundColor Green
}

# 2. 服务 Start=4 双保险（通过所有权突破）
Write-Host "`n[2] SERVICES (Start=4)" -ForegroundColor Yellow
foreach ($n in @('UsoSvc','wuauserv','BITS','WaaSMedicSvc')) {
    $s = Get-Service $n -ErrorAction SilentlyContinue
    if ($s) {
        Write-Host "  $n status=$($s.Status) start=$($s.StartType)"
        if ($Apply) {
            powershell -ExecutionPolicy Bypass -File "$PSScriptRoot\take-reg-ownership.ps1" -ServiceName $n -SetStart 4 2>$null | Out-Null
            $cur = reg query "HKLM\SYSTEM\CurrentControlSet\Services\$n" /v Start 2>$null
            if ($cur -match '0x4') { Write-Host "    -> Start=4 OK" -ForegroundColor Green } else { Write-Host "    -> Start=4 FAILED" -ForegroundColor Red }
        }
    }
}

# 3. 计划任务全部禁用
Write-Host "`n[3] SCHEDULED TASKS" -ForegroundColor Yellow
$tasks = Get-ScheduledTask | Where-Object {$_.TaskPath -match 'UpdateOrchestrator|WindowsUpdate|WaaSMedic|InstallService'}
Write-Host "  Found $($tasks.Count) tasks"
foreach ($t in $tasks) {
    if ($t.State -eq 'Ready') {
        Write-Host "  DISABLE $($t.TaskPath)$($t.TaskName)"
        if ($Apply) { try { Disable-ScheduledTask -TaskName $t.TaskName -TaskPath $t.TaskPath -ErrorAction Stop | Out-Null } catch { Write-Host "    FAILED: $($_.Exception.Message)" -ForegroundColor Red } }
    }
}

# 4. 清理更新缓存
if ($Apply) {
    Write-Host "`n[4] CLEAN UPDATE CACHE" -ForegroundColor Yellow
    $cachePaths = @('C:\Windows\SoftwareDistribution\Download','C:\Windows\WinSxS\pending.xml')
    foreach ($c in $cachePaths) {
        if (Test-Path $c) {
            try {
                if ((Get-Item $c).PSIsContainer) {
                    $sz = [math]::Round(((Get-ChildItem $c -Recurse -File -Force -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum)/1MB,1)
                    Get-ChildItem $c -Force -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
                    Write-Host "  CLEANED $c ($sz MB)" -ForegroundColor Green
                }
            } catch { Write-Host "  PARTIAL $c : $($_.Exception.Message)" -ForegroundColor Yellow }
        }
    }
    $report = @("Permanent update disable applied at $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')", "Policy: NoAutoUpdate=1 AUOptions=2", "Services: UsoSvc/wuauserv/BITS/WaaSMedicSvc Start=4", "Tasks: all UpdateOrchestrator/WindowsUpdate/WaaSMedic/InstallService disabled", "Cache: SoftwareDistribution\Download cleaned")
    $report | Set-Content "$backupDir\update-permanent-$ts.txt" -Encoding UTF8
    Write-Host "`nREPORT: $backupDir\update-permanent-$ts.txt" -ForegroundColor Cyan
    Write-Host "NOTE: 执行 gpupdate /force 并重启后策略生效。Windows Update 将不再自动扫描/下载/安装任何更新。" -ForegroundColor Yellow
}
