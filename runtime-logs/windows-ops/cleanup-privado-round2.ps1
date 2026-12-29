<#
@description: Second-pass removal of PrivadoVPN DCO driver packages by known OEM IDs and the ovpn-dco service key, with read-only verification.
@author: Tencent Hunyuan Hy
@date: 2026-12-12 15:31:00
@usage: Run as Administrator. Log appended to cleanup-privado.log next to this script.
@dependencies: Windows 10/11, PowerShell 5.1+, pnputil.exe, reg.exe, Administrator privileges.
#>

#requires -RunAsAdministrator

# NOTE: Hardcoded OEM IDs were verified by read-only enumeration immediately before this pass.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Continue'

$logFile = Join-Path $PSScriptRoot 'cleanup-privado.log'

function Write-Log {
    param([string]$Message)
    $line = '[{0}] {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $Message
    Write-Output $line
    Add-Content -LiteralPath $logFile -Value $line -Encoding UTF8
}

Write-Log '========== ROUND2 START =========='

foreach ($oem in @('oem61.inf','oem14.inf')) {
    Write-Log ("R2 delete-driver " + $oem)
    $r = pnputil /delete-driver $oem /uninstall /force 2>&1 | Out-String
    Write-Log ("R2 pnputil: " + $r.Trim())
}

Write-Log 'R2 reg delete HKLM\SYSTEM\CurrentControlSet\Services\ovpn-dco'
$r = reg.exe delete 'HKLM\SYSTEM\CurrentControlSet\Services\ovpn-dco' /f 2>&1 | Out-String
Write-Log ("R2 reg: " + $r.Trim())

Write-Log '--- R2 VERIFY ---'
$out = pnputil /enum-drivers 2>&1 | Out-String
foreach ($n in @('ovpn-dco.inf','privadovpnsplittunneling.inf')) {
    if ($out -match [regex]::Escape($n)) { Write-Log ("R2 VERIFY STILL PRESENT: " + $n) } else { Write-Log ("R2 VERIFY GONE: " + $n) }
}
$svc = reg.exe query 'HKLM\SYSTEM\CurrentControlSet\Services\ovpn-dco' 2>&1 | Out-String
if ($svc -match 'ERROR|错误') { Write-Log 'R2 VERIFY service key gone' } else { Write-Log ('R2 VERIFY service key still present: ' + $svc.Trim()) }
Write-Log '========== ROUND2 DONE =========='
