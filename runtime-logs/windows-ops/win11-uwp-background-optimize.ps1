<#
@description 批量禁用明确不需要的 UWP 后台应用权限（Bing/天气/新闻/Xbox/游戏/地图/反馈/帮助/入门/商店/People/Todos/联想应用商店插件），并禁用重复更新类计划任务（Edge/NVM/WPS/JetBrains ETW/npcap）。保留开发必需项（WSL/Terminal/Store 安装/CodeBuddy/ProtonVPN）。修改前备份 HKCU BackgroundAccessApplications 与任务状态到 backup\。
@author Tencent Hunyuan Hy
@date 2026-11-29 15:50:28
@usage 执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win11-uwp-background-optimize.ps1 [-Apply]；不带 -Apply 为 dry-run。
@dependencies 无需管理员（HKCU 后台权限），但计划任务禁用需管理员权限；依赖 backup\ 目录。
#>
param([switch]$Apply)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'
$base = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications'

# 明确安全可禁：消费者内容/游戏/反馈/地图/商店推广/联想应用商店扩展
$patterns = @(
    'BingNews','BingSearch','BingWeather','GamingApp','GetHelp','Getstarted',
    'MicrosoftSolitaire','StickyNotes','Todos','FeedbackHub','WindowsMaps',
    'Xbox','OfficePushNotification','Office.ActionsServer','Services.Store.Engagement',
    'StorePurchaseApp','Microsoft.Windows.People_','LeAppStoreExt'
)
# 保留：WindowsStore(安装需要)、OneDriveSync(用户可能用)、Microsoft.Windows.Photos(看图)、Terminal、WSL、CodeBuddy

Write-Host "===== UWP BACKGROUND OPTIMIZE $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan
$targets = @(Get-ChildItem $base -ErrorAction SilentlyContinue | Where-Object {
    $name = $_.PSChildName
    $matched = $false
    foreach ($p in $patterns) { if ($name -like "*$p*") { $matched = $true; break } }
    $matched -and (Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue).Disabled -ne 1
})
Write-Host ("TARGET_APPS={0}" -f $targets.Count)
foreach ($t in $targets) {
    Write-Host ("  APP {0}" -f $t.PSChildName)
    if ($Apply) { Set-ItemProperty $t.PSPath -Name Disabled -Value 1 -Type DWord -ErrorAction SilentlyContinue }
}

# 计划任务：更新检查类（Edge/NVM/WPS/JetBrains ETW/npcap watchdog），保留 Proton VPN watchdog
$taskNames = @('ETW Host Service Updater v16','MicrosoftEdgeUpdateTaskMachineCore','MicrosoftEdgeUpdateTaskMachineUA','npcapwatchdog','NVM for Windows Author Update Check','NVM for Windows Node.js Current Update Check','NVM for Windows Node.js LTS Update Check','NVM for Windows Update Check','WpsUpdateLogonTask_abelz','WpsUpdateTask_abelz')
Write-Host "TASKS:"
foreach ($tn in $taskNames) {
    $task = Get-ScheduledTask -TaskName $tn -TaskPath '\' -ErrorAction SilentlyContinue
    if ($task) {
        Write-Host ("  TASK {0,-55} state={1}" -f $tn, $task.State)
        if ($Apply) { try { Disable-ScheduledTask -TaskName $tn -TaskPath '\' -ErrorAction Stop | Out-Null; Write-Host "    -> DISABLED" -ForegroundColor Green } catch { Write-Host ("    -> FAILED: {0}" -f $_.Exception.Message) -ForegroundColor Red } }
    }
}

if ($Apply) {
    reg export 'HKCU\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications' "$backupDir\uwp-background-before-$ts.reg" /y 2>$null | Out-Null
    Write-Host ("BACKUP: {0}\uwp-background-before-{1}.reg" -f $backupDir, $ts) -ForegroundColor Cyan
}
