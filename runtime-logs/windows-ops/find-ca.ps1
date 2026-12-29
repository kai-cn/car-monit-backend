$paths = @('Cert:\CurrentUser\Root', 'Cert:\LocalMachine\Root', 'Cert:\CurrentUser\My')
foreach ($p in $paths) {
  Get-ChildItem $p -ErrorAction SilentlyContinue | Where-Object { $_.Subject -match 'SteamTools|BeyondDimension' } | ForEach-Object {
    Write-Output ("FOUND store={0} subject={1} thumbprint={2}" -f $p, $_.Subject, $_.Thumbprint)
  }
}
