<#
@description: Completely remove PrivadoVPN leftovers (OpenVPN DCO kernel driver, virtual adapter, services, split-tunnel driver, config dir) that block Proton VPN, then restart Proton VPN client.
@author: Tencent Hunyuan Hy
@date: 2026-12-12 15:27:04
@usage: Run as Administrator (enforced by #requires). Log written to cleanup-privado.log beside this script.
@dependencies: Windows 10/11, PowerShell 5.1+, pnputil.exe, Administrator privileges.
#>

#requires -RunAsAdministrator

# NOTE: Strict mode catches typos; every external query is guarded because PnP/driver enumeration can be empty.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Continue'

$logFile = Join-Path $PSScriptRoot 'cleanup-privado.log'
$protonClient = 'C:\Program Files\Proton\VPN\v5.1.10\ProtonVPN.Client.exe'

function Write-Log {
    param([string]$Message)
    $line = '[{0}] {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $Message
    Write-Output $line
    Add-Content -LiteralPath $logFile -Value $line -Encoding UTF8
}

function Get-OemInfByOriginalName {
    param([string]$OriginalName)
    $out = pnputil /enum-drivers 2>&1 | Out-String
    foreach ($block in ($out -split '(?=Published Name:)')) {
        if ($block -match ('Original Name:\s*' + [regex]::Escape($OriginalName))) {
            return [regex]::Match($block, 'Published Name:\s*(\S+)').Groups[1].Value
        }
    }
    return ''
}

Write-Log '========== START PrivadoVPN cleanup =========='

# Stop Proton VPN UI processes so driver files are not locked. The background service stays untouched.
$clientProcs = Get-Process -Name 'ProtonVPN.Client','ProtonVPN.NrptWatchdog' -ErrorAction SilentlyContinue
foreach ($proc in $clientProcs) {
    Write-Log ("STOP process {0} PID={1}" -f $proc.ProcessName, $proc.Id)
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
}
Start-Sleep -Seconds 2

# STEP 1: remove the DCO virtual adapter instance (direct carrier of the conflict).
$dcoDevice = Get-PnpDevice -InstanceId 'ROOT\NET\0008' -ErrorAction SilentlyContinue
if ($dcoDevice) {
    Write-Log 'STEP1 remove adapter ROOT\NET\0008'
    $r = pnputil /remove-device 'ROOT\NET\0008' 2>&1 | Out-String
    Write-Log ("STEP1 pnputil: " + $r.Trim())
    if (Get-PnpDevice -InstanceId 'ROOT\NET\0008' -ErrorAction SilentlyContinue) {
        try {
            Remove-PnpDevice -InstanceId 'ROOT\NET\0008' -Confirm:$false -ErrorAction Stop
            Write-Log 'STEP1 fallback Remove-PnpDevice OK'
        } catch {
            Write-Log ("STEP1 fallback FAILED: " + $_.Exception.Message)
        }
    }
} else {
    Write-Log 'STEP1 adapter ROOT\NET\0008 not present, skip'
}

# STEP 2: delete ovpn-dco.inf driver package (root cause of Proton VPN block).
$oemDco = Get-OemInfByOriginalName -OriginalName 'ovpn-dco.inf'
if ($oemDco) {
    Write-Log ("STEP2 delete driver package {0} (ovpn-dco.inf)" -f $oemDco)
    $r = pnputil /delete-driver $oemDco /uninstall /force 2>&1 | Out-String
    Write-Log ("STEP2 pnputil: " + $r.Trim())
} else {
    Write-Log 'STEP2 ovpn-dco.inf not found in driver store, skip'
}

# STEP 3: delete PrivadoVPN split-tunnel driver package.
$oemSplit = Get-OemInfByOriginalName -OriginalName 'privadovpnsplittunneling.inf'
if ($oemSplit) {
    Write-Log ("STEP3 delete driver package {0} (privadovpnsplittunneling.inf)" -f $oemSplit)
    $r = pnputil /delete-driver $oemSplit /uninstall /force 2>&1 | Out-String
    Write-Log ("STEP3 pnputil: " + $r.Trim())
} else {
    Write-Log 'STEP3 privadovpnsplittunneling.inf not found, skip'
}

# STEP 4: remove ovpn-dco service registry key.
$svcKey = 'HKLM:\SYSTEM\CurrentControlSet\Services\ovpn-dco'
if (Test-Path $svcKey) {
    Write-Log 'STEP4 remove service key HKLM\...\Services\ovpn-dco'
    Remove-Item -LiteralPath $svcKey -Recurse -Force -ErrorAction SilentlyContinue
    Write-Log ("STEP4 key still exists = " + (Test-Path $svcKey))
} else {
    Write-Log 'STEP4 service key not present, skip'
}

# STEP 5: remove leftover PrivadoVPN software/user registry keys.
foreach ($key in @('HKLM:\SOFTWARE\PrivadoVPN','HKLM:\SOFTWARE\WOW6432Node\PrivadoVPN','HKCU:\SOFTWARE\PrivadoVPN')) {
    if (Test-Path $key) {
        Write-Log ("STEP5 remove reg key " + $key)
        Remove-Item -LiteralPath $key -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# STEP 6: remove leftover config dir and driver binary.
if (Test-Path 'C:\ProgramData\PrivadoVPN') {
    Write-Log 'STEP6 remove C:\ProgramData\PrivadoVPN'
    Remove-Item -LiteralPath 'C:\ProgramData\PrivadoVPN' -Recurse -Force -ErrorAction SilentlyContinue
    Write-Log ("STEP6 dir still exists = " + (Test-Path 'C:\ProgramData\PrivadoVPN'))
}
$sysFile = 'C:\Windows\System32\drivers\ovpn-dco.sys'
if (Test-Path $sysFile) {
    Write-Log 'STEP6 remove C:\Windows\System32\drivers\ovpn-dco.sys'
    Remove-Item -LiteralPath $sysFile -Force -ErrorAction SilentlyContinue
    Write-Log ("STEP6 sys still exists = " + (Test-Path $sysFile))
}

# STEP 7: read-only verification.
Write-Log '--- VERIFY ---'
$stillDriver = pnputil /enum-drivers 2>&1 | Out-String
foreach ($name in @('ovpn-dco.inf','privadovpnsplittunneling.inf')) {
    if ($stillDriver -match $name) { Write-Log ("VERIFY STILL PRESENT: " + $name) } else { Write-Log ("VERIFY GONE: " + $name) }
}
$stillDevice = Get-PnpDevice -ErrorAction SilentlyContinue | Where-Object { $_.HardwareID -contains 'ovpn-dco' -or $_.FriendlyName -match 'PrivadoVPN \(OpenVPN DCO\)' }
if ($stillDevice) {
    foreach ($d in $stillDevice) { Write-Log ("VERIFY STILL DEVICE: " + $d.FriendlyName + " / " + $d.InstanceId) }
} else {
    Write-Log 'VERIFY no DCO adapter left'
}

# STEP 8: relaunch Proton VPN client so its detection reloads.
if (Test-Path $protonClient) {
    Write-Log 'STEP8 relaunch Proton VPN client'
    Start-Process -FilePath $protonClient -ErrorAction SilentlyContinue
} else {
    Write-Log ("STEP8 client exe not found: " + $protonClient)
}

Write-Log '========== DONE - reboot recommended before connecting =========='
