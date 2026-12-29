<#
@description Windows 11 26H2 后台服务深度优化（不改电源计划/CPU 频率）：按白名单思维禁用明确非开发必需的服务，覆盖上一版遗漏的联想全家桶、遥测、搜索索引、推送通知、打印、AI 组件与软件更新服务；保留 WSL/Docker/网络/VPN/VMware/Defender/核心 Windows 服务。所有变更可通过 backup\ 中的服务清单与还原脚本回滚。
@author Tencent Hunyuan Hy
@date 2026-11-29 14:36:24
@usage 以管理员身份执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win11-service-optimize.ps1 [-Apply] [-Restore]
       -Apply 禁用服务；-Restore 按原启动类型恢复；不带参数为 dry-run。
@dependencies 需管理员权限；依赖 backup\services-auto-20261129.txt（89 项自动服务基线）与 backup\ 目录；不修改电源计划、CPU 频率、网络/VPN/虚拟化服务。
#>
param([switch]$Apply, [switch]$Restore)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'

# 禁用清单：按"开发机不需要"逐项确认，排除所有网络/VPN/虚拟化/Defender/WSL 服务
$disable = @(
    @{Name='SysMain';      Reason='Superfetch 预读，SSD 上收益低且持续占 CPU/内存'},
    @{Name='DiagTrack';    Reason='用户体验与遥测，上报使用数据'},
    @{Name='whesvc';       Reason='Windows 健康状况和优化体验（遥测）'},
    @{Name='WSAIFabricSvc';Reason='Windows AI 组件主机，家庭版无本地 AI 工作负载'},
    @{Name='PcaSvc';       Reason='程序兼容性助手，扫描与弹窗开销'},
    @{Name='Spooler';      Reason='打印后台，无打印机'},
    @{Name='TrkWks';       Reason='分布式链接跟踪，单机开发无网络共享'},
            @{Name='WpnService';   Reason='Windows 推送通知'},
    @{Name='WpnUserService_*'; Reason='用户推送通知（按 SID 匹配）'},
    @{Name='WSearch';      Reason='搜索索引，累计 CPU 199s；开发机用 Everything 替代'},
    @{Name='DPS';          Reason='诊断策略服务'},
    @{Name='DusmSvc';      Reason='数据使用量统计'},
    @{Name='InventorySvc'; Reason='清单和兼容性评估遥测'},
    @{Name='BITS';         Reason='后台智能传输（仅系统更新使用；保留更新可去掉此项）'},
    @{Name='ShellHWDetection'; Reason='外壳硬件检测（自动播放/插入设备提示）'},
    @{Name='JetBrainsEtwHost.16'; Reason='JetBrains ETW 采集，IDE 运行不需要'},
    @{Name='CodexSandboxService.OpenAI.Codex'; Reason='ChatGPT Codex 沙箱服务（不用 Codex 时可禁用）'},
    @{Name='MozillaMaintenance'; Reason='Firefox 维护服务（未装 Firefox）'},
    @{Name='LISFService';  Reason='联想 Internet 软件框架'},
        @{Name='LenovoServiceAS'; Reason='联想应用商店服务'},
    @{Name='ImControllerService'; Reason='联想 System Interface Foundation（系统托盘常驻）'},
    @{Name='UDCService';   Reason='联想通用设备客户端服务'},
    @{Name='LITSSVC';      Reason='联想 Notebook ITS 服务'},
    @{Name='VagrantVMware';Reason='Vagrant VMware Utility（不用 vagrant 时）'},
    @{Name='SessionSvc';   Reason='会话检测服务（联想/驱动相关，非必需）'}
)

# 明确保留，防止误禁
$keep = @('WSLService','WinDefend','MDCoreSvc','mpssvc','wscsvc','BFE','Dnscache','Dhcp','Wcmsvc','WlanSvc','RasMan','IKEEXT','iphlpsvc','LanmanServer','LanmanWorkstation','RpcSs','RpcEptMapper','EventLog','EventSystem','Power','SamSs','Schedule','ProfSvc','UserManager','CryptSvc','StateRepository','AppXSvc','BrokerInfrastructure','CoreMessagingRegistrar','StorSvc','FontCache','Themes','Audiosrv','AudioEndpointBuilder','RtkAudioUniversalService','AMD Crash Defender Service','AMD External Events Utility','LenovoFnAndFunctionKeys','LenovoHotkeyService','VMAuthdService','VMnetDHCP','VMware NAT Service','VMUSBArbService','SangforPWEx','V5VPN Control Center','VPNService','UsoSvc')

if ($Restore) {
    $maps = @(Get-ChildItem "$backupDir\service-original-starttype-*.csv" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending)
    if ($maps.Count -eq 0) { Write-Host "RESTORE_MAP_MISSING in $backupDir" -ForegroundColor Red; exit 1 }
    $map = $maps[0].FullName
    Write-Host "===== RESTORE FROM $map =====" -ForegroundColor Cyan
    Import-Csv $map | ForEach-Object {
        try { Set-Service -Name $_.Name -StartupType $_.OriginalStartType -ErrorAction Stop; Write-Host ("  RESTORED {0} -> {1}" -f $_.Name, $_.OriginalStartType) -ForegroundColor Green }
        catch { Write-Host ("  FAILED {0}: {1}" -f $_.Name, $_.Exception.Message) -ForegroundColor Red }
    }
    exit 0
}

Write-Host "===== SERVICE OPTIMIZE $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan
$changed = @()
foreach ($item in $disable) {
    $pattern = $item.Name
    $found = @(Get-Service -Name $pattern -ErrorAction SilentlyContinue)
    if ($pattern -like '*_') { $found = @(Get-Service -ErrorAction SilentlyContinue | Where-Object { $_.Name -like $pattern }) }
    foreach ($s in $found) {
        if ($keep -contains $s.Name) { Write-Host ("SKIP_KEEP {0}" -f $s.Name) -ForegroundColor Yellow; continue }
        Write-Host ("SERVICE {0,-32} status={1,-8} start={2,-10} reason={3}" -f $s.Name, $s.Status, $s.StartType, $item.Reason)
        $changed += [pscustomobject]@{Name=$s.Name; OriginalStartType=$s.StartType}
        if ($Apply) {
            try {
                if ($s.Status -eq 'Running') { Stop-Service -Name $s.Name -Force -ErrorAction Stop }
                Set-Service -Name $s.Name -StartupType Disabled -ErrorAction Stop
                Write-Host ("  -> DISABLED {0}" -f $s.Name) -ForegroundColor Green
            } catch { Write-Host ("  -> FAILED {0}: {1}" -f $s.Name, $_.Exception.Message) -ForegroundColor Red }
        }
    }
}
if ($Apply) {
    $changed | Export-Csv "$backupDir\service-original-starttype-$ts.csv" -NoTypeInformation -Encoding UTF8
    Write-Host ("RECOVERY_MAP: {0}\service-original-starttype-{1}.csv" -f $backupDir, $ts) -ForegroundColor Cyan
    Write-Host "NOTE: 服务禁用在重启后完全释放内存；如需恢复用 -Restore 并指定最新 csv。" -ForegroundColor Yellow
}
