$ErrorActionPreference = 'Continue'
$log = 'D:\work\runtime-logs\cleanup-admin-result.txt'
$results = @()

function Clean-Target {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) {
        $results += "MISSING: $Path"
        return
    }
    $before = (Get-ChildItem -LiteralPath $Path -Recurse -File -Force -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum
    try {
        takeown /F $Path /R /D Y 2>&1 | Out-Null
        icacls $Path /grant administrators:F /T 2>&1 | Out-Null
        Remove-Item -LiteralPath $Path -Recurse -Force -ErrorAction Stop
        $results += ("DELETED: {0} freed={1:N2}GB" -f $Path, ($before / 1GB))
    } catch {
        $results += "FAILED: $Path -> $($_.Exception.Message)"
    }
}

$targets = @(
    'C:\Windows.old',
    'C:\$GetCurrent',
    'C:\$RECYCLE.BIN',
    'C:\Windows\Logs',
    'C:\Windows\SoftwareDistribution\Download'
)
foreach ($t in $targets) { Clean-Target -Path $t }

$results += ("FINAL_FREE_GB={0:N1}" -f (Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='C:'").FreeSpace / 1GB)
$results | Set-Content -LiteralPath $log -Encoding UTF8
