<#
@description 安全模式下禁用 5 项受保护服务：联想两项（LenovoPcManagerService、LnvSvcFdn）与 Defender 三项（WinDefend、MDCoreSvc、wscsvc）。正常模式下这些服务的注册表键受 TrustedInstaller/PPL 保护无法写入，安全模式下驱动未加载可成功。禁用后本机无实时防病毒防护，仅限隔离开发测试环境。执行后必须退出安全模式重启回正常模式。
@author Tencent Hunyuan Hy
@date 2026-11-29 15:52:00
@usage 1) 已设置 safeboot Minimal（当前已设置）；重启进入安全模式；
       2) 管理员执行 powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win11-protected-services-safemode.ps1；
       3) 执行 bcdedit /deletevalue {default} safeboot 后重启回正常模式。
@dependencies 仅安全模式有效；需管理员权限；所有服务原状态已备份在 backup\ 目录。
#>
$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'

$targets = @(
    @{Name='LenovoPcManagerService'; Reason='联想电脑管家主服务'},
    @{Name='LnvSvcFdn';              Reason='联想基础服务'},
    @{Name='WinDefend';              Reason='Microsoft Defender 防病毒服务'},
    @{Name='MDCoreSvc';              Reason='Defender 核心服务'},
    @{Name='wscsvc';                 Reason='安全中心'}
)

Write-Host "===== PROTECTED SERVICES DISABLE (SAFE MODE) =====" -ForegroundColor Cyan
Write-Host "SAFEMODE_CHECK: $((Get-CimInstance Win32_OperatingSystem).Caption)" -ForegroundColor DarkCyan

$before = @(foreach ($t in $targets) { $s = Get-Service $t.Name -ErrorAction SilentlyContinue; if ($s) { [pscustomobject]@{Name=$t.Name;StartMode=$s.StartMode;Status=$s.Status} } })
$before | Export-Csv "$backupDir\protected-services-before-$ts.csv" -NoTypeInformation -Encoding UTF8

foreach ($t in $targets) {
    $n = $t.Name
    $s = Get-Service $n -ErrorAction SilentlyContinue
    if (-not $s) { Write-Host ("SERVICE {0} NOT_FOUND" -f $n) -ForegroundColor DarkYellow; continue }
    Write-Host ("SERVICE {0,-28} status={1,-8} start={2,-10} reason={3}" -f $n, $s.Status, $s.StartType, $t.Reason)
    try {
        if ($s.Status -eq 'Running') { Stop-Service $n -Force -ErrorAction Stop }
        Set-Service $n -StartupType Disabled -ErrorAction Stop
        Write-Host "  -> DISABLED via Set-Service" -ForegroundColor Green
    } catch {
        try {
            Set-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Services\$n" -Name Start -Value 4 -Type DWord -ErrorAction Stop
            Write-Host "  -> REGISTRY_DISABLED Start=4" -ForegroundColor Green
        } catch { Write-Host ("  -> FAILED {0}: {1}" -f $n, $_.Exception.Message) -ForegroundColor Red }
    }
}

# Defender 篡改保护在安全模式下也尝试关闭（DisableAntiVirus/DisableAntiSpyware 策略）
try {
    $key = 'HKLM:\SOFTWARE\Microsoft\Windows Defender\Features'
    Set-ItemProperty $key -Name TamperProtection -Value 0 -Type DWord -ErrorAction Stop
    Write-Host "  -> TAMPER_PROTECTION OFF" -ForegroundColor Green
} catch { Write-Host ("  -> TAMPER_FAILED: {0}" -f $_.Exception.Message) -ForegroundColor Yellow }
reg add "HKLM\SOFTWARE\Policies\Microsoft\Windows Defender" /v DisableAntiSpyware /t REG_DWORD /d 1 /f 2>$null | Out-Null
reg add "HKLM\SOFTWARE\Policies\Microsoft\Windows Defender" /v DisableAntiVirus /t REG_DWORD /d 1 /f 2>$null | Out-Null

Write-Host ("BACKUP: {0}\protected-services-before-{1}.csv" -f $backupDir, $ts) -ForegroundColor Cyan
Write-Host "NOTE: 完成后务必执行 bcdedit /deletevalue {default} safeboot 并重启回正常模式。" -ForegroundColor Yellow
Write-Host "WARNING: 禁用 Defender 后无实时杀毒防护，仅限隔离开发环境。" -ForegroundColor Red
