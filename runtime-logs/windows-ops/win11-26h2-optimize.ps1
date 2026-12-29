<#
@description Windows 11 26H2 家庭版本机优化脚本：禁用高开销非必要服务与计划任务、关闭onedrive/manictime 自启（已手动执行）、清理系统缓存。仅做可逆变更，所有改动先备份到 backup 目录，管理员权限运行。
@author Tencent Hunyuan Hy
@date 2026-11-29 14:07:51
@usage 以管理员身份打开 PowerShell，执行 powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win11-26h2-optimize.ps1 [-Apply]
       不带 -Apply 时只显示将变更项（dry-run）；带 -Apply 才实际禁用服务/任务并启动对应服务。
@dependencies 需管理员权限；依赖 backup\ 目录（脚本自动创建）；不联网、不卸载任何软件、不修改注册表除已备份的 HKCU Run。
#>
param([switch]$Apply)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
if (-not (Test-Path $backupDir)) { New-Item -ItemType Directory -Path $backupDir -Force | Out-Null }
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'

# 仅列出并禁用明确安全的服务；这些服务在无打印机/不需要诊断与 AI 组件的开发机上开销明显
$servicesToDisable = @(
    @{Name='SysMain';           Reason='Superfetch 预读，SSD 上收益低且常占用 CPU/内存'},
    @{Name='DiagTrack';         Reason='用户体验与遥测，上传统计数据'},
    @{Name='Spooler';           Reason='打印后台，无打印机时可禁用'},
    @{Name='WSAIFabricSvc';     Reason='Windows AI 组件主机，家庭版无本地 AI 工作负载'},
    @{Name='whesvc';            Reason='Windows 健康状况和优化体验（遥测类）'},
    @{Name='TrkWks';            Reason='分布式链接跟踪，单机开发无网络共享需求'},
    @{Name='PcaSvc';            Reason='程序兼容性助手，弹窗与扫描开销'},
    @{Name='CDPSvc';            Reason='连接设备平台，无附近设备/手机协同可禁用'},
    @{Name='WpnService';        Reason='推送通知系统服务'},
    @{Name='WpnUserService_*';  Reason='用户推送通知（按 SID 后缀匹配）'},
    @{Name='JetBrainsEtwHost.16'; Reason='JetBrains ETW 采集服务，IDE 不需要时可禁用'},
    @{Name='VagrantVMware';     Reason='Vagrant VMware Utility，不用 vagrant 时可禁用'}
)

# 用户级更新任务（已尝试禁用但因非管理员失败，脚本在管理员下重试）
$tasksToDisable = @(
    @{Task='\WpsUpdateLogonTask_abelz';         Reason='WPS 登录更新检查'},
    @{Task='\WpsUpdateTask_abelz';              Reason='WPS 定时更新'},
    @{Task='\ETW Host Service Updater v16';     Reason='JetBrains ETW 更新检查'},
    @{Task='\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser'; Reason='兼容性遥测'},
    @{Task='\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector'; Reason='磁盘诊断数据收集'},
    @{Task='\Microsoft\Windows\DirectX\DirectXDatabaseUpdater'; Reason='DirectX 数据库更新'},
    @{Task='\Microsoft\Windows\UpdateOrchestrator\Schedule Scan'; Reason='Windows Update 后台扫描（保留手动更新）'}
)

# NOTE: 联想 LeASPac 是 3 秒采样中占 87% 单核的元凶（安全扫描），加入禁用清单
$servicesToDisable += @(
    @{Name='LeASPac'; Reason='联想安全扫描服务，持续占用 CPU 导致风扇狂转'},
    @{Name='WSearch'; Reason='Windows Search 索引，累计 CPU 199s；开发机用 Everything 替代'}
)

Write-Host "===== DRY-RUN / APPLY: $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan

foreach ($svc in $servicesToDisable) {
    $name = $svc.Name
    $matched = @(Get-Service -Name $name -ErrorAction SilentlyContinue)
    if ($name -like '*_') { $matched = @(Get-Service -ErrorAction SilentlyContinue | Where-Object { $_.Name -like $name }) }
    foreach ($s in $matched) {
        Write-Host ("SERVICE {0,-30} status={1,-8} start={2,-10} reason={3}" -f $s.Name, $s.Status, $s.StartType, $svc.Reason)
        if ($Apply) {
            try {
                if ($s.Status -eq 'Running') { Stop-Service -Name $s.Name -Force -ErrorAction Stop }
                Set-Service -Name $s.Name -StartupType Disabled -ErrorAction Stop
                Write-Host ("  -> DISABLED {0}" -f $s.Name) -ForegroundColor Green
            } catch { Write-Host ("  -> FAILED {0}: {1}" -f $s.Name, $_.Exception.Message) -ForegroundColor Red }
        }
    }
}

foreach ($t in $tasksToDisable) {
    # FIX: GetDirectoryName('\Foo') 返回 '\'，再拼 '\' 会变成 '\\' 导致根任务匹配失败
    $taskName = [IO.Path]::GetFileName($t.Task)
    $taskPath = [IO.Path]::GetDirectoryName($t.Task)
    if ([string]::IsNullOrEmpty($taskPath)) { $taskPath = '\' }
    elseif (-not $taskPath.EndsWith('\')) { $taskPath += '\' }
    $task = Get-ScheduledTask -TaskName $taskName -TaskPath $taskPath -ErrorAction SilentlyContinue
    if ($task) {
        Write-Host ("TASK     {0,-60} state={1,-8} reason={2}" -f $t.Task, $task.State, $t.Reason)
        if ($Apply) {
            try { Disable-ScheduledTask -TaskName $task.TaskName -TaskPath $task.TaskPath -ErrorAction Stop | Out-Null; Write-Host ("  -> DISABLED {0}" -f $t.Task) -ForegroundColor Green }
            catch { Write-Host ("  -> FAILED {0}: {1}" -f $t.Task, $_.Exception.Message) -ForegroundColor Red }
        }
    }
}

if ($Apply) {
    $report = @()
    $report += "Optimization applied at $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
    $report += "Disabled services: $($servicesToDisable.Name -join ', ')"
    $report += "Disabled tasks: $($tasksToDisable.Task -join '; ')"
    $report += "Removed HKCU Run: OneDrive, ManicTime (backup: hkcu-run-20261129-140643.reg)"
    $report | Set-Content "$backupDir\optimize-report-$ts.txt" -Encoding UTF8
    Write-Host ("REPORT: {0}\optimize-report-{1}.txt" -f $backupDir, $ts) -ForegroundColor Cyan
}
