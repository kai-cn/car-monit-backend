$ErrorActionPreference = 'Stop'
$srcDir = 'D:\work\runtime-logs\wsl-prod-ha'
$bin = 'D:\work\IntelliJ IDEA 2026.3\bin'
# 将源脚本写成 UTF-8 BOM，兼容 Windows PowerShell 5.1 解析中文
foreach ($name in @('sync-wsl-prod-env.ps1', 'verify-idea-env.ps1')) {
    $p = Join-Path $srcDir $name
    $content = [System.IO.File]::ReadAllText($p, [System.Text.Encoding]::UTF8)
    [System.IO.File]::WriteAllText($p, $content, (New-Object System.Text.UTF8Encoding($true)))
}
Copy-Item -LiteralPath (Join-Path $srcDir 'sync-wsl-prod-env.ps1') -Destination (Join-Path $bin 'sync-wsl-prod-env.ps1') -Force
Copy-Item -LiteralPath (Join-Path $srcDir 'sync-wsl-prod-env.cmd') -Destination (Join-Path $bin 'sync-wsl-prod-env.cmd') -Force
Write-Output 'published'
