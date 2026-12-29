$ErrorActionPreference = 'Continue'
$root = 'C:\Windows.old'
$dirs = @(
    'C:\Windows.old\Windows\System32\winevt',
    'C:\Windows.old\Windows\Microsoft.NET',
    'C:\Windows.old\Windows\Globalization',
    'C:\Windows.old\Windows\Containers',
    'C:\Windows.old\Windows\assembly'
)
foreach ($d in $dirs) {
    if (Test-Path -LiteralPath $d) {
        takeown /F $d /R /D Y 2>&1 | Out-Null
        icacls $d /grant administrators:F /T 2>&1 | Out-Null
    }
}
Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
'DONE' | Out-File 'D:\work\runtime-logs\del-old-final.done' -Encoding UTF8
