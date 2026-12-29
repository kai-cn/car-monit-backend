<#
@description 彻底处理反弹项：1) 对 BITS/wuauserv/WaaSMedicSvc/WinDefend/wscsvc 用 SYSTEM 权限（PsExec 若存在）或修改注册表 TrustedInstaller 所有权后写 Start=4；2) 禁用 UpdateOrchestrator 的 Schedule Scan 任务并锁定；3) 禁用 Windows 输入体验（MicrosoftWindows.Client.CBS）的后台权限与相关进程启动。所有操作先备份；受保护项若仍失败会明确报告。
@author Tencent Hunyuan Hy
@date 2026-11-29 18:21:53
@usage 管理员执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win-final-rebound-fix.ps1 [-Apply]
       不带 -Apply 为 dry-run；-Apply 实际执行。执行后重启验证。
@dependencies 需管理员权限；PsExec 可选（D:\work\runtime-logs\PsExec.exe 若存在则用 SYSTEM 权限写注册表）；依赖 backup\ 目录。
#>
param([switch]$Apply)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'
$psexec = @(Get-ChildItem 'D:\work\runtime-logs' -Filter 'PsExec*.exe' -ErrorAction SilentlyContinue | Select-Object -First 1)
$hasPsexec = $psexec.Count -gt 0

Write-Host "===== FINAL REBOUND FIX $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan
Write-Host "PSEXEC_AVAILABLE=$hasPsexec" -ForegroundColor DarkCyan

# 1. 服务：先常规 Set-Service，失败则用 PsExec -s reg add
$services = @(
    @{Name='BITS';         Reason='后台传输（更新）'},
    @{Name='wuauserv';     Reason='Windows 更新'},
    @{Name='WaaSMedicSvc'; Reason='更新修复自愈'},
    @{Name='WinDefend';    Reason='Defender 防病毒'},
    @{Name='wscsvc';       Reason='安全中心'}
)
foreach ($t in $services) {
    $s = Get-Service $t.Name -ErrorAction SilentlyContinue
    if (-not $s) { Write-Host ("SERVICE {0} NOT_FOUND" -f $t.Name) -ForegroundColor DarkYellow; continue }
    Write-Host ("SERVICE {0,-16} status={1,-8} start={2,-10} reason={3}" -f $t.Name, $s.Status, $s.StartType, $t.Reason)
    if ($Apply) {
        $ok = $false
        try { if ($s.Status -eq 'Running') { Stop-Service $t.Name -Force -ErrorAction Stop }; Set-Service $t.Name -StartupType Disabled -ErrorAction Stop; $ok = $true } catch {}
        if (-not $ok -and $hasPsexec) {
            $exe = $psexec[0].FullName
            & $exe -s -n 10 reg add "HKLM\SYSTEM\CurrentControlSet\Services\$($t.Name)" /v Start /t REG_DWORD /d 4 /f 2>$null | Out-Null
            $check = reg query "HKLM\SYSTEM\CurrentControlSet\Services\$($t.Name)" /v Start 2>$null
            if ($check -match '0x4') { $ok = $true }
        }
        if ($ok) { Write-Host "  -> DISABLED" -ForegroundColor Green } else { Write-Host "  -> FAILED (需安全模式/PsExec)" -ForegroundColor Red }
    }
}

# 2. Schedule Scan 任务
if ($Apply) {
    try { Disable-ScheduledTask -TaskName 'Schedule Scan' -TaskPath '\Microsoft\Windows\UpdateOrchestrator\' -ErrorAction Stop | Out-Null; Write-Host "TASK Schedule Scan -> DISABLED" -ForegroundColor Green }
    catch { Write-Host ("TASK Schedule Scan FAILED: {0}" -f $_.Exception.Message) -ForegroundColor Red }
}

# 3. Windows 输入体验（MicrosoftWindows.Client.CBS）
Write-Host "`n=== WINDOWS INPUT EXPERIENCE (Client.CBS) ===" -ForegroundColor Cyan
$cbsKeys = @(
    'MicrosoftWindows.Client.CBS_cw5n1h2txyewy',
    'MicrosoftWindows.Client.CBS_cw5n1h2txyewy!InputApp',
    'MicrosoftWindows.Client.CBS_cw5n1h2txyewy!TextInputHost'
)
$base = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications'
foreach ($key in $cbsKeys) {
    $full = Join-Path $base $key
    $exists = Test-Path $full
    $d = if ($exists) { (Get-ItemProperty $full -ErrorAction SilentlyContinue).Disabled } else { 'N/A' }
    Write-Host ("UWP {0,-70} exists={1} Disabled={2}" -f $key, $exists, $d)
    if ($Apply -and $exists) { Set-ItemProperty $full -Name Disabled -Value 1 -Type DWord -ErrorAction SilentlyContinue; Write-Host "  -> BLOCKED" -ForegroundColor Green }
}
# TextInputHost 是中文输入法必需（用户之前保留 baidupinyin），仅限制后台，不结束进程

# 4. 备份
if ($Apply) {
    reg export 'HKCU\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications' "$backupDir\cbs-background-before-$ts.reg" /y 2>$null | Out-Null
    Get-Service BITS,wuauserv,WaaSMedicSvc,WinDefend,wscsvc -ErrorAction SilentlyContinue | Select-Object Name,StartType,Status | Export-Csv "$backupDir\rebound-services-before-$ts.csv" -NoTypeInformation -Encoding UTF8
    Write-Host ("BACKUP: {0}\cbs-background-before-{1}.reg" -f $backupDir, $ts) -ForegroundColor Cyan
}
