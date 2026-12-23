$ErrorActionPreference = 'Stop'
$bin = 'D:\work\IntelliJ IDEA 2026.3\bin'
Write-Output '=== generated files ==='
Get-ChildItem -LiteralPath $bin -Filter '*wsl-prod*' | Select-Object Name,Length,LastWriteTime | Format-Table -AutoSize
Get-ChildItem -LiteralPath $bin -Filter 'idea64-wsl-prod.cmd' | Select-Object Name,Length | Format-Table -AutoSize

$src = (& wsl.exe -d openEuler-24.03-LTS-SP4 -- cat /srv/env/wsl-prod.env) -split "`r?`n" | Where-Object { $_ -and -not $_.StartsWith('#') }
$dst = Get-Content -LiteralPath (Join-Path $bin 'wsl-prod.env') -Encoding UTF8 | Where-Object { $_ -and -not $_.StartsWith('#') }
$sp = @{}; $dp = @{}
foreach ($l in $src) { $k, $v = $l -split '=', 2; $sp[$k] = $v }
foreach ($l in $dst) { $k, $v = $l -split '=', 2; $dp[$k] = $v }
$diff = Compare-Object @($sp.Keys) @($dp.Keys)
if ($diff) { Write-Output ('KEY_DIFF:' + ($diff | Out-String)) } else { Write-Output ('KEYS_MATCH=' + $dp.Count) }
$valDiff = @()
foreach ($k in $sp.Keys) { if ($sp[$k] -ne $dp[$k]) { $valDiff += $k } }
if ($valDiff.Count -eq 0) { Write-Output 'VALUES_MATCH=true' } else { Write-Output ('VALUES_MATCH=false:' + ($valDiff -join ',')) }

$cmdFile = Join-Path $bin 'wsl-prod-env.cmd'
$cmdText = [System.IO.File]::ReadAllText($cmdFile, [System.Text.Encoding]::UTF8)
Write-Output ('PCT_ESCAPED=' + $cmdText.Contains('GMT%%2B8'))

$t = Join-Path $env:TEMP 'test-wsl-env.cmd'
$lines = @(
    '@echo off',
    ('call "' + $cmdFile + '"'),
    'if not "%TRAFFIC_AUTH_ENABLED%"=="false" exit /b 2',
    'if not "%SYNC_FULL_SYNC_ENABLED%"=="false" exit /b 3',
    'powershell -NoProfile -Command "$u=$env:SPRING_DATASOURCE_DRUID_MASTER_URL; if ($u.Length -gt 20) { Write-Output (''URL_LEN='' + $u.Length) }; if ($u.Contains([char]37 + ''2B'')) { Write-Output ''PCT_OK'' } else { Write-Output ''PCT_BAD'' }"'
)
[System.IO.File]::WriteAllText($t, ($lines -join "`r`n"), [System.Text.Encoding]::ASCII)
& cmd.exe /c $t
Write-Output ("cmd_exit=$LASTEXITCODE")
Remove-Item -LiteralPath $t -Force

Write-Output '=== ACL ==='
& icacls.exe (Join-Path $bin 'wsl-prod.env') | Select-Object -First 6
