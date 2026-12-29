$out = 'D:\work\runtime-logs\steamtools-ca.pem'
$seen = @{}
$lines = @()
foreach ($store in @('Cert:\CurrentUser\Root', 'Cert:\LocalMachine\Root')) {
  Get-ChildItem $store -ErrorAction SilentlyContinue | Where-Object { $_.Subject -match 'SteamTools|BeyondDimension' } | ForEach-Object {
    if (-not $seen.ContainsKey($_.Thumbprint)) {
      $seen[$_.Thumbprint] = $true
      $b64 = [Convert]::ToBase64String($_.RawData, [Base64FormattingOptions]::InsertLineBreaks)
      $lines += '-----BEGIN CERTIFICATE-----'
      $lines += $b64
      $lines += '-----END CERTIFICATE-----'
    }
  }
}
[IO.File]::WriteAllLines($out, $lines)
Write-Output ("EXPORTED certs={0} to {1}" -f $seen.Count, $out)
