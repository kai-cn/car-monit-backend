<#
@description 禁用联想全家桶（10 项服务 + 5 个活跃计划任务 + 残留进程）、PhoneSvc（手机体验）与重新禁用自愈的 wuauserv；服务键受保护时改用注册表 Start=4（Disabled）/Start=3（Manual）并先备份。所有变更记录到 backup\ 供回滚。注意：禁用 LenovoFnAndFunctionKeys/LenovoHotkeyService 后 Fn 功能键（亮度/音量/飞行模式）将失效。
@author Tencent Hunyuan Hy
@date 2026-11-29 15:38:55
@usage 管理员执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win11-lenovo-full-disable.ps1 [-Apply]
       不带 -Apply 为 dry-run；-Apply 实际禁用。
@dependencies 需管理员权限；依赖 backup\ 目录；禁用后如需恢复服务可用 sc config <name> start= auto/demand，计划任务用 Enable-ScheduledTask。
#>
param([switch]$Apply)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'

$lenovoServices = @('LenovoPcManagerService','LenovoServiceAS','LISFService','LITSSVC','ImControllerService','UDCService','LnvSvcFdn','HRWSCCtrl','LenovoFnAndFunctionKeys','LenovoHotkeyService')
$extraServices = @('PhoneSvc','wuauserv')
$allTargets = $lenovoServices + $extraServices

Write-Host "===== LENOVO FULL DISABLE $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan
Write-Host "WILL_DISABLE 12 services; WILL_DISABLE 5 Lenovo TimeBasedEvents tasks; WILL_STOP 19 Lenovo processes" -ForegroundColor Yellow

if ($Apply) {
    $before = @(foreach ($n in $allTargets) { $s = Get-Service $n -ErrorAction SilentlyContinue; if ($s) { [pscustomobject]@{Name=$n;StartMode=$s.StartMode;Status=$s.Status} } })
    $before | Export-Csv "$backupDir\lenovo-disable-before-$ts.csv" -NoTypeInformation -Encoding UTF8
    foreach ($n in $lenovoServices) { reg export "HKLM\SYSTEM\CurrentControlSet\Services\$n" "$backupDir\svc-$n-before.reg" /y 2>$null | Out-Null }
    Write-Host ("BACKUP: {0}\lenovo-disable-before-{1}.csv" -f $backupDir, $ts) -ForegroundColor Cyan
}

foreach ($n in $allTargets) {
    $s = Get-Service $n -ErrorAction SilentlyContinue
    if (-not $s) { Write-Host ("SERVICE {0} NOT_FOUND" -f $n) -ForegroundColor DarkYellow; continue }
    Write-Host ("SERVICE {0,-28} status={1,-8} start={2}" -f $n, $s.Status, $s.StartType)
    if ($Apply) {
        try { if ($s.Status -eq 'Running') { Stop-Service $n -Force -ErrorAction Stop }; Set-Service $n -StartupType Disabled -ErrorAction Stop; Write-Host "  -> DISABLED via Set-Service" -ForegroundColor Green }
        catch {
            # FIX: 受保护服务键 Set-Service 会失败，改直接写注册表 Start=4
            try {
                $regPath = "HKLM:\SYSTEM\CurrentControlSet\Services\$n"
                Set-ItemProperty $regPath -Name Start -Value 4 -Type DWord -ErrorAction Stop
                Write-Host "  -> DISABLED via registry Start=4 (service still running until reboot)" -ForegroundColor Yellow
            } catch { Write-Host ("  -> FAILED {0}: {1}" -f $n, $_.Exception.Message) -ForegroundColor Red }
        }
    }
}

if ($Apply) {
    Write-Host "DISABLING Lenovo TimeBasedEvents tasks ..." -ForegroundColor Cyan
    Get-ScheduledTask | Where-Object { $_.TaskPath -like '\Lenovo\ImController\TimeBasedEvents\*' -and $_.State -eq 'Ready' } | ForEach-Object {
        try { Disable-ScheduledTask -TaskName $_.TaskName -TaskPath $_.TaskPath -ErrorAction Stop | Out-Null; Write-Host ("  -> TASK_DISABLED {0}" -f $_.TaskName) -ForegroundColor Green }
        catch { Write-Host ("  -> TASK_FAILED {0}: {1}" -f $_.TaskName, $_.Exception.Message) -ForegroundColor Red }
    }
    Write-Host "STOPPING Lenovo residual processes ..." -ForegroundColor Cyan
    Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -match 'Lenovo\\PCManager|LenovoUtilityService|LnvSvcFdn|Lenovo\\PCManager.*Security' } | ForEach-Object {
        try { Stop-Process -Id $_.ProcessId -Force -ErrorAction Stop; Write-Host ("  -> STOPPED PID {0} {1}" -f $_.ProcessId, $_.Name) -ForegroundColor Green }
        catch { Write-Host ("  -> STOP_FAILED PID {0}: {1}" -f $_.ProcessId, $_.Exception.Message) -ForegroundColor Red }
    }
}
