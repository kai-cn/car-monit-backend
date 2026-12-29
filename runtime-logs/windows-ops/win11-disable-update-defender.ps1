<#
@description 禁用 Windows 更新与 Microsoft Defender：先处理 Defender 篡改保护（TamperProtection=4 会阻止直接改服务启动类型），再停止并禁用 UsoSvc/wuauserv/BITS/WaaSMedicSvc 与 WinDefend/MDCoreSvc/wscsvc；保留 mpssvc（防火墙）以维持网络边界。所有原状态已备份到 backup\ 目录，可用 -Restore 恢复。注意：禁用杀毒后本机无实时防护，仅用于隔离的开发测试环境。
@author Tencent Hunyuan Hy
@date 2026-11-29 14:42:52
@usage 管理员执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win11-disable-update-defender.ps1 [-Apply] [-Restore]
       不带参数为 dry-run；-Apply 实际禁用；-Restore 用备份恢复。
@dependencies 需管理员权限；依赖 backup\update-defender-services-before.csv 与 defender-features-before.reg；禁用后不会自动打补丁，需手动管理。
#>
param([switch]$Apply, [switch]$Restore)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'

if ($Restore) {
    Write-Host "===== RESTORE UPDATE/DEFENDER =====" -ForegroundColor Cyan
    $csv = "$backupDir\update-defender-services-before.csv"
    if (Test-Path $csv) {
        Import-Csv $csv | ForEach-Object {
            try { Set-Service -Name $_.Name -StartupType $_.StartMode -ErrorAction Stop; Write-Host ("  RESTORED {0} -> {1}" -f $_.Name, $_.StartMode) -ForegroundColor Green }
            catch { Write-Host ("  FAILED {0}: {1}" -f $_.Name, $_.Exception.Message) -ForegroundColor Red }
        }
    }
    reg import "$backupDir\defender-features-before.reg" 2>$null
    reg import "$backupDir\windefend-service-before.reg" 2>$null
    reg import "$backupDir\usosvc-service-before.reg" 2>$null
    Write-Host "  -> REGISTRY RESTORED" -ForegroundColor Green
    Write-Host "NOTE: 恢复后需重启，篡改保护与服务状态才完全生效。" -ForegroundColor Yellow
    exit 0
}

$targets = @(
    @{Name='UsoSvc';       Reason='Windows 更新编排器'},
    @{Name='wuauserv';     Reason='Windows 更新服务'},
    @{Name='BITS';         Reason='后台智能传输（更新下载通道）'},
    @{Name='WaaSMedicSvc'; Reason='更新修复服务（会自动恢复被禁的更新组件）'},
    @{Name='WinDefend';    Reason='Defender 防病毒实时防护'},
    @{Name='MDCoreSvc';    Reason='Defender 核心服务'},
    @{Name='wscsvc';       Reason='安全中心（禁用后不再弹安全告警）'}
)

Write-Host "===== DISABLE UPDATE/DEFENDER $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan
Write-Host "WILL_KEEP mpssvc (Windows Defender Firewall) - 网络边界必需，与杀毒无关" -ForegroundColor Yellow

# NOTE: TamperProtection=4 时禁用 WinDefend 会被系统自动还原，必须先改为 0
$tp = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Defender\Features' -ErrorAction SilentlyContinue).TamperProtection
Write-Host ("TAMPER_PROTECTION current={0} (4=开启,0=关闭)" -f $tp)
if ($Apply -and $tp -eq 4) {
    try {
        Set-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Defender\Features' -Name TamperProtection -Value 0 -Type DWord -ErrorAction Stop
        Write-Host "  -> TAMPER_PROTECTION DISABLED" -ForegroundColor Green
    } catch { Write-Host ("  -> TAMPER_FAILED: {0}" -f $_.Exception.Message) -ForegroundColor Red }
}

foreach ($t in $targets) {
    $s = Get-Service -Name $t.Name -ErrorAction SilentlyContinue
    if (-not $s) { Write-Host ("SERVICE {0} NOT_FOUND" -f $t.Name) -ForegroundColor DarkYellow; continue }
    Write-Host ("SERVICE {0,-16} status={1,-8} start={2,-10} reason={3}" -f $s.Name, $s.Status, $s.StartType, $t.Reason)
    if ($Apply) {
        try {
            $s | Stop-Service -Force -ErrorAction Stop
            Set-Service -Name $s.Name -StartupType Disabled -ErrorAction Stop
            Write-Host ("  -> DISABLED {0}" -f $s.Name) -ForegroundColor Green
        } catch { Write-Host ("  -> FAILED {0}: {1}" -f $s.Name, $_.Exception.Message) -ForegroundColor Red }
    }
}

if ($Apply) {
    # 同步禁用更新相关计划任务，防止通过计划任务重新拉起
    $tasks = @('\Microsoft\Windows\UpdateOrchestrator\Schedule Scan','\Microsoft\Windows\UpdateOrchestrator\UpdateAssistant','\Microsoft\Windows\WaaSMedic\PerformRemediation','\Microsoft\Windows\WindowsUpdate\Scheduled Start')
    foreach ($tp2 in $tasks) {
        $task = Get-ScheduledTask -TaskName ([IO.Path]::GetFileName($tp2)) -TaskPath ([IO.Path]::GetDirectoryName($tp2) + '\') -ErrorAction SilentlyContinue
        if ($task) {
            try { Disable-ScheduledTask -TaskName $task.TaskName -TaskPath $task.TaskPath -ErrorAction Stop | Out-Null; Write-Host ("  -> TASK_DISABLED {0}" -f $tp2) -ForegroundColor Green }
            catch { Write-Host ("  -> TASK_FAILED {0}: {1}" -f $tp2, $_.Exception.Message) -ForegroundColor Red }
        }
    }
    Write-Host "NOTE: 禁用后本机无实时杀毒防护，请勿访问不可信站点/文件。" -ForegroundColor Yellow
}
