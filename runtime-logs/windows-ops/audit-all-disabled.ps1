<#
@description 全面审计所有此前禁用的服务/任务/后台权限是否仍生效，对比预期状态并标出反弹项（如联想管家服务自愈为 Automatic）。覆盖：更新服务、Defender、服务优化清单、联想清单、计划任务、UWP 后台权限、WSL 配置。输出到 backup\audit-*.txt 供追溯。
@author Tencent Hunyuan Hy
@date 2026-11-29 17:05:32
@usage powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\audit-all-disabled.ps1
@dependencies 无需管理员（读取状态）；依赖 backup\ 目录。
#>
$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
$lines = @()
function Add-Line($s) { $script:lines += $s; Write-Host $s }

Add-Line "===== AUDIT $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') ====="
Add-Line "LAST_BOOT=$((Get-CimInstance Win32_OperatingSystem).LastBootUpTime)"

# 1. Windows 更新
Add-Line "`n=== 1. WINDOWS UPDATE (expect Disabled) ==="
foreach ($n in @('UsoSvc','wuauserv','BITS','WaaSMedicSvc')) {
    $s = Get-Service $n -ErrorAction SilentlyContinue
    if ($s) { Add-Line ("{0,-16} status={1,-8} start={2}" -f $n, $s.Status, $s.StartType) }
}

# 2. Defender
Add-Line "`n=== 2. DEFENDER (expect Disabled / protection False) ==="
foreach ($n in @('WinDefend','MDCoreSvc','wscsvc','mpssvc')) {
    $s = Get-Service $n -ErrorAction SilentlyContinue
    if ($s) { Add-Line ("{0,-16} status={1,-8} start={2}" -f $n, $s.Status, $s.StartType) }
}
try {
    $m = Get-MpComputerStatus
    Add-Line ("PROTECTION RealTime={0} AV={1} AS={2} OnAccess={3}" -f $m.RealTimeProtectionEnabled, $m.AntivirusEnabled, $m.AntiSpywareEnabled, $m.OnAccessProtectionEnabled)
} catch { Add-Line "PROTECTION_QUERY_FAILED" }

# 3. 服务优化清单（第二批 16 项）
Add-Line "`n=== 3. SERVICE OPTIMIZE 16 (expect Disabled/Manual) ==="
$svc16 = @('SysMain','DiagTrack','whesvc','DPS','DusmSvc','InventorySvc','SessionSvc','WpnService','WpnUserService_9f509','PcaSvc','Spooler','TrkWks','WSAIFabricSvc','webthreatdefusersvc_9f509','JetBrainsEtwHost.16','CodexSandboxService.OpenAI.Codex')
foreach ($n in $svc16) {
    $s = Get-Service $n -ErrorAction SilentlyContinue
    if ($s) { Add-Line ("{0,-36} status={1,-8} start={2}" -f $n, $s.Status, $s.StartType) }
}

# 4. 联想全家桶
Add-Line "`n=== 4. LENOVO (expect Disabled) ==="
$len = @('LenovoPcManagerService','LenovoServiceAS','LISFService','LITSSVC','ImControllerService','UDCService','LnvSvcFdn','HRWSCCtrl','LenovoFnAndFunctionKeys','LenovoHotkeyService')
foreach ($n in $len) {
    $s = Get-Service $n -ErrorAction SilentlyContinue
    if ($s) { Add-Line ("{0,-30} status={1,-8} start={2}" -f $n, $s.Status, $s.StartType) }
}
$lp = @(Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -match 'Lenovo\\PCManager|LenovoUtilityService|LnvSvcFdn' })
Add-Line ("LENOVO_PROCESS_COUNT={0}" -f $lp.Count)

# 5. 其他改手动的（VMware/VPN）
Add-Line "`n=== 5. MANUAL CONVERTED (expect Manual/Stopped) ==="
foreach ($n in @('VMAuthdService','VMnetDHCP','VMware NAT Service','VMUSBArbService','VagrantVMware','SangforPWEx','VPNService','V5VPN Control Center','PhoneSvc')) {
    $s = Get-Service $n -ErrorAction SilentlyContinue
    if ($s) { Add-Line ("{0,-28} status={1,-8} start={2}" -f $n, $s.Status, $s.StartType) }
}

# 6. 计划任务（抽样关键项）
Add-Line "`n=== 6. SCHEDULED TASKS (expect Disabled) ==="
$taskSamples = @(
    @{N='WpsUpdateTask_abelz';P='\'}, @{N='ETW Host Service Updater v16';P='\'},
    @{N='MicrosoftEdgeUpdateTaskMachineUA';P='\'}, @{N='GoogleUpdaterTaskSystem157.0.8089.0{FF806C76-D017-441F-9649-B73473697183}';P='\GoogleSystem\GoogleUpdater\'},
    @{N='Office Background Push Maintenance';P='\Microsoft\Office\'}, @{N='ProactiveScan';P='\Microsoft\Windows\Chkdsk\'},
    @{N='Schedule Scan';P='\Microsoft\Windows\UpdateOrchestrator\'}, @{N='PerformRemediation';P='\Microsoft\Windows\WaaSMedic\'}
)
foreach ($t in $taskSamples) {
    $task = Get-ScheduledTask -TaskName $t.N -TaskPath $t.P -ErrorAction SilentlyContinue
    if ($task) { Add-Line ("{0,-55} state={1}" -f $t.N, $task.State) } else { Add-Line ("{0,-55} NOT_FOUND" -f $t.N) }
}

# 7. UWP 后台权限
Add-Line "`n=== 7. UWP BACKGROUND ==="
$base = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications'
$total = @(Get-ChildItem $base -ErrorAction SilentlyContinue).Count
$enabled = @(Get-ChildItem $base -ErrorAction SilentlyContinue | Where-Object { (Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue).Disabled -ne 1 }).Count
Add-Line ("TOTAL={0} ENABLED={1} DISABLED={2}" -f $total, $enabled, ($total-$enabled))
foreach ($app in @('Microsoft.Windows.PeopleExperienceHost_cw5n1h2txyewy','Microsoft.YourPhone_8wekyb3d8bbwe','MicrosoftWindows.CrossDevice_cw5n1h2txyewy','Microsoft.BingNews_8wekyb3d8bbwe','Microsoft.ZuneMusic_8wekyb3d8bbwe')) {
    $key = Join-Path $base $app
    $d = if (Test-Path $key) { (Get-ItemProperty $key -ErrorAction SilentlyContinue).Disabled } else { 'NO_KEY' }
    Add-Line ("  {0,-60} Disabled={1}" -f $app, $d)
}

# 8. WSL
Add-Line "`n=== 8. WSL CONFIG ==="
Get-Content "$env:USERPROFILE\.wslconfig" -Encoding UTF8 | Where-Object { $_ -match 'networkingMode|memory=|autoMemoryReclaim|localhostForwarding' } | ForEach-Object { Add-Line ("  " + $_) }

$lines | Set-Content "$backupDir\audit-$(Get-Date -Format 'yyyyMMdd-HHmmss').txt" -Encoding UTF8
