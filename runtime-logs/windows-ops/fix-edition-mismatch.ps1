<#
@description 修复 EditionID 与授权状态不一致：GUI 升级失败后 EditionID 被改为 Enterprise 但 ProductName/授权仍是家庭中文版（CoreCountrySpecific），导致 0x80070490。先用 DISM /Set-Edition 把 EditionID 回退到 CoreCountrySpecific 恢复一致性；若 DISM 失败则用注册表手工回退（先备份）。回退后用 slmgr 确认家庭版激活正常。
@author Tencent Hunyuan Hy
@date 2026-11-30 09:14:11
@usage 管理员执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\fix-edition-mismatch.ps1 [-Apply]
       不带 -Apply 为 dry-run；-Apply 实际修复。
@dependencies 需管理员权限；OEM 密钥 3KTH9-NFFYC-XF4JV-W7RF3-2WGF9（从 BIOS 读取）；依赖 backup\ 目录。
#>
param([switch]$Apply)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'
$key = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$cur = Get-ItemProperty $key
Write-Host ("CURRENT: ProductName={0} EditionID={1}" -f $cur.ProductName, $cur.EditionID) -ForegroundColor Cyan

if ($cur.EditionID -ne 'Enterprise' -or $cur.ProductName -notmatch 'Home China') {
    Write-Host "状态似乎已一致，无需回退；如仍报错请提供最新截图" -ForegroundColor Yellow
    exit 0
}

Write-Host "WILL_SET EditionID -> CoreCountrySpecific (与家庭版 OEM 授权一致)" -ForegroundColor Yellow
if ($Apply) {
    reg export 'HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion' "$backupDir\currentversion-before-editionfix-$ts.reg" /y | Out-Null
    # 优先用 DISM 正规回退（不重启即可生效）
    $oem = (Get-CimInstance SoftwareLicensingService).OA3xOriginalProductKey
    $out = DISM /Online /Set-Edition:CoreCountrySpecific /ProductKey:$oem /AcceptEula /NoRestart 2>&1 | Out-String
    Write-Host ("DISM_RESULT: {0}" -f ($out -split "`n" | Select-Object -Last 6) -join ' ') -ForegroundColor DarkCyan
    Start-Sleep 3
    $after = Get-ItemProperty $key
    if ($after.EditionID -ne 'CoreCountrySpecific') {
        Write-Host "DISM 未成功，改用注册表直接回退 EditionID" -ForegroundColor Yellow
        Set-ItemProperty $key -Name EditionID -Value 'CoreCountrySpecific' -ErrorAction SilentlyContinue
        Set-ItemProperty $key -Name ProductName -Value 'Windows 10 Home China' -ErrorAction SilentlyContinue
    }
    # 确认激活
    cscript //nologo C:\Windows\System32\slmgr.vbs /ipk $oem 2>&1 | Out-Null
    cscript //nologo C:\Windows\System32\slmgr.vbs /ato 2>&1 | Out-Null
    Start-Sleep 2
    $final = Get-ItemProperty $key
    Write-Host ("FINAL: ProductName={0} EditionID={1}" -f $final.ProductName, $final.EditionID) -ForegroundColor Green
    Get-CimInstance SoftwareLicensingProduct | Where-Object {$_.PartialProductKey} | Select-Object Name,LicenseStatus | Format-Table -AutoSize
    Write-Host "NOTE: 若 EditionID 已回退但系统仍显示异常，重启一次即可。" -ForegroundColor Yellow
}
