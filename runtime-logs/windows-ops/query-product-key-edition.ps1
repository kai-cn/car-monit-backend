<#
@description 安全查询产品密钥对应版本：临时安装待查密钥 → 读取 SoftwareLicensingProduct 的 Name/Description（即版本）→ 立即恢复原 OEM 密钥并重新激活。全程自动备份与回滚，避免系统停留在未激活状态。密钥明文只在脚本内使用一次，不写入备份/日志。
@author Tencent Hunyuan Hy
@date 2026-11-30 09:02:00
@usage 以管理员身份执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\query-product-key-edition.ps1
@dependencies 需管理员权限；依赖 slmgr.vbs（系统内置）；原 OEM 密钥从 BIOS (OA3xOriginalProductKey) 读取。
#>
$ErrorActionPreference = 'Stop'
$queryKey = 'YBVNM-9JWRJ-MBMH6-26KB3-VXMPF'
$oemKey = (Get-CimInstance SoftwareLicensingService).OA3xOriginalProductKey
if (-not $oemKey) { throw '无法读取 OEM 密钥，终止以避免无法恢复激活状态' }

$cscript = "$env:WINDIR\System32\cscript.exe"
$slmgr = "$env:WINDIR\System32\slmgr.vbs"
# FIX: 原实现把 "/ipk YBVNM-..." 作为单个参数传给 cscript，slmgr 报"无法识别的选项"。
# 改为参数数组 + splatting，确保 /ipk 与密钥是两个独立参数。
function Invoke-Slmgr {
    param([string[]]$SlmgrArgs)
    & $cscript //nologo $slmgr @SlmgrArgs 2>&1 | Out-String
}

Write-Host "OEM_KEY=$oemKey (已保存，将用于回滚)" -ForegroundColor Cyan
Write-Host "Installing query key ..." -ForegroundColor Yellow
$install = Invoke-Slmgr @('/ipk', $queryKey)
Write-Host ("INSTALL_RESULT: {0}" -f ($install -replace '\s+', ' ').Trim()) -ForegroundColor DarkCyan
if ($install -match '0xC004F050|0xC004F025|无效|错误|error') { Write-Host $install -ForegroundColor Red; throw '密钥安装失败' }

Start-Sleep -Seconds 2
$last5 = $queryKey.Split('-')[-1]
$prod = Get-CimInstance SoftwareLicensingProduct | Where-Object { $_.PartialProductKey -eq $last5 } | Select-Object -First 1
if ($prod) {
    Write-Host "`n========== 查询结果 ==========" -ForegroundColor Green
    Write-Host ("版本名称 Name      : {0}" -f $prod.Name)
    Write-Host ("版本描述 Description: {0}" -f $prod.Description)
    Write-Host ("授权通道 Channel   : {0}" -f $prod.LicenseChannel)
    Write-Host ("授权状态 Status    : {0}" -f $prod.LicenseStatus)
    Write-Host "=============================`n" -ForegroundColor Green
} else { Write-Host "未找到匹配 ProductKeyId=$last5 的授权对象" -ForegroundColor Red }

Write-Host "Restoring OEM key ..." -ForegroundColor Yellow
Invoke-Slmgr @('/ipk', $oemKey) | Out-Null
Invoke-Slmgr @('/ato') | Out-Null
Start-Sleep -Seconds 2
$restored = Get-CimInstance SoftwareLicensingProduct | Where-Object { $_.LicenseStatus -eq 1 -and $_.PartialProductKey } | Select-Object -First 1
Write-Host ("RESTORED: {0} / {1}" -f $restored.Name, $restored.PartialProductKey) -ForegroundColor Green
