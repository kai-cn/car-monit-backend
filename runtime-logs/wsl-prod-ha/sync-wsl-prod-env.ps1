# @description 从 WSL /srv/env/wsl-prod.env 读取运行期环境变量，导出到 IntelliJ IDEA bin 目录：
#              生成 wsl-prod.env（明文快照，受限 ACL）、wsl-prod-env.cmd（set 加载脚本）与
#              idea64-wsl-prod.cmd（加载环境后启动 IDEA 的入口）。全程不打印任何变量值。
# @author Tencent Hunyuan Hy
# @date 2026-12-23 14:35:00
# @usage powershell -NoProfile -ExecutionPolicy Bypass -File sync-wsl-prod-env.ps1
# @dependencies Windows PowerShell、wsl.exe（WSL2 openEuler 24.03）、icacls.exe
param(
    [string]$Distro = 'openEuler-24.03-LTS-SP4',
    [string]$EnvPath = '/srv/env/wsl-prod.env',
    [string]$IdeaBin = 'D:\work\IntelliJ IDEA 2026.3\bin'
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $IdeaBin)) {
    throw "IDEA bin 目录不存在: $IdeaBin"
}
# NOTE: wsl.exe 输出按 UTF-8 读取，避免中文注释/特殊字符被本地代码页破坏
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }
$rawLines = & wsl.exe -d $Distro -- cat $EnvPath 2>$null
if ($LASTEXITCODE -ne 0 -or $null -eq $rawLines) {
    throw "无法从 WSL 读取 $EnvPath（exit=$LASTEXITCODE）"
}

$plainLines = New-Object System.Collections.Generic.List[string]
$cmdLines = New-Object System.Collections.Generic.List[string]
$names = New-Object System.Collections.Generic.List[string]

foreach ($line in $rawLines) {
    $t = [string]$line
    $t = $t.TrimEnd("`r")
    if ($t.Trim().Length -eq 0 -or $t.TrimStart().StartsWith('#')) { continue }
    if ($t -notmatch '^([A-Za-z_][A-Za-z0-9_]*)=(.*)$') {
        throw "无法解析环境变量行（缺少 KEY=VALUE 格式）: $($t.Substring(0, [Math]::Min(40, $t.Length)))"
    }
    $key = $Matches[1]
    $val = $Matches[2]
    if ($val.Contains('"') -or $val.Contains("`r") -or $val.Contains("`n")) {
        throw "变量 $key 值包含不支持的引号或换行"
    }
    $plainLines.Add("$key=$val")
    # NOTE: batch 会在执行前展开 %VAR%，必须把字面量 % 转义为 %%（如 JDBC URL 的 GMT%2B8）
    $batchVal = $val.Replace('%', '%%')
    $cmdLines.Add("set `"$key=$batchVal`"")
    $names.Add($key)
}

if ($names.Count -eq 0) { throw "未从 $EnvPath 读取到任何环境变量" }

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
function Write-Utf8File([string]$Path, [string]$Content) {
    [System.IO.File]::WriteAllText($Path, $Content, $utf8NoBom)
}
function Restrict-FileAcl([string]$Path) {
    # NOTE: 环境变量含密钥/口令，仅当前用户、SYSTEM、Administrators 可访问
    $sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    try {
        & icacls.exe $Path /inheritance:r /grant:r "*${sid}:(F)" '*S-1-5-18:(F)' '*S-1-5-32-544:(F)' | Out-Null
    } catch {
        Write-Warning "设置 ACL 失败（$Path）：$($_.Exception.Message)"
    }
}

$envOut = Join-Path $IdeaBin 'wsl-prod.env'
$cmdOut = Join-Path $IdeaBin 'wsl-prod-env.cmd'
$launcherOut = Join-Path $IdeaBin 'idea64-wsl-prod.cmd'
$now = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'

$envContent = @(
    "# WSL runtime env snapshot imported from ${Distro}:${EnvPath}"
    "# Imported at $now; DO NOT commit this file"
) + $plainLines
Write-Utf8File $envOut (($envContent -join "`r`n") + "`r`n")
Restrict-FileAcl $envOut

$cmdContent = @(
    '@echo off'
    'rem WSL runtime env loader generated for IntelliJ IDEA; DO NOT commit'
    'rem Launch IDEA via idea64-wsl-prod.cmd (same directory) to inherit these variables.'
) + $cmdLines
Write-Utf8File $cmdOut (($cmdContent -join "`r`n") + "`r`n")
Restrict-FileAcl $cmdOut

$launcherContent = @(
    '@echo off'
    'rem Load WSL runtime env into this cmd process, then launch IDEA so child debug processes inherit it.'
    'call "%~dp0wsl-prod-env.cmd"'
    'start "" "%~dp0idea64.exe" %*'
)
Write-Utf8File $launcherOut (($launcherContent -join "`r`n") + "`r`n")

Write-Output ("已导入 {0} 个环境变量到 {1}" -f $names.Count, $IdeaBin)
Write-Output ("变量名: " + ($names -join ', '))
Write-Output ("生成文件: wsl-prod.env, wsl-prod-env.cmd, idea64-wsl-prod.cmd")
