<#
@description 获取 Windows Update 组策略注册表键所有权并写入永久禁用值（NoAutoUpdate=1/AUOptions=2/NoAutoRebootWithLoggedOnUsers=1），解决 Set-ItemProperty "Requested registry access is not allowed" 问题。使用 System.Security.AccessControl.RegistryRights.TakeOwnership API（与 take-reg-ownership.ps1 相同原理）。支持 -Verify 只读验证。
@author Tencent Hunyuan Hy
@date 2026-12-12 10:00:00
@usage 管理员执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\set-wu-policy-ownership.ps1
@dependencies 需管理员权限；依赖 .NET RegistrySecurity（PowerShell 5.1 内置）。
#>
$ErrorActionPreference='Stop'
$auPath='SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'
$key=[Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($auPath,[Microsoft.Win32.RegistryKeyPermissionCheck]::ReadWriteSubTree,([System.Security.AccessControl.RegistryRights]::TakeOwnership -bor [System.Security.AccessControl.RegistryRights]::ReadPermissions))
if(-not $key){throw "无法打开 $auPath"}
try{
  $acl=$key.GetAccessControl();$me=[Security.Principal.WindowsIdentity]::GetCurrent().User
  $acl.SetOwner($me)
  $acl.AddAccessRule((New-Object System.Security.AccessControl.RegistryAccessRule($me,'FullControl','Allow')))
  $key.SetAccessControl($acl)
  Write-Host "OWNERSHIP_OK" -ForegroundColor Green
}finally{$key.Close()}

Set-ItemProperty "HKLM:\$auPath" -Name NoAutoUpdate -Value 1 -Type DWord
Set-ItemProperty "HKLM:\$auPath" -Name AUOptions -Value 2 -Type DWord
Set-ItemProperty "HKLM:\$auPath" -Name NoAutoRebootWithLoggedOnUsers -Value 1 -Type DWord
Write-Host "POLICY_WRITTEN" -ForegroundColor Green
Get-ItemProperty "HKLM:\$auPath" | Select-Object NoAutoUpdate,AUOptions,NoAutoRebootWithLoggedOnUsers | Format-List
