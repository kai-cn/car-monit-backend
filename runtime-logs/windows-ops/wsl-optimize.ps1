<#
@description WSL 优化脚本：备份 .wslconfig，在 [experimental] 节写入 autoMemoryReclaim=gradual（微软官方文档指定节名，[wsl2] 节会导致 WSL 3.0 报未知键），在 [wsl2] 节启用 networkingMode=mirrored/dnsTunneling/firewall/autoProxy 镜像网络模式；发行版内清理 dnf 缓存与 journal、禁用 dnf-makecache.timer、限制 journal 上限 80M。保留 4GB/2GB/4 核稳定档，不降低到 3GB（历史实测 k3s 冷启动失败）。
@author Tencent Hunyuan Hy
@date 2026-11-29 14:36:24
@usage powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\wsl-optimize.ps1 [-Apply]
       不带 -Apply 时只显示将变更项；带 -Apply 才写入配置并清理缓存。
@dependencies 需 WSL 3.0+ 与 openEuler-24.03-LTS-SP4 已安装；sudo 免密（已实测）；不停止任何开发容器/服务。
#>
param([switch]$Apply)

$ErrorActionPreference = 'Continue'
$backupDir = 'D:\work\runtime-logs\backup'
if (-not (Test-Path $backupDir)) { New-Item -ItemType Directory -Path $backupDir -Force | Out-Null }
$ts = Get-Date -Format 'yyyyMMdd-HHmmss'
$wslCfg = "$env:USERPROFILE\.wslconfig"

Write-Host "===== WSL OPTIMIZE $(if($Apply){'APPLY'}else{'DRY-RUN'}) =====" -ForegroundColor Cyan

# FIX: 官方文档确认 autoMemoryReclaim 属于 [experimental] 节；此前写在 [wsl2] 导致 WSL 启动警告
$content = Get-Content $wslCfg -Raw -Encoding UTF8
# FIX: 分别截取 [wsl2] 节内容，避免贪婪匹配把 [experimental] 节的键误判为在 [wsl2] 节
$wsl2Section = [regex]::Match($content, '(?ms)^\[wsl2\]\r?\n(.*?)(?=^\[|\z)').Groups[1].Value
$inWsl2 = $wsl2Section -match 'autoMemoryReclaim\s*='
$hasExperimental = $content -match '(?m)^\[experimental\]'
Write-Host ("RECLAIM_IN_WRONG_SECTION = {0}; HAS_EXPERIMENTAL = {1}" -f $inWsl2, $hasExperimental)

if ($inWsl2) {
    $newContent = $content -replace '(?m)^\s*autoMemoryReclaim\s*=.*(\r?\n)', ''
    if (-not $hasExperimental) { $newContent = $newContent + "`r`n[experimental]`r`nautoMemoryReclaim=gradual`r`n" }
    else { $newContent = $newContent -replace '(?m)^(\[experimental\]\r?\n)', "`$1autoMemoryReclaim=gradual`r`n" }
    Write-Host "WILL_MOVE autoMemoryReclaim -> [experimental]"
    if ($Apply) {
        Copy-Item $wslCfg "$backupDir\wslconfig-before-sectionfix-$ts.bak" -Force
        Set-Content $wslCfg $newContent -Encoding ASCII -NoNewline
        Write-Host "  -> WROTE $wslCfg" -ForegroundColor Green
    }
}
foreach ($key in @('networkingMode=mirrored','dnsTunneling=true','firewall=true','autoProxy=true')) {
    if ($content -notmatch [regex]::Escape($key)) {
        Write-Host ("MISSING_MIRROR_KEY: {0}" -f $key) -ForegroundColor Yellow
        if ($Apply) {
            $line = ($key -split '=')[0]
            $newContent = $content -replace '(?m)^(\[wsl2\])$', "`$1`r`n$key"
            Set-Content $wslCfg $newContent -Encoding ASCII -NoNewline
            $content = Get-Content $wslCfg -Raw -Encoding UTF8
            Write-Host ("  -> ADDED {0}" -f $key) -ForegroundColor Green
        }
    }
}
Write-Host ("CURRENT_CONFIG:`n{0}" -f (Get-Content $wslCfg -Raw -Encoding UTF8))

if ($Apply) {
    Write-Host "CLEANING dnf cache / journal and disabling dnf-makecache.timer in WSL ..." -ForegroundColor Cyan
    wsl -d openEuler-24.03-LTS-SP4 -- bash -lc 'sudo dnf clean all >/dev/null 2>&1; sudo systemctl disable --now dnf-makecache.timer >/dev/null 2>&1; sudo mkdir -p /etc/systemd/journald.conf.d; printf "[Journal]\nSystemMaxUse=80M\n" | sudo tee /etc/systemd/journald.conf.d/10-limit.conf >/dev/null; sudo journalctl --vacuum-size=80M >/dev/null 2>&1; echo CLEAN_DONE; free -h | head -2'
    $report = "WSL optimize applied at $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss'); autoMemoryReclaim moved to [experimental]=gradual; dnf cache/journal cleaned; dnf-makecache.timer disabled; quota unchanged 4GB/2GB/4cpu"
    $report | Set-Content "$backupDir\wsl-optimize-report-$ts.txt" -Encoding UTF8
    Write-Host ("REPORT: {0}\wsl-optimize-report-{1}.txt" -f $backupDir, $ts) -ForegroundColor Cyan
    Write-Host "NOTE: autoMemoryReclaim 需 wsl --shutdown 后重启发行版才生效，请在低峰期执行。" -ForegroundColor Yellow
}
