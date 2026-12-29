<#
@description 第三批优化：禁用明确非开发必需的计划任务（Office 后台推送/功能更新、Google 更新、Windows 诊断扫描/磁盘清理/数据完整性检查/推送安装/WindowsAI 模型缓存/媒体库更新/工作文件夹/Chkdsk 主动扫描）。严格排除系统关键任务（StartComponentCleanup、Secure-Boot-Update、TPM 维护、Proton VPN watchdog、CreateExplorerShellUnelevatedTask）。所有任务状态记录到 backup\。
@author Tencent Hunyuan Hy
@date 2026-11-29 15:53:00
@usage powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win11-scheduled-tasks-optimize.ps1 [-Apply] [-Restore]；不带 -Apply 为 dry-run；-Restore 从最新 CSV 恢复。
@dependencies 需管理员权限（系统任务禁用）；依赖 backup\ 目录。
#>
param([switch]$Apply, [switch]$Restore)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'

$targets = @(
    @{Task='GoogleUpdaterTaskSystem157.0.8089.0{FF806C76-D017-441F-9649-B73473697183}'; Path='\GoogleSystem\GoogleUpdater\'; Reason='Google 更新任务'},
    @{Task='Office Background Push Maintenance'; Path='\Microsoft\Office\'; Reason='Office 后台推送'},
    @{Task='Office Feature Updates C2R Client'; Path='\Microsoft\Office\'; Reason='Office 功能更新'},
    @{Task='Office Feature Updates C2R Client Logon'; Path='\Microsoft\Office\'; Reason='Office 功能更新登录'},
    @{Task='Office Startup Maintenance'; Path='\Microsoft\Office\'; Reason='Office 启动维护'},
    @{Task='RecommendedTroubleshootingScanner'; Path='\Microsoft\Windows\Diagnosis\'; Reason='诊断扫描'},
    @{Task='ProactiveScan'; Path='\Microsoft\Windows\Chkdsk\'; Reason='Chkdsk 主动扫描'},
    @{Task='SyspartRepair'; Path='\Microsoft\Windows\Chkdsk\'; Reason='系统分区修复巡检'},
    @{Task='Data Integrity Check And Scan'; Path='\Microsoft\Windows\Data Integrity Scan\'; Reason='数据完整性检查'},
    @{Task='Data Integrity Scan'; Path='\Microsoft\Windows\Data Integrity Scan\'; Reason='数据完整性扫描'},
    @{Task='Data Integrity Scan for Crash Recovery'; Path='\Microsoft\Windows\Data Integrity Scan\'; Reason='崩溃恢复扫描'},
    @{Task='SilentCleanup'; Path='\Microsoft\Windows\DiskCleanup\'; Reason='磁盘清理'},
    @{Task='LoginCheck'; Path='\Microsoft\Windows\PushToInstall\'; Reason='推送安装'},
    @{Task='UpdateLibrary'; Path='\Microsoft\Windows\Windows Media Sharing\'; Reason='媒体库更新'},
    @{Task='ModelCachingUpdate'; Path='\Microsoft\Windows\WindowsAI\ClickToDo\'; Reason='WindowsAI 模型缓存'},
    @{Task='Work Folders Maintenance Work'; Path='\Microsoft\Windows\Work Folders\'; Reason='工作文件夹维护'},
    @{Task='UsageAndQualityInsights-MaintenanceTask'; Path='\Microsoft\Windows\UsageAndQualityInsights\'; Reason='使用质量遥测'},
    @{Task='BackupNonMaintenance'; Path='\Microsoft\Windows\AppListBackup\'; Reason='应用列表备份'},
    @{Task='BgTaskRegistrationMaintenanceTask'; Path='\Microsoft\Windows\BrokerInfrastructure\'; Reason='后台任务注册维护'},
    @{Task='UpdateUserPictureTask'; Path='\Microsoft\Windows\Shell\'; Reason='用户头像更新'},
    @{Task='UpdateUserPictureTaskContained'; Path='\Microsoft\Windows\Shell\'; Reason='用户头像更新'},
    @{Task='File History (maintenance mode)'; Path='\Microsoft\Windows\FileHistory\'; Reason='文件历史维护'},
    @{Task='PrinterCleanupTask'; Path='\Microsoft\Windows\Printing\'; Reason='打印清理（打印服务已禁）'},
    @{Task='PrintJobCleanupTask'; Path='\Microsoft\Windows\Printing\'; Reason='打印任务清理（打印服务已禁）'},
    @{Task='ScanForUpdates'; Path='\Microsoft\Windows\InstallService\'; Reason='Store 更新扫描'},
    @{Task='ScanForUpdatesAsUser'; Path='\Microsoft\Windows\InstallService\'; Reason='Store 更新扫描'},
    @{Task='Schedule Scan'; Path='\Microsoft\Windows\UpdateOrchestrator\'; Reason='Windows 更新扫描'},
    @{Task='Schedule Scan Static Task'; Path='\Microsoft\Windows\UpdateOrchestrator\'; Reason='Windows 更新扫描'},
    @{Task='StartOobeAppsScan'; Path='\Microsoft\Windows\UpdateOrchestrator\'; Reason='OOBE 应用扫描'},
    @{Task='StartOobeAppsScanAfterUpdate'; Path='\Microsoft\Windows\UpdateOrchestrator\'; Reason='OOBE 应用扫描'},
    @{Task='StartOobeAppsScan_LicenseAccepted'; Path='\Microsoft\Windows\UpdateOrchestrator\'; Reason='OOBE 应用扫描'}
)

if ($Restore) {
    $maps = @(Get-ChildItem "$backupDir\scheduled-tasks-before-*.csv" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending)
    if ($maps.Count -eq 0) { Write-Host "NO_BACKUP" -ForegroundColor Red; exit 1 }
    Import-Csv $maps[0].FullName | ForEach-Object {
        try { Enable-ScheduledTask -TaskName $_.TaskName -TaskPath $_.TaskPath -ErrorAction Stop | Out-Null; Write-Host ("RESTORED {0}" -f $_.TaskName) -ForegroundColor Green } catch { Write-Host ("FAILED {0}" -f $_.TaskName) -ForegroundColor Red }
    }
    exit 0
}

Write-Host "===== SCHEDULED TASKS OPTIMIZE $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan
$before=@()
foreach ($t in $targets) {
    $task = Get-ScheduledTask -TaskName $t.Task -TaskPath $t.Path -ErrorAction SilentlyContinue
    if ($task) {
        Write-Host ("TASK {0,-60} state={1,-8} reason={2}" -f $t.Task, $task.State, $t.Reason)
        $before += [pscustomobject]@{TaskName=$t.Task;TaskPath=$t.Path;State=$task.State}
        if ($Apply) { try { Disable-ScheduledTask -TaskName $t.Task -TaskPath $t.Path -ErrorAction Stop | Out-Null; Write-Host "  -> DISABLED" -ForegroundColor Green } catch { Write-Host ("  -> FAILED: {0}" -f $_.Exception.Message) -ForegroundColor Red } }
    }
}
if ($Apply) {
    $before | Export-Csv "$backupDir\scheduled-tasks-before-$ts.csv" -NoTypeInformation -Encoding UTF8
    Write-Host ("BACKUP: {0}\scheduled-tasks-before-{1}.csv" -f $backupDir, $ts) -ForegroundColor Cyan
}
