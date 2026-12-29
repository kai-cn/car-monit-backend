<#
@description 阻止 PhoneExperienceHost/YourPhone/CrossDevice 三个 UWP 应用的后台运行权限，并结束当前 PhoneExperienceHost 进程。通过 HKCU BackgroundAccessApplications 的 Disabled 值实现（Windows 标准机制，非强制禁用系统组件）；修改前备份对应注册表键到 backup\。
@author Tencent Hunyuan Hy
@date 2026-11-29 15:50:28
@usage 执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win11-phone-background-block.ps1 [-Apply]；不带 -Apply 为 dry-run。
@dependencies 无需管理员权限（HKCU）；依赖 backup\ 目录；进程结束是临时的，重启后由后台权限设置决定是否再启动。
#>
param([switch]$Apply)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
if (-not (Test-Path $backupDir)) { New-Item -ItemType Directory -Path $backupDir -Force | Out-Null }
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'

$apps = @(
    'Microsoft.Windows.PeopleExperienceHost_cw5n1h2txyewy',
    'Microsoft.YourPhone_8wekyb3d8bbwe',
    'MicrosoftWindows.CrossDevice_cw5n1h2txyewy'
)

Write-Host "===== PHONE BACKGROUND BLOCK $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan
$base = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications'

foreach ($app in $apps) {
    $key = Join-Path $base $app
    $exists = Test-Path $key
    $disabled = if ($exists) { (Get-ItemProperty $key -ErrorAction SilentlyContinue).Disabled } else { 'N/A' }
    Write-Host ("APP {0,-60} key={1} Disabled={2}" -f $app, $exists, $disabled)
    if ($Apply) {
        if (-not $exists) { New-Item -Path $key -Force | Out-Null }
        Set-ItemProperty $key -Name Disabled -Value 1 -Type DWord -ErrorAction SilentlyContinue
        Write-Host "  -> BLOCKED" -ForegroundColor Green
    }
}

if ($Apply) {
    $p = Get-Process PhoneExperienceHost -ErrorAction SilentlyContinue
    if ($p) {
        try { $p | Stop-Process -Force -ErrorAction Stop; Write-Host "  -> STOPPED PhoneExperienceHost PID(s): $($p.Id -join ',')" -ForegroundColor Green }
        catch { Write-Host ("  -> STOP_FAILED: {0}" -f $_.Exception.Message) -ForegroundColor Red }
    } else { Write-Host "  -> PhoneExperienceHost not running" -ForegroundColor DarkYellow }
    $regExport = "$backupDir\phone-background-before-$ts.reg"
    reg export 'HKCU\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications' $regExport /y 2>$null | Out-Null
    Write-Host ("BACKUP: {0}" -f $regExport) -ForegroundColor Cyan
}
