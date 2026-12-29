<#
@description 恢复按流量计费与网络流量监控所需服务：DusmSvc（数据使用量/按流量计费核心）、NlaSvc（网络位置感知），保持 npcap 抓包驱动不变。此前为省资源禁用/停止导致按流量计费连接不可用。执行后验证所有网络监控组件状态。
@author Tencent Hunyuan Hy
@date 2026-12-12 18:00:00
@usage 管理员执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\restore-network-services.ps1 -Apply
       不带 -Apply 为 dry-run。
@dependencies 需管理员权限；不修改 Windows 更新组策略与其他已禁用的非必要服务。
#>
param([switch]$Apply)

$ErrorActionPreference='Continue'
Write-Host ("===== NETWORK SERVICES RESTORE {0} =====" -f $(if($Apply){'APPLY'}else{'DRY-RUN'})) -ForegroundColor Cyan
$targets=@(
  @{N='DusmSvc';R='数据使用量/按流量计费核心服务'},
  @{N='NlaSvc';R='网络位置感知，识别按流量计费网络'}
)
foreach($t in $targets){
  $s=Get-Service $t.N -ErrorAction SilentlyContinue
  if($s){
    Write-Host ("{0,-12} current={1}/{2}  {3}" -f $t.N,$s.Status,$s.StartType,$t.R)
    if($Apply){
      try{
        Set-Service $t.N -StartupType Automatic -ErrorAction Stop
        Start-Service $t.N -ErrorAction Stop
        Write-Host "  -> RESTORED (Automatic/Running)" -ForegroundColor Green
      }catch{Write-Host "  -> FAILED: $($_.Exception.Message)" -ForegroundColor Red}
    }
  }
}
if($Apply){
  Write-Host "`n=== VERIFY ===" -ForegroundColor Cyan
  Get-Service DusmSvc,NlaSvc,Wcmsvc,iphlpsvc,Dnscache,Dhcp,npcap,BITS -ErrorAction SilentlyContinue | Select-Object Name,DisplayName,Status,StartType | Format-Table -AutoSize
}
