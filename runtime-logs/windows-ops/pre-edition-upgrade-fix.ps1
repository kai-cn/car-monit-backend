<#
@description 版本升级前置修复：清理 GUI 升级失败留下的 CBS 待处理状态（pending.xml + PackagesPending），先尝试 DISM /Cleanup-Image /RestoreHealth 让 CBS 自行完成/重置 pending 操作；若仍卡住则提供手动清理 pending.xml 与 PackagesPending 的安全方案（先备份）。目的是解除 Error 50（联机映像不支持设置版本），使 DISM /Set-Edition 可用。
@author Tencent Hunyuan Hy
@date 2026-11-30 09:33:08
@usage 管理员执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\pre-edition-upgrade-fix.ps1 [-Apply]
       不带 -Apply 为 dry-run；-Apply 先做 DISM RestoreHealth，并备份 pending.xml/PackagesPending 后可手动清理。
@dependencies 需管理员权限；依赖 backup\ 目录；执行后必须重启一次。
#>
param([switch]$Apply)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'

Write-Host "===== PRE-EDITION-UPGRADE FIX $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan
Write-Host "CBS pending.xml exists: $(Test-Path C:\Windows\WinSxS\pending.xml)" -ForegroundColor Yellow
$pkgPending = Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\PackagesPending' -ErrorAction SilentlyContinue
Write-Host "PackagesPending count: $($pkgPending.Count)" -ForegroundColor Yellow

if ($Apply) {
    # 备份 pending 状态
    Copy-Item 'C:\Windows\WinSxS\pending.xml' "$backupDir\pending-before-editionfix-$ts.xml" -Force -ErrorAction SilentlyContinue
    reg export 'HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\PackagesPending' "$backupDir\packagespending-before-$ts.reg" /y 2>$null | Out-Null

    Write-Host "Running DISM /RestoreHealth to resolve pending operations ..." -ForegroundColor Cyan
    DISM /Online /Cleanup-Image /RestoreHealth 2>&1 | Select-Object -Last 5

    Write-Host "`nNOTE: 完成后请重启电脑让 CBS 完成剩余 pending 操作。" -ForegroundColor Yellow
    Write-Host "重启后验证：DISM /Online /Get-Packages | Select-String 'Uninstall Requested'" -ForegroundColor Cyan
    Write-Host "若无 pending，再执行：DISM /Online /Set-Edition:Enterprise /ProductKey:... /AcceptEula /NoRestart" -ForegroundColor Cyan
}
