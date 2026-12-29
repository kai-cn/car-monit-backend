$ErrorActionPreference = 'Continue'
$root = 'C:\Windows.old'
$top = Get-ChildItem -LiteralPath 'C:\Windows.old\Windows' -Directory -Force -ErrorAction SilentlyContinue
foreach ($d in $top) {
    takeown /F $d.FullName /R /D Y 2>&1 | Out-Null
    icacls $d.FullName /grant administrators:F /T 2>&1 | Out-Null
}
takeown /F $root /R /D Y 2>&1 | Out-Null
icacls $root /grant administrators:F /T 2>&1 | Out-Null
Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
'DONE' | Out-File 'D:\work\runtime-logs\del-old-final2.done' -Encoding UTF8
