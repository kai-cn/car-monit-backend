<#
@description: Stop the protected Proton VPN client, back up GlobalSettings.json, set WireGuardConnectionTimeout from 15s to 30s, and relaunch the client.
@author: Tencent Hunyuan Hy
@date: 2026-12-12 15:36:00
@usage: Run as Administrator (enforced by #requires). Log written to set-proton-wg-timeout.log beside this script.
@dependencies: Windows 10/11, PowerShell 5.1+, Administrator privileges, Proton VPN 5.1.10.
#>

#requires -RunAsAdministrator

# NOTE: The client process is protected from non-elevated Stop-Process; elevation is mandatory.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Continue'

$settings = 'C:\Users\abelz\AppData\Local\Proton\Proton VPN\Storage\GlobalSettings.json'
$clientExe = 'C:\Program Files\Proton\VPN\v5.1.10\ProtonVPN.Client.exe'
$logFile = 'D:\work\runtime-logs\set-proton-wg-timeout.log'

function Write-Log {
    param([string]$Message)
    $line = '[{0}] {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $Message
    Write-Output $line
    Add-Content -LiteralPath $logFile -Value $line -Encoding UTF8
}

Write-Log '========== SET WG TIMEOUT START =========='

# Stop every client-owned process so the in-memory 15s cache cannot overwrite the file on exit.
$procs = Get-Process -Name 'ProtonVPN.Client','ProtonVPN.NrptWatchdog' -ErrorAction SilentlyContinue
foreach ($proc in $procs) {
    Write-Log ("STOP {0} PID={1}" -f $proc.ProcessName, $proc.Id)
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
}
Start-Sleep -Seconds 3

# Backup with correct -Destination parameter (the earlier inline attempt used -LiteralPath twice).
if (Test-Path -LiteralPath $settings) {
    Copy-Item -LiteralPath $settings -Destination ($settings + '.bak') -Force
    Write-Log ("BACKUP_EXISTS=" + (Test-Path -LiteralPath ($settings + '.bak')))
}

$raw = [IO.File]::ReadAllText($settings, [Text.Encoding]::UTF8)
$old = '"WireGuardConnectionTimeout": "\"00:00:15\""'
$new = '"WireGuardConnectionTimeout": "\"00:00:30\""'
if ($raw.Contains($old)) {
    $raw = $raw.Replace($old, $new)
    [IO.File]::WriteAllText($settings, $raw, (New-Object Text.UTF8Encoding $false))
    Write-Log 'REPLACED 15s -> 30s'
} else {
    Write-Log 'TARGET_15s_NOT_FOUND (already 30s or unexpected format)'
}

$parsed = [IO.File]::ReadAllText($settings, [Text.Encoding]::UTF8) | ConvertFrom-Json
Write-Log ("FINAL_VALUE=" + $parsed.WireGuardConnectionTimeout)

Start-Process -FilePath $clientExe
Write-Log 'CLIENT_RELAUNCHED'
Write-Log '========== SET WG TIMEOUT DONE =========='
