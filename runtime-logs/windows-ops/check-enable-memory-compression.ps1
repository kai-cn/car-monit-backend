<#
@description 检测并启用 Windows 内存压缩（Memory Compression）：读取 Get-MMAgent.MemoryCompression 状态；若为 False 则用 Enable-MMAgent -MemoryCompression 启用。内存压缩可减少对页面文件的写入，在内存紧张时降低磁盘 I/O 与卡顿。同时显示页面文件与提交内存状态。
@author Tencent Hunyuan Hy
@date 2026-12-15 20:17:33
@usage 管理员执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\check-enable-memory-compression.ps1 [-Enable]
       不带 -Enable 仅检测；带 -Enable 启用内存压缩。
@dependencies 需管理员权限；依赖 MMAgent PowerShell 模块（系统内置）。
#>
param([switch]$Enable)

$ErrorActionPreference='Continue'
$id=[Security.Principal.WindowsIdentity]::GetCurrent()
$pr=New-Object Security.Principal.WindowsPrincipal($id)
if(-not $pr.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){Write-Host "ERROR: 需管理员权限" -ForegroundColor Red;exit 1}

$m=Get-MMAgent
Write-Host "===== MEMORY COMPRESSION CHECK =====" -ForegroundColor Cyan
Write-Host ("MemoryCompression = {0}" -f $m.MemoryCompression) -ForegroundColor Yellow
Write-Host ("PageCombining     = {0}" -f $m.PageCombining) -ForegroundColor Yellow
$p=Get-Process 'Memory Compression' -ErrorAction SilentlyContinue
if($p){Write-Host ("Process: PID={0} WS={1}MB" -f $p.Id,[math]::Round($p.WS/1MB,1))}else{Write-Host "Process: NOT RUNNING" -ForegroundColor Red}

if($Enable -and -not $m.MemoryCompression){
  try{Enable-MMAgent -MemoryCompression -ErrorAction Stop;Write-Host "ENABLED MemoryCompression" -ForegroundColor Green}catch{Write-Host "ENABLE_FAILED: $($_.Exception.Message)" -ForegroundColor Red}
}elseif($Enable){Write-Host "ALREADY_ENABLED" -ForegroundColor Green}

if($Enable){
  Write-Host "`nNOTE: 内存压缩启用后，Memory Compression 进程会在首次压缩页面时出现（可能需几分钟或重启）。" -ForegroundColor Yellow
  Write-Host "如需回滚：Disable-MMAgent -MemoryCompression" -ForegroundColor DarkYellow
}
