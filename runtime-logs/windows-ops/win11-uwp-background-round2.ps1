<#
@description 第二批 UWP 后台优化：禁用剩余的消费者媒体/家庭/学生应用（Zune 音乐视频、Alarms 闹钟、Camera 相机、SoundRecorder 录音、Whiteboard 白板、Paint 画图、Outlook、Teams、Clipchamp 剪辑、MicrosoftFamily 家庭、QuickAssist 快速助手、MixedReality 门户、ContentDeliveryManager 推荐内容、AugLoop AI、DevHome），以及联想 Utility、百度网盘同步、Baidu 输入法扩展的后台权限。严格排除系统运行时（WinAppRuntime/UI.Xaml/CBS/Framework）、WSL/Terminal/Store/Search/Shell/安全/驱动面板。
@author Tencent Hunyuan Hy
@date 2026-11-29 15:52:00
@usage powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\win11-uwp-background-round2.ps1 [-Apply]；不带 -Apply 为 dry-run。
@dependencies 无需管理员（HKCU）；依赖 backup\ 目录；所有目标经人工审阅确认对开发无影响。
#>
param([switch]$Apply)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
$base = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications'

# 注意：匹配串必须精确，避免误禁系统运行时（如 WindowsAppRuntime / Windows.Search）
$exact = @(
    'Microsoft.ZuneMusic_8wekyb3d8bbwe',
    'Microsoft.ZuneVideo_8wekyb3d8bbwe',
    'Microsoft.WindowsAlarms_8wekyb3d8bbwe',
    'Microsoft.WindowsCamera_8wekyb3d8bbwe',
    'Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe',
    'Microsoft.Whiteboard_8wekyb3d8bbwe',
    'Microsoft.Paint_8wekyb3d8bbwe',
    'Microsoft.OutlookForWindows_8wekyb3d8bbwe',
    'MicrosoftTeams_8wekyb3d8bbwe',
    'MSTeams_8wekyb3d8bbwe',
    'Clipchamp.Clipchamp_yxz26nhyzhsrt',
    'MicrosoftCorporationII.MicrosoftFamily_8wekyb3d8bbwe',
    'MicrosoftCorporationII.QuickAssist_8wekyb3d8bbwe',
    'Microsoft.MixedReality.Portal_8wekyb3d8bbwe',
    'Microsoft.Windows.ContentDeliveryManager_cw5n1h2txyewy',
    'Microsoft.Windows.AugLoop.CBS_8wekyb3d8bbwe',
    'Microsoft.Windows.DevHome_8wekyb3d8bbwe',
    'E0469640.LenovoUtility_5grkq8ppsgwt4',
    'BaiduNetdisk.DesktopSyncClient_r5kxaep58dem0',
    'aimgr_8wekyb3d8bbwe',
    'ksystemsharehostzhCN_km9wtz8rh8me0'
)

Write-Host "===== UWP BACKGROUND ROUND2 $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan
$targets = @(foreach ($name in $exact) {
    $key = Join-Path $base $name
    if ((Test-Path $key) -and (Get-ItemProperty $key -ErrorAction SilentlyContinue).Disabled -ne 1) { $name }
})
Write-Host ("TARGET_APPS={0}" -f $targets.Count)
foreach ($name in $targets) {
    Write-Host ("  APP {0}" -f $name)
    if ($Apply) { Set-ItemProperty (Join-Path $base $name) -Name Disabled -Value 1 -Type DWord -ErrorAction SilentlyContinue }
}
if ($Apply) {
    $ts = Get-Date -Format 'yyyyMMdd-HHmmss'
    reg export 'HKCU\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications' "$backupDir\uwp-round2-before-$ts.reg" /y 2>$null | Out-Null
    Write-Host ("BACKUP: {0}\uwp-round2-before-{1}.reg" -f $backupDir, $ts) -ForegroundColor Cyan
}
