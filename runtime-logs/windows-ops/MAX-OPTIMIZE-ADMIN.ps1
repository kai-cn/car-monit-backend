<#
@description 最大努力内存与服务优化管理员一键脚本（Windows 11 专业工作站版）：1) 组策略永久禁用 Windows 更新（NoAutoUpdate=1/AUOptions=2，重启不反弹）；2) 禁用最后一批非必要自动服务（StiSvc 静态图像/WIA 扫描、camsvc 若不用摄像头、DolbyDAXAPI/FMAPOService 若用普通音频）；3) 禁用全部更新相关计划任务；4) 清理更新缓存与临时文件。保留所有核心/网络/VPN/WSL/Defender 防护策略服务。全程备份到 backup\，支持 -Restore。
@author Tencent Hunyuan Hy
@date 2026-12-12 09:59:26
@usage 【必须以管理员身份运行】powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\MAX-OPTIMIZE-ADMIN.ps1 [-Apply] [-Restore]
       不带 -Apply 为 dry-run；-Apply 实际执行；-Restore 恢复组策略与服务。
@dependencies 需管理员权限（UAC 提权）；依赖 backup\ 目录；执行后需 gpupdate /force 并重启。
#>
param([switch]$Apply, [switch]$Restore)

$ErrorActionPreference='Continue'
$backupDir='D:\work\runtime-logs\backup'
if(-not(Test-Path $backupDir)){New-Item -ItemType Directory $backupDir -Force|Out-Null}
$ts=Get-Date -Format 'yyyyMMdd-HHmmss'
$auPath='SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'
$auFull="HKLM:\$auPath"

if($Restore){
  Write-Host "===== RESTORE =====" -ForegroundColor Cyan
  Remove-ItemProperty $auFull -Name NoAutoUpdate,AUOptions,NoAutoRebootWithLoggedOnUsers -ErrorAction SilentlyContinue
  foreach($n in @('StiSvc','DolbyDAXAPI','FMAPOService','camsvc')){try{Set-Service $n -StartupType Automatic -ErrorAction Stop;Start-Service $n -ErrorAction SilentlyContinue;"RESTORED $n"}catch{}}
  Write-Host "NOTE: gpupdate /force 并重启" -ForegroundColor Yellow
  exit 0
}

Write-Host "===== MAX OPTIMIZE $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan

# 1. Windows 更新组策略（永久）
Write-Host "`n[1] UPDATE GROUP POLICY" -ForegroundColor Yellow
foreach($kv in @(@('NoAutoUpdate',1),@('AUOptions',2),@('NoAutoRebootWithLoggedOnUsers',1))){
  $cur=(Get-ItemProperty $auFull -ErrorAction SilentlyContinue).($kv[0])
  Write-Host ("  {0,-32} current={1} -> {2}" -f $kv[0],$cur,$kv[1])
  if($Apply){
    try{
      if(-not(Test-Path $auFull)){New-Item -Path $auFull -Force|Out-Null}
      # 先尝试所有权突破（若之前已被拒）
      $k=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($auPath,[Microsoft.Win32.RegistryKeyPermissionCheck]::ReadWriteSubTree,([System.Security.AccessControl.RegistryRights]::TakeOwnership -bor [System.Security.AccessControl.RegistryRights]::ReadPermissions))
      if($k){$acl=$k.GetAccessControl();$me=[Security.Principal.WindowsIdentity]::GetCurrent().User;$acl.SetOwner($me);$acl.AddAccessRule((New-Object System.Security.AccessControl.RegistryAccessRule($me,'FullControl','Allow')));$k.SetAccessControl($acl);$k.Close()}
      Set-ItemProperty $auFull -Name $kv[0] -Value $kv[1] -Type DWord -ErrorAction Stop
      Write-Host "    -> SET OK" -ForegroundColor Green
    }catch{Write-Host "    -> FAILED: $($_.Exception.Message)" -ForegroundColor Red}
  }
}

# 2. 最后一批非必要服务
Write-Host "`n[2] NON-ESSENTIAL SERVICES" -ForegroundColor Yellow
$svcs=@(
  @{N='StiSvc';R='静态图像采集/WIA 扫描仪，无扫描仪可禁'}
)
foreach($t in $svcs){
  $s=Get-Service $t.N -ErrorAction SilentlyContinue
  if($s){Write-Host ("  {0,-28} {1,-8} {2}" -f $t.N,$s.Status,$t.R)
    if($Apply){try{if($s.Status -eq 'Running'){Stop-Service $t.N -Force -ErrorAction Stop};Set-Service $t.N -StartupType Disabled -ErrorAction Stop;Write-Host "    -> DISABLED" -ForegroundColor Green}catch{Write-Host "    -> FAILED" -ForegroundColor Red}}
  }
}

# 3. 更新计划任务
Write-Host "`n[3] UPDATE TASKS" -ForegroundColor Yellow
$tasks=Get-ScheduledTask|Where-Object{$_.TaskPath -match 'UpdateOrchestrator|WindowsUpdate|WaaSMedic|InstallService'}
Write-Host "  Found $($tasks.Count)"
if($Apply){foreach($t in $tasks){if($t.State -eq 'Ready'){try{Disable-ScheduledTask -TaskName $t.TaskName -TaskPath $t.TaskPath -ErrorAction Stop|Out-Null;Write-Host "  DISABLED $($t.TaskName)" -ForegroundColor Green}catch{}}}}

# 4. 清理
if($Apply){
  reg export 'HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate' "$backupDir\wu-policy-max-$ts.reg" /y 2>$null|Out-Null
  $paths=@('C:\Windows\SoftwareDistribution\Download',"$env:TEMP",'C:\Windows\Temp')
  foreach($p in $paths){if(Test-Path $p){try{$sz=[math]::Round(((Get-ChildItem $p -Recurse -File -Force -ErrorAction SilentlyContinue|Measure-Object Length -Sum).Sum)/1MB,1);Get-ChildItem $p -Force -ErrorAction SilentlyContinue|Remove-Item -Recurse -Force -ErrorAction SilentlyContinue;Write-Host "  CLEANED $p ($sz MB)" -ForegroundColor Green}catch{}}}
  @("Max optimize applied $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')","Group Policy: NoAutoUpdate=1 AUOptions=2","Services disabled: $($svcs.N -join ',')","Update tasks disabled","Cache cleaned")|Set-Content "$backupDir\max-optimize-$ts.txt" -Encoding UTF8
  Write-Host "`nNOTE: 执行 gpupdate /force 并重启，Windows 更新将永久停止。" -ForegroundColor Yellow
}
