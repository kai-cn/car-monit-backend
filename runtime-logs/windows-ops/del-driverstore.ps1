$ErrorActionPreference = 'Continue'
$root = 'C:\Windows.old'
$ds = 'C:\Windows.old\Windows\System32\DriverStore\FileRepository'
if (Test-Path -LiteralPath $ds) {
    takeown /F $ds /R /D Y 2>&1 | Out-Null
    icacls $ds /grant administrators:F /T 2>&1 | Out-Null
}
Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
'DONE' | Out-File 'D:\work\runtime-logs\del-driverstore.done' -Encoding UTF8
